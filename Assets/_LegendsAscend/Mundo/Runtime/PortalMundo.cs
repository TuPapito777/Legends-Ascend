using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Mundo
{
    /// <summary>A gate between worlds: stand next to it and press E.</summary>
    public sealed class PortalMundo : MonoBehaviour
    {
        [SerializeField] private MundoZonas mundo;
        [SerializeField] private int destino;
        [SerializeField] private Transform llegada;
        [SerializeField] private Transform jugador;
        [SerializeField] private string texto = "Viajar";
        [SerializeField, Min(0.5f)] private float radio = 3f;

        private InputAction usar;
        private GUIStyle estilo;

        public bool Cerca { get; private set; }

        public void FollowHero(Transform hero) => jugador = hero;
        public void Configurar(MundoZonas gestor, int zona, Transform salida, Transform quien, string rotulo)
        {
            mundo = gestor; destino = zona; llegada = salida; jugador = quien; texto = rotulo;
        }

        private void Awake()
        {
            usar = new InputAction("Usar portal", InputActionType.Button, "<Keyboard>/e");
            // Los pilares ya tienen caja. Cerrar el plano de luz sin tapar el radio de E.
            var swirl=transform.Find("Remolino");
            if(!swirl)return;
            var box=swirl.GetComponent<BoxCollider>();
            if(!box)box=swirl.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=false;
            box.size=new Vector3(1f,1f,.36f/Mathf.Max(.01f,Mathf.Abs(swirl.lossyScale.z)));
        }
        private void OnEnable() => usar.Enable();
        private void OnDisable() { usar.Disable(); Cerca = false; }
        private void OnDestroy() => usar.Dispose();

        private void Update()
        {
            Cerca = false;
            if (Time.timeScale<=0 || mundo == null || jugador == null || llegada == null || mundo.Viajando) return;
            Vector3 d = jugador.position - transform.position;
            float alto = d.y;
            d.y = 0f;
            Cerca = d.sqrMagnitude <= radio * radio && Mathf.Abs(alto) < 4f;
            if (Cerca && usar.WasPressedThisFrame()) Cruzar();
        }

        public bool Cruzar() => mundo.Viajar(destino, llegada.position, llegada.rotation);

        private void OnGUI()
        {
            if (!Cerca) return;
            if (estilo == null)
                estilo = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            estilo.fontSize = Mathf.RoundToInt(Screen.height * 0.024f);
            float w = Screen.height * 0.42f, h = Screen.height * 0.055f;
            GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.72f, w, h), "E — " + texto, estilo);
        }
    }
}
