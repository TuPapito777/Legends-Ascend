using System.Collections.Generic;
using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// A cluster of dormant crystals: each blow of the existing combat (IDamageable) wakes it a little, and after
    /// <see cref="hitsToLight"/> blows it stays lit and lights its part of the cave. Its light is not a real light: the lit
    /// clusters are handed to the cave shaders (HieloRacimos.hlsl), and the character is served by the few pooled lamps of
    /// HieloLampLights. The state lives only in this instance (not saved) and survives the world being switched off and on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HieloRacimo : MonoBehaviour, IDamageable
    {
        private const int Slots = 16;   // as in HieloRacimos.hlsl

        [Min(1)] public int hitsToLight = 3;                    // provisional
        [Tooltip("Alcance de la luz sobre la roca (m).")]
        [Min(1f)] public float reach = 30f;                     // provisional
        [Tooltip("Dos golpes más seguidos que esto cuentan como uno (s).")]
        [Min(0f)] public float minHitGap = 0.2f;
        [SerializeField] private Transform body;

        public static readonly List<HieloRacimo> Active = new List<HieloRacimo>();

        public int Hits { get; private set; }                   // deliberately not reset in OnEnable
        public bool Lit => Hits >= hitsToLight;
        public float Charge { get; private set; }
        public float Flash { get; private set; }
        public Vector3 LightPoint => transform.position + Vector3.up * 1.8f;

        public Transform DamageRoot => transform;
        public bool IsAlive => !Lit;                            // once lit it is no longer a target

        private float lastHit = -10f;
        private Renderer bodyRenderer;
        private MaterialPropertyBlock block;

        private static readonly Vector4[] positions = new Vector4[Slots];
        private static readonly Vector4[] data = new Vector4[Slots];
        private static int uploadedFrame = -1;

        public void Configure(Transform visual) => body = visual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Active.Clear(); uploadedFrame = -1; Shader.SetGlobalInt("_HieloClusterCount", 0); }

        public DamageReport TakeDamage(DamageRequest request)
        {
            if (Lit || Time.time - lastHit < minHitGap) return new DamageReport(request, new HealthChange(1f, 1f), this);
            lastHit = Time.time;
            Hits++;
            Flash = 1f;
            return new DamageReport(request, new HealthChange(1f, 0.5f), this);   // applied, never "killed"
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            if (body && !bodyRenderer) bodyRenderer = body.GetComponent<Renderer>();
            Show();
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (Active.Count == 0) Upload();
        }

        private void Update()
        {
            float target = Mathf.Clamp01(Hits / (float)Mathf.Max(1, hitsToLight));
            if (Charge == target && Flash <= 0f) return;
            Charge = Mathf.MoveTowards(Charge, target, Time.deltaTime * 1.5f);
            Flash = Mathf.MoveTowards(Flash, 0f, Time.deltaTime * 2.2f);
            Show();
        }

        private void LateUpdate()
        {
            if (uploadedFrame == Time.frameCount) return;
            uploadedFrame = Time.frameCount;
            Upload();
        }

        private void Show()
        {
            if (!bodyRenderer) return;
            if (block == null) block = new MaterialPropertyBlock();
            block.SetFloat("_Charge", Mathf.Clamp01(Charge + Flash * 0.5f));
            bodyRenderer.SetPropertyBlock(block);
            body.localScale = Vector3.one * (1f + Flash * 0.07f);
        }

        // Only the clusters of the caves that are switched on are registered, so a handful of slots is enough.
        private static void Upload()
        {
            int n = 0;
            float woken = 0f;
            foreach (var cluster in Active)
            {
                woken += cluster.Charge;
                float power = cluster.Charge + cluster.Flash * 0.45f;
                if (power <= 0.001f || n >= Slots) continue;
                Vector3 p = cluster.LightPoint;
                positions[n] = new Vector4(p.x, p.y, p.z, cluster.reach * (0.45f + 0.55f * cluster.Charge));
                data[n] = new Vector4(power, 0f, 0f, 0f);
                n++;
            }
            Shader.SetGlobalVectorArray("_HieloClusterPos", positions);
            Shader.SetGlobalVectorArray("_HieloClusterData", data);
            Shader.SetGlobalInt("_HieloClusterCount", n);
            Shader.SetGlobalFloat("_HieloClusterWake", Active.Count > 0 ? woken / Active.Count : 0f);
        }
    }
}
