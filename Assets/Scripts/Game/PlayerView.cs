using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Presentation for the player. When ArtQuality supplies frames the character is a single
    /// 320x320 sprite with the spec pivot, otherwise the procedural quad figure keeps running as the
    /// fallback and proportion ruler. The sprite object is never scaled: size comes from PPU 4 only.
    /// </summary>
    public sealed class PlayerView : MonoBehaviour
    {
        const int BaseOrder = 2000;
        const float VisualHeight = 64f;
        const float MolotovPose = 0.30f;
        const float MolotovWindUp = 0.10f;

        SimPlayer model;

        /// <summary>Simulation owner of this view; the HUD diagnostic compares it to GameRoot's player.</summary>
        public SimPlayer Model { get { return model; } }
        Color accent;

        GameObject spriteRoot;
        SpriteRenderer frame;
        SpriteRenderer marker;
        SpriteRenderer gunSprite;
        Transform gunPivot;
        SpriteRenderer bottleSprite;
        Transform offHand;

        GameObject quadRoot;
        Transform rig;
        Transform legL;
        Transform legR;
        Transform scarf;
        SpriteRenderer bodyQuad;
        SpriteRenderer headQuad;
        SpriteRenderer outlineBody;
        SpriteRenderer outlineHead;
        SpriteRenderer scarfQuad;
        SpriteRenderer gunQuad;

        string action = "idle";
        float animTime;
        bool spriteMode;

        public void Bind(SimPlayer player, int index)
        {
            model = player;
            accent = index == 0 ? ArtSpec.Crimson : ArtSpec.Gold;
            transform.position = new Vector3(player.Pos.x, player.Pos.y, 0f);

            BuildSprites();
            BuildQuads();
        }

        void BuildSprites()
        {
            spriteRoot = new GameObject("SpriteRig");
            spriteRoot.transform.SetParent(transform, false);

            GameObject go = new GameObject("Frame");
            go.transform.SetParent(spriteRoot.transform, false);
            frame = go.AddComponent<SpriteRenderer>();
            frame.sprite = ArtLibrary.Char("player", "idle", 0);

            GameObject mark = new GameObject("P1Marker");
            mark.transform.SetParent(spriteRoot.transform, false);
            mark.transform.localPosition = new Vector3(0f, VisualHeight + 9f, 0f);
            mark.transform.localScale = new Vector3(7f, 7f, 1f);
            marker = mark.AddComponent<SpriteRenderer>();
            marker.sprite = ArtDraw.Disc();
            marker.color = accent;

            gunPivot = new GameObject("HandR").transform;
            gunPivot.SetParent(transform, false);
            gunPivot.localPosition = new Vector3(0f, 34f, 0f);

            GameObject gun = new GameObject("Weapon");
            gun.transform.SetParent(gunPivot, false);
            gunSprite = gun.AddComponent<SpriteRenderer>();
            gunSprite.sprite = ArtLibrary.Weapon("mp18");

            gunSprite.gameObject.SetActive(false);

            // M11: the molotov is carried in the off hand, so the throw has a readable origin.
            offHand = new GameObject("HandL").transform;
            offHand.SetParent(transform, false);
            offHand.localPosition = new Vector3(-7f, 30f, 0f);

            GameObject bottle = new GameObject("HeldMolotov");
            bottle.transform.SetParent(offHand, false);
            bottleSprite = bottle.AddComponent<SpriteRenderer>();
            bottleSprite.sprite = ArtDraw.Molotov();
            bottleSprite.sortingOrder = BaseOrder + 3;
            bottle.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            bottle.gameObject.SetActive(false);
        }

        void BuildQuads()
        {
            quadRoot = new GameObject("QuadRig");
            quadRoot.transform.SetParent(transform, false);

            rig = new GameObject("Rig").transform;
            rig.SetParent(quadRoot.transform, false);
            rig.localPosition = new Vector3(0f, 0f, 0f);

            outlineBody = SpriteFactory.CreateQuad(rig, "BodyOutline", new Vector2(30f, 36f), ArtSpec.Ink, BaseOrder + 1);
            outlineBody.transform.localPosition = new Vector3(0f, 33f, 0f);

            bodyQuad = SpriteFactory.CreateQuad(rig, "Body", new Vector2(26f, 32f), ArtSpec.PlayerBase, BaseOrder + 2);
            bodyQuad.transform.localPosition = new Vector3(0f, 33f, 0f);

            outlineHead = SpriteFactory.CreateQuad(rig, "HeadOutline", new Vector2(20f, 19f), ArtSpec.Ink, BaseOrder + 3);
            outlineHead.transform.localPosition = new Vector3(0f, 57f, 0f);

            headQuad = SpriteFactory.CreateQuad(rig, "Head", new Vector2(16f, 15f), ArtSpec.PlayerLt, BaseOrder + 4);
            headQuad.transform.localPosition = new Vector3(0f, 57f, 0f);

            scarf = SpriteFactory.CreateQuad(rig, "Scarf", new Vector2(29f, 6f), accent, BaseOrder + 5).transform;
            scarf.localPosition = new Vector3(0f, 48f, 0f);
            scarfQuad = scarf.GetComponent<SpriteRenderer>();

            legL = SpriteFactory.CreateQuad(rig, "LegL", new Vector2(8f, 18f), ArtSpec.PlayerDk, BaseOrder + 1).transform;
            legL.localPosition = new Vector3(-7f, 9f, 0f);

            legR = SpriteFactory.CreateQuad(rig, "LegR", new Vector2(8f, 18f), ArtSpec.PlayerDk, BaseOrder + 1).transform;
            legR.localPosition = new Vector3(7f, 9f, 0f);

            GameObject g = new GameObject("GunQuad");
            g.transform.SetParent(gunPivot != null ? gunPivot : rig, false);
            gunQuad = g.AddComponent<SpriteRenderer>();
            gunQuad.sprite = SpriteFactory.Unit;
            gunQuad.color = ArtSpec.Iron;
            g.transform.localScale = new Vector3(26f, 5f, 1f);
            g.transform.localPosition = new Vector3(13f, 0f, 0f);

            SpriteRenderer shadow = SpriteFactory.CreateQuad(quadRoot.transform, "Shadow", new Vector2(38f, 7f), new Color(ArtSpec.Ink.r, ArtSpec.Ink.g, ArtSpec.Ink.b, 0.28f), BaseOrder);
            shadow.transform.localPosition = new Vector3(0f, 1f, 0f);

            // M14: faint ally ring at the feet. The P1 marker above the head already carries the
            // faction colour, but at 1x a 7 u crimson dot reads like a blood pip next to the enemy
            // health bars, so the ring anchors "this is you" without touching the sprite palette,
            // the proportions or the collider. Parented to the root, not the sprite rig, so it
            // survives the sprite/quad art-quality switch.
            GameObject halo = new GameObject("AllyHalo");
            halo.transform.SetParent(transform, false);
            halo.transform.localPosition = new Vector3(0f, 2f, 0f);
            halo.transform.localScale = new Vector3(46f, 14f, 1f);
            SpriteRenderer ring = halo.AddComponent<SpriteRenderer>();
            ring.sprite = ArtDraw.Disc();
            ring.color = new Color(ArtSpec.Jade.r, ArtSpec.Jade.g, ArtSpec.Jade.b, 0.20f);
            ring.sortingOrder = BaseOrder - 1;
        }

        public void Render(float alpha, float dt)
        {
            if (model == null)
            {
                return;
            }

            Vector2 p = Vector2.Lerp(model.PrevPos, model.Pos, alpha);
            transform.position = new Vector3(p.x, p.y, 0f);

            // Rotation contract: the character root and the sprite rig are never rotated. The only
            // angle in this view belongs to the weapon pivot, and every write below is absolute, so
            // a frame can never inherit or accumulate a rotation from the previous one. Re-asserting
            // identity here also clears any rotation a scene or a previous rig left behind.
            transform.localRotation = Quaternion.identity;
            spriteRoot.transform.localRotation = Quaternion.identity;

            int order = BaseOrder - Mathf.RoundToInt(p.y * 10f);
            Sprite clip = PickFrame(dt);
            spriteMode = clip != null;
            float lean = PoseLean();

            spriteRoot.SetActive(spriteMode);
            quadRoot.SetActive(!spriteMode);

            if (spriteMode)
            {
                frame.sprite = clip;
                frame.sortingOrder = order;
                // 8-direction fire frames are generated pre-mirrored, every other clip uses flipX
                frame.flipX = !action.StartsWith("fire_d") && model.Facing < 0;
                marker.sortingOrder = order + 1;
                marker.transform.localPosition = new Vector3(0f, ArtLibrary.VisualHeight("player") + 9f, 0f);
                marker.enabled = !model.Downed && !model.Dead;
                spriteRoot.transform.localPosition = new Vector3(lean, 0f, 0f);
                RenderWeapon(order);
            }
            else
            {
                RenderQuads(order);
                rig.localPosition += new Vector3(lean, 0f, 0f);
            }

            RenderMolotov(order);
        }

        /// <summary>
        /// M11 throw silhouette: the bottle is always in the off hand, then travels from hip to
        /// shoulder during the 0.10 s wind-up. The simulation still throws on the key press; only
        /// the pose and the bottle sprite are delayed, so damage and collisions are untouched.
        /// </summary>
        void RenderMolotov(int order)
        {
            bool hidden = model.Downed || model.Dead || model.Hp <= 0f;
            float pose = model.MolotovPoseT;
            float elapsed = pose > 0f ? MolotovPose - pose : 0f;
            bool released = pose > 0f && elapsed >= MolotovWindUp;
            bool show = !hidden && (model.Molotovs > 0 || (pose > 0f && !released));

            bottleSprite.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            float side = model.Facing < 0 ? -1f : 1f;
            float x = -7f * side;
            float y = 30f;
            float angle = -12f * side;

            if (pose > 0f)
            {
                float t = Mathf.Clamp01(elapsed / MolotovWindUp);
                x = Mathf.Lerp(x, -10f * side, t);
                y = Mathf.Lerp(y, 52f, t);
                angle = Mathf.Lerp(angle, -55f * side, t);
            }

            float bob = model.OnGround && Mathf.Abs(model.Vel.x) > 12f
                ? Mathf.Sin(model.WalkPhase) * 1.2f
                : 0f;

            offHand.localPosition = new Vector3(x, y + bob, 0f);
            offHand.localRotation = Quaternion.Euler(0f, 0f, angle);
            bottleSprite.sortingOrder = order + 3;
        }

        /// <summary>Torso lean: 1.6 u back on the wind-up, 2.2 u forward on the release.</summary>
        float PoseLean()
        {
            if (model.MolotovPoseT <= 0f)
            {
                return 0f;
            }

            float side = model.Facing < 0 ? -1f : 1f;
            float elapsed = MolotovPose - model.MolotovPoseT;
            if (elapsed < MolotovWindUp)
            {
                return -1.6f * side * Mathf.Clamp01(elapsed / MolotovWindUp);
            }

            float t = Mathf.Clamp01((elapsed - MolotovWindUp) / (MolotovPose - MolotovWindUp));
            return 2.2f * side * t;
        }

        void RenderWeapon(int order)
        {
            if (model.Downed || model.Dead)
            {
                gunSprite.gameObject.SetActive(false);
                gunQuad.gameObject.SetActive(false);
                // Park the pivot: a hidden weapon must not keep the angle of the last shot.
                gunPivot.localRotation = Quaternion.identity;
                gunPivot.localPosition = new Vector3(model.Facing < 0 ? -4f : 4f, 34f, 0f);
                return;
            }

            WeaponDef def = model.CurrentWeapon;
            Sprite weapon = ArtLibrary.Weapon(def.ArtId);
            bool hasWeapon = weapon != null;
            gunSprite.gameObject.SetActive(hasWeapon);
            gunQuad.gameObject.SetActive(!hasWeapon);

            bool steepUp;
            AimGun(out steepUp);

            if (hasWeapon)
            {
                gunSprite.sprite = weapon;
                // Up aiming puts the barrel behind the head instead of through the face: the pivot
                // slides outward and the attachment drops one sorting step behind the torso.
                gunSprite.sortingOrder = steepUp ? order - 1 : order + 2;
                gunSprite.flipY = GunFlip();
            }
            else
            {
                gunQuad.color = def.Id == WeaponId.Shotgun ? ArtSpec.WoodLt : ArtSpec.Iron;
                gunQuad.transform.localScale = new Vector3(def.Id == WeaponId.Shotgun ? 30f : 24f, 5f, 1f);
                gunQuad.sortingOrder = steepUp ? order - 1 : order + 6;
            }
        }

        /// <summary>
        /// Shared hand_r placement. Horizontal aim keeps the M6 hip/shoulder grip at (4, 34);
        /// steeper aim lifts the pivot out to 14 u so the barrel clears the 64 u silhouette, and
        /// the caller puts the sprite behind the torso for the remaining overlap.
        /// </summary>
        void AimGun(out bool steepUp)
        {
            float rise = Mathf.Abs(model.Aim.y);
            float lift = Mathf.Max(0f, model.Aim.y);
            float side = model.Facing < 0 ? -1f : 1f;
            // Absolute angle, normalised to (-180, 180]. Without the wrap the value could wind past
            // a full turn and the visible barrel would snap a whole circle when the aim crosses -x.
            float angle = Mathf.Atan2(model.Aim.y, model.Aim.x) * Mathf.Rad2Deg;
            angle = Mathf.Repeat(angle + 180f, 360f) - 180f;
            gunPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            gunPivot.localPosition = new Vector3(side * (4f + 10f * rise), 34f + 6f * lift, 0f);
            steepUp = model.Aim.y > 0.35f;
        }

        bool GunFlip()
        {
            if (Mathf.Abs(model.Aim.x) > 0.01f)
            {
                return model.Aim.x < 0f;
            }

            // straight up / down: mirror so the gun body sits on the outside of the facing side
            return model.Aim.y > 0f ? model.Facing > 0 : model.Facing < 0;
        }

        Sprite PickFrame(float dt)
        {
            string next = PickAction();
            if (next != action)
            {
                action = next;
                animTime = 0f;
            }
            else
            {
                animTime += dt;
            }

            int count = ArtLibrary.FrameCount("player", action);
            if (count <= 0)
            {
                return null;
            }

            float fps = ArtLibrary.ClipFps("player", action);
            int index = Mathf.FloorToInt(animTime * fps);
            if (ArtLibrary.ClipLoops("player", action))
            {
                index %= count;
            }
            else
            {
                index = Mathf.Min(index, count - 1);
            }

            Sprite clip = ArtLibrary.Char("player", action, index);
            if (clip == null && action.StartsWith("fire_d"))
            {
                // no directional batch on disk: keep the 4-direction style recoil clip
                clip = ArtLibrary.Char("player", "fire", index);
            }

            return clip;
        }

        /// <summary>Aim angle snapped to the 8 authored torso directions (0 = right, CCW).</summary>
        int AimDir()
        {
            Vector2 aim = model.Aim;
            if (aim.sqrMagnitude < 1e-4f)
            {
                return model.Facing < 0 ? 4 : 0;
            }

            int dir = Mathf.RoundToInt(Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg / 45f);
            return ((dir % 8) + 8) % 8;
        }

        string PickAction()
        {
            if (model.Dead)
            {
                return "death";
            }

            if (model.Downed)
            {
                return "hurt";
            }

            if (model.Rolling || model.Dashing)
            {
                return "dash";
            }

            if (!model.OnGround)
            {
                return model.Vel.y >= 0f ? "climb" : "hang";
            }

            if (model.MuzzleT > 0f)
            {
                return "fire_d" + AimDir();
            }

            if (model.ReloadT > 0f)
            {
                return "reload";
            }

            if (Mathf.Abs(model.Vel.x) > 12f)
            {
                return "run";
            }

            return "idle";
        }

        void RenderQuads(int order)
        {
            float facing = model.Facing;
            float bob = model.OnGround && Mathf.Abs(model.Vel.x) > 12f ? Mathf.Sin(model.WalkPhase) * 1.4f : 0f;
            rig.localPosition = new Vector3(0f, bob, 0f);
            rig.localScale = Vector3.one;
            rig.localRotation = Quaternion.identity;

            bodyQuad.sortingOrder = order + 2;
            headQuad.sortingOrder = order + 4;
            outlineBody.sortingOrder = order + 1;
            outlineHead.sortingOrder = order + 3;
            scarfQuad.sortingOrder = order + 5;
            gunQuad.sortingOrder = order + 6;

            float stride = model.OnGround ? Mathf.Sin(model.WalkPhase) * 5f : 2f;
            legL.localPosition = new Vector3(-7f + stride, 9f, 0f);
            legR.localPosition = new Vector3(7f - stride, 9f, 0f);

            bool steepUp;
            AimGun(out steepUp);
            gunQuad.sortingOrder = steepUp ? order - 1 : order + 6;
            gunQuad.gameObject.SetActive(true);
            gunSprite.gameObject.SetActive(false);

            bool rolling = model.Rolling;
            rig.localScale = rolling ? new Vector3(1.1f, 0.6f, 1f) : Vector3.one;

            if (model.Downed || model.Dead)
            {
                rig.localRotation = Quaternion.Euler(0f, 0f, -90f * facing);
                rig.localPosition = new Vector3(0f, 12f, 0f);
                gunQuad.gameObject.SetActive(false);
                gunSprite.gameObject.SetActive(false);
                marker.enabled = false;
            }
            else
            {
                rig.localRotation = Quaternion.identity;
                gunQuad.gameObject.SetActive(true);
                marker.enabled = true;
            }
        }
    }
}
