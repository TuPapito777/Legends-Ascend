using UnityEngine;

namespace LegendsAscend.Presentation
{
    // Para emisores individuales que ya están cerca del máximo de AudioSource.volume.
    // Conserva el volumen del jugador y los fundidos del emisor.
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class GananciaAudio : MonoBehaviour
    {
        const float Gain = 1.8f; // +5,1 dB
        const float Knee = .65f;
        const float Margin = .30f;

        public static void Aplicar(AudioSource source)
        {
            if (!source.TryGetComponent<GananciaAudio>(out _))
                source.gameObject.AddComponent<GananciaAudio>();
        }

        // Hilo de audio. Misma ganancia en ambos canales para conservar la imagen estéreo.
        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i=0; i<data.Length; i+=channels)
            {
                float peak = 0;
                for (int j=0; j<channels; j++)
                    peak = System.Math.Max(peak,System.Math.Abs(data[i+j]));
                float excess = peak*Gain-Knee;
                float scale = excess <= 0 ? Gain : (Knee+Margin*excess/(Margin+excess))/peak;
                for (int j=0; j<channels; j++) data[i+j] *= scale;
            }
        }
    }
}
