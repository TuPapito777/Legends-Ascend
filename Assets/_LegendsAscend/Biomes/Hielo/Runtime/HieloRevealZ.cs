using LegendsAscend.SwordThrow;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// Turns the Z ability into the way to see inside the caves. It only LISTENS to the public events of SwordThrowAbility
    /// (nothing in the player is modified): throwing the sword sends a short wave, where it sticks a big one, the thrown sword
    /// stays as a lantern, and the teleport and final blow flash again. Without the ability in the scene (temporary explorer),
    /// pressing Z gives one wave from the player. Provisional.
    /// </summary>
    [RequireComponent(typeof(HieloReveal))]
    public sealed class HieloRevealZ : MonoBehaviour
    {
        [Tooltip("Pausa entre pulsos cuando no hay habilidad Z en la escena (s).")]
        public float fallbackCooldown = 2.5f;

        private HieloReveal reveal;
        private SwordThrowAbility sword;
        private float nextSearch, nextFallback;
        private HieloCaveZone inside;

        private void Awake() => reveal = GetComponent<HieloReveal>();
        private void OnDisable() => Hook(null);

        private void Update()
        {
            Transform player = HieloCaveZone.Player;
            inside = HieloCaveZone.Current;
            if (!inside || !player) { reveal.Aura = null; reveal.Lantern = null; return; }
            reveal.Aura = player.position;

            if (!sword && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                Hook(FindFirstObjectByType<SwordThrowAbility>());
            }
            if (sword && sword.isActiveAndEnabled)
            {
                reveal.Lantern = sword.SwordAway ? sword.SwordPosition : (Vector3?)null;
                return;
            }
            reveal.Lantern = null;
            var kb = Keyboard.current;
            if (kb != null && kb.zKey.wasPressedThisFrame && Time.time >= nextFallback)
            {
                nextFallback = Time.time + fallbackCooldown;
                reveal.Emit(player.position + Vector3.up * 1.2f);
            }
        }

        private void Hook(SwordThrowAbility target)
        {
            if (sword == target) return;
            if (sword)
            {
                sword.SwordReleased -= Released; sword.SwordStuck -= Stuck; sword.TeleportArrived -= Arrived; sword.FinalImpact -= Impact;
            }
            sword = target;
            if (!sword) return;
            sword.SwordReleased += Released; sword.SwordStuck += Stuck; sword.TeleportArrived += Arrived; sword.FinalImpact += Impact;
        }

        private void Released(Vector3 at, Vector3 dir) { if (inside) reveal.Emit(at, 0.8f, 20f, 1.4f); }
        private void Stuck(Vector3 at, Vector3 normal, bool enemy) { if (inside) reveal.Emit(at + normal * 0.5f); }
        private void Arrived(Vector3 feet) { if (inside) reveal.Emit(feet + Vector3.up * 1.2f); }
        private void Impact(Vector3 at, int hits) { if (inside) reveal.Emit(at, 1f, 30f, 1.5f); }
    }
}
