using UnityEngine;
namespace LegendsAscend.Enemies {
[CreateAssetMenu(menuName="Legends Ascend/Enemies/Forest Combo")]
public sealed class ForestComboSettings:ScriptableObject {
public RuntimeAnimatorController Controller;
[Header("Velocidad (provisional)")]
[Tooltip("Multiplica la velocidad de las 3 animaciones y de sus ventanas de impacto/encadenado (1 = Mixamo original).")]
[Min(.1f)] public float PlaybackSpeed=1.7f;
[Tooltip("Durante el primer zarpazo el enemigo avanza hasta esta distancia del objetivo (m) para que la garra alcance.")]
public float StepInDistance=.55f;
[Tooltip("Velocidad (m/s) de ese paso de entrada.")]
public float StepInSpeed=4.5f;
[Header("Grupo (provisional)")]
[Tooltip("Enemigos que pueden atacar a la vez al mismo objetivo (desde la anticipación). El resto espera turno en el anillo.")]
[Min(1)] public int MaxAttackersPerTarget=1;
[Tooltip("Distancia (m) a la que esperan turno los enemigos sin turno de ataque, rodeando al objetivo.")]
public float WaitRing=2.6f;
public AnimationClip[] Clips=new AnimationClip[3];
[Header("Provisional: calibrar contacto visual")]
public float[] ContactStart={.6f,.6f,1f}, ContactEnd={.78f,.78f,1.2f}, ChainAt={1.08f,1.08f,1.75f}, Damage={8,8,14};
[Header("Balance provisional: anticipación libre y ángulo de inicio")]
[Min(0)]public float Telegraph=.38f;
[Range(1,90)]public float FacingAngle=20;
public float Range=1.5f, ClawRadius=.55f, LastPush=5f, Cooldown=.8f, Blend=.08f;
[Header("Críticos (provisional, 05-12-2026)")]
[Tooltip("Probabilidad (0–1) de que cada zarpazo sea crítico. Un crítico no cambia el daño: hace que la víctima caiga y se levante (CombatReaction). 0 = nunca.")]
public float[] CriticalChance={0f,0f,0f};
[Header("Variantes de bestia (11-12-2026)")]
[Tooltip("Prefijo del nombre de ataque de cada zarpazo (+1..3). Las reacciones (LaunchForces) lo usan: «Yeti.Claw3» lanza al jugador.")]
public string AttackPrefix="Forest.Claw";
[Tooltip("El tercer zarpazo suelta la captura antes del impacto y no empuja: la reacción de la víctima lo lanza por los aires (LaunchForces de su ataque).")]
public bool LaunchOnLast=false;
}
}