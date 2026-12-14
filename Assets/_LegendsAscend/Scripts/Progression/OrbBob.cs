using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>Presentation only: makes a pickup float and spin so it reads as collectible.</summary>
    public sealed class OrbBob : MonoBehaviour
    {
        public float Amplitude = 0.15f, Frequency = 1.6f, SpinDegrees = 90f;
        Vector3 origin; float phase;
        void Start() { origin = transform.position; phase = Random.value * 6.28f; }
        void Update()
        {
            transform.position = origin + Vector3.up * (Mathf.Sin(Time.time * Frequency + phase) * Amplitude);
            transform.Rotate(0f, SpinDegrees * Time.deltaTime, 0f, Space.World);
        }
    }
}
