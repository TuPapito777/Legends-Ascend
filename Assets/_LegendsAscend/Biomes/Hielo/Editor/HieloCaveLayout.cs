using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Hielo.EditorTools
{
    /// <summary>
    /// One cave interior as a signed distance field (negative = air). The mountain's own tunnel stays as it is; deep inside it a
    /// rock gate (a thick arch) opens onto a continuous ramp going down with a few clearly tall drops (climbable), and then a
    /// great hall holds the parkour: a pit with wide rock
    /// columns rising from its floor, a wall-run route along a straight wall, plazas at both ends and a heart alcove.
    /// Every distance is chosen from the measured player abilities (see Docs/BIOMA_HIELO.md): all values are provisional.
    /// Thread safe once built (Air is called from Parallel.For).
    /// </summary>
    internal sealed class HieloCaveLayout
    {
        // ---- measured player envelope (ProtagonistaTestLocomotion, Nivel1_Volcan serialized values; simulated in Docs) ----
        public const float JumpGapMax = 9.2f;       // running jump on the flat (full run 8 m/s x 1.15 x 1.12, apex 1.74 m)
        public const float DoubleJumpGapMax = 17f;  // best double jump on the flat
        public const float JumpUpMax = 1.6f;        // climb of a single jump at ~13 m (more near the edge)
        public const float WallRunDistance = 11.5f; // wall run: 8 m/s, 1.6 s, 1 m/s^2 braking

        public sealed class Pillar
        {
            public float Cu, Cw, Rx, Rz, Rot, Top;
            public bool Box;          // rounded box instead of ellipse (Rx/Rz are half sizes)
            public float Flare;       // widening at the pit floor (m)
            public string Role;       // chain / decoy / spire / stair / buttress / plaza / heart
        }

        /// <summary>A cluster of lit crystals: its light is baked into the rock around it.</summary>
        public struct Glow { public Vector3 Pos, Base, Up; public float Radius, Power, Size; public Color Color; }

        // ---- inputs ----
        public HieloCaveFootprint Fp;
        public float L;                 // pad level (terrain surface at the entrance)
        public int Seed;
        private System.Func<float, float, float> groundHeight;
        // ---- derived ----
        public float F;                  // hall entry floor
        public int Drops; public float DropHeight;
        public float S1;                 // geodesic position of the gate inside the mountain's tunnel
        public float HoleStart, HoleEnd, CoverEnd;   // along the descent: terrain cut, and how far the arch is above ground
        public float GalleryLen;
        public Vector2 G0, A, B;        // gallery start (xz), axis, perpendicular
        public Vector2 Centre;          // hall centre (xz)
        public float HU = 46f, HW = 31f, HR = 13f;
        public float PitDepth = 9f, HallHeight = 21f;
        public int Side = 1;            // which side the straight run wall is on (+1 / -1 along B)
        public float HeartTop, PlazaDepth = 14f;
        public readonly List<Pillar> Solids = new List<Pillar>();
        public readonly List<Glow> Glows = new List<Glow>();
        /// <summary>Where the clusters that wake with blows should stand (a hint: the builder settles each on the floor).</summary>
        public readonly List<Vector3> ClusterSpots = new List<Vector3>();
        public readonly List<Vector3> Perches = new List<Vector3>();   // useful positions for the report / validation
        public Vector3 EntryPoint, HeartPoint, MouthPoint;
        public Vector3 FlamePoint;      // brazier of the blue flame, at the end of the parkour
        public Vector3 SecretPoint;     // the hidden ice echo
        public bool SecretHigh;         // true: chamber high in a wall behind a rock; false: tunnel at the bottom of the pit
        private Vector4 tunnel;         // pocket: (u0, w, u1, floor) low tunnel, or (u, w0, w1, floor) high one
        private Vector3 chamber;        // pocket chamber centre in hall coordinates (u, floor, w)
        public float MinTerrain;
        public Bounds Domain;
        private readonly List<Vector2> profile = new List<Vector2>();   // (distance along the descent, floor height)
        private const float FirstLip = 0.06f;   // the floor starts just under the terrain
        public const float GateHalfWidth = 3.4f, GateHeight = 4.8f, Shell = 2.8f;

        // ---------------------------------------------------------------- noise (thread safe)

        private static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        public static float N2(float x, float y, int s = 0)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(xi, yi, s), Hash(xi + 1, yi, s), fx);
            float b = Mathf.Lerp(Hash(xi, yi + 1, s), Hash(xi + 1, yi + 1, s), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float Fbm2(float x, float y, int s) => N2(x, y, s) * 0.6f + N2(x * 2.1f + 7f, y * 2.1f + 3f, s + 1) * 0.3f + N2(x * 4.3f, y * 4.3f + 11f, s + 2) * 0.1f;
        private static float SMax(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k; return Mathf.Max(a, b) + h * h * k * 0.25f; }
        private static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Cell noise (distance to the nearest of one random point per cell): gives broken, angular rock.</summary>
        private static float Cells(float x, float y, float z, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float best = 4f, second = 4f;
            for (int k = -1; k <= 1; k++)
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                float px = xi + i + Hash(xi + i, yi + j * 57 + (zi + k) * 131, s) - x;
                float py = yi + j + Hash(xi + i, yi + j * 57 + (zi + k) * 131, s + 1) - y;
                float pz = zi + k + Hash(xi + i, yi + j * 57 + (zi + k) * 131, s + 2) - z;
                float d = px * px + py * py + pz * pz;
                if (d < best) { second = best; best = d; } else if (d < second) second = d;
            }
            return Mathf.Clamp01((Mathf.Sqrt(second) - Mathf.Sqrt(best)) * 1.6f);   // 0 on the seams, 1 inside a block
        }

        // ---------------------------------------------------------------- creation

        public static HieloCaveLayout Create(HieloCaveFootprint fp, float level, int seed, System.Func<float, float, float> ground)
        {
            var l = new HieloCaveLayout { Fp = fp, L = level, Seed = seed };
            l.groundHeight = ground ?? throw new System.ArgumentNullException(nameof(ground));
            l.Plan();
            return l;
        }

        private float GroundMin(IEnumerable<Vector2> pts)
        {
            float m = float.MaxValue;
            foreach (var p in pts) m = Mathf.Min(m, groundHeight(p.x, p.y));
            return m;
        }

        private float WidthAt(float along)
        {
            Vector2 q = PathAt(along), d = (PathAt(along + 1.5f) - PathAt(along - 1.5f)).normalized, n = new Vector2(-d.y, d.x);
            float width = 0f;
            for (float sg = -1f; sg <= 1f; sg += 2f)
                for (float w = 0f; w < 15f; w += 0.5f) { var p = q + n * w * sg; if (Fp.D2(p.x, p.y) > 0f) break; width += 0.5f; }
            return width;
        }

        private Vector2 PathAt(float along)
        {
            float acc = 0f;
            for (int i = 1; i < Fp.Path.Count; i++)
            {
                float seg = Vector2.Distance(Fp.Path[i - 1], Fp.Path[i]);
                if (acc + seg >= along && seg > 1e-4f) return Vector2.Lerp(Fp.Path[i - 1], Fp.Path[i], Mathf.Clamp01((along - acc) / seg));
                acc += seg;
            }
            return Fp.End;
        }

        /// <summary>The descent: a short flat sill, a steeper ramp that hides the arch under the ground, then ramps with tall drops.</summary>
        private float BuildProfile(float depth)
        {
            const float sill = 2.5f, firstDepth = 7.5f, firstSlope = 0.68f, slope = 0.55f, drop = 0.45f;
            float rest = Mathf.Max(depth - firstDepth, 6f);
            Drops = Mathf.Clamp(Mathf.RoundToInt(rest / 12f), 1, 3);
            DropHeight = Mathf.Min(5.2f, rest / Drops * 0.8f);
            float ramp = Mathf.Max(0f, rest - Drops * DropHeight) / slope / Drops;
            profile.Clear();
            float t = 0f, y = L - FirstLip;
            profile.Add(new Vector2(t, y));
            void Piece(float len, float down) { t += len; y -= down; profile.Add(new Vector2(t, y)); }
            Piece(sill, 0f);
            Piece(firstDepth / firstSlope, firstDepth);
            for (int k = 0; k < Drops; k++)
            {
                Piece(3.5f, 0f);
                Piece(drop, DropHeight);
                Piece(4f, 0f);
                if (ramp > 0.5f) Piece(ramp, ramp * slope);
            }
            Piece(4f, 0f);
            return t;
        }

        /// <summary>Floor height along the descent.</summary>
        public float Floor(float t)
        {
            if (t <= profile[0].x) return profile[0].y;
            for (int i = 1; i < profile.Count; i++)
                if (t <= profile[i].x) return Mathf.Lerp(profile[i - 1].y, profile[i].y, (t - profile[i - 1].x) / Mathf.Max(0.001f, profile[i].x - profile[i - 1].x));
            return profile[profile.Count - 1].y;
        }

        private static float Open(float t) => Smooth01((t - 18f) / 8f);        // the gate widens into the gallery
        private float HalfWidth(float t) => Mathf.Lerp(GateHalfWidth, 5.4f, Open(t));
        // the roof follows the floor 3 m late, so there is always room over the lip of a drop
        private float Roof(float t) => Floor(t - 3f) + Mathf.Lerp(GateHeight, 8.5f, Open(t));

        private System.Random HallRandom()
        {
            var rng = new System.Random(Seed * 7919 + 13);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Side = rng.Next(2) == 0 ? 1 : -1;
            HU = R(43f, 49f); HW = R(29f, 33f);
            return rng;
        }

        // Recuperar la misma planta a partir de los dos marcadores de la sala ya horneada.
        internal static HieloCaveLayout RestoreHall(int number, Vector3 entry, Vector3 heart, float surface)
        {
            var h=new HieloCaveLayout {Seed=1000+(number-1)*17,L=surface,F=entry.y-.2f};
            var rng=h.HallRandom();
            h.HeartTop=h.F+3;
            h.A=new Vector2(heart.x-entry.x,heart.z-entry.z).normalized;
            h.B=new Vector2(-h.A.y,h.A.x);
            h.Centre=new Vector2((entry.x+heart.x)*.5f,(entry.z+heart.z)*.5f)-h.B*(h.Side*8);
            h.GalleryLen=h.BuildProfile(surface-FirstLip-h.F);
            h.G0=h.Centre-h.A*(h.GalleryLen+2+h.HU);
            h.BuildHall(rng);
            return h;
        }

        internal IEnumerable<Vector3> ReturnLedges()
        {
            for(int i=1;i<profile.Count;i++)
                if(profile[i].x-profile[i-1].x<1 && profile[i-1].y-profile[i].y>1)
                    yield return Gate(profile[i].x,0,profile[i-1].y);
        }

        private void Plan()
        {
            var rng = HallRandom();
            Fp.BuildFields();

            // the gate: as deep as the mountain's tunnel is still wide enough, and shallow enough for the arch to stay inside
            float slotLen = Fp.Length, pick = -1f;
            for (float at = slotLen - 12f; at >= slotLen * 0.4f; at -= 1f) if (WidthAt(at) >= 9f) { pick = at; break; }
            if (pick < 0f) pick = slotLen * 0.55f;
            S1 = Mathf.Clamp(pick, 9f, Mathf.Max(9f, slotLen - 8f));
            G0 = PathAt(S1);
            Vector2 deep = Fp.End + Fp.EndDir.normalized * 10f;
            A = (deep - G0).normalized;
            if (A.sqrMagnitude < 0.5f) A = Vector2.up;
            B = new Vector2(-A.y, A.x);

            // depth: the hall ceiling keeps 6 m of rock under the lowest terrain above the whole footprint
            var probe = new List<Vector2>();
            float length = 60f;
            for (int pass = 0; pass < 4; pass++)
            {
                Vector2 centre = G0 + A * (length + 2f + HU);
                probe.Clear();
                for (float u = -HU - 6f; u <= HU + 10f; u += 5f)
                for (float w = -HW - 6f; w <= HW + 6f; w += 5f) probe.Add(centre + A * u + B * w);
                for (float t = 12f; t <= length + 4f; t += 4f) { probe.Add(G0 + A * t + B * 6f); probe.Add(G0 + A * t - B * 6f); }
                MinTerrain = GroundMin(probe);
                float depth = Mathf.Max(L - FirstLip - (MinTerrain - 6f - HallHeight), 24f);
                float next = BuildProfile(depth);
                bool same = Mathf.Abs(next - length) < 1f;
                length = next;
                if (same) break;
            }
            F = profile[profile.Count - 1].y;
            GalleryLen = length;
            Centre = G0 + A * (GalleryLen + 2f + HU);

            for (HoleStart = 0f; HoleStart < length && Floor(HoleStart) > L - 0.22f; HoleStart += 0.25f) { }
            for (HoleEnd = HoleStart; HoleEnd < length && Roof(HoleEnd) > L - 0.4f; HoleEnd += 0.25f) { }
            for (CoverEnd = HoleEnd; CoverEnd < length && Roof(CoverEnd) + Shell + 1f > L - 1.2f; CoverEnd += 0.25f) { }

            HeartTop = F + 3.0f;
            BuildBoulders(new System.Random(Seed * 3181 + 7));
            BuildHall(rng);
            float yTop = L + GateHeight + Shell + 2f, yBottom = F - PitDepth - 3f;
            // domain: bounding box of gate, gallery and hall
            var bb = new Bounds(new Vector3(G0.x, yTop, G0.y), Vector3.zero);
            var back = G0 - A * 3f;
            bb.Encapsulate(new Vector3(back.x, yTop, back.y));
            for (float u = -HU - 5f; u <= HU + 16f; u += 8f)
            for (float w = -HW - 5f; w <= HW + 5f; w += 8f) bb.Encapsulate(new Vector3(Centre.x + A.x * u + B.x * w, yBottom, Centre.y + A.y * u + B.y * w));
            bb.Expand(new Vector3(14f, 0f, 14f));
            Domain = new Bounds(new Vector3(bb.center.x, (yTop + yBottom) * 0.5f, bb.center.z), new Vector3(bb.size.x, yTop - yBottom, bb.size.z));
            MouthPoint = new Vector3(Fp.Mouth.x, L, Fp.Mouth.y);
        }

        // ---------------------------------------------------------------- the gate in the mountain

        public void Local(float x, float z, out float t, out float across)
        {
            t = (x - G0.x) * A.x + (z - G0.y) * A.y;
            across = (x - G0.x) * B.x + (z - G0.y) * B.y;
        }

        /// <summary>Terrain is cut here (under the walls of the arch, so its edge never shows).</summary>
        public bool HoleAt(float x, float z)
        {
            Local(x, z, out float t, out float across);
            // starts on the flat sill (floor 6 cm under the ground): where the cut began only at the ramp, the terrain's coarse
            // holes left a lip that tripped the character going down and could push it through the floor coming up
            return t >= 0.5f && t <= HoleEnd + 0.5f && Mathf.Abs(across) < HalfWidth(t) + 0.75f;
        }

        /// <summary>The cut of the terrain as the snow shader draws it (exact edges): origin and axis, then length range and half width.</summary>
        public Vector4 CutA => new Vector4(G0.x, G0.y, A.x, A.y);
        public Vector4 CutB => new Vector4(HoleStart, HoleEnd + 0.5f, GateHalfWidth + 0.75f, 0f);

        /// <summary>The room taken by the arch: the mountain model's own geometry there is removed.</summary>
        public bool InGate(Vector3 p, float margin = 0f)
        {
            Local(p.x, p.z, out float t, out float across);
            if (t > -10f && t < -0.4f && Mathf.Abs(across) < GateHalfWidth - 0.1f + margin && p.y > L + 0.3f && p.y < L + GateHeight) return true;   // ribs across the way
            return t >= -0.4f - margin && t <= CoverEnd && Mathf.Abs(across) < HalfWidth(t) + 1.0f + margin && p.y < Roof(t) + 1.2f && p.y > Floor(t) - 2f;
        }

        /// <summary>How much daylight reaches a surface point (1 outside, 0 deep inside).</summary>
        public float Daylight(Vector3 p)
        {
            Local(p.x, p.z, out float t, out float across);
            if (p.y > L - 1.5f && (t < -0.2f || Mathf.Abs(across) > HalfWidth(t) + 0.9f || p.y > Roof(t) + 0.9f)) return 1f;
            if (p.y < L - 14f) return 0f;
            return 1f - Smooth01((t - 1f) / 11f);
        }

        private float ShellDist(float x, float y, float z)
        {
            Local(x, z, out float t, out float across);
            float jag = Cells(across * 0.33f, y * 0.33f, 3.7f, Seed + 71) * 0.9f;
            float ends = Mathf.Max(-t - jag + 0.4f, t - CoverEnd);
            if (ends > 6f) return ends;
            float hw = HalfWidth(Mathf.Max(0f, t)), floor = Floor(t), roof = Roof(Mathf.Max(0f, t));
            float arch = Mathf.Clamp01(Mathf.Abs(across) / hw);
            float top = floor + (roof - floor) * (1f - 0.26f * arch * arch);
            float ox = Mathf.Abs(across) - hw, oy = Mathf.Max(y - top, floor - y);
            float outside = Mathf.Sqrt(Mathf.Pow(Mathf.Max(ox, 0f), 2f) + Mathf.Pow(Mathf.Max(oy, 0f), 2f)) + Mathf.Min(Mathf.Max(ox, oy), 0f);
            // big blocks of rock, never thinner than the wall needs to be closed
            float thick = Shell * (0.85f + 0.45f * Cells(x * 0.2f, y * 0.24f, z * 0.2f, Seed + 70) + 0.25f * (N2(across * 0.55f, y * 0.55f, Seed + 72) - 0.5f));
            // thinner at the very face, where the boulders give the outline
            float rock = outside - thick * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(t / 4f));
            // big boulders piled along the face of the arch, so its outline is broken rock and not a smooth wall
            if (t < 7f)
                foreach (var b in Boulders)
                {
                    float du = (t - b.x) / b.w, dv = (across - b.y) / b.w, dy = (y - b.z) / b.w;
                    float d = (Mathf.Sqrt(du * du + dv * dv + dy * dy) - 1f) * b.w + (Cells(x * 0.9f, y * 0.9f, z * 0.9f, Seed + 73) - 0.5f) * 0.35f;
                    rock = Mathf.Min(rock, d);
                }
            // rock only around the passage, never across it (the passage itself stays open from both ends)
            return Mathf.Max(Mathf.Max(rock, -outside), Mathf.Max(-t - 2.2f, t - CoverEnd));
        }

        /// <summary>(distance along the descent, across, height, radius) of the rocks heaped around the gate.</summary>
        private readonly List<Vector4> Boulders = new List<Vector4>();

        private void BuildBoulders(System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Boulders.Clear();
            for (float sg = -1f; sg <= 1f; sg += 2f)
            {
                // a leaning stack beside the passage, biggest at the foot
                Boulders.Add(new Vector4(R(0.3f, 1.0f), sg * (GateHalfWidth + 2.6f), L + R(0.0f, 0.5f), R(2.3f, 2.9f)));
                Boulders.Add(new Vector4(R(-1.1f, -0.3f), sg * (GateHalfWidth + R(1.1f, 1.5f)), L - 0.1f, R(0.9f, 1.3f)));
                Boulders.Add(new Vector4(R(-0.4f, 0.4f), sg * (GateHalfWidth + R(3.6f, 4.4f)), L - 0.2f, R(1.2f, 1.7f)));
                Boulders.Add(new Vector4(R(0.1f, 1.2f), sg * (GateHalfWidth + R(1.6f, 2.2f)), L + R(2.8f, 3.4f), R(1.5f, 2.1f)));
                Boulders.Add(new Vector4(R(0.6f, 1.8f), sg * (GateHalfWidth + R(1.0f, 1.6f)), L + R(5.0f, 5.6f), R(1.4f, 1.9f)));
            }
            // crown: irregular blocks over the lintel
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.Lerp(-0.75f, 0.75f, k / 4f) + R(-0.08f, 0.08f);
                float r = R(1.1f, 2.0f);
                Boulders.Add(new Vector4(R(0.2f, 1.8f), a * (GateHalfWidth + 1.0f), L + GateHeight + 0.55f * r + 0.5f - 1.2f * a * a + R(-0.2f, 0.5f), r));
            }
        }

        /// <summary>The flat sheet where the buried rock ends under the ground (never seen): dropped from the mesh.</summary>
        public bool IsCap(Vector3 c, Vector3 normal) => normal.y > 0.5f && c.y > L - 1.9f && c.y < L - 0.5f
            && GalleryAir(c.x, c.y + 0.7f, c.z) > 0.1f;   // the floor of the passage has the passage's own air over it

        public Vector3 ToWorld(float u, float w, float y) => new Vector3(Centre.x + A.x * u + B.x * w, y, Centre.y + A.y * u + B.y * w);

        private void BuildHall(System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float sgn = Side;
            float floorY = F - PitDepth;

            // plazas at both ends spanning from the middle to the run wall (the wall route lands on them)
            float plazaW0 = -sgn * 7f, plazaW1 = sgn * (HW + 1.5f);
            AddBox(-HU - 3f, -HU + PlazaDepth, plazaW0, plazaW1, F, "plaza");
            AddBox(HU - PlazaDepth - 2f, HU + 14f, -sgn * (HW + 1.5f), plazaW1, HeartTop, "heart");   // full width: the chain may end anywhere
            EntryPoint = ToWorld(-HU + PlazaDepth * 0.5f, sgn * 8f, F);
            HeartPoint = ToWorld(HU - PlazaDepth * 0.5f, sgn * 8f, HeartTop);
            FlamePoint = ToWorld(HU + 2f, sgn * 6f, HeartTop);

            // the secret: caves alternate between a chamber high in the far wall and a tunnel at the bottom of the pit
            SecretHigh = (Seed / 17) % 2 == 0;
            if (SecretHigh)
            {
                float su = R(-3f, 5f), floor = F + 6f;
                tunnel = new Vector4(su, -sgn * (HW - 3f), -sgn * (HW + 7f), floor);
                chamber = new Vector3(su, floor, -sgn * (HW + 8f));
                // the rock that hides the mouth (and the perch to jump in from: Z or a run up its side)
                Solids.Add(new Pillar { Cu = su + 0.6f, Cw = -sgn * (HW - 7.5f), Rx = 3.0f, Rz = 2.6f, Rot = R(-0.3f, 0.3f), Top = F + 9f, Flare = 1.2f, Role = "screen" });
                Perches.Add(ToWorld(su, -sgn * (HW - 7.5f), F + 9f));
            }
            else
            {
                float face = HU - PlazaDepth - 2f, sw = sgn * R(11f, 17f), floor = F - PitDepth + 0.5f;
                tunnel = new Vector4(face - 2f, sw, face + 7f, floor);
                chamber = new Vector3(face + 9f, floor, sw);
                Solids.Add(new Pillar { Cu = face - 4.4f, Cw = sw, Rx = 2.2f, Rz = 2.9f, Rot = R(-0.2f, 0.2f), Top = floor + 4.5f, Flare = 0.2f, Role = "screen" });
            }
            SecretPoint = ToWorld(chamber.x, chamber.z, chamber.y + 1.3f);

            // wall-run buttresses against the straight wall: gaps of ~11 m along the wall (only a double jump or a wall run crosses)
            float uStart = -HU + PlazaDepth, uEnd = HU - PlazaDepth - 2f;
            float bLen = 7f, gap = (uEnd - uStart - 2f * bLen) / 3f;
            for (int k = 0; k < 2; k++)
            {
                float u0 = uStart + gap + k * (bLen + gap);
                float top = F + 0.6f + k * 1.1f;
                AddBox(u0, u0 + bLen, sgn * (HW - 6.5f), sgn * (HW + 1.5f), top, "buttress");
            }

            // the pillar chain: wide columns rising from the pit floor along a zigzag across the hall. Edge gaps 3.5-5.8 m (a running
            // jump covers 9.2 m), two long links of 8-9.8 m (double jump or dash), steps of at most 1.1 m.
            float edgeStart = -HU + PlazaDepth, edgeEnd = HU - PlazaDepth - 2f;
            float X(float f) => Mathf.Lerp(edgeStart, edgeEnd, f);
            Vector2[] wps =
            {
                new Vector2(X(0f), -sgn * 4f), new Vector2(X(0.27f), -sgn * (HW - 10f)), new Vector2(X(0.52f), -sgn * 1f),
                new Vector2(X(0.78f), -sgn * (HW - 11f)), new Vector2(X(1.05f), -sgn * 5f),
            };
            var samples = new List<Vector2>();
            for (int i = 0; i + 1 < wps.Length; i++)
            {
                float len = Vector2.Distance(wps[i], wps[i + 1]);
                for (float d = 0f; d < len; d += 0.25f) samples.Add(Vector2.Lerp(wps[i], wps[i + 1], d / len));
            }
            var chain = new List<Pillar>();
            float prevTop = F;
            int at = 0;
            while (chain.Count < 20 && at < samples.Count)
            {
                var p = new Pillar { Rx = R(3.6f, 5.0f), Rz = R(3.4f, 4.8f), Rot = R(0f, Mathf.PI), Flare = 1.4f, Role = "chain" };
                bool longLink = chain.Count == 2 || chain.Count == 5;
                float g = longLink ? R(8.0f, 9.8f) : R(3.5f, 5.8f);
                bool placed = false;
                for (; at < samples.Count; at++)
                {
                    p.Cu = samples[at].x; p.Cw = samples[at].y;
                    float free = chain.Count == 0 ? p.Cu - ExtentU(p) - edgeStart : EdgeGap(chain[chain.Count - 1], p);
                    if (free < g) continue;
                    bool clear = true;
                    for (int k = 0; k < chain.Count - 1; k++) if (EdgeGap(chain[k], p) < 2.0f) clear = false;
                    if (!clear) continue;
                    placed = true; break;
                }
                if (!placed) break;
                p.Cu = Mathf.Min(p.Cu, edgeEnd - ExtentU(p) - 2.5f);
                float progress = Mathf.Clamp01((p.Cu - edgeStart) / (edgeEnd - edgeStart));
                float want = F + 0.4f + (HeartTop - F - 0.8f) * progress + R(-0.8f, 0.8f);
                p.Top = Mathf.Clamp(want, prevTop - 1.0f, prevTop + (longLink ? 0.3f : 1.1f));
                prevTop = p.Top;
                chain.Add(p);
                Solids.Add(p);
                if (edgeEnd - (p.Cu + ExtentU(p)) <= 6.0f) break;
            }
            // last link up to the heart plaza <= 1.1 m
            chain[chain.Count - 1].Top = Mathf.Max(chain[chain.Count - 1].Top, HeartTop - 1.1f);
            for (int i = chain.Count - 2; i >= 0; i--) chain[i].Top = Mathf.Max(chain[i].Top, chain[i + 1].Top - 1.1f);
            chain[0].Top = Mathf.Min(chain[0].Top, F + 1.0f);
            for (int i = 1; i < chain.Count; i++) chain[i].Top = Mathf.Min(chain[i].Top, chain[i - 1].Top + 1.1f);
            ChainPillars = chain;

            // decoys: wide rocks of every height from the pit floor, never touching the route
            int decoys = 0, tries = 0;
            while (decoys < 11 && tries++ < 400)
            {
                float rx = R(2.6f, 4.6f), rz = R(2.6f, 4.6f);
                float cu = R(-HU + PlazaDepth + 4f, HU - PlazaDepth - 4f), cw = R(-HW + 5f, HW - 5f);
                if (Mathf.Abs(cw - sgn * (HW - 6f)) < 11f && cw * sgn > 0f) continue;   // keep the buttress strip clear
                bool ok = true;
                foreach (var s in Solids) if (Vector2.Distance(new Vector2(cu, cw), new Vector2(s.Cu, s.Cw)) < Mathf.Max(s.Rx, s.Rz) + Mathf.Max(rx, rz) + 2.4f) { ok = false; break; }
                if (!ok) continue;
                Solids.Add(new Pillar { Cu = cu, Cw = cw, Rx = rx, Rz = rz, Rot = R(0f, Mathf.PI), Top = F + R(-6f, 3.5f), Flare = 1.2f, Role = "decoy" });
                decoys++;
            }
            // two tall spires (wall-run towers, Z anchors) on the side opposite the buttresses
            for (int k = 0; k < 2; k++)
            {
                float cu = (k == 0 ? -1f : 1f) * R(12f, 18f), cw = -sgn * (HW - 8f);
                bool ok = true;
                foreach (var s in Solids) if (Vector2.Distance(new Vector2(cu, cw), new Vector2(s.Cu, s.Cw)) < Mathf.Max(s.Rx, s.Rz) + 5.5f) ok = false;
                if (!ok) { cu += 6f; }
                var sp = new Pillar { Cu = cu, Cw = cw, Rx = 2.9f, Rz = 3.1f, Rot = R(0f, 3f), Top = F + 13f, Flare = 1.6f, Role = "spire" };
                Solids.Add(sp);
                Perches.Add(ToWorld(cu, cw, sp.Top));
            }
            // way back up from the pit: a chain of boulders against the face of the entry plaza (1.5 m steps)
            for (int k = 0; k < 6; k++)
            {
                float cu = -HU + PlazaDepth + 2.2f + k * 4.3f;
                Solids.Add(new Pillar { Cu = cu, Cw = sgn * 14f + R(-0.6f, 0.6f), Rx = 2.6f, Rz = 2.4f, Rot = R(0f, 3f), Top = F - 1.35f * (k + 1), Flare = 0.3f, Role = "stair" });
            }

            // fixed lamps (lit crystal clusters): the gate, along the descent, the plazas and the heart
            for (float sg = -1f; sg <= 1f; sg += 2f)
            {
                AddLamp(Gate(-2.4f, sg * (GateHalfWidth + 0.5f), Floor(0f) - 0.2f), (Vector3.up + AxisSide * sg * 0.35f).normalized, 11f, 1.25f, 2.0f);
                AddLamp(Gate(0.2f, sg * (GateHalfWidth + 0.5f), L + 2.9f), (-Axis * 0.7f - AxisSide * sg + Vector3.up * 0.3f).normalized, 8f, 0.9f, 1.3f);
            }
            int index = 0;
            for (float t = 6f; t < GalleryLen - 4f; t += 10.5f, index++)
            {
                float sg = index % 2 == 0 ? 1f : -1f;
                AddLamp(Gate(t, sg * (HalfWidth(t) - 0.35f), Floor(t) - 0.15f), (Vector3.up - AxisSide * sg * 0.7f).normalized, 11f, 1.2f, 1.2f);
            }
            // dormant clusters along the way in and spread over the hall, so waking them lights the whole cave (no random
            // numbers here: the rest of the cave must come out exactly as before)
            ClusterSpots.Clear();
            for (int k = 0; k < 3; k++)
            {
                float t = GalleryLen * (0.24f + 0.27f * k), sg = k % 2 == 0 ? -1f : 1f;
                ClusterSpots.Add(Gate(t, sg * (HalfWidth(t) - 1.5f), Floor(t)));
            }
            ClusterSpots.Add(ToWorld(-HU + 8f, -sgn * 12f, F));
            ClusterSpots.Add(ToWorld(-HU + 6f, sgn * 19f, F));
            ClusterSpots.Add(ToWorld(-18f, 0f, F - PitDepth));
            ClusterSpots.Add(ToWorld(6f, -sgn * 11f, F - PitDepth));
            ClusterSpots.Add(ToWorld(24f, sgn * 6f, F - PitDepth));
            ClusterSpots.Add(ToWorld(HU - 8f, sgn * 17f, HeartTop));
            ClusterSpots.Add(ToWorld(HU - 5f, -sgn * 8f, HeartTop));
            AddLamp(ToWorld(-HU + 3f, sgn * 12f, F - 0.2f), Vector3.up, 18f, 1.3f, 1.8f);
            AddLamp(ToWorld(-HU + 4f, -sgn * 5f, F - 0.2f), Vector3.up, 14f, 1.0f, 1.2f);
            AddLamp(ToWorld(HU + 8f, sgn * 6f, HeartTop - 0.2f), (Vector3.up - Axis * 0.3f).normalized, 24f, 1.5f, 3.0f);
            AddLamp(ToWorld(HU - 4f, -sgn * 14f, HeartTop - 0.2f), Vector3.up, 14f, 1.0f, 1.2f);
        }

        public Vector3 Axis => new Vector3(A.x, 0f, A.y);
        private Vector3 AxisSide => new Vector3(B.x, 0f, B.y);
        private Vector3 Gate(float t, float across, float y) => new Vector3(G0.x + A.x * t + B.x * across, y, G0.y + A.y * t + B.y * across);

        public void AddLamp(Vector3 basePoint, Vector3 up, float radius, float power, float size) =>
            Glows.Add(new Glow { Base = basePoint, Up = up, Pos = basePoint + up * Mathf.Max(0.8f, size * 0.7f), Radius = radius, Power = power, Size = size,
                Color = new Color(0.10f, 0.46f, 1f) });

        public List<Pillar> ChainPillars;

        private void AddBox(float u0, float u1, float w0, float w1, float top, string role)
        {
            if (w0 > w1) { var t = w0; w0 = w1; w1 = t; }
            Solids.Add(new Pillar { Cu = (u0 + u1) * 0.5f, Cw = (w0 + w1) * 0.5f, Rx = (u1 - u0) * 0.5f, Rz = (w1 - w0) * 0.5f, Rot = 0f, Top = top, Box = true, Flare = 0f, Role = role });
        }

        private static float ExtentU(Pillar p)
        {
            if (p.Box) return p.Rx;
            float c = Mathf.Cos(p.Rot), s = Mathf.Sin(p.Rot);
            return Mathf.Sqrt(p.Rx * p.Rx * c * c + p.Rz * p.Rz * s * s);
        }

        private static float Reach(Pillar p, Vector2 dir)
        {
            float c = Mathf.Cos(p.Rot), s = Mathf.Sin(p.Rot);
            float lx = (dir.x * c + dir.y * s) / p.Rx, lz = (-dir.x * s + dir.y * c) / p.Rz;
            return 1f / Mathf.Sqrt(lx * lx + lz * lz);
        }

        /// <summary>Free distance between the rims of two round pillars along the line joining them.</summary>
        public static float EdgeGap(Pillar a, Pillar b)
        {
            Vector2 d = new Vector2(b.Cu - a.Cu, b.Cw - a.Cw); float dist = d.magnitude;
            if (dist < 0.01f) return -a.Rx - b.Rx;
            Vector2 n = d / dist;
            return dist - Reach(a, n) - Reach(b, -n);
        }

        // ---------------------------------------------------------------- the field

        private float GalleryAir(float x, float y, float z)
        {
            Local(x, z, out float t, out float across);
            float hw = HalfWidth(Mathf.Clamp(t, 0f, GalleryLen)) + (Fbm2(x * 0.08f, z * 0.08f, Seed) - 0.5f) * 2.4f * Open(t);
            float d2 = Mathf.Max(Mathf.Abs(across) - hw, Mathf.Max(-t, t - GalleryLen - 2f));
            if (d2 > 8f) return d2;
            float floor = Floor(t);
            float arch = Mathf.Clamp01(Mathf.Abs(across) / hw);
            float ceil = floor + (Roof(t) - floor) * (1f - 0.26f * arch * arch) + (Fbm2(x * 0.1f, z * 0.1f, Seed + 5) - 0.5f) * 1.5f * Open(t);
            return Mathf.Max(d2, SMax(floor - y, y - ceil, 0.9f));
        }

        private float RoundedBox(float u, float w, float hu, float hw, float r)
        {
            float qu = Mathf.Abs(u) - (hu - r), qw = Mathf.Abs(w) - (hw - r);
            float ou = Mathf.Max(qu, 0f), ow = Mathf.Max(qw, 0f);
            return Mathf.Sqrt(ou * ou + ow * ow) + Mathf.Min(Mathf.Max(qu, qw), 0f) - r;
        }

        private float HallAir(float x, float y, float z, out float floorY, out float u, out float w)
        {
            float px = x - Centre.x, pz = z - Centre.y;
            u = px * A.x + pz * A.y; w = px * B.x + pz * B.y;
            floorY = F - PitDepth + (Fbm2(u * 0.06f, w * 0.06f, Seed + 9) - 0.5f) * 1.4f;
            if (Mathf.Abs(u) > HU + 24f || Mathf.Abs(w) > HW + 8f) return Mathf.Max(Mathf.Abs(u) - HU - 24f, Mathf.Abs(w) - HW - 8f);
            // plan: rounded rectangle; the wall on the run side stays almost flat, the others wobble
            float runSide = Mathf.Clamp01((w * Side - (HW - 10f)) / 6f);
            float amp = Mathf.Lerp(2.2f, 0.35f, runSide) ;
            float d2 = RoundedBox(u, w, HU, HW, HR) + (Fbm2(u * 0.07f, w * 0.07f, Seed + 21) - 0.5f) * 2f * amp;
            // broken rock walls; the wall-run side stays flat
            if (d2 > -4f && d2 < 4f) d2 += (Cells(u * 0.22f, y * 0.17f, w * 0.22f, Seed + 63) - 0.55f) * 2.4f * (1f - runSide);
            // heart alcove cut into the far wall
            float au = (u - (HU + 2f)) / 11f, aw = (w - Side * 6f) / 9.5f;
            float alcove = (Mathf.Sqrt(au * au + aw * aw) - 1f) * 9.5f;
            d2 = Mathf.Min(d2, alcove);
            float edge = Mathf.Max(Mathf.Abs(u) / HU, Mathf.Abs(w) / HW);
            float ceil = F + HallHeight - 6f * Smooth01((edge - 0.55f) / 0.45f) + (Fbm2(u * 0.05f, w * 0.05f, Seed + 33) - 0.5f) * 2.2f;
            // alcove ceiling is lower and domed
            float alcoveCeil = HeartTop + 11f - 5f * Mathf.Clamp01((au * au + aw * aw));
            if (alcove < 0.5f && u > HU - 3f) ceil = Mathf.Min(ceil, alcoveCeil);
            if (y > ceil - 5f) ceil += (Cells(u * 0.28f, 0.5f, w * 0.28f, Seed + 64) - 0.45f) * 3.2f;
            float air = Mathf.Max(d2, SMax(floorY - y, y - ceil, 1.6f));
            return air;
        }

        private float SolidDist(Pillar s, float u, float w, float y, float floorY)
        {
            float du = u - s.Cu, dw = w - s.Cw;
            float plan;
            if (s.Box)
            {
                plan = RoundedBox(du, dw, s.Rx, s.Rz, 1.2f);
            }
            else
            {
                float c = Mathf.Cos(s.Rot), sn = Mathf.Sin(s.Rot);
                float a = (du * c + dw * sn) / s.Rx, b = (-du * sn + dw * c) / s.Rz;
                plan = (Mathf.Sqrt(a * a + b * b) - 1f) * Mathf.Min(s.Rx, s.Rz);
            }
            plan += (N2(u * 0.33f, w * 0.33f, Seed + 40) - 0.5f) * 0.8f;
            if (!s.Box && plan < 3f && plan > -3f)
            {
                // broken rock sides: blocks, beds and a narrower waist under a full-size top (the rim keeps its shape)
                float below = Mathf.Clamp01((s.Top - y) / 1.6f);
                float h = Mathf.Clamp01((y - floorY) / Mathf.Max(1f, s.Top - floorY));
                float waist = Mathf.Sin(Mathf.Clamp01((h - 0.15f) / 0.8f) * Mathf.PI);
                float block = Cells(u * 0.42f, y * 0.30f, w * 0.42f, Seed + 60);
                float bed = Mathf.Abs(((y * 0.42f + N2(u * 0.2f, w * 0.2f, Seed + 61)) % 1f + 1f) % 1f - 0.5f) * 2f;
                plan += below * ((0.55f - block) * 1.3f + (bed - 0.5f) * 0.35f + waist * 0.55f);
            }
            else if (s.Box && plan < 3f && plan > -3f && s.Role != "buttress")
                plan += Mathf.Clamp01((s.Top - y) / 1.6f) * (0.5f - Cells(u * 0.35f, y * 0.3f, w * 0.35f, Seed + 62)) * 1.2f;
            if (s.Flare > 0f)
            {
                float t = Mathf.Clamp01((floorY + 2.4f - y) / 2.4f);
                plan -= s.Flare * t * t;
            }
            float top = s.Top + (N2(u * 0.5f, w * 0.5f, Seed + 50) - 0.5f) * 0.24f;
            return SMax(plan, y - top, 0.6f);
        }

        /// <summary>The hidden pocket: a low passage and a small domed chamber with a flat floor.</summary>
        private float PocketAir(float u, float w, float y)
        {
            float floor = tunnel.w, passage;
            if (SecretHigh)
            {
                float w0 = Mathf.Min(tunnel.y, tunnel.z), w1 = Mathf.Max(tunnel.y, tunnel.z);
                passage = Mathf.Max(Mathf.Abs(u - tunnel.x) - 1.6f, Mathf.Max(w0 - w, w - w1));
            }
            else passage = Mathf.Max(Mathf.Abs(w - tunnel.y) - 1.5f, Mathf.Max(tunnel.x - u, u - tunnel.z));
            passage = Mathf.Max(passage, Mathf.Max(floor - y, y - (floor + 2.8f)));
            float cu = u - chamber.x, cy = y - (floor + 1.2f), cw = w - chamber.z;
            float room = Mathf.Sqrt(cu * cu + cy * cy * 1.5f + cw * cw) - 3.8f;
            room = Mathf.Max(room, floor - y);
            return Mathf.Min(passage, room);
        }

        /// <summary>Signed distance to the cave air (negative inside). Thread safe.</summary>
        public float Air(float x, float y, float z)
        {
            float g = GalleryAir(x, y, z);
            float hall = HallAir(x, y, z, out float floorY, out float u, out float w);
            if (hall < 12f)
            {
                float solid = 1e6f;
                for (int i = 0; i < Solids.Count; i++)
                {
                    var s = Solids[i];
                    float reach = (s.Box ? Mathf.Max(s.Rx, s.Rz) : Mathf.Max(s.Rx, s.Rz)) + 6f;
                    if (Mathf.Abs(u - s.Cu) > reach || Mathf.Abs(w - s.Cw) > reach) continue;
                    solid = Mathf.Min(solid, SolidDist(s, u, w, y, floorY));
                }
                hall = Mathf.Max(hall, -solid);
            }
            if (hall < 40f) hall = Mathf.Min(hall, PocketAir(u, w, y));
            float air = Mathf.Min(g, hall);
            // above ground only the arch is rock; everything else is the open air of the mountain's tunnel
            if (y > L - 1.2f) air = Mathf.Min(air, -ShellDist(x, y, z));
            return air;
        }
    }
}
