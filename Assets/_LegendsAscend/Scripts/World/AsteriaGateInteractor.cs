using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
namespace LegendsAscend.World
{
    public sealed class AsteriaGateInteractor : MonoBehaviour
    {
        [SerializeField, Tooltip("Puerta controlada por este indicador.")] private AsteriaGate gate;
        [SerializeField, Tooltip("Centro provisional del vano.")] private Transform interactionPoint;
        [SerializeField, Tooltip("Radio horizontal provisional en metros.")] private float interactionRadius = 3.5f;
        [SerializeField, Tooltip("Diferencia vertical máxima provisional en metros.")] private float maxHeightDelta = 2.5f;
        [SerializeField, Tooltip("Texto provisional al abrir.")] private string openText = "E — Abrir puerta";
        [SerializeField, Tooltip("Texto provisional al cerrar.")] private string closeText = "E — Cerrar puerta";
        [SerializeField, Tooltip("Etiqueta opcional para identificar esta puerta.")] private string promptLabel;
        [SerializeField, Tooltip("Jugador opcional; si falta se detecta una vez en Start.")] private Transform player;
        [SerializeField, Tooltip("Fundido provisional en segundos.")] private float fadeDuration = 0.15f;
        private static readonly List<AsteriaGateInteractor> Interactors = new List<AsteriaGateInteractor>();
        private static CanvasGroup sharedCanvasGroup;
        private static TMP_Text sharedTmpLabel;
        private static Text sharedLegacyLabel;
        private static AsteriaGateInteractor activeInteractor;
        private static int selectionFrame = -1;
        private static float sharedAlpha;
        private InputAction interact;
        public bool PlayerInRange { get; private set; }
        Transform exiting;
        float exitRadius;

        // Alcance temporal desde el punto donde el personaje recupera el control.
        internal void OfferExit(Transform hero)
        {
            exiting=hero;
            exitRadius=Vector3.ProjectOnPlane(hero.position-interactionPoint.position,Vector3.up).magnitude+.8f;
        }
        private void Awake()
        {
            if (gate == null) gate = GetComponent<AsteriaGate>();
            if (interactionPoint == null) interactionPoint = transform;
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
        }
        private void Start()
        {
            if (player != null) return;
            CharacterController[] controllers = FindObjectsByType<CharacterController>();
            for (int i = 0; i < controllers.Length; i++)
                if (controllers[i].GetComponent<LegendsAscend.Testing.ProtagonistaTestLocomotion>() != null) { player = controllers[i].transform; return; }
            for (int i = 0; i < controllers.Length; i++)
                if (controllers[i].CompareTag("Player")) { player = controllers[i].transform; return; }
        }
        private void OnEnable()
        {
            if (!Interactors.Contains(this)) Interactors.Add(this);
            EnsureIndicator();
            if (interact != null) interact.Enable();
            selectionFrame = -1;
        }
        private void OnDisable()
        {
            if (interact != null) interact.Disable();
            exiting=null;
            Interactors.Remove(this);
            if (activeInteractor == this) activeInteractor = null;
            PlayerInRange = false;
            selectionFrame = -1;
            if (Interactors.Count == 0) DestroyIndicator();
        }
        private void OnDestroy() { if (interact != null) interact.Dispose(); }
        private void Update()
        {
            SelectActiveInteractor();
            PlayerInRange = IsPlayerInRange();
            if (activeInteractor != this) { if (activeInteractor == null) FadeIndicator(false); return; }
            bool show = PlayerInRange && gate != null && !gate.IsMoving && !gate.HeldOpen;
            if (show && exiting && gate.IsOpen) show=false;
            if (show) SetLabel(GetPromptText());
            FadeIndicator(show);
            if (show && interact.WasPressedThisFrame()) gate.Toggle();
        }
        public bool TryInteract()
        {
            if (!IsPlayerInRange() || gate == null || gate.IsMoving) return false;
            PlayerInRange = true;
            return gate.Toggle();
        }
        private static void SelectActiveInteractor()
        {
            if (selectionFrame == Time.frameCount) return;
            selectionFrame = Time.frameCount;
            activeInteractor = null;
            float nearestDistance = float.PositiveInfinity;
            int nearestId = int.MaxValue;
            for (int i = Interactors.Count - 1; i >= 0; i--)
            {
                AsteriaGateInteractor candidate = Interactors[i];
                if (candidate == null || !candidate.isActiveAndEnabled) { Interactors.RemoveAt(i); continue; }
                candidate.PlayerInRange = candidate.IsPlayerInRange();
                if (!candidate.PlayerInRange) continue;
                Vector3 delta = candidate.player.position - candidate.interactionPoint.position;
                delta.y = 0f;
                float distance = delta.sqrMagnitude;
                int id = i; // registration order (GetInstanceID is obsolete-as-error in Unity 6.5)
                if (distance < nearestDistance || (distance == nearestDistance && id < nearestId))
                { nearestDistance = distance; nearestId = id; activeInteractor = candidate; }
            }
        }
        private bool IsPlayerInRange()
        {
            var active=Personajes.PersonajeJugable.TransformActivo;
            if(active)player=active;
            if (player == null || interactionPoint == null) return false;
            Vector3 delta = player.position - interactionPoint.position;
            if (Mathf.Abs(delta.y) > maxHeightDelta) return false;
            delta.y = 0f;
            if (exiting)
            {
                // La mansión da a la plaza por el lado -Z. Al salir se recupera el uso normal.
                if (player!=exiting || delta.z < -.5f || delta.sqrMagnitude>exitRadius*exitRadius) exiting=null;
                else return true;
            }
            return delta.sqrMagnitude <= interactionRadius * interactionRadius;
        }
        private string GetPromptText()
        {
            bool closing = gate.IsOpen;
            if(gate.name=="Puerta_Mansion")return closing ? "E para cerrar la puerta" : "E para abrir la puerta";
            if (!string.IsNullOrEmpty(promptLabel)) return closing ? "E — Cerrar " + promptLabel : "E — Abrir " + promptLabel;
            return closing ? closeText : openText;
        }
        private static void SetLabel(string value)
        {
            if (sharedTmpLabel != null) { if (sharedTmpLabel.text != value) sharedTmpLabel.text = value; }
            else if (sharedLegacyLabel != null && sharedLegacyLabel.text != value) sharedLegacyLabel.text = value;
        }
        private void FadeIndicator(bool visible)
        {
            if (sharedCanvasGroup == null) return;
            float target = visible ? 1f : 0f;
            sharedAlpha = Mathf.MoveTowards(sharedAlpha, target, fadeDuration <= 0f ? 1f : Time.deltaTime / fadeDuration);
            sharedCanvasGroup.alpha = sharedAlpha;
        }
        private static void EnsureIndicator()
        {
            if (sharedCanvasGroup != null) return;
            GameObject root = new GameObject("AsteriaGateIndicatorCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            sharedCanvasGroup = root.AddComponent<CanvasGroup>(); sharedCanvasGroup.alpha = 0f;
            sharedCanvasGroup.interactable = false; sharedCanvasGroup.blocksRaycasts = false;
            GameObject panel = new GameObject("Prompt", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(root.transform, false);
            RectTransform rect = panel.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f); rect.anchoredPosition = new Vector2(0f, 70f); rect.sizeDelta = new Vector2(420f, 64f);
            Image background = panel.GetComponent<Image>(); background.color = new Color(0f, 0f, 0f, 0.58f); background.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null)
            {
                GameObject label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)); label.transform.SetParent(panel.transform, false);
                RectTransform lr = label.GetComponent<RectTransform>(); lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
                lr.offsetMin = new Vector2(8f, 2f); lr.offsetMax = new Vector2(-8f, -2f);
                sharedTmpLabel = label.GetComponent<TextMeshProUGUI>(); sharedTmpLabel.font = TMP_Settings.defaultFontAsset;
                sharedTmpLabel.fontSize = 28f; sharedTmpLabel.alignment = TextAlignmentOptions.Center;
                sharedTmpLabel.color = Color.white; sharedTmpLabel.raycastTarget = false;
            }
            else
            {
                GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text)); label.transform.SetParent(panel.transform, false);
                RectTransform lr = label.GetComponent<RectTransform>(); lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one;
                lr.offsetMin = new Vector2(8f, 2f); lr.offsetMax = new Vector2(-8f, -2f);
                sharedLegacyLabel = label.GetComponent<Text>(); sharedLegacyLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                sharedLegacyLabel.fontSize = 28; sharedLegacyLabel.alignment = TextAnchor.MiddleCenter;
                sharedLegacyLabel.color = Color.white; sharedLegacyLabel.raycastTarget = false;
            }
            sharedAlpha = 0f;
        }
        private static void DestroyIndicator()
        {
            if (sharedCanvasGroup != null) Destroy(sharedCanvasGroup.gameObject);
            sharedCanvasGroup = null; sharedTmpLabel = null; sharedLegacyLabel = null; activeInteractor = null; sharedAlpha = 0f;
        }
    }
}