using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Presentation.SwordCombo
{
    // 03-12-2026 (usuario: «el personaje avanza un poco más del paso como si fuera un dash; haz el efecto de tipo
    // teletransporte o dash como en la habilidad C»). Los clips LongLeap tienen un arranque de 11–19 m/s durante ~0,1 s
    // en cada golpe. Este componente lo detecta por la velocidad REAL de la raíz (lo que movió el CharacterController,
    // ya limitado por colisiones, objetivo y bordes) y lo viste con el destello de la C (RefThunderFx.Blink):
    //  salida  -> copia de energía de la pose que se evapora donde estaba + chispas;
    //  recorrido -> el cuerpo es energía un instante (Overlay) y deja 1–2 copias tenues en el camino;
    //  llegada -> hilo brillante desde el origen, destello y chispas hacia delante.
    // Solo presentación: no mueve la raíz ni cambia tiempos, impactos, daño, avance ni colisiones. No actúa durante
    // las habilidades (modo externo del combo), que ya tienen su propio efecto.
    [DefaultExecutionOrder(10045), DisallowMultipleComponent]
    public sealed class SwordComboStepBlinkFx : MonoBehaviour
    {
        public SwordComboAttack Combo;
        [Tooltip("Velocidad horizontal (m/s) a partir de la cual el avance cuenta como dash. Provisional.")]
        [Min(1f)] public float StartSpeed = 7f;
        [Tooltip("Por debajo de esta velocidad (con el reloj del golpe en marcha) el dash termina. Provisional.")]
        [Min(0.1f)] public float EndSpeed = 3f;
        [Tooltip("Recorrido mínimo (m) para dibujar el hilo de llegada.")]
        [Min(0f)] public float MinBeamLength = 0.45f;
        [Range(0f, 3f)] public float Intensity = 1f;
        [Tooltip("Copias de energía que se dejan en el camino durante el dash (además de la de salida).")]
        [Range(0, 3)] public int TrailGhosts = 2;
        [Tooltip("Distancia (m) entre las copias del camino.")]
        [Min(0.1f)] public float TrailSpacing = 0.45f;
        [Tooltip("Tiempo (s) que la velocidad debe seguir baja para dar el dash por terminado: une los tramos de un mismo golpe.")]
        [Range(0f, .15f)] public float EndHold = .04f;

        RefEnergyBody energy;
        Vector3 lastPos, startPos, lastGhostPos, dir;
        float lastClipTime, slowFor; int lastAttack;
        bool burst, hadFrame; int trailLeft;

        public int Blinks { get; private set; }
        public bool InBurst => burst;

        void Awake()
        {
            if (!Combo) Combo = GetComponent<SwordComboAttack>();
            energy = RefEnergyBody.On(this);
        }

        void OnDisable() { burst = false; hadFrame = false; }

        static Vector3 Chest(Vector3 root) => root + Vector3.up * .95f;
        float K => Intensity;

        void LateUpdate()
        {
            using var palette = LegendsAscend.Combat.Basics.BasicSwordPresentation.Scope(Combo);
            Vector3 pos = transform.position;
            bool active = Combo && Combo.IsAttacking && !Combo.IsExternal && !Combo.IsEnding && Intensity > 0f;
            float dt = Time.deltaTime;
            if (!active || dt <= 0f)
            {
                if (burst) End(pos);
                hadFrame = false; lastPos = pos; return;
            }
            if (!hadFrame || Combo.CurrentAttack != lastAttack && !burst)
            {   // primer cuadro del combo (o golpe nuevo): sin velocidad de referencia todavía
                hadFrame = true; lastPos = pos; lastClipTime = Combo.AttackTime; lastAttack = Combo.CurrentAttack; return;
            }
            Vector3 step = Vector3.ProjectOnPlane(pos - lastPos, Vector3.up);
            float speed = step.magnitude / dt;
            bool clockRunning = !Mathf.Approximately(Combo.AttackTime, lastClipTime) || Combo.CurrentAttack != lastAttack;   // quieto por hitstop: no termina
            if (!burst && speed >= StartSpeed) Begin(lastPos, step);
            else if (burst)
            {
                if (speed > .5f) dir = Vector3.Slerp(dir, step.normalized, .5f).normalized;
                if (trailLeft > 0 && Vector3.Distance(pos, lastGhostPos) >= TrailSpacing && FarFromCamera(pos))
                {   // copias tenues en el camino: el ojo lee la trayectoria
                    energy.Ghost(Vector3.zero, dir, .15f, .32f, .45f, 0f, .03f);
                    lastGhostPos = pos; trailLeft--;
                }
                // QA Run03: el avance del golpe 2 bajaba un instante de EndSpeed y salían dos destellos -> margen EndHold
                if (speed < EndSpeed && clockRunning) slowFor += dt; else if (speed >= EndSpeed) slowFor = 0f;
                if (slowFor >= EndHold) End(pos);
            }
            lastPos = pos; lastClipTime = Combo.AttackTime; lastAttack = Combo.CurrentAttack;
        }

        // la copia de salida se deja en la posición del cuadro anterior (el cuerpo ya avanzó este cuadro)
        void Begin(Vector3 from, Vector3 step)
        {
            burst = true; slowFor = 0f; startPos = from; lastGhostPos = transform.position; trailLeft = TrailGhosts; Blinks++;
            dir = step.sqrMagnitude > 1e-6f ? step.normalized : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 chest = Chest(from);
            if (energy && FarFromCamera(from))
                energy.Ghost(from - transform.position, dir, .24f, .62f, .4f, 0f, .06f);
            // QA Run03: con más relleno las copias se sumaban en un bloque blanco
            if (energy) energy.Overlay(.03f, .12f, dir, .25f);   // el cuerpo sale como energía y se materializa al frenar
            RefFx.Glitter(chest, .4f, 7, .35f);
            RefFx.Glow(chest, .45f, .1f, .1f, .55f * K);
            RefFx.Sparks(chest, 6, 1.5f, 4f, .2f, -dir * .6f, .9f, .03f);
        }

        void End(Vector3 pos)
        {
            burst = false;
            Vector3 a = Chest(startPos), b = Chest(pos);
            float len = Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude;
            if (len >= MinBeamLength && FarFromCamera(startPos)) RefFx.Beam(a, b, .12f, .07f * K, 1.2f * K);
            RefFx.Flare(b + dir * .15f, 1f * K, .08f, .8f * K);
            RefFx.Glow(b, .5f, .18f, .1f, .7f * K);
            RefFx.Sparks(b, 8, 2f, 6f, .2f, dir * .8f, .9f, .03f);
            RefFx.Flash(b, 4f * K, 4f, .12f);
        }

        // QA C03 (RefThunderFx): una copia o un haz junto a la cámara tapaba media pantalla
        static bool FarFromCamera(Vector3 root)
        {
            var cam = Camera.main;
            return !cam || (Chest(root) - cam.transform.position).sqrMagnitude > 4.84f;
        }
    }

    // Se instala sola en cada combo de espada al cargar una escena; no modifica escenas ni prefabs.
    static class SwordComboStepBlinkFxBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AddAll();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => AddAll();

        static void AddAll()
        {
            foreach (var c in Object.FindObjectsByType<SwordComboAttack>(FindObjectsInactive.Include))
                if (c && !c.GetComponent<SwordComboStepBlinkFx>()) c.gameObject.AddComponent<SwordComboStepBlinkFx>().Combo = c;
        }
    }
}
