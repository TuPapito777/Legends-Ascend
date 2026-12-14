using UnityEngine;

namespace LegendsAscend.Progression
{
    static class PlayerLookup
    {
        /// <summary>Component on the player root or its hierarchy. Explicit checks: Unity's fake-null breaks '??'.</summary>
        public static T Find<T>(Component from) where T : Component
        {
            if (!from) return null;
            var c = from.GetComponentInParent<T>();
            if (c) return c;
            c = from.GetComponentInChildren<T>();
            return c ? c : null;
        }
    }
}
