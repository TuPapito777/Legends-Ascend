using UnityEngine;
namespace LegendsAscend.Combat {
[CreateAssetMenu(menuName="Legends Ascend/Combat/Impact Presentation")]
public sealed class CombatImpactSettings:ScriptableObject {
public LegendsAscend.Vfx.VfxEffect Normal,Critical,Wave;
public Material BoltMaterial,RockMaterial;
[Header("Presentación provisional y acotada")]
[Range(1,12)]public int Slots=6;
[Range(4,24)]public int Rocks=16;
public float NormalSeconds=.12f,CriticalSeconds=.24f,WaveRadius=2.2f;
[ColorUsage(true,true)]public Color Violet=new Color(1.1f,.08f,2.8f,1);
}
}