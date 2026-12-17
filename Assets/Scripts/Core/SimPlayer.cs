using UnityEngine;

namespace M0.Sim
{
    public struct WeaponSlot
    {
        public WeaponDef Def;
        public int Mag;
        public int Reserve;
    }

    /// <summary>
    /// Pure kinematic player state and 60 Hz movement step. Nothing in here touches MonoBehaviours,
    /// the transform hierarchy or the renderer, which keeps simulation and presentation separate.
    /// Y axis points up, Pos is the centre of the character's feet.
    ///
    /// M2 adds the three gun slots with independent ammo, the molotov count, the downed / revive
    /// state used by local co-op, and the hurt invulnerability window so a swarm cannot drain a
    /// player in a single tick.
    /// </summary>
    public sealed class SimPlayer
    {
        public readonly int Index;
        public readonly Vector2 Size = SimConst.PlayerSize;
        public readonly WeaponSlot[] Slots = new WeaponSlot[3];

        public Vector2 Pos;
        public Vector2 PrevPos;
        public Vector2 Vel;
        public Vector2 Spawn;

        public int Facing = 1;
        public Vector2 Aim = Vector2.right;

        public float Hp = 100f;
        public float MaxHp = 100f;
        public float HurtFlash;
        public float InvulnT;

        public bool OnGround;

        /// <summary>Feet of the last frame that was actually standing on a solid surface.</summary>
        public Vector2 LastGrounded;

        /// <summary>True when the current death came from leaving the level, false for damage.</summary>
        public bool DiedFromFall;
        public bool JumpHeld;
        public float Coyote;
        public float JumpBuffer;
        public float DashT;
        public float DashCd;
        public float RollT;
        public float RollCd;
        public float FireCd;
        public float MuzzleT;
        public float LandT;
        public float WalkPhase;
        public int AirJumpsLeft;
        public int AirDashesLeft;
        public int ShotsFired;

        public int SlotIndex;
        public float SwitchT;
        public float ReloadT;
        public int Molotovs = 2;
        public float MolotovCd;
        /// <summary>Presentation-only throw pose timer (0.30 s); gameplay timing is untouched.</summary>
        public float MolotovPoseT;

        public bool Downed;
        public bool Dead;
        public float DownT;
        public float ReviveProgress;
        public float DeadT;
        public int Deaths;

        public SimPlayer(int index, Vector2 spawn)
        {
            Index = index;
            Spawn = spawn;
            Pos = spawn;
            PrevPos = spawn;
            LastGrounded = spawn;
            Facing = 1;

            for (int i = 0; i < Slots.Length; i++)
            {
                WeaponSlot slot = new WeaponSlot();
                slot.Def = WeaponTable.All[i];
                slot.Mag = slot.Def.MagSize;
                slot.Reserve = slot.Def.ReserveMax;
                Slots[i] = slot;
            }
        }

        public bool Rolling { get { return RollT > 0f; } }
        public bool Dashing { get { return DashT > 0f; } }        public bool Invulnerable { get { return RollT > 0f || InvulnT > 0f || Downed; } }
        public bool Active { get { return !Downed && !Dead && Hp > 0f; } }
        public float RollProgress { get { return Mathf.Clamp01(1f - RollT / SimConst.RollTime); } }
        public float DashCooldownRatio { get { return SimConst.DashCooldown <= 0f ? 0f : Mathf.Clamp01(DashCd / SimConst.DashCooldown); } }
        public WeaponDef CurrentWeapon { get { return WeaponTable.BySlot(SlotIndex); } }
        public Rect Rect { get { return new Rect(Pos.x - Size.x * 0.5f, Pos.y, Size.x, Size.y); } }
        public int Mag { get { return Slots[SlotIndex].Mag; } }
        public int Reserve { get { return Slots[SlotIndex].Reserve; } }
        public float ReloadRatio
        {
            get
            {
                float total = Slots[SlotIndex].Def.ReloadTime;
                return total <= 0f ? 0f : Mathf.Clamp01(1f - ReloadT / total);
            }
        }

        public void Respawn()
        {
            Pos = Spawn;
            PrevPos = Spawn;
            Vel = Vector2.zero;
            Hp = MaxHp;
            HurtFlash = 0f;
            InvulnT = 0f;
            Downed = false;
            Dead = false;
            DownT = 0f;
            ReviveProgress = 0f;
            DeadT = 0f;
            OnGround = false;
            DashT = 0f;
            RollT = 0f;
            FireCd = 0f;
            JumpBuffer = 0f;
            Coyote = 0f;
            ReloadT = 0f;
            SwitchT = 0f;
            MolotovPoseT = 0f;
            AirJumpsLeft = 1;
            AirDashesLeft = 1;
        }

        /// <summary>Player damage hook. The HUD reads HurtFlash to run the radial hurt rays.</summary>
        public bool ApplyDamage(float amount)
        {
            if (Invulnerable || !Active)
            {
                return false;
            }

            Hp = Mathf.Max(0f, Hp - amount);
            HurtFlash = FxConst.HurtRayTime;
            InvulnT = SimConst.HurtInvuln;
            return Hp <= 0f;
        }

        public void EnterDowned()
        {
            Downed = true;
            DownT = 0f;
            ReviveProgress = 0f;
            Vel = Vector2.zero;
            ReloadT = 0f;
            SwitchT = 0f;
        }

        public void ReviveFromDowned(float hp)
        {
            Downed = false;
            DownT = 0f;
            ReviveProgress = 0f;
            Hp = Mathf.Max(1f, hp);
            InvulnT = 1f;
        }

        public void EnterDeath(bool fromFall = false)
        {
            Downed = false;
            Dead = true;
            DeadT = 0f;
            Hp = 0f;
            Vel = Vector2.zero;
            ReloadT = 0f;
            SwitchT = 0f;
            ReviveProgress = 0f;
            DiedFromFall = fromFall;
            Deaths++;
        }

        /// <summary>Checkpoint respawn: full health, one magazine and 30 % reserve back per slot.</summary>
        public void FinishRespawn(Vector2 at, bool fullHeal)
        {
            Pos = at;
            PrevPos = at;
            LastGrounded = at;
            Vel = Vector2.zero;
            Hp = fullHeal ? MaxHp : MaxHp * 0.6f;
            HurtFlash = 0f;
            InvulnT = 1.2f;
            Downed = false;
            Dead = false;
            DownT = 0f;
            DeadT = 0f;
            ReviveProgress = 0f;
            OnGround = false;
            DashT = 0f;
            RollT = 0f;
            FireCd = 0f;
            JumpBuffer = 0f;
            Coyote = 0f;
            ReloadT = 0f;
            SwitchT = 0f;
            AirJumpsLeft = 1;
            AirDashesLeft = 1;
            MolotovCd = 0f;

            for (int i = 0; i < Slots.Length; i++)
            {
                WeaponSlot slot = Slots[i];
                slot.Mag = slot.Def.MagSize;
                slot.Reserve = Mathf.Min(slot.Def.ReserveMax, slot.Reserve + slot.Def.ReserveMax * 3 / 10);
                Slots[i] = slot;
            }
        }

        /// <summary>Checkpoint pick up: heal and top up ammo without moving the player.</summary>
        public void Resupply()
        {
            Hp = Mathf.Min(MaxHp, Hp + MaxHp * SimConst.CheckpointHeal);
            for (int i = 0; i < Slots.Length; i++)
            {
                WeaponSlot slot = Slots[i];
                slot.Mag = slot.Def.MagSize;
                slot.Reserve = Mathf.Min(slot.Def.ReserveMax, slot.Reserve + slot.Def.ReserveMax * 2 / 5);
                Slots[i] = slot;
            }

            Molotovs = Mathf.Min(WeaponTable.MolotovMax, Molotovs + 1);
        }

        public bool CanTakeAmmo
        {
            get
            {
                for (int i = 0; i < Slots.Length; i++)
                {
                    if (Slots[i].Reserve < Slots[i].Def.ReserveMax)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool CanTakeMolotov
        {
            get { return Molotovs < WeaponTable.MolotovMax; }
        }

        /// <summary>Adds a fraction of each gun's reserve maximum, clamped by the carry cap.</summary>
        public int GiveAmmo(float fraction)
        {
            int gained = 0;
            for (int i = 0; i < Slots.Length; i++)
            {
                WeaponSlot slot = Slots[i];
                int amount = Mathf.Max(1, Mathf.CeilToInt(slot.Def.ReserveMax * fraction));
                int next = Mathf.Min(slot.Def.ReserveMax, slot.Reserve + amount);
                gained += next - slot.Reserve;
                slot.Reserve = next;
                Slots[i] = slot;
            }

            return gained;
        }

        public bool GiveMolotov()
        {
            if (Molotovs >= WeaponTable.MolotovMax)
            {
                return false;
            }

            Molotovs++;
            return true;
        }

        public void SelectSlot(int index)
        {
            if (index < 0 || index >= Slots.Length || index == SlotIndex)
            {
                return;
            }

            SlotIndex = index;
            SwitchT = 0.18f;
            ReloadT = 0f;
        }

        public void StartReload()
        {
            WeaponSlot slot = Slots[SlotIndex];
            if (ReloadT > 0f || slot.Mag >= slot.Def.MagSize || slot.Reserve <= 0)
            {
                return;
            }

            ReloadT = slot.Def.ReloadTime;
        }

        public void Tick(float dt, InputSnapshot input, SimWorld world)
        {
            PrevPos = Pos;
            HurtFlash = Mathf.Max(0f, HurtFlash - dt);
            InvulnT = Mathf.Max(0f, InvulnT - dt);

            if (Downed)
            {
                DownT += dt;
                Vel = Vector2.zero;
                return;
            }

            if (Dead || Hp <= 0f)
            {
                Vel.x = 0f;
                return;
            }

            DashCd = Mathf.Max(0f, DashCd - dt);
            RollCd = Mathf.Max(0f, RollCd - dt);
            FireCd = Mathf.Max(0f, FireCd - dt);
            MuzzleT = Mathf.Max(0f, MuzzleT - dt);
            LandT = Mathf.Max(0f, LandT - dt);
            SwitchT = Mathf.Max(0f, SwitchT - dt);
            MolotovCd = Mathf.Max(0f, MolotovCd - dt);
            MolotovPoseT = Mathf.Max(0f, MolotovPoseT - dt);

            if (ReloadT > 0f)
            {
                ReloadT = Mathf.Max(0f, ReloadT - dt);
                if (ReloadT <= 0f)
                {
                    FinishReload();
                }
            }

            JumpHeld = input.JumpHeld;
            if (input.JumpPressed)
            {
                JumpBuffer = SimConst.JumpBufferTime;
            }
            else
            {
                JumpBuffer = Mathf.Max(0f, JumpBuffer - dt);
            }

            // 8-way aim, facing follows the aim unless the player aims straight up/down.
            Vector2 aimInput = input.Aim;
            if (aimInput.sqrMagnitude < 0.04f)
            {
                aimInput = new Vector2(Facing, 0f);
            }

            // Mouse aim is continuous; only digital/stick input uses the 8-way wheel. The view still
            // picks its 8 authored torso frames from the angle (PlayerView.AimDir).
            Aim = input.SnapAim ? SimConst.Snap8(aimInput) : aimInput.normalized;
            // Facing only follows the aim when the aim is clearly horizontal. A near-vertical aim
            // used to flip the character every frame the pointer crossed the axis, which mirrored
            // the standing sprite (and swung the -90 deg death pose between +90 and -90).
            if (Mathf.Abs(Aim.x) > 0.2f)
            {
                Facing = Aim.x > 0f ? 1 : -1;
            }
            else if (Mathf.Abs(input.MoveX) > 0.2f)
            {
                Facing = input.MoveX > 0f ? 1 : -1;
            }

            bool wasGrounded = OnGround;

            if (input.RollPressed && RollCd <= 0f && RollT <= 0f && DashT <= 0f && OnGround)
            {
                RollT = SimConst.RollTime;
                RollCd = SimConst.RollTime + SimConst.RollCooldown;
                Vel = new Vector2(Facing * SimConst.RollSpeed, 0f);
            }

            if (input.DashPressed && DashCd <= 0f && DashT <= 0f && RollT <= 0f && (OnGround || AirDashesLeft > 0))
            {
                DashT = SimConst.DashTime;
                DashCd = SimConst.DashCooldown;
                if (!OnGround)
                {
                    AirDashesLeft = Mathf.Max(0, AirDashesLeft - 1);
                }

                Vel = new Vector2(Facing * SimConst.DashSpeed, 0f);
            }

            bool dashEnded = false;
            if (RollT > 0f)
            {
                RollT = Mathf.Max(0f, RollT - dt);
                Vel.x = Facing * SimConst.RollSpeed;

                // Keep gravity active so a roll off a ledge still falls.
                Vel.y -= SimConst.Gravity * (Vel.y < 0f ? SimConst.FallGravityScale : 1f) * dt;
                if (Vel.y < -SimConst.MaxFall)
                {
                    Vel.y = -SimConst.MaxFall;
                }
            }
            else if (DashT > 0f)
            {
                DashT = Mathf.Max(0f, DashT - dt);
                Vel.x = Facing * SimConst.DashSpeed;
                Vel.y = 0f;
                dashEnded = DashT <= 0f;
            }
            else
            {
                if (JumpBuffer > 0f)
                {
                    if (OnGround || Coyote > 0f)
                    {
                        Vel.y = SimConst.JumpSpeed + SimConst.JumpImpulseBoost;
                        OnGround = false;
                        Coyote = 0f;
                        JumpBuffer = 0f;
                        AirJumpsLeft = 1;
                    }
                    else if (AirJumpsLeft > 0)
                    {
                        Vel.y = SimConst.JumpSpeed * SimConst.DoubleJumpScale + SimConst.JumpImpulseBoost;
                        AirJumpsLeft--;
                        JumpBuffer = 0f;
                    }
                }

                float target = Mathf.Clamp(input.MoveX, -1f, 1f) * SimConst.MoveSpeed;
                float accel = OnGround
                    ? (Mathf.Abs(input.MoveX) > 0.05f ? SimConst.GroundAccel : SimConst.GroundDecel)
                    : SimConst.AirAccel;
                Vel.x = Mathf.MoveTowards(Vel.x, target, accel * dt);

                float gravity = SimConst.Gravity * (Vel.y < 0f ? SimConst.FallGravityScale : 1f);
                Vel.y -= gravity * dt;
                if (Vel.y < -SimConst.MaxFall)
                {
                    Vel.y = -SimConst.MaxFall;
                }
            }

            float dx = Vel.x * dt;
            float dy = Vel.y * dt;

            if (world.Collision.MoveX(ref Pos, Size, dx))
            {
                Vel.x = 0f;
            }

            // Leave a dash at run speed instead of letting the dash velocity slide on.
            if (dashEnded)
            {
                Vel.x = Facing * SimConst.MoveSpeed;
            }

            bool downHit;
            if (world.Collision.MoveY(ref Pos, Size, dy, out downHit))
            {
                Vel.y = 0f;
            }

            OnGround = Vel.y <= 0.001f && (downHit || world.Collision.IsGrounded(Pos, Size));
            if (OnGround)
            {
                LastGrounded = Pos;
                if (!wasGrounded)
                {
                    LandT = 0.12f;
                }

                if (Vel.y < 0f)
                {
                    Vel.y = 0f;
                }

                Coyote = SimConst.CoyoteTime;
                AirJumpsLeft = 1;
                AirDashesLeft = 1;
            }
            else
            {
                Coyote = Mathf.Max(0f, Coyote - dt);
            }

            Pos.x = Mathf.Clamp(Pos.x, world.Bounds.xMin + Size.x * 0.5f, world.Bounds.xMax - Size.x * 0.5f);

            if (OnGround && Mathf.Abs(Vel.x) > 0.4f)
            {
                WalkPhase += dt * (6f + Mathf.Abs(Vel.x) / SimConst.MoveSpeed * 5f);
            }

            if (Pos.y < world.Bounds.yMin - 3f)
            {
                world.OnPlayerFell(this);
                return;
            }

            TickWeapons(dt, input, world);
        }

        void TickWeapons(float dt, InputSnapshot input, SimWorld world)
        {
            if (input.SwitchSlot >= 0)
            {
                SelectSlot(input.SwitchSlot);
            }

            if (input.CycleWeapon != 0)
            {
                SelectSlot((SlotIndex + input.CycleWeapon + Slots.Length) % Slots.Length);
            }

            if (input.ReloadPressed)
            {
                float before = ReloadT;
                StartReload();
                if (ReloadT > before)
                {
                    world.EmitSfx(SfxId.Reload, Pos, 0.35f);
                }
            }

            if (input.MolotovPressed && Molotovs > 0 && MolotovCd <= 0f)
            {
                Molotovs--;
                MolotovCd = WeaponTable.MolotovCooldown;
                MolotovPoseT = 0.30f;
                world.ThrowMolotov(this);
            }

            if (SwitchT > 0f || ReloadT > 0f || RollT > 0f)
            {
                return;
            }

            WeaponDef def = CurrentWeapon;
            bool wantFire = input.FirePressed || (def.Auto && input.FireHeld);
            if (!wantFire || FireCd > 0f)
            {
                return;
            }

            if (Slots[SlotIndex].Mag <= 0)
            {
                if (input.FirePressed)
                {
                    world.EmitSfx(SfxId.DryFire, Pos, 0.4f);
                    StartReload();
                }

                return;
            }

            FireCd = def.Interval;
            MuzzleT = 0.06f;
            ShotsFired++;

            WeaponSlot slot = Slots[SlotIndex];
            slot.Mag = Mathf.Max(0, slot.Mag - 1);
            Slots[SlotIndex] = slot;

            int tracersBefore = world.Tracers.Count;
            world.SpawnShot(this, def);
            // One line per shot: answers "did one click fire once, and how many lines came out".
            Debug.Log("[M12] fire: " + def.Name + "  pellets=" + def.Pellets + "  spread=" + def.SpreadDeg
                      + "  aim=" + Aim.x.ToString("0.00") + "," + Aim.y.ToString("0.00")
                      + "  mag=" + slot.Mag + "  tracers+=" + (world.Tracers.Count - tracersBefore)
                      + "  bullets=" + world.Bullets.Count);

            if (slot.Mag <= 0)
            {
                StartReload();
            }
        }

        void FinishReload()
        {
            WeaponSlot slot = Slots[SlotIndex];
            int need = slot.Def.MagSize - slot.Mag;
            int take = Mathf.Min(need, slot.Reserve);
            slot.Mag += take;
            slot.Reserve -= take;
            Slots[SlotIndex] = slot;
        }
    }
}
