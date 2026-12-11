using TrashTD.Data;
using TrashTD.Development;
using TrashTD.Systems;

namespace TrashTD.Core.GameLoop
{
    /// <summary>
    /// Which stages the player has reached (kept in the JSON save, see SaveSystem). The Lore dossier in Reclaimers' Intel
    /// opens a file that needs a stage once the player has started a run of that stage.
    /// - Only real, numbered stages are recorded: not the sandbox and not the tutorial.
    /// - A stage also counts as reached when it has a clear on any difficulty or a saved run (Save &amp; Exit), so saves from
    ///   before this list existed open the files their player has already earned.
    /// Dev mode counts every stage as reached. Erasing the save (PlayerProgress.ResetAll) forgets the list with it.
    /// </summary>
    public static class LoreProgress
    {
        /// <summary>Called when a stage run starts (StageBootstrapper). Saves only when the stage is new.</summary>
        public static void RecordStageReached(string stageId)
        {
            if (StageProgress.GetStageNumber(stageId) <= 0) return; // sandbox, tutorial, unnumbered test stages

            SaveData save = SaveSystem.Data;
            if (save.reachedStageIds == null) save.reachedStageIds = new System.Collections.Generic.List<string>();
            if (save.reachedStageIds.Contains(stageId)) return;

            save.reachedStageIds.Add(stageId);
            SaveSystem.Save();
        }

        /// <summary>True once the player has started this stage, cleared it, or saved a run of it (always true in dev mode).</summary>
        public static bool IsStageReached(string stageId)
        {
            if (string.IsNullOrEmpty(stageId)) return false;
            if (DevMode.IsEnabled) return true;
            return IsStageReachedInSave(SaveSystem.Data, stageId);
        }

        /// <summary>The save's own answer, without dev mode (tests use it with a save of their own).</summary>
        public static bool IsStageReachedInSave(SaveData save, string stageId)
        {
            if (save == null || string.IsNullOrEmpty(stageId)) return false;
            if (save.reachedStageIds != null && save.reachedStageIds.Contains(stageId)) return true;

            for (int difficulty = 0; difficulty < 3; difficulty++)
            {
                if (save.GetStars(stageId, difficulty) > 0) return true;
                if (save.FindRun(stageId, difficulty) != null) return true;
            }
            return false;
        }

        /// <summary>Forgets the reached stages (clears and saved runs still count).</summary>
        public static void ResetAll()
        {
            SaveSystem.Data.reachedStageIds?.Clear();
            SaveSystem.Save();
        }
    }
}
