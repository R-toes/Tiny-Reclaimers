using NUnit.Framework;
using TrashTD.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TrashTD.Tests
{
    public class SignalLostScreenTests
    {
        [Test]
        public void Title_IsHiddenAtFirst_ThenFadesInSlowlyAndStaysVisible()
        {
            Assert.AreEqual(0f, SignalLostScreen.TitleAlpha(0f));
            Assert.AreEqual(0f, SignalLostScreen.TitleAlpha(SignalLostScreen.TitleStart));
            Assert.AreEqual(1f, SignalLostScreen.TitleAlpha(SignalLostScreen.TitleFull), 0.0001f);
            Assert.AreEqual(1f, SignalLostScreen.TitleAlpha(30f));

            float previous = 0f;
            for (float t = SignalLostScreen.TitleStart; t <= SignalLostScreen.TitleFull; t += 0.1f)
            {
                float alpha = SignalLostScreen.TitleAlpha(t);
                Assert.GreaterOrEqual(alpha, previous, "the fade only goes up");
                previous = alpha;
            }
        }

        [Test]
        public void Title_KeepsCreepingLarger()
        {
            Assert.Less(SignalLostScreen.TitleScale(0f), SignalLostScreen.TitleScale(4f));
            Assert.Less(SignalLostScreen.TitleScale(4f), SignalLostScreen.TitleScale(12f));
            Assert.AreEqual(SignalLostScreen.TitleScale(12f), SignalLostScreen.TitleScale(99f), 0.0001f, "it stops at a cap");
        }

        [Test]
        public void Static_HitsHardAtFirstThenSettlesToAFaintCrawl()
        {
            Assert.Greater(SignalLostScreen.StaticAlpha(0f), 0.9f);
            Assert.Less(SignalLostScreen.StaticAlpha(1.0f), SignalLostScreen.StaticAlpha(0.3f));
            Assert.Less(SignalLostScreen.StaticAlpha(5f), 0.15f);
        }

        [Test]
        public void Buttons_ComeAfterTheTitleIsFullyIn()
        {
            Assert.Greater(SignalLostScreen.ButtonsStart, SignalLostScreen.TitleFull);
            Assert.Greater(SignalLostScreen.EndTime, SignalLostScreen.ButtonsStart);
        }

        [Test]
        public void Create_BuildsAHiddenScreen_ShowOpensItFullScreen_AndTheButtonsCallBack()
        {
            var canvas = new GameObject("canvas", typeof(RectTransform));
            int retries = 0;
            int selects = 0;
            try
            {
                SignalLostScreen screen = SignalLostScreen.Create(canvas.transform, () => retries++, () => selects++);
                Assert.IsFalse(screen.gameObject.activeSelf, "hidden until a defeat");

                screen.Show();
                Assert.IsTrue(screen.gameObject.activeSelf);
                var rect = (RectTransform)screen.transform;
                Assert.AreEqual(Vector2.zero, rect.anchorMin);
                Assert.AreEqual(Vector2.one, rect.anchorMax);

                Assert.IsNotNull(screen.transform.Find("Title"));
                Text title = screen.transform.Find("Title").GetComponent<Text>();
                Assert.AreEqual("SIGNAL LOST", title.text);
                Assert.AreEqual(0f, title.color.a, "the title is not there yet");

                Button retry = screen.transform.Find("Buttons/RetryButton").GetComponent<Button>();
                Button select = screen.transform.Find("Buttons/StageSelectButton").GetComponent<Button>();
                retry.onClick.Invoke();
                select.onClick.Invoke();
                Assert.AreEqual(1, retries);
                Assert.AreEqual(1, selects);

                Assert.IsTrue(screen.transform.Find("Dim").GetComponent<Image>().raycastTarget, "the screen blocks clicks on the game");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void TheScreenHasNoTextBesidesTheTitleAndTheTwoButtons()
        {
            var canvas = new GameObject("canvas", typeof(RectTransform));
            try
            {
                SignalLostScreen screen = SignalLostScreen.Create(canvas.transform, () => { }, () => { });
                string[] labels = System.Array.ConvertAll(screen.GetComponentsInChildren<Text>(true), t => t.text);
                CollectionAssert.AreEquivalent(new[] { "SIGNAL LOST", "SIGNAL LOST", "SIGNAL LOST", "RETRY", "STAGE SELECT" }, labels,
                    "the title (plus its two colour-split copies) and the buttons: nothing else");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }
    }
}
