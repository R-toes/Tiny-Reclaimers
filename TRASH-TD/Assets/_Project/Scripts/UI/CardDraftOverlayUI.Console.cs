using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Systems;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The command console around the cards: hangar wall, title sign, squad counter, card bays, control deck and the
    // approval stamp. Everything is placed in pixels from the top-left of a 1920x1080 "stage" centred on the screen.
    public partial class CardDraftOverlayUI
    {
        private const float StageWidth = 1920f;
        private const float StageHeight = 1080f;
        private const float StageBleed = 600f;      // wall and deck run this far past the stage on other aspect ratios
        private const float CardsLeft = 60f;
        private const float CardsTop = 265f;
        private const float BayWidth = 414f;
        private const float BayHeight = 626f;
        private const float BayRaise = 9f;          // the bay's centre sits this far above its card's
        private const float DeckTop = 872f;

        private static readonly Color METAL = new Color(0.17f, 0.20f, 0.26f, 1f);
        private static readonly Color METAL_HI = new Color(0.30f, 0.35f, 0.43f, 1f);
        private static readonly Color METAL_LO = new Color(0.07f, 0.085f, 0.115f, 1f);
        private static readonly Color LAMP_AMBER = new Color(0.98f, 0.72f, 0.16f, 1f);
        private static readonly Color LAMP_RED = new Color(0.92f, 0.27f, 0.24f, 1f);

        /// <summary>An indicator light: a lens in a dark socket with a halo while lit.</summary>
        private sealed class Lamp
        {
            public Image halo;
            public Image lens;
            public Image shine;

            public void Set(Color color, bool lit)
            {
                halo.enabled = lit;
                halo.color = new Color(color.r, color.g, color.b, 0.55f);
                shine.enabled = lit;
                shine.color = Color.Lerp(color, Color.white, 0.75f);
                lens.color = lit ? color : Color.Lerp(color, Color.black, 0.78f);
            }
        }

        private sealed class Bay
        {
            public RectTransform back;
            public RectTransform front;
            public GameObject selection;    // glow and frame behind the selected card
            public Text status;
            public Lamp lamp;
            public GameObject clampRoot;
            public readonly RectTransform[] clamps = new RectTransform[4];
        }

        private sealed class Switch
        {
            public RectTransform knob;
            public Lamp lamp;
            public Text name;
            public Text state;

            public void Set(bool on)
            {
                knob.anchoredPosition = new Vector2(9f, on ? -10f : -40f);
                lamp.Set(ACCENT_BRIGHT, on);
                name.color = on ? STAT_VALUE_COLOR : STAT_LABEL_COLOR;
                state.text = on ? "ON" : "OFF";
                state.color = on ? ACCENT_BRIGHT : STAT_LABEL_COLOR;
            }
        }

        private static readonly float[] ClampRestX = { -4f, 384f, -4f, 384f };

        private RectTransform stageRect;
        private readonly Bay[] bays = new Bay[3];
        private RectTransform titleSign;
        private RectTransform squadSign;
        private Image squadGlow;
        private RectTransform deckRoot;
        private GameObject rerollSection;
        private GameObject tacticalSection;
        private GameObject systemSection;
        private readonly Lamp[] rerollLamps = new Lamp[CardDraftSystem.STARTING_REROLLS];
        private ConsoleKey rerollKey;
        private ConsoleKey confirmKey;
        private ConsoleKey minimizeKey;
        private Image confirmGlow;
        private Switch oddsSwitch;
        private Switch skipSwitch;
        private RectTransform stampRect;
        private Image flyerImage;
        private int deckCountBeforePick;

        // ============================
        // Building
        // ============================

        private void BuildStage(Transform parent)
        {
            var stage = new GameObject("Stage", typeof(RectTransform));
            stage.transform.SetParent(parent, false);
            stageRect = (RectTransform)stage.transform;
            PositionRT(stageRect, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(StageWidth, StageHeight));
        }

        private static Image Box(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            Image image = CreatePlainImage(parent, name, color);
            PlaceTopLeft(image, x, y, width, height);
            return image;
        }

        private Image Shape(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            Image image = CreateShape(parent, name, color, GetPlateShapeSprite());
            PlaceTopLeft(image, x, y, width, height);
            return image;
        }

        private Text Label(Transform parent, string name, string value, int size, float x, float y, float width,
            float height, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            Text text = MakeText(parent, name, value, size, alignment, color);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            PlaceTopLeft(text, x, y, width, height);
            return text;
        }

        /// <summary>A bevelled steel plate with a dark outline. Returns its face, for children placed from its corner.</summary>
        private Image SteelPlate(Transform parent, string name, float x, float y, float width, float height,
            Color face, Color highlight, Color shadow)
        {
            Image edge = Shape(parent, name, x - 3f, y - 3f, width + 6f, height + 6f, CARD_INK);
            Image plate = Shape(edge.transform, "Face", 3f, 3f, width, height, face);
            Box(plate.transform, "Top", 8f, 0f, width - 16f, 3f, highlight);
            Box(plate.transform, "Left", 0f, 8f, 3f, height - 16f, highlight);
            Box(plate.transform, "Bottom", 8f, height - 3f, width - 16f, 3f, shadow);
            Box(plate.transform, "Right", width - 3f, 8f, 3f, height - 16f, shadow);
            return plate;
        }

        private Image SteelPlate(Transform parent, string name, float x, float y, float width, float height)
        {
            return SteelPlate(parent, name, x, y, width, height, METAL, METAL_HI, METAL_LO);
        }

        private void Screw(Transform parent, float x, float y)
        {
            Box(parent, "Screw", x, y, 15f, 15f, Color.white).sprite = GetScrewSprite();
        }

        private Lamp CreateLamp(Transform parent, float centreX, float centreY, float size)
        {
            var lamp = new Lamp();
            lamp.halo = Box(parent, "Halo", centreX - size * 2f, centreY - size * 2f, size * 4f, size * 4f, Color.clear);
            lamp.halo.sprite = GetGlowSprite();
            float half = size * 0.5f;
            Shape(parent, "Socket", centreX - half - 3f, centreY - half - 3f, size + 6f, size + 6f, CARD_INK);
            lamp.lens = Box(parent, "Lens", centreX - half, centreY - half, size, size, Color.black);
            lamp.shine = Box(parent, "Shine", centreX - half + 3f, centreY - half + 2f, size * 0.3f, size * 0.22f, Color.white);
            return lamp;
        }

        private Image Stripes(Transform parent, float x, float y, float width, float height, Color tint)
        {
            Image stripes = Box(parent, "HazardStripes", x, y, width, height, tint);
            stripes.sprite = GetStripeSprite();
            stripes.type = Image.Type.Tiled;
            return stripes;
        }

        /// <summary>The wall of a deployment bay: steel panels, two pipes and a work lamp over each card bay.</summary>
        private void BuildHangarWall(Transform stage)
        {
            var wallTop = new Color(0.115f, 0.14f, 0.185f, 1f);
            float left = -StageBleed;
            float width = StageWidth + StageBleed * 2f;

            Box(stage, "WallAbove", left, -StageBleed, width, StageBleed, wallTop);
            Image wall = Box(stage, "Wall", left, 0f, width, DeckTop - 6f, Color.white);
            wall.sprite = GetWallSprite();

            for (float x = -480f; x <= 2400f; x += 240f)
            {
                Box(stage, "Seam", x, -StageBleed, 4f, StageBleed + DeckTop - 6f, new Color(0f, 0f, 0f, 0.55f));
                Box(stage, "SeamLight", x + 4f, -StageBleed, 3f, StageBleed + DeckTop - 6f, new Color(1f, 1f, 1f, 0.06f));
                foreach (float y in new[] { 150f, 300f, 560f, 820f })
                {
                    Screw(stage, x + 14f, y);
                    Screw(stage, x + 211f, y);
                }
            }

            var pipes = new[]
            {
                (y: 16f, height: 20f, color: new Color(0.24f, 0.29f, 0.36f, 1f)),
                (y: 44f, height: 10f, color: new Color(0.42f, 0.30f, 0.16f, 1f))
            };
            foreach (var pipe in pipes)
            {
                Box(stage, "PipeEdge", left, pipe.y - 3f, width, pipe.height + 6f, CARD_INK);
                Box(stage, "Pipe", left, pipe.y, width, pipe.height, pipe.color);
                Box(stage, "PipeLight", left, pipe.y + 2f, width, 3f, Color.Lerp(pipe.color, Color.white, 0.3f));
                for (float x = -550f; x < 2500f; x += 330f)
                {
                    Box(stage, "Bracket", x, pipe.y - 5f, 22f, pipe.height + 10f, METAL_HI);
                }
            }

            var warm = new Color(1f, 0.84f, 0.55f, 1f);
            foreach (float centre in new[] { 255f, 675f, 1095f })
            {
                Image cone = Box(stage, "LightCone", centre - 250f, 86f, 500f, 234f, warm);
                cone.sprite = GetLightConeSprite();
                Box(stage, "LampStem", centre - 3f, 54f, 6f, 18f, CARD_INK);
                SteelPlate(stage, "LampHood", centre - 40f, 70f, 80f, 16f, METAL_HI,
                    new Color(0.55f, 0.62f, 0.72f, 1f), METAL);
                Box(stage, "LampGlow", centre - 46f, 44f, 92f, 92f, new Color(warm.r, warm.g, warm.b, 0.7f)).sprite = GetGlowSprite();
                Box(stage, "Bulb", centre - 26f, 86f, 52f, 6f, new Color(1f, 0.92f, 0.72f, 1f));
            }

            Stripes(stage, left, 858f, width, 8f, new Color(0.55f, 0.55f, 0.55f, 1f));
        }

        private void BuildTitleSign(Transform stage)
        {
            Image sign = SteelPlate(stage, "TitleSign", 355f, 98f, 640f, 100f,
                new Color(0.055f, 0.07f, 0.10f, 1f), METAL_HI, METAL_LO);
            titleSign = (RectTransform)sign.transform.parent;
            Screw(sign.transform, 8f, 8f);
            Screw(sign.transform, 617f, 8f);
            Screw(sign.transform, 8f, 77f);
            Screw(sign.transform, 617f, 77f);

            titleText = Label(sign.transform, "Title", "SELECT OPERATOR", 32, 20f, 18f, 600f, 36f, STAT_VALUE_COLOR);
            waveInfoText = Label(sign.transform, "WaveInfo", "INCOMING WAVE 1/?", 16, 20f, 64f, 600f, 20f, LAMP_AMBER);
            CreateLamp(sign.transform, 148f, 74f, 12f).Set(LAMP_AMBER, true);
        }

        private void BuildSquadCounter(Transform stage)
        {
            squadGlow = Box(stage, "SquadGlow", 1600f, -6f, 300f, 140f, Color.clear);
            squadGlow.sprite = GetGlowSprite();

            Image plate = SteelPlate(stage, "SquadCounter", 1640f, 36f, 220f, 56f);
            squadSign = (RectTransform)plate.transform.parent;

            Sprite icon = GameplayHUDUI.LoadIconSprite("icon_squad");
            if (icon != null)
            {
                Image image = Box(plate.transform, "Icon", 14f, 12f, 32f, 32f, Color.white);
                image.sprite = icon;
                image.preserveAspect = true;
            }
            deckCountText = Label(plate.transform, "DeckCount", "SQUAD 0/8", 14, 54f, 0f, 160f, 56f,
                STAT_VALUE_COLOR, TextAnchor.MiddleLeft);
        }

        /// <summary>The recesses the cards stand in, drawn behind them.</summary>
        private void BuildBayBacks(Transform container)
        {
            for (int i = 0; i < 3; i++)
            {
                var bay = new Bay();
                bays[i] = bay;
                bay.back = CreateBayRoot(container, $"Bay_{i}");

                Shape(bay.back, "Edge", 0f, 0f, BayWidth, BayHeight, CARD_INK);
                Shape(bay.back, "Recess", 3f, 3f, BayWidth - 6f, BayHeight - 6f, new Color(0.05f, 0.065f, 0.09f, 1f));
                Box(bay.back, "RailLeft", 3f, 34f, 6f, 580f, METAL);
                Box(bay.back, "RailRight", BayWidth - 9f, 34f, 6f, 580f, METAL);

                var selection = new GameObject("Selection", typeof(RectTransform));
                selection.transform.SetParent(bay.back, false);
                PlaceTopLeft(selection.transform, 0f, 0f, BayWidth, BayHeight);
                bay.selection = selection;
                Box(selection.transform, "Glow", -93f, 17f, 600f, 600f,
                    new Color(ACCENT_BRIGHT.r, ACCENT_BRIGHT.g, ACCENT_BRIGHT.b, 0.3f)).sprite = GetGlowSprite();
                CreateFrame(selection.transform, 0f, 3f, ACCENT_BRIGHT);

                // The slot the card came up through
                Box(bay.back, "Slot", 32f, 608f, 350f, 14f, CARD_INK);
                Box(bay.back, "SlotLip", 38f, 612f, 338f, 4f, METAL);
            }
        }

        /// <summary>Each bay's name plate with its status lamp, and the clamps that lock onto the selected card.</summary>
        private void BuildBayFronts(Transform container)
        {
            for (int i = 0; i < 3; i++)
            {
                Bay bay = bays[i];
                bay.front = CreateBayRoot(container, $"BayFront_{i}");

                var clampRoot = new GameObject("Clamps", typeof(RectTransform));
                clampRoot.transform.SetParent(bay.front, false);
                PlaceTopLeft(clampRoot.transform, 0f, 0f, BayWidth, BayHeight);
                bay.clampRoot = clampRoot;
                for (int c = 0; c < 4; c++)
                {
                    Image clamp = SteelPlate(clampRoot.transform, $"Clamp_{c}", ClampRestX[c], c < 2 ? 132f : 462f, 34f, 62f,
                        METAL_HI, new Color(0.55f, 0.62f, 0.72f, 1f), METAL);
                    Box(clamp.transform, "Light", c % 2 == 0 ? 6f : 22f, 12f, 6f, 38f, ACCENT_BRIGHT);
                    bay.clamps[c] = (RectTransform)clamp.transform.parent;
                }

                Image header = SteelPlate(bay.front, "Header", 52f, -10f, 310f, 30f);
                Label(header.transform, "Number", $"BAY 0{i + 1}", 12, 14f, 0f, 120f, 30f, STAT_VALUE_COLOR, TextAnchor.MiddleLeft);
                bay.status = Label(header.transform, "Status", "STANDBY", 12, 120f, 0f, 150f, 30f, LAMP_AMBER, TextAnchor.MiddleRight);
                bay.lamp = CreateLamp(header.transform, 291f, 15f, 14f);
                SetBayState(i, false, false);
            }
        }

        private static RectTransform CreateBayRoot(Transform container, string name)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(container, false);
            var rect = (RectTransform)root.transform;
            PositionRT(rect, new Vector2((rect.GetSiblingIndex() - 1) * (CardWidth + CardSpacing), BayRaise),
                new Vector2(0.5f, 0.5f), new Vector2(BayWidth, BayHeight));
            return rect;
        }

        /// <summary>The metal deck along the bottom that every control is mounted in.</summary>
        private void BuildControlDeck(Transform stage)
        {
            var deck = new GameObject("ControlDeck", typeof(RectTransform));
            deck.transform.SetParent(stage, false);
            deckRoot = (RectTransform)deck.transform;
            PlaceTopLeft(deckRoot, 0f, DeckTop, StageWidth, StageHeight - DeckTop);

            // Children are placed from the deck's top-left corner
            float height = StageHeight - DeckTop;
            float left = -StageBleed;
            float width = StageWidth + StageBleed * 2f;
            Box(deckRoot, "Lip", left, -6f, width, 6f, CARD_INK);
            Box(deckRoot, "Metal", left, 0f, width, height + StageBleed, METAL);
            Box(deckRoot, "Edge", left, 0f, width, 4f, METAL_HI);
            Stripes(deckRoot, left, height - 12f, width, 12f, Color.white);

            foreach (float x in new[] { 440f, 760f, 1320f })
            {
                Box(deckRoot, "Groove", x, 4f, 4f, 192f, METAL_LO);
                Box(deckRoot, "GrooveLight", x + 4f, 4f, 2f, 192f, METAL_HI);
            }
            foreach (float x in new[] { 14f, 411f, 456f, 731f, 776f, 1291f, 1336f, 1891f })
            {
                Screw(deckRoot, x, 14f);
                Screw(deckRoot, x, 166f);
            }

            BuildRerollControls(CreateDeckSection("RerollSection", out rerollSection));
            BuildTacticalControls(CreateDeckSection("TacticalSection", out tacticalSection));
            BuildSystemSwitches(CreateDeckSection("SystemSection", out systemSection));
            BuildAuthorizeButton(deckRoot);
        }

        private Transform CreateDeckSection(string name, out GameObject section)
        {
            section = new GameObject(name, typeof(RectTransform));
            section.transform.SetParent(deckRoot, false);
            PlaceTopLeft(section.transform, 0f, 0f, StageWidth, StageHeight - DeckTop);
            return section.transform;
        }

        private void BuildRerollControls(Transform parent)
        {
            Label(parent, "ChargesLabel", "REROLL CHARGES", 11, 50f, 24f, 240f, 14f, STAT_LABEL_COLOR, TextAnchor.MiddleLeft);
            for (int i = 0; i < rerollLamps.Length; i++) rerollLamps[i] = CreateLamp(parent, 300f + i * 40f, 31f, 18f);

            rerollButton = CreateConsoleButton(parent, "RerollButton", "REROLL", 50f, 66f, 350f, 84f,
                new Color(0.93f, 0.60f, 0.13f, 1f), CARD_INK, 22, out rerollKey);
            rerollButton.onClick.AddListener(OnRerollClicked);
            AttachKeyFeedback(rerollButton, new Color(1f, 0.85f, 0.35f, 1f));
            Label(parent, "RerollHint", "R", 10, 50f, 174f, 350f, 12f, STAT_LABEL_COLOR);
        }

        private void BuildTacticalControls(Transform parent)
        {
            Label(parent, "TacticalLabel", "TACTICAL", 11, 480f, 30f, 246f, 14f, STAT_LABEL_COLOR);

            skipButton = CreateConsoleButton(parent, "SkipButton", "SKIP", 480f, 66f, 110f, 84f,
                new Color(0.40f, 0.43f, 0.50f, 1f), STAT_VALUE_COLOR, 14, out _);
            skipButton.onClick.AddListener(OnSkipClicked);
            AttachKeyFeedback(skipButton, Color.white);

            // MAP minimizes the draft; it is there in dev mode and player mode alike
            minimizeButton = CreateConsoleButton(parent, "MinimizeDraftButton", "MAP", 616f, 66f, 110f, 84f,
                new Color(0.30f, 0.36f, 0.46f, 1f), STAT_VALUE_COLOR, 14, out minimizeKey);
            minimizeButton.onClick.AddListener(() => StartCoroutine(MinimizeAfterClick()));
            AttachKeyFeedback(minimizeButton, Color.white);
            Label(parent, "MapHint", "M", 10, 616f, 174f, 110f, 12f, STAT_LABEL_COLOR);
        }

        private void BuildSystemSwitches(Transform parent)
        {
            Label(parent, "SystemLabel", "SYSTEM", 11, 800f, 30f, 480f, 14f, STAT_LABEL_COLOR);
            oddsSwitch = CreateSwitch(parent, "DraftOddsToggle", "DRAFT ODDS", 806f, 70f, ToggleDraftOdds);
            skipSwitch = CreateSwitch(parent, "SkipAnimationToggle", "SKIP ANIM", 1056f, 70f, ToggleSkipCardAnimation);
            RefreshOddsVisibility();
            RefreshSkipAnimationToggle();
        }

        private void BuildAuthorizeButton(Transform parent)
        {
            Stripes(parent, 1360f, 24f, 500f, 150f, Color.white);
            Shape(parent, "Well", 1376f, 40f, 468f, 118f, CARD_INK);
            confirmGlow = Box(parent, "ConfirmGlow", 1360f, -14f, 500f, 220f, Color.clear);
            confirmGlow.sprite = GetGlowSprite();

            confirmButton = CreateConsoleButton(parent, "ConfirmButton", "AWAITING SELECTION", 1394f, 56f, 432f, 76f,
                new Color(0.20f, 0.72f, 0.42f, 1f), CARD_INK, 26, out confirmKey);
            confirmButtonText = confirmKey.GetComponentInChildren<Text>();
            confirmButton.onClick.AddListener(OnConfirmClicked);
            confirmButton.interactable = false;
            AttachKeyFeedback(confirmButton, ACCENT_BRIGHT);
            Label(parent, "ConfirmHint", "ENTER", 10, 1360f, 180f, 500f, 12f, STAT_LABEL_COLOR);
        }

        /// <summary>A push button: a dark well, the cap's side wall and its face (moved by <see cref="ConsoleKey"/>).</summary>
        private Button CreateConsoleButton(Transform parent, string name, string caption, float x, float y,
            float width, float height, Color color, Color ink, int fontSize, out ConsoleKey key)
        {
            Image well = Shape(parent, name, x - 8f, y - 8f, width + 16f, height + 22f, CARD_INK);
            well.raycastTarget = true;
            var button = well.gameObject.AddComponent<Button>();

            var capObject = new GameObject("Cap", typeof(RectTransform));
            capObject.transform.SetParent(well.transform, false);
            var cap = (RectTransform)capObject.transform;
            PlaceTopLeft(cap, 8f, 8f, width, height);

            Image side = Shape(cap, "Side", 0f, 10f, width, height, color);
            Image face = Shape(cap, "Face", 0f, 0f, width, height, color);
            Image topLight = Box(face.transform, "TopLight", 10f, 4f, width - 20f, 4f, color);
            Box(face.transform, "BottomShade", 10f, height - 8f, width - 20f, 4f, new Color(0f, 0f, 0f, 0.2f));

            Text label = MakeText(face.transform, "Label", caption, fontSize, TextAnchor.MiddleCenter, ink);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = fontSize;
            label.lineSpacing = 1.3f;
            PlaceTopLeft(label, 10f, 8f, width - 20f, height - 16f);

            key = well.gameObject.AddComponent<ConsoleKey>();
            key.Bind(button, face.rectTransform, face, side, topLight, label, color, ink);
            return button;
        }

        /// <summary>Hover glow and sounds; the cap does the moving, so the well doesn't grow or shrink.</summary>
        private MenuButtonFeedback AttachKeyFeedback(Button button, Color glow)
        {
            MenuButtonFeedback feedback = AttachFeedback(button, glow, 1f);
            feedback.pressScale = 1f;
            feedback.hoverBrighten = 0f;
            feedback.pressDarken = 0f;
            return feedback;
        }

        /// <summary>A flip switch with a lamp, its name and ON / OFF.</summary>
        private Switch CreateSwitch(Transform parent, string name, string caption, float x, float y, Action onClick)
        {
            Image hitArea = Box(parent, name, x, y, 240f, 74f, Color.clear);
            hitArea.raycastTarget = true;
            var button = hitArea.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => onClick());
            // No glow outline: on this invisible hit area it would draw a solid block
            MenuButtonFeedback feedback = AttachKeyFeedback(button, ACCENT_BRIGHT);
            feedback.glowOutline = null;
            feedback.hoverScale = 1.04f;

            var toggle = new Switch();
            Image body = SteelPlate(hitArea.transform, "Body", 0f, 0f, 46f, 74f, METAL_LO, METAL, CARD_INK);
            Box(body.transform, "Track", 17f, 12f, 12f, 50f, CARD_INK);
            Image knob = Shape(body.transform, "Knob", 9f, 10f, 28f, 24f, CARD_INK);
            Image knobFace = Shape(knob.transform, "Face", 2f, 2f, 24f, 20f, new Color(0.72f, 0.77f, 0.84f, 1f));
            for (int i = 0; i < 3; i++) Box(knobFace.transform, "Grip", 3f, 4f + i * 6f, 18f, 2f, METAL);
            toggle.knob = knob.rectTransform;

            toggle.lamp = CreateLamp(hitArea.transform, 70f, 20f, 12f);
            toggle.name = Label(hitArea.transform, "Name", caption, 12, 90f, 12f, 150f, 16f, STAT_VALUE_COLOR, TextAnchor.MiddleLeft);
            toggle.state = Label(hitArea.transform, "State", "OFF", 10, 90f, 36f, 80f, 14f, STAT_LABEL_COLOR, TextAnchor.MiddleLeft);
            return toggle;
        }

        // ============================
        // State
        // ============================

        /// <summary>Bays follow their cards: a hand with fewer than three cards shows fewer bays.</summary>
        private void PlaceBays()
        {
            for (int i = 0; i < 3; i++)
            {
                Bay bay = bays[i];
                if (bay == null) continue;
                bool used = cardPanels[i].activeSelf;
                bay.back.gameObject.SetActive(used);
                bay.front.gameObject.SetActive(used);
                if (!used) continue;
                bay.back.anchoredPosition = bay.front.anchoredPosition = cardSlots[i] + new Vector2(0f, BayRaise);
            }
        }

        /// <summary>STANDBY (amber), SELECTED (green, clamps closed) or BLOCKED (red: the deck can't take it).</summary>
        private void SetBayState(int index, bool selected, bool blocked)
        {
            Bay bay = bays[index];
            if (bay == null || bay.status == null) return;

            Color color = !selected ? LAMP_AMBER : blocked ? LAMP_RED : ACCENT_BRIGHT;
            bay.status.text = !selected ? "STANDBY" : blocked ? "BLOCKED" : "SELECTED";
            bay.status.color = color;
            bay.lamp.Set(color, true);
            bay.selection.SetActive(selected);
            if (selected && !bay.clampRoot.activeSelf) SlideClamps(bay, 22f); // they close in from outside
            bay.clampRoot.SetActive(selected);
        }

        private static void SlideClamps(Bay bay, float outward)
        {
            for (int c = 0; c < 4; c++)
            {
                RectTransform clamp = bay.clamps[c];
                float rest = ClampRestX[c] - 3f; // the plate's outline sits 3 px outside its face
                clamp.anchoredPosition = new Vector2(rest + (c % 2 == 0 ? -outward : outward), clamp.anchoredPosition.y);
            }
        }

        private void RefreshBayStates()
        {
            DraftCard selected = GetSelectedOfferedCard();
            bool blocked = selected != null && playerDeck != null && !playerDeck.CanAcceptCard(selected);
            for (int i = 0; i < 3; i++) SetBayState(i, i == selectedCardIndex, blocked);
        }

        /// <summary>Closes the clamps and pulses the light around AUTHORIZE (called every frame).</summary>
        private void AnimateConsole()
        {
            float ease = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            foreach (Bay bay in bays)
            {
                if (bay == null || !bay.clampRoot.activeSelf) continue;
                float outward = Mathf.Abs(bay.clamps[1].anchoredPosition.x - (ClampRestX[1] - 3f));
                SlideClamps(bay, Mathf.Lerp(outward, 0f, ease));
            }

            if (confirmGlow != null && confirmButton != null)
            {
                float alpha = confirmButton.interactable ? 0.22f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f)) : 0f;
                confirmGlow.color = new Color(ACCENT_BRIGHT.r, ACCENT_BRIGHT.g, ACCENT_BRIGHT.b, alpha);
            }
        }

        private void SetRerollLamps(int remaining)
        {
            for (int i = 0; i < rerollLamps.Length; i++) rerollLamps[i]?.Set(LAMP_AMBER, i < remaining);
        }

        private void ShowSquadCount(int count)
        {
            if (deckCountText == null) return;
            deckCountText.text = $"SQUAD {count}/{PlayerDeck.MAX_DECK_SIZE}";
            deckCountText.color = count >= PlayerDeck.MAX_DECK_SIZE ? LAMP_RED : STAT_VALUE_COLOR;
        }

        // ============================
        // Approval: stamp the picked card and send it to the squad
        // ============================

        private void BuildApprovalStamp(Transform stage)
        {
            var green = ACCENT_BRIGHT;
            Image stamp = Shape(stage, "ApprovalStamp", 0f, 0f, 372f, 132f, new Color(0.02f, 0.08f, 0.047f, 0.85f));
            stampRect = stamp.rectTransform;
            PositionRT(stampRect, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(372f, 132f));
            stampRect.pivot = new Vector2(0.5f, 0.5f);
            CreateFrame(stamp.transform, 5f, 6f, green);
            CreateFrame(stamp.transform, 16f, 2f, green);
            Label(stamp.transform, "Deploy", "DEPLOY", 36, 0f, 22f, 372f, 46f, green);
            Label(stamp.transform, "Approved", "APPROVED", 30, 0f, 72f, 372f, 40f, green);

            flyerImage = CreatePlainImage(stage, "SquadFlyer", Color.white);
            flyerImage.preserveAspect = true;
            PositionRT(flyerImage, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(96f, 96f));
            ResetApproval();
        }

        private void ResetApproval()
        {
            if (stampRect != null) stampRect.gameObject.SetActive(false);
            if (flyerImage != null) flyerImage.gameObject.SetActive(false);
            if (squadGlow != null) squadGlow.color = Color.clear;
        }

        /// <summary>
        /// The stamp slams onto the picked card, then its operator flies to the squad counter, which ticks up as it
        /// lands. The caller fades the overlay out afterwards.
        /// </summary>
        private IEnumerator ApprovalRoutine(int picked)
        {
            const float slamTime = 0.12f;
            const float holdTime = 0.22f;
            const float flightTime = 0.34f;

            RectTransform card = cardRects[picked];
            ShowSquadCount(deckCountBeforePick);
            confirmButtonText.text = "DEPLOYING...";
            confirmKey.SetDisabledColor(null);
            confirmButton.interactable = true; // stays lit; the overlay no longer takes input
            if (bays[picked] != null)
            {
                bays[picked].lamp.Set(ACCENT_BRIGHT, true);
                bays[picked].status.text = "APPROVED";
                bays[picked].status.color = ACCENT_BRIGHT;
            }

            Vector2 cardCentre = stageRect.InverseTransformPoint(card.position);
            stampRect.gameObject.SetActive(true);
            stampRect.SetAsLastSibling();
            stampRect.anchoredPosition = cardCentre;
            stampRect.localRotation = Quaternion.Euler(0f, 0f, 11f);

            float t = 0f;
            while (t < slamTime)
            {
                t += Time.unscaledDeltaTime;
                stampRect.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, EaseInCubic(Mathf.Clamp01(t / slamTime)));
                yield return null;
            }
            stampRect.localScale = Vector3.one;
            PlaySfx(clickClip, 0.55f); // the thud
            cardFeedbacks[picked].Punch();

            yield return new WaitForSecondsRealtime(holdTime);

            Sprite portrait = portraitImages[picked].sprite;
            Vector2 from = cardCentre + new Vector2(0f, 90f);
            Vector2 to = stageRect.InverseTransformPoint(squadSign.TransformPoint(squadSign.rect.center));
            var control = new Vector2((from.x + to.x) * 0.5f, to.y + 40f);
            if (portrait != null)
            {
                flyerImage.sprite = portrait;
                flyerImage.gameObject.SetActive(true);
                flyerImage.rectTransform.SetAsLastSibling();
            }

            t = 0f;
            while (t < flightTime)
            {
                t += Time.unscaledDeltaTime;
                float k = EaseInOutCubic(Mathf.Clamp01(t / flightTime));
                flyerImage.rectTransform.anchoredPosition =
                    Vector2.Lerp(Vector2.Lerp(from, control, k), Vector2.Lerp(control, to, k), k);
                flyerImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.8f, 0.5f, k);
                yield return null;
            }

            flyerImage.gameObject.SetActive(false);
            if (playerDeck != null) ShowSquadCount(playerDeck.CardCount);
            squadGlow.color = new Color(ACCENT_BRIGHT.r, ACCENT_BRIGHT.g, ACCENT_BRIGHT.b, 0.6f);
            deckCountText.color = ACCENT_BRIGHT;
        }
    }
}
