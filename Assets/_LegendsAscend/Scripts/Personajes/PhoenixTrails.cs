using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Personajes
{
    // Los tres trazos conservan el recorrido real en el mundo, incluso al virar o frenar.
    internal sealed class PhoenixTrails
    {
        readonly TrailRenderer[] ribbons = new TrailRenderer[3];
        readonly Material stream;
        Vector3 previous;
        bool tracking;

        internal PhoenixTrails(Transform owner)
        {
            stream = new Material(Resources.Load<Shader>("ZoeMagic/TurboStream"));
            for (int i=0;i<ribbons.Length;i++)
            {
                var go=new GameObject("Fénix · Estela "+i);
                go.transform.SetParent(owner,false);
                var trail=go.AddComponent<TrailRenderer>();
                trail.emitting=false;
                trail.sharedMaterial=stream;
                trail.shadowCastingMode=ShadowCastingMode.Off;
                trail.receiveShadows=false;
                trail.lightProbeUsage=LightProbeUsage.Off;
                trail.textureMode=LineTextureMode.Stretch;
                trail.alignment=LineAlignment.View;
                trail.time=i==2?.77f:1.04f;
                trail.minVertexDistance=.16f;
                trail.numCornerVertices=2;
                trail.widthCurve=new AnimationCurve(new Keyframe(0,.6f),new Keyframe(.18f,1),new Keyframe(1,.02f));
                Color tint=Color.white;
                trail.startColor=tint;
                tint.a=0;
                trail.endColor=tint;
                ribbons[i]=trail;
                go.SetActive(false);
            }
        }

        internal void Tick(Transform bird,Transform[] bones,float boost)
        {
            if (boost<=.02f)
            {
                if (tracking) Stop();
                return;
            }
            if (tracking && (bird.position-previous).sqrMagnitude>36f) Stop();
            previous=bird.position;
            for(int i=0;i<3;i++)
            {
                var r=ribbons[i];
                var anchor=i==2 ? bird.TransformPoint(0,0,-.47f)
                    : bones[i*3+3].TransformPoint(i==0?.085f:-.085f,0,0);
                r.transform.position=anchor;
                r.widthMultiplier=(i==2?.52f:.85f)*boost;
                if (!tracking)
                {
                    r.gameObject.SetActive(true);
                    r.Clear();
                    r.emitting=true;
                }
            }
            tracking=true;
        }

        internal void Stop()
        {
            tracking=false;
            foreach(var r in ribbons)
            {
                if(!r)continue;
                r.emitting=false;
                r.Clear();
                r.gameObject.SetActive(false);
            }
        }

        internal void Dispose()
        {
            foreach(var r in ribbons) if(r)Object.Destroy(r.gameObject);
            Object.Destroy(stream);
        }
    }
}
