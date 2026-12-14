using UnityEngine;
using LegendsAscend.Vfx.Extra;
namespace LegendsAscend.Vfx.Cine
{
    public sealed class AtmosphereVfx : MonoBehaviour
    {
        public Transform Player; public WindSystem Wind; public CineLookProfile Profile; public VfxQualityProfile Quality;
        public Material SmokeMaterial,EnergyMaterial;
        ParticleSystem smoke,embers; float next;
        void Awake() { smoke=CineGeometry.Emitter("Low peripheral smoke",transform,SmokeMaterial,null,24);
            embers=CineGeometry.Emitter("Carmine embers",transform,EnergyMaterial,null,20); }
        void Update()
        {
            if(!Player || !Profile || Time.time<next)return; next=Time.time+.3f;
            float q=(Quality?Quality.Particles:1)*Profile.Atmosphere;
            if(q<=0 || (Quality && !Quality.Locomotion))return;
            Vector3 wind=Wind && Wind.isActiveAndEnabled && Wind.Profile && Wind.Profile.Wind?Wind.Profile.WindDirection.normalized*Wind.Profile.WindForce:Vector3.zero;
            // Outside the silhouette. No duplication of WindSystem dust/gust emitters.
            for(int i=0;i<Mathf.CeilToInt(q*2);i++) {
                float a=Random.value*Mathf.PI*2; Vector3 r=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var e=new ParticleSystem.EmitParams { position=Player.position+r*Random.Range(2.5f,5)+Vector3.up*.15f,
                    velocity=wind*.5f,startLifetime=3,startSize=Random.Range(1.4f,2.5f),startColor=new Color(.035f,.05f,.065f,.09f*q) }; smoke.Emit(e,1);
                e.position+=Vector3.up*Random.Range(.2f,1.6f); e.velocity=wind+Vector3.up*.3f; e.startSize=.025f; e.startLifetime=2;
                e.startColor=Color.Lerp(new Color(1.8f,.01f,.06f,.5f),new Color(.7f,.015f,1.8f,.5f),Random.value); embers.Emit(e,1);
            }
        }
        void OnDisable() { if(smoke)smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); if(embers)embers.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); }
    }
}
