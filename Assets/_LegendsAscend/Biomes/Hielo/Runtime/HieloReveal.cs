using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// Darkness of the cave interiors and the light that breaks it. Presentation only: it writes global shader values (read by
    /// "LegendsAscend/Hielo/Cueva" and "Cueva Cristal") and moves a few point lights for the character. It never touches the
    /// player, physics, dash or jump counter. Pulses are asked for by HieloRevealZ (the Z ability) and by the blue flame.
    /// All values are provisional.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HieloReveal : MonoBehaviour
    {
        public const int Slots = 8;                 // 0 = faint aura around the player, 1 = thrown sword lantern, 2.. = pulses
        private const int FirstPulse = 2;
        private const float Speed = 55f;            // m/s of the wave front

        [Header("Valores provisionales")]
        public Color lightColor = new Color(0.45f, 0.8f, 1f);
        public float auraRadius = 7.5f;
        [Range(0f, 1f)] public float auraStrength = 0.32f;
        public float pulseRadius = 46f;
        public float pulseHold = 3.2f;
        public float pulseFade = 2.2f;

        private struct Pulse { public Vector3 Pos; public float Born, Radius, Hold, Fade, Strength; public bool Permanent; }

        private static readonly int PosId = Shader.PropertyToID("_HieloPulsePos");
        private static readonly int DataId = Shader.PropertyToID("_HieloPulseData");
        private readonly Pulse[] pulses = new Pulse[Slots];
        private readonly Vector4[] pos = new Vector4[Slots];
        private readonly Vector4[] data = new Vector4[Slots];
        private readonly Light[] lights = new Light[Slots];

        private static HieloReveal instance;
        public static HieloReveal Instance
        {
            get
            {
                if (!instance) instance = FindFirstObjectByType<HieloReveal>();
                return instance;
            }
        }

        public int PulseCount { get; private set; }
        public Vector3? Aura { get; set; }
        public Vector3? Lantern { get; set; }

        private void OnEnable() { instance = this; Push(); }
        private void OnDisable()
        {
            for (int i = 0; i < Slots; i++) { data[i] = Vector4.zero; if (lights[i]) lights[i].enabled = false; }
            Shader.SetGlobalVectorArray(DataId, data);
        }

        /// <summary>A wave of light from a point. Radius/hold of 0 take the default values.</summary>
        public void Emit(Vector3 from, float strength = 1f, float radius = 0f, float hold = 0f)
        {
            int slot = FirstPulse;
            float oldest = float.MaxValue;
            for (int i = FirstPulse; i < Slots; i++)
            {
                var p = pulses[i];
                if (p.Permanent) continue;
                float end = p.Radius <= 0f ? 0f : p.Born + p.Hold + p.Fade;
                if (end < oldest) { oldest = end; slot = i; }
            }
            pulses[slot] = new Pulse { Pos = from, Born = Time.time, Radius = radius > 0f ? radius : pulseRadius, Hold = hold > 0f ? hold : pulseHold, Fade = pulseFade, Strength = strength };
            PulseCount++;
        }

        /// <summary>The light of a lit blue flame: stays for good.</summary>
        public void Keep(Vector3 from, float radius, float strength)
        {
            for (int i = Slots - 1; i >= FirstPulse; i--)
            {
                if (pulses[i].Permanent && (pulses[i].Pos - from).sqrMagnitude < 1f) return;
                if (!pulses[i].Permanent)
                {
                    pulses[i] = new Pulse { Pos = from, Born = Time.time, Radius = radius, Strength = strength, Permanent = true };
                    return;
                }
            }
        }

        private void LateUpdate() => Push();

        private void Push()
        {
            Set(0, Aura, auraRadius, auraStrength, 1f);
            Set(1, Lantern, 16f, 0.8f, 1f);
            for (int i = FirstPulse; i < Slots; i++)
            {
                var p = pulses[i];
                if (p.Radius <= 0f) { pos[i] = Vector4.zero; data[i] = Vector4.zero; Glow(i, Vector3.zero, 0f, 0f); continue; }
                float age = Time.time - p.Born;
                float k = p.Permanent ? 1f : 1f - Mathf.Clamp01((age - p.Hold) / p.Fade);
                float front = Mathf.Min(p.Radius, age * Speed);
                pos[i] = new Vector4(p.Pos.x, p.Pos.y, p.Pos.z, front);
                // x = strength now, y = brightness of the travelling ring
                float ring = front < p.Radius ? 1f : Mathf.Clamp01(1f - (age - p.Radius / Speed) * 2.5f);
                data[i] = new Vector4(p.Strength * k * k, p.Permanent ? 0f : ring * p.Strength, 0f, 0f);
                Glow(i, p.Pos + Vector3.up * 1.2f, p.Strength * k * (p.Permanent ? 1.4f : 3f), Mathf.Min(front + 2f, 24f));
                if (!p.Permanent && k <= 0f) pulses[i].Radius = 0f;
            }
            Shader.SetGlobalVectorArray(PosId, pos);
            Shader.SetGlobalVectorArray(DataId, data);
        }

        private void Set(int i, Vector3? at, float radius, float strength, float intensity)
        {
            if (at == null) { pos[i] = Vector4.zero; data[i] = Vector4.zero; Glow(i, Vector3.zero, 0f, 0f); return; }
            Vector3 p = at.Value;
            pos[i] = new Vector4(p.x, p.y, p.z, radius);
            data[i] = new Vector4(strength, 0f, 0f, 0f);
            Glow(i, p + Vector3.up * 1.4f, intensity, radius);
        }

        // a real light per slot, only so the character and the mountain model are lit too (the cave rock ignores real lights)
        private void Glow(int i, Vector3 at, float intensity, float range)
        {
            if (!Application.isPlaying) return;
            var l = lights[i];
            if (intensity <= 0.02f) { if (l) l.enabled = false; return; }
            if (!l)
            {
                l = new GameObject("Luz_Revelado_" + i).AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.type = LightType.Point; l.color = lightColor; l.shadows = LightShadows.None;
                lights[i] = l;
            }
            l.enabled = true; l.transform.position = at; l.intensity = intensity; l.range = Mathf.Max(range, 3f);
        }
    }
}
