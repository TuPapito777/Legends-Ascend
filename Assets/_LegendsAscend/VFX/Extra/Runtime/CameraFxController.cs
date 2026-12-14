using UnityEngine;
using UnityEngine.Rendering;
using LegendsAscend.SwordThrow.Vfx;
using LegendsAscend.Testing;
namespace LegendsAscend.Vfx.Extra
{
    // The orbit owns the camera pose and collision clearance.
    [DefaultExecutionOrder(12100), DisallowMultipleComponent]
    public sealed class CameraFxController : MonoBehaviour
    {
        public Camera Camera; public ZCameraImpulse Impulse; public Volume LocalVolume;
        public ProtagonistaOrbitCamera Orbit;
        public ExtraVfxProfile Profile; public VfxQualityProfile Quality;
        public bool CameraFx=true;
        [Min(0f)] public float FlightCameraPullback=3.2f;
        [Min(0.1f)] public float FlightCameraBlend=0.18f;
        VolumeProfile ownedProfile,originalProfile;
        float fovApplied,lastFov,punch,start,post;
        bool flying;
        public bool Allowed => CameraFx && Profile && Profile.CameraFx && (!Quality || Quality.ImpactFrames);
        float Strength => Profile.CameraIntensity*(Quality?(Quality.Quality==VfxQuality.Low?.4f:Quality.Quality==VfxQuality.Medium?.7f:1):1);
        void Awake()
        {
            if(!Camera)Camera=GetComponent<Camera>();
            if(!Orbit)Orbit=GetComponent<ProtagonistaOrbitCamera>();
            if(LocalVolume && LocalVolume.sharedProfile) { originalProfile=LocalVolume.sharedProfile; ownedProfile=Instantiate(originalProfile); LocalVolume.sharedProfile=ownedProfile; LocalVolume.weight=0; }
        }
        public void Restore()
        {
            // An external write replaces our result; do not subtract from its new base.
            if(Camera)Camera.fieldOfView=CameraFxMath.RestoreFov(Camera.fieldOfView,lastFov,fovApplied);
            fovApplied=0;
        }
        public void Punch(float degrees) { if(!Allowed)return; punch=degrees*Strength; start=Time.unscaledTime; }
        public void Flight(bool active) { flying = active; }
        public void Impact(Vector3 dir) { if (Allowed) post = 1f; }
        void LateUpdate()
        {
            if(!Allowed) { Clear(); return; }
            float dt=Time.unscaledDeltaTime;
            float age=(Time.unscaledTime-start)/Mathf.Max(.05f,Profile.PunchDuration);
            float value=CameraFxMath.Punch(age,punch);
            if(Camera) { float baseline=Camera.fieldOfView; Camera.fieldOfView=Mathf.Clamp(baseline+value,20,110); fovApplied=Camera.fieldOfView-baseline; lastFov=Camera.fieldOfView; }
            post=Mathf.MoveTowards(post,flying?.45f:0,dt*3);
            if (Orbit)
                Orbit.FlightDistance = Mathf.MoveTowards(Orbit.FlightDistance, flying ? FlightCameraPullback : 0f,
                    FlightCameraPullback * dt / Mathf.Max(.05f, FlightCameraBlend * (flying ? 1f : 2.5f)));
            if(LocalVolume)LocalVolume.weight=post*Profile.PostIntensity*Strength;
        }
        public void Clear() { Restore(); punch=post=0; flying=false; if(Orbit)Orbit.FlightDistance=0f; if(LocalVolume)LocalVolume.weight=0; }
        void OnDisable() { Clear(); }
        void OnDestroy() { if(LocalVolume && LocalVolume.sharedProfile==ownedProfile)LocalVolume.sharedProfile=originalProfile; if(ownedProfile)Destroy(ownedProfile); }
    }
}
