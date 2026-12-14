using LegendsAscend.Save;

namespace LegendsAscend.Story
{
    /// <summary>Reglas puras; IDs estables en el DTO versionado del proyecto.</summary>
    public static class HistoriaProgress
    {
        public static readonly string[] Missions = { "hist.m1_despertar", "hist.m2_escolta", "hist.m3_portal", "hist.m4_hielo", "hist.m5_zoe", "hist.m6_fuego" };
        public static int Mission(StorySave save)
        {
            if (save.GetFlag("hist.m6_fuego")) return Missions.Length;
            if (save.GetFlag("hist.done")) return 5; // Partida anterior al Acto 4.
            for (int i = 0; i < Missions.Length; i++) if (!save.GetFlag(Missions[i])) return i;
            return Missions.Length;
        }
        public static bool FinalReady(StorySave save, bool nearPortal) =>
            save.GetFlag("hist.team.done") && save.GetFlag("hist.zoe.found") &&
            nearPortal && (save.GetFlag("hist.zoe.waiting") || save.GetFlag("hist.zoe.sent")) && !save.GetFlag("hist.m4_hielo");
        public static bool IceObjective(StorySave save, int caveId) =>
            caveId == 3 ? !save.GetFlag("hist.team.done") :
            caveId == 5 && !save.GetFlag("hist.zoe.found");
    }
}
