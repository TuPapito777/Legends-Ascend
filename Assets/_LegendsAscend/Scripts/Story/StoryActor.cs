using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Story character: the Tripo model from <see cref="StoryCastVisuals"/> when there is one (07-12-2026: captain and soldiers),
    /// otherwise the PLACEHOLDER capsule + head + floating name.
    /// Moves by script only (no physics, no AI, no damage). Positions are snapped to the NavMesh when possible.
    /// </summary>
    public sealed class StoryActor : MonoBehaviour
    {
        public string DisplayName;
        TextMesh label;
        Transform body;
        Renderer[] renderers;
        Animator animator; Vector3 lastPosition; float speed; bool running;
        static readonly int IdleState = Animator.StringToHash("Idle"), RunState = Animator.StringToHash("FastRun");

        /// <param name="castOverride">Reparto visual propio (inicio en Asteria, 11-12-2026); null = el del Capítulo 1.</param>
        public static StoryActor Create(string name, Color color, Vector3 position, float height = 1.75f, Transform parent = null, StoryCastVisuals castOverride = null)
        {
            var root = new GameObject("Actor_" + name);
            if (parent) root.transform.SetParent(parent, false);
            var a = root.AddComponent<StoryActor>();
            a.DisplayName = name;
            var cast = castOverride ? castOverride : StoryCastVisuals.Current;
            if (cast && cast.TryGet(name, out var visual))
            {
                // Modelo real: Animator con Idle/FastRun (sin root motion); rostro estático por decisión del usuario.
                var model = Object.Instantiate(visual.Prefab, root.transform, false);
                model.name = "Modelo";
                if (visual.Scale > 0f) model.transform.localScale *= visual.Scale;
                a.animator = model.GetComponentInChildren<Animator>();
                if (a.animator) a.animator.applyRootMotion = false;
                a.body = root.transform;
                a.renderers = root.GetComponentsInChildren<Renderer>();
                a.lastPosition = position;
                a.Place(position);
                return a;
            }

            var mat = StoryWorld.Lit(color);

            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Cuerpo (reserva)";
            Object.Destroy(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(root.transform, false);
            capsule.transform.localScale = new Vector3(0.55f, height * 0.5f * 0.82f, 0.55f);
            capsule.transform.localPosition = Vector3.up * height * 0.41f;
            capsule.GetComponent<Renderer>().sharedMaterial = mat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Cabeza";
            Object.Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(root.transform, false);
            head.transform.localScale = Vector3.one * 0.36f;
            head.transform.localPosition = Vector3.up * (height - 0.18f);
            head.GetComponent<Renderer>().sharedMaterial = StoryWorld.Lit(Color.Lerp(color, new Color(0.95f, 0.8f, 0.68f), 0.6f));

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube); // shows facing direction
            Object.Destroy(nose.GetComponent<Collider>());
            nose.transform.SetParent(head.transform, false);
            nose.transform.localScale = new Vector3(0.25f, 0.2f, 0.4f); nose.transform.localPosition = new Vector3(0, 0, 0.45f);
            nose.GetComponent<Renderer>().sharedMaterial = mat;

            var labelGo = new GameObject("Nombre");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = Vector3.up * (height + 0.35f);
            a.label = labelGo.AddComponent<TextMesh>();
            a.label.text = name; a.label.characterSize = 0.08f; a.label.fontSize = 48;
            a.label.anchor = TextAnchor.MiddleCenter; a.label.alignment = TextAlignment.Center; a.label.color = Color.white;

            a.body = root.transform;
            a.renderers = root.GetComponentsInChildren<Renderer>();
            a.Place(position);
            return a;
        }

        void LateUpdate()
        {
            if (animator && Time.deltaTime > 0f)
            {
                Vector3 d = transform.position - lastPosition; d.y = 0f;
                lastPosition = transform.position;
                speed = Mathf.Lerp(speed, d.magnitude / Time.deltaTime, 1f - Mathf.Exp(-12f * Time.deltaTime));
                bool run = speed > (running ? 0.8f : 1.4f);
                if (run != running && animator.isActiveAndEnabled)
                {
                    running = run;
                    int state = run ? RunState : IdleState;
                    if (animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, 0.2f);
                }
            }
            var cam = Camera.main;
            if (label && cam) label.transform.rotation = Quaternion.LookRotation(label.transform.position - cam.transform.position);
        }

        public static Vector3 Snap(Vector3 p, float radius = 3f) =>
            NavMesh.SamplePosition(p, out var hit, radius, NavMesh.AllAreas) ? hit.position : p;

        public void Place(Vector3 position) => PlaceExact(Snap(position));
        internal void PlaceExact(Vector3 position) { transform.position = position; lastPosition = transform.position; speed = 0f; }
        public void Face(Vector3 point)
        {
            var d = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        }

        public void SetVisible(bool v) { foreach (var r in renderers) if (r) r.enabled = v; if (animator) { animator.enabled = v; running = false; speed = 0f; lastPosition = transform.position; } }
        public void SetLabel(string text) { if (label) label.text = text; }

        /// <summary>Walks/runs in a straight line (no pathfinding) at the given speed.</summary>
        public IEnumerator MoveTo(Vector3 target, float speed = 3.5f, bool snap = true)
        {
            if (snap) target = Snap(target);
            Face(target);
            while ((transform.position - target).sqrMagnitude > 0.01f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>Ballistic hop (e.g. Vael dropping from the wall, a character thrown by a blow).</summary>
        public IEnumerator Arc(Vector3 target, float height, float seconds, bool snap = true)
        {
            if (snap) target = Snap(target);
            Vector3 from = transform.position;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                transform.position = Vector3.Lerp(from, target, k) + Vector3.up * (4f * height * k * (1f - k));
                yield return null;
            }
            transform.position = target;
        }

        /// <summary>Falls flat (knocked out / dead) or stands back up.</summary>
        public IEnumerator Fall(bool down, float seconds = 0.35f)
        {
            Quaternion from = body.rotation;
            Quaternion yaw = Quaternion.Euler(0, body.eulerAngles.y, 0);
            Quaternion to = down ? yaw * Quaternion.Euler(-90f, 0, 0) : yaw;
            for (float t = 0; t < seconds; t += Time.deltaTime) { body.rotation = Quaternion.Slerp(from, to, t / seconds); yield return null; }
            body.rotation = to;
            if (label) label.gameObject.SetActive(!down);
        }

        /// <summary>Quick lunge forward and back (placeholder for an attack animation).</summary>
        public IEnumerator Strike(Vector3 toward, float distance = 1.2f, float seconds = 0.18f)
        {
            Face(toward);
            Vector3 home = transform.position;
            Vector3 hit = home + transform.forward * distance;
            for (float t = 0; t < seconds; t += Time.deltaTime) { transform.position = Vector3.Lerp(home, hit, t / seconds); yield return null; }
            for (float t = 0; t < seconds; t += Time.deltaTime) { transform.position = Vector3.Lerp(hit, home, t / seconds); yield return null; }
            transform.position = home;
        }
    }

    /// <summary>Takes the camera away from the orbit rig for scripted shots and gives it back.</summary>
    public sealed class StoryCamera
    {
        readonly Camera cam;
        readonly Testing.ProtagonistaOrbitCamera orbit;
        public bool Active { get; private set; }

        public StoryCamera(Camera cam, Testing.ProtagonistaOrbitCamera orbit) { this.cam = cam; this.orbit = orbit; }

        /// <summary>Pulls the camera towards the subject if a wall or roof is in between (no clipping into buildings).</summary>
        public static Vector3 Safe(Vector3 position, Vector3 lookAt)
        {
            Vector3 d = position - lookAt; float len = d.magnitude;
            if (len < 0.01f) return position;
            foreach (var hit in Physics.SphereCastAll(lookAt, 0.25f, d / len, len, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider is CharacterController || hit.distance <= 0f) continue; // the player, or already overlapping at the subject
                if (hit.distance < len) len = hit.distance;
            }
            return lookAt + d / d.magnitude * Mathf.Max(0.8f, len - 0.2f);
        }

        public void Cut(Vector3 position, Vector3 lookAt)
        {
            Take();
            position = Safe(position, lookAt);
            cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position));
        }

        public IEnumerator Move(Vector3 position, Vector3 lookAt, float seconds)
        {
            Take();
            position = Safe(position, lookAt);
            Vector3 p0 = cam.transform.position; Quaternion r0 = cam.transform.rotation;
            Quaternion r1 = Quaternion.LookRotation(lookAt - position);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(p0, position, k), Quaternion.Slerp(r0, r1, k));
                yield return null;
            }
            cam.transform.SetPositionAndRotation(position, r1);
        }

        void Take() { if (Active) return; Active = true; if (orbit) orbit.enabled = false; }

        /// <summary>Back to the orbit camera, placed behind <paramref name="player"/>.</summary>
        public void Release(Transform player)
        {
            if (!Active) return;
            Active = false;
            if (!orbit) return;
            orbit.enabled = true;
            if (player) orbit.Set(player.position + orbit.followOffset, orbit.distance, player.eulerAngles.y + 180f, 12f);
        }
    }
}
