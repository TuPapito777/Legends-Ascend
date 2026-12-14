using UnityEngine;
using LegendsAscend.Combat;
namespace LegendsAscend.Enemies {
/// <summary>
/// Roca lanzada por una criatura (28-11-2026, provisional; sin clip propio: la roca aparece sobre la cabeza).
/// Anticipación visible (la roca se alza y brilla) → vuelo parabólico hacia donde estará el objetivo → impacto.
/// Un disco rojo marca en el suelo el punto de caída durante todo el vuelo, para poder esquivarla.
/// Los muros paran la roca (la cobertura protege). El daño pasa por Health.TakeDamage una sola vez por lanzamiento.
/// La criatura no se mueve mientras <see cref="Busy"/>: el cerebro la deja quieta y mirando al objetivo.
/// </summary>
public sealed class ForestRockThrow:MonoBehaviour {
 public enum Phase { Ready, WindUp, Flight }
 public Phase State {get;private set;}
 public bool Busy=>State==Phase.WindUp;
 /// <summary>Punto de caída de la roca en vuelo (para minimapa/avisos). Solo válido con State==Flight.</summary>
 public Vector3 Landing=>to;
 /// <summary>Posición actual de la roca (en vuelo o alzándose).</summary>
 public Vector3 RockPosition=>rock?rock.position:transform.position;
 public int Thrown {get;private set;} public int Hits {get;private set;}
 ForestCreatureBrain brain;Transform rock,marker;Vector3 from,to,ctrl;float t0,flight;uint swing;bool done;
 static Material rockMat,markMat;static Mesh rockMesh;
 public static ForestRockThrow For(ForestCreatureBrain b){var r=b.GetComponent<ForestRockThrow>();if(!r){r=b.gameObject.AddComponent<ForestRockThrow>();r.brain=b;}return r;}

 public bool Begin(){
  if(State!=Phase.Ready || !brain || !brain.Target || !brain.Settings)return false;
  State=Phase.WindUp;t0=Time.time;done=false;swing++;
  EnsureVisuals();rock.gameObject.SetActive(true);rock.position=Hand();rock.localScale=Vector3.one*.1f;
  return true;
 }
 public void Cancel(){if(State==Phase.WindUp){State=Phase.Ready;Hide();}}
 Vector3 Hand()=>transform.position+Vector3.up*(2.1f*Mathf.Max(.7f,transform.lossyScale.y));

 void Update(){
  if(State==Phase.Ready)return;
  var s=brain?brain.Settings:null;
  if(!s || !brain.Health || !brain.Health.IsAlive || !brain.Target){State=Phase.Ready;Hide();return;}
  if(State==Phase.WindUp){
   if(brain.Reaction && brain.Reaction.Locked){Cancel();return;}   // golpeado mientras apunta: pierde la roca
   float u=Mathf.Clamp01((Time.time-t0)/Mathf.Max(.05f,s.ThrowTelegraph));
   rock.position=Hand()+Vector3.up*.3f*u;rock.localScale=Vector3.one*Mathf.Lerp(.1f,.55f,u);rock.Rotate(0,400*Time.deltaTime,0);
   if(u>=1f)Launch(s);
   return;
  }
  // vuelo: curva de Bézier cuadrática (parábola) con barrido contra el escenario
  float k=Mathf.Clamp01((Time.time-t0)/flight);
  Vector3 prev=rock.position,next=Bezier(k);
  if(ForestSquad.Occluded(prev,next,transform,brain.Target)&&k>.08f){Impact(prev,s,false);return;}
  rock.position=next;rock.Rotate(300*Time.deltaTime,0,500*Time.deltaTime);
  if(!done && (next-(brain.Target.position+Vector3.up)).sqrMagnitude<.8f*.8f){Impact(next,s,true);return;}
  if(marker){float m=Mathf.Lerp(.4f,1f,k)*s.ThrowRadius*2f;marker.localScale=new Vector3(m,.02f,m);}
  if(k>=1f)Impact(next,s,false);
 }
 void Launch(ForestBrainSettings s){
  State=Phase.Flight;t0=Time.time;flight=Mathf.Max(.3f,s.ThrowFlight);Thrown++;
  from=rock.position;
  // apunta adelantándose a la mitad de su desplazamiento: quieto o en línea recta te alcanza; cambiar de dirección la esquiva
  Vector3 v=ForestSquad.TargetVelocity(brain.Target);
  to=brain.Target.position+v*flight*.6f;
  if(Physics.Raycast(to+Vector3.up*2f,Vector3.down,out var g,6f,~0,QueryTriggerInteraction.Ignore) && !g.transform.IsChildOf(brain.Target))to=g.point;
  ctrl=(from+to)*.5f+Vector3.up*(2.2f+Vector3.Distance(from,to)*.18f);
  if(marker){marker.gameObject.SetActive(true);marker.position=to+Vector3.up*.05f;}
  ForestSquad.Thrown(brain.Target,s.ThrowSquadGap);
 }
 Vector3 Bezier(float k){float a=1-k;return a*a*from+2*a*k*ctrl+k*k*to;}
 void Impact(Vector3 at,ForestBrainSettings s,bool direct){
  if(!done){
   done=true;
   var target=brain.Combo?brain.Combo.Target:brain.Target.GetComponent<Health>();
   Vector3 tp=brain.Target.position;Vector3 flat=tp-at;flat.y=0;
   bool inSplash=direct || (flat.magnitude<=s.ThrowRadius && Mathf.Abs(tp.y-at.y)<1.6f);
   if(target && inSplash && !ForestSquad.Occluded(at+Vector3.up*.3f,tp+Vector3.up,transform,brain.Target)){
    var r=target.TakeDamage(new DamageRequest(gameObject,swing+50000u,"Forest.Rock",s.ThrowDamage,tp+Vector3.up));
    if(r.Applied)Hits++;
   }
  }
  State=Phase.Ready;Hide();
 }
 void Hide(){if(rock)rock.gameObject.SetActive(false);if(marker)marker.gameObject.SetActive(false);}
 void OnDisable(){State=Phase.Ready;Hide();}
 void OnDestroy(){if(rock)Destroy(rock.gameObject);if(marker)Destroy(marker.gameObject);}

 void EnsureVisuals(){
  if(rock)return;
  if(!rockMesh){var tmp=GameObject.CreatePrimitive(PrimitiveType.Sphere);rockMesh=tmp.GetComponent<MeshFilter>().sharedMesh;Destroy(tmp);}
  var lit=Shader.Find("Universal Render Pipeline/Lit");var unlit=Shader.Find("Universal Render Pipeline/Unlit");
  if(!rockMat && lit){rockMat=new Material(lit){name="RocaLanzada"};rockMat.SetColor("_BaseColor",new Color(.22f,.18f,.16f));rockMat.EnableKeyword("_EMISSION");rockMat.SetColor("_EmissionColor",new Color(1f,.35f,.08f)*1.4f);}
  // aviso semitransparente (antes Unlit opaco: un disco rojo macizo que tapaba al jugador en cámara baja)
  var sprite=Shader.Find("Sprites/Default");
  if(!markMat && (sprite || unlit)){markMat=new Material(sprite?sprite:unlit){name="MarcaRoca"};var mc=new Color(1f,.2f,.05f,.38f);markMat.color=mc;markMat.SetColor("_BaseColor",mc);}
  // la roca y su marca viven fuera de la criatura: no heredan su escala ni su giro
  rock=new GameObject("Roca_"+name).transform;
  rock.gameObject.AddComponent<MeshFilter>().sharedMesh=rockMesh;
  var mr=rock.gameObject.AddComponent<MeshRenderer>();mr.sharedMaterial=rockMat;mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  var cyl=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Destroy(cyl.GetComponent<Collider>());cyl.name="MarcaRoca_"+name;
  cyl.GetComponent<MeshRenderer>().sharedMaterial=markMat;cyl.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
  marker=cyl.transform;Hide();
 }
}
}
