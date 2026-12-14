using UnityEngine;

namespace LegendsAscend.Combat
{
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Experimental Sword Skills")]
    public sealed class SwordSkillSettings : ScriptableObject
    {
        [Header("CombatLab provisional balance")]
        [Min(0.1f)] public float DragonCooldown = 8, PullCooldown = 6, DashCooldown = 6;
        [Min(0.05f)] public float CastSeconds = 0.35f;
        [Min(1)] public float ProjectileSpeed = 14, ProjectileRange = 18;
        [Min(0.1f)] public float TornadoSeconds = 3, TornadoRadius = 5, PullRadius = 6;
        [Min(0)] public float PullSpeed = 4, LiftHeight = 0.45f, StunSeconds = 0.65f;
        [Min(0.01f)] public float TickSeconds = 0.5f;
        [Min(0)] public float TickDamage = 8, CutDamage = 12;
        [Min(0.1f)] public float OffensiveDistance = 14, OffensiveSeconds = 0.5f;
        [Min(0.1f)] public float OffensiveHitRadius = 0.45f;
    }
}
