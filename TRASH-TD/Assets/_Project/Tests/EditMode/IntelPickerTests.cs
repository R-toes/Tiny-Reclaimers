using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TrashTD.UI;

namespace TrashTD.Tests
{
    /// <summary>
    /// The Intel dossier picker (ReclaimersIntelUI.Choice): the channel-dial console drawn from the pixel sprites in
    /// Resources/UI/IntelConsole. The knob turns between OPERATORS, HOSTILES and LORE, stops at the ends, and OPEN opens the
    /// file on the screen.
    /// </summary>
    public class IntelPickerTests
    {
        private GameObject canvas;
        private ReclaimersIntelUI intel;

        [SetUp]
        public void SetUp()
        {
            canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace; // a fixed 1920 x 1080, whatever the screen
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
            var buttons = new GameObject("Buttons", typeof(RectTransform));
            buttons.transform.SetParent(canvas.transform, false);
            intel = ReclaimersIntelUI.Create(canvas.transform, buttons.transform, null, null);
            intel.Open();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(canvas);
        }

        private Transform Card => canvas.transform.Find("ReclaimersIntelPanel/IntelChoiceCard");

        private string ScreenName => Card.Find("Screen/Name").GetComponent<Text>().text;

        private IntelConsoleKey Key(string name) => Card.Find(name).GetComponent<IntelConsoleKey>();

        private string SpriteOf(string name) => Card.Find(name).GetComponent<Image>().sprite.name;

        [Test]
        public void ConsoleSprites_LoadPointFiltered_AtTheirArtSizes()
        {
            var expected = new (string name, int w, int h)[]
            {
                ("console_base", 360, 190), ("console_cable", 33, 81),
                ("key_arrow_up", 30, 14), ("key_arrow_down", 30, 14), ("key_close_up", 42, 13), ("key_close_down", 42, 13),
                ("key_open_up", 63, 16), ("key_open_down", 63, 16),
                ("key_arrow_hover", 30, 14), ("key_close_hover", 42, 13), ("key_open_hover", 63, 16),
                ("key_arrow_ring", 32, 16), ("key_close_ring", 44, 15), ("key_open_ring", 65, 18),
                ("monitor_frame", 480, 270), ("monitor_steel", 48, 48), ("monitor_glint", 12, 15)
            };
            foreach ((string name, int w, int h) in expected) AssertSprite(name, w, h);
            foreach (string file in new[] { "operators", "hostiles", "lore" })
            {
                AssertSprite("knob_" + file, 41, 41);
                AssertSprite("needle_" + file, 35, 14);
                AssertSprite("screen_" + file, 144, 77);
                AssertSprite("lamp_" + file + "_on", 3, 3);
                AssertSprite("lamp_" + file + "_off", 3, 3);
            }
        }

        private static void AssertSprite(string name, int width, int height)
        {
            Sprite sprite = Resources.Load<Sprite>("UI/IntelConsole/" + name);
            Assert.IsNotNull(sprite, name + " is missing");
            Assert.AreEqual(new Vector2(width, height), sprite.rect.size, name);
            Assert.AreEqual(FilterMode.Point, sprite.texture.filterMode, name + " should be point filtered");
        }

        [Test]
        public void Picker_IsTheConsoleAtFourTimesItsArt_AndStartsOnOperators()
        {
            Assert.IsTrue(Card.gameObject.activeInHierarchy);
            Assert.AreEqual(new Vector2(1440f, 760f), ((RectTransform)Card).sizeDelta);
            Assert.AreEqual(new Vector2(1440f, 760f), ((RectTransform)Card.Find("Console")).sizeDelta);
            Assert.AreEqual("OPERATORS", ScreenName);
            Assert.AreEqual("knob_operators", SpriteOf("Knob"));
            Assert.AreEqual("lamp_operators_on", SpriteOf("Lamp_operators"));
            Assert.AreEqual("lamp_hostiles_off", SpriteOf("Lamp_hostiles"));
        }

        [Test]
        public void ArrowKeys_TurnTheKnob_AndStopAtTheEnds()
        {
            Key("LeftKey").Tap();
            Assert.AreEqual("OPERATORS", ScreenName, "the knob stops at the first file");

            Key("RightKey").Tap();
            Assert.AreEqual("HOSTILES", ScreenName);
            Assert.AreEqual("knob_hostiles", SpriteOf("Knob"));
            Assert.AreEqual("needle_hostiles", SpriteOf("Needle"));
            Assert.AreEqual("screen_hostiles", SpriteOf("Screen"));
            Assert.AreEqual("lamp_hostiles_on", SpriteOf("Lamp_hostiles"));
            Assert.AreEqual("lamp_operators_off", SpriteOf("Lamp_operators"));

            Key("RightKey").Tap();
            Key("RightKey").Tap();
            Assert.AreEqual("LORE", ScreenName, "the knob stops at the last file");
            Assert.IsTrue(Key("RightKey").IsDown, "a tapped key shows its cap pressed");
        }

        [Test]
        public void ClickingAFilesName_TurnsTheKnobToIt()
        {
            Card.Find("Pick_lore").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("LORE", ScreenName);
            Assert.AreEqual("lamp_lore_on", SpriteOf("OpenLamp"));
        }

        [Test]
        public void Open_ZoomsIntoTheScreen_AndBackZoomsOutToThePicker()
        {
            Key("RightKey").Tap();
            Key("OpenKey").Tap();
            Transform monitor = canvas.transform.Find("ReclaimersIntelPanel/IntelMonitor");
            Assert.IsTrue(Card.gameObject.activeSelf, "the picker stays up while it zooms into its screen");
            Assert.IsTrue(monitor.gameObject.activeSelf, "the monitor waits under it, faded out");
            Assert.AreEqual(0f, monitor.GetComponent<CanvasGroup>().alpha);

            intel.HandleBack(); // Esc mid-zoom skips to the end
            Assert.IsFalse(Card.gameObject.activeSelf, "the picker gives way to the Hostiles files");
            Assert.AreEqual(Vector3.one, Card.localScale, "the picker is put back as it sits");
            Assert.AreEqual(1f, monitor.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual("lamp_hostiles_on", monitor.Find("ScreenMount/ChannelLamp_hostiles").GetComponent<Image>().sprite.name);
            Assert.AreEqual("lamp_operators_off", monitor.Find("ScreenMount/ChannelLamp_operators").GetComponent<Image>().sprite.name);

            intel.HandleBack(); // back: zooms out
            Assert.IsTrue(Card.gameObject.activeSelf);
            Assert.Greater(Card.localScale.x, 2f, "it starts zoomed in, its glass on the screen");
            intel.HandleBack(); // skip
            Assert.IsFalse(monitor.gameObject.activeSelf);
            Assert.AreEqual(Vector3.one, Card.localScale);
            Assert.AreEqual(Vector2.zero, ((RectTransform)Card).anchoredPosition);
            Assert.AreEqual("HOSTILES", ScreenName, "the picker comes back on the file that was open");
        }

        [Test]
        public void Zoom_LandsThePickersGlassOnTheMonitorScreen()
        {
            Key("OpenKey").Tap();
            var screen = (RectTransform)canvas.transform.Find("ReclaimersIntelPanel/IntelMonitor/ScreenMount/Screen");
            var glass = (RectTransform)Card.Find("Screen");
            // At the end of the grow, before the monitor fades in, the glass sits on the screen
            for (int i = 0; i < 37; i++) Step(0.01f);
            Vector3[] a = new Vector3[4], b = new Vector3[4];
            screen.GetWorldCorners(a);
            glass.GetWorldCorners(b);
            Vector3 screenCentre = (a[0] + a[2]) * 0.5f, glassCentre = (b[0] + b[2]) * 0.5f;
            Assert.Less(Vector3.Distance(screenCentre, glassCentre), 2f, "the centres meet");
            Assert.AreEqual(a[2].x - a[0].x, b[2].x - b[0].x, 60f, "the widths nearly match");
            intel.HandleBack();
        }

        private void Step(float seconds) =>
            typeof(ReclaimersIntelUI).GetMethod("ApplyZoom", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(intel, new object[] { Advance(seconds) });

        private float zoomClock;
        private float Advance(float seconds) => zoomClock += seconds;

        private static void Point(GameObject target, bool enter)
        {
            var pointer = new PointerEventData(null);
            if (enter) ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerExitHandler);
        }

        [Test]
        public void Hover_LightsKeysNamesAndOpen()
        {
            GameObject open = Card.Find("OpenKey").gameObject;
            Point(open, true);
            Assert.AreEqual("key_open_hover", SpriteOf("OpenKey"), "a hovered key lights up");
            Assert.IsTrue(Card.Find("OpenKey/HoverRing").gameObject.activeSelf, "and gets its ring");
            Point(open, false);
            Assert.AreEqual("key_open_up", SpriteOf("OpenKey"));
            Assert.IsFalse(Card.Find("OpenKey/HoverRing").gameObject.activeSelf);

            Point(Card.Find("Screen").gameObject, true);
            Assert.AreEqual("key_open_hover", SpriteOf("OpenKey"), "the screen opens too, so it lights OPEN");
            Point(Card.Find("Screen").gameObject, false);
            Assert.AreEqual("key_open_up", SpriteOf("OpenKey"));

            Text lore = Card.Find("Label_lore").GetComponent<Text>();
            Color dim = lore.color;
            Point(Card.Find("Pick_lore").gameObject, true);
            Assert.AreNotEqual(dim, lore.color, "a file's name lights under the pointer");
            Point(Card.Find("Pick_lore").gameObject, false);
            Assert.AreEqual(dim, lore.color);
        }
    }
}
