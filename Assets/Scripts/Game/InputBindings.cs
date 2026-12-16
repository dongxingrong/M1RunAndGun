#if ENABLE_INPUT_SYSTEM
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace M0.Game
{
    public enum BindingProfile
    {
        Keyboard = 0,
        Gamepad = 1
    }

    /// <summary>One row in the pause menu binding list.</summary>
    public sealed class RebindEntry
    {
        public string Label;
        public BindingProfile Profile;
        public InputAction Action;
        public int BindingIndex;

        public string Current
        {
            get
            {
                if (Action == null)
                {
                    return "-";
                }

                string value = Action.GetBindingDisplayString(BindingIndex);
                return string.IsNullOrEmpty(value) ? "-" : value.ToUpperInvariant();
            }
        }
    }

    /// <summary>
    /// Runtime Input System action maps for the rebindable half of the controls (P1 keyboard/mouse
    /// and the co-op gamepad). Overrides are saved per map in PlayerPrefs, so a rebind survives a
    /// restart without shipping an .inputactions asset.
    /// </summary>
    public static class InputBindings
    {
        const string KeyboardKey = "M3.binds.keyboard";
        const string GamepadKey = "M3.binds.gamepad";

        public static InputActionMap KeyboardMap { get; private set; }
        public static InputActionMap GamepadMap { get; private set; }

        public static InputAction KeyMove, KeyJump, KeyDash, KeyRoll, KeyFire, KeyReload, KeyMolotov;
        public static InputAction KeySlot1, KeySlot2, KeySlot3, KeyPrev, KeyNext, KeyPause;
        public static InputAction PadMove, PadAim, PadJump, PadDash, PadRoll, PadFire, PadReload, PadMolotov;
        public static InputAction PadPrev, PadNext, PadPause;

        public static readonly List<RebindEntry> Entries = new List<RebindEntry>();

        static bool initialized;
        static InputActionRebindingExtensions.RebindingOperation rebind;

        public static bool Rebinding { get { return rebind != null; } }

        public static void Ensure()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            BuildKeyboard();
            BuildGamepad();
            LoadOverrides();
            BuildEntries();
            KeyboardMap.Enable();
            GamepadMap.Enable();
        }

        static void BuildKeyboard()
        {
            KeyboardMap = new InputActionMap("M3_Keyboard");

            KeyMove = KeyboardMap.AddAction("Move", InputActionType.Value);
            KeyMove.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");

            KeyJump = KeyboardMap.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            KeyDash = KeyboardMap.AddAction("Dash", InputActionType.Button, "<Keyboard>/leftShift");
            KeyRoll = KeyboardMap.AddAction("Roll", InputActionType.Button, "<Keyboard>/leftCtrl");
            KeyFire = KeyboardMap.AddAction("Fire", InputActionType.Button, "<Mouse>/leftButton");
            KeyFire.AddBinding("<Keyboard>/j");
            KeyReload = KeyboardMap.AddAction("Reload", InputActionType.Button, "<Keyboard>/r");
            KeyMolotov = KeyboardMap.AddAction("Molotov", InputActionType.Button, "<Keyboard>/g");
            KeySlot1 = KeyboardMap.AddAction("Slot1", InputActionType.Button, "<Keyboard>/1");
            KeySlot2 = KeyboardMap.AddAction("Slot2", InputActionType.Button, "<Keyboard>/2");
            KeySlot3 = KeyboardMap.AddAction("Slot3", InputActionType.Button, "<Keyboard>/3");
            KeyPrev = KeyboardMap.AddAction("WeaponPrev", InputActionType.Button, "<Keyboard>/q");
            KeyNext = KeyboardMap.AddAction("WeaponNext", InputActionType.Button, "<Keyboard>/e");
            KeyPause = KeyboardMap.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
        }

        static void BuildGamepad()
        {
            GamepadMap = new InputActionMap("M3_Gamepad");

            PadMove = GamepadMap.AddAction("Move", InputActionType.Value, "<Gamepad>/leftStick/x");
            PadAim = GamepadMap.AddAction("Aim", InputActionType.Value, "<Gamepad>/rightStick");
            PadJump = GamepadMap.AddAction("Jump", InputActionType.Button, "<Gamepad>/buttonSouth");
            PadDash = GamepadMap.AddAction("Dash", InputActionType.Button, "<Gamepad>/buttonEast");
            PadRoll = GamepadMap.AddAction("Roll", InputActionType.Button, "<Gamepad>/buttonWest");
            PadFire = GamepadMap.AddAction("Fire", InputActionType.Button, "<Gamepad>/rightTrigger");
            PadReload = GamepadMap.AddAction("Reload", InputActionType.Button, "<Gamepad>/dpad/down");
            PadMolotov = GamepadMap.AddAction("Molotov", InputActionType.Button, "<Gamepad>/buttonNorth");
            PadPrev = GamepadMap.AddAction("WeaponPrev", InputActionType.Button, "<Gamepad>/leftShoulder");
            PadNext = GamepadMap.AddAction("WeaponNext", InputActionType.Button, "<Gamepad>/rightShoulder");
            PadPause = GamepadMap.AddAction("Pause", InputActionType.Button, "<Gamepad>/start");
        }

        static void BuildEntries()
        {
            Add("MOVE LEFT", BindingProfile.Keyboard, KeyMove, 1);
            Add("MOVE RIGHT", BindingProfile.Keyboard, KeyMove, 2);
            Add("JUMP", BindingProfile.Keyboard, KeyJump, 0);
            Add("DASH", BindingProfile.Keyboard, KeyDash, 0);
            Add("ROLL", BindingProfile.Keyboard, KeyRoll, 0);
            Add("FIRE", BindingProfile.Keyboard, KeyFire, 0);
            Add("RELOAD", BindingProfile.Keyboard, KeyReload, 0);
            Add("MOLOTOV", BindingProfile.Keyboard, KeyMolotov, 0);
            Add("SLOT 1", BindingProfile.Keyboard, KeySlot1, 0);
            Add("SLOT 2", BindingProfile.Keyboard, KeySlot2, 0);
            Add("SLOT 3", BindingProfile.Keyboard, KeySlot3, 0);
            Add("WEAPON PREV", BindingProfile.Keyboard, KeyPrev, 0);
            Add("WEAPON NEXT", BindingProfile.Keyboard, KeyNext, 0);

            Add("JUMP", BindingProfile.Gamepad, PadJump, 0);
            Add("DASH", BindingProfile.Gamepad, PadDash, 0);
            Add("ROLL", BindingProfile.Gamepad, PadRoll, 0);
            Add("FIRE", BindingProfile.Gamepad, PadFire, 0);
            Add("RELOAD", BindingProfile.Gamepad, PadReload, 0);
            Add("MOLOTOV", BindingProfile.Gamepad, PadMolotov, 0);
            Add("WEAPON PREV", BindingProfile.Gamepad, PadPrev, 0);
            Add("WEAPON NEXT", BindingProfile.Gamepad, PadNext, 0);
        }

        static void Add(string label, BindingProfile profile, InputAction action, int binding)
        {
            Entries.Add(new RebindEntry
            {
                Label = label,
                Profile = profile,
                Action = action,
                BindingIndex = binding
            });
        }

        public static void StartRebind(RebindEntry entry)
        {
            Ensure();
            if (entry == null || entry.Action == null || rebind != null)
            {
                return;
            }

            entry.Action.Disable();
            rebind = entry.Action.PerformInteractiveRebinding(entry.BindingIndex)
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.15f)
                .OnComplete(op => FinishRebind(entry))
                .OnCancel(op => CancelRebindInternal(entry));
            rebind.Start();
        }

        static void FinishRebind(RebindEntry entry)
        {
            if (rebind != null)
            {
                rebind.Dispose();
                rebind = null;
            }

            if (entry != null && entry.Action != null && entry.Action.actionMap != null)
            {
                entry.Action.Enable();
                SaveOverrides(entry.Profile);
            }
        }

        public static void CancelRebind()
        {
            CancelRebindInternal(null);
        }

        static void CancelRebindInternal(RebindEntry entry)
        {
            if (rebind != null)
            {
                rebind.Dispose();
                rebind = null;
            }

            if (entry != null && entry.Action != null)
            {
                entry.Action.Enable();
            }
            else
            {
                KeyboardMap.Enable();
                GamepadMap.Enable();
            }
        }

        public static void ResetOverrides()
        {
            Ensure();
            KeyboardMap.RemoveAllBindingOverrides();
            GamepadMap.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(KeyboardKey);
            PlayerPrefs.DeleteKey(GamepadKey);
            PlayerPrefs.Save();
        }

        static void LoadOverrides()
        {
            string keyboard = PlayerPrefs.GetString(KeyboardKey, string.Empty);
            if (!string.IsNullOrEmpty(keyboard))
            {
                KeyboardMap.LoadBindingOverridesFromJson(keyboard);
            }

            string gamepad = PlayerPrefs.GetString(GamepadKey, string.Empty);
            if (!string.IsNullOrEmpty(gamepad))
            {
                GamepadMap.LoadBindingOverridesFromJson(gamepad);
            }
        }

        static void SaveOverrides(BindingProfile profile)
        {
            if (profile == BindingProfile.Keyboard)
            {
                PlayerPrefs.SetString(KeyboardKey, KeyboardMap.SaveBindingOverridesAsJson());
            }
            else
            {
                PlayerPrefs.SetString(GamepadKey, GamepadMap.SaveBindingOverridesAsJson());
            }

            PlayerPrefs.Save();
        }
    }
}
#endif
