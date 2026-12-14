using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Small floating energy motes for the full-charge state, drawn as one UI mesh (one draw call, no ParticleSystem,
    /// works in a Screen Space - Overlay canvas). Spawn points are biased toward the dragon and the scales.
    /// The mesh is only rebuilt while motes are visible; put it under its own nested Canvas so it does not dirty the HUD.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UIParticleField : MaskableGraphic
    {
        [Range(0f, 2f)] public float emission;          // driven by DragonHUDEffects (0 = none)
        [Min(1)] public int maxParticles = 28;
        public Vector2 sizeRange = new Vector2(1.6f, 4.5f);
        public Vector2 lifeRange = new Vector2(1.2f, 2.6f);
        [Tooltip("Velocidad de ascenso (px/s en el espacio del rect).")]
        public Vector2 riseSpeed = new Vector2(8f, 26f);
        public Color colorA = new Color(0.75f, 0.35f, 1f, 1f), colorB = new Color(1f, 0.75f, 1f, 1f);
        [Tooltip("Zonas de aparición, en coordenadas normalizadas del rect (x, y, ancho, alto).")]
        public Rect[] spawnZones = { new Rect(0.02f, 0.25f, 0.30f, 0.70f), new Rect(0.33f, 0.55f, 0.50f, 0.30f) };
        [HideInInspector] public float speedMultiplier = 1f;

        private struct Mote { public Vector2 pos, vel; public float life, age, size, phase; public Color color; }
        private Mote[] motes;
        private int alive;
        private float spawnAcc;
        private uint seed = 12345;

        private float Rand() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }

        private int Capacity => Mathf.Clamp(maxParticles, 1, 256);
        protected override void OnEnable() { base.OnEnable(); motes = new Mote[Capacity]; alive = 0; spawnAcc = 0f; }

        private void Update()
        {
            if (motes == null || motes.Length != Capacity) { motes = new Mote[Capacity]; alive = 0; spawnAcc = 0f; SetVerticesDirty(); }
            float dt = Time.unscaledDeltaTime * Mathf.Max(0f, speedMultiplier);
            if (emission <= 0f && alive == 0) return;   // idle: no work, no mesh rebuild
            // spawn
            float rate = emission * Capacity / Mathf.Max(0.1f, (lifeRange.x + lifeRange.y) * 0.5f);
            spawnAcc += rate * dt;
            while (spawnAcc >= 1f) { spawnAcc -= 1f; Spawn(); }
            // advance
            for (int i = 0; i < alive; i++)
            {
                ref Mote m = ref motes[i];
                m.age += dt;
                if (m.age >= m.life) { motes[i] = motes[--alive]; i--; continue; }
                m.pos += m.vel * dt;
                m.pos.x += Mathf.Sin((m.age + m.phase) * 2.1f) * 6f * dt;   // gentle sway
            }
            SetVerticesDirty();
        }

        private void Spawn()
        {
            if (alive >= motes.Length || spawnZones == null || spawnZones.Length == 0) return;
            Rect r = rectTransform.rect, z = spawnZones[Mathf.Min(spawnZones.Length - 1, (int)(Rand() * spawnZones.Length))];
            var m = new Mote
            {
                pos = new Vector2(r.xMin + (z.x + Rand() * z.width) * r.width, r.yMin + (z.y + Rand() * z.height) * r.height),
                vel = new Vector2((Rand() - 0.5f) * 10f, Mathf.Lerp(riseSpeed.x, riseSpeed.y, Rand())),
                life = Mathf.Lerp(lifeRange.x, lifeRange.y, Rand()),
                size = Mathf.Lerp(sizeRange.x, sizeRange.y, Rand()),
                phase = Rand() * 6.28f,
                color = Color.Lerp(colorA, colorB, Rand()),
            };
            motes[alive++] = m;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (motes == null) return;
            float k = Mathf.Clamp01(emission);
            for (int i = 0; i < alive; i++)
            {
                Mote m = motes[i];
                float t = m.age / m.life, fade = Mathf.Sin(t * Mathf.PI) * k;   // fade in / out
                if (fade <= 0.002f) continue;
                Color32 c = new Color(m.color.r, m.color.g, m.color.b, m.color.a * fade) * color;
                float s = m.size * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI));
                int v = vh.currentVertCount;
                vh.AddVert(new Vector3(m.pos.x - s, m.pos.y - s), c, new Vector4(0, 0));
                vh.AddVert(new Vector3(m.pos.x - s, m.pos.y + s), c, new Vector4(0, 1));
                vh.AddVert(new Vector3(m.pos.x + s, m.pos.y + s), c, new Vector4(1, 1));
                vh.AddVert(new Vector3(m.pos.x + s, m.pos.y - s), c, new Vector4(1, 0));
                vh.AddTriangle(v, v + 1, v + 2); vh.AddTriangle(v + 2, v + 3, v);
            }
        }

        public int AliveCount => alive;
    }
}
