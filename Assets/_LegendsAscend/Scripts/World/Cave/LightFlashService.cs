using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.World
{
    [DisallowMultipleComponent]
    public sealed class LightFlashService : MonoBehaviour
    {
        static readonly List<LightFlashService> Services = new List<LightFlashService>();
        [SerializeField, Range(1,16)] int capacity = 4;
        struct Slot
        {
            public Light light;
            public float peak, elapsed, duration;
        }
        Slot[] slots;

        void OnEnable()
        {
            Services.Add(this);
            if (slots != null) return;
            slots = new Slot[Mathf.Clamp(capacity,1,16)];
            for (int i=0; i<slots.Length; i++)
            {
                var go = new GameObject("Destello " + (i+1));
                go.transform.SetParent(transform,false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.enabled = false;
                slots[i].light = light;
            }
        }

        void OnDisable()
        {
            Services.Remove(this);
            if (slots == null) return;
            foreach (var slot in slots) if (slot.light) slot.light.enabled = false;
        }

        public static void Flash(Vector3 position, Color color, float intensity, float radius, float duration)
            => Flash(SceneManager.GetActiveScene(),position,color,intensity,radius,duration);

        public static void Flash(Scene scene, Vector3 position, Color color, float intensity, float radius, float duration)
        {
            foreach (var service in Services)
                if (service && service.gameObject.scene == scene)
                {
                    service.Emit(position,color,intensity,radius,duration);
                    return;
                }
        }

        void Emit(Vector3 position, Color color, float intensity, float radius, float duration)
        {
            if (intensity <= 0 || radius <= 0 || duration <= 0) return;
            int chosen = 0;
            for (int i=0; i<slots.Length; i++)
            {
                if (!slots[i].light.enabled) { chosen = i; break; }
                if (slots[i].light.intensity < slots[chosen].light.intensity) chosen = i;
            }
            ref var s = ref slots[chosen];
            s.elapsed = 0;
            s.duration = duration;
            s.peak = intensity;
            s.light.transform.position = position;
            s.light.color = color;
            s.light.range = radius * CaveDarknessZone.FlashScale(gameObject.scene,position);
            s.light.intensity = intensity;
            s.light.enabled = true;
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        public void Advance(float deltaTime)
        {
            for (int i=0; i<slots.Length; i++)
            {
                ref var s = ref slots[i];
                if (!s.light.enabled) continue;
                s.elapsed += Mathf.Max(0,deltaTime);
                s.light.intensity = s.peak * (1-Mathf.SmoothStep(0,1,s.elapsed/s.duration));
                if (s.elapsed >= s.duration) s.light.enabled = false;
            }
        }

        void OnDestroy()
        {
            if (slots == null) return;
            foreach (var s in slots)
                if (s.light)
                {
                    if (Application.isPlaying) Destroy(s.light.gameObject);
                    else DestroyImmediate(s.light.gameObject);
                }
        }
    }
}
