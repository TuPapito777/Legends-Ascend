using System;
using System.Collections.Generic;
using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.World.Vegetation
{
    [DisallowMultipleComponent]
    public sealed class TreeHitReaction : MonoBehaviour
    {
        [Tooltip("Combo de espada del jugador, si está presente.")]
        [SerializeField] private SwordComboDamage sword;
        [Tooltip("Detector del jugador para puños o espada del controlador por estilos.")]
        [SerializeField] private CombatHitDetector styles;
        [SerializeField, Min(0f)] private float cooldown = 0.4f;
        [SerializeField, Range(0f, 1f)] private float amplitude = 0.36f;
        [SerializeField, Range(16, 512)] private int maxLeaves = 192;
        [Tooltip("Opcional. Material URP/Particles/Unlit transparente, mezcla Alpha, color blanco.")]
        [SerializeField] private Material leafTemplate;

        private const float Duration = 1.2f; // Mismo intervalo que FlexTree.
        private static readonly int Direction = Shader.PropertyToID("_LA_HitDir");
        private static readonly int Amplitude = Shader.PropertyToID("_LA_HitAmp");
        private readonly Dictionary<Collider, Tree> trees = new Dictionary<Collider, Tree>();
        private readonly List<Tree> shaking = new List<Tree>();
        private MaterialPropertyBlock block;
        private TreeLeafPool leaves;

        private sealed class Tree
        {
            public Renderer crown;
            public Renderer[] renderers;
            public bool[] owned;
            public bool conifer;
            public Color tint;
            public float lastHit = float.NegativeInfinity;
            public uint? swordSwing, styleSwing;
            public bool active;
        }

        // Los uniformes del golpe son globales sin propiedad de material: si nadie los escribe pueden llegar con basura y
        // deformar todas las copas (visto en Play 07-12-2026). Se dejan a cero al arrancar, en el Editor y en el juego.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHitGlobals()
        {
            Shader.SetGlobalFloat(Amplitude, 0f);
            Shader.SetGlobalVector(Direction, Vector4.zero);
        }
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod] private static void ResetHitGlobalsInEditor() => ResetHitGlobals();
#endif

        private void OnEnable()
        {
            ResetHitGlobals();
            block = new MaterialPropertyBlock();
            foreach (var group in GetComponentsInChildren<LODGroup>(true))
                Register(group);

            leaves = new TreeLeafPool(transform, maxLeaves, leafTemplate);
            if (sword) sword.EnvironmentOverlap += SwordOverlap;
            if (styles) styles.EnvironmentOverlap += StyleOverlap;
        }

        private void Register(LODGroup group)
        {
            string id = group.name;
            bool conifer = id.StartsWith("conifer_tree", StringComparison.Ordinal);
            bool maple = id.StartsWith("red_maple_tree", StringComparison.Ordinal);
            if (!conifer && !maple && !id.StartsWith("lush_green_tree", StringComparison.Ordinal)) return;
            if (!group.TryGetComponent<CapsuleCollider>(out var trunk)) return;

            Renderer crown = null;
            var parts = new List<Renderer>();
            var lods = group.GetLODs();
            for (int level = 0; level < lods.Length; level++)
            {
                foreach (var part in lods[level].renderers)
                {
                    if (!part || !part.sharedMaterial ||
                        part.sharedMaterial.shader.name != "Legends Ascend/Asteria/Tree Lit Wind") continue;
                    if (level == 0 && part.name == "Crown_L0") crown = part;
                    if (!parts.Contains(part)) parts.Add(part);
                }
            }
            if (!crown) return;
            trees.Add(trunk, new Tree {
                crown = crown, renderers = parts.ToArray(), owned = new bool[parts.Count], conifer = conifer,
                tint = maple ? new Color(.84f, .16f, .09f) :
                       conifer ? new Color(.13f, .34f, .19f) : new Color(.38f, .67f, .19f)
            });
        }

        private void SwordOverlap(Collider col, Vector3 origin, Vector3 dir, uint swing, int mask)
        {
            React(col, origin, dir, swing, mask, sword.transform, true);
        }

        private void StyleOverlap(Collider col, Vector3 origin, Vector3 dir, uint swing, int mask)
        {
            React(col, origin, dir, swing, mask, styles.transform, false);
        }

        private void React(Collider col, Vector3 origin, Vector3 dir, uint swing, int mask, Transform owner, bool fromSword)
        {
            if (!trees.TryGetValue(col, out var tree) || !tree.crown) return;
            float now = Time.time;
            if ((fromSword ? tree.swordSwing : tree.styleSwing) == swing || now - tree.lastHit < cooldown) return;
            Vector3 delta = col.ClosestPoint(origin) - origin;
            float distance = delta.magnitude;
            if (distance > .001f)
            {
                foreach (var hit in Physics.RaycastAll(origin, delta / distance, distance, mask, QueryTriggerInteraction.Ignore))
                    if (hit.collider != col && !hit.transform.IsChildOf(owner) && hit.distance < distance - .001f)
                        return;
            }

            if (fromSword) tree.swordSwing = swing;
            else tree.styleSwing = swing;
            dir = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            // _Time.y del shader es el tiempo desde que cargó el nivel, no Time.time
            block.SetVector(Direction, new Vector4(dir.x, 0f, dir.z, Time.timeSinceLevelLoad));
            block.SetFloat(Amplitude, amplitude);
            for (int i = 0; i < tree.renderers.Length; i++)
            {
                var part = tree.renderers[i];
                if (!part || (!tree.owned[i] && part.HasPropertyBlock())) continue;
                part.SetPropertyBlock(block);
                tree.owned[i] = true;
            }
            tree.lastHit = now;
            if (!tree.active) shaking.Add(tree);
            tree.active = true;
            leaves.Emit(tree.crown.bounds, tree.tint, tree.conifer, dir);
        }

        private void LateUpdate()
        {
            for (int i = shaking.Count - 1; i >= 0; i--)
            {
                if (Time.time - shaking[i].lastHit < Duration) continue;
                Release(shaking[i]);
                shaking.RemoveAt(i);
            }
            leaves.UpdateWind();
        }

        private static void Release(Tree tree)
        {
            for (int i = 0; i < tree.renderers.Length; i++)
            {
                if (tree.owned[i] && tree.renderers[i]) tree.renderers[i].SetPropertyBlock(null);
                tree.owned[i] = false;
            }
            tree.active = false;
        }

        private void OnDisable()
        {
            if (sword) sword.EnvironmentOverlap -= SwordOverlap;
            if (styles) styles.EnvironmentOverlap -= StyleOverlap;
            foreach (var tree in shaking) Release(tree);
            shaking.Clear();
            trees.Clear();
            leaves?.Dispose();
        }
    }
}
