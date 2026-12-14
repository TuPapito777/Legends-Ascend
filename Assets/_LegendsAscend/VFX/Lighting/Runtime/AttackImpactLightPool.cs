using UnityEngine;

namespace LegendsAscend.Vfx.Lighting
{
    // All lights are created by the editor setup, never by a combat callback.
    public sealed class AttackImpactLightPool : MonoBehaviour
    {
        public Light[] Lights = new Light[3];
        readonly float[] ages = new float[3], peaks = new float[3], durations = new float[3], rises = new float[3];
        readonly Vector3[] positions = new Vector3[3];
        public int Replaced { get; private set; }
        public void Pulse(Vector3 point, Color color, float peak, float range, float duration, float rise = 0f)
        {
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < 3 && i < Lights.Length; i++)
            {
                if (!Lights[i]) continue;
                if (!Lights[i].enabled) { slot = i; break; }
                if (ages[i] > oldest) { oldest = ages[i]; slot = i; }
            }
            if (slot < 0) return;
            var light = Lights[slot];
            if (light.enabled) Replaced++;
            light.transform.position = point; light.color = color;
            positions[slot] = point;
            light.range = Mathf.Clamp(range, .05f, 5f); peaks[slot] = Mathf.Max(0, peak); rises[slot] = Mathf.Max(0, rise);
            light.intensity = rises[slot] > 0 ? 0 : peaks[slot];
            light.enabled = true; ages[slot] = 0;
            durations[slot] = Mathf.Max(.01f, duration);
        }
        void LateUpdate()
        {
            for (int i = 0; i < 3 && i < Lights.Length; i++)
            {
                var light = Lights[i]; if (!light || !light.enabled) continue;
                light.transform.position = positions[i];
                ages[i] += Time.deltaTime;
                // subida corta (pico con la pasada visible de la hoja) y caída cuadrática sin corte
                if (ages[i] < rises[i]) { light.intensity = peaks[i] * Mathf.Sin(ages[i] / rises[i] * Mathf.PI * .5f); continue; }
                float t = Mathf.Clamp01((ages[i] - rises[i]) / durations[i]);
                light.intensity = peaks[i] * (1f - t) * (1f - t);
                if (t >= 1) light.enabled = false;
            }
        }
        public void Clear()
        { foreach (var light in Lights) if (light) { light.intensity = 0; light.enabled = false; } }
        void OnDisable() => Clear();
    }
}
