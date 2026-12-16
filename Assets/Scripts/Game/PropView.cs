using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Presentation mirror for a destructible prop. The collider and the sprite are switched off the
    /// moment the simulation marks the prop broken, so bullets and players stop colliding with it.
    /// </summary>
    public sealed class PropView : MonoBehaviour
    {
        const int Order = 6;

        public SimProp Model { get; private set; }

        SpriteRenderer art;
        BoxCollider2D box;

        public static PropView Create(Transform parent, SimProp model)
        {
            GameObject go = new GameObject(model.IsBarrel ? "Barrel" : "Crate");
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
            sr.sprite = model.IsBarrel
                ? ArtDraw.Barrel(model.Size.x, model.Size.y)
                : ArtDraw.Crate(model.Size.x, model.Size.y);
            sr.sortingOrder = Order;

            PropView propView = go.AddComponent<PropView>();
            propView.Model = model;
            propView.art = sr;
            propView.box = collider;
            return propView;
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

            if (visible && Model.ShakeT > 0f)
            {
                float shake = Mathf.Sin(Time.time * 85f) * 0.7f;
                art.transform.localPosition = new Vector3(-Model.Size.x * 0.5f + shake, 0f, 0f);
            }
        }
    }
}
