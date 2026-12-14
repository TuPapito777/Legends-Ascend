using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Tower
{
    /// <summary>Charca de lava: daña periódicamente a cualquier Health que esté encima (jugador y enemigos).</summary>
    public sealed class LavaZone : MonoBehaviour
    {
        public float Radius = 3f;
        [Tooltip("Daño por segundo (provisional).")] public float DamagePerSecond = 22f;
        public float Tick = 0.25f;
        [Tooltip("1 = sin ralentizar. <1 ralentiza al jugador mientras está dentro (agua helada, zarzas).")]
        public float SlowFactor = 1f;
        float next; uint swing;
        static readonly Collider[] buffer = new Collider[32];
        readonly HashSet<Health> seen = new HashSet<Health>();

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + Tick;
            Vector3 c = transform.position;
            int n = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * 0.2f, c + Vector3.up * 1.4f, Radius, buffer, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear(); swing++;
            for (int i = 0; i < n; i++)
            {
                var h = buffer[i].GetComponentInParent<Health>();
                if (!h || !h.IsAlive || !seen.Add(h)) continue;
                Vector3 p = h.transform.position;
                if (p.y > c.y + 1.2f || new Vector2(p.x - c.x, p.z - c.z).magnitude > Radius) continue;
                h.TakeDamage(new DamageRequest(gameObject, swing, "Env.Lava", DamagePerSecond * Tick, p));
                if (SlowFactor < 1f) PlayerSlow.Apply(h.gameObject, SlowFactor, Tick + 0.1f);
            }
        }
    }

    /// <summary>Lluvia de meteoritos: marca un círculo en el suelo cerca del jugador y, tras el aviso, impacta.</summary>
    public sealed class MeteorShower : MonoBehaviour
    {
        public Transform Target;
        public float Every = 4f, Telegraph = 1.4f, Radius = 3.2f, Damage = 30f, Scatter = 9f;
        public Material Warning, Rock;
        [Tooltip("Malla que cae (null = roca). Carámbanos, esporas o rayos según el bioma.")]
        public Mesh FallMesh;
        public Vector3 FallScale = Vector3.one * 1.1f;
        public bool Spin = true;
        public bool FireTrail;
        public Color FlashColor = new Color(1f, 0.45f, 0.1f);
        public string AttackName = "Tower.Meteor";
        float next;
        uint swing;

        void Start() { next = Time.time + Every; }

        void Update()
        {
            if (!Target || Every <= 0f || Time.time < next) return;
            next = Time.time + Every * Random.Range(0.75f, 1.25f);
            Vector2 off = Random.insideUnitCircle * Scatter;
            Vector3 aim = Target.position + new Vector3(off.x, 0, off.y);
            if (!Physics.Raycast(aim + Vector3.up * 30f, Vector3.down, out var hit, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return;
            StartCoroutine(Fall(hit.point));
        }

        System.Collections.IEnumerator Fall(Vector3 point)
        {
            var mark = new GameObject("AvisoMeteorito");
            mark.transform.position = point + Vector3.up * 0.04f;
            mark.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Frustum(16, Radius, Radius, 0.02f, 0f, new System.Random(1));
            var mr = mark.AddComponent<MeshRenderer>(); mr.sharedMaterial = Warning;
            var rock = new GameObject("Meteorito");
            rock.AddComponent<MeshFilter>().sharedMesh = FallMesh ? FallMesh : LowPolyMesh.Rock(new System.Random(Random.Range(0, 9999)), 0.3f);
            rock.AddComponent<MeshRenderer>().sharedMaterial = Rock;
            rock.transform.localScale = FallScale;
            Vector3 from = point + new Vector3(Random.Range(-8f, 8f), 34f, Random.Range(-8f, 8f));
            float t = 0f, nextFlame=0;
            while (t < Telegraph)
            {
                t += Time.deltaTime; float k = t / Telegraph;
                mark.transform.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, k), 1f, Mathf.Lerp(0.3f, 1f, k));
                rock.transform.position = Vector3.Lerp(from, point, k * k);
                if (FireTrail && t>=nextFlame)
                {
                    nextFlame=t+.055f;
                    var pos=rock.transform.position;
                    using(RefFx.Tint(new Color(2.2f,.57f,.07f),new Color(1,.09f,.02f)))
                    {
                        RefFx.Glow(pos,.78f,1.9f,.17f,1.3f);
                        RefFx.Smoke(pos,3,.82f,.41f,Vector3.up*1.6f,.93f);
                        RefFx.Sparks(pos,4,1,5,.24f,Vector3.up,.72f,.045f);
                    }
                }
                if (Spin) rock.transform.Rotate(240f * Time.deltaTime, 160f * Time.deltaTime, 0f);
                yield return null;
            }
            swing++;
            foreach (var c in Physics.OverlapSphere(point, Radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = c.GetComponentInParent<Health>();
                if (h && h.IsAlive) h.TakeDamage(new DamageRequest(gameObject, swing, AttackName, Damage, point));
            }
            if(FireTrail)
            {
                using(RefFx.Tint(new Color(2.4f,.72f,.1f),new Color(1,.1f,.03f)))
                {
                    RefFx.Sparks(point,36,3,14,.56f,Vector3.up,1,.07f);
                    RefFx.Smoke(point,14,1.6f,.85f,Vector3.up*2,1.4f);
                    RefFx.Ring(point+Vector3.up*.1f,Vector3.up,.1f,Radius,.46f,true,1.4f,false);
                }
            }
            var flash = new GameObject("ImpactoMeteorito"); flash.transform.position = point + Vector3.up;
            var l = flash.AddComponent<Light>(); l.type = LightType.Point; l.color = FlashColor; l.range = 10f; l.intensity = 6f;
            Destroy(mark); Destroy(rock, 0.05f); Destroy(flash, 0.25f);
        }
    }

    /// <summary>Ralentiza temporalmente al protagonista (multiplica su velocidad máxima de carrera) y lo restaura solo.</summary>
    public sealed class PlayerSlow : MonoBehaviour
    {
        Testing.ProtagonistaTestLocomotion loco; float baseRun, baseLaunch, until, factor = 1f;

        public static void Apply(GameObject target, float factor, float seconds)
        {
            var loco = target.GetComponentInParent<Testing.ProtagonistaTestLocomotion>();
            if (!loco) return;   // solo el jugador; los enemigos no se ralentizan
            var s = loco.GetComponent<PlayerSlow>();
            if (!s) { s = loco.gameObject.AddComponent<PlayerSlow>(); s.loco = loco; s.baseRun = loco.runSpeed; s.baseLaunch = loco.launchSpeed; s.factor = 1f; }
            else if (!Mathf.Approximately(loco.runSpeed, s.baseRun * s.factor))
            { s.baseRun = loco.runSpeed / Mathf.Max(0.05f, s.factor); s.baseLaunch = loco.launchSpeed / Mathf.Max(0.05f, s.factor); }   // otro sistema cambió la base
            s.factor = factor; s.until = Time.time + seconds;   // el último charco manda; al salir se restaura enseguida
            loco.runSpeed = s.baseRun * s.factor; loco.launchSpeed = s.baseLaunch * s.factor;
        }

        void Update()
        {
            if (Time.time < until || !loco) return;
            loco.runSpeed = baseRun; loco.launchSpeed = baseLaunch; factor = 1f;
            Destroy(this);
        }

        void OnDestroy() { if (loco) { loco.runSpeed = baseRun; loco.launchSpeed = baseLaunch; } }
    }
}
