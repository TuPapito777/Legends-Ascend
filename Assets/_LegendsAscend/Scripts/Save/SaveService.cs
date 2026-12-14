using System;
using System.IO;
using UnityEngine;

namespace LegendsAscend.Save
{
    /// <summary>
    /// Single save slot on disk (persistentDataPath/Saves/slot0.json).
    /// <see cref="Current"/> is loaded before the first scene loads, so it is valid in any Awake/Start.
    /// Systems that own runtime state subscribe to <see cref="Saving"/> to copy it into Current right before writing,
    /// and read Current (or listen to <see cref="Loaded"/>) to apply it. The file is written atomically
    /// (temp file + replace, previous file kept as .bak) so a crash never leaves a half-written save.
    /// </summary>
    public static class SaveService
    {
        public const string FileName = "slot0.json";
        static SaveData current;
        static string directoryOverride;

        public static SaveData Current { get { EnsureLoaded(); return current; } }
        public static bool HasLoaded => current != null;
        /// <summary>True when Current came from an existing file (Continue), false for a new game.</summary>
        public static bool LoadedFromDisk { get; private set; }
        public static string LastError { get; private set; }

        /// <summary>Raised after Current is replaced (Load, NewGame). Subscribers apply the data.</summary>
        public static event Action<SaveData> Loaded;
        /// <summary>Raised before writing: owners copy their runtime state into the data.</summary>
        public static event Action<SaveData> Saving;
        public static event Action<SaveData> Saved;

        public static string Directory => directoryOverride ?? Path.Combine(Application.persistentDataPath, "Saves");
        public static string FilePath => Path.Combine(Directory, FileName);
        public static bool SaveExists => File.Exists(FilePath) || File.Exists(FilePath + ".bak");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {   // Enter Play Mode without domain reload keeps statics: start clean every session.
            current = null; LoadedFromDisk = false; LastError = null; Loaded = null; Saving = null; Saved = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadBeforeFirstScene() => EnsureLoaded();

        static void EnsureLoaded() { if (current == null) Load(); }

        /// <summary>Loads the slot (falls back to .bak, then to a new game). Always leaves Current valid.</summary>
        public static SaveData Load()
        {
            LastError = null;
            var data = TryRead(FilePath, out string error);
            if (data == null && File.Exists(FilePath + ".bak"))
            {
                var bak = TryRead(FilePath + ".bak", out string bakError);
                if (bak != null) { data = bak; Debug.LogWarning($"SaveService: guardado principal ilegible ({error}); se usa la copia .bak"); }
                else error = (error ?? "") + " / bak: " + bakError;
            }
            LoadedFromDisk = data != null;
            if (data == null)
            {
                if (error != null && File.Exists(FilePath)) { LastError = error; Debug.LogError($"SaveService: no se pudo cargar {FilePath}: {error}. Se empieza partida nueva sin sobrescribir hasta el próximo guardado."); }
                data = SaveData.NewGame();
            }
            current = data;
            Loaded?.Invoke(current);
            return current;
        }

        /// <summary>Starts a fresh game in memory. The file on disk is only replaced on the next Save().</summary>
        public static SaveData NewGame()
        {
            current = SaveData.NewGame(); LoadedFromDisk = false; LastError = null;
            Loaded?.Invoke(current);
            return current;
        }

        public static bool Save()
        {
            EnsureLoaded();
            // Every participant must copy its state; if one fails, writing would store a partial snapshot, so abort
            // and keep the previous file intact.
            if (Saving != null)
                foreach (Action<SaveData> participant in Saving.GetInvocationList())
                {
                    try { participant(current); }
                    catch (Exception e)
                    {
                        LastError = "fallo de " + participant.Method.DeclaringType?.Name + ": " + e.Message;
                        Debug.LogException(e);
                        Debug.LogError("SaveService: guardado cancelado; se conserva el archivo anterior.");
                        return false;
                    }
                }
            current.SavedAtUtc = DateTime.UtcNow.ToString("o");
            try
            {
                WriteAtomic(FilePath, SaveSerializer.ToJson(current));
                LastError = null;
                Saved?.Invoke(current);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogError($"SaveService: no se pudo guardar en {FilePath}: {e.Message}");
                return false;
            }
        }

        static SaveData TryRead(string path, out string error)
        {
            error = null;
            if (!File.Exists(path)) return null;
            try { return SaveSerializer.FromJson(File.ReadAllText(path), out error); }
            catch (Exception e) { error = e.Message; return null; }
        }

        internal static void WriteAtomic(string path, string contents)
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, contents);
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true);
            else File.Move(tmp, path);
        }

        /// <summary>Tests only: redirect the slot directory (null restores the default) and forget the loaded data.</summary>
        public static void SetDirectoryForTests(string directory)
        {
            directoryOverride = directory; current = null; LoadedFromDisk = false; LastError = null;
        }
    }
}
