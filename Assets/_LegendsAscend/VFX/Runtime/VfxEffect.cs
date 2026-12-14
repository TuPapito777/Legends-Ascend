using UnityEngine;
namespace LegendsAscend.Vfx
{
    public enum VfxIntensity { Low, Medium, High, Max }
    public enum VfxCategory { Locomotion, Combat, Abilities, Auras, ImpactFrames }
    [CreateAssetMenu(menuName="Legends Ascend/VFX/Effect")]
    public sealed class VfxEffect : ScriptableObject
    {
        public GameObject Prefab;
        public bool Enabled=true, OverrideColor=true;
        [ColorUsage(true,true)] public Color Color=new Color(.7f,.12f,2.4f,1);
        [Min(0)] public float Emission=1, Quantity=1;
        [Min(.01f)] public float Duration=.5f, Size=1, Speed=1, TrailLength=.18f;
        public VfxIntensity Intensity=VfxIntensity.Medium;
        public VfxCategory Category=VfxCategory.Combat;
    }
}
