using UnityEngine;

namespace TrashTD.Data
{
    /// <summary>The tabs of the Lore dossier in Reclaimers' Intel, in the order they are shown.</summary>
    public enum LoreCategory
    {
        World,      // The setting: the old world, the Blight (and its R-Ø7 classification system), the world in ruins
        Factions,   // NERC, the remnant groups, the Tiny Reclaimers program
        Zone,       // An act's zone (built from ActData, not from LoreEntryData)
        Sites       // A stage's location (built from StageData, not from LoreEntryData)
    }

    /// <summary>A lore file drawn as a NERC reference sheet instead of (or under) plain text.</summary>
    public enum LoreGuideStyle
    {
        None,
        RatingScale,        // a rating table: a severity gauge, one row per grade (badge, name, description, meter)
        ClassificationCode  // the combined R-Ø7 code taken apart, and a card per scale (the file's subtopics)
    }

    /// <summary>One grade of a rating table, e.g. C-3 / Severe / "Extensive contamination...".</summary>
    [System.Serializable]
    public class LoreGuideRow
    {
        public string code;
        public string name;
        [TextArea(2, 4)]
        public string description;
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

        [Tooltip("Optional: the file id of the main topic this file is a subtopic of (e.g. FAC-02). It is listed under that " +
                 "file, indented, in that file's tab; subtopics of one topic are listed by their own order.")]
        public string parentFileId;

        [Header("Text")]
        [TextArea(8, 30)]
        public string body;

        [Tooltip("Optional picture at the top of the file, in a frame sized to it. Empty: no picture.")]
        public Sprite image;

        [Header("Reference sheet (optional)")]
        [Tooltip("Draws the file as a NERC reference sheet under its text: a rating table, or the R-Ø7 code taken apart.")]
        public LoreGuideStyle guideStyle = LoreGuideStyle.None;

        [Tooltip("Rating table column headings, separated by |, e.g. GRADE|CLASSIFICATION|DESCRIPTION.")]
        public string guideColumns;

        [Tooltip("Rating table rows, lowest grade first. Each row's colour comes from its place on the scale.")]
        public LoreGuideRow[] guideRows;

        [Tooltip("Callout boxes under the sheet. A line '## HEADING' starts a box (without one, the notes are one box headed NOTE); " +
                 "blank lines separate paragraphs; lines starting with '- ' are bullets; codes such as C-3 are coloured.")]
        [TextArea(3, 12)]
        public string guideNotes;

        [Header("Unlock")]
        public LoreUnlock unlock = LoreUnlock.AlwaysOpen;

        [Tooltip("With Reach Stage: the stage id that opens this file (e.g. STAGE_03).")]
        public string unlockStageId;

        /// <summary>The stage that opens this file, or null when it is always open.</summary>
        public string RequiredStageId =>
            unlock == LoreUnlock.ReachStage && !string.IsNullOrWhiteSpace(unlockStageId) ? unlockStageId.Trim() : null;
    }
}
