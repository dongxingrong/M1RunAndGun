using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Presentation for M2 enemies. Sprite frames come from the placeholder pipeline; if a frame is
    /// missing the quad figure (faction colours + ink outline) is drawn instead. The collider size
    /// never follows the visual size. Bosses hide the world-space bar (the HUD owns it) and show a
    /// brass plate on their back so the weak spot is readable.
    /// </summary>
    public sealed class EnemyView : MonoBehaviour
    {
        const int BaseOrder = 2000;

        SimEnemy model;
        GameObject spriteRoot;
        SpriteRenderer frame;

        GameObject quadRoot;
        SpriteRenderer body;
        SpriteRenderer bodyInk;
        SpriteRenderer head;
        SpriteRenderer headInk;

        SpriteRenderer hpBack;
        SpriteRenderer hpFill;
        SpriteRenderer weakSpot;
        SpriteRenderer eliteSash;
        SpriteRenderer heavyPlate;
        SpriteRenderer heavyBelt;
        SpriteRenderer core;
        SpriteRenderer gunL;
        SpriteRenderer gunR;

        /// <summary>Cool iron wash that separates the dockmaster from the butcher silhouette.</summary>
        static readonly Color DockmasterTint = new Color(0.74f, 0.82f, 0.88f, 1f);

        /// <summary>Warm brass wash and a chest core for the stage 3 overseer.</summary>
        static readonly Color OverseerTint = new Color(1f, 0.90f, 0.74f, 1f);

        /// <summary>Steel wash for the armored stage 3 heavy.</summary>
        static readonly Color HeavyTint = new Color(0.86f, 0.90f, 0.94f, 1f);

        string action = "idle";
        float animTime;
        bool spriteMode;
        string builtKey = "";

        /// <summary>
        /// Rig identity used by the GameRoot pool. The art id alone is not enough: the gunner and
        /// the stage 3 heavy share "ija", and all three bosses share "boss", while their rigs differ
        /// (chest plate, health bar width, rear plate vs chest core). Pooling on the art id let a
        /// heavy reuse a gunner rig, so the armour never showed, and let the overseer reuse the
        /// dockmaster rig, so its core - the only weak spot - was invisible.
        /// </summary>
        public static string RigKeyOf(SimEnemy enemy)
        {
            if (enemy == null)
            {
                return "";
            }

            string key = enemy.ArtId;
            if (enemy.IsHeavy)
            {
                key += "#heavy";
            }

            if (enemy.IsOverseer)
            {
                key += "#overseer";
            }
            else if (enemy.IsDockmaster)
            {
                key += "#dockmaster";
            }

            return key;
        }

        /// <summary>Rig identity the current children were built for; the pool release key.</summary>
        public string RigKey
        {
            get { return builtKey; }
        }

        public void Bind(SimEnemy enemy)
        {
            model = enemy;
            transform.position = new Vector3(enemy.Pos.x, enemy.Pos.y, 0f);

            // A pooled view for the same rig key keeps its children: every child size is derived
            // from the art id and the kind, so only the model reference and animation reset.
            string key = RigKeyOf(enemy);
            if (builtKey != key)
            {
                ClearRig();
                BuildSprites();
                BuildQuads();
                BuildHealthBar();
                BuildWeakSpot();
                BuildKindAccents();
                builtKey = key;
            }

            action = "";
            animTime = 0f;
            spriteMode = false;
            gameObject.SetActive(true);
        }

        /// <summary>Back to the pool: hide the view and drop the model, keep the built rig.</summary>
        public void Unbind()
        {
            model = null;
            gameObject.SetActive(false);
        }

        /// <summary>Drops the rig when this view has to serve a different art id.</summary>
        void ClearRig()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            spriteRoot = null;
            frame = null;
            quadRoot = null;
            body = null;
            bodyInk = null;
            head = null;
            headInk = null;
            hpBack = null;
            hpFill = null;
            weakSpot = null;
            eliteSash = null;
            heavyPlate = null;
            heavyBelt = null;
            core = null;
            gunL = null;
            gunR = null;
        }

        void BuildSprites()
        {
            spriteRoot = new GameObject("SpriteRig");
            spriteRoot.transform.SetParent(transform, false);

            GameObject go = new GameObject("Frame");
            go.transform.SetParent(spriteRoot.transform, false);
            frame = go.AddComponent<SpriteRenderer>();
            frame.sprite = ArtLibrary.Char(model.ArtId, "idle", 0);
        }

        void BuildQuads()
        {
            quadRoot = new GameObject("QuadRig");
            quadRoot.transform.SetParent(transform, false);

            ArtSpec.Faction faction = ArtSpec.FactionOf(model.ArtId);
            float h = ArtLibrary.VisualHeight(model.ArtId);
            bool dog = model.ArtId == "dog";

            if (dog)
            {
                bodyInk = SpriteFactory.CreateQuad(quadRoot.transform, "BodyInk", new Vector2(48f, 22f), ArtSpec.Ink, BaseOrder);
                bodyInk.transform.localPosition = new Vector3(0f, 11f, 0f);
                body = SpriteFactory.CreateQuad(quadRoot.transform, "Body", new Vector2(44f, 18f), faction.Base, BaseOrder + 1);
                body.transform.localPosition = new Vector3(0f, 11f, 0f);
                headInk = SpriteFactory.CreateQuad(quadRoot.transform, "HeadInk", new Vector2(20f, 18f), ArtSpec.Ink, BaseOrder + 2);
                headInk.transform.localPosition = new Vector3(15f, 16f, 0f);
                head = SpriteFactory.CreateQuad(quadRoot.transform, "Head", new Vector2(16f, 14f), faction.Base, BaseOrder + 3);
                head.transform.localPosition = new Vector3(15f, 16f, 0f);
            }
            else
            {
                float w = Mathf.Max(12f, h * 0.40f);
                bodyInk = SpriteFactory.CreateQuad(quadRoot.transform, "BodyInk", new Vector2(w + 4f, h * 0.62f + 4f), ArtSpec.Ink, BaseOrder);
                bodyInk.transform.localPosition = new Vector3(0f, h * 0.33f, 0f);
                body = SpriteFactory.CreateQuad(quadRoot.transform, "Body", new Vector2(w, h * 0.62f), faction.Base, BaseOrder + 1);
                body.transform.localPosition = new Vector3(0f, h * 0.33f, 0f);
                headInk = SpriteFactory.CreateQuad(quadRoot.transform, "HeadInk", new Vector2(w * 0.68f + 4f, h * 0.22f + 4f), ArtSpec.Ink, BaseOrder + 2);
                headInk.transform.localPosition = new Vector3(0f, h * 0.80f, 0f);
                head = SpriteFactory.CreateQuad(quadRoot.transform, "Head", new Vector2(w * 0.68f, h * 0.22f), faction.Light, BaseOrder + 3);
                head.transform.localPosition = new Vector3(0f, h * 0.80f, 0f);
            }
        }

        void BuildHealthBar()
        {
            float h = ArtLibrary.VisualHeight(model.ArtId);
            float w = Mathf.Max(26f, model.Size.x + 12f);
            hpBack = SpriteFactory.CreateQuad(transform, "HpBack", new Vector2(w, 5f), new Color(ArtSpec.Ink.r, ArtSpec.Ink.g, ArtSpec.Ink.b, 0.9f), BaseOrder + 20);
            hpBack.transform.localPosition = new Vector3(0f, h + 12f, 0f);
            hpFill = SpriteFactory.CreateQuad(transform, "HpFill", new Vector2(w - 1.6f, 3.4f), ArtSpec.Crimson, BaseOrder + 21);
            hpFill.transform.localPosition = new Vector3(0f, h + 12f, 0f);

            bool hideBar = model.IsBoss;
            hpBack.gameObject.SetActive(!hideBar);
            hpFill.gameObject.SetActive(!hideBar);
        }

        /// <summary>
        /// M14: a bar only appears once the enemy is wounded, and it lifts clear of the player when
        /// the two bodies overlap, so a red bar can never read as the player's own health.
        /// </summary>
        bool ShowHealthBar(out float barY)
        {
            barY = ArtLibrary.VisualHeight(model.ArtId) + 12f;
            if (model.IsBoss || model.Dead || model.Hp >= model.MaxHp - 0.01f)
            {
                return false;
            }

            GameRoot root = GameRoot.Instance;
            if (root != null)
            {
                for (int i = 0; i < root.Players.Count; i++)
                {
                    SimPlayer player = root.Players[i];
                    if (player == null || player.Dead)
                    {
                        continue;
                    }

                    float reach = (player.Size.x + model.Size.x) * 0.5f + 2f;
                    if (Mathf.Abs(player.Pos.x - model.Pos.x) < reach
                        && Mathf.Abs(player.Pos.y - model.Pos.y) < 48f)
                    {
                        // 64 u of player art plus 14 u of clearance stays above the runner's hat.
                        barY = Mathf.Max(barY, 64f + 14f);
                        break;
                    }
                }
            }

            return true;
        }

        void BuildWeakSpot()
        {
            if (!model.IsBoss)
            {
                return;
            }

            if (model.IsOverseer)
            {
                // The overseer hides its weak spot in the chest, so the core takes the place of the
                // back plate and the HUD line reports whether it is currently open.
                core = SpriteFactory.CreateQuad(transform, "Core", new Vector2(10f, 12f), ArtSpec.Gold, BaseOrder + 5);
                core.transform.localPosition = new Vector3(0f, 48f, 0f);
                return;
            }

            weakSpot = SpriteFactory.CreateQuad(transform, "WeakSpot", new Vector2(7f, 13f), ArtSpec.Brass, BaseOrder + 3);
            weakSpot.transform.localPosition = new Vector3(0f, 54f, 0f);
        }

        /// <summary>
        /// Stage 2 read at a glance: elites get a gold band across the chest, the dockmaster gets a
        /// pair of Thompson quads so the twin burst has a visible source. Stage 3 adds a steel chest
        /// plate to the heavy and carries the same twin guns on the overseer.
        /// </summary>
        void BuildKindAccents()
        {
            if (model.IsElite)
            {
                eliteSash = SpriteFactory.CreateQuad(transform, "EliteSash",
                    new Vector2(model.Size.x + 4f, 5f), ArtSpec.Gold, BaseOrder + 4);
                eliteSash.transform.localPosition = new Vector3(0f, 34f, 0f);
            }

            if (model.IsHeavy)
            {
                heavyPlate = SpriteFactory.CreateQuad(transform, "HeavyPlate",
                    new Vector2(model.Size.x + 6f, 22f), ArtSpec.Iron, BaseOrder + 4);
                heavyPlate.transform.localPosition = new Vector3(0f, 36f, 0f);
                heavyBelt = SpriteFactory.CreateQuad(transform, "HeavyBelt",
                    new Vector2(model.Size.x * 0.8f, 4f), ArtSpec.Brass, BaseOrder + 5);
                heavyBelt.transform.localPosition = new Vector3(0f, 25f, 0f);
            }

            if (!model.IsDockmaster && !model.IsOverseer)
            {
                return;
            }

            gunR = SpriteFactory.CreateQuad(transform, "TommyR", new Vector2(20f, 4.4f), ArtSpec.Brass, BaseOrder + 4);
            gunR.transform.localPosition = new Vector3(26f, 52f, 0f);
            gunL = SpriteFactory.CreateQuad(transform, "TommyL", new Vector2(20f, 4.4f), ArtSpec.Brass, BaseOrder + 4);
            gunL.transform.localPosition = new Vector3(10f, 44f, 0f);
        }

        public void Render(float dt)
        {
            if (model == null)
            {
                return;
            }

            float shake = model.ShakeT > 0f ? Mathf.Sin(Time.time * 95f) * 0.9f : 0f;
            transform.position = new Vector3(model.Pos.x + shake, model.Pos.y, 0f);

            int order = BaseOrder - Mathf.RoundToInt(model.Pos.y * 10f);
            Sprite clip = PickFrame(dt);
            spriteMode = clip != null;

            spriteRoot.SetActive(spriteMode);
            quadRoot.SetActive(!spriteMode);

            float alpha = 1f;
            if (model.Dead && model.DeadT > 1.4f)
            {
                alpha = Mathf.Clamp01(1f - (model.DeadT - 1.4f) / 1.1f);
            }

            bool flash = model.HitFlash > 0f;

            if (spriteMode)
            {
                frame.sprite = clip;
                frame.sortingOrder = order;
                frame.flipX = model.Facing < 0;
                Color tint = flash ? ArtSpec.WhiteHot : BaseTint();
                tint.a = alpha;
                frame.color = tint;
            }
            else
            {
                Color baseColor = flash ? ArtSpec.WhiteHot : ArtSpec.FactionOf(model.ArtId).Base;
                Color headColor = flash ? ArtSpec.WhiteHot : ArtSpec.FactionOf(model.ArtId).Light;
                Color tint = BaseTint();
                baseColor *= tint;
                headColor *= tint;

                baseColor.a = alpha;
                headColor.a = alpha;
                body.color = baseColor;
                head.color = headColor;
                body.sortingOrder = order + 1;
                head.sortingOrder = order + 3;
            }

            float pct = Mathf.Clamp01(model.Hp / model.MaxHp);
            float fullWidth = Mathf.Max(26f, model.Size.x + 12f) - 1.6f;
            float barY;
            bool showBar = ShowHealthBar(out barY);
            hpBack.gameObject.SetActive(showBar);
            hpFill.gameObject.SetActive(showBar);
            if (showBar)
            {
                hpBack.transform.localPosition = new Vector3(0f, barY, 0f);
                hpFill.transform.localScale = new Vector3(fullWidth * pct, 3.4f, 1f);
                hpFill.transform.localPosition = new Vector3(-fullWidth * 0.5f * (1f - pct), barY, 0f);
            }

            if (weakSpot != null)
            {
                weakSpot.transform.localPosition = new Vector3(-model.Facing * 15f, 54f, 0f);
                weakSpot.sortingOrder = order + 2;
                weakSpot.color = model.BackHitT > 0f ? ArtSpec.WhiteHot : ArtSpec.Brass;
            }

            if (core != null)
            {
                core.sortingOrder = order + 5;
                float pulse = model.CoreOpen ? 1f + Mathf.Sin(Time.time * 18f) * 0.12f : 0.62f;
                core.transform.localScale = new Vector3(pulse, pulse, 1f);
                Color coreColor = model.CoreOpen
                    ? (model.BackHitT > 0f ? ArtSpec.WhiteHot : ArtSpec.Gold)
                    : ArtSpec.Iron;
                coreColor.a = alpha;
                core.color = coreColor;
            }

            if (heavyPlate != null)
            {
                heavyPlate.sortingOrder = order + 4;
                Color plate = flash ? ArtSpec.WhiteHot : ArtSpec.Iron;
                plate.a = alpha;
                heavyPlate.color = plate;
            }

            if (heavyBelt != null)
            {
                heavyBelt.sortingOrder = order + 5;
                Color belt = flash ? ArtSpec.WhiteHot : ArtSpec.Brass;
                belt.a = alpha;
                heavyBelt.color = belt;
            }

            if (eliteSash != null)
            {
                eliteSash.sortingOrder = order + 4;
                Color sash = flash ? ArtSpec.WhiteHot : ArtSpec.Gold;
                sash.a = alpha;
                eliteSash.color = sash;
            }

            if (gunL != null && gunR != null)
            {
                float face = model.Facing;
                gunL.transform.localPosition = new Vector3(10f * face, 44f, 0f);
                gunR.transform.localPosition = new Vector3(26f * face, 52f, 0f);
                gunL.sortingOrder = order + 4;
                gunR.sortingOrder = order + 4;
                Color gunColor = flash ? ArtSpec.WhiteHot : ArtSpec.Brass;
                gunColor.a = alpha;
                gunL.color = gunColor;
                gunR.color = gunColor;
            }
        }

        Color BaseTint()
        {
            if (model.IsDockmaster)
            {
                return DockmasterTint;
            }

            return model.IsOverseer ? OverseerTint : (model.IsHeavy ? HeavyTint : Color.white);
        }

        Sprite PickFrame(float dt)
        {
            string next;
            if (model.Dead)
            {
                next = "death";
            }
            else if (model.IsBoss && model.StunT > 0f)
            {
                next = "roar";
            }
            else if (model.HitFlash > 0f)
            {
                next = "hurt";
            }
            else if ((model.Kind == EnemyKind.Gunner || model.Kind == EnemyKind.EliteGunner
                      || model.Kind == EnemyKind.HeavyGunner || model.Kind == EnemyKind.Boss2
                      || model.Kind == EnemyKind.Boss3) && model.State == EnemyState.Aim)
            {
                next = "fire";
            }
            else if (model.Kind == EnemyKind.Hound)
            {
                next = Mathf.Abs(model.Vel.x) > 5f ? "run" : "idle";
            }
            else
            {
                next = Mathf.Abs(model.Vel.x) > 5f ? "walk" : "idle";
            }

            if (next != action)
            {
                action = next;
                animTime = 0f;
            }
            else
            {
                animTime += dt;
            }

            int count = ArtLibrary.FrameCount(model.ArtId, action);
            if (count <= 0)
            {
                return null;
            }

            float fps = ArtLibrary.ClipFps(model.ArtId, action);
            int index = Mathf.FloorToInt(animTime * fps);
            if (ArtLibrary.ClipLoops(model.ArtId, action))
            {
                index %= count;
            }
            else
            {
                index = Mathf.Min(index, count - 1);
            }

            return ArtLibrary.Char(model.ArtId, action, index);
        }
    }
}
