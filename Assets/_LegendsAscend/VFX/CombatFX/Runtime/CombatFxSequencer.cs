using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.VFX.CombatFX
{
    [DisallowMultipleComponent]
    public sealed class CombatFxSequencer : MonoBehaviour
    {
        public CombatFxCue[] Cues;
        public Transform ImpactPoint;
        public bool AutoPlay;
        public int AutoSequence = 1;
        int current;
        float start;
        int next;

        static readonly float[][] Times = {
            new float[] { 0f, .08f, .18f },
            new float[] { 0f, .08f, .2f, .35f, .58f },
            new float[] { 0f, .1f, .15f, .28f, .45f },
            new float[] { 0f, .12f, .25f },
            new float[] { 0f, .18f, .35f, .62f },
            new float[] { 0f, .1f, .28f, .52f },
            new float[] { 0f, .1f, .38f },
            new float[] { 0f, .22f, .72f, .97f, 1.15f },
            new float[] { 0f, .12f, .35f, .52f }
        };
        static readonly int[][] Indices = {
            new int[] { 0, 1, 10 },
            new int[] { 7, 6, 1, 2, 11 },
            new int[] { 0, 3, 4, 11, 13 },
            new int[] { 5, 10, 13 },
            new int[] { 8, 1, 10, 13 },
            new int[] { 2, 9, 13, 11 },
            new int[] { 8, 1, 12 },
            new int[] { 9, 0, 4, 11, 13 },
            new int[] { 11, 1, 13, 12 }
        };

        void Start() { if (AutoPlay) Trigger(AutoSequence); }
        public void Trigger(int number)
        {
            if (number < 1 || number > 9) return;
            current = number; start = Time.time; next = 0;
        }
        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Trigger(1);
                if (keyboard.digit2Key.wasPressedThisFrame) Trigger(2);
                if (keyboard.digit3Key.wasPressedThisFrame) Trigger(3);
                if (keyboard.digit4Key.wasPressedThisFrame) Trigger(4);
                if (keyboard.digit5Key.wasPressedThisFrame) Trigger(5);
                if (keyboard.digit6Key.wasPressedThisFrame) Trigger(6);
                if (keyboard.digit7Key.wasPressedThisFrame) Trigger(7);
                if (keyboard.digit8Key.wasPressedThisFrame) Trigger(8);
                if (keyboard.digit9Key.wasPressedThisFrame) Trigger(9);
            }
            if (current == 0) return;
            int sequence = current - 1;
            while (next < Times[sequence].Length && Time.time - start >= Times[sequence][next])
            {
                int index = Indices[sequence][next++];
                if (Cues != null && index < Cues.Length && Cues[index])
                {
                    if (ImpactPoint) Cues[index].transform.position = ImpactPoint.position;
                    Cues[index].Play();
                }
            }
            if (next >= Times[sequence].Length) current = 0;
        }
    }
}
