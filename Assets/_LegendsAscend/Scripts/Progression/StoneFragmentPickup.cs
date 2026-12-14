using LegendsAscend.Save;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>Hidden map cache with Stone Fragments. Collected once per save (stable PickupId).</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class StoneFragmentPickup : MonoBehaviour
    {
        [Tooltip("Stable, unique id, e.g. \"floor1.cache.waterfall\".")]
        public string PickupId = "";
        [Min(1)] public int Amount = 1;

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            if (!StorySave.IsValidId(PickupId)) Debug.LogWarning($"StoneFragmentPickup: PickupId no válido en {name}", this);
        }

        void Start() { if (SaveService.Current.World.IsCollected(PickupId)) gameObject.SetActive(false); }

        void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<PlayerProgression>();
            if (!player || !SaveService.Current.World.MarkCollected(PickupId)) return;
            player.Fragments.AddFragments(Amount);
            gameObject.SetActive(false);
        }
    }
}
