using System;
using UnityEngine;

namespace LegendsAscend.Pickups
{
    /// <summary>Objetos de exploración que el jugador encuentra por el mapa.</summary>
    public enum PickupKind
    {
        /// <summary>Piedra Mágica completa: se puede engarzar directamente en una habilidad (equivale a forjar 3 fragmentos).</summary>
        SkillStone = 0,
        /// <summary>Fragmento de Piedra: 3 se forjan en una Piedra Mágica.</summary>
        StoneFragment = 1,
        /// <summary>Frasco de maná azul: restaura una parte del maná. Reaparece.</summary>
        ManaFlask = 2,
        /// <summary>Poción de sangre: restaura una parte de la vida. Reaparece.</summary>
        BloodPotion = 3,
        /// <summary>Corazón de cristal: restaura toda la vida y el maná. Único por partida.</summary>
        CrystalHeart = 4,
        /// <summary>Esquirla del portal: reliquia de exploración (XP y monedas). Única por partida.</summary>
        PortalFragment = 5,
    }

    /// <summary>
    /// Evento estático para que otros sistemas reaccionen a las recogidas sin depender de este módulo
    /// (p. ej. la IA puede lanzar una emboscada cuando el jugador recoge un fragmento).
    /// Solo informa: nunca decide reglas desde aquí.
    /// </summary>
    public static class PickupEvents
    {
        /// <summary>(tipo, posición del objeto, raíz del jugador que lo recogió).</summary>
        public static event Action<PickupKind, Vector3, Transform> Collected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Collected = null; }

        internal static void Raise(PickupKind kind, Vector3 position, Transform player)
        {
            try { Collected?.Invoke(kind, position, player); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
