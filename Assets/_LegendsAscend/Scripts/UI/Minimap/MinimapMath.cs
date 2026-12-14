using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using UnityEngine;

namespace LegendsAscend.UI
{
    public enum MinimapEnemyKind { Normal, Elite, Boss }

    /// <summary>
    /// Cálculos puros del minimapa (MAP01, 28-11-2026): proyección mundo→radar girado con la cámara,
    /// color por estado de la criatura y clasificación élite/jefe. Sin estado ni asignaciones.
    /// </summary>
    public static class MinimapMath
    {
        // Colores provisionales (MAP01). Ajustables aquí sin tocar el radar.
        public static readonly Color Idle = new Color(0.72f, 0.72f, 0.72f, 0.95f);
        public static readonly Color Search = new Color(1f, 0.86f, 0.3f, 0.95f);
        public static readonly Color Hostile = new Color(1f, 0.18f, 0.12f, 1f);
        public static readonly Color Elite = new Color(1f, 0.55f, 0.1f, 1f);
        public static readonly Color Boss = new Color(0.72f, 0.3f, 1f, 1f);
        public const float AttackBlinkPeriod = 0.35f;
        public static readonly Color RockColor = new Color(1f, 0.55f, 0.1f, 1f);
        public const float RockBlinkPeriod = 0.2f;
        public const string BossPrefix = "Guardian_";
        public const string EliteMarkName = "Marca_Campeon";

        /// <summary>Guiñada (grados, 0 = +Z, positivo hacia +X) del forward horizontal; si mira en vertical usa su up.</summary>
        public static float Yaw(Vector3 forward, Vector3 up)
        {
            var f = new Vector3(forward.x, 0f, forward.z);
            if (f.sqrMagnitude < 1e-4f) f = new Vector3(up.x, 0f, up.z);
            if (f.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Desplazamiento mundo (respecto al jugador) a píxeles del radar con «arriba» = forward de la cámara.
        /// Lo que queda fuera de <paramref name="worldRadius"/> se fija al borde (<paramref name="onEdge"/> = true).
        /// </summary>
        public static Vector2 ToRadar(Vector3 offset, float cameraYawDeg, float worldRadius, float radiusPx, out bool onEdge)
        {
            float r = cameraYawDeg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            var local = new Vector2(offset.x * c - offset.z * s, offset.x * s + offset.z * c);
            float scale = radiusPx / Mathf.Max(0.01f, worldRadius);
            var p = local * scale;
            float len = p.magnitude;
            onEdge = len > radiusPx;
            if (onEdge && len > 1e-5f) p *= radiusPx / len;
            return p;
        }

        /// <summary>Rotación Z (grados UI) de la flecha del jugador dentro del radar girado.</summary>
        public static float ArrowAngle(float playerYawDeg, float cameraYawDeg) => cameraYawDeg - playerYawDeg;

        /// <summary>Muertos y emboscadas (Lurk) no se dibujan: el radar no delata a quien acecha.</summary>
        public static bool IsVisibleState(ForestCreatureBrain.Mode m) => m != ForestCreatureBrain.Mode.Dead && m != ForestCreatureBrain.Mode.Lurk;

        /// <summary>Color por estado (gris reposo, amarillo búsqueda/retirada, rojo combate, rojo parpadeante al atacar);
        /// élites y jefe conservan su color propio y solo parpadean al atacar.</summary>
        public static Color EnemyColor(ForestCreatureBrain.Mode m, MinimapEnemyKind kind, float time)
        {
            Color c;
            switch (m)
            {
                case ForestCreatureBrain.Mode.Idle: c = Idle; break;
                case ForestCreatureBrain.Mode.Search:
                case ForestCreatureBrain.Mode.Retreat: c = Search; break;
                default: c = Hostile; break; // Alert, Chase, Flank, Attack, Recovery, Interrupted, Traverse, Intercept, Throw, Evade
            }
            if (kind == MinimapEnemyKind.Elite) c = Elite;
            else if (kind == MinimapEnemyKind.Boss) c = Boss;
            if (m == ForestCreatureBrain.Mode.Attack && Mathf.Repeat(time, AttackBlinkPeriod) > AttackBlinkPeriod * 0.5f)
                c.a *= 0.25f;
            return c;
        }

        /// <summary>Estados en los que una criatura va a por su objetivo (contador «⚠ N» junto al radar).</summary>
        public static bool IsHunting(ForestCreatureBrain.Mode m) =>
            m == ForestCreatureBrain.Mode.Chase || m == ForestCreatureBrain.Mode.Flank || m == ForestCreatureBrain.Mode.Attack ||
            m == ForestCreatureBrain.Mode.Intercept || m == ForestCreatureBrain.Mode.Throw;

        public const int MaxThreatShown = 9;
        static readonly string[] threatLabels = BuildThreatLabels();
        static string[] BuildThreatLabels()
        {
            var a = new string[MaxThreatShown + 2];
            for (int i = 0; i <= MaxThreatShown; i++) a[i] = "! " + i;
            a[MaxThreatShown + 1] = "! " + MaxThreatShown + "+";
            return a;
        }
        /// <summary>Texto del contador, cacheado (sin asignar por frame). Más de 9 se muestra «! 9+».</summary>
        public static string ThreatLabel(int count) => threatLabels[Mathf.Clamp(count, 0, MaxThreatShown + 1)];

        /// <summary>Aviso de roca en vuelo: naranja (como ThreatIndicator), parpadeo rápido de 0,2 s.</summary>
        public static Color RockWarning(float time)
        {
            var c = RockColor;
            if (Mathf.Repeat(time, RockBlinkPeriod) > RockBlinkPeriod * 0.5f) c.a = 0.35f;
            return c;
        }

        /// <summary>Jefe: KillReward Boss/Gólmar, nombre "Guardian_*" o ForestGuardianMoves; élite: KillReward Elite o hijo "Marca_Campeon". Mira el objeto y hasta dos padres.</summary>
        public static MinimapEnemyKind Classify(Transform t)
        {
            for (int depth = 0; t && depth < 3; depth++, t = t.parent)
            {
                var reward = t.GetComponent<KillReward>(); // rango real del spawner (Spawn(..., Elite) no siempre pone Marca_Campeon)
                if (reward)
                {
                    if (reward.IsGolmar || reward.Rank == EnemyRank.Boss) return MinimapEnemyKind.Boss;
                    if (reward.Rank == EnemyRank.Elite) return MinimapEnemyKind.Elite;
                }
                if (t.name.StartsWith(BossPrefix, System.StringComparison.Ordinal) || t.GetComponent<ForestGuardianMoves>())
                    return MinimapEnemyKind.Boss;
                if (t.Find(EliteMarkName)) return MinimapEnemyKind.Elite;
            }
            return MinimapEnemyKind.Normal;
        }

        /// <summary>Iconos de objetivo principal (portal, altares): se dibujan y etiquetan antes que el resto.</summary>
        public static bool IsPriorityIcon(MinimapIcon icon) => icon == MinimapIcon.Ring || icon == MinimapIcon.Diamond;

        public const float LabelHeightPx = 22f;
        const float LabelCharPx = 9f, LabelPadPx = 8f;

        /// <summary>Ancho aproximado (px) de una etiqueta de 18 pt; basta para decidir solapes sin medir texto.</summary>
        public static float LabelWidthPx(string label) => string.IsNullOrEmpty(label) ? 0f : label.Length * LabelCharPx + LabelPadPx;

        /// <summary>Dos etiquetas centradas en <paramref name="a"/> y <paramref name="b"/> se pisan.</summary>
        public static bool LabelsOverlap(Vector2 a, float widthA, Vector2 b, float widthB) =>
            Mathf.Abs(a.x - b.x) < (widthA + widthB) * 0.5f && Mathf.Abs(a.y - b.y) < LabelHeightPx;

        public static float EnemySizePx(MinimapEnemyKind kind) =>
            kind == MinimapEnemyKind.Boss ? 22f : kind == MinimapEnemyKind.Elite ? 15f : 10f;
    }
}
