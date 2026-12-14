using System.Collections.Generic;
using LegendsAscend.Progression;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Tower
{
    public enum LinkKind { Jump, Climb, WallRun, Drop, Grapple, Bridge }

    /// <summary>Aviso que se muestra la primera vez que el jugador se acerca a un punto.</summary>
    public sealed class MazeHint { public Vector3 Position; public float Radius; public string Text; }

    /// <summary>Paso entre dos celdas del recorrido de referencia (lo usa el bot de pruebas).</summary>
    public sealed class MazeLink { public MazeNode From, To; public LinkKind Kind; public Vector3 Dir; public float Side; public bool Main; }

    /// <summary>Celda del laberinto: pasillo de suelo (Top 0) o bloque macizo con techo transitable.</summary>
    public sealed class MazeNode
    {
        public Vector3 Center; public Vector2 Size; public float Top, Bottom; public bool Arena, Branch; public int Tier;
        public Bounds Box => new Bounds(new Vector3(Center.x, (Top + Bottom) * 0.5f, Center.z), new Vector3(Size.x, Mathf.Max(0.01f, Top - Bottom), Size.y));
        public Vector3 TopCenter => new Vector3(Center.x, Top, Center.z);
    }

    /// <summary>
    /// Laberinto de muros gruesos al estilo del mapa de referencia (Test_Matar10 / Test_Parkour_Referencia_Video,
    /// revisión del usuario 26-11-2026): suelo continuo, bloques macizos de techo plano a 3,2 / 6,4 / 9,6 m, sin escaleras
    /// ni rampas. Abajo, los pasillos del laberinto (6 m) y patios abiertos para pelear. Arriba, los techos de los muros
    /// forman otra red conectada: un segundo «piso» que también es un laberinto. Se sube escalando los muros (carrera
    /// vertical por la pared) con, como máximo, 3,2 m de diferencia entre un techo y el siguiente. Hay varias cimas con meseta
    /// grande repartidas por el mapa y el portal se esconde en una de ellas (revisión del usuario 30-11-2026).
    /// </summary>
    public sealed partial class VolcanicArena
    {
        const float Sub = 6f, Tier = 3.2f;
        readonly List<MazeNode> nodes = new List<MazeNode>();
        public IReadOnlyList<MazeNode> Nodes => nodes;
        public readonly List<MazeLink> Links = new List<MazeLink>();
        public readonly List<MazeHint> Hints = new List<MazeHint>();

        int N, S; float off;
        bool[,] wall;       // S×S: celda maciza (muro) o pasillo
        int[,] tier;        // altura en «pisos» de 3,2 m de cada muro (1..MaxTier)
        /// <summary>
        /// Alturas apiladas de muro (revisión del usuario 28-11-2026: «más muros arriba del laberinto»). Antes 3 (9,6 m);
        /// luego 5; ahora 6 (19,2 m) solo en las atalayas, que tapan la vista de las cimas (4–5 pisos). Vecinos siempre a un solo
        /// escalón de 3,2 m: todo se sube escalando.
        /// </summary>
        public const int MaxTier = 6;
        MazeNode[,] cellNode;

        public ArenaInfo BuildMaze(FloorDefinition def)
        {
            var m = Current = For(def.Biome);
            var rng = new System.Random(def.Seed);
            if (root) Destroy(root.gameObject);
            root = new GameObject("Laberinto_Piso" + def.Number).transform;
            root.SetParent(transform, false);
            nodes.Clear(); Links.Clear(); Hints.Clear();
            var info = new ArenaInfo();

            N = Mathf.Min(12, 8 + def.Number / 4);   // celdas del laberinto (8×8 en el piso 1 → 102 m de lado)
            S = 2 * N + 1;
            off = -S * Sub * 0.5f;
            wall = new bool[S, S]; tier = new int[S, S]; cellNode = new MazeNode[S, S];
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++) wall[i, j] = true;

            // 1) laberinto perfecto (DFS) sobre las celdas; los muros son gruesos (una subcelda de 6 m)
            var seen = new bool[N, N];
            var stack = new Stack<(int x, int z)>(); stack.Push((0, 0)); seen[0, 0] = true; Open(0, 0);
            while (stack.Count > 0)
            {
                var (x, z) = stack.Peek();
                var opts = new List<(int, int)>();
                foreach (var (dx, dz) in Dirs) { int nx = x + dx, nz = z + dz; if (nx >= 0 && nz >= 0 && nx < N && nz < N && !seen[nx, nz]) opts.Add((nx, nz)); }
                if (opts.Count == 0) { stack.Pop(); continue; }
                var (cx, cz) = opts[rng.Next(opts.Count)];
                Open(cx, cz); OpenBetween(x, z, cx, cz); seen[cx, cz] = true; stack.Push((cx, cz));
            }
            // bucles: más de un camino por el suelo
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++)
            {
                if (x + 1 < N && rng.NextDouble() < 0.14) OpenBetween(x, z, x + 1, z);
                if (z + 1 < N && rng.NextDouble() < 0.14) OpenBetween(x, z, x, z + 1);
            }
            // patios para pelear (2×2 celdas → 30×30 m)
            var yards = new List<(int x, int z)>();
            for (int t = 0, made = 0; t < 60 && made < 2 + N / 4; t++)
            {
                int x = rng.Next(N - 1), z = rng.Next(N - 1);
                if (x + z < 2) continue;   // no en el inicio
                bool far = true; foreach (var y in yards) if (Mathf.Abs(y.x - x) < 3 && Mathf.Abs(y.z - z) < 3) far = false;
                if (!far) continue;
                Yard(x, z); yards.Add((x, z)); made++;
            }
            var bossYard = (x: N - 3, z: N - 3);
            if (def.Mission == MissionKind.Guardian) { Yard(bossYard.x, bossYard.z); yards.Add(bossYard); }

            // 2) alturas (revisión del usuario 30-11-2026: «que el portal no sea tan obvio»). Antes: una sola cima en la
            // esquina final con anillos 5→4→3→2→1, que se veía como una escalera hacia el portal. Ahora: varias CIMAS
            // repartidas, cada una con una meseta de 3×3 bloques (18×18 m), alturas de fondo variadas (1–3) y algunas
            // atalayas más altas que las cimas que tapan la vista. El portal está en UNA de las cimas, elegida al azar.
            // Regla de escalada intacta: dos techos vecinos difieren como mucho en 3,2 m.
            var protect = new bool[S, S];
            var peaks = PlacePeaks(rng, yards, protect);
            // el techo del muro exterior no puede ser una autopista: se corta cada pocos tramos
            for (int k = 3; k < S - 3; k += 4) { wall[k, 0] = false; wall[0, k] = false; wall[k, S - 1] = false; wall[S - 1, k] = false; }
            GroundFix(rng, protect);
            HeightField(rng, peaks, protect);
            var reach = ReachableRoofs();
            var summit = PickPortalPeak(rng, peaks, reach);
            var dist = WallBfs(summit.i, summit.j);

            // 3) geometría: suelo, bloques macizos (techo con material de suelo), muro exterior alto
            float span = S * Sub;
            Block("SueloPelea", new Vector3(0f, -0.5f, 0f), new Vector3(span + 2f, 1f, span + 2f), m.Ground);
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++)
            {
                Vector3 c = SubPos(i, j);
                if (!wall[i, j])
                {
                    var g = new MazeNode { Center = c, Size = new Vector2(Sub, Sub), Top = 0f, Bottom = -1f, Tier = 0 };
                    nodes.Add(g); cellNode[i, j] = g;
                    continue;
                }
                float h = tier[i, j] * Tier;
                var n = new MazeNode { Center = c, Size = new Vector2(Sub, Sub), Top = h, Bottom = 0f, Tier = tier[i, j] };
                nodes.Add(n); cellNode[i, j] = n;
                // muros encima de muros (petición del usuario 27-11-2026): cada altura es un bloque visible propio con una
                // junta saliente entre ellos; la colisión sigue siendo UNA caja de altura completa (sin costuras que
                // enganchen la carrera por pared ni cambios en el NavMesh). La malla combinada no añade draw calls.
                var wallGo = Block("Muro", new Vector3(c.x, Tier * 0.5f, c.z), new Vector3(Sub, Tier, Sub), m.Rock, false);
                var wallCol = wallGo.AddComponent<BoxCollider>(); wallCol.size = new Vector3(Sub, h, Sub); wallCol.center = new Vector3(0f, (h - Tier) * 0.5f, 0f);
                for (int k = 1; k < tier[i, j]; k++)
                {
                    Block("MuroApilado", new Vector3(c.x, k * Tier + Tier * 0.5f, c.z), new Vector3(Sub - 0.02f, Tier, Sub - 0.02f), m.Rock, false);
                    foreach (var (dx, dz) in Dirs)
                    {
                        int a2 = i + dx, b2 = j + dz;
                        if (a2 >= 0 && b2 >= 0 && a2 < S && b2 < S && wall[a2, b2] && tier[a2, b2] > k) continue;   // cara tapada por el vecino
                        Vector3 e = c + new Vector3(dx, 0, dz) * (Sub * 0.5f + 0.05f); e.y = k * Tier;
                        Block("Junta", e, dx != 0 ? new Vector3(0.16f, 0.22f, Sub + 0.16f) : new Vector3(Sub + 0.16f, 0.22f, 0.16f), m.Accent, false);
                    }
                }
                // techo transitable con el suelo del bioma (antes el nivel 2 usaba el cristal emisivo y se veía como una losa de luz)
                Block("Techo", new Vector3(c.x, h - 0.04f, c.z), new Vector3(Sub - 0.02f, 0.1f, Sub - 0.02f), m.Ground, false);
                // cornisa: borde oscuro algo más ancho en lo alto del muro (silueta nítida estilo anime; marca el techo transitable)
                foreach (var (dx, dz) in Dirs)
                {
                    int a2 = i + dx, b2 = j + dz;
                    if (a2 >= 0 && b2 >= 0 && a2 < S && b2 < S && wall[a2, b2] && tier[a2, b2] >= tier[i, j]) continue;   // borde interior: sin cornisa
                    Vector3 e = c + new Vector3(dx, 0, dz) * (Sub * 0.5f + 0.06f); e.y = h - 0.12f;
                    Block("Cornisa", e, dx != 0 ? new Vector3(0.26f, 0.3f, Sub + 0.26f) : new Vector3(Sub + 0.26f, 0.3f, 0.26f), m.Accent, false);
                    // cristales luminosos en algunas caras que dan a un pasillo (luz anime con el bloom, sin luces reales)
                    if (a2 >= 0 && b2 >= 0 && a2 < S && b2 < S && !wall[a2, b2] && rng.NextDouble() < 0.16)
                    {
                        Vector3 g = c + new Vector3(dx, 0, dz) * (Sub * 0.5f + 0.08f); g.y = Mathf.Min(h - 0.9f, 2.2f);
                        Block("CristalMuro", g, dx != 0 ? new Vector3(0.18f, 1.1f, 0.5f) : new Vector3(0.5f, 1.1f, 0.18f), m.Crystal, false);
                    }
                }
            }
            float outerH = MaxTier * Tier + 6f;
            for (int s = 0; s < 4; s++)
            {
                bool xSide = s < 2; float sign = s % 2 == 0 ? 1f : -1f;
                Vector3 c = (xSide ? Vector3.right : Vector3.forward) * (span * 0.5f + 0.5f) * sign + Vector3.up * outerH * 0.5f;
                Block("MuroExterior", c, xSide ? new Vector3(1f, outerH, span + 2f) : new Vector3(span + 2f, outerH, 1f), m.Rock);   // sillares (antes acento liso)
            }

            // 4) puntos de juego
            info.Spawn = SubPos(1, 1) + Vector3.up * 0.1f;
            // mirar hacia el pasillo abierto (no a una esquina de muro)
            info.SpawnYaw = !wall[2, 1] ? 90f : !wall[1, 2] ? 0f : 45f;
            info.Portal = SubPos(summit.i, summit.j) + Vector3.up * (tier[summit.i, summit.j] * Tier + 0.55f);
            info.Center = def.Mission == MissionKind.Guardian ? YardCenter(bossYard.x, bossYard.z) : info.Portal;
            foreach (var y in yards) { info.ArenaCenters.Add(YardCenter(y.x, y.z)); }
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++)
                if (!wall[i, j] && Vector3.Distance(SubPos(i, j), info.Spawn) > 14f) info.GroundPoints.Add(SubPos(i, j));
            // altares en patios repartidos
            var ys = new List<(int x, int z)>(yards);
            for (int i = 0; i < def.AltarCount; i++)
                info.AltarPoints.Add(ys.Count > 0 ? YardCenter(ys[i % ys.Count].x, ys[i % ys.Count].z) + new Vector3(i % 2 == 0 ? 4f : -4f, 0, 0) : info.GroundPoints[rng.Next(info.GroundPoints.Count)]);
            // callejones sin salida (suelo) y atalayas (techos altos): fragmentos del portal y Fragmentos de Piedra
            var deadEnds = new List<Vector3>();
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) if ((x > 1 || z > 1) && Openings(x, z) == 1) deadEnds.Add(SubPos(2 * x + 1, 2 * z + 1));
            var towers = new List<Vector3>();
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++) if (wall[i, j] && reach[i, j] && tier[i, j] >= 2 && dist[i, j] > 9) towers.Add(SubPos(i, j) + Vector3.up * tier[i, j] * Tier);
            Shuffle(deadEnds, rng); Shuffle(towers, rng);
            // las cimas sin portal también premian (señuelos): van primero, así reciben los Fragmentos de Piedra y orbes
            var decoys = new List<Vector3>();
            foreach (var pk in peaks) if ((pk.i != summit.i || pk.j != summit.j) && reach[pk.i, pk.j]) decoys.Add(SubPos(pk.i, pk.j) + Vector3.up * tier[pk.i, pk.j] * Tier);
            towers.InsertRange(0, decoys);
            for (int i = 0; i < Mathf.Max(deadEnds.Count, towers.Count); i++)
            {
                if (i < towers.Count) info.HighPoints.Add(towers[i] + Vector3.up * 1.2f);
                if (i < deadEnds.Count) info.HighPoints.Add(deadEnds[i] + Vector3.up * 1.2f);
            }
            for (int i = 0; i < 3 && i < towers.Count; i++) info.FragmentSpots.Add(towers[i] + Vector3.up * 1.1f);       // premio del parkour
            for (int i = 0; i < 2 && i < deadEnds.Count; i++) info.FragmentSpots.Add(deadEnds[i] + Vector3.up * 1.1f);   // premio de explorar
            // orbes (suelo y techos) y charcas peligrosas en los pasillos
            for (int i = 0; i < 4 + N / 2 && info.GroundPoints.Count > 0; i++)
                ResourceOrb.CreatePrimitive(i % 2 == 0 ? OrbKind.Health : OrbKind.Mana, info.GroundPoints[rng.Next(info.GroundPoints.Count)] + Vector3.up * 0.8f, false, 1f).transform.SetParent(root, true);
            for (int i = 0; i < 3 && i < towers.Count - 3; i++)
                ResourceOrb.CreatePrimitive(OrbKind.Health, towers[3 + i] + Vector3.up * 0.8f, false, 1f).transform.SetParent(root, true);
            // lava viva en los pasillos (petición del usuario): brilla, ondula y reacciona a los golpes, pero NO daña y se
            // puede caminar por encima. Celdas de pasillo enteras, sin collider (se pisa el suelo, la lava queda 3 cm encima).
            var lavaMesh = LowPolyMesh.Grid(Sub, Sub, 12, 12);
            int lavaCells = 0, wantLava = Mathf.Max(6, S * S / 18);
            for (int t = 0; t < 400 && lavaCells < wantLava; t++)
            {
                int i = 1 + rng.Next(S - 2), j = 1 + rng.Next(S - 2);
                if (wall[i, j] || (i < 4 && j < 4)) continue;
                var cell = Solid("LavaViva", lavaMesh, m.Hazard, SubPos(i, j) + Vector3.up * 0.03f, false);
                cell.layer = HazardLayer;
                info.LavaCells.Add(SubPos(i, j));
                lavaCells++;
            }
            if (def.Biome == BiomeKind.Ice) SnowDrifts(rng, info);
            foreach (var n in nodes) info.SafeTops.Add(new Bounds(n.TopCenter + Vector3.down * 0.5f, new Vector3(n.Size.x, 1f, n.Size.y)));
            info.LavaSeaY = -12f;
            Hints.Add(new MazeHint { Position = info.Spawn, Radius = 4f, Text = "Corre hacia un muro para subir a los tejados. El portal se esconde en lo alto de una de las cimas: búscalo." });
            // Sin mar de lava ni volcanes de fondo (revisión del usuario 28-11-2026): el muro exterior (MaxTier·3,2 + 6 m)
            // cierra la vista y fuera no se juega. Antes: malla animada de 420×420 m (4.900 cuadros) + 6 volcanes.

            BuildRoute(summit.i, summit.j, dist);
            if (CombineEnabled) CombineStatic();

            BakeNavMesh();
            for (int i = info.GroundPoints.Count - 1; i >= 0; i--)
                if (NavMesh.SamplePosition(info.GroundPoints[i], out var hit, 2f, NavMesh.AllAreas)) info.GroundPoints[i] = hit.position;
                else info.GroundPoints.RemoveAt(i);
            info.Hints.AddRange(Hints);
            return info;
        }

        // ------------------------------------------------------------------ rejilla
        static readonly (int, int)[] Dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        Vector3 SubPos(int i, int j) => new Vector3(off + (i + 0.5f) * Sub, 0f, off + (j + 0.5f) * Sub);
        Vector3 YardCenter(int x, int z) => SubPos(2 * x + 2, 2 * z + 2);
        void Open(int x, int z) { wall[2 * x + 1, 2 * z + 1] = false; }
        void OpenBetween(int ax, int az, int bx, int bz) { wall[ax + bx + 1, az + bz + 1] = false; }
        void Yard(int x, int z)
        {
            for (int i = 2 * x + 1; i <= 2 * x + 3; i++) for (int j = 2 * z + 1; j <= 2 * z + 3; j++) wall[i, j] = false;
        }
        /// <summary>Todo pasillo del suelo debe estar conectado con el inicio (abre muros sueltos si hace falta).</summary>
        void GroundFix(System.Random rng, bool[,] protect)
        {
            for (int pass = 0; pass < S * S; pass++)
            {
                var d = new bool[S, S]; var q = new Queue<(int, int)>(); d[1, 1] = true; q.Enqueue((1, 1));
                while (q.Count > 0)
                {
                    var (i, j) = q.Dequeue();
                    foreach (var (dx, dz) in Dirs)
                    {
                        int a = i + dx, b = j + dz;
                        if (a >= 0 && b >= 0 && a < S && b < S && !wall[a, b] && !d[a, b]) { d[a, b] = true; q.Enqueue((a, b)); }
                    }
                }
                bool fixedOne = false, pending = false;
                for (int i = 1; i < S - 1 && !fixedOne; i++) for (int j = 1; j < S - 1 && !fixedOne; j++)
                {
                    if (wall[i, j] || d[i, j]) continue;
                    pending = true;
                    // abrir un muro que lo una con una zona conectada (sin tocar la cima ni sus muros)
                    foreach (var (dx, dz) in Dirs)
                    {
                        int a = i + dx, b = j + dz, c2 = i + 2 * dx, e = j + 2 * dz;
                        if (c2 <= 0 || e <= 0 || c2 >= S - 1 || e >= S - 1) continue;
                        if (protect[a, b]) continue;   // mesetas de las cimas
                        if (wall[a, b] && !wall[c2, e] && d[c2, e]) { wall[a, b] = false; fixedOne = true; break; }
                    }
                }
                if (!pending || !fixedOne) break;
            }
        }

        int Openings(int x, int z)
        {
            int n = 0; int i = 2 * x + 1, j = 2 * z + 1;
            foreach (var (dx, dz) in Dirs) { int a = i + dx, b = j + dz; if (a > 0 && b > 0 && a < S - 1 && b < S - 1 && !wall[a, b]) n++; }
            return n;
        }
        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); var t = list[i]; list[i] = list[k]; list[k] = t; }
        }

        // ------------------------------------------------------------------ cimas y alturas
        /// <summary>Cima: centro de una meseta de 3×3 bloques a la misma altura.</summary>
        public readonly struct Peak { public readonly int i, j, t; public Peak(int i, int j, int t) { this.i = i; this.j = j; this.t = t; } }
        readonly List<Peak> peakList = new List<Peak>();
        public IReadOnlyList<Peak> Peaks => peakList;
        /// <summary>Cima con el portal (índices de subcelda).</summary>
        public Peak PortalPeak { get; private set; }

        List<Peak> PlacePeaks(System.Random rng, List<(int x, int z)> yards, bool[,] protect)
        {
            peakList.Clear();
            int want = 3 + N / 4;   // 5 en el piso 1, 6 en los últimos
            for (int t = 0; t < 800 && peakList.Count < want; t++)
            {
                int i = 3 + rng.Next(S - 6), j = 3 + rng.Next(S - 6);
                if (i < 7 && j < 7) continue;   // lejos del inicio
                bool ok = true;
                foreach (var y in yards)   // la meseta no puede pisar un patio (subceldas 2x+1..2x+3)
                    if (i + 1 >= 2 * y.x + 1 && i - 1 <= 2 * y.x + 3 && j + 1 >= 2 * y.z + 1 && j - 1 <= 2 * y.z + 3) { ok = false; break; }
                foreach (var p in peakList) if (Mathf.Abs(p.i - i) + Mathf.Abs(p.j - j) < 6) { ok = false; break; }   // cabe en el piso 1 (17×17): mín. 3 cimas
                if (!ok) continue;
                peakList.Add(new Peak(i, j, 4 + rng.Next(2)));   // 12,8 m o 16 m: no más
                for (int a = i - 1; a <= i + 1; a++) for (int b = j - 1; b <= j + 1; b++) { wall[a, b] = true; protect[a, b] = true; }
            }
            return peakList;
        }

        /// <summary>
        /// Alturas: fondo suave de 1 a 3 pisos (ruido por bloques de 4 subceldas), mesetas en las cimas, atalayas sueltas de
        /// MaxTier y, al final, se «rellena» hacia arriba para que ningún techo quede a más de un piso de su vecino.
        /// </summary>
        void HeightField(System.Random rng, List<Peak> peaks, bool[,] protect)
        {
            int G = S / 4 + 2;
            var coarse = new float[G, G];
            for (int a = 0; a < G; a++) for (int b = 0; b < G; b++) coarse[a, b] = (float)rng.NextDouble();
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++)
            {
                if (!wall[i, j]) { tier[i, j] = 0; continue; }
                float u = i / 4f, v = j / 4f; int a = (int)u, b = (int)v; float fu = u - a, fv = v - b;
                fu = fu * fu * (3f - 2f * fu); fv = fv * fv * (3f - 2f * fv);
                float n = Mathf.Lerp(Mathf.Lerp(coarse[a, b], coarse[a + 1, b], fu), Mathf.Lerp(coarse[a, b + 1], coarse[a + 1, b + 1], fu), fv);
                tier[i, j] = 1 + Mathf.Clamp((int)(n * 3.2f), 0, 2);
                if (i < 6 && j < 6) tier[i, j] = 1;   // el inicio siempre se puede escalar
            }
            foreach (var p in peaks)
                for (int a = p.i - 1; a <= p.i + 1; a++) for (int b = p.j - 1; b <= p.j + 1; b++) tier[a, b] = p.t;
            // atalayas: torres altas y estrechas que tapan la vista de las cimas
            for (int k = 0, t = 0; k < 2 + N / 3 && t < 300; t++)
            {
                int i = 1 + rng.Next(S - 2), j = 1 + rng.Next(S - 2);
                if (!wall[i, j] || protect[i, j] || i + j < 12) continue;
                tier[i, j] = MaxTier; k++;
            }
            // regla de escalada: tier[c] >= tier[vecino] - 1 (solo sube; las cimas y atalayas no se rebajan)
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 0; i < S; i++) for (int j = 0; j < S; j++)
                {
                    if (!wall[i, j]) continue;
                    foreach (var (dx, dz) in Dirs)
                    {
                        int a = i + dx, b = j + dz;
                        if (a >= 0 && b >= 0 && a < S && b < S && wall[a, b] && tier[a, b] - 1 > tier[i, j]) { tier[i, j] = tier[a, b] - 1; changed = true; }
                    }
                }
            }
        }

        /// <summary>Techos a los que se llega desde el suelo: un muro de 1 piso junto a un pasillo y, de ahí, techo a techo.</summary>
        bool[,] ReachableRoofs()
        {
            var r = new bool[S, S]; var q = new Queue<(int, int)>();
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++)
            {
                if (!wall[i, j] || tier[i, j] != 1) continue;
                foreach (var (dx, dz) in Dirs)
                {
                    int a = i + dx, b = j + dz;
                    if (a >= 0 && b >= 0 && a < S && b < S && !wall[a, b]) { r[i, j] = true; q.Enqueue((i, j)); break; }
                }
            }
            while (q.Count > 0)
            {
                var (i, j) = q.Dequeue();
                foreach (var (dx, dz) in Dirs)
                {
                    int a = i + dx, b = j + dz;
                    if (a >= 0 && b >= 0 && a < S && b < S && wall[a, b] && !r[a, b] && Mathf.Abs(tier[a, b] - tier[i, j]) <= 1) { r[a, b] = true; q.Enqueue((a, b)); }
                }
            }
            return r;
        }

        /// <summary>El portal va en una cima alcanzable y lejos del inicio, elegida al azar (no siempre la más lejana).</summary>
        (int i, int j) PickPortalPeak(System.Random rng, List<Peak> peaks, bool[,] reach)
        {
            var far = new List<Peak>(); Peak best = default; float bestD = -1f;
            foreach (var p in peaks)
            {
                if (!reach[p.i, p.j]) continue;
                float d = Mathf.Sqrt((p.i - 1) * (p.i - 1) + (p.j - 1) * (p.j - 1));
                if (d >= S * 0.55f) far.Add(p);
                if (d > bestD) { bestD = d; best = p; }
            }
            if (far.Count > 0) best = far[rng.Next(far.Count)];
            if (bestD < 0f)   // sin cimas alcanzables (no debería pasar): el techo alcanzable más alto y lejano
            {
                float score = -1f;
                for (int i = 0; i < S; i++) for (int j = 0; j < S; j++)
                    if (reach[i, j] && tier[i, j] * 100f + i + j > score) { score = tier[i, j] * 100f + i + j; best = new Peak(i, j, tier[i, j]); }
            }
            PortalPeak = best;
            return (best.i, best.j);
        }

        /// <summary>Distancia (en celdas de muro adyacentes) desde la cima por la red de techos.</summary>
        int[,] WallBfs(int si, int sj)
        {
            var d = new int[S, S];
            for (int i = 0; i < S; i++) for (int j = 0; j < S; j++) d[i, j] = -1;
            var q = new Queue<(int, int)>(); d[si, sj] = 0; q.Enqueue((si, sj));
            while (q.Count > 0)
            {
                var (i, j) = q.Dequeue();
                foreach (var (dx, dz) in Dirs)
                {
                    int a = i + dx, b = j + dz;
                    if (a >= 0 && b >= 0 && a < S && b < S && wall[a, b] && d[a, b] < 0) { d[a, b] = d[i, j] + 1; q.Enqueue((a, b)); }
                }
            }
            return d;
        }

        /// <summary>
        /// Recorrido de referencia para el bot: del pasillo de inicio al muro contiguo (escalada) y por los techos hasta la
        /// cima, subiendo un nivel cada vez.
        /// </summary>
        void BuildRoute(int si, int sj, int[,] dist)
        {
            // pasillo más cercano al inicio que tenga al lado un muro de nivel 1 conectado con la cima
            (int i, int j) start = (-1, -1), first = (-1, -1); float bestD = float.MaxValue;
            Vector3 spawn = SubPos(1, 1);
            for (int i = 1; i < S - 1; i++) for (int j = 1; j < S - 1; j++)
            {
                if (wall[i, j]) continue;
                foreach (var (dx, dz) in Dirs)
                {
                    int a = i + dx, b = j + dz;
                    if (!wall[a, b] || dist[a, b] < 0 || tier[a, b] != 1) continue;
                    float dd = Vector3.Distance(SubPos(i, j), spawn);
                    if (dd < bestD) { bestD = dd; start = (i, j); first = (a, b); }
                }
            }
            if (first.i < 0) return;
            AddLink(cellNode[start.i, start.j], cellNode[first.i, first.j]);
            var cur = first;
            for (int guard = 0; guard < S * S && dist[cur.i, cur.j] > 0; guard++)
            {
                (int, int) next = cur;
                foreach (var (dx, dz) in Dirs)
                {
                    int a = cur.i + dx, b = cur.j + dz;
                    if (a >= 0 && b >= 0 && a < S && b < S && wall[a, b] && dist[a, b] == dist[cur.i, cur.j] - 1) { next = (a, b); break; }
                }
                if (next == cur) break;
                AddLink(cellNode[cur.i, cur.j], cellNode[next.Item1, next.Item2]);
                cur = next;
            }
        }

        void AddLink(MazeNode a, MazeNode b)
        {
            float dy = b.Top - a.Top;
            var kind = dy > 0.5f ? LinkKind.Climb : dy < -0.5f ? LinkKind.Drop : LinkKind.Bridge;
            var d = b.Center - a.Center; d.y = 0f;
            Links.Add(new MazeLink { From = a, To = b, Kind = kind, Dir = d.normalized, Main = true });
        }

        /// <summary>
        /// Rendimiento: une en una sola malla por material todas las piezas estáticas (muros, techos, suelo, muro exterior,
        /// decorado sin scripts). Los colliders se quedan en sus objetos; se quitan solo MeshRenderer/MeshFilter.
        /// Pasa de cientos de draw calls a unas pocas.
        /// </summary>
        // ¿algún script entre la pieza y la raíz del laberinto? (el propio generador está por encima de la raíz y no cuenta)
        bool HasScriptBelowRoot(Transform t)
        {
            for (; t && t != root; t = t.parent) if (t.GetComponent<MonoBehaviour>()) return true;
            return false;
        }

        /// <summary>Ventisqueros en pasillos del bioma de hielo: se atraviesan (sin collider) pero frenan (SnowDrift).</summary>
        void SnowDrifts(System.Random rng, ArenaInfo info)
        {
            var m = Current;
            int want = Mathf.Clamp(info.GroundPoints.Count / 6, 4, 14);
            for (int k = 0; k < want && info.GroundPoints.Count > 0; k++)
            {
                Vector3 p = info.GroundPoints[rng.Next(info.GroundPoints.Count)];
                if (Vector3.Distance(p, info.Spawn) < 10f) continue;
                var go = Solid("Ventisquero", LowPolyMesh.Rock(new System.Random(rng.Next()), 0.25f), m.Ground, p + Vector3.up * 0.05f, false);
                go.transform.localScale = new Vector3(4.6f, 0.55f, 4.6f);
                go.transform.rotation = Quaternion.Euler(0f, rng.Next(360), 0f);
                go.AddComponent<SnowDrift>().Radius = 2.4f;
            }
        }

        public static bool CombineEnabled = true;   // solo para medir antes/después en pruebas
        void CombineStatic()
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var toStrip = new List<GameObject>();
            foreach (Transform t in root)
            {
                var go = t.gameObject;
                if (go.GetComponents<MonoBehaviour>().Length > 0 || go.GetComponent<Light>() || go.layer == HazardLayer) continue;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (!mr || !mf.sharedMesh || !mr.sharedMaterial || HasScriptBelowRoot(mf.transform)) continue;
                    if (!groups.TryGetValue(mr.sharedMaterial, out var list)) groups[mr.sharedMaterial] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = root.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                    toStrip.Add(mf.gameObject);
                }
            }
            foreach (var kv in groups)
            {
                var mesh = new Mesh { name = "Combinado_" + kv.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject("Combinado_" + kv.Key.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = kv.Key;
                go.isStatic = true;
            }
            foreach (var go in toStrip)
            {
                var mr = go.GetComponent<MeshRenderer>(); if (mr) Destroy(mr);
                var mf = go.GetComponent<MeshFilter>();
                if (mf) { var m = mf.sharedMesh; var mc = go.GetComponent<MeshCollider>(); Destroy(mf); if (m && (!mc || mc.sharedMesh != m)) Destroy(m); }
            }
        }

        GameObject Block(string name, Vector3 center, Vector3 size, Material mat, bool collide = true)
        {
            var go = Solid(name, LowPolyMesh.Box(size), mat, center, false);
            if (collide) go.AddComponent<BoxCollider>().size = size;
            return go;
        }
    }
}
