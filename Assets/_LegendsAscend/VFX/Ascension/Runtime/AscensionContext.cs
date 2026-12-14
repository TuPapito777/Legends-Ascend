using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Ascension
{
    // Shared, read-mostly state for the layers. Created once by AscensionTransformation.
    public sealed class AscensionContext
    {
        public AscensionVfxProfile Profile;
        public Transform Player;
        public Transform Root;            // world-upright runtime container, follows the feet
        public SkinnedMeshRenderer Body;
        public Camera Camera;
        public float Height = 1.2f;       // measured body height (m)
        public Vector3 Feet, Chest;
        // Body-relative frame from the skeleton (follows every animation: run, jump, wall run...).
        public Transform BodyAnchor;      // at the feet midpoint, +Y along the body axis (feet -> head)
        public Vector3 BodyBase, BodyUp = Vector3.up, Head;
        public Transform[] EmitBones = new Transform[0];
        public float StrikeEnergy;        // set by lightning, read by lighting/camera (0-1, decays)
        uint seed = 0x9E3779B9u;

        // ---- Body frame from the skeleton (shared by the transformation and skill V) ----
        Transform hips, head, footL, footR;
        public void InitBody()
        {
            Height = Mathf.Max(0.3f, Body.bounds.size.y);
            if (!BodyAnchor) { BodyAnchor = new GameObject("Body-relative anchor").transform; BodyAnchor.SetParent(Root, true); }
            CacheBones();
        }

        void CacheBones()
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var b in Body.bones)
            {
                if (!b) continue;
                switch (b.name)
                {
                    case "Hips": hips = b; break; case "Head": head = b; break;
                    case "Left_Foot": footL = b; break; case "Right_Foot": footR = b; break;
                }
                switch (b.name)
                {
                    case "Hips": case "Spine": case "Chest": case "UpperChest": case "Neck": case "Head":
                    case "Left_UpperArm": case "Left_LowerArm": case "Left_Hand": case "Right_UpperArm": case "Right_LowerArm": case "Right_Hand":
                    case "Left_UpperLeg": case "Left_LowerLeg": case "Left_Foot": case "Right_UpperLeg": case "Right_LowerLeg": case "Right_Foot":
                        list.Add(b); break;
                }
            }
            EmitBones = list.ToArray();
        }

        void UpdateBodyFrame()
        {
            if (hips && head && footL && footR)
            {
                var baseP = (footL.position + footR.position) * 0.5f;
                var up = head.position - baseP;
                if (up.sqrMagnitude < 1e-4f) up = Player.up;
                up.Normalize();
                // Feet bones sit at the ankles: drop the base slightly along the body axis.
                BodyBase = baseP - up * 0.06f * Height; BodyUp = up; Head = head.position;
                Chest = Vector3.Lerp(hips.position, head.position, 0.55f);
            }
            else { BodyBase = Feet; BodyUp = Vector3.up; Head = Chest + Vector3.up * 0.3f * Height; }
            var fwd = Vector3.ProjectOnPlane(Player.forward, BodyUp);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(Vector3.forward, BodyUp);
            BodyAnchor.SetPositionAndRotation(BodyBase, Quaternion.LookRotation(fwd.normalized, BodyUp));
        }

        public void UpdateAnchors()
        {
            var b = Body.bounds;
            var chest = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z);
            float groundY = b.min.y;
            if (Physics.Raycast(chest, Vector3.down, out var hit, Height * 3f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > b.min.y - Height * 0.5f)
                groundY = hit.point.y;
            Feet = new Vector3(b.center.x, groundY, b.center.z); Chest = chest;
            Root.SetPositionAndRotation(Feet, Quaternion.identity);
            UpdateBodyFrame();
        }

        public float Random01() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xffffff) / 16777216f; }
        public float Range(float a, float b) => a + (b - a) * Random01();
        public Vector4 BodyCenter => new Vector4(Chest.x, Chest.y, Chest.z, Height);

        public static Color Ldr(Color hdr, out float intensity)
        {
            intensity = Mathf.Max(hdr.r, Mathf.Max(hdr.g, hdr.b));
            if (intensity <= 1e-4f) { intensity = 0; return Color.black; }
            return new Color(hdr.r / intensity, hdr.g / intensity, hdr.b / intensity, 1);
        }

        public static MeshRenderer Surface(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; r.enabled = false;
            return r;
        }
    }

    public abstract class AscensionLayer
    {
        protected AscensionContext C;
        protected MaterialPropertyBlock Block = new MaterialPropertyBlock();
        public void Init(AscensionContext context) { C = context; Build(); }
        protected abstract void Build();
        public abstract void Apply(in AscensionFrame f, float previousTime, float dt);
        public abstract void Clear();
        public virtual void Dispose() { }
    }

    public static class AscensionMeshes
    {
        // Open cylinder, radius flares with height: r(y) = baseR + flare*y. uv.x around, uv.y up.
        public static Mesh FlaredCylinder(int segments, int rings, float baseR, float flare)
        {
            var v = new Vector3[(segments + 1) * (rings + 1)]; var uv = new Vector2[v.Length]; var n = new Vector3[v.Length];
            var tri = new int[segments * rings * 6]; int k = 0;
            for (int y = 0; y <= rings; y++)
                for (int x = 0; x <= segments; x++)
                {
                    float fy = (float)y / rings, a = (float)x / segments * Mathf.PI * 2;
                    float r = baseR + flare * fy + 0.06f * Mathf.Sin(fy * Mathf.PI);
                    int i = y * (segments + 1) + x;
                    v[i] = new Vector3(Mathf.Cos(a) * r, fy, Mathf.Sin(a) * r); n[i] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    uv[i] = new Vector2((float)x / segments, fy);
                    if (x < segments && y < rings) { int b = i + segments + 1; tri[k++] = i; tri[k++] = b; tri[k++] = i + 1; tri[k++] = i + 1; tri[k++] = b; tri[k++] = b + 1; }
                }
            var m = new Mesh { name = "Ascension flared cylinder" }; m.vertices = v; m.normals = n; m.uv = uv; m.triangles = tri; m.RecalculateBounds(); return m;
        }

        // Flat annulus in XZ, outer radius 1. uv.x angle, uv.y inner(0)->outer(1).
        public static Mesh Annulus(int segments, float inner)
        {
            var v = new Vector3[(segments + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[segments * 6]; int k = 0;
            for (int x = 0; x <= segments; x++)
            {
                float a = (float)x / segments * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[x * 2] = d * inner; v[x * 2 + 1] = d; uv[x * 2] = new Vector2((float)x / segments, 0); uv[x * 2 + 1] = new Vector2((float)x / segments, 1);
                if (x < segments) { int i = x * 2; tri[k++] = i; tri[k++] = i + 1; tri[k++] = i + 2; tri[k++] = i + 1; tri[k++] = i + 3; tri[k++] = i + 2; }
            }
            var m = new Mesh { name = "Ascension annulus" }; m.vertices = v; m.uv = uv; m.triangles = tri; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        public static Mesh GroundQuad()
        {
            var m = new Mesh { name = "Ascension ground quad" };
            m.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // Upper hemisphere, radius 1, outward normals. uv.x around, uv.y up (0 base, 1 top).
        public static Mesh Dome(int segments, int rings)
        {
            var v = new Vector3[(segments + 1) * (rings + 1)]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length];
            var tri = new int[segments * rings * 6]; int k = 0;
            for (int y = 0; y <= rings; y++)
                for (int x = 0; x <= segments; x++)
                {
                    float lat = (float)y / rings * Mathf.PI * 0.5f, lon = (float)x / segments * Mathf.PI * 2; int i = y * (segments + 1) + x;
                    n[i] = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)); v[i] = n[i];
                    uv[i] = new Vector2((float)x / segments, (float)y / rings);
                    if (x < segments && y < rings) { int b = i + segments + 1; tri[k++] = i; tri[k++] = b; tri[k++] = i + 1; tri[k++] = i + 1; tri[k++] = b; tri[k++] = b + 1; }
                }
            var m = new Mesh { name = "Ascension dome" }; m.vertices = v; m.normals = n; m.uv = uv; m.triangles = tri; m.RecalculateBounds(); return m;
        }
    }
}
