using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using UnityEngine;

namespace LegendsAscend.World
{
    /// <summary>
    /// Escenas de nivel montadas en el editor (Nivel1_Volcan): conecta la progresión igual que los pisos y la historia
    /// (vida y maná sin regeneración, XP/nivel, Fragmentos de Piedra y su HUD) con PlayerProgressionSetup, y da
    /// recompensa (KillReward) a cada enemigo de la escena: comunes ForestCreature y bestias como élite.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LevelProgressionHook : MonoBehaviour
    {
        [SerializeField] private GameObject player;

        private void Awake()
        {
            if (player) PlayerProgressionSetup.AttachTo(player, null, false);
        }

        private void Start()
        {
            foreach (var brain in Object.FindObjectsByType<ForestCreatureBrain>(FindObjectsInactive.Include))
            {
                if (!brain || !brain.gameObject.scene.IsValid() || !brain.GetComponent<Combat.Health>()) continue;
                bool beast = brain.GetComponent<BeastEnemyVisual>();
                var rank = beast ? EnemyRank.Elite : EnemyRank.Common;
                KillReward.Attach(brain.gameObject, rank, beast ? 25 : 6, 0); // monedas provisionales, como EnemySpawner
            }
        }
    }
}
