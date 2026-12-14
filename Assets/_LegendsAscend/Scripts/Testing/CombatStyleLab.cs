using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Combat.Powers.Dragon;
using LegendsAscend.FistCombo;
using LegendsAscend.Presentation.SwordCombo;
using UnityEngine;
using UnityEngine.InputSystem;
namespace LegendsAscend.Testing {
// Scene-local review selector. Never reads/writes saves or grants a progression unlock.
[DefaultExecutionOrder(-500)]public sealed class CombatStyleLab:MonoBehaviour {
 public SwordComboAttack Sword;
 public CombatReaction[] Targets;
 public ProtagonistaOrbitCamera Camera;
 public int CombatStyle {get;private set;}
 public int PowerStyle {get;private set;}
 public int Mode=>Sword && Sword.Invocation && (Sword.Invocation.IsEquipped || Sword.Invocation.IsInvoking) ? 2 : 1;
 public bool MenuOpen {get;private set;}
 public string Notice {get;private set;}="";
 FistComboAttack fists;DragonBasicCombo dragon;
 LegendsAscend.FistZ.FistZAbility fistZ;
 LegendsAscend.FistX.FistXAbility fistX;
 LegendsAscend.FistC.FistCAbility fistC;
 Behaviour[] powers;readonly List<InputAction> pausedActions=new List<InputAction>();
 float oldTime;CursorLockMode oldCursor;bool ready,oldCameraCapture;
 Vector3[] targetPositions;Quaternion[] targetRotations;
 int pendingCombat,pendingPower;
 IEnumerator Start(){
  yield return null;
  fists=Sword.GetComponent<FistComboAttack>();dragon=Sword.GetComponent<DragonBasicCombo>();fistZ=Sword.GetComponent<LegendsAscend.FistZ.FistZAbility>();fistX=Sword.GetComponent<LegendsAscend.FistX.FistXAbility>();fistC=Sword.GetComponent<LegendsAscend.FistC.FistCAbility>();
  powers=new Behaviour[]{Sword.GetComponent<LegendsAscend.SwordCharge.SwordChargeState>(),Sword.GetComponent<LegendsAscend.SwordThrow.SwordThrowAbility>(),Sword.GetComponent<LegendsAscend.SwordFlash.SwordFlashAbility>(),Sword.GetComponent<LegendsAscend.SkillV.SkillVAbility>(),Sword.GetComponent<LegendsAscend.Vfx.Ascension.AscensionTransformation>()};
  if(!fists||!dragon||!dragon.Initialize()){Notice="Faltan componentes de estilos";yield break;}
  Sword.Invocation.AllowManualInput=true;
  if(Camera){oldCameraCapture=Camera.lockCursorOnPlay;Camera.lockCursorOnPlay=false;}
  Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
  targetPositions=new Vector3[Targets.Length];targetRotations=new Quaternion[Targets.Length];
  for(int i=0;i<Targets.Length;i++){targetPositions[i]=Targets[i].transform.position;targetRotations[i]=Targets[i].transform.rotation;Targets[i].Health.MinimumHealth=1;}
  if(!GetComponent<Mundo.MundoAudio>() && Sword.Body)
   gameObject.AddComponent<Mundo.MundoAudio>().Configure(null, Sword.Body);
  ready=true;Configure(0,0);TryMode(1);
 }
 bool Busy=>!ready||(fistC&&fistC.Active)||Sword.IsAttacking||dragon.IsAttacking||fists.IsAttacking||Sword.Invocation.IsInvoking||Sword.Invocation.ExternalLock;
 public bool Configure(int combat,int power){
  if(Busy)return false;
  combat=Mathf.Clamp(combat,0,1);power=Mathf.Clamp(power,0,1);
  if(!fists.UseSettings(Resources.Load<FistComboSettings>(combat==0?FistComboSettings.ResourcePath:FistComboSettings.LightningResourcePath)))return false;
  if(!dragon.TrySetEquipped(Mode==2&&power==1))return false;
  CombatStyle=combat;PowerStyle=power;
  Sword.Invocation.Modes.DragonBasics=power==1;
  ApplyPermissions();return true;
 }
 void ApplyPermissions(){
  if(fistZ)fistZ.enabled=CombatStyle==1;
  if(fistX)fistX.enabled=CombatStyle==1;
  if(fistC)fistC.enabled=CombatStyle==1;
  // Ambos relojes siguen corriendo. La espada equipada determina quién puede ejecutar Z/X/C.
  if(powers!=null)foreach(var p in powers)if(p)p.enabled=PowerStyle==1 && (!(p is LegendsAscend.Vfx.Ascension.AscensionTransformation)||Mode==2);
 }
 public bool TryMode(int mode){
  if(!ready||MenuOpen||!Sword.Invocation.Modes)return false;
  Notice="";
  return Sword.Invocation.Modes.Request(mode);
 }
 void Update(){
  if(!ready)return;var kb=Keyboard.current;if(kb==null)return;
  if(kb.escapeKey.wasPressedThisFrame){if(MenuOpen)CloseMenu();else OpenMenu();return;}
 }
 void LateUpdate(){
  if(!ready||MenuOpen)return;
  var transformPower=powers[powers.Length-1];
  if(transformPower)transformPower.enabled=PowerStyle==1&&Mode==2;
 }
 public bool OpenMenu(){
  if(MenuOpen||Busy){Notice="Termina el ataque antes de cambiar de estilo.";return false;}
  MenuOpen=true;pendingCombat=CombatStyle;pendingPower=PowerStyle;oldTime=Time.timeScale;Time.timeScale=0;
  pausedActions.Clear();InputSystem.ListEnabledActions(pausedActions);foreach(var a in pausedActions)a.Disable();
  if(Camera)Camera.inputEnabled=false;oldCursor=Cursor.lockState;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;return true;
 }
 public void CloseMenu(){
  if(!MenuOpen)return;
  foreach(var a in pausedActions)a.Enable();pausedActions.Clear();Time.timeScale=oldTime;MenuOpen=false;
  if(Camera)Camera.inputEnabled=true;Cursor.lockState=oldCursor;Cursor.visible=oldCursor!=CursorLockMode.Locked;
  Configure(pendingCombat,pendingPower);
 }
 public void SelectCombat(int style){if(MenuOpen)pendingCombat=Mathf.Clamp(style,0,1);}
 public void SelectPower(int style){if(MenuOpen)pendingPower=Mathf.Clamp(style,0,1);}
 public bool ResetTargets(){
  if(!ready||Busy)return false;
  for(int i=0;i<Targets.Length;i++){
   var r=Targets[i];if(r.Locked)return false;
  }
  for(int i=0;i<Targets.Length;i++){
   var r=Targets[i];r.Body.enabled=false;r.transform.SetPositionAndRotation(targetPositions[i],targetRotations[i]);r.Body.enabled=true;r.Health.RestoreFull();
  }
  Physics.SyncTransforms();return true;
 }
 void OnDisable(){if(MenuOpen)CloseMenu();if(Camera)Camera.lockCursorOnPlay=oldCameraCapture;if(Sword&&Sword.Invocation)Sword.Invocation.AllowManualInput=true;}
 void OnGUI(){
  if(!ready)return;
  GUI.skin.label.fontSize=17;GUI.skin.button.fontSize=17;
  if(!MenuOpen){GUI.Box(new Rect(18,18,480,86),"Estilos de combate");GUI.Label(new Rect(32,45,460,28),"1 · Combate "+(CombatStyle==0?"Básico":"Rayo")+"     2 · Poder "+(PowerStyle==0?"Básico":"Dragón"));GUI.Label(new Rect(32,72,460,28),"Activo: "+(Mode==1?"combate":"poder")+"     Esc · cambiar estilos");return;}
  float x=(Screen.width-620)/2f,y=(Screen.height-380)/2f;
  GUI.Box(new Rect(x,y,620,380),"");GUI.Label(new Rect(x+26,y+22,560,30),"ESTILOS DE COMBATE · PRUEBAS");
  GUI.Label(new Rect(x+26,y+68,560,25),"Combate · tecla 1");
  if(GUI.Button(new Rect(x+26,y+102,270,44),(pendingCombat==0?"✓ ":"")+"Básico · puños"))SelectCombat(0);
  if(GUI.Button(new Rect(x+316,y+102,278,44),(pendingCombat==1?"✓ ":"")+"Rayo · puños + Z X C"))SelectCombat(1);
  GUI.Label(new Rect(x+26,y+164,560,25),"Poder · tecla 2");
  if(GUI.Button(new Rect(x+26,y+198,270,44),(pendingPower==0?"✓ ":"")+"Básico · espada gris"))SelectPower(0);
  if(GUI.Button(new Rect(x+316,y+198,278,44),(pendingPower==1?"✓ ":"")+"Dragón"))SelectPower(1);
  GUI.Label(new Rect(x+26,y+254,560,28),"Selección libre de prueba. No cambia tu partida guardada.");
  if(GUI.Button(new Rect(x+26,y+308,270,44),"Recolocar enemigos"))Notice=ResetTargets()?"Enemigos listos.":"Espera su recuperación.";
  if(GUI.Button(new Rect(x+316,y+308,278,44),"Volver a practicar · Esc"))CloseMenu();
  if(!string.IsNullOrEmpty(Notice))GUI.Label(new Rect(x+26,y+280,560,25),Notice);
 }
}
}
