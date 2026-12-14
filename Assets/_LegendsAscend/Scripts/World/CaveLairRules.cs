namespace LegendsAscend.World
{
    /// <summary>
    /// Reglas puras de una guarida (sin Unity): desfase de salida de cada miembro y cuándo puede reaparecer el grupo.
    /// Separadas de <see cref="CaveLair"/> para probarlas en Edit Mode.
    /// </summary>
    public static class CaveLairRules
    {
        /// <summary>Segundos tras el despertar en los que sale el miembro <paramref name="index"/>.</summary>
        public static float WakeDelay(int index, float stagger)
        {
            if (index <= 0 || !(stagger > 0f)) return 0f;
            return index * stagger;
        }

        /// <summary>
        /// El grupo reaparece si está entero muerto, ha pasado el retraso desde la última baja, quedan oleadas
        /// (<paramref name="maxWaves"/> &lt; 0 = sin límite) y el jugador no está dentro del radio de seguridad
        /// (para que no aparezcan delante de él).
        /// </summary>
        public static bool CanRespawn(bool allDead, float secondsSinceWiped, float delay, int wavesUsed, int maxWaves,
                                      float playerDistance, float safeRadius)
        {
            if (!allDead) return false;
            if (maxWaves >= 0 && wavesUsed >= maxWaves) return false;
            if (secondsSinceWiped < delay) return false;
            return !(playerDistance < safeRadius);
        }
    }
}
