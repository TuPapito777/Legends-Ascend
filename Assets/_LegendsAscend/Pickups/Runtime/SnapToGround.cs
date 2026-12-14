using UnityEngine;

namespace LegendsAscend.Pickups
{
    /// <summary>
    /// Coloca el objeto sobre el suelo al empezar (una sola vez, un raycast): la decoración del prefab sirve en
    /// cualquier copia de Asteria aunque el terreno cambie de altura. Ignora triggers y sus propios colliders.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SnapToGround : MonoBehaviour
    {
        [Tooltip("Altura sobre el suelo del pivote (los recogibles flotan).")]
        public float Offset = 0f;
        public float ProbeHeight = 40f;
        [Tooltip("Inclinar según la normal del suelo (rocas, cristales).")]
        public bool AlignToNormal = false;
        [Tooltip("Si debajo hay agua o nada, desactivar el objeto en vez de dejarlo flotando.")]
        public bool HideIfNoGround = true;

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        void Start()
        {
            Vector3 p = transform.position;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * ProbeHeight, Vector3.down, Hits, ProbeHeight * 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; int bi = -1;
            for (int i = 0; i < n; i++)
            {
                if (Hits[i].collider.transform.IsChildOf(transform)) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; bi = i; }
            }
            if (bi < 0) { if (HideIfNoGround) gameObject.SetActive(false); return; }
            var h = Hits[bi];
            transform.position = h.point + Vector3.up * Offset;
            if (AlignToNormal) transform.rotation = Quaternion.FromToRotation(Vector3.up, h.normal) * transform.rotation;
        }
    }
}
