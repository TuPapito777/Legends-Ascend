using UnityEngine;

namespace LegendsAscend.Combat
{
    // The receiver's own motor remains the only movement authority.
    public interface IAttractable
    {
        void Attract(Vector3 center, float speed, float lift, float stun, float dt);
    }
}
