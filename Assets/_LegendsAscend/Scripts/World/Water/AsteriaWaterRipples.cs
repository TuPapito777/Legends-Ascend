using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.World.Water
{
    /// <summary>
    /// Interacción del jugador con el agua (decisión del usuario 05-12-2026): simulación de anillos en GPU que
    /// sigue al jugador (_LA_RippleTex/_LA_RippleArea para AsteriaWaterAnime), estela al moverse en el agua,
    /// anillos suaves en reposo y salpicadura al caer. Solo presentación: no cambia movimiento, saltos ni daño.
    /// Valores provisionales y editables.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AsteriaWaterRipples : MonoBehaviour
    {
        public Transform follow;
        public Material simulation;
        public Material splashMaterial;
        [Min(8)] public float areaSize = 40f;
        [Range(64, 1024)] public int resolution = 384;
        [Range(0.9f, 1f)] public float damping = 0.988f;
        [Tooltip("Pasos de simulación por segundo")] public float stepRate = 60f;
        public float wakeInterval = 0.08f, wakeStrength = 0.55f, idleInterval = 1.4f, idleStrength = 0.18f;
        public float splashSpeed = 3.5f, splashStrength = 1.4f;

        static readonly Queue<Vector4> drops = new Queue<Vector4>();
        static readonly int RippleTex = Shader.PropertyToID("_LA_RippleTex"), RippleArea = Shader.PropertyToID("_LA_RippleArea");
        static readonly int ShiftId = Shader.PropertyToID("_Shift"), DampingId = Shader.PropertyToID("_Damping"), DropId = Shader.PropertyToID("_Drop");

        RenderTexture a, b;
        Vector2 centre;
        float accum, wakeTimer, idleTimer;
        Vector3 lastPos; bool wasInWater; float lastY, vy;
        ParticleSystem splash;

        /// <summary>Añade un anillo en el agua (radio en metros, fuerza ~0,2 suave … 3 fuerte). Para combate, dash, objetos.</summary>
        public static void Splash(Vector3 position, float strength, float radius = 0.6f) => drops.Enqueue(new Vector4(position.x, position.z, radius, strength));

        void OnEnable()
        {
            if (!Application.isPlaying || !simulation) return;
            a = Create(); b = Create();
            if (!follow)
            {
                var cc = FindAnyObjectByType<CharacterController>();
                if (cc) follow = cc.transform;
            }
            centre = follow ? new Vector2(follow.position.x, follow.position.z) : Vector2.zero;
            if (follow) { lastPos = follow.position; lastY = lastPos.y; }
            splash = BuildSplash();
            Publish();
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(RippleArea, Vector4.zero);
            if (RenderTexture.active==a || RenderTexture.active==b) RenderTexture.active=null;
            if (a) { a.Release(); Destroy(a); }
            if (b) { b.Release(); Destroy(b); }
            if (splash) Destroy(splash.gameObject);
        }

        RenderTexture Create()
        {
            var rt = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.RGHalf) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Agua_Anillos" };
            rt.Create();
            var prev = RenderTexture.active; RenderTexture.active = rt; GL.Clear(false, true, Color.clear); RenderTexture.active = prev;
            return rt;
        }

        float Texel => areaSize / resolution;

        void Update()
        {
            if (!a) return;
            float dt = Time.deltaTime;
            var hero=LegendsAscend.Personajes.PersonajeJugable.TransformActivo;
            if (hero && follow!=hero){
                follow=hero;
                lastPos=follow.position;
                lastY=lastPos.y;
                wasInWater=false;
            }
            if (follow) Interact(dt);

            // Seguir al jugador moviendo el área en texels enteros (sin emborronar los anillos).
            Vector2 shift = Vector2.zero;
            if (follow)
            {
                var target = new Vector2(follow.position.x, follow.position.z);
                var delta = target - centre;
                var texels = new Vector2(Mathf.Round(delta.x / Texel), Mathf.Round(delta.y / Texel));
                if (texels != Vector2.zero) { centre += texels * Texel; shift = texels / resolution; }
            }

            while (drops.Count > 0)
            {
                var d = drops.Dequeue();
                var uv = (new Vector2(d.x, d.y) - centre) / areaSize + Vector2.one * 0.5f;
                if (uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1) continue;
                simulation.SetVector(DropId, new Vector4(uv.x, uv.y, d.z / areaSize, d.w));
                Graphics.Blit(a, b, simulation, 1); Swap();
            }

            accum = Mathf.Min(accum + dt * stepRate, 4f);
            bool first = true;
            while (accum >= 1f)
            {
                accum -= 1f;
                simulation.SetVector(ShiftId, first ? shift : Vector2.zero);
                simulation.SetFloat(DampingId, damping);
                Graphics.Blit(a, b, simulation, 0); Swap();
                first = false;
            }
            if (first && shift != Vector2.zero)   // sin paso este cuadro: aplicar el desplazamiento igualmente
            {
                simulation.SetVector(ShiftId, shift); simulation.SetFloat(DampingId, 1f);
                Graphics.Blit(a, b, simulation, 0); Swap();
            }
            Publish();
        }

        void Swap() { var t = a; a = b; b = t; }

        void Publish()
        {
            Shader.SetGlobalTexture(RippleTex, a);
            Shader.SetGlobalVector(RippleArea, new Vector4(centre.x, centre.y, 1f / areaSize, Texel));
        }

        void Interact(float dt)
        {
            var pos = follow.position;
            if (dt > 0) vy = Mathf.Lerp(vy, (pos.y - lastY) / dt, 0.5f);
            lastY = pos.y;
            var horizontal = new Vector2(pos.x - lastPos.x, pos.z - lastPos.z);
            float speed = dt > 0 ? horizontal.magnitude / dt : 0;
            lastPos = pos;

            bool inWater = AsteriaWaterSurface.Sample(pos, out float level) && pos.y < level + 0.08f && pos.y > level - 2.6f;
            if (inWater)
            {
                var feet = new Vector3(pos.x, level, pos.z);
                if (!wasInWater && vy < -splashSpeed) { Splash(feet, splashStrength, 1.2f); Burst(feet, 26); }
                wakeTimer -= dt; idleTimer -= dt;
                if (speed > 0.4f && wakeTimer <= 0)
                {
                    wakeTimer = wakeInterval;
                    Splash(feet, wakeStrength * Mathf.Clamp(speed / 5f, 0.35f, 1.6f), 0.55f);
                    if (speed > 6f) Burst(feet, 3);
                }
                else if (speed <= 0.4f && idleTimer <= 0) { idleTimer = idleInterval; Splash(feet, idleStrength, 0.7f); }
            }
            wasInWater = inWater;
        }

        void Burst(Vector3 at, int count)
        {
            if (!splash) return;
            splash.transform.position = at;
            splash.Emit(count);
        }

        ParticleSystem BuildSplash()
        {
            if (!splashMaterial) return null;
            var go = new GameObject("Agua_Salpicaduras");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 300;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.85f, 0.97f, 1f, 0.9f);
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 28f; shape.radius = 0.35f;
            shape.rotation = new Vector3(-90, 0, 0);
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = splashMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }
    }
}
