using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Boss arena portcullis. The simulation owns GateClosed / GateOpened, this view just slides the
    /// bars and toggles the extra solid collider, so locking the arena never depends on rendering.
    /// </summary>
    public sealed class ArenaGateView : MonoBehaviour
    {
        const float ClosedY = 0f;
        const float OpenY = 320f;

        BoxCollider2D barrier;
        Transform barsRoot;
        SpriteRenderer statusLight;
        float y;

        public static ArenaGateView Create(Transform parent, float x)
        {
            GameObject go = new GameObject("ArenaGate");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0f, 0f);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(56f, 330f);
            box.offset = new Vector2(0f, 165f);
            box.enabled = false;

            Surface surface = go.AddComponent<Surface>();
            surface.Kind = SurfaceKind.Solid;

            GameObject bars = new GameObject("Bars");
            bars.transform.SetParent(go.transform, false);
            bars.transform.localPosition = new Vector3(0f, OpenY, 0f);

            // vertical iron bars with brass caps
            for (int i = 0; i < 7; i++)
            {
                float bx = -27f + i * 9f;
                SpriteRenderer bar = SpriteFactory.CreateQuad(bars.transform, "Bar", new Vector2(4.6f, 300f), ArtSpec.Iron, 2290);
                bar.transform.localPosition = new Vector3(bx, 150f, 0f);
                SpriteRenderer shine = SpriteFactory.CreateQuad(bars.transform, "BarShine", new Vector2(1.2f, 296f), ArtSpec.Iron, 2291);
                shine.color = new Color(0.62f, 0.66f, 0.72f, 1f);
                shine.transform.localPosition = new Vector3(bx - 1.2f, 150f, 0f);

                SpriteRenderer tip = SpriteFactory.CreateQuad(bars.transform, "Tip", new Vector2(8f, 7f), ArtSpec.Brass, 2292);
                tip.transform.localPosition = new Vector3(bx, 4f, 0f);
            }

            for (int i = 0; i < 3; i++)
            {
                SpriteRenderer brace = SpriteFactory.CreateQuad(bars.transform, "Brace", new Vector2(64f, 7f), ArtSpec.Brass, 2293);
                brace.transform.localPosition = new Vector3(0f, 44f + i * 104f, 0f);
                SpriteRenderer braceInk = SpriteFactory.CreateQuad(bars.transform, "BraceInk", new Vector2(64f, 2f), ArtSpec.Ink, 2294);
                braceInk.transform.localPosition = new Vector3(0f, 40.5f + i * 104f, 0f);
            }

            SpriteRenderer light = SpriteFactory.CreateQuad(go.transform, "StatusLight", new Vector2(14f, 14f), ArtSpec.Crimson, 2295);
            light.transform.localPosition = new Vector3(0f, 322f, 0f);
            light.sprite = ArtDraw.Disc();

            ArenaGateView view = go.AddComponent<ArenaGateView>();
            view.barrier = box;
            view.barsRoot = bars.transform;
            view.statusLight = light;
            view.y = OpenY;
            return view;
        }

        public void Render(bool closed)
        {
            float target = closed ? ClosedY : OpenY;
            y = Mathf.MoveTowards(y, target, Time.deltaTime * 420f);
            barsRoot.localPosition = new Vector3(0f, y, 0f);
            barrier.enabled = closed;
            statusLight.color = closed ? ArtSpec.Crimson : ArtSpec.Jade;
        }
    }
}
