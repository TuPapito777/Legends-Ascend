using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif
namespace LegendsAscend.Vfx.Locomotion {
// Entire test input/UI compiled out of player builds. No gameplay binding or buff rules.
public sealed class AuraTestPanel : MonoBehaviour {
 public AuraController target;public LocomotionVfx locomotion;
#if UNITY_EDITOR
 public bool showPanel=false;
 bool attack,speed,defense;float charge;
 void Update(){if(!Application.isPlaying||!target)return;var k=Keyboard.current;if(k==null)return;
  if(k.f10Key.wasPressedThisFrame)showPanel=!showPanel;
  if(k.f5Key.wasPressedThisFrame)ToggleAttack();if(k.f6Key.wasPressedThisFrame)ToggleSpeed();if(k.f7Key.wasPressedThisFrame)ToggleDefense();if(k.f8Key.wasPressedThisFrame){charge=charge>0?0:1;target.SetCharge(charge);}if(k.f9Key.wasPressedThisFrame)target.PlayDamage(1,target.transform.position+Vector3.up);
 }
 void ToggleAttack(){attack=!attack;target.SetAura(AuraType.Attack,attack);}
 void ToggleSpeed(){speed=!speed;if(locomotion)locomotion.SpeedBuffActive=speed;else target.SetAura(AuraType.Speed,speed);}
 void ToggleDefense(){defense=!defense;target.SetAura(AuraType.Defense,defense);}
 void OnGUI(){if(!showPanel||!Application.isPlaying||!target)return;GUILayout.BeginArea(new Rect(12,160,210,205),GUI.skin.box);GUILayout.Label("VFX visual test (Editor)");if(GUILayout.Button("F5 Attack"))ToggleAttack();if(GUILayout.Button("F6 Speed"))ToggleSpeed();if(GUILayout.Button("F7 Defense"))ToggleDefense();GUILayout.Label("F8 Charge");float v=GUILayout.HorizontalSlider(charge,0,1);if(v!=charge){charge=v;target.SetCharge(v);}if(GUILayout.Button("F9 Damage"))target.PlayDamage(1,target.transform.position+Vector3.up);GUILayout.EndArea();}
 void OnDisable(){if(locomotion)locomotion.SpeedBuffActive=false;if(target){target.SetAura(AuraType.Attack,false);target.SetAura(AuraType.Speed,false);target.SetAura(AuraType.Defense,false);target.SetCharge(0);}}
#endif
}}
