using System;
using LegendsAscend.Combat;
using LegendsAscend.FistZ;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace LegendsAscend.FistCombo
{
    /// <summary>
    /// Combo ligero de puños (10-12-2026, pedido del usuario). PROVISIONAL, pendiente del visto bueno.
    /// Con la espada guardada: cada clic tardío añade el siguiente golpe del combo (1 clic = golpe 1; 2 clics = 1 y 2; 3 clics = 1, 2 y 3…), igual que el combo de espada. El número de golpes lo da FistComboSettings.Blows.
    /// Los clips se reproducen encima del Animator con un PlayableGraph propio, así que no se toca ningún Animator
    /// Controller. Durante el combo la locomoción se pausa y el avance corto de cada golpe mueve el MISMO
    /// CharacterController (respeta colisiones). Los contactos y el daño los decide FistComboDamage.
    /// </summary>
    [DefaultExecutionOrder(262), DisallowMultipleComponent]
    public sealed class FistComboAttack : MonoBehaviour
    {
        public FistComboSettings Settings;
        public Animator Animator;
        public ProtagonistaTestLocomotion Locomotion;
        public CharacterController Body;
        public SwordInvocationController Invocation;
        [Tooltip("Opcional: no empezar mientras la Z de puño está activa.")]
        public FistZAbility FistZ;
        public AnimationClip[] Attacks = new AnimationClip[0];

        // ---- telemetría (solo lectura) ----
        public bool IsAttacking => index >= 0;
        public bool IsEnding => index >= 0 && ending;
        /// <summary>Golpe actual 1..3 (0 sin combo).</summary>
        public int CurrentAttack => index + 1;
        /// <summary>Tiempo de clip del golpe actual.</summary>
        public float AttackTime => index >= 0 ? time : 0f;
        /// <summary>Cuenta de golpes empezados (cambia con cada golpe, también al encadenar).</summary>
        public int AttackCount { get; private set; }
        public int ChainCount { get; private set; }
        public int MoveCancelCount { get; private set; }
        public float OutputWeight => index >= 0 ? Mathf.SmoothStep(0f, 1f, weight) : 0f;
        /// <summary>Objetivo con el que conectó este combo (para no atravesarlo con el avance).</summary>
        [NonSerialized] public IDamageable Hooked;

        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable playable, previous;
        InputAction attack, move;
        Health ownHealth; CombatReaction ownReaction;
        int index = -1;
        float time, weight, fadeLeft, fadeTotal, hitstop, pressedAt = -10f, verticalSpeed, lungeDone, travelScale = 1f;
        Transform hips;
        bool queued, ending, lockedLocomotion;
        int airFrames;
        Vector3 lungeForward;
        LightningBodyFx bolt;
        int rushContact;
        float rushProgress;
        bool rushing;
        IDamageable aimTarget;
        readonly Collider[] aimBuffer = new Collider[32];

        Presentation.MagicAudio sounds;

        void Awake()
        {
            sounds = Presentation.MagicAudio.For(this);
            if (Animator && Body && Locomotion && Invocation) Init();
        }

        /// <summary>El instalador en tiempo de ejecución asigna referencias tras AddComponent y llama a Init.</summary>
        public bool Init()
        {
            if (graph.IsValid()) return true;
            if (!Settings) Settings = Resources.Load<FistComboSettings>(FistComboSettings.ResourcePath);
            int count = Settings && Settings.Blows != null ? Settings.Blows.Length : 0;
            if (Settings && (Attacks == null || Attacks.Length != count || Array.Exists(Attacks, a => !a)))
            {
                Attacks = new AnimationClip[count];
                for (int i = 0; i < count; i++) Attacks[i] = LoadClip(Settings.Blows[i].Clip);
            }
            if (!Settings || count < 1 || !Animator || !Body || !Locomotion || !Invocation || Attacks == null || Attacks.Length != count || Array.Exists(Attacks, a => !a))
            { Debug.LogError("FistComboAttack: referencias incompletas (ajustes en Resources/" + FistComboSettings.ResourcePath + " con un clip por golpe)", this); enabled = false; return false; }
            bolt = LightningBodyFx.For(Animator);
            ownHealth = GetComponentInParent<Health>(); ownReaction = GetComponentInParent<CombatReaction>();
            foreach (var t in Animator.GetComponentsInChildren<Transform>(true)) if (t.name == "Hips") { hips = t; break; }
            graph = PlayableGraph.Create(name + "_FistCombo");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "FistCombo", Animator);
            output.SetWeight(0f);
            mixer = AnimationMixerPlayable.Create(graph, 2);   // 0 = golpe actual, 1 = golpe anterior que se funde
            output.SetSourcePlayable(mixer);
            attack = new InputAction("Fist Light Attack", InputActionType.Button, Settings.Binding);
            move = new InputAction("Fist Combo Move Probe", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            if (isActiveAndEnabled) { attack.Enable(); move.Enable(); }
            return true;
        }

        /// <summary>
        /// Cambia el juego de golpes (p. ej. el estilo de 4 golpes «FistCombo/FistCombo4Settings») cuando no hay combo
        /// en curso. Lo usará el futuro selector de estilo de combate (tecla 1); hoy solo lo usan las pruebas.
        /// </summary>
        public bool UseSettings(FistComboSettings next)
        {
            if (!this || !next || index >= 0 || next.Blows == null || next.Blows.Length < 1) return false;   // componente ya destruido (salida de Play Mode): nada que cambiar
            var clips = new AnimationClip[next.Blows.Length];
            for (int i = 0; i < clips.Length; i++) if (!(clips[i] = LoadClip(next.Blows[i].Clip))) return false;
            Settings = next; Attacks = clips;
            var dmg = GetComponent<FistComboDamage>(); if (dmg) dmg.Settings = next;
            return true;
        }

        static AnimationClip LoadClip(string path)
        {
            foreach (var c in Resources.LoadAll<AnimationClip>(path))
                if (c && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) return c;
            return null;
        }

        void OnEnable() { attack?.Enable(); move?.Enable(); }
        void OnDisable() { attack?.Disable(); move?.Disable(); Stop(); pressedAt = -10f; }
        void OnDestroy() { attack?.Dispose(); move?.Dispose(); if (graph.IsValid()) graph.Destroy(); }

        bool Unarmed => !Invocation.IsEquipped && !Invocation.IsInvoking && !Invocation.ExternalLock;
        bool Hurt => (ownHealth && !ownHealth.IsAlive) || (ownReaction && ownReaction.Locked);

        bool CanStart => Unarmed && !Hurt && Locomotion.enabled && Body.enabled && Body.isGrounded &&
                         !Locomotion.IsAirborne && !Locomotion.IsWallRunning && !Locomotion.IsVaulting && !Locomotion.IsMantling &&
                         !Locomotion.IsRolling && !Locomotion.IsTurning && !Locomotion.IsClimbing &&
                         (!FistZ || FistZ.State == FistZAbility.Phase.Ready) &&
                         (!Settings.RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked);

        void Update()
        {
            if (!graph.IsValid()) return;
            bool cursorOk = !Settings.RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked;
            bool acceptsPress = index < 0 || ending || BasicChainWindow.Open(time,
                index == Last ? B(index).NaturalEnd : B(index).RecoveryStart, Speed(index));
            if (acceptsPress && Unarmed && (attack.WasPressedThisFrame() || (Invocation.Modes && Invocation.Modes.LinkedPress)) && cursorOk)
                pressedAt = Time.time;
            bool buffered = Time.time - pressedAt <= Settings.InputBuffer;

            if (index < 0)
            {
                if (buffered && !FistZ) FistZ = GetComponent<FistZAbility>();   // la Z de puño se instala sola en otro arranque
                if (buffered && CanStart) { pressedAt = -10f; Begin(0, 0f); }
                return;
            }
            // la espada aparece (R), el jugador recibe un golpe o muere: el combo se corta y la locomoción vuelve
            if (!Unarmed || Hurt) { Stop(); return; }
            if (buffered && !ending && index < Last) { queued = true; pressedAt = -10f; }

            float dt = Time.deltaTime * Speed(index);
            if (hitstop > 0f) { hitstop = Mathf.Max(0f, hitstop - Time.deltaTime); dt = 0f; }
            float len = Attacks[index].length;
            if (!ending)
            {
                time += dt;
                bool wantsMove = move.ReadValue<Vector2>().sqrMagnitude > .01f;
                if (queued && index < Last && time >= B(index).RecoveryStart && !PendingContact())
                {   // encadena el siguiente golpe en cuanto termina el gesto del actual
                    float over = Mathf.Min(dt, time - B(index).RecoveryStart);
                    Begin(index + 1, Settings.ChainCrossfade); time = over; ChainCount++;
                }
                else if (!queued && wantsMove && time >= B(index).RecoveryStart && !PendingContact())
                {   // quiere correr: sale de la recuperación ya
                    ending = true; MoveCancelCount++; ReleaseLocomotion(true);
                }
                else if (!queued && time >= Mathf.Min(B(index).NaturalEnd, len) && !PendingContact())
                {
                    ending = true; ReleaseLocomotion(false);
                }
                weight = Settings.BlendIn > 0f ? Mathf.MoveTowards(weight, 1f, Time.deltaTime / Settings.BlendIn) : 1f;
            }
            else
            {
                time = Mathf.Min(time + dt, len);
                bool restartWaiting = buffered;
                weight = Settings.BlendOut > 0f ? Mathf.MoveTowards(weight, 0f, (restartWaiting ? 2.5f : 1f) * Time.deltaTime / Settings.BlendOut) : 0f;
                if (weight <= 0f) { Stop(); return; }
            }
            playable.SetTime(time);
            if (fadeLeft > 0f)
            {
                fadeLeft -= Time.deltaTime;
                if (fadeLeft <= 0f) DropPrevious();
                else { previous.SetTime(previous.GetTime() + dt); ApplyFade(); }
            }
            output.SetWeight(Mathf.SmoothStep(0f, 1f, weight));
            if (!ending) Move();
            else EndRush();
        }

        bool PendingContact() => Settings.Lightning && B(index).Impacts != null && rushContact < B(index).Impacts.Length;

        FistComboSettings.Blow B(int i) => Settings.Blows[Mathf.Clamp(i, 0, Last)];
        /// <summary>Índice del último golpe del combo (golpes = Blows.Length).</summary>
        int Last => Attacks.Length - 1;
        public int BlowCount => Attacks.Length;
        float Speed(int i) => Mathf.Max(.1f, B(i).Speed);
        /// <summary>Datos del golpe actual (null sin combo).</summary>
        public FistComboSettings.Blow CurrentBlow => index >= 0 ? B(index) : null;

        /// <summary>FistComboDamage avisa del contacto confirmado del golpe actual: pausa breve de la pose.</summary>
        public void NotifyImpact(int blow, IDamageable target)
        {
            if (index != blow - 1 || ending) return;
            Hooked = target;
            hitstop = Mathf.Max(hitstop, Mathf.Clamp(B(index).Hitstop, 0f, .12f));
        }

        void Begin(int i, float crossfade)
        {
            bool fromIdle = index < 0;
            EndRush();
            rushContact = 0;
            rushProgress = 0;
            index = i; time = 0f; queued = false; ending = false; hitstop = 0f; lungeDone = 0f; AttackCount++;
            DropPrevious();
            if (playable.IsValid())
            {
                if (mixer.GetInput(0).IsValid()) graph.Disconnect(mixer, 0);
                if (crossfade > 0f && !fromIdle) { previous = playable; graph.Connect(previous, 0, mixer, 1); fadeLeft = fadeTotal = crossfade; }
                else playable.Destroy();
            }
            playable = AnimationClipPlayable.Create(graph, Attacks[i]);
            playable.SetApplyFootIK(false); playable.SetSpeed(0); playable.SetTime(0);
            graph.Connect(playable, 0, mixer, 0);
            ApplyFade();
            if (!graph.IsPlaying()) graph.Play();
            if (fromIdle)
            {
                weight = Settings.BlendIn > 0f ? 0f : 1f;
                Hooked = null;
                if (!lockedLocomotion) { Locomotion.enabled = false; lockedLocomotion = true; }
                // escala de la curva de avance: altura real de la cadera frente a la del rig de los clips
                travelScale = hips ? Mathf.Clamp((hips.position.y - transform.position.y) / Mathf.Max(.05f, Settings.SourceHipsHeight), .2f, 5f) : 1f;
                verticalSpeed = 0f; airFrames = 0;
            }
            // apuntado suave: gira hacia el enemigo enganchado o el más cercano dentro del cono
            if (Settings.AutoAim)
            {
                Vector3 aim = AimAt();
                if (aim.sqrMagnitude > .5f) transform.rotation = Quaternion.LookRotation(aim, Vector3.up);
            }
            lungeForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        }

        Vector3 AimAt()
        {
            Vector3 basis = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            aimTarget = null;
            if (Hooked is UnityEngine.Object h && h && Hooked.IsAlive && Hooked.DamageRoot)
            {
                Vector3 to = Vector3.ProjectOnPlane(Hooked.DamageRoot.position - transform.position, Vector3.up);
                if (to.sqrMagnitude > 1e-4f && to.magnitude <= Settings.AutoAimRange) { aimTarget = Hooked; return to.normalized; }
            }
            int n = Physics.OverlapSphereNonAlloc(transform.position, Settings.AutoAimRange, aimBuffer, ~0, QueryTriggerInteraction.Ignore);
            Vector3 best = Vector3.zero; float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var d = aimBuffer[i] ? aimBuffer[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || transform.IsChildOf(d.DamageRoot)) continue;
                Vector3 to = Vector3.ProjectOnPlane(d.DamageRoot.position - transform.position, Vector3.up);
                if (to.sqrMagnitude < 1e-4f) continue;
                float ang = Vector3.Angle(basis, to);
                if (ang > Settings.AutoAimAngle) continue;
                float score = to.magnitude + ang * .03f;
                if (score < bestScore) { bestScore = score; best = to.normalized; aimTarget = d; }
            }
            return best;
        }

        // avance corto durante el gesto (hasta RecoveryStart) + gravedad real mientras la locomoción está en pausa
        void Move()
        {
            float dt = Time.deltaTime;
            Vector3 d = Vector3.zero;
            var blow = B(index);
            float total = blow.Lunge, until = Mathf.Max(.05f, blow.RecoveryStart);
            bool curve = blow.Travel != null && blow.Travel.Length > 1;
            if (Settings.Lightning)
            {
                if (hitstop <= 0f) d = LightningStep(blow);
            }
            else if ((curve || total > 0f) && hitstop <= 0f)
            {
                float goal = curve ? SampleTravel(blow.Travel, time) * travelScale : total * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / until));
                float step = curve ? goal - lungeDone : Mathf.Max(0f, goal - lungeDone); lungeDone += step;
                d = lungeForward * step;
                IDamageable stopAt = aimTarget ?? Hooked;
                if (stopAt is UnityEngine.Object o && o && stopAt.IsAlive && stopAt.DamageRoot)
                {   // nunca atravesar al objetivo: el avance se detiene a MinGap de él
                    Vector3 to = Vector3.ProjectOnPlane(stopAt.DamageRoot.position - transform.position, Vector3.up);
                    float along = Vector3.Dot(to, lungeForward);
                    if (step > 0f && along > 0f && along - step < Settings.MinGap) d = lungeForward * Mathf.Max(0f, along - Settings.MinGap);
                }
            }
            verticalSpeed = Body.isGrounded ? -2f : verticalSpeed + Locomotion.gravity * dt;
            Body.Move(d + Vector3.up * (verticalSpeed * dt));
            airFrames = Body.isGrounded ? 0 : airFrames + 1;
            if (airFrames >= 3) Stop();   // el avance salió de un borde: la locomoción se encarga de la caída
        }

        // Avance de ataque por contacto del clip, horizontal y resuelto por el mismo Move.
        Vector3 LightningStep(FistComboSettings.Blow blow)
        {
            if (blow.Impacts == null || rushContact >= blow.Impacts.Length) return Vector3.zero;
            float end = blow.Impacts[rushContact];
            float start = Mathf.Max(rushContact == 0 ? 0 : blow.Impacts[rushContact-1],end - Speed(index)*Settings.RushTime);
            if (time < start) return Vector3.zero;
            if (!rushing)
            {
                rushing = true;
                bolt.Begin(lungeForward,false);
            }
            float t = Mathf.InverseLerp(start,end,time);
            float progress = 1 - (1-t)*(1-t);
            float fraction = (progress-rushProgress) / Mathf.Max(.0001f,1-rushProgress);
            float step = (progress-rushProgress)*Settings.FreeRush;
            var target = aimTarget ?? Hooked;
            if (target is UnityEngine.Object obj && obj && target.IsAlive && target.DamageRoot)
            {
                float gap = Vector3.Dot(target.DamageRoot.position-transform.position,lungeForward)-Settings.MinGap;
                step = Mathf.Clamp(gap,0,Settings.AutoAimRange-lungeDone)*fraction;
            }
            lungeDone += step;
            rushProgress = progress;
            if (time >= end) { rushContact++; rushProgress = lungeDone = 0; }
            return lungeForward * step;
        }

        internal void ShowLightningHit()
        {
            EndRush();
            sounds.LightningHit();
            bolt.Punch(transform.forward,index == Last);
        }
        void EndRush()
        {
            if (rushing && bolt) bolt.End(false);
            rushing = false;
        }

        static float SampleTravel(float[] c, float t)
        {
            float f = Mathf.Max(0f, t) * 30f;
            int a = Mathf.Min(Mathf.FloorToInt(f), c.Length - 1), b = Mathf.Min(a + 1, c.Length - 1);
            return Mathf.Lerp(c[a], c[b], Mathf.Clamp01(f - a));
        }

        void DropPrevious()
        {
            if (previous.IsValid())
            {
                if (mixer.IsValid() && mixer.GetInput(1).IsValid()) graph.Disconnect(mixer, 1);
                previous.Destroy();
            }
            previous = default; fadeLeft = 0f; ApplyFade();
        }

        void ApplyFade()
        {
            if (!mixer.IsValid()) return;
            float f = fadeLeft > 0f && fadeTotal > 0f ? Mathf.SmoothStep(0f, 1f, fadeLeft / fadeTotal) : 0f;
            mixer.SetInputWeight(0, 1f - f); mixer.SetInputWeight(1, f);
        }

        void ReleaseLocomotion(bool keepRun)
        {
            if (lockedLocomotion && Locomotion)
            {
                Locomotion.ResetAfterExternalAction(keepRun, airFrames > 0 ? verticalSpeed : 0f, airFrames > 0);
                Locomotion.enabled = true;
            }
            lockedLocomotion = false;
        }

        internal void ExitForPower()
        {
            pressedAt = -10f;
            if (IsAttacking) Stop();
        }

        void Stop()
        {
            EndRush();
            ReleaseLocomotion(move != null && move.ReadValue<Vector2>().sqrMagnitude > .01f);
            DropPrevious();
            index = -1; queued = false; ending = false; weight = 0f; hitstop = 0f; Hooked = null; aimTarget = null;
            if (output.IsOutputValid()) output.SetWeight(0f);
            if (graph.IsValid() && playable.IsValid()) { graph.Disconnect(mixer, 0); playable.Destroy(); playable = default; }
            if (graph.IsValid() && graph.IsPlaying()) graph.Stop();   // nada se evalúa en reposo
        }
    }
}
