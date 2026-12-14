using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using UnityEngine;

namespace LegendsAscend.SkillV
{
    // Gameplay side of skill V (user request 25-11), listening to SkillVAbility only:
    //  windup (Started): every living enemy inside Radius (line of sight) is held in the electrocution CC;
    //  cuts (Vanished -> Finale): keep the CC while applying light hits every CutInterval.
    //  final (FinalImpact): one critical "SkillV.Final" each: the receiver knocks them down and, on the bounce, launches
    //       them away from the protagonist (CombatReactionSettings.CriticalLaunchAttacks), leaving time for Z or C.
    // A target entering the visible radius mid-cast receives only the remaining cuts.
    [DefaultExecutionOrder(12560), DisallowMultipleComponent]
    public sealed class SkillVTargets : MonoBehaviour
    {
        public SkillVAbility Ability;
        [Header("Provisional")]
        [Min(.5f)] public float Radius = 5f;
        [Min(.05f)] public float CutInterval = .14f;
        [Min(0f)] public float CutDamage = 2f, FinalDamage = 30f;
        public LayerMask Mask = ~0;

        readonly List<IDamageable> targets = new List<IDamageable>();
        readonly List<EnemyElectrocution> held = new List<EnemyElectrocution>();
        readonly Collider[] buffer = new Collider[48];
        readonly RaycastHit[] los = new RaycastHit[12];
        bool collecting, cutting; float nextCut; uint swing = 50000;
        public int CutHits { get; private set; }
        public int FinalHits { get; private set; }
        public int Targets => targets.Count;

        void Awake() { if (!Ability) Ability = GetComponent<SkillVAbility>(); }
        void OnEnable()
        {
            if (!Ability) return;
            Ability.Started += OnStarted; Ability.Vanished += OnVanished; Ability.FinalImpact += OnFinal; Ability.Finished += OnFinished;
        }
        void OnDisable()
        {
            if (Ability) { Ability.Started -= OnStarted; Ability.Vanished -= OnVanished; Ability.FinalImpact -= OnFinal; Ability.Finished -= OnFinished; }
            OnFinished();
        }

        void OnStarted()
        {
            targets.Clear(); ReleaseCC(); cutting = false; collecting=true;
            Collect();
        }

        void Collect()
        {
            Vector3 c = transform.position + Vector3.up * .9f;
            int n = Physics.OverlapSphereNonAlloc(c, Radius, buffer, Mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var d = buffer[i] ? buffer[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || targets.Contains(d)) continue;
                if (d.DamageRoot.GetComponentInParent<Personajes.PersonajeJugable>() || Occluded(c, d.DamageRoot)) continue;
                var cc = d.DamageRoot.GetComponent<EnemyElectrocution>();
                // held by another ability's CC (X/Z): V never steals or ends it, and its hits would land without any
                // reaction (the CC pauses the receiver), so that enemy is left out of V
                if (cc && cc.Active && cc.Owner != this) continue;
                targets.Add(d);
                if (cc && cc.Begin(this, transform)) held.Add(cc);   // CC during the windup (always on the ground)
            }
        }

        void OnVanished() { cutting = true; nextCut = Time.time; }

        void Update()
        {
            if (!collecting) return;
            if (!Ability || !Ability.isActiveAndEnabled || !Ability.IsActive) { OnFinished(); return; }
            if (Time.deltaTime<=0) return;
            Collect();
            if (!cutting || Ability.State != SkillVAbility.Phase.Slashing) return;
            // fixed rhythm (no drift); a long frame catches up on the cuts it missed, bounded
            for (int k = 0; k < 4 && Time.time >= nextCut; k++)
            {
                nextCut += CutInterval; swing++;
                foreach (var d in targets) if (Strike(d, "SkillV.Cut", CutDamage, false)) CutHits++;
            }
            if (Time.time >= nextCut) nextCut = Time.time + CutInterval;
        }

        void OnFinal()
        {
            Collect(); collecting = cutting = false; ReleaseCC(); swing++;
            foreach (var d in targets) if (Strike(d, "SkillV.Final", FinalDamage, true)) FinalHits++;
        }

        bool Strike(IDamageable d, string attack, float amount, bool critical)
        {
            // IDamageable retains the managed wrapper after a defeated enemy despawns.
            if (d == null || (d is UnityEngine.Object obj && !obj) || !d.IsAlive || !d.DamageRoot) return false;
            Vector3 p = d.DamageRoot.position + Vector3.up * .9f;
            return d.TakeDamage(new DamageRequest(gameObject, swing, attack, amount, p, critical)).Applied;
        }

        void OnFinished() { collecting = cutting = false; ReleaseCC(); targets.Clear(); }

        // A teleport beyond the field must also release the queued cuts and finisher.
        internal void ReleaseEscaped(EnemyElectrocution cc)
        {
            if (!cc || cc.Owner != this) return;
            targets.Remove(cc.Health);
            held.Remove(cc);
            cc.End(this);
        }

        void ReleaseCC() { foreach (var cc in held) if (cc) cc.End(this); held.Clear(); }

        bool Occluded(Vector3 from, Transform receiver)
        {
            Vector3 d = receiver.position + Vector3.up * .9f - from; float len = d.magnitude; if (len < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, los, len, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = los[i].collider ? los[i].collider.transform : null;
                if (!t || t.IsChildOf(transform) || t.IsChildOf(receiver)) continue;
                return true;
            }
            return false;
        }
    }
}
