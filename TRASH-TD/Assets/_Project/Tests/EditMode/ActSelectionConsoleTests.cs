using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using TrashTD.Development;
using TrashTD.Systems;
using TrashTD.UI;

namespace TrashTD.Tests
{
    /// <summary>
    /// The act selection console: a key per act beside a monitor with the chosen act's map. These cover the layout (the keys
    /// fit their column, the real acts' markers are on the glass), the progress it shows, and that DEPLOY opens the chosen act
    /// only while that act is open. They use a temporary save and made-up acts, and put everything back afterwards.
    /// </summary>
    public class ActSelectionConsoleTests
    {
        private readonly List<Object> created = new List<Object>();
        private string folder;
        private bool devModeBefore;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "trashtd_actconsole_test_" + System.Guid.NewGuid().ToString("N"));
            SaveSystem.UseSavePath(Path.Combine(folder, "save.json"));
            devModeBefore = EditorPrefs.GetBool(DevMode.EditorPrefKey, true);
            EditorPrefs.SetBool(DevMode.EditorPrefKey, false);
        }

        [TearDown]
        public void TearDown()
        {
            ActCatalog.UseActs(null);
            EditorPrefs.SetBool(DevMode.EditorPrefKey, devModeBefore);
            SaveSystem.UseSavePath(null);
            foreach (Object o in created) Object.DestroyImmediate(o);
            created.Clear();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private ActData MakeAct(int number, bool comingSoon, params int[] stageNumbers)
        {
            ActData act = ScriptableObject.CreateInstance<ActData>();
            act.actNumber = number;
            act.zoneName = "Test Zone";
            created.Add(act);
            var entries = new List<ActStageEntry>();
            foreach (int stageNumber in stageNumbers)
            {
                StageData stage = ScriptableObject.CreateInstance<StageData>();
                stage.stageId = StageProgress.GetStageId(stageNumber);
                stage.mapName = "Place " + stageNumber;
                stage.comingSoon = comingSoon;
                created.Add(stage);
                entries.Add(new ActStageEntry { stage = stage });
            }
            act.stages = entries.ToArray();
            return act;
        }

        private ActWorldMapScreen MakeScreen(List<ActData> opened)
        {
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            created.Add(canvas);
            return ActWorldMapScreen.Create(canvas.transform, opened.Add, () => { }, () => { }, null, null, null);
        }

        private static Button FindButton(ActWorldMapScreen screen, string name)
        {
            foreach (Button button in screen.Root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == name) return button;
            }
            Assert.Fail("no button named " + name);
            return null;
        }

        private static bool ShowsText(ActWorldMapScreen screen, string content)
        {
            foreach (Text text in screen.Root.GetComponentsInChildren<Text>(true))
            {
                if (text.text == content) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ layout

        [Test]
        public void UpToFiveActKeys_FitTheirColumn_AndStayBigEnoughToTap()
        {
            for (int count = 1; count <= 5; count++)
            {
                float height = ActWorldMapScreen.GetKeyHeight(count);
                float lastKeyTop = (count - 1) * ActWorldMapScreen.GetKeyStep(count);
                float firstKeyWell = ActWorldMapScreen.GetKeyStep(count) - 12f; // the step without the gap

                Assert.GreaterOrEqual(height, 44f, count + " acts");
                Assert.LessOrEqual(lastKeyTop + firstKeyWell, ActWorldMapScreen.KeysHeight, count + " acts");
            }
        }

        [Test]
        public void UpToThreeActKeys_AreTheSameSize()
        {
            Assert.AreEqual(ActWorldMapScreen.GetKeyHeight(1), ActWorldMapScreen.GetKeyHeight(2), 0.001f);
            Assert.AreEqual(ActWorldMapScreen.GetKeyHeight(1), ActWorldMapScreen.GetKeyHeight(3), 0.001f);
        }

        [Test]
        public void EveryStageMarkerOfTheRealActs_IsWhollyOnTheMonitor()
        {
            ActCatalog.UseActs(null);
            const float half = ActWorldMapScreen.MarkerSize * 0.5f;
            foreach (ActData act in ActCatalog.All)
            {
                foreach (ActStageEntry entry in act.stages)
                {
                    Vector2 centre = ActWorldMapScreen.GetMarkerPosition(entry.mapPosition);
                    string marker = act.DisplayName + " " + entry.stage.stageId;

                    Assert.GreaterOrEqual(centre.x, half, marker);
                    Assert.LessOrEqual(centre.x, ActWorldMapScreen.ScreenWidth - half, marker);
                    Assert.GreaterOrEqual(centre.y, half, marker);
                    Assert.LessOrEqual(centre.y, ActWorldMapScreen.ScreenHeight - half, marker);
                }
            }
        }

        // ------------------------------------------------------------------ progress

        [Test]
        public void TheReadout_ShowsTheActsProgressAndItsNextStage()
        {
            ActData act1 = MakeAct(1, false, 1, 2, 3);
            ActData act2 = MakeAct(2, true, 4);
            ActCatalog.UseActs(new[] { act1, act2 });
            StageProgress.RecordClear("STAGE_01", StageDifficulty.Easy, 3);
            StageProgress.RecordClear("STAGE_01", StageDifficulty.Hard, 1);

            ActWorldMapScreen screen = MakeScreen(new List<ActData>());
            screen.Refresh(ActCatalog.All, null, act1);

            Assert.IsTrue(ShowsText(screen, "1 / 3"), "cleared");
            Assert.IsTrue(ShowsText(screen, "4 / 27"), "stars: 3 stages x 3 difficulties x 3");
            Assert.IsTrue(ShowsText(screen, "PLACE 2"), "next stage");
        }

        [Test]
        public void AFinishedAct_HasNoNextStage()
        {
            ActData act = MakeAct(1, false, 1, 2);
            ActCatalog.UseActs(new[] { act });
            Assert.AreEqual("STAGE_01", ActCatalog.GetNextStage(act).stageId);

            StageProgress.RecordClear("STAGE_01", StageDifficulty.Normal, 1);
            Assert.AreEqual("STAGE_02", ActCatalog.GetNextStage(act).stageId);

            StageProgress.RecordClear("STAGE_02", StageDifficulty.Normal, 1);
            Assert.IsNull(ActCatalog.GetNextStage(act));
        }

        // ------------------------------------------------------------------ choosing and deploying

        [Test]
        public void Deploy_OpensTheChosenAct()
        {
            ActData act1 = MakeAct(1, false, 1);
            ActData act2 = MakeAct(2, false, 2);
            ActCatalog.UseActs(new[] { act1, act2 });
            StageProgress.RecordClear("STAGE_01", StageDifficulty.Easy, 1);
            var opened = new List<ActData>();
            ActWorldMapScreen screen = MakeScreen(opened);
            screen.Refresh(ActCatalog.All, null, act1);

            FindButton(screen, "Act_2").onClick.Invoke();
            Assert.AreSame(act2, screen.SelectedAct);
            Assert.IsEmpty(opened, "choosing an act does not open it");

            FindButton(screen, "DeployKey").onClick.Invoke();
            Assert.AreEqual(new[] { act2 }, opened.ToArray());
        }

        [Test]
        public void ALockedOrComingSoonAct_CanBeChosen_ButNotDeployed()
        {
            ActData act1 = MakeAct(1, false, 1);
            ActData locked = MakeAct(2, false, 2);
            ActData soon = MakeAct(3, true, 3);
            ActCatalog.UseActs(new[] { act1, locked, soon });
            var opened = new List<ActData>();
            ActWorldMapScreen screen = MakeScreen(opened);
            screen.Refresh(ActCatalog.All, null, act1);
            Button deploy = FindButton(screen, "DeployKey");
            Assert.IsTrue(deploy.interactable);

            FindButton(screen, "Act_2").onClick.Invoke();
            Assert.IsFalse(deploy.interactable);
            Assert.IsTrue(ShowsText(screen, "CLEAR ACT 1 // STAGE 01 FIRST"));
            deploy.onClick.Invoke();

            FindButton(screen, "Act_3").onClick.Invoke();
            Assert.IsFalse(deploy.interactable);
            Assert.IsTrue(ShowsText(screen, "COMING SOON"));
            deploy.onClick.Invoke();

            Assert.IsEmpty(opened);
        }

        [Test]
        public void TheScreenOpensOnTheCurrentAct_ElseTheFirst()
        {
            ActData act1 = MakeAct(1, false, 1);
            ActData act2 = MakeAct(2, false, 2);
            ActCatalog.UseActs(new[] { act1, act2 });
            ActWorldMapScreen screen = MakeScreen(new List<ActData>());

            screen.Refresh(ActCatalog.All, null, act2);
            Assert.AreSame(act2, screen.SelectedAct);

            screen.Refresh(ActCatalog.All, null, null);
            Assert.AreSame(act1, screen.SelectedAct);
        }
    }
}
