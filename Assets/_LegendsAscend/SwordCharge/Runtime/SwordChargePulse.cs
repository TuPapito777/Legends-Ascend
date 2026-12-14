using UnityEngine;

namespace LegendsAscend.SwordCharge
{
    // Presentation only. When X charges the sword: the original Vefects Easy Impact Frames burst (same prefab as the
    // sword invocation) at the blade. One reused instance outside the player (Z hides player renderers).
    // (A looping version was tried and removed at the user's request, 22-11-2026.)
    [DefaultExecutionOrder(13200), DisallowMultipleComponent]
    public sealed class SwordChargePulse : MonoBehaviour
    {
        public SwordChargeState State;
        public SwordChargeVisual Visual;
        [Tooltip("Assets/Vefects/Easy Impact Frames/VFX/Impact Frames/Particles/VFX_Impact_Frame_01.prefab")]
        public GameObject EasyImpactPrefab;

        GameObject ignition; ParticleSystem[] systems;
        public int Ignitions { get; private set; }

        void Awake()
        {
            if (!State || !Visual || !EasyImpactPrefab) { Debug.LogError("SwordChargePulse: missing references", this); enabled = false; return; }
            ignition = Instantiate(EasyImpactPrefab); ignition.name = "Easy Impact Frames / X ignition (reused)";
            systems = ignition.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in systems) { var m = ps.main; m.playOnAwake = false; m.loop = false; ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
        }

        void OnEnable() { if (State) State.Charged += OnCharged; }
        void OnDisable() { if (State) State.Charged -= OnCharged; }
        void OnDestroy() { if (ignition) Destroy(ignition); }

        void OnCharged()
        {
            Ignitions++;
            ignition.transform.position = Visual.EnergyRoot ? Visual.EnergyRoot.position : Visual.transform.position;
            foreach (var ps in systems) { ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Play(false); }
        }
    }
}
