using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.Radial
{
    /// <summary>A bounded UI mesh of drifting ink shards, sparks and wisps. Never receives input.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RadialMenuInk : MaskableGraphic
    {
        RadialMenuTheme theme;
        float selectedAngle = 90, selectedSweep = 72, changedAt = -10, bornAt;
        public void Configure(RadialMenuTheme value)
        {
            theme = value; raycastTarget = false; bornAt = Time.unscaledTime;
        }
        public void Select(float angle, float sweep)
        {
            selectedAngle = angle; selectedSweep = sweep; changedAt = Time.unscaledTime;
        }
        void Update() { if (theme && theme.animatedInk) SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!theme || !theme.animatedInk) return;
            float time = Time.unscaledTime - bornAt;
            float burst = Mathf.Exp(-(Time.unscaledTime - changedAt) * 5) * theme.selectionFlash;
            int count = Mathf.Clamp(theme.inkParticleCount, 0, 180);
            for (int i = 0; i < count; i++)
            {
                float h = Hash(i + 7);
                float life = Mathf.Repeat(time * Mathf.Max(.05f, theme.inkSpeed) * Mathf.Lerp(.4f, .9f, h) + Hash(i + 91), 1);
                // Half the particles trace the perimeter; half rise from the red sector.
                float a = i % 2 == 0 ? Hash(i + 32) * 360 : selectedAngle + (Hash(i + 32) - .5f) * selectedSweep;
                bool lit = Mathf.Abs(Mathf.DeltaAngle(a, selectedAngle)) < selectedSweep * .5f;
                Vector2 d = Direction(a), tangent = new Vector2(-d.y, d.x);
                float r = theme.radius + life * theme.inkDrift + (lit ? theme.selectedOffset + 8 : 0);
                Vector2 pos = d * r + tangent * Mathf.Sin(life * 5 + h * 12) * (5 + life * 9);
                float fade = Mathf.Sin(life * Mathf.PI) * theme.inkOpacity;
                Color tint = lit ? Color.Lerp(theme.accent, theme.text, h * .7f) : theme.edge;
                tint.a = fade * (lit ? .8f + burst : .35f);
                float size = Mathf.Lerp(.7f, 2.4f, h) * (1 - life * .6f);
                Shard(vh, pos, d, tangent, size, tint);
            }
            // Feathered ribbons form short smoke-like brush strokes beyond the selected edge.
            for (int w = 0; w < 9; w++)
            {
                float seed = Hash(w + 120);
                float phase = Mathf.Repeat(time * theme.inkSpeed * .65f + seed, 1);
                float angle = selectedAngle + (seed - .5f) * selectedSweep * .94f;
                Vector2 d = Direction(angle), tangent = new Vector2(-d.y, d.x);
                Color tint = theme.accent; tint.a = theme.inkOpacity * .18f * Mathf.Sin(phase * Mathf.PI);
                for (int j = 0; j < 7; j++)
                {
                    float t0 = j / 7f, t1 = (j + 1) / 7f;
                    float start = theme.radius + theme.selectedOffset + phase * 13;
                    Vector2 p0 = d * (start + t0 * theme.inkDrift) + tangent * Mathf.Sin(t0 * 5 + phase * 6 + w) * t0 * 15;
                    Vector2 p1 = d * (start + t1 * theme.inkDrift) + tangent * Mathf.Sin(t1 * 5 + phase * 6 + w) * t1 * 15;
                    float width0 = (1 - t0) * 5, width1 = (1 - t1) * 5;
                    int n = vh.currentVertCount;
                    var tail = tint; tail.a *= 1 - t1;
                    Add(vh, p0 - tangent * width0, tint); Add(vh, p0 + tangent * width0, tint);
                    Add(vh, p1 - tangent * width1, tail); Add(vh, p1 + tangent * width1, tail);
                    vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n + 2, n + 1, n + 3);
                }
            }
        }
        static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
        static float Hash(float v) => Mathf.Repeat(Mathf.Sin(v * 127.1f + 311.7f) * 43758.5453f, 1);
        static void Shard(VertexHelper vh, Vector2 p, Vector2 d, Vector2 t, float size, Color c)
        {
            int n = vh.currentVertCount;
            Add(vh, p - t * size, c); Add(vh, p + d * size * 3, c); Add(vh, p + t * size, c);
            vh.AddTriangle(n, n + 1, n + 2);
        }
        static void Add(VertexHelper vh, Vector2 p, Color c)
        {
            var v = UIVertex.simpleVert; v.position = p; v.color = c; vh.AddVert(v);
        }
    }
}
