using UnityEngine;

namespace LegendsAscend.Presentation
{
    [CreateAssetMenu(menuName = "Legends Ascend/Integrated VFX Library")]
    public sealed class IntegrationVfxLibrary : ScriptableObject
    {
        public GameObject Slash, Impact, Charge, Projectile, Tornado, Pull, Explosion, Energy;
        public Material EnergyMaterial;
        [Header("Visual upgrade: normalized radius for radial pull")]
        public bool NormalizedPull;
        public GameObject DashTrail, DashStart, DashEnd;
        public GameObject[] CutSlashes, CutImpacts;
    }
}
