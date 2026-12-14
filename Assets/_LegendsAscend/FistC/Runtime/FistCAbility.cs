using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.FistCombo;
using LegendsAscend.FistX;
using LegendsAscend.FistZ;
using LegendsAscend.Player;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.FistC
{
    // Esquiva C del estilo Rayo (11-12-2026, petición del usuario; referencia «referencia dash rayo.mp4»). Con la espada
    // guardada (con espada la C es el Destello): esquiva hacia la dirección WASD relativa a la cámara con uno de los cuatro
    // Standing Dodge (adelante/atrás/izquierda/derecha respecto a hacia donde mira el personaje); sin entrada, atrás.
    // El personaje no gira. El cuerpo se mueve con CharacterController.Move (frena en paredes); la locomoción se pausa y se
    // devuelve siempre. El clip se superpone en LateUpdate como la X/Z de puño, anulando el desplazamiento horizontal de la
    // cadera. Inmune solo durante el desplazamiento. Los rayos arcoíris están en FistCFx.
    [DefaultExecutionOrder(10122), DisallowMultipleComponent]
    public sealed class FistCAbility : MonoBehaviour, IDamageProtection
    {
        public enum Dir { Forward, Backward, Left, Right }

        public FistCSettings Settings;
        [Min(.05f)] public float contactStun=.42f;
        readonly Collider[] contacts=new Collider[24];
        public Animator Animator;
        public CharacterController Body;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public SwordThrowAbility SwordZ;
        public ProtagonistaOrbitCamera OrbitCamera;

        LightningBodyFx bolt;
        float oldFollow;
        public bool BlocksDamage => this && isActiveAndEnabled && Active;
        public bool Active { get; private set; }
        public Dir Direction { get; private set; }
        public Vector3 MoveDirection { get; private set; }
        public float CooldownRemaining { get; private set; }
        public float Traveled { get; private set; }
        public int Uses { get; private set; }
        public float Progress => Active && clip ? Mathf.Clamp01(time / clip.length) : 0f;
        public Vector3 BodyCenter => hips ? hips.position + Vector3.up * .1f : transform.position + Vector3.up * .95f;

        public event System.Action<Dir, Vector3> Started;   // dirección, sentido en mundo
        public event System.Action Finished;

        InputAction cAction, move;
        AnimationClip clip; float time, moved, vertical, weight;
        bool locked, fading, moving;
        // Una segunda pulsación reserva una sola esquiva y conserva su dirección al soltar WASD.
        Vector2? queuedDodge;
        Health ownHealth; CombatReaction ownReaction; FistZAbility fistZ; FistXAbility fistX; FistComboAttack fists;

        Presentation.MagicAudio sounds;

        void Awake()
        {
            sounds = Presentation.MagicAudio.For(this);
            if (Animator && Body && Locomotion && Invocation) Init();
        }

        public bool Init()
        {
            if (cAction != null) return true;
            if (!Settings) Settings = Resources.Load<FistCSettings>(FistCSettings.ResourcePath);
            if (!Settings || !Settings.Forward || !Settings.Backward || !Settings.Left || !Settings.Right || !Animator || !Body || !Locomotion || !Invocation)
            { Debug.LogError("FistCAbility: referencias incompletas (Settings en Resources/" + FistCSettings.ResourcePath + ")", this); enabled = false; return false; }
            bolt = LightningBodyFx.For(Animator);
            ownHealth = GetComponent<Health>(); ownReaction = GetComponent<CombatReaction>();
            cAction = new InputAction("Fist C", InputActionType.Button, Settings.Binding);
            move = new InputAction("Fist C Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            CollectBones();
            if (isActiveAndEnabled) { cAction.Enable(); move.Enable(); }
            return true;
        }

        void OnEnable() { cAction?.Enable(); move?.Enable(); }
        void OnDisable()
        {
            cAction?.Disable(); move?.Disable();
            End(true);
            ClearRecovery();
        }

        internal void ExitForPower()
        {
            if (Active) End(true);
            ClearRecovery();
        }

        void ClearRecovery()
        {
            queuedDodge = null;
            fading = false;
            weight = 0f;
            UndoConstantBones();
        }
        void OnDestroy() { cAction?.Dispose(); move?.Dispose(); }

        /// <summary>Por qué no puede empezar ahora (null = puede). Diagnóstico para QA.</summary>
        public string BlockReason
        {
            get
            {
                if (!fistZ) fistZ = GetComponent<FistZAbility>();
                if (!fistX) fistX = GetComponent<FistXAbility>();
                if (!fists) fists = GetComponent<FistComboAttack>();
                if (CooldownRemaining > 0f) return "cooldown";
                if (Active) return "esquivando";
                if (Invocation.IsEquipped || Invocation.IsInvoking || Invocation.ExternalLock) return "espada";
                if (SwordZ && SwordZ.State != SwordThrowAbility.ZState.Equipped) return "Z de espada";
                if (fistZ && fistZ.State != FistZAbility.Phase.Ready) return "Z de puño";
                if (fistX && fistX.State != FistXAbility.Phase.Ready) return "X de puño";
                if (fists && fists.IsAttacking) return "combo";
                if (!Locomotion.enabled || !Body.enabled) return "locomoción apagada";
                if (Locomotion.IsWallRunning || Locomotion.IsVaulting || Locomotion.IsRolling || Locomotion.IsMantling || Locomotion.IsClimbing) return "maniobra";
                if ((ownHealth && !ownHealth.IsAlive) || (ownReaction && ownReaction.Locked)) return "herido";
                return null;
            }
        }

        /// <summary>Esquiva hacia <paramref name="input"/> (x = derecha, y = adelante, relativo a la cámara). Para QA y para la tecla.</summary>
        public bool TryDodge(Vector2 input)
        {
            if (!isActiveAndEnabled || BlockReason != null) return false;
            if(!LegendsAscend.Progression.HeroResources.Ren(this,5))return false;
            Transform cam = OrbitCamera ? OrbitCamera.transform : (Camera.main ? Camera.main.transform : transform);
            Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            Vector3 dir = input.sqrMagnitude > .01f ? (fwd * input.y + right * input.x).normalized : -transform.forward;
            float ang = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), dir, Vector3.up);
            Direction = Mathf.Abs(ang) <= 45f ? Dir.Forward : Mathf.Abs(ang) >= 135f ? Dir.Backward : ang > 0f ? Dir.Right : Dir.Left;
            clip = Direction == Dir.Forward ? Settings.Forward : Direction == Dir.Backward ? Settings.Backward : Direction == Dir.Left ? Settings.Left : Settings.Right;
            queuedDodge = null;
            MoveDirection = dir; time = 0f; moved = 0f; Traveled = 0f;
            vertical = Locomotion.IsAirborne ? Locomotion.VerticalVelocity : -2f;
            weight = Settings.BlendIn <= 0f ? 1f : 0f; fading = false; moving = true; Active = true; Uses++;
            if (Locomotion.enabled) { Locomotion.enabled = false; locked = true; }
            if (ownHealth) ownHealth.EvadeProtection = this;
            if (OrbitCamera)
            {
                oldFollow = OrbitCamera.followSharpness;
                OrbitCamera.followSharpness = Mathf.Max(48f,oldFollow);
            }
            sounds.LightningDash();
            bolt.Begin(dir, true);
            Started?.Invoke(Direction, dir);
            return true;
        }

        void Update()
        {
            if (cAction == null || Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            UndoConstantBones();
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            if ((ownHealth && !ownHealth.IsAlive) || (ownReaction && ownReaction.Locked))
            {
                if (Active) End(false);
                ClearRecovery();
                return;
            }
            if (!Invocation.IsEquipped && !Invocation.IsInvoking && cAction.WasPressedThisFrame()) queuedDodge = move.ReadValue<Vector2>();
            if (!Active)
            {
                if (fading)
                {
                    weight = Mathf.MoveTowards(weight, 0f, dt / Mathf.Max(.01f, Settings.BlendOut));
                    if (weight <= 0f || !Locomotion.enabled || Invocation.IsInvoking || Invocation.IsEquipped)
                        fading = false;
                }
                if (queuedDodge.HasValue && CooldownRemaining <= 0f)
                {
                    Vector2 direction = queuedDodge.Value;
                    queuedDodge = null;
                    TryDodge(direction);
                }
                return;
            }
            time += dt * Settings.PlaybackSpeed;
            weight = Mathf.MoveTowards(weight, 1f, Settings.BlendIn > 0f ? dt / Settings.BlendIn : 1f);
            float moveTime = clip.length * Settings.MoveEnd;
            float s = 1f - Mathf.Pow(1f - Mathf.Clamp01(time / moveTime), Settings.EaseOut);
            float target = s * Settings.Distance;
            Vector3 step = Vector3.zero;
            if (moving && target > moved)
            {
                step = MoveDirection * (target - moved);
                moved = target;
            }
            vertical = Locomotion.SkillVerticalStep(vertical, dt);
            if (Body.enabled)
            {
                Vector3 before = transform.position;
                var flags = Body.Move(step + Vector3.up * (vertical * dt));
                if ((flags & CollisionFlags.Above) != 0 && vertical > 0) vertical = 0;
                if(step.sqrMagnitude>.00001f)
                {
                    var lift=Vector3.up*(Body.height*.5f);
                    int count=Physics.OverlapCapsuleNonAlloc(before+lift,transform.position+lift,.76f,contacts,~0,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<count;i++)
                    {
                        var cc=contacts[i].GetComponentInParent<Enemies.EnemyElectrocution>();
                        if(!cc || cc.Active)continue;
                        if(Physics.Linecast(before+lift,cc.transform.position+lift,out var wall,~0,QueryTriggerInteraction.Ignore)
                            && wall.collider.GetComponentInParent<Enemies.EnemyElectrocution>()!=cc)continue;
                        cc.Begin(this,transform,contactStun);
                    }
                }
                float got = Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude;
                Traveled += got;
                if (step.sqrMagnitude > 1e-6f && got < step.magnitude * Settings.BlockedRatio) moving = false;   // pared: termina la protección al detenerse
            }
            if (!moving || !Body.enabled || time >= moveTime) End(false);
        }

        void End(bool silent)
        {
            if (!Active) return;
            Active = false; moving = false; fading = !silent;
            weight = silent ? 0f : 1f;
            if (ownHealth && ReferenceEquals(ownHealth.EvadeProtection,this)) ownHealth.EvadeProtection = null;
            if (OrbitCamera) OrbitCamera.followSharpness = oldFollow;
            if (bolt) bolt.End(!silent);
            CooldownRemaining = Settings ? Settings.Cooldown : 0f;
            if (locked && Locomotion)
            {
                bool walking = move != null && move.enabled && move.ReadValue<Vector2>().sqrMagnitude > .01f;
                Locomotion.ResumeAfterSkill(walking, vertical);
                Locomotion.enabled = true;
            }
            locked = false;
            if (!silent) Finished?.Invoke();
        }

        // ------------------------------------------------------------------ superposición del clip (como la X de puño)
        Transform[] bones; Transform hips;
        Vector3[] cachePos, writtenPos; Quaternion[] cacheRot, writtenRot; bool wrote;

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
            if (!clip || weight <= 0f || (!Active && !fading)) return;
            for (int i = 0; i < bones.Length; i++) { cachePos[i] = bones[i].localPosition; cacheRot[i] = bones[i].localRotation; }
            Vector3 hipsBefore = hips ? hips.position : Vector3.zero;
            Transform root = Animator.transform;
            Vector3 rootPos = root.localPosition; Quaternion rootRot = root.localRotation; Vector3 rootScale = root.localScale;
            // La salida del clip se ve al recuperar la forma humana. No prolonga la inmunidad.
            float phase = Active
                ? Settings.RecoveryStart * Mathf.Clamp01(Progress / Settings.MoveEnd)
                : Mathf.Lerp(Settings.RecoveryStart, 1f, 1f - weight);
            clip.SampleAnimation(Animator.gameObject, phase * clip.length);
            root.localPosition = rootPos; root.localRotation = rootRot; root.localScale = rootScale;
            float w = Mathf.SmoothStep(0f, 1f, weight);
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                b.localPosition = Vector3.Lerp(cachePos[i], b.localPosition, w);
                b.localRotation = Quaternion.Slerp(cacheRot[i], b.localRotation, w);
                writtenPos[i] = b.localPosition; writtenRot[i] = b.localRotation;
            }
            if (hips)
            {   // Armature ×100: el desplazamiento horizontal de la cadera se anula en espacio mundo (lo pone el Move)
                Vector3 drift = Vector3.ProjectOnPlane(hips.position - hipsBefore, Vector3.up);
                hips.position -= drift;
                int hi = System.Array.IndexOf(bones, hips);
                if (hi >= 0) writtenPos[hi] = hips.localPosition;
            }
            wrote = true;
        }
    }

    // Se instala sola junto a la X de puño (en el jugador con la Z de espada activa); no modifica escenas ni prefabs.
    static class FistCBootstrap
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
            var settings = Resources.Load<FistCSettings>(FistCSettings.ResourcePath);
            if (!settings) return;
            foreach (var z in Object.FindObjectsByType<SwordThrowAbility>(FindObjectsInactive.Include))
            {
                if (!z || !z.enabled || z.GetComponent<FistCAbility>() || !z.Animator || !z.Body || !z.Locomotion || !z.Invocation) continue;
                var f = z.gameObject.AddComponent<FistCAbility>();
                f.Settings = settings; f.Animator = z.Animator; f.Body = z.Body; f.Locomotion = z.Locomotion;
                f.Invocation = z.Invocation; f.SwordZ = z; f.OrbitCamera = z.OrbitCamera;
                if (!f.Init()) continue;
                if (!z.GetComponent<FistCFx>()) { var fx = z.gameObject.AddComponent<FistCFx>(); fx.Ability = f; fx.Bind(); }
            }
        }
    }
}
