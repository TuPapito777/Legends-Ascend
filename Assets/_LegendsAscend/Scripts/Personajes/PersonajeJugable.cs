using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Testing;
using UnityEngine;

namespace LegendsAscend.Personajes
{
    /// <summary>
    /// Marca la raíz de un personaje jugable (11-12-2026, petición del usuario: «2 personajes como en GTA 6»: Ren y Zoe).
    /// Los dos viven a la vez en el mundo; solo uno recibe la entrada. Al soltar el control se apagan los componentes de la
    /// raíz que leen teclado/ratón o mueven al personaje, y el Animator pasa a Idle; vida y reacción a golpes siguen activas.
    /// Aplica el perfil de Zoe al iniciar. Al recuperar el control se reactivan los componentes suspendidos.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PersonajeJugable : MonoBehaviour
    {
        static readonly List<PersonajeJugable> all = new List<PersonajeJugable>();
        public static IReadOnlyList<PersonajeJugable> Todos => all;
        /// <summary>Personaje que el jugador controla ahora (null si no hay ninguno registrado).</summary>
        public static PersonajeJugable Activo { get; private set; }
        public static event System.Action<PersonajeJugable> AlCambiar;

        [Tooltip("Nombre que muestra la rueda de cambio.")]
        public string Nombre = "Ren";
        [Tooltip("Color del rótulo en la rueda.")]
        public Color Color = new Color(1f, 0.35f, 0.25f);
        [Tooltip("El que empieza controlado al cargar la escena.")]
        public bool EmpiezaActivo;

        public Health Health { get; private set; }
        public Animator Animator { get; private set; }
        public bool Controlado { get; private set; } = true;

        readonly List<Behaviour> apagados = new List<Behaviour>();
        // Escala del FBX ChicaRubia_V1 de una unidad. En Idle queda al 97 % de Ren.
        public const float EscalaZoe = .985f;

        public static void ConfigurarZoe(ProtagonistaTestLocomotion motor, Animator visual, Characters.BustSpring spring)
        {
            if (motor)
            {
                motor.enableAirJump = false;
                motor.maxAirJumps = 0;
                motor.maxJumpsPerSequence = 1;
                motor.StaticLandingBlendSeconds = .15f;
                motor.enableWallRun = false;
            }
            if (visual && motor && visual.transform != motor.transform)
                visual.transform.localScale = Vector3.one * EscalaZoe;
            if (spring)
            {
                spring.Stiffness = 195f;
                spring.Damping = 16f;
                spring.Inertia = .48f;
                spring.MaxOffset = .012f;
                spring.Horizontal = .18f;
                spring.DegreesPerCm = 3.4f;
                spring.VerticalResponse = .24f;
            }
        }

        void Awake()
        {
            Health = GetComponentInChildren<Health>(true);
            Animator = GetComponentInChildren<Animator>(true);
            if (Nombre == "Zoe")
            {
                ConfigurarZoe(GetComponent<ProtagonistaTestLocomotion>(), Animator, GetComponent<Characters.BustSpring>());
                if (Animator && Health && GetComponent<ProtagonistaTestLocomotion>() && !GetComponent<ZoeMagic>())
                    gameObject.AddComponent<ZoeMagic>();
                if (GetComponent<ZoeMagic>() && !GetComponent<PhoenixFlight>()) gameObject.AddComponent<PhoenixFlight>();
            }
        }

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }

        void OnDisable()
        {
            all.Remove(this);
            if (Activo == this) Activo = null;
        }

        void Start()
        {
            if(Health && (Nombre=="Zoe"||Nombre=="Ren"))Progression.HeroResources.Install(gameObject,Nombre=="Zoe");
            // Sin selector en la escena, el primero que se marque activo (o el único) manda.
            if (Activo == null && (EmpiezaActivo || all.Count == 1)) Seleccionar(this);
            else if (Activo != this) SetControlled(false);
        }

        /// <summary>Pasa el control a <paramref name="nuevo"/> y se lo quita a los demás.</summary>
        public static void Seleccionar(PersonajeJugable nuevo)
        {
            if (!nuevo) return;
            foreach (var p in all) if (p != nuevo) p.SetControlled(false);
            nuevo.SetControlled(true);
            Activo = nuevo;
            AlCambiar?.Invoke(nuevo);
        }

        /// <summary>Protagonista principal de la escena: el activo, si no el que empieza activo (Ren), si no cualquiera sin
        /// marca. Para sistemas que antes buscaban «el» ProtagonistaTestLocomotion (historia, minimapa).</summary>
        public static Testing.ProtagonistaTestLocomotion Principal()
        {
            Testing.ProtagonistaTestLocomotion libre = null;
            foreach (var l in FindObjectsByType<Testing.ProtagonistaTestLocomotion>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var pj = l.GetComponent<PersonajeJugable>();
                if (pj && pj == Activo) return l;
                if (pj && pj.EmpiezaActivo && !Activo) return l;
                if (!pj && !libre) libre = l;
            }
            return libre ? libre : FindAnyObjectByType<Testing.ProtagonistaTestLocomotion>();
        }

        /// <summary>Transform del personaje activo, o null.</summary>
        public static Transform TransformActivo => Activo ? Activo.transform : null;

        public void SetControlled(bool value)
        {
            if (Controlado == value) return;
            Controlado = value;
            if (!value)
            {
                apagados.Clear();
                foreach (var b in GetComponentsInChildren<Behaviour>(false))
                {
                    if (!b.enabled || Mantener(b)) continue;
                    b.enabled = false;
                    apagados.Add(b);
                }
                Reposo();
            }
            else
            {
                foreach (var b in apagados) if (b) b.enabled = true;
                apagados.Clear();
            }
        }

        // Lo que sigue vivo en el personaje que espera: vida, reacción a golpes, animación y efectos de presentación pasivos.
        bool Mantener(Behaviour b) =>
            b == this || b is Animator || b is Health || b is CombatReaction || b is CombatImpactFeedback ||
            b is Characters.BustSpring || b is Light || b is AudioSource;

        void Reposo()
        {
            if (!Animator || !Animator.runtimeAnimatorController) return;
            foreach (var p in Animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float) Animator.SetFloat(p.nameHash, p.name.Contains("Playback") ? 1f : 0f);
                else if (p.type == AnimatorControllerParameterType.Bool) Animator.SetBool(p.nameHash, false);
                else if (p.type == AnimatorControllerParameterType.Trigger) Animator.ResetTrigger(p.nameHash);
            }
            int idle = Animator.StringToHash("Idle");
            if (Animator.HasState(0, idle)) Animator.CrossFadeInFixedTime(idle, 0.3f, 0);
        }
    }
}
