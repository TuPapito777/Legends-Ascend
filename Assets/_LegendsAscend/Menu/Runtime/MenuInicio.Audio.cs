using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LegendsAscend.Menu
{
    // Audio exclusivo de MenuInicio: observa el mismo reloj que reproduce la caminata.
    public sealed partial class MenuInicio
    {
        [Header("Audio del menú (volúmenes provisionales)")]
        [Range(0f, 1f)] public float volumenAmbienteMenu = 0.28f;
        [Range(0f, 1f)] public float volumenPasosMenu = 0.8f;
        [Range(0f, 1f)] public float volumenMusicaCine = 0.65f;
        [Tooltip("Contactos medidos en Caminar, en segundos dentro del ciclo de 1,033 s.")]
        public Vector2 contactosPasos = new Vector2(0.10f, 0.60f);

        private AudioSource ambienteMenu, pasosMenu, musicaCine;
        private AudioClip pasoIzquierdo, pasoDerecho;
        private double tiempoPasoAnterior;
        private bool siguiendoPasos;
        public int PasosReproducidos { get; private set; }

        private AudioSource CrearFuenteMenu(string nombre, string recurso, bool bucle, float volumen)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(transform, false);
            var fuente = go.AddComponent<AudioSource>();
            fuente.playOnAwake = false;
            fuente.spatialBlend = 0f;
            fuente.loop = bucle;
            fuente.volume = volumen;
            if (!string.IsNullOrEmpty(recurso)) fuente.clip = Resources.Load<AudioClip>("MenuAudio/" + recurso);
            return fuente;
        }

        private void PrepararAudioMenu()
        {
            ambienteMenu = CrearFuenteMenu("Audio_VientoMenu", "VientoMenu", true, volumenAmbienteMenu);
            pasosMenu = CrearFuenteMenu("Audio_PasosMenu", null, false, volumenPasosMenu);
            musicaCine = CrearFuenteMenu("Audio_MusicaCinematica", "MusicaCaida", false, volumenMusicaCine);
            Presentation.GananciaAudio.Aplicar(musicaCine);
            // Se carga ya durante la intro: al pulsar Nueva partida la música arranca sin retraso y los recuerdos van a tiempo.
            if (musicaCine && musicaCine.clip) musicaCine.clip.LoadAudioData();
            pasoIzquierdo = Resources.Load<AudioClip>("MenuAudio/Paso1");
            pasoDerecho = Resources.Load<AudioClip>("MenuAudio/Paso2");
            if (ambienteMenu.clip) ambienteMenu.Play();
        }

        AudioSource memoria, filo, golpeFinal;
        AudioClip aliento,deber,objetivoVoz,hoja1,hoja2,impactoFinal;
        int avisoCine, corteCine;
        float siguienteSonido;
        void PrepararCapaSonora()
        {
            memoria=CrearFuenteMenu("Voz de la caída",null,false,.96f);
            filo=CrearFuenteMenu("Cortes del recuerdo",null,false,.69f);
            golpeFinal=CrearFuenteMenu("Impacto del recuerdo",null,false,.9f);
            var echo=golpeFinal.gameObject.AddComponent<AudioEchoFilter>();
            echo.delay=238;echo.decayRatio=.43f;echo.wetMix=.48f;echo.dryMix=1;
            aliento=Resources.Load<AudioClip>("ActoFuego/Respiro");
            deber=Resources.Load<AudioClip>("ActoFuego/Deber");
            objetivoVoz=Resources.Load<AudioClip>("ActoFuego/Objetivo");
            hoja1=Resources.Load<AudioClip>("AudioEspada/Corte1");
            hoja2=Resources.Load<AudioClip>("AudioEspada/Corte2");
            impactoFinal=Resources.Load<AudioClip>("AudioEspada/Estallido");
        }
        void MezclarCaida()
        {
            float t=TiempoMusica();
            if(avisoCine==0 && t>=2.65f){avisoCine=1;if(deber)memoria.PlayOneShot(deber);}
            if(avisoCine==1 && t>=inicioRecuerdo1+DuracionRecordar+.31f)
            {avisoCine=2;if(objetivoVoz)memoria.PlayOneShot(objetivoVoz);}
            if(musicaCine)musicaCine.volume=Mathf.MoveTowards(musicaCine.volume,volumenMusicaCine*(memoria.isPlaying?.47f:1f),Time.unscaledDeltaTime*2.5f);
        }
        void CorteSonoro(bool final)
        {
            if(final)
            {
                filo.Stop();
                golpeFinal.pitch=.8f;
                if(hoja1)golpeFinal.PlayOneShot(hoja1,.78f);
                if(impactoFinal)golpeFinal.PlayOneShot(impactoFinal,.94f);
            }
            else if(Time.unscaledTime>=siguienteSonido)
            {
                siguienteSonido=Time.unscaledTime+.086f;
                var clip=corteCine++%2==0?hoja1:hoja2;
                filo.pitch=1.26f+(corteCine%3)*.11f;
                if(clip)filo.PlayOneShot(clip,.52f);
            }
        }
        private void IniciarMusicaCinematica()
        {
            if (ambienteMenu) ambienteMenu.Stop();
            if (pasosMenu) pasosMenu.Stop();
            if(!memoria)PrepararCapaSonora();
            if(aliento)memoria.PlayOneShot(aliento);
            if (musicaCine && musicaCine.clip) musicaCine.Play();
        }

        private void ActualizarAudioMenu()
        {
            if (saliendo && negro)
            {
                // La música termina sola con el negro del último recuerdo; solo se apaga si se salta la cinemática.
                if (musicaCine && saltarCinematica) musicaCine.volume = volumenMusicaCine * (1f - negro.color.a);
                if (ambienteMenu) ambienteMenu.volume = volumenAmbienteMenu * (1f - negro.color.a);
            }
            if (!pasosMenu) return;
            if (saliendo || !enIntro || saltarIntro || !caminar || !grafo.IsValid())
            {
                siguiendoPasos = false;
                pasosMenu.Stop();
                return;
            }

            Playable p = mezcla.GetInput(0);
            float peso = mezcla.GetInputWeight(0);
            if (animacionActual != caminar)
            {
                p = mezcla.GetInput(1);
                peso = mezcla.GetInputWeight(1);
            }
            if (!p.IsValid() || peso < 0.3f || ((AnimationClipPlayable)p).GetAnimationClip() != caminar)
            {
                siguiendoPasos = false;
                return;
            }
            double tiempo = p.GetTime() % caminar.length;
            double previo = siguiendoPasos ? tiempoPasoAnterior : 0;
            siguiendoPasos = true;
            EmitirContacto(previo, tiempo, contactosPasos.x, pasoIzquierdo, peso);
            EmitirContacto(previo, tiempo, contactosPasos.y, pasoDerecho, peso);
            tiempoPasoAnterior = tiempo;
        }

        private void EmitirContacto(double previo, double actual, float contacto, AudioClip clip, float peso)
        {
            bool cruzado = actual >= previo ? previo < contacto && actual >= contacto
                : previo < contacto || actual >= contacto;
            if (!cruzado || !clip) return;
            pasosMenu.PlayOneShot(clip, peso);
            PasosReproducidos++;
        }

        private void OnDisable()
        {
            if (ambienteMenu) ambienteMenu.Stop();
            if (pasosMenu) pasosMenu.Stop();
            if (musicaCine) musicaCine.Stop();
        }
    }
}
