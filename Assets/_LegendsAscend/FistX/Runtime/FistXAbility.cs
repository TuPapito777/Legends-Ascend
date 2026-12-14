using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.FistCombo;
using LegendsAscend.FistZ;
using LegendsAscend.Player;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.FistX
{
    // X de puño del estilo Rayo (10-12-2026, petición del usuario). Con la espada guardada:
    //  1. Carga (mantener X): de pie, mirando hacia donde apunta la cámara. El brazo se levanta a cámara lenta con el
    //     principio del primer golpe (Punching (1)) hasta quedar cargado justo antes del puñetazo, y se mantiene ahí.
    //     En ChargeTime s llega a carga completa; se puede seguir manteniendo (rango máximo). El rango del teletransporte
    //     crece de MinRange a MaxRange con la carga; el destino es el punto del suelo al que apunta la cámara, limitado
    //     al rango y sin atravesar paredes.
    //  2. Al soltar: desaparece y viaja como un rayo (VanishTime) hasta DropHeight sobre el destino.
    //  3. Caída: baja al suelo en DropTime con el puñetazo del mismo clip; el puño llega al tocar el suelo.
    //  4. Impacto: daño en un radio que crece con la carga, «regalados» StunTime s; pausa corta y control devuelto.
    // Movimiento de la raíz: el teletransporte coloca la cápsula con el CharacterController apagado y comprobando espacio
    // libre (misma excepción documentada que las dos Z); la caída usa CharacterController.Move. La locomoción se pausa y se
    // devuelve siempre. Las animaciones se superponen en LateUpdate (sin tocar el Animator Controller) y la cadera nunca
    // toma desplazamiento horizontal. Los efectos (FistXFx) escuchan los eventos y leen la telemetría.
    [DefaultExecutionOrder(10121), DisallowMultipleComponent]
    public sealed class FistXAbility : MonoBehaviour
    {
        public enum Phase { Ready, Charging, Dash, Drop, Recover }

        public FistXSettings Settings;
        public Animator Animator;
        public CharacterController Body;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public SwordThrowAbility SwordZ;
        public ProtagonistaOrbitCamera OrbitCamera;

        // ---- telemetría (solo lectura) ----
        public Phase State { get; private set; } = Phase.Ready;
        public float CooldownRemaining { get; private set; }
        /// <summary>Carga 0..1 (1 = completa).</summary>
        public float Charge { get; private set; }
        public float HoldTime { get; private set; }
        public float Range => Settings ? Mathf.Lerp(Settings.MinRange, Settings.MaxRange, Charge) : 0f;
        public float Radius => Settings ? Mathf.Lerp(Settings.MinRadius, Settings.MaxRadius, Charge) : 0f;
        /// <summary>Punto del suelo al que se teletransportará (válido mientras carga).</summary>
        public Vector3 AimPoint { get; private set; }
        public Vector3 Origin { get; private set; }
        public Vector3 Landing { get; private set; }
        public float ReleasedCharge { get; private set; }
        public int Uses { get; private set; }
        public int HitCount { get; private set; }
        public int AbortCount { get; private set; }
        public float LastTravel { get; private set; }
        public bool PlayerHidden => hidden;
        public bool InputHeld => xAction != null && xAction.IsPressed();
        public float InputValue => xAction != null ? xAction.ReadValue<float>() : 0f;
        public const string AttackName = "Fist.X";

        // ---- eventos de presentación (nunca cambian reglas) ----
        public event System.Action ChargeStarted;
        public event System.Action ChargeFull;
        public event System.Action<Vector3, Vector3, float> Released;   // desde (pies), hasta (pies en el aire), carga
        public event System.Action<Vector3> Reappeared;                 // pies en el aire
        public event System.Action<Vector3, float, int, float> Impact;   // punto del suelo, radio, receptores, carga
        public event System.Action Finished;

        InputAction xAction, move;
        float stateTime, vertical, savedSharpness = -1f, hitStopLeft, dropFrom, dropTo;
        bool lockedLocomotion, hidden, bodyOff, lockOwned, fullSent;
        uint swingId;
        Health ownHealth; CombatReaction ownReaction; FistZAbility fistZ; FistComboAttack fists;
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        Collider[] overlap = new Collider[32];
        RaycastHit[] hits = new RaycastHit[24];

        Presentation.MagicAudio sounds;

        void Awake()
        {
            sounds = Presentation.MagicAudio.For(this);
            if (Animator && Body && Locomotion && Invocation) Init();
        }

        public bool Init()
        {
            if (xAction != null) return true;
            if (!Settings) Settings = Resources.Load<FistXSettings>(FistXSettings.ResourcePath);
            if (!Settings || !Settings.PunchClip || !Animator || !Body || !Locomotion || !Invocation)
            { Debug.LogError("FistXAbility: referencias incompletas (Settings en Resources/" + FistXSettings.ResourcePath + ")", this); enabled = false; return false; }
            ownHealth = GetComponent<Health>(); ownReaction = GetComponent<CombatReaction>();
            xAction = new InputAction("Fist X", InputActionType.Button, Settings.Binding);
            move = new InputAction("Fist X Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            CollectBones();
            if (isActiveAndEnabled) { xAction.Enable(); move.Enable(); }
            return true;
        }

        void OnEnable() { xAction?.Enable(); move?.Enable(); }
        void OnDisable() { xAction?.Disable(); move?.Disable(); RestoreAll(false); }
        void OnDestroy() { xAction?.Dispose(); move?.Dispose(); }

        bool CanStart => BlockReason == null;

        /// <summary>Por qué no puede empezar ahora (null = puede). Diagnóstico para QA.</summary>
        public string BlockReason
        {
            get
            {
                if (!fistZ) fistZ = GetComponent<FistZAbility>();
                if (!fists) fists = GetComponent<FistComboAttack>();
                if (CooldownRemaining > 0f) return "cooldown";
                if (State != Phase.Ready) return "estado " + State;
                if (Invocation.IsEquipped || Invocation.IsInvoking || Invocation.ExternalLock) return "espada";
                if (SwordZ && SwordZ.State != SwordThrowAbility.ZState.Equipped) return "Z de espada " + SwordZ.State;
                if (fistZ && fistZ.State != FistZAbility.Phase.Ready) return "Z de puño";
                if (fists && fists.IsAttacking) return "combo";
                if (!Locomotion.enabled || !Body.enabled) return "locomoción apagada";
                if (Locomotion.IsWallRunning || Locomotion.IsVaulting || Locomotion.IsRolling || Locomotion.IsMantling || Locomotion.IsClimbing) return "maniobra";
                if ((ownHealth && !ownHealth.IsAlive) || (ownReaction && ownReaction.Locked)) return "herido";
                return null;
            }
        }

        void Update()
        {
            if (xAction == null || Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            UndoConstantBones();
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            if (State == Phase.Ready)
            {
                if (xAction.WasPressedThisFrame() && CanStart) BeginCharge();
                TickOverlay(dt);
                return;
            }
            stateTime += dt;
            bool hurt = (ownHealth && !ownHealth.IsAlive) || (State == Phase.Charging && ownReaction && ownReaction.Locked);
            bool timeout = State != Phase.Charging && stateTime > Settings.StateTimeout;
            if (hurt || timeout) { RestoreAll(true); TickOverlay(dt); return; }
            switch (State)
            {
                case Phase.Charging: TickCharge(dt); break;
                case Phase.Dash: TickDash(); break;
                case Phase.Drop: TickDrop(dt); break;
                case Phase.Recover: Gravity(dt); if (stateTime >= Settings.RecoverTime) Finish(); break;
            }
            TickOverlay(dt);
        }

        // ------------------------------------------------------------------ carga
        void BeginCharge()
        {
            if(!LegendsAscend.Progression.HeroResources.Ren(this,6))return;
            Uses++; swingId++; struck.Clear(); fullSent = false;
            HoldTime = 0f; Charge = 0f; Origin = transform.position;
            Invocation.ExternalLock = true; lockOwned = true;
            vertical = Locomotion.IsAirborne ? Locomotion.VerticalVelocity : -2f;
            LockLocomotion();
            if (OrbitCamera && Settings.CameraFollowSharpness > 0f && savedSharpness < 0f)
            { savedSharpness = OrbitCamera.followSharpness; OrbitCamera.followSharpness = Settings.CameraFollowSharpness; }
            AimPoint = ComputeAim(Range);
            StartOverlay(Settings.PunchClip, Settings.ChargePoseStart, 0f, Settings.PoseBlendIn, 0f);
            SetState(Phase.Charging);
            sounds.Charge(true);
            ChargeStarted?.Invoke();
        }

        void TickCharge(float dt)
        {
            Gravity(dt);
            HoldTime += dt;
            Charge = Mathf.Clamp01(HoldTime / Settings.ChargeTime);
            if (Charge >= 1f && !fullSent) { fullSent = true; ChargeFull?.Invoke(); }
            // el brazo se levanta a cámara lenta hasta quedar cargado (sigue a la carga, se mantiene al máximo)
            ovTime = Mathf.Lerp(Settings.ChargePoseStart, Settings.ChargePoseEnd, Mathf.SmoothStep(0f, 1f, Charge));
            AimPoint = ComputeAim(Range);
            Face(AimPoint - transform.position);
            if (!xAction.IsPressed() || HoldTime >= Settings.MaxHold) Release();
        }

        // destino: a «range» metros en la dirección horizontal de la cámara, sobre el suelo y sin atravesar paredes
        Vector3 ComputeAim(float range)
        {
            Vector3 pos = transform.position;
            var cam = Camera.main;
            Vector3 fwd = Vector3.ProjectOnPlane(cam ? cam.transform.forward : transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = transform.forward;
            fwd.Normalize();
            // La carga da el alcance máximo. Inclinar la cámara hacia el suelo acerca el destino.
            if (cam && cam.transform.forward.y < -.03f)
            {
                var ray = cam.ViewportPointToRay(ProtagonistaOrbitCamera.AimViewport(cam));
                var floor = new Plane(Vector3.up,pos);
                if (floor.Raycast(ray,out float t))
                    range = Mathf.Min(range,Mathf.Max(1.6f,Vector3.Dot(ray.GetPoint(t)-pos,fwd)));
            }
            Vector3 wanted = pos + fwd * range;
            // sin atravesar paredes: se recorta delante del primer obstáculo a la altura del pecho
            Vector3 chest = pos + Vector3.up * 1f;
            Vector3 to = Vector3.ProjectOnPlane(wanted - pos, Vector3.up);
            float len = to.magnitude;
            if (len > .1f && SphereBlocked(chest, to / len, len, out float stop)) wanted = pos + to / len * Mathf.Max(.5f, stop - .6f);
            return Ground(wanted, out Vector3 g) ? g : new Vector3(wanted.x, pos.y, wanted.z);
        }

        bool SphereBlocked(Vector3 from, Vector3 dir, float dist, out float stop)
        {
            stop = dist;
            int n = Physics.SphereCastNonAlloc(from, .3f, dir, hits, dist, Settings.AimMask, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (!c || c.transform.IsChildOf(transform) || hits[i].distance <= 0f) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;   // un enemigo no tapa el destino
                if (hits[i].distance < stop) { stop = hits[i].distance; any = true; }
            }
            return any;
        }

        bool Ground(Vector3 p, out Vector3 g)
        {
            g = p;
            float up = 3f, down = Locomotion.IsAirborne ? 48f : 8f, best = float.MinValue; bool found = false;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * up, Vector3.down, hits, up + down, Settings.AimMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (!c || c.transform.IsChildOf(transform) || hits[i].normal.y < .6f) continue;
                if (c.GetComponentInParent<IDamageable>() != null) continue;
                if (hits[i].point.y > best) { best = hits[i].point.y; found = true; }
            }
            if (found) g = new Vector3(p.x, best, p.z);
            return found;
        }

        // ------------------------------------------------------------------ teletransporte y caída
        void Release()
        {
            ReleasedCharge = Charge;
            Vector3 ground = AimPoint;
            Quaternion face = FacingTo(ground - transform.position);
            if (!CharacterPlacement.TryUpright(Body, ground, face, PlacementMask, Body.height + .2f, out Vector3 at)) at = transform.position;
            // altura del salto, menos si hay techo
            float height = Settings.DropHeight;
            if (Physics.Raycast(at + Vector3.up * (Body.height * .9f), Vector3.up, out RaycastHit roof, height + .3f, PlacementMask, QueryTriggerInteraction.Ignore))
                height = Mathf.Max(0f, roof.distance - .3f);
            dropTo = at.y; dropFrom = at.y + height;
            Landing = at;
            Vector3 air = new Vector3(at.x, dropFrom, at.z);
            LastTravel = Vector3.Distance(Origin, at);
            sounds.Release(Settings.VanishTime + Settings.DropTime);
            Released?.Invoke(transform.position, air, ReleasedCharge);   // antes de ocultar: los efectos copian la pose
            HidePlayer(true); Body.enabled = false; bodyOff = true;
            transform.rotation = face;
            SetState(Phase.Dash);
        }

        void TickDash()
        {
            if (stateTime < Settings.VanishTime)
            {
                // La cámara sigue el impulso entre los dos puntos ya validados.
                float t = Mathf.SmoothStep(0,1,stateTime / Settings.VanishTime);
                transform.position = Vector3.Lerp(Origin,new Vector3(Landing.x,dropFrom,Landing.z),t);
                return;
            }
            Vector3 air = new Vector3(Landing.x, dropFrom, Landing.z);
            transform.position = air;
            Body.enabled = true; bodyOff = false;
            HidePlayer(false);
            vertical = 0f;
            Reappeared?.Invoke(air);
            SetState(Phase.Drop);
        }

        void TickDrop(float dt)
        {
            float t = Mathf.Clamp01(stateTime / Settings.DropTime);
            // el puñetazo avanza con la caída: el puño llega justo al tocar el suelo
            ovTime = Mathf.Lerp(Settings.ChargePoseEnd, Settings.ImpactTime, t);
            float targetY = Mathf.Lerp(dropFrom, dropTo, t * t);
            float dy = targetY - transform.position.y;
            if (dy < 0f) Body.Move(Vector3.up * dy);
            bool landed = (Body.isGrounded && t > .3f) || t >= 1f;
            if (!landed && stateTime < Settings.DropTime * 2f) return;
            if (!Body.isGrounded) Body.Move(Vector3.down * 2f);   // asienta en el suelo
            ovTime = Settings.ImpactTime;
            ApplyImpact();
            hitStopLeft = Settings.HitStop;
            ovSpeed = 1f;   // el resto del puñetazo sigue a velocidad normal tras la pausa
            SetState(Phase.Recover);
        }

        void ApplyImpact()
        {
            Vector3 point = transform.position;
            float radius = Mathf.Lerp(Settings.MinRadius, Settings.MaxRadius, ReleasedCharge);
            float damage = Mathf.Lerp(Settings.MinDamage, Settings.MaxDamage, ReleasedCharge);
            int n = Physics.OverlapSphereNonAlloc(point + Vector3.up * .6f, radius, overlap, ~0, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(point + Vector3.up * .6f, radius, ~0, QueryTriggerInteraction.Collide); n = overlap.Length; }
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                var d = overlap[i] ? overlap[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || !struck.Add(d)) continue;
                var report = d.TakeDamage(new DamageRequest(gameObject, swingId, AttackName, damage, overlap[i].ClosestPoint(point + Vector3.up)));
                if (!report.Applied) continue;
                count++;
                var reaction = d.DamageRoot.GetComponentInParent<CombatReaction>();
                if (reaction && d.IsAlive && Settings.StunTime > 0f) reaction.Capture(Settings.StunTime);
            }
            HitCount += count;
            sounds.Blast(true);
            Impact?.Invoke(point, radius, count, ReleasedCharge);
        }

        void Finish()
        {
            UnlockLocomotion();
            RestoreCamera();
            if (lockOwned && Invocation) Invocation.ExternalLock = false;
            lockOwned = false;
            if (ovActive) FadeOverlay(Settings.BlendOut);
            SetState(Phase.Ready);
            Charge = 0f;
            CooldownRemaining = Settings.Cooldown;
            Finished?.Invoke();
        }

        /// <summary>Red de seguridad: jugador visible, cápsula activa, control y cámara devueltos.</summary>
        internal void ExitForPower()
        {
            if (State != Phase.Ready)
            {
                if (bodyOff)
                {
                    transform.position = CharacterPlacement.ExitOnFloor(Body,transform.position,Origin,
                        transform.rotation,PlacementMask);
                    Body.enabled = true;
                    bodyOff = false;
                    Body.Move(Vector3.down * .06f);
                }
                else if (State == Phase.Drop && Body.enabled)
                {
                    // Terminar el descenso con colisiones sin llamar a ApplyImpact.
                    Body.Move(Vector3.down * Mathf.Clamp(transform.position.y-dropTo+.06f,.06f,Settings.DropHeight+.1f));
                }
                RestoreAll(false);
                CooldownRemaining = Settings.Cooldown;
            }
            UndoConstantBones();
            ovActive = ovFading = false;
            ovWeight = hitStopLeft = 0f;
        }

        public void RestoreAll(bool countIt)
        {
            if (State == Phase.Ready && !hidden && !lockedLocomotion && !bodyOff && !lockOwned) return;
            if (sounds) sounds.CancelCharge();
            if (countIt) AbortCount++;
            if (bodyOff && Body) { transform.position = Origin; Body.enabled = true; bodyOff = false; }
            HidePlayer(false);
            UnlockLocomotion();
            RestoreCamera();
            if (lockOwned && Invocation) Invocation.ExternalLock = false;
            lockOwned = false;
            if (ovActive) FadeOverlay(Settings ? Settings.BlendOut : .2f);
            State = Phase.Ready; stateTime = 0f; Charge = 0f;
            if (Settings) CooldownRemaining = Mathf.Max(CooldownRemaining, Settings.Cooldown * .5f);
            Finished?.Invoke();
        }

        // ------------------------------------------------------------------ común
        void SetState(Phase p) { State = p; stateTime = 0f; }

        void Gravity(float dt)
        {
            if (!Body.enabled) return;
            vertical = Locomotion.SkillVerticalStep(vertical, dt);
            var flags = Body.Move(Vector3.up * (vertical * dt));
            if ((flags & CollisionFlags.Above) != 0 && vertical > 0) vertical = 0;
        }

        static Quaternion FacingTo(Vector3 dir)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            return Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward, Vector3.up);
        }

        void Face(Vector3 dir)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (dir.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 720f * Time.deltaTime);
        }

        int PlacementMask
        {
            get
            {
                int mask = 0;
                for (int layer = 0; layer < 32; layer++) if (!Physics.GetIgnoreLayerCollision(gameObject.layer, layer)) mask |= 1 << layer;
                return mask;
            }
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
            Locomotion.ResumeAfterSkill(moving, vertical);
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

        // ------------------------------------------------------------------ superposición del clip (igual que la Z de puño)
        Transform[] bones; Transform hips;
        Vector3[] cachePos, writtenPos; Quaternion[] cacheRot, writtenRot; bool wrote;
        AnimationClip ovClip; float ovTime, ovSpeed, ovWeight, ovIn, ovFadeTime = .2f; bool ovActive, ovFading;
        public float OverlayTime => ovTime;
        /// <summary>Centro del cuerpo para los efectos: la cadera animada (sube con el salto de la carga) o 0,95 m sobre los pies.</summary>
        public Vector3 BodyCenter => hips ? hips.position + Vector3.up * .12f : transform.position + Vector3.up * .95f;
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
            cachePos = new Vector3[bones.Length]; writtenPos = new Vector3[bones.Length];
            cacheRot = new Quaternion[bones.Length]; writtenRot = new Quaternion[bones.Length];
        }

        void StartOverlay(AnimationClip clip, float start, float speed, float blendIn, float crossfade)
        {
            bool continuing = ovActive && ovWeight > 0f && wrote;
            ovClip = clip; ovTime = start; ovSpeed = speed; ovIn = blendIn; ovFading = false; ovActive = true;
            if (!continuing) ovWeight = blendIn <= 0f ? 1f : 0f;
        }

        void FadeOverlay(float seconds) { ovFading = true; ovFadeTime = Mathf.Max(.01f, seconds); }

        void TickOverlay(float dt)
        {
            if (!ovActive) return;
            if (hitStopLeft > 0f) hitStopLeft -= dt;
            else if (State == Phase.Recover || State == Phase.Ready) ovTime = Mathf.Min(ovTime + dt * ovSpeed, ovClip.length);
            float rate = ovFading ? dt / ovFadeTime : (ovIn > 0f ? dt / ovIn : 1f);
            ovWeight = Mathf.MoveTowards(ovWeight, ovFading ? 0f : 1f, rate);
            if (ovFading && ovWeight <= 0f) ovActive = false;
        }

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
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                b.localPosition = Vector3.Lerp(cachePos[i], b.localPosition, w);
                b.localRotation = Quaternion.Slerp(cacheRot[i], b.localRotation, w);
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

    // Se instala sola junto a la Z de puño (en el jugador que tiene la Z de espada ACTIVA); no modifica escenas ni prefabs.
    static class FistXBootstrap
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
            var settings = Resources.Load<FistXSettings>(FistXSettings.ResourcePath);
            if (!settings) return;
            foreach (var z in Object.FindObjectsByType<SwordThrowAbility>(FindObjectsInactive.Include))
            {
                if (!z || !z.enabled || z.GetComponent<FistXAbility>() || !z.Animator || !z.Body || !z.Locomotion || !z.Invocation) continue;
                var f = z.gameObject.AddComponent<FistXAbility>();
                f.Settings = settings; f.Animator = z.Animator; f.Body = z.Body; f.Locomotion = z.Locomotion;
                f.Invocation = z.Invocation; f.SwordZ = z; f.OrbitCamera = z.OrbitCamera;
                if (!f.Init()) continue;
                if (!z.GetComponent<FistXFx>()) { var fx = z.gameObject.AddComponent<FistXFx>(); fx.Ability = f; fx.Bind(); }
            }
        }
    }
}
