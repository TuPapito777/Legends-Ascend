using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Personajes
{
    // Un solo emisor de malla. Las posiciones se calculan desde el inicio de la carga y del impulso.
    internal sealed class NovaStones
    {
        const int Count = 32;
        readonly ParticleSystem.Particle[] items = new ParticleSystem.Particle[Count];
        readonly Vector3[] anchors = new Vector3[Count], velocity = new Vector3[Count];
        readonly float[] sizes = new float[Count];
        readonly ParticleSystem particles;
        readonly Mesh stone;
        readonly Material surface;
        int active;
        float age;

        internal NovaStones(Transform owner)
        {
            var go = new GameObject("Nova · Rocas");
            go.transform.SetParent(owner, false);
            particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Count;
            var emission = particles.emission;
            emission.enabled = false;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            stone = RefAscensionFx.BuildRock(2347);
            surface = new Material(Resources.Load<Shader>("ZoeMagic/NovaStone"));
            renderer.sharedMaterial = surface;
            renderer.mesh = stone;
        }

        internal void Lift(Vector3 center)
        {
            active = 0;
            age = -1;
            for(int i=0; i<Count; i++)
            {
                var dir = Quaternion.AngleAxis(i*137.508f,Vector3.up)*Vector3.forward;
                var origin = center + dir*(1.6f + (i*11%17)*.165f) + Vector3.up*1.2f;
                if (!Physics.Raycast(origin, Vector3.down, out var hit, 4, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || hit.normal.y < .5f || hit.collider.GetComponentInParent<Combat.Health>()) continue;
                int k = active++;
                anchors[k] = hit.point;
                velocity[k] = dir;
                sizes[k] = .16f + (i*5%11)*.045f;
                items[k] = new ParticleSystem.Particle {
                    startColor = i%2==0 ? new Color(.82f,.14f,.47f) : new Color(.18f,.35f,1f),
                    startLifetime = 5, remainingLifetime = 5, rotation3D = dir*190
                };
            }
            particles.Play(false);
            particles.Pause(false);
        }

        internal void Release()
        {
            if (age >= 0) return;
            age = 0;
            for(int i=0;i<active;i++)
            {
                anchors[i] = items[i].position;
                velocity[i] = velocity[i]*(3.7f+i%5*.64f) + Vector3.up*(.6f+i%4*.51f);
            }
        }

        internal void Tick(float dt, float progress, bool charging)
        {
            if (active==0 || dt<=0) return;
            if (age<0 && !charging) { Clear(); return; }
            if (age>=0) age+=dt;
            if (age>=1.16f) { Clear(); return; }
            for(int i=0;i<active;i++)
            {
                ref var p = ref items[i];
                if (age<0)
                {
                    float u = Mathf.SmoothStep(0,1,Mathf.InverseLerp((i%7)*.052f, .92f,progress));
                    p.position = anchors[i] + Vector3.up*(u*(.72f+i%9*.28f+.1f*Mathf.Sin(Time.time*5+i)))
                        + Vector3.Cross(velocity[i],Vector3.up)*u*.62f;
                    p.startSize = sizes[i]*Mathf.Clamp01(u*6);
                }
                else
                {
                    p.position = anchors[i]+age*velocity[i]+(.5f*age*age)*Physics.gravity;
                    p.startSize = sizes[i]*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.47f,1.12f,age)));
                }
                p.rotation3D += new Vector3(82,43+i,21-i)*dt*(age<0?1:4);
            }
            particles.SetParticles(items,active);
        }

        internal void Clear()
        {
            active=0;
            age=0;
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal void Dispose()
        {
            Object.Destroy(stone);
            Object.Destroy(surface);
        }
    }
}
