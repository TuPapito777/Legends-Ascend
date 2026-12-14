using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.World.Vegetation
{
    /// <summary>
    /// Pasto sobre las zonas verdes de montañas y cuevas (mallas de roca, donde el terreno no puede poner
    /// detalles). Las matas se hornean en el Editor (AsteriaRockGrassBuilder) y aquí solo se dibujan con
    /// instancias, por lotes cercanos a cada cámara. Usa los mismos matojos y materiales del prado, así el
    /// viento y el color coinciden. Solo presentación: sin colisiones ni reglas de juego.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class AsteriaRockGrass : MonoBehaviour
    {
        [Serializable]
        public sealed class Batch
        {
            public int prototype;
            public Bounds bounds;
            public Matrix4x4[] matrices;
        }

        public Mesh[] meshes = Array.Empty<Mesh>();
        public Material[] materials = Array.Empty<Material>();
        [Tooltip("Distancia máxima de dibujado (m). El shader ya encoge las matas a partir de su _FadeEnd.")]
        public float drawDistance = 95f;
        public List<Batch> batches = new List<Batch>();

        readonly Plane[] planes = new Plane[6];

        void OnEnable() { RenderPipelineManager.beginCameraRendering += Draw; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Draw; }

        void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (batches == null || batches.Count == 0 || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var eye = cam.transform.position;
            float far = drawDistance * drawDistance;
            foreach (var b in batches)
            {
                if (b.matrices == null || b.matrices.Length == 0 || b.prototype < 0 || b.prototype >= meshes.Length) continue;
                var mesh = meshes[b.prototype]; var mat = materials[b.prototype];
                if (!mesh || !mat) continue;
                if (b.bounds.SqrDistance(eye) > far || !GeometryUtility.TestPlanesAABB(planes, b.bounds)) continue;
                var rp = new RenderParams(mat)
                {
                    camera = cam,
                    worldBounds = b.bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    layer = gameObject.layer
                };
                Graphics.RenderMeshInstanced(rp, mesh, 0, b.matrices);
            }
        }

        public int InstanceCount
        {
            get { int n = 0; if (batches != null) foreach (var b in batches) n += b.matrices?.Length ?? 0; return n; }
        }
    }
}
