using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using TrashTD.Development;
using TrashTD.Systems;

namespace TrashTD.Tests
{
    /// <summary>
    /// The Lore dossier of Reclaimers' Intel: which stages count as reached (LoreProgress), how the files are built and
    /// ordered from acts, stages and LoreEntryData (LoreCatalog), when a file is locked, and the project's own lore assets.
    /// Dev mode opens everything, so these tests switch it off (and give it back), and they write to a temporary save.
    /// </summary>
    public class LoreTests
    {
        private string folder;
        private bool devModeBefore;
        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "trashtd_lore_test_" + System.Guid.NewGuid().ToString("N"));
            SaveSystem.UseSavePath(Path.Combine(folder, "save.json"));

            devModeBefore = EditorPrefs.GetBool(DevMode.EditorPrefKey, true);
            EditorPrefs.SetBool(DevMode.EditorPrefKey, false);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object obj in created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            created.Clear();

            EditorPrefs.SetBool(DevMode.EditorPrefKey, devModeBefore);
            SaveSystem.UseSavePath(null);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        // ── Reached stages ──

        [Test]
        public void StartingAStage_MarksItReached_AndSavesIt()
        {
            Assert.IsFalse(LoreProgress.IsStageReached("STAGE_03"));

            LoreProgress.RecordStageReached("STAGE_03");

            Assert.IsTrue(LoreProgress.IsStageReached("STAGE_03"));
            Assert.IsFalse(LoreProgress.IsStageReached("STAGE_04"));
            SaveSystem.UseSavePath(Path.Combine(folder, "save.json")); // read the file again, like a relaunch
            Assert.IsTrue(LoreProgress.IsStageReached("STAGE_03"), "the reached stage is kept in the save file");
        }

        [Test]
        public void SandboxAndTutorial_AreNeverRecorded()
        {
            LoreProgress.RecordStageReached("SANDBOX");
            LoreProgress.RecordStageReached(TutorialDirector.TutorialStageId);
            LoreProgress.RecordStageReached(null);

            Assert.IsEmpty(SaveSystem.Data.reachedStageIds);
        }

        [Test]
        public void RecordingTwice_StoresTheStageOnce()
        {
            LoreProgress.RecordStageReached("STAGE_02");
            LoreProgress.RecordStageReached("STAGE_02");

            Assert.AreEqual(1, SaveSystem.Data.reachedStageIds.Count);
        }

        [Test]
        public void AClearedStage_CountsAsReached_ForSavesFromBeforeTheList()
        {
            StageProgress.RecordClear("STAGE_02", StageDifficulty.Hard, 1);

            Assert.IsTrue(LoreProgress.IsStageReached("STAGE_02"));
            Assert.IsEmpty(SaveSystem.Data.reachedStageIds, "nothing new is written: the clear is the proof");
        }

        [Test]
        public void ASavedRun_CountsAsReached()
        {
            SaveSystem.Data.SetRun(new StageSnapshot { stageId = "STAGE_05", difficulty = (int)StageDifficulty.Normal });

            Assert.IsTrue(LoreProgress.IsStageReached("STAGE_05"));
        }

        [Test]
        public void DevMode_ReachesEveryStage()
        {
            EditorPrefs.SetBool(DevMode.EditorPrefKey, true);

            Assert.IsTrue(LoreProgress.IsStageReached("STAGE_06"));
        }

        [Test]
        public void ResettingProgress_ForgetsReachedStages()
        {
            LoreProgress.RecordStageReached("STAGE_01");

            PlayerProgress.ResetAll();

            Assert.IsFalse(LoreProgress.IsStageReached("STAGE_01"));
        }

        // ── Building the files ──

        [Test]
        public void Build_MakesAZoneFile_PerRealAct_AndASiteFile_PerRealStage()
        {
            ActData act = MakeAct(1, "Test Zone", "Zone text.", "◆ TEST TAG");
            ActData placeholder = MakeAct(2, "Later Zone", "Later text.", string.Empty);
            placeholder.stages = new[] { new ActStageEntry { stage = MakeStage("STAGE_07", "Soon", "x", comingSoon: true) } };
            StageData stage = MakeStage("STAGE_03", "Railyard", "A yard.");
            StageData sandbox = MakeStage("SANDBOX", "Sandbox", "dev");
            StageData tutorial = MakeStage(TutorialDirector.TutorialStageId, "Orientation", "training");

            List<LoreFile> files = LoreCatalog.Build(new[] { act, placeholder }, new[] { stage, sandbox, tutorial }, null);

            Assert.AreEqual(2, files.Count, "one zone (the placeholder act is left out) and one site (no sandbox, tutorial)");
            LoreFile zone = files[0];
            Assert.AreEqual(LoreCategory.Zone, zone.Category);
            Assert.AreEqual("Test Zone", zone.Title);
            Assert.AreEqual("TEST TAG", zone.Tag, "the font has no glyph for the diamond, so it is dropped");
            Assert.AreEqual("Zone text.", zone.Body);
            Assert.IsTrue(zone.IsAlwaysOpen, "Act 1's zone is open from the start");

            LoreFile site = files[1];
            Assert.AreEqual(LoreCategory.Sites, site.Category);
            Assert.AreEqual("ST-03", site.FileId);
            Assert.AreEqual("Railyard", site.Title);
            Assert.AreEqual("A yard.", site.Body);
            Assert.AreEqual("STAGE_03", site.RequiredStageId, "a site opens when its stage is reached");
        }

        [Test]
        public void Build_UsesEachEntrysUnlockSetting()
        {
            LoreEntryData open = MakeEntry("WLD-01", "Open", LoreCategory.World, 1);
            LoreEntryData gated = MakeEntry("FAC-01", "Gated", LoreCategory.Factions, 1);
            gated.unlock = LoreUnlock.ReachStage;
            gated.unlockStageId = " STAGE_02 ";
            LoreEntryData gatedWithoutStage = MakeEntry("FAC-02", "No stage", LoreCategory.Factions, 2);
            gatedWithoutStage.unlock = LoreUnlock.ReachStage;

            List<LoreFile> files = LoreCatalog.Build(null, null, new[] { open, gated, gatedWithoutStage });

            Assert.IsTrue(files[0].IsAlwaysOpen);
            Assert.AreEqual("STAGE_02", files[1].RequiredStageId, "the stage id is trimmed");
            Assert.IsTrue(files[2].IsAlwaysOpen, "Reach Stage with no stage set can't lock a file forever");
        }

        [Test]
        public void Build_SortsByTab_ThenOrder_ThenFileId()
        {
            LoreEntryData factionB = MakeEntry("FAC-02", "B", LoreCategory.Factions, 2);
            LoreEntryData worldLate = MakeEntry("WLD-09", "Late", LoreCategory.World, 9);
            LoreEntryData factionA = MakeEntry("FAC-01", "A", LoreCategory.Factions, 1);
            LoreEntryData worldEarly = MakeEntry("WLD-01", "Early", LoreCategory.World, 1);
            StageData stage = MakeStage("STAGE_01", "Site", "s");

            List<LoreFile> files = LoreCatalog.Build(null, new[] { stage }, new[] { factionB, worldLate, factionA, worldEarly });

            CollectionAssert.AreEqual(new[] { "WLD-01", "WLD-09", "FAC-01", "FAC-02", "ST-01" }, files.ConvertAll(f => f.FileId));
        }

        [Test]
        public void Build_GivesAnEntryWithoutAnIdAnAutomaticOne()
        {
            LoreEntryData entry = MakeEntry(string.Empty, "Untitled", LoreCategory.World, 0);

            List<LoreFile> files = LoreCatalog.Build(null, null, new[] { entry });

            StringAssert.StartsWith("LR-", files[0].FileId);
        }

        [Test]
        public void ASiteFile_IsLocked_UntilItsStageIsReached()
        {
            LoreFile site = LoreCatalog.Build(null, new[] { MakeStage("STAGE_04", "Plant", "p") }, null)[0];

            Assert.IsFalse(LoreCatalog.IsUnlocked(site));
            StringAssert.Contains("TO DECLASSIFY", LoreCatalog.GetUnlockHint(site));

            LoreProgress.RecordStageReached("STAGE_04");

            Assert.IsTrue(LoreCatalog.IsUnlocked(site));
        }

        // ── The project's own lore ──

        [Test]
        public void ProjectLoreEntries_HaveTextAndUniqueIds()
        {
            LoreEntryData[] entries = Resources.LoadAll<LoreEntryData>(LoreCatalog.ResourcesFolder);
            Assert.IsNotEmpty(entries, "the team's lore lives in Resources/Lore");

            var ids = new HashSet<string>();
            foreach (LoreEntryData entry in entries)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.title), entry.name + " has no title");
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.body), entry.name + " has no text");
                Assert.IsTrue(ids.Add(entry.fileId), "file id " + entry.fileId + " is used twice");
                if (entry.unlock == LoreUnlock.ReachStage)
                    Assert.IsNotNull(Resources.Load<StageData>("Stages/" + entry.RequiredStageId), entry.name + " opens at a stage that does not exist");
            }
        }

        [Test]
        public void ProjectLore_HasAnOpenZone_AndOneSitePerRealStage()
        {
            List<LoreFile> files = LoreCatalog.LoadAll();

            LoreFile zone = files.Find(f => f.Category == LoreCategory.Zone);
            Assert.IsNotNull(zone, "Act 1's zone file");
            Assert.IsTrue(zone.IsAlwaysOpen);

            int realStages = 0;
            foreach (StageData stage in Resources.LoadAll<StageData>("Stages"))
            {
                if (LoreCatalog.IsSite(stage)) realStages++;
            }
            List<LoreFile> sites = files.FindAll(f => f.FileId.StartsWith("ST-"));
            Assert.AreEqual(realStages, sites.Count);
            foreach (LoreFile site in sites)
            {
                Assert.IsNotNull(site.Stage, site.FileId + " keeps its stage, so the Intel can draw it as in play");
                ActData act = ActCatalog.GetActOfStage(site.Stage.stageId);
                LoreFile actZone = act == null ? null : files.Find(f => f.FileId == "ZN-" + act.actNumber.ToString("00"));
                if (actZone != null) Assert.AreSame(actZone, site.Parent, site.FileId + " is listed under its act's zone");
            }
        }

        [Test]
        public void ProjectFactions_EachRemnantFactionHasItsOwnFile()
        {
            List<LoreFile> factions = LoreCatalog.LoadAll().FindAll(f => f.Category == LoreCategory.Factions);
            List<string> titles = factions.ConvertAll(f => f.Title);

            foreach (string faction in new[] { "NERC", "THE FREEHOLDS", "THE SALVAGERS", "THE BLOOM", "TINY RECLAIMERS" })
                CollectionAssert.Contains(titles, faction);

            LoreFile remnants = factions.Find(f => f.Title == "THE REMNANTS");
            Assert.IsNotNull(remnants, "the overview of the groups that emerged");
            StringAssert.DoesNotContain("Independent settlements", remnants.Body, "the Freeholds' text lives in their own file");
            CollectionAssert.AreEqual(new[] { "THE FREEHOLDS", "THE SALVAGERS", "THE BLOOM" }, remnants.Children.ConvertAll(f => f.Title),
                "the three groups are the Remnants' subtopics");
        }

        [Test]
        public void ProjectLore_TheClassificationSystem_IsUnderWorld_WithItsThreeScalesAsSubtopics()
        {
            List<LoreFile> files = LoreCatalog.LoadAll();
            LoreFile system = files.Find(f => f.FileId == "WLD-04");
            Assert.IsNotNull(system);
            Assert.AreEqual(LoreCategory.World, system.Category);
            CollectionAssert.AreEqual(new[] { "WLD-04-C", "WLD-04-B", "WLD-04-T" }, system.Children.ConvertAll(f => f.FileId));
            int at = files.IndexOf(system);
            CollectionAssert.AreEqual(system.Children, files.GetRange(at + 1, 3), "listed right under the main topic");
        }

        [Test]
        public void ProjectLore_TheThreeScales_AreRatingGuides_WithEveryGradeDescribed()
        {
            List<LoreFile> files = LoreCatalog.LoadAll();
            Assert.AreEqual(LoreGuideStyle.ClassificationCode, files.Find(f => f.FileId == "WLD-04").GuideStyle, "the overview takes the code apart");

            var scales = new[] { ("WLD-04-C", "C", R07Scale.ContaminationNames), ("WLD-04-B", "B", R07Scale.BiologicalNames), ("WLD-04-T", "T", R07Scale.ThreatNames) };
            foreach ((string id, string letter, string[] names) in scales)
            {
                LoreFile scale = files.Find(f => f.FileId == id);
                Assert.AreEqual(LoreGuideStyle.RatingScale, scale.GuideStyle, id);
                Assert.AreEqual(names.Length, scale.GuideRows.Count, id + ": one row per grade");
                for (int i = 0; i < names.Length; i++)
                {
                    Assert.AreEqual(letter + "-" + i, scale.GuideRows[i].code, id + " grades run lowest to highest");
                    Assert.AreEqual(names[i], scale.GuideRows[i].name, id + " names match the R-\u00D87 scale the units are rated on");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(scale.GuideRows[i].description), id + " " + names[i] + " is described");
                }
                Assert.IsFalse(string.IsNullOrWhiteSpace(scale.GuideNotes), id + " has its example / distinction callout");
            }
        }

        [Test]
        public void AGuidesRowsWithoutACode_AreLeftOut()
        {
            LoreEntryData entry = MakeEntry("WLD-09", "Scale", LoreCategory.World, 9);
            entry.guideStyle = LoreGuideStyle.RatingScale;
            entry.guideColumns = "GRADE | NAME |  WHAT IT MEANS";
            entry.guideRows = new[]
            {
                new LoreGuideRow { code = "X-0", name = "Low" },
                new LoreGuideRow { code = " ", name = "Half-written" },
                null,
                new LoreGuideRow { code = "X-1", name = "High" },
            };

            LoreFile file = LoreCatalog.Build(null, null, new[] { entry })[0];

            CollectionAssert.AreEqual(new[] { "X-0", "X-1" }, file.GuideRows.ConvertAll(r => r.code));
            CollectionAssert.AreEqual(new[] { "GRADE", "NAME", "WHAT IT MEANS" }, file.GuideColumns, "columns are trimmed");
        }

        // ── Subtopics ──

        [Test]
        public void Subtopics_AreListedUnderTheirMainTopic_InItsTab_ByTheirOwnOrder()
        {
            LoreEntryData topic = MakeEntry("FAC-02", "Topic", LoreCategory.Factions, 2);
            LoreEntryData next = MakeEntry("FAC-03", "Next topic", LoreCategory.Factions, 3);
            LoreEntryData second = MakeEntry("FAC-02-B", "Second", LoreCategory.World, 2); // the tab comes from the main topic
            LoreEntryData first = MakeEntry("FAC-02-A", "First", LoreCategory.Factions, 1);
            second.parentFileId = "FAC-02";
            first.parentFileId = " fac-02 ";

            List<LoreFile> files = LoreCatalog.Build(null, null, new[] { second, next, first, topic });

            CollectionAssert.AreEqual(new[] { "FAC-02", "FAC-02-A", "FAC-02-B", "FAC-03" }, files.ConvertAll(f => f.FileId));
            LoreFile secondFile = files[2];
            Assert.AreEqual(LoreCategory.Factions, secondFile.Category);
            Assert.AreSame(files[0], secondFile.Parent);
            Assert.AreEqual(1, secondFile.Depth);
            Assert.AreEqual(0, files[0].Depth);
            Assert.AreEqual(2, files[0].Children.Count);
        }

        [Test]
        public void AMissingOrCircularParent_LeavesTheFileAMainTopic()
        {
            LoreEntryData orphan = MakeEntry("WLD-01", "Orphan", LoreCategory.World, 1);
            orphan.parentFileId = "NOPE-99";
            LoreEntryData self = MakeEntry("WLD-02", "Self", LoreCategory.World, 2);
            self.parentFileId = "WLD-02";
            LoreEntryData a = MakeEntry("WLD-03", "A", LoreCategory.World, 3);
            LoreEntryData b = MakeEntry("WLD-04", "B", LoreCategory.World, 4);
            a.parentFileId = "WLD-04";
            b.parentFileId = "WLD-03";

            List<LoreFile> files = LoreCatalog.Build(null, null, new[] { orphan, self, a, b });

            Assert.AreEqual(4, files.Count, "no file is lost");
            Assert.IsNull(files.Find(f => f.FileId == "WLD-01").Parent);
            Assert.IsNull(files.Find(f => f.FileId == "WLD-02").Parent);
            Assert.AreEqual(1, files.FindAll(f => f.Parent == null && (f.FileId == "WLD-03" || f.FileId == "WLD-04")).Count,
                "a loop is broken: one of the two stays a main topic");
        }

        [Test]
        public void ASite_IsASubtopicOfItsActsZone_InTheZoneTab()
        {
            StageData second = MakeStage("STAGE_02", "Station", "s");
            StageData first = MakeStage("STAGE_01", "Plant", "p");
            StageData elsewhere = MakeStage("STAGE_09", "Far", "f"); // in no act with a zone file
            ActData act = MakeAct(1, "Test Zone", "Zone text.", string.Empty);
            act.stages = new[] { new ActStageEntry { stage = first }, new ActStageEntry { stage = second } };
            ActData empty = MakeAct(2, "No Lore", string.Empty, string.Empty); // no zone text: no zone file
            empty.stages = new[] { new ActStageEntry { stage = elsewhere } };

            List<LoreFile> files = LoreCatalog.Build(new[] { act, empty }, new[] { second, elsewhere, first }, null);

            CollectionAssert.AreEqual(new[] { "ZN-01", "ST-01", "ST-02", "ST-09" }, files.ConvertAll(f => f.FileId),
                "the zone, its sites in stage order, then a site with no zone");
            CollectionAssert.AreEqual(new[] { files[1], files[2] }, files[0].Children);
            Assert.AreSame(files[0], files[1].Parent);
            Assert.AreEqual(1, files[1].Depth);
            Assert.AreEqual(LoreCategory.Zone, files[2].Category, "a subtopic takes its zone's tab");
            Assert.IsNull(files[3].Parent);
            Assert.AreEqual(LoreCategory.Sites, files[3].Category);
        }

        [Test]
        public void ASiteFile_CarriesItsStagesClassification()
        {
            StageData stage = MakeStage("STAGE_02", "Station", "s");
            stage.classification = new R07Classification { assessed = true, contamination = 1, biological = 1, threat = 2 };

            LoreFile site = LoreCatalog.Build(null, new[] { stage }, null)[0];

            Assert.AreSame(stage.classification, site.Classification);
        }

        // ── Helpers ──

        private ActData MakeAct(int number, string zoneName, string zoneLore, string loreTag)
        {
            ActData act = Track(ScriptableObject.CreateInstance<ActData>());
            act.actNumber = number;
            act.zoneName = zoneName;
            act.zoneLore = zoneLore;
            act.loreTag = loreTag;
            act.stageMapSprite = null;
            return act;
        }

        private StageData MakeStage(string stageId, string mapName, string description, bool comingSoon = false)
        {
            StageData stage = Track(ScriptableObject.CreateInstance<StageData>());
            stage.stageId = stageId;
            stage.mapName = mapName;
            stage.shortDescription = description;
            stage.comingSoon = comingSoon;
            return stage;
        }

        private LoreEntryData MakeEntry(string fileId, string title, LoreCategory category, int order)
        {
            LoreEntryData entry = Track(ScriptableObject.CreateInstance<LoreEntryData>());
            entry.fileId = fileId;
            entry.title = title;
            entry.category = category;
            entry.order = order;
            entry.body = title + " text.";
            return entry;
        }

        private T Track<T>(T obj) where T : Object
        {
            created.Add(obj);
            return obj;
        }
    }
}
