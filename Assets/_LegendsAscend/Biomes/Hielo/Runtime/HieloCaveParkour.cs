using System.Collections.Generic;
using LegendsAscend.Testing;
using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// The ice biome's rough ground: while this object is active, turns on climbing, a slightly higher step, sticking to the ramps and the slope lean
    /// on the player, and gives the player back its own values when the biome is switched off (the same player visits other
    /// worlds in a shared scene).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HieloCaveParkour : MonoBehaviour
    {
        public bool climb = true;
        public bool slopeLean = true;
        [Tooltip("Desnivel que se sigue pisando al bajar (m), sin entrar en caída.")]
        [Min(0f)] public float groundSnapDistance = 0.35f;
        [Tooltip("Resalte de roca que se pasa andando (m). Provisional.")]
        [Min(0f)] public float stepHeight = 0.35f;

        private struct Own { public bool climb, lean; public float snap, step; }
        private readonly Dictionary<ProtagonistaTestLocomotion, Own> changed = new Dictionary<ProtagonistaTestLocomotion, Own>();
        private float next;

        private void OnEnable() => next = 0f;

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            foreach (var player in FindObjectsByType<ProtagonistaTestLocomotion>(FindObjectsSortMode.None))
            {
                if (!changed.ContainsKey(player))
                    changed[player] = new Own { climb = player.enableClimb, lean = player.enableSlopeLean, snap = player.groundSnapDistance,
                        step = player.groundStepHeight };
                if (climb) player.enableClimb = true;
                if (slopeLean) player.enableSlopeLean = true;
                player.groundSnapDistance = groundSnapDistance;
                player.groundStepHeight = stepHeight;
            }
        }

        private void OnDisable()
        {
            foreach (var pair in changed)
            {
                var player = pair.Key;
                if (!player) continue;
                player.enableClimb = pair.Value.climb;
                player.enableSlopeLean = pair.Value.lean;
                player.groundSnapDistance = pair.Value.snap;
                player.groundStepHeight = pair.Value.step;
                if (!pair.Value.climb) player.StopClimbing();
            }
            changed.Clear();
        }
    }
}
