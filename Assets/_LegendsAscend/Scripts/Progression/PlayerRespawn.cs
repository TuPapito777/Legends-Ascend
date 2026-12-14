using LegendsAscend.Combat;
using LegendsAscend.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Death rule: after a short delay the player reappears at the last safe zone with full HP/MP, keeping level,
    /// XP, coins and equipment. If the safe zone belongs to another scene, that scene is loaded instead.
    /// Teleport is a one-off placement: the CharacterController is disabled for the move only (the motor stays
    /// the single authority on regular movement). Without a safe position the player respawns where it started.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerRespawn : MonoBehaviour
    {
        public Health Health;
        [Min(0f)] public float Delay = 2.5f;

        Vector3 startPosition; float startYaw;
        float respawnAt = -1f;

        public event System.Action Respawned;

        void Reset() { Health = GetComponentInChildren<Health>(); }
        void Awake()
        {
            if (!Health) Health = GetComponentInChildren<Health>();
            startPosition = transform.position; startYaw = transform.eulerAngles.y;
        }
        void OnEnable() { Subscribe(); }
        void OnDisable() { Unsubscribe(); }

        Health subscribed;
        /// <summary>Assigns the player's Health and re-subscribes; safe after AddComponent.</summary>
        public void SetHealth(Health value) { Unsubscribe(); Health = value; if (isActiveAndEnabled) Subscribe(); }
        void Subscribe() { if (Health && subscribed != Health) { Unsubscribe(); Health.Died += OnDied; subscribed = Health; } }
        void Unsubscribe() { if (subscribed) subscribed.Died -= OnDied; subscribed = null; }

        void OnDied(Health _)
        {
            var story = Story.HistoriaDirector.Instance;
            respawnAt = story && story.OfferRespawn(this) ? -1f : Time.time + Delay;
        }

        void Update()
        {
            if (respawnAt < 0f || Time.time < respawnAt) return;
            respawnAt = -1f;
            RespawnNow();
        }

        public void RespawnNow()
        {
            respawnAt = -1f;
            var world = SaveService.Current.World;
            if (world.HasSafePosition && world.SafeSceneId != gameObject.scene.name && Application.CanStreamedLevelBeLoaded(world.SafeSceneId))
            {   // The scene's own spawn logic places the player; the save is kept as-is (no progress lost).
                SceneManager.LoadScene(world.SafeSceneId);
                return;
            }
            Vector3 pos = world.HasSafePosition && world.SafeSceneId == gameObject.scene.name ? world.SafePosition : startPosition;
            float yaw = world.HasSafePosition && world.SafeSceneId == gameObject.scene.name ? world.SafeYaw : startYaw;
            Place(transform, pos, yaw);
            SafeZone.Refill(this);
            Respawned?.Invoke();
            ResetHero(transform);
        }

        internal static void ResetHero(Transform hero)
        {
            if (!hero) return;
            if (hero.TryGetComponent<Personajes.PhoenixFlight>(out var bird) && bird.Flying) bird.Exit();
            if (hero.TryGetComponent<Testing.ProtagonistaTestLocomotion>(out var motor)) motor.ResetForRespawn();
            if (hero.TryGetComponent<HeroResources>(out var stats) && stats.Mana) stats.Mana.RestoreFull();
        }

        public static void Place(Transform root, Vector3 position, float yaw)
        {
            Hielo.HieloCaveGate.PrepareArrival(position);
            var cc = root.GetComponent<CharacterController>();
            bool was = cc && cc.enabled;
            if (cc) cc.enabled = false;
            root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (cc) cc.enabled = was;
            Physics.SyncTransforms();
        }
    }
}
