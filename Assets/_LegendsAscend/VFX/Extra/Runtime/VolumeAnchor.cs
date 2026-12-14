using UnityEngine;
namespace LegendsAscend.Vfx.Extra
{
    [DefaultExecutionOrder(12300)] public sealed class VolumeAnchor : MonoBehaviour
    {
        public Transform Follow;
        void LateUpdate() { if(Follow)transform.position=Follow.position; }
    }
}
