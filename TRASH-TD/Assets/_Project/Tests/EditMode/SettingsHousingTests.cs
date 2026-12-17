using NUnit.Framework;
using UnityEngine;
using TrashTD.Audio;

namespace TrashTD.Tests
{
    /// <summary>
    /// The settings card's housing (AudioSettingsUI.Machine): a hinged service hatch in the Intel picker's style, pixel-art sprites from
    /// Resources/UI/SettingsConsole at 4 canvas pixels per art pixel, with the card set in its screen at full size.
    /// </summary>
    public class SettingsHousingTests
    {
        private GameObject canvas;

        [SetUp]
        public void SetUp()
        {
            canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(canvas);
        }

        [Test]
        public void HousingSprites_LoadPointFiltered_AtTheirArtSizes()
        {
            foreach ((string name, int w, int h) in new[] { ("settings_frame", 272, 204), ("settings_glass", 225, 155) })
            {
                Sprite sprite = Resources.Load<Sprite>("UI/SettingsConsole/" + name);
                Assert.IsNotNull(sprite, name + " is missing");
                Assert.AreEqual(new Vector2(w, h), sprite.rect.size, name);
                Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, name + " should be point filtered");
            }
        }

        [Test]
        public void TheCard_SitsInTheScreen_AtFullSize()
        {
            var buttons = new GameObject("Buttons", typeof(RectTransform));
            buttons.transform.SetParent(canvas.transform, false);
            AudioSettingsUI.Create(canvas.transform, buttons.transform, null, null);

            var machine = (RectTransform)FindDeep(canvas.transform, "SettingsMachine");
            Assert.IsNotNull(machine, "the housing is built");
            Assert.AreEqual(new Vector2(1088f, 816f), machine.sizeDelta);
            Assert.AreEqual("settings_frame", machine.Find("Frame").GetComponent<UnityEngine.UI.Image>().sprite.name);

            var screen = (RectTransform)machine.Find("Screen");
            Assert.AreEqual(new Vector2(900f, 620f), screen.sizeDelta);
            Assert.AreEqual(new Vector2(88f, -56f), screen.anchoredPosition, "the glass's top-left, 22 x 14 art pixels in");
            Assert.AreEqual(1, screen.childCount, "the card is in the screen");
            Assert.AreEqual(new Vector2(900f, 620f), ((RectTransform)screen.GetChild(0)).sizeDelta);
            Assert.Greater(machine.Find("GlassCorners").GetSiblingIndex(), screen.GetSiblingIndex(), "the corners go over the card");
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }
    }
}
