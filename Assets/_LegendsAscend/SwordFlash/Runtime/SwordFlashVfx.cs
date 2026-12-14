using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow.Vfx;
using LegendsAscend.Testing;
using LegendsAscend.Vfx;
using LegendsAscend.Vfx.Locomotion;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SwordFlash
{
    // Presentation of ability C, listening to SwordFlashAbility only. Built from resources already in the project:
    //  run: LocomotionVfx speed buff (leg energy trails + speed aura), violet/black energy wakes (Z Energy Trail
    //       material), afterimages of the character (LocoVfxProfile.afterimage material, same technique as
    //       DashAfterimageVfx), speed streaks / energy motes / dust on the pooled LocoVfxSpawner channels (oriented by
    //       the motion), the sword ribbon and a small FOV widening;
    //  cuts: VfxService SwordSlash (scaled per hit) following the blade, Swing, EnemyHit sparks; the third adds
    //       FinalExplosion, ground Wave, the Easy Impact Frames service, a light flash and ONE short camera kick.
    // Effects stay modest in size/opacity so the enemy remains visible.
    [DefaultExecutionOrder(11300), DisallowMultipleComponent]
    public sealed class SwordFlashVfx : MonoBehaviour
    {
[UnityEngine.Tooltip("Apaga solo la luz propia de este efecto (la coordina AttackLightingPresenter). El resto del efecto no cambia.")] public bool SuppressAttackLight;
        public SwordFlashAbility Ability;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public LocomotionVfx LocomotionPresentation;
        public LocoVfxSpawner Spawner;
        public VfxService Service;
        public ImpactFrameService ImpactFrames;
        public BladeRibbon Ribbon;
        public ZCameraImpulse CameraImpulse;
        [Tooltip("Component that rewrites the camera FOV every frame (ProtagonistaSpeedFeedback). With it the C boost is added on top each frame; without it the boost is applied as a restorable offset.")]
        public ProtagonistaSpeedFeedback FovWriter;
        public VfxEffect Slash, Swing, EnemyHit, FinalExplosion, Wave;
        [Tooltip("Z Energy Trail material (wakes).")]
        public Material WakeMaterial;
        public SkinnedMeshRenderer[] Skins;
        [ColorUsage(true, true)] public Color Energy = new Color(1.6f, .15f, 4.2f, 1);
        [ColorUsage(true, true)] public Color Core = new Color(3f, .6f, 7f, 1);
        public Color Dark = new Color(0f, 0f, 0f, .85f);
        public Color GhostColor = new Color(.3f, .03f, .5f, .5f);
        [Header("Run (provisional)")]
        [Min(.02f)] public float StreakInterval = .03f;
        [Min(.02f)] public float GhostInterval = .055f;
        [Min(.05f)] public float GhostLife = .26f;
        [Range(0f, 25f)] public float FovBoost = 9f;
        [Tooltip("Energy that leaves the protagonist's body during the dash (provisional).")]
        [Range(0f, 4f)] public float EnergyIntensity = 2.2f;
        [Range(1, 8)] public int EnergyPerTick = 3;
        [Range(.5f, 4f)] public float WakeIntensity = 2.2f;
        [Header("Cuts (provisional)")]
        public float[] SlashScale = { 1.15f, 1.45f, 2f };
        public float[] SlashStrength = { 1.2f, 1.5f, 2.1f };
        public Vector3[] SlashEuler = { new Vector3(0, 0, -30), new Vector3(0, 0, 35), new Vector3(0, 0, -80) };
        [Range(0f, .08f)] public float FinalCameraKick = .028f;

        TrailRenderer[] wakes; Transform[] wakeAnchors; Vector3[] wakeOffsets; Material wakeMat, darkMat;
        sealed class Ghost { public Transform root; public Mesh[] meshes; public MeshRenderer[] renderers; public float life; }
        Ghost[] ghosts; int ghostCursor; MaterialPropertyBlock ghostBlock;
        Light flash; float flashT = -1f;
        bool dashing, buffOwned, buffWas; float buffIntensityWas, nextStreak, nextGhost, fovApplied;
        Camera cam; Transform root;
        static readonly int TintId = Shader.PropertyToID("_Tint");
        public int GhostsSpawned { get; private set; }
        public int CutsPlayed { get; private set; }

        void Awake()
        {
            if (!Ability || !Locomotion) { Debug.LogError("SwordFlashVfx: missing references", this); enabled = false; return; }
            root = new GameObject("Sword flash C VFX (reused)").transform;   // outside the player hierarchy
            cam = Camera.main;
            BuildWakes(); BuildGhosts();
            flash = new GameObject("C final flash").AddComponent<Light>(); flash.transform.SetParent(root, false);
            flash.type = LightType.Point; flash.shadows = LightShadows.None; flash.color = new Color(.6f, .15f, 1f); flash.range = 7f; flash.enabled = false;
        }

        void BuildWakes()
        {
            if (!WakeMaterial) return;
            wakeMat = new Material(WakeMaterial) { name = "C wake violet (runtime)" };
            wakeMat.DisableKeyword("_BLADE_WIND"); wakeMat.SetColor("_Energy", Energy); wakeMat.SetColor("_Core", Core); wakeMat.SetColor("_Dark", Dark); wakeMat.SetFloat("_Intensity", WakeIntensity);
            var anim = Locomotion.GetComponentInChildren<Animator>();
            Transform Bone(string n) { if (!anim) return Locomotion.transform; foreach (var t in anim.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return Locomotion.transform; }
            // violet energy wakes from the body only (the wide black "smoke" wake at the legs was removed: user 25-11)
            wakeAnchors = new[] { Bone("Hips"), Bone("Left_Shoulder"), Bone("Right_Shoulder") };
            wakeOffsets = new[] { Vector3.zero, Vector3.zero, Vector3.zero };
            float[] widths = { .34f, .18f, .18f };
            CollectEnergyBones(anim);
            wakes = new TrailRenderer[wakeAnchors.Length];
            for (int i = 0; i < wakes.Length; i++)
            {
                var t = new GameObject("C wake " + i).AddComponent<TrailRenderer>(); t.transform.SetParent(root, false);
                t.sharedMaterial = wakeMat; t.time = .3f; t.widthMultiplier = widths[i]; t.minVertexDistance = .08f;
                t.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0));
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(.75f, 0), new GradientAlphaKey(.35f, .5f), new GradientAlphaKey(0, 1) });
                t.colorGradient = g; t.alignment = LineAlignment.View; t.shadowCastingMode = ShadowCastingMode.Off; t.receiveShadows = false; t.emitting = false;
                wakes[i] = t;
            }
        }

        // torso, head, arms and thighs of the rig: the dash energy is born on the body (never from empty space)
        Transform[] energyBones;
        static readonly string[] EnergyBoneKeys = { "Hips", "Spine", "Chest", "Neck", "Head", "Shoulder", "UpperArm", "LowerArm", "Forearm", "UpperLeg", "UpLeg" };
        void CollectEnergyBones(Animator anim)
        {
            var list = new System.Collections.Generic.List<Transform>();
            if (anim)
                foreach (var t in anim.GetComponentsInChildren<Transform>(true))
                {
                    if (Invocation && Invocation.Weapon && t.IsChildOf(Invocation.Weapon.transform)) continue;
                    foreach (var k in EnergyBoneKeys) if (t.name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) { list.Add(t); break; }
                }
            if (list.Count == 0) list.Add(Locomotion.transform);
            energyBones = list.ToArray();
        }

        void BuildGhosts()
        {
            if (Skins == null || Skins.Length == 0 || !Spawner || !Spawner.profile || !Spawner.profile.afterimage) return;
            ghostBlock = new MaterialPropertyBlock();
            ghosts = new Ghost[6];
            for (int i = 0; i < ghosts.Length; i++)
            {
                var g = new Ghost { root = new GameObject("C ghost " + i).transform, meshes = new Mesh[Skins.Length], renderers = new MeshRenderer[Skins.Length] };
                g.root.SetParent(root, false);
                for (int j = 0; j < Skins.Length; j++)
                {
                    if (!Skins[j] || !Skins[j].sharedMesh) continue;
                    var go = new GameObject("Baked part"); go.transform.SetParent(g.root, false);
                    g.meshes[j] = new Mesh(); g.meshes[j].MarkDynamic(); go.AddComponent<MeshFilter>().sharedMesh = g.meshes[j];
                    var mr = go.AddComponent<MeshRenderer>(); var mats = new Material[Skins[j].sharedMesh.subMeshCount];
                    for (int k = 0; k < mats.Length; k++) mats[k] = Spawner.profile.afterimage;
                    mr.sharedMaterials = mats; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; g.renderers[j] = mr;
                }
                g.root.gameObject.SetActive(false); ghosts[i] = g;
            }
        }

        void OnEnable() { if (Ability) { Ability.DashStarted += OnDashStart; Ability.DashEnded += OnDashEnd; Ability.HitImpact += OnHit; } }
        void OnDisable()
        {
            if (Ability) { Ability.DashStarted -= OnDashStart; Ability.DashEnded -= OnDashEnd; Ability.HitImpact -= OnHit; }
            StopDash(true);
            if (cam && fovApplied != 0f && !(FovWriter && FovWriter.isActiveAndEnabled)) cam.fieldOfView -= fovApplied;   // no leftover offset
            fovApplied = 0f;
        }
        void OnDestroy()
        {
            if (wakeMat) Destroy(wakeMat); if (darkMat) Destroy(darkMat);
            if (ghosts != null) foreach (var g in ghosts) foreach (var m in g.meshes) if (m) Destroy(m);
            if (root) Destroy(root.gameObject);
        }

        void OnDashStart()
        {
            dashing = true; nextStreak = nextGhost = 0f;
            if (wakes != null) for (int i = 0; i < wakes.Length; i++) { wakes[i].transform.position = Anchor(i); wakes[i].Clear(); wakes[i].emitting = true; }
            if (LocomotionPresentation && !buffOwned)
            {
                buffWas = LocomotionPresentation.SpeedBuffActive; buffIntensityWas = LocomotionPresentation.SpeedBuffIntensity; buffOwned = true;
                LocomotionPresentation.SpeedBuffActive = true; LocomotionPresentation.SpeedBuffIntensity = 2f;
                LocomotionPresentation.SpeedBuffLegOrbs = false;   // no energy spheres at the feet (user 25-11)
            }
            if (Ribbon && Invocation && Invocation.Weapon) { Ribbon.Blade = Invocation.Weapon.transform; Ribbon.Clear(); Ribbon.Emitting = true; }
            BodyEnergy(Vector3.zero, 0f, 3);   // launch: a burst of energy out of the body (the grey ground ring was removed)
        }

        // energy born on the protagonist's bones, pushed outward from the body and slightly back along the motion
        void BodyEnergy(Vector3 dir, float speed, int bursts)
        {
            if (!Spawner || energyBones == null || EnergyIntensity <= 0f) return;
            Vector3 center = Locomotion.transform.position + Vector3.up * .95f;
            for (int k = 0; k < EnergyPerTick * bursts; k++)
            {
                var b = energyBones[Random.Range(0, energyBones.Length)]; if (!b) continue;
                Vector3 p = b.position + Random.insideUnitSphere * .06f;
                Vector3 outward = p - center; outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Random.onUnitSphere;
                Vector3 v = outward * Random.Range(1.4f, 2.8f) - dir * (speed * .2f) + Vector3.up * .4f;
                Spawner.Emit(LocoEffect.Energy, p, outward, v, Energy, EnergyIntensity, 1, Random.Range(.05f, .09f), Random.Range(.22f, .36f));
            }
        }

        void OnDashEnd(bool hit)
        {
            // arrival: a short violet burst where the dash lands (reads as "he got there"), smaller if nothing was reached
            if (Spawner && Locomotion)
            {
                var body = Locomotion.transform; Vector3 fwd = body.forward;
                Spawner.Emit(LocoEffect.Energy, body.position + Vector3.up * .9f + fwd * .4f, fwd, fwd * 2.5f, Energy, hit ? 1.6f : 1f, hit ? 14 : 6, .05f, .3f);
            }
            StopDash(false); if (!hit && Ribbon) Ribbon.Emitting = false;   // no tri-cut follows: the sword trail stops too
        }

        void StopDash(bool hard)
        {
            dashing = false;
            if (wakes != null) foreach (var w in wakes) if (w) { w.emitting = false; if (hard) w.Clear(); }
            if (buffOwned && LocomotionPresentation) { LocomotionPresentation.SpeedBuffActive = buffWas; LocomotionPresentation.SpeedBuffIntensity = buffIntensityWas; LocomotionPresentation.SpeedBuffLegOrbs = true; }
            buffOwned = false;
            if (Ribbon && hard) Ribbon.Emitting = false;
            if (hard && ghosts != null) foreach (var g in ghosts) { g.life = 0f; if (g.root) g.root.gameObject.SetActive(false); }   // already destroyed when leaving Play
        }

        Vector3 Anchor(int i) => wakeAnchors[i].position + wakeOffsets[i];

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            // FOV: wider while dashing, back smoothly (restores exactly what it added)
            if (cam)
            {
                float target = dashing ? FovBoost : 0f;
                float next = Mathf.MoveTowards(fovApplied, target, dt * (dashing ? 60f : 30f));
                if (FovWriter && FovWriter.isActiveAndEnabled) cam.fieldOfView += next;   // the writer resets the FOV every frame
                else cam.fieldOfView += next - fovApplied;                               // nobody resets it: restorable offset
                fovApplied = next;
            }
            if (ghosts != null)
                foreach (var g in ghosts)
                {
                    if (g.life <= 0f) continue;
                    g.life -= dt; if (g.life <= 0f) { g.root.gameObject.SetActive(false); continue; }
                    // afterimage: bright violet when left behind, fades out quickly then lingers faintly (ease-out)
                    float k = Mathf.Clamp01(g.life / GhostLife);
                    var c = Color.Lerp(GhostColor, new Color(GhostColor.r * 1.8f, GhostColor.g * 1.5f, GhostColor.b * 1.8f, GhostColor.a), k * k);
                    c.a = GhostColor.a * k * k; ghostBlock.SetColor(TintId, c);
                    foreach (var r in g.renderers) if (r) r.SetPropertyBlock(ghostBlock);
                }
            if (flashT >= 0f) { flashT += dt; flash.intensity = SuppressAttackLight ? 0f : 9f * Mathf.Exp(-flashT * 10f); if (flashT > .4f) { flashT = -1f; flash.enabled = false; } }
            if (!dashing) return;
            if (wakes != null) for (int i = 0; i < wakes.Length; i++) wakes[i].transform.position = Anchor(i);
            if (Ribbon && Invocation && Invocation.Weapon) { Ribbon.Blade = Invocation.Weapon.transform; Ribbon.Emitting = true; }
            float now = Time.time;
            Vector3 vel = Locomotion.HorizontalVelocity; float speed = vel.magnitude;
            Vector3 dir = speed > .2f ? vel / speed : Locomotion.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Transform body = Locomotion.transform;
            if (ghosts != null && now >= nextGhost)
            {   // afterimages left along the path
                nextGhost = now + GhostInterval;
                var g = ghosts[ghostCursor]; ghostCursor = (ghostCursor + 1) % ghosts.Length;
                for (int j = 0; j < Skins.Length; j++) if (Skins[j] && g.meshes[j]) Skins[j].BakeMesh(g.meshes[j], false);
                for (int j = 0; j < Skins.Length; j++) if (g.renderers[j] && Skins[j])
                {   // BakeMesh(useScale:false) leaves the renderer scale out: the ghost part takes it back
                    g.renderers[j].transform.SetPositionAndRotation(Skins[j].transform.position, Skins[j].transform.rotation);
                    g.renderers[j].transform.localScale = Skins[j].transform.lossyScale;
                }
                g.life = GhostLife; g.root.gameObject.SetActive(true); GhostsSpawned++;
            }
            if (Spawner && now >= nextStreak)
            {
                nextStreak = now + StreakInterval;
                for (int k = 0; k < 2; k++)
                {   // speed lines around the body, oriented against the motion (fewer and softer: cleaner read at the slower dash)
                    float ang = Random.value * Mathf.PI * 2f;
                    Vector3 off = (side * Mathf.Cos(ang) + Vector3.up * (Mathf.Sin(ang) * .8f + .9f)) * Random.Range(.5f, 1.2f);
                    Spawner.Emit(LocoEffect.Air, body.position + off + dir * Random.Range(-.3f, .8f), Vector3.up, -dir * (speed * .9f + 6f), new Color(.8f, .72f, 1f, .32f), 1.5f, 1, .08f, .22f);
                }
                BodyEnergy(dir, speed, 1);   // energy out of the body (the grey ground dust / smoke was removed: user 25-11)
            }
        }

        void OnHit(int hit, Vector3 point, Vector3 forward, int landed)
        {
            CutsPlayed++;
            int i = Mathf.Clamp(hit - 1, 0, 2);
            Transform body = Locomotion.transform;
            Transform blade = Invocation && Invocation.Weapon ? Invocation.Weapon.transform : body;
            Vector3 arc = Ribbon ? blade.TransformPoint(Vector3.Lerp(Ribbon.Hilt, Ribbon.Tip, .55f)) : point;
            Quaternion rot = body.rotation * Quaternion.Euler(SlashEuler != null && i < SlashEuler.Length ? SlashEuler[i] : Vector3.zero);
            float sc = SlashScale != null && i < SlashScale.Length ? SlashScale[i] : 1f, st = SlashStrength != null && i < SlashStrength.Length ? SlashStrength[i] : 1f;
            if (Service)
            {
                Service.Play(Slash, arc, rot, blade, sc, st);                                     // energy cut following the blade
                if (i >= 1) Service.Play(Swing, point, rot, null, .8f + .3f * i, st);              // wider swing energy
                if (landed > 0) Service.Play(EnemyHit, point, Quaternion.LookRotation(-forward), null, .9f + .35f * i, st);
            }
            if (Spawner) Spawner.Emit(LocoEffect.Energy, point, -forward, forward * 3f, Energy, 1f + i, 6 + 4 * i, .06f, .3f);
            if (i == 2 && landed > 0)
            {   // the most powerful blow: explosion, pressure wave, impact frame, flash, one controlled camera kick
                if (Service)
                {
                    Service.Play(FinalExplosion, point, Quaternion.identity, null, .75f, 1.4f);
                    if (Physics.Raycast(body.position + Vector3.up * .3f, Vector3.down, out var gh, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                        Service.Play(Wave, gh.point + gh.normal * .03f, Quaternion.LookRotation(gh.normal), null, 1.7f, 1.3f);
                }
                if (Spawner) Spawner.Wave(point, -forward, 1.2f);
                if (ImpactFrames) ImpactFrames.Play(point, .05f, .45f);
                flash.transform.position = point; flash.enabled = true; flashT = 0f;
                if (CameraImpulse && FinalCameraKick > 0f) CameraImpulse.Kick(FinalCameraKick);
            }
        }
    }
}
