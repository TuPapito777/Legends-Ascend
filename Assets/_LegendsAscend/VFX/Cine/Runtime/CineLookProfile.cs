using UnityEngine;
namespace LegendsAscend.Vfx.Cine
{
    [CreateAssetMenu(menuName="Legends Ascend/VFX/Cinematic Look")]
    public sealed class CineLookProfile : ScriptableObject
    {
        [Range(0,1)] public float Intensity=.7f;
        public float Exposure=-.25f, Contrast=24, Saturation=-22;
        public float BloomIntensity=1.25f, BloomThreshold=.9f, BloomScatter=.72f;
        [Range(0,1)] public float Vignette=.34f, Grain=.08f, Aberration=.015f;
        public Color FogColor=new Color(.025f,.065f,.08f,1);
        public float FogDensity=.012f;
        [ColorUsage(false,true)] public Color Energy=new Color(2.2f,.045f,1.7f,1);
        public float HardLandingSpeed=11, SlashLength=24;
        [Range(2,16)] public int HitSlots=6;
        [Range(0,1)] public float Atmosphere=.65f;
    }
}
