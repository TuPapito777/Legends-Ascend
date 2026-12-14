using System;
using UnityEngine;
namespace LegendsAscend.Combat.Powers.Dragon {
[CreateAssetMenu(menuName="Legends Ascend/Combat/Dragon Basics")]
public sealed class DragonBasicSettings:ScriptableObject {
 public const string ResourcePath="DragonBasics/Settings";
 [Serializable] public sealed class Blow {
  public AnimationClip Clip;
  public float Start,Impact,End;
  public float Damage=16;
  // 10-12-2026 (usuario, Claude): avance «según lo que pisa». Cadera de la fuente por fotograma (30 fps, TIEMPO
  // ABSOLUTO del clip, unidades del rig): adelante y derecha. El clip va en el sitio y el CharacterController sigue
  // esta curva, así los pies apoyados no patinan. Vacío = golpe en el sitio.
  public float[] TravelForward=new float[0],TravelSide=new float[0];
 }
 public Blow[] Blows;
 [Tooltip("Provisional presentation blend seconds.")] public float BlendIn=.07f,BlendOut=.18f,ChainBlend=.06f;
 public float Radius=1.25f,Forward=.8f,Height=.9f;
 [Header("Avance y arrastre (provisional)")]
 [Tooltip("Altura de cadera del rig de los clips (unidades del rig) para escalar el avance al personaje.")] public float SourceHipsHeight=.553f;
 [Tooltip("Tras conectar, el enemigo acompaña el avance del atacante (como el básico de espada con CarryTarget).")] public bool CarryTarget=true;
 [Tooltip("Distancia mínima (m) al receptor que no se puede arrastrar (lanzado/derribado): el avance se frena ahí.")] public float HookedMinGap=1.1f;
 public bool Valid {
  get {if(Blows==null||Blows.Length==0)return false;
   foreach(var b in Blows)if(b==null||!b.Clip||b.Start<0||b.Impact<=b.Start||b.End<=b.Impact||b.End>b.Clip.length+.001f)return false;
   return true;}
 }
}
}
