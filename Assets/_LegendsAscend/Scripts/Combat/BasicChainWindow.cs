using UnityEngine;

namespace LegendsAscend.Combat
{
    internal static class BasicChainWindow
    {
        // El reloj del clip se detiene durante el impacto. Un clic anterior a la ventana se descarta.
        internal static bool Open(float clock, float end, float speed = 1f, float start = 0f)
        {
            float window = Mathf.Min(.15f * speed, (end - start) * .35f);
            return clock >= end - window;
        }
    }
}
