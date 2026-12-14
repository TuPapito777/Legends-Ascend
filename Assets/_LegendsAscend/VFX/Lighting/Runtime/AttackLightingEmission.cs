using UnityEngine;

namespace LegendsAscend.Vfx.Lighting
{
    // Optional, explicit material slot. Never edits a shared material or enables shader keywords.
    public sealed class AttackLightingEmission : MonoBehaviour
    {
        public Renderer Target;
        public int MaterialIndex;
        MaterialPropertyBlock original, working;
        Color baseline;
        bool ready, applied;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        void Awake()
        {
            if (!Target) return;
            var materials = Target.sharedMaterials;
            if (MaterialIndex < 0 || MaterialIndex >= materials.Length) return;
            var material = materials[MaterialIndex];
            if (!material || !material.HasProperty(EmissionId) || !material.IsKeywordEnabled("_EMISSION")) return;
            original = new MaterialPropertyBlock(); working = new MaterialPropertyBlock();
            Target.GetPropertyBlock(original, MaterialIndex);
            baseline = original.HasColor(EmissionId) ? original.GetColor(EmissionId) : material.GetColor(EmissionId);
            ready = true;
        }
        public void Apply(Color addition)
        {
            if (!ready || !Target || !isActiveAndEnabled) return;
            if (addition.maxColorComponent <= 0) { Restore(); return; }
            Target.GetPropertyBlock(working, MaterialIndex);
            working.SetColor(EmissionId, baseline + addition);
            Target.SetPropertyBlock(working, MaterialIndex); applied = true;
        }
        public void Restore()
        { if (applied && Target) Target.SetPropertyBlock(original, MaterialIndex); applied = false; }
        void OnDisable() => Restore();
    }
}
