using UnityEngine;
namespace LegendsAscend.SwordThrow.Vfx
{
    [DefaultExecutionOrder(12000), DisallowMultipleComponent]
    public sealed class ZCameraImpulse : MonoBehaviour
    {
        Vector3 applied, lastWritten; float amplitude, phase;
        public void Kick(float metres) { amplitude=Mathf.Min(.08f,Mathf.Max(amplitude,metres)); }
        void Restore()
        {
            // External teleports invalidate the previous offset.
            if((transform.position-lastWritten).sqrMagnitude<1e-8f)transform.position-=applied;
            applied=Vector3.zero;
        }
        void Update() { Restore(); }
        void LateUpdate()
        {
            amplitude*=Mathf.Exp(-18*Time.deltaTime); phase+=58*Time.deltaTime;
            applied=transform.right*(Mathf.Sin(phase)*amplitude)+transform.up*(Mathf.Sin(phase*1.37f)*amplitude*.55f);
            transform.position+=applied; lastWritten=transform.position;
        }
        public void Clear() { Restore(); amplitude=0; }
        void OnDisable() { Clear(); }
    }
}
