using System;
using LegendsAscend.SkillV;
using LegendsAscend.SwordCharge;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.SwordFlash;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>Keys allowed in a story scene (Docs/HISTORIA_CAPITULO_1.md §6).</summary>
    [Flags]
    public enum StoryKeys
    {
        None = 0,
        Move = 1,        // WASD, Control (correr/caminar), Space (and the camera)
        Sword = 2,       // 1 / 2
        Combo = 4,       // left click
        Flash = 8,       // C
        Throw = 16,      // Z
        Charge = 32,     // X
        Ascension = 64,  // Y
        PowerSlash = 128,// V
        Combat = Sword | Combo | Flash | Throw | Charge,
        All = Move | Combat | Ascension | PowerSlash,
    }

    /// <summary>
    /// Enables/disables the player's existing controllers per story scene without touching their internals:
    /// movement is frozen through the locomotion's external input override, abilities by toggling their component.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public sealed class StoryControls : MonoBehaviour
    {
        public ProtagonistaTestLocomotion Locomotion;
        public ProtagonistaOrbitCamera OrbitCamera;
        public Behaviour Invocation, Combo, Flash, Throw, Charge, PowerSlash, Ascension;

        public StoryKeys Current { get; private set; } = StoryKeys.All;
        bool jumpWasEnabled = true;

        public static StoryControls Create(GameObject player, ProtagonistaOrbitCamera camera)
        {
            var c = player.AddComponent<StoryControls>();
            c.Locomotion = player.GetComponentInChildren<ProtagonistaTestLocomotion>(true);
            c.OrbitCamera = camera;
            c.Invocation = player.GetComponentInChildren<SwordInvocationController>(true);
            c.Combo = player.GetComponentInChildren<SwordComboAttack>(true);
            c.Flash = player.GetComponentInChildren<SwordFlashAbility>(true);
            c.Throw = player.GetComponentInChildren<SwordThrowAbility>(true);
            c.Charge = player.GetComponentInChildren<SwordChargeState>(true);
            c.PowerSlash = player.GetComponentInChildren<SkillVAbility>(true);
            c.Ascension = player.GetComponentInChildren<AscensionTransformation>(true);
            if (c.Locomotion) c.jumpWasEnabled = c.Locomotion.enableJump;
            return c;
        }

        public void Apply(StoryKeys keys)
        {
            Current = keys;
            bool move = (keys & StoryKeys.Move) != 0;
            if (Locomotion)
            {
                Locomotion.ExternalMoveInput = move ? (Vector2?)null : Vector2.zero;
                Locomotion.enableJump = move && jumpWasEnabled;
            }
            if (OrbitCamera) OrbitCamera.inputEnabled = move;
            Set(Invocation, keys, StoryKeys.Sword);
            Set(Combo, keys, StoryKeys.Combo);
            Set(Flash, keys, StoryKeys.Flash);
            Set(Throw, keys, StoryKeys.Throw);
            Set(Charge, keys, StoryKeys.Charge);
            Set(PowerSlash, keys, StoryKeys.PowerSlash);
            Set(Ascension, keys, StoryKeys.Ascension);
            Set(fists, keys, StoryKeys.Combo);
            RestrictFists();
        }

        public bool Allows(StoryKeys key) => (Current & key) == key;

        /// <summary>
        /// Adds <paramref name="keys"/> to <see cref="Current"/> without touching any component's enabled (level unlocks
        /// mid-ability; the caller enables the new components). PlayerControlWatchdog reads Current as the allowed set.
        /// </summary>
        public void Allow(StoryKeys keys) { Current |= keys; }

        // Los permisos del mismo botón son independientes en Dragón y Rayo.
        FistZ.FistZAbility fistZ;
        FistX.FistXAbility fistX;
        FistC.FistCAbility fistC;
        FistCombo.FistComboAttack fists;
        StoryKeys lightning = StoryKeys.All;
        void Awake()
        {
            fistZ = GetComponentInChildren<FistZ.FistZAbility>(true);
            fistX = GetComponentInChildren<FistX.FistXAbility>(true);
            fistC = GetComponentInChildren<FistC.FistCAbility>(true);
            fists = GetComponentInChildren<FistCombo.FistComboAttack>(true);
        }

        internal void SetLightning(StoryKeys skills)
        {
            lightning = skills;
            Set(fistZ, Current & lightning, StoryKeys.Throw);
            Set(fistX, Current & lightning, StoryKeys.Charge);
            Set(fistC, Current & lightning, StoryKeys.Flash);
        }

        Combat.Powers.Dragon.DragonBasicCombo dragon;
        internal bool DragonAttacking => dragon && dragon.IsAttacking;

        internal void UseDragonPower()
        {
            if (!Combo) return;
            if (Invocation is SwordInvocationController owner && owner.Modes)
                owner.Modes.DragonBasics = true;
            dragon = Combo.GetComponent<Combat.Powers.Dragon.DragonBasicCombo>();
            if (!dragon) dragon = Combo.gameObject.AddComponent<Combat.Powers.Dragon.DragonBasicCombo>();
        }

        void Update()
        {
            RestrictFists();
            if (!dragon || !dragon.isActiveAndEnabled || dragon.IsAttacking) return;
            bool equipped = (SwordEquipped || (Invocation is SwordInvocationController s && s.IsInvoking)) &&
                            Allows(StoryKeys.Combo | StoryKeys.Sword);
            if (dragon.Equipped != equipped) dragon.TrySetEquipped(equipped);
        }
        void LateUpdate() { RestrictFists(); }
        void RestrictFists()
        {
            var allowed = Current & lightning;
            if (fistZ && (allowed & StoryKeys.Throw) == 0) fistZ.enabled = false;
            if (fistX && (allowed & StoryKeys.Charge) == 0) fistX.enabled = false;
            if (fistC && (allowed & StoryKeys.Flash) == 0) fistC.enabled = false;
        }
        public void Unlock(StoryKeys key)
        {
            Apply(Current | key);
            SetLightning(lightning);
        }
        static void Set(Behaviour b, StoryKeys keys, StoryKeys flag) { if (b) b.enabled = (keys & flag) != 0; }

        public bool SwordEquipped => Invocation is SwordInvocationController s && s.IsEquipped;
    }
}
