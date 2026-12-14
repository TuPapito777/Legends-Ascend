using UnityEngine;

namespace LegendsAscend.Vfx.Ascension
{
    // One evaluated instant of the transformation. Pure data: every layer only reads it.
    [System.Serializable]
    public struct AscensionFrame
    {
        public float Time;          // seconds since start (>= Duration means persistent ascended state)
        public float Gather;        // 0-1 energy accumulation
        public float Darkness;      // environment darkening 0-1
        public float AuraSize;      // multiplier of climax aura size
        public float AuraPower;     // 0-1+ intensity
        public float Gold;          // energy palette blend toward gold (scaled by profile.FinalAuraGold)
        public float SkinGold;      // golden appearance / tattoo colour blend (always reaches 1)
        public float Lightning;     // arc density 0-1
        public float Columns;       // vertical lightning columns 0-1
        public float Rings;         // orbit rings 0-1
        public float GroundGlow;    // crack/pool glow 0-1
        public float Streams;       // rising streams 0-1
        public float Distortion;    // 0-1
        public float Silhouette;    // 0-1 body darkening
        public float Reveal;        // golden appearance 0-1
        public float Tattoo;        // 0-1+ tattoo glow
        public float Shake;         // 0-1
        public float Flash;         // 0-1+ screen flash
        public float Impact;        // 0-1 inverted impact frame
        public float SpeedLines;    // 0-1
        public float Beam;          // 0-1 vertical beam
        public float Slashes;       // 0-1 diagonal energy slashes
        public float Bloom;         // absolute bloom intensity
        public float Exposure;      // absolute post exposure (EV)
        public float LightPower;    // 0-1+ energy point lights
        public float DarkImpact;    // 0/1 black Easy Impact Frame window (right before the eruption)
        public float DarkRays;      // black/purple rays bursting from the body
        public float Dolly;         // camera pull-back in body heights
        public float AuraShade;     // dark backing strength of the aura tongues
        public float GroundDark;    // optional dark decal at the aura base (off by default)
        public float AuraRadius;    // aura radius multiplier (persistent aura hugs the body)
        public float Fog;           // dark fog from the body 0-1
        public float Wisps;         // purple wisps rising from the body 0-1
        public bool Persistent;
    }

    public static class AscensionTimeline
    {
        public static float Ramp(float t, float a, float b) => b <= a ? (t >= a ? 1 : 0) : Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - a) / (b - a)));
        // Fast attack, exponential-ish decay.
        public static float Pulse(float t, float at, float attack, float decay)
        {
            if (t < at - attack) return 0;
            if (t < at) return attack <= 0 ? 1 : Mathf.Clamp01(1 - (at - t) / attack);
            return Mathf.Exp(-(t - at) / Mathf.Max(0.001f, decay));
        }

        public static AscensionFrame Evaluate(AscensionVfxProfile p, float t)
        {
            var f = new AscensionFrame { Time = t };
            float end = p.Duration, gatherEnd = p.GatherEnd, flash = p.FlashAt, erupt = p.EruptionEnd, boom = p.ExplosionAt;
            float settle = Ramp(t, boom, end);
            bool persistent = t >= end;
            f.Persistent = persistent;
            float pre = 1 - Ramp(t, boom, boom + 0.25f); // everything charge-related collapses into the explosion

            f.Gather = Ramp(t, 0, gatherEnd);
            float climax = Ramp(t, erupt - 0.2f, erupt + 0.3f);
            f.Darkness = Mathf.Max(Mathf.Lerp(0, 0.6f, f.Gather), t >= flash ? Mathf.Lerp(0.6f, 1f, Ramp(t, flash, erupt)) : 0f) * pre
                       + (1 - pre) * 0.25f * (1 - settle);
            f.Darkness *= 1 - Pulse(t, boom, 0.01f, 0.12f) * 0.8f;

            // Containment before the rupture (reference 0–1.2 s): only low licks at the feet; the aura erupts at the flash.
            float auraCharge = t < flash ? Mathf.Lerp(0.04f, 0.2f, f.Gather)
                             : Mathf.Lerp(Mathf.Lerp(0.2f, 0.62f, Ramp(t, flash, flash + 0.25f)), 1f, Ramp(t, flash + 0.25f, erupt + 0.4f));
            float burst = Pulse(t, boom + p.ImpactFrameSeconds, 0.01f, 0.3f);
            f.AuraSize = persistent ? p.PersistentAuraScale
                       : Mathf.Lerp(auraCharge, Mathf.Lerp(1.25f, p.PersistentAuraScale, settle), Ramp(t, boom, boom + p.ImpactFrameSeconds + 0.05f)) ;
            f.AuraPower = persistent ? p.PersistentAuraIntensity
                        : Mathf.Lerp(Mathf.Lerp(0.35f, 1f, Ramp(t, 0.4f, erupt)), p.PersistentAuraIntensity, settle) + burst * 0.3f;
            if (t < flash) f.AuraPower *= Mathf.Lerp(0.12f, 0.45f, f.Gather);
            f.Gold = Ramp(t, boom - 0.55f, boom + 0.1f);

            f.Lightning = persistent ? p.PersistentLightning : Mathf.Max(Mathf.Lerp(0.15f, 0.55f, f.Gather), Ramp(t, flash, erupt) * (0.6f + 0.4f * climax)) * pre
                        + (1 - pre) * Mathf.Lerp(1f, p.PersistentLightning, settle);
            f.Columns = Ramp(t, flash, flash + 0.25f) * pre * (1 - 0.35f * Ramp(t, erupt, erupt + 0.6f));
            f.Rings = Ramp(t, flash + 0.1f, flash + 0.45f) * (1 - Ramp(t, erupt + 0.2f, erupt + 0.9f));
            f.GroundGlow = persistent ? 0f : Mathf.Max(Ramp(t, 0.2f, gatherEnd) * 0.75f, Ramp(t, flash, erupt)) * pre
                         + (1 - pre) * Mathf.Lerp(1.2f, 0f, settle);
            f.Streams = persistent ? 0.35f : Mathf.Lerp(0.25f, 1f, Ramp(t, 0.3f, erupt)) * pre + (1 - pre) * Mathf.Lerp(1f, 0f, settle);
            f.Distortion = persistent ? 0.25f : Mathf.Lerp(0.2f, 1f, Ramp(t, 0.5f, erupt)) * pre + burst + (1 - pre) * 0.25f;
            f.Silhouette = p.CharacterSilhouette * Mathf.Max(0.35f * f.Gather, Ramp(t, erupt - 0.3f, erupt + 0.2f)) * pre;
            f.Reveal = Ramp(t, boom - 0.45f, end - 0.15f);
            f.Tattoo = persistent ? p.PersistentTattoo / Mathf.Max(0.01f, p.TattooIntensity)
                     : Mathf.Lerp(0.15f, 1f, Ramp(t, 0.1f, erupt)) * pre + (1 - pre) * Mathf.Lerp(1.4f, p.PersistentTattoo / Mathf.Max(0.01f, p.TattooIntensity), settle);

            f.Shake = persistent ? 0 : Mathf.Max(0.12f + 0.25f * f.Gather, Ramp(t, flash, erupt) * (0.5f + 0.25f * climax)) * pre
                    + Pulse(t, flash, 0.02f, 0.3f) * 1.0f + Pulse(t, boom, 0.02f, 0.45f);
            f.Flash = Pulse(t, flash, 0.02f, 0.05f) * 0.5f + Pulse(t, boom + p.ImpactFrameSeconds, 0.01f, 0.035f) * 0.25f;
            f.Impact = t >= boom && t < boom + p.ImpactFrameSeconds ? 1 : 0;
            f.SpeedLines = Mathf.Max(Ramp(t, erupt, erupt + 0.4f) * 0.35f * pre, Pulse(t, boom, 0.01f, 0.3f));
            f.Beam = Pulse(t, flash, 0.02f, 0.18f) + Pulse(t, boom, 0.02f, 0.2f);
            f.Slashes = Ramp(t, erupt - 0.1f, erupt + 0.3f) * pre;
            f.Bloom = persistent ? p.PersistentBloom
                    : Mathf.Lerp(Mathf.Lerp(0.8f, p.ClimaxBloom, Ramp(t, 0.3f, erupt)), p.PersistentBloom, settle) + burst * 0.6f;
            f.Exposure = p.ClimaxExposure * f.Darkness;
            f.LightPower = persistent ? 0f : Mathf.Lerp(0.25f, 1f, Ramp(t, 0.2f, erupt)) * pre + burst * 0.4f + (1 - pre) * Mathf.Lerp(0.8f, 0f, settle);

            // Brief light collapse right after the rupture flash (reference ~1.63 s): contrast before the columns erupt.
            float dip = Pulse(t, flash + 0.14f, 0.05f, 0.14f);
            f.AuraPower *= 1 - 0.75f * dip; f.LightPower *= 1 - 0.8f * dip; f.GroundGlow *= 1 - 0.5f * dip;
            f.Darkness = Mathf.Max(f.Darkness, dip);

            // Impact frame: white/black graphic; world energy is hidden underneath and exposure neutral.
            float keep = 1 - f.Impact;
            f.AuraPower *= keep; f.Lightning *= keep; f.Columns *= keep; f.Rings *= keep; f.GroundGlow *= keep; f.Streams *= keep; f.Distortion *= keep;
            f.Slashes *= keep;
            // Black impact frame + dark rays just before the aura erupts.
            float darkStart = flash - p.DarkImpactLead;
            f.DarkImpact = t >= darkStart && t < darkStart + p.DarkImpactSeconds ? 1 : 0;
            f.DarkRays = persistent ? 0 : Ramp(t, flash - 0.6f, flash - 0.2f) * (1 - Ramp(t, flash + 0.05f, flash + 0.35f));

            // Camera: slow pull-back while charging, sudden pull-back as the aura erupts, ease back after the explosion.
            float snapK = Mathf.Clamp01((t - flash) / Mathf.Max(0.01f, p.DollySnapSeconds));
            float snap = t < flash ? 0 : 1 - (1 - snapK) * (1 - snapK) * (1 - snapK);
            // the return always completes before the effect turns persistent (it used to be cut to 0 at Duration: a jump)
            float backStart = boom + p.ImpactFrameSeconds;
            float back = 1 - Ramp(t, backStart, Mathf.Max(backStart + 0.1f, Mathf.Min(backStart + p.DollyReturnSeconds, end - 0.02f)));
            f.Dolly = persistent ? 0 : (p.GatherDolly * Ramp(t, 0, flash) + (p.EruptionDolly - p.GatherDolly) * snap) * back;

            f.AuraShade = persistent ? p.PersistentAuraDarkness : Mathf.Lerp(Mathf.Clamp01(f.Darkness * 1.2f + 0.2f), p.PersistentAuraDarkness, settle);
            f.GroundDark = persistent ? p.GroundDarkness * 0.8f : p.GroundDarkness * Mathf.Clamp01(Mathf.Max(f.AuraSize * 1.6f, f.Gather * 0.5f)) * (1 - f.Impact);

            f.AuraRadius = persistent ? p.PersistentAuraRadius : Mathf.Lerp(1f, p.PersistentAuraRadius, settle);
            f.Fog = persistent ? 1f : Mathf.Max(Ramp(t, 0.2f, flash) * 0.6f, Ramp(t, flash, erupt)) * pre * (1 - f.DarkImpact) + (1 - pre) * Ramp(t, boom + p.ImpactFrameSeconds, end);
            f.Wisps = persistent ? 1f : Mathf.Max(Ramp(t, 0.3f, flash) * 0.5f, Ramp(t, flash, erupt) * 0.8f) * pre + (1 - pre) * Ramp(t, boom, end);
            if (persistent) f.Streams = 0; // ground-based streams only during the (grounded) transformation

            // After the transformation only the lightning arcs and the tattoo glow remain, unless the profile keeps them.
            if (!p.KeepPersistentAura)
            {
                float fade = persistent ? 0 : 1 - settle;
                f.AuraPower *= fade; f.Distortion *= fade;
            }
            if (!p.KeepPersistentFog)
            {
                float fade = persistent ? 0 : 1 - settle;
                f.Fog *= fade; f.Wisps *= fade;
            }

            f.SkinGold = f.Gold; f.Gold *= p.FinalAuraGold;
            if (f.Impact > 0) { f.Beam = 0f; f.Silhouette = 1; f.Exposure = 0; f.Bloom = 0.4f; f.Darkness = 0; }
            f.SpeedLines *= p.SpeedLinesScale; f.DarkRays *= p.DarkRaysScale; f.Beam *= p.BeamScale; f.Streams *= p.StreamsScale;
            return f;
        }
    }
}
