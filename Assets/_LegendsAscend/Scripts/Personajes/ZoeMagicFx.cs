using UnityEngine;
using UnityEngine.Rendering;
using LegendsAscend.Testing;
using Spell = LegendsAscend.Personajes.ZoeMagic.Spell;

namespace LegendsAscend.Personajes
{
    // Un solo quad compartido. Los anillos, rayos y destellos se dibujan sin crear objetos por ataque.
    [DefaultExecutionOrder(320)]
    public sealed class ZoeMagicFx : MonoBehaviour
    {
        struct Effect { public Spell type; public Vector3 point, direction; public float radius, age; }
        readonly Effect[] shots=new Effect[6], bursts=new Effect[8];
        int next;
        Material lightMat,shade;
        Mesh quad, mantle;
        MaterialPropertyBlock props;
        Camera view;
        ProtagonistaOrbitCamera orbit;
        Spell charging;
        internal float NovaRadius { private get; set; }
        Vfx.Ascension.AscensionBodyAura bodyAura;
        ZoeEnergy energy;
        NovaStones stones;
        Vector3 left,right,forward;
        float progress, power, zoom, angle, darkness, after;
        static readonly Color Red=new Color(1,.018f,.07f), Blue=new Color(.04f,.23f,1),
            Violet=new Color(.53f,.035f,1), Pink=new Color(1,.09f,.66f), Iris=new Color(.29f,.075f,1);
        static readonly int Tint=Shader.PropertyToID("_Tint"), Kind=Shader.PropertyToID("_Kind"), Seed=Shader.PropertyToID("_Seed");

        void Awake()
        {
            var profile=Resources.Load<Vfx.Ascension.AscensionBodyAuraProfile>("ZoeMagic/AuraZoe");
            bodyAura=gameObject.AddComponent<Vfx.Ascension.AscensionBodyAura>();
            bodyAura.Profile=profile;
            energy=new ZoeEnergy(transform,profile);
            var shader=Resources.Load<Shader>("ZoeMagic/Arcana");
            lightMat=new Material(shader);
            shade=new Material(shader){renderQueue=2960};
            props=new MaterialPropertyBlock();
            quad=new Mesh{name="Zoe · magia"};
            quad.vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(1,1),new Vector3(-1,1)};
            quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            quad.triangles=new[]{0,1,2,0,2,3};
            const int segments=64;
            var points=new Vector3[2*(segments+1)];
            var uv=new Vector2[points.Length];
            var indices=new int[segments*6];
            for(int j=0;j<=segments;j++)
            {
                float u=(float)j/segments;
                Vector3 d=Quaternion.AngleAxis(360*u,Vector3.up)*Vector3.forward;
                int v=j*2, f=j*6;
                points[v]=d-Vector3.up;points[v+1]=d+Vector3.up;
                uv[v]=new Vector2(u,0);uv[v+1]=new Vector2(u,1);
                if(j==segments)break;
                indices[f]=v;indices[f+1]=v+1;indices[f+2]=v+2;
                indices[f+3]=v+2;indices[f+4]=v+1;indices[f+5]=v+3;
            }
            mantle=new Mesh{name="Zoe · corona",vertices=points,uv=uv,triangles=indices};
        }
        public void Charging(Spell spell,float u,float strength,Vector3 l,Vector3 r,Vector3 dir)
        {
            if(spell==Spell.Nova && charging!=Spell.Nova)
            {
                stones??=new NovaStones(transform);
                stones.Lift(transform.position);
            }
            charging=spell; progress=u;power=strength;left=l;right=r;forward=dir;
            float amplitude=spell==Spell.Basic?.64f:spell==Spell.Twin?.86f+.14f*strength:1;
            bodyAura.SpellStrength=amplitude*Mathf.SmoothStep(.3f,1,Mathf.Clamp01(u*1.85f));
            if(spell!=Spell.Basic)energy.ChargeWind(Time.deltaTime,spell==Spell.Nova,bodyAura.SpellStrength);
        }
        public void StopCharge()
        {
            charging=Spell.None;
            if(bodyAura)bodyAura.SpellStrength=0;
        }
        internal void FlightAura(Transform bird,Transform[] bones,float dt,float surge,float speed) =>
            energy.Flight(bird,bones,dt,surge,speed);
        internal void EndFlight() => energy?.EndFlight();
        public void Shoot(int i,Spell spell,Vector3 pos,Vector3 dir)
        {
            shots[i]=new Effect{type=spell,point=pos,direction=dir};
            Vfx.ReferenceEfectos.RefFx.Flash(pos,spell==Spell.Twin?9:4,spell==Spell.Twin?4:2.5f,.18f,true);
            ZoeEnergy.Wind(transform.position+Vector3.up*.2f,spell==Spell.Twin?3.8f:1.45f,spell==Spell.Twin?1.2f:.48f);
        }
        public void Move(int i,Vector3 pos)
        {
            ref var shot=ref shots[i];
            energy.Trail(shot.point,pos,shot.direction,shot.type==Spell.Twin);
            shot.point=pos;
        }
        public void EndShot(int i) {shots[i]=default;}
        public void Burst(Spell spell,Vector3 point,float radius)
        {
            bursts[next++%bursts.Length]=new Effect{type=spell,point=point,radius=radius};
            energy.Burst(point,spell==Spell.Nova,spell==Spell.Twin);
            if(spell==Spell.Nova){after=1.3f;stones?.Release();}
        }

        void Draw(int kind,Vector3 pos,Quaternion rot,float x,float y,Color color,float opacity=1,float seed=0)
        {
            if(opacity<.002f || x<.0001f || y<.0001f)return;
            color.a=Mathf.Clamp01(opacity);
            props.SetColor(Tint,color);props.SetFloat(Kind,kind);props.SetFloat(Seed,seed);
            var rp=new RenderParams(kind==6?shade:lightMat){camera=view,matProps=props,
                shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
            Graphics.RenderMesh(rp,kind==11?mantle:quad,0,Matrix4x4.TRS(pos,rot,new Vector3(x,y,kind==11?x:1)));
        }
        void Ray(Vector3 a,Vector3 b,float width,Color color,float opacity,int kind=5,float seed=0)
        {
            Vector3 v=b-a;
            if(v.sqrMagnitude<.00001f)return;
            Vector3 normal=Vector3.Cross(v,view.transform.forward);
            if(normal.sqrMagnitude<.000001f)return;
            Draw(kind,(a+b)*.5f,Quaternion.LookRotation(Vector3.Cross(v,normal),normal),v.magnitude*.5f,width,color,opacity,seed);
        }
        void Ring(Vector3 p,float r,Color color,float opacity,float spin,int kind=1)
        {
            Draw(kind,p,Quaternion.Euler(90,spin,0),r,r,color,opacity);
        }
        void Orb(Vector3 p,float size,Color color,float opacity,float seed)
        {
            var q=view.transform.rotation;
            Draw(0,p,q,size,size,color,opacity,seed);
            Draw(4,p,q,size*2.2f,size*.12f,color,opacity*.75f);
            for(int i=0;i<3;i++)
            {
                var rot=q*Quaternion.Euler(0,0,Time.time*(60+i*35)+seed*110+i*60);
                Draw(2,p,rot,size*1.18f,size*(.32f+.1f*i),color,opacity*.68f,seed+i);
            }
        }
        void Beams(Vector3 origin,float length,float intensity,bool nova,float phase)
        {
            int count=nova?14:10;
            for(int k=0;k<count;k++)
            {
                float wave=.5f+.5f*Mathf.Sin(phase*13+k*4.73f);
                float yaw=360f*k/count+phase*38;
                Vector3 direction=nova
                    ? (Quaternion.AngleAxis(yaw,Vector3.up)*Vector3.forward+Vector3.up*(.09f+.31f*(k%4))).normalized
                    : view.transform.rotation*Quaternion.AngleAxis(yaw,Vector3.forward)*Vector3.right;
                float extent=length*(.71f+wave*.45f);
                Color ink=k%3==0?Red:k%3==1?Blue:Violet;
                Ray(origin+direction*length*.08f,origin+direction*extent,length*(k%3==0?.067f:.135f),ink,
                    intensity*(.36f+.64f*wave),9,k);
            }
        }

        void ChargedOrb(Vector3 center,float size,Color color,float opacity,float seed)
        {
            Draw(10,center,view.transform.rotation,size,size,color,opacity,seed);
            for(int i=0;i<3;i++)
            {
                float spin=Time.time*90+i*60+seed*35;
                var q=view.transform.rotation*Quaternion.AngleAxis(spin,Vector3.forward);
                Draw(2,center,q,size*1.06f,size*(.27f+.1f*i),color,opacity*.45f,i);
                Vector3 d=q*Vector3.right;
                Ray(center+d*size*.36f,center+d*size*1.95f,size*.13f,color,opacity*.69f,9);
            }
        }

        void CameraBlend(float dt)
        {
            bool nova=charging==Spell.Nova;
            float u=nova?Mathf.SmoothStep(0,1,progress*1.45f):Mathf.SmoothStep(0,1,after/1.05f);
            float strength=nova?u:after>0?u:0;
            float distance=Mathf.Max(0, 18.5f-(orbit?orbit.distance:0))*strength;
            float tilt=(orbit?Mathf.Clamp(31-orbit.pitch,-30,47):0)*strength;
            if(orbit)
            {
                orbit.MagicDistance+=distance-zoom;
                orbit.PitchOffset+=tilt-angle;
                zoom=distance;angle=tilt;
            }
            float target=nova?.986f*u:.91f*u;
            if(charging==Spell.Twin)
                target=Mathf.Max(target,(.87f+.09f*power)*Mathf.SmoothStep(0,1,progress*1.9f));
            for(int i=0;i<shots.Length;i++)
                if(shots[i].type==Spell.Twin)target=Mathf.Max(target,.79f);
            for(int i=0;i<bursts.Length;i++)
                if(bursts[i].type==Spell.Twin)target=Mathf.Max(target,.91f*(1-Mathf.SmoothStep(0,1,bursts[i].age)));
            darkness=Mathf.MoveTowards(darkness,target,dt*(target>darkness?2.2f:1.6f));
            after=Mathf.Max(0,after-dt);
            if(darkness>.001f)
            {
                float z=view.nearClipPlane+.03f;
                float h=z*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)*1.05f;
                Draw(6,view.transform.position+view.transform.forward*z,view.transform.rotation,h*view.aspect,h,Color.black,darkness);
            }
        }
        void OnGUI()
        {
            if(!view || charging!=Spell.Twin || after>0 || Time.timeScale<=0 || Event.current.type!=EventType.Repaint || CambioPersonaje.Volando || CambioPersonaje.RuedaAbierta || UI.RuedaMapas.Abierta || Demo.DemoPauseMenu.IsPaused)return;
            var old=GUI.color;
            float x=Screen.width*.5f,y=Screen.height*(1-ProtagonistaOrbitCamera.AimViewport(view).y);
            GUI.color=new Color(.05f,.01f,.09f,.8f);
            GUI.DrawTexture(new Rect(x-24,y+19,48,4),Texture2D.whiteTexture);
            GUI.color=Color.Lerp(Pink,Color.white,power);
            GUI.DrawTexture(new Rect(x-23,y+20,46*power,2),Texture2D.whiteTexture);
            GUI.color=old;
        }

        void LateUpdate()
        {
            if(!view){view=Camera.main;if(!view)return;orbit=view.GetComponent<ProtagonistaOrbitCamera>();}
            float dt=Time.deltaTime, t=Time.time;
            stones?.Tick(dt,progress,charging==Spell.Nova);
            CameraBlend(dt);
            if(charging==Spell.Basic)
            {
                var palm=right+forward*.08f;
                ChargedOrb(palm,.192f*progress,Violet,progress,1);
                Draw(7,palm,view.transform.rotation,.23f*progress,.23f*progress,Blue,.8f*progress);
            }
            if(charging==Spell.Twin)
            {
                float u=Mathf.Clamp01(progress*2.2f);
                float merge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,1,progress));
                Vector3 center=(left+right)*.5f+forward*.37f;
                var a=Vector3.Lerp(left+forward*.14f-view.transform.right*.095f+view.transform.up*(.2f*u),center,merge);
                var b=Vector3.Lerp(right+forward*.14f+view.transform.right*.095f+view.transform.up*(.2f*u),center,merge);
                float size=(.175f+.064f*power)*u*(1+.045f*Mathf.Sin(t*12));
                ChargedOrb(a,size,Red,u*(1-merge),0);ChargedOrb(b,size,Blue,u*(1-merge),2);
                Ray(a,b,.12f,Violet,u);
                ChargedOrb(center,size*1.9f,Violet,merge,4);
                if(merge>.02f)Beams(center,size*4,merge*.8f,false,t);
                for(int i=0;i<10;i++)
                {
                    float phase=Mathf.Repeat(t*1.5f+i*.37f,1);
                    var goal=(i%2==0?a:b);
                    var dir=view.transform.rotation*Quaternion.Euler(0,0,i*137+t*80)*Vector3.right;
                    Ray(goal+dir*(1-phase)*.64f,goal+dir*(1-phase)*.46f,.019f,i%2==0?Red:Blue,u*(1-merge),4);
                }
            }
            if(charging==Spell.Nova)
            {
                var ground=transform.position+Vector3.up*.045f;
                float u=progress;
                Ring(ground,.3f+u*2.4f,Violet,u,t*80);
                Ring(ground,NovaRadius,Red,.28f+u*.38f,t*12,12);
                Draw(11,ground+Vector3.up*.35f,Quaternion.Euler(0,t*90,0),u*1.68f,u*.55f,Violet,u*.92f);
                Beams(ground+Vector3.up*.39f,4.9f*u,u*u*.68f,true,t);
                for(int j=0;j<3;j++)
                    Ring(ground+Vector3.up*(1.35f+j*1.1f),u*(1.2f+j*.36f),Iris,u*.63f,t*65,7);
                Ring(ground,.3f+u*3f,Red,u,-t*56,2);
                ChargedOrb(left,.18f,Red,u,0);ChargedOrb(right,.18f,Blue,u,3);
                for(int i=0;i<5;i++)
                {
                    var p=ground+Quaternion.AngleAxis(i*72+t*70,Vector3.up)*Vector3.forward*(.4f+u*1.6f);
                    Ray(p,p+Vector3.up*(.7f+u),.06f,Iris,u*.8f,4);
                }
            }
            for(int i=0;i<shots.Length;i++)
            {
                var b=shots[i];if(b.type==Spell.None)continue;
                bool twin=b.type==Spell.Twin;float s=twin?.64f:.196f;
                Color col=Violet;Vector3 p=b.point;
                if(!twin)
                {
                    ChargedOrb(p,s,col,1,i);
                    Draw(7,p,view.transform.rotation,s*1.29f,s*1.29f,Blue,.76f);
                }
                if(twin)
                {
                    ChargedOrb(p,s*1.14f,Violet,1,i);
                    Draw(7,p,view.transform.rotation,s*1.42f,s*1.42f,Violet,.85f);
                }
                Ray(p,p-b.direction*Mathf.Min(3,b.age*27),s*.65f,col,1,4);
                for(int k=0;k<(twin?7:3);k++)
                {
                    Vector3 d=Quaternion.AngleAxis(t*460+k*137,b.direction)*view.transform.up;
                    Ray(p+d*s*.45f,p-b.direction*Mathf.Min(b.age*21,1.2f+k*.24f)+d*s*.92f,s*.25f,k%2==0?Red:Blue,.9f,5,k);
                }
                shots[i].age+=dt;
            }
            for(int i=0;i<bursts.Length;i++)
            {
                var b=bursts[i];if(b.type==Spell.None)continue;
                float u=b.age/(b.type==Spell.Nova?1.65f:b.type==Spell.Twin?1.25f:.68f);
                if(u>=1){bursts[i]=default;continue;}
                Explosion(b,u);
                bursts[i].age+=dt;
            }
        }
        void Explosion(Effect b,float u)
        {
            bool nova=b.type==Spell.Nova, small=b.type==Spell.Basic;
            Vector3 p=b.point;
            float grow=1-Mathf.Pow(1-Mathf.Clamp01(u*3.6f),3);
            float r=b.radius*(nova?1:small?1.26f:.72f)*(.12f+.88f*grow),fade=1-Mathf.SmoothStep(0,1,u);
            Color col=nova?Iris:Violet;
            float flash=Mathf.Max(0,1-u*3);
            Draw(4,p,view.transform.rotation,r*1.8f,r*1.8f,col,flash);
            if(nova)
            {
                float sustain=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.41f,.93f,u));
                Vector3 center=p+Vector3.up*.84f;
                Ring(p,r*1.18f,Red,sustain,u*115);
                Ring(p,r*1.15f,Red,sustain,u*19,12);
                Draw(11,center,Quaternion.Euler(0,u*210,0),r*.45f,r*.20f,new Color(.28f,.008f,1),sustain);
                for(int j=0;j<12;j++)
                {
                    var d=Quaternion.AngleAxis(j*30+u*170,Vector3.up)*Vector3.forward;
                    var e=Quaternion.AngleAxis(33,Vector3.up)*d;
                    Ray(center+d*r*.46f,center+e*r*.46f+Vector3.up*.16f,r*.081f,j%2==0?Blue:Pink,sustain*.9f,5,j);
                }
                Beams(center,r*1.75f,sustain,true,u*1.65f);
                Draw(4,center,view.transform.rotation,r*.85f,r*.43f,Iris,sustain);
                Ray(center,center+Vector3.up*9,r*.58f,Iris,sustain*.77f,9);
                Ring(p,r*1.16f,Red,fade,-u*48,7);
                Ring(p+Vector3.up*.15f,r*.75f,Violet,fade,u*60,7);
                for(int k=0;k<9;k++)
                {
                    var dir=Quaternion.AngleAxis(40*k+u*35,Vector3.up)*Vector3.forward;
                    Ray(p+dir*r*.28f,p+dir*r*1.33f+Vector3.up*(1.3f+k%3),r*.022f,Color.white,fade,4);
                }
                Ring(p,r*.94f,Violet,fade,-u*180,2);
                Ring(p,r*.77f,Iris,fade,u*120);
                for(int i=0;i<4;i++)
                {
                    float h=(i+1)*1.5f*grow;
                    Ring(p+Vector3.up*h,r*(.59f-i*.09f),i==0?Violet:i%2==0?Red:Blue,fade,120*u+i*40,7);
                }
                for(int i=0;i<3;i++)
                    Draw(3,p+Vector3.up*4.7f,Quaternion.Euler(0,60*i,0),r*(.3f+i*.08f),4.8f,i==1?Red:Iris,fade*.69f);
            }
            else
            {
                Orb(p,r*(1-.68f*u),Violet,fade,3);
                Draw(2,p,view.transform.rotation,r*(.8f+u),r*(.8f+u),u<.2f?Violet:Pink,fade);
                Draw(7,p,view.transform.rotation,r*(1+u),r*(1+u),Red,fade*.72f);
                Draw(8,p-view.transform.forward*.04f,view.transform.rotation,r*.93f,r*.93f,Violet,fade);
                if(small)
                {
                    Draw(10,p-view.transform.forward*.06f,view.transform.rotation,r,r,Violet,fade);
                    Draw(7,p,view.transform.rotation,r*1.27f,r*1.27f,Blue,fade);
                    for(int j=0;j<6;j++)
                    {
                        Vector3 d=view.transform.rotation*Quaternion.AngleAxis(60*j+u*95,Vector3.forward)*Vector3.right;
                        Ray(p+d*r*.21f,p+d*r*1.66f,r*.12f,j%2==0?Blue:Red,fade,9);
                    }
                }
                else
                {
                    Ring(p,r*1.3f,Violet,fade,200*u);
                    Draw(10,p-view.transform.forward*.08f,view.transform.rotation,r,r,Violet,fade);
                    Beams(p,r*1.93f,fade,false,u*1.25f);
                    float flare=Mathf.Clamp01(1-Mathf.Abs(u-.31f)*6);
                    Draw(4,p-view.transform.forward*.13f,view.transform.rotation,r*1.23f,r*1.23f,Pink,flare);
                    for(int j=0;j<14;j++)
                    {
                        Vector3 dir=view.transform.rotation*Quaternion.AngleAxis(137.5f*j,Vector3.forward)*Vector3.right;
                        Vector3 end=p+dir*r*(.6f+u*(1+j%3*.5f))+Vector3.up*r*(u-u*u);
                        Ray(end-dir*r*.33f,end,r*.044f,j%2==0?Pink:Violet,fade,9);
                    }
                }
            }
            for(int i=0;i<(small?12:38);i++)
            {
                float angle=i*2.39996f;
                var d=new Vector3(Mathf.Cos(angle),nova?.06f+(i%7)*.07f:Mathf.Sin(i*13.7f),Mathf.Sin(angle)).normalized;
                float s=r*(.63f+.47f*(i%5)/4f)*(1+u*.6f);
                Vector3 end=p+d*s;
                Color ink=i%3==0?Red:i%3==1?Blue:col;
                if(i%4==0) Ray(p,end,r*.045f,ink,flash,5,i);
                Ray(end-d*r*.2f,end+d*r*.2f,r*.019f,ink,fade,4);
                if(nova && i%3==1)
                    Ray(p+d*r*.45f,end*1.5f-p*.5f,r*.04f,Iris,flash,4);
            }
        }
        public void TransformPulse(Vector3 p,float life)
        {
            if(!view)return;
            float r=1-life;
            Draw(4,p,view.transform.rotation,1.3f,1.3f,Color.white,life);
            Draw(2,p,view.transform.rotation,.2f+r,.2f+r,Color.white,life);
            Ring(p,.3f+r*1.6f,Color.white,life,360*r,7);
            for(int k=0;k<24;k++){
                var d=Quaternion.Euler(k*97,k*137,0)*Vector3.forward;
                var pos=p+d*(.27f+r*(k%4+1)*.39f);
                Draw(4,pos,view.transform.rotation,.085f,.085f,Color.white,life);
            }
        }
        public void WingStream(Vector3 p,Vector3 velocity,float boost,int side)
        {
            if(!view)return;
            Draw(4,p,view.transform.rotation,.36f+.21f*boost,.36f+.21f*boost,Color.white,.1f+.09f*boost);
            if(velocity.sqrMagnitude<6)return;
            var dir=velocity.normalized;
            var end=p-velocity*(.18f+.05f*boost);
            Draw(4,p,view.transform.rotation,.13f,.13f,Color.white,.42f+boost*.5f);
            Ray(p,end,.048f+.05f*boost,Color.white,.83f*(1-boost),9);
            Ray(p,end,.025f+.044f*boost,Color.white,.65f*(1-boost),4);
            if(boost>.05f)
            {
                for(int j=0;j<12;j++){
                    float u=Mathf.Repeat(Time.time*1.7f+j*.618f,1);
                    var v=view.ViewportToWorldPoint(new Vector3(side==0?.83f+.15f*u:.17f-.15f*u,Mathf.Repeat(j*.381f,.96f)+.02f,3.5f));
                    Ray(v,v-dir*.77f,.008f,Color.white,boost*(1-u)*.6f,4);
                }
            }
            for(int k=0;k<7;k++){
                float t=Mathf.Repeat(Time.time*(1.9f+boost)+k*.382f+side*.1f,1);
                var off=view.transform.up*Mathf.Sin(k*18+side)*(.04f+.3f*t)+view.transform.right*(side==0?1:-1)*t*k*.086f;
                var a=Vector3.Lerp(p,end,t)+off;
                Ray(a,a-dir*(.095f+boost*.74f),.018f,Color.white,1-t,4);
            }
        }
        public void Clear()
        {
            if(orbit){orbit.MagicDistance-=zoom;orbit.PitchOffset-=angle;}
            zoom=angle=darkness=after=0;
            StopCharge();
            energy?.Clear();
            stones?.Clear();
            System.Array.Clear(shots,0,shots.Length);System.Array.Clear(bursts,0,bursts.Length);
        }
        void OnDisable()=>Clear();
        void OnDestroy(){energy?.Dispose();stones?.Dispose();Destroy(lightMat);Destroy(shade);Destroy(quad);Destroy(mantle);}
    }
}
