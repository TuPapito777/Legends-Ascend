using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Enemies
{
    /// <summary>
    /// Presentación de una bestia del Capítulo 1 (lobo o dragón) que combate con la lógica de ForestCreature
    /// (cerebro, motor, combo, vida y reacciones intactos). Solo LEE su estado y elige el estado del Animator del modelo
    /// de la bestia: Idle/Walk/Run por velocidad, Attack1–3 según el golpe del combo, Hit al recibir daño, Death al morir
    /// y un rugido al detectar al jugador. No mueve la raíz ni toca daño, tiempos ni física (04-12-2026, Nivel1_Volcan).
    /// 05-12-2026 (fluidez): histéresis Idle/Walk/Run; velocidad del clip ajustada a la velocidad real (sin patinar);
    /// paso↔carrera conservando la fase de la zancada; ataques ajustados para que el impacto del clip caiga en la ventana
    /// de daño del combo (y el primero use la anticipación como preparación); Hit se reinicia en cada golpe.
    /// Sin motor (escena de prueba) mide la velocidad por el desplazamiento de su transform.
    /// Estados del controller Cap1_Bestia_Prueba / Cap1_Dragon_Prueba; los que falten caen en Idle.
    /// </summary>
    [DefaultExecutionOrder(50)] // después del cerebro/combo/motor: lee el golpe y la velocidad de este mismo cuadro
    public sealed class BeastEnemyVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private ForestCreatureMotor motor;
        [SerializeField] private ForestCreatureCombo combo;
        [SerializeField] private ForestCreatureBrain brain;
        [SerializeField] private Health health;
        [SerializeField] private CombatReaction reaction;
        [Tooltip("Estado del rugido al detectar al jugador (el dragón no tiene Roar: usar Leap).")]
        [SerializeField] private string roarState = "Roar";
        [Min(0f)] [SerializeField] private float roarSeconds = 1.2f;
        [Tooltip("Velocidad (m/s) a partir de la que anda / corre; se sale con histéresis (×exitRatio).")]
        [Min(0f)] [SerializeField] private float walkSpeed = 0.15f;
        [Min(0f)] [SerializeField] private float runSpeed = 3.2f;
        [Range(0.3f, 0.95f)] [SerializeField] private float exitRatio = 0.7f;
        [Tooltip("Velocidad de suelo propia de los clips Walk/Run (m/s, medida en los clips). 0 = no ajustar.")]
        [Min(0f)] [SerializeField] private float walkClipSpeed = 0f;
        [Min(0f)] [SerializeField] private float runClipSpeed = 0f;
        [Tooltip("Límites del ajuste de velocidad de locomoción del Animator.")]
        [SerializeField] private Vector2 strideSpeedRange = new Vector2(0.75f, 1.45f);
        [Tooltip("Instante normalizado del impacto en Attack1–3 (medido en los clips).")]
        [SerializeField] private float[] attackImpact = { 0.5f, 0.5f, 0.5f };
        [SerializeField] private Vector2 attackSpeedRange = new Vector2(0.3f, 3f);
        [Min(0f)] [SerializeField] private float hitSeconds = 0.4f;
        [Min(0f)] [SerializeField] private float crossFade = 0.15f;
        [Min(0f)] [SerializeField] private float locomotionFade = 0.25f;
        [Tooltip("Cuerpo de la criatura base que se oculta (su Animator sigue moviendo las garras del combo).")]
        [SerializeField] private Renderer[] hiddenBody = new Renderer[0];

        private string state;
        private float hitUntil, roarUntil, lastHealth, actionUntil;
        private bool dead, wasEngaged, anticipated;
        private int attackHit; private float attackClock;
        private Vector3 lastPos; private float measuredSpeed;
        private string action;
        private static readonly string[] AttackStates = { "Attack1", "Attack2", "Attack3" };

        public string CurrentState => state;
        public float AnimatorSpeed => animator ? animator.speed : 0f;
        public float GroundSpeed => measuredSpeed;

        private void Awake()
        {
            // forceRenderingOff no se guarda en la escena: se aplica al arrancar.
            foreach (var r in hiddenBody) if (r) r.forceRenderingOff = true;
            lastPos = transform.position;
        }

        private void OnEnable()
        {
            // al reactivar, el Animator vuelve a su estado inicial: pedir de nuevo el estado y reiniciar relojes
            state = null; hitUntil = roarUntil = actionUntil = 0f; attackHit = 0; anticipated = false; action = null;
            lastPos = transform.position; measuredSpeed = 0f; wasEngaged = false;
            dead = health && !health.IsAlive;
            if (animator && !dead) animator.speed = 1f; // pudo quedar congelado (Death) si revivió estando desactivada
            if (!health) return;
            health.Changed += OnChanged;
            health.Died += OnDied;
            lastHealth = health.CurrentHealth;
        }

        private void OnDisable()
        {
            if (!health) return;
            health.Changed -= OnChanged;
            health.Died -= OnDied;
        }

        /// <summary>Acción puntual (escena de prueba): reproduce el estado durante «seconds».</summary>
        public void PlayAction(string stateName, float seconds) { action = stateName; actionUntil = Time.time + seconds; state = null; }

        private void OnChanged(Health h)
        {
            if (h.CurrentHealth < lastHealth - 0.01f && h.IsAlive) { hitUntil = Time.time + hitSeconds; ForceRestart("Hit"); }
            lastHealth = h.CurrentHealth;
        }

        private static readonly int DeathHash = Animator.StringToHash("Death");

        /// <summary>
        /// Muerta: mantiene la última pose de Death. Los controllers de prueba vuelven de Death a Idle por tiempo de salida
        /// (la bestia «se levantaba» al acabar el clip); se congela el Animator al final del clip, sin tocar el controller.
        /// </summary>
        private void HoldDeath()
        {
            if (!animator || !animator.isActiveAndEnabled || !animator.HasState(0, DeathHash)) return;
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            if (cur.shortNameHash != DeathHash)
            {
                // entrando en Death (el fundido pedido en OnDied arranca en la siguiente evaluación del Animator)
                if (Time.time - diedAt < 0.2f || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == DeathHash)) return;
                // fuera de Death estando muerta (reactivada, o salió por tiempo de salida): directamente la pose final
                animator.speed = 1f; animator.Play(DeathHash, 0, 0.99f); state = "Death";
                return;
            }
            if (!animator.IsInTransition(0) && cur.normalizedTime >= 0.99f) animator.speed = 0f;
        }

        private float diedAt = -10f;

        private void OnDied(Health h) { dead = true; diedAt = Time.time; if (animator) animator.speed = 1f; Play("Death"); }

        private void Update()
        {
            if (dead && health && health.IsAlive) { dead = false; state = null; if (animator) animator.speed = 1f; } // revivió (RestoreFull)
            if (dead) { HoldDeath(); return; }
            if (!animator) return;
            float dt = Time.deltaTime;
            Vector3 v = motor ? motor.Velocity : (dt > 0f ? (transform.position - lastPos) / dt : Vector3.zero);
            lastPos = transform.position;
            float speed = Vector3.ProjectOnPlane(v, Vector3.up).magnitude;
            measuredSpeed = Mathf.Lerp(measuredSpeed, speed, 1f - Mathf.Exp(-dt / 0.1f));

            bool engaged = brain && brain.Engaged;
            if (engaged && !wasEngaged) roarUntil = Time.time + roarSeconds;
            wasEngaged = engaged;

            string next; float animSpeed = 1f;
            if (Time.time < hitUntil || (reaction && reaction.isActiveAndEnabled && reaction.Locked)) next = "Hit";
            else if (combo && combo.IsAttacking) { next = AttackStates[Mathf.Clamp(combo.CurrentHit, 1, 3) - 1]; animSpeed = AttackSpeed(dt); }
            else if (action != null && Time.time < actionUntil) next = action;
            else if (Time.time < roarUntil) next = roarState;
            else
            {
                attackHit = 0; anticipated = false; action = null;
                bool walking = state == "Walk" || state == "Run", running = state == "Run";
                if (running ? measuredSpeed > runSpeed * exitRatio : measuredSpeed > runSpeed) next = "Run";
                else if (walking ? measuredSpeed > walkSpeed * exitRatio : measuredSpeed > walkSpeed) next = "Walk";
                else next = "Idle";
                float clip = next == "Run" ? runClipSpeed : next == "Walk" ? walkClipSpeed : 0f;
                if (clip > 0f) animSpeed = Mathf.Clamp(measuredSpeed / clip, strideSpeedRange.x, strideSpeedRange.y);
            }
            Play(next);
            animator.speed = Mathf.Lerp(animator.speed, animSpeed, 1f - Mathf.Exp(-dt / 0.08f));
        }

        /// <summary>
        /// Velocidad del Animator durante el combo: el impacto del clip llega al empezar la ventana de daño (ContactStart)
        /// y el clip termina cuando el combo encadena (ChainAt). Tiempos del combo en «tiempo de clip» / PlaybackSpeed.
        /// </summary>
        private float AttackSpeed(float dt)
        {
            var set = combo ? combo.Settings : null;
            int hit = Mathf.Clamp(combo.CurrentHit, 1, 3);
            if (combo.IsAnticipating) { if (!anticipated) { anticipated = true; attackHit = 1; attackClock = 0f; } }
            else if (hit != attackHit) { attackHit = hit; attackClock = 0f; }
            attackClock += dt;
            if (!set || set.ContactStart == null || set.ContactStart.Length < 3 || set.ChainAt == null || set.ChainAt.Length < 3) return 1f;
            float ps = Mathf.Max(0.1f, set.PlaybackSpeed);
            int i = hit - 1;
            float preImpact = set.ContactStart[i] / ps + (i == 0 && anticipated ? set.Telegraph : 0f);
            float total = set.ChainAt[i] / ps + (i == 0 && anticipated ? set.Telegraph : 0f);
            float clipLen = ClipLength(AttackStates[hit - 1]);
            float impact = i < attackImpact.Length ? Mathf.Clamp(attackImpact[i], 0.05f, 0.95f) : 0.5f;
            float sp = attackClock < preImpact
                ? impact * clipLen / Mathf.Max(0.05f, preImpact)
                : (1f - impact) * clipLen / Mathf.Max(0.05f, total - preImpact);
            return Mathf.Clamp(sp, attackSpeedRange.x, attackSpeedRange.y);
        }

        private readonly System.Collections.Generic.Dictionary<string, float> clipLengths = new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>Duración a velocidad 1 del clip del estado (por nombre; el override del dragón cambia los clips).</summary>
        private float ClipLength(string stateName)
        {
            if (clipLengths.TryGetValue(stateName, out float l)) return l;
            l = 1f;
            var rac = animator.runtimeAnimatorController;
            if (rac)
            {
                if (rac is AnimatorOverrideController oc)
                {
                    var list = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
                    oc.GetOverrides(list);
                    foreach (var kv in list) if (kv.Key && kv.Key.name == stateName) { l = (kv.Value ? kv.Value : kv.Key).length; clipLengths[stateName] = l; return l; }
                }
                foreach (var c in rac.animationClips) if (c && c.name == stateName) { l = c.length; break; }
            }
            clipLengths[stateName] = l;
            return l;
        }

        private void ForceRestart(string next)
        {
            if (!animator) return;
            int hash = Animator.StringToHash(next);
            if (!animator.HasState(0, hash)) return;
            animator.CrossFadeInFixedTime(hash, 0.06f, 0, 0f);
            state = next;
        }

        private void Play(string next)
        {
            if (next == state) return;
            int hash = Animator.StringToHash(next);
            if (!animator.HasState(0, hash))
            {
                if (state == "Idle") { state = next; return; }
                hash = Animator.StringToHash("Idle");
            }
            bool loco = (state == "Walk" || state == "Run") && (next == "Walk" || next == "Run");
            if (loco)
            {
                // misma fase de zancada al pasar de paso a carrera (y al revés): los pies no se cruzan ni saltan
                var cur = animator.GetCurrentAnimatorStateInfo(0);
                float phase = cur.normalizedTime - Mathf.Floor(cur.normalizedTime);
                animator.CrossFade(hash, locomotionFade / Mathf.Max(0.05f, cur.length), 0, phase);
            }
            else if (next == "Attack1" && state != null && state.StartsWith("Attack"))
                animator.CrossFadeInFixedTime(hash, crossFade, 0, 0f);
            else
                animator.CrossFadeInFixedTime(hash, next == "Idle" || next == "Walk" || next == "Run" ? locomotionFade : crossFade, 0);
            state = next;
        }
    }
}
