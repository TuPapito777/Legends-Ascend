using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Vfx.Cine
{
    // Reuses the source skinning (bones/mesh), no BakeMesh CPU readback or mesh allocation per frame.
    public sealed class CinePowerVfx : MonoBehaviour
    {
        public SkinnedMeshRenderer[] Sources; public Material VeinMaterial,OrbMaterial;
        public VfxQualityProfile Quality;
        [Range(0,1)] public float AttackLevel,ChargeLevel;
        public bool DragonActive;
        public bool DarkAuraOwnsPower; // Keep charge orbs, hand power silhouette to DarkAuraVfx.
        [Tooltip("Keeps the charge aura and vein shell while suppressing the separate floating spheres.")]
        public bool UseChargeOrbs = false;
        SkinnedMeshRenderer[] shells; Transform[] orbs; Mesh orbMesh; MaterialPropertyBlock block;
        static readonly int Strength=Shader.PropertyToID("_Strength");
        // Native property blocks are not serialized by Unity's script/domain reload.
        void OnEnable() { if (block == null) block = new MaterialPropertyBlock(); }
        void Awake()
        {
            block=new MaterialPropertyBlock(); shells=new SkinnedMeshRenderer[Sources==null?0:Sources.Length];
            for(int i=0;i<shells.Length;i++) { var source=Sources[i]; if(!source || !source.sharedMesh)continue;
                var go=new GameObject("Cine vein shell",typeof(SkinnedMeshRenderer)); go.transform.SetParent(source.transform,false);
                var shell=go.GetComponent<SkinnedMeshRenderer>(); shells[i]=shell; shell.sharedMesh=source.sharedMesh; shell.bones=source.bones; shell.rootBone=source.rootBone;
                shell.localBounds=source.localBounds; var mats=new Material[source.sharedMesh.subMeshCount]; for(int j=0;j<mats.Length;j++)mats[j]=VeinMaterial;
                shell.sharedMaterials=mats; shell.shadowCastingMode=ShadowCastingMode.Off; shell.receiveShadows=false; shell.enabled=false;
            }
            if (UseChargeOrbs && OrbMaterial)
            {
                orbMesh=CineGeometry.Sphere();
                orbs=new Transform[8]; for(int i=0;i<orbs.Length;i++)orbs[i]=CineGeometry.Surface("Charge energy sphere",transform,orbMesh,OrbMaterial).transform;
            }
        }
        void LateUpdate()
        {
            if(shells==null)return;
            bool allowed=!Quality || Quality.Auras; float power=allowed&&!DarkAuraOwnsPower?Mathf.Clamp01(DragonActive?1:AttackLevel):0;
            block.Clear(); block.SetFloat(Strength,power*.65f);
            for(int i=0;i<shells.Length;i++)if(shells[i]) { var src=Sources[i]; shells[i].enabled=power>0 && src && src.enabled && src.gameObject.activeInHierarchy;
                if(shells[i].enabled) { shells[i].SetPropertyBlock(block);
                    for(int j=0;j<src.sharedMesh.blendShapeCount;j++)shells[i].SetBlendShapeWeight(j,src.GetBlendShapeWeight(j)); } }
            int count=UseChargeOrbs && allowed&&!DarkAuraOwnsPower?Mathf.RoundToInt(Mathf.Clamp01(ChargeLevel)*((Quality && Quality.Quality==VfxQuality.Low)?4:8)):0;
            if (orbs == null) return;
            for(int i=0;i<orbs.Length;i++) { bool on=i<count; if(orbs[i].gameObject.activeSelf!=on)orbs[i].gameObject.SetActive(on); if(!on)continue;
                float a=Time.time*.9f+i*Mathf.PI*.25f;
                orbs[i].position=transform.position+new Vector3(Mathf.Cos(a)*1.45f,.8f+.55f*Mathf.Sin(a*1.7f+i),Mathf.Sin(a)*1.45f);
                orbs[i].localScale=Vector3.one*(.055f+.035f*Mathf.Clamp01(ChargeLevel)); }
        }
        void OnDisable() { if(shells!=null)foreach(var s in shells)if(s)s.enabled=false; if(orbs!=null)foreach(var o in orbs)if(o)o.gameObject.SetActive(false); AttackLevel=ChargeLevel=0; DragonActive=false; }
        void OnDestroy() { if(orbMesh)Destroy(orbMesh); }
    }
}
