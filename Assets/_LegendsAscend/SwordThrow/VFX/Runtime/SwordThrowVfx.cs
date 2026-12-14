using UnityEngine;
using LegendsAscend.Combat;
namespace LegendsAscend.SwordThrow.Vfx
{
    [DefaultExecutionOrder(11000), DisallowMultipleComponent]
    public sealed class SwordThrowVfx : MonoBehaviour
    {
        public SwordThrowAbility Ability;
        public LegendsAscend.Vfx.VfxService CoreService;
        public LegendsAscend.Vfx.ImpactFrameService ImpactFrames;
        public LegendsAscend.Vfx.VfxEffect FinalSlashEffect, FinalExplosionEffect;
        public LegendsAscend.Vfx.BladeRibbon BladeRibbon;
        LegendsAscend.Vfx.VfxHandle coreSlash, coreExplosion;
        public ZVfxProfile Profile;
        public ZVfxPool Pool;
        public ZCameraImpulse CameraImpulse;
        public Material ShellMaterial;
        public ZVfxInstance Sparks, DarkSparks, Flash, Wave, Ribbon, BodyParticles, SpeedLines, Slash;
        public SkinnedMeshRenderer[] PlayerSkins, DragonSkins;
        public Transform[] DragonAnchors;
        Mesh[] baked; MeshRenderer[] shells; Vector2[] shellBounds; MaterialPropertyBlock shellBlock, dragonBlock;
        MaterialPropertyBlock[] dragonOriginal;
        readonly ZVfxInstance[] dragonTrails=new ZVfxInstance[3], dragonEmitters=new ZVfxInstance[48];
        readonly Collider[] overlaps=new Collider[32]; readonly RaycastHit[] groundHits=new RaycastHit[24];
        ZVfxInstance swordTrail, chargeSparks, speed;
        SwordThrowAbility source; float shellEnd, shellStart, proximityAt, pulseAt, dragonScale=1;
        bool dashing, finalTrail; float bladeTip;
        static readonly int IntensityId=Shader.PropertyToID("_Intensity"), SweepId=Shader.PropertyToID("_Sweep"), EnergyId=Shader.PropertyToID("_Energy"), CoreId=Shader.PropertyToID("_Core");
        void Awake()
        {
            if(!Ability || !Profile || !Pool) { enabled=false; return; }
            Pool.Warm(); shellBlock=new MaterialPropertyBlock(); dragonBlock=new MaterialPropertyBlock();
            if(PlayerSkins==null)PlayerSkins=System.Array.Empty<SkinnedMeshRenderer>();
            if(DragonSkins==null)DragonSkins=System.Array.Empty<SkinnedMeshRenderer>();
            dragonOriginal=new MaterialPropertyBlock[DragonSkins.Length];
            for(int i=0;i<DragonSkins.Length;i++) { dragonOriginal[i]=new MaterialPropertyBlock(); if(DragonSkins[i])DragonSkins[i].GetPropertyBlock(dragonOriginal[i]); }
            baked=new Mesh[PlayerSkins.Length]; for(int i=0;i<baked.Length;i++)baked[i]=new Mesh { name="Z pose snapshot" };
            BuildShells();
        }
        void BuildShells()
        {
            var weapon=Ability.Invocation ? Ability.Invocation.Weapon : null;
            if(!weapon || !weapon.Visual || !ShellMaterial) { shells=System.Array.Empty<MeshRenderer>(); return; }
            var meshes=weapon.Visual.GetComponentsInChildren<MeshFilter>(true); shells=new MeshRenderer[meshes.Length]; shellBounds=new Vector2[meshes.Length];
            for(int i=0;i<meshes.Length;i++)
            {
                var mesh=meshes[i]; if(!mesh.sharedMesh)continue;
                var go=new GameObject("Z additive shell"); go.transform.SetParent(mesh.transform,false); go.transform.localScale=Vector3.one*1.03f;
                go.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                var r=go.AddComponent<MeshRenderer>(); var materials=new Material[mesh.sharedMesh.subMeshCount];
                for(int m=0;m<materials.Length;m++)materials[m]=ShellMaterial;
                r.sharedMaterials=materials; r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows=false; r.enabled=false; shells[i]=r;
                var b=mesh.sharedMesh.bounds;
                shellBounds[i]=new Vector2(b.min.y,b.max.y);
                bladeTip=Mathf.Max(bladeTip,Ability.SwordTransform.InverseTransformPoint(mesh.transform.TransformPoint(b.center+Vector3.up*b.extents.y)).y);
            }
            bladeTip=Mathf.Max(.4f,bladeTip);
        }
        void OnEnable()
        {
            if(!Ability || !Profile || !Pool)return; source=Ability;
            source.ThrowStarted+=OnCharge; source.SwordReleased+=OnRelease; source.SwordStuck+=OnStuck;
            source.SwordAutoReturned+=OnAuto; source.SwordRecalled+=OnRecall; source.DragonDashStarted+=OnDragonStart;
            source.DragonDashEnded+=OnDragonEnd; source.FinalSwordGrabbed+=OnGrab; source.FinalImpact+=OnFinal; source.Aborted+=Clear;
        }
        void OnDisable()
        {
            if(source) { source.ThrowStarted-=OnCharge; source.SwordReleased-=OnRelease; source.SwordStuck-=OnStuck;
                source.SwordAutoReturned-=OnAuto; source.SwordRecalled-=OnRecall; source.DragonDashStarted-=OnDragonStart;
                source.DragonDashEnded-=OnDragonEnd; source.FinalSwordGrabbed-=OnGrab; source.FinalImpact-=OnFinal; source.Aborted-=Clear; }
            source=null; Clear();
        }
        Vector3 Hand => Ability.GripTransform ? Ability.GripTransform.position : Ability.SwordPosition;
        Quaternion Facing(Vector3 n) => Quaternion.LookRotation(n.sqrMagnitude>.0001f ? n : Vector3.up);
        ZVfxInstance Spawn(ZVfxInstance prefab,Vector3 p,float life,float scale=1,float strength=1,Vector3 normal=default)
        {
            if(!Profile || !Pool || (CoreService && CoreService.Quality && !CoreService.Quality.Abilities))return null;
            return Pool.Rent(prefab,p,Facing(normal),life,scale,prefab==DarkSparks?Profile.Dark:Profile.Energy,
                prefab==DarkSparks?Profile.RedAccent:Profile.Core,Profile.Dark,Profile.Intensity*strength,Profile.ParticleMultiplier*(CoreService && CoreService.Quality?CoreService.Quality.Particles:1));
        }
        void Shell(float duration) { shellStart=Time.time; shellEnd=shellStart+Mathf.Max(.02f,duration); }
        void StopSwordTrail() { if(swordTrail && swordTrail.Busy)swordTrail.Tail(Profile.TrailTime); swordTrail=null; finalTrail=false; if(BladeRibbon)BladeRibbon.Emitting=false; }
        void StartSwordTrail()
        {
            StopSwordTrail(); swordTrail=Spawn(Ribbon,Ability.SwordPosition,60,.45f);
            if(swordTrail) { swordTrail.Follow=Ability.SwordTransform; swordTrail.FollowOffset=Vector3.up*bladeTip;
                swordTrail.transform.position=Ability.SwordTransform.TransformPoint(swordTrail.FollowOffset); swordTrail.Trail.Clear();
                swordTrail.Trail.time=Profile.TrailTime*(CoreService && CoreService.Quality?CoreService.Quality.Trails:1); swordTrail.Trail.widthMultiplier=Mathf.Clamp(bladeTip*.035f,.02f,.07f); }
        }
        void OnCharge()
        {
            if(!Profile.Charge)return; Shell(Profile.ChargeDuration); chargeSparks=Spawn(Sparks,Hand,Profile.ChargeDuration,.3f,.55f);
            if(chargeSparks)chargeSparks.Follow=Ability.SwordTransform;
        }
        void OnRelease(Vector3 p,Vector3 dir)
        { shellEnd=0; if(chargeSparks)chargeSparks.Tail(.2f); if(Profile.Release) { Spawn(Flash,Hand,Profile.FlashDuration,.45f); Spawn(Sparks,p,.3f,.5f,1,dir); } if(Profile.FlightTrail)StartSwordTrail(); }
        void OnStuck(Vector3 p,Vector3 n,bool enemy)
        {
            StopSwordTrail(); if(enemy && Profile.Impact && ImpactFrames)ImpactFrames.Play(p,.035f,.3f); if(!Profile.Impact)return; float s=Profile.ImpactScale*(enemy?1:.45f);
            Spawn(Flash,p,Profile.FlashDuration,.65f*s); Spawn(Sparks,p,Profile.ImpactDuration,s,1,n);
            Spawn(DarkSparks,p,Profile.ImpactDuration,s,.7f,n); Spawn(Wave,p+n*.025f,Profile.ImpactDuration,1.7f*s,Profile.ShockwaveIntensity,n);
        }
        void RecallAt(Vector3 p,float s)
        {
            StopSwordTrail(); Spawn(Flash,p,Profile.FlashDuration,.4f*s); Spawn(Sparks,p,Profile.RecallDuration,.5f*s,.6f);
            var handFlash=Spawn(Flash,Hand,Profile.RecallDuration,.3f*s,.7f); if(handFlash)handFlash.Follow=Ability.GripTransform; Shell(Profile.RecallDuration);
        }
        void OnRecall(Vector3 p) { if(Profile.Recall)RecallAt(p,1.35f); else StopSwordTrail(); }
        void OnAuto(Vector3 p) { if(Profile.AutoReturn)RecallAt(p,.4f); else StopSwordTrail(); }
        void PoseBurst(bool returning,float strength)
        {
            int total=Profile.Quality==ZVfxQuality.High?90:Profile.Quality==ZVfxQuality.Medium?55:28;
            int count=Mathf.Max(1,Mathf.RoundToInt(total*Profile.ParticleMultiplier/Mathf.Max(1,PlayerSkins.Length)));
            for(int i=0;i<PlayerSkins.Length;i++)if(PlayerSkins[i] && PlayerSkins[i].sharedMesh)
            {
                PlayerSkins[i].BakeMesh(baked[i],false);
                float duration=returning?Profile.ReappearDuration:Mathf.Min(.2f,Profile.TransformationDuration);
                var v=Spawn(BodyParticles,transform.position,duration,1,strength);
                if(v) { var main=v.Particles.main; main.startLifetime=duration; main.startSpeed=returning ? -.6f : 1.7f; v.EmitShape(PlayerSkins[i],baked[i],count); }
            }
        }
        void OnDragonStart(Vector3 start,Vector3 dir)
        {
            StopSwordTrail(); dashing=true; dragonScale=Mathf.Lerp(.3f,1,Mathf.Clamp01(Vector3.Distance(start,Ability.SwordPosition)/14));
            if(Profile.Transformation) { PoseBurst(false,dragonScale); Spawn(Flash,start+Vector3.up,Mathf.Min(.2f,Profile.TransformationDuration),.85f*dragonScale); Spawn(Wave,start,.18f,1.4f*dragonScale,1,dir); }
            if(!Ability.Dragon)return; var dragon=Ability.Dragon.transform;
            if(Profile.DragonTrail)for(int i=0;i<Profile.TrailCount;i++)
            {
                var t=Spawn(Ribbon,start,60,.6f,Profile.DragonIntensity*dragonScale); dragonTrails[i]=t;
                if(t) { t.Follow=DragonAnchors!=null && i<DragonAnchors.Length && DragonAnchors[i] ? DragonAnchors[i] : dragon;
                    t.FollowOffset=t.Follow==dragon ? new Vector3(0,0,(i-1)*.3f) : Vector3.zero;
                    t.transform.position=t.Follow.TransformPoint(t.FollowOffset); t.Trail.Clear();
                    t.Trail.widthMultiplier=.045f*dragonScale; t.Trail.minVertexDistance=.015f;
                    t.Trail.numCornerVertices=4; t.Trail.numCapVertices=4;
                    
                    t.Trail.time=Mathf.Clamp(Profile.TrailLength/Mathf.Max(1,Ability.Settings.DragonSpeed),.16f,.5f)*(CoreService && CoreService.Quality?CoreService.Quality.Trails:1); }
            }
            if(Profile.DragonParticles)for(int i=0;i<Mathf.Min(DragonSkins.Length,dragonEmitters.Length);i++)if(DragonSkins[i])
            {
                var v=Spawn(BodyParticles,start,60,.35f,Profile.DragonIntensity*dragonScale); dragonEmitters[i]=v;
                if(v) { v.SetShape(DragonSkins[i]); var main=v.Particles.main; main.loop=true;
                    var em=v.Particles.emission; em.rateOverTime=8*Profile.ParticleMultiplier*dragonScale/Mathf.Max(1,DragonSkins.Length);
                    v.Particles.Play(); v.Follow=DragonSkins[i].transform; }
            }

            speed=Spawn(SpeedLines,start,60,1,dragonScale,dir); if(speed)speed.Follow=dragon; pulseAt=Time.time+.12f;
        }
        void OnDragonEnd(Vector3 p,float metres)
        {
            dashing=false; float s=Mathf.Lerp(.3f,1,Mathf.Clamp01(metres/14));
            for(int i=0;i<dragonTrails.Length;i++)if(dragonTrails[i]) { dragonTrails[i].Tail(dragonTrails[i].Trail.time); dragonTrails[i]=null; }
            for(int i=0;i<dragonEmitters.Length;i++)if(dragonEmitters[i]) { dragonEmitters[i].Tail(.4f); dragonEmitters[i]=null; }
            if(speed)speed.Tail(.3f);
            if(Profile.Reappear) { Spawn(Flash,p+Vector3.up,Profile.ReappearDuration,.7f*s); Spawn(Wave,p+Vector3.up*.03f,.22f,1.6f*s,1,Vector3.up); PoseBurst(true,s); }
            ResetDragon();
        }
        void OnGrab() { if(Profile.FinalSlash && (!CoreService || !CoreService.Quality || CoreService.Quality.Abilities)) { StartSwordTrail(); finalTrail=true;
            if(BladeRibbon) { if(swordTrail)swordTrail.Return(); swordTrail=null; BladeRibbon.Clear(); BladeRibbon.Blade=Ability.SwordTransform; BladeRibbon.Emitting=true; } } }
        void OnFinal(Vector3 p,int hits)
        {
            if(Profile.FinalSlash && (!CoreService || !CoreService.Quality || CoreService.Quality.Abilities)) {
                if(CoreService && FinalSlashEffect)coreSlash=CoreService.Play(FinalSlashEffect,p,transform.rotation,null,1.1f,1.1f);
                else Spawn(Slash,p,.2f,1.1f,1.1f,transform.forward);
            }
            if(Profile.FinalImpact && (!CoreService || !CoreService.Quality || CoreService.Quality.Abilities) && hits>0 && ImpactFrames)ImpactFrames.Play(p,.065f,.65f);
            if(Profile.FinalImpact && CoreService && (!CoreService.Quality || CoreService.Quality.Abilities) && FinalExplosionEffect)coreExplosion=CoreService.Play(FinalExplosionEffect,p,Quaternion.identity,null,hits>0?1:.6f);
            if(!Profile.FinalImpact)return; float s=Profile.ImpactScale;
            Spawn(Flash,p,Profile.FlashDuration,.85f*s); Spawn(Wave,p,.26f,3*s,Profile.ShockwaveIntensity,transform.forward);
            Spawn(Sparks,p,.42f,s); Spawn(DarkSparks,p,.5f,s);
            int n=Physics.RaycastNonAlloc(p+Vector3.up*.3f,Vector3.down,groundHits,2,Profile.GroundMask,QueryTriggerInteraction.Ignore); float nearest=float.MaxValue; int best=-1;
            for(int i=0;i<n;i++) { var t=groundHits[i].collider.transform; if(t.IsChildOf(transform) || (Ability.SwordTransform && t.IsChildOf(Ability.SwordTransform)))continue;
                if(groundHits[i].distance<nearest && groundHits[i].normal.y>.45f) { nearest=groundHits[i].distance; best=i; } }
            if(best>=0)Spawn(Wave,groundHits[best].point+groundHits[best].normal*.025f,.3f,2.6f*s,Profile.ShockwaveIntensity,groundHits[best].normal);

        }
        void LateUpdate()
        {
            if(!Ability || !Profile)return; if(CoreService && CoreService.Quality && !CoreService.Quality.Abilities) { Clear(); return; }
            if(BladeRibbon)BladeRibbon.QualityMultiplier=CoreService && CoreService.Quality?CoreService.Quality.Trails:1;
            float alpha=Time.time<shellEnd ? Mathf.Sin(Mathf.Clamp01((Time.time-shellStart)/(shellEnd-shellStart))*Mathf.PI) : 0;
            if(shells!=null)for(int i=0;i<shells.Length;i++)if(shells[i])
            { shells[i].enabled=alpha>0; if(alpha>0) { shellBlock.SetFloat("_BladeMin",shellBounds[i].x); shellBlock.SetFloat("_BladeMax",shellBounds[i].y); shellBlock.SetFloat(IntensityId,alpha*Profile.Intensity); shellBlock.SetFloat(SweepId,(Time.time-shellStart)/Mathf.Max(.01f,shellEnd-shellStart)); shellBlock.SetColor(EnergyId,Profile.Energy); shellBlock.SetColor(CoreId,Profile.Core); shells[i].SetPropertyBlock(shellBlock); } }
            if(finalTrail && (Ability.State!=SwordThrowAbility.ZState.FinalAttack || Ability.FinalAttackTime>=Ability.Settings.RecoveryStart))StopSwordTrail();
            if(Profile.FinalSlash && Ability.State==SwordThrowAbility.ZState.FinalAttack && !finalTrail && Ability.FinalAttackTime>=Ability.Settings.GrabTime && Ability.FinalAttackTime<Ability.Settings.RecoveryStart)OnGrab();
            if(swordTrail && Ability.State==SwordThrowAbility.ZState.InFlight && Time.time>=proximityAt)
            {
                proximityAt=Time.time+.1f; bool near=false;
                int n=Physics.OverlapSphereNonAlloc(Ability.SwordPosition,Profile.ProximityRadius,overlaps,Profile.ProximityMask,QueryTriggerInteraction.Collide);
                for(int i=0;i<n;i++) { var c=overlaps[i]; if(!c || c.transform.IsChildOf(transform))continue;
                    var d=c.GetComponentInParent<IDamageable>(); if(d!=null && d.IsAlive) { near=true; break; } }
                swordTrail.SetStrength(Profile.Intensity*(near?1.6f:1));
            }
            if(dashing)
            {
                for(int i=0;i<DragonSkins.Length;i++)if(DragonSkins[i]) { DragonSkins[i].GetPropertyBlock(dragonBlock); dragonBlock.SetColor(EnergyId,Profile.Energy); dragonBlock.SetColor(CoreId,Profile.Core); dragonBlock.SetColor("_Dark",Profile.Dark); dragonBlock.SetFloat(IntensityId,Profile.Intensity*Profile.DragonIntensity*Mathf.Max(.85f,dragonScale)); /* short dashes no longer dim the dragon */ DragonSkins[i].SetPropertyBlock(dragonBlock); }
                if(Profile.DragonParticles && Time.time>=pulseAt) { pulseAt=Time.time+.14f; Spawn(Sparks,Ability.Dragon ? Ability.Dragon.transform.position : transform.position,.2f,.35f,dragonScale*.5f); }
            }
        }
        void ResetDragon()
        { if(dragonOriginal==null || DragonSkins==null)return; for(int i=0;i<DragonSkins.Length;i++)if(DragonSkins[i])DragonSkins[i].SetPropertyBlock(dragonOriginal[i]); }
        public void Clear()
        {
            dashing=false; shellEnd=0; finalTrail=false; swordTrail=null;
            if(BladeRibbon) { BladeRibbon.Emitting=false; BladeRibbon.Clear(); } if(CoreService) { CoreService.Release(coreSlash); CoreService.Release(coreExplosion); } if(Pool)Pool.ReturnAll(); if(CameraImpulse)CameraImpulse.Clear(); ResetDragon();
            if(shells!=null)for(int i=0;i<shells.Length;i++)if(shells[i])shells[i].enabled=false;
        }
        void OnDestroy()
        {
            if(baked!=null)for(int i=0;i<baked.Length;i++)if(baked[i])Destroy(baked[i]);
            if(shells!=null)for(int i=0;i<shells.Length;i++)if(shells[i])Destroy(shells[i].gameObject);
        }
    }
}




