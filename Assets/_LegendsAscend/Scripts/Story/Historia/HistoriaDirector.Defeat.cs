using System.Collections;
using LegendsAscend.Input;
using LegendsAscend.Menu;
using LegendsAscend.Progression;
using LegendsAscend.UI.Radial;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Story
{
    public sealed partial class HistoriaDirector
    {
        public static bool Defeated => Instance && Instance.defeatActive;
        bool defeatActive;
        float priorTime;
        PlayerInputReader[] pausedReaders;
        Canvas defeatCanvas;
        RadialMenuView defeatView;
        RadialMenuTheme defeatTheme;
        int choice;

        internal bool OfferRespawn(PlayerRespawn owner)
        {
            // La caída narrativa en Hielo y las bajas individuales del duelo no pasan por aquí.
            if (owner != respawn || duel || !isActiveAndEnabled || Awakening || busy || finalBattle) return false;
            // Con un compañero vivo el relevo se resuelve tras terminar la notificación de muerte.
            if(Mission==4 && together && health.Companion && health.Companion.IsAlive)return true;
            if (!defeatActive) StartCoroutine(RetryPlayer(owner));
            return true;
        }

        IEnumerator RetryPlayer(PlayerRespawn owner)
        {
            yield return AwaitRetry("Vuelve al último punto seguro");
            if (choice == 2) yield break;
            if (owner && owner == respawn)
            {
                owner.RespawnNow();
                if (Mission == 5 && Phase == "fuego.defensa") ResetDefense();
                ApplyKeys();
            }
            CloseDefeat();
        }

        IEnumerator AwaitRetry(string detail)
        {
            defeatActive = true;
            priorTime = Time.timeScale;
            Time.timeScale = 0;
            pausedReaders = FindObjectsByType<PlayerInputReader>(FindObjectsInactive.Exclude);
            foreach (var reader in pausedReaders) reader.SetModalUi(true);
            UiKit.ShowCursor(true);
            if (!defeatCanvas)
            {
                defeatCanvas = UiKit.Canvas("Derrota", 31900);
                defeatCanvas.transform.SetParent(transform, false);
                var root = UiKit.Stretch(defeatCanvas.transform, "Derrota_Tinta");
                root.gameObject.SetActive(false);
                defeatView = root.gameObject.AddComponent<RadialMenuView>();
                defeatView.theme = defeatTheme = Instantiate(Resources.Load<RadialMenuTheme>("Atlas/TintaMapa"));
                defeatTheme.backdrop = new Color(.008f,.005f,.008f,.94f);
                defeatTheme.radius = 272;
                defeatTheme.fontSize = 26;
                defeatView.hideClose = true;
                defeatView.title = "DERROTA";
                defeatView.subtitle = "LEGENDS ASCEND";
                var retry = new RadialMenuOption { id="retry", label="REINTENTAR" };
                retry.onSelected.AddListener(() => choice = 1);
                defeatView.options.Add(retry);
                var reload = new RadialMenuOption { id="reload", label="RECARGAR NIVEL",
                    description="Desde el último guardado" };
                reload.onSelected.AddListener(() => choice = 2);
                defeatView.options.Add(reload);
            }
            choice = 0;
            defeatView.options[0].description = detail;
            defeatView.options[1].available = Save.SaveService.SaveExists;
            defeatView.Open();
            while (choice == 0)
            {
                if (!Cursor.visible || Cursor.lockState != CursorLockMode.None) UiKit.ShowCursor(true);
                yield return null;
            }
            bool reloadLevel = choice == 2;
            yield return defeatView.FoldOut();
            if (reloadLevel)
            {
                Save.SaveService.Load();
                yield return SceneManager.LoadSceneAsync(gameObject.scene.name);
            }
        }

        void CloseDefeat()
        {
            if (!defeatActive) return;
            if (defeatView) defeatView.gameObject.SetActive(false);
            defeatActive = false;
            Time.timeScale = priorTime > 0 ? priorTime : 1f;
            foreach (var reader in pausedReaders) if (reader) reader.SetModalUi(false);
            pausedReaders = null;
            UiKit.ShowCursor(false);
        }
    }
}
