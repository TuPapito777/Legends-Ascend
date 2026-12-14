using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;

namespace LegendsAscend.AscensionTaunt
{
    // Transformación (Y) con Standing Taunt Battlecry, 04-12-2026, petición del usuario:
    //  - La misma animación con espada o sin ella (la espada sigue en la mano y se mueve con el brazo).
    //  - La transformación dura exactamente la animación: la línea de tiempo de AscensionTransformation se conduce
    //    desde el reloj del clip (Drive External) y termina (Ascended) cuando termina el clip.
    //  - Los efectos salen JUSTO en la mejor pose (brazos abiertos): la transformación arranca EffectLead s antes y su
    //    estallido (ExplosionAt) cae en BestPoseTime. Antes de la pose no hay efectos.
    //  - Inmune desde que empieza hasta que termina la animación (IDamageGuard en Health; delega en el bloqueo de espada
    //    fuera de esa ventana).
    //  - En el estallido, los enemigos muy cerca reciben un daño bajo y salen volando con su secuencia de lanzamiento
    //    (CombatReaction, LaunchForces «Ascension.Burst»).
    // Solo actúa sobre la tecla Y de AscensionTransformation (envuelve su StartGate); las cinemáticas que llaman a Play()
    // directamente siguen como antes. Con el personaje quieto: locomoción pausada y bloqueo externo de habilidades
    // (SwordInvocationController.ExternalLock) mientras dura; siempre se restaura.
    [DefaultExecutionOrder(10140), DisallowMultipleComponent]
    public sealed class AscensionTaunt : MonoBehaviour, IDamageGuard
    {
        public const string AttackName = "Ascension.Burst";

        public AscensionTauntSettings Settings;
        public AscensionTransformation Transformation;
        public Animator Animator;
        public CharacterController Body;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public SwordThrowAbility SwordZ;

        // ---- telemetría de QA ----
        public bool Playing => playing;
        public bool Immune => playing;
        public float ClipTime => clipTime;
        public bool EffectsStarted => vfxStarted;
        public int Uses { get; private set; }
        public int Bursts { get; private set; }
        public int Pushed { get; private set; }
        public int BlockedHits { get; private set; }
        public int Aborts { get; private set; }
        public float OverlayWeight => ovActive ? ovWeight : 0f;

        public event System.Action Began, BestPose, Ended;

        Health health; CombatReaction ownReaction; SwordComboAttack combo;
        IDamageGuard innerGuard; bool guardInstalled;
        System.Func<bool> prevGate, myGate;
        bool playing, vfxStarted, burstDone, lockedLocomotion, lockOwned, ready;
        float clipTime, vertical; uint swingId;
        readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        Collider[] overlap = new Collider[48];

        void Awake() { if (Animator && Body && Locomotion && Invocation && Transformation) Init(); }

        public bool Init()
        {
            if (ready) return true;
            if (!Settings) Settings = Resources.Load<AscensionTauntSettings>(AscensionTauntSettings.ResourcePath);
            if (!Settings || !Settings.TauntClip || !Animator || !Body || !Locomotion || !Invocation || !Transformation)
            { Debug.LogError("AscensionTaunt: referencias incompletas (Settings en Resources/" + AscensionTauntSettings.ResourcePath + ")", this); enabled = false; return false; }
            health = GetComponent<Health>(); ownReaction = GetComponent<CombatReaction>(); combo = GetComponent<SwordComboAttack>();
            myGate = Gate;
            CollectBones();
            ready = true;
            return true;
        }

        void OnDisable() { if (playing) Stop(true); UnwrapGate(); }
        void OnDestroy() { UnwrapGate(); }

        float Length => Settings.TauntClip.length;

        // ------------------------------------------------------------------ tecla Y (StartGate de AscensionTransformation)
        // Se envuelve cada cuadro: AscensionGameplay pone su propia puerta (barra llena) en su Start.
        void WrapGate()
        {
            if (!Transformation || Transformation.StartGate == myGate) return;
            prevGate = Transformation.StartGate;
            Transformation.StartGate = myGate;
        }

        void UnwrapGate()
        {
            if (Transformation && myGate != null && Transformation.StartGate == myGate) Transformation.StartGate = prevGate;
        }

        // Y pulsada: la transformación no arranca sola; arranca la animación y los efectos salen en la mejor pose.
        bool Gate()
        {
            if (playing) return false;
            if (prevGate != null && !prevGate()) return false;   // p. ej. la barra del dragón no está llena
            if (CanStart) Begin();
            return false;
        }

        bool CanStart =>
            Transformation.State == AscensionState.Base && !Transformation.Suppressed &&
            !Invocation.IsInvoking && !Invocation.ExternalLock && (!combo || !combo.IsAttacking) &&
            (!SwordZ || SwordZ.State == SwordThrowAbility.ZState.Equipped) &&
            Locomotion.enabled && Body.enabled && Body.isGrounded && !Locomotion.IsAirborne && !Locomotion.IsWallRunning &&
            !Locomotion.IsVaulting && !Locomotion.IsRolling && !Locomotion.IsMantling &&
            (!health || health.IsAlive) && (!ownReaction || !ownReaction.Locked);

        void Begin()
        {
            if(!LegendsAscend.Progression.HeroResources.Ren(this,20,true))return;
            Uses++; swingId++; struck.Clear();
            playing = true; vfxStarted = false; burstDone = false; clipTime = 0f; vertical = 0f;
            Invocation.ExternalLock = true; lockOwned = true;
            if (Locomotion.enabled) { Locomotion.enabled = false; lockedLocomotion = true; }
            InstallGuard();
            StartOverlay();
            Began?.Invoke();
        }

        void Update()
        {
            if (!ready) return;
            WrapGate();
            UndoConstantBones();
            float dt = Time.deltaTime;
            if (playing) TickTaunt(dt);
            TickOverlay(dt);
        }

        void TickTaunt(float dt)
        {
            if ((health && !health.IsAlive) || clipTime > Length + Settings.SafetyMargin) { Stop(true); return; }
            // alguien revirtió la transformación (cinemática, muerte del cuerpo visual...): se suelta todo
            if (vfxStarted && Transformation.State == AscensionState.Base) { Stop(true); return; }
            clipTime = Mathf.Min(clipTime + dt * Settings.PlaySpeed, Length);
            Gravity(dt);
            float best = Mathf.Min(Settings.BestPoseTime, Length);
            if (!vfxStarted && clipTime >= best - Settings.EffectLead)
            {
                vfxStarted = true;
                Transformation.Drive = AscensionDrive.External;
                Transformation.Play();
            }
            if (vfxStarted) Transformation.SetExternalTime(ProfileTime(best));
            if (!burstDone && clipTime >= best) { burstDone = true; Burst(); BestPose?.Invoke(); }
            if (clipTime >= Length - 1e-4f) Stop(false);
        }

        // reloj del clip -> reloj de la transformación: el estallido cae en la mejor pose y el final en el final del clip
        float ProfileTime(float best)
        {
            var p = Transformation.Profile;
            if (!p) return 0f;
            if (clipTime < best) return Mathf.Max(0f, p.ExplosionAt - (best - clipTime));
            float span = Mathf.Max(.01f, Length - best);
            return p.ExplosionAt + (clipTime - best) / span * Mathf.Max(0f, p.Duration - p.ExplosionAt);
        }

        internal void ExitForModeSwitch()
        {
            Stop(true);
            UndoConstantBones();
            ovActive = ovFading = false;
            ovWeight = 0f;
        }

        void Stop(bool abort)
        {
            if (!playing) return;
            playing = false;
            if (abort) Aborts++;
            if (vfxStarted && Transformation)
            {
                if (abort) Transformation.Revert();
                else if (Transformation.Profile) Transformation.SetExternalTime(Transformation.Profile.Duration);
                // de vuelta al reloj propio: llega a Ascended en este mismo cuadro y sigue su estado persistente
                Transformation.Drive = AscensionDrive.Clock;
            }
            RemoveGuard();
            if (lockedLocomotion && Locomotion)
            {
                Locomotion.ResetAfterExternalAction(false, 0f, Body && !Body.isGrounded);
                Locomotion.enabled = true;
            }
            lockedLocomotion = false;
            if (lockOwned && Invocation) Invocation.ExternalLock = false;
            lockOwned = false;
            ovFading = true;
            Ended?.Invoke();
        }

        void Gravity(float dt)
        {
            if (!Body.enabled) return;
            vertical = Body.isGrounded ? -2f : vertical + Locomotion.gravity * dt;
            Body.Move(Vector3.up * (vertical * dt));
        }

        // ------------------------------------------------------------------ inmunidad
        void InstallGuard()
        {
            if (!health || guardInstalled) return;
            innerGuard = null;
            foreach (var mb in health.GetComponents<MonoBehaviour>())
                if (mb != this && mb is IDamageGuard g) { innerGuard = g; break; }
            health.ConfigureGuard(this); guardInstalled = true;
        }

        void RemoveGuard()
        {
            if (!guardInstalled) return;
            if (health) health.ConfigureGuard(innerGuard);
            guardInstalled = false;
        }

        public bool TryGuard(DamageRequest request)
        {
            if (playing) { BlockedHits++; return true; }   // inmune toda la animación: sin daño ni reacción
            return innerGuard is Object o && o && innerGuard.TryGuard(request);
        }

        // ------------------------------------------------------------------ empuje
        void Burst()
        {
            Bursts++;
            if (Settings.PushRadius <= 0f) return;
            Vector3 c = transform.position;
            int n = Physics.OverlapSphereNonAlloc(c + Vector3.up * .9f, Settings.PushRadius, overlap, Settings.HitMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(c + Vector3.up * .9f, Settings.PushRadius, Settings.HitMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            for (int i = 0; i < n; i++)
            {
                var d = overlap[i] ? overlap[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || struck.Contains(d)) continue;
                Vector3 r = d.DamageRoot.position - c;
                if (Mathf.Abs(r.y) > Settings.PushHeight || Vector3.ProjectOnPlane(r, Vector3.up).magnitude > Settings.PushRadius) continue;
                struck.Add(d);
                var report = d.TakeDamage(new DamageRequest(gameObject, swingId, AttackName, Settings.PushDamage, overlap[i].ClosestPoint(c + Vector3.up * .9f)));
                if (report.Applied) Pushed++;
            }
        }

        // ------------------------------------------------------------------ animación superpuesta
        // Igual que la Z de puño: SampleAnimation sobre la pose del Animator en LateUpdate, sin tocar su controller;
        // la cadera nunca toma desplazamiento horizontal (el Armature está escalado x100: se anula en espacio mundo).
        Transform[] bones; Transform hips;
        Vector3[] cachePos, writtenPos; Quaternion[] cacheRot, writtenRot; bool wrote;
        float ovWeight; bool ovActive, ovFading;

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

        void StartOverlay()
        {
            if (!ovActive) ovWeight = 0f;
            ovActive = true; ovFading = false;
        }

        void TickOverlay(float dt)
        {
            if (!ovActive) return;
            float rate = ovFading ? dt / Settings.BlendOut : (Settings.BlendIn > 0f ? dt / Settings.BlendIn : 1f);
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
            if (!ready || !ovActive || ovWeight <= 0f) return;
            for (int i = 0; i < bones.Length; i++) { cachePos[i] = bones[i].localPosition; cacheRot[i] = bones[i].localRotation; }
            Vector3 hipsBefore = hips ? hips.position : Vector3.zero;
            Transform root = Animator.transform;
            Vector3 rootPos = root.localPosition; Quaternion rootRot = root.localRotation; Vector3 rootScale = root.localScale;
            Settings.TauntClip.SampleAnimation(Animator.gameObject, clipTime);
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
            {
                Vector3 drift = Vector3.ProjectOnPlane(hips.position - hipsBefore, Vector3.up);
                hips.position -= drift;
                int hi = System.Array.IndexOf(bones, hips);
                if (hi >= 0) writtenPos[hi] = hips.localPosition;
            }
            wrote = true;
        }
    }

    // Se instala sola en el jugador (el que tiene la Z de espada y la transformación) al cargar una escena.
    static class AscensionTauntBootstrap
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
            var settings = Resources.Load<AscensionTauntSettings>(AscensionTauntSettings.ResourcePath);
            if (!settings) return;
            foreach (var z in Object.FindObjectsByType<SwordThrowAbility>(FindObjectsInactive.Include))
            {
                if (!z || z.GetComponent<AscensionTaunt>() || !z.Animator || !z.Body || !z.Locomotion || !z.Invocation) continue;
                var tr = z.GetComponentInChildren<AscensionTransformation>(true);
                if (!tr) continue;
                var a = z.gameObject.AddComponent<AscensionTaunt>();
                a.Settings = settings; a.Transformation = tr; a.Animator = z.Animator; a.Body = z.Body;
                a.Locomotion = z.Locomotion; a.Invocation = z.Invocation; a.SwordZ = z;
                a.Init();
            }
        }
    }
}
