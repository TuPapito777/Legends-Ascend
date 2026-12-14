using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.VFX.CombatFX
{
    // Bounded reusable geometry: lines are regenerated, rings are segmented ribbons, and cores are meshes.
    [DisallowMultipleComponent]
    public sealed class CombatFxGeometry : MonoBehaviour
    {
        const int MaxLines = 240;
        const int Points = 17;
        const int RingSegments = 96;
        readonly Vector3[] scratch = new Vector3[Points];
        LineRenderer[] lines;
        MeshFilter[] rings;
        MeshRenderer[] ringDraw;
        MeshFilter domeFilter;
        MeshRenderer domeDraw;
        MeshRenderer core;
        MaterialPropertyBlock block;
        int activeLines;
        float nextRefresh;
        uint seed = 916483u;
        static readonly int TintId = Shader.PropertyToID("_Tint");

        float Random01()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed & 0x00ffffff) / 16777215f;
        }
        float Range(float min, float max) { return Mathf.Lerp(min, max, Random01()); }

        void Ensure(CombatFxCue cue)
        {
            if (lines != null) return;
            block = new MaterialPropertyBlock();
            lines = new LineRenderer[MaxLines];
            for (int i = 0; i < MaxLines; i++)
            {
                var go = new GameObject("Bolt " + i); go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = cue.EnergyMaterial;
                line.positionCount = Points; line.useWorldSpace = false;
                line.alignment = LineAlignment.View; line.numCornerVertices = 1;
                line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
                line.enabled = false; lines[i] = line;
            }
            rings = new MeshFilter[3]; ringDraw = new MeshRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Energy ribbon " + i); go.transform.SetParent(transform, false);
                rings[i] = go.AddComponent<MeshFilter>();
                rings[i].mesh = new Mesh { name = "Combat FX ring " + i };
                ringDraw[i] = go.AddComponent<MeshRenderer>();
                ringDraw[i].sharedMaterial = cue.EnergyMaterial;
                ringDraw[i].shadowCastingMode = ShadowCastingMode.Off;
                ringDraw[i].enabled = false;
            }
            var domeGo = new GameObject("Expanding energy dome");
            domeGo.transform.SetParent(transform, false);
            domeFilter = domeGo.AddComponent<MeshFilter>();
            domeFilter.mesh = new Mesh { name = "Combat FX dome" };
            domeDraw = domeGo.AddComponent<MeshRenderer>();
            domeDraw.sharedMaterial = cue.EnergyMaterial;
            domeDraw.shadowCastingMode = ShadowCastingMode.Off;
            domeDraw.enabled = false;
            var coreGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreGo.name = "Energy core"; coreGo.transform.SetParent(transform, false);
            Destroy(coreGo.GetComponent<Collider>());
            core = coreGo.GetComponent<MeshRenderer>(); core.sharedMaterial = cue.EnergyMaterial;
            core.shadowCastingMode = ShadowCastingMode.Off; core.enabled = false;
        }

        public void Begin(CombatFxCue cue)
        {
            Ensure(cue); seed = (uint)(Time.frameCount * 747796405 + 1);
            nextRefresh = -1f; activeLines = 0;
        }
        public void End()
        {
            if (lines == null) return;
            for (int i = 0; i < lines.Length; i++) lines[i].enabled = false;
            for (int i = 0; i < 3; i++) ringDraw[i].enabled = false;
            domeDraw.enabled = false;
            core.enabled = false;
        }

        void BuildDashRibbon(Mesh mesh, int band, float time, float scale)
        {
            const int segments = 48;
            var vertices = new Vector3[(segments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float sway = Mathf.Sin(t * 15f - time * 18f + band * 2f) * .1f;
                float width = (.12f + band * .12f) * Mathf.Sin(Mathf.PI * t) * scale;
                float x = (band - 1) * .25f * scale + sway;
                float z = t * 6f * scale;
                float y = (.15f + band * .17f + .12f * Mathf.Sin(t * 10f + time * 20f)) * scale;
                vertices[i * 2] = new Vector3(x - width, y, z);
                vertices[i * 2 + 1] = new Vector3(x + width, y, z);
                uv[i * 2] = new Vector2(t, 0);
                uv[i * 2 + 1] = new Vector2(t, 1);
                if (i == segments) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 2; tris[k + 2] = v + 1;
                tris[k + 3] = v + 1; tris[k + 4] = v + 2; tris[k + 5] = v + 3;
            }
            mesh.Clear(); mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateBounds();
        }

        void BuildDome(Mesh mesh, float radius)
        {
            const int around = 48, vertical = 12;
            var vertices = new Vector3[(around + 1) * (vertical + 1)];
            var uv = new Vector2[vertices.Length];
            var tris = new int[around * vertical * 6];
            for (int y = 0; y <= vertical; y++)
            {
                float v = y / (float)vertical;
                float phi = v * Mathf.PI * .5f;
                for (int x = 0; x <= around; x++)
                {
                    float u = x / (float)around;
                    float angle = u * Mathf.PI * 2f;
                    float wave = 1f + .035f * Mathf.Sin(angle * 11f + Time.time * 14f);
                    float r = radius * Mathf.Cos(phi) * wave;
                    int k = y * (around + 1) + x;
                    vertices[k] = new Vector3(Mathf.Cos(angle) * r, radius * Mathf.Sin(phi), Mathf.Sin(angle) * r);
                    uv[k] = new Vector2(u, v);
                    if (x == around || y == vertical) continue;
                    int a = k, b = k + around + 1, j = (y * around + x) * 6;
                    tris[j] = a; tris[j + 1] = b; tris[j + 2] = a + 1;
                    tris[j + 3] = a + 1; tris[j + 4] = b; tris[j + 5] = b + 1;
                }
            }
            mesh.Clear(); mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateBounds();
        }

        void Bolt(int index, Vector3 a, Vector3 b, float width, float rough, Color color)
        {
            if (index >= MaxLines) return;
            var line = lines[index];
            Vector3 d = b - a;
            float length = d.magnitude;
            Vector3 axis = length > .0001f ? d / length : Vector3.up;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < .95f ? Vector3.up : Vector3.right).normalized;
            Vector3 side2 = Vector3.Cross(axis, side);
            scratch[0] = a; scratch[Points - 1] = b;
            float amplitude = rough;
            for (int step = (Points - 1) / 2; step >= 1; step /= 2)
            {
                for (int j = step; j < Points - 1; j += step * 2)
                {
                    float angle = Range(0f, Mathf.PI * 2f);
                    scratch[j] = (scratch[j - step] + scratch[j + step]) * .5f
                        + (side * Mathf.Cos(angle) + side2 * Mathf.Sin(angle)) * Range(-amplitude, amplitude);
                }
                amplitude *= .52f;
            }
            line.SetPositions(scratch); line.widthMultiplier = width;
            line.startColor = color * 1.6f; line.endColor = color * .8f;
            line.enabled = true;
        }

        void BuildRing(Mesh mesh, float radius, float width, float phase, float noise)
        {
            var vertices = new Vector3[(RingSegments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[RingSegments * 6];
            for (int i = 0; i <= RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                float wave = Mathf.Sin(a * 9f + phase) * noise + Mathf.Sin(a * 23f - phase * 1.4f) * noise * .35f;
                float r = radius + wave;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float y = .025f + Mathf.Sin(a * 7f + phase) * .055f;
                vertices[i * 2] = dir * (r - width) + Vector3.up * y;
                vertices[i * 2 + 1] = dir * (r + width) + Vector3.up * (y + .02f);
                uv[i * 2] = new Vector2((float)i / RingSegments * 8f, 0f);
                uv[i * 2 + 1] = new Vector2((float)i / RingSegments * 8f, 1f);
                if (i == RingSegments) continue;
                int k = i * 6, v = i * 2;
                triangles[k] = v; triangles[k + 1] = v + 2; triangles[k + 2] = v + 1;
                triangles[k + 3] = v + 1; triangles[k + 4] = v + 2; triangles[k + 5] = v + 3;
            }
            mesh.Clear(); mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        public void Tick(CombatFxCue cue, float t, float strength)
        {
            if (lines == null) return;
            Color tint = cue.Color * strength;
            block.SetColor(TintId, tint);
            domeDraw.enabled = cue.Kind == CombatFxKind.Shockwave && strength > .08f && t < .72f;
            if (domeDraw.enabled)
            {
                BuildDome(domeFilter.mesh, cue.Scale * Mathf.Lerp(.4f, 3.2f, t));
                block.SetColor(TintId, cue.Color * strength * .42f);
                block.SetColor(Shader.PropertyToID("_Core"), cue.Color * strength * .16f);
                domeDraw.SetPropertyBlock(block);
                block.SetColor(TintId, tint);
                block.SetColor(Shader.PropertyToID("_Core"), new Color(6f, 8f, 10f));
            }
            bool hasCore = cue.Kind == CombatFxKind.Burst || cue.Kind == CombatFxKind.LensFlare || cue.Kind == CombatFxKind.StormOrb || cue.Kind == CombatFxKind.Shockwave;
            core.enabled = hasCore && strength > .03f;
            if (core.enabled)
            {
                float radius = cue.Kind == CombatFxKind.StormOrb ? .55f : cue.Kind == CombatFxKind.Shockwave ? .32f : .25f + t * .7f;
                core.transform.localPosition = cue.Kind == CombatFxKind.StormOrb ? Vector3.up * 3.4f * cue.Scale : Vector3.up * .22f * cue.Scale;
                core.transform.localScale = cue.Kind == CombatFxKind.LensFlare
                    ? new Vector3(6f, .22f, .32f) * cue.Scale * Mathf.Max(.1f, strength)
                    : Vector3.one * radius * cue.Scale * Mathf.Max(.1f, strength);
                if (cue.Kind == CombatFxKind.LensFlare)
                    block.SetColor(TintId, new Color(.9f, .28f, .08f) * strength);
                core.SetPropertyBlock(block);
                block.SetColor(TintId, tint);
            }
            bool hasRings = cue.Kind == CombatFxKind.EnergyRings || cue.Kind == CombatFxKind.Shockwave || cue.Kind == CombatFxKind.StormOrb || cue.Kind == CombatFxKind.DashWake;
            for (int i = 0; i < 3; i++)
            {
                ringDraw[i].enabled = hasRings && strength > .02f;
                if (!ringDraw[i].enabled) continue;
                float localT = Mathf.Clamp01((t - i * .12f) / (1f - i * .12f));
                float radius = cue.Scale * (.3f + localT * (cue.Kind == CombatFxKind.GroundScars ? 2.3f : 3.5f));
                if (cue.Kind == CombatFxKind.DashWake) BuildDashRibbon(rings[i].mesh, i, t, cue.Scale);
                else BuildRing(rings[i].mesh, radius, cue.Scale * (.06f + .06f * (1f - t)), t * (10f + i * 4f), .1f * cue.Scale);
                ringDraw[i].SetPropertyBlock(block);
            }
            if (Time.time < nextRefresh) return;
            nextRefresh = Time.time + (cue.Kind == CombatFxKind.GroundScars ? .075f : .05f);
            int count = cue.Kind == CombatFxKind.GroundScars ? 200 : cue.Kind == CombatFxKind.StormOrb ? 52 : cue.Kind == CombatFxKind.Pillars ? 36 : cue.Kind == CombatFxKind.Lightning ? 60 : cue.Kind == CombatFxKind.DashWake ? 42 : cue.Kind == CombatFxKind.Burst ? 60 : cue.Kind == CombatFxKind.EnergyRings ? 24 : cue.Kind == CombatFxKind.LensFlare ? 14 : 0;
            count = Mathf.RoundToInt(count * Mathf.Clamp01(strength));
            for (int i = 0; i < MaxLines; i++) lines[i].enabled = i < count;
            for (int i = 0; i < count; i++)
            {
                float a = Range(0f, Mathf.PI * 2f), radius = cue.Scale * Range(.25f, 3.8f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 from = Vector3.up * Range(.05f, .5f) * cue.Scale;
                Vector3 to = radial * radius + Vector3.up * Range(.05f, 1.8f) * cue.Scale;
                if (cue.Kind == CombatFxKind.StormOrb)
                {
                    from = Vector3.up * 3.4f * cue.Scale + radial * Range(0f, .5f) * cue.Scale;
                    to = radial * Range(1f, 4f) * cue.Scale + Vector3.up * .05f;
                }
                else if (cue.Kind == CombatFxKind.GroundScars)
                {
                    from = radial * Range(.1f, 3.2f) * cue.Scale + Vector3.up * .03f;
                    to = from + new Vector3(Range(-.7f, .7f), 0f, Range(-.7f, .7f)) * cue.Scale;
                }
                else if (cue.Kind == CombatFxKind.Pillars)
                {
                    from = radial * Range(.1f, 1.8f) * cue.Scale;
                    to = from + Vector3.up * Range(3f, 8f) * cue.Scale;
                }
                else if (cue.Kind == CombatFxKind.DashWake)
                {
                    from = new Vector3(Range(-.5f, .5f), Range(.1f, 1.2f), Range(-.6f, .6f)) * cue.Scale;
                    to = from + Vector3.forward * Range(2f, 6f) * cue.Scale;
                }
                else if (cue.Kind == CombatFxKind.LensFlare)
                {
                    from = Vector3.zero; to = (i < 4 ? Vector3.right : radial) * Range(1f, 5f) * cue.Scale;
                }
                if (i > 0 && i % 4 == 0 && cue.Kind != CombatFxKind.GroundScars && cue.Kind != CombatFxKind.Pillars && cue.Kind != CombatFxKind.LensFlare)
                {
                    from = lines[i - 1].GetPosition(Points / 2);
                    to = from + (to - from) * Range(.3f, .75f) + new Vector3(Range(-.8f,.8f), Range(-.5f,.5f), Range(-.8f,.8f)) * cue.Scale;
                }
                float width = cue.Kind == CombatFxKind.Pillars ? Range(.22f, .75f) : cue.Kind == CombatFxKind.GroundScars ? Range(.009f, .034f) : cue.Kind == CombatFxKind.DashWake ? Range(.08f, .28f) : Range(.025f, .12f);
                if (i > 0 && i % 4 == 0) width *= .42f;
                if (cue.Kind == CombatFxKind.GroundScars)
                {
                    block.SetColor(TintId, cue.Color * strength * .35f);
                    block.SetColor(Shader.PropertyToID("_Core"), new Color(.02f, .18f, 1f) * strength);
                }
                Bolt(i, from, to, width * cue.Scale * Mathf.Max(.15f, strength), radius * .11f, tint);
                lines[i].SetPropertyBlock(block);
                if (cue.Kind == CombatFxKind.GroundScars)
                {
                    block.SetColor(TintId, tint);
                    block.SetColor(Shader.PropertyToID("_Core"), new Color(6f, 8f, 10f));
                }
            }
            activeLines = count;
        }

        void OnDestroy()
        {
            if (rings == null) return;
            for (int i = 0; i < rings.Length; i++) if (rings[i] && rings[i].sharedMesh) Destroy(rings[i].sharedMesh);
            if (domeFilter && domeFilter.sharedMesh) Destroy(domeFilter.sharedMesh);
        }
    }
}
