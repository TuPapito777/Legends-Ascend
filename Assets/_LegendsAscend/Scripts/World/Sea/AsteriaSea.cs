using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.World.Sea
{
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class AsteriaSea : MonoBehaviour
    {
        // Valores provisionales para la cámara de Asteria (far = 400 m).
        public float seaLevel = -1f;
        [Min(1f)] public float radius = 450f;
        [Min(0.1f)] public float snapStep = 8f;
        public Material material;

        static readonly int FadeEnd = Shader.PropertyToID("_FadeEnd");
        static readonly int SkyBlendWidth = Shader.PropertyToID("_SkyBlendWidth");
        readonly Vector3[] vertices = new Vector3[4];
        Mesh mesh;
        MeshFilter filter;
        MeshRenderer surface;
        internal Bounds[] Galleries { private get; set; }
        Camera hiddenFor;
        Vector3 lastCenter;
        float lastRadius;
        Matrix4x4 lastMatrix;

        void OnEnable()
        {
            filter = GetComponent<MeshFilter>();
            surface = GetComponent<MeshRenderer>();
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.lightProbeUsage = LightProbeUsage.Off;
            surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface.allowOcclusionWhenDynamic = false;
            mesh = new Mesh { name = "Mar (generado)", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            lastRadius = -1;
            Follow(Camera.main);
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000000f);
            filter.sharedMesh = mesh;
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void Start()
        {
            if(!Application.IsPlaying(gameObject))return;
            var edge=GetComponentInChildren<AsteriaSeaBoundary>(true);
            if(!edge)return;
            float inner=Mathf.Min(347f,edge.mapHalfExtent-2f);
            float outer=edge.mapHalfExtent+edge.limitDistance+edge.thickness;
            // Keep the central area open above the underground galleries.
            for(int i=0;i<4;i++){
                var hit=new GameObject("Superficie del mar").AddComponent<BoxCollider>();
                hit.transform.SetParent(transform,true);
                var dir=Quaternion.Euler(0,i*90,0)*Vector3.forward;
                hit.transform.position=new Vector3(edge.center.x,seaLevel-.12f,edge.center.y)+dir*((inner+outer)*.5f);
                hit.size=i%2==0?new Vector3(outer*2,.24f,outer-inner):new Vector3(outer-inner,.24f,inner*2);
            }
        }

        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            // Los recortes de las bocas no cubren las salas bajo el mar. Ocultar sólo
            // el dibujo para la cámara interior, sin abrir huecos en la costa ni tocar colisiones.
            if (Galleries != null && !surface.forceRenderingOff)
            {
                var eye = camera.transform.position;
                if (eye.y < seaLevel || (camera.CompareTag("MainCamera") && Hielo.HieloCaveZone.Current))
                    foreach (var bounds in Galleries)
                        if (bounds.Contains(eye))
                        {
                            hiddenFor = camera;
                            surface.forceRenderingOff = true;
                            return;
                        }
            }
            Follow(camera);
        }

        void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (hiddenFor != camera) return;
            hiddenFor = null;
            if (surface) surface.forceRenderingOff = false;
        }

        void LateUpdate() => Follow(Camera.main);

        void Follow(Camera camera)
        {
            if (!mesh) return;
            if (surface.sharedMaterial != material) surface.sharedMaterial = material;
            Vector3 pos = camera ? camera.transform.position : transform.position;
            float step = Mathf.Max(0.1f, snapStep);
            var center = new Vector3(Mathf.Round(pos.x / step) * step, seaLevel,
                                     Mathf.Round(pos.z / step) * step);
            float fade = material && material.HasProperty(FadeEnd) ? material.GetFloat(FadeEnd) : 380f;
            float margin = material && material.HasProperty(SkyBlendWidth) ? material.GetFloat(SkyBlendWidth) : 16f;
            float far = camera ? camera.farClipPlane + step : 0f;
            float extent = Mathf.Max(Mathf.Max(radius, far), fade + step + Mathf.Max(0.1f, margin));
            Matrix4x4 matrix = transform.worldToLocalMatrix;
            if (lastCenter == center && lastRadius == extent && lastMatrix == matrix) return;
            lastCenter = center;
            lastRadius = extent;
            lastMatrix = matrix;
            // Mover la geometría en coordenadas de mundo mantiene inmóvil Mar_Limite.
            vertices[0] = matrix.MultiplyPoint3x4(center + new Vector3(-extent, 0, -extent));
            vertices[1] = matrix.MultiplyPoint3x4(center + new Vector3(-extent, 0,  extent));
            vertices[2] = matrix.MultiplyPoint3x4(center + new Vector3( extent, 0,  extent));
            vertices[3] = matrix.MultiplyPoint3x4(center + new Vector3( extent, 0, -extent));
            mesh.SetVertices(vertices, 0, 4, MeshUpdateFlags.DontRecalculateBounds);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            if (hiddenFor) AfterCamera(default, hiddenFor);
            ReleaseMesh();
        }

        void OnDestroy() => ReleaseMesh();

        void ReleaseMesh()
        {
            if (!mesh) return;
            if (filter && filter.sharedMesh == mesh) filter.sharedMesh = null;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }
    }
}
