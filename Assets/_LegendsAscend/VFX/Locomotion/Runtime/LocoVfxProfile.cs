using UnityEngine;
namespace LegendsAscend.Vfx.Locomotion {
public enum LocoEffect { Dust, Rock, Air, Trail, Energy, Damage, Count }
[CreateAssetMenu(menuName="Legends Ascend/VFX/Locomotion profile")]
public sealed class LocoVfxProfile : ScriptableObject {
 [HideInInspector] public int generationVersion;
 public Material swordGlow;
 public Material dust,rock,air,trail,energy,damage,afterimage;
 [Range(16,512)] public int particlesPerChannel=160;
 [Range(.25f,2)] public float quality=1;
 public bool dustEnabled=true,fragmentsEnabled=true,trailsEnabled=true;
 public LayerMask surfaceMask=~0;
 [Min(0)] public float footContactHeight=.09f,footReleaseHeight=.17f,footMaxRiseSpeed=.15f,footCooldown=.16f;
 [Min(0)] public float minimumStepSpeed=1.5f,trailSpeed=7,fallSpeed=10;
 [Min(.02f)] public float continuousInterval=.075f,burstCooldown=.25f;
 [Min(.1f)] public float accelerationThreshold=16,velocityChangeThreshold=24,referenceSpeed=8,referenceImpact=14,rayDistance=1.1f;
 // Phase 5 provisional presentation intensities, independent of SpeedBuffActive.
 [Min(0)] public float runStartSpeed=4.5f,runFullSpeed=8,runDustIntensity=1.7f,runAirIntensity=1.1f,runGlowIntensity=.45f;
 [Range(1,16)] public int runAirCount=5;
 public Color neutralDust=new Color(.53f,.46f,.37f,.72f),volcanicDust=new Color(.22f,.18f,.19f,.8f),stoneDust=new Color(.65f,.59f,.51f,.72f),energyColor=new Color(.7f,.18f,1,.95f);
}}


