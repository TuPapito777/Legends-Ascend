using LegendsAscend.Combat.Powers.Dragon;
using LegendsAscend.FistCombo;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Combat.Styles
{
    // Antes de los lectores de Z/X/C/V. Una orden reemplaza la anterior y nunca mueve la raíz.
    [DefaultExecutionOrder(-110), DisallowMultipleComponent]
    public sealed class CombatModeSwitch : MonoBehaviour
    {
        internal SwordInvocationController Invocation;
        internal bool DragonBasics;
        public int PendingMode { get; private set; }
        internal bool LinkedPress => clickFrame == Time.frameCount;
        int clickFrame = -1;
        float clickUntil = -1;
        bool linked;
        SwordComboAttack sword;
        DragonBasicCombo dragon;
        FistComboAttack fists;
        FistC.FistCAbility dodge;
        FistX.FistXAbility storm;
        FistZ.FistZAbility bolt;
        SwordFlash.SwordFlashAbility flash;
        SwordCharge.SwordChargeState charge;
        SkillV.SkillVAbility ultimate;
        AscensionTaunt.AscensionTaunt taunt;
        SwordThrowAbility thrown;
        CombatReaction reaction;
        Health health;

        void Bind()
        {
            sword = GetComponent<SwordComboAttack>();
            dragon = GetComponent<DragonBasicCombo>();
            fists = GetComponent<FistComboAttack>();
            dodge = GetComponent<FistC.FistCAbility>();
            storm = GetComponent<FistX.FistXAbility>();
            bolt = GetComponent<FistZ.FistZAbility>();
            flash = GetComponent<SwordFlash.SwordFlashAbility>();
            charge = GetComponent<SwordCharge.SwordChargeState>();
            ultimate = GetComponent<SkillV.SkillVAbility>();
            taunt = GetComponent<AscensionTaunt.AscensionTaunt>();
            thrown = GetComponent<SwordThrowAbility>();
            reaction = GetComponent<CombatReaction>();
            health = GetComponent<Health>();
        }

        internal void Clear()
        {
            PendingMode = 0;
            linked = false;
            clickUntil = -1;
        }

        void OnDisable() => Clear();

        void Update()
        {
            if (!Invocation || !Invocation.isActiveAndEnabled || Time.timeScale <= 0f) return;
            // La Z apaga el lector de básicos mientras la espada está fuera de la mano.
            // Recuperarla antes de leer X/C/V o el ataque, sin gastar la entrada ni devolver el cooldown.
            if (thrown && thrown.SwordAway && Invocation.IsEquipped && (!reaction || !reaction.Locked) &&
                (!health || health.IsAlive) && !Personajes.CambioPersonaje.Volando)
            {
                var kb = Keyboard.current;
                bool basic = Mouse.current?.leftButton.wasPressedThisFrame == true &&
                             sword && (!sword.RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked);
                bool skill = kb != null && (kb.xKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame);
                if (basic || skill)
                {
                    thrown.ExitForCombat();
                    if (basic) clickFrame = Time.frameCount;
                }
            }
            int input = Invocation.ManualMode;
            if (input != 0) Request(input);
            else if (PendingMode != 0) Resolve();
            else if (Invocation.IsInvoking && (Invocation.SkillPressed || (sword && sword.LightPressedThisFrame && (!sword.RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked))))
                Invocation.GrabNow();
        }

        public bool Request(int mode)
        {
            if (!Invocation || !Invocation.isActiveAndEnabled || Time.timeScale <= 0f) return false;
            if (!sword || !fists || !dragon) Bind();
            mode = mode == 2 ? 2 : 1;
            if ((Invocation.IsEquipped || Invocation.IsInvoking) == (mode == 2))
            {
                Clear();
                return true;
            }
            if (mode != PendingMode) Clear();
            PendingMode = mode;
            Resolve();
            return true;
        }

        void Resolve()
        {
            if (health && !health.IsAlive) { Clear(); return; }
            bool power = PendingMode == 2;
            if (sword && sword.LightPressedThisFrame && (!sword.RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked))
                clickUntil = Time.time + .18f;
            // Cada habilidad libera sus propios recursos antes de entregar el control.
            // Una reacción a daño sigue perteneciendo al receptor del golpe.
            if (reaction && reaction.Locked) return;
            if (taunt && taunt.Playing)
            {
                linked = true;
                taunt.ExitForModeSwitch();
            }
            if (power && !linked) linked = Invocation.SkillPressed;
            if (power)
            {
                linked |= (fists && fists.IsAttacking) || (dodge && dodge.Active) ||
                          (storm && storm.State != FistX.FistXAbility.Phase.Ready) ||
                          (bolt && bolt.State != FistZ.FistZAbility.Phase.Ready);
                if (fists) fists.ExitForPower();
                if (dodge) dodge.ExitForPower();
                if (storm) storm.ExitForPower();
                if (bolt) bolt.ExitForPower();
            }
            else
            {
                if (ultimate) ultimate.ExitForCombat();
                if (flash) flash.ExitForCombat();
                if (thrown) thrown.ExitForCombat();
                if (charge) charge.ExitForCombat();
                if (dragon && dragon.IsAttacking)
                {
                    // Su OnDisable libera el grafo, los golpes pendientes y únicamente su propio bloqueo.
                    dragon.enabled = false;
                    dragon.enabled = true;
                }
                if (sword) sword.ExitForCombat();
            }
            if (Invocation.ExternalLock || !Invocation.Body.enabled || (power && !Invocation.CanDraw))
            {
                linked = true;
                return;
            }
            if (!power) Invocation.DismissNow();
            if (dragon && dragon.Equipped != (power && DragonBasics) &&
                !dragon.TrySetEquipped(power && DragonBasics)) return;
            if (power)
            {
                if (!Invocation.RequestInvoke()) return;
                if (linked || Time.time <= clickUntil) Invocation.GrabNow();
            }

            if (Time.time <= clickUntil) clickFrame = Time.frameCount;
            Clear();
        }
    }
}
