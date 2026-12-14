using UnityEngine;
namespace LegendsAscend.Vfx.Extra
{
    [CreateAssetMenu(menuName="Legends Ascend/VFX/Extra")]
    public sealed class ExtraVfxProfile : ScriptableObject
    {
        public VfxEffect InvocationCircle, HandEnergy, GrabFlash, DragonPortal, FinalExplosion, DarkSmoke, EnemyStuck, Recall, Swing, Landing;
        [Min(0)] public float HardLandingSpeed=11, FastWindSpeed=9, WindMultiplier=.35f;
        public bool CameraFx=true, Wind=true;
        [Range(0,1)] public float CameraIntensity=.7f, PostIntensity=.35f;
        [Min(0)] public float FinalShake=.035f, StuckShake=.006f, LandingShake=.02f, ComboShake=.004f;
        public float DragonFov=3, ArrivalFov=-2, ReleaseFov=.65f;
        [Min(.05f)] public float PunchDuration=.32f;
        [Min(0)] public float AmbientRate=10, GustInterval=4, PlayerWindInterval=.18f;
        public Vector3 WindDirection=new Vector3(1,0,.3f);
        [Min(0)] public float WindForce=.35f, Turbulence=.2f, PulseMagnitude=.3f, PulseFrequency=.2f;
    }
}
