using UnityEngine;
namespace LegendsAscend.Vfx
{
    public enum VfxQuality { Low, Medium, High }
    [CreateAssetMenu(menuName="Legends Ascend/VFX/Quality")]
    public sealed class VfxQualityProfile : ScriptableObject
    {
        public VfxQuality Quality=VfxQuality.High;
        [Range(0,1)] public float Particles=1, Trails=1;
        public bool Locomotion=true, Combat=true, Abilities=true, Auras=true, ImpactFrames=true;
        public bool Allows(VfxCategory c) => c==VfxCategory.Locomotion?Locomotion:c==VfxCategory.Combat?Combat:c==VfxCategory.Abilities?Abilities:c==VfxCategory.Auras?Auras:ImpactFrames;
    }
}
