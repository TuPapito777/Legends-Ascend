using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Enemies
{
    // CC visual. Decision 25-11: the electric arcs are off by default (the user did not like them); instead a soft
    // purple mist (same Energy Particle shader as the C purple fog) clings to the body while the CC lasts.
    [DefaultExecutionOrder(14500)]
    public sealed class ElectrocutionLightning : MonoBehaviour
    {
        public EnemyElectrocution CC;
        public Material BoltMaterial;
        [Range(0, 5)] public float Intensity = 1.2f;
        [Range(.002f, .05f)] public float Width = .012f;
        [Tooltip("Legacy sword-to-body electric arcs (off: replaced by the purple mist).")]
        public bool ShowArcs = false;
        [Header("Purple mist (provisional)")]
        public bool ShowMist = true;
        [Min(0)] public float MistRate = 38f;
        [Min(.05f)] public float MistSize = .55f;
        [Range(0, 1)] public float MistOpacity = .28f;
        [Min(.1f)] public float MistLife = 1.1f;
        public Color MistColor = new Color(.55f, .14f, 1f, 1f);
        ParticleSystem mist; Material mistMaterial; float mistCarry; uint rnd = 0x51A3B7C1u;
        public int MistParticles => mist ? mist.particleCount : 0;
        float R() { rnd ^= rnd << 13; rnd ^= rnd >> 17; rnd ^= rnd << 5; return (rnd & 0xFFFFFF) / 16777216f; }
        readonly HumanBodyBones[] locations = { HumanBodyBones.Chest, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };
        Transform[] bones;
        LineRenderer[] lines;
        readonly Vector3[] points = new Vector3[12];
        MaterialPropertyBlock block;
        public int VisibleArcs { get; private set; }
        void Awake()
        {
            if (!CC || (!BoltMaterial && ShowArcs)) { enabled = false; return; }
            BuildMist();
            bones = new Transform[locations.Length]; lines = new LineRenderer[locations.Length]; block = new MaterialPropertyBlock();
            for (int i = 0; i < lines.Length; i++)
            {
                bones[i] = CC.FindBone(locations[i]);
                if (i == 0 && !bones[i]) bones[i] = CC.FindBone(HumanBodyBones.Spine);
                var go = new GameObject("CC body lightning " + i); go.transform.SetParent(transform, false);
                var l = go.AddComponent<LineRenderer>(); lines[i] = l; if (BoltMaterial) l.sharedMaterial = BoltMaterial;
                l.useWorldSpace = true; l.positionCount = points.Length; l.shadowCastingMode = ShadowCastingMode.Off;
                l.receiveShadows = false; l.enabled = false;
            }
        }
        void LateUpdate()
        {
            VisibleArcs = 0;
            if (lines == null) return;
            TickMist();
            for (int i = 0; i < lines.Length; i++)
            {
                var l = lines[i]; bool on = ShowArcs && BoltMaterial && CC.Active && !CC.Quiet && CC.EnergySource && bones[i] && Intensity > 0;
                l.enabled = on; if (!on) continue; VisibleArcs++;
                var a = i < 3 || !bones[0] ? CC.EnergySource.position : bones[0].position;
                var b = bones[i].position;
                int tick = Mathf.FloorToInt(Time.time * 24);
                for (int j = 0; j < points.Length; j++)
                {
                    float u = j / (float)(points.Length - 1), envelope = Mathf.Sin(u * Mathf.PI);
                    float x = (Mathf.PerlinNoise(i * 17 + j * 3.7f, tick * .73f) - .5f) * .12f;
                    float y = (Mathf.PerlinNoise(j * 9.3f + tick, i * 1.7f) - .5f) * .12f;
                    points[j] = Vector3.Lerp(a, b, u) + (transform.right * x + transform.forward * y) * envelope;
                }
                l.SetPositions(points); l.widthMultiplier = Width * (.7f + .3f * Mathf.Sin(tick + i));
                block.Clear(); block.SetColor("_Tint", new Color(.6f, .05f, 2f, 1));
                block.SetColor("_CoreColor", new Color(2.6f, 1.2f, 4f, 1)); block.SetFloat("_Intensity", Intensity);
                l.SetPropertyBlock(block);
            }
        }
        void BuildMist()
        {
            var shader = Shader.Find("LegendsAscend/Ascension/Energy Particle");
            if (!shader) return;
            mistMaterial = new Material(shader);
            mistMaterial.SetFloat("_Shape", 1); mistMaterial.SetFloat("_EdgeGlow", .25f); mistMaterial.SetFloat("_Occlude", .2f); mistMaterial.SetFloat("_Intensity", 1.3f);
            mist = new GameObject("CC niebla morada").AddComponent<ParticleSystem>(); mist.transform.SetParent(transform, false);
            mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = mist.main; m.loop = false; m.playOnAwake = false; m.maxParticles = 200; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = mist.emission; e.enabled = false; var sh = mist.shape; sh.enabled = false;
            var r = mist.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mistMaterial; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            var c = mist.colorOverLifetime; c.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(0, 1) }); c.color = g;
            var sz = mist.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .7f, 1, 1.4f));
        }
        // Soft wisps around the body bones, fading in/out with the CC blend weight (no pop at start or end).
        void TickMist()
        {
            if (!mist || !ShowMist) return;
            float w = CC.Quiet ? 0f : CC.Active ? 1f : CC.Weight;
            if (w <= .01f) { mistCarry = 0; return; }
            mistCarry += MistRate * w * Time.deltaTime;
            int n = Mathf.FloorToInt(mistCarry); mistCarry -= n;
            for (int k = 0; k < n; k++)
            {
                var b = bones[Mathf.Min(bones.Length - 1, (int)(R() * bones.Length))];
                Vector3 at = b ? b.position : transform.position + Vector3.up;
                Vector3 d = new Vector3(R() - .5f, R() - .5f, R() - .5f) * .5f;
                var col = MistColor; col.a = MistOpacity * w;
                mist.Emit(new ParticleSystem.EmitParams
                {
                    position = at + d, velocity = d * .4f + Vector3.up * Mathf.Lerp(.15f, .4f, R()), startColor = col,
                    startSize = MistSize * Mathf.Lerp(.7f, 1.3f, R()), startLifetime = MistLife * Mathf.Lerp(.75f, 1.25f, R()), rotation = R() * 360f
                }, 1);
            }
        }
        void OnDisable() { VisibleArcs = 0; if (lines != null) foreach (var l in lines) if (l) l.enabled = false; if (mist) mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        void OnDestroy() { if (lines != null) foreach (var l in lines) if (l) Destroy(l.gameObject); if (mist) Destroy(mist.gameObject); if (mistMaterial) Destroy(mistMaterial); }
    }
}
