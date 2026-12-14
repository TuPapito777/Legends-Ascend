using UnityEngine;
namespace LegendsAscend.Enemies {
/// <summary>
/// Aviso visual breve sobre la cabeza de una criatura ("!" grito, "!!" emboscada). Solo presentación: un TextMesh
/// reutilizado por criatura que mira a la cámara y se desvanece. Provisional hasta tener VFX/sonido definitivos.
/// </summary>
public sealed class ForestAlertMark:MonoBehaviour {
 TextMesh text;float until,start;Color color;Camera cam;static Font font;
 public static void Show(Transform owner,string label,Color c,float seconds=.9f){
  if(!owner)return;
  var mark=owner.GetComponentInChildren<ForestAlertMark>(true);
  if(!mark){
   var go=new GameObject("AlertMark");go.transform.SetParent(owner,false);
   go.transform.localPosition=Vector3.up*(2.4f/Mathf.Max(.1f,owner.lossyScale.y));
   mark=go.AddComponent<ForestAlertMark>();
   mark.text=go.AddComponent<TextMesh>();
   if(!font)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   mark.text.font=font;go.GetComponent<MeshRenderer>().sharedMaterial=font?font.material:null;
   mark.text.anchor=TextAnchor.MiddleCenter;mark.text.alignment=TextAlignment.Center;mark.text.fontSize=64;mark.text.characterSize=.06f;mark.text.fontStyle=FontStyle.Bold;
  }
  mark.gameObject.SetActive(true);mark.text.text=label;mark.color=c;mark.text.color=c;mark.start=Time.time;mark.until=Time.time+seconds;
 }
 void LateUpdate(){
  if(Time.time>=until){gameObject.SetActive(false);return;}
  if(!cam || !cam.isActiveAndEnabled)cam=Camera.main;   // cacheada (revisión Codex)
  if(cam)transform.rotation=Quaternion.LookRotation(transform.position-cam.transform.position);
  float u=(Time.time-start)/Mathf.Max(.01f,until-start);
  transform.localScale=Vector3.one*(1f+.35f*Mathf.Sin(Mathf.Min(1f,u*4f)*Mathf.PI));
  var c=color;c.a=1f-Mathf.Clamp01((u-.6f)/.4f);text.color=c;
 }
}
}
