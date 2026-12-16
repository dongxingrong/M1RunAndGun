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
        Sprite flash;
        float splatU = 8f;
        float poolU = 12f;
        float flashU = 1f;

        void EnsurePools()
        {
            if (inkDrops != null)
            {
                return;
            }

            disc = ArtDraw.Disc();

            // Final blood cells win; every stage keeps its procedural painter as the fallback.
            Sprite finalSplat = ArtLibrary.Vfx("vfx_blood_splat_00");
            Sprite finalPool = ArtLibrary.Vfx("vfx_blood_pool_00");
            Sprite finalFlash = ArtLibrary.Vfx("vfx_blood_flash_00");
            splat = finalSplat != null ? finalSplat : ArtDraw.Splat();
            pool = finalPool != null ? finalPool : ArtDraw.Pool();
            flash = finalFlash != null ? finalFlash : disc;
            // Normalise against the sprite that is actually on screen: painted cells are 32 u,
            // the procedural splat is 8 u and the disc is 1 u (M12 hotfix, was a fixed constant
            // that drew the painted blood flash 1.9x too large).
            splatU = splat.bounds.size.x > 0.01f ? splat.bounds.size.x : 8f;
            poolU = pool.bounds.size.x > 0.01f ? pool.bounds.size.x : 12f;
            flashU = flash.bounds.size.x > 0.01f ? flash.bounds.size.x : 1f;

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
                flashes[i] = NewRenderer("HitFlash", flash, ArtSpec.WhiteHot, FlashOrder);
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

        void OnEnable()
        {
            ArtLibrary.QualityChanged += Rebuild;
        }

        void OnDisable()
        {
            ArtLibrary.QualityChanged -= Rebuild;
        }

        /// <summary>F3 tier switch: drop the cached cells so the next frame re-picks final or procedural.</summary>
        void Rebuild()
        {
            if (inkDrops == null)
            {
                return;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            inkDrops = null;
            bloodDrops = null;
            marks = null;
            flashes = null;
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
                    scale = mark.Size / poolU * BloodSystem.PoolScale(mark);
                }
                else
                {
                    marks[i].sprite = splat;
                    scale = mark.Size / splatU;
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

                HitFlash hit = blood.Flashes[i];
                float t = Mathf.Clamp01(hit.Life / FxConst.HitFlashLife);
                float radius = FxConst.HitFlashRadius * (1.15f - 0.15f * t);
                flashes[i].transform.position = new Vector3(hit.Pos.x, hit.Pos.y, 0f);
                float d = radius * 2f / flashU;
                flashes[i].transform.localScale = new Vector3(d, d, 1f);
                Color color = flashU > 1f ? Color.white : ArtSpec.WhiteHot;
                color.a = 0.55f + 0.45f * t;
                flashes[i].color = color;
            }
        }
    }
}
