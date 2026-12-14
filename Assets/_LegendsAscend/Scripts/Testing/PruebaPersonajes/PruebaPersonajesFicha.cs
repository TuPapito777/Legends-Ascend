using System;
using TMPro;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LegendsAscend.Testing.PruebaPersonajes
{
    /// <summary>
    /// Un hueco de la fila: modelo original y mejorado, su lista de animaciones y el cartel. Reproduce los clips con
    /// Playables (sin controlador ni Root Motion), así no toca ningún Animator Controller del juego.
    /// </summary>
    public sealed class PruebaPersonajesFicha : MonoBehaviour
    {
        [Serializable]
        public struct Animacion { public string Nombre; public AnimationClip Clip; }

        public GameObject Original, Mejorado;
        public Animacion[] Animaciones = Array.Empty<Animacion>();
        public TextMeshPro Cartel;
        [TextArea] public string Titulo, DetalleOriginal, DetalleMejorado;

        PlayableGraph graph;
        AnimationClipPlayable playable;
        AnimationClip clip;
        double reinicioEn;

        public void Mostrar(bool mejorado, int indice)
        {
            var activo = mejorado && Mejorado ? Mejorado : Original;
            if (Original) Original.SetActive(activo == Original);
            if (Mejorado) Mejorado.SetActive(activo == Mejorado);
            Detener();
            clip = null;
            var nombre = "reposo";
            var animator = activo ? activo.GetComponentInChildren<Animator>(true) : null;
            if (animator && Animaciones.Length > 0)
            {
                var a = Animaciones[((indice % Animaciones.Length) + Animaciones.Length) % Animaciones.Length];
                nombre = a.Nombre;
                clip = a.Clip;
                if (clip)
                {
                    animator.applyRootMotion = false;
                    animator.runtimeAnimatorController = null;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    playable = AnimationPlayableUtilities.PlayClip(animator, clip, out graph);
                    playable.SetApplyFootIK(false);
                    reinicioEn = 0;
                }
            }
            if (Cartel)
                Cartel.text = $"<b>{Titulo}</b>\n<size=70%>{(activo == Mejorado ? DetalleMejorado : DetalleOriginal)}</size>\n<size=70%><color=#FFD36B>{nombre}</color></size>";
        }

        void Update()
        {
            if (!graph.IsValid() || !clip) return;
            var largo = Mathf.Max(0.05f, clip.length);
            if (playable.GetTime() < largo) return;
            if (clip.isLooping) { playable.SetTime(playable.GetTime() % largo); return; }
            // clips de un solo golpe: se quedan un momento en la última pose y vuelven a empezar
            if (reinicioEn <= 0) reinicioEn = Time.time + 0.8;
            if (Time.time >= reinicioEn) { playable.SetTime(0); reinicioEn = 0; }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (Cartel && cam) Cartel.transform.rotation = Quaternion.LookRotation(Cartel.transform.position - cam.transform.position);
        }

        void Detener() { if (graph.IsValid()) graph.Destroy(); }
        void OnDisable() => Detener();
    }
}
