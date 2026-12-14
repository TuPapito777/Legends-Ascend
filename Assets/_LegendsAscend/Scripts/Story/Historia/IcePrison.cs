using System.Collections;
using LegendsAscend.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Story
{
    /// <summary>Un solo casco hasta el rescate. Las piezas físicas solo existen al romper el sello.</summary>
    [DisallowMultipleComponent]
    public sealed class IcePrison : MonoBehaviour, IDamageGuard
    {
        const float Size = 1.95f;
        Mesh[] meshes;
        Mesh intact;
        Material ice;
        Transform hero;
        BoxCollider wall;
        public bool Shattered { get; private set; }

        public static IcePrison Create(Vector3 point, Transform parent)
        {
            var root = new GameObject("Jaula de hielo");
            root.transform.SetParent(parent,false);
            root.transform.position = point;
            var prison = root.AddComponent<IcePrison>();
            prison.meshes = Resources.LoadAll<Mesh>("Rescue/IcePrison");
            prison.intact = Resources.Load<Mesh>("Rescue/IcePrison");
            prison.ice = new Material(Resources.Load<Shader>("Rescue/PrisonIce"));
            prison.Draw(root,prison.intact,Vector3.zero);
            prison.wall = root.AddComponent<BoxCollider>();
            prison.wall.center = Vector3.up * (.49f * Size);
            prison.wall.size = new Vector3(.88f,.98f,.88f) * Size;
            return prison;
        }

        void Draw(GameObject owner, Mesh mesh, Vector3 center)
        {
            var visual = new GameObject(mesh.name);
            visual.transform.SetParent(owner.transform,false);
            visual.transform.localScale = Vector3.one * Size;
            visual.transform.localPosition = -center * Size;
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ice;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        public void Unlock(Transform player)
        {
            hero = player;
            ice.SetFloat("_Open",1);
        }

        public bool TryGuard(DamageRequest request) =>
            Shattered || !hero || !request.Source || !request.Source.transform.IsChildOf(hero);

        public void Shatter(Vector3 contact)
        {
            if(Shattered)return;
            Shattered = true;
            wall.enabled = false;
            GetComponentInChildren<MeshRenderer>().enabled = false;
            var player = hero.GetComponent<CharacterController>();
            var force = Vector3.ProjectOnPlane(contact-hero.position,Vector3.up).normalized;
            var colliders = new BoxCollider[meshes.Length];
            int count = 0;
            foreach(var mesh in meshes)
            {
                if(mesh==intact)continue;
                var chunk = new GameObject(mesh.name);
                chunk.transform.SetParent(transform,false);
                var bounds = mesh.bounds;
                chunk.transform.localPosition = bounds.center * Size;
                Draw(chunk,mesh,bounds.center);
                var box = chunk.AddComponent<BoxCollider>();
                box.size = Vector3.Max(Vector3.one*.06f,bounds.size * (Size*.82f));
                if(player)Physics.IgnoreCollision(box,player);
                // Las cajas que comparten un corte se solapan al nacer. Evitar impulsos artificiales.
                for(int i=0;i<count;i++)Physics.IgnoreCollision(box,colliders[i]);
                colliders[count++] = box;
                var body = chunk.AddComponent<Rigidbody>();
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.mass = Mathf.Clamp(box.size.x * box.size.y * box.size.z * 6f,.3f,2.5f);
                var away = Vector3.ProjectOnPlane(chunk.transform.position-transform.position,Vector3.up).normalized;
                float energy = 1f - Mathf.Clamp01(Vector3.Distance(chunk.transform.position,contact)/2.4f);
                float lift = 1.1f + 1.3f*bounds.center.y + .8f*energy;
                body.linearVelocity = away*(2.1f+1.7f*energy) + force*.8f + Vector3.up*lift;
                body.angularVelocity = Vector3.Cross(Vector3.up,away)*(4f+energy*3f) + Vector3.up*(count%2==0?2:-2);
            }
            World.LightFlashService.Flash(contact,new Color(.3f,.84f,1f),5,4,.26f);
            StartCoroutine(Melt());
        }

        IEnumerator Melt()
        {
            for(float t=0;t<.2f;t+=Time.deltaTime)
            {
                ice.SetFloat("_Burst",1f-t/.2f);
                yield return null;
            }
            ice.SetFloat("_Burst",0);
            yield return new WaitForSeconds(3.2f);
            for(float t=0;t<1;t+=Time.deltaTime)
            {
                ice.SetFloat("_Fade",1f-t);
                yield return null;
            }
            Destroy(gameObject);
        }

        void OnDestroy(){ if(ice)Destroy(ice); }
    }
}
