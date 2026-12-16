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
    /// The act selection globe. These cover where places appear on it (a chosen act is turned to the same spot, a drag moves the
    /// ground with the finger), the dive into an act and back, and that any act can be chosen but only an open one deploys.
    /// They use a temporary save and made-up acts, and put everything back afterwards.
    /// </summary>
    public class ActSelectionGlobeTests
    {
        private const float Frame = 1f / 60f;

        private readonly List<Object> created = new List<Object>();
        private readonly List<ActData> opened = new List<ActData>();
        private string folder;
        private bool devModeBefore;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "trashtd_actglobe_test_" + System.Guid.NewGuid().ToString("N"));
            SaveSystem.UseSavePath(Path.Combine(folder, "save.json"));
            devModeBefore = EditorPrefs.GetBool(DevMode.EditorPrefKey, true);
            EditorPrefs.SetBool(DevMode.EditorPrefKey, false);
            opened.Clear();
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

        private ActData MakeAct(int number, bool comingSoon, Vector2 place, int stageNumber)
        {
            StageData stage = ScriptableObject.CreateInstance<StageData>();
            stage.stageId = StageProgress.GetStageId(stageNumber);
            stage.comingSoon = comingSoon;
            created.Add(stage);

            ActData act = ScriptableObject.CreateInstance<ActData>();
            act.actNumber = number;
            act.zoneName = "Test Zone " + number;
            act.globePosition = place;
            act.regionName = number == 1 ? "Test Basin" : null;
            act.stages = new[] { new ActStageEntry { stage = stage } };
            created.Add(act);
            return act;
        }

        /// <summary>The screen with an open act, a locked one (its stage needs STAGE_01 cleared) and a placeholder.</summary>
        private ActWorldMapScreen MakeScreen(out ActData open, out ActData locked, out ActData soon)
        {
            open = MakeAct(1, false, new Vector2(15f, -20f), 1);
            locked = MakeAct(2, false, new Vector2(47f, 38f), 2);
            soon = MakeAct(3, true, new Vector2(-20f, 101f), 3);
            ActCatalog.UseActs(new[] { open, locked, soon });

            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            created.Add(canvas);
            return ActWorldMapScreen.Create(canvas.transform, opened.Add, () => { }, () => { }, null, null, null);
        }

        private static void Press(ActWorldMapScreen screen, string name)
        {
            foreach (Button button in screen.Root.GetComponentsInChildren<Button>(true))
            {
                if (button.name != name) continue;
                button.onClick.Invoke();
                return;
            }
            Assert.Fail("no button named " + name);
        }

        private static void Run(ActWorldMapScreen screen, float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame) screen.Tick(Frame, false);
        }

        private static bool ShowsText(ActWorldMapScreen screen, string content)
        {
            foreach (Text text in screen.Root.GetComponentsInChildren<Text>(true))
            {
                if (text.text == content && text.enabled) return true;
            }
            return false;
        }

        private static void AssertAt(Vector2 expected, Vector2 actual, float within, string what)
        {
            Assert.Less(Vector2.Distance(expected, actual), within, what + ": expected " + expected + " but was " + actual);
        }

        // ------------------------------------------------------------------ where places appear

        [Test]
        public void AChosenPlace_IsTurnedToTheFocusPoint()
        {
            foreach (float latitude in new[] { -40f, -20f, 0f, 15.2f, 47f, 60f })
            {
                foreach (float longitude in new[] { -180f, -20f, 0f, 101f, 179f })
                {
                    var place = new Vector2(latitude, longitude);
                    Vector2 seen = ActGlobe.Project(place, ActGlobe.Facing(place), out float depth);
                    AssertAt(ActGlobe.FocusPoint, seen, 0.05f, place.ToString());
                    Assert.Greater(depth, 0.5f, place + " faces the player");
                }
            }
        }

        [Test]
        public void ThePlaceUnderAPoint_IsThePlaceDrawnThere()
        {
            ActGlobe.View view = ActGlobe.Facing(new Vector2(15.2f, -20f));
            foreach (Vector2 place in new[] { new Vector2(15.2f, -20f), new Vector2(47f, 38f), new Vector2(-12f, 5f) })
            {
                Assert.IsTrue(ActGlobe.TryUnproject(ActGlobe.Project(place, view, out _), view, out Vector2 found));
                AssertAt(place, found, 0.05f, "read back");
            }
            Assert.IsFalse(ActGlobe.TryUnproject(view.Centre + new Vector2(view.Radius + 1f, 0f), view, out _), "beside the globe");
        }

        [Test]
        public void Coordinates_AreWordedLikeAMap()
        {
            Assert.AreEqual("15.2N 020.0W", ActGlobeHud.FormatPlace(new Vector2(15.2f, -20f)));
            Assert.AreEqual("20.0S 101.0E", ActGlobeHud.FormatPlace(new Vector2(-20f, 101f)));
            Assert.AreEqual("27-P", ActGlobeHud.FormatGrid(new Vector2(15.2f, -20f)));
            Assert.AreEqual("60-X", ActGlobeHud.FormatGrid(new Vector2(90f, 180f)));
        }

        [Test]
        public void ThePoles_DoNotTipTheGlobeOver()
        {
            foreach (float latitude in new[] { -90f, 90f })
            {
                ActGlobe.View view = ActGlobe.Facing(new Vector2(latitude, 10f));
                Assert.IsFalse(float.IsNaN(view.Yaw) || float.IsNaN(view.Pitch));
                Assert.LessOrEqual(Mathf.Abs(view.Pitch), 1.2001f);
            }
        }

        [Test]
        public void Dragging_MovesTheGroundWithTheFinger()
        {
            var place = new Vector2(10f, 30f);
            ActGlobe.View view = ActGlobe.Facing(place);

            // At the very front of the ball, where the ground moves as far as the finger
            view.Yaw = place.y * Mathf.Deg2Rad;
            view.Pitch = place.x * Mathf.Deg2Rad;
            Vector2 before = ActGlobe.Project(place, view, out _);
            foreach (Vector2 drag in new[] { new Vector2(24f, 0f), new Vector2(0f, 24f), new Vector2(-16f, 12f) })
            {
                Vector2 turn = ActGlobe.DragToTurn(drag);
                ActGlobe.View turned = view;
                turned.Yaw += turn.x;
                turned.Pitch += turn.y;
                Vector2 moved = (ActGlobe.Project(place, turned, out _) - before) * ActGlobe.CellSize;
                AssertAt(drag, moved, 1.5f, "dragged by " + drag);
            }
        }

        // ------------------------------------------------------------------ diving

        [Test]
        public void TheDive_EndsOverTheAct_AndComesBackToTheWholeGlobe()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, false);
            ActGlobe.View atRest = screen.Globe.Current;

            screen.Globe.Dive(open.globePosition);
            Run(screen, 1.5f);
            Assert.AreEqual(1f, screen.Globe.DiveProgress, 0.0001f);
            Assert.IsTrue(screen.IsBusy, "the globe is down at the act");
            AssertAt(Vector2.zero, ActGlobe.Project(open.globePosition, screen.Globe.Current, out _), 0.05f, "the act is in the middle");
            Assert.Greater(screen.Globe.Current.Radius, atRest.Radius * 4f);

            screen.Globe.Rise(open.globePosition);
            Run(screen, 1.5f);
            Assert.IsFalse(screen.IsBusy);
            Assert.AreEqual(atRest.Radius, screen.Globe.Current.Radius, 0.01f);
            AssertAt(ActGlobe.FocusPoint, ActGlobe.Project(open.globePosition, screen.Globe.Current, out _), 0.05f, "the act");
        }

        [Test]
        public void ComingFromTheStageMap_StartsDownAtTheAct()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, true);
            Assert.AreEqual(1f, screen.Globe.DiveProgress, 0.0001f);

            Run(screen, 1.5f);
            Assert.IsFalse(screen.IsBusy);
            Assert.IsEmpty(opened, "flying up opens nothing");
        }

        // ------------------------------------------------------------------ choosing and deploying

        [Test]
        public void ItOpensOnTheCurrentAct_AndStaysOnTheChosenOneWhenOnlyCovered()
        {
            ActWorldMapScreen screen = MakeScreen(out _, out ActData locked, out ActData soon);
            screen.Refresh(ActCatalog.All, locked, false);
            Assert.AreSame(locked, screen.SelectedAct);

            Press(screen, "Act_3");
            screen.Refresh(ActCatalog.All, locked, false);
            Assert.AreSame(soon, screen.SelectedAct);
        }

        [Test]
        public void ChoosingAnAct_ByMarkerOrButton_TurnsTheGlobeToIt()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out ActData locked, out ActData soon);
            screen.Refresh(ActCatalog.All, open, false);

            Press(screen, "Act_3");
            Assert.AreSame(soon, screen.SelectedAct);
            Run(screen, 2f);
            AssertAt(ActGlobe.FocusPoint, ActGlobe.Project(soon.globePosition, screen.Globe.Current, out _), 0.5f, "act 3");

            Press(screen, "Marker_2");
            Assert.AreSame(locked, screen.SelectedAct);
            Run(screen, 2f);
            AssertAt(ActGlobe.FocusPoint, ActGlobe.Project(locked.globePosition, screen.Globe.Current, out _), 0.5f, "act 2");
            Assert.IsEmpty(opened, "choosing an act does not open it");
        }

        [Test]
        public void Deploy_DivesThenOpensTheActOnce()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, false);

            Press(screen, "DeployButton");
            Assert.IsTrue(screen.IsBusy);
            Assert.IsEmpty(opened, "the stage map opens towards the end of the dive");
            Run(screen, 2f);
            Assert.AreEqual(new[] { open }, opened.ToArray());
        }

        [Test]
        public void TheTargetCallout_TypesOutTheChosenActsCoordinates()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, false);
            Run(screen, 3f);
            Assert.IsTrue(ShowsText(screen, "TARGET 01\nLAT  15.0N\nLON  020.0W\nGRID 27-P"));

            Press(screen, "Act_3");
            Assert.IsFalse(ShowsText(screen, "TARGET 03\nLAT  20.0S\nLON  101.0E\nGRID 47-K"), "the square closes in first");
            Run(screen, 3f);
            Assert.IsTrue(ShowsText(screen, "TARGET 03\nLAT  20.0S\nLON  101.0E\nGRID 47-K"));
        }

        /// <summary>The game's own screen size: the batch mode screen is too small for the labels that keep clear of the buttons.</summary>
        private static void UseGameScreenSize(ActWorldMapScreen screen)
        {
            Canvas canvas = screen.Root.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
        }

        [Test]
        public void ARegionName_IsWrittenOnTheGlobe()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            UseGameScreenSize(screen);
            screen.Refresh(ActCatalog.All, open, false);
            Assert.IsFalse(ShowsText(screen, "T E S T   B A S I N"), "it comes on during the opening");
            Run(screen, 2f);
            Assert.IsTrue(ShowsText(screen, "T E S T   B A S I N"));

            // Left of its act's marker (both are placed from the middle of the globe's picture)
            float label = 0f, marker = 0f;
            foreach (Text text in screen.Root.GetComponentsInChildren<Text>(false))
            {
                if (text.text == "T E S T   B A S I N") label = text.rectTransform.anchoredPosition.x;
            }
            foreach (Button button in screen.Root.GetComponentsInChildren<Button>(false))
            {
                if (button.name == "Marker_1") marker = ((RectTransform)button.transform).anchoredPosition.x;
            }
            Assert.Less(label, marker - 200f);
        }

        [Test]
        public void ASlowFirstFrame_DoesNotSkipTheOpening()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, false);
            screen.Tick(0.5f, false);
            Assert.IsTrue(screen.Globe.IsOpening, "one slow frame is one short step");
            Assert.IsFalse(ShowsText(screen, "020W"), "the tapes come on later");

            // and everything it hid comes back when it ends
            Run(screen, 3f);
            Assert.IsTrue(ShowsText(screen, "020W"), "the longitude tape's numbers");
            Assert.IsTrue(ShowsText(screen, "TARGET 01\nLAT  15.0N\nLON  020.0W\nGRID 27-P"));
        }

        [Test]
        public void ALockedOrComingSoonAct_CanBeChosen_ButNotDeployed()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, false);
            Assert.IsTrue(ShowsText(screen, "Test Zone 1"));

            Press(screen, "Act_2");
            Assert.IsTrue(ShowsText(screen, "CLEAR ACT 1 // STAGE 01 FIRST"));
            Press(screen, "DeployButton");
            Press(screen, "Act_3");
            Assert.IsTrue(ShowsText(screen, "Coming soon"));
            Press(screen, "DeployButton");

            Run(screen, 2f);
            Assert.IsFalse(screen.IsBusy);
            Assert.IsEmpty(opened);
        }

        [Test]
        public void ClearingTheStageBefore_OpensTheLockedAct()
        {
            ActWorldMapScreen screen = MakeScreen(out _, out ActData locked, out _);
            StageProgress.RecordClear("STAGE_01", StageDifficulty.Easy, 1);
            screen.Refresh(ActCatalog.All, locked, false);

            Press(screen, "DeployButton");
            Run(screen, 2f);
            Assert.AreEqual(new[] { locked }, opened.ToArray());
        }

        [Test]
        public void TheSky_IsPaintedBehindTheGlobe_AndTheNearHalfOfEachOrbitInFrontOfIt()
        {
            ActGlobe.View view = ActGlobe.Facing(new Vector2(15f, -20f));
            var sky = new ActGlobeSky();
            try
            {
                sky.Paint(view, new Vector2Int(480, 270), 0);

                // The bearing ring, up and to the left of the globe
                Vector2 ring = view.Centre + view.Radius * (1f + 15f / ActGlobe.RestRadius) * new Vector2(-0.70710678f, 0.70710678f);
                Assert.Greater(sky.ColourAt(ring, false), 0, "the bearing ring");

                foreach (ActGlobeSky.Orbit orbit in ActGlobeSky.Orbits)
                {
                    // Some of the near half crosses the globe, painted in front of it
                    bool crosses = false;
                    for (float angle = 0f; angle < 2f * Mathf.PI && !crosses; angle += 0.002f)
                    {
                        Vector2 at = ActGlobeSky.OnOrbit(orbit, view, angle, out bool onNearHalf);
                        crosses = onNearHalf && (at - view.Centre).magnitude < view.Radius - 2f && sky.ColourAt(at, true) == orbit.Near;
                    }
                    Assert.IsTrue(crosses, orbit.Name + "'s orbit passes in front of the globe");
                }
            }
            finally
            {
                sky.Dispose();
            }
        }

        [Test]
        public void TheSatellites_GoRoundInUnderAMinute()
        {
            ActGlobe.View view = ActGlobe.Facing(new Vector2(15f, -20f));
            foreach (ActGlobeSky.Orbit orbit in ActGlobeSky.Orbits)
            {
                float period = 2f * Mathf.PI / Mathf.Abs(orbit.Speed);
                Assert.That(period, Is.InRange(40f, 60f), orbit.Name);
                AssertAt(ActGlobeSky.SatellitePlace(orbit, view, 0f, out _), ActGlobeSky.SatellitePlace(orbit, view, period, out _), 0.01f, "once round");
                Assert.Greater(Vector2.Distance(ActGlobeSky.SatellitePlace(orbit, view, 0f, out _), ActGlobeSky.SatellitePlace(orbit, view, 1f, out _)), 4f,
                    orbit.Name + " moves a few pixels a second");
            }
        }

        [Test]
        public void TheOrbits_AreLaidOutAsDrawn_AndTurnWithTheGlobe()
        {
            ActGlobe.View view = ActGlobe.Facing(ActGlobeSky.LaidOutFacing);
            foreach (ActGlobeSky.Orbit orbit in ActGlobeSky.Orbits)
            {
                // As laid out, the end of the long axis lies along Axis on the screen
                float axis = orbit.Axis * Mathf.Deg2Rad;
                Vector2 end = ActGlobeSky.OnOrbit(orbit, view, 0f, out _) - view.Centre;
                AssertAt(orbit.Size * view.Radius * new Vector2(Mathf.Cos(axis), Mathf.Sin(axis)), end, 0.01f, orbit.Name + " as laid out");

                // A point of the orbit stays over the same place on the globe however it is spun
                Vector2 above = ActGlobeSky.OnOrbit(orbit, view, 0.5f * Mathf.PI, out bool near);
                Assert.IsTrue(near, orbit.Name + ": a quarter of the way round is the near half");
                Assert.IsTrue(ActGlobe.TryUnproject(view.Centre + (above - view.Centre) / orbit.Size, view, out Vector2 place));
                ActGlobe.View spun = view;
                spun.Yaw += 0.4f;
                spun.Pitch += 0.2f;
                Vector2 moved = ActGlobeSky.OnOrbit(orbit, spun, 0.5f * Mathf.PI, out _);
                Assert.Greater(Vector2.Distance(above, moved), 10f, orbit.Name + " swings round");
                AssertAt(ActGlobe.Project(place, spun, out _), spun.Centre + (moved - spun.Centre) / orbit.Size, 0.05f, orbit.Name + " over the same place");
            }
        }

        [Test]
        public void TheBearingRingsNumbers_AndASatellitesName_AreWrittenBesideTheGlobe()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            UseGameScreenSize(screen);
            screen.Refresh(ActCatalog.All, open, false);
            Assert.IsFalse(ShowsText(screen, "330"), "they come on during the opening");
            Run(screen, 2f);
            Assert.IsTrue(ShowsText(screen, "330"), "the bearing up and to the left");
            Assert.IsFalse(ShowsText(screen, "270"), "not over BACK and the readouts");
            Assert.IsTrue(ShowsText(screen, "SAT-02"));

            // and they go while the globe dives
            Press(screen, "DeployButton");
            Run(screen, 0.2f);
            Assert.IsFalse(ShowsText(screen, "330"));
            Assert.IsFalse(ShowsText(screen, "SAT-02"));
        }

        [Test]
        public void AGlobeAtRest_IsOnlyRedrawnAsTheSmogAndSatellitesStepOn()
        {
            ActWorldMapScreen screen = MakeScreen(out ActData open, out _, out _);
            screen.Refresh(ActCatalog.All, open, false);
            Assert.IsTrue(screen.Globe.IsOpening, "opening from the menu draws the picture in");
            Run(screen, 2f);
            Assert.IsFalse(screen.Globe.IsOpening);

            int redraws = 0;
            for (int i = 0; i < 60; i++)
            {
                if (screen.Globe.Tick(Frame)) redraws++;
            }
            Assert.LessOrEqual(redraws, Mathf.CeilToInt(1f / ActGlobe.SmogStep) + 1, "one second at rest");
        }
    }
}
