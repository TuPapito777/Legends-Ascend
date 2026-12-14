using System;
using UnityEngine;

namespace LegendsAscend.World
{
    public sealed class AsteriaGate : MonoBehaviour
    {
        public enum GateState { Closed, Opening, Open, Closing }
        [SerializeField, Tooltip("Pivote de bisagra de la hoja izquierda.")] private Transform leftLeaf = null;
        [SerializeField, Tooltip("Pivote de bisagra de la hoja derecha.")] private Transform rightLeaf = null;
        [SerializeField, Tooltip("Ángulo provisional izquierdo respecto a la rotación cerrada.")] private float leftOpenYaw = -95f;
        [SerializeField, Tooltip("Ángulo provisional derecho respecto a la rotación cerrada.")] private float rightOpenYaw = 95f;
        [SerializeField, Tooltip("Duración provisional de movimiento en segundos.")] private float openDuration = 1.6f;
        [SerializeField, Tooltip("Curva de suavizado EaseInOut por defecto.")] private AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Tooltip("Inicia abierta; desactivado por defecto.")] private bool startOpen = false;
        [SerializeField, Tooltip("BoxCollider opcional que cubre el arco de barrido; dimensiones provisionales.")] private BoxCollider closingSweepZone = null;
        [SerializeField, Tooltip("Capas provisionales que bloquean el cierre; incluir Player.")] private LayerMask closingBlockerLayers = ~0;
        private readonly Collider[] overlapBuffer = new Collider[32];
        private Quaternion leftClosedRotation, rightClosedRotation;
        private float openAmount, motionStart, motionTarget, motionElapsed;
        public GateState State { get; private set; } = GateState.Closed;
        public bool HeldOpen { get; internal set; }
        public Vector3 Threshold => leftLeaf && rightLeaf ? (leftLeaf.position + rightLeaf.position)*.5f : transform.position;
        public bool IsOpen => State == GateState.Open;
        public bool IsMoving => State == GateState.Opening || State == GateState.Closing;
        public float OpenAmount => openAmount;
        public event Action<GateState> StateChanged;

        readonly System.Collections.Generic.List<Material> ownedMaterials=new System.Collections.Generic.List<Material>();
        void OnDestroy(){foreach(var mat in ownedMaterials)if(mat)Destroy(mat);}
        private void Awake()
        {
            if (leftLeaf != null) { leftClosedRotation = leftLeaf.localRotation; EnsureLeafPhysics(leftLeaf); }
            if (rightLeaf != null) { rightClosedRotation = rightLeaf.localRotation; EnsureLeafPhysics(rightLeaf); }
            if(name=="Puerta_Mansion")
            {
                // Puente de colision sobre la junta abierta del primer escalon del porche.
                var lip = new GameObject("Apoyo de la escalinata");
                lip.transform.SetPositionAndRotation(Threshold + new Vector3(0,-.59f,-2.39f),
                    Quaternion.Euler(-26.5f,0,0));
                lip.transform.SetParent(transform,true);
                lip.AddComponent<BoxCollider>().size = new Vector3(3.45f,.14f,2.57f);
                foreach(var leaf in new[]{leftLeaf,rightLeaf})
                {
                    if(!leaf)continue;
                    foreach(var renderer in leaf.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        foreach(var material in renderer.materials)
                        {
                            ownedMaterials.Add(material);
                            if(material.HasProperty("_Cull"))material.SetFloat("_Cull",0);
                        }
                    }
                }
            }
            openAmount = startOpen ? 1f : 0f;
            ApplyPose(openAmount);
            SetState(startOpen ? GateState.Open : GateState.Closed);
        }
        private void Update()
        {
            if (!IsMoving) return;
            if (State == GateState.Closing && IsSweepOccupied()) { BeginMotion(1f, GateState.Opening); return; }
            motionElapsed += Time.deltaTime;
            float t = openDuration <= 0f ? 1f : Mathf.Clamp01(motionElapsed / openDuration);
            openAmount = Mathf.Lerp(motionStart, motionTarget, easing != null ? easing.Evaluate(t) : t);
            ApplyPose(openAmount);
            if (t >= 1f) { openAmount = motionTarget; ApplyPose(openAmount); SetState(motionTarget >= 1f ? GateState.Open : GateState.Closed); }
        }
        public bool Toggle()
        {
            if (IsMoving) return false;
            if (State == GateState.Closed) { BeginMotion(1f, GateState.Opening); return true; }
            if (State == GateState.Open)
            {
                if (HeldOpen || IsSweepOccupied()) return false;
                BeginMotion(0f, GateState.Closing);
                return true;
            }
            return false;
        }
        private void BeginMotion(float target, GateState state) { motionStart = openAmount; motionTarget = target; motionElapsed = 0f; SetState(state); }
        private void SetState(GateState state) { if (State == state) return; State = state; StateChanged?.Invoke(state); }
        private void ApplyPose(float amount)
        {
            if (leftLeaf != null) leftLeaf.localRotation = leftClosedRotation * Quaternion.Euler(0f, leftOpenYaw * amount, 0f);
            if (rightLeaf != null) rightLeaf.localRotation = rightClosedRotation * Quaternion.Euler(0f, rightOpenYaw * amount, 0f);
        }
        private static void EnsureLeafPhysics(Transform leaf)
        {
            BoxCollider box = leaf.GetComponent<BoxCollider>();
            if (box == null)
            {
                Renderer[] renderers = leaf.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    Bounds localBounds = default;
                    bool hasBounds = false;
                    foreach (Renderer renderer in renderers)
                    {
                        Bounds b = renderer.bounds;
                        Vector3 center = leaf.InverseTransformPoint(b.center), e = b.extents;
                        Vector3 x = leaf.InverseTransformVector(new Vector3(e.x, 0f, 0f));
                        Vector3 y = leaf.InverseTransformVector(new Vector3(0f, e.y, 0f));
                        Vector3 z = leaf.InverseTransformVector(new Vector3(0f, 0f, e.z));
                        Vector3 ext = new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x), Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y), Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
                        Bounds converted = new Bounds(center, ext * 2f);
                        if (!hasBounds) { localBounds = converted; hasBounds = true; } else localBounds.Encapsulate(converted);
                    }
                    if (hasBounds) { box = leaf.gameObject.AddComponent<BoxCollider>(); box.center = localBounds.center; box.size = localBounds.size; }
                }
            }
            Rigidbody body = leaf.GetComponent<Rigidbody>();
            if (body == null) body = leaf.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true; body.useGravity = false; body.interpolation = RigidbodyInterpolation.Interpolate;
        }
        private bool IsSweepOccupied()
        {
            if (closingSweepZone == null || !closingSweepZone.enabled) return false;
            Transform zone = closingSweepZone.transform;
            Vector3 scale = zone.lossyScale;
            Vector3 half = Vector3.Scale(closingSweepZone.size * 0.5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int count = Physics.OverlapBoxNonAlloc(zone.TransformPoint(closingSweepZone.center), half, overlapBuffer, zone.rotation, closingBlockerLayers, QueryTriggerInteraction.Ignore);
            if (count >= overlapBuffer.Length) return true;
            for (int i = 0; i < count; i++)
            {
                Collider hit = overlapBuffer[i];
                if (hit == null || hit == closingSweepZone || IsLeafTransform(hit.transform)) continue;
                if (hit is CharacterController) return true;
            }
            return false;
        }
        private bool IsLeafTransform(Transform candidate)
        { return (leftLeaf != null && (candidate == leftLeaf || candidate.IsChildOf(leftLeaf))) || (rightLeaf != null && (candidate == rightLeaf || candidate.IsChildOf(rightLeaf))); }
        private void OnDrawGizmosSelected()
        {
            DrawArc(leftLeaf, leftOpenYaw, Color.cyan); DrawArc(rightLeaf, rightOpenYaw, Color.yellow);
            if (closingSweepZone != null)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.22f); Matrix4x4 old = Gizmos.matrix;
                Gizmos.matrix = closingSweepZone.transform.localToWorldMatrix; Gizmos.DrawCube(closingSweepZone.center, closingSweepZone.size); Gizmos.matrix = old;
            }
        }
        private static void DrawArc(Transform leaf, float yaw, Color color)
        {
            if (leaf == null) return;
            Gizmos.color = color; Vector3 origin = leaf.position;
            Gizmos.DrawLine(origin, origin + leaf.forward * 1.25f);
            Gizmos.DrawLine(origin, origin + leaf.TransformDirection(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward) * 1.25f);
            Gizmos.DrawWireSphere(origin, 0.08f);
        }
    }
}

