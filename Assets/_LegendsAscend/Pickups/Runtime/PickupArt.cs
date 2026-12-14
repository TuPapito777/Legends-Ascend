using UnityEngine;

namespace LegendsAscend.Pickups
{
    /// <summary>
    /// Modelos Meshy de los recogibles para objetos creados por código (torre, drops de enemigos).
    /// Carga los prefabs SOLO VISUALES que AsteriaExteriorBuilder guarda en Resources/PickupArt/&lt;PickupKind&gt;
    /// (modelo + material anime, sin lógica ni colliders) y los escala a una altura fija. Solo presentación:
    /// si falta el asset devuelve null y quien llama mantiene su reserva provisional.
    /// </summary>
    public static class PickupArt
    {
        public const string ResourceFolder = "PickupArt";

        /// <summary>Instancia el modelo de <paramref name="kind"/> bajo <paramref name="parent"/>, centrado y con la altura indicada (m).</summary>
        public static GameObject Spawn(PickupKind kind, Transform parent, float height)
        {
            var prefab = Resources.Load<GameObject>(ResourceFolder + "/" + kind);
            if (!prefab) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = "Modelo_" + kind;
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return go;
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            if (b.size.y > 0.0001f)
            {
                float s = height / b.size.y;
                go.transform.localScale *= s;
                // centrar en el pivote del padre (los FBX de Meshy traen el origen en la base)
                Vector3 offset = (b.center - go.transform.position) * s;
                go.transform.position -= offset;
            }
            foreach (var r in renderers) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true; }
            return go;
        }
    }
}
