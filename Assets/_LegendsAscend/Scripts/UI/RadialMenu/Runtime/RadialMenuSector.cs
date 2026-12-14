using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.Radial
{
    /// <summary>Annular ink panel; hit testing follows the visible wedge, not its bounding box.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RadialMenuSector : MaskableGraphic
    {
        public float angle, sweep = 72, inner = 114, outer = 300, roughness = 5;
        public Color edgeColor;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int steps = Mathf.Max(8, Mathf.CeilToInt(sweep / 2));
            for (int i = 0; i <= steps; i++)
            {
                float a = (angle - sweep * .5f + sweep * i / steps) * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float noise = (Hash(i + angle) - .5f) * roughness * 2;
                Add(vh, d * inner, edgeColor);
                Add(vh, d * (inner + 2), new Color(color.r * .42f, color.g * .42f, color.b * .42f, color.a));
                Add(vh, d * (outer - 3 + noise), color);
                Add(vh, d * (outer + noise), edgeColor);
                if (i == 0) continue;
                for (int j = 0; j < 3; j++)
                {
                    int p = (i - 1) * 4 + j;
                    vh.AddTriangle(p, p + 4, p + 1);
                    vh.AddTriangle(p + 1, p + 4, p + 5);
                }
            }
            // Deterministic flecks suggest torn ink without textures, particles, or per-frame allocations.
            for (int i = 0; i < Mathf.CeilToInt(sweep * .7f); i++)
            {
                float seed = i + angle * 3.1f;
                float a = (angle - sweep * .48f + sweep * .96f * Hash(seed + 21)) * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 side = new Vector2(-d.y, d.x);
                float r = Mathf.Lerp(inner + 9, outer + roughness * 2, Hash(seed + 72));
                float size = Mathf.Lerp(.5f, 2.8f, Hash(seed + 49));
                Color fleck = Color.Lerp(color, edgeColor, .55f); fleck.a = .4f;
                int start = vh.currentVertCount;
                Add(vh, d * r - side * size, fleck);
                Add(vh, d * (r + size * 3), fleck);
                Add(vh, d * r + side * size, fleck);
                vh.AddTriangle(start, start + 1, start + 2);
            }
        }

        static float Hash(float value) => Mathf.Repeat(Mathf.Sin(value * 127.1f + 311.7f) * 43758.5453f, 1);

        static void Add(VertexHelper vh, Vector2 pos, Color c)
        {
            var v = UIVertex.simpleVert; v.position = pos; v.color = c; vh.AddVert(v);
        }

        public override bool Raycast(Vector2 screen, Camera camera)
        {
            if (!base.Raycast(screen, camera) || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, camera, out var p)) return false;
            float r = p.magnitude;
            return r >= inner && r <= outer && Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg)) <= sweep * .5f;
        }
    }
}
