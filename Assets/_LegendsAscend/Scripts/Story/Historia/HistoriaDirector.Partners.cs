using System.Collections;
using LegendsAscend.Combat;
using LegendsAscend.Personajes;
using LegendsAscend.Progression;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Story
{
    public sealed partial class HistoriaDirector
    {
        RuedaPersonajes swap;
        Health rescued;
        bool together;
        public Health RescuedRen=>rescued;

        Animator woundedModel;
        CombatReactionSettings woundedClips;
        void PoseWoundedRen()
        {
            ren=Actor("Ren",WoundedRen);
            woundedModel=ren.GetComponentInChildren<Animator>();
            woundedClips=renRoot.GetComponent<CombatReaction>().Settings;
            // Esta copia usa un avatar Humanoid. Los dos clips de Ren ya están horneados para el rig Generic.
            woundedModel.enabled=false;
            woundedModel.runtimeAnimatorController=null;
            woundedModel.avatar=null;
            SetFallenPose();
        }
        void SetFallenPose()
        {
            var visual=woundedModel.transform;
            woundedClips.DeathClip.SampleAnimation(visual.gameObject,woundedClips.DeathClip.length-.01f);
            // En la caída original Ren aún se protege la cara. Relajar los brazos hacia la nieve.
            var bones=visual.GetComponentsInChildren<Transform>();
            Transform Bone(string id)=>System.Array.Find(bones,b=>b.name==id);
            void Relax(Transform parent, Transform child, Vector3 horizontal, float height)
            {
                if(!parent || !child)return;
                var axis=child.position-parent.position;
                float dy=Mathf.Clamp(ren.transform.position.y+height-parent.position.y,-axis.magnitude*.8f,axis.magnitude*.8f);
                var target=horizontal.normalized*Mathf.Sqrt(Mathf.Max(0,axis.sqrMagnitude-dy*dy))+Vector3.up*dy;
                parent.rotation=Quaternion.FromToRotation(axis,target)*parent.rotation;
            }
            // El último fotograma aún arquea la espalda. Apoyar la nuca y relajar el torso.
            var spine=Bone("Spine");
            if(spine)spine.rotation=Quaternion.AngleAxis(-10f,ren.transform.right)*spine.rotation;
            var hips=Bone("Hips");
            if(hips)hips.position-=Vector3.up*.018f;
            foreach(string side in new[]{"Left","Right"})
            {
                var shoulder=Bone(side+"_UpperArm");
                var elbow=Bone(side+"_LowerArm");
                var hand=Bone(side+"_Hand");
                if(!shoulder || !elbow || !hand)continue;
                var outward=ren.transform.right*Mathf.Sign(Vector3.Dot(shoulder.position-ren.transform.position,ren.transform.right));
                var forward=ren.transform.forward;
                Relax(shoulder,elbow,forward+outward*(side=="Left"?.65f:1.3f),.053f);
                Relax(elbow,hand,forward+outward*(side=="Left"?.12f:.52f),.04f);
                Relax(hand,Bone(side+"_MiddleProximal"),forward+outward*.32f,.035f);
                var knee=Bone(side+"_LowerLeg");
                var foot=Bone(side+"_Foot");
                Relax(Bone(side+"_UpperLeg"),knee,forward+outward*.24f,side=="Left"?.105f:.17f);
                Relax(knee,foot,forward+outward*.1f,.062f);
            }
        }
        IEnumerator RiseFromSnow()
        {
            var visual=woundedModel.transform;
            var bones=visual.GetComponentsInChildren<Transform>();
            var pose=new Pose[bones.Length];
            for(int i=0;i<bones.Length;i++)pose[i]=new Pose(bones[i].localPosition,bones[i].localRotation);
            var start=ren.transform.rotation;
            var dir=Vector3.ProjectOnPlane(Player.position-ren.transform.position,Vector3.up);
            var end=dir.sqrMagnitude>.001f?Quaternion.LookRotation(dir):start;
            const float blend=.38f;
            float duration=blend+Mathf.Max(.65f,woundedClips.RecoverDuration);
            for(float t=0;t<duration;t+=Time.deltaTime)
            {
                float rise=Mathf.Clamp01((t-blend)/(duration-blend));
                woundedClips.RecoverClip.SampleAnimation(visual.gameObject,Mathf.Lerp(woundedClips.RecoverStart,woundedClips.RecoverEnd,rise));
                if(t<blend)
                {
                    float weight=Mathf.SmoothStep(0f,1f,t/blend);
                    for(int i=0;i<bones.Length;i++)
                        bones[i].SetLocalPositionAndRotation(Vector3.Lerp(pose[i].position,bones[i].localPosition,weight),
                            Quaternion.Slerp(pose[i].rotation,bones[i].localRotation,weight));
                }
                ren.transform.rotation=Quaternion.Slerp(start,end,Mathf.SmoothStep(0f,1f,rise));
                yield return null;
            }
        }
        IEnumerator HealRen()
        {
            Phase="rescate.curar";
            Objective("Ayuda a Ren a ponerse de pie",ren.transform.position);
            var flight=Player.GetComponent<PhoenixFlight>();
            if(flight && flight.Flying)flight.Exit();
            Say("ZOE_06","REN_32","VO_ZoeEncuentro");
            var p=ren.transform.position;

            using(RefFx.Tint(new Color(.28f,1.7f,.99f),new Color(.12f,.73f,1),Color.white))
            {
                RefFx.Ring(p+Vector3.up*.18f,Vector3.up,.12f,2.4f,.95f,true,1.2f,false);
                RefFx.Converge(p+Vector3.up*.68f,2.5f,18,.72f);
            }
            yield return RiseFromSnow();
            if(!health.IsAlive)
            {
                SetFallenPose();
                busy=false;
                yield break;
            }
            JoinRen(p,false);
            using(RefFx.Tint(new Color(.35f,1.65f,.88f),new Color(.1f,.76f,1),Color.white))
            {
                RefFx.Glow(p+Vector3.up*.92f,.42f,2.4f,.68f,1.2f);
                RefFx.Sparks(p+Vector3.up*.15f,26,1.2f,3,.72f,Vector3.up,.7f,.05f);
            }
            rescued.Heal(rescued.MaximumHealth*.28f);
            Mark("rescue.ren");
            // El aviso del jefe debe corresponder con su entrada, incluso con las voces completas.
            while(speaking || voices.Count>0)yield return null;
            Say("ZOE_07");
            yield return new WaitForSeconds(.62f);
            busy=false;
        }
        void JoinRen(Vector3 p,bool loading)
        {
            if(ren)ren.gameObject.SetActive(false);
            renRoot.gameObject.SetActive(true);
            var partner=renRoot.GetComponent<PersonajeJugable>();
            if(!partner)partner=renRoot.gameObject.AddComponent<PersonajeJugable>();
            var facing=Vector3.ProjectOnPlane(Player.position-p,Vector3.up);
            PlayerRespawn.Place(renRoot,p,Mathf.Atan2(facing.x,facing.z)*Mathf.Rad2Deg);
            rescued=partner.Health;
            rescued.ReviveWounded(loading ? .40f : .12f);
            var resp=renRoot.GetComponent<PlayerRespawn>();
            if(resp)resp.enabled=false;
            health.Companion=rescued;
            rescued.Companion=health;
            PersonajeJugable.Seleccionar(Player.GetComponent<PersonajeJugable>());
            together=true;
            EnableSwap();
        }
        void EnableSwap()
        {
            if(!swap)swap=gameObject.AddComponent<RuedaPersonajes>();
            swap.enabled=true;
        }
        bool CanChoose()
        {
            if(busy || !health || !health.IsAlive || world.Viajando)return false;
            return Finished || !Player.TryGetComponent<PhoenixFlight>(out var flight) || !flight.Flying;
        }
        void SwitchPartner()
        {
            if(!together || !swap.Pulsada || !CanChoose())return;
            var partner=health.Companion;
            if(!partner)return;
            var current=Player.GetComponent<CombatReaction>();
            var other=partner.GetComponent<CombatReaction>();
            if((current && current.Locked)||(partner.IsAlive && other && other.Locked))return;
            swap.Abrir(Player,SelectPartner,renRoot,zoeRoot);
        }
        void SelectPartner(Transform destination)
        {
            if(!together || !CanChoose() || !health.Companion || !health.Companion.IsAlive)return;
            ChangeHero(destination==zoeRoot,true);
            ApplyKeys();
            if(duel)FrameBrother();
        }
        void EndPartnership()
        {
            if(!together)return;
            swap.enabled=false;
            var other=health.Companion;
            if(other)
            {
                other.Companion=null;
                other.gameObject.SetActive(false);
            }
            health.Companion=null;
            rescued=null;
            together=false;
        }
        void FinishPartnership()
        {
            // La rueda del regreso consulta la vida del héroe real, incluso estando inactivo.
            if(together && health.Companion && !health.Companion.IsAlive)
            {
                health.Companion.ReviveWounded(.35f);
                PlayerRespawn.ResetHero(health.Companion.transform);
            }
            EndPartnership();
            if(ren)Destroy(ren.gameObject);
            ren=Actor(Player==zoeRoot?"Ren":"Zoe",Ground(EscortPosition));
        }
    }
}
