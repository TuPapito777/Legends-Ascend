using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.FistZ;
using LegendsAscend.Presentation.SwordInvocation;
using UnityEngine;

namespace LegendsAscend.FistCombo
{
    /// <summary>
    /// Única autoridad de contactos del combo de puños: un impacto por golpe y por IDamageable, en el tiempo de clip
    /// cada tiempo de Blow.Impacts. Nombres «Fist.Basic1..3», nunca críticos: no están en las listas de lanzamiento, deslizamiento
    /// ni remate de CombatReactionSettings, así que el enemigo hace la reacción de golpe normal (sin salir volando).
    /// </summary>
    [DefaultExecutionOrder(301), DisallowMultipleComponent]
    public sealed class FistComboDamage : MonoBehaviour
    {
        public const string AttackPrefix = "Fist.Basic";
        public FistComboAttack Combo;
        public FistComboSettings Settings;
        public Health Health;
        public event System.Action<Vector3, Vector3, int> Impact;   // punto, dirección, golpe 1..3

        int seen = -1, nextImpact; uint swing = 40000;
        readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        readonly Collider[] overlap = new Collider[32];
        readonly RaycastHit[] los = new RaycastHit[16];
        public int Hits { get; private set; }
        /// <summary>Contactos evaluados (con o sin receptor).</summary>
        public int Swings { get; private set; }

        void Update()
        {
            if (!Settings || !Combo || !Combo.IsAttacking || (Health && !Health.IsAlive)) return;
            var blow = Combo.CurrentBlow;
            if (blow == null || blow.Impacts == null) return;
            int i = Mathf.Max(0, Combo.CurrentAttack - 1);
            if (seen != Combo.AttackCount) { seen = Combo.AttackCount; nextImpact = 0; }
            // cada contacto de la ráfaga es un golpe propio: su swing y su deduplicación (un impacto por receptor)
            while (!Combo.IsEnding && nextImpact < blow.Impacts.Length && Combo.AttackTime >= blow.Impacts[nextImpact])
            {
                float dmg = blow.Damage != null && blow.Damage.Length > 0 ? blow.Damage[Mathf.Min(nextImpact, blow.Damage.Length - 1)] : 10f;
                nextImpact++; swing++; struck.Clear();
                Strike(i, dmg);
            }
        }

        void Strike(int i, float dmg)
        {
            Swings++;
            if (Settings.Lightning) Combo.ShowLightningHit();
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 origin = transform.position + Vector3.up * Settings.Height;
            Vector3 center = origin + fwd * Settings.Forward;
            int n = Physics.OverlapSphereNonAlloc(center, Settings.Radius, overlap, Settings.HitMask, QueryTriggerInteraction.Collide);
            for (int k = 0; k < n; k++)
            {
                var c = overlap[k];
                var d = c ? c.GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || transform.IsChildOf(d.DamageRoot) || !struck.Add(d)) continue;
                Vector3 point = c.ClosestPoint(center);
                if (Blocked(origin, point, d.DamageRoot)) continue;
                var report = d.TakeDamage(new DamageRequest(gameObject, swing, AttackPrefix + (i + 1), dmg, point, false));
                if (!report.Applied) continue;
                Hits++;
                if (Settings.Lightning)
                {
                    var reaction = d.DamageRoot.GetComponent<CombatReaction>();
                    bool last = i == Combo.BlowCount-1 && nextImpact == Combo.CurrentBlow.Impacts.Length;
                    float distance = last ? Settings.FinalPush : Settings.FirstPush + Settings.ExtraPush * (i + (nextImpact-1)*.5f);
                    if (reaction) reaction.SetNormalRecoilDistance(fwd,distance);
                }
                Combo.NotifyImpact(i + 1, d);
                Impact?.Invoke(point, fwd, i + 1);
            }
        }

        bool Blocked(Vector3 origin, Vector3 point, Transform target)
        {
            Vector3 dir = point - origin; float len = dir.magnitude;
            if (len < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(origin, dir / len, los, len, Settings.HitMask, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
                if (!los[k].transform.IsChildOf(transform) && !los[k].transform.IsChildOf(target)) return true;
            return false;
        }
    }

    /// <summary>
    /// Se instala sola al cargar cualquier escena en el jugador que tenga SwordInvocationController (el mismo que usa
    /// el combo de espada). No modifica escenas, prefabs ni Animator Controllers. Sin ajustes o clips no hace nada.
    /// </summary>
    public static class FistComboBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AddAll();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => AddAll();

        static void AddAll()
        {
            var settings = Resources.Load<FistComboSettings>(FistComboSettings.ResourcePath);
            if (!settings) return;
            foreach (var inv in Object.FindObjectsByType<SwordInvocationController>(FindObjectsInactive.Include))
                InstallOn(inv, settings);
        }

        /// <summary>Instala el combo de puños en el portador de la invocación (también lo usan las pruebas).</summary>
        public static FistComboAttack InstallOn(SwordInvocationController inv, FistComboSettings settings)
        {
            if (!inv || !inv.Animator || !inv.Body || !inv.Locomotion) return null;
            var existing = inv.GetComponent<FistComboAttack>();
            if (existing) return existing;
            var combo = inv.gameObject.AddComponent<FistComboAttack>();   // Awake sin referencias: no hace nada todavía
            combo.Settings = settings; combo.Animator = inv.Animator; combo.Body = inv.Body;
            combo.Locomotion = inv.Locomotion; combo.Invocation = inv; combo.FistZ = inv.GetComponent<FistZAbility>();
            if (!combo.Init()) { Object.Destroy(combo); return null; }
            var dmg = inv.gameObject.AddComponent<FistComboDamage>();
            dmg.Combo = combo; dmg.Settings = settings; dmg.Health = inv.GetComponentInParent<Health>();
            return combo;
        }
    }
}
