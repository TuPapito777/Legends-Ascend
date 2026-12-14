using System;
using UnityEngine;

namespace LegendsAscend.Tower
{
    /// <summary>Portal de ascensión: bloqueado → activación → abierto. Al entrar abierto avisa al director.</summary>
    public sealed class FloorPortal : MonoBehaviour
    {
        public enum State { Locked, Activating, Open }
        public Transform Player;
        public float EnterRadius = 2.2f;
        public State Current { get; private set; } = State.Locked;
        public event Action Entered;

        Material surface; Light glow; Transform disc; float activateT; bool fired;

        public static FloorPortal Create(Transform parent, Vector3 position, float yaw, Material obsidian, Material crystal)
        {
            var root = new GameObject("Portal_Ascension");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var rng = new System.Random(7);
            for (int s = -1; s <= 1; s += 2)
            {
                var p = new GameObject("Pilar"); p.transform.SetParent(root.transform, false);
                p.transform.localPosition = new Vector3(2.6f * s, 0, 0);
                var m = LowPolyMesh.Frustum(6, 0.8f, 0.55f, 6f, 0.1f, rng);
                p.AddComponent<MeshFilter>().sharedMesh = m; p.AddComponent<MeshRenderer>().sharedMaterial = obsidian;
                p.AddComponent<MeshCollider>().sharedMesh = m;
            }
            var lintel = new GameObject("Dintel"); lintel.transform.SetParent(root.transform, false);
            lintel.transform.localPosition = new Vector3(0, 6.2f, 0);
            var lm = LowPolyMesh.Box(new Vector3(6.8f, 0.8f, 1.2f));
            lintel.AddComponent<MeshFilter>().sharedMesh = lm; lintel.AddComponent<MeshRenderer>().sharedMaterial = obsidian;
            var portal = root.AddComponent<FloorPortal>();
            var d = new GameObject("Superficie"); d.transform.SetParent(root.transform, false);
            d.transform.localPosition = new Vector3(0, 3.1f, 0);
            d.transform.localRotation = Quaternion.Euler(90, 0, 0);
            d.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Frustum(20, 2.1f, 2.1f, 0.12f, 0f, rng);
            portal.surface = new Material(crystal) { name = "PortalSurface" };
            d.AddComponent<MeshRenderer>().sharedMaterial = portal.surface;
            portal.disc = d.transform;
            var lg = new GameObject("Luz"); lg.transform.SetParent(root.transform, false); lg.transform.localPosition = new Vector3(0, 3f, -1.2f);
            portal.glow = lg.AddComponent<Light>(); portal.glow.type = LightType.Point; portal.glow.range = 12f; portal.glow.shadows = LightShadows.None;
            portal.Apply(0f);
            return portal;
        }

        public void Unlock() { if (Current == State.Locked) { Current = State.Activating; activateT = 0f; } }
        void OnDestroy() { if (surface) Destroy(surface); }

        void Apply(float k)
        {
            Color baseC = Color.Lerp(new Color(0.15f, 0.12f, 0.14f), new Color(1f, 0.8f, 0.35f), k);
            surface.SetColor("_BaseColor", baseC);
            surface.EnableKeyword("_EMISSION");
            surface.SetColor("_EmissionColor", Color.Lerp(new Color(0.15f, 0.02f, 0.02f), new Color(4f, 2.4f, 0.6f), k));
            glow.color = Color.Lerp(new Color(0.6f, 0.1f, 0.05f), new Color(1f, 0.8f, 0.4f), k);
            glow.intensity = Mathf.Lerp(0.6f, 5f, k);
        }

        void Update()
        {
            if (Current == State.Activating)
            {
                activateT += Time.deltaTime / 2.5f;
                Apply(Mathf.Clamp01(activateT));
                if (activateT >= 1f) Current = State.Open;
            }
            if (Current == State.Open)
            {
                disc.Rotate(0, 90f * Time.deltaTime, 0, Space.Self);
                glow.intensity = 4.5f + Mathf.Sin(Time.time * 4f) * 1f;
                if (!fired && Player && Vector3.Distance(Player.position, transform.position + Vector3.up * 1.2f) < EnterRadius + 1.2f)
                { fired = true; Entered?.Invoke(); }
            }
        }
    }

    /// <summary>Fragmento del portal: cristal flotante que se recoge al acercarse.</summary>
    public sealed class PortalShard : MonoBehaviour
    {
        public Transform Player;
        public float PickupRadius = 1.7f;
        public event Action<PortalShard> Collected;
        Vector3 basePos; bool taken;

        public static PortalShard Create(Transform parent, Vector3 position, Material crystal, int index)
        {
            var go = new GameObject("Fragmento_" + index);
            go.transform.SetParent(parent, false); go.transform.position = position;
            var vis = new GameObject("Cristal"); vis.transform.SetParent(go.transform, false);
            // modelo Meshy de la esquirla del portal (28-11-2026); la roca de cristal queda como reserva
            if (!LegendsAscend.Pickups.PickupArt.Spawn(LegendsAscend.Pickups.PickupKind.PortalFragment, vis.transform, 1.0f))
            {
                vis.transform.localScale = new Vector3(0.45f, 0.8f, 0.45f);
                vis.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Rock(new System.Random(index + 11), 0.15f);
                vis.AddComponent<MeshRenderer>().sharedMaterial = crystal;
            }
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.82f, 0.4f); l.range = 3.5f; l.intensity = 0.8f; l.shadows = LightShadows.None;
            // haz vertical para encontrarlo desde lejos
            var beam = new GameObject("Haz"); beam.transform.SetParent(go.transform, false);
            beam.transform.localPosition = Vector3.zero;
            beam.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Frustum(6, 0.05f, 0.01f, 40f, 0f, new System.Random(1));
            beam.AddComponent<MeshRenderer>().sharedMaterial = crystal;
            var s = go.AddComponent<PortalShard>(); s.basePos = position;
            return s;
        }

        void Update()
        {
            if (taken) return;
            transform.position = basePos + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.25f;
            transform.Rotate(0, 120f * Time.deltaTime, 0);
            if (Player && Vector3.Distance(Player.position + Vector3.up, transform.position) < PickupRadius)
            { taken = true; Collected?.Invoke(this); Destroy(gameObject); }
        }
    }

    /// <summary>Altar que se activa permaneciendo dentro; el progreso baja lentamente si el jugador sale.</summary>
    public sealed class CaptureAltar : MonoBehaviour
    {
        public Transform Player;
        public float Radius = 3.2f, Seconds = 9f, Decay = 0.35f;
        public float Progress { get; private set; }
        public bool Active { get; private set; }
        public bool PlayerInside { get; private set; }
        [Tooltip("Ritmo de activación con criaturas dentro del círculo (1 = sin efecto). Provisional.")]
        public float ContestedRate = 0.3f;
        public bool Contested { get; private set; }
        float nextContestCheck;
        public event Action<CaptureAltar> Activated;

        int CountInside()
        {
            int n = 0;
            foreach (var m in LegendsAscend.Enemies.ForestPack.All)
            {
                if (!m || !m.isActiveAndEnabled || !m.Health || !m.Health.IsAlive) continue;
                Vector3 e = m.transform.position - transform.position;
                if (new Vector2(e.x, e.z).magnitude < Radius + 0.4f && Mathf.Abs(e.y) < 2.5f) n++;
            }
            return n;
        }
        Material ring; Light glow;
        void OnDestroy() { if (ring) Destroy(ring); }

        public static CaptureAltar Create(Transform parent, Vector3 position, Material obsidian, Material crystal, int index)
        {
            var go = new GameObject("Altar_" + index);
            go.transform.SetParent(parent, false); go.transform.position = position;
            var rng = new System.Random(index + 31);
            var b = new GameObject("Base"); b.transform.SetParent(go.transform, false);
            var bm = LowPolyMesh.Frustum(8, 3.4f, 3.2f, 0.25f, 0.03f, rng);
            b.AddComponent<MeshFilter>().sharedMesh = bm; b.AddComponent<MeshRenderer>().sharedMaterial = obsidian;
            b.AddComponent<MeshCollider>().sharedMesh = bm;
            var c = new GameObject("Obelisco"); c.transform.SetParent(go.transform, false);
            var cm = LowPolyMesh.Frustum(4, 0.6f, 0.15f, 3.2f, 0.05f, rng);
            c.AddComponent<MeshFilter>().sharedMesh = cm;
            var a = go.AddComponent<CaptureAltar>();
            a.ring = new Material(crystal) { name = "AltarRing" };
            c.AddComponent<MeshRenderer>().sharedMaterial = a.ring;
            c.AddComponent<MeshCollider>().sharedMesh = cm;
            a.glow = go.AddComponent<Light>(); a.glow.type = LightType.Point; a.glow.range = 9f; a.glow.shadows = LightShadows.None;
            a.Paint();
            return a;
        }

        void Paint()
        {
            float k = Active ? 1f : Progress;
            Color c = Active ? new Color(1f, 0.85f, 0.3f) : Color.Lerp(new Color(0.5f, 0.1f, 0.05f), new Color(0.4f, 0.9f, 1f), k);
            if (Contested && !Active) c = Color.Lerp(c, new Color(1f, 0.12f, 0.08f), 0.5f + 0.5f * Mathf.Sin(Time.time * 12f));   // disputado: parpadeo rojo
            ring.SetColor("_BaseColor", c); ring.EnableKeyword("_EMISSION"); ring.SetColor("_EmissionColor", c * Mathf.Lerp(0.5f, 1.6f, k));
            glow.color = c; glow.intensity = Mathf.Lerp(0.8f, 4f, k) * (PlayerInside && !Active ? 1f + Mathf.Sin(Time.time * 10f) * 0.2f : 1f);
        }

        void Update()
        {
            if (!Player) return;
            Vector3 d = Player.position - transform.position;
            PlayerInside = !Active && new Vector2(d.x, d.z).magnitude < Radius && Mathf.Abs(d.y) < 2.5f;
            if (!Active)
            {
                // conquista disputada (28-11-2026, provisional): con criaturas vivas dentro del círculo el altar avanza
                // a ContestedRate; hay que sacarlas o derrotarlas para activarlo a ritmo normal
                if (Time.time >= nextContestCheck) { nextContestCheck = Time.time + 0.25f; Contested = CountInside() > 0; }
                float gain = Contested ? ContestedRate : 1f;
                Progress = Mathf.Clamp01(Progress + (PlayerInside ? gain * Time.deltaTime / Seconds : -Time.deltaTime * Decay / Seconds));
                if (Progress >= 1f) { Active = true; Activated?.Invoke(this); }
            }
            Paint();
        }
    }
}
