using System.Collections;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Personajes
{
    /// <summary>Relevo con Alt en las escenas de pruebas. La historia gestiona sus propios compañeros.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class CambioPersonaje : MonoBehaviour
    {
        [Tooltip("Duración del vuelo de cámara entre personajes (s, tiempo real).")]
        [Min(0.1f)] public float DuracionVuelo = 1.1f;
        [Tooltip("Altura máxima del arco de vuelo (m), además de la distancia.")]
        [Min(0f)] public float AlturaVuelo = 18f;

        public static CambioPersonaje Instancia { get; private set; }
        public static bool RuedaAbierta => RuedaPersonajes.Abierta;
        public static bool Volando { get; private set; }

        RuedaPersonajes rueda;
        ProtagonistaOrbitCamera orbit;
        Transform proxy;

        // ------------------------------------------------------------------ instalación automática
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instancia = null; Volando = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            if (m != LoadSceneMode.Single || Instancia) return;
            if (FindObjectsByType<PersonajeJugable>(FindObjectsInactive.Exclude).Length < 2) return;
            new GameObject("CambioPersonaje").AddComponent<CambioPersonaje>();
        }

        void Awake()
        {
            if (Instancia && Instancia != this) { Destroy(gameObject); return; }
            Instancia = this;
            rueda = gameObject.AddComponent<RuedaPersonajes>();
            PersonajeJugable.AlCambiar += Apuntar;
        }

        void OnEnable() { if (rueda) rueda.enabled = true; }
        void OnDisable() { if (rueda) rueda.enabled = false; }

        void OnDestroy()
        {
            PersonajeJugable.AlCambiar -= Apuntar;
            if (Instancia == this) Instancia = null;
        }

        void Start()
        {
            orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            if (!PersonajeJugable.Activo)
            {
                // Empieza Ren (el que sigue la cámara) salvo que alguno se marque EmpiezaActivo.
                PersonajeJugable inicial = null;
                foreach (var p in PersonajeJugable.Todos) if (p.EmpiezaActivo) inicial = p;
                if (!inicial && orbit && orbit.followTarget) inicial = orbit.followTarget.GetComponentInParent<PersonajeJugable>();
                if (!inicial && PersonajeJugable.Todos.Count > 0) inicial = PersonajeJugable.Todos[0];
                PersonajeJugable.Seleccionar(inicial);
            }
        }

        void Update()
        {
            var lista = PersonajeJugable.Todos;
            if (Volando || lista.Count < 2 || !rueda.Pulsada || !PersonajeJugable.Activo) return;
            var heroes = new Transform[lista.Count];
            for (int i = 0; i < heroes.Length; i++) heroes[i] = lista[i].transform;
            rueda.Abrir(PersonajeJugable.Activo.transform, t => StartCoroutine(Viajar(t.GetComponent<PersonajeJugable>())), heroes);
        }

        // ------------------------------------------------------------------ vuelo de cámara y traspaso
        IEnumerator Viajar(PersonajeJugable destino)
        {
            Volando = true;
            var origen = PersonajeJugable.Activo;
            if (origen) origen.SetControlled(false);   // nadie se mueve mientras la cámara vuela
            if (orbit)
            {
                if (!proxy) proxy = new GameObject("Camara_Vuelo").transform;
                Vector3 a = orbit.followTarget ? orbit.followTarget.position : (origen ? origen.transform.position : destino.transform.position);
                Vector3 b = destino.transform.position;
                float altura = Mathf.Min(AlturaVuelo + Vector3.Distance(a, b) * 0.15f, 60f);
                proxy.position = a;
                orbit.followTarget = proxy;
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime / DuracionVuelo;
                    float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                    b = destino.transform.position;
                    proxy.position = Vector3.Lerp(a, b, s) + Vector3.up * (Mathf.Sin(s * Mathf.PI) * altura);
                    yield return null;
                }
                orbit.followTarget = destino.transform;
            }
            PersonajeJugable.Seleccionar(destino);
            Volando = false;
        }

        /// <summary>HUD de vida y cámara pasan al personaje activo. Cada enemigo elige su objetivo.</summary>
        void Apuntar(PersonajeJugable p)
        {
            if (!p) return;
            if (orbit && !Volando) orbit.followTarget = p.transform;
            foreach (var hud in FindObjectsByType<UI.HUD.PlayerHealthHUDBridge>(FindObjectsInactive.Include))
                if (p.Health) hud.SetSource(p.Health);
        }
    }
}
