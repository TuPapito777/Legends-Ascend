using UnityEngine;

namespace LegendsAscend.VFX.CombatFX
{
    [DisallowMultipleComponent]
    public sealed class CombatFxParticles : MonoBehaviour
    {
        ParticleSystem sparks, smoke, orbit, debris;
        Mesh debrisMesh;
        Material debrisMaterial;

        void Ensure(CombatFxCue cue)
        {
            if (sparks) return;
            sparks = Make("Ejected energy", cue.EnergyMaterial, true);
            smoke = Make("Smoke and debris", cue.SoftMaterial ? cue.SoftMaterial : cue.EnergyMaterial, false);
            orbit = Make("Orbiting ion corona", cue.EnergyMaterial, true);
            orbit.transform.localPosition = Vector3.up * 3.4f;
            var orbitMain = orbit.main;
            orbitMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            orbitMain.startSpeed = 0f;
            orbitMain.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.1f);
            orbitMain.startSize = new ParticleSystem.MinMaxCurve(.025f, .085f);
            var orbitShape = orbit.shape; orbitShape.shapeType = ParticleSystemShapeType.Sphere; orbitShape.radius = .8f;
            var orbitMotion = orbit.velocityOverLifetime;
            orbitMotion.enabled = true; orbitMotion.x = 0f; orbitMotion.y = 0f; orbitMotion.z = 0f;
            orbitMotion.orbitalY = 4f;
            var orbitRenderer = orbit.GetComponent<ParticleSystemRenderer>();
            orbitRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            debris = Make("Ejected 3D debris", cue.SoftMaterial ? cue.SoftMaterial : cue.EnergyMaterial, false);
            var debrisMain = debris.main;
            debrisMain.startLifetime = new ParticleSystem.MinMaxCurve(.45f, 1.15f);
            debrisMain.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
            debrisMain.startSize = new ParticleSystem.MinMaxCurve(.08f, .28f);
            debrisMain.gravityModifier = 1.4f;
            var debrisRenderer = debris.GetComponent<ParticleSystemRenderer>();
            debrisRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            var rockShader = Shader.Find("Universal Render Pipeline/Lit");
            if (rockShader)
            {
                debrisMaterial = new Material(rockShader) { name = "Combat FX rubble runtime" };
                debrisMaterial.SetColor("_BaseColor", new Color(.13f, .17f, .22f, 1f));
                debrisRenderer.sharedMaterial = debrisMaterial;
            }
            debrisMesh = new Mesh { name = "Combat FX rubble" };
            debrisMesh.vertices = new[] { new Vector3(-.6f,0,-.4f), new Vector3(.5f,.1f,-.5f), new Vector3(.1f,.7f,.2f), new Vector3(-.3f,-.1f,.6f) };
            debrisMesh.triangles = new[] { 0,1,2, 1,3,2, 3,0,2, 0,3,1 };
            debrisMesh.RecalculateNormals();
            debrisRenderer.mesh = debrisMesh;
        }

        ParticleSystem Make(string name, Material material, bool bright)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.duration = 2f; main.maxParticles = bright ? 400 : 120;
            main.startLifetime = bright ? new ParticleSystem.MinMaxCurve(.12f, .45f) : new ParticleSystem.MinMaxCurve(.6f, 1.4f);
            main.startSpeed = bright ? new ParticleSystem.MinMaxCurve(5f, 14f) : new ParticleSystem.MinMaxCurve(.3f, 2f);
            main.startSize = bright ? new ParticleSystem.MinMaxCurve(.025f, .095f) : new ParticleSystem.MinMaxCurve(.35f, 1.15f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = bright ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Hemisphere;
            shape.radius = bright ? .25f : .7f;
            var velocity = ps.velocityOverLifetime; velocity.enabled = true;
            velocity.y = bright ? new ParticleSystem.MinMaxCurve(-2f, 2f) : new ParticleSystem.MinMaxCurve(.35f, 1f);
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = bright ? .15f : .5f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.renderMode = bright ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            renderer.lengthScale = bright ? 1.25f : 1f; renderer.velocityScale = bright ? .1f : 0f;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        public void Begin(CombatFxCue cue)
        {
            Ensure(cue);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            orbit.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            debris.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var brightMain = sparks.main; brightMain.startColor = cue.Color;
            var smokeMain = smoke.main; smokeMain.startColor = new Color(.13f, .2f, .28f, .3f);
            bool needSparks = cue.Kind != CombatFxKind.ChromaticHit && cue.Kind != CombatFxKind.RadialBlurHit && cue.Kind != CombatFxKind.DynamicLight && cue.Kind != CombatFxKind.GroundScars && cue.Kind != CombatFxKind.SmokeDebris;
            bool needSmoke = cue.Kind == CombatFxKind.Burst || cue.Kind == CombatFxKind.SmokeDebris || cue.Kind == CombatFxKind.Pillars || cue.Kind == CombatFxKind.DashWake || cue.Kind == CombatFxKind.StormOrb;
            if (needSparks)
            {
                sparks.Play();
                int count = cue.Kind == CombatFxKind.EjectedSparks ? 170 : cue.Kind == CombatFxKind.Shockwave ? 24 : 45;
                sparks.Emit(Mathf.RoundToInt(count * cue.Intensity));
            }
            if (needSmoke) { smoke.Play(); smoke.Emit(Mathf.RoundToInt(20f * cue.Scale)); }
            if (cue.Kind == CombatFxKind.StormOrb)
            {
                orbit.transform.localPosition = Vector3.up * 3.4f * cue.Scale;
                var orbitMain = orbit.main; orbitMain.startColor = cue.Color;
                orbit.Play(); orbit.Emit(80);
            }
            if (cue.Kind == CombatFxKind.Burst || cue.Kind == CombatFxKind.Pillars || cue.Kind == CombatFxKind.SmokeDebris)
            {
                debris.Play(); debris.Emit(cue.Kind == CombatFxKind.Pillars ? 34 : 18);
            }
        }
        public void End()
        {
            if (sparks) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (smoke) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (orbit) orbit.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (debris) debris.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        void OnDestroy() { if (debrisMesh) Destroy(debrisMesh); if (debrisMaterial) Destroy(debrisMaterial); }
    }
}
