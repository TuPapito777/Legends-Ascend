using UnityEngine;
namespace LegendsAscend.Combat
{
    // Per-caster storage. Same nearest twelve unique living receivers as SkillTargets.
    public sealed class SkillTargetQuery
    {
        readonly Collider[] colliders=new Collider[256];
        readonly RaycastHit[] rays=new RaycastHit[128];
        readonly Health[] targets=new Health[12];
        readonly float[] distances=new float[12];
        public int Count{get;private set;}
        public Health this[int index]=>targets[index];
        public int SaturationFallbacks{get;private set;}
        public void Around(Vector3 center,float radius,GameObject owner)
        {
            int count=Physics.OverlapSphereNonAlloc(center,radius,colliders,~0,QueryTriggerInteraction.Collide);var hits=colliders;
            if(count==colliders.Length){SaturationFallbacks++;hits=Physics.OverlapSphere(center,radius,~0,QueryTriggerInteraction.Collide);count=hits.Length;}Collect(hits,count,center,owner);
        }
        public void Along(Vector3 from,Vector3 to,float radius,GameObject owner)
        {
            int count=Physics.OverlapCapsuleNonAlloc(from+Vector3.up,to+Vector3.up,radius,colliders,~0,QueryTriggerInteraction.Collide);var hits=colliders;
            if(count==colliders.Length){SaturationFallbacks++;hits=Physics.OverlapCapsule(from+Vector3.up,to+Vector3.up,radius,~0,QueryTriggerInteraction.Collide);count=hits.Length;}Collect(hits,count,from,owner);
        }
        void Collect(Collider[] hits,int count,Vector3 origin,GameObject owner)
        {
            for(int i=0;i<Count;i++)targets[i]=null;Count=0;
            for(int i=0;i<count;i++){
                var health=hits[i].GetComponentInParent<Health>();if(health==null||!health.IsAlive||health.transform.IsChildOf(owner.transform)||health.gameObject.scene!=owner.scene)continue;
                bool duplicate=false;for(int j=0;j<Count;j++)if(targets[j]==health){duplicate=true;break;}if(duplicate)continue;
                float distance=(health.transform.position-origin).sqrMagnitude;int insertion=Count;
                while(insertion>0&&distances[insertion-1]>distance)insertion--;
                if(insertion>=targets.Length)continue;
                for(int j=Mathf.Min(Count,targets.Length-1);j>insertion;j--){targets[j]=targets[j-1];distances[j]=distances[j-1];}
                targets[insertion]=health;distances[insertion]=distance;Count=Mathf.Min(Count+1,targets.Length);
            }
        }
        public bool Visible(Vector3 origin,Health target,GameObject owner)
        {
            var delta=target.transform.position+Vector3.up-origin;int count=Physics.RaycastNonAlloc(origin,delta.normalized,rays,delta.magnitude,~0,QueryTriggerInteraction.Ignore);var hits=rays;
            if(count==rays.Length){SaturationFallbacks++;hits=Physics.RaycastAll(origin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore);count=hits.Length;}
            for(int i=0;i<count;i++){var hit=hits[i];if(!hit.transform.IsChildOf(owner.transform)&&!hit.transform.IsChildOf(target.transform)&&hit.distance<delta.magnitude-.05f&&hit.collider.GetComponentInParent<Health>()==null)return false;}return true;
        }
    }
}
