using UnityEngine;

namespace LegendsAscend.Vfx.Ascension
{
    // Ground crack pool, expanding ground shockwaves, tilted orbit rings and refractive shock domes.
    public sealed class AscensionGroundLayer : AscensionLayer
    {
        readonly Material groundMat, ringMat, domeMat, darkPoolMat;
        MeshRenderer darkPool;
        static readonly int Intensity = Shader.PropertyToID("_Intensity"), Glow = Shader.PropertyToID("_Glow"), Crack = Shader.PropertyToID("_Crack"),
            Radius = Shader.PropertyToID("_Radius"), CrackReach = Shader.PropertyToID("_CrackReach"), Pulse = Shader.PropertyToID("_Pulse"),
            Color_ = Shader.PropertyToID("_Color"), Hot = Shader.PropertyToID("_Hot"), Arcs = Shader.PropertyToID("_Arcs"), ArcFill = Shader.PropertyToID("_ArcFill"),
            Spin = Shader.PropertyToID("_Spin"), Erode = Shader.PropertyToID("_Erode"), Trail = Shader.PropertyToID("_Trail"), Seed = Shader.PropertyToID("_Seed"),
            Strength = Shader.PropertyToID("_Strength"), Fade = Shader.PropertyToID("_Fade"), Rim = Shader.PropertyToID("_Rim"), RimIntensity = Shader.PropertyToID("_RimIntensity"),
            BodyCenter = Shader.PropertyToID("_BodyCenter"), Corridor = Shader.PropertyToID("_Corridor"), CrackScale = Shader.PropertyToID("_CrackScale"), Darkness = Shader.PropertyToID("_Darkness");

        Mesh quad, annulus, thinAnnulus, dome;
        MeshRenderer glow;
        struct Wave { public MeshRenderer R, Dome; public float Age, Life, MaxRadius; public bool Big; }
        Wave[] waves;
        MeshRenderer[] orbit;

        public bool DomesEnabled = true;   // refractive shock domes on the shockwaves (skill V can turn them off)
        public AscensionGroundLayer(Material ground, Material ring, Material dome, Material darkPool) { groundMat = ground; ringMat = ring; domeMat = dome; darkPoolMat = darkPool; }

        protected override void Build()
        {
            quad = AscensionMeshes.GroundQuad(); annulus = AscensionMeshes.Annulus(96, 0.72f); thinAnnulus = AscensionMeshes.Annulus(128, 0.90f);
            dome = AscensionMeshes.Dome(48, 14);
            glow = AscensionContext.Surface("Ground energy pool", C.Root, quad, groundMat);
            if (darkPoolMat) darkPool = AscensionContext.Surface("Ground dark energy source", C.Root, quad, darkPoolMat);
            waves = new Wave[5];
            for (int i = 0; i < waves.Length; i++)
                waves[i] = new Wave { R = AscensionContext.Surface("Ground shockwave " + i, C.Root, annulus, ringMat),
                    Dome = domeMat ? AscensionContext.Surface("Shock dome " + i, C.Root, dome, domeMat) : null, Age = 1, Life = 0 };
            orbit = new MeshRenderer[C.Profile.OrbitRings];
            for (int i = 0; i < orbit.Length; i++) orbit[i] = AscensionContext.Surface("Orbit energy ring " + i, C.Root, thinAnnulus, ringMat);
        }

        public void Trigger(bool big)
        {
            int best = 0; float oldest = -1;
            for (int i = 0; i < waves.Length; i++) { float age = waves[i].Life <= 0 ? 99 : waves[i].Age / waves[i].Life; if (age > oldest) { oldest = age; best = i; } }
            var p = C.Profile;
            waves[best].Age = 0; waves[best].Big = big; waves[best].Life = big ? 1.1f : 0.75f;
            waves[best].MaxRadius = (big ? p.ExplosionShockwaveRadius : p.ShockwaveRadius * C.Range(0.8f, 1.1f)) * C.Height;
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            var p = C.Profile; float h = C.Height;
            // Shockwave events crossing this frame (only while the clock moves forward).
            if (!f.Persistent && f.Time > previousTime)
                foreach (var at in p.ShockwaveTimes) if (previousTime < at && f.Time >= at) Trigger(Mathf.Abs(at - p.ExplosionAt) < 0.01f);

            var ground = Color.Lerp(p.ChargeGround, p.GoldMid, f.Gold);
            bool gOn = f.GroundGlow > 0.005f; glow.enabled = gOn;
            if (gOn)
            {
                float size = p.GroundGlowRadius * 2 * h * Mathf.Lerp(0.6f, 1.05f, Mathf.Clamp01(f.GroundGlow));
                glow.transform.localPosition = new Vector3(0, 0.015f, 0); glow.transform.localScale = new Vector3(size, 1, size);
                Block.Clear(); Block.SetFloat(Intensity, p.GroundIntensity * f.GroundGlow);
                Block.SetColor(Glow, ground * 0.4f); Block.SetColor(Crack, Color.Lerp(p.ChargeMid, p.GoldMid, f.Gold) * 0.8f);
                Block.SetFloat(Radius, Mathf.Lerp(0.1f, 0.26f, Mathf.Clamp01(f.GroundGlow)));
                Block.SetFloat(CrackReach, Mathf.Lerp(0.1f, 0.3f, Mathf.Clamp01(f.GroundGlow))); Block.SetFloat(Pulse, 0.35f);
                Block.SetFloat(CrackScale, 30f);
                glow.SetPropertyBlock(Block);
            }

            if (darkPool)
            {
                bool dOn = f.GroundDark > 0.005f; darkPool.enabled = dOn;
                if (dOn)
                {
                    float size = p.AuraRadius * h * 2.7f * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(f.AuraSize));
                    darkPool.transform.localPosition = new Vector3(0, 0.02f, 0); darkPool.transform.localScale = new Vector3(size, 1, size);
                    Block.Clear(); Block.SetFloat(Darkness, Mathf.Clamp01(f.GroundDark));
                    Block.SetColor(Rim, Color.Lerp(p.ChargeMid, p.GoldMid, f.Gold) * 0.5f); Block.SetFloat(RimIntensity, 0.6f + 0.6f * Mathf.Clamp01(f.AuraPower));
                    darkPool.SetPropertyBlock(Block);
                }
            }

            for (int i = 0; i < waves.Length; i++)
            {
                ref var w = ref waves[i];
                w.Age += dt; float k = w.Life > 0 ? w.Age / w.Life : 1; bool on = k < 1;
                w.R.enabled = on; if (w.Dome) w.Dome.enabled = on && DomesEnabled;
                if (!on) continue;
                float ease = 1 - Mathf.Pow(1 - k, 3);
                float r = Mathf.Lerp(0.3f * h, w.MaxRadius, ease);
                w.R.transform.localPosition = new Vector3(0, 0.03f, 0); w.R.transform.localScale = new Vector3(r, 1, r);
                float fade = (1 - k) * (1 - k);
                Block.Clear(); Block.SetFloat(Intensity, fade * (w.Big ? 1.6f : 0.9f));
                Block.SetColor(Color_, Color.Lerp(p.ChargeMid, p.GoldMid, f.Gold)); Block.SetColor(Hot, Color.Lerp(p.ChargeCore, p.GoldCore, f.Gold));
                Block.SetFloat(Arcs, 0); Block.SetFloat(Erode, Mathf.Lerp(0.35f, 0.75f, k)); Block.SetFloat(Trail, 0.55f); Block.SetFloat(Spin, 0.02f); Block.SetFloat(Seed, i * 3.3f);
                w.R.SetPropertyBlock(Block);
                if (w.Dome)
                {
                    float dr = r * 0.55f; w.Dome.transform.localPosition = Vector3.zero; w.Dome.transform.localScale = new Vector3(dr, dr * 0.55f, dr);
                    Block.Clear(); Block.SetFloat(Strength, p.Distortion * 1.6f * fade); Block.SetFloat(Fade, fade);
                    Block.SetColor(Rim, Color.Lerp(p.ChargeEdge, p.GoldMid, f.Gold)); Block.SetFloat(RimIntensity, (w.Big ? 1.4f : 0.8f) * fade);
                    Block.SetVector(BodyCenter, C.BodyCenter); Block.SetFloat(Corridor, 0);
                    w.Dome.SetPropertyBlock(Block);
                }
            }

            for (int i = 0; i < orbit.Length; i++)
            {
                // Eruption: near-horizontal orbit rings. Climax: same ribbons tilt steeply and cross the body
                // diagonally in front/behind (reference 2.8–4.4 s pale-blue sweeping bands).
                float diag = Mathf.Clamp01(f.Slashes);
                float power = Mathf.Max(f.Rings, diag * 0.8f);
                bool on = power > 0.01f; orbit[i].enabled = on; if (!on) continue;
                float r = h * Mathf.Lerp(1.5f + i * 0.75f, 1.1f + i * 0.35f, diag) * Mathf.Lerp(0.8f, 1.1f, power);
                var t = orbit[i].transform;
                t.localPosition = new Vector3(0, h * Mathf.Lerp(0.25f + 0.55f * i, 0.55f + 0.25f * i, diag), 0);
                t.localRotation = Quaternion.Euler(Mathf.Lerp(4 + i * 3.5f, 38 + i * 9f, diag), i * 57f + diag * 25f, Mathf.Lerp(-3 + i * 2f, -22 + i * 18f, diag));
                t.localScale = new Vector3(r, 1, r * 0.98f);
                Block.Clear(); Block.SetFloat(Intensity, 0.85f * power);
                Block.SetColor(Color_, Color.Lerp(new Color(0.6f, 0.95f, 2.6f), p.GoldMid, f.Gold)); Block.SetColor(Hot, new Color(2.2f, 2.8f, 3.6f));
                Block.SetFloat(Arcs, 2 + i); Block.SetFloat(ArcFill, 0.7f); Block.SetFloat(Spin, (i % 2 == 0 ? 1 : -1) * (0.35f + 0.15f * i));
                Block.SetFloat(Erode, 0.25f); Block.SetFloat(Trail, 0.2f); Block.SetFloat(Seed, 10 + i * 7.1f);
                orbit[i].SetPropertyBlock(Block);
            }
        }

        public override void Clear()
        {
            if (glow) glow.enabled = false;
            if (darkPool) darkPool.enabled = false;
            if (waves != null) for (int i = 0; i < waves.Length; i++) { waves[i].Life = 0; waves[i].Age = 1; if (waves[i].R) waves[i].R.enabled = false; if (waves[i].Dome) waves[i].Dome.enabled = false; }
            if (orbit != null) foreach (var o in orbit) if (o) o.enabled = false;
        }

        public override void Dispose() { foreach (var m in new[] { quad, annulus, thinAnnulus, dome }) if (m) Object.Destroy(m); }
    }
}
