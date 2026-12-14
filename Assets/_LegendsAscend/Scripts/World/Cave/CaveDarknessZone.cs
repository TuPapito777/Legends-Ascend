using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.World
{
    public sealed class CaveDarknessZone : MonoBehaviour
    {
        static readonly List<CaveDarknessZone> Zones = new List<CaveDarknessZone>();
        static readonly int Interior = Shader.PropertyToID("_Interior");

        public BoxCollider[] sections;
        public Renderer[] rockLods;
        public Material rockMaterial;
        [Min(.1f)] public float mouthFade = 6f;
        [Min(.01f)] public float transitionSeconds = .35f;
        [Min(1f)] public float flashRangeMultiplier = 1.65f;
        public Transform viewer;
        public float Weight { get; private set; }
        Material localRock;
        float exteriorWeight;

        void OnEnable()
        {
            Zones.Add(this);
            if (!rockMaterial || rockLods == null) return;
            exteriorWeight = rockMaterial.GetFloat(Interior);
            localRock = new Material(rockMaterial) { hideFlags = HideFlags.DontSave };
            foreach (var r in rockLods)
                if (r && r.sharedMaterial == rockMaterial) r.sharedMaterial = localRock;
        }

        void OnDisable()
        {
            Zones.Remove(this);
            Weight = 0f;
            if (!localRock) return;
            foreach (var r in rockLods)
                if (r && r.sharedMaterial == localRock) r.sharedMaterial = rockMaterial;
            if (Application.isPlaying) Destroy(localRock);
            else DestroyImmediate(localRock);
            localRock = null;
        }

        public float Coverage(Vector3 point)
        {
            if (sections == null) return 0;
            foreach (var box in sections)
            {
                if (!box || !box.enabled || !box.gameObject.activeInHierarchy) continue;
                Vector3 p = box.transform.InverseTransformPoint(point) - box.center;
                Vector3 half = box.size * .5f;
                if (Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z)
                    return Mathf.SmoothStep(0,1,transform.InverseTransformPoint(point).z / mouthFade);
            }
            return 0;
        }

        public static float FlashScale(Scene scene, Vector3 point)
        {
            float scale = 1;
            foreach (var zone in Zones)
                if (zone && zone.gameObject.scene == scene)
                    scale = Mathf.Max(scale,Mathf.Lerp(1,zone.flashRangeMultiplier,zone.Coverage(point)));
            return scale;
        }

        public void SampleViewer(Vector3 point, float deltaTime)
        {
            Weight = Mathf.MoveTowards(Weight,Coverage(point),deltaTime / Mathf.Max(.01f,transitionSeconds));
            if (localRock) localRock.SetFloat(Interior,Mathf.Lerp(exteriorWeight,1,Weight));
        }

        void LateUpdate()
        {
            var target = viewer;
            if (!target)
            {
                var camera = Camera.main;
                if (camera) target = camera.transform;
            }
            if (target) SampleViewer(target.position,Time.unscaledDeltaTime);
            else SampleViewer(transform.position,Time.unscaledDeltaTime);
        }
    }
}
