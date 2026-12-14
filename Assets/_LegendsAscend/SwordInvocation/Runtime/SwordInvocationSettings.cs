using UnityEngine;
namespace LegendsAscend.Presentation.SwordInvocation
{
    [CreateAssetMenu(menuName="Legends Ascend/Sword Invocation Settings")]
    public sealed class SwordInvocationSettings : ScriptableObject
    {
        // 2 = poder (invoca la espada del dragón), 1 = combate (vuelve a los puños). Decisión del usuario 12-12-2026; antes R alternaba.
        public string Binding="<Keyboard>/2";
        public string BindingCombate="<Keyboard>/1";
        public AnimationClip InvocationClip;
        [Min(0)] public float AppearanceTime=1.05f;
        [Min(0)] public float GrabTime=1.72f;
        [Min(0.01f)] public float BlendTime=0.18f;
        public Vector3 FloatOffset=new Vector3(0.08f,0.08f,0);
        public string Layer="Sword Invocation";
        public string SummonState="Sword Invocation.Summon";
        public string IdleState="Sword Invocation.Armed Idle";
        // false = original behaviour (only from a settled Idle). true = R also works running/jumping: the gesture is
        // upper-body only (layer mask), it is only interrupted by wall run/vault/roll/mantle, and while moving it
        // ends right after the grab so the run arms come back.
        public bool AllowWhileMoving=false;
        // Invocation started while moving (needs AllowWhileMoving): no raised-arm gesture; the sword materialises low in
        // the hand with the blade down/back (the run carry pose of SwordArmPoser) and is grabbed quickly.
        [Min(0)] public float MovingAppearanceTime=0.08f;
        [Min(0.05f)] public float MovingGrabTime=0.4f;
        [Tooltip("Blade direction while it appears, relative to the character root (x right, y up, z forward). Matches SwordArmPoser.RunBladeDir.")]
        public Vector3 MovingBladeDir=new Vector3(0.1f,-0.5f,-0.86f);
        [Tooltip("true = standing still also uses the low/quick summon of the run (no raised-arm gesture). Needs AllowWhileMoving.")]
        public bool LowInvocationWhenIdle=false;
        [Header("Low summon reach (presentation only)")]
        [Tooltip("Grip target from the right shoulder in arm lengths: right, up, forward. The sword appears here before the hand reaches it.")]
        public Vector3 LowGripOffset = new Vector3(0.3f, -0.82f, 0.22f);
        [Min(0.01f)] public float LowReachTime = 0.26f;
        [Min(0.05f)] public float LowToShoulderTime = 0.52f;
    }
}
