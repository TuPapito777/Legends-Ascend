using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SkillV;
using LegendsAscend.SwordCharge;
using LegendsAscend.SwordFlash;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Safety net + diagnosis for the bug reported on 27-11-2026 («a veces no me deja atacar, las habilidades se quedan
    /// cargando, ni los básicos»). Several abilities save another component's <c>enabled</c>, switch it off and restore
    /// the saved value later; StoryControls (level unlocks) also toggles them. When those overlap a component can be
    /// left off (or a lock left on) with no ability running. This component never starts or decides actions:
    /// - after <see cref="IdleSeconds"/> with every action idle, it puts the combat components back to what is allowed
    ///   (StoryControls.Current, or what was enabled at spawn without it), re-enables the locomotion and clears the sword ExternalLock;
    /// - when C or V stay active longer than <see cref="StuckSeconds"/> it aborts them (Z has its own RestoreAll).
    /// Every correction is logged as a warning so the real cause can be found. Provisional until the locks are unified.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerControlWatchdog : MonoBehaviour
    {
        public float IdleSeconds = 0.3f;
        public float StuckSeconds = 8f;

        ProtagonistaTestLocomotion locomotion;
        SwordInvocationController invocation;
        SwordComboAttack combo;
        FistCombo.FistComboAttack fists;
        FistX.FistXAbility fistX;
        FistC.FistCAbility fistC;
        FistZ.FistZAbility fistZ;
        SwordFlashAbility flash;
        SwordThrowAbility throwZ;
        SwordChargeState charge;
        SkillVAbility power;
        AscensionTransformation ascension;
        StoryControls controls;
        Combat.CombatReaction reaction;
        Combat.Health health;
        AscensionTaunt.AscensionTaunt taunt;
        Personajes.PersonajeJugable hero;
        float idleFor, flashBusy, powerBusy, comboBusy;
        StoryKeys initial;   // without StoryControls: what was enabled when the player appeared

        public int Corrections { get; private set; }

        public static PlayerControlWatchdog Attach(GameObject player)
        {
            if (!player) return null;
            var w = player.GetComponent<PlayerControlWatchdog>();
            return w ? w : player.AddComponent<PlayerControlWatchdog>();
        }

        void Start()
        {
            locomotion = GetComponentInChildren<ProtagonistaTestLocomotion>(true);
            invocation = GetComponentInChildren<SwordInvocationController>(true);
            combo = GetComponentInChildren<SwordComboAttack>(true);
            fists = GetComponentInChildren<FistCombo.FistComboAttack>(true);
            fistX = GetComponentInChildren<FistX.FistXAbility>(true);
            fistC = GetComponentInChildren<FistC.FistCAbility>(true);
            fistZ = GetComponentInChildren<FistZ.FistZAbility>(true);
            flash = GetComponentInChildren<SwordFlashAbility>(true);
            throwZ = GetComponentInChildren<SwordThrowAbility>(true);
            charge = GetComponentInChildren<SwordChargeState>(true);
            power = GetComponentInChildren<SkillVAbility>(true);
            ascension = GetComponentInChildren<AscensionTransformation>(true);
            reaction = GetComponent<Combat.CombatReaction>();
            health = GetComponent<Combat.Health>();
            taunt = GetComponent<AscensionTaunt.AscensionTaunt>();
            hero = GetComponent<Personajes.PersonajeJugable>();
            initial = Bit(invocation, StoryKeys.Sword) | Bit(combo, StoryKeys.Combo) | Bit(flash, StoryKeys.Flash) |
                      Bit(throwZ, StoryKeys.Throw) | Bit(charge, StoryKeys.Charge) | Bit(power, StoryKeys.PowerSlash);
        }

        static StoryKeys Bit(Behaviour b, StoryKeys flag) => b && b.enabled ? flag : StoryKeys.None;

        void Update()
        {
            float dt = Time.deltaTime;            // paused (timeScale 0): nothing advances
            if (dt <= 0f) return;
            if (!controls) controls = GetComponent<StoryControls>();

            if ((health && !health.IsAlive) || (reaction && reaction.Locked) ||
                (hero && !hero.Controlado) || (taunt && taunt.Playing) ||
                (controls && !controls.Allows(StoryKeys.Move)) || Personajes.CambioPersonaje.Volando)
            {
                idleFor = 0f;
                return;
            }
            bool flashOn = flash && flash.State != SwordFlashAbility.Phase.Ready;
            bool powerOn = power && power.IsActive;
            bool comboOn = combo && combo.IsAttacking;
            bool throwOn = throwZ && throwZ.State != SwordThrowAbility.ZState.Equipped;
            bool busy = flashOn || powerOn || comboOn || throwOn || (controls && controls.DragonAttacking) ||
                        (fists && fists.IsAttacking) || (fistC && fistC.Active) ||
                        (fistZ && fistZ.State != FistZ.FistZAbility.Phase.Ready) ||
                        (fistX && fistX.State != FistX.FistXAbility.Phase.Ready) ||
                        (invocation && invocation.IsInvoking) ||
                        (ascension && ascension.State == AscensionState.Transforming);

            flashBusy = flashOn ? flashBusy + dt : 0f;
            powerBusy = powerOn ? powerBusy + dt : 0f;
            comboBusy = comboOn ? comboBusy + dt : 0f;
            if (flashBusy > StuckSeconds) { Warn($"C atascada en {flash.State}: Abort"); flash.Abort(); flashBusy = 0f; }
            if (powerBusy > StuckSeconds) { Warn($"V atascada en {power.State}: Abort"); power.Abort(); powerBusy = 0f; }
            if (comboBusy > StuckSeconds && combo.isActiveAndEnabled && !combo.IsExternal)
            { Warn("combo atascado atacando: reinicio"); combo.enabled = false; combo.enabled = true; comboBusy = 0f; }

            idleFor = busy ? 0f : idleFor + dt;
            if (idleFor < IdleSeconds) return;
            idleFor = 0f;                         // re-check at most every IdleSeconds

            StoryKeys allowed = controls ? controls.Current : initial;
            Fix(invocation, allowed, StoryKeys.Sword, "R (espada)");
            Fix(combo, allowed, StoryKeys.Combo, "combo");
            Fix(flash, allowed, StoryKeys.Flash, "C");
            Fix(throwZ, allowed, StoryKeys.Throw, "Z");
            Fix(charge, allowed, StoryKeys.Charge, "X");
            Fix(power, allowed, StoryKeys.PowerSlash, "V");
            if (locomotion && !locomotion.enabled) { Warn("locomoción desactivada sin acción en curso"); locomotion.enabled = true; }
            if (invocation && invocation.IsEquipped && invocation.Weapon && !invocation.Weapon.IsHeld)
            {
                Warn("espada sin portador tras terminar la habilidad");
                invocation.Weapon.AttachToHand();
            }
            if (invocation && invocation.ExternalLock) { Warn("ExternalLock de la espada puesto sin acción en curso"); invocation.ExternalLock = false; }
            // 02-12 (auditoría Codex): una habilidad que acabe sin limpiar la entrada forzada dejaba al jugador sin WASD;
            // solo se limpia si la historia permite moverse (StoryControls fija Vector2.zero a propósito en las escenas sin control)
            if (locomotion && locomotion.ExternalMoveInput.HasValue && (allowed & StoryKeys.Move) != 0)
            { Warn("entrada de movimiento forzada sin acción en curso"); locomotion.ExternalMoveInput = null; }
        }

        void Fix(Behaviour b, StoryKeys allowed, StoryKeys flag, string label)
        {
            if (!b) return;
            bool want = (allowed & flag) != 0;
            if (b.enabled == want) return;
            Warn($"{label} estaba {(b.enabled ? "activado" : "desactivado")} sin acción en curso");
            b.enabled = want;
        }

        void Warn(string what)
        {
            Corrections++;
            Debug.LogWarning($"[PlayerControlWatchdog] {what} (t={Time.time:0.0}). Corregido.", this);
        }
    }
}
