using System;
using UnityEngine;
namespace LegendsAscend.Vfx.Locomotion {
public enum LocoSurface { Neutral, Volcanic, Stone }
public sealed class SurfaceVfxResolver : MonoBehaviour {
 [Serializable] public struct Rule { public string materialContains,physicsMaterialContains,colliderTag; public LocoSurface surface; }
 public Rule[] rules={new Rule {materialContains="volcan",surface=LocoSurface.Volcanic},new Rule {materialContains="basalt",surface=LocoSurface.Volcanic},new Rule {materialContains="stone",surface=LocoSurface.Stone},new Rule {materialContains="rock",surface=LocoSurface.Stone}};
 struct Entry { public Collider collider; public LocoSurface surface; }
 readonly Entry[] cache=new Entry[4096]; int next;
 void Awake(){var colliders=FindObjectsByType<Collider>(FindObjectsInactive.Include);for(int i=0;i<colliders.Length;i++)Resolve(colliders[i]);}
 public void ClearCache() { Array.Clear(cache,0,cache.Length); next=0; }
 public LocoSurface Resolve(Collider collider) {
  if(!collider) return LocoSurface.Neutral;
  for(int i=0;i<cache.Length;i++) if(cache[i].collider==collider) return cache[i].surface;
  var renderer=collider.GetComponent<Renderer>(); if(!renderer) renderer=collider.GetComponentInParent<Renderer>();
  var mat=renderer?renderer.sharedMaterial:null; string name=mat?mat.name:"",phys=collider.sharedMaterial?collider.sharedMaterial.name:"";
  var result=LocoSurface.Neutral;
  if(rules!=null) for(int i=0;i<rules.Length;i++) { var r=rules[i]; if(Contains(name,r.materialContains)||Contains(phys,r.physicsMaterialContains)||(!string.IsNullOrEmpty(r.colliderTag)&&collider.tag==r.colliderTag)) { result=r.surface; break; } }
  cache[next]=new Entry {collider=collider,surface=result}; next=(next+1)%cache.Length; return result;
 }
 static bool Contains(string s,string token)=>!string.IsNullOrEmpty(token)&&s.IndexOf(token,StringComparison.OrdinalIgnoreCase)>=0;
 public Color ColorFor(LocoSurface s,LocoVfxProfile p)=>s==LocoSurface.Volcanic?p.volcanicDust:s==LocoSurface.Stone?p.stoneDust:p.neutralDust;
}}
