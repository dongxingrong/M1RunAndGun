using UnityEngine;
using M0.Art;
using M0.Sim;

namespace M0.Game
{
    /// <summary>
    /// Screen-space hurt feedback: 16 tapered rays built as one dynamic mesh. The old M1/M2 version
    /// used equal-width quads; M3 narrows each ray from 3.6 u at the centre to 0.6 u at the tip and
    /// fades the tip, which reads as an ink cone instead of a bundle of sticks.
    /// </summary>
    public sealed class HurtRaysView : MonoBehaviour
    {
        const int Order = 5000;
        const float InnerHalfWidth = 3.6f;
        const float OuterHalfWidth = 0.6f;

        Mesh mesh;
        MeshRenderer meshRenderer;
        Material material;

        Vector3[] vertices;
        Color[] colors;
        int[] triangles;

        void EnsureMesh()
        {
            if (mesh != null)
            {
                return;
            }

            int rays = FxConst.HurtRayCount;
            vertices = new Vector3[rays * 4];
            colors = new Color[rays * 4];
            triangles = new int[rays * 6];
            for (int i = 0; i < rays; i++)
            {
                int v = i * 4;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            GameObject go = new GameObject("HurtRayMesh");
            go.transform.SetParent(transform, false);

            MeshFilter filter = go.AddComponent<MeshFilter>();
            mesh = new Mesh();
            mesh.name = "M3_HurtRays";
            mesh.MarkDynamic();
            filter.mesh = mesh;

            meshRenderer = go.AddComponent<MeshRenderer>();
            // M10: when the URP 2D asset is active prefer the URP sprite shader, so the ray mesh
            // keeps vertex colours instead of falling back to a magenta built-in material.
            Shader shader = null;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            {
                shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            }

            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            material = new Material(shader);
            material.color = Color.white;
            meshRenderer.material = material;
            meshRenderer.sortingOrder = Order;
            meshRenderer.enabled = false;
        }

        public void Render(float hurtFlash, Vector2 screenCenter, float strength)
        {
            EnsureMesh();

            float elapsed = FxConst.HurtRayTime - hurtFlash;
            float alpha = 0f;
            if (hurtFlash > 0f && elapsed >= 0f)
            {
                alpha = Mathf.Min(1f, elapsed / 0.05f) * (1f - elapsed / FxConst.HurtRayTime);
            }

            if (alpha <= 0.001f)
            {
                meshRenderer.enabled = false;
                return;
            }

            Color baseColor = ArtSpec.Crimson;
            int count = FxConst.HurtRayCount;
            for (int i = 0; i < count; i++)
            {
                int group = i / 2;
                int side = (i % 2 == 0) ? 1 : -1;
                float baseAngle = group * 45f + 22.5f;
                float jitter = Mathf.Sin(Time.time * 41f + group * 2.3f + side) * FxConst.HurtRayJitter;
                float angle = (baseAngle + side * (4f + Mathf.Abs(jitter))) * Mathf.Deg2Rad;

                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                Vector2 inner = screenCenter + dir * FxConst.HurtRayInner;
                Vector2 outer = screenCenter + dir * FxConst.HurtRayOuter;

                int v = i * 4;
                vertices[v] = new Vector3(inner.x - perp.x * InnerHalfWidth, inner.y - perp.y * InnerHalfWidth, 0f);
                vertices[v + 1] = new Vector3(inner.x + perp.x * InnerHalfWidth, inner.y + perp.y * InnerHalfWidth, 0f);
                vertices[v + 2] = new Vector3(outer.x + perp.x * OuterHalfWidth, outer.y + perp.y * OuterHalfWidth, 0f);
                vertices[v + 3] = new Vector3(outer.x - perp.x * OuterHalfWidth, outer.y - perp.y * OuterHalfWidth, 0f);

                Color root = baseColor;
                // M13: 0.85 alpha over a 0.25 s window read as a full screen red wipe; 0.5 keeps
                // the hit punctuation without hiding the enemy that caused it. M14 scales it again:
                // a sourced hit is announced by the HUD edge chevron, so the rays only back it up.
                root.a = 0.5f * alpha * strength;
                Color tip = baseColor;
                tip.a = 0.12f * alpha * strength;
                colors[v] = root;
                colors[v + 1] = root;
                colors[v + 2] = tip;
                colors[v + 3] = tip;
            }

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            meshRenderer.enabled = true;
        }
    }
}
