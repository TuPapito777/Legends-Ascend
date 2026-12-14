using UnityEngine;
using UnityEngine.Rendering;
using LegendsAscend.Player;
namespace LegendsAscend.Vfx.Locomotion {
[DefaultExecutionOrder(10001),DisallowMultipleComponent] public sealed class DashAfterimageVfx : MonoBehaviour {
 public DashController dash;public PlayerMotor motor;public LocoVfxSpawner spawner;
 public SkinnedMeshRenderer[] renderers;
 [Range(2,12)]public int capacity=5;[Min(.01f)]public float interval=.045f,lifetime=.24f;
 public Color color=new Color(.28f,.015f,.38f,.45f);
 // Skill dash shares DashSequence but does not start Q cooldown. Keep it out by default.
 public bool includeSkillDash=false;
 sealed class Ghost {public Transform root;public Mesh[] meshes;public MeshRenderer[] renderers;public float remaining;}
 Ghost[] pool;Transform root;int cursor;uint sequence;float timer,previousCooldown;bool presenting;Vector3 direction,lastPathPoint;
 MaterialPropertyBlock block;static readonly int Tint=Shader.PropertyToID("_Tint");
 void Awake(){
  if(!motor)motor=GetComponent<PlayerMotor>();if(!dash)dash=GetComponent<DashController>();
  if(!spawner||!spawner.profile||!spawner.profile.afterimage||renderers==null)return;
  sequence=motor?motor.DashSequence:0;previousCooldown=dash?dash.CooldownRemaining:0;capacity=Mathf.Clamp(capacity,2,12);block=new MaterialPropertyBlock();root=new GameObject("Dash ghost pool").transform;root.gameObject.hideFlags=HideFlags.DontSave;
  pool=new Ghost[capacity];
  for(int i=0;i<pool.Length;i++){var g=new Ghost();pool[i]=g;g.root=new GameObject("Ghost").transform;g.root.SetParent(root,false);g.meshes=new Mesh[renderers.Length];g.renderers=new MeshRenderer[renderers.Length];
   for(int j=0;j<renderers.Length;j++){if(!renderers[j]||!renderers[j].sharedMesh)continue;var go=new GameObject("Baked part");go.transform.SetParent(g.root,false);g.meshes[j]=new Mesh();g.meshes[j].MarkDynamic();go.AddComponent<MeshFilter>().sharedMesh=g.meshes[j];var mr=go.AddComponent<MeshRenderer>();g.renderers[j]=mr;var mats=new Material[renderers[j].sharedMesh.subMeshCount];for(int k=0;k<mats.Length;k++)mats[k]=spawner.profile.afterimage;mr.sharedMaterials=mats;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;}
   for(int j=0;j<renderers.Length;j++)if(renderers[j]&&g.meshes[j])renderers[j].BakeMesh(g.meshes[j],false);
   g.root.gameObject.SetActive(false);
  }
 }
 void LateUpdate(){
  if(pool==null||!motor||!dash)return;float dt=Time.deltaTime;if(dt<=0)return;
  for(int i=0;i<pool.Length;i++){var g=pool[i];if(g.remaining<=0)continue;g.remaining-=dt;if(g.remaining<=0){g.root.gameObject.SetActive(false);continue;}var c=color;c.a*=g.remaining/Mathf.Max(.01f,lifetime);block.SetColor(Tint,c);for(int j=0;j<g.renderers.Length;j++)if(g.renderers[j])g.renderers[j].SetPropertyBlock(block);}
  if(sequence!=motor.DashSequence){sequence=motor.DashSequence;presenting=includeSkillDash||dash.CooldownRemaining>previousCooldown+.001f;direction=motor.DashDirection;lastPathPoint=transform.position;timer=0;if(presenting){spawner.Emit(LocoEffect.Energy,transform.position+Vector3.up*.7f,Vector3.up,-direction*2,color,1,12,.16f,.2f);Capture();timer=interval;}}
  previousCooldown=dash.CooldownRemaining;
  if(!motor.DashingThisFrame)presenting=false;
  if(presenting){timer-=dt;if(timer<=0){Capture();timer=Mathf.Max(.02f,interval);Vector3 end=transform.position;int samples=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(lastPathPoint,end)/.25f),1,8);for(int i=1;i<=samples;i++)spawner.Emit(LocoEffect.Trail,Vector3.Lerp(lastPathPoint,end,(float)i/samples)+Vector3.up*.6f,Vector3.up,-direction*3,color,1,1,.08f,.18f);lastPathPoint=end;}}
 }
 void Capture(){var g=pool[cursor];cursor=(cursor+1)%pool.Length;g.remaining=Mathf.Max(.01f,lifetime);g.root.gameObject.SetActive(true);
  block.SetColor(Tint,color);
  for(int j=0;j<renderers.Length;j++){var s=renderers[j];var mr=g.renderers[j];if(!s||!mr)continue;mr.enabled=s.enabled&&s.gameObject.activeInHierarchy;if(!mr.enabled)continue;s.BakeMesh(g.meshes[j],false);var t=mr.transform;t.SetPositionAndRotation(s.transform.position,s.transform.rotation);t.localScale=s.transform.lossyScale;mr.SetPropertyBlock(block);}
 }
 void OnDisable(){presenting=false;if(motor)sequence=motor.DashSequence;if(pool!=null)for(int i=0;i<pool.Length;i++){pool[i].remaining=0;pool[i].root.gameObject.SetActive(false);}}
 void OnDestroy(){if(pool!=null)for(int i=0;i<pool.Length;i++)for(int j=0;j<pool[i].meshes.Length;j++)if(pool[i].meshes[j])Destroy(pool[i].meshes[j]);if(root)Destroy(root.gameObject);}
}}
