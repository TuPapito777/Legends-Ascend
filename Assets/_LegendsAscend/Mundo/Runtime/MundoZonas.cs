using System;
using System.Collections;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Mundo
{
    /// <summary>One world living inside Asteria_Mundo: its objects plus the sky, light and fog it needs.</summary>
    [Serializable]
    public sealed class ZonaMundo
    {
        public string nombre;
        public GameObject[] raices = Array.Empty<GameObject>();

        public Material cielo;
        public Light sol;
        public AmbientMode ambiente;
        public Color ambienteCielo, ambienteHorizonte, ambienteSuelo;
        public float intensidadAmbiente = 1f;
        public bool niebla;
        public FogMode modoNiebla;
        public Color colorNiebla;
        public float densidadNiebla, inicioNiebla, finNiebla;
        public float alcanceCamara = 400f;
        public bool huellas;

        /// <summary>Takes the sky, light and fog of the active scene.</summary>
        public void Capturar()
        {
            cielo = RenderSettings.skybox;
            sol = RenderSettings.sun;
            ambiente = RenderSettings.ambientMode;
            ambienteCielo = RenderSettings.ambientSkyColor;
            ambienteHorizonte = RenderSettings.ambientEquatorColor;
            ambienteSuelo = RenderSettings.ambientGroundColor;
            intensidadAmbiente = RenderSettings.ambientIntensity;
            niebla = RenderSettings.fog;
            modoNiebla = RenderSettings.fogMode;
            colorNiebla = RenderSettings.fogColor;
            densidadNiebla = RenderSettings.fogDensity;
            inicioNiebla = RenderSettings.fogStartDistance;
            finNiebla = RenderSettings.fogEndDistance;
        }

        public void Aplicar()
        {
            RenderSettings.skybox = cielo;
            RenderSettings.sun = sol;
            RenderSettings.ambientMode = ambiente;
            RenderSettings.ambientSkyColor = ambienteCielo;
            RenderSettings.ambientEquatorColor = ambienteHorizonte;
            RenderSettings.ambientGroundColor = ambienteSuelo;
            RenderSettings.ambientIntensity = intensidadAmbiente;
            RenderSettings.fog = niebla;
            RenderSettings.fogMode = modoNiebla;
            RenderSettings.fogColor = colorNiebla;
            RenderSettings.fogDensity = densidadNiebla;
            RenderSettings.fogStartDistance = inicioNiebla;
            RenderSettings.fogEndDistance = finNiebla;
        }

        public void Encender(bool activo)
        {
            foreach (var raiz in raices)
                if (raiz != null) raiz.SetActive(activo);
        }
    }

    /// <summary>
    /// Keeps every world in the single scene and switches on only one at a time, so the others cost nothing and each
    /// keeps its own coordinates. Zone 0 is Asteria and is the one the game starts in.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class MundoZonas : MonoBehaviour
    {
        [SerializeField] private ZonaMundo[] zonas = Array.Empty<ZonaMundo>();
        [SerializeField] private CharacterController jugador;
        [SerializeField] private ProtagonistaOrbitCamera camara;
        [SerializeField] private SwordThrowAbility lanzamiento;
        [SerializeField] private Behaviour huellas;
        [SerializeField, Min(0f)] private float fundido = 0.35f;

        private float negro;

        public int Actual { get; private set; }
        public bool Viajando { get; private set; }
        public int Cantidad => zonas.Length;
        public ZonaMundo Zona(int indice) => zonas[indice];

        public void Configurar(ZonaMundo[] lista, CharacterController cuerpo, ProtagonistaOrbitCamera orbita,
            SwordThrowAbility espada, Behaviour pisadas)
        {
            zonas = lista; jugador = cuerpo; camara = orbita; lanzamiento = espada; huellas = pisadas;
        }

        bool InAsteria(Component item)
        {
            if(item.gameObject.scene!=gameObject.scene)return false;
            for(int i=1;i<zonas.Length;i++)
                foreach(var root in zonas[i].raices)
                    if(root && item.transform.IsChildOf(root.transform))return false;
            return true;
        }
        private void Awake()
        {
            if (zonas.Length > 0) Mostrar(0);
            if(gameObject.scene.name=="Asteria_Mundo")
            {
                var homes=GameObject.Find("Ciudad/Viviendas");
                if(homes && !homes.TryGetComponent<World.AsteriaRoofs>(out _))homes.AddComponent<World.AsteriaRoofs>();
                // Solo los recogibles de exploración colocados en la escena, antes del primer combate.
                foreach(var item in FindObjectsByType<Pickups.WorldPickup>(FindObjectsInactive.Include))
                    if(InAsteria(item))item.gameObject.SetActive(false);
                foreach(var fragment in FindObjectsByType<Progression.StoneFragmentPickup>(FindObjectsInactive.Include))
                    if(InAsteria(fragment))fragment.gameObject.SetActive(false);
                foreach(var orb in FindObjectsByType<Progression.ResourceOrb>(FindObjectsInactive.Include))
                    if(orb.Respawns && InAsteria(orb))orb.gameObject.SetActive(false);
            }
            if(gameObject.scene.name=="Asteria_Mundo" && zonas.Length>2)
                foreach(var root in zonas[2].raices)
                    if(root && root.name=="BiomaFuego"){Story.FireVaults.Install(root.transform);break;}
            if (jugador && gameObject.scene.name == "Asteria_Mundo")
                gameObject.AddComponent<MundoAudio>().Configure(this, jugador);
        }

        /// <summary>Switches the visible world without moving the player (used on start and from the editor menu).</summary>
        public void Mostrar(int indice)
        {
            if (indice < 0 || indice >= zonas.Length) return;
            for (int i = 0; i < zonas.Length; i++)
                if (i != indice) zonas[i].Encender(false);     // first off: Asteria restores its sky values on disable
            Actual = indice;
            var zona = zonas[indice];
            zona.Aplicar();
            zona.Encender(true);
            if (huellas != null) huellas.enabled = zona.huellas;
            var ojo = camara != null ? camara.GetComponent<Camera>() : null;
            if (ojo != null) ojo.farClipPlane = zona.alcanceCamara;
            DynamicGI.UpdateEnvironment();
        }

        public void FollowHero(CharacterController hero)
        {
            jugador=hero;
            var audioWorld=GetComponent<MundoAudio>();
            if(audioWorld)audioWorld.Bind(hero);
        }
        public bool Viajar(int destino, Vector3 posicion, Quaternion rotacion)
        {
            if (Viajando || destino == Actual || destino < 0 || destino >= zonas.Length || jugador == null) return false;
            StartCoroutine(Cambiar(destino, posicion, rotacion));
            return true;
        }

        private IEnumerator Cambiar(int destino, Vector3 posicion, Quaternion rotacion)
        {
            Viajando = true;
            yield return Fundir(1f);
            if (lanzamiento != null) lanzamiento.RestoreAll(false);   // a sword stuck in the old world comes back to hand
            Mostrar(destino);

            Hielo.HieloCaveGate.PrepareArrival(posicion);
            jugador.enabled = false;
            jugador.transform.SetPositionAndRotation(posicion, rotacion);
            jugador.enabled = true;
            Physics.SyncTransforms();

            if (camara != null)
            {
                float giro = Vector3.SignedAngle(camara.frontDirection, -(rotacion * Vector3.forward), Vector3.up);
                camara.Set(posicion + camara.followOffset, camara.distance, giro, 10f);
            }
            yield return null;
            yield return null;
            yield return Fundir(0f);
            Viajando = false;
        }

        private IEnumerator Fundir(float meta)
        {
            while (!Mathf.Approximately(negro, meta))
            {
                negro = fundido <= 0f ? meta : Mathf.MoveTowards(negro, meta, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / fundido);
                yield return null;
            }
        }

        private void OnGUI()
        {
            if (negro <= 0f) return;
            GUI.depth = -100;
            var antes = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, negro);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = antes;
        }
    }
}
