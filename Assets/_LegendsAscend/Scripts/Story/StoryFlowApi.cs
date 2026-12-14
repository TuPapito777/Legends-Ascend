using LegendsAscend.Save;
using LegendsAscend.Tower;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Entry points between the menu, the story and the tower. Story ids use the "ch1." prefix.
    /// New game: Chapter 1 (Asteria) → Floor 1 (prologue skipped). Continue: resumes the chapter checkpoint or the tower floor.
    /// </summary>
    public static class StoryFlow
    {
        public const string PrologueScene = "Story_Prologo";
        public const string ChapterScene = "Story_Capitulo1";
        /// <summary>New game starts directly in Asteria (Chapter 1); the prologue scene stays in the build but is skipped (user request 27-11-2026).</summary>
        public const string FirstScene = ChapterScene;

        public const string FlagPrologueSeen = "ch1.flag.prologueSeen";
        public const string FlagChapterDone = "ch1.done";
        public const string CheckpointScene = "ch1";

        /// <summary>Test scene of the saga finale (Floor 100). Never writes the save.</summary>
        public const string FinaleScene = "Story_Final";

        /// <summary>Loads the finale test from the beginning (for a menu or debug entry).</summary>
        public static void PlayFinaleTest()
        {
            FinaleDirector.ResumeStep = 0;
            SceneManager.LoadScene(FinaleScene);
        }

        public static bool IsChapter1Done(SaveData save) => save != null && save.Story.GetFlag(FlagChapterDone);

        /// <summary>Scene "Continue" should load for this save.</summary>
        public static string ContinueScene(SaveData save)
        {
            if (IsChapter1Done(save)) return FloorSession.FloorScene;
            return ChapterScene; // the prologue is skipped (27-11-2026)
        }

        /// <summary>Loads the scene for Continue (sets FloorSession.Floor from the save when going to the tower).</summary>
        public static void Continue()
        {
            var save = SaveService.Current;
            string scene = ContinueScene(save);
            if (scene == FloorSession.FloorScene) FloorSession.Floor = UnityEngine.Mathf.Max(1, save.World.Floor);
            SceneManager.LoadScene(scene);
        }

        public static void NewGame()
        {
            SaveService.NewGame();
            SaveService.Save();
            SceneManager.LoadScene(FirstScene);
        }

        /// <summary>Marks the chapter complete (once), saves and enters Floor 1.</summary>
        public static void FinishChapter1()
        {
            var save = SaveService.Current;
            save.Story.SetFlag(FlagChapterDone, true);
            save.Story.MarkSceneCompleted("ch1.scene12");
            save.Story.ClearCheckpoint();
            save.World.Floor = 1;
            SaveService.Save();
            FloorSession.Floor = 1;
            SceneManager.LoadScene(FloorSession.FloorScene);
        }
    }
}

