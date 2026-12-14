using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>Leaves footprints in the snow shader behind a walker. Only reads its transform. Presentation only.</summary>
    public sealed class HieloHuellas : MonoBehaviour
    {
        private const int Capacity = 128;
        [SerializeField] private CharacterController walker;
        [SerializeField] private float stride = 0.75f;
        [SerializeField] private float halfWidth = 0.17f;
        private static readonly int PrintsId = Shader.PropertyToID("_LA_SnowPrints");
        private static readonly int CountId = Shader.PropertyToID("_LA_SnowPrintCount");
        private readonly Vector4[] prints = new Vector4[Capacity];
        private Vector3 last;
        private int next, count;
        private bool left;

        public void Configure(CharacterController target) => walker = target;

        private void OnEnable()
        {
            next = count = 0;
            if (walker != null) last = walker.transform.position;
            Shader.SetGlobalVectorArray(PrintsId, prints);
            Shader.SetGlobalInt(CountId, 0);
        }

        private void OnDisable() => Shader.SetGlobalInt(CountId, 0);

        private void LateUpdate()
        {
            if (walker == null || !walker.isGrounded) return;
            Vector3 position = walker.transform.position;
            Vector3 step = position - last;
            step.y = 0f;
            if (step.sqrMagnitude < stride * stride) return;
            last = position;
            left = !left;
            Vector3 side = Vector3.Cross(Vector3.up, step.normalized) * (left ? -halfWidth : halfWidth);
            prints[next] = new Vector4(position.x + side.x, walker.bounds.min.y, position.z + side.z, 1f);
            next = (next + 1) % Capacity;
            count = Mathf.Min(count + 1, Capacity);
            Shader.SetGlobalVectorArray(PrintsId, prints);
            Shader.SetGlobalInt(CountId, count);
        }
    }
}
