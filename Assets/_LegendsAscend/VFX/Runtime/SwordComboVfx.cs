using UnityEngine;
using LegendsAscend.Presentation.SwordCombo;
namespace LegendsAscend.Vfx
{
    [DefaultExecutionOrder(11200),DisallowMultipleComponent]
    public sealed class SwordComboVfx : MonoBehaviour
    {
        public SwordComboAttack Combo; public VfxService Service; public ImpactFrameService ImpactFrames; public BladeRibbon Ribbon;
        public VfxEffect Slash, Wave, EnemyHit, WallHit;
        [Tooltip("Provisional seconds from attack start; tune against each clip, before RecoveryStart.")]
        public float[] ImpactTimes={.23f,.18f,.45f};
        public Vector3[] SlashEuler={new Vector3(0,0,-30),new Vector3(0,0,35),new Vector3(0,0,-80)};
        [Tooltip("Easy Impact Frames pulse at each swing cue (radial distortion + flash), per combo hit. 0 = off. Provisional.")]
        public float[] SwingFrameIntensity={0f,0f,0f};
        [Tooltip("Duration (s) of each swing impact frame.")]
        [Range(.02f,.09f)] public float SwingFrameDuration=.035f;
        [Header("Lights only (requested 22-11-2026)")]
        [Tooltip("Combo presentation = bright light flashes on the blade only: no slash meshes, waves, impact frames or distortion.")]
        public bool LightsOnly;
        [ColorUsage(false,true)] public Color LightColor=new Color(.72f,.3f,1f,1f);
        [Tooltip("Peak intensity of the flash per combo hit. Provisional.")]
        public float[] LightIntensity={5f,6f,9f};
        [Min(.1f)] public float LightRange=4f;
        [Min(.02f)] public float LightDuration=.2f;
        int seen=-1, attack; float started; bool fired;
        Light flash; float flashAge=-1f, flashPeak; Transform flashBlade;
        public int FlashCount { get; private set; }

        void Flash(Vector3 at,Transform blade,float peak)
        {
            if(!flash)
            {   // own object outside the player: a single reused point light, no shadows
                flash=new GameObject("Sword combo flash (reused)").AddComponent<Light>();
                flash.type=LightType.Point; flash.shadows=LightShadows.None; flash.intensity=0f; flash.enabled=false;
            }
            flash.color=LegendsAscend.Combat.Basics.BasicSwordPresentation.IsBasic(Combo)?LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:LightColor; flash.range=LightRange; flash.transform.position=at;
            flashBlade=blade; flashPeak=peak; flashAge=0f; flash.enabled=peak>0f; FlashCount++;
        }

        void TickFlash()
        {
            if(flashAge<0f || !flash)return;
            flashAge+=Time.deltaTime;
            float u=flashAge/LightDuration;
            if(u>=1f) { flash.enabled=false; flashAge=-1f; return; }
            if(flashBlade && Ribbon)flash.transform.position=flashBlade.TransformPoint(Vector3.Lerp(Ribbon.Hilt,Ribbon.Tip,.55f));
            flash.intensity=flashPeak*(u<.15f?u/.15f:Mathf.Pow(1f-(u-.15f)/.85f,2f));   // fast rise, soft fade
        }

        // Lights only: the blade ribbon stays as a streak of light but without the _BLADE_WIND air refraction.
        // Swapped only while the combo uses the ribbon, so other users (Z final attack) keep their material.
        Material ribbonOriginal, ribbonLight, ribbonGray; float restoreAt;
        void RibbonLights(bool on)
        {
            if(!Ribbon)return;
            if(!ribbonLight && Ribbon.Material)
            {
                ribbonOriginal=Ribbon.Material;
                ribbonLight=new Material(ribbonOriginal) { name=ribbonOriginal.name+" (combo lights)" };
                ribbonLight.DisableKeyword("_BLADE_WIND"); ribbonLight.SetFloat("_BladeWind",0f);
            }
            if(!ribbonLight)return;
            if(!ribbonGray && ribbonOriginal){ribbonGray=new Material(ribbonOriginal){name="Basic sword gray ribbon"};LegendsAscend.Combat.Basics.BasicSwordPresentation.GrayMaterial(ribbonGray);}
            var want=Combo && Combo.IsAttacking && !Combo.IsExternal?ribbonGray:on?ribbonLight:ribbonOriginal;
            if(Ribbon.Material!=want)Ribbon.SetMaterial(want);
        }

        void OnDestroy() { if(flash)Destroy(flash.gameObject); if(ribbonLight)Destroy(ribbonLight);if(ribbonGray)Destroy(ribbonGray); }
        void LateUpdate()
        {
            TickFlash();
            if(!Combo || !Combo.isActiveAndEnabled || !Combo.Invocation || !Combo.Invocation.Weapon || !Combo.IsAttacking || Combo.IsEnding)
            { if(Ribbon && seen>=0) { Ribbon.Emitting=false; restoreAt=Time.time+Ribbon.Lifetime+.02f; seen=-1; }
              if(restoreAt>0f && Time.time>=restoreAt) { restoreAt=0f; RibbonLights(false); }   // after the light tail has faded: no refraction on it
              return; }
            restoreAt=0f;
            RibbonLights(LightsOnly);
            if(seen!=Combo.AttackCount) { seen=Combo.AttackCount; attack=Mathf.Clamp(Combo.CurrentAttack-1,0,2); started=Time.time; fired=false; if(Ribbon)Ribbon.Clear(); }
            float age=Combo.AttackTime;   // clip time: cues stay in sync when the combo plays faster (ability C)
            if(Ribbon)Ribbon.QualityMultiplier=Service && Service.Quality?Service.Quality.Trails:1;
            float recovery=Combo.RecoveryStart!=null && attack<Combo.RecoveryStart.Length?Combo.RecoveryStart[attack]:.5f;
            if(Ribbon) { Ribbon.Blade=Combo.Invocation.Weapon.transform; Ribbon.Emitting=age<recovery && Combo.OutputWeight>.05f && (!Service || !Service.Quality || (Service.Quality.Combat && Service.Quality.Trails>0)); }
            float cue=ImpactTimes!=null && attack<ImpactTimes.Length?ImpactTimes[attack]:recovery*.7f;
            if(!fired && age>=Mathf.Clamp(cue,0,recovery))
            {
                fired=true; float strength=.65f+.3f*attack;
                Quaternion rot=transform.rotation*Quaternion.Euler(SlashEuler!=null && attack<SlashEuler.Length?SlashEuler[attack]:Vector3.zero);
                Transform blade = Combo.Invocation.Weapon.transform;
                Vector3 arcCenter = Ribbon ? blade.TransformPoint(Vector3.Lerp(Ribbon.Hilt,Ribbon.Tip,.55f)) : blade.position;
                if(LightsOnly) { Flash(arcCenter,blade,LightIntensity!=null && attack<LightIntensity.Length?LightIntensity[attack]:6f); return; }
                if(Service)Service.Play(Slash,arcCenter,rot,blade,.7f,strength*.7f,colorOverride:!Combo.IsExternal?(Color?)LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:null);
                // This is a swing wave, never a claimed hit. Impact frames only originate in PlayHit.
                if(attack==2 && Service)Service.Play(Wave,transform.position+transform.forward,Quaternion.LookRotation(Vector3.up),null,.65f,.4f,colorOverride:!Combo.IsExternal?(Color?)LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:null);
                // Presentation of the swing itself (requested): a light screen distortion, never a claimed hit.
                float frame=SwingFrameIntensity!=null && attack<SwingFrameIntensity.Length?SwingFrameIntensity[attack]:0f;
                if(frame>0f && ImpactFrames && (!Service || !Service.Quality || Service.Quality.ImpactFrames))ImpactFrames.Play(arcCenter,SwingFrameDuration,frame);
            }
        }
        public void PlayHit(Vector3 point,Vector3 normal,bool isEnemy,float strength)
        {
            strength=Mathf.Clamp(strength,0,2);
            if(LightsOnly) { Flash(point,null,(LightIntensity!=null && LightIntensity.Length>0?LightIntensity[LightIntensity.Length-1]:6f)*Mathf.Max(.5f,strength)); return; }
            if(!Service)return;
            Quaternion rotation=Quaternion.LookRotation(normal.sqrMagnitude>.0001f?normal:Vector3.up);
            Service.Play(isEnemy?EnemyHit:WallHit,point,rotation,null,1,strength,colorOverride:LegendsAscend.Combat.Basics.BasicSwordPresentation.IsBasic(Combo)?(Color?)LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:null);
            if(strength>=1) { Service.Play(Wave,point,rotation,null,1,strength,colorOverride:LegendsAscend.Combat.Basics.BasicSwordPresentation.IsBasic(Combo)?(Color?)LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:null); if(isEnemy && ImpactFrames)ImpactFrames.Play(point,.035f,.22f); }
        }
        void OnDisable()
        {   // never leave the combo material on the shared ribbon (Z) nor a light burning outside the player
            seen=-1; restoreAt=0f; if(Ribbon) { Ribbon.Emitting=false; Ribbon.Clear(); } RibbonLights(false);
            flashAge=-1f; if(flash)flash.enabled=false;
        }
    }
}
