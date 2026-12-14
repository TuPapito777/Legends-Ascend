using LegendsAscend.Combat;
using LegendsAscend.Save;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Safe zone / altar (trigger). On entering: refills HP and MP, registers itself as the respawn point, saves, and
    /// allows Stone Fragment reassignment while the player stays inside. This is the safety net that keeps a game
    /// without regeneration from soft-locking.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class SafeZone : MonoBehaviour
    {
        [Tooltip("Stable id, unique in the scene, e.g. \"floor1.altar\".")]
        public string ZoneId = "safezone";
        [Tooltip("Respawn pose. Defaults to this transform.")]
        public Transform SpawnPoint;
        public bool SaveOnEnter = true;

        PlayerProgression inside;
        int insideColliders; // the player may have several colliders: leave only when the last one exits

        void Awake() { GetComponent<Collider>().isTrigger = true; }

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerProgression>();
            if (!player) return;
            if (player == inside) { insideColliders++; return; }
            inside = player; insideColliders = 1;
            player.InSafeZone = true;
            Refill(player);
            var p = SpawnPoint ? SpawnPoint : transform;
            SaveService.Current.World.SetSafePosition(gameObject.scene.name, ZoneId, p.position, p.eulerAngles.y);
            if (SaveOnEnter) SaveService.Save();
        }

        void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<PlayerProgression>();
            if (!player || player != inside || --insideColliders > 0) return;
            player.InSafeZone = false;
            inside = null; insideColliders = 0;
        }

        void OnDisable() { if (inside) inside.InSafeZone = false; inside = null; insideColliders = 0; }

        public static void Refill(Component player)
        {
            var health = PlayerLookup.Find<Health>(player);
            if (health) health.RestoreFull();
            var mana = PlayerLookup.Find<PlayerMana>(player);
            if (mana) mana.RestoreFull();
        }
    }
}
