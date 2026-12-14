using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Cinemática de Nueva partida (12-12-2026, petición del usuario; sustituye al vídeo con IA que no se hizo).
    /// Un único plano continuo, sin cortes, sin temblor, sin diálogos ni subtítulos: el salto desde la cima y, pegada a
    /// Ren durante toda la caída libre de Mixamo, la cámara lo rodea como en el cine (13-12 a petición del usuario):
    /// detrás, de costado, cerca de la cara, desde abajo, del otro lado y por encima al hundirse en el mar de nubes.
    /// Líneas de viento, jirones y viento fuerte dan la velocidad. Al hundirse en las nubes, fundido y carga del juego.
    /// Esc salta la cinemática. Tiempos, alturas, distancias y velocidades provisionales.
    /// </summary>
    public sealed partial class MenuInicio
    {
        [Header("Cinemática de la caída (valores provisionales)")]
        [Tooltip("Caída libre de Mixamo retargeteada al rig de Ren (ArtSource/Animation/CaidaLibre_12-12).")]
        public AnimationClip caidaLibre;
        public AudioClip vientoCaida;
        [Range(0f, 1f)] public float volumenViento = 0.85f;
        [Tooltip("Velocidad terminal de la caída (m/s); más baja = la caída dura más en pantalla.")]
        [Min(5f)] public float velocidadTerminal = 19f;
        [Tooltip("Segundos entre cada posición de cámara del recorrido alrededor de Ren.")]
        [Min(0.5f)] public float tramoCamara = 2.4f;
        [Tooltip("Apertura extra de la cámara en la caída (grados): da sensación de velocidad.")]
        public float aperturaCaida = 8f;
        [Tooltip("Material de las líneas de viento (Legends Ascend/Menu/VientoLinea).")]
        public Material materialViento;
        [Min(0)] public int jironesCaida = 90;

        // estado de la caída
        private Transform prota;
        private Vector3 posProta, velProta, adelante, lateral;
        private Quaternion giroProta;
        private float inclinacion;
        private bool enCaidaLibre, mundosOcultos;
        private Vector3 centroLocal;   // centro del cuerpo respecto a la raíz (la caída libre lo tumba boca abajo)
        private int fotogramaCentro = -1;
        private float alturaNubes = -150f;

        private readonly List<Transform> jironesVuelo = new List<Transform>();
        private Transform cabeza;
        private ParticleSystem lineasViento;
        private bool saltarCinematica;

        private IEnumerator Salto()
        {
            var ajustes = GetComponent<MenuAjustes>();
            if (ajustes) ajustes.enabled = false;
            StartCoroutine(OcultarMenu());

            prota = protagonista ? protagonista.transform.root : null;
            if (!prota || !camara) { yield return FundirYCargar(escenaJuego, 0.6f); yield break; }

            PrepararCine();
            StartCoroutine(CerrarNubes(1.3f));
            inicioMusica = Time.unscaledTime;
            StartCoroutine(PrepararRecuerdos());   // normalmente ya listos desde la intro; si no, se terminan aquí

            adelante = Vector3.ProjectOnPlane(prota.forward, Vector3.up).normalized;
            if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
            lateral = Vector3.Cross(Vector3.up, adelante);
            posProta = prota.position;
            giroProta = prota.rotation;
            var camInicio = camara.transform.position;
            var camGiro = camara.transform.rotation;

            // ---- Impulso (Jump_Start) en el sitio; la cámara se acerca un poco por detrás.
            Reproducir(salto ? salto : caida, 0.12f);
            float t = 0f;
            while (t < despegue)
            {
                t += Time.deltaTime;
                float s = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, despegue));
                camara.transform.position = Vector3.Lerp(camInicio, camInicio + Vector3.up * 0.15f - adelante * 0.2f, s);
                camara.transform.rotation = Quaternion.Slerp(camGiro, Quaternion.LookRotation(prota.position + Vector3.up * 1f - camara.transform.position), s * 0.5f);
                yield return null;
            }

            // ---- Vuelo y caída en un solo plano: la cámara sigue a Ren todo el rato.
            if (caida) Reproducir(caida, 0.25f);
            velProta = adelante * impulsoAdelante + Vector3.up * impulsoArriba;
            var camOff = camara.transform.position - Centro();
            float fov0 = camara.fieldOfView;
            int siguienteRecuerdo = 0;
            t = 0f;
            while (!saltarCinematica && t < 60f)
            {
                float dt = Time.deltaTime; t += dt;
                AvanzarCaida(dt);
                MezclarCaida();
                if (t > 1.1f && !mundosOcultos) { OcultarMundos(); if (recuerdosListos) Terrenos(null); }   // la cámara empieza a mirar abajo: solo nubes
                if (t > 1.1f) QuitarRoca(t > 1.25f);
                if (jironesVuelo.Count == 0 && velProta.y < -8f) CrearJirones();
                if (enCaidaLibre && !lineasViento) CrearLineasViento();
                var c = Centro();
                if (lineasViento) lineasViento.transform.position = c;

                // Recorrido de cine alrededor de Ren, siempre cerca y sin cortes (posiciones relativas a su cuerpo).
                var off = Recorrido(t / tramoCamara, out float cara);
                float sigue = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.4f, t));
                var deseada = Vector3.Lerp(camInicio + Vector3.up * 0.3f, c + off, sigue);
                // Se suaviza el desplazamiento respecto a Ren, no la posición: a 19 m/s la cámara no se queda atrás.
                camOff = Vector3.Lerp(camOff, deseada - c, 1f - Mathf.Exp(-5f * dt));
                var camPos = c + camOff;
                float presion=Mathf.SmoothStep(0,1,Mathf.InverseLerp(4f,velocidadTerminal,-velProta.y));
                camPos+=presion*.024f*(lateral*(Mathf.PerlinNoise(t*8,1)-.5f)+Vector3.up*(Mathf.PerlinNoise(2,t*10)-.5f));
                camara.transform.position = camPos;
                camara.fieldOfView = fov0 + presion*4.5f + aperturaCaida * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.5f, t));

                var objetivo = cabeza ? Vector3.Lerp(c, cabeza.position, cara) : c;
                var mira = objetivo - camPos;
                if (mira.sqrMagnitude > 1e-4f)
                {
                    // Horizonte siempre recto: las posiciones de abajo y arriba nunca miran del todo en vertical.
                    camara.transform.rotation = Quaternion.Slerp(camara.transform.rotation, Quaternion.LookRotation(mira, Vector3.up), 1f - Mathf.Exp(-7f * dt));
                }

                // Recuerdos al ritmo de la música (MenuInicio.Recuerdos.cs): yeti, dragones y, con el final, la V de Ren.
                if (recuerdosListos && siguienteRecuerdo < 3)
                {
                    float m = TiempoMusica(), r3 = InicioRecuerdo3;
                    bool toca = siguienteRecuerdo == 0 ? m >= inicioRecuerdo1
                              : siguienteRecuerdo == 1 ? m >= inicioRecuerdo2
                              : m >= r3 || c.y < alturaNubes + 0.5f;
                    if (toca)
                    {
                        int n = siguienteRecuerdo++;
                        yield return Recuerdo(n);
                        if (n == 2 || saltarCinematica) break;
                        // De vuelta en el cielo: la altura justa para rozar las nubes cuando empiece el último recuerdo.
                        float ahora = TiempoMusica();
                        float caidaRestante = n == 0 ? (inicioRecuerdo2 - ahora) + (r3 - (inicioRecuerdo2 + DuracionRecordar)) : r3 - ahora;
                        float delta = alturaNubes + 1.5f + Mathf.Max(0f, caidaRestante) * velocidadTerminal - Centro().y;
                        posProta.y += delta;
                        prota.position += Vector3.up * delta;
                        camara.transform.position += Vector3.up * delta;
                        RepartirJirones();
                    }
                }
                // Hasta el último recuerdo Ren no atraviesa las nubes.
                if (siguienteRecuerdo < 3 && c.y < alturaNubes + 1f) posProta.y += alturaNubes + 1f - c.y;
                yield return null;
            }

            if (saltarCinematica)
            {
                DesactivarPantallaRecuerdo();
                yield return Fundir(duracionFundido);
            }
            LiberarRecuerdos();
            Cargar(escenaJuego);
        }

        /// <summary>
        /// Posición de la cámara respecto al centro de Ren en el tramo u (cada unidad dura tramoCamara segundos), con
        /// curva suave entre posiciones. «cara» (0–1) indica cuánto se encuadra la cabeza en vez del cuerpo.
        /// </summary>
        private Vector3 Recorrido(float u, out float cara)
        {
            var A = adelante; var L = lateral; var U = Vector3.up;
            var claves = new[]
            {
                -A * 3.2f + U * 2.4f + L * 0.6f,    // detrás y arriba (el salto)
                -A * 1.7f + U * 1.1f + L * 1.3f,    // se acerca por detrás
                L * 1.8f + U * 0.2f + A * 0.25f,    // de costado, a su altura
                A * 1.2f + L * 0.5f - U * 0.4f,     // cerca de la cara, un poco por debajo
                -U * 1.5f + A * 0.9f - L * 0.6f,    // desde abajo, mirando hacia arriba
                -L * 1.8f + U * 0.1f + A * 0.3f,    // del otro costado
                U * 2.0f - A * 1.0f + L * 0.6f,     // por encima: se hunde en las nubes
            };
            float[] pesosCara = { 0f, 0f, 0.35f, 1f, 0.5f, 0.35f, 0f };
            float x = Mathf.Clamp(u, 0f, claves.Length - 1);
            int i = Mathf.Min((int)x, claves.Length - 2);
            float f = x - i;
            cara = Mathf.Lerp(pesosCara[i], pesosCara[i + 1], Mathf.SmoothStep(0f, 1f, f));
            var p0 = claves[Mathf.Max(i - 1, 0)]; var p1 = claves[i]; var p2 = claves[i + 1]; var p3 = claves[Mathf.Min(i + 2, claves.Length - 1)];
            return 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f);
        }

        /// <summary>Líneas de viento alrededor de Ren: casi quietas en el mundo, al caer él pasan rozándolo hacia arriba.</summary>
        private void CrearLineasViento()
        {
            if (!materialViento) return;
            var go = new GameObject("VientoLineas");
            go.transform.position = Centro();
            lineasViento = go.AddComponent<ParticleSystem>();
            lineasViento.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = lineasViento.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new Color(1f, 1f, 1f, 0.55f);
            main.maxParticles = 600;
            var em = lineasViento.emission;
            em.rateOverTime = 260f;
            var forma = lineasViento.shape;
            forma.shapeType = ParticleSystemShapeType.Box;
            forma.scale = new Vector3(7f, 14f, 7f);
            var vel = lineasViento.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(4f, 9f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);   // mismo modo en los tres ejes
            var col = lineasViento.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.05f;
            rend.cameraVelocityScale = 0.07f;
            rend.lengthScale = 2f;
            rend.sharedMaterial = materialViento;
            lineasViento.Play();
        }

        /// <summary>Física de la caída: balística hasta la velocidad terminal; al bajar, pasa a la caída libre de Mixamo.</summary>
        private void AvanzarCaida(float dt)
        {
            velProta += Vector3.down * gravedad * dt;
            if (velProta.y < -velocidadTerminal) velProta.y = -velocidadTerminal;
            velProta = new Vector3(velProta.x * Mathf.Exp(-0.6f * dt), velProta.y, velProta.z * Mathf.Exp(-0.6f * dt));   // el aire frena el avance
            posProta += velProta * dt;
            if (!enCaidaLibre && caidaLibre && velProta.y < -6f) { enCaidaLibre = true; Reproducir(caidaLibre, 0.45f); }
            // En el arco se inclina en picado; en caída libre el clip ya pone el cuerpo y solo se balancea un poco.
            float objetivo = enCaidaLibre ? Mathf.Sin(Time.time * 0.9f) * 6f : Mathf.Clamp01(-velProta.y / 12f) * picado;
            inclinacion = Mathf.Lerp(inclinacion, objetivo, 1f - Mathf.Exp(-3f * dt));
            float guinada = enCaidaLibre ? Mathf.Sin(Time.time * 0.45f) * 12f : 0f;
            prota.SetPositionAndRotation(posProta, Quaternion.AngleAxis(guinada, Vector3.up) * Quaternion.AngleAxis(inclinacion, lateral) * giroProta);
        }

        // ------------------------------------------------------------------ nubes: abajo no se ve nada
        private IEnumerator CerrarNubes(float duracion)
        {
            var capas = new List<Material>();
            var ambiente = GameObject.Find("Menu_Ambiente");
            // Se toma la lista antes de clonar: los clones van al mismo padre y también se llaman MarDeNubes_*.
            var originales = new List<Transform>();
            if (ambiente)
                foreach (Transform hijo in ambiente.transform)
                    if (hijo.name.StartsWith("MarDeNubes_") && !hijo.name.Contains("_Cine")) originales.Add(hijo);
            if (originales.Count > 0) { alturaNubes = float.MinValue; foreach (var o in originales) alturaNubes = Mathf.Max(alturaNubes, o.position.y); }
            foreach (var hijo in originales)
            {
                var r = hijo.GetComponent<Renderer>();
                if (r) capas.Add(r.material);   // instancia: el material del asset no se toca
                // Capas extra intermedias: el mar queda opaco visto desde arriba.
                for (int i = 1; i <= 2; i++)
                {
                    var extra = Instantiate(hijo.gameObject, hijo.position + Vector3.down * (22f * i), hijo.rotation, ambiente.transform);
                    extra.name = hijo.name + "_Cine" + i;
                    var re = extra.GetComponent<Renderer>();
                    if (re) capas.Add(re.material);
                }
            }
            var inicioCob = new float[capas.Count];
            var inicioOpa = new float[capas.Count];
            for (int i = 0; i < capas.Count; i++) { inicioCob[i] = capas[i].GetFloat("_Cobertura"); inicioOpa[i] = capas[i].GetFloat("_Opacidad"); }
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.1f, duracion))
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                for (int i = 0; i < capas.Count; i++)
                {
                    capas[i].SetFloat("_Cobertura", Mathf.Lerp(inicioCob[i], 1f, s));
                    capas[i].SetFloat("_Opacidad", Mathf.Lerp(inicioOpa[i], 1f, s));
                }
                yield return null;
            }
        }

        /// <summary>Centro del cuerpo de Ren (suavizado): la cámara encuadra el cuerpo, no los pies de la raíz.</summary>
        private Vector3 Centro()
        {
            if (Time.frameCount == fotogramaCentro) return posProta + centroLocal;
            fotogramaCentro = Time.frameCount;
            var smr = prota.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr)
            {
                var local = smr.bounds.center - prota.position;
                centroLocal = centroLocal == Vector3.zero ? local : Vector3.Lerp(centroLocal, local, 1f - Mathf.Exp(-4f * Time.deltaTime));
            }
            else if (centroLocal == Vector3.zero) centroLocal = Vector3.up;
            return posProta + centroLocal;
        }

        private void OcultarMundos()
        {
            mundosOcultos = true;
            foreach (var raiz in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (raiz.name.StartsWith("Maqueta_"))
                    foreach (var r in raiz.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var ambiente = GameObject.Find("Menu_Ambiente");
            var tierra = ambiente ? ambiente.transform.Find("Tierra") : null;
            if (tierra) foreach (var r in tierra.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        private List<Renderer> restos;

        /// <summary>
        /// Apaga la cima, la cordillera y el resto del decorado (no Ren, el mar de nubes, los jirones ni el sol) en cuanto
        /// la cámara deja de verlos: al caer junto a la roca no aparece nada más que nubes, y nada desaparece a la vista.
        /// </summary>
        private void QuitarRoca(bool todo)
        {
            if (restos == null)
            {
                restos = new List<Renderer>();
                foreach (var r in FindObjectsByType<Renderer>())
                {
                    if (!r.enabled || r.transform.IsChildOf(prota)) continue;
                    string n = r.gameObject.name;
                    if (n.StartsWith("MarDeNubes_") || n.StartsWith("JironCaida_") || n.StartsWith("Sol")) continue;
                    restos.Add(r);
                }
            }
            for (int i = restos.Count - 1; i >= 0; i--)
            {
                var r = restos[i];
                if (r && (todo || !r.isVisible)) { r.enabled = false; restos.RemoveAt(i); }
                else if (!r) restos.RemoveAt(i);
            }
        }

        /// <summary>Jirones de nube quietos a lo largo de la caída: al caer pasan hacia arriba y dan sensación de velocidad.</summary>
        private void CrearJirones()
        {
            if (jironesCaida <= 0 || jirones == null || jirones.Length == 0 || !jirones[0]) return;
            var azar = new System.Random(12);
            float alto = posProta.y - 6f, bajo = alturaNubes + 4f;
            if (alto <= bajo) return;
            for (int i = 0; i < jironesCaida; i++)
            {
                var molde = jirones[i % jirones.Length];
                if (!molde) continue;
                float y = Mathf.Lerp(bajo, alto, (float)azar.NextDouble());
                float angulo = (float)azar.NextDouble() * Mathf.PI * 2f;
                float radio = 3.5f + (float)azar.NextDouble() * 26f;
                var sitio = new Vector3(posProta.x, y, posProta.z) + new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * radio;
                var j = Instantiate(molde.gameObject, sitio, Quaternion.identity).transform;
                j.name = "JironCaida_" + i;
                float talla = 1.5f + (float)azar.NextDouble() * 5f;   // metros: de hebra fina a jirón grande
                j.localScale = new Vector3(talla, talla * 2.6f, 1f);   // estirados en vertical
                var rj = j.GetComponent<Renderer>(); if (rj) rj.enabled = true;
                jironesVuelo.Add(j);
            }
        }

        /// <summary>Tras un recuerdo: los jirones vuelven a repartirse entre Ren y el mar de nubes.</summary>
        private void RepartirJirones()
        {
            float alto = posProta.y - 6f, bajo = alturaNubes + 4f;
            if (alto <= bajo) return;
            foreach (var j in jironesVuelo)
                if (j)
                {
                    var p = j.position;
                    j.position = new Vector3(p.x, Random.Range(bajo, alto), p.z);
                }
        }

        private void LateUpdateCinematica()
        {
            if (!camara || jironesVuelo.Count == 0) return;
            var cam = camara.transform.position;
            foreach (var j in jironesVuelo)
                if (j)
                {
                    var hacia = j.position - cam;
                    if (hacia.sqrMagnitude > 1e-4f) j.rotation = Quaternion.LookRotation(hacia, Mathf.Abs(hacia.normalized.y) > 0.9f ? camara.transform.up : Vector3.up);
                }
        }

        // ------------------------------------------------------------------ audio
        private void PrepararCine()
        {
            // Los límites guardados de la malla no siguen a la caída: sin esto Unity la descarta según el ángulo de cámara.
            foreach (var smr in prota.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
            foreach (var x in prota.GetComponentsInChildren<Transform>()) if (x.name == "Head") { cabeza = x; break; }
            camara.nearClipPlane = Mathf.Min(camara.nearClipPlane, 0.08f);   // planos cerca de la cara sin recortar la malla
            if (negro) negro.transform.SetAsLastSibling();

            // Audio de caída retirado por petición del usuario. La música vive en MenuInicio.Audio.cs.
        }

        private static IEnumerator Volumen(AudioSource fuente, float objetivo, float duracion)
        {
            float inicio = fuente.volume;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, duracion))
            {
                if (!fuente) yield break;
                fuente.volume = Mathf.Lerp(inicio, objetivo, t);
                yield return null;
            }
            if (fuente) fuente.volume = objetivo;
        }

        /// <summary>Esc durante la cinemática: corta y pasa al fundido.</summary>
        private void UpdateCinematica()
        {
            if (!saliendo || saltarCinematica || prota == null) return;
            var k = Keyboard.current;
            if (k != null && k.escapeKey.wasPressedThisFrame) saltarCinematica = true;
        }
    }
}
