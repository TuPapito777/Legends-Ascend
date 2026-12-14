using UnityEngine;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Ondas de luz en la lava (shader «LegendsAscend/Lava Anime»): cada golpe o habilidad que impacta registra su punto y la
    /// lava cercana se ilumina y se levanta en anillos. Búfer circular de 8 impactos en variables globales del shader.
    /// </summary>
    public static class LavaImpacts
    {
        const int Max = 8;
        static readonly Vector4[] impacts = new Vector4[Max];
        static int next;
        static readonly int ImpactsId = Shader.PropertyToID("_LavaImpacts"), CountId = Shader.PropertyToID("_LavaImpactCount");
        static float lastPush;

        /// <summary>Limpia el búfer (al cargar un piso).</summary>
        public static void Reset()
        {
            for (int i = 0; i < Max; i++) impacts[i] = new Vector4(0, -9999f, 0, -999f);
            Shader.SetGlobalVectorArray(ImpactsId, impacts);
            Shader.SetGlobalFloat(CountId, Max);
            next = 0;
        }

        public static void Push(Vector3 point)
        {
            if (Time.timeSinceLevelLoad - lastPush < 0.04f) return;   // un combo rápido no satura el búfer
            lastPush = Time.timeSinceLevelLoad;
            impacts[next] = new Vector4(point.x, point.y, point.z, Time.timeSinceLevelLoad);   // _Time.y del shader
            next = (next + 1) % Max;
            Shader.SetGlobalVectorArray(ImpactsId, impacts);
            Shader.SetGlobalFloat(CountId, Max);
        }
    }
}
