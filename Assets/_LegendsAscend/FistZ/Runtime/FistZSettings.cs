using UnityEngine;

namespace LegendsAscend.FistZ
{
    // Z sin espada (puño), 04-12-2026. Todos los valores son PROVISIONALES (balance pendiente de aprobación).
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Fist Z Settings")]
    public sealed class FistZSettings : ScriptableObject
    {
        public const string ResourcePath = "FistZ/FistZSettings";

        public string Binding = "<Keyboard>/z";
        [Tooltip("Pose de preparación (Male Action Pose retargeteada).")]
        public AnimationClip PoseClip;
        [Tooltip("Puñetazo (Punching retargeteado).")]
        public AnimationClip PunchClip;

        [Header("Puntería fácil")]
        [Tooltip("Alcance máximo (m) desde el jugador.")]
        [Min(2f)] public float MaxRange = 16f;
        [Tooltip("Ángulo máximo (grados) entre el centro de la cámara y el enemigo.")]
        [Range(5f, 90f)] public float AimAngle = 40f;
        [Tooltip("Peso de la distancia frente al ángulo al elegir objetivo (grados por metro).")]
        [Min(0f)] public float DistanceWeight = 1.5f;
        public LayerMask HitMask = ~0;

        [Header("Tiempos (s)")]
        [Tooltip("Pose de preparación antes de desaparecer.")]
        [Min(0f)] public float WindupTime = .1f;
        [Min(0f)] public float PoseBlendIn = .06f;
        [Tooltip("Tiempo oculto en cada teletransporte (ida y vuelta).")]
        [Min(0f)] public float VanishTime = .07f;
        [Tooltip("Velocidad de reproducción del puñetazo (1 = original).")]
        [Range(.5f, 4f)] public float PunchSpeed = 1.8f;
        [Tooltip("Tiempo del clip del puñetazo en que el puño llega (fotograma 5 de 19).")]
        [Min(0f)] public float PunchImpactTime = .133f;
        [Min(0f)] public float PunchCrossfade = .05f;
        [Tooltip("Pausa de la pose en el impacto.")]
        [Range(0f, .2f)] public float HitStop = .06f;
        [Tooltip("Tiempo real tras el impacto antes de volver.")]
        [Min(0f)] public float ReturnDelay = .1f;
        [Tooltip("Tras reaparecer, tiempo bloqueado hasta devolver el control. 0 = control inmediato (la pose de vuelta es libre).")]
        [Min(0f)] public float RecoverTime = 0f;
        [Min(.01f)] public float BlendOut = .2f;
        [Min(0f)] public float Cooldown = 3f;
        [Tooltip("Seguridad: si algo se queda a medias, se restaura todo pasado este tiempo.")]
        [Min(.5f)] public float StateTimeout = 3f;

        [Header("Llegada")]
        [Tooltip("Hueco (m) entre la cápsula del jugador y la del enemigo al aparecer detrás de él.")]
        [Min(0f)] public float ArriveGap = .3f;

        [Header("Golpe")]
        [Min(0f)] public float Damage = 18f;
        [Min(.1f)] public float HitRadius = .9f;
        [Min(0f)] public float HitForward = .8f;

        [Header("Enemigo lanzado hacia el jugador")]
        // El golpe usa la secuencia de lanzamiento del enemigo (vuelo + recuperación de su CombatReaction): su distancia y
        // ritmo están en los ajustes de reacción del enemigo (LaunchForces → ataque «Fist.Z», FlyDuration, RecoverDuration).
        // 10-12-2026 (usuario): el enemigo SIEMPRE vuela hasta donde estaba el jugador y se para delante de él, al alcance
        // del clic o de otra habilidad; el jugador reaparece en su sitio mirándolo llegar. La distancia del vuelo se calcula
        // en cada golpe (CombatReaction.RetargetLaunch); el valor de LaunchForces «Fist.Z» solo queda como respaldo.
        [Tooltip("Hueco (m) entre la cápsula del jugador y la del enemigo cuando este termina de llegar (al alcance de los puños).")]
        [Min(0f)] public float LandGap = .45f;
        [Tooltip("Vuelo mínimo (m) aunque el enemigo estuviera ya cerca.")]
        [Min(0f)] public float MinLaunch = .5f;
        [Tooltip("Tope de velocidad (m/s) del vuelo de este golpe, para que el tope común del enemigo no lo deje a medio camino.")]
        [Min(1f)] public float LaunchMaxSpeed = 40f;
        [Tooltip("Segundos que el enemigo sigue «regalado» (sin actuar) después de levantarse del lanzamiento.")]
        [Min(0f)] public float StunAfterLanding = 2f;

        [Header("Vuelta: mini pose libre y R en búfer")]
        [Tooltip("Al reaparecer se muestra la pose de acción este tiempo (s) con el control ya devuelto; cualquier tecla o clic la corta.")]
        [Min(0f)] public float ReturnPoseHold = .28f;
        [Tooltip("Fundido (s) del puñetazo a la pose de vuelta.")]
        [Min(0f)] public float ReturnPoseCrossfade = .06f;
        [Tooltip("Fundido (s) de salida cuando una entrada corta la pose de vuelta.")]
        [Min(.01f)] public float CancelBlend = .07f;
        [Tooltip("R pulsada durante la habilidad (cuando la invocación está bloqueada) se guarda y la espada se invoca al devolver el control.")]
        public bool BufferInvoke = true;

        [Header("Sin lanzamiento configurado (respaldo)")]
        [Tooltip("Si el enemigo no tiene lanzamiento para «Fist.Z»: viaje hacia el origen con CombatReaction.CarryAlong (s).")]
        [Min(0f)] public float PullDuration = .55f;
        [Tooltip("Recorrido máximo (m) del enemigo hacia el jugador en el respaldo.")]
        [Min(0f)] public float MaxPull = 12f;
        [Tooltip("Segundos que el enemigo queda «regalado» (sin actuar) tras el golpe en el respaldo.")]
        [Min(0f)] public float StunTime = 2.5f;

        [Header("Cámara")]
        [Tooltip("Seguimiento de la cámara durante la habilidad (más bajo = la cámara casi no viaja en la ida y vuelta). 0 = no tocar.")]
        [Min(0f)] public float CameraFollowSharpness = 3f;
    }
}
