using UnityEngine;

namespace LegendsAscend.Combat
{
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Combat Style")]
    public sealed class CombatStyleDefinition : ScriptableObject
    {
        public string DisplayName = "Fists";
        public AttackDefinition[] LightAttacks = new AttackDefinition[3];
        public AttackDefinition HeavyAttack;
        public bool IsValid => LightAttacks != null && LightAttacks.Length == 3 &&
            LightAttacks[0] != null && LightAttacks[1] != null && LightAttacks[2] != null && HeavyAttack != null;
    }
}
