using LegendsAscend.SwordThrow.Vfx;
using LegendsAscend.Testing;
using LegendsAscend.VFX.CombatFX;
using UnityEngine;

namespace LegendsAscend.Vfx.Locomotion
{
    /// <summary>
    /// Capa de "sensación de juego" sobre LocomotionVfx (02-12-2026). Solo presentación: escucha Landed/Jumped de
    /// ProtagonistaTestLocomotion y lee su telemetría; nunca cambia movimiento, saltos, dash ni daño.
    ///  · Aterrizaje: anillo de polvo, esquirlas y soplo de aire que crecen con la altura de caída; en caída dura,
    ///    onda de distorsión suave y sacudida leve de cámara. Las caídas cortas las cubre ya LocomotionVfx.
    ///  · Salto desde la pared: polvo contra la pared y ráfaga de aire.
    ///  · Carrera rápida: líneas de viento alrededor del cuerpo, más densas cuanto más rápido.
    /// Valores provisionales.
    /// </summary>
    [DefaultExecutionOrder(10002), DisallowMultipleComponent]
    public sealed class GameFeelVfx : MonoBehaviour
    {
        public ProtagonistaTestLocomotion Source;
        public LocoVfxSpawner Spawner;
        public SurfaceVfxResolver Surfaces;
        public ZCameraImpulse CameraImpulse;
        [Tooltip("Shader de la distorsión de pantalla (para que entre en la build).")] public Shader WarpShader;
        public Transform Hips;

        [Header("Aterrizaje (m de caída)")]
        [Min(0)] public float MinFallHeight = 2.2f;   // por encima del salto normal en llano (1,6 m): ese solo lleva el polvo sutil de LocomotionVfx
        [Min(0.1f)] public float FullFallHeight = 6f;
        [Range(0, 0.08f)] public float HardShake = 0.03f;
        public bool HardLandingWarp = true;

        [Header("Viento en carrera")]
        [Min(0)] public float WindStartSpeed = 7f;
        [Min(0.1f)] public float WindFullSpeed = 11f;
        [Min(0.02f)] public float WindInterval = 0.05f;
        public Color WindColor = new Color(.85f, .9f, 1f, .32f);

        readonly RaycastHit[] hits = new RaycastHit[8];
        float nextWind;
        bool subscribed;

        void OnEnable()
        {
            if (!Source) Source = GetComponentInParent<ProtagonistaTestLocomotion>();
            if (!Spawner) Spawner = GetComponent<LocoVfxSpawner>();
            if (!Source || subscribed) return;
            Source.Landed += OnLanded; Source.Jumped += OnJumped; subscribed = true;
        }

        void OnDisable()
        {
            if (Source && subscribed) { Source.Landed -= OnLanded; Source.Jumped -= OnJumped; }
            subscribed = false;
        }

        bool Ready => Source && Spawner && Spawner.profile && isActiveAndEnabled;

        bool Ground(Vector3 from, Vector3 dir, float dist, out RaycastHit hit)
        {
            hit = default;
            int n = Physics.RaycastNonAlloc(from, dir, hits, dist, Spawner.profile.surfaceMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (hits[i].collider && !hits[i].collider.transform.IsChildOf(Source.transform) && hits[i].distance < best) { best = hits[i].distance; hit = hits[i]; }
            // 07-12-2026: bajo el agua no hay polvo de suelo (AsteriaWaterRipples pone las salpicaduras)
            if (best < float.MaxValue && LegendsAscend.World.Water.AsteriaWaterSurface.Sample(hit.point, out float level) && level > hit.point.y + .02f) return false;
            return best < float.MaxValue;
        }

        Color DustColor(Collider c)
        {
            var p = Spawner.profile;
            return Surfaces ? Surfaces.ColorFor(Surfaces.Resolve(c), p) : p.neutralDust;
        }

        static void Basis(Vector3 n, out Vector3 a, out Vector3 b)
        {
            a = Vector3.Cross(n, Mathf.Abs(n.y) > .9f ? Vector3.right : Vector3.up).normalized; b = Vector3.Cross(n, a);
        }

        void OnLanded(float fallHeight, bool hard)
        {
            if (!Ready || fallHeight < MinFallHeight) return;
            if (!Ground(Source.transform.position + Vector3.up * .4f, Vector3.down, 1.4f, out var hit)) return;
            float k = Mathf.Clamp01(Mathf.InverseLerp(MinFallHeight, FullFallHeight, fallHeight));
            if (hard) k = Mathf.Max(k, .7f);
            Color dust = DustColor(hit.collider);
            Basis(hit.normal, out var a, out var b);
            Vector3 c = hit.point + hit.normal * .05f;
            // anillo de polvo irregular: radio, velocidad y tamaño varían para que no sea un círculo limpio
            int ring = Mathf.RoundToInt(Mathf.Lerp(10, 22, k));
            for (int i = 0; i < ring; i++)
            {
                float t = (i + Random.Range(-.35f, .35f)) / ring * Mathf.PI * 2f;
                Vector3 d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                float sp = Mathf.Lerp(1.6f, 5.2f, k) * Random.Range(.7f, 1.25f);
                Spawner.Emit(LocoEffect.Dust, c + d * Random.Range(.1f, .3f), hit.normal, d * sp + hit.normal * Random.Range(.1f, .6f),
                    dust, 1f, 1, Mathf.Lerp(.3f, .6f, k) * Random.Range(.8f, 1.2f), Mathf.Lerp(.45f, .9f, k));
            }
            // soplo de aire rasante (líneas estiradas) y esquirlas en caídas grandes
            int air = Mathf.RoundToInt(Mathf.Lerp(6, 16, k));
            for (int i = 0; i < air; i++)
            {
                float t = Random.value * Mathf.PI * 2f; Vector3 d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                Spawner.Emit(LocoEffect.Air, c + d * .2f, hit.normal, d * Mathf.Lerp(4f, 9f, k), new Color(.9f, .92f, 1f, .35f), 1f, 1, .06f, .18f);
            }
            if (k > .35f) Spawner.Emit(LocoEffect.Rock, c, hit.normal, hit.normal * (1.5f + 2.5f * k), dust, k, Mathf.RoundToInt(4 + 8 * k), .05f, .45f);
            if (hard)
            {
                if (CameraImpulse) CameraImpulse.Kick(HardShake * Mathf.Lerp(.7f, 1f, k));
                if (HardLandingWarp)
                    CombatFxScreenWarp.Play(hit.point, new CombatFxWarpSettings
                    {
                        Duration = .35f, RingEndRadius = .35f + .2f * k, RingThickness = .045f, Refraction = .012f + .01f * k,
                        RadialBlur = 0f, RadialBlurRadius = .3f, RadialBlurPortion = .2f, Chromatic = .25f, Rim = new Color(0, 0, 0, 0)
                    }, WarpShader);
            }
        }

        void OnJumped(int kind)
        {
            if (!Ready || kind != 2) return;   // el despegue desde el suelo ya lo cubre LocomotionVfx
            Vector3 n = Source.WallRunNormal.sqrMagnitude > .01f ? Source.WallRunNormal : -Source.transform.forward;
            Vector3 origin = (Hips ? Hips.position : Source.transform.position + Vector3.up);
            if (Ground(origin + n * .3f, -n, 1.2f, out var hit))
            {
                Color dust = DustColor(hit.collider);
                Spawner.Emit(LocoEffect.Dust, hit.point + hit.normal * .05f, hit.normal, hit.normal * 1.5f, dust, 1f, 12, .3f, .5f);
                Spawner.Emit(LocoEffect.Rock, hit.point + hit.normal * .05f, hit.normal, hit.normal * 2f, dust, .8f, 6, .04f, .35f);
            }
            Basis(n, out var a, out var b);
            for (int i = 0; i < 10; i++)
            {
                float t = i / 10f * Mathf.PI * 2f; Vector3 d = a * Mathf.Cos(t) + b * Mathf.Sin(t);
                Spawner.Emit(LocoEffect.Air, origin, n, (d + n * .6f) * 4f, new Color(.9f, .92f, 1f, .35f), 1f, 1, .05f, .16f);
            }
        }

        void LateUpdate()
        {
            if (!Ready) return;
            nextWind -= Time.deltaTime;
            if (nextWind > 0f) return;
            nextWind = WindInterval;
            Vector3 v = Source.HorizontalVelocity; float speed = v.magnitude;
            float k = Mathf.InverseLerp(WindStartSpeed, Mathf.Max(WindStartSpeed + .01f, WindFullSpeed), speed);
            if (k <= 0f) return;
            Vector3 fwd = v / speed, side = Vector3.Cross(Vector3.up, fwd);
            Vector3 centre = (Hips ? Hips.position : Source.transform.position + Vector3.up);
            int n = Mathf.RoundToInt(Mathf.Lerp(1, 4, k));
            for (int i = 0; i < n; i++)
            {
                float ang = Random.value * Mathf.PI * 2f, r = Random.Range(.45f, 1.1f);
                Vector3 off = side * (Mathf.Cos(ang) * r) + Vector3.up * (Mathf.Sin(ang) * r * .8f) + fwd * Random.Range(.2f, 1.2f);
                Color c = WindColor; c.a *= k;
                Spawner.Emit(LocoEffect.Air, centre + off, Vector3.up, -fwd * Mathf.Lerp(10f, 18f, k) + v, c, 1f, 1, .035f, .12f);
            }
        }
    }
}
