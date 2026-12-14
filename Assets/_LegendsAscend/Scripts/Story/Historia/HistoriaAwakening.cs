using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LegendsAscend.Menu;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace LegendsAscend.Story
{
    /// <summary>Getting Up: presentación temporal. No escribe la raíz ni cambia el controller.</summary>
    [DefaultExecutionOrder(12000)]
    public sealed class HistoriaAwakening : MonoBehaviour
    {
        const string WakeVoiceId = "REN_001";
        const float WakeVoiceTime = 1.15f; // Ren levanta la cabeza tras el fundido.
        bool startedVoice;
        public float CameraBlendSeconds = 1.6f;
        public float PoseBlendSeconds = 0.65f;
        public float HudFadeSeconds = 0.65f;
        public bool Playing { get; private set; } = true;
        public float ClipTime { get; private set; }
        readonly Dictionary<CanvasGroup, float> hud = new Dictionary<CanvasGroup, float>();
        readonly List<CanvasGroup> addedGroups = new List<CanvasGroup>();
        readonly List<Behaviour> suspended = new List<Behaviour>();
        PlayableGraph graph;
        AnimationPlayableOutput output;
        Canvas overlay;
        Image black;
        Camera cameraView;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        bool ownsCamera, released;
        float hudAlpha;

        void Awake()
        {
            overlay = UiKit.Canvas("Despertar_Fundido", 32000);
            overlay.transform.SetParent(transform, false);
            black = UiKit.Image(overlay.transform, "Negro", Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            black.raycastTarget = false;
            HideHud();
        }

        void HideHud()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
            {
                if (!c || c == overlay || !c.isRootCanvas) continue;
                var group = c.GetComponent<CanvasGroup>();
                if (!group) { group = c.gameObject.AddComponent<CanvasGroup>(); addedGroups.Add(group); }
                if (!hud.ContainsKey(group)) hud[group] = group.alpha;
            }
            foreach (var pair in hud) if (pair.Key) pair.Key.alpha = pair.Value * hudAlpha;
        }

        void Suspend(Behaviour b)
        {
            if (!b || !b.enabled || suspended.Contains(b)) return;
            suspended.Add(b); b.enabled = false;
        }

        public IEnumerator Play(Transform player, StoryControls controls)
        {
            var clip = Resources.LoadAll<AnimationClip>("Story/Animations/Despertar").FirstOrDefault(c => c.name == "Despertar");
            var loco = player.GetComponent<ProtagonistaTestLocomotion>();
            var animator = loco ? loco.animator : player.GetComponentInChildren<Animator>();
            cameraView = Camera.main;
            if (!clip || !animator || !cameraView)
            {
                Debug.LogError("Despertar: faltan clip Getting Up, Animator o cámara; se devuelve el control.");
                Release(); yield break;
            }
            // El MP3 original se importa sin precarga. Prepararlo antes del primer fotograma.
            bool voiceReady = StoryVoice.TryGetId(WakeVoiceId, out var line) && line.Clip;
            if (voiceReady && line.Clip.loadState == AudioDataLoadState.Unloaded)
                line.Clip.LoadAudioData();
            controls.Apply(StoryKeys.None);
            // También se suspenden lectores directos (Q, estilos, rueda y pausa), sin modificar sus bindings.
            foreach (var b in player.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != controls && !(b is LegendsAscend.Personajes.PersonajeJugable)
                    && !(b is LegendsAscend.Combat.Health)
                    && b.GetType().Namespace != "LegendsAscend.Save"
                    && b.GetType().Namespace != "LegendsAscend.Progression") Suspend(b);
            foreach (var b in FindObjectsByType<LegendsAscend.UI.RuedaMapas>()) Suspend(b);
            foreach (var b in FindObjectsByType<LegendsAscend.Demo.DemoPauseMenu>()) Suspend(b);
            HideHud();
            var orbit = cameraView.GetComponent<ProtagonistaOrbitCamera>();
            Suspend(orbit);
            Vector3 endPosition = cameraView.transform.position;
            Quaternion endRotation = cameraView.transform.rotation;
            if (orbit)
            {
                orbit.Set(player.position + orbit.followOffset, orbit.distance, orbit.yaw, orbit.pitch);
                endPosition = cameraView.transform.position; endRotation = cameraView.transform.rotation;
            }
            animator.applyRootMotion = false;
            graph = PlayableGraph.Create("Historia_GettingUp");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var motion = AnimationClipPlayable.Create(graph, clip);
            motion.SetApplyFootIK(false);
            motion.SetSpeed(0);
            output = AnimationPlayableOutput.Create(graph, "Despertar", animator);
            output.SetSourcePlayable(motion);
            output.SetSortingOrder(100);
            output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
            output.SetWeight(1f);
            graph.Play(); graph.Evaluate(0f);

            var forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
            Vector3 target = player.position + Vector3.up * 0.85f;
            float distance = Mathf.Clamp(1.05f / Mathf.Tan(cameraView.fieldOfView * Mathf.Deg2Rad * 0.5f), 3.5f, 8f);
            Vector3 front = StoryCamera.Safe(target + forward * distance + Vector3.up * 0.55f, target);
            cameraPosition = front;
            cameraRotation = Quaternion.LookRotation(target - front);
            ownsCamera = true;
            for (float t = 0f; t < clip.length; t += Time.deltaTime)
            {
                ClipTime = Mathf.Min(t, clip.length);
                motion.SetTime(ClipTime);
                if (voiceReady && ClipTime >= WakeVoiceTime)
                {
                    voiceReady = false;
                    startedVoice = StoryVoice.PlayId(WakeVoiceId) > 0f;
                }
                float u = Mathf.SmoothStep(0f, 1f, t / clip.length);
                target = player.position + Vector3.up * Mathf.Lerp(0.46f, 0.62f, u);
                cameraPosition = Vector3.Lerp(front, front - forward * 0.35f + Vector3.up * 0.18f, u);
                cameraRotation = Quaternion.LookRotation(target - cameraPosition);
                black.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, t / 0.65f));
                yield return null;
            }
            ClipTime = clip.length; motion.SetTime(clip.length - 0.001f);
            // Órbita continua desde delante hasta el encuadre jugable; evita atravesar el cuerpo con una recta.
            var startOffset = cameraPosition - player.position;
            var endOffset = endPosition - player.position;
            float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(startOffset, Vector3.up), Vector3.ProjectOnPlane(endOffset, Vector3.up), Vector3.up);
            float duration = Mathf.Max(CameraBlendSeconds, PoseBlendSeconds, 0.1f);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / duration);
                var direction = Quaternion.AngleAxis(yaw * u, Vector3.up) * Vector3.ProjectOnPlane(startOffset, Vector3.up).normalized;
                float radius = Mathf.Lerp(Vector3.ProjectOnPlane(startOffset, Vector3.up).magnitude, Vector3.ProjectOnPlane(endOffset, Vector3.up).magnitude, u);
                cameraPosition = player.position + direction * radius + Vector3.up * Mathf.Lerp(startOffset.y, endOffset.y, u);
                var look = player.position + Vector3.up * Mathf.Lerp(0.62f, orbit ? orbit.followOffset.y : 0.8f, u);
                cameraRotation = Quaternion.LookRotation(look - cameraPosition);
                output.SetWeight(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.1f, PoseBlendSeconds))));
                yield return null;
            }
            cameraPosition = endPosition; cameraRotation = endRotation;
            cameraView.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            ownsCamera = false;
            if (graph.IsValid()) graph.Destroy();
            RestoreBehaviours();
            controls.Apply(StoryKeys.Move | StoryKeys.Sword | StoryKeys.Combo);
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            Playing = false;
            black.color = Color.clear;
            for (float t = 0f; t < HudFadeSeconds; t += Time.deltaTime)
            {
                hudAlpha = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, HudFadeSeconds));
                yield return null;
            }
            Release();
        }

        void LateUpdate()
        {
            if (released) return;
            foreach (var pair in hud) if (pair.Key) pair.Key.alpha = pair.Value * hudAlpha;
            if (ownsCamera && cameraView) cameraView.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
        }

        void RestoreBehaviours()
        {
            foreach (var b in suspended) if (b) b.enabled = true;
            suspended.Clear();
        }

        void Release()
        {
            if (released) return;
            released = true; Playing = false; ownsCamera = false;
            if (startedVoice && StoryVoice.LastId == WakeVoiceId && StoryVoice.Playing)
                StoryVoice.Stop();
            if (graph.IsValid()) graph.Destroy();
            RestoreBehaviours();
            foreach (var p in hud) if (p.Key) p.Key.alpha = p.Value;
            foreach (var g in addedGroups) if (g) Destroy(g);
            if (overlay) Destroy(overlay.gameObject);
        }
        void OnDisable() => Release();
    }
}
