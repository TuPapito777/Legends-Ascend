using LegendsAscend.Progression;
using LegendsAscend.Save;
using LegendsAscend.Story;
using UnityEngine;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Tras el Capítulo 1 (HISTORIA_CAPITULO_1.md §6) Ren conserva solo la espada (R) y el combo; el resto de técnicas
    /// se recupera por nivel en la torre. Niveles PROVISIONALES: C=2, Z=3, X=4, V=5, Y=6.
    /// Si el capítulo no consta como terminado (p. ej. pruebas), todo queda desbloqueado.
    /// </summary>
    public sealed class TowerTechniques : MonoBehaviour
    {
        public const int FlashLevel = 2, ThrowLevel = 3, ChargeLevel = 4, PowerSlashLevel = 5, AscensionLevel = 6;

        StoryControls controls; PlayerProgression progression; TowerHud hud;
        StoryKeys applied;

        public static TowerTechniques Attach(GameObject player, PlayerProgression progression, TowerHud hud)
        {
            var t = player.GetComponent<TowerTechniques>();
            if (!t) t = player.AddComponent<TowerTechniques>();
            t.progression = progression; t.hud = hud;
            if (!StoryFlow.IsChapter1Done(SaveService.Current)) return t;   // sin historia: todo libre
            var cam = Camera.main ? Camera.main.GetComponent<Testing.ProtagonistaOrbitCamera>() : null;
            t.controls = player.GetComponent<StoryControls>();
            if (!t.controls) t.controls = StoryControls.Create(player, cam);
            t.Refresh(false);
            if (progression) progression.LevelChanged += t.OnLevel;
            return t;
        }

        public static StoryKeys KeysFor(int level)
        {
            var k = StoryKeys.Move | StoryKeys.Sword | StoryKeys.Combo;
            if (level >= FlashLevel) k |= StoryKeys.Flash;
            if (level >= ThrowLevel) k |= StoryKeys.Throw;
            if (level >= ChargeLevel) k |= StoryKeys.Charge;
            if (level >= PowerSlashLevel) k |= StoryKeys.PowerSlash;
            if (level >= AscensionLevel) k |= StoryKeys.Ascension;
            return k;
        }

        void OnLevel(int oldLevel, int newLevel) => Refresh(true);

        void Refresh(bool announce)
        {
            if (!controls || progression == null || progression.Level == null) return;
            var now = KeysFor(progression.Level.Level);
            if (!announce) { controls.Apply(now); applied = now; return; }   // al empezar el piso (ninguna habilidad en curso)
            // Al subir de nivel NO se reaplica todo: las habilidades C/Z/V guardan y restauran el enabled de otros
            // componentes mientras se ejecutan, y reescribirlos a la vez dejaba el combo o la locomoción desactivados.
            // Solo se encienden los componentes de las técnicas nuevas.
            var gained = now & ~applied;
            applied = now;
            controls.Allow(gained);   // el vigilante de controles las cuenta como permitidas
            if ((gained & StoryKeys.Flash) != 0 && controls.Flash) controls.Flash.enabled = true;
            if ((gained & StoryKeys.Throw) != 0 && controls.Throw) controls.Throw.enabled = true;
            if ((gained & StoryKeys.Charge) != 0 && controls.Charge) controls.Charge.enabled = true;
            if ((gained & StoryKeys.PowerSlash) != 0 && controls.PowerSlash) controls.PowerSlash.enabled = true;
            if ((gained & StoryKeys.Ascension) != 0 && controls.Ascension) controls.Ascension.enabled = true;
            if (!hud) return;
            if ((gained & StoryKeys.Flash) != 0) hud.ShowMessage("¡Técnica recuperada: C — Destello!", 3f);
            if ((gained & StoryKeys.Throw) != 0) hud.ShowMessage("¡Técnica recuperada: Z — Lanzamiento!", 3f);
            if ((gained & StoryKeys.Charge) != 0) hud.ShowMessage("¡Técnica recuperada: X — Espada cargada!", 3f);
            if ((gained & StoryKeys.PowerSlash) != 0) hud.ShowMessage("¡Técnica recuperada: V — Power Slash!", 3f);
            if ((gained & StoryKeys.Ascension) != 0) hud.ShowMessage("¡Ascenso Dorado despierta: Y!", 3f);
        }

        void OnDestroy() { if (progression) progression.LevelChanged -= OnLevel; }
    }
}
