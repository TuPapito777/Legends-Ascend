using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Clona un enemigo plantilla (desactivado en la escena) con la vida y el daño del piso. Los ScriptableObjects de
    /// cerebro y combo se duplican en memoria: los assets compartidos nunca se modifican.
    /// </summary>
    public sealed class EnemySpawner : MonoBehaviour
    {
        [Tooltip("ForestCreature configurado y DESACTIVADO en la escena (con Target = jugador).")]
        public GameObject Template;
        public Transform Player;

        public readonly List<Health> Alive = new List<Health>();
        public int Kills { get; private set; }
        public event System.Action<Health> EnemyDied;

        ForestBrainSettings brain; ForestComboSettings combo;
        // Arquetipos de criatura común (28-11-2026, provisional): Hondero (lanza rocas a distancia) desde el piso 2 y
        // Acechador (siempre embosca, salta más rápido, oye mejor) desde el 3. Mismo modelo, tinte distinto.
        public enum Archetype { Normal, Slinger, Stalker }
        [Tooltip("Probabilidad de que una criatura común nazca con arquetipo (pisos 2+). Provisional.")]
        [Range(0, 1)] public float ArchetypeChance = 0.35f;
        ForestBrainSettings slinger, stalker; int floorNumber;
        public int Slingers { get; private set; }
        public int Stalkers { get; private set; }
        [Tooltip("Tinte del bioma aplicado a los enemigos comunes (alfa 0 = sin tinte).")]
        public Color BiomeTint = new Color(1, 1, 1, 0);
        public float DropChance = -1f;
        static MaterialPropertyBlock block;

        public void Configure(FloorDefinition def)
        {
            floorNumber = def.Number;
            var tb = Template ? Template.GetComponent<ForestCreatureBrain>() : null;
            var tc = Template ? Template.GetComponentInChildren<ForestCreatureCombo>(true) : null;
            if (tb && tb.Settings)
            {
                brain = Instantiate(tb.Settings); brain.name = tb.Settings.name + "_Piso" + def.Number;
                brain.Speed *= def.SpeedMultiplier; brain.MaxFollowSpeed *= def.SpeedMultiplier;
                brain.BetweenCombos = def.BetweenCombos; brain.Detection = Mathf.Max(brain.Detection, 32f);
                brain.ThrowDamage *= def.DamageMultiplier;
                slinger = Instantiate(brain); slinger.name = brain.name + "_Hondero";
                slinger.PreferThrower = true; slinger.ThrowCooldown *= 0.6f; slinger.ThrowerStandOff = 5.5f; slinger.AmbushChance = 0f; slinger.EvadeChance = 0.6f;
                stalker = Instantiate(brain); stalker.name = brain.name + "_Acechador";
                stalker.AmbushChance = 1f; stalker.AmbushMinDistance = 8f; stalker.PounceBoost = 1.6f; stalker.HearRadius = 12f; stalker.EvadeChance = 0.55f;
            }
            if (tc && tc.Settings)
            {
                combo = Instantiate(tc.Settings); combo.name = tc.Settings.name + "_Piso" + def.Number;
                combo.Damage = (float[])combo.Damage.Clone();
                for (int i = 0; i < combo.Damage.Length; i++) combo.Damage[i] *= def.DamageMultiplier;
                // desde el piso 2: hasta 2 atacantes a la vez sobre el jugador (28-11-2026; antes desde el 3)
                if (def.Number >= 2) combo.MaxAttackersPerTarget = Mathf.Max(combo.MaxAttackersPerTarget, 2);
            }
        }

        public Health Spawn(Vector3 position, float health, EnemyRank rank, float scale = 1f, float damageScale = 1f, float speedScale = 1f, Color tint = default)
        {
            if (!Template) { Debug.LogError("EnemySpawner: falta la plantilla de enemigo.", this); return null; }
            if (NavMesh.SamplePosition(position, out var hit, 4f, NavMesh.AllAreas)) position = hit.position;
            Vector3 face = Player ? Vector3.ProjectOnPlane(Player.position - position, Vector3.up) : Vector3.forward;
            var rot = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face.normalized) : Quaternion.identity;
            // el planificador de rutas compartido vive fuera del enemigo: se coloca en el punto antes de clonar
            var tb = Template.GetComponent<ForestCreatureBrain>();
            if (tb && tb.Agent && !tb.Agent.transform.IsChildOf(Template.transform))
            {
                if (tb.Agent.isOnNavMesh) tb.Agent.Warp(position); else tb.Agent.transform.position = position;
            }
            bool wasActive = Template.activeSelf;
            Template.SetActive(false);   // el clon nace inactivo: Awake aún no ha creado la vida
            var go = Instantiate(Template, position, rot, transform);
            Template.SetActive(wasActive);
            go.name = (rank == EnemyRank.Boss ? "Guardian_" : "Criatura_") + (Alive.Count + Kills + 1);
            go.transform.localScale = Template.transform.localScale * scale;

            var b = go.GetComponent<ForestCreatureBrain>();
            var h = b && b.Health ? b.Health : go.GetComponentInChildren<Health>(true);
            if (h) h.InitializeMaximum(health);
            if (b)
            {
                b.Links = new ForestTraversalLink[0];
                var kind = PickArchetype(rank, speedScale);
                if (kind == Archetype.Slinger && slinger) { b.Settings = slinger; go.name += "_Hondero"; Slingers++; if (tint.a <= 0f) tint = new Color(1f, 0.88f, 0.5f, 1f); }
                else if (kind == Archetype.Stalker && stalker) { b.Settings = stalker; go.name += "_Acechador"; Stalkers++; if (tint.a <= 0f) tint = new Color(0.55f, 0.45f, 0.8f, 1f); }
                else if (brain)
                {
                    if (Mathf.Approximately(speedScale, 1f)) b.Settings = brain;
                    else { var s = Instantiate(brain); s.Speed *= speedScale; s.MaxFollowSpeed *= speedScale; s.BetweenCombos *= 1f / speedScale; b.Settings = s; }
                }
            }
            foreach (var c in go.GetComponentsInChildren<ForestCreatureCombo>(true))
            {
                if (!combo) continue;
                if (Mathf.Approximately(damageScale, 1f) && Mathf.Approximately(scale, 1f)) c.Settings = combo;
                else
                {
                    var s = Instantiate(combo); s.Damage = (float[])combo.Damage.Clone();
                    for (int i = 0; i < s.Damage.Length; i++) s.Damage[i] *= damageScale;
                    s.Range *= scale; s.StepInDistance *= scale; s.ClawRadius *= scale;
                    c.Settings = s;
                }
            }
            if (tint.a <= 0f) tint = BiomeTint;
            if (tint.a > 0f) Tint(go, tint);
            var reward = KillReward.Attach(go, rank, rank == EnemyRank.Boss ? 120 : rank == EnemyRank.Elite ? 25 : 6, rank == EnemyRank.Boss ? 1 : 0);
            if (DropChance >= 0f && rank == EnemyRank.Common) reward.DropChanceOverride = DropChance;
            go.SetActive(true);
            foreach (var a in go.GetComponentsInChildren<NavMeshAgent>(true)) { a.enabled = true; a.Warp(position); }
            foreach (var x in go.GetComponentsInChildren<ForestCreatureBrain>(true))
            {
                x.enabled = true;
                if (x.Agent && x.Agent.enabled) x.Agent.Warp(position);
                if (Player) x.SetTarget(Player);
            }
            foreach (var x in go.GetComponentsInChildren<ForestCreatureCombo>(true)) x.enabled = true;
            if (rank == EnemyRank.Boss) ForestGuardianMoves.Attach(go);   // embestida, golpe en área y onda (IA de VS Code)
            if (h)
            {
                Alive.Add(h);
                h.Died += OnDied;
                h.Damaged += r => LavaImpacts.Push(r.Request.Point);   // cada golpe ilumina y levanta la lava cercana
            }
            return h;
        }

        Archetype PickArchetype(EnemyRank rank, float speedScale)
        {
            if (rank != EnemyRank.Common || floorNumber < 2 || !Mathf.Approximately(speedScale, 1f) || Random.value >= ArchetypeChance) return Archetype.Normal;
            return floorNumber >= 3 && Random.value < 0.5f ? Archetype.Stalker : Archetype.Slinger;
        }

        /// <summary>Multiplica el color base de todos los renderers del enemigo (sin duplicar materiales).</summary>
        public static void Tint(GameObject go, Color c)
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c); block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>Campeón: más grande, más vida, marcado con una luz y un haz visible desde lejos.</summary>
        public Health SpawnElite(Vector3 position, float health, Color glow)
        {
            var h = Spawn(position, health, EnemyRank.Elite, 1.3f, 1.3f, 1.05f, Color.Lerp(Color.white, glow, 0.55f));
            if (!h) return null;
            var root = FindRootUnderSpawner(h.transform);
            var mark = new GameObject("Marca_Campeon"); mark.transform.SetParent(root.transform, false);
            mark.transform.localPosition = Vector3.up * 2.6f;
            var l = mark.AddComponent<Light>(); l.type = LightType.Point; l.color = glow; l.range = 6f; l.intensity = 3f; l.shadows = LightShadows.None;
            if (!BeamMaterial) return h;   // Asteria no asigna material de haz: solo la luz
            var beam = new GameObject("Haz"); beam.transform.SetParent(mark.transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Frustum(5, 0.1f, 0.02f, 25f, 0f, new System.Random(3));
            var mr = beam.AddComponent<MeshRenderer>(); mr.sharedMaterial = BeamMaterial;
            return h;
        }

        [Tooltip("Material emisivo del haz de los campeones (lo asigna el director).")]
        public Material BeamMaterial;

        void OnDied(Health h)
        {
            h.Died -= OnDied;
            Alive.Remove(h);
            Kills++;
            EnemyDied?.Invoke(h);
            Destroy(h.transform.root == transform.root ? FindRootUnderSpawner(h.transform) : h.gameObject, 6f);
        }

        /// <summary>Retira un enemigo vivo sin contarlo como derrota (jefe temporal que se marcha). Sin premio ni Kills.</summary>
        public void Despawn(Health h)
        {
            if (!h || !Alive.Remove(h)) return;
            h.Died -= OnDied;
            Destroy(h.transform.root == transform.root ? FindRootUnderSpawner(h.transform) : h.gameObject);
        }

        /// <summary>Raíz del enemigo bajo el spawner (para efectos y cerebros de un enemigo concreto).</summary>
        public GameObject RootOf(Health h) => h ? (h.transform.root == transform.root ? FindRootUnderSpawner(h.transform) : h.gameObject) : null;

        GameObject FindRootUnderSpawner(Transform t)
        {
            while (t.parent && t.parent != transform) t = t.parent;
            return t.gameObject;
        }

        /// <summary>Elimina enemigos caídos al mar de lava.</summary>
        public void KillBelow(float y)
        {
            for (int i = Alive.Count - 1; i >= 0; i--)
            {
                var h = Alive[i];
                if (h && h.transform.position.y < y)
                    h.TakeDamage(new DamageRequest(gameObject, 0, "Env.Abyss", h.MaximumHealth * 10f, h.transform.position));
            }
        }
    }
}
