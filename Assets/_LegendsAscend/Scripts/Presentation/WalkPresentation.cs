using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LegendsAscend.Presentation
{
    /// <summary>
    /// Solo presentación: reproduce la animación de caminar por encima del Animator mientras la locomoción camina en el
    /// suelo. No edita ningún Animator Controller, no mueve al personaje y no decide nada del juego.
    /// Con la espada en la mano usa la variante armada (puño cerrado); el brazo al hombro lo pone SwordArmPoser.
    /// </summary>
    [DefaultExecutionOrder(260)]
    public sealed class WalkPresentation : MonoBehaviour
    {
        const string PlainPath = "Locomotion/Caminar", ArmedPath = "Locomotion/CaminarConEspada";
        [Min(0.01f)] public float BlendTime = 0.18f;
        [Tooltip("Velocidad (m/s) a la que los pies de la animación no patinan; se mide al generar el clip.")]
        [Min(0.1f)] public float StrideSpeed = 0.93f;
        [Tooltip("Clip propio de este personaje (p. ej. Zoe). Vacío = el de Ren en Resources/Locomotion; con clip propio StrideSpeed no se lee del archivo.")]
        public AnimationClip Clip;

        ProtagonistaTestLocomotion locomotion;
        CharacterController body;
        SwordInvocationController invocation;
        SwordComboAttack combo;
        SwordGuard guard;
        CombatReaction reaction;
        FistZ.FistZAbility fist;
        SkillV.SkillVAbility skillV;
        SwordFlash.SwordFlashAbility flash;
        SwordThrow.SwordThrowAbility thrown;
        AnimationClip plain, armed;
        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable plainPlayable, armedPlayable;
        float weight, armedWeight;
        double cycle;
        static readonly int Idle = Animator.StringToHash("Idle"), Run = Animator.StringToHash("Run"), RunStop = Animator.StringToHash("Run_Stop");

        public float Weight => weight;

        void Start()
        {
            locomotion = GetComponent<ProtagonistaTestLocomotion>();
            body = GetComponent<CharacterController>();
            plain = Clip ? Clip : Resources.Load<AnimationClip>(PlainPath);
            armed = Clip ? Clip : Resources.Load<AnimationClip>(ArmedPath);
            if (!locomotion || !locomotion.animator || !plain) { enabled = false; return; }
            if (!armed) armed = plain;
            var meta = Clip ? null : Resources.Load<TextAsset>("Locomotion/CaminarVelocidad");
            if (meta && float.TryParse(meta.text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float stride) && stride > 0.1f)
                StrideSpeed = stride;
            graph = PlayableGraph.Create(name + "_Walk");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "Walk", locomotion.animator);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            plainPlayable = AnimationClipPlayable.Create(graph, plain); armedPlayable = AnimationClipPlayable.Create(graph, armed);
            plainPlayable.SetApplyFootIK(false); armedPlayable.SetApplyFootIK(false);
            plainPlayable.SetSpeed(0); armedPlayable.SetSpeed(0);
            graph.Connect(plainPlayable, 0, mixer, 0); graph.Connect(armedPlayable, 0, mixer, 1);
            output.SetSourcePlayable(mixer);
            output.SetWeight(0f);
        }

        void OnDisable() { weight = 0f; if (graph.IsValid()) { output.SetWeight(0f); graph.Stop(); } }
        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

        // Los demás sistemas se añaden en distinto orden (algunos en tiempo de ejecución): se buscan al primer uso.
        void Find()
        {
            if (!invocation) invocation = GetComponent<SwordInvocationController>();
            if (!combo) combo = GetComponent<SwordComboAttack>();
            if (!guard) guard = GetComponent<SwordGuard>();
            if (!reaction) reaction = GetComponent<CombatReaction>();
            if (!fist) fist = GetComponent<FistZ.FistZAbility>();
            if (!skillV) skillV = GetComponent<SkillV.SkillVAbility>();
            if (!flash) flash = GetComponent<SwordFlash.SwordFlashAbility>();
            if (!thrown) thrown = GetComponent<SwordThrow.SwordThrowAbility>();
        }

        bool Acting =>
            (combo && combo.IsAttacking) || (guard && (guard.Weight > 0.01f || guard.IsReacting)) ||
            (reaction && (reaction.Locked || reaction.VisualWeight > 0.01f)) ||
            (fist && fist.State != FistZ.FistZAbility.Phase.Ready) || (skillV && skillV.IsActive) ||
            (flash && flash.State != SwordFlash.SwordFlashAbility.Phase.Ready) ||
            (thrown && (thrown.State == SwordThrow.SwordThrowAbility.ZState.Throwing || thrown.State == SwordThrow.SwordThrowAbility.ZState.Recalling ||
                        thrown.State == SwordThrow.SwordThrowAbility.ZState.DragonDash || thrown.State == SwordThrow.SwordThrowAbility.ZState.FinalAttack ||
                        thrown.State == SwordThrow.SwordThrowAbility.ZState.Teleport));

        void Update()
        {
            if (!graph.IsValid()) return;
            Find();
            var animator = locomotion.animator;
            float speed = locomotion.HorizontalVelocity.magnitude;
            var state = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            bool wanted = locomotion.enabled && locomotion.IsWalkGait && body && body.enabled && !locomotion.IsAirborne &&
                          !locomotion.IsWallRunning && !locomotion.IsVaulting && !locomotion.IsRolling && !locomotion.IsMantling &&
                          !locomotion.IsTurning && !locomotion.IsClimbing && speed > 0.2f && speed < locomotion.walkSpeed * 1.6f &&
                          (state == Idle || state == Run || state == RunStop) && !Acting;
            bool sword = invocation && invocation.IsEquipped && !invocation.IsInvoking && invocation.Weapon && invocation.Weapon.IsHeld;
            weight = Mathf.MoveTowards(weight, wanted ? 1f : 0f, Time.deltaTime / BlendTime);
            armedWeight = Mathf.MoveTowards(armedWeight, sword ? 1f : 0f, Time.deltaTime / BlendTime);
            if (weight <= 0f)
            {
                output.SetWeight(0f);
                if (graph.IsPlaying()) graph.Stop();
                cycle = 0d;
                return;
            }
            if (!graph.IsPlaying()) graph.Play();
            cycle = (cycle + Time.deltaTime * speed / StrideSpeed) % Mathf.Max(0.05f, plain.length);
            plainPlayable.SetTime(cycle); armedPlayable.SetTime(cycle);
            mixer.SetInputWeight(0, 1f - armedWeight); mixer.SetInputWeight(1, armedWeight);
            output.SetWeight(Mathf.SmoothStep(0f, 1f, weight));
        }
    }
}
