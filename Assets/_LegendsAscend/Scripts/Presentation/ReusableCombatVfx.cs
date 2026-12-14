using System.Collections.Generic;
using UnityEngine;
using LegendsAscend.Combat;

namespace LegendsAscend.Presentation
{
    public sealed class ReusableCombatVfx : MonoBehaviour, ICombatFeedback
    {
        [SerializeField] IntegrationVfxLibrary library;
        [SerializeField] Transform hand;
        const int Capacity = 16;
        sealed class Lease { public GameObject source, instance; public float until; public ParticleSystem[] systems; public TrailRenderer[] trails; }
        readonly List<Lease> leases = new List<Lease>();
        public IntegrationVfxLibrary Library => library;
        public int Played { get; private set; }
        public int Allocated => leases.Count;
        public void Configure(IntegrationVfxLibrary data, Transform weaponHand) { library = data; hand = weaponHand; }
        // Instantiate each effect while the scene loads, not on its first use in combat.
        void Start()
        {
            if (library == null) return;
            foreach (var prefab in new[] { library.Slash, library.Impact, library.Charge, library.Projectile, library.Tornado, library.Pull, library.Explosion, library.Energy, library.DashTrail, library.DashStart, library.DashEnd }) Warm(prefab);
            if (library.CutSlashes != null) foreach (var prefab in library.CutSlashes) Warm(prefab);
            if (library.CutImpacts != null) foreach (var prefab in library.CutImpacts) Warm(prefab);
        }
        void Warm(GameObject prefab)
        {
            if (prefab == null || leases.Count >= Capacity) return;
            foreach (var lease in leases) if (lease.source == prefab) return;
            leases.Add(Create(prefab));
        }
        Lease Create(GameObject prefab)
        {
            var obj = Instantiate(prefab, transform); obj.SetActive(false);
            return new Lease { source = prefab, instance = obj, systems = obj.GetComponentsInChildren<ParticleSystem>(true), trails = obj.GetComponentsInChildren<TrailRenderer>(true) };
        }
        public GameObject Play(GameObject prefab, Vector3 position, Quaternion rotation, float scale = 1, float seconds = 1.5f, Transform parent = null)
        {
            if (prefab == null) return null;
            Lease item=null;foreach(var lease in leases)if(lease.source==prefab&&lease.instance!=null&&!lease.instance.activeSelf){item=lease;break;}
            if (item == null && leases.Count < Capacity)
            {
                item = Create(prefab); leases.Add(item);
            }
            if (item == null)
            {
                foreach(var candidate in leases)if(candidate.instance!=null&&!candidate.instance.activeSelf){item=candidate;break;}
                // Never evict a live effect (a projectile or tornado may still own its transform).
                if(item==null)return null;
                if (item.source != prefab)
                {
                    Destroy(item.instance); item.instance = Instantiate(prefab, transform); item.source = prefab;
                    item.systems = item.instance.GetComponentsInChildren<ParticleSystem>(true);
                    item.trails=item.instance.GetComponentsInChildren<TrailRenderer>(true);item.instance.SetActive(false);
                }
            }
            foreach (var ps in item.systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach(var trail in item.trails)trail.Clear();
            item.instance.transform.SetParent(parent, true);
            item.instance.transform.SetPositionAndRotation(position, rotation); item.instance.transform.localScale = Vector3.one * scale;
            item.instance.SetActive(true); foreach (var ps in item.systems) ps.Play(false);
            item.until = Time.time + Mathf.Clamp(seconds, 0.05f, 5); Played++; return item.instance;
        }
        void Update()
        {
            foreach (var item in leases)
                if (item.instance != null && item.instance.activeSelf && Time.time >= item.until)
                { item.instance.transform.SetParent(transform, true); item.instance.SetActive(false); }
        }
        public void OnStyleChanged(CombatStyleDefinition style) { }
        public void OnAttackStarted(AttackContext context) { }
        public void OnAttackPhaseChanged(AttackContext context, AttackPhase phase)
        {
            if (phase == AttackPhase.Active && context.StyleName == "Sword")
                Play(library.Slash, hand != null ? hand.position : transform.position + Vector3.up, transform.rotation, 0.7f, 0.65f);
        }
        public void OnImpact(AttackContext context, DamageReport report)
        { if (report.Applied) Play(library.Impact, report.Request.Point, Quaternion.identity, 0.45f, 1); }
        public void OnAttackFinished(AttackContext context, bool cancelled) { }
        void OnDisable()
        { foreach (var item in leases) if (item.instance != null) { item.instance.transform.SetParent(transform, true); item.instance.SetActive(false); } }
        void OnDestroy() { foreach (var item in leases) if (item.instance != null) Destroy(item.instance); }
    }
}
