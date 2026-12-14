using UnityEngine;

namespace LegendsAscend.VFX.CombatFX
{
    /// <summary>
    /// Pieza de prefab: al activarse (o al llamar Play) lanza un pulso de distorsión de pantalla en su posición.
    /// Referencia el shader para que entre en la build. Solo presentación: no lee ni cambia reglas de juego.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatFxWarpEmitter : MonoBehaviour
    {
        public Shader WarpShader;
        [Tooltip("Retardo desde la activación (s).")] [Min(0)] public float Delay;
        public bool PlayOnEnable = true;
        public CombatFxWarpSettings Settings = CombatFxWarpSettings.HeavyImpact;
        float due = -1f;

        void OnEnable() { if (PlayOnEnable) Play(); }

        public void Play()
        {
            if (Delay <= 0f) Fire(); else due = Time.time + Delay;
        }

        void Update()
        {
            if (due >= 0f && Time.time >= due) { due = -1f; Fire(); }
        }

        void Fire() { CombatFxScreenWarp.Play(transform.position, Settings, WarpShader); }

        void Reset() { Settings = CombatFxWarpSettings.HeavyImpact; }
    }
}
