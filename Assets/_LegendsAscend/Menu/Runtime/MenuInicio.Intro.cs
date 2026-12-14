using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Intro de la pantalla de inicio (12-12-2026, petición del usuario). Antes de que salgan el menú, el título y los
    /// ajustes, Ren camina despacio unos 5 s por la cima hasta su pose de reposo. La cámara lo ve venir de frente y bajo, y
    /// mientras camina lo rodea sin cortes (costado, detrás y subiendo) hasta el sitio de siempre (detrás de él, mirando el valle). Después aparecen el
    /// logotipo, poco a poco y en el centro, y luego la rueda y la barrita de ajustes. Una tecla o un clic adelanta la
    /// intro. Tiempos y distancias provisionales.
    /// </summary>
    public sealed partial class MenuInicio
    {
        [Header("Intro (valores provisionales)")]
        [Tooltip("Caminar de Mixamo retargeteado al rig de Ren (ArtSource/Animation/Caminar_12-12), en el sitio.")]
        public AnimationClip caminar;
        [Tooltip("Logotipo LEGENDS ASCEND sin fondo.")]
        public Sprite titulo;
        [Min(0.5f)] public float duracionPaseo = 5f;
        [Tooltip("Avance de Ren (m/s), medido en el clip para que los pies no patinen.")]
        public float velocidadPaseo = 1.02f;
        [Tooltip("Tiempo final del paseo en que frena y pasa a la pose de reposo (s).")]
        public float frenada = 0.9f;
        [Tooltip("Ancho del logotipo en píxeles de referencia (1920×1080).")]
        public float anchoTitulo = 860f;
        [Tooltip("Altura del centro del logotipo respecto al centro de la pantalla (píxeles de referencia).")]
        public float alturaTitulo = 385f;

        private bool enIntro;
        private bool saltarIntro;
        private CanvasGroup grupoTitulo;
        private RectTransform rectTitulo;
        private Image brilloTitulo;

        private void ConstruirTitulo()
        {
            if (!titulo) return;
            var raiz = new GameObject("Titulo", typeof(RectTransform), typeof(CanvasGroup));
            rectTitulo = (RectTransform)raiz.transform;
            rectTitulo.SetParent(canvas.transform, false);
            rectTitulo.anchorMin = rectTitulo.anchorMax = rectTitulo.pivot = new Vector2(0.5f, 0.5f);
            rectTitulo.sizeDelta = new Vector2(anchoTitulo, anchoTitulo * titulo.rect.height / titulo.rect.width);
            rectTitulo.anchoredPosition = new Vector2(0f, alturaTitulo);
            grupoTitulo = raiz.GetComponent<CanvasGroup>();
            grupoTitulo.alpha = 0f; grupoTitulo.interactable = false; grupoTitulo.blocksRaycasts = false;

            // Copia detrás, más grande y clara: un resplandor que se apaga mientras el logotipo se asienta.
            brilloTitulo = ImagenTitulo(rectTitulo, "Brillo");
            brilloTitulo.color = new Color(1f, 0.55f, 0.5f, 0f);
            ImagenTitulo(rectTitulo, "Logotipo");
            raiz.transform.SetSiblingIndex(0);   // debajo de la rueda, de la ventana y del fundido
        }

        private Image ImagenTitulo(Transform padre, string nombre)
        {
            var go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(padre, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = titulo; img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }

        private IEnumerator Intro()
        {
            enIntro = true;
            var ajustes = GetComponent<MenuAjustes>();
            if (ajustes) ajustes.Opacidad = 0f;
            if (grupoMenu) grupoMenu.gameObject.SetActive(false);   // la rueda se abre (con su animación) al final
            if (negro) { negro.color = Color.black; negro.transform.SetAsLastSibling(); }
            yield return EsperarRecuerdos();   // en negro: preparar los recuerdos de la caída no se nota

            var raiz = protagonista ? protagonista.transform.root : null;
            if (raiz && camara && caminar)
            {
                var final = raiz.position;
                var adelanteP = Vector3.ProjectOnPlane(raiz.forward, Vector3.up).normalized;
                var derecha = Vector3.Cross(Vector3.up, adelanteP);
                // Distancia recorrida: velocidad constante y frenada lineal al final.
                float recorrido = velocidadPaseo * (duracionPaseo - frenada * 0.5f);
                var inicio = final - adelanteP * recorrido;
                float total = duracionPaseo + 0.45f;

                var offFinal = posicionBase - final;
                // Recorrido de la cámara alrededor de Ren (relativo a él): de frente a tres cuartos y bajo, viéndolo
                // venir; de costado; por detrás y subiendo; y su sitio de siempre. Curva suave por todos los puntos.
                var claves = new[]
                {
                    adelanteP * 2.3f - derecha * 1.3f + Vector3.up * 0.4f,
                    -derecha * 2.6f + adelanteP * 0.35f + Vector3.up * 0.55f,
                    -derecha * 1.9f - adelanteP * 1.7f + Vector3.up * 1.35f,
                    offFinal,
                };
                Reproducir(caminar, 0f);
                bool enReposo = false;
                float t = 0f;
                while (t < total && !saltarIntro)
                {
                    t += Time.deltaTime;
                    // Avance: constante y, en la frenada, la velocidad baja a cero.
                    float avance = t < duracionPaseo - frenada
                        ? velocidadPaseo * t
                        : recorrido - velocidadPaseo * Mathf.Pow(Mathf.Max(0f, duracionPaseo - t), 2f) / (2f * frenada);
                    raiz.position = inicio + adelanteP * Mathf.Min(avance, recorrido);
                    if (!enReposo && t >= duracionPaseo - frenada) { enReposo = true; Reproducir(reposo, frenada + 0.2f); }

                    if (negro) negro.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, t / 1.1f));

                    // Cámara: un solo movimiento continuo por las claves; la mirada pasa de Ren al valle al final.
                    float u = Mathf.SmoothStep(0f, 1f, t / total);
                    float sMira = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(total * 0.62f, total, t));
                    float sVaiven = Mathf.InverseLerp(total * 0.7f, total, t);
                    var pos = raiz.position + Curva(claves, u) + Vaiven(Time.time) * sVaiven;
                    camara.transform.position = pos;
                    var haciaRen = Quaternion.LookRotation(raiz.position + Vector3.up * 1.0f - pos, Vector3.up);
                    var haciaValle = Quaternion.LookRotation(mira - pos, Vector3.up);
                    camara.transform.rotation = Quaternion.Slerp(haciaRen, haciaValle, sMira);
                    yield return null;
                }
                raiz.position = final;
                if (!enReposo) Reproducir(reposo, 0.25f);
            }
            else if (reposo) Reproducir(reposo, 0f);
            if (negro) negro.color = Color.clear;
            enIntro = false;   // LateUpdate retoma la cámara en el mismo punto: sin salto

            // Título: aparece poco a poco y se asienta; después, la rueda y los ajustes.
            float duracionTitulo = saltarIntro ? 0.5f : 1.8f;
            bool menuFuera = false;
            for (float a = 0f; a < 1f; a += Time.deltaTime / duracionTitulo)
            {
                float e = Mathf.SmoothStep(0f, 1f, a);
                if (grupoTitulo)
                {
                    grupoTitulo.alpha = e;
                    rectTitulo.localScale = Vector3.one * Mathf.Lerp(1.07f, 1f, 1f - (1f - a) * (1f - a));
                    if (brilloTitulo)
                    {
                        brilloTitulo.color = new Color(1f, 0.55f, 0.5f, Mathf.Sin(a * Mathf.PI) * 0.55f);
                        brilloTitulo.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.02f, 1.12f, a);
                    }
                }
                if (!menuFuera && a > 0.55f) { menuFuera = true; MostrarMenu(); }
                if (ajustes && menuFuera) ajustes.Opacidad = Mathf.InverseLerp(0.55f, 1f, a);
                yield return null;
            }
            if (grupoTitulo) { grupoTitulo.alpha = 1f; rectTitulo.localScale = Vector3.one; }
            if (brilloTitulo) brilloTitulo.color = Color.clear;
            if (!menuFuera) MostrarMenu();
            if (ajustes) ajustes.Opacidad = 1f;
        }

        private void MostrarMenu()
        {
            if (!grupoMenu || saliendo) return;
            grupoMenu.alpha = 1f;
            grupoMenu.gameObject.SetActive(true);   // la rueda hace su propia animación de apertura
        }

        /// <summary>Una tecla o un clic adelantan la intro.</summary>
        private void UpdateIntro()
        {
            if (!enIntro || saltarIntro) return;
            var k = Keyboard.current; var m = Mouse.current;
            if ((k != null && k.anyKey.wasPressedThisFrame) || (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)))
                saltarIntro = true;
        }

        /// <summary>Catmull-Rom por todas las claves (u de 0 a 1), con los extremos repetidos.</summary>
        private static Vector3 Curva(Vector3[] k, float u)
        {
            int n = k.Length - 1;
            float x = Mathf.Clamp01(u) * n;
            int i = Mathf.Min((int)x, n - 1);
            float f = x - i;
            var p0 = k[Mathf.Max(i - 1, 0)]; var p1 = k[i]; var p2 = k[i + 1]; var p3 = k[Mathf.Min(i + 2, n)];
            return 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f);
        }

        private Vector3 Vaiven(float t) =>
            new Vector3(Mathf.Sin(t * 0.13f) * vaiven, Mathf.Sin(t * 0.21f + 1f) * vaiven * 0.45f, Mathf.Sin(t * 0.09f) * vaiven * 0.6f);
    }
}
