using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Ground drops: a softly pulsing light pool plus the ammo box / molotov silhouette. The view is
    /// pooled and reads SimWorld.Pickups directly, so picking one up simply hides the slot.
    /// </summary>
    public sealed class PickupView : MonoBehaviour
    {
        const int MaxPickups = 40;
        const int IconOrder = 2500;
        const int GlowOrder = 2499;

        SpriteRenderer[] glow;
        SpriteRenderer[] icon;
        Sprite ammoBox;
        Sprite molotov;

        void EnsurePools()
        {
            if (icon != null)
            {
                return;
            }

            ammoBox = ArtDraw.AmmoBox();
            molotov = ArtDraw.Molotov();

            glow = new SpriteRenderer[MaxPickups];
            icon = new SpriteRenderer[MaxPickups];
            for (int i = 0; i < MaxPickups; i++)
            {
                GameObject g = new GameObject("PickupGlow");
                g.transform.SetParent(transform, false);
                SpriteRenderer gr = g.AddComponent<SpriteRenderer>();
                gr.sprite = ArtDraw.Disc();
                gr.sortingOrder = GlowOrder;
                glow[i] = gr;
                g.SetActive(false);

                GameObject n = new GameObject("Pickup");
                n.transform.SetParent(transform, false);
                SpriteRenderer sr = n.AddComponent<SpriteRenderer>();
                sr.sortingOrder = IconOrder;
                icon[i] = sr;
                n.SetActive(false);
            }
        }

        /// <summary>Hides every pooled pickup, used when a new stage is built.</summary>
        public void Clear()
        {
            if (glow == null)
            {
                return;
            }

            for (int i = 0; i < MaxPickups; i++)
            {
                glow[i].gameObject.SetActive(false);
                icon[i].gameObject.SetActive(false);
            }
        }

        public void Render(SimWorld world)
        {
            EnsurePools();
            if (world == null)
            {
                return;
            }

            for (int i = 0; i < MaxPickups; i++)
            {
                bool show = i < world.Pickups.Count;
                if (!show)
                {
                    glow[i].gameObject.SetActive(false);
                    icon[i].gameObject.SetActive(false);
                    continue;
                }

                SimPickup pickup = world.Pickups[i];
                float bob = pickup.BobOffset;
                Color tint = Color.white;
                if (pickup.Life < 3f)
                {
                    tint.a = Mathf.Clamp01(pickup.Life / 3f * (0.65f + 0.35f * Mathf.Sin(Time.time * 18f)));
                }

                SpriteRenderer gr = glow[i];
                gr.gameObject.SetActive(true);
                gr.transform.position = new Vector3(pickup.Pos.x, pickup.Pos.y + 2f, 0f);
                float pulse = 0.92f + Mathf.Sin(Time.time * 5f + i) * 0.12f;
                gr.transform.localScale = new Vector3(30f * pulse, 8f * pulse, 1f);
                Color glowColor = pickup.Kind == PickupKind.Ammo ? ArtSpec.Brass : ArtSpec.Jade;
                glowColor.a = (pickup.Landed ? 0.30f : 0.16f) * tint.a;
                gr.color = glowColor;

                SpriteRenderer sr = icon[i];
                sr.gameObject.SetActive(true);
                sr.sprite = pickup.Kind == PickupKind.Ammo ? ammoBox : molotov;
                sr.transform.position = new Vector3(pickup.Pos.x, pickup.Pos.y + bob, 0f);
                sr.transform.localScale = Vector3.one;
                sr.color = tint;
            }
        }
    }
}
