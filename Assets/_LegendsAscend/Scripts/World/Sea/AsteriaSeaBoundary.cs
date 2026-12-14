using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace LegendsAscend.World.Sea
{
    [DisallowMultipleComponent]
    public sealed class AsteriaSeaBoundary : MonoBehaviour
    {
        public Vector2 center;
        [Min(1)] public float mapHalfExtent = 350f;
        // Distancia y altura provisionales del límite navegable.
        [Min(0)] public float limitDistance = 150f;
        [Min(0.1f)] public float thickness = 3f;
        public float seaLevel = -1f;
        [Min(0)] public float below = 20f;
        [Min(1)] public float above = 200f;

        static readonly string[] Names = { "Oeste", "Este", "Sur", "Norte" };
        float Extent => Mathf.Max(1, mapHalfExtent) + Mathf.Max(0, limitDistance);

        [ContextMenu("Reconstruir límite")]
        public void Rebuild()
        {
            float width = Mathf.Max(0.1f, thickness);
            float offset = Extent + width * 0.5f;
            float low = Mathf.Max(0, below);
            float height = Mathf.Max(1, above) + low;
            for (int i = 0; i < Names.Length; i++)
            {
                Transform wall = transform.Find(Names[i]);
                if (!wall)
                {
                    wall = new GameObject(Names[i]).transform;
#if UNITY_EDITOR
                    if (!Application.IsPlaying(gameObject))
                    {
                        Undo.RegisterCreatedObjectUndo(wall.gameObject, "Crear límite del mar");
                        Undo.SetTransformParent(wall, transform, "Agrupar límite");
                    }
                    else
#endif
                        wall.SetParent(transform, false);
                }
                var box = wall.GetComponent<BoxCollider>();
#if UNITY_EDITOR
                if (!Application.IsPlaying(gameObject))
                {
                    if (!box) box = Undo.AddComponent<BoxCollider>(wall.gameObject);
                    Undo.RecordObjects(new Object[] { wall, wall.gameObject, box }, "Ajustar límite del mar");
                }
#endif
                if (!box) box = wall.gameObject.AddComponent<BoxCollider>();
                if (!wall.gameObject.activeSelf) wall.gameObject.SetActive(true);
                bool alongZ = i < 2;
                float delta = i % 2 == 0 ? -offset : offset;
                wall.SetPositionAndRotation(new Vector3(center.x + (alongZ ? delta : 0),
                    seaLevel - low + height * 0.5f, center.y + (alongZ ? 0 : delta)), Quaternion.identity);
                wall.localScale = Vector3.one;
                float span = 2 * (Extent + width);
                box.center = Vector3.zero;
                Vector3 worldSize = alongZ ? new Vector3(width, height, span) : new Vector3(span, height, width);
                // El tamaño del collider va en espacio local: se compensa la escala heredada del padre.
                Vector3 ls = wall.lossyScale;
                box.size = new Vector3(worldSize.x / Mathf.Max(1e-4f, Mathf.Abs(ls.x)),
                                       worldSize.y / Mathf.Max(1e-4f, Mathf.Abs(ls.y)),
                                       worldSize.z / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
                box.isTrigger = false;
                box.enabled = true;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(new Vector3(center.x, seaLevel, center.y),
                                new Vector3(2 * Extent, 0, 2 * Extent));
        }
    }
}
