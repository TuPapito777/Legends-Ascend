using UnityEngine;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Vfx.ReferenceEfectos;

namespace LegendsAscend.Combat.Basics
{
    // Shared basic style, independent of the actor and of the future power unlock.
    // Ability-driven combos keep their own palette, even when reusing the same animation clips.
    public static class BasicSwordPresentation
    {
        public static readonly Color Gray = new Color(.65f, .65f, .65f, 1f);
        public static readonly Color DarkGray = new Color(.16f, .16f, .16f, 1f);
        public static bool IsBasic(string attack) => attack == "Sword.Basic1" || attack == "Sword.Basic2" || attack == "Sword.Basic3";
        public static bool IsBasic(SwordComboAttack combo) => combo && !combo.IsExternal;
        public static RefFx.TintScope Scope(SwordComboAttack combo) => IsBasic(combo) ? RefFx.Tint(Gray, DarkGray) : default;
        public static RefFx.TintScope Scope(bool basic) => basic ? RefFx.Tint(Gray, DarkGray) : default;
        public static bool IsNeutral(Color color) => Mathf.Abs(color.r-color.g)<.0001f && Mathf.Abs(color.g-color.b)<.0001f;
        public static Color Core(Color halo, Color original) => IsNeutral(halo) ? halo*1.8f : original;
        public static void GrayMaterial(Material material)
        {
            foreach (string property in new[]{"_Tint","_BaseColor","_Color","_EnergyColor","_Core","_CoreColor","_Edge"})
                if(material.HasProperty(property))material.SetColor(property,property.Contains("Core")?Gray*1.8f:Gray);
        }
    }
}
