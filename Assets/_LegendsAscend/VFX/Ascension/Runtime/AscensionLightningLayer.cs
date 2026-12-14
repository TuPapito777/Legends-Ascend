using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Ascension
{
    // Irregular lightning: tall columns from the ground (with a branch) and short arcs crackling around the body.
    // Fixed pool of LineRenderers; paths regenerate by midpoint displacement into preallocated buffers.
    public sealed class AscensionLightningLayer : AscensionLayer
    {
        const int ColumnPoints = 28, BranchPoints = 10, ArcPoints = 12;
        readonly Material bolt, darkBolt;
        const int RayPoints = 14;
        Bolt[] rays; float rayClock;
        static readonly int Tint = Shader.PropertyToID("_Tint"), CoreColor = Shader.PropertyToID("_CoreColor"), Intensity = Shader.PropertyToID("_Intensity");

        sealed class Bolt { public LineRenderer Line, Branch; public float Life, MaxLife, Width; public bool Red; public Vector3[] Points, BranchBuf; }
        Bolt[] columns, arcs;
        float columnClock, arcClock;

        public AscensionLightningLayer(Material bolt, Material darkBolt) { this.bolt = bolt; this.darkBolt = darkBolt; }

        LineRenderer Line(string name, int points, Material mat = null)
        {
            var go = new GameObject(name); go.transform.SetParent(C.Root, false);
            var r = go.AddComponent<LineRenderer>(); r.sharedMaterial = mat ? mat : bolt; r.useWorldSpace = true; r.positionCount = points;
            r.numCornerVertices = 0; r.numCapVertices = 0; r.textureMode = LineTextureMode.Stretch; r.alignment = LineAlignment.View;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false; return r;
        }

        protected override void Build()
        {
            var p = C.Profile;
            columns = new Bolt[p.ColumnBolts]; arcs = new Bolt[p.ArcBolts];
            for (int i = 0; i < columns.Length; i++)
                columns[i] = new Bolt { Line = Line("Lightning column " + i, ColumnPoints), Branch = Line("Lightning branch " + i, BranchPoints), Points = new Vector3[ColumnPoints], BranchBuf = new Vector3[BranchPoints] };
            for (int i = 0; i < arcs.Length; i++)
                arcs[i] = new Bolt { Line = Line("Lightning arc " + i, ArcPoints), Points = new Vector3[ArcPoints] };
            rays = new Bolt[darkBolt ? 12 : 0];
            for (int i = 0; i < rays.Length; i++)
                rays[i] = new Bolt { Line = Line("Lightning dark ray " + i, RayPoints, darkBolt), Points = new Vector3[RayPoints] };
        }

        void Displace(Vector3[] pts, int count, Vector3 a, Vector3 b, float rough)
        {
            pts[0] = a; pts[count - 1] = b;
            var dir = b - a; float len = dir.magnitude; var axis = len > 1e-4f ? dir / len : Vector3.up;
            var side = Vector3.Cross(axis, Vector3.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
            var side2 = Vector3.Cross(axis, side);
            float wander = 0, wander2 = 0;
            for (int i = 1; i < count - 1; i++)
            {
                float t = (float)i / (count - 1);
                // Random walk + sharp kinks = irregular, electric look.
                wander += C.Range(-1f, 1f) * rough * len / count * 2.2f; wander2 += C.Range(-1f, 1f) * rough * len / count * 2.2f;
                float envelope = Mathf.Sin(t * Mathf.PI);
                pts[i] = Vector3.Lerp(a, b, t) + side * (wander * envelope) + side2 * (wander2 * envelope);
            }
        }

        void SpawnColumn(Bolt b, in AscensionFrame f)
        {
            var p = C.Profile; float h = C.Height;
            float ang = C.Random01() * Mathf.PI * 2, rad = C.Range(p.ColumnRadiusMin, p.ColumnRadiusMax) * h;
            var ground = C.Feet + new Vector3(Mathf.Cos(ang) * rad, 0, Mathf.Sin(ang) * rad);
            var top = ground + new Vector3(C.Range(-0.6f, 0.6f) * h, p.ColumnHeight * h * C.Range(0.75f, 1.1f), C.Range(-0.6f, 0.6f) * h);
            Displace(b.Points, ColumnPoints, top, ground, 0.09f);
            b.Line.SetPositions(b.Points);
            b.Red = C.Random01() < 0.28f;
            b.Width = h * C.Range(0.06f, 0.13f);
            int from = Mathf.RoundToInt(C.Range(6, 16));
            var start = b.Points[from];
            var end = start + new Vector3(C.Range(-1f, 1f) * h, -C.Range(0.4f, 1.1f) * h, C.Range(-1f, 1f) * h);
            Displace(b.BranchBuf, BranchPoints, start, end, 0.14f);
            b.Branch.SetPositions(b.BranchBuf);
            b.MaxLife = b.Life = C.Range(0.07f, 0.16f);
            C.StrikeEnergy = Mathf.Max(C.StrikeEnergy, 0.7f);
        }

        void SpawnArc(Bolt b)
        {
            float h = C.Height;
            var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.8f - 0.3f;
            var a = C.Chest + dir.normalized * h * C.Range(0.35f, 0.7f);
            var d2 = (dir + Random.insideUnitSphere * 0.9f).normalized;
            var e = C.Chest + d2 * h * C.Range(0.4f, 0.9f);
            Displace(b.Points, ArcPoints, a, e, 0.2f);
            b.Line.SetPositions(b.Points);
            b.Red = C.Random01() < 0.4f; b.Width = h * C.Range(0.025f, 0.05f);
            b.MaxLife = b.Life = C.Range(0.05f, 0.11f);
            C.StrikeEnergy = Mathf.Max(C.StrikeEnergy, 0.35f);
        }

        // Black/violet rays bursting outward from the body before the aura erupts.
        void SpawnRay(Bolt b)
        {
            float h = C.Height;
            var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.9f + 0.05f; dir.Normalize();
            var a = C.Chest + dir * h * C.Range(0.12f, 0.3f);
            var e = a + dir * h * C.Range(1.0f, 2.6f) + Random.insideUnitSphere * 0.3f * h;
            Displace(b.Points, RayPoints, a, e, 0.16f);
            b.Line.SetPositions(b.Points);
            b.Width = h * C.Range(0.05f, 0.1f);
            b.MaxLife = b.Life = C.Range(0.07f, 0.16f);
        }

        void Draw(LineRenderer line, Bolt b, in AscensionFrame f, float weight, float widthScale)
        {
            var p = C.Profile;
            bool on = b.Life > 0 && weight > 0.001f; line.enabled = on; if (!on) return;
            float flicker = C.Range(0.55f, 1.25f) * Mathf.Clamp01(b.Life / Mathf.Max(0.01f, b.MaxLife) * 2.5f);
            // After the transformation the remaining arcs are thicker, brighter and purple (user request 24-11).
            float after = f.Persistent ? 1f : Mathf.Clamp01(f.Reveal);
            line.widthMultiplier = b.Width * widthScale * C.Range(0.8f, 1.2f) * Mathf.Lerp(1f, p.PersistentLightningWidth, after);
            var charge = b.Red ? p.ChargeBoltRed : p.ChargeBolt;
            var tint = Color.Lerp(Color.Lerp(charge, p.GoldBolt, f.Gold), p.PersistentBoltColor, after);
            Block.Clear(); Block.SetColor(Tint, tint);
            Block.SetColor(CoreColor, Color.Lerp(Color.Lerp(new Color(2.6f, 2.4f, 3.6f), new Color(4f, 3.6f, 2.4f), f.Gold), new Color(3.4f, 2.2f, 4.6f), after));
            Block.SetFloat(Intensity, p.LightningIntensity * weight * flicker * Mathf.Lerp(1f, p.PersistentLightningBoost, after));
            line.SetPropertyBlock(Block);
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            float colRate = f.Columns * 26f, arcRate = f.Lightning * 30f;
            columnClock += dt * colRate; arcClock += dt * arcRate;
            foreach (var b in columns)
            {
                b.Life -= dt;
                if (b.Life <= -C.Range(0.01f, 0.08f) && columnClock >= 1 && f.Columns > 0.01f) { columnClock -= 1; SpawnColumn(b, f); }
                Draw(b.Line, b, f, f.Columns, 1); Draw(b.Branch, b, f, f.Columns * 0.8f, 0.6f);
            }
            foreach (var b in arcs)
            {
                b.Life -= dt;
                if (b.Life <= -C.Range(0.0f, 0.05f) && arcClock >= 1 && f.Lightning > 0.01f) { arcClock -= 1; SpawnArc(b); }
                Draw(b.Line, b, f, Mathf.Clamp01(f.Lightning * 1.5f), 1);
            }
            rayClock += dt * f.DarkRays * 55f;
            foreach (var b in rays)
            {
                b.Life -= dt;
                if (b.Life <= -C.Range(0f, 0.04f) && rayClock >= 1 && f.DarkRays > 0.01f) { rayClock -= 1; SpawnRay(b); }
                bool on = b.Life > 0 && f.DarkRays > 0.001f; b.Line.enabled = on; if (!on) continue;
                b.Line.widthMultiplier = b.Width * C.Range(0.8f, 1.2f);
                Block.Clear(); Block.SetColor(Tint, C.Profile.ChargeMid * 0.9f);
                Block.SetFloat(Intensity, Mathf.Clamp01(f.DarkRays * 1.5f) * C.Range(0.7f, 1.2f));
                b.Line.SetPropertyBlock(Block);
            }
            columnClock = Mathf.Min(columnClock, 3); arcClock = Mathf.Min(arcClock, 3); rayClock = Mathf.Min(rayClock, 3);
        }

        public override void Clear()
        {
            if (columns != null) foreach (var b in columns) { b.Life = 0; if (b.Line) b.Line.enabled = false; if (b.Branch) b.Branch.enabled = false; }
            if (arcs != null) foreach (var b in arcs) { b.Life = 0; if (b.Line) b.Line.enabled = false; }
            if (rays != null) foreach (var b in rays) { b.Life = 0; if (b.Line) b.Line.enabled = false; }
            columnClock = arcClock = rayClock = 0;
        }
    }
}
