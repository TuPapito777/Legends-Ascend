using LegendsAscend.Vfx.Ascension;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Personajes
{
    // La magia deja una estela en el mundo. El plumaje se simula en el espacio del ave.
    internal sealed class ZoeEnergy
    {
        readonly Transform owner;
        readonly AscensionBodyAuraProfile profile;
        readonly System.Random random = new System.Random(2431);
        ParticleSystem ink, corona, feathers, edges;
        Light light;
        PhoenixWake wake;
        PhoenixTrails trails;
        float plumeBudget, windTimer;
        bool boosted;
        static readonly Color Pearl = new Color(.96f,.97f,1);

        internal ZoeEnergy(Transform owner, AscensionBodyAuraProfile profile)
        {
            this.owner = owner;
            this.profile = profile;
        }

        float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

        static void Emit(ParticleSystem ps, Vector3 position, Vector3 velocity, float size, float life, Color tint, float angle)
        {
            ps.Emit(new ParticleSystem.EmitParams {
                position=position, velocity=velocity, startLifetime=life,
                startSize=size, startColor=tint, rotation=angle
            },1);
        }

        internal static void Wind(Vector3 center, float radius, float strength)
        {
            float angle=Time.time*145;
            for (int i=0;i<3;i++)
            {
                var q=Quaternion.Euler(0,angle+i*120,0);
                RefFx.ForceWave(center,q,.25f*radius,radius,.43f,q*Vector3.forward*radius*.18f,
                    strength,false,.017f*i);
            }
        }

        internal void ChargeWind(float dt, bool nova, float power)
        {
            windTimer-=dt;
            if(windTimer>0)return;
            Wind(owner.position+Vector3.up*.18f, (nova?4.8f:2.3f)*(.45f+.55f*power), .45f+power*.6f);
            windTimer=nova?.27f:.5f;
        }

        void PrepareTrail()
        {
            if(ink)return;
            ink=AscensionBodyAura.CreatePlume(owner,null,"Magia · Tinta",profile.SmokeMaterial,88,.13f,.7f);
            corona=AscensionBodyAura.CreatePlume(owner,null,"Magia · Corona",profile.FlameMaterial,96,.16f,0);
            AscensionBodyAura.ConfigurePlumes(corona,null,ink);
        }

        internal void Trail(Vector3 from,Vector3 to,Vector3 direction, bool twin)
        {
            PrepareTrail();
            var x=Vector3.Cross(direction, Mathf.Abs(direction.y)>.95f ? Vector3.right : Vector3.up).normalized;
            var y=Vector3.Cross(direction,x);
            int count=Mathf.Min(18,Mathf.CeilToInt(Vector3.Distance(from,to)*6f));
            float radius=twin?.51f:.165f;
            for(int i=0;i<count;i++)
            {
                float angle=Range(0,Mathf.PI*2);
                var d=x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
                var p=Vector3.Lerp(from,to,(i+Range(0,1))/count)+d*radius*Range(.48f,1.15f);
                var v=d*Range(.28f,1.45f)-direction*1.2f;
                Emit(ink,p,v,radius*Range(1.2f,2.4f),Range(.14f,.29f),Color.white,angle*57);
                Emit(corona,p,v*.6f,radius*Range(.96f,2.1f),Range(.11f,.2f),Pearl,angle*57);
            }
        }

        internal void Burst(Vector3 p, bool nova, bool twin)
        {
            PrepareTrail();
            float size=nova?1.1f:twin?.63f:.26f;
            int count=nova?48:twin?32:16;
            for(int i=0;i<count;i++)
            {
                var dir=Quaternion.Euler(Range(-70, nova?0:70),i*137.5f,0)*Vector3.forward;
                var v=dir*size*Range(4,13);
                Emit(ink,p+dir*size,v,Range(1,2)*size,Range(.22f,.47f),Color.white,i*137);
                Emit(corona,p+dir*size,v*1.1f,Range(1,2.2f)*size,Range(.15f,.33f),Pearl,i*137);
            }
            RefFx.Flash(p+Vector3.up*.35f,nova?22:twin?14:6,nova?11:twin?7:3,nova?.43f:.22f,true);
            if(nova||twin)Wind(p+Vector3.up*.32f,nova?8:4,1.55f);
        }

        void PrepareFlight()
        {
            wake=new PhoenixWake();
            trails=new PhoenixTrails(owner);
            feathers=AscensionBodyAura.CreatePlume(owner,owner,"Fénix · Fuego blanco",profile.FlameMaterial,176,.12f,0);
            edges=AscensionBodyAura.CreatePlume(owner,owner,"Fénix · Bordes",profile.SmokeMaterial,142,.1f,.4f);
            AscensionBodyAura.ConfigurePlumes(feathers,null,edges);
            // Personalizar solo estos renderizadores. Los materiales compartidos de Ren conservan su paleta.
            var colors=new MaterialPropertyBlock();
            colors.SetColor("_CoreColor",new Color(1.5f,1.5f,1.5f));
            colors.SetColor("_MidColor",new Color(.82f,.82f,.82f));
            colors.SetColor("_EdgeColor",new Color(.31f,.31f,.31f));
            colors.SetFloat("_Intensity",1.45f);
            feathers.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(colors);
            colors.Clear();
            colors.SetColor("_SmokeColor",new Color(.34f,.34f,.34f));
            colors.SetColor("_RimColor",new Color(2.2f,2.2f,2.2f));
            colors.SetFloat("_Opacity",.86f);
            edges.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(colors);
            light=new GameObject("Fénix · Luz").AddComponent<Light>();
            light.transform.SetParent(owner,false);
            light.type=LightType.Point;
            light.shadows=LightShadows.None;
            light.color=Color.white;
        }

        internal void Flight(Transform bird,Transform[] bones,float dt,float surge,float speed)
        {
            if(!feathers)PrepareFlight();
            if(!boosted && surge>.05f)
                using (RefFx.Tint(Color.white,Color.gray,Color.white)) Wind(bird.position,3.6f,1.25f);
            boosted=surge>.05f;
            light.enabled=true;
            light.transform.position=bird.position+bird.up*.32f;
            light.range=3.5f+surge*2.7f;
            light.intensity=(2.7f+6.4f*surge)*(1+.09f*Mathf.Sin(Time.time*14));
            float motion=Mathf.Clamp01(speed/18);
            wake.Draw(bird,bones,surge,motion);
            trails.Tick(bird,bones,surge);
            plumeBudget+=Mathf.Min(dt,.065f)*(225+49*motion+155*surge);
            while(plumeBudget>=1)
            {
                plumeBudget--;
                int side=random.Next(2), k=1+side*3;
                float u=Range(0,1);
                Vector3 pos;
                if(u<.57f)
                {
                    int seg=random.Next(3);
                    var joint=bones[k+seg];
                    var end=seg<2?bones[k+seg+1].position:joint.TransformPoint(side==0?.085f:-.085f,0,0);
                    pos=Vector3.Lerp(joint.position,end,Range(0,1));
                }
                else if(u<.78f&&bones.Length>=16)pos=bones[7+random.Next(9)].position;
                else pos=bird.position+bird.forward*Range(-.24f,.41f)+bird.up*Range(.03f,.15f);
                pos+=bird.up*Range(-.065f,.08f)+bird.forward*Range(-.1f,.055f);
                var velocity=-bird.forward*(.4f+.81f*motion+2.6f*surge)*Range(.65f,1.25f)+bird.up*Range(.1f,.55f);
                Vector3 p=owner.InverseTransformPoint(pos), v=owner.InverseTransformVector(velocity);
                float size=Range(.18f,.36f)*(1+surge*.32f);
                Emit(feathers,p,v,size,Range(.18f,.37f),Color.white,Range(-35,35));
                if(random.Next(4)!=0)
                    Emit(edges,p,v*1.18f,size*.95f,Range(.21f,.43f),Color.white,Range(-48,48));
            }
        }

        internal void EndFlight()
        {
            trails?.Stop();
            if(light)light.enabled=false;
            if(feathers)feathers.Clear(false);
            if(edges)edges.Clear(false);
            boosted=false;
            plumeBudget=0;
        }

        internal void Dispose() { wake?.Dispose(); trails?.Dispose(); }

        internal void Clear()
        {
            EndFlight();
            if(ink)ink.Clear(false);
            if(corona)corona.Clear(false);
            windTimer=0;
        }
    }
}
