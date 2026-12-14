using System;
using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Save
{
    /// <summary>
    /// Versioned save DTO (JsonUtility). Only primitives, strings and stable ids: no UnityEngine.Object references.
    /// Bump <see cref="CurrentVersion"/> and add a step to SaveSerializer.Migrate when the layout changes.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 3; // 3: exploración del atlas por mundo
        public int Version; // 0 = missing: JsonUtility keeps field initializers, so a default here would accept "{}"
        public string SavedAtUtc = "";
        public PlayerSave Player = new PlayerSave();
        public WorldSave World = new WorldSave();
        public StorySave Story = new StorySave();
        public List<QuestSave> Quests = new List<QuestSave>();

        public static SaveData NewGame() => new SaveData { Version = CurrentVersion };
    }

    [Serializable]
    public sealed class PlayerSave
    {
        public int TotalXp;
        public int ZoeTotalXp;
        public int Coins;
        public string Style = "sword";
        public List<string> Inventory = new List<string>();
        public List<string> UnlockedTechniques = new List<string>();
        public List<EquipmentSave> Equipment = new List<EquipmentSave>();
        public int FragmentsOwned;   // v2: unforged fragments. v1: whole pool (free + slotted)
        public int StonesOwned;      // v2: Magic Stones owned (free + slotted)
        public List<FragmentSlotSave> Stones = new List<FragmentSlotSave>(); // v2: stones per ability
        public List<FragmentSlotSave> Fragments = new List<FragmentSlotSave>(); // v1 only: migrated to Stones, then empty
    }

    /// <summary>Crystal and rune socketed in one weapon/style (ids, empty = none).</summary>
    [Serializable]
    public sealed class EquipmentSave
    {
        public string OwnerId = "";
        public string CrystalId = "";
        public string RuneId = "";
    }

    [Serializable]
    public sealed class FragmentSlotSave
    {
        public string AbilityId = "";
        public int Count;    // stones (v1: fragments)
        public int Resonance; // LegendsAscend.Progression.Resonance as int
    }

    [Serializable]
    public sealed class WorldSave
    {
        public string AtlasAsteria = "", AtlasHielo = "", AtlasFuego = "";
        public int Floor = 1;
        public int HighestFloorReached = 1;
        public bool GolmarDefeated;      // permanent unlock of the portal; written once
        public int GolmarVictories;      // repeat kills (farming), never re-triggers the unique unlock
        public bool HasSafePosition;
        public string SafeSceneId = "";
        public string SafePointId = "";
        public float SafeX, SafeY, SafeZ, SafeYaw;
        public List<string> CollectedPickups = new List<string>(); // one-time map pickups (fragments, caches)

        public bool IsCollected(string id) => CollectedPickups != null && CollectedPickups.Contains(id);
        /// <summary>Returns false if the id is invalid or was already collected.</summary>
        public bool MarkCollected(string id)
        {
            if (!StorySave.IsValidId(id)) return false;
            CollectedPickups ??= new List<string>();
            if (CollectedPickups.Contains(id)) return false;
            CollectedPickups.Add(id); return true;
        }

        public void SetSafePosition(string sceneId, string pointId, Vector3 position, float yaw)
        {
            HasSafePosition = true; SafeSceneId = sceneId ?? ""; SafePointId = pointId ?? "";
            SafeX = position.x; SafeY = position.y; SafeZ = position.z; SafeYaw = yaw;
        }
        public Vector3 SafePosition => new Vector3(SafeX, SafeY, SafeZ);

        /// <summary>Records a Gólmar victory; returns true only the first time (portal unlock).</summary>
        public bool RecordGolmarVictory()
        {
            GolmarVictories = Math.Max(0, GolmarVictories) + 1;
            if (GolmarDefeated) return false;
            GolmarDefeated = true; return true;
        }
    }

    public enum QuestState { NotStarted = 0, Active = 1, Completed = 2 }

    [Serializable]
    public sealed class QuestSave
    {
        public string Id = "";
        public int State;
        public int Progress;
    }

    public readonly struct StoryCheckpoint
    {
        public readonly string SceneId, CheckpointId;
        public StoryCheckpoint(string sceneId, string checkpointId) { SceneId = sceneId; CheckpointId = checkpointId; }
    }

    /// <summary>Story progress API for the chapter director. Ids are stable strings, e.g. "ch1.scene05".</summary>
    [Serializable]
    public sealed class StorySave
    {
        [SerializeField] List<string> flags = new List<string>();          // flags set to true
        [SerializeField] List<string> completedScenes = new List<string>();
        [SerializeField] string checkpointSceneId = "";
        [SerializeField] string checkpointId = "";

        public IReadOnlyList<string> CompletedScenes => completedScenes;
        public IReadOnlyList<string> Flags => flags;

        public bool GetFlag(string id) => IsValidId(id) && flags.Contains(id);
        public void SetFlag(string id, bool value)
        {
            if (!IsValidId(id)) { Debug.LogWarning($"StorySave: id de flag no válido '{id}'"); return; }
            bool has = flags.Contains(id);
            if (value && !has) flags.Add(id); else if (!value && has) flags.Remove(id);
        }

        public bool IsSceneCompleted(string id) => IsValidId(id) && completedScenes.Contains(id);
        /// <summary>Idempotent. Returns true only when the scene was not already completed.</summary>
        public bool MarkSceneCompleted(string id)
        {
            if (!IsValidId(id)) { Debug.LogWarning($"StorySave: id de escena no válido '{id}'"); return false; }
            if (completedScenes.Contains(id)) return false;
            completedScenes.Add(id); return true;
        }

        public void SetCheckpoint(string sceneId, string id)
        {
            if (!IsValidId(sceneId) || !IsValidId(id)) { Debug.LogWarning($"StorySave: checkpoint no válido '{sceneId}/{id}'"); return; }
            checkpointSceneId = sceneId; checkpointId = id;
        }
        public StoryCheckpoint? GetCheckpoint() =>
            IsValidId(checkpointSceneId) && IsValidId(checkpointId) ? new StoryCheckpoint(checkpointSceneId, checkpointId) : (StoryCheckpoint?)null;
        public void ClearCheckpoint() { checkpointSceneId = ""; checkpointId = ""; }

        /// <summary>Drops invalid and duplicate ids after loading untrusted JSON.</summary>
        internal void Sanitize()
        {
            flags = Clean(flags); completedScenes = Clean(completedScenes);
            if (!IsValidId(checkpointSceneId) || !IsValidId(checkpointId)) ClearCheckpoint();
        }

        static List<string> Clean(List<string> source)
        {
            var result = new List<string>();
            if (source == null) return result;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in source) if (IsValidId(s) && seen.Add(s)) result.Add(s);
            return result;
        }

        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 96) return false;
            foreach (char c in id)
                if (!(char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-')) return false;
            return true;
        }
    }
}
