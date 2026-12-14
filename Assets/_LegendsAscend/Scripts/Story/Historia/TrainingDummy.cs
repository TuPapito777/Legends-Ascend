using UnityEngine;
using LegendsAscend.Combat;

namespace LegendsAscend.Story
{
    // Blanco fijo. Collider y salud comunes para que los ataques usen sus impactos reales.
    public sealed class TrainingDummy : MonoBehaviour
    {
        public int SwordHits { get; private set; }
        public int FistHits { get; private set; }
        Transform figure;
        float kick;
        Health target;
        Transform owner;
        Material straw, rope, wood, red;

        public static TrainingDummy Create(Transform parent, Transform player, Vector3 at)
        {
            var root = new GameObject("Muñeco de paja");
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            root.transform.localScale = Vector3.one * .62f; // Ren mide 1 m en Asteria.
            var dummy = root.AddComponent<TrainingDummy>();
            dummy.owner = player;
            var body = root.AddComponent<CapsuleCollider>();
            body.center = Vector3.up * 1.02f;
            body.radius = .52f;
            body.height = 2.04f;
            dummy.target = root.AddComponent<Health>();
            dummy.target.InitializeMaximum(10000f);
            dummy.target.MinimumHealth = 1;
            dummy.target.Damaged += dummy.OnHit;
            dummy.Build();
            root.SetActive(true);
            return dummy;
        }

        void OnHit(DamageReport hit)
        {
            if (!hit.Applied || !hit.Request.Source || !hit.Request.Source.transform.IsChildOf(owner)) return;
            string attack = hit.Request.AttackName ?? "";
            if (attack.StartsWith("Sword.Basic") || Combat.Powers.Dragon.DragonBasicCombo.IsDragonHit(attack)) SwordHits++;
            if (attack.StartsWith("Fist.Basic")) FistHits++;
            kick = .32f;
            if (target.CurrentHealth < 5000) target.RestoreFull();
        }

        void LateUpdate()
        {
            if (kick <= 0) return;
            kick = Mathf.Max(0, kick - Time.deltaTime);
            figure.localRotation = Quaternion.Euler(12f * kick / .32f * Mathf.Sin((.32f - kick) * 24f), 0, 0);
        }

        Material Tint(Color color)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = color;
            mat.SetFloat("_Smoothness", .08f);
            return mat;
        }

        void Part(string label, PrimitiveType shape, Material mat, Vector3 pos, Vector3 size, float angle = 0)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = label;
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            go.transform.SetParent(figure, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.transform.localRotation = Quaternion.Euler(0, 0, angle);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void Build()
        {
            figure = new GameObject("Espantapájaros").transform;
            figure.SetParent(transform, false);
            straw = Tint(new Color(.94f,.66f,.24f));
            rope = Tint(new Color(.46f,.24f,.08f));
            wood = Tint(new Color(.25f,.12f,.05f));
            red = Tint(new Color(.72f,.045f,.02f));
            Part("Poste",PrimitiveType.Cylinder,wood,Vector3.up*.85f,new Vector3(.19f,.85f,.19f));
            for (int i=0;i<2;i++)
                Part("Base",PrimitiveType.Cube,wood,Vector3.up*(.06f+i*.07f),i==0?new Vector3(1,.12f,.2f):new Vector3(.2f,.12f,1));
            Part("Torso",PrimitiveType.Cylinder,straw,Vector3.up*1.13f,new Vector3(.69f,.43f,.55f));
            Part("Brazos",PrimitiveType.Cylinder,straw,Vector3.up*1.4f,new Vector3(.26f,1,.26f),90);
            Part("Cabeza",PrimitiveType.Sphere,straw,Vector3.up*1.84f,new Vector3(.51f,.57f,.5f));
            Part("Pañuelo",PrimitiveType.Cylinder,red,Vector3.up*1.59f,new Vector3(.53f,.065f,.47f));
            Part("Cinta",PrimitiveType.Cube,red,new Vector3(.37f,1.47f,-.18f),new Vector3(.54f,.12f,.04f),-30);
            foreach(float y in new[]{.82f,.91f,1.48f})
                Part("Atadura",PrimitiveType.Cylinder,rope,Vector3.up*y,new Vector3(.71f,.025f,.57f));
            foreach(int side in new[]{-1,1})
            {
                Part("Ojo",PrimitiveType.Cube,wood,new Vector3(side*.1f,1.89f,-.225f),new Vector3(.09f,.044f,.035f),side*22);
                Part("Cuerda",PrimitiveType.Cylinder,rope,new Vector3(.82f*side,1.4f,0),new Vector3(.28f,.055f,.28f),90);
                for(int j=-2;j<=2;j++)
                    Part("Paja",PrimitiveType.Cube,straw,new Vector3(side*1.01f,1.4f+j*.055f,0),new Vector3(.28f,.045f,.08f),side*j*10);
                for(int i=0;i<3;i++)
                    Part("Diana",PrimitiveType.Sphere,i==1?straw:red,new Vector3(0,1.21f,side*(.265f+i*.025f)),new Vector3(.47f-i*.16f,.47f-i*.16f,.07f));
            }
        }

        void OnDestroy()
        {
            if (target) target.Damaged -= OnHit;
            foreach (var material in new[]{straw,rope,wood,red}) if (material) Destroy(material);
        }
    }
}
