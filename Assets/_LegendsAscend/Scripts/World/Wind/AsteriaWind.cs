using UnityEngine;

namespace LegendsAscend.World
{
    /// <summary>
    /// Viento global de Asteria. Solo publica propiedades globales de shader que leen
    /// árboles (AsteriaTreeWind.hlsl) y pasto (GrassAnimeWind.shader) mediante AsteriaWind.hlsl.
    /// No mueve física ni afecta al jugador. Valores provisionales, editables en el Inspector.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class AsteriaWind : MonoBehaviour
    {
        static readonly int ParamsId = Shader.PropertyToID("_LA_WindParams");
        static readonly int DirId = Shader.PropertyToID("_LA_WindDir");
        static readonly int SwayId = Shader.PropertyToID("_LA_WindSway");

        [Tooltip("Dirección hacia la que sopla el viento, en grados sobre el plano XZ (0 = +Z).")]
        [Range(0f, 360f)] public float directionDegrees = 60f;
        [Tooltip("Intensidad general (0 = calma, 1 = brisa, 2 = viento fuerte).")]
        [Range(0f, 3f)] public float strength = 1f;
        [Tooltip("Velocidad del vaivén y de las ráfagas.")]
        [Range(0.1f, 4f)] public float speed = 1f;
        [Tooltip("Tamaño de las ráfagas que recorren el campo (metros entre frentes).")]
        [Range(5f, 120f)] public float gustSize = 38f;
        [Tooltip("Velocidad a la que avanzan los frentes de ráfaga (m/s).")]
        [Range(0f, 20f)] public float gustTravel = 6f;

        [Header("Amplitudes")]
        [Tooltip("Desplazamiento de la copa de los árboles con flex = 1 (m).")]
        [Range(0f, 2f)] public float treeSway = 0.55f;
        [Tooltip("Aleteo de hojas (m).")]
        [Range(0f, 0.3f)] public float leafFlutter = 0.06f;
        [Tooltip("Inclinación de la punta del pasto (m).")]
        [Range(0f, 1.5f)] public float grassBend = 0.45f;
        [Tooltip("Cuánto aclara el pasto el paso de una ráfaga (0..1).")]
        [Range(0f, 1f)] public float gustHighlight = 0.35f;

        float burst;

        /// <summary>Ráfaga temporal (por ejemplo, una habilidad fuerte). Se desvanece sola.</summary>
        public void Burst(float extraStrength) { burst = Mathf.Max(burst, Mathf.Clamp(extraStrength, 0f, 3f)); }

        void OnEnable() { Publish(); }
        void OnValidate() { Publish(); }
        void Update()
        {
            if (burst > 0f) burst = Mathf.MoveTowards(burst, 0f, Time.deltaTime * 1.5f);
            Publish();
        }

        void OnDisable()
        {
            // w = 0 => los shaders vuelven a sus valores por defecto.
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
        }

        void Publish()
        {
            float rad = directionDegrees * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
            Shader.SetGlobalVector(DirId, new Vector4(dir.x, dir.y, 1f / Mathf.Max(1f, gustSize), gustTravel));
            Shader.SetGlobalVector(ParamsId, new Vector4(strength + burst, speed, gustHighlight, 1f));
            Shader.SetGlobalVector(SwayId, new Vector4(treeSway, leafFlutter, grassBend, 0f));
        }
    }
}
