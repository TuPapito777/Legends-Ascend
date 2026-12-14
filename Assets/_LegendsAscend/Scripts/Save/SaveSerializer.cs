using System;
using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Save
{
    /// <summary>JSON <-> SaveData with version checks and sanitising of untrusted values. No file access.</summary>
    public static class SaveSerializer
    {
        public static string ToJson(SaveData data, bool pretty = true)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            data.Version = SaveData.CurrentVersion;
            return JsonUtility.ToJson(data, pretty);
        }

        /// <summary>Returns null (with <paramref name="error"/>) for empty/corrupt JSON or a newer, unknown version.</summary>
        public static SaveData FromJson(string json, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(json)) { error = "archivo vacío"; return null; }
            SaveData data;
            try { data = JsonUtility.FromJson<SaveData>(json); }
            catch (Exception e) { error = "JSON no válido: " + e.Message; return null; }
            if (data == null) { error = "JSON no válido"; return null; }
            if (data.Version <= 0) { error = "falta la versión"; return null; }
            if (data.Version > SaveData.CurrentVersion) { error = $"versión {data.Version} más nueva que la soportada ({SaveData.CurrentVersion})"; return null; }
            Migrate(data);
            Sanitize(data);
            return data;
        }

        static void Migrate(SaveData data)
        {
            if (data.Version == 1) { MigrateV1ToV2(data.Player); data.Version = 2; }
            if (data.Version == 2 && data.World != null)
                data.World.AtlasAsteria = data.World.AtlasHielo = data.World.AtlasFuego = "";
            data.Version = SaveData.CurrentVersion;
        }

        /// <summary>
        /// v1 had no forge: each slotted fragment becomes one Magic Stone in the same ability (same bonus), and the
        /// fragments that were free stay as unforged fragments.
        /// </summary>
        static void MigrateV1ToV2(PlayerSave p)
        {
            if (p == null) return;
            int pool = Math.Max(0, Math.Min(p.FragmentsOwned, 999)), stones = 0;
            var moved = new List<FragmentSlotSave>();
            if (p.Fragments != null)
                foreach (var f in p.Fragments)
                {
                    if (f == null) continue;
                    int n = Math.Min(Math.Max(0, Math.Min(f.Count, 6)), pool - stones);
                    if (n <= 0) continue;
                    moved.Add(new FragmentSlotSave { AbilityId = f.AbilityId, Count = n, Resonance = f.Resonance });
                    stones += n;
                }
            p.Stones = moved;
            p.StonesOwned = stones;
            p.FragmentsOwned = pool - stones;
            p.Fragments = new List<FragmentSlotSave>();
        }

        static void Sanitize(SaveData d)
        {
            d.SavedAtUtc ??= "";
            d.Player ??= new PlayerSave();
            d.World ??= new WorldSave();
            d.Story ??= new StorySave();
            d.Quests ??= new List<QuestSave>();

            var p = d.Player;
            p.TotalXp = Math.Max(0, p.TotalXp);
            p.ZoeTotalXp = Math.Max(0, p.ZoeTotalXp);
            p.Coins = Math.Max(0, p.Coins);
            if (!StorySave.IsValidId(p.Style)) p.Style = "sword";
            p.Inventory = CleanIds(p.Inventory, allowDuplicates: true);
            p.UnlockedTechniques = CleanIds(p.UnlockedTechniques, allowDuplicates: false);
            p.FragmentsOwned = Math.Max(0, Math.Min(p.FragmentsOwned, 999));
            p.StonesOwned = Math.Max(0, Math.Min(p.StonesOwned, 999));
            var equip = new List<EquipmentSave>(); var owners = new HashSet<string>(StringComparer.Ordinal);
            if (p.Equipment != null)
                foreach (var e in p.Equipment)
                {
                    if (e == null || !StorySave.IsValidId(e.OwnerId) || !owners.Add(e.OwnerId)) continue;
                    if (!StorySave.IsValidId(e.CrystalId)) e.CrystalId = "";
                    if (!StorySave.IsValidId(e.RuneId)) e.RuneId = "";
                    equip.Add(e);
                }
            p.Equipment = equip;
            var stones = new List<FragmentSlotSave>(); var abilities = new HashSet<string>(StringComparer.Ordinal);
            if (p.Stones != null)
                foreach (var f in p.Stones)
                    if (f != null && f.Count > 0 && StorySave.IsValidId(f.AbilityId) && abilities.Add(f.AbilityId)) stones.Add(f);
            p.Stones = stones; // slot limits and owned-pool limits are enforced by StoneFragmentLoadout.Restore
            p.Fragments = new List<FragmentSlotSave>(); // v1 field, already migrated

            var w = d.World;
            w.Floor = Math.Max(1, Math.Min(w.Floor, 100));
            w.HighestFloorReached = Math.Max(w.Floor, Math.Min(w.HighestFloorReached, 100));
            w.GolmarVictories = Math.Max(w.GolmarDefeated ? 1 : 0, w.GolmarVictories);
            if (w.GolmarVictories > 0) w.GolmarDefeated = true;
            if (w.HasSafePosition && (!Finite(w.SafeX) || !Finite(w.SafeY) || !Finite(w.SafeZ) || !StorySave.IsValidId(w.SafeSceneId)))
                w.HasSafePosition = false;
            if (!Finite(w.SafeYaw)) w.SafeYaw = 0;
            w.SafeSceneId ??= ""; w.SafePointId ??= "";
            w.CollectedPickups = CleanIds(w.CollectedPickups, allowDuplicates: false);

            d.Story.Sanitize();

            var quests = new List<QuestSave>(); var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var q in d.Quests)
            {
                if (q == null || !StorySave.IsValidId(q.Id) || !ids.Add(q.Id)) continue;
                q.State = Math.Max(0, Math.Min(q.State, (int)QuestState.Completed));
                q.Progress = Math.Max(0, q.Progress);
                quests.Add(q);
            }
            d.Quests = quests;
        }

        static List<string> CleanIds(List<string> source, bool allowDuplicates)
        {
            var result = new List<string>();
            if (source == null) return result;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in source)
                if (StorySave.IsValidId(s) && (allowDuplicates || seen.Add(s))) result.Add(s);
            return result;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
