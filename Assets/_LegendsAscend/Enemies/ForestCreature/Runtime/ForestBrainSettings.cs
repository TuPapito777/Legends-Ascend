using UnityEngine;
namespace LegendsAscend.Enemies {
[CreateAssetMenu(menuName="Legends Ascend/Enemies/Forest Brain")]
public sealed class ForestBrainSettings:ScriptableObject {
[Header("Parámetros provisionales")]
[Min(.1f)]public float Speed=4.2f,WalkSpeed=1.8f,Acceleration=12,Detection=24,AttackDistance=.82f,ReactionTime=.28f,Repath=.2f,Precision=.22f,BetweenCombos=18f;
[Tooltip("Si recibe daño fuera de la vista, investiga la posición del atacante.")] public bool AlertOnHit;
[Range(0,1)]public float Aggressiveness=.55f,Prediction=.1f;
[Min(0)] public float PunishWindow=1f,ReactionVariation=.07f;
public float TurnSpeed=240,Memory=2.5f,SearchSeconds=6,Gravity=25,MaxJumpDistance=5,MaxJumpHeight=2.5f,MaxWallHeight=4.2f;
[Header("Seguimiento (provisional)")]
[Tooltip("Al perseguir iguala la velocidad horizontal actual del objetivo (mínimo Speed, máximo MaxFollowSpeed).")]
public bool MatchTargetSpeed=true;
[Tooltip("Tope de esa velocidad (m/s). 8 = carrera del protagonista; evita igualar el dash.")]
[Min(.1f)]public float MaxFollowSpeed=8f;
[Tooltip("Al perseguir corre a la velocidad del objetivo x este factor (1,12 = un poco más rápido, para alcanzarlo). 1 = igual que antes. Provisional.")]
[Min(.1f)]public float FollowSpeedFactor=1f;
[Tooltip("Con turno de ataque, mientras espera el siguiente combo lo sigue pegado a esta distancia (m) en lugar de retroceder al anillo.")]
public bool FollowDuringCooldown=true;
[Min(.1f)]public float FollowDistance=1.2f;
[Header("Grupo y reacción a golpes (provisional, 26-11-2026)")]
[Tooltip("Con 2 o más criaturas sobre el mismo objetivo: cola de turnos, puestos repartidos alrededor y fintas. Desactivado = comportamiento anterior.")]
public bool Coordinate=true;
[Tooltip("Pausa (s) entre que termina un ataque del grupo y empieza el siguiente.")]
[Min(0)]public float TokenGap=.5f;
[Tooltip("Cada cuántos segundos (aprox.) una criatura en espera amaga acercándose.")]
[Min(.5f)]public float FeintEvery=4.5f;
[Tooltip("Probabilidad de retroceder tras recibir un golpe (sube con golpes seguidos).")]
[Range(0,1)]public float RetreatChance=.35f;
[Min(0)]public float RetreatSeconds=.55f,RetreatSpeed=4.5f;
[Tooltip("Si en este tiempo (s) con turno no consigue atacar, cede el turno al siguiente de la cola.")]
[Min(.5f)]public float QueueTimeout=4f;
[Header("Escuadra táctica (provisional, 28-11-2026)")]
[Tooltip("Roles de grupo: flanqueador (por la espalda, con prioridad de turno), interceptor (corta la huida) y lanzador de rocas.")]
public bool SquadTactics=true;
[Tooltip("Radio (m) del grito de alerta: al descubrir al objetivo avisa a los aliados cercanos.")]
[Min(0)]public float ShoutRadius=20f;
[Tooltip("Oído: si el objetivo corre/esquiva a más de HearSpeed m/s dentro de este radio, lo detecta sin verlo.")]
[Min(0)]public float HearRadius=9f,HearSpeed=5.5f;
[Tooltip("Probabilidad de emboscar (esconderse tras cobertura y saltar cuando se acerca) al ver al objetivo lejos y sin ser visto.")]
[Range(0,1)]public float AmbushChance=.45f;
[Tooltip("Distancia mínima (m) para preferir emboscar en vez de cargar; distancia a la que salta; espera máxima (s).")]
[Min(0)]public float AmbushMinDistance=11f,PounceDistance=6.5f,AmbushMaxWait=9f;
[Tooltip("Velocidad (x) durante el salto de la emboscada.")]
[Min(1)]public float PounceBoost=1.35f;
[Tooltip("Velocidad (m/s) del objetivo a partir de la cual un interceptor corta su huida; segundos de anticipación.")]
[Min(0)]public float InterceptSpeed=5f,InterceptLead=1.1f;
[Tooltip("Ventaja (s de cola) del enemigo situado en la espalda del objetivo para tomar el turno de ataque.")]
[Min(0)]public float BlindSpotPriority=3f;
[Tooltip("Probabilidad de esquivar de lado un ataque del objetivo cuando no tiene turno y está delante.")]
[Range(0,1)]public float EvadeChance=.4f;
[Tooltip("Multiplicador de agresividad cuando al objetivo le queda poca vida (< 35 %): menos espera entre ataques.")]
[Min(1)]public float LowHealthPressure=1.3f;
[Header("Arquetipo (provisional)")]
[Tooltip("Hondero: siempre actúa como lanzador (mantiene distancia y lanza rocas); no flanquea.")]
public bool PreferThrower;
[Tooltip("Distancia (m) a la que espera el lanzador, sumada al anillo de espera.")]
[Min(0)]public float ThrowerStandOff=3.5f;
[Header("Roca lanzada (provisional)")]
public bool Throws=true;
[Min(0)]public float ThrowMinDistance=4.5f,ThrowMaxDistance=18f,ThrowCooldown=5.5f,ThrowSquadGap=1.6f,ThrowTelegraph=.6f,ThrowFlight=.85f,ThrowDamage=10f,ThrowRadius=1.2f;
}
}