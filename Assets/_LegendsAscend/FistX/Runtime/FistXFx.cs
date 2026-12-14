using System.Collections.Generic;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.FistX
{
    // Presentación de la X de puño del estilo Rayo (10-12-2026). Solo escucha eventos y lee la telemetría de FistXAbility;
    // nunca cambia reglas. Referencias del usuario: «habilidad x ,combate del rayo.mp4» (rayos de neón arcoíris, piedras) y
    // «referencia dash rayo.mp4» (desaparece en un destello, estela gruesa en zigzag, reaparece con otro destello).
    //  Carga: rayos arcoíris cada vez más grandes y frecuentes (del suelo al cuerpo y del cielo al suelo), luces de color
    //   que iluminan, electricidad en el suelo, piedras que se levantan poco a poco y el ambiente que se oscurece.
    //   Marcador del destino en el suelo (círculo arcoíris del tamaño del golpe) que sigue a la cámara y crece con el rango.
    //  Soltar: dash de rayo en zigzag con los colores del arcoíris; las piedras caen.
    //  Impacto: marco de impacto (pantalla en negativo donde se ven los rayos), rayos del cielo, onda, polvo y escombros.
    // Luz del ambiente: se guarda al empezar y se devuelve siempre (también si la habilidad se interrumpe o se desactiva).
    [DefaultExecutionOrder(10126), DisallowMultipleComponent]
    public sealed class FistXFx : MonoBehaviour
    {
        public FistXAbility Ability;
        [Range(0f, 3f)] public float Intensity = 1f;
        public Color[] Rainbow =
        {
            new Color(1f, 0f, .62f, 1f), new Color(1f, .28f, 0f, 1f), new Color(1f, .78f, 0f, 1f),
            new Color(.05f, 1f, .15f, 1f), new Color(0f, .72f, 1f, 1f), new Color(.5f, .05f, 1f, 1f),
        };
        [Range(1f, 10f)] public float HaloBoost = 2.6f;
        [Range(0f, 1f)] public float CoreTint = .7f;
        [Range(1f, 10f)] public float CoreBoost = 1.8f;
        [Tooltip("Marco de impacto (pantalla en negativo). Vacío = se busca uno en la escena al primer uso.")]
        public LegendsAscend.Vfx.ImpactFrameService ImpactFrames;

        public int ChargeBolts { get; private set; }
        public int RocksRaised { get; private set; }
        public int Dashes { get; private set; }
        public int Impacts { get; private set; }
        public float Darkness { get; private set; }   // 0 = luz normal, 1 = el mínimo de los ajustes

        bool bound, framesSearched; int hue;
        float nextBolt, nextField, restoreAt = -1f, restoreFrom;

        void Awake() { if (Ability) Bind(); }
        void OnEnable() { if (Ability && !bound) Bind(); }
        void OnDisable() { Unbind(); RestoreLightsNow(); HideMarker(); ClearRocks(); }
        void OnDestroy() { RestoreLightsNow(); if (rockRoot) Destroy(rockRoot.gameObject); if (marker) Destroy(marker.gameObject); if (markerMat) Destroy(markerMat); }

        public void Bind()
        {
            if (bound || !Ability) return;
            Ability.ChargeStarted += OnChargeStarted; Ability.ChargeFull += OnChargeFull; Ability.Released += OnReleased;
            Ability.Reappeared += OnReappeared; Ability.Impact += OnImpact; Ability.Finished += OnFinished;
            bound = true;
        }

        void Unbind()
        {
            if (!bound || !Ability) { bound = false; return; }
            Ability.ChargeStarted -= OnChargeStarted; Ability.ChargeFull -= OnChargeFull; Ability.Released -= OnReleased;
            Ability.Reappeared -= OnReappeared; Ability.Impact -= OnImpact; Ability.Finished -= OnFinished;
            bound = false;
        }

        Color NextHue() { if (Rainbow == null || Rainbow.Length == 0) return Color.white; hue = (hue + 1) % Rainbow.Length; return Rainbow[hue]; }
        RefFx.TintScope Paint(Color c) => RefFx.Tint(c * HaloBoost, c, Color.Lerp(Color.white, c, CoreTint) * CoreBoost);
        static Vector3 Chest(Vector3 feet) => feet + Vector3.up * .95f;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector3 RandomFlat() { float a = Random.Range(0f, Mathf.PI * 2f); return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }

        // ------------------------------------------------------------------ cada cuadro
        void Update()
        {
            if (!Ability) return;
            if (Ability.State == FistXAbility.Phase.Charging) TickCharge(Ability.Charge);
            TickRocks(Time.deltaTime);
            TickLights();
        }

        int raisedAtStart;
        void OnChargeStarted()
        {
            raisedAtStart = RocksRaised;
            CaptureLights();
            restoreAt = -1f;
            nextBolt = nextField = 0f;
            SpawnRaisingRocks(Ability.transform.position,.25f,4);
        }

        void TickCharge(float k)
        {
            float ik = Intensity;
            Vector3 feet = Ability.transform.position, chest = Ability.BodyCenter;
            float ease = Mathf.SmoothStep(0f, 1f, k);
            Darkness = ease; ApplyDarkness(Darkness);
            UpdateMarker(Ability.AimPoint, Ability.Radius, k);

            if (Time.time >= nextBolt)
            {
                nextBolt = Time.time + Mathf.Lerp(.14f, .028f, k);
                int n = 1 + (k > .45f ? 1 : 0) + (k > .9f ? 1 : 0);
                float reach = Mathf.Lerp(1.4f, 5f, ease), width = Mathf.Lerp(.05f, .3f, ease) * ik;
                for (int i = 0; i < n; i++)
                {
                    Color c = NextHue();
                    Vector3 ground = feet + RandomFlat() * Random.Range(.6f, reach) + Vector3.up * .03f;
                    Vector3 a, b;
                    float r = Random.value;
                    // 11-12-2026 (usuario): los rayos SALEN del personaje, por el centro del cuerpo
                    if (k > .5f && r < .2f) { a = ground + Vector3.up * Mathf.Lerp(4f, 11f, ease) + RandomFlat() * 1.5f; b = ground; }  // algunos del cielo con la carga alta
                    else if (r < .65f) { a = chest + Random.insideUnitSphere * .12f; b = ground; }                                      // del centro al suelo alrededor
                    else { a = chest + Random.insideUnitSphere * .12f; b = chest + Random.onUnitSphere * Mathf.Lerp(1.2f, 4f, ease); }  // del centro hacia fuera
                    using (Paint(c))
                    {
                        RefFx.Bolt(a, b, Random.Range(.1f, .2f), width * Random.Range(.7f, 1.2f), .22f, 2, .03f, 1f);
                        if (i == 0) RefFx.Flash(ground + Vector3.up * .5f, Mathf.Lerp(2f, 6f, ease) * ik, Mathf.Lerp(4f, 7f, ease), .12f);
                    }
                    ChargeBolts++;
                }
                using (Paint(NextHue())) RefFx.Glow(chest, Mathf.Lerp(.5f, 1.1f, ease), Mathf.Lerp(.6f, 1.4f, ease), .16f, Mathf.Lerp(.25f, .5f, ease) * ik, Ability.transform);
                using (Paint(NextHue())) RefFx.Sparks(chest, 2 + Mathf.RoundToInt(4 * k), 1f, 4f + 4f * k, .3f, Vector3.up, 1f, .035f);
                if (k > .6f) RefFx.Shake(.004f + .008f * k);
                SpawnRaisingRocks(feet, k);
            }
            if (Time.time >= nextField)
            {
                nextField = Time.time + .3f;
                using (Paint(NextHue())) RefFx.Crackle(feet, Mathf.Lerp(1.2f, 4f, ease), .35f, Mathf.Lerp(.5f, 1.4f, ease) * ik);
            }
        }

        void OnChargeFull()
        {
            Vector3 feet = Ability.transform.position;
            using (Paint(NextHue())) RefFx.Ring(feet + Vector3.up * .05f, Vector3.up, .4f, 3.5f, .35f, true, 1f * Intensity, true);
            using (Paint(NextHue())) RefFx.Flare(Ability.BodyCenter, 2f * Intensity, .14f, .8f * Intensity);
            RefFx.ScreenFlash(.15f * Intensity, .1f);
        }

        // ------------------------------------------------------------------ dash de rayo
        void OnReleased(Vector3 from, Vector3 air, float charge)
        {
            Dashes++;
            HideMarker();
            DropRocks();
            float ik = Intensity * Mathf.Lerp(.7f, 1.2f, charge);
            Vector3 p0 = Chest(from), p3 = air + Vector3.up * .9f, d = p3 - p0;
            float dist = d.magnitude;
            Vector3 dir = dist > 1e-3f ? d / dist : Ability.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
            using (Paint(NextHue()))
                RefFx.ForceWave(p0,Quaternion.LookRotation(dir),.4f,2.4f,.25f,-dir*1.2f,1.1f);
            LightningPulse(p0,p3,charge);
            float amp = Mathf.Clamp(dist * .12f, .5f, 2.2f);
            // zigzag como un rayo (referencia del dash): tres tramos gruesos, cada uno de un color
            Vector3[] pts = { p0, Vector3.Lerp(p0, p3, .33f) + side * amp + Vector3.up * .3f, Vector3.Lerp(p0, p3, .66f) - side * amp, p3 };
            for (int i = 0; i < 3; i++)
            {
                using (Paint(NextHue()))
                {
                    RefFx.Beam(pts[i], pts[i + 1], .42f, Mathf.Lerp(.28f, .5f, charge) * Intensity, 1.2f * ik, i * .025f);
                    RefFx.Bolt(pts[i], pts[i + 1], .3f, .1f * Intensity, .12f, 1, .03f, 1f);
                    RefFx.Glow(pts[i + 1], .5f, .15f, .2f, .8f * ik);
                }
            }
            // destello donde estaba y chispas en el suelo
            using (Paint(NextHue()))
            {
                RefFx.Flare(p0, 2.2f * ik, .12f, 1f * ik);
                RefFx.Flash(p0, 8f * ik, 8f, .2f);
            }
            using (Paint(NextHue())) RefFx.Ring(from + Vector3.up * .05f, Vector3.up, .3f, 2.2f, .3f, false, .9f * ik, true);
            using (RefFx.Tint(Color.white * 1.6f, new Color(.8f, .85f, .95f, 1f), Color.white * 1.8f))
                RefFx.Slash(p0, Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, 70f), .3f, 1.3f, .22f, dir * .8f, .9f * ik);
            for (int i = 0; i < 4; i++) using (Paint(NextHue())) RefFx.Sparks(p0, 4, 2f, 8f, .35f, dir, .8f, .035f);
            RefFx.Glitter(Vector3.Lerp(p0, p3, .5f), Mathf.Max(1f, dist * .4f), 16, .6f);
        }

        void LightningPulse(Vector3 from, Vector3 to,float charge)
        {
            using (Paint(NextHue())) RefFx.Beam(from,to,.16f,.22f+charge*.14f,1.15f);
            using (Paint(NextHue())) RefFx.Bolt(from,to,.19f,.13f,.09f,2,.04f,1.2f);
        }

        void OnReappeared(Vector3 air)
        {
            Vector3 c = air + Vector3.up * .9f;
            using (Paint(NextHue()))
            {
                RefFx.Flare(c, 1.8f * Intensity, .1f, .9f * Intensity);
                RefFx.Flash(c, 6f * Intensity, 7f, .15f);
            }
            using (Paint(NextHue())) RefFx.Ring(c, Vector3.up, .2f, 1.4f, .2f, false, .8f * Intensity, true);
            for (int i = 0; i < 3; i++) using (Paint(NextHue())) RefFx.Sparks(c, 4, 2f, 6f, .3f, Vector3.down, 1f, .035f);
        }

        // ------------------------------------------------------------------ impacto
        void OnImpact(Vector3 point, float radius, int hits, float charge)
        {
            Impacts++;
            float ik = Intensity * Mathf.Lerp(.75f, 1.35f, charge);
            Vector3 ground = point + Vector3.up * .04f;
            // primero los rayos (el marco de impacto del mismo cuadro los muestra en negativo)
            int sky = 3 + Mathf.RoundToInt(4f * charge);
            for (int i = 0; i < sky; i++)
            {
                Vector3 g = ground + RandomFlat() * Random.Range(0f, radius * .8f);
                using (Paint(NextHue()))
                    RefFx.Bolt(g + Vector3.up * Mathf.Lerp(7f, 14f, charge) + RandomFlat() * 2f, g, Random.Range(.35f, .55f), Mathf.Lerp(.22f, .42f, charge) * Intensity, .2f, 3, .04f, 1.1f);
            }
            for (int i = 0; i < 10; i++)
            {
                Vector3 d = RandomFlat();
                using (Paint(NextHue()))
                    RefFx.Bolt(ground + Vector3.up * .1f, ground + d * radius * Random.Range(.8f, 1.3f) + Vector3.up * Random.Range(0f, .6f), Random.Range(.3f, .5f), Mathf.Lerp(.12f, .22f, charge) * Intensity, .25f, 2, .04f, 1f);
            }
            if (!ImpactFrames && !framesSearched) { framesSearched = true; ImpactFrames = FindAnyObjectByType<LegendsAscend.Vfx.ImpactFrameService>(); }
            if (ImpactFrames) ImpactFrames.Play(point + Vector3.up, .09f, 1f);
            RefFx.ScreenFlash(.4f * ik, .14f);
            RefFx.Warp(point + Vector3.up * .5f, true);
            RefFx.Shake(Mathf.Lerp(.05f, .12f, charge));
            using (RefFx.Tint(Color.white * 1.6f, new Color(.8f, .85f, .95f, 1f), Color.white * 1.8f))
            {
                RefFx.Ring(ground, Vector3.up, .4f, radius * 1.5f, .4f, true, 1.1f * ik, true);
                RefFx.Flash(point + Vector3.up, 9f * ik, radius * 3f, .3f);
            }
            using (Paint(NextHue())) RefFx.Ring(ground, Vector3.up, .3f, radius * 1.1f, .5f, false, .9f * ik, true, .05f);
            using (Paint(NextHue())) RefFx.Crackle(ground, radius, 1.1f, 1.3f * ik);
            using (Paint(NextHue())) RefFx.Crackle(ground, radius * .6f, .8f, 1f * ik);
            using (Paint(NextHue())) RefFx.Glow(ground + Vector3.up * .2f, radius * .6f, radius * 1.2f, .5f, .9f * ik, null, true);
            for (int i = 0; i < 3; i++)
                using (Paint(NextHue())) RefFx.Flash(ground + RandomFlat() * radius * .5f + Vector3.up * .6f, 6f * ik, radius * 2.5f, .45f);
            RefFx.Smoke(ground, 14, 1.4f, 1.4f, Vector3.up * .5f, radius * .3f);
            for (int i = 0; i < 6; i++) using (Paint(NextHue())) RefFx.Sparks(ground + Vector3.up * .3f, 5, 4f, 12f, .45f, Vector3.up * .6f, 1f, .04f);
            SpawnDebris(point, radius, charge);
            restoreAt = Time.time + .25f;   // la luz vuelve poco a poco después del golpe
        }

        void OnFinished()
        {
            HideMarker();
            if (restoreAt < 0f) { DropRocks(); restoreAt = Time.time; }   // interrumpida: la luz vuelve ya
        }

        // ------------------------------------------------------------------ marcador del destino
        Transform marker; LineRenderer ringA, ringB; Material markerMat;
        const int MarkerPoints = 64;

        void UpdateMarker(Vector3 at, float radius, float k)
        {
            if (!marker)
            {
                marker = new GameObject("Fist X marker (runtime)") { hideFlags = HideFlags.DontSave }.transform;
                markerMat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
                ringA = NewRing("ring A"); ringB = NewRing("ring B");
            }
            marker.gameObject.SetActive(true);
            marker.position = at + Vector3.up * .06f;
            float t = Time.time;
            DrawRing(ringA, radius, .06f + .04f * k, Color.HSVToRGB(Mathf.Repeat(t * .35f, 1f), .85f, 1f), t * 40f);
            DrawRing(ringB, radius * .45f, .04f, Color.HSVToRGB(Mathf.Repeat(t * .35f + .5f, 1f), .85f, 1f), -t * 70f);
        }

        LineRenderer NewRing(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(marker, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = markerMat; l.loop = true; l.useWorldSpace = false; l.positionCount = MarkerPoints;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false;
            l.numCapVertices = 0; l.alignment = LineAlignment.TransformZ;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return l;
        }

        static void DrawRing(LineRenderer l, float r, float width, Color c, float spinDeg)
        {
            l.widthMultiplier = width;
            l.startColor = l.endColor = c;
            float off = spinDeg * Mathf.Deg2Rad;
            for (int i = 0; i < MarkerPoints; i++)
            {
                float a = off + i / (float)MarkerPoints * Mathf.PI * 2f;
                l.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
        }

        void HideMarker() { if (marker) marker.gameObject.SetActive(false); }

        // ------------------------------------------------------------------ piedras
        sealed class Rock { public Transform T; public Vector3 Vel, Spin; public float Age, Life, Scale, RiseTo, RiseSpeed; public bool Falling, Active; }
        readonly List<Rock> rocks = new List<Rock>();
        Transform rockRoot; Mesh rockMesh; Material rockMat;

        Rock TakeRock()
        {
            foreach (var r in rocks) if (!r.Active) return r;
            int max = Ability && Ability.Settings ? Ability.Settings.MaxRocks : 30;
            if (rocks.Count >= max) return null;
            if (!rockRoot) rockRoot = new GameObject("Fist X rocks (runtime)") { hideFlags = HideFlags.DontSave }.transform;
            if (!rockMesh)
            {
                var s = Ability ? Ability.Settings : null;
                rockMesh = s && s.RockMesh ? s.RockMesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                rockMat = s && s.RockMaterial ? s.RockMaterial : null;
                if (!rockMat) { var sh = Shader.Find("Universal Render Pipeline/Lit"); rockMat = new Material(sh ? sh : Shader.Find("Standard")) { color = new Color(.32f, .3f, .28f) }; }
            }
            var go = new GameObject("rock") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(rockRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = rockMesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = rockMat;
            var rock = new Rock { T = go.transform };
            rocks.Add(rock);
            return rock;
        }

        // escala de la malla: las piedras del proyecto miden ~1 m; se normaliza a un tamaño en metros
        float MeshSize => rockMesh ? Mathf.Max(.01f, rockMesh.bounds.size.magnitude * .6f) : 1f;

        void SpawnRaisingRocks(Vector3 feet, float k, int count = 1)
        {
            int n = Mathf.Min(count,16 - (RocksRaised - raisedAtStart));
            for (int i = 0; i < n; i++)
            {
                var r = TakeRock(); if (r == null) return;
                // nunca entre el jugador y la cámara: taparían la vista
                Vector3 d = RandomFlat();
                var cam = Camera.main;
                if (cam)
                {
                    Vector3 toCam = Flat(cam.transform.position - feet).normalized;
                    if (Vector3.Dot(d, toCam) > .2f) d = Vector3.Reflect(d, toCam);
                }
                Vector3 p = feet + d * Random.Range(1.1f, Mathf.Lerp(2.4f, 4f, k));
                r.T.gameObject.SetActive(true);
                r.T.position = p + Vector3.down * .15f;
                r.T.rotation = Random.rotation;
                r.Scale = Random.Range(.08f, .24f) * Mathf.Lerp(.8f, 1.4f, k) / MeshSize;
                r.T.localScale = Vector3.one * r.Scale * .3f;
                r.RiseTo = p.y + Random.Range(.4f, Mathf.Lerp(1f, 3.2f, k));
                r.RiseSpeed = Random.Range(1.25f, 2.8f);
                r.Spin = Random.insideUnitSphere * 60f; r.Vel = Vector3.zero;
                r.Age = 0f; r.Life = 30f; r.Falling = false; r.Active = true;
                RocksRaised++;
                using (Paint(NextHue())) RefFx.Sparks(p, 3, .5f, 2f, .3f, Vector3.up, .6f, .03f);
                RefFx.Smoke(p, 2, .35f, .6f, Vector3.up * .3f, .2f);
            }
        }

        void SpawnDebris(Vector3 point, float radius, float charge)
        {
            int n = Mathf.RoundToInt(Mathf.Lerp(8f, 18f, charge));
            for (int i = 0; i < n; i++)
            {
                var r = TakeRock(); if (r == null) return;
                Vector3 d = RandomFlat();
                r.T.gameObject.SetActive(true);
                r.T.position = point + d * Random.Range(.3f, radius * .6f) + Vector3.up * .1f;
                r.T.rotation = Random.rotation;
                r.Scale = Random.Range(.08f, .28f) / MeshSize;
                r.T.localScale = Vector3.one * r.Scale;
                r.Vel = d * Random.Range(3f, 8f) + Vector3.up * Random.Range(4f, 9f) * Mathf.Lerp(.7f, 1.2f, charge);
                r.Spin = Random.insideUnitSphere * 400f;
                r.Age = 0f; r.Life = Random.Range(1f, 1.6f); r.Falling = true; r.Active = true;
            }
        }

        void DropRocks()
        {
            foreach (var r in rocks)
            {
                if (!r.Active || r.Falling) continue;
                r.Falling = true; r.Age = 0f; r.Life = Random.Range(.8f, 1.3f);
                r.Vel = RandomFlat() * Random.Range(.5f, 2.5f) + Vector3.up * Random.Range(0f, 2f);
            }
        }

        void ClearRocks() { foreach (var r in rocks) { r.Active = false; if (r.T) r.T.gameObject.SetActive(false); } }

        void TickRocks(float dt)
        {
            foreach (var r in rocks)
            {
                if (!r.Active || !r.T) continue;
                r.Age += dt;
                r.T.Rotate(r.Spin * dt, Space.World);
                if (!r.Falling)
                {
                    Vector3 p = r.T.position;
                    p.y = Mathf.MoveTowards(p.y, r.RiseTo + Mathf.Sin(r.Age * 2f + r.Scale * 50f) * .06f, r.RiseSpeed * dt);
                    r.T.position = p;
                    r.T.localScale = Vector3.one * r.Scale * Mathf.Min(1f, .3f + r.Age * 2f);
                    continue;
                }
                r.Vel += Vector3.down * 18f * dt;
                r.T.position += r.Vel * dt;
                float f = Mathf.Clamp01(1f - (r.Age - r.Life * .6f) / (r.Life * .4f));
                r.T.localScale = Vector3.one * r.Scale * f;
                if (r.Age >= r.Life) { r.Active = false; r.T.gameObject.SetActive(false); }
            }
        }

        // ------------------------------------------------------------------ luz del ambiente
        struct LightState { public Light L; public float Intensity; }
        readonly List<LightState> lights = new List<LightState>();
        bool captured;
        float ambientIntensity, reflectionIntensity, skyExposure;
        Color ambientLight, ambientSky, ambientEquator, ambientGround;
        Material skyOriginal, skyCopy;
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        void CaptureLights()
        {
            if (captured) return;
            lights.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l && l.enabled && l.type == LightType.Directional) lights.Add(new LightState { L = l, Intensity = l.intensity });
            ambientIntensity = RenderSettings.ambientIntensity; reflectionIntensity = RenderSettings.reflectionIntensity;
            ambientLight = RenderSettings.ambientLight; ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor; ambientGround = RenderSettings.ambientGroundColor;
            skyOriginal = RenderSettings.skybox;
            if (skyOriginal && skyOriginal.HasProperty(ExposureId))
            {   // copia propia: nunca se modifica el material del proyecto
                skyCopy = new Material(skyOriginal) { hideFlags = HideFlags.DontSave };
                skyExposure = skyOriginal.GetFloat(ExposureId);
                RenderSettings.skybox = skyCopy;
            }
            captured = true; Darkness = 0f;
        }

        void ApplyDarkness(float d)
        {
            if (!captured) return;
            float min = Ability && Ability.Settings ? Ability.Settings.DarkenTo : .22f;
            float f = Mathf.Lerp(1f, min, Mathf.Clamp01(d));
            foreach (var s in lights) if (s.L) s.L.intensity = s.Intensity * f;
            RenderSettings.ambientIntensity = ambientIntensity * f;
            RenderSettings.reflectionIntensity = reflectionIntensity * f;
            RenderSettings.ambientLight = ambientLight * f; RenderSettings.ambientSkyColor = ambientSky * f;
            RenderSettings.ambientEquatorColor = ambientEquator * f; RenderSettings.ambientGroundColor = ambientGround * f;
            if (skyCopy) skyCopy.SetFloat(ExposureId, skyExposure * Mathf.Lerp(1f, min * 1.3f, Mathf.Clamp01(d)));
        }

        void TickLights()
        {
            if (!captured || restoreAt < 0f || Time.time < restoreAt) return;
            if (restoreFrom <= 0f) restoreFrom = Mathf.Max(.0001f, Darkness);
            float dur = Ability && Ability.Settings ? Ability.Settings.LightRestoreTime : .6f;
            Darkness = Mathf.MoveTowards(Darkness, 0f, restoreFrom * Time.deltaTime / dur);
            ApplyDarkness(Darkness);
            if (Darkness <= 0f) RestoreLightsNow();
        }

        void RestoreLightsNow()
        {
            if (!captured) return;
            ApplyDarkness(0f);
            if (skyCopy) { RenderSettings.skybox = skyOriginal; Destroy(skyCopy); skyCopy = null; }
            lights.Clear(); captured = false; restoreAt = -1f; restoreFrom = 0f; Darkness = 0f;
        }
    }
}
