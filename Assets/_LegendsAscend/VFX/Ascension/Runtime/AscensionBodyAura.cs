using System.Collections.Generic;
using UnityEngine;
using LegendsAscend.Testing;

namespace LegendsAscend.Vfx.Ascension
{
    // Aura corporal persistente del Ascenso (solo presentación). Lee el estado de AscensionTransformation y la posición
    // del cuerpo; no escribe movimiento, animación, habilidades ni valores de la transformación.
    //  - Emisión a lo largo de los huesos (torso, hombros, cabeza y brazos con más peso): las lenguas abrazan la silueta
    //    en lugar de formar un volumen alrededor del personaje.
    //  - Las partículas viven en un espacio que sigue al cuerpo (sin retraso ni saltos) y reciben una deriva hacia atrás
    //    proporcional a la velocidad, suavizada: al correr se inclinan hacia atrás y al parar recuperan su forma.
    //  - Wall Run: la emisión y la deriva se separan de la pared; la luz la ilumina.
    //  - Nunca se reinicia por cambios de animación: solo la activa/desactiva el estado de la transformación.
    [DefaultExecutionOrder(12700), DisallowMultipleComponent]
    public sealed class AscensionBodyAura : MonoBehaviour
    {
        public AscensionTransformation Transformation;
        public AscensionBodyAuraProfile Profile;
        [Tooltip("Opcional, solo lectura: Wall Run / en el aire.")]
        public ProtagonistaTestLocomotion Locomotion;
        [Tooltip("Raíz del esqueleto; vacío = busca 'Hips'.")]
        public Transform Hips;
        [Header("Revisión")]
        [Tooltip("Muestra el aura sin transformación (solo para revisar el efecto).")]
        public bool ForceOn;

        // Zoe usa la misma emisión de silueta, con envolvente limitada a la preparación del hechizo.
        internal float SpellStrength { get; set; }
        public float Weight { get; private set; }
        public Vector3 Drift => drift;
        public bool NearWall => wallActive;
        public int Emitted { get; private set; }

        struct Segment { public Transform A, B; public float Radius, Weight; public bool Limb, Leg, HeadTop; }
        readonly List<Segment> segments = new List<Segment>();
        float[] cumulative; float totalWeight, limbWeight; float[] limbCumulative; readonly List<int> limbIndex = new List<int>();
        float bodyHeight = 1f;
        Transform root, follow;
        ParticleSystem flames, tongues, smoke, embers, debris;
        Light chestLight, groundLight;
        MeshRenderer groundGlow; MaterialPropertyBlock glowBlock;
        float accFlame, accTongue, accSmoke, accEmber, accDebris, accDust, accWind;
        ParticleSystem dust, wind; Transform groundFx;
        Vector3 lastPos, smoothVel, drift, wallNormal, wallPoint; ParticleSystem.Particle[] constrainBuf; bool wallActive, built, hadPos;
        Transform chest, head; Camera viewCam;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity"), CoreId = Shader.PropertyToID("_CoreColor"), MidId = Shader.PropertyToID("_MidColor");
        float glowIntensity = 1f;
        float grow = 1f;   // > 1 while transforming (Profile.TransformScale), eases back to 1 once ascended
        // cáscaras de silueta: SkinnedMeshRenderer duplicados que comparten malla y huesos (el cuerpo no se edita)
        SkinnedMeshRenderer shell, shellDark; MaterialPropertyBlock shellBlock; float shellIntensity = 1f, shellOpacity = 1f;
        static readonly int DriftId = Shader.PropertyToID("_Drift"), BodyBaseId = Shader.PropertyToID("_BodyBase"),
            BodyHeightId = Shader.PropertyToID("_BodyHeight"), OpacityId = Shader.PropertyToID("_Opacity");

        void Awake()
        {
            if (!Transformation) Transformation = GetComponent<AscensionTransformation>();
            if (!Locomotion) Locomotion = GetComponent<ProtagonistaTestLocomotion>();
        }

        void OnDisable() { Weight = 0f; ClearAll(); SetVisible(false); }
        void OnDestroy() { if (root) Destroy(root.gameObject); }

        bool Build()
        {
            if (built) return true;
            if (!Profile) return false;
            if (!Hips) Hips = FindDeep(transform, "Hips");
            if (!Hips) return false;
            BuildSegments();
            if (segments.Count == 0) return false;
            root = new GameObject("Ascension Body Aura (runtime)").transform;   // mundo: no hereda escala/rotación del jugador
            follow = new GameObject("Follow").transform; follow.SetParent(root, false);
            var p = Profile;
            flames = MakeSystem("Aura flames", p.FlameMaterial, true, p.MaxFlames, 0.18f, 0f);
            tongues = MakeSystem("Aura tongues", p.TongueMaterial, true, Mathf.Max(8, p.MaxFlames / 3), 0.12f, 0f);
            smoke = MakeSystem("Aura black smoke", p.SmokeMaterial, true, p.MaxSmoke, 0.12f, 1f);
            embers = MakeSystem("Aura embers", p.EmberMaterial, true, p.MaxEmbers, 0.05f, -0.5f);
            debris = MakeSystem("Aura debris", p.DebrisMaterial, false, p.MaxDebris, 0f, 0f);
            dust = MakeSystem("Aura ground dust", p.DustMaterial, false, p.MaxDust, 0.35f, 3f);
            groundFx = new GameObject("Ground fx").transform; groundFx.SetParent(root, false);
            wind = MakeSystem("Aura ground wind", p.WindMaterial, false, p.MaxWind, 0f, 1f);
            if (wind) { wind.transform.SetParent(groundFx, false); var wm = wind.main; wm.simulationSpace = ParticleSystemSimulationSpace.Local; }
            Configure();
            chestLight = MakeLight("Aura light (chest)");
            groundLight = MakeLight("Aura light (ground)");
            if (p.GroundGlowMaterial)
            {
                var go = new GameObject("Aura ground glow");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = Quad();
                groundGlow = go.AddComponent<MeshRenderer>();
                groundGlow.sharedMaterial = p.GroundGlowMaterial;
                groundGlow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; groundGlow.receiveShadows = false;
                glowBlock = new MaterialPropertyBlock();
                glowIntensity = p.GroundGlowMaterial.HasProperty(IntensityId) ? p.GroundGlowMaterial.GetFloat(IntensityId) : 1f;
            }
            var body = Transformation ? Transformation.Body : GetComponentInChildren<SkinnedMeshRenderer>();
            shell = MakeShell(body, p.ShellMaterial, "Aura silhouette shell");
            shellDark = MakeShell(body, p.ShellDarkMaterial, "Aura silhouette shell (dark)");
            shellBlock = new MaterialPropertyBlock();
            if (p.ShellMaterial && p.ShellMaterial.HasProperty(IntensityId)) shellIntensity = p.ShellMaterial.GetFloat(IntensityId);
            if (p.ShellDarkMaterial && p.ShellDarkMaterial.HasProperty(OpacityId)) shellOpacity = p.ShellDarkMaterial.GetFloat(OpacityId);
            SetVisible(false);
            built = true; return true;
        }

        static SkinnedMeshRenderer MakeShell(SkinnedMeshRenderer src, Material mat, string name)
        {
            if (!src || !src.sharedMesh || !mat) return null;
            var go = new GameObject(name); go.transform.SetParent(src.transform, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = src.sharedMesh; r.bones = src.bones; r.rootBone = src.rootBone; r.localBounds = src.localBounds;
            var mats = new Material[src.sharedMesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.updateWhenOffscreen = false; r.enabled = false;
            return r;
        }

        void UpdateShells()
        {
            var body = Transformation ? Transformation.Body : null;
            bool on = Weight > 0.001f && (!body || (body.enabled && body.gameObject.activeInHierarchy));
            Vector3 d = drift * Profile.ShellDriftSeconds;
            float baseY = transform.position.y;
            if (shell)
            {
                shell.enabled = on;
                if (on) { shellBlock.Clear(); shellBlock.SetVector(DriftId, d); shellBlock.SetFloat(BodyBaseId, baseY); shellBlock.SetFloat(BodyHeightId, bodyHeight); shellBlock.SetFloat(IntensityId, shellIntensity * Weight); shell.SetPropertyBlock(shellBlock); }
            }
            if (shellDark)
            {
                shellDark.enabled = on;
                if (on) { shellBlock.Clear(); shellBlock.SetVector(DriftId, d); shellBlock.SetFloat(BodyBaseId, baseY); shellBlock.SetFloat(BodyHeightId, bodyHeight); shellBlock.SetFloat(OpacityId, shellOpacity * Weight); shellDark.SetPropertyBlock(shellBlock); }
            }
        }

        // ---------- esqueleto ----------
        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
            return null;
        }

        void BuildSegments()
        {
            segments.Clear();
            Transform B(string n) => FindDeep(Hips, n);
            var spine = B("Spine"); chest = B("UpperChest") ? B("UpperChest") : B("Chest"); var neck = B("Neck"); head = B("Head");
            bodyHeight = head ? Mathf.Max(0.5f, (head.position.y - transform.position.y) * 1.3f) : 1.6f;
            void Add(Transform a, Transform b, float r, float w, bool limb = false, bool leg = false, bool top = false)
            { if (a && (b || top)) segments.Add(new Segment { A = a, B = b, Radius = r, Weight = w, Limb = limb, Leg = leg, HeadTop = top }); }
            Add(Hips, spine, 0.11f, 0.9f);
            Add(spine, B("Chest"), 0.12f, 1.2f);
            Add(B("Chest"), chest, 0.13f, 1.3f);
            Add(chest, neck, 0.13f, 1.6f);
            Add(neck, head, 0.07f, 1.0f);
            Add(head, null, 0.1f, 1.2f, top: true);
            foreach (var s in new[] { "Left_", "Right_" })
            {
                Add(B(s + "Shoulder"), B(s + "UpperArm"), 0.065f, 1.3f);
                Add(B(s + "UpperArm"), B(s + "LowerArm"), 0.05f, 1.0f, limb: true);
                Add(B(s + "LowerArm"), B(s + "Hand"), 0.045f, 0.7f, limb: true);
                Add(B(s + "UpperLeg"), B(s + "LowerLeg"), 0.06f, 1.0f, limb: true, leg: true);
                Add(B(s + "LowerLeg"), B(s + "Foot"), 0.05f, 0.7f, limb: true, leg: true);
            }
            RebuildWeights();
        }

        void RebuildWeights()
        {
            cumulative = new float[segments.Count]; totalWeight = 0f; limbIndex.Clear();
            for (int i = 0; i < segments.Count; i++)
            {
                var s = segments[i]; float w = s.Weight * (s.Leg ? Profile.LegWeight : 1f);
                totalWeight += w; cumulative[i] = totalWeight;
                if (s.Limb) limbIndex.Add(i);
            }
            limbCumulative = new float[limbIndex.Count]; limbWeight = 0f;
            for (int i = 0; i < limbIndex.Count; i++) { limbWeight += segments[limbIndex[i]].Weight; limbCumulative[i] = limbWeight; }
        }

        int PickSegment(bool limbsOnly)
        {
            if (limbsOnly && limbIndex.Count > 0)
            {
                float r = Random.value * limbWeight;
                for (int i = 0; i < limbCumulative.Length; i++) if (r <= limbCumulative[i]) return limbIndex[i];
                return limbIndex[limbIndex.Count - 1];
            }
            float x = Random.value * totalWeight;
            for (int i = 0; i < cumulative.Length; i++) if (x <= cumulative[i]) return i;
            return cumulative.Length - 1;
        }

        // punto en la superficie aproximada del segmento (abraza la silueta) y su dirección hacia fuera
        void SamplePoint(bool limbsOnly, out Vector3 point, out Vector3 outward)
        {
            var s = segments[PickSegment(limbsOnly)];
            Vector3 a = s.A.position, b = s.HeadTop ? a + Vector3.up * (bodyHeight * 0.13f) : s.B.position;
            Vector3 axis = b - a; float len = axis.magnitude; Vector3 dir = len > 1e-4f ? axis / len : Vector3.up;
            Vector3 c = a + axis * Random.value;
            Vector3 radial = Vector3.ProjectOnPlane(Random.onUnitSphere, dir);
            if (radial.sqrMagnitude < 1e-6f) radial = Vector3.Cross(dir, Vector3.right);
            radial.Normalize();
            float r = s.Radius * bodyHeight * Profile.BodyThickness * Mathf.Lerp(1f, grow, 0.6f) * Random.Range(0.7f, 1.05f);
            // silueta: las lenguas nacen sobre todo en los bordes vistos desde la cámara (no delante de la cara/pecho)
            if (viewCam && Profile.SilhouetteBias > 0f)
            {
                Vector3 toCam = (viewCam.transform.position - c).normalized;
                Vector3 side = Vector3.ProjectOnPlane(radial, toCam);
                if (side.sqrMagnitude > 1e-4f) radial = Vector3.Slerp(radial, side.normalized, Profile.SilhouetteBias).normalized;
            }
            if (s.HeadTop) radial = (radial + Vector3.up * 0.6f).normalized;
            outward = radial; point = c + radial * r;
            if (wallActive)
            {   // nunca hacia dentro de la pared: el desplazamiento se refleja hacia fuera
                float into = Vector3.Dot(point - c, wallNormal);
                if (into < 0f) { point -= wallNormal * (2f * into); outward = Vector3.Reflect(outward, wallNormal); }
            }
        }

        // ---------- sistemas ----------
        ParticleSystem MakeSystem(string name, Material mat, bool followSpace, int max, float noise, float fudge)
            => CreatePlume(root, followSpace ? follow : null, name, mat, max, noise, fudge);

        // El cuerpo y la espada comparten las semillas UV y la disolución de los materiales de Ascensión.
        internal static ParticleSystem CreatePlume(Transform root, Transform follow, string name, Material mat, int max, float noise, float fudge)
        {
            if (!mat) return null;
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = Mathf.Max(4, max);
            main.startSpeed = 0f; main.gravityModifier = 0f; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (follow) { main.simulationSpace = ParticleSystemSimulationSpace.Custom; main.customSimulationSpace = follow; }
            else main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;   // emisión manual desde los huesos
            var sh = ps.shape; sh.enabled = false;
            if (noise > 0f)
            {
                var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = 2.6f; n.scrollSpeed = 1.4f;
                n.quality = ParticleSystemNoiseQuality.Medium; n.damping = true;
            }
            var cd = ps.customData; cd.enabled = true;   // semilla por partícula para el ruido del shader (TEXCOORD0.zw)
            cd.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
            cd.SetVectorComponentCount(ParticleSystemCustomData.Custom1, 2);
            cd.SetVector(ParticleSystemCustomData.Custom1, 0, new ParticleSystem.MinMaxCurve(0f, 10f));
            cd.SetVector(ParticleSystemCustomData.Custom1, 1, new ParticleSystem.MinMaxCurve(0f, 10f));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.sortingFudge = fudge;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.alignment = ParticleSystemRenderSpace.View; r.maxParticleSize = 2f;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1XY });
            ps.Play();
            return ps;
        }

        static Gradient Fade(float a0, float peakAt, float end = 0f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(1f, peakAt), new GradientAlphaKey(end, 1f) });
            return g;
        }

        static ParticleSystem.MinMaxCurve Curve(params float[] tv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < tv.Length; i += 2) c.AddKey(new Keyframe(tv[i], tv[i + 1]));
            return new ParticleSystem.MinMaxCurve(1f, c);
        }

        internal static void ConfigurePlumes(ParticleSystem flames, ParticleSystem tongues, ParticleSystem smoke)
        {
            // el alfa del color de vértice es el umbral de disolución del shader: entra rápido y se deshace al final
            if (flames) { var c = flames.colorOverLifetime; c.enabled = true; c.color = Fade(0.5f, 0.14f); var s = flames.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.55f, 0.3f, 1f, 1f, 0.7f); }
            if (tongues) { var c = tongues.colorOverLifetime; c.enabled = true; c.color = Fade(0.45f, 0.2f); var s = tongues.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.5f, 0.35f, 1f, 1f, 0.8f); }
            if (smoke) { var c = smoke.colorOverLifetime; c.enabled = true; c.color = Fade(0.35f, 0.22f); var s = smoke.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.6f, 1f, 1.35f); }
        }

        void Configure()
        {
            ConfigurePlumes(flames, tongues, smoke);
            if (embers)
            {
                var c = embers.colorOverLifetime; c.enabled = true; c.color = Fade(1f, 0.1f);
                var s = embers.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 1f, 1f, 0.3f);
                var r = embers.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1.6f;
            }
            if (dust)
            {
                var c = dust.colorOverLifetime; c.enabled = true; c.color = Fade(0.6f, 0.2f);
                var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = Curve(0f, 0.45f, 0.4f, 1f, 1f, 1.5f);
                var lim = dust.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.35f; lim.dampen = 0.08f;   // rueda y se frena
                var rot = dust.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            }
            if (wind)
            {
                var c = wind.colorOverLifetime; c.enabled = true; c.color = Fade(0.4f, 0.25f);
                var v = wind.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local;
                v.orbitalY = new ParticleSystem.MinMaxCurve(Profile.WindOrbit); v.radial = new ParticleSystem.MinMaxCurve(0.25f);
                // estelas: la cola de cada partícula dibuja el arco de su órbita alrededor de los pies
                var tr = wind.trails; tr.enabled = true; tr.mode = ParticleSystemTrailMode.PerParticle; tr.lifetime = new ParticleSystem.MinMaxCurve(Profile.WindTrail);
                tr.minVertexDistance = 0.03f; tr.worldSpace = false; tr.dieWithParticles = true; tr.sizeAffectsWidth = true;
                tr.textureMode = ParticleSystemTrailTextureMode.Stretch; tr.widthOverTrail = Curve(0f, 0.2f, 0.35f, 1f, 1f, 0f);
                tr.colorOverLifetime = new ParticleSystem.MinMaxGradient(Fade(0.5f, 0.3f));
                var r = wind.GetComponent<ParticleSystemRenderer>(); r.trailMaterial = Profile.WindMaterial; r.minParticleSize = 0f; r.maxParticleSize = 0.002f;   // solo se ve la estela
            }
            ConfigureDebris(debris, Profile.DebrisGravity);
        }

        internal static void ConfigureDebris(ParticleSystem debris, float gravity)
        {
            if (debris)
            {
                var r = debris.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = RockMesh(); r.alignment = ParticleSystemRenderSpace.World;
                r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
                var main = debris.main; main.startRotation3D = true; main.gravityModifier = gravity;
                var rot = debris.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-3f, 3f); rot.y = new ParticleSystem.MinMaxCurve(-3f, 3f); rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
                var s = debris.sizeOverLifetime; s.enabled = true; s.size = Curve(0f, 0.4f, 0.15f, 1f, 0.8f, 1f, 1f, 0f);
                var col = debris.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.quality = ParticleSystemCollisionQuality.Low;   // rebotan en el suelo
                col.bounce = 0.3f; col.dampen = 0.4f; col.lifetimeLoss = 0.15f; col.radiusScale = 0.5f;
                var cd = debris.customData; cd.enabled = false;
            }
        }

        Light MakeLight(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(follow, false);
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false; return l;
        }

        static Mesh quad;
        static Mesh Quad()
        {
            if (quad) return quad;
            quad = new Mesh { name = "AuraGroundQuad" };
            quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.RecalculateNormals(); quad.RecalculateBounds();
            return quad;
        }

        // roca low-poly: octaedro con vértices perturbados (caras planas, estilo low-poly)
        static Mesh rock;
        static Mesh RockMesh()
        {
            if (rock) return rock;
            var st = Random.state; Random.InitState(7731);
            Vector3[] b = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            int[] f = { 0, 4, 3, 0, 3, 5, 0, 5, 2, 0, 2, 4, 1, 3, 4, 1, 5, 3, 1, 2, 5, 1, 4, 2 };
            for (int i = 0; i < b.Length; i++) b[i] = b[i] * Random.Range(0.7f, 1.15f) + Random.insideUnitSphere * 0.18f;
            var v = new Vector3[f.Length]; var t = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { v[i] = b[f[i]] * 0.5f; t[i] = i; }
            Random.state = st;
            rock = new Mesh { name = "AuraDebrisRock", vertices = v, triangles = t };
            rock.RecalculateNormals(); rock.RecalculateBounds();
            return rock;
        }

        // ---------- cuadro ----------
        bool WantsOn()
        {
            if (ForceOn) return true;
            if (!Transformation || !Transformation.isActiveAndEnabled || Transformation.Suppressed) return false;
            if (Transformation.State == AscensionState.Ascended) return true;
            if (Transformation.State != AscensionState.Transforming || !Transformation.Profile) return false;
            if (Profile.StartAtTime >= 0f) return Transformation.ElapsedTime >= Profile.StartAtTime;
            return Profile.StartAtExplosion && Transformation.ElapsedTime >= Transformation.Profile.ExplosionAt;
        }

        void LateUpdate()
        {
            if (!Profile) return;
            float target = WantsOn() ? 1f : Mathf.Clamp01(SpellStrength);
            bool want = target > 0;
            if (!want && Weight <= 0f) return;
            if (!built) { if (!want) return; if (!Build()) return; }
            if (Transformation && Transformation.Suppressed && Weight > 0f) { Weight = 0f; ClearAll(); SetVisible(false); return; }
            float dt = Time.deltaTime;
            Weight = Mathf.MoveTowards(Weight, target, dt / Mathf.Max(0.01f, want ? Profile.FadeIn : Profile.FadeOut));
            float growTarget = Transformation && Transformation.State == AscensionState.Transforming ? Profile.TransformScale : 1f;
            grow = Mathf.MoveTowards(grow, growTarget, dt * Mathf.Max(0.01f, Profile.TransformScale - 1f) / Profile.TransformSettle);
            follow.position = transform.position;
            if (!viewCam || !viewCam.isActiveAndEnabled) viewCam = Camera.main;
            TrackMotion(dt);
            bool visible = Weight > 0.001f;
            SetVisible(visible);
            UpdateShells();
            if (!visible) { accFlame = accTongue = accSmoke = accEmber = accDebris = accDust = accWind = 0f; return; }
            Emit(dt);
            if (wallActive) { ConstrainToWall(flames); ConstrainToWall(tongues); ConstrainToWall(smoke); ConstrainToWall(embers); }
            UpdateLights();
            UpdateGroundGlow();
        }

        void TrackMotion(float dt)
        {
            Vector3 pos = transform.position;
            if (!hadPos || dt <= 0f) { lastPos = pos; hadPos = true; }
            Vector3 v = (pos - lastPos) / Mathf.Max(dt, 1e-4f); lastPos = pos;
            if (v.sqrMagnitude > 60f * 60f) v = smoothVel;   // teletransporte: no se convierte en un tirón
            smoothVel = Vector3.Lerp(smoothVel, v, 1f - Mathf.Exp(-Profile.DragSharpness * dt));
            Vector3 h = Vector3.ProjectOnPlane(smoothVel, Vector3.up);
            float speed = h.magnitude;
            Vector3 target = speed > 0.05f ? -h / speed * Mathf.Min(speed * Profile.DragPerSpeed, Profile.MaxDrag) : Vector3.zero;
            // subida/caída: el aura también se queda ligeramente atrás en vertical
            target += Vector3.up * Mathf.Clamp(-smoothVel.y * Profile.DragPerSpeed * 0.5f, -Profile.MaxDrag * 0.5f, Profile.MaxDrag * 0.5f);
            drift = target;
            // pared cercana (Wall Run o de pie junto a un muro): 8 direcciones horizontales desde el pecho y la cadera,
            // independientes de la inclinación del cuerpo durante el Wall Run
            wallActive = false;
            if (chest && Profile.WallProbe > 0f)
            {
                float best = float.MaxValue;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 o = k == 0 ? chest.position : (Hips ? Hips.position : transform.position + Vector3.up * bodyHeight * 0.5f);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 dir = Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.forward;
                        int n = Physics.RaycastNonAlloc(o, dir, probeHits, Profile.WallProbe, ~0, QueryTriggerInteraction.Ignore);   // sin asignaciones (16 consultas por cuadro)
                        for (int j = 0; j < n; j++)
                        {
                            var h2 = probeHits[j];
                            if (!h2.transform.IsChildOf(transform) && Mathf.Abs(h2.normal.y) < 0.6f && h2.distance < best) { best = h2.distance; wallNormal = h2.normal; wallPoint = h2.point; wallActive = true; }
                        }
                    }
                }
            }
        }

        bool Grounded()
        {
            if (Locomotion) return !Locomotion.IsAirborne && !Locomotion.IsWallRunning;
            return GroundHit(out _) && true;
        }

        // 32 impactos por rayo de sondeo: el cuerpo del jugador y el escenario cercano nunca se acercan a ese número
        static readonly RaycastHit[] probeHits = new RaycastHit[32];

        bool GroundHit(out RaycastHit best)
        {
            best = default; bool found = false;
            Vector3 o = (Hips ? Hips.position : transform.position) + Vector3.up * 0.1f;
            int n = Physics.RaycastNonAlloc(o, Vector3.down, probeHits, Profile.GroundGlowMaxHeight + 1f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = probeHits[i];
                if (h.transform.IsChildOf(transform) || h.normal.y < 0.5f) continue;
                if (!found || h.distance < best.distance) { best = h; found = true; }
            }
            return found;
        }

        void Emit(float dt)
        {
            var p = Profile; float w = Weight, wg = Weight * grow;
            Vector3 wallPush = wallActive ? wallNormal * p.WallPush : Vector3.zero;
            if (flames)
            {
                accFlame += p.FlameRate * wg * dt;
                while (accFlame >= 1f) { accFlame -= 1f; EmitBody(flames, false, p.FlameLifetime, p.FlameSize, p.FlameRise, p.FlameTint, 0.25f, wallPush, true); }
            }
            if (tongues)
            {
                accTongue += p.TongueRate * wg * dt;
                while (accTongue >= 1f) { accTongue -= 1f; EmitBody(tongues, false, p.TongueLifetime, p.TongueSize, p.TongueRise, p.FlameTint, 0.1f, wallPush, false); }
            }
            if (smoke)
            {
                accSmoke += p.SmokeRate * w * dt;
                while (accSmoke >= 1f)
                {
                    accSmoke -= 1f;
                    bool limb = Random.value < p.SmokeLimbBias;
                    // en brazos/piernas el humo cuelga (estrías oscuras); en el torso sube
                    var rise = limb ? new Vector2(-0.25f, 0.15f) : p.SmokeRise;
                    EmitBody(smoke, limb, p.SmokeLifetime, p.SmokeSize, rise, Color.white, 0.15f, wallPush, true);
                }
                // motas oscuras (brasas negras) con el material del humo
                accEmber += p.EmberRate * w * dt;
            }
            if (embers)
            {
                if (!smoke) accEmber += p.EmberRate * w * dt;
                while (accEmber >= 1f)
                {
                    accEmber -= 1f;
                    bool dark = smoke && Random.value < p.DarkEmberFraction;
                    EmitBody(dark ? smoke : embers, false, p.EmberLifetime, p.EmberSize, p.EmberRise, dark ? Color.white : p.EmberColor, 0.35f, wallPush, false);
                }
            }
            EmitGround(dt, w);
        }

        // ---------- efecto de suelo (referencia: polvo que rueda con viento y rocas del suelo lanzadas) ----------
        // Agrupado para poder sustituirlo por superficie (agua: ondas y gotas; lava; nieve: niebla y copos) más adelante;
        // de momento todas las superficies usan este efecto "por defecto" teñido con el color del suelo.
        void EmitGround(float dt, float w)
        {
            var p = Profile;
            if (!Grounded() || !GroundHit(out var g)) { accDebris = accDust = accWind = 0f; return; }
            if (groundFx) { groundFx.position = g.point + g.normal * 0.03f; }
            float speed = Vector3.ProjectOnPlane(smoothVel, Vector3.up).magnitude;
            float calm = 1f - Mathf.Clamp01(speed / Mathf.Max(0.1f, p.DebrisMaxSpeed));   // corriendo se levanta menos
            Color ground = GroundColor(g.collider);
            if (debris)
            {
                accDebris += p.DebrisRate * w * Mathf.Lerp(0.25f, 1f, calm) * dt;
                while (accDebris >= 1f)
                {
                    accDebris -= 1f;
                    Vector2 r2 = Random.insideUnitCircle.normalized; float rad = Random.Range(p.DebrisRing.x, p.DebrisRing.y) * bodyHeight;
                    Vector3 outward = new Vector3(r2.x, 0f, r2.y);
                    var c = ground * Random.Range(0.75f, 1.1f); c.a = 1f;
                    debris.Emit(new ParticleSystem.EmitParams
                    {
                        position = g.point + outward * rad + Vector3.up * 0.03f,
                        velocity = Vector3.up * Random.Range(p.DebrisRise.x, p.DebrisRise.y) + outward * Random.Range(p.DebrisOutward.x, p.DebrisOutward.y),
                        startLifetime = Random.Range(p.DebrisLifetime.x, p.DebrisLifetime.y),
                        startSize = Random.Range(p.DebrisSize.x, p.DebrisSize.y) * bodyHeight,
                        rotation3D = Random.insideUnitSphere * 180f,
                        angularVelocity3D = Random.insideUnitSphere * 540f,
                        startColor = c
                    }, 1); Emitted++;
                }
            }
            if (dust)
            {
                accDust += p.DustRate * w * Mathf.Lerp(0.5f, 1f, calm) * dt;
                while (accDust >= 1f)
                {
                    accDust -= 1f;
                    Vector2 r2 = Random.insideUnitCircle.normalized; Vector3 outward = new Vector3(r2.x, 0f, r2.y);
                    Vector3 tangent = Vector3.Cross(Vector3.up, outward);
                    var c = Color.Lerp(p.DustColor, ground, p.DustGroundTint); c.a = 1f;   // el alfa de vértice es la disolución del shader; la opacidad va en el material
                    float size = Random.Range(p.DustSize.x, p.DustSize.y) * bodyHeight;
                    dust.Emit(new ParticleSystem.EmitParams
                    {
                        // centro elevado ~1/3 del tamaño: el plano de la partícula no corta el suelo (sin bordes rectos)
                        position = g.point + outward * Random.Range(0.15f, 0.5f) * bodyHeight + Vector3.up * (size * p.DustLift),
                        velocity = outward * Random.Range(p.DustOutward.x, p.DustOutward.y) + tangent * p.DustSwirl + Vector3.up * Random.Range(0f, 0.08f) - drift * 0.5f,
                        startLifetime = Random.Range(p.DustLifetime.x, p.DustLifetime.y),
                        startSize = size,
                        rotation = Random.Range(0f, 360f),
                        startColor = c
                    }, 1); Emitted++;
                }
            }
            if (wind)
            {
                accWind += p.WindRate * w * dt;
                while (accWind >= 1f)
                {
                    accWind -= 1f;
                    Vector2 r2 = Random.insideUnitCircle.normalized; Vector3 outward = new Vector3(r2.x, 0f, r2.y);
                    float rad = Random.Range(p.WindRadius.x, p.WindRadius.y) * bodyHeight;
                    Vector3 tangent = Vector3.Cross(Vector3.up, outward);
                    wind.Emit(new ParticleSystem.EmitParams
                    {
                        // en espacio local del emisor de suelo (centrado en los pies): la órbita curva la estela
                        position = outward * rad + Vector3.up * Random.Range(0.01f, 0.07f) * bodyHeight,
                        velocity = tangent * Random.Range(p.WindSpeed.x, p.WindSpeed.y) + outward * 0.4f,
                        startLifetime = Random.Range(p.WindLifetime.x, p.WindLifetime.y),
                        startSize = Random.Range(p.WindSize.x, p.WindSize.y) * bodyHeight,
                        startColor = p.WindColor
                    }, 1); Emitted++;
                }
            }
        }

        // color del suelo pisado (material del renderer del collider), en caché por collider
        Collider groundCol; Color groundColor = Color.gray;
        Color GroundColor(Collider col)
        {
            if (col == groundCol) return groundColor;
            groundCol = col; groundColor = new Color(0.55f, 0.52f, 0.5f);
            if (Profile.UseGroundColor && col)
            {
                var r = col.GetComponent<Renderer>();
                var m = r ? r.sharedMaterial : null;
                if (m) groundColor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : groundColor;
                groundColor = Color.Lerp(groundColor, new Color(0.55f, 0.52f, 0.5f), 0.25f);
            }
            return groundColor;
        }

        // ninguna partícula viva atraviesa el plano de la pared cercana: se devuelve a un margen y pierde la velocidad hacia ella
        void ConstrainToWall(ParticleSystem ps)
        {
            if (!ps) return;
            int count = ps.particleCount; if (count == 0) return;
            if (constrainBuf == null || constrainBuf.Length < ps.main.maxParticles) constrainBuf = new ParticleSystem.Particle[ps.main.maxParticles];
            int n = ps.GetParticles(constrainBuf);
            bool changed = false; Vector3 origin = follow.position; float margin = 0.04f;
            for (int i = 0; i < n; i++)
            {
                Vector3 w = constrainBuf[i].position + origin;
                float d = Vector3.Dot(w - wallPoint, wallNormal) - constrainBuf[i].GetCurrentSize(ps) * 0.25f;
                if (d >= margin) continue;
                constrainBuf[i].position += wallNormal * (margin - d);
                Vector3 v = constrainBuf[i].velocity; float into = Vector3.Dot(v, wallNormal);
                if (into < 0f) constrainBuf[i].velocity = v - wallNormal * into;
                changed = true;
            }
            if (changed) ps.SetParticles(constrainBuf, n);
        }

        void EmitBody(ParticleSystem ps, bool limbsOnly, Vector2 life, Vector2 size, Vector2 rise, Color color, float outSpeed, Vector3 wallPush, bool randomRotation)
        {
            SamplePoint(limbsOnly, out var point, out var outward);
            var ep = new ParticleSystem.EmitParams
            {
                position = point - follow.position,   // espacio de simulación que sigue al cuerpo (sin rotación ni escala)
                velocity = Vector3.up * Random.Range(rise.x, rise.y) * Mathf.Sqrt(grow) + outward * outSpeed + drift + wallPush,
                startLifetime = Random.Range(life.x, life.y),
                startSize = Random.Range(size.x, size.y) * bodyHeight * grow,
                startColor = color,
                rotation = randomRotation ? Random.Range(-28f, 28f) : Random.Range(-8f, 8f)
            };
            ps.Emit(ep, 1); Emitted++;
        }

        void UpdateLights()
        {
            var p = Profile; float t = Time.time * p.LightFlickerSpeed;
            float flick = 1f - p.LightFlicker + p.LightFlicker * 2f * Mathf.PerlinNoise(t, 0.37f);
            if (chestLight)
            {
                chestLight.enabled = true; chestLight.color = p.LightColor; chestLight.range = p.LightRange * bodyHeight;
                chestLight.intensity = p.LightIntensity * Weight * flick * (wallActive ? Mathf.Lerp(1f, p.WallLightScale, 0.5f) : 1f);
                Vector3 c = chest ? chest.position : transform.position + Vector3.up * bodyHeight * 0.6f;
                chestLight.transform.position = c + (wallActive ? wallNormal * 0.15f : Vector3.zero) - drift * 0.05f;
            }
            if (groundLight)
            {
                float flick2 = 1f - p.LightFlicker + p.LightFlicker * 2f * Mathf.PerlinNoise(t * 1.3f, 5.1f);
                groundLight.enabled = true; groundLight.color = p.LightColor; groundLight.range = p.GroundLightRange * bodyHeight;
                groundLight.intensity = p.GroundLightIntensity * Weight * flick2 * (wallActive ? p.WallLightScale : 1f);
                // cerca de los pies en el suelo; junto a la pared durante el Wall Run
                Vector3 basePos = transform.position + Vector3.up * bodyHeight * 0.18f;
                groundLight.transform.position = wallActive ? (chest ? chest.position : basePos) + wallNormal * 0.25f : basePos;
            }
        }

        void UpdateGroundGlow()
        {
            if (!groundGlow) return;
            if (!GroundHit(out var g)) { groundGlow.enabled = false; return; }
            float height = (Hips ? Hips.position.y : transform.position.y) - g.point.y;
            float fade = 1f - Mathf.Clamp01((height - bodyHeight * 0.5f) / Mathf.Max(0.1f, Profile.GroundGlowMaxHeight));
            if (fade <= 0.01f) { groundGlow.enabled = false; return; }
            groundGlow.enabled = true;
            var tr = groundGlow.transform;
            tr.position = g.point + g.normal * 0.02f;
            tr.rotation = Quaternion.FromToRotation(Vector3.up, g.normal);
            float s = Profile.GroundGlowSize * bodyHeight * (0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 3f, 1.7f));
            tr.localScale = new Vector3(s, 1f, s);
            glowBlock.Clear(); glowBlock.SetFloat(IntensityId, glowIntensity * Weight * fade);
            glowBlock.SetColor(MidId, Profile.GroundGlowColor); glowBlock.SetColor(CoreId, Profile.GroundGlowColor * 1.6f);
            groundGlow.SetPropertyBlock(glowBlock);
        }

        void SetVisible(bool on)
        {
            if (!built) return;
            if (!on)
            {
                if (chestLight) chestLight.enabled = false;
                if (groundLight) groundLight.enabled = false;
                if (groundGlow) groundGlow.enabled = false;
                if (shell) shell.enabled = false;
                if (shellDark) shellDark.enabled = false;
            }
        }

        void ClearAll()
        {
            foreach (var ps in new[] { flames, tongues, smoke, embers, debris, dust, wind }) if (ps) ps.Clear(true);
        }
    }
}
