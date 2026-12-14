using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using LegendsAscend.Combat;
using LegendsAscend.Personajes;
using LegendsAscend.Progression;
using LegendsAscend.Testing;
using LegendsAscend.UI.HUD;

namespace LegendsAscend.Story
{
 public sealed partial class HistoriaDirector
 {
    GameObject cage, bed, captive;
    Health lockHealth;
    Transform renRoot,zoeRoot;
    bool carrying;
    InputAction interact;
    public Health CageLock=>lockHealth;
    public bool CarryingZoe=>carrying;
    void ResetRescue(int index)
    {
        if(lockHealth)lockHealth.Damaged-=BreakCage;
        lockHealth=null;
        if(cage)Destroy(cage);
        cage=null;
        if(captive)Destroy(captive);
        if(bed)Destroy(bed);
        carrying=false;
        if(interact==null){interact=new InputAction("Recoger a Zoe",InputActionType.Button,"<Keyboard>/e");interact.Enable();}
        if(!renRoot)renRoot=Player;
        EndPartnership();
        if(index==4&&Player!=zoeRoot)ChangeHero(true);
        else if(index<4&&Player!=renRoot)ChangeHero(false);
    }
    void EnsureZoeRoot()
    {
        if(zoeRoot)return;
        var source=Resources.Load<GameObject>("Rescue/Zoe");
        zoeRoot=Instantiate(source,Player.position,Player.rotation).transform;
        zoeRoot.name="Zoe · Rescate";
    }
    void ChangeHero(bool toZoe,bool switching=false)
    {
        var previous=Player;
        if(toZoe)EnsureZoeRoot();
        if(respawn)respawn.Respawned-=OnRespawn;
        Player=toZoe?zoeRoot:renRoot;
        previous.tag="Untagged";if(!switching)previous.gameObject.SetActive(false);
        Player.gameObject.SetActive(true);Player.tag="Player";
        var pj=Player.GetComponent<PersonajeJugable>();
        if(pj)PersonajeJugable.Seleccionar(pj);
        var orbit=Camera.main?Camera.main.GetComponent<ProtagonistaOrbitCamera>():null;
        if(orbit)orbit.followTarget=Player;
        var motor=Player.GetComponent<ProtagonistaTestLocomotion>();
        if(motor&&orbit)motor.cameraTransform=orbit.transform;
        health=Player.GetComponentInChildren<Health>();
        if(!switching)health.RestoreFull();
        oldMinimum=health.MinimumHealth;
        controls=Player.GetComponent<StoryControls>();
        if(!controls)controls=StoryControls.Create(Player.gameObject,orbit);
        respawn=Player.GetComponent<PlayerRespawn>();
        if(!respawn)respawn=Player.gameObject.AddComponent<PlayerRespawn>();
        respawn.enabled=!duel;respawn.SetHealth(health);respawn.Respawned+=OnRespawn;
        foreach(var hud in FindObjectsByType<PlayerHealthHUDBridge>(FindObjectsInactive.Include,FindObjectsSortMode.None))hud.SetSource(health);
        foreach(var portal in FindObjectsByType<Mundo.PortalMundo>(FindObjectsInactive.Include,FindObjectsSortMode.None))portal.FollowHero(Player);
        beasts.FollowHero(Player);world.FollowHero(Player.GetComponent<CharacterController>());
    }
    void EnsureCaptive()
    {
        if(captive)return;
        var prototype=Resources.Load<GameObject>("Rescue/Zoe").GetComponentInChildren<Animator>(true);
        captive=Instantiate(prototype.gameObject,transform);
        captive.name="Zoe · prisionera";captive.SetActive(true);
        var animator=captive.GetComponent<Animator>();animator.enabled=false;
        var clip=System.Array.Find(Resources.LoadAll<AnimationClip>("ZoeMagic/Zoe_Nova_G"),c=>!c.name.StartsWith("__"));
        if(clip)clip.SampleAnimation(captive,40f/30f);
        captive.transform.localScale=Vector3.one*PersonajeJugable.EscalaZoe;
    }
    void PutDown(Vector3 point)
    {
        EnsureCaptive();carrying=false;
        if(captive.TryGetComponent<RescueCarryPose>(out var pose))pose.enabled=false;
        captive.transform.SetParent(transform,true);
        var rest=System.Array.Find(Resources.LoadAll<AnimationClip>("ZoeMagic/Zoe_Nova_G"),c=>!c.name.StartsWith("__"));
        if(rest)rest.SampleAnimation(captive,40f/30f);
        captive.transform.localScale=Vector3.one*PersonajeJugable.EscalaZoe;
        captive.transform.SetPositionAndRotation(point,Quaternion.Euler(0,180,0));
    }
    void Carry(Transform carrier)
    {
        EnsureCaptive();carrying=carrier==Player;
        captive.transform.SetParent(carrier,true);
        if(!captive.TryGetComponent<RescueCarryPose>(out var pose))pose=captive.AddComponent<RescueCarryPose>();
        pose.Attach(carrier);
    }
    void PrepareCage()
    {
        if(cage||Flag("zoe.found")||Flag("cage.open"))return;
        var point=RescueSite(5);
        cage=IcePrison.Create(point,transform).gameObject;
        PutDown(point+Vector3.up*.21f);
        if(Flag("cage.guard"))UnlockCage();
    }
    void UnlockCage()
    {
        if(!cage||lockHealth)return;
        cage.GetComponent<IcePrison>().Unlock(Player);
        lockHealth=cage.AddComponent<Health>();
        lockHealth.Damaged+=BreakCage;
    }
    void BreakCage(DamageReport hit)
    {
        if(!lockHealth||!hit.Request.Source||!hit.Request.Source.transform.IsChildOf(Player)||!Flag("cage.guard"))return;
        lockHealth.Damaged-=BreakCage;
        Mark("cage.open");
        cage.GetComponent<IcePrison>().Shatter(hit.Request.Point);
        Destroy(lockHealth);
        lockHealth=null;
        StartCoroutine(LowerZoe(captive,cage.transform.position));
        Say("ZOE_01","REN_28");
    }
    IEnumerator LowerZoe(GameObject rescued,Vector3 ground)
    {
        if(!rescued)yield break;
        var from=rescued.transform.position;
        for(float t=0;t<1;t+=Time.deltaTime/.23f)
        {
            if(!rescued||rescued!=captive||rescued.transform.parent!=transform)yield break;
            rescued.transform.position=Vector3.Lerp(from,ground,Mathf.SmoothStep(0,1,t));
            yield return null;
        }
        if(rescued&&rescued==captive&&rescued.transform.parent==transform)rescued.transform.position=ground;
    }
    void Prison(bool nearby)
    {
        if(!nearby||Flag("zoe.found"))return;
        if(!Flag("cage.open")){
            PrepareCage();
            Phase=Flag("cage.guard")?"zoe.jaula":"zoe.yeti";
            return;
        }
        if(!captive)PutDown(RescueSite(5));
        Phase="zoe.cargar";
        if(!Near(captive.transform.position,3))return;
        ui.SetPrompt("Presiona la tecla E para cargar a Zoe");
        if(interact.WasPressedThisFrame())PickUp();
    }
    void PickUp()
    {
        if(!Flag("cage.open")||!captive||!Near(captive.transform.position,3))return;
        Mark("zoe.found");Carry(Player);ui.SetPrompt("");
        Say("VO_ZoeCarga");
    }
    void ArriveAtPortal()
    {
        if(!Flag("zoe.found")||Flag("zoe.sent"))return;
        if(!Flag("zoe.waiting")&&Near(icePortal,9)){
            PutDown(Ground(icePortal+Vector3.right*2));Mark("zoe.waiting");
            if(!Flag("team.done"))Say("VO_Ren7","VO_ZoeEspera");
        }
        if(Flag("zoe.waiting")&&Flag("team.done")&&!Flag("team.carry")){
            Mark("team.carry");CollectZoe();
        }
    }
    void CollectZoe()
    {
        HideTeam();SoldiersAt(icePortal+Vector3.right*2);
        Carry(soldiers[1].transform);
    }
    IEnumerator Evacuate()
    {
        foreach(var s in soldiers)if(s)leaving.Add(StartCoroutine(Leave(s,icePortal)));
        yield return new WaitForSeconds(1.85f);
        if(captive)captive.SetActive(false);
        HideTeam();
    }
    IEnumerator WakeInBed()
    {
        busy=true;controls.Apply(StoryKeys.None);
        var center=Player.position;
        bed=Instantiate(Resources.Load<GameObject>("Rescue/cama_sencilla"),center,Player.rotation,transform);
        var rs=bed.GetComponentsInChildren<Renderer>();
        var box=rs[0].bounds;foreach(var r in rs)box.Encapsulate(r.bounds);
        bed.transform.localScale*=1.44f/Mathf.Max(box.size.x,box.size.z);
        box=rs[0].bounds;foreach(var r in rs)box.Encapsulate(r.bounds);
        bed.transform.position+=center-new Vector3(box.center.x,box.min.y,box.center.z);
        var visual=Player.GetComponentInChildren<Animator>();
        var t=visual.transform;var pos=t.localPosition;var rot=t.localRotation;
        var start=center+Vector3.up*(box.size.y*.55f+.12f)-(box.size.x>box.size.z?Vector3.right:Vector3.forward)*.46f;
        var lie=Quaternion.Euler(box.size.x>box.size.z?0:90,0,box.size.x>box.size.z?-90:0);
        var rest=Ground(center+Vector3.right*(box.extents.x+.68f));
        PlayerRespawn.Place(Player,rest,0);
        var goal=t.position;var end=t.rotation;
        var orbit=controls.OrbitCamera;
        if(orbit)orbit.Set(rest+orbit.followOffset,4.5f,Vector3.SignedAngle(orbit.frontDirection,Vector3.forward,Vector3.up),21);
        for(float timer=0;timer<2.4f&&!QaFastVoices;timer+=Time.deltaTime){
            float f=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,2.4f,timer));
            t.position=Vector3.Lerp(start,goal,f)+Vector3.up*Mathf.Sin(f*Mathf.PI)*.22f;
            t.rotation=Quaternion.Slerp(lie,end,f);yield return null;
        }
        t.localPosition=pos;t.localRotation=rot;
        if(mansionDoor && mansionDoor.TryGetComponent<World.AsteriaGateInteractor>(out var exit))
            exit.OfferExit(Player);
        controls.Apply(StoryKeys.All);busy=false;
    }
 }
}
