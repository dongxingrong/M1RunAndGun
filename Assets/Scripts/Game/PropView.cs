using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Presentation mirror for one destructible prop. Tier decides the painted silhouette and the
    /// hit tint: wood shakes and flashes, metal blinks harder, masonry barely moves. An explosive
    /// drum keeps rendering until the fuse runs out and then disappears under the blast.
    /// </summary>
    public sealed class PropView : MonoBehaviour
    {
        const int Order = 6;

        public SimProp Model { get; private set; }

        SpriteRenderer art;
        BoxCollider2D box;
        string baseName;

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

            GameObject view = new GameObject("Art");
            view.transform.SetParent(go.transform, false);
            view.transform.localPosition = new Vector3(-model.Size.x * 0.5f, 0f, 0f);
            SpriteRenderer sr = view.AddComponent<SpriteRenderer>();
            sr.sprite = PickSprite(model);
            sr.sortingOrder = Order;

            PropView propView = go.AddComponent<PropView>();
            propView.Model = model;
            propView.art = sr;
            propView.box = collider;
            propView.baseName = name;
            return propView;
        }

        static Sprite PickSprite(SimProp model)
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

        public void Render()
        {
            if (Model == null)
            {
                return;
            }

            bool visible = !Model.Broken;
            art.gameObject.SetActive(visible);
            box.enabled = visible;
            if (!visible)
            {
                return;
            }

            float shake = Model.ShakeT > 0f ? Mathf.Sin(Time.time * 85f) * 0.7f : 0f;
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
