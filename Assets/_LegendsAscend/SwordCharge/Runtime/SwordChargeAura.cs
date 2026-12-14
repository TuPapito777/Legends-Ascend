using LegendsAscend.Combat.Powers.Dragon;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;

namespace LegendsAscend.SwordCharge
{
    // Las llamas se mueven con la hoja. Las manchas del tajo se disuelven en el mundo.
    internal sealed class SwordChargeAura
    {
        readonly Transform blade;
        readonly float length, width;
        readonly AscensionBodyAuraProfile profile;
        readonly ParticleSystem fire, ink, streak, flecks;
        DragonBasicCombo dragon;
        readonly SwordComboAttack sword;
        readonly SwordThrow.SwordThrowAbility thrown;
        readonly SwordFlash.SwordFlashAbility flash;
        readonly SkillV.SkillVAbility finale;
        readonly System.Random random = new System.Random(7349);
        Vector3 previousBase, previousTip;
        float flameBudget, inkBudget, travel;
        bool tracking;

        public SwordChargeAura(SwordChargeVisual owner, AscensionBodyAuraProfile profile, float length)
        {
            this.profile = profile;
            this.length = length;
            width = owner.HalfWidth;
            blade = owner.EnergyRoot;
            sword = owner.GetComponent<SwordComboAttack>();
            thrown = owner.GetComponent<SwordThrow.SwordThrowAbility>();
            flash = owner.GetComponent<SwordFlash.SwordFlashAbility>();
            finale = owner.GetComponent<SkillV.SkillVAbility>();
            fire = AscensionBodyAura.CreatePlume(blade, blade, "X · Fuego violeta", profile.FlameMaterial, 36, .13f, 0);
            ink = AscensionBodyAura.CreatePlume(blade, blade, "X · Manchas", profile.SmokeMaterial, 24, .1f, .7f);
            streak = AscensionBodyAura.CreatePlume(blade, null, "X · Filo del arco", profile.TongueMaterial, 48, .09f, 0);
            flecks = AscensionBodyAura.CreatePlume(blade, null, "X · Tinta del arco", profile.SmokeMaterial, 72, .12f, .7f);
            AscensionBodyAura.ConfigurePlumes(fire, streak, ink);
            AscensionBodyAura.ConfigurePlumes(null, null, flecks);
        }

        public void Visible(bool value)
        {
            // El combo Dragón se instala tras cargar la escena, después de Awake.
            if (value && !dragon && sword) dragon = sword.GetComponent<DragonBasicCombo>();
            tracking = false;
            travel = 0;
            flameBudget = value ? 7 : 0;
            inkBudget = value ? 4 : 0;
            Reset(fire, value);
            Reset(ink, value);
            Reset(streak, value);
            Reset(flecks, value);
        }

        static void Reset(ParticleSystem system, bool show)
        {
            if (!system) return;
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (show) system.Play(false);
        }

        bool Cutting => (dragon && dragon.IsAttacking) || (sword && sword.IsAttacking)
            || (flash && flash.State != SwordFlash.SwordFlashAbility.Phase.Ready)
            || (finale && finale.IsActive)
            || (thrown && thrown.State != SwordThrow.SwordThrowAbility.ZState.Equipped);

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        void Emit(ParticleSystem ps, Vector3 pos, Vector3 velocity, float size, float life, Color tint)
        {
            if (!ps) return;
            ps.Emit(new ParticleSystem.EmitParams {
                position = pos, velocity = velocity, startLifetime = life,
                startSize = size, startColor = tint, rotation = Range(-55, 55)
            }, 1);
        }

        void Coat(bool dark)
        {
            float t = Range(.1f, .96f);
            float angle = Range(0, Mathf.PI * 2);
            var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            float span = width * (.55f + .45f * Mathf.Sin(t * Mathf.PI));
            var pos = Vector3.up * (length * t) + radial * span * Range(.26f, .64f);
            var velocity = Vector3.up * length * Range(.22f, .7f) + radial * Range(.09f, .36f);
            Emit(dark ? ink : fire, pos, velocity, span * Range(1.15f, 2.1f),
                dark ? Range(.28f, .48f) : Range(.2f, .35f), dark ? Color.white : profile.FlameTint);
        }

        public void Tick(float dt, float strength)
        {
            if (dt <= 0f) return;
            float budget = Mathf.Min(dt, .065f) * Mathf.Min(strength, 1.5f);
            flameBudget += 74f * budget;
            inkBudget += 43f * budget;
            while (flameBudget >= 1) { flameBudget--; Coat(false); }
            while (inkBudget >= 1) { inkBudget--; Coat(true); }

            Vector3 from = blade.position, tip = blade.TransformPoint(Vector3.up * length);
            bool cutting = Cutting;
            if (tracking && cutting)
            {
                float distance = Vector3.Distance(previousTip, tip);
                // Muestrear por distancia y no unir posiciones discontinuas tras teletransporte.
                if (distance > dt * 1.6f && distance < 2.5f)
                {
                    travel += distance / .065f;
                    int count = Mathf.Min((int)travel, 16);
                    travel -= Mathf.Floor(travel);
                    for (int i = 0; i < count; i++)
                    {
                        float u = (i + Range(.1f, .9f)) / count;
                        Vector3 a = Vector3.Lerp(previousBase, from, u);
                        Vector3 b = Vector3.Lerp(previousTip, tip, u);
                        var pos = Vector3.Lerp(a, b, Range(.32f, 1f));
                        var drift = (b - a) * Range(.12f, .74f) + Vector3.up * Range(-.35f, .58f);
                        Emit(flecks, pos, drift, width * Range(.75f, 2.25f), Range(.2f, .39f), Color.white);
                        Emit(streak, b, drift, width * Range(.7f, 1.55f), Range(.13f, .24f), profile.FlameTint);
                    }
                }
            }
            if (!cutting) travel = 0;
            tracking = cutting;
            previousBase = from;
            previousTip = tip;
        }
    }
}
