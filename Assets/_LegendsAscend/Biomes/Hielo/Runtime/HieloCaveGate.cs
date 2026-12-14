using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// Switches a cave interior on only while the player is near it (the rock chunks, their colliders, the crystals and the lights),
    /// so five caves under the map cost nothing when far away. The interior lies under the terrain: nothing of it is visible from outside.
    /// </summary>
    public sealed class HieloCaveGate : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private Vector3 boundsCentre;
        [SerializeField] private Vector3 boundsSize;
        [SerializeField, Min(0f)] private float enableMargin = 70f;
        [SerializeField, Min(0f)] private float disableMargin = 100f;
        [SerializeField] private Transform target;
        private float nextCheck, nextFind;

        public bool IsOpen => content != null && content.activeSelf;

        public void Configure(GameObject interior, Bounds bounds)
        {
            content = interior; boundsCentre = bounds.center; boundsSize = bounds.size;
        }

        static readonly System.Collections.Generic.List<HieloCaveGate> active = new(8);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGates() => active.Clear();
        void OnEnable()
        {
            nextCheck = nextFind = 0f;
            active.Add(this);
        }
        void OnDisable() => active.Remove(this);

        // Un viaje o una reaparición pueden saltarse el margen de precarga en un solo frame.
        public static void PrepareArrival(Vector3 point)
        {
            foreach(var gate in active)
            {
                if (!gate || !gate.content || gate.content.activeSelf) continue;
                var bounds = new Bounds(gate.boundsCentre, gate.boundsSize);
                if (bounds.SqrDistance(point) <= gate.enableMargin * gate.enableMargin)
                    gate.content.SetActive(true);
            }
        }

        // En el modelo de boca doble el recorte del túnel alcanza la pared exterior.
        // Un arco continuo cubre la junta sin invadir el paso de 6,8 m.
        internal static readonly Vector3 ZoeEntrance=new Vector3(-23,4.96f,55);
        Mesh entranceMesh;
        void JoinDoubleEntrance()
        {
            var wall=content.transform.Find("Roca/Roca_0");
            if(!wall || !wall.TryGetComponent<MeshRenderer>(out var renderer))return;
            var rim=new GameObject("Arco de la gruta doble",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
            rim.transform.SetParent(content.transform,false);
            rim.transform.SetPositionAndRotation(new Vector3(-19.546f,4.956f,96.544f),
                Quaternion.LookRotation(new Vector3(-.73218f,0,.68111f)));
            var shape=Tower.LowPolyMesh.Rock(new System.Random(521),.09f);
            var pieces=new System.Collections.Generic.List<CombineInstance>(16);
            void Rock(float x,float y,float z,float width,float height,float depth,float tilt)
            {
                pieces.Add(new CombineInstance{mesh=shape,transform=Matrix4x4.TRS(new Vector3(x,y,z),
                    Quaternion.Euler(0,0,tilt),new Vector3(width,height,depth))});
            }
            Rock(6.8f,1,-3.7f,3.8f,6.5f,8,-4);
            Rock(7.8f,2.7f,1,4.2f,6,5,9);
            Rock(5,1,-7.9f,1.8f,3.7f,3,7);
            Rock(5.5f,4.9f,-5.7f,2.8f,2.6f,4.9f,-9);
            Rock(-6.8f,1,.7f,3.8f,6,3.6f,4);
            Rock(-6,4.7f,.2f,3.8f,2.8f,4,12);
            Rock(-3.8f,6,-1.7f,3.2f,2.5f,4,18);
            Rock(0,7,-2,5.8f,2.8f,6,2);
            Rock(3.3f,6.8f,-5.2f,4.6f,2.6f,6,-8);
            Rock(1.2f,6.6f,-8,4.4f,2.5f,4,2);
            Rock(-1.5f,7,-6,4,2.6f,4,15);
            Rock(0,7,2,6.6f,2.7f,4,5);
            entranceMesh=new Mesh{name=rim.name};
            entranceMesh.CombineMeshes(pieces.ToArray());
            Destroy(shape);
            var uv=new Vector2[entranceMesh.vertexCount];
            var tint=new Color[uv.Length];
            for(int i=0;i<uv.Length;i++){uv[i]=new Vector2(.82f,0);tint[i]=new Color(.015f,.055f,.12f,.9f);}
            entranceMesh.uv=uv;entranceMesh.colors=tint;
            rim.GetComponent<MeshFilter>().sharedMesh=entranceMesh;
            rim.GetComponent<MeshRenderer>().sharedMaterial=renderer.sharedMaterial;
            rim.GetComponent<MeshCollider>().sharedMesh=entranceMesh;
        }
        void OnDestroy(){if(entranceMesh)Destroy(entranceMesh);}
        private void Start()
        {
            if(content && name=="Interior_Cueva_5")JoinDoubleEntrance();
            Evaluate(true);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            Evaluate(false);
        }

        private void Evaluate(bool force)
        {
            if (content == null) return;
            if ((target == null || !target.gameObject.activeInHierarchy) && (Time.unscaledTime >= nextFind || force))
            {
                nextFind = Time.unscaledTime + 1f;
                var cam = Camera.main;
                if (cam != null) target = cam.transform;
                else { var cc = FindFirstObjectByType<CharacterController>(); if (cc != null) target = cc.transform; }
            }
            var hero=Personajes.PersonajeJugable.TransformActivo;
            if(!hero || !hero.gameObject.activeInHierarchy)hero=HieloCaveZone.Player;
            var observer=target && target.gameObject.activeInHierarchy ? target : hero;
            if(!observer || !observer.gameObject.activeInHierarchy) return;
            var bounds = new Bounds(boundsCentre, boundsSize);
            Vector3 p = observer.position;
            float dx = Mathf.Max(bounds.min.x - p.x, 0f, p.x - bounds.max.x), dz = Mathf.Max(bounds.min.z - p.z, 0f, p.z - bounds.max.z);
            float dy = Mathf.Max(bounds.min.y - p.y, 0f, p.y - bounds.max.y);
            float d = Mathf.Sqrt(dx * dx + dz * dz + dy * dy * 0.25f);
            // Una cámara alejada por un ataque no puede retirar el suelo bajo el personaje.
            if(hero && hero.gameObject.activeInHierarchy)
                d=Mathf.Min(d,Mathf.Sqrt(bounds.SqrDistance(hero.position)));
            bool open = content.activeSelf;
            if (!open && d < enableMargin) content.SetActive(true);
            else if (open && d > disableMargin) content.SetActive(false);
        }
    }
}
