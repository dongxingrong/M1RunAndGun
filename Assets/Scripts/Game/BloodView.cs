using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Renders the three blood stages: in-flight drops with a 1.2 u ink outline, permanent ground
    /// decals and the growing death pool. Everything comes from two shared painted sprites and a
    /// fixed pool of renderers, so the 24 decal cap is never exceeded by the view either.
    /// </summary>
    public sealed class BloodView : MonoBehaviour
    {
        const int DecalOrder = 40;
        const int DropOrder = 2600;
        const int FlashOrder = 2650;
        const int MaxDrops = 64;
        const int MaxMarks = FxConst.DecalCap;
        const int MaxFlashes = 16;

        SpriteRenderer[] inkDrops;
        SpriteRenderer[] bloodDrops;
        SpriteRenderer[] marks;
        SpriteRenderer[] flashes;

        Sprite disc;
        Sprite splat;
        Sprite pool;

        void EnsurePools()
        {
            if (inkDrops != null)
            {
                return;
            }

            disc = ArtDraw.Disc();
            splat = ArtDraw.Splat();
            pool = ArtDraw.Pool();

            inkDrops = new SpriteRenderer[MaxDrops];
            bloodDrops = new SpriteRenderer[MaxDrops];
            for (int i = 0; i < MaxDrops; i++)
            {
                inkDrops[i] = NewRenderer("DropInk", disc, ArtSpec.Ink, DropOrder);
                bloodDrops[i] = NewRenderer("DropBlood", disc, ArtSpec.Blood, DropOrder + 1);
            }

            marks = new SpriteRenderer[MaxMarks];
            for (int i = 0; i < MaxMarks; i++)
            {
                marks[i] = NewRenderer("Mark", splat, Color.white, DecalOrder);
            }

            flashes = new SpriteRenderer[MaxFlashes];
            for (int i = 0; i < MaxFlashes; i++)
            {
                flashes[i] = NewRenderer("HitFlash", disc, ArtSpec.WhiteHot, FlashOrder);
            }
        }

        SpriteRenderer NewRenderer(string name, Sprite sprite, Color color, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            go.SetActive(false);
            return sr;
        }

        /// <summary>Clears every decal and drop, used when a new stage is built.</summary>
        public void Clear()
        {
            if (inkDrops == null)
            {
                return;
            }

            HideAll(inkDrops);
            HideAll(bloodDrops);
            HideAll(marks);
            HideAll(flashes);
        }

        static void HideAll(SpriteRenderer[] views)
        {
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                {
                    views[i].gameObject.SetActive(false);
                }
            }
        }

        public void Render(SimWorld world)
        {
            EnsurePools();
            if (world == null)
            {
                return;
            }

            BloodSystem blood = world.Blood;

            for (int i = 0; i < MaxDrops; i++)
            {
                bool show = i < blood.Drops.Count;
                inkDrops[i].gameObject.SetActive(show);
                bloodDrops[i].gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                BloodDrop drop = blood.Drops[i];
                float inkR = drop.R + FxConst.DropInk;
                inkDrops[i].transform.position = new Vector3(drop.Pos.x, drop.Pos.y, 0f);
                inkDrops[i].transform.localScale = new Vector3(inkR * 2f, inkR * 2f, 1f);
                bloodDrops[i].transform.position = new Vector3(drop.Pos.x, drop.Pos.y, 0f);
                bloodDrops[i].transform.localScale = new Vector3(drop.R * 2f, drop.R * 2f, 1f);
            }

            for (int i = 0; i < MaxMarks; i++)
            {
                bool show = i < blood.Marks.Count;
                marks[i].gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                BloodMark mark = blood.Marks[i];
                if (mark.IsPool && mark.Delay > 0f)
                {
                    marks[i].gameObject.SetActive(false);
                    continue;
                }

                float scale;
                if (mark.IsPool)
                {
                    marks[i].sprite = pool;
                    scale = mark.Size / 12f * BloodSystem.PoolScale(mark);
                }
                else
                {
                    marks[i].sprite = splat;
                    scale = mark.Size / 8f;
                }

                marks[i].transform.position = new Vector3(mark.Pos.x, mark.Pos.y + 0.5f, 0f);
                marks[i].transform.rotation = Quaternion.Euler(0f, 0f, mark.Rot);
                marks[i].transform.localScale = new Vector3(scale, scale, 1f);
            }

            for (int i = 0; i < MaxFlashes; i++)
            {
                bool show = i < blood.Flashes.Count;
                flashes[i].gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                HitFlash flash = blood.Flashes[i];
                float t = Mathf.Clamp01(flash.Life / FxConst.HitFlashLife);
                float radius = FxConst.HitFlashRadius * (1.15f - 0.15f * t);
                flashes[i].transform.position = new Vector3(flash.Pos.x, flash.Pos.y, 0f);
                flashes[i].transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                Color color = ArtSpec.WhiteHot;
                color.a = 0.55f + 0.45f * t;
                flashes[i].color = color;
            }
        }
    }
}
