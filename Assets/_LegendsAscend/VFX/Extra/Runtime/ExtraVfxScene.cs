using UnityEngine;
namespace LegendsAscend.Vfx.Extra
{
    // Ownership marker; builder never finds scene objects by an ambiguous name.
    [DisallowMultipleComponent] public sealed class ExtraVfxScene : MonoBehaviour
    {
        public MagicFxObserver Observer; public WindSystem Wind; public VolumeAnchor Anchor;
    }
}
