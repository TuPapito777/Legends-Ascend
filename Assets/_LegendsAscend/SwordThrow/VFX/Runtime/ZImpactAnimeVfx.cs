using UnityEngine;
using LegendsAscend.SwordThrow;

namespace LegendsAscend.SwordThrow.Vfx
{
    [DefaultExecutionOrder(12500), DisallowMultipleComponent]
    public sealed class ZImpactAnimeVfx : MonoBehaviour
    {
[UnityEngine.Tooltip("Apaga solo la luz propia de este efecto (la coordina AttackLightingPresenter). El resto del efecto no cambia.")] public bool SuppressAttackLight;
        public SwordThrowAbility Ability;
        [ColorUsage(true,true)] public Color Violet = new Color(2.1f,.08f,5.5f,1);
        [ColorUsage(true,true)] public Color Core = new Color(3.4f,.35f,7f,1);
        public float Duration=.72f;
        public float WaveRadius=1.1f;
        public int WaveCount=5;
        LineRenderer[] waves;
        ParticleSystem dust;
        public Material DustMaterial;
        Light pulseLight;
        float lightTime;
        readonly RaycastHit[] groundHits = new RaycastHit[24];
        float age=-1;
        Vector3 origin,normal,forward;
        Material waveMaterial;
        static readonly int Tint=Shader.PropertyToID("_Tint");
        void Awake()
        {
            if(!Ability){enabled=false;return;}
            waveMaterial=new Material(Shader.Find("LegendsAscend/Invocation Wave"));waveMaterial.SetColor(Tint,Violet);
            waves=new LineRenderer[WaveCount];
            for(int i=0;i<WaveCount;i++)
            {
                var go=new GameObject("Z violet impact wave "+i);go.transform.SetParent(transform,false);
                var line=go.AddComponent<LineRenderer>();line.sharedMaterial=waveMaterial;line.positionCount=32;line.useWorldSpace=true;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
                line.numCapVertices=3;line.numCornerVertices=2;line.widthCurve=new AnimationCurve(new Keyframe(0,0),new Keyframe(.18f,1),new Keyframe(.72f,.7f),new Keyframe(1,0));line.enabled=false;waves[i]=line;
            }
            var lamp = new GameObject("Violet reflected light");
            lamp.transform.SetParent(transform, false);
            pulseLight = lamp.AddComponent<Light>();
            pulseLight.color = new Color(.44f,.09f,.95f);
            pulseLight.range = 3.6f;
            pulseLight.shadows = LightShadows.None;
            dust = new GameObject("Z outward dust").AddComponent<ParticleSystem>();
            dust.transform.SetParent(transform,false);
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = false;
            var size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,.45f,1,1.4f));
            var opacity = dust.colorOverLifetime;
            opacity.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.85f,.12f),new GradientAlphaKey(0,1)});
            opacity.color = gradient;
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = DustMaterial;
            Clear();
        }
        void OnEnable()
        {
            if (!Ability) return;
            Ability.DragonDashStarted += OnDragon;
            Ability.FinalImpact += OnImpact;
            Ability.Aborted += Clear;
        }
        void OnDisable()
        {
            if (Ability) { Ability.DragonDashStarted -= OnDragon; Ability.FinalImpact -= OnImpact; Ability.Aborted -= Clear; }
            Clear();
        }
        void OnDragon(Vector3 point, Vector3 direction) { LightPulse(point + Vector3.up*.9f); }
        void LightPulse(Vector3 point)
        {
            pulseLight.transform.position = point;
            pulseLight.enabled = true;
            lightTime = .18f;
        }
        void OnImpact(Vector3 point,int hits)
        {
            LightPulse(point);
            Vector3 up = Ability.LastImpactNormal.sqrMagnitude > .5f ? Ability.LastImpactNormal.normalized : Vector3.up;   // floor or wall
            int count = Physics.RaycastNonAlloc(point + up * .15f, -up, groundHits, 2.4f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i=0; i<count; i++)
            {
                var hit = groundHits[i];
                if (Vector3.Dot(hit.normal, up) < .55f || hit.distance >= nearest || hit.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<LegendsAscend.Combat.IDamageable>() != null) continue;
                nearest = hit.distance;
                origin = hit.point + hit.normal*.025f;
                normal = hit.normal;
            }
            if (float.IsInfinity(nearest)) return;
            forward = Vector3.ProjectOnPlane(transform.forward,normal).normalized;
            Vector3 right = Vector3.Cross(normal,forward);
            age = 0;
            if (!DustMaterial) return;
            for (int i=0; i<28; i++)
            {
                float angle = (i + Random.value)*Mathf.PI*2/28;
                Vector3 radial = forward*Mathf.Cos(angle) + right*Mathf.Sin(angle);
                var mote = new ParticleSystem.EmitParams {
                    position=origin+radial*Random.Range(.15f,.65f),
                    velocity=radial*Random.Range(2.8f,5.2f)+normal*Random.Range(.28f,1.35f),
                    startSize=Random.Range(.35f,.68f), startLifetime=Random.Range(.32f,.65f),
                    startColor=new Color(.32f,.25f,.32f,.55f), rotation=Random.value*360f };
                dust.Emit(mote,1);
            }
        }
        void LateUpdate()
        {
            if (lightTime > 0f) {
                lightTime = Mathf.Max(0, lightTime-Time.deltaTime);
                pulseLight.intensity = SuppressAttackLight ? 0f : 3.2f * Mathf.Pow(lightTime/.18f, 2);
                pulseLight.enabled = lightTime > 0f;
            }
            if(age<0)return;age+=Time.deltaTime;float u=Mathf.Clamp01(age/Duration);float fade=Mathf.Pow(1-u,1.7f);float radius=Mathf.Lerp(.15f,WaveRadius,1-(1-u)*(1-u));
            for(int i=0;i<waves.Length;i++)
            {
                float phase=i*1.2566f;waves[i].enabled=fade>.01f;waves[i].widthMultiplier=.022f*fade;
                for(int j=0;j<32;j++){float t=j/31f;float a=phase+t*5.2f-age*(8+i*.7f);float r=radius*t;Vector3 tangent=Vector3.Cross(normal,forward).normalized;Vector3 side=Vector3.Cross(normal,tangent);waves[i].SetPosition(j,origin+normal*.025f+tangent*(Mathf.Cos(a)*r)+side*(Mathf.Sin(a)*r));}
                Color c=Color.Lerp(Violet,Core,Mathf.Exp(-age*15));c.a=fade;waves[i].startColor=waves[i].endColor=c;
            }
            if(age>=Duration)Clear();
        }
        void Clear(){age=-1;if(waves!=null)foreach(var w in waves)if(w)w.enabled=false;lightTime=0;if(pulseLight)pulseLight.enabled=false;if(dust)dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
        void OnDestroy(){if(waveMaterial)Destroy(waveMaterial);}
    }
}
