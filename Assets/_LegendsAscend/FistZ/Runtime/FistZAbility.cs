using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Player;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.FistZ
{
    // Z sin espada (puño), 04-12-2026, petición del usuario. Un solo toque de Z con la espada guardada:
    //  1. Puntería fácil: el enemigo vivo más cercano al centro de la cámara dentro de AimAngle y MaxRange, con línea
    //     de visión.
    //  2. Preparación: pose de acción (Male Action Pose) un instante.
    //  3. Teletransporte de ida: desaparece y reaparece al OTRO lado del enemigo, mirando hacia el origen.
    //  4. Puñetazo (Punching, acelerado): el golpe LANZA al enemigo de vuelta hasta donde estaba el jugador con su propia
    //     secuencia de lanzamiento (CombatReaction: clip de vuelo + recuperación). Desde el 10-12-2026 la distancia se
    //     calcula en cada golpe (RetargetLaunch) para que termine delante del origen, a LandGap del jugador; LaunchForces
    //     «Fist.Z» queda como respaldo. Al levantarse sigue «regalado» StunAfterLanding s (CombatReaction.Capture).
    //     Respaldo si el enemigo no tiene ese lanzamiento: arrastre con CombatReaction.CarryAlong hacia el origen.
    //  5. Teletransporte de vuelta al ORIGEN, mirando al enemigo que llega; queda al alcance del clic o de otra habilidad.
    //     Control devuelto: se puede sacar la espada (R) y
    //     usar básicos o habilidades. Al reaparecer el control vuelve al instante con una mini pose (la de acción) que
    //     cualquier tecla o clic corta; R pulsada durante la habilidad queda en búfer y saca la espada al volver.
    // Movimiento de la raíz: el teletransporte coloca la cápsula directamente con el CharacterController apagado y
    // comprobando espacio libre (misma excepción documentada que la Z de espada); el resto usa CharacterController.Move.
    // La locomoción se pausa y se devuelve siempre. Las animaciones se superponen en LateUpdate (sin tocar el Animator
    // Controller) y la cadera nunca toma desplazamiento horizontal de los clips. Los efectos escuchan los eventos.
    [DefaultExecutionOrder(10120), DisallowMultipleComponent]
    public sealed class FistZAbility : MonoBehaviour
    {
        public enum Phase { Ready, Windup, Out, Strike, Back, Recover }

        public FistZSettings Settings;
        public Animator Animator;
        public CharacterController Body;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public SwordThrowAbility SwordZ;
        public ProtagonistaOrbitCamera OrbitCamera;

        // ---- telemetría de QA (solo lectura) ----
        public Phase State { get; private set; } = Phase.Ready;
        public float CooldownRemaining { get; private set; }
        public int Uses { get; private set; }
        public int NoTargetCount { get; private set; }
        public int HitCount { get; private set; }
        public int AbortCount { get; private set; }
        public const string AttackName = "Fist.Z";
        public float LastPullDistance { get; private set; }
        public float LastLaunchDistance { get; private set; }
        public int Launches { get; private set; }
        public Vector3 ReturnPoint => returnPoint;
        public bool Pulling => pullLeft > 0f;
        public IDamageable Target => target;
        public Vector3 Origin => origin;
        public bool PlayerHidden => hidden;

        // ---- eventos de presentación (nunca cambian reglas) ----
        public event System.Action<Vector3, Vector3, bool> Departed;   // desde (pies), hacia (pies), ida = true
        public event System.Action<Vector3, bool> Arrived;             // pies, ida = true
        public event System.Action<Vector3, Vector3, int> Impact;      // punto, dirección del golpe, receptores
        public event System.Action Finished;

        InputAction zAction, move, invokeKey;
        bool invokeBuffered; float freePoseLeft, ovFadeTime = .2f;
        public int BufferedInvokes { get; private set; }
        public bool ReturnPoseActive => ovActive && !ovFading && freePoseLeft > 0f;
        IDamageable target; Transform targetRoot;
        Vector3 origin, arrival; Quaternion originFacing;
        float stateTime, vertical, savedSharpness = -1f, hitStopLeft, sinceImpact;
        bool lockedLocomotion, hidden, bodyOff, impactDone, lockOwned;
        uint swingId;
        Health ownHealth; CombatReaction ownReaction;
        // viaje del enemigo golpeado hacia el origen (sigue aunque la habilidad ya haya devuelto el control)
        CombatReaction pullReaction; Transform pullAnchor; float pullLeft;
        // lanzamiento: punto de vuelta del jugador y «regalado» al levantarse
        Vector3 returnPoint; bool hasReturnPoint;
        CombatReaction stunReaction; float stunWatchUntil; bool stunSeenLaunch;
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        Collider[] overlap = new Collider[32];
        RaycastHit[] losHits = new RaycastHit[16];

        // Con referencias asignadas en el Inspector se inicializa en Awake; el instalador en tiempo de ejecución las
        // asigna después de AddComponent y llama a Init (sin desactivar al jugador).
        Presentation.MagicAudio sounds;

        void Awake()
        {
            sounds = Presentation.MagicAudio.For(this);
            if (Animator && Body && Locomotion && Invocation) Init();
        }

        public bool Init()
        {
            if (zAction != null) return true;
            if (!Settings) Settings = Resources.Load<FistZSettings>(FistZSettings.ResourcePath);
            if (!Settings || !Settings.PoseClip || !Settings.PunchClip || !Animator || !Body || !Locomotion || !Invocation)
            { Debug.LogError("FistZAbility: referencias incompletas (Settings en Resources/" + FistZSettings.ResourcePath + ")", this); enabled = false; return false; }
            ownHealth = GetComponent<Health>(); ownReaction = GetComponent<CombatReaction>();
            zAction = new InputAction("Fist Z", InputActionType.Button, Settings.Binding);
            move = new InputAction("Fist Z Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            string invBinding = Invocation.Settings && !string.IsNullOrEmpty(Invocation.Settings.Binding) ? Invocation.Settings.Binding : "<Keyboard>/2";
            invokeKey = new InputAction("Fist Z Invoke Buffer", InputActionType.Button, invBinding);
            CollectBones();
            if (isActiveAndEnabled) { zAction.Enable(); move.Enable(); invokeKey.Enable(); }
            return true;
        }

        void OnEnable() { zAction?.Enable(); move?.Enable(); invokeKey?.Enable(); }
        void OnDisable() { zAction?.Disable(); move?.Disable(); invokeKey?.Disable(); RestoreAll(false); }
        void OnDestroy() { zAction?.Dispose(); move?.Dispose(); invokeKey?.Dispose(); if (pullAnchor) Destroy(pullAnchor.gameObject); }

        bool CanStart =>
            CooldownRemaining <= 0f && State == Phase.Ready &&
            !Invocation.IsEquipped && !Invocation.IsInvoking && !Invocation.ExternalLock &&
            (!SwordZ || SwordZ.State == SwordThrowAbility.ZState.Equipped) &&
            Locomotion.enabled && Body.enabled && Body.isGrounded && !Locomotion.IsAirborne && !Locomotion.IsWallRunning &&
            !Locomotion.IsVaulting && !Locomotion.IsRolling && !Locomotion.IsMantling &&
            (!ownHealth || ownHealth.IsAlive) && (!ownReaction || !ownReaction.Locked);

        void Update()
        {
            if (zAction == null) return;
            float dt = Time.deltaTime;
            UndoConstantBones();
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            TickPull(dt);
            TickStunAfterLanding();
            if (State == Phase.Ready)
            {
                TickReturnPose(dt);
                if (zAction.WasPressedThisFrame() && CanStart) TryBegin();
                TickOverlay(dt);
                return;
            }
            if (Settings.BufferInvoke && !Invocation.Modes && invokeKey.WasPressedThisFrame()) invokeBuffered = true;
            stateTime += dt;
            if ((ownHealth && !ownHealth.IsAlive) || stateTime > Settings.StateTimeout) { RestoreAll(true); TickOverlay(dt); return; }
            switch (State)
            {
                case Phase.Windup: TickWindup(); break;
                case Phase.Out: TickOut(); break;
                case Phase.Strike: TickStrike(dt); break;
                case Phase.Back: TickBack(); break;
                case Phase.Recover: if (stateTime >= Settings.RecoverTime) Finish(); else Gravity(dt); break;
            }
            TickOverlay(dt);
        }

        // ------------------------------------------------------------------ objetivo
        void TryBegin()
        {
            if (!FindTarget(out target)) { NoTargetCount++; target = null; return; }
            if(!LegendsAscend.Progression.HeroResources.Ren(this,4))return;
            targetRoot = target.DamageRoot;
            Uses++; swingId++; struck.Clear(); hasReturnPoint = false; invokeBuffered = false; freePoseLeft = 0f;
            origin = transform.position; originFacing = transform.rotation;
            Invocation.ExternalLock = true; lockOwned = true;
            LockLocomotion();
            if (OrbitCamera && Settings.CameraFollowSharpness > 0f && savedSharpness < 0f)
            { savedSharpness = OrbitCamera.followSharpness; OrbitCamera.followSharpness = Settings.CameraFollowSharpness; }
            Face(targetRoot.position - transform.position);
            StartOverlay(Settings.PoseClip, 0f, 0f, Settings.PoseBlendIn, 0f);
            sounds.Gesture(true);
            SetState(Phase.Windup);
        }

        // el más cercano al centro de la cámara (ángulo + distancia), vivo, al alcance y visible
        bool FindTarget(out IDamageable best)
        {
            best = null;
            var cam = Camera.main;
            Vector3 eye = transform.position + Vector3.up * 1.1f;
            Vector3 aim = cam ? cam.transform.forward : transform.forward;
            Vector3 aimFrom = cam ? cam.transform.position : eye;
            int n = Physics.OverlapSphereNonAlloc(transform.position, Settings.MaxRange, overlap, Settings.HitMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(transform.position, Settings.MaxRange, Settings.HitMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var d = overlap[i] ? overlap[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || d == best) continue;
                Vector3 chest = d.DamageRoot.position + Vector3.up * .9f;
                Vector3 flat = Vector3.ProjectOnPlane(d.DamageRoot.position - transform.position, Vector3.up);
                float dist = flat.magnitude;
                if (dist > Settings.MaxRange || dist < .2f) continue;
                float ang = Vector3.Angle(aim, chest - aimFrom);
                // de cerca la cámara puede quedar detrás: también vale el ángulo desde el propio jugador
                float angSelf = Vector3.Angle(Vector3.ProjectOnPlane(aim, Vector3.up), flat);
                ang = Mathf.Min(ang, angSelf);
                if (ang > Settings.AimAngle) continue;
                float score = ang + dist * Settings.DistanceWeight;
                if (score >= bestScore || Occluded(eye, chest, d.DamageRoot)) continue;
                bestScore = score; best = d;
            }
            return best != null;
        }

        bool Occluded(Vector3 from, Vector3 to, Transform targetT)
        {
            Vector3 d = to - from; float len = d.magnitude;
            if (len < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, losHits, len, Settings.HitMask, QueryTriggerInteraction.Ignore);
            if (n == losHits.Length) { losHits = Physics.RaycastAll(from, d / len, len, Settings.HitMask, QueryTriggerInteraction.Ignore); n = losHits.Length; }
            for (int i = 0; i < n; i++)
            {
                var t = losHits[i].collider ? losHits[i].collider.transform : null;
                if (!t || t.IsChildOf(transform) || t.IsChildOf(targetT)) continue;
                if (losHits[i].collider.GetComponentInParent<IDamageable>() != null) continue;   // otro enemigo no tapa
                return true;
            }
            return false;
        }

        bool TargetValid => target != null && target is Object o && o && target.IsAlive && targetRoot;

        // ------------------------------------------------------------------ fases
        void TickWindup()
        {
            if (!TargetValid) { RestoreAll(true); return; }
            Face(targetRoot.position - transform.position);
            if (stateTime < Settings.WindupTime) return;
            if (!TryArrival(out arrival)) { RestoreAll(true); return; }
            Departed?.Invoke(transform.position, arrival, true);   // antes de ocultar: los efectos copian la pose
            HidePlayer(true); Body.enabled = false; bodyOff = true;
            SetState(Phase.Out);
        }

        void TickOut()
        {
            if (stateTime < Settings.VanishTime) return;
            if (!TargetValid || !TryArrival(out arrival)) { BackToOrigin(); return; }
            Quaternion face = FacingTo(targetRoot.position - arrival);
            transform.SetPositionAndRotation(arrival, face);
            Body.enabled = true; bodyOff = false;
            HidePlayer(false);
            Arrived?.Invoke(transform.position, true);
            StartOverlay(Settings.PunchClip, 0f, Settings.PunchSpeed, 0f, Settings.PunchCrossfade);
            impactDone = false; hitStopLeft = 0f; sinceImpact = 0f; vertical = 0f;
            SetState(Phase.Strike);
        }

        void TickStrike(float dt)
        {
            Gravity(dt);
            if (!impactDone)
            {
                if (TargetValid) Face(targetRoot.position - transform.position);
                if (ovTime >= Settings.PunchImpactTime) { impactDone = true; ApplyHit(); hitStopLeft = Settings.HitStop; }
                return;
            }
            sinceImpact += dt;
            if (sinceImpact < Settings.ReturnDelay) return;
            BackToOrigin();
        }

        void BackToOrigin()
        {
            Departed?.Invoke(transform.position, hasReturnPoint ? returnPoint : origin, false);
            HidePlayer(true); Body.enabled = false; bodyOff = true;
            SetState(Phase.Back);
        }

        void TickBack()
        {
            if (stateTime < Settings.VanishTime) return;
            Vector3 at = origin;
            if (!(hasReturnPoint && PlaceOnGround(returnPoint, out at)))
            {
                Quaternion f0 = FacingTo(TargetValid ? targetRoot.position - origin : originFacing * Vector3.forward);
                if (!CharacterPlacement.TryUpright(Body, origin, f0, PlacementMask, Body.height + .2f, out at)) at = origin;
            }
            Vector3 look = TargetValid ? targetRoot.position - at : originFacing * Vector3.forward;
            Quaternion face = FacingTo(look);
            transform.SetPositionAndRotation(at, face);
            Body.enabled = true; bodyOff = false;
            HidePlayer(false);
            Arrived?.Invoke(transform.position, false);
            vertical = 0f;
            // mini pose de vuelta: del puñetazo a la pose de acción; el control se devuelve ya (RecoverTime 0)
            bool pose = Settings.ReturnPoseHold > 0f && Settings.PoseClip;
            if (pose) StartOverlay(Settings.PoseClip, 0f, 0f, 0f, Settings.ReturnPoseCrossfade);
            else ovEnd = ovClip ? ovClip.length : 0f;
            if (Settings.RecoverTime > 0f) { SetState(Phase.Recover); freePoseLeft = pose ? Settings.ReturnPoseHold : 0f; }
            else Finish(pose);
        }

        void Finish() => Finish(freePoseLeft > 0f);

        void Finish(bool keepPose)
        {
            UnlockLocomotion();
            RestoreCamera();
            if (lockOwned && Invocation) Invocation.ExternalLock = false;
            lockOwned = false;
            if (keepPose && ovActive) freePoseLeft = Mathf.Max(freePoseLeft, Settings.ReturnPoseHold);
            else if (ovActive) FadeOverlay(Settings.BlendOut);
            SetState(Phase.Ready);
            CooldownRemaining = Settings.Cooldown;
            target = null; targetRoot = null;
            // R pulsada durante la habilidad: la espada sale ahora (mismo camino que la tecla R)
            if (invokeBuffered && Invocation && !Invocation.IsEquipped && !Invocation.IsInvoking && Invocation.RequestInvoke()) BufferedInvokes++;
            invokeBuffered = false;
            Finished?.Invoke();
        }

        // pose de vuelta con el control devuelto: cualquier entrada la corta enseguida; si no, se funde sola
        void TickReturnPose(float dt)
        {
            if (freePoseLeft <= 0f) return;
            if (!ovActive || ovFading) { freePoseLeft = 0f; return; }
            var kb = Keyboard.current; var mouse = Mouse.current;
            bool input = (kb != null && kb.anyKey.isPressed) ||
                         (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed));
            bool busy = Invocation.IsInvoking || Locomotion.IsAirborne || Locomotion.HasMoveInput;
            if (input || busy) { freePoseLeft = 0f; FadeOverlay(Settings.CancelBlend); return; }
            freePoseLeft -= dt;
            if (freePoseLeft <= 0f) FadeOverlay(Settings.BlendOut);
        }

        void FadeOverlay(float seconds) { ovFading = true; ovFadeTime = Mathf.Max(.01f, seconds); }

        void Gravity(float dt)
        {
            if (!Body.enabled) return;
            vertical = Body.isGrounded ? -2f : vertical + Locomotion.gravity * dt;
            Body.Move(Vector3.up * (vertical * dt));
        }

        // ------------------------------------------------------------------ llegada
        // detrás del enemigo respecto al origen (el golpe lo manda hacia el origen); si no cabe, se prueba alrededor
        bool TryArrival(out Vector3 point)
        {
            point = transform.position;
            if (!TargetValid) return false;
            Vector3 c = targetRoot.position;
            Vector3 away = Vector3.ProjectOnPlane(c - origin, Vector3.up);
            if (away.sqrMagnitude < 1e-4f) away = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            away.Normalize();
            float gap = TargetRadius() + PlayerRadius() + Settings.ArriveGap;
            float[] angles = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 120f, -120f, 180f };
            foreach (float a in angles)
            {
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * away;
                Vector3 p = c + dir * gap; p.y = c.y;
                Quaternion face = FacingTo(c - p);
                if (Occluded(c + Vector3.up * .9f, p + Vector3.up * .9f, targetRoot)) continue;   // nunca al otro lado de un muro
                if (CharacterPlacement.TryUpright(Body, p, face, PlacementMask, Body.height + .2f, out point)) return true;
            }
            return false;
        }

        float TargetRadius()
        {
            var cc = targetRoot ? targetRoot.GetComponentInParent<CharacterController>() : null;
            if (cc) return cc.radius * Mathf.Max(Mathf.Abs(cc.transform.lossyScale.x), Mathf.Abs(cc.transform.lossyScale.z));
            var col = targetRoot ? targetRoot.GetComponentInChildren<Collider>() : null;
            return col ? Mathf.Min(1.2f, Mathf.Max(col.bounds.extents.x, col.bounds.extents.z)) : .4f;
        }

        float PlayerRadius() => Body.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));

        int PlacementMask
        {
            get
            {
                int mask = 0;
                for (int layer = 0; layer < 32; layer++) if (!Physics.GetIgnoreLayerCollision(gameObject.layer, layer)) mask |= 1 << layer;
                return mask;
            }
        }

        // ------------------------------------------------------------------ golpe
        void ApplyHit()
        {
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 c = transform.position + Vector3.up * .95f + fwd * Settings.HitForward;
            int hits = 0;
            // el objetivo elegido siempre recibe el golpe si sigue al alcance (puntería fácil)
            if (TargetValid && Vector3.Distance(targetRoot.position + Vector3.up * .9f, c) <= Settings.HitRadius + TargetRadius() + .6f)
                hits += Strike(target, targetRoot.position + Vector3.up * .9f, true);
            int n = Physics.OverlapSphereNonAlloc(c, Settings.HitRadius, overlap, Settings.HitMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(c, Settings.HitRadius, Settings.HitMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            for (int i = 0; i < n; i++)
            {
                var d = overlap[i] ? overlap[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || struck.Contains(d)) continue;
                if (Occluded(transform.position + Vector3.up * .95f, overlap[i].ClosestPoint(c), d.DamageRoot)) continue;
                hits += Strike(d, overlap[i].ClosestPoint(c), d == target);
            }
            HitCount += hits;
            sounds.Shot(true);
            Impact?.Invoke(c, fwd, hits);
        }

        int Strike(IDamageable d, Vector3 point, bool main)
        {
            if (!struck.Add(d)) return 0;
            var report = d.TakeDamage(new DamageRequest(gameObject, swingId, "Fist.Z", Settings.Damage, point));
            if (!report.Applied) return 0;
            var reaction = d.DamageRoot ? d.DamageRoot.GetComponentInParent<CombatReaction>() : null;
            if (reaction && d.IsAlive)
            {
                if (main && reaction.IsLaunchSequence) BeginLaunchFollow(reaction, d.DamageRoot.position);
                else
                {
                    // respaldo sin lanzamiento: «regalado» StunTime s y arrastre hacia el origen
                    reaction.Capture(Settings.StunTime);
                    if (main) BeginPull(reaction);
                }
            }
            return 1;
        }

        // 10-12-2026 (usuario): el enemigo vuela de vuelta hasta donde estaba el jugador (origen) y se para delante de él,
        // al alcance del clic. El jugador reaparece en el origen (sin punto de vuelta) mirándolo llegar. La recuperación
        // del enemigo lo sigue deslizando en la misma dirección: se descuenta del vuelo.
        void BeginLaunchFollow(CombatReaction reaction, Vector3 hitPos)
        {
            Launches++;
            hasReturnPoint = false;
            Vector3 to = Vector3.ProjectOnPlane(origin - hitPos, Vector3.up);
            float dist = to.magnitude;
            float recover = reaction.Settings ? Mathf.Max(0f, reaction.Settings.RecoverSlideDistance) : 0f;
            if (dist > 1e-3f)
            {
                Vector3 dir = to / dist;
                float stop = PlayerRadius() + TargetRadius() + Settings.LandGap;
                float fly = Mathf.Max(Settings.MinLaunch, dist - stop - recover);
                if (reaction.RetargetLaunch(dir, fly, Settings.LaunchMaxSpeed))
                {
                    LastLaunchDistance = fly + recover;
                    LandingPoint = hitPos + dir * LastLaunchDistance;
                }
                else { LastLaunchDistance = LaunchTravel(reaction.Settings); LandingPoint = origin; }
            }
            else { LastLaunchDistance = LaunchTravel(reaction.Settings); LandingPoint = origin; }
            stunReaction = reaction; stunSeenLaunch = true;
            stunWatchUntil = Time.time + Settings.StateTimeout + 3f;   // vuelo + recuperación caben de sobra
        }

        /// <summary>Punto previsto donde termina el enemigo lanzado (QA/efectos).</summary>
        public Vector3 LandingPoint { get; private set; }
        /// <summary>Reacción del último enemigo lanzado (los efectos siguen su vuelo); null si no hubo lanzamiento.</summary>
        public CombatReaction LaunchedReaction => stunReaction;

        static float LaunchTravel(CombatReactionSettings rs)
        {
            if (!rs || rs.LaunchForces == null) return 0f;
            float d = 0f;
            foreach (var f in rs.LaunchForces) if (f.Attack == AttackName) { d = Mathf.Max(0f, f.Distance); break; }
            return d + Mathf.Max(0f, rs.RecoverSlideDistance);   // la recuperación sigue deslizándolo en la misma dirección
        }

        // tras levantarse del lanzamiento, sigue sin actuar StunAfterLanding s (cualquier golpe entra)
        void TickStunAfterLanding()
        {
            if (!stunReaction) return;
            if (Time.time > stunWatchUntil || !stunReaction.Health || !stunReaction.Health.IsAlive) { stunReaction = null; return; }
            if (stunReaction.IsLaunchSequence) return;
            if (stunReaction.State == CombatReaction.Phase.Ready && stunSeenLaunch)
            {
                if (Settings.StunAfterLanding > 0f) stunReaction.Capture(Settings.StunAfterLanding);
                stunReaction = null;
            }
            else if (stunReaction.State != CombatReaction.Phase.Slide) stunReaction = null;   // otro golpe cambió su reacción
        }

        // punto de vuelta: con suelo debajo y espacio libre; si no, false (se vuelve al origen)
        bool PlaceOnGround(Vector3 p, out Vector3 at)
        {
            at = p;
            float up = Body.height + .3f, down = 3f;
            bool floor = false; float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * up, Vector3.down, up + down, PlacementMask, QueryTriggerInteraction.Ignore))
            {
                if (!h.collider || h.collider.transform.IsChildOf(transform) || h.normal.y < .65f) continue;
                if (h.collider.GetComponentInParent<IDamageable>() != null) continue;
                if (h.point.y > p.y + Body.stepOffset + .3f) continue;   // techo o saliente por encima
                if (h.point.y > best) { best = h.point.y; floor = true; }
            }
            if (!floor) return false;
            Vector3 q = new Vector3(p.x, best + .02f, p.z);
            Quaternion face = FacingTo(TargetValid ? targetRoot.position - q : originFacing * Vector3.forward);
            return CharacterPlacement.TryUpright(Body, q, face, PlacementMask, Body.height + .2f, out at);
        }

        // El ancla se coloca en el origen mirando al enemigo: CarryAlong lo acerca hasta quedar delante de ella.
        void BeginPull(CombatReaction reaction)
        {
            Vector3 to = Vector3.ProjectOnPlane(reaction.transform.position - origin, Vector3.up);
            if (to.sqrMagnitude < 1e-4f || Settings.PullDuration <= 0f) return;
            if (!pullAnchor) { pullAnchor = new GameObject("Fist Z pull anchor (runtime)").transform; pullAnchor.gameObject.hideFlags = HideFlags.HideInHierarchy; }
            float dist = to.magnitude, travel = Mathf.Min(dist - reaction.CarryHoldMax, Settings.MaxPull);
            if (travel <= .2f) return;
            Vector3 dir = to / dist;
            // con un recorrido mayor que MaxPull el ancla avanza hacia el enemigo lo que sobre
            Vector3 anchor = origin + dir * Mathf.Max(0f, dist - reaction.CarryHoldMax - travel);
            pullAnchor.SetPositionAndRotation(anchor, Quaternion.LookRotation(dir, Vector3.up));
            pullReaction = reaction; pullLeft = Settings.PullDuration; LastPullDistance = travel;
        }

        void TickPull(float dt)
        {
            if (pullLeft <= 0f) return;
            pullLeft -= dt;
            if (!pullReaction || !pullAnchor || !pullReaction.Health || !pullReaction.Health.IsAlive || !pullReaction.CanBeCarried) { pullLeft = 0f; return; }
            pullReaction.CarryAlong(Vector3.zero, pullAnchor);
        }

        // ------------------------------------------------------------------ común
        void SetState(Phase p) { State = p; stateTime = 0f; }

        static Quaternion FacingTo(Vector3 dir)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            return Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward, Vector3.up);
        }

        void Face(Vector3 dir)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (dir.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>Red de seguridad: jugador visible, cápsula activa, control y cámara devueltos.</summary>
        internal void ExitForPower()
        {
            if (State != Phase.Ready)
            {
                // Saliendo aún estamos en el origen. De regreso seguimos junto al enemigo.
                if (bodyOff)
                {
                    transform.position = CharacterPlacement.ExitOnFloor(Body,transform.position,origin,
                        transform.rotation,PlacementMask);
                    Body.enabled = true;
                    bodyOff = false;
                    Body.Move(Vector3.down * .06f);
                }
                RestoreAll(false);
                CooldownRemaining = Settings.Cooldown;
            }
            UndoConstantBones();
            ovActive = ovFading = false;
            ovWeight = freePoseLeft = hitStopLeft = 0f;
            invokeBuffered = false;
        }

        public void RestoreAll(bool countIt)
        {
            if (State == Phase.Ready && !hidden && !lockedLocomotion && !bodyOff && !lockOwned) return;
            if (countIt) AbortCount++;
            if (bodyOff && Body) { Body.enabled = true; bodyOff = false; }
            HidePlayer(false);
            UnlockLocomotion();
            RestoreCamera();
            if (lockOwned && Invocation) Invocation.ExternalLock = false;
            lockOwned = false;
            if (ovActive) FadeOverlay(Settings ? Settings.BlendOut : .2f);
            invokeBuffered = false; freePoseLeft = 0f;
            State = Phase.Ready; stateTime = 0f;
            if (Settings) CooldownRemaining = Mathf.Max(CooldownRemaining, Settings.Cooldown * .5f);
            target = null; targetRoot = null;
            Finished?.Invoke();
        }

        void LockLocomotion()
        {
            if (lockedLocomotion || !Locomotion.enabled) return;
            Locomotion.enabled = false; lockedLocomotion = true;
        }

        void UnlockLocomotion()
        {
            if (!lockedLocomotion || !Locomotion) { lockedLocomotion = false; return; }
            bool moving = move != null && move.enabled && move.ReadValue<Vector2>().sqrMagnitude > .01f;
            Locomotion.ResetAfterExternalAction(moving, 0f, Body && !Body.isGrounded);
            Locomotion.enabled = true; lockedLocomotion = false;
        }

        void RestoreCamera()
        {
            if (OrbitCamera && savedSharpness >= 0f) OrbitCamera.followSharpness = savedSharpness;
            savedSharpness = -1f;
        }

        void HidePlayer(bool hide)
        {
            if (hide == hidden) return;
            if (hide)
            {
                hiddenRenderers.Clear();
                var weapon = Invocation && Invocation.Weapon ? Invocation.Weapon.transform : null;
                foreach (var r in Animator.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && (!weapon || !r.transform.IsChildOf(weapon))) { r.enabled = false; hiddenRenderers.Add(r); }
            }
            else
            {
                foreach (var r in hiddenRenderers) if (r) r.enabled = true;
                hiddenRenderers.Clear();
            }
            hidden = hide;
        }

        // ------------------------------------------------------------------ superposición de clips
        // Igual que la Z de espada: el clip se muestrea sobre la pose del Animator en LateUpdate, mezclado por peso; al
        // cambiar de clip se funde desde la última pose escrita (preparación -> puñetazo en PunchCrossfade s).
        Transform[] bones; Transform hips;
        Vector3[] cachePos, writtenPos, fromPos; Quaternion[] cacheRot, writtenRot, fromRot; bool wrote, haveFrom;
        AnimationClip ovClip; float ovTime, ovSpeed, ovWeight, ovIn, ovEnd = -1f, xfade, xfadeTotal; bool ovActive, ovFading;
        public float OverlayTime => ovTime;
        public float OverlayWeight => ovActive ? ovWeight : 0f;

        void CollectBones()
        {
            var list = new List<Transform>();
            var weapon = Invocation && Invocation.Weapon ? Invocation.Weapon.transform : null;
            foreach (var t in Animator.GetComponentsInChildren<Transform>(true))
            {
                if (t == Animator.transform || (weapon && t.IsChildOf(weapon))) continue;
                list.Add(t);
                if (t.name == "Hips" && !hips) hips = t;
            }
            bones = list.ToArray();
            cachePos = new Vector3[bones.Length]; writtenPos = new Vector3[bones.Length]; fromPos = new Vector3[bones.Length];
            cacheRot = new Quaternion[bones.Length]; writtenRot = new Quaternion[bones.Length]; fromRot = new Quaternion[bones.Length];
        }

        void StartOverlay(AnimationClip clip, float start, float speed, float blendIn, float crossfade)
        {
            bool continuing = ovActive && ovWeight > 0f && wrote;
            haveFrom = continuing && crossfade > 0f;
            if (haveFrom) { System.Array.Copy(writtenPos, fromPos, bones.Length); System.Array.Copy(writtenRot, fromRot, bones.Length); }
            xfade = xfadeTotal = haveFrom ? crossfade : 0f;
            ovClip = clip; ovTime = start; ovSpeed = speed; ovIn = blendIn; ovEnd = -1f; ovFading = false; ovActive = true;
            if (!continuing) ovWeight = blendIn <= 0f ? 1f : 0f;
        }

        void TickOverlay(float dt)
        {
            if (!ovActive) return;
            if (hitStopLeft > 0f) hitStopLeft -= dt;   // pose sostenida en el impacto
            else ovTime = Mathf.Min(ovTime + dt * ovSpeed, ovClip.length);
            if (xfade > 0f) xfade = Mathf.Max(0f, xfade - dt);
            if (ovEnd >= 0f && ovTime >= ovEnd - 1e-4f && State == Phase.Ready && !ovFading) FadeOverlay(Settings.BlendOut);
            float rate = ovFading ? dt / ovFadeTime : (ovIn > 0f ? dt / ovIn : 1f);
            ovWeight = Mathf.MoveTowards(ovWeight, ovFading ? 0f : 1f, rate);
            if (ovFading && ovWeight <= 0f) ovActive = false;
        }

        // huesos que el Animator no reescribe (curvas constantes) conservarían la pose superpuesta: se devuelven
        void UndoConstantBones()
        {
            if (!wrote) return;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (!b) continue;
                if (b.localRotation == writtenRot[i]) b.localRotation = cacheRot[i];
                if (b.localPosition == writtenPos[i]) b.localPosition = cachePos[i];
            }
            wrote = false;
        }

        void LateUpdate()
        {
            if (!ovActive || ovWeight <= 0f || !ovClip) return;
            for (int i = 0; i < bones.Length; i++) { cachePos[i] = bones[i].localPosition; cacheRot[i] = bones[i].localRotation; }
            Vector3 hipsBefore = hips ? hips.position : Vector3.zero;
            Transform root = Animator.transform;
            Vector3 rootPos = root.localPosition; Quaternion rootRot = root.localRotation; Vector3 rootScale = root.localScale;
            ovClip.SampleAnimation(Animator.gameObject, ovTime);
            root.localPosition = rootPos; root.localRotation = rootRot; root.localScale = rootScale;
            float w = Mathf.SmoothStep(0f, 1f, ovWeight);
            float x = haveFrom && xfadeTotal > 0f ? Mathf.SmoothStep(0f, 1f, xfade / xfadeTotal) : 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                Vector3 p = b.localPosition; Quaternion r = b.localRotation;
                if (x > 0f) { p = Vector3.Lerp(p, fromPos[i], x); r = Quaternion.Slerp(r, fromRot[i], x); }
                b.localPosition = Vector3.Lerp(cachePos[i], p, w);
                b.localRotation = Quaternion.Slerp(cacheRot[i], r, w);
                writtenPos[i] = b.localPosition; writtenRot[i] = b.localRotation;
            }
            if (hips)
            {   // el Armature está escalado x100: el desplazamiento horizontal de la cadera se anula en espacio mundo
                Vector3 drift = Vector3.ProjectOnPlane(hips.position - hipsBefore, Vector3.up);
                hips.position -= drift;
                int hi = System.Array.IndexOf(bones, hips);
                if (hi >= 0) writtenPos[hi] = hips.localPosition;
            }
            wrote = true;
        }
    }

    // Se instala sola en el jugador (el que tiene la Z de espada ACTIVA) al cargar una escena; no modifica escenas ni prefabs.
    // Si SwordThrowAbility está desactivada en la escena (p. ej. Nivel1_Volcan, sin Z todavía) no se instala.
    static class FistZBootstrap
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
            var settings = Resources.Load<FistZSettings>(FistZSettings.ResourcePath);
            if (!settings) return;
            foreach (var z in Object.FindObjectsByType<SwordThrowAbility>(FindObjectsInactive.Include))
            {
                if (!z || !z.enabled || z.GetComponent<FistZAbility>() || !z.Animator || !z.Body || !z.Locomotion || !z.Invocation) continue;
                var f = z.gameObject.AddComponent<FistZAbility>();   // Awake sin referencias: no hace nada todavía
                f.Settings = settings; f.Animator = z.Animator; f.Body = z.Body; f.Locomotion = z.Locomotion;
                f.Invocation = z.Invocation; f.SwordZ = z; f.OrbitCamera = z.OrbitCamera;
                if (!f.Init()) continue;
                if (!z.GetComponent<FistZFx>()) { var fx = z.gameObject.AddComponent<FistZFx>(); fx.Ability = f; fx.Bind(); }
            }
        }
    }
}
