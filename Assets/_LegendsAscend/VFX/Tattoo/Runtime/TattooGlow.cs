using UnityEngine;
namespace LegendsAscend.Vfx.Tattoo
{
    // Shares skinning data; never bakes mesh or touches the source renderer/material.
    public sealed class TattooGlow : MonoBehaviour
    {
        public SkinnedMeshRenderer shell,source;
        MaterialPropertyBlock block;
        int strengthId, progressId;
        void Awake() { block = new MaterialPropertyBlock(); strengthId=Shader.PropertyToID("_Strength"); progressId=Shader.PropertyToID("_Progress"); Set(0,0); }
        public void Set(float strength,float progress)
        {
            if (!shell || block==null) return;
            block.SetFloat(strengthId,Mathf.Clamp(strength,0,3)); block.SetFloat(progressId,Mathf.Clamp01(progress));
            shell.SetPropertyBlock(block); shell.enabled=strength>0.001f;
        }
        void OnDisable() { Set(0,0); }
        void LateUpdate()
        {
            if(!shell||!source||!shell.enabled||!source.sharedMesh)return;
            for(int i=0;i<source.sharedMesh.blendShapeCount;i++)shell.SetBlendShapeWeight(i,source.GetBlendShapeWeight(i));
        }
    }
}
