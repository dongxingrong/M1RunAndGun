using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Screen space hurt feedback that replaces the old red vignette (spec 5.2): 8 mirrored pairs
    /// of crimson rays, inner radius 95 u so the middle of the frame stays readable, alpha ramps in
    /// over 0.05 s and fades out by 0.25 s, with a per frame angular jitter.
    /// </summary>
    public sealed class HurtRaysView : MonoBehaviour
    {
        const int Order = 5000;
        SpriteRenderer[] rays;

        void EnsureRays()
        {
            if (rays != null)
            {
                return;
            }

            rays = new SpriteRenderer[FxConst.HurtRayCount];
            for (int i = 0; i < rays.Length; i++)
            {
                SpriteRenderer sr = SpriteFactory.CreateQuad(transform, "HurtRay", new Vector2(1f, FxConst.HurtRayWidth), ArtSpec.Crimson, Order);
                sr.gameObject.SetActive(false);
                rays[i] = sr;
            }
        }

        public void Render(float hurtFlash, Vector2 screenCenter)
        {
            EnsureRays();

            float elapsed = FxConst.HurtRayTime - hurtFlash;
            float alpha = 0f;
            if (hurtFlash > 0f && elapsed >= 0f)
            {
                alpha = Mathf.Min(1f, elapsed / 0.05f) * (1f - elapsed / FxConst.HurtRayTime);
            }

            if (alpha <= 0.001f)
            {
                for (int i = 0; i < rays.Length; i++)
                {
                    rays[i].gameObject.SetActive(false);
                }

                return;
            }

            Color color = ArtSpec.Crimson;
            color.a = 0.85f * alpha;

            for (int i = 0; i < rays.Length; i++)
            {
                int group = i / 2;
                int side = (i % 2 == 0) ? 1 : -1;
                float baseAngle = group * 45f + 22.5f;
                float jitter = Mathf.Sin(Time.time * 41f + group * 2.3f + side) * FxConst.HurtRayJitter;
                float angle = (baseAngle + side * (4f + Mathf.Abs(jitter))) * Mathf.Deg2Rad;

                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 from = screenCenter + dir * FxConst.HurtRayInner;
                Vector2 to = screenCenter + dir * FxConst.HurtRayOuter;

                SpriteRenderer sr = rays[i];
                sr.gameObject.SetActive(true);
                sr.color = color;
                SpriteFactory.SetSegment(sr, from, to, FxConst.HurtRayWidth);
            }
        }
    }
}
