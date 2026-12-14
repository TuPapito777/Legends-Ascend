using UnityEngine;

namespace LegendsAscend.World
{
    /// <summary>
    /// Scene metadata of Asteria's lagoon combat arena (written by the Editor builder, read by tests and future
    /// systems such as water combat). Pure data: no behaviour, no physics.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AsteriaLagoonInfo : MonoBehaviour
    {
        [Tooltip("Lagoon centre at water level (world).")]
        public Vector3 Center;
        [Tooltip("Water surface height (world). The walkable combat surface sits exactly here.")]
        public float WaterLevel;
        [Tooltip("Water area in m² (city of Asteria ≈ 12,600 m²).")]
        public float AreaSquareMetres;
    }
}
