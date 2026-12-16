using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Presentation mirror for one destructible prop. Tier decides the painted silhouette and the
    /// hit tint: wood shakes and flashes, metal blinks harder, masonry barely moves. An explosive
    /// drum keeps rendering until the fuse runs out and then disappears under the blast.
    ///
    /// M8 swaps the four silhouettes for the cover sheet (intact / broken / ruined + debris) while
    /// the SimProp rect stays the single source of truth for collision - the art is scaled to the
    /// model size, never the other way round.
    /// </summary>
    public sealed class PropView : MonoBehaviour
    {
        const int Order = 6;

        public SimProp Model { get; private set; }

        SpriteRenderer art;
        SpriteRenderer debris;
        BoxCollider2D box;
        string baseName;
        string kind;
        Vector2 canonical;
        string state = "";
        Sprite fallback;

        public static PropView Create(Transform parent, SimProp model)
        {
            string name = model.Tier.ToString() + model.Shape;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(model.Pos.x, model.Pos.y, 0f);

            BoxCollider2D collider = go.AddComponent<BoxCollider2D>();
            collider.size = model.Size;

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.Solid;

            PropView propView = go.AddComponent<PropView>();
            propView.Model = model;
            propView.box = collider;
            propView.baseName = name;
            propView.kind = ArtLibrary.CoverKind(model.Tier);
            propView.canonical = ArtLibrary.CoverSize(propView.kind);

            GameObject view = new GameObject("Art");
            view.transform.SetParent(go.transform, false);
            view.transform.localPosition = new Vector3(-model.Size.x * 0.5f, 0f, 0f);
            SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
            sr.sortingOrder = Order;
            propView.art = sr;

            GameObject rubble = new GameObject("Debris");
            rubble.transform.SetParent(go.transform, false);
            rubble.transform.localPosition = new Vector3(-model.Size.x * 0.5f, 0f, 0f);
            SpriteRenderer rubbleSr = rubble.AddComponent<SpriteRenderer>();
            rubbleSr.sortingOrder = Order - 1;
            rubbleSr.enabled = false;
            propView.debris = rubbleSr;

            propView.ApplyState("intact", false);
            return propView;
        }

        static Sprite Procedural(SimProp model)
        {
            switch (model.Tier)
            {
                case PropTier.Metal:
                    return ArtDraw.MetalPlate(model.Size.x, model.Size.y);
                case PropTier.Masonry:
                    return ArtDraw.StoneBlock(model.Size.x, model.Size.y);
                case PropTier.Explosive:
                    return ArtDraw.Barrel(model.Size.x, model.Size.y);
                default:
                    return ArtDraw.Crate(model.Size.x, model.Size.y);
            }
        }

        /// <summary>intact > 66 % hp, broken 0-66 %, ruined when the sim removed its collider.</summary>
        void ApplyState(string next, bool broken)
        {
            if (next != state)
            {
                state = next;
                Sprite sprite = ArtLibrary.Cover(kind, next);
                bool cover = sprite != null;
                if (!cover)
                {
                    if (fallback == null)
                    {
                        fallback = Procedural(Model);
                    }

                    sprite = fallback;
                }

                art.sprite = sprite;
                // cover sheets are authored at the canonical collision size; other spacings scale
                art.transform.localScale = cover
                    ? new Vector3(Model.Size.x / canonical.x, Model.Size.y / canonical.y, 1f)
                    : Vector3.one;
            }

            Sprite rubble = broken ? ArtLibrary.Cover(kind, "debris") : null;
            debris.enabled = rubble != null;
            if (rubble != null)
            {
                debris.sprite = rubble;
                debris.transform.localScale = new Vector3(Model.Size.x / canonical.x, Model.Size.y / canonical.y, 1f);
            }
        }

        public void Render()
        {
            if (Model == null)
            {
                return;
            }

            if (Model.Exploded)
            {
                art.gameObject.SetActive(false);
                debris.enabled = false;
                box.enabled = false;
                return;
            }

            bool broken = Model.Broken;
            art.gameObject.SetActive(true);
            box.enabled = !broken;

            float ratio = Model.MaxHp > 0f ? Model.Hp / Model.MaxHp : 0f;
            ApplyState(broken ? "ruined" : (ratio <= 0.66f ? "broken" : "intact"), broken);

            float shake = !broken && Model.ShakeT > 0f ? Mathf.Sin(Time.time * 85f) * 0.7f : 0f;
            if (Model.Tier == PropTier.Masonry)
            {
                shake *= 0.45f;
            }

            art.transform.localPosition = new Vector3(-Model.Size.x * 0.5f + shake, 0f, 0f);

            Color tint = Color.white;
            if (Model.FuseLit)
            {
                float blink = Mathf.PingPong(Time.time * 14f, 1f);
                tint = Color.Lerp(ArtSpec.Lantern, ArtSpec.WhiteHot, blink);
            }
            else if (Model.FlashT > 0f)
            {
                tint = ArtSpec.WhiteHot;
            }

            art.color = tint;
        }

        public string DebugName { get { return baseName; } }
    }
}
