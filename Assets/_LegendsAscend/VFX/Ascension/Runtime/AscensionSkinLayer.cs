using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Ascension
{
    // Golden appearance + glowing tattoos + energy lighting on the character through a skinned overlay shell.
    // The shell shares the body's mesh and bones; the body renderer, its material, mesh and rig are never edited.
    public sealed class AscensionSkinLayer : AscensionLayer
    {
        readonly Material skin; readonly Texture tattooMask;
        SkinnedMeshRenderer shell;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), TattooMask = Shader.PropertyToID("_TattooMask"),
            Silhouette = Shader.PropertyToID("_Silhouette"), EnergyLight = Shader.PropertyToID("_EnergyLight"), EnergyLightIntensity = Shader.PropertyToID("_EnergyLightIntensity"),
            Reveal = Shader.PropertyToID("_Reveal"), BodyMinY = Shader.PropertyToID("_BodyMinY"), BodyHeight = Shader.PropertyToID("_BodyHeight"),
            TattooStrength = Shader.PropertyToID("_TattooStrength"), TattooGold = Shader.PropertyToID("_TattooGold"),
            GoldRimIntensity = Shader.PropertyToID("_GoldRimIntensity"), GoldRimId = Shader.PropertyToID("_GoldRim"), TattooColor = Shader.PropertyToID("_TattooColor"), TattooCharge = Shader.PropertyToID("_TattooChargeColor");
        Texture baseMap;

        public AscensionSkinLayer(Material skin, Texture tattooMask) { this.skin = skin; this.tattooMask = tattooMask; }

        protected override void Build()
        {
            var src = C.Body; if (!src || !src.sharedMesh || !skin) return;
            var go = new GameObject("Ascension golden skin shell"); go.transform.SetParent(src.transform, false);
            shell = go.AddComponent<SkinnedMeshRenderer>();
            shell.sharedMesh = src.sharedMesh; shell.bones = src.bones; shell.rootBone = src.rootBone; shell.localBounds = src.localBounds;
            var mats = new Material[src.sharedMesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = skin;
            shell.sharedMaterials = mats; shell.shadowCastingMode = ShadowCastingMode.Off; shell.receiveShadows = false;
            shell.updateWhenOffscreen = false; shell.enabled = false;
            var m = src.sharedMaterial;
            if (m) baseMap = m.HasProperty(BaseMap) ? m.GetTexture(BaseMap) : m.mainTexture;
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            if (!shell) return;
            var p = C.Profile; var src = C.Body;
            bool on = src && src.enabled && src.gameObject.activeInHierarchy;
            shell.enabled = on; if (!on) return;
            for (int j = 0; j < src.sharedMesh.blendShapeCount; j++) shell.SetBlendShapeWeight(j, src.GetBlendShapeWeight(j));
            var b = src.bounds;
            Block.Clear();
            if (baseMap) Block.SetTexture(BaseMap, baseMap);
            if (tattooMask) Block.SetTexture(TattooMask, tattooMask);
            Block.SetFloat(Silhouette, Mathf.Clamp01(f.Silhouette));
            Block.SetColor(EnergyLight, Color.Lerp(p.ChargeMid, p.GoldMid, f.Gold));
            Block.SetFloat(EnergyLightIntensity, f.Impact > 0 ? 0 : Mathf.Clamp(f.AuraPower * 0.45f + C.StrikeEnergy * 0.6f, 0, 3) * (f.Persistent ? 0.4f : 1f));
            Block.SetFloat(Reveal, f.Impact > 0 ? 0 : f.Reveal);
            Block.SetFloat(BodyMinY, b.min.y); Block.SetFloat(BodyHeight, Mathf.Max(0.1f, b.size.y));
            Block.SetFloat(TattooStrength, f.Impact > 0 ? 0 : f.Tattoo * p.TattooIntensity);
            Block.SetFloat(TattooGold, f.SkinGold);
            Block.SetColor(TattooCharge, p.ChargeCore * 1.2f); Block.SetColor(TattooColor, p.TattooAscended);
            Block.SetFloat(GoldRimIntensity, f.Impact > 0 ? 0 : f.Reveal * (f.Persistent ? p.PersistentRimGlow : 1.0f));
            Block.SetColor(GoldRimId, Color.Lerp(p.GoldMid, p.PersistentGlowColor, f.Reveal));
            shell.SetPropertyBlock(Block);
        }

        public override void Clear() { if (shell) shell.enabled = false; }
        public override void Dispose() { if (shell) Object.Destroy(shell.gameObject); }
    }
}
