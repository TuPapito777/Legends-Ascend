using UnityEngine;

namespace LegendsAscend.Vfx.Ascension
{
    // Large irregular flame aura: three nested procedural cylinders with streak-flame shader + heat haze shell.
    public sealed class AscensionAuraLayer : AscensionLayer
    {
        readonly Material flame, haze;
        static readonly int Intensity = Shader.PropertyToID("_Intensity"), Gold = Shader.PropertyToID("_Gold"),
            Seed = Shader.PropertyToID("_Seed"), Columns = Shader.PropertyToID("_Columns"), Scroll = Shader.PropertyToID("_Scroll"),
            Height = Shader.PropertyToID("_Height"), Occlude = Shader.PropertyToID("_Occlude"), BodyCenter = Shader.PropertyToID("_BodyCenter"),
            Corridor = Shader.PropertyToID("_Corridor"), Edge = Shader.PropertyToID("_Edge"), Mid = Shader.PropertyToID("_Mid"), Core = Shader.PropertyToID("_Core"),
            GEdge = Shader.PropertyToID("_GoldEdge"), GMid = Shader.PropertyToID("_GoldMid"), GCore = Shader.PropertyToID("_GoldCore"),
            Strength = Shader.PropertyToID("_Strength"), FillId = Shader.PropertyToID("_Fill"), EnvelopeId = Shader.PropertyToID("_Envelope"), BaseDarkId = Shader.PropertyToID("_BaseDark"), Fade = Shader.PropertyToID("_Fade"), Rim = Shader.PropertyToID("_Rim"), RimIntensity = Shader.PropertyToID("_RimIntensity");

        struct Shell { public MeshRenderer R; public float Radius, HeightMul, Columns, Seed, Occlude, Scroll, Weight, Corridor, Fill; }
        Shell[] shells;
        Mesh mesh, hazeMesh;
        MeshRenderer hazeRenderer;

        public AscensionAuraLayer(Material flame, Material haze) { this.flame = flame; this.haze = haze; }

        protected override void Build()
        {
            mesh = AscensionMeshes.FlaredCylinder(64, 20, 0.72f, 0.55f);
            shells = new[]
            {
                // Outer tall back curtain: wide, ragged, darker backing gives the video's black gaps.
                new Shell { Radius = 1.05f, HeightMul = 1.0f, Columns = 16, Seed = 1.3f, Occlude = 0.9f, Scroll = 1.5f, Weight = 1.0f, Corridor = 0.95f, Fill = 0f },
                new Shell { Radius = 0.78f, HeightMul = 0.86f, Columns = 24, Seed = 4.1f, Occlude = 0.7f, Scroll = 2.1f, Weight = 0.9f, Corridor = 0.95f, Fill = 0f },
                // Inner hot tongues hugging the body.
                new Shell { Radius = 0.5f, HeightMul = 0.62f, Columns = 42, Seed = 7.7f, Occlude = 0.15f, Scroll = 2.8f, Weight = 0.7f, Corridor = 0.9f, Fill = 0.3f },
            };
            for (int i = 0; i < shells.Length; i++) shells[i].R = AscensionContext.Surface("Aura flames " + i, C.BodyAnchor, mesh, flame);
            if (haze)
            {
                hazeMesh = AscensionMeshes.FlaredCylinder(40, 8, 0.9f, 0.2f);
                hazeRenderer = AscensionContext.Surface("Aura heat haze", C.BodyAnchor, hazeMesh, haze);
            }
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            var p = C.Profile; float h = C.Height;
            bool on = f.AuraPower > 0.002f && f.AuraSize > 0.01f;
            for (int i = 0; i < shells.Length; i++)
            {
                var s = shells[i]; s.R.enabled = on; if (!on) continue;
                float radius = p.AuraRadius * h * s.Radius * f.AuraRadius * Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(f.AuraSize));
                float height = p.AuraHeight * h * s.HeightMul * f.AuraSize;
                s.R.transform.localPosition = new Vector3(0, -0.04f * h, 0);
                s.R.transform.localScale = new Vector3(radius, height, radius);
                s.R.transform.localRotation = Quaternion.Euler(0, s.Seed * 40, 0);
                Block.Clear();
                Block.SetFloat(Intensity, f.AuraPower * p.AuraIntensity * s.Weight);
                Block.SetFloat(Gold, f.Gold); Block.SetFloat(Seed, s.Seed); Block.SetFloat(Columns, s.Columns);
                Block.SetFloat(Scroll, s.Scroll * (f.Persistent ? 0.75f : 1f));
                Block.SetFloat(Height, Mathf.Lerp(0.7f, 1.0f, Mathf.Clamp01(f.AuraPower)));
                // The persistent golden aura is calmer and lets the gold body read clearly.
                float env = Mathf.InverseLerp(1f, p.PersistentAuraRadius, f.AuraRadius);
                Block.SetFloat(Occlude, Mathf.Lerp(s.Occlude * (1 - 0.75f * f.Gold) * f.AuraShade, p.PersistentAuraBlack, env));
                Block.SetFloat(BaseDarkId, p.AuraRootDarkness * (i == 2 ? 0.5f : 1f));
                Block.SetFloat(EnvelopeId, env);
                Block.SetVector(BodyCenter, C.BodyCenter); Block.SetFloat(Corridor, s.Corridor); Block.SetFloat(FillId, s.Fill * (1 - env));
                Block.SetColor(Edge, p.ChargeEdge); Block.SetColor(Mid, p.ChargeMid); Block.SetColor(Core, p.ChargeCore);
                Block.SetColor(GEdge, p.GoldEdge); Block.SetColor(GMid, p.GoldMid); Block.SetColor(GCore, p.GoldCore);
                s.R.SetPropertyBlock(Block);
            }
            if (hazeRenderer)
            {
                bool hz = f.Distortion > 0.01f; hazeRenderer.enabled = hz;
                if (hz)
                {
                    float r = p.AuraRadius * h * 0.95f * f.AuraRadius * Mathf.Max(0.6f, f.AuraSize);
                    hazeRenderer.transform.localScale = new Vector3(r, p.AuraHeight * h * 0.8f * Mathf.Max(0.6f, f.AuraSize), r);
                    Block.Clear(); Block.SetFloat(Strength, p.Distortion * Mathf.Clamp01(f.Distortion));
                    Block.SetFloat(Fade, Mathf.Clamp01(f.Distortion)); Block.SetFloat(RimIntensity, 0);
                    Block.SetVector(BodyCenter, C.BodyCenter);
                    hazeRenderer.SetPropertyBlock(Block);
                }
            }
        }

        public override void Clear()
        {
            if (shells != null) foreach (var s in shells) if (s.R) s.R.enabled = false;
            if (hazeRenderer) hazeRenderer.enabled = false;
        }

        public override void Dispose() { if (mesh) Object.Destroy(mesh); if (hazeMesh) Object.Destroy(hazeMesh); }
    }
}
