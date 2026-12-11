using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TrashTD.Core.GameLoop;
using TrashTD.Data;

namespace TrashTD.Tests
{
    /// <summary>
    /// The NERC R-Ø7 Classification System: how a rating is written (R-Ø7 / C-3 / B-2 / T-4), unassessed and out-of-range
    /// values, the scale names, and that every operator, enemy and real stage in the project has a rating.
    /// </summary>
    public class R07ClassificationTests
    {
        [Test]
        public void AnAssessedRating_IsWrittenAsTheCombinedCode()
        {
            var rating = new R07Classification { assessed = true, contamination = 3, biological = 2, threat = 4 };
            Assert.AreEqual("R-Ø7 / C-3 / B-2 / T-4", R07Scale.Format(rating));
            Assert.AreEqual("Severe", R07Scale.ContaminationName(rating));
            Assert.AreEqual("Mutative", R07Scale.BiologicalName(rating));
            Assert.AreEqual("Severe", R07Scale.ThreatName(rating));
        }

        [Test]
        public void AnUnassessedOrMissingRating_ShowsUnknowns()
        {
            var pending = new R07Classification { assessed = false, contamination = 5, biological = 4, threat = 5 };
            Assert.AreEqual("R-Ø7 / C-? / B-? / T-?", R07Scale.Format(pending), "values are hidden until NERC has assessed the record");
            Assert.AreEqual("R-Ø7 / C-? / B-? / T-?", R07Scale.Format(null));
            Assert.AreEqual("?", R07Scale.ThreatName(null));
        }

        [Test]
        public void OutOfRangeValues_AreHeldToTheirScale()
        {
            var rating = new R07Classification { assessed = true, contamination = 9, biological = -2, threat = 6 };
            Assert.AreEqual("R-Ø7 / C-5 / B-0 / T-5", R07Scale.Format(rating));
            Assert.AreEqual("Terminal", R07Scale.ContaminationName(rating));
            Assert.AreEqual("Catastrophic", R07Scale.ThreatName(rating));
        }

        [Test]
        public void TheScales_HaveTheTeamsLevels()
        {
            CollectionAssert.AreEqual(new[] { "Clear", "Trace", "Active", "Severe", "Critical", "Terminal" }, R07Scale.ContaminationNames);
            CollectionAssert.AreEqual(new[] { "Unaltered", "Adaptive", "Mutative", "Aberrant", "Aberrational" }, R07Scale.BiologicalNames);
            CollectionAssert.AreEqual(new[] { "Negligible", "Low", "Moderate", "High", "Severe", "Catastrophic" }, R07Scale.ThreatNames);
            Assert.AreEqual(R07Scale.ContaminationNames.Length - 1, R07Scale.MaxContamination);
            Assert.AreEqual(R07Scale.BiologicalNames.Length - 1, R07Scale.MaxBiological);
            Assert.AreEqual(R07Scale.ThreatNames.Length - 1, R07Scale.MaxThreat);
        }

        [Test]
        public void ReferenceNotes_SplitIntoHeadedBoxes_WithBullets()
        {
            var boxes = TrashTD.UI.ReclaimersIntelUI.ParseCallouts("Loose text first.\n## example\nOne line.\n- a bullet\n## Second box\nMore.");

            Assert.AreEqual(3, boxes.Count);
            Assert.AreEqual("NOTE", boxes[0].heading, "text before any heading gets the default box");
            Assert.AreEqual("EXAMPLE", boxes[1].heading, "headings are upper case");
            StringAssert.Contains("One line.", boxes[1].body);
            StringAssert.Contains("></color> a bullet", boxes[1].body, "'- ' lines become marked bullets");
            Assert.AreEqual("SECOND BOX", boxes[2].heading);
            CollectionAssert.IsEmpty(TrashTD.UI.ReclaimersIntelUI.ParseCallouts("  "));
        }

        [Test]
        public void RecordBadges_ShowTheCodeWithoutTheDash()
        {
            var rating = new R07Classification { assessed = true, contamination = 1, biological = 4, threat = 3 };

            Assert.AreEqual("C1", TrashTD.UI.ReclaimersIntelUI.BadgeCode(R07Scale.ContaminationCode(rating)));
            Assert.AreEqual("B4", TrashTD.UI.ReclaimersIntelUI.BadgeCode(R07Scale.BiologicalCode(rating)));
            Assert.AreEqual("T3", TrashTD.UI.ReclaimersIntelUI.BadgeCode(R07Scale.ThreatCode(rating)));
            Assert.AreEqual("C?", TrashTD.UI.ReclaimersIntelUI.BadgeCode(R07Scale.ContaminationCode(null)), "unassessed");
        }

        [Test]
        public void LoreText_IsSplitIntoParagraphs_AtBlankLines()
        {
            var paragraphs = TrashTD.UI.ReclaimersIntelUI.SplitParagraphs("First line\nstill first.\n\n\nSecond.\r\n  \r\nThird.\n");

            CollectionAssert.AreEqual(new[] { "First line\nstill first.", "Second.", "Third." }, paragraphs,
                "a single line break stays inside its paragraph; any run of blank lines is one gap");
            CollectionAssert.IsEmpty(TrashTD.UI.ReclaimersIntelUI.SplitParagraphs(" \n\n "));
        }

        [Test]
        public void GradeCodesInNotes_AreColouredBySeverity_OnTheirOwnScale()
        {
            string text = TrashTD.UI.ReclaimersIntelUI.ColorGradeCodes("C-0, B-4, T-5 and B-7 or ABC-1");

            StringAssert.Contains("<color=#7FE3A0>C-0</color>", text, "the bottom of a scale is green");
            StringAssert.Contains("<color=#FF4D4D>B-4</color>", text, "B tops out at 4");
            StringAssert.Contains("<color=#FF4D4D>T-5</color>", text);
            StringAssert.Contains(" B-7 ", text, "off the scale: left as written");
            StringAssert.Contains("ABC-1", text, "only whole codes");
            StringAssert.DoesNotContain(">ABC-1", text);
        }

        [Test]
        public void ProjectUnits_AreAllClassified_WithinTheScales()
        {
            var unrated = new List<string>();
            foreach (OperatorData op in LoadProjectAssets<OperatorData>()) Check(op.classification, op.name, unrated);
            foreach (EnemyData enemy in LoadProjectAssets<EnemyData>()) Check(enemy.classification, enemy.name, unrated);
            Assert.IsEmpty(unrated, "every operator and enemy has an R-Ø7 rating (Lore & Text Sheet > Classification)");
        }

        [Test]
        public void ProjectSites_AreAllClassified_WithinTheScales()
        {
            var unrated = new List<string>();
            foreach (StageData stage in Resources.LoadAll<StageData>("Stages"))
            {
                if (LoreCatalog.IsSite(stage)) Check(stage.classification, stage.stageId, unrated);
            }
            Assert.IsEmpty(unrated, "every real stage has an R-Ø7 rating for its site file");
        }

        [Test]
        public void ProjectRatings_ShowTheScalesAreIndependent()
        {
            // The system's own rule, kept visible in the data: high contamination is not high threat, mutation is not hostility
            bool contaminatedButHarmless = false;
            bool cleanButDangerous = false;
            foreach (EnemyData enemy in LoadProjectAssets<EnemyData>()) Note(enemy.classification);
            foreach (OperatorData op in LoadProjectAssets<OperatorData>()) Note(op.classification);
            Assert.IsTrue(contaminatedButHarmless, "some record has C-3 or more with T-2 or less");
            Assert.IsTrue(cleanButDangerous, "some record has C-1 or less with T-4 or more");

            void Note(R07Classification rating)
            {
                if (!R07Scale.IsAssessed(rating)) return;
                if (rating.contamination >= 3 && rating.threat <= 2) contaminatedButHarmless = true;
                if (rating.contamination <= 1 && rating.threat >= 4) cleanButDangerous = true;
            }
        }

        private static void Check(R07Classification rating, string name, List<string> unrated)
        {
            if (!R07Scale.IsAssessed(rating)) { unrated.Add(name + " (not assessed)"); return; }
            if (rating.contamination < 0 || rating.contamination > R07Scale.MaxContamination ||
                rating.biological < 0 || rating.biological > R07Scale.MaxBiological ||
                rating.threat < 0 || rating.threat > R07Scale.MaxThreat)
                unrated.Add(name + " (" + rating.contamination + "/" + rating.biological + "/" + rating.threat + " is off the scales)");
        }

        private static List<T> LoadProjectAssets<T>() where T : Object
        {
            var found = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Tests/")) continue;
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset != null) found.Add(asset);
            }
            return found;
        }
    }
}
