using LegendsAscend.Combat;
using LegendsAscend.Progression;
using UnityEngine;

namespace LegendsAscend.Pickups
{
    /// <summary>
    /// Reglas de los recogibles, separadas de la presentación para poder probarlas sin Play Mode.
    /// Consumibles: no se gastan si no restaurarían nada (recurso lleno o jugador muerto).
    /// </summary>
    public static class PickupEffects
    {
        public static bool IsUnique(PickupKind kind) => kind != PickupKind.ManaFlask && kind != PickupKind.BloodPotion;

        public static bool CanApply(PickupKind kind, PlayerProgression player)
        {
            if (!player) return false;
            switch (kind)
            {
                case PickupKind.ManaFlask:
                    var mana = PlayerLookup.Find<PlayerMana>(player);
                    return mana && mana.Current < mana.Maximum - 0.01f;
                case PickupKind.BloodPotion:
                    var hp = PlayerLookup.Find<Health>(player);
                    return hp && hp.IsAlive && hp.CurrentHealth < hp.MaximumHealth - 0.01f;
                case PickupKind.CrystalHeart:
                    var h = PlayerLookup.Find<Health>(player);
                    return !h || h.IsAlive;
                default: return true;
            }
        }

        /// <summary>Aplica el efecto y devuelve el texto del aviso (vacío si no se aplicó).</summary>
        public static string Apply(PickupKind kind, PlayerProgression player, int amount, float restoreFraction, int xp, int coins)
        {
            if (!CanApply(kind, player)) return "";
            amount = Mathf.Max(1, amount);
            restoreFraction = Mathf.Clamp01(float.IsNaN(restoreFraction) ? 0f : restoreFraction);
            switch (kind)
            {
                case PickupKind.SkillStone:
                    player.Fragments.AddStones(amount);
                    return amount > 1 ? $"+{amount} Piedras Mágicas" : "+1 Piedra Mágica";
                case PickupKind.StoneFragment:
                    player.Fragments.AddFragments(amount);
                    return $"+{amount} Fragmento{(amount > 1 ? "s" : "")} de Piedra";
                case PickupKind.ManaFlask:
                    PlayerLookup.Find<PlayerMana>(player).RestoreFraction(restoreFraction);
                    return "Maná restaurado";
                case PickupKind.BloodPotion:
                    var hp = PlayerLookup.Find<Health>(player);
                    hp.Heal(hp.MaximumHealth * restoreFraction);
                    return "Vida restaurada";
                case PickupKind.CrystalHeart:
                    var h = PlayerLookup.Find<Health>(player); if (h && h.IsAlive) h.RestoreFull();
                    var m = PlayerLookup.Find<PlayerMana>(player); if (m) m.RestoreFull();
                    return "Corazón de Cristal: vida y maná al máximo";
                case PickupKind.PortalFragment:
                    if (xp > 0) player.AwardXp(xp);
                    if (coins > 0) player.AddCoins(coins);
                    return $"Esquirla del Portal (+{xp} XP, +{coins} monedas)";
            }
            return "";
        }
    }
}
