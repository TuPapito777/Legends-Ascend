using UnityEngine;
namespace LegendsAscend.Combat {
[CreateAssetMenu(menuName="Legends Ascend/Combat/Sword Contact Settings")]
public sealed class SwordContactSettings:ScriptableObject {
[Header("Valores provisionales para pruebas")]
// ImpactTimes en tiempo de clip, ~0,05 s antes de la pasada de la hoja (la reacción llega a su pico ~0,05 s después).
// Clips LongLeap medidos: pasadas a 0,30 / 0,23 / 0,325 s (el 3.º estaba en 0,45: reacción 0,17 s tarde).
public float[] Damage={16,20,26}, ImpactTimes={.23f,.18f,.28f};
public float Radius=1.25f, Forward=.8f, Height=.9f;
}
}