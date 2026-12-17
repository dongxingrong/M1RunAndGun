using UnityEngine;

namespace M0.Sim
{
    /// <summary>Input sampled once per rendered frame, consumed by the 60 Hz simulation.</summary>
    public struct InputSnapshot
    {
        public float MoveX;
        public bool JumpHeld;
        public bool JumpPressed;
        public bool DashPressed;
        public bool RollPressed;
        public bool FireHeld;
        public bool FirePressed;

        /// <summary>-1 means "no direct slot request", 0..2 selects a gun slot.</summary>
        public int SwitchSlot;
        /// <summary>-1 previous, 1 next, 0 untouched.</summary>
        public int CycleWeapon;
        public bool ReloadPressed;
        public bool MolotovPressed;
        public Vector2 Aim;

        /// <summary>
        /// True for digital/stick aim (gamepad, arrow keys) where the 8-way wheel is wanted.
        /// Mouse aim stays continuous so bullets follow the cursor exactly.
        /// </summary>
        public bool SnapAim;

        public static InputSnapshot Neutral
        {
            get
            {
                InputSnapshot s = default(InputSnapshot);
                s.Aim = Vector2.right;
                s.SwitchSlot = -1;
                return s;
            }
        }
    }
}
