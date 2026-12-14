using UnityEngine;

namespace LegendsAscend.World
{
    /// <summary>
    /// Publica los datos globales que lee el pasto anime (AnimeGrassCore.hlsl): el color del suelo
    /// horneado del terreno (la raíz de cada mata toma ese color) y la posición del jugador para
    /// apartar las hojas al pasar. Uno por mundo/escena (Asteria, Hielo, Lava).
    /// Solo presentación: no mueve física ni afecta al jugador. El viento lo publica AsteriaWind.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class AnimeGrassField : MonoBehaviour
    {
        static readonly int GroundTexId = Shader.PropertyToID("_LA_GrassGroundTex");
        static readonly int GroundRectId = Shader.PropertyToID("_LA_GrassGroundRect");
        static readonly int BenderId = Shader.PropertyToID("_LA_GrassBender");

        [Tooltip("Color del suelo horneado desde el terreno (menú LegendsAscend > Pasto anime).")]
        public Texture2D groundColor;
        [Tooltip("Esquina mínima XZ del área que cubre la textura de suelo (metros, mundo).")]
        public Vector2 groundMin;
        [Tooltip("Tamaño XZ del área que cubre la textura de suelo (metros).")]
        public Vector2 groundSize = new Vector2(700f, 700f);

        [Header("Doblado al pasar")]
        [Tooltip("Quién aparta el pasto (el jugador). Referencia explícita; vacío = sin doblado.")]
        public Transform bender;
        [Tooltip("Radio en el que se apartan las hojas (m). Valor provisional.")]
        [Range(0f, 3f)] public float bendRadius = 1.1f;

        void OnEnable() { Publish(); }
        void OnValidate() { Publish(); }
        void LateUpdate() { PublishBender(); }

        void OnDisable()
        {
            Shader.SetGlobalVector(GroundRectId, Vector4.zero);
            Shader.SetGlobalVector(BenderId, Vector4.zero);
        }

        void Publish()
        {
            if (groundColor != null && groundSize.x > 0.01f && groundSize.y > 0.01f)
            {
                Shader.SetGlobalTexture(GroundTexId, groundColor);
                Shader.SetGlobalVector(GroundRectId, new Vector4(groundMin.x, groundMin.y, 1f / groundSize.x, 1f / groundSize.y));
            }
            else
            {
                Shader.SetGlobalVector(GroundRectId, Vector4.zero);
            }
            PublishBender();
        }

        void PublishBender()
        {
            if (bender == null || bendRadius <= 0f)
            {
                Shader.SetGlobalVector(BenderId, Vector4.zero);
                return;
            }
            Vector3 p = bender.position;
            Shader.SetGlobalVector(BenderId, new Vector4(p.x, p.y, p.z, bendRadius));
        }
    }
}
