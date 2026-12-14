using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Testing
{
    /// <summary>
    /// PRUEBA de presentación de los personajes del Capítulo 1 (escena Test_PersonajesCap1, CHAR-CAP1, 04-12-2026).
    /// Solo cambia estados del Animator: sin IA, sin daño, sin mover la raíz.
    ///  · 1–9: pone a TODOS en el mismo grupo de estado a la vez. Repetir la tecla pasa a la variante siguiente del grupo.
    ///  · 0: recorre todos los grupos y variantes en bucle (0 otra vez lo detiene).
    /// Si a un personaje le falta un estado se usa otra variante del grupo o, en último caso, Idle.
    /// </summary>
    public sealed class Cap1PresentationKeys : MonoBehaviour
    {
        public enum Kind { Humano, Bestia }

        [Serializable]
        public struct Actor
        {
            public Animator animator;
            public Kind kind;
        }

        [SerializeField] Actor[] actors = Array.Empty<Actor>();
        [SerializeField, Min(0f)] float crossFade = 0.12f;
        [Tooltip("Tiempo mínimo de cada paso del bucle (s).")]
        [SerializeField, Min(0.5f)] float cycleMinStep = 2f;
        [Tooltip("Pausa añadida a la duración del clip más largo en cada paso del bucle (s).")]
        [SerializeField, Min(0f)] float cycleHold = 0.5f;

        public static readonly string[] SlotNames =
        {
            "Reposo", "Carrera", "Salto", "Golpe", "Espada / ataque 2",
            "Reacción al golpe", "Guardia", "Crítico / muerte", "Provocación / rugido"
        };

        // Nombres de estado de Cap1_Humano_Prueba.controller y Cap1_Bestia_Prueba.controller.
        static readonly string[][] HumanSlots =
        {
            new[] { "Idle" },
            new[] { "FastRun", "RunStop" },
            new[] { "JumpStart", "RunningJump" },
            new[] { "FistZPunch" },
            new[] { "SwordA1" },
            new[] { "ReactRetarget", "ReactMirror" },
            new[] { "BlockIdle", "BlockReact" },
            new[] { "CritBackFall" },
            new[] { "Taunt" },
        };

        static readonly string[][] BeastSlots =
        {
            new[] { "Idle" },
            new[] { "Run", "Walk" },
            new[] { "Leap" },
            new[] { "Attack1" },
            new[] { "Attack2", "Attack3" },
            new[] { "Hit" },
            new[] { "Idle" },
            new[] { "Death" },
            new[] { "Roar" },
        };

        int slot, variant;
        bool cycling;
        float stepEndsAt;
        int pendingMeasure;

        public int CurrentSlot => slot;
        public int CurrentVariant => variant;
        public bool Cycling => cycling;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < 9; i++)
                {
                    if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame)
                    {
                        cycling = false;
                        PlaySlot(i, i == slot ? variant + 1 : 0);
                    }
                }
                if (kb[Key.Digit0].wasPressedThisFrame || kb[Key.Numpad0].wasPressedThisFrame) SetCycling(!cycling);
            }

            if (!cycling) return;
            if (pendingMeasure > 0 && --pendingMeasure == 0) stepEndsAt = Time.time + StepDuration();
            if (pendingMeasure == 0 && Time.time >= stepEndsAt) NextCycleStep();
        }

        /// <summary>Pone a todos los personajes en el grupo <paramref name="slotIndex"/> (0–8), variante indicada.</summary>
        public void PlaySlot(int slotIndex, int variantIndex)
        {
            slot = Mathf.Clamp(slotIndex, 0, SlotNames.Length - 1);
            variant = variantIndex < MaxVariants(slot) ? Mathf.Max(0, variantIndex) : 0;
            foreach (var actor in actors)
            {
                if (actor.animator == null || !actor.animator.isActiveAndEnabled) continue;
                var state = Resolve(actor, slot, variant);
                actor.animator.CrossFadeInFixedTime(state, crossFade, 0, 0f);
            }
        }

        public void SetCycling(bool on)
        {
            cycling = on;
            if (!on) return;
            PlaySlot(0, 0);
            pendingMeasure = 2;
        }

        void NextCycleStep()
        {
            if (variant + 1 < MaxVariants(slot)) PlaySlot(slot, variant + 1);
            else PlaySlot((slot + 1) % SlotNames.Length, 0);
            pendingMeasure = 2; // la duración se mide cuando el Animator ya ha entrado en el estado nuevo
        }

        float StepDuration()
        {
            float longest = 0f;
            foreach (var actor in actors)
            {
                if (actor.animator == null) continue;
                var info = actor.animator.IsInTransition(0)
                    ? actor.animator.GetNextAnimatorStateInfo(0)
                    : actor.animator.GetCurrentAnimatorStateInfo(0);
                longest = Mathf.Max(longest, info.length);
            }
            return Mathf.Max(cycleMinStep, longest + cycleHold);
        }

        static int MaxVariants(int slotIndex) =>
            Mathf.Max(HumanSlots[slotIndex].Length, BeastSlots[slotIndex].Length);

        static string Resolve(Actor actor, int slotIndex, int variantIndex)
        {
            var options = actor.kind == Kind.Humano ? HumanSlots[slotIndex] : BeastSlots[slotIndex];
            for (int k = 0; k < options.Length; k++)
            {
                var name = options[(variantIndex + k) % options.Length];
                if (actor.animator.HasState(0, Animator.StringToHash(name))) return name;
            }
            return "Idle";
        }

        void OnGUI()
        {
            var text = $"Personajes Cap. 1 — {slot + 1}: {SlotNames[slot]} (variante {variant + 1}/{MaxVariants(slot)})" +
                       (cycling ? "   [bucle]" : "") +
                       "\n1 Reposo · 2 Carrera · 3 Salto · 4 Golpe · 5 Espada/ataque 2 · 6 Reacción · 7 Guardia · 8 Crítico/muerte · 9 Provocación" +
                       "\nRepetir tecla = variante siguiente · 0 = bucle";
            GUI.Label(new Rect(12, 10, 1100, 70), text);
        }
    }
}
