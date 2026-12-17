using UnityEngine;
using M0.Sim;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace M0.Game
{
    public enum InputDeviceKind
    {
        KeyboardMouse,
        KeyboardArrows,
        Gamepad
    }

    /// <summary>
    /// Samples one local player's devices. P1 keyboard/mouse and the co-op gamepad read the
    /// rebindable Input System maps from InputBindings; the arrow-key co-op fallback stays on raw
    /// polling so the project also compiles and plays on the legacy input backend.
    /// </summary>
    public sealed class InputRouter
    {
        public InputDeviceKind Kind;
        public int GamepadIndex = -1;
        public Camera Cam;

        Vector2 lastAim = Vector2.right;
#if ENABLE_INPUT_SYSTEM
        bool aimLocked;

        // M12 hotfix: on the macOS standalone the Runtime Input System action layer received the
        // mouse but no keyboard control at all ("keyboard dead, mouse fine"). The action map stays
        // the primary source of truth (it carries the rebinds); these fields let the router notice
        // that physically held keys are invisible to it and fall back to raw key polling.
        bool rawKeyboard;
        float rawProbe;
        static bool loggedRawFallback;
        static bool loggedMissingKeyboard;
#endif

        /// <summary>
        /// One-shot player configuration + backend report. Called from GameRoot.SetupServices.
        ///
        /// The Input System disables every device by default when the app loses focus
        /// (ResetAndDisableNonBackgroundDevices). The game runs in the background, so the simulation
        /// kept ticking while the keyboard was dead; IgnoreFocus keeps the devices alive. The log
        /// line is written to Player.log so a broken backend can be diagnosed from a build.
        /// </summary>
        public static void ConfigureForStandalone()
        {
            Application.runInBackground = true;
#if ENABLE_INPUT_SYSTEM
            InputSettings settings = InputSystem.settings;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            LogBackend();
#elif ENABLE_LEGACY_INPUT_MANAGER
            Debug.Log("[M12] input: legacy Input Manager   runInBackground=" + Application.runInBackground
                      + "  timeScale=" + Time.timeScale
                      + "  screen=" + Screen.width + "x" + Screen.height);
#else
            Debug.LogError("[M12] input: no input API compiled in. Set Player Settings > "
                           + "Active Input Handling to 'Input System Package' or 'Both'.");
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static void LogBackend()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            InputBindings.Ensure();
            Debug.Log("[M12] input: new Input System"
                      + "  keyboard=" + (keyboard != null ? keyboard.displayName : "NULL")
                      + "  keyboardEnabled=" + (keyboard != null && keyboard.enabled)
                      + "  mouse=" + (mouse != null ? mouse.displayName : "NULL")
                      + "  gamepads=" + Gamepad.all.Count
                      + "  map=" + (InputBindings.KeyboardMap != null && InputBindings.KeyboardMap.enabled)
                      + "  move=" + (InputBindings.KeyMove != null && InputBindings.KeyMove.enabled)
                      + "  updateMode=" + InputSystem.settings.updateMode
                      + "  background=" + InputSystem.settings.backgroundBehavior
                      + "  timeScale=" + Time.timeScale
                      + "  focused=" + Application.isFocused
                      + "  runInBackground=" + Application.runInBackground
                      + "  cursor=" + Cursor.lockState
                      + "  screen=" + Screen.width + "x" + Screen.height);
        }
#endif

        public InputSnapshot Sample(Vector2 playerPos)
        {
#if ENABLE_INPUT_SYSTEM
            InputBindings.Ensure();
            switch (Kind)
            {
                case InputDeviceKind.Gamepad:
                    return SampleGamepad();
                case InputDeviceKind.KeyboardArrows:
                    return SampleArrows();
                default:
                    return SampleKeyboardMouse(playerPos);
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            return SampleLegacy(playerPos);
#else
            return InputSnapshot.Neutral;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static Gamepad ResolveGamepad(int index)
        {
            if (index < 0 || index >= Gamepad.all.Count)
            {
                return null;
            }

            Gamepad pad = Gamepad.all[index];
            return pad != null && pad.added ? pad : null;
        }

        static float Deadzone(float value)
        {
            const float threshold = 0.22f;
            float magnitude = Mathf.Abs(value);
            if (magnitude < threshold)
            {
                return 0f;
            }

            return Mathf.Sign(value) * (magnitude - threshold) / (1f - threshold);
        }

        Vector2 MouseAim(Vector2 playerPos)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || Cam == null)
            {
                return Vector2.zero;
            }

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = Cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -Cam.transform.position.z));
            Vector2 origin = playerPos + new Vector2(0f, SimConst.PlayerSize.y * 0.62f);
            Vector2 dir = new Vector2(world.x, world.y) - origin;
            if (dir.sqrMagnitude < 0.09f)
            {
                return Vector2.zero;
            }

            return dir;
        }

        InputSnapshot SampleKeyboardMouse(Vector2 playerPos)
        {
            InputSnapshot s = InputSnapshot.Neutral;
            Keyboard kb = Keyboard.current;

            if (kb == null)
            {
                // No keyboard device at all: keep the mouse usable instead of freezing the player.
                Mouse only = Mouse.current;
                if (only != null)
                {
                    s.FireHeld = only.leftButton.isPressed;
                    s.FirePressed = only.leftButton.wasPressedThisFrame;
                }

                if (!loggedMissingKeyboard)
                {
                    loggedMissingKeyboard = true;
                    Debug.LogWarning("[M12] Keyboard.current is NULL; movement disabled, "
                                     + "mouse aim + fire still sampled.");
                }
            }
            else if (rawKeyboard)
            {
                s = SampleRawKeyboard(playerPos, kb);
            }
            else
            {
                ApplyBoundKeyboard(ref s);
                ProbeActionLayer(kb, s);
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 aim = MouseAim(playerPos);
                if (aim.sqrMagnitude > 0.0001f)
                {
                    lastAim = aim;
                }
            }
            else if (kb != null && !rawKeyboard)
            {
                float ax = s.MoveX;
                float ay = 0f;
                if (kb.wKey.isPressed)
                {
                    ay += 1f;
                }

                if (kb.sKey.isPressed)
                {
                    ay -= 1f;
                }

                if (Mathf.Abs(ax) + Mathf.Abs(ay) > 0.01f)
                {
                    lastAim = new Vector2(ax, ay);
                }
            }

            s.Aim = SimConst.Snap8(lastAim);
            return s;
        }

        /// <summary>The rebindable half: every value comes from InputBindings.</summary>
        static void ApplyBoundKeyboard(ref InputSnapshot s)
        {
            s.MoveX = InputBindings.KeyMove.ReadValue<float>();
            s.JumpHeld = InputBindings.KeyJump.IsPressed();
            s.JumpPressed = InputBindings.KeyJump.WasPressedThisFrame();
            s.DashPressed = InputBindings.KeyDash.WasPressedThisFrame();
            s.RollPressed = InputBindings.KeyRoll.WasPressedThisFrame();
            s.FireHeld = InputBindings.KeyFire.IsPressed();
            s.FirePressed = InputBindings.KeyFire.WasPressedThisFrame();

            if (InputBindings.KeySlot1.WasPressedThisFrame())
            {
                s.SwitchSlot = 0;
            }
            else if (InputBindings.KeySlot2.WasPressedThisFrame())
            {
                s.SwitchSlot = 1;
            }
            else if (InputBindings.KeySlot3.WasPressedThisFrame())
            {
                s.SwitchSlot = 2;
            }

            if (InputBindings.KeyPrev.WasPressedThisFrame())
            {
                s.CycleWeapon = -1;
            }
            else if (InputBindings.KeyNext.WasPressedThisFrame())
            {
                s.CycleWeapon = 1;
            }

            s.ReloadPressed = InputBindings.KeyReload.WasPressedThisFrame();
            s.MolotovPressed = InputBindings.KeyMolotov.WasPressedThisFrame();
        }

        /// <summary>
        /// Watchdog: keys are physically down but the action layer reports a fully neutral frame.
        /// After 0.35 s of that the router switches to raw key polling for the rest of the session
        /// and logs it, so a broken binding layer can never lock the player out again.
        /// </summary>
        void ProbeActionLayer(Keyboard kb, InputSnapshot s)
        {
            if (rawKeyboard)
            {
                return;
            }

            bool keyDown = kb.aKey.isPressed || kb.dKey.isPressed || kb.spaceKey.isPressed
                           || kb.leftShiftKey.isPressed || kb.leftCtrlKey.isPressed
                           || kb.rKey.isPressed || kb.gKey.isPressed || kb.jKey.isPressed
                           || kb.qKey.isPressed || kb.eKey.isPressed
                           || kb.digit1Key.isPressed || kb.digit2Key.isPressed || kb.digit3Key.isPressed;

            // Fire is deliberately excluded: it has a mouse binding, so it says nothing about the
            // keyboard controls that are being probed here.
            bool neutral = Mathf.Abs(s.MoveX) < 0.01f && !s.JumpHeld
                           && !s.JumpPressed && !s.DashPressed && !s.RollPressed
                           && s.SwitchSlot < 0 && s.CycleWeapon == 0
                           && !s.ReloadPressed && !s.MolotovPressed;

            if (rawKeyboard || !keyDown || !neutral)
            {
                rawProbe = 0f;
                return;
            }

            rawProbe += Time.unscaledDeltaTime;
            if (rawProbe < 0.35f)
            {
                return;
            }

            rawKeyboard = true;
            if (!loggedRawFallback)
            {
                loggedRawFallback = true;
                Debug.LogWarning("[M12] Keyboard keys are held but the Input System actions read "
                                 + "neutral for 0.35 s; falling back to raw key polling.");
            }
        }

        /// <summary>Raw polling fallback; same defaults as the shipped bindings, no rebinds.</summary>
        InputSnapshot SampleRawKeyboard(Vector2 playerPos, Keyboard kb)
        {
            InputSnapshot s = InputSnapshot.Neutral;
            float x = 0f;
            if (kb.aKey.isPressed)
            {
                x -= 1f;
            }

            if (kb.dKey.isPressed)
            {
                x += 1f;
            }

            s.MoveX = x;
            s.JumpHeld = kb.spaceKey.isPressed;
            s.JumpPressed = kb.spaceKey.wasPressedThisFrame;
            s.DashPressed = kb.leftShiftKey.wasPressedThisFrame;
            s.RollPressed = kb.leftCtrlKey.wasPressedThisFrame;
            s.ReloadPressed = kb.rKey.wasPressedThisFrame;
            s.MolotovPressed = kb.gKey.wasPressedThisFrame;

            Mouse mouse = Mouse.current;
            s.FireHeld = (mouse != null && mouse.leftButton.isPressed) || kb.jKey.isPressed;
            s.FirePressed = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                            || kb.jKey.wasPressedThisFrame;

            if (kb.digit1Key.wasPressedThisFrame)
            {
                s.SwitchSlot = 0;
            }
            else if (kb.digit2Key.wasPressedThisFrame)
            {
                s.SwitchSlot = 1;
            }
            else if (kb.digit3Key.wasPressedThisFrame)
            {
                s.SwitchSlot = 2;
            }

            if (kb.qKey.wasPressedThisFrame)
            {
                s.CycleWeapon = -1;
            }
            else if (kb.eKey.wasPressedThisFrame)
            {
                s.CycleWeapon = 1;
            }

            return s;
        }

        InputSnapshot SampleArrows()
        {
            InputSnapshot s = InputSnapshot.Neutral;
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                s.Aim = SimConst.Snap8(lastAim);
                return s;
            }

            float x = 0f;
            if (kb.leftArrowKey.isPressed)
            {
                x -= 1f;
            }

            if (kb.rightArrowKey.isPressed)
            {
                x += 1f;
            }

            s.MoveX = x;
            s.JumpHeld = kb.rightShiftKey.isPressed;
            s.JumpPressed = kb.rightShiftKey.wasPressedThisFrame;
            s.DashPressed = kb.rightCtrlKey.wasPressedThisFrame;
            s.RollPressed = kb.slashKey.wasPressedThisFrame;
            s.FireHeld = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed;
            s.FirePressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;

            if (kb.numpad1Key.wasPressedThisFrame)
            {
                s.SwitchSlot = 0;
            }
            else if (kb.numpad2Key.wasPressedThisFrame)
            {
                s.SwitchSlot = 1;
            }
            else if (kb.numpad3Key.wasPressedThisFrame)
            {
                s.SwitchSlot = 2;
            }

            s.ReloadPressed = kb.numpad0Key.wasPressedThisFrame;
            s.MolotovPressed = kb.numpadPeriodKey.wasPressedThisFrame;

            float ay = 0f;
            if (kb.upArrowKey.isPressed)
            {
                ay += 1f;
            }

            if (kb.downArrowKey.isPressed)
            {
                ay -= 1f;
            }

            if (Mathf.Abs(x) + Mathf.Abs(ay) > 0.01f)
            {
                lastAim = new Vector2(x, ay);
            }

            s.Aim = SimConst.Snap8(lastAim);
            return s;
        }

        InputSnapshot SampleGamepad()
        {
            InputSnapshot s = InputSnapshot.Neutral;
            Gamepad pad = ResolveGamepad(GamepadIndex);
            if (pad == null)
            {
                s.Aim = SimConst.Snap8(lastAim);
                return s;
            }

            s.MoveX = Deadzone(InputBindings.PadMove.ReadValue<float>());
            s.JumpHeld = InputBindings.PadJump.IsPressed();
            s.JumpPressed = InputBindings.PadJump.WasPressedThisFrame();
            s.DashPressed = InputBindings.PadDash.WasPressedThisFrame();
            s.RollPressed = InputBindings.PadRoll.WasPressedThisFrame();
            s.FireHeld = InputBindings.PadFire.IsPressed();
            s.FirePressed = InputBindings.PadFire.WasPressedThisFrame();

            if (InputBindings.PadPrev.WasPressedThisFrame())
            {
                s.CycleWeapon = -1;
            }
            else if (InputBindings.PadNext.WasPressedThisFrame())
            {
                s.CycleWeapon = 1;
            }

            s.ReloadPressed = InputBindings.PadReload.WasPressedThisFrame();
            s.MolotovPressed = InputBindings.PadMolotov.WasPressedThisFrame();

            Vector2 stick = InputBindings.PadAim.ReadValue<Vector2>();
            if (stick.magnitude > 0.4f)
            {
                aimLocked = true;
                lastAim = stick;
            }
            else if (!aimLocked && Mathf.Abs(s.MoveX) > 0.3f)
            {
                lastAim = new Vector2(Mathf.Sign(s.MoveX), 0f);
            }

            s.Aim = SimConst.Snap8(lastAim);
            return s;
        }

        public static int GamepadCount
        {
            get { return Gamepad.all.Count; }
        }

        public static bool GamepadJoinPressed(int index)
        {
            Gamepad pad = ResolveGamepad(index);
            return pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame);
        }

        public static bool JoinKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.f2Key.wasPressedThisFrame;
        }

        public static bool HelpKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.f1Key.wasPressedThisFrame;
        }

        public static bool ArtQualityKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.f3Key.wasPressedThisFrame;
        }

        public static bool HurtTestKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.f4Key.wasPressedThisFrame;
        }

        /// <summary>Pause uses fixed Escape / Start so it is always reachable while rebinding.</summary>
        public static bool PauseKeyPressed()
        {
            InputBindings.Ensure();
            if (InputBindings.Rebinding)
            {
                return false;
            }

            if (InputBindings.KeyPause.WasPressedThisFrame() || InputBindings.PadPause.WasPressedThisFrame())
            {
                return true;
            }

            Keyboard kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        /// <summary>Confirm for the boot menu and the stage clear report.</summary>
        public static bool ConfirmKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame
                               || kb.numpadEnterKey.wasPressedThisFrame
                               || kb.spaceKey.wasPressedThisFrame))
            {
                return true;
            }

            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                Gamepad pad = Gamepad.all[i];
                if (pad != null && pad.added
                    && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Boot menu stage pick: 1, 2 or 3, zero when no stage key was pressed.</summary>
        public static int LevelSelectKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return 0;
            }

            if (kb.digit1Key.wasPressedThisFrame)
            {
                return 1;
            }

            if (kb.digit2Key.wasPressedThisFrame)
            {
                return 2;
            }

            return kb.digit3Key.wasPressedThisFrame ? 3 : 0;
        }

        /// <summary>Boot menu / stage select: -1 up, +1 down, 0 nothing. Reads keys and d-pads.</summary>
        public static int MenuAxisPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                {
                    return -1;
                }

                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                {
                    return 1;
                }
            }

            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                Gamepad pad = Gamepad.all[i];
                if (pad == null || !pad.added)
                {
                    continue;
                }

                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame)
                {
                    return -1;
                }

                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame)
                {
                    return 1;
                }
            }

            return 0;
        }

        /// <summary>Settings rows: -1 left, +1 right, 0 nothing. Keys, d-pad and left stick.</summary>
        public static int ValueAxisPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                {
                    return -1;
                }

                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                {
                    return 1;
                }
            }

            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                Gamepad pad = Gamepad.all[i];
                if (pad == null || !pad.added)
                {
                    continue;
                }

                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame)
                {
                    return -1;
                }

                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame)
                {
                    return 1;
                }
            }

            return 0;
        }

        /// <summary>Back one menu level / leave the clear report.</summary>
        public static bool BackKeyPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
            {
                return true;
            }

            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                Gamepad pad = Gamepad.all[i];
                if (pad != null && pad.added && pad.buttonEast.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        Vector2 LegacyMouseAim(Vector2 playerPos)
        {
            if (Cam == null)
            {
                return Vector2.zero;
            }

            Vector3 screen = Input.mousePosition;
            Vector3 world = Cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -Cam.transform.position.z));
            Vector2 origin = playerPos + new Vector2(0f, SimConst.PlayerSize.y * 0.62f);
            Vector2 dir = new Vector2(world.x, world.y) - origin;
            if (dir.sqrMagnitude < 0.09f)
            {
                return Vector2.zero;
            }

            return dir;
        }

        InputSnapshot SampleLegacy(Vector2 playerPos)
        {
            InputSnapshot s = InputSnapshot.Neutral;
            float x = 0f;
            bool arrows = Kind == InputDeviceKind.KeyboardArrows;

            if (arrows)
            {
                if (Input.GetKey(KeyCode.LeftArrow))
                {
                    x -= 1f;
                }

                if (Input.GetKey(KeyCode.RightArrow))
                {
                    x += 1f;
                }

                s.MoveX = x;
                s.JumpHeld = Input.GetKey(KeyCode.RightShift);
                s.JumpPressed = Input.GetKeyDown(KeyCode.RightShift);
                s.DashPressed = Input.GetKeyDown(KeyCode.RightControl);
                s.RollPressed = Input.GetKeyDown(KeyCode.Slash);
                s.FireHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
                s.FirePressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

                if (Input.GetKeyDown(KeyCode.Keypad1))
                {
                    s.SwitchSlot = 0;
                }
                else if (Input.GetKeyDown(KeyCode.Keypad2))
                {
                    s.SwitchSlot = 1;
                }
                else if (Input.GetKeyDown(KeyCode.Keypad3))
                {
                    s.SwitchSlot = 2;
                }

                s.ReloadPressed = Input.GetKeyDown(KeyCode.Keypad0);
                s.MolotovPressed = Input.GetKeyDown(KeyCode.KeypadPeriod);

                float ay = 0f;
                if (Input.GetKey(KeyCode.UpArrow))
                {
                    ay += 1f;
                }

                if (Input.GetKey(KeyCode.DownArrow))
                {
                    ay -= 1f;
                }

                if (Mathf.Abs(x) + Mathf.Abs(ay) > 0.01f)
                {
                    lastAim = new Vector2(x, ay);
                }
            }
            else
            {
                if (Input.GetKey(KeyCode.A))
                {
                    x -= 1f;
                }

                if (Input.GetKey(KeyCode.D))
                {
                    x += 1f;
                }

                s.MoveX = x;
                s.JumpHeld = Input.GetKey(KeyCode.Space);
                s.JumpPressed = Input.GetKeyDown(KeyCode.Space);
                s.DashPressed = Input.GetKeyDown(KeyCode.LeftShift);
                s.RollPressed = Input.GetKeyDown(KeyCode.LeftControl);
                s.FireHeld = Input.GetMouseButton(0) || Input.GetKey(KeyCode.J);
                s.FirePressed = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J);

                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    s.SwitchSlot = 0;
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    s.SwitchSlot = 1;
                }
                else if (Input.GetKeyDown(KeyCode.Alpha3))
                {
                    s.SwitchSlot = 2;
                }

                if (Input.GetKeyDown(KeyCode.Q))
                {
                    s.CycleWeapon = -1;
                }
                else if (Input.GetKeyDown(KeyCode.E))
                {
                    s.CycleWeapon = 1;
                }

                s.ReloadPressed = Input.GetKeyDown(KeyCode.R);
                s.MolotovPressed = Input.GetKeyDown(KeyCode.G);

                Vector2 aim = LegacyMouseAim(playerPos);
                if (aim.sqrMagnitude > 0.0001f)
                {
                    lastAim = aim;
                }
            }

            s.Aim = SimConst.Snap8(lastAim);
            return s;
        }

        public static int GamepadCount
        {
            get { return 0; }
        }

        public static bool GamepadJoinPressed(int index)
        {
            return false;
        }

        public static bool JoinKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.F2);
        }

        public static bool HelpKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.F1);
        }

        public static bool ArtQualityKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.F3);
        }

        public static bool HurtTestKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.F4);
        }

        public static bool PauseKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.Escape);
        }

        public static bool ConfirmKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.Return)
                   || Input.GetKeyDown(KeyCode.KeypadEnter)
                   || Input.GetKeyDown(KeyCode.Space)
                   || Input.GetKeyDown(KeyCode.JoystickButton0)
                   || Input.GetKeyDown(KeyCode.JoystickButton7);
        }

        public static int LevelSelectKeyPressed()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                return 1;
            }

            if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                return 2;
            }

            return Input.GetKeyDown(KeyCode.Alpha3) ? 3 : 0;
        }

        public static int MenuAxisPressed()
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)
                || Input.GetKeyDown(KeyCode.JoystickButton4))
            {
                return -1;
            }

            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)
                || Input.GetKeyDown(KeyCode.JoystickButton5))
            {
                return 1;
            }

            return 0;
        }

        public static int ValueAxisPressed()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                return -1;
            }

            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                return 1;
            }

            return 0;
        }

        public static bool BackKeyPressed()
        {
            return Input.GetKeyDown(KeyCode.Escape)
                   || Input.GetKeyDown(KeyCode.Backspace)
                   || Input.GetKeyDown(KeyCode.JoystickButton1);
        }
#else
        public static int GamepadCount
        {
            get { return 0; }
        }

        public static bool GamepadJoinPressed(int index)
        {
            return false;
        }

        public static bool JoinKeyPressed()
        {
            return false;
        }

        public static bool HelpKeyPressed()
        {
            return false;
        }

        public static bool ArtQualityKeyPressed()
        {
            return false;
        }

        public static bool HurtTestKeyPressed()
        {
            return false;
        }

        public static bool PauseKeyPressed()
        {
            return false;
        }

        public static bool ConfirmKeyPressed()
        {
            return false;
        }

        public static int LevelSelectKeyPressed()
        {
            return 0;
        }

        public static int MenuAxisPressed()
        {
            return 0;
        }

        public static int ValueAxisPressed()
        {
            return 0;
        }

        public static bool BackKeyPressed()
        {
            return false;
        }
#endif
    }
}
