using System;
using System.Collections.Generic;
using UnityEngine;
using TrashTD.Data;

namespace TrashTD.Core.GameLoop
{
    /// <summary>One file of the Lore dossier, whatever asset it came from.</summary>
    public sealed class LoreFile
    {
        public string FileId;
        public string Title;
        public string Tag;
        public string Body;
        /// <summary>A still picture (the zone map, an entry's image); for a site, the fallback when the stage has no artwork.</summary>
        public Sprite Image;
        /// <summary>A site's stage: the Intel draws it as the game does (<see cref="StageArtLayout.GetPicture"/>).</summary>
        public StageData Stage;
        public LoreCategory Category;
        public int Order;
        /// <summary>The stage that opens this file, or null when it is always open.</summary>
        public string RequiredStageId;
        /// <summary>A site's R-Ø7 classification (from its stage); null for files that have none.</summary>
        public R07Classification Classification;

        /// <summary>How the file is drawn under its text (a rating table, the R-Ø7 code taken apart), or None.</summary>
        public LoreGuideStyle GuideStyle;
        /// <summary>The rating table's column headings.</summary>
        public string[] GuideColumns = new string[0];
        /// <summary>The rating table's grades, lowest first.</summary>
        public readonly List<LoreGuideRow> GuideRows = new List<LoreGuideRow>();
        /// <summary>The callout boxes under the sheet (see <see cref="LoreEntryData.guideNotes"/>).</summary>
        public string GuideNotes = string.Empty;

        /// <summary>The main topic's file id when this file is a subtopic (as written on the asset; see <see cref="Parent"/>).</summary>
        public string ParentId;
        /// <summary>The main topic this file is listed under, or null for a main topic. Set by <see cref="LoreCatalog.Build"/>.</summary>
        public LoreFile Parent;
        /// <summary>The subtopics listed under this file, in order. Set by <see cref="LoreCatalog.Build"/>.</summary>
        public readonly List<LoreFile> Children = new List<LoreFile>();

        public bool IsAlwaysOpen => string.IsNullOrEmpty(RequiredStageId);
        public bool IsSubtopic => Parent != null;
        /// <summary>0 for a main topic, 1 for its subtopics, 2 for theirs.</summary>
        public int Depth => Parent == null ? 0 : Parent.Depth + 1;
    }

    /// <summary>
    /// The files of the Lore dossier in Reclaimers' Intel, from three places, so no text is stored twice:
    /// - ZONE: one file per act that is not a placeholder (ActData zone name, lore and tag, its stage map as the picture).
    ///   Act 1's is always open; a later act's opens when its first stage is reached.
    /// - SITES: one file per real numbered stage that is not "coming soon" (StageData map name and short description, its
    ///   stage drawn as in play, minus weather and units, as the picture), opened when that stage is reached. A site is a
    ///   subtopic of its act's zone file (team 2026-12-11: ZONE and SITES are one tab, each zone with its sites under it);
    ///   a site whose act has no zone file stays a main topic of its own (still Sites, shown at the end of the ZONE tab).
    /// - WORLD / FACTIONS (or any tab): the team's LoreEntryData assets in Resources/Lore, each with its own unlock setting.
    /// Files are listed by tab (LoreCategory order), then by order, then by file id. A file whose parentFileId names another
    /// file is a subtopic: it is listed right under that main topic (by its own order) and in the main topic's tab.
    /// </summary>
    public static class LoreCatalog
    {
        public const string ResourcesFolder = "Lore";
        private const string StagesFolder = "Stages";

        /// <summary>All files from the project's assets (acts, stages, Resources/Lore).</summary>
        public static List<LoreFile> LoadAll()
        {
            return Build(ActCatalog.All, Resources.LoadAll<StageData>(StagesFolder), Resources.LoadAll<LoreEntryData>(ResourcesFolder));
        }

        /// <summary>Builds the sorted file list from the given assets (null lists count as empty).</summary>
        public static List<LoreFile> Build(IEnumerable<ActData> acts, IEnumerable<StageData> stages, IEnumerable<LoreEntryData> entries)
        {
            var files = new List<LoreFile>();
            var zoneActs = new List<ActData>(); // the acts that have a zone file, so their stages' sites go under it

            if (acts != null)
            {
                foreach (ActData act in acts)
                {
                    if (act == null || act.IsComingSoon || string.IsNullOrWhiteSpace(act.zoneLore)) continue;
                    zoneActs.Add(act);
                    files.Add(new LoreFile
                    {
                        FileId = ZoneId(act),
                        Title = string.IsNullOrWhiteSpace(act.zoneName) ? act.DisplayName : act.zoneName.Trim(),
                        Tag = CleanTag(act.loreTag),
                        Body = act.zoneLore.Trim(),
                        Image = act.stageMapSprite != null ? act.stageMapSprite : act.actNumber == 1 ? LoadAct1Map() : null,
                        Category = LoreCategory.Zone,
                        Order = act.actNumber,
                        RequiredStageId = act.actNumber <= 1 || act.FirstStage == null ? null : act.FirstStage.stageId
                    });
                }
            }

            if (stages != null)
            {
                foreach (StageData stage in stages)
                {
                    if (!IsSite(stage)) continue;
                    int number = StageProgress.GetStageNumber(stage.stageId);
                    files.Add(new LoreFile
                    {
                        FileId = "ST-" + number.ToString("00"),
                        Title = string.IsNullOrWhiteSpace(stage.mapName) ? stage.stageId : stage.mapName.Trim(),
                        Tag = ActCatalog.FormatStageLabel(stage.stageId),
                        Body = string.IsNullOrWhiteSpace(stage.shortDescription) ? string.Empty : stage.shortDescription.Trim(),
                        Image = stage.mapVisualSprite != null ? stage.mapVisualSprite : stage.loadingScreenMapSprite,
                        Stage = stage,
                        Classification = stage.classification,
                        Category = LoreCategory.Sites,
                        Order = number,
                        RequiredStageId = stage.stageId,
                        ParentId = ZoneIdOf(stage, zoneActs)
                    });
                }
            }

            if (entries != null)
            {
                int automaticId = 0;
                foreach (LoreEntryData entry in entries)
                {
                    if (entry == null) continue;
                    automaticId++;
                    var file = new LoreFile
                    {
                        FileId = string.IsNullOrWhiteSpace(entry.fileId) ? "LR-" + automaticId.ToString("00") : entry.fileId.Trim(),
                        Title = string.IsNullOrWhiteSpace(entry.title) ? entry.name : entry.title.Trim(),
                        Tag = string.IsNullOrWhiteSpace(entry.tagLine) ? string.Empty : entry.tagLine.Trim(),
                        Body = string.IsNullOrWhiteSpace(entry.body) ? string.Empty : entry.body.Trim(),
                        Image = entry.image,
                        Category = entry.category,
                        Order = entry.order,
                        RequiredStageId = entry.RequiredStageId,
                        ParentId = string.IsNullOrWhiteSpace(entry.parentFileId) ? null : entry.parentFileId.Trim(),
                        GuideStyle = entry.guideStyle,
                        GuideColumns = string.IsNullOrWhiteSpace(entry.guideColumns) ? new string[0] : System.Array.ConvertAll(entry.guideColumns.Split('|'), column => column.Trim()),
                        GuideNotes = string.IsNullOrWhiteSpace(entry.guideNotes) ? string.Empty : entry.guideNotes.Trim()
                    };
                    if (entry.guideRows != null)
                    {
                        foreach (LoreGuideRow row in entry.guideRows)
                            if (row != null && !string.IsNullOrWhiteSpace(row.code)) file.GuideRows.Add(row);
                    }
                    files.Add(file);
                }
            }

            files.Sort(Compare);
            return NestSubtopics(files);
        }

        /// <summary>
        /// Links each subtopic to its main topic and lists it right after that topic (and the topic's earlier subtopics), in the
        /// topic's tab. A parent id that names no file, the file itself, or one of its own subtopics leaves it a main topic.
        /// </summary>
        private static List<LoreFile> NestSubtopics(List<LoreFile> sorted)
        {
            var byId = new Dictionary<string, LoreFile>(StringComparer.OrdinalIgnoreCase);
            foreach (LoreFile file in sorted)
            {
                if (!string.IsNullOrEmpty(file.FileId) && !byId.ContainsKey(file.FileId)) byId[file.FileId] = file;
            }

            foreach (LoreFile file in sorted)
            {
                if (string.IsNullOrEmpty(file.ParentId) || !byId.TryGetValue(file.ParentId, out LoreFile parent)) continue;
                if (IsSelfOrBelow(parent, file)) continue;
                file.Parent = parent;
                parent.Children.Add(file); // already in order: the list is sorted
            }

            var nested = new List<LoreFile>(sorted.Count);
            foreach (LoreFile file in sorted)
            {
                if (file.Parent == null) AddWithSubtopics(file, file.Category, nested);
            }
            return nested;
        }

        private static bool IsSelfOrBelow(LoreFile candidate, LoreFile file)
        {
            for (LoreFile walk = candidate; walk != null; walk = walk.Parent)
            {
                if (walk == file) return true;
            }
            return false;
        }

        private static void AddWithSubtopics(LoreFile file, LoreCategory category, List<LoreFile> into)
        {
            file.Category = category;
            into.Add(file);
            foreach (LoreFile child in file.Children) AddWithSubtopics(child, category, into);
        }

        /// <summary>The zone file id ("ZN-01") of the act listing this stage, or null when no act with a zone file lists it.</summary>
        private static string ZoneIdOf(StageData stage, List<ActData> zoneActs)
        {
            foreach (ActData act in zoneActs)
            {
                if (act.GetPosition(stage.stageId) > 0) return ZoneId(act);
            }
            return null;
        }

        private static string ZoneId(ActData act) => "ZN-" + act.actNumber.ToString("00");

        /// <summary>A real stage of the campaign: numbered (not the sandbox or tutorial) and not a coming-soon placeholder.</summary>
        public static bool IsSite(StageData stage)
        {
            return stage != null && !stage.comingSoon && StageProgress.GetStageNumber(stage.stageId) > 0;
        }

        /// <summary>Open from the start, or its stage has been reached (dev mode opens everything).</summary>
        public static bool IsUnlocked(LoreFile file)
        {
            return file != null && (file.IsAlwaysOpen || LoreProgress.IsStageReached(file.RequiredStageId));
        }

        /// <summary>What a locked file asks for, e.g. "REACH STAGE 03 TO DECLASSIFY".</summary>
        public static string GetUnlockHint(LoreFile file)
        {
            if (file == null || file.IsAlwaysOpen) return string.Empty;
            return "REACH " + ActCatalog.FormatStageLabel(file.RequiredStageId) + " TO DECLASSIFY";
        }

        /// <summary>The tab's label in the dossier.</summary>
        public static string GetCategoryLabel(LoreCategory category)
        {
            return category.ToString().ToUpperInvariant();
        }

        private static int Compare(LoreFile a, LoreFile b)
        {
            int result = ((int)a.Category).CompareTo((int)b.Category);
            if (result != 0) return result;
            result = a.Order.CompareTo(b.Order);
            return result != 0 ? result : string.Compare(a.FileId, b.FileId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The act's lore tag without symbols the pixel font has no glyph for (the "◆" in front of Act 1's would draw as an
        /// empty box), and without the spaces left around it.
        /// </summary>
        public static string CleanTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return string.Empty;
            return tag.Replace("◆", string.Empty).Trim();
        }

        private static Sprite LoadAct1Map()
        {
            Sprite sprite = Resources.Load<Sprite>(ActCatalog.Act1MapResourceName);
            if (sprite != null) return sprite;
            Sprite[] all = Resources.LoadAll<Sprite>(ActCatalog.Act1MapResourceName);
            return all != null && all.Length > 0 ? all[0] : null;
        }
    }
}
