using UnityEngine;

namespace TrashTD.Data
{
    /// <summary>The tabs of the Lore dossier in Reclaimers' Intel, in the order they are shown.</summary>
    public enum LoreCategory
    {
        World,      // The setting: the old world, the Blight, the world in ruins
        Factions,   // NERC, the remnant groups, the Tiny Reclaimers program
        Zone,       // An act's zone (built from ActData, not from LoreEntryData)
        Sites       // A stage's location (built from StageData, not from LoreEntryData)
    }

    /// <summary>When a lore file can be read.</summary>
    public enum LoreUnlock
    {
        AlwaysOpen,
        ReachStage  // the first time a run of unlockStageId starts
    }

    /// <summary>
    /// One file of the Lore dossier in Reclaimers' Intel, written by the team (Create > TRASH TD > Lore Entry, in
    /// Resources/Lore). The Zone and Sites files are built from the act and stage assets instead (LoreCatalog), so their
    /// text lives in one place. The body supports Unity rich text (&lt;color&gt;, &lt;b&gt;); blank lines separate paragraphs.
    /// </summary>
    [CreateAssetMenu(fileName = "LORE_", menuName = "TRASH TD/Lore Entry")]
    public class LoreEntryData : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Shown as FILE <id> above the title, e.g. WLD-01. Leave empty for an automatic id.")]
        public string fileId;

        [Tooltip("The file's title, e.g. THE BLIGHT.")]
        public string title;

        [Tooltip("The tab it is listed under.")]
        public LoreCategory category = LoreCategory.World;

        [Tooltip("Optional line under the title, e.g. a designation or subtitle.")]
        public string tagLine;

        [Tooltip("Files of the same tab are listed by this number, lowest first.")]
        public int order;

        [Header("Text")]
        [TextArea(8, 30)]
        public string body;

        [Tooltip("Optional picture at the top of the file. Empty shows NO VISUAL RECORD.")]
        public Sprite image;

        [Header("Unlock")]
        public LoreUnlock unlock = LoreUnlock.AlwaysOpen;

        [Tooltip("With Reach Stage: the stage id that opens this file (e.g. STAGE_03).")]
        public string unlockStageId;

        /// <summary>The stage that opens this file, or null when it is always open.</summary>
        public string RequiredStageId =>
            unlock == LoreUnlock.ReachStage && !string.IsNullOrWhiteSpace(unlockStageId) ? unlockStageId.Trim() : null;
    }
}
