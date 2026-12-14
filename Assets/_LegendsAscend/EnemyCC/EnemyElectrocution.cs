using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using LegendsAscend.Combat;

namespace LegendsAscend.Enemies
{
    // Additive CC receiver. Damage still belongs to Health. No changes to existing abilities/controllers.
    [DefaultExecutionOrder(14000), DisallowMultipleComponent]
    public sealed class EnemyElectrocution : MonoBehaviour
    {
        public Health Health;
        public CombatReaction Reaction;
        public ForestCreatureBrain Brain;
        public ForestCreatureMotor Motor;
        public ForestCreatureCombo Combo;
        // Other AI drivers poll Active themselves instead of using ForestCreatureMotor.
        public bool IndependentBrain;
        public Animator Animator;
        public AnimationClip Loop;
        [Tooltip("Provisional maximum; energy loss, recall or death ends CC earlier."), Min(.05f)] public float Duration = 5f;
        [Min(.01f)] public float BlendIn = .08f, BlendOut = .14f;
        [Tooltip("Seconds the pose the enemy had (hit, knockdown, air) melts into the CC loop (provisional).")]
        [Min(.01f)] public float EntryBlend = .22f;
        [Tooltip("CC is always on the ground: an airborne receiver drops to the floor with this gravity (m/s², provisional).")]
        [Min(1f)] public float DropGravity = 60f;
        float dropSpeed, landedAt;
        /// <summary>The CC loop only plays on the floor: false while an airborne receiver is still dropping.</summary>
        public bool Landed { get; private set; }
        public bool Active { get; private set; }
        public int Starts { get; private set; }
        public float Weight { get; private set; }
        public float Elapsed { get; private set; }
        float limit;
        public Transform EnergySource { get; private set; }
        public Object Owner { get; private set; }
        /// <summary>
        /// 03-12-2026 (C «Juicio del Trueno», juggle del vídeo de referencia): el dueño sostiene el cuerpo en el aire y lo
        /// mueve con el mismo CharacterController; mientras dure no se aplica la caída y el bucle electrocutado se ve en
        /// el aire. Al soltarlo (false) vuelve la caída rápida de siempre. Se borra al terminar el CC.
        /// </summary>
        public bool Suspended { get; private set; }
        /// <summary>Set by the owner after Begin: hold the enemy without the CC visuals (mist/arcs). Reset on End. 03-12 user: C without the CC look.</summary>
        [System.NonSerialized] public bool Quiet;
        public CharacterController Body => Reaction ? Reaction.Body : null;
        [Tooltip("En el aire (Suspended) se ve el clip de vuelo de la reacción (CombatReactionSettings.FlyClip, «Flying Back Death»): entra hasta AirHoldEnd y se mantiene ahí; cada golpe lo rebobina un poco (AirJolt). Al soltarlo sigue el vuelo hasta el suelo y vuelve el bucle electrocutado. Provisional.")]
        [Min(0f)] public float AirHoldEnd = .4f;
        [Min(0f)] public float AirJoltRewind = .16f, AirBlend = .12f;
        public float AirWeight => airW;
        public void Suspend(bool on)
        {
            if (!Active) { Suspended = false; return; }
            if (on && !Suspended)
            {
                if (!Landed) { Landed = true; landedAt = Elapsed; }   // the pose melts into the graph in the air
                if (!airDrop) airTime = AirStart;
                airDrop = false;
            }
            if (!on && Suspended) { dropSpeed = 0f; airDrop = hasAir; }   // keeps flying until it touches the floor
            Suspended = on;
        }
        /// <summary>A blow while suspended: the flight pose is pushed back a little (reads as a new impact).</summary>
        public void AirJolt() { if (Suspended && hasAir) airTime = Mathf.Max(AirStart, airTime - AirJoltRewind); }
        float AirStart => Reaction && Reaction.Settings ? Reaction.Settings.FlyStart : 0f;
        float AirEnd => Reaction && Reaction.Settings ? Reaction.Settings.FlyEnd : 1f;
        AnimationMixerPlayable mixer; AnimationClipPlayable air; bool hasAir, airDrop; float airW, airTime;
        bool reactionOn, brainOn, motorOn, comboOn;
        PlayableGraph graph;
        bool graphPlaying, rootMotionWas;
        AnimationClipPlayable clip;
        AnimationPlayableOutput output;
        Transform[] bones;
        Vector3[] entryPositions;
        Quaternion[] entryRotations;

        public Transform FindBone(HumanBodyBones id)
        {
            if (!Animator) return null;
            if (Animator.isHuman) return Animator.GetBoneTransform(id);
            string name = id.ToString().Replace("Little", "Pinky");
            if (name.StartsWith("Left")) name = name.Insert(4, "_");
            else if (name.StartsWith("Right")) name = name.Insert(5, "_");
            foreach (var bone in bones ?? Animator.GetComponentsInChildren<Transform>(true))
                if (bone.name == name) return bone;
            return null;
        }

        void Awake()
        {
            if (!Health || !Animator || !Loop || !Reaction || (!IndependentBrain && (!Motor || !Brain || !Combo)))
            { Debug.LogError("EnemyElectrocution: incomplete references", this); enabled = false; return; }
            bones = Animator.GetComponentsInChildren<Transform>();
            entryPositions = new Vector3[bones.Length]; entryRotations = new Quaternion[bones.Length];
            graph = PlayableGraph.Create(name + "_Electrocution");
            clip = AnimationClipPlayable.Create(graph, Loop);
            clip.SetApplyFootIK(Animator.isHuman);
            // 03-12: second input = the reaction's flight clip, only while held in the air by C (see Suspend)
            mixer = AnimationMixerPlayable.Create(graph, 2);
            graph.Connect(clip, 0, mixer, 0); mixer.SetInputWeight(0, 1f);
            var fly = Reaction.Settings && Reaction.Settings.UseLaunchClips ? Reaction.Settings.FlyClip : null;
            if (fly) { air = AnimationClipPlayable.Create(graph, fly); air.SetApplyFootIK(false); air.SetSpeed(0); graph.Connect(air, 0, mixer, 1); hasAir = true; }
            mixer.SetInputWeight(1, 0f);
            output = AnimationPlayableOutput.Create(graph, "Electrocution", Animator);
            output.SetSourcePlayable(mixer);
            output.SetSortingOrder(30);
            output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
            output.SetWeight(0);
            // Not played until a CC starts: idle / locomotion / reactions stay 100% the creature's own Animator.
        }

        void OnEnable() { if (Health) Health.Changed += HealthChanged; }
        // Changed precedes Damaged/Died: restore the original death handler before lethal damage is dispatched.
        void HealthChanged(Health h) { if (!h.IsAlive) { End(); Weight = 0; if (output.IsOutputValid()) output.SetWeight(0); } }

        public bool Begin(Object owner, Transform source, float seconds=0)
        {
            if (!isActiveAndEnabled || !graph.IsValid() || !Health.IsAlive || !owner || !source) return false;
            if (Active) return Owner == owner; // A maintained connection never restarts the loop or duration.
            limit=seconds>0?Mathf.Min(seconds,Duration):Duration;
            for (int i = 0; i < bones.Length; i++) { entryPositions[i] = bones[i].localPosition; entryRotations[i] = bones[i].localRotation; }
            reactionOn = Reaction.enabled;
            // Release a pre-existing hit/capture first; it may restore actions it had interrupted.
            Reaction.enabled = false;
            if (!IndependentBrain)
            {
                brainOn = Brain.enabled; motorOn = Motor.enabled; comboOn = Combo.enabled;
                Combo.Cancel(); Combo.enabled = false; Brain.enabled = false; Motor.enabled = false;
            }
            Owner = owner; EnergySource = source; Active = true; Elapsed = 0; Starts++; dropSpeed = 0f;   // any launch velocity is discarded
            airDrop = false; airW = 0f; if (mixer.IsValid()) { mixer.SetInputWeight(0, 1f); mixer.SetInputWeight(1, 0f); }
            var body = Reaction ? Reaction.Body : null;
            Landed = !body || !body.enabled || body.isGrounded; landedAt = 0f;   // airborne: the CC loop waits for the floor
            clip.SetTime(0);
            if (!graphPlaying) { rootMotionWas = Animator.applyRootMotion; Animator.applyRootMotion = false; graph.Play(); graphPlaying = true; }
            return true;
        }

        public void End(Object owner) { if (Owner == owner) End(); }
        void End()
        {
            if (!Active) return;
            Active = false; Owner = null; EnergySource = null; Suspended = false; airDrop = false; Quiet = false;
            if (Reaction) Reaction.enabled = reactionOn;
            if (Brain) Brain.enabled = brainOn;
            if (Motor) Motor.enabled = motorOn;
            if (Combo) Combo.enabled = comboOn;
        }

        void Update()
        {
            if (Active)
            {
                Elapsed += Time.deltaTime;
                if (!Suspended) Ground(Time.deltaTime);
                TickAir(Time.deltaTime);
                if (!Owner || !EnergySource || !EnergySource.gameObject.activeInHierarchy || !Health.IsAlive || Elapsed >= limit) End();
            }
            Weight = Mathf.MoveTowards(Weight, Active && Landed ? 1 : 0, Time.deltaTime / Mathf.Max(.01f, Active ? BlendIn : BlendOut));
            if (output.IsOutputValid()) output.SetWeight(Weight);
            if (!Active && Weight <= 0f) StopGraph();
        }

        // Reaction and motor are paused during CC, so nothing else applies gravity: bring the receiver down fast with the
        // SAME CharacterController (collisions kept) and keep it pressed to the floor while the loop plays.
        void Ground(float dt)
        {
            var body = Reaction ? Reaction.Body : null;
            if (!body || !body.enabled) return;
            dropSpeed = body.isGrounded ? 2f : Mathf.Min(dropSpeed + DropGravity * dt, 30f);
            var flags = body.Move(Vector3.down * (dropSpeed * dt));
            if (!Landed && ((flags & CollisionFlags.Below) != 0 || body.isGrounded)) { Landed = true; landedAt = Elapsed; }
            if (airDrop && ((flags & CollisionFlags.Below) != 0 || body.isGrounded)) airDrop = false;   // on the floor: back to the loop
        }

        // flight pose while suspended (enters up to AirHoldEnd, then holds with a slight sway) and while falling after it
        void TickAir(float dt)
        {
            if (!hasAir || !mixer.IsValid()) return;
            bool on = Active && (Suspended || airDrop);
            if (Suspended) airTime = airTime < AirHoldEnd ? Mathf.Min(AirHoldEnd, airTime + dt) : AirHoldEnd + Mathf.Sin(Elapsed * 5f) * .015f;
            else if (airDrop) airTime = Mathf.Min(AirEnd, airTime + dt * 1.3f);
            airW = Mathf.MoveTowards(airW, on ? 1f : 0f, dt / Mathf.Max(.01f, AirBlend));
            air.SetTime(airTime);
            mixer.SetInputWeight(0, 1f - airW); mixer.SetInputWeight(1, airW);
        }

        // After the blend-out the overlay is fully removed and the creature's settings are restored.
        void StopGraph()
        {
            if (!graphPlaying) return;
            if (graph.IsValid()) graph.Stop();
            if (Animator) Animator.applyRootMotion = rootMotionWas;
            graphPlaying = false;
        }
        void OnDisable()
        {
            End(); Weight = 0;
            if (Health) Health.Changed -= HealthChanged;
            if (output.IsOutputValid()) output.SetWeight(0);
            StopGraph();
        }
        void LateUpdate()
        {
            // Preserve the actual visible attack/hit pose at entry even though its action has been cancelled.
            // the loop is already full weight underneath (BlendIn); the visible pose eases out of the entry pose over
            // EntryBlend with an ease-out curve (fast start, soft landing in the CC loop)
            // while dropping the entry pose is held; the melt into the loop starts on landing
            float since = Landed ? Elapsed - landedAt : 0f;
            if (!Active || since >= EntryBlend) return;
            float x = Mathf.Clamp01(since / Mathf.Max(.01f, EntryBlend));
            float t = 1f - (1f - x) * (1f - x) * (1f - x);
            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i] || bones[i] == Animator.transform) continue;
                bones[i].localPosition = Vector3.Lerp(entryPositions[i], bones[i].localPosition, t);
                bones[i].localRotation = Quaternion.Slerp(entryRotations[i], bones[i].localRotation, t);
            }
        }
        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
    }
}
