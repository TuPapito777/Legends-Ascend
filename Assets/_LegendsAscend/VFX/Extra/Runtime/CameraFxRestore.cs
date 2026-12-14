using UnityEngine;
namespace LegendsAscend.Vfx.Extra
{
    // Remove our previous contribution BEFORE SpeedFeedback.Update (default order 0),
    // including frames where SpeedFeedback is disabled or returns early during turns.
    [DefaultExecutionOrder(-20000), DisallowMultipleComponent]
    public sealed class CameraFxRestore : MonoBehaviour
    {
        public CameraFxController Owner;
        void Update() { if(Owner)Owner.Restore(); }
        void OnDisable() { if(Owner)Owner.Restore(); }
    }
}
