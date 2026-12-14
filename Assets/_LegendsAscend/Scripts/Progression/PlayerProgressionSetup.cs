using LegendsAscend.Combat;
using LegendsAscend.UI.HUD;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>Runtime wiring for scenes built by code (Tower floors): adds the progression components once.</summary>
    public static class PlayerProgressionSetup
    {
        /// <summary>
        /// Adds PlayerProgression, PlayerMana, PlayerRespawn (optional) and the provisional XP HUD to the player root and
        /// links the existing HUD (HUDLevel/HUDVitals) if one is in the scene. Saved data is applied in PlayerProgression.Awake.
        /// Idempotent. Call it before the first frame of the player (e.g. right after instantiating it).
        /// </summary>
        public static PlayerProgression AttachTo(GameObject player, ProgressionSettings settings = null, bool withRespawn = false)
        {
            if (!player) return null;
            HUDLevel hudLevel = Object.FindAnyObjectByType<HUDLevel>();
            HUDVitals vitals = Object.FindAnyObjectByType<HUDVitals>();

            if (!player.TryGetComponent(out PlayerProgression progression))
            {
                progression = player.AddComponent<PlayerProgression>();
                progression.Configure(settings);
            }
            if (!player.TryGetComponent(out FragmentCombat _)) player.AddComponent<FragmentCombat>();
            if (hudLevel) progression.SetHud(hudLevel);

            if (!player.TryGetComponent(out PlayerMana mana)) mana = player.AddComponent<PlayerMana>();
            if (vitals) mana.SetHud(vitals);

            if (withRespawn && !player.TryGetComponent(out PlayerRespawn _))
            {
                var respawn = player.AddComponent<PlayerRespawn>();
                if (!respawn.Health) respawn.SetHealth(player.GetComponentInChildren<Health>());
            }
            if (!player.TryGetComponent(out ProgressionHud _)) player.AddComponent<ProgressionHud>();
            LegendsAscend.Story.PlayerControlWatchdog.Attach(player);   // safety net for stuck ability locks (27-11-2026)
            return progression;
        }
    }
}
