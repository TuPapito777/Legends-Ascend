using LegendsAscend.Vfx.Ascension;
using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Anime accents of the Y transformation ("efectos" reference language, in the profile's own palette), on top of the
    // Ascension layers: energy drawn in and lightning around the body while it gathers (driven by the timeline's
    // Gather/Lightning curves), a beam at the first flash, a full eruption at the explosion (rings, pillar, ground
    // lightning, sparks, residual crackle, screen ripple) and a sparse crackle on the body while ascended.
    // Reads AscensionTransformation state/events only: never touches its gameplay (AscensionGameplay) or timeline.
    [DefaultExecutionOrder(10040), DisallowMultipleComponent]
    public sealed class RefAscensionFx : MonoBehaviour
    {
        public AscensionTransformation Transformation;
        public RefShadowTrail Shadow;
        [Range(0f, 3f)] public float Intensity = 1f;
        [Tooltip("Seconds between body crackles while ascended (0 = none). Provisional.")]
        [Min(0f)] public float AscendedCrackle = .45f;
        public bool ScreenEffects = true;

        [Header("Rocks lifted from the ground (03-12, user: more scenery effects; presentation only, no colliders)")]
        [Range(0, 40)] public int RockCount = 18;
        [Tooltip("Optional rock material; empty = a plain lit stone colour created at runtime.")]
        public Material RockMaterial;
        public Color RockColor = new Color(.34f, .31f, .29f, 1f);
        public Vector2 RockRadius = new Vector2(1.2f, 3.4f);
        public Vector2 RockSize = new Vector2(.12f, .42f);
        public Vector2 RockHeight = new Vector2(.5f, 2.6f);
        [Tooltip("Rocks start leaving the ground over this window (s from the start of the transformation).")]
        public Vector2 RockStart = new Vector2(.1f, 1.4f);
        [Min(.1f)] public float RockRise = 1.8f;
        [Min(0f)] public float RockBlast = 7f;

        sealed class Rock { public Transform T; public MeshRenderer R; public Vector3 Home, Vel, Spin; public float Size, Height, Start, Age, Life; public bool Up, Flying; }
        Rock[] rocks; Mesh[] rockMeshes; Material rockMat; float clock;
        enum RockPhase { Idle, Rising, Released }
        RockPhase rockPhase;

        float prevTime = -1f, gatherTimer, boltTimer, lightTimer, idleTimer;

        void Awake()
        {
            if (!Transformation) Transformation = GetComponent<AscensionTransformation>();
            if (!Shadow) Shadow = GetComponent<RefShadowTrail>();
        }

        void OnEnable() { if (Transformation) { Transformation.Started += OnStarted; Transformation.Exploded += OnExploded; } }
        void OnDisable() { if (Transformation) { Transformation.Started -= OnStarted; Transformation.Exploded -= OnExploded; } HideRocks(); }
        void OnDestroy()
        {
            if (rocks != null) foreach (var r in rocks) if (r.T) Destroy(r.T.gameObject);
            if (rockMeshes != null) foreach (var m in rockMeshes) if (m) Destroy(m);
            if (rockMat && rockMat != RockMaterial) Destroy(rockMat);
        }

        float K => Intensity;
        AscensionVfxProfile Profile => Transformation ? Transformation.Profile : null;
        Vector3 Chest => transform.position + Vector3.up * .95f;
        Vector3 Ground => transform.position + Vector3.up * .05f;
        bool Visible => Transformation && !Transformation.Suppressed && Transformation.Body && Transformation.Body.enabled && Transformation.Body.gameObject.activeInHierarchy;

        // charge palette while gathering, persistent palette once ascended; both blend to gold as the profile asks
        RefFx.TintScope Tint(bool ascended)
        {
            var p = Profile;
            if (!p) return RefFx.Tint(new Color(1.4f, .3f, 4.2f), new Color(.5f, .05f, 1.6f));
            float gold = ascended ? p.FinalAuraGold : Transformation.LastFrame.Gold;
            Color halo = Color.Lerp(ascended ? p.PersistentBoltColor : p.ChargeBolt, p.GoldBolt, gold);
            Color deep = Color.Lerp(p.ChargeEdge, p.GoldEdge, gold);
            return RefFx.Tint(halo, deep);
        }

        void OnStarted()
        {
            prevTime = 0f; gatherTimer = boltTimer = lightTimer = idleTimer = 0f;
            PlaceRocks();
            using (Tint(false))
            {
                RefFx.Glow(Chest, .4f, 1.3f, .35f, .5f * K, transform, true);
                WindWave(2.6f, .8f);
            }
        }

        // 03-12 user: "quita los rayos ... algún efecto tipo ola de viento": a ring of wind crescents (striated wind lines)
        // leaving the feet, a thin broken ring and a little dust. No lightning, no light columns.
        void WindWave(float radius, float strength, float delay = 0f)
        {
            Vector3 g = Ground + Vector3.up * .25f; float k = K * strength, spin = Random.Range(0f, 120f);
            for (int i = 0; i < 3; i++)
            {
                Quaternion rot = Quaternion.Euler(0f, spin + i * 120f, 0f);
                RefFx.ForceWave(g, rot, .5f, radius, .5f, rot * Vector3.forward * radius * .25f, 1f * k, false, delay + i * .015f);
            }
            RefFx.Ring(Ground, Vector3.up, .4f, radius * 1.1f, .45f, false, .45f * k, true, delay);
            RefFx.Smoke(Ground, Mathf.RoundToInt(4 + 4 * strength), .9f, .8f, Vector3.up * .2f, radius * .35f);
        }

        void OnExploded()
        {
            if (!Visible) return;
            Vector3 chest = Chest; float k = K;
            BlastRocks();
            using (Tint(false))
            {
                WindWave(7f, 1.5f);
                WindWave(4.5f, 1f, .08f);
                RefFx.Flare(chest, 2.4f * k, .2f, 1f * k);
                RefFx.Glow(chest, 1.2f, 3.2f, .3f, .6f * k);
                RefFx.Sparks(chest, 60, 5f, 16f, .5f, Vector3.up * .8f, 1f, .05f);
                RefFx.Glitter(chest + Vector3.up * .5f, 3f, 60, 1.3f);
                RefFx.Flash(chest + Vector3.up, 14f * k, 12f, .45f, true);
            }
            RefFx.Shake(.04f);
        }

        void LateUpdate()
        {
            var t = Transformation;
            if (!t || t.State == AscensionState.Base) { prevTime = -1f; HideRocks(); return; }
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (!Visible) { HideRocks(); return; }
            TickRocks(dt);
            if (t.State == AscensionState.Transforming) TickTransforming(dt);
            else TickAscended(dt);
        }

        void TickTransforming(float dt)
        {
            var t = Transformation; var f = t.LastFrame; var p = Profile;
            float now = t.ElapsedTime, k = K;
            Vector3 chest = Chest;
            using (Tint(false))
            {
                // first flash of the timeline: a stronger wind wave (was a light column)
                if (p && prevTime >= 0f && prevTime < p.FlashAt && now >= p.FlashAt)
                {
                    WindWave(4.5f, 1.2f);
                    RefFx.Flare(chest, 1.6f * k, .14f, .9f * k);
                    RefFx.Shake(.015f);
                }
                if (now < (p ? p.ExplosionAt : 4f))
                {
                    float gather = Mathf.Clamp01(f.Gather);
                    if ((gatherTimer -= dt) <= 0f && gather > .02f)
                    {
                        gatherTimer = .1f;
                        RefFx.Converge(chest, 1.4f + 1.2f * gather, 1 + Mathf.RoundToInt(2 * gather), .26f);
                    }
                    // the power pushes the air out in waves, more often as it builds
                    if ((boltTimer -= dt) <= 0f) { boltTimer = Mathf.Lerp(1f, .55f, gather); WindWave(Mathf.Lerp(2.6f, 4f, gather), Mathf.Lerp(.6f, 1f, gather)); }
                    if ((lightTimer -= dt) <= 0f) { lightTimer = .22f; RefFx.Flash(chest, (2f + 4f * gather) * k, 5f, .26f, true); }
                }
            }
            prevTime = now;
        }

        void TickAscended(float dt) { }   // 03-12 user: after the transformation only the aura (no crackle)

        // ------------------------------------------------------------------ rocks
        void EnsureRocks()
        {
            if (rocks != null && rocks.Length == RockCount) return;
            if (rocks != null) foreach (var r in rocks) if (r.T) Destroy(r.T.gameObject);
            if (rockMeshes == null) { rockMeshes = new Mesh[4]; for (int i = 0; i < 4; i++) rockMeshes[i] = BuildRock(i * 7919 + 13); }
            if (!rockMat)
            {
                if (RockMaterial) rockMat = RockMaterial;
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit");
                    rockMat = new Material(sh ? sh : Shader.Find("Standard")) { name = "Ascension rocks (runtime)", hideFlags = HideFlags.DontSave };
                    rockMat.SetColor("_BaseColor", RockColor); rockMat.SetColor("_Color", RockColor); rockMat.SetFloat("_Smoothness", .08f);
                }
            }
            rocks = new Rock[RockCount];
            for (int i = 0; i < rocks.Length; i++)
            {
                var go = new GameObject("Ascension rock " + i) { hideFlags = HideFlags.DontSave };
                go.AddComponent<MeshFilter>().sharedMesh = rockMeshes[i % rockMeshes.Length];
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = rockMat; r.enabled = false;
                rocks[i] = new Rock { T = go.transform, R = r };
            }
        }

        void PlaceRocks()
        {
            HideRocks();
            if (RockCount <= 0) return;
            EnsureRocks(); clock = 0f;
            rockPhase = RockPhase.Rising;
            Vector3 c = transform.position;
            for (int i = 0; i < rocks.Length; i++)
            {
                var r = rocks[i];
                float ang = (i + Random.value * .8f) / rocks.Length * Mathf.PI * 2f, rad = Random.Range(RockRadius.x, RockRadius.y);
                Vector3 p = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad;
                if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform)) p = hit.point;
                else p.y = c.y;
                r.Home = p; r.Size = Random.Range(RockSize.x, RockSize.y); r.Height = Random.Range(RockHeight.x, RockHeight.y) * Mathf.Lerp(1f, .6f, (rad - RockRadius.x) / Mathf.Max(.01f, RockRadius.y - RockRadius.x));
                r.Start = Random.Range(RockStart.x, RockStart.y); r.Age = 0f; r.Up = r.Flying = false;
                r.Spin = Random.onUnitSphere * Random.Range(20f, 70f);
                r.T.SetPositionAndRotation(p - Vector3.up * r.Size, Random.rotation); r.T.localScale = Vector3.one * r.Size; r.R.enabled = false;
            }
        }

        void BlastRocks()
        {
            if (rockPhase != RockPhase.Rising) return;
            rockPhase = RockPhase.Released;
            Vector3 c = transform.position;
            foreach (var r in rocks)
            {
                // El reloj de la pose puede llegar al estallido antes del primer RockStart.
                // Las piedras que aún no salieron reciben el impulso desde el suelo.
                if (!r.Up || r.T.position.y < r.Home.y)
                    r.T.position = r.Home;
                r.R.enabled = true;
                Vector3 out_ = r.T.position - c; out_.y = 0f; out_ = out_.sqrMagnitude > 1e-4f ? out_.normalized : Random.onUnitSphere;
                r.Flying = true; r.Age = 0f; r.Life = Random.Range(1f, 1.6f);
                r.Vel = out_ * RockBlast * Random.Range(.6f, 1.2f) + Vector3.up * Random.Range(1.5f, 4.5f); r.Spin *= 4f;
            }
        }

        void TickRocks(float dt)
        {
            if (rockPhase == RockPhase.Idle) return;
            if (rockPhase == RockPhase.Rising && Transformation.State == AscensionState.Ascended)
                BlastRocks();
            clock += dt;
            bool anyFlying = false;
            for (int i = 0; i < rocks.Length; i++)
            {
                var r = rocks[i];
                if (r.Flying)
                {   // blown away by the explosion: ballistic, tumbling, shrinks out
                    r.Age += dt;
                    r.T.position += (r.Vel + Physics.gravity * (.5f * dt)) * dt;
                    r.Vel += Physics.gravity * dt;
                    r.T.Rotate(r.Spin * dt, Space.World);
                    float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, 1f, r.Age / r.Life));
                    r.T.localScale = Vector3.one * r.Size * k;
                    if (r.Age >= r.Life || (r.Vel.y < 0f && r.T.position.y < r.Home.y - r.Size))
                    {
                        r.Flying = false;
                        r.R.enabled = false;
                    }
                    else anyFlying = true;
                    continue;
                }
                if (rockPhase != RockPhase.Rising || clock < r.Start) continue;
                if (!r.Up)
                {   // breaks off the ground: dust puff + chips
                    r.Up = true; r.R.enabled = true;
                    RefFx.Smoke(r.Home + Vector3.up * .05f, 2, .5f + r.Size, .9f, Vector3.up * .3f, .25f);
                    RefFx.Sparks(r.Home + Vector3.up * .05f, 3, .8f, 2.5f, .4f, Vector3.up, .7f, .03f);
                }
                float u = Mathf.Clamp01((clock - r.Start) / RockRise), e = 1f - (1f - u) * (1f - u) * (1f - u);
                float bob = Mathf.Sin((clock + i) * 3.1f) * .06f * u;
                r.T.position = r.Home + Vector3.up * (Mathf.Lerp(-r.Size, r.Height, e) + bob);
                r.T.Rotate(r.Spin * dt * (.3f + .7f * u), Space.World);
            }
            if (rockPhase == RockPhase.Released && !anyFlying) rockPhase = RockPhase.Idle;
        }

        void HideRocks()
        {
            if (rockPhase == RockPhase.Idle) return;
            rockPhase = RockPhase.Idle;
            foreach (var r in rocks) { r.Up = r.Flying = false; if (r.R) r.R.enabled = false; }
        }

        // low-poly faceted stone: jittered icosahedron, flat shaded (one normal per face)
        internal static Mesh BuildRock(int seed)
        {
            var rnd = new System.Random(seed);
            float t = (1f + Mathf.Sqrt(5f)) * .5f;
            var v = new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                            new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Length; i++)
            {
                float j = .75f + (float)rnd.NextDouble() * .5f;
                v[i] = Vector3.Scale(v[i].normalized * j * .5f, new Vector3(1f, .7f + (float)rnd.NextDouble() * .3f, .85f + (float)rnd.NextDouble() * .3f));
            }
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var verts = new Vector3[f.Length]; var tris = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { verts[i] = v[f[i]]; tris[i] = i; }
            var m = new Mesh { name = "Ascension rock", hideFlags = HideFlags.DontSave };
            m.vertices = verts; m.triangles = tris; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
