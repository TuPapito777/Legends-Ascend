using UnityEngine;

namespace LegendsAscend.UI.Radial
{
    [CreateAssetMenu(menuName = "Legends Ascend/UI/Tema de menú radial")]
    public sealed class RadialMenuTheme : ScriptableObject
    {
        public Color panel = new Color(.025f, .022f, .032f, .97f);
        public Color selected = new Color(.65f, .025f, .055f, 1f);
        public Color edge = new Color(.36f, .30f, .34f, .8f);
        public Color accent = new Color(1f, .17f, .22f);
        public Color text = new Color(.96f, .92f, .88f);
        public Color muted = new Color(.60f, .56f, .59f);
        public Color backdrop = new Color(0, 0, 0, .32f);
        [Range(180, 420)] public float radius = 300;
        [Range(.22f, .55f)] public float holeRatio = .38f;
        [Range(1, 12)] public float gapDegrees = 4;
        [Range(0, 15)] public float roughness = 5;
        [Range(0, 24)] public float selectedOffset = 10;
        [Tooltip("Duración total de apertura, incluido el desfase entre sectores.")]
        [Range(.05f, 1)] public float animationSeconds = .6f;
        [Range(12, 32)] public int fontSize = 22;
        public Font font;

        [Header("Movimiento de la referencia")]
        [Range(0, 30)] public float wheelTilt = 18;
        [Range(0, 35)] public float sectorTilt = 24;
        [Range(1, 1.2f)] public float selectedScale = 1.08f;
        [Range(0, 30)] public float wheelParallax = 12;
        [Range(.05f, .5f)] public float selectionSmoothTime = .14f;
        [Range(0, 80)] public float openingFold = 64;
        [Range(0, .06f)] public float openingStagger = .025f;

        [Header("Tinta y destellos animados")]
        public bool animatedInk = true;
        [Range(0, 180)] public int inkParticleCount = 96;
        [Range(0, 80)] public float inkDrift = 42;
        [Range(.2f, 2)] public float inkSpeed = .75f;
        [Range(0, 1)] public float inkOpacity = .65f;
        [Range(0, 1)] public float selectionFlash = .55f;

        [Header("Sonido de apertura")]
        public AudioClip openingSound;
        [Range(0, 1)] public float openingVolume = .8f;

        public float OpeningProgress(float elapsed, int index, int count)
        {
            float duration = Mathf.Max(.05f, animationSeconds);
            float stagger = count > 1 ? Mathf.Min(Mathf.Max(0, openingStagger), duration * .5f / (count - 1)) : 0;
            float delay = Mathf.Clamp(index, 0, Mathf.Max(0, count - 1)) * stagger;
            return Mathf.Clamp01((elapsed - delay) / (duration - delay));
        }
    }
}
