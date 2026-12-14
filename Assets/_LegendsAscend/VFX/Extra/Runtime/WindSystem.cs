using UnityEngine;
using LegendsAscend.Testing;
using LegendsAscend.SwordThrow;
using LegendsAscend.Vfx.Locomotion;
namespace LegendsAscend.Vfx.Extra
{
    [DefaultExecutionOrder(12200), DisallowMultipleComponent]
    public sealed class WindSystem : MonoBehaviour
    {
        public ExtraVfxProfile Profile; public VfxService Service; public WindZone Zone;
        public Transform CameraTransform; public ProtagonistaTestLocomotion Player; public SwordThrowAbility Ability;
        public LocomotionVfx LocomotionPresentation;
        public VfxEffect AmbientDust, AmbientGust, PlayerAir;
        VfxHandle dust,gust; readonly VfxHandle[] air=new VfxHandle[8]; int index;
        float nextDust,nextGust,nextPlayer; bool wasEnabled;
        void OnEnable() { Clear(); wasEnabled=false; }
        void LateUpdate()
        {
            bool allowed=Profile && Profile.Wind && (!Service || !Service.Quality || Service.Quality.Locomotion);
            if(!allowed) { if(wasEnabled)Clear(); wasEnabled=false; return; } wasEnabled=true;
            if(Zone) { Zone.transform.rotation=Quaternion.LookRotation(Profile.WindDirection.sqrMagnitude>.001f?Profile.WindDirection:Vector3.forward);
                Zone.windMain=Profile.WindForce; Zone.windTurbulence=Profile.Turbulence; Zone.windPulseMagnitude=Profile.PulseMagnitude; Zone.windPulseFrequency=Profile.PulseFrequency; }
            if(!Service || !CameraTransform)return;
            float q=Service.Quality?Service.Quality.Particles:1;
            // Local volume follows the camera; world simulation leaves motes in the environment.
            // Peripheral, low opacity wisps: no screen-space speed lines, no ribbon/trail systems.
            if(Profile.AmbientRate>0 && q>0 && Time.time>=nextDust) { nextDust=Time.time+Mathf.Max(.6f,20/Mathf.Max(.1f,Profile.AmbientRate)); dust=Service.Play(AmbientDust,CameraTransform.position,Quaternion.identity,CameraTransform); }
            if(Time.time>=nextGust) { nextGust=Time.time+Mathf.Max(.5f,Profile.GustInterval); gust=Service.Play(AmbientGust,CameraTransform.position,Quaternion.identity,CameraTransform); }
            if(!Player || !Player.isActiveAndEnabled || Time.time<nextPlayer || q<=0)return;
            nextPlayer=Time.time+Mathf.Max(.08f,Profile.PlayerWindInterval);
            bool dragon=Ability && Ability.isActiveAndEnabled && Ability.State==SwordThrowAbility.ZState.DragonDash;
            bool fast=Player.HorizontalVelocity.sqrMagnitude>=Profile.FastWindSpeed*Profile.FastWindSpeed;
            if(!dragon && !fast && !Player.IsWallRunning)return;
            // LocomotionVfx owns its existing wake. Extra adds only lateral air pockets,
            // at lower cadence while that presentation is active.
            if(LocomotionPresentation && LocomotionPresentation.isActiveAndEnabled)nextPlayer+=.12f;
            Transform anchor=dragon && Ability.Dragon?Ability.Dragon.transform:Player.transform;
            Vector3 p=anchor.position+Vector3.up*.8f+anchor.right*((index%2==0?1:-1)*.65f);
            if(air[index].IsAlive) { index=(index+1)%air.Length; return; }
            air[index]=Service.Play(PlayerAir,p,Quaternion.LookRotation(-anchor.forward),null,dragon?1.2f:1,.5f);
            index=(index+1)%air.Length;
        }
        void Clear()
        {
            if(Service) { Service.Release(dust); Service.Release(gust); for(int i=0;i<air.Length;i++)Service.Release(air[i]); }
            if(Zone)Zone.windMain=Zone.windTurbulence=Zone.windPulseMagnitude=0;
            nextDust=nextGust=nextPlayer=0;
        }
        void OnDisable() { Clear(); wasEnabled=false; }
    }
}
