using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>Owns one parkour adapter for all three caves, only while inside their bounds.</summary>
    public sealed class AsteriaCaveParkourScope : MonoBehaviour
    {
        public Bounds[] volumes;
        public HieloCaveParkour adapter;
        private void Update()
        {
            bool inside = false;
            var player = HieloCaveZone.Player;
            if (player && volumes != null)
                foreach (var volume in volumes) if (volume.Contains(player.position)) { inside = true; break; }
            if (adapter && adapter.enabled != inside) adapter.enabled = inside;
        }
        private void OnDisable() { if (adapter) adapter.enabled = false; }
    }
}
