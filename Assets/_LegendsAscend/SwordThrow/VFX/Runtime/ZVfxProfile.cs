using UnityEngine;
namespace LegendsAscend.SwordThrow.Vfx
{
    public enum ZVfxQuality { Low, Medium, High }
    [CreateAssetMenu(menuName="Legends Ascend/Z VFX Profile")]
    public sealed class ZVfxProfile : ScriptableObject
    {
        [ColorUsage(true,true)] public Color Energy=new Color(2.3f,.12f,5,1), Core=new Color(4,2.5f,6,1), Dark=new Color(.018f,.002f,.045f,.8f), RedAccent=new Color(.4f,.005f,.035f,1);
        [Min(0)] public float Intensity=1, ParticleMultiplier=1;
        [Min(.01f)] public float TrailTime=.32f, TrailLength=4, ChargeDuration=.35f, FlashDuration=.16f, ImpactDuration=.35f, TransformationDuration=.16f, ReappearDuration=.22f, RecallDuration=.25f;
        [Min(0)] public float ImpactScale=1, ShockwaveIntensity=1, DragonIntensity=1;
        [Range(0,.08f)] public float CameraImpulse=.018f;
        [Min(.1f)] public float ProximityRadius=2;
        public LayerMask ProximityMask=~0, GroundMask=~0;
        public bool Charge=true, Release=true, FlightTrail=true, Impact=true, Transformation=true, DragonTrail=true, DragonParticles=true, Reappear=true, FinalSlash=true, FinalImpact=true, Recall=true, AutoReturn=true, CameraImpulseEnabled=false;
        public ZVfxQuality Quality=ZVfxQuality.High;
        public int TrailCount => Quality==ZVfxQuality.High ? 3 : Quality==ZVfxQuality.Medium ? 2 : 1;
    }
}
