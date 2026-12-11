using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The operator and enemy dossiers as a command inspection bay (concept "Command Inspection Bay", approved 2026-12-11):
    // - Command bar: logo, RECLAIMERS' INTEL with NERC FIELD COMMAND // UNIT (THREAT) INSPECTION, angled OPERATORS /
    //   ENEMIES / LORE tabs, a blinking link status, < BACK and CLOSE.
    // - Roster rail on the left: portraits grouped by class (archetype; unmet enemies last, as UNIDENTIFIED, so the group
    //   doesn't give them away). It folds to a slim rail (the < button or Tab), and the bay takes the space.
    // - Inspection bay: the unit standing on a holo pad over a perspective floor, with a scan line, its class written large
    //   behind it, a ruler, corner brackets and the < UNIT 02 / 26 > browse controls (with its stars at the current tier).
    //   Enemies stand in a containment cell instead: bars and a hazard stripe.
    // - Data column on the right (ReclaimersIntelUI.InspectionData.cs): identity, stats at a glance, skill and range together,
    //   and the field notes behind a button.
    // - Status bar: the keys, and the unit's status. Scanlines over everything.
    // Operators are green, enemies red: every piece of the frame is registered with a tint role and recoloured per dossier.
    public partial class ReclaimersIntelUI
    {
        private const float BodyTop = HeaderHeight + 24f;                                       // 88
        private const float StatusBarHeight = 36f;
        private const float BodyHeight = GalleryHeight - BodyTop - 20f - StatusBarHeight;      // 836
        private const float BodyPadX = 28f;
        private const float BodyGap = 24f;
        private const float RailOpenWidth = 336f;
        private const float RailClosedWidth = 56f;
        private const float DataWidth = 620f;
        private const float DataX = GalleryWidth - BodyPadX - DataWidth;                       // 1112
        private const float RosterSlideDuration = 0.22f;
        private const float RosterInnerWidth = RailOpenWidth - 36f;                             // 300
        private const int RosterColumns = 4;
        private const float RosterTileGap = 7f;
        private const float RosterTileWidth = 69f;
        private const float RosterTileHeight = 62f;
        private const float RosterPortrait = 48f;
        private const float PadCenterY = 196f;                                                  // from the bay's bottom
        private const float SpriteFeetY = 186f;

        // ── Tints: every themed piece names a role, and the dossier picks the colour ──

        private enum Tint { Accent, Bright, Label, Body, Panel, Raised, Button, Deep, Card, Header, Ink }

        private static Color Rgb(int hex, float alpha = 1f) =>
            new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, alpha);

        private static readonly Color NotesAmber = Rgb(0xFFC040);
        private static readonly Color NotesAmberText = Rgb(0xFFDB85);
        private static readonly Color AlarmRed = Rgb(0xFF4D4D);

        /// <summary>A role's colour in the current dossier (computed, so no static field depends on another's order).</summary>
        private Color Tinted(Tint tint, float alpha = 1f)
        {
            bool hostile = Hostile;
            Color color = tint switch
            {
                Tint.Accent => hostile ? Rgb(0xF2545C) : Rgb(0x2ED173),
                Tint.Bright => hostile ? Rgb(0xFF8C80) : Rgb(0x52FFA3),
                Tint.Label => hostile ? Rgb(0xD98A86) : Rgb(0x73C78F),
                Tint.Body => hostile ? Rgb(0xF2D3D0) : Rgb(0xC7EBD1),
                Tint.Panel => hostile ? Rgb(0x1E080A) : Rgb(0x061A10),
                Tint.Raised => hostile ? Rgb(0x2A1012) : Rgb(0x0C2A18),
                Tint.Button => hostile ? Rgb(0x2A0B0E) : Rgb(0x072414),
                Tint.Deep => hostile ? Rgb(0x0D0305) : Rgb(0x030D07),
                Tint.Card => hostile ? Rgb(0x140507) : Rgb(0x04120B),
                Tint.Header => hostile ? Rgb(0x220809) : Rgb(0x062012),
                _ => hostile ? Rgb(0x170608) : Rgb(0x04120B)
            };
            color.a *= alpha;
            return color;
        }

        private readonly List<(Graphic graphic, Tint tint, float alpha)> themed = new List<(Graphic, Tint, float)>();
        private readonly List<(Button button, Tint tint, float alpha)> themedButtons = new List<(Button, Tint, float)>();

        /// <summary>Colours a persistent graphic now and on every dossier change. (Rebuilt pieces pick their colour when built.)</summary>
        private T Themed<T>(T graphic, Tint tint, float alpha = 1f) where T : Graphic
        {
            themed.Add((graphic, tint, alpha));
            graphic.color = Tinted(tint, alpha);
            return graphic;
        }

        private Button ThemedButton(Button button, Tint fill, float alpha = 1f)
        {
            themedButtons.Add((button, fill, alpha));
            SetButtonFill(button, Tinted(fill, alpha));
            return button;
        }

        private void SetButtonFill(Button button, Color fill)
        {
            button.GetComponent<Image>().color = fill;
            MenuButtonFeedback feedback = button.GetComponent<MenuButtonFeedback>();
            if (feedback == null) return;
            feedback.SetBaseColor(fill);
            feedback.glowColor = Tinted(Tint.Bright, 0.9f);
        }

        private void ApplyInspectionTheme()
        {
            foreach ((Graphic graphic, Tint tint, float alpha) item in themed)
                if (item.graphic != null) item.graphic.color = Tinted(item.tint, item.alpha);
            foreach ((Button button, Tint tint, float alpha) item in themedButtons)
                if (item.button != null) SetButtonFill(item.button, Tinted(item.tint, item.alpha));
            if (galleryOutline != null) galleryOutline.effectColor = Tinted(Tint.Accent, 0.45f);
        }

        // ── Pieces ──

        private Outline galleryOutline;
        private readonly Button[] dossierTabs = new Button[3];
        private Text gallerySubtitle;
        private Image linkDot;
        private Text linkText;

        private RectTransform rosterRail;
        private CanvasGroup railOpenGroup;
        private CanvasGroup railClosedGroup;
        private Text rosterTitle;
        private Text rosterCountText;
        private Text railVerticalText;
        private ScrollRect rosterScroll;
        private RectTransform rosterContent;
        private readonly List<float> tileTops = new List<float>();
        private bool rosterShown = true;
        private float rosterT = 1f;

        private RectTransform stageRect;
        private Image stageSprite;
        private Image spriteGlow;
        private Text stageWatermark;
        private Image padRing;
        private Image scanBeam;
        private GameObject cellBars;
        private GameObject cellHazard;
        private Text bayLeftLabel;
        private Text bayRightLabel;
        private Text bayCursor;
        private Text stageCounter;
        private RectTransform browseStars;
        private Button prevButton;
        private Button nextButton;
        private float inspectionTime;

        private Text statusKeysText;
        private Text statusUnitText;

        // ─────────────────────────────────────────────────────
        //  Building
        // ─────────────────────────────────────────────────────

        /// <summary>Restyles the plain card from CreateCard as the command frame, then builds the rail, bay, data column and bars.</summary>
        private void BuildInspection()
        {
            Themed(galleryCard.GetComponent<Image>(), Tint.Card);
            galleryOutline = galleryCard.GetComponent<Outline>();
            foreach (Transform child in galleryCard)
            {
                if (child.name == "CornerBracket") Themed(child.GetComponent<Image>(), Tint.Bright);
                else if (child.name == "Header") Themed(child.GetComponent<Image>(), Tint.Header);
            }
            Themed(galleryHeaderLine, Tint.Accent, 0.45f);

            // A wide glow behind everything, off-centre like a lamp over the bay
            Image glow = CreateImage(galleryCard, "AmbientGlow", Color.white);
            glow.sprite = RadialGlowSprite();
            glow.raycastTarget = false;
            PlaceTopLeft(glow.rectTransform, GalleryWidth * 0.45f - 900f, GalleryHeight * 0.6f - 560f, 1800f, 1120f);
            glow.transform.SetAsFirstSibling();
            Themed(glow, Tint.Accent, 0.10f);

            BuildCommandBar();
            BuildRosterRail();
            BuildBay();
            BuildDataColumn();   // ReclaimersIntelUI.InspectionData
            BuildStatusBar();

            Image scanlines = CreateImage(galleryCard, "Scanlines", new Color(0f, 0f, 0f, 0.18f));
            scanlines.sprite = ScanlineSprite();
            scanlines.type = Image.Type.Tiled;
            scanlines.raycastTarget = false;
            SetStretch(scanlines.rectTransform);

            LayoutInspection(1f);
        }

        private void BuildCommandBar()
        {
            Image logo = CreateImage(galleryCard, "Logo", Color.white);
            logo.sprite = LogoSprite(28);
            logo.raycastTarget = false;
            PlaceTopLeft(logo.rectTransform, BodyPadX, 18f, 28f, 28f);
            Themed(logo, Tint.Accent);

            galleryTitle.text = "RECLAIMERS' INTEL";
            galleryTitle.fontSize = 16;
            PlaceTopLeft(galleryTitle.rectTransform, BodyPadX + 42f, 12f, 300f, 22f);
            Themed(galleryTitle, Tint.Bright);
            gallerySubtitle = CreateText(galleryCard, string.Empty, 8, TextAnchor.MiddleLeft, Color.white);
            PlaceTopLeft(gallerySubtitle.rectTransform, BodyPadX + 42f, 38f, 340f, 14f);
            Themed(gallerySubtitle, Tint.Label);

            string[] tabs = { "OPERATORS", "ENEMIES", "LORE" };
            float x = BodyPadX + 42f + 296f + 40f;
            for (int i = 0; i < tabs.Length; i++)
            {
                float width = tabs[i].Length * 11f + 52f;
                Button tab = CreateButtonObject(galleryCard, "DossierTab_" + tabs[i], Color.white);
                Image shape = tab.GetComponent<Image>();
                shape.sprite = SlantSprite(Mathf.RoundToInt(width), 40, 10);
                PlaceTopLeft(tab.GetComponent<RectTransform>(), x, 12f, width, 40f);
                Text label = CreateText(tab.transform, tabs[i], 11, TextAnchor.MiddleCenter, Color.white);
                SetStretch(label.rectTransform);
                int index = i;
                tab.onClick.AddListener(() => { if (index != (int)dossier || index == 2) OpenDossier(index); });
                AttachFeedback(tab, SfxId.UiConfirm, AccentBright).hoverScale = 1.04f;
                dossierTabs[i] = tab;
                x += width + 6f;
            }

            linkDot = CreateImage(galleryCard, "LinkDot", Color.white);
            linkDot.raycastTarget = false;
            linkText = CreateText(galleryCard, string.Empty, 8, TextAnchor.MiddleLeft, Color.white);
            Themed(linkText, Tint.Label);

            Button closeButton = CreateFramedButton(galleryCard, "CloseButton", "CLOSE", 10, SfxId.UiBack);
            PlaceTopLeft(closeButton.GetComponent<RectTransform>(), GalleryWidth - BodyPadX - 120f, 10f, 120f, 44f);
            closeButton.onClick.AddListener(Close);
            Button backButton = CreateFramedButton(galleryCard, "BackButton", "< BACK", 10, SfxId.UiBack);
            PlaceTopLeft(backButton.GetComponent<RectTransform>(), GalleryWidth - BodyPadX - 252f, 10f, 120f, 44f);
            backButton.onClick.AddListener(ShowChoice);
        }

        /// <summary>A dark button with a thin accent frame and a label, all following the dossier's colours.</summary>
        private Button CreateFramedButton(Transform parent, string objectName, string label, int fontSize, SfxId sound,
            Tint fill = Tint.Button, Tint text = Tint.Label)
        {
            Button button = CreateButtonObject(parent, objectName, Color.white);
            AddFrame(button.transform, Tint.Accent, 0.45f);
            Text caption = CreateText(button.transform, label, fontSize, TextAnchor.MiddleCenter, Color.white);
            SetStretch(caption.rectTransform);
            Themed(caption, text);
            AttachFeedback(button, sound, AccentBright);
            ThemedButton(button, fill);
            return button;
        }

        /// <summary>A 2 px hollow frame filling <paramref name="parent"/>, themed.</summary>
        private Image AddFrame(Transform parent, Tint tint, float alpha)
        {
            Image frame = CreateFrame(parent, Color.white);
            return Themed(frame, tint, alpha);
        }

        /// <summary>A 2 px hollow frame filling <paramref name="parent"/> in a fixed colour.</summary>
        private static Image CreateFrame(Transform parent, Color color)
        {
            Image frame = CreateImage(parent, "Frame", color);
            frame.sprite = FrameSprite();
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.5f; // the 3 px border drawn 2 px wide
            frame.raycastTarget = false;
            SetStretch(frame.rectTransform);
            return frame;
        }

        private void BuildRosterRail()
        {
            Image rail = CreateImage(galleryCard, "RosterRail", Color.white);
            rail.gameObject.AddComponent<RectMask2D>();
            Themed(rail, Tint.Deep, 0.7f);
            rosterRail = rail.rectTransform;
            AddFrame(rosterRail, Tint.Accent, 0.25f);

            // Open: title, count, hide button and the grouped portraits
            RectTransform open = CreateRect(rosterRail, "Open");
            open.anchorMin = open.anchorMax = new Vector2(0f, 1f);
            open.pivot = new Vector2(0f, 1f);
            open.sizeDelta = new Vector2(RailOpenWidth, BodyHeight);
            open.anchoredPosition = Vector2.zero;
            railOpenGroup = open.gameObject.AddComponent<CanvasGroup>();

            rosterTitle = Themed(CreateText(open, string.Empty, 11, TextAnchor.MiddleLeft, Color.white), Tint.Bright);
            PlaceTopLeft(rosterTitle.rectTransform, 18f, 16f, 160f, 24f);
            rosterCountText = Themed(CreateText(open, string.Empty, 9, TextAnchor.MiddleLeft, Color.white), Tint.Label);
            PlaceTopLeft(rosterCountText.rectTransform, 168f, 16f, 100f, 24f);
            Button hide = CreateFramedButton(open, "HideRoster", "<", 11, SfxId.UiClick, Tint.Button, Tint.Bright);
            PlaceTopLeft(hide.GetComponent<RectTransform>(), RailOpenWidth - 18f - 36f, 13f, 36f, 30f);
            hide.onClick.AddListener(ToggleRoster);

            GameObject scrollObject = new GameObject("RosterScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollObject.transform.SetParent(open, false);
            RectTransform viewport = scrollObject.GetComponent<RectTransform>();
            PlaceTopLeft(viewport, 18f, 56f, RosterInnerWidth + 10f, BodyHeight - 56f - 14f);
            scrollObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // catches the mouse wheel
            rosterContent = CreateRect(viewport, "Content");
            rosterContent.anchorMin = rosterContent.anchorMax = new Vector2(0f, 1f);
            rosterContent.pivot = new Vector2(0f, 1f);
            rosterContent.sizeDelta = new Vector2(RosterInnerWidth, 0f);
            rosterScroll = scrollObject.GetComponent<ScrollRect>();
            rosterScroll.content = rosterContent;
            rosterScroll.viewport = viewport;
            rosterScroll.horizontal = false;
            rosterScroll.movementType = ScrollRect.MovementType.Clamped;
            rosterScroll.scrollSensitivity = 40f;
            AttachThemedScrollbar(rosterScroll);

            // Closed: a > button and the roster's name running down the rail
            RectTransform closed = CreateRect(rosterRail, "Closed");
            closed.anchorMin = closed.anchorMax = new Vector2(0f, 1f);
            closed.pivot = new Vector2(0f, 1f);
            closed.sizeDelta = new Vector2(RailClosedWidth, BodyHeight);
            closed.anchoredPosition = Vector2.zero;
            railClosedGroup = closed.gameObject.AddComponent<CanvasGroup>();
            Button show = CreateFramedButton(closed, "ShowRoster", ">", 11, SfxId.UiClick, Tint.Button, Tint.Bright);
            PlaceTopLeft(show.GetComponent<RectTransform>(), 10f, 14f, 36f, 30f);
            show.onClick.AddListener(ToggleRoster);
            railVerticalText = Themed(CreateText(closed, string.Empty, 9, TextAnchor.MiddleLeft, Color.white), Tint.Label);
            RectTransform vertical = railVerticalText.rectTransform;
            vertical.anchorMin = vertical.anchorMax = new Vector2(0f, 1f);
            vertical.pivot = Vector2.zero;
            vertical.sizeDelta = new Vector2(BodyHeight - 90f, 20f);
            vertical.anchoredPosition = new Vector2(RailClosedWidth * 0.5f - 10f, -66f);
            vertical.localRotation = Quaternion.Euler(0f, 0f, -90f); // reads top to bottom
        }

        /// <summary>AttachScrollbar, with its track and handle following the dossier's colour.</summary>
        private void AttachThemedScrollbar(ScrollRect scroll)
        {
            AttachScrollbar(scroll);
            ThemeScrollbar(scroll);
        }

        /// <summary>A scroll view's existing scrollbar follows the dossier's colour.</summary>
        private void ThemeScrollbar(ScrollRect scroll)
        {
            Scrollbar bar = scroll.verticalScrollbar;
            Themed(bar.GetComponent<Image>(), Tint.Accent, 0.12f);
            Themed(bar.handleRect.GetComponent<Image>(), Tint.Accent, 0.55f);
        }

        private void BuildBay()
        {
            Image bay = CreateImage(galleryCard, "InspectionBay", Color.white);
            bay.gameObject.AddComponent<RectMask2D>();
            Themed(bay, Tint.Deep);
            stageRect = bay.rectTransform;

            Image light = BayImage("Light", RadialGlowSprite(), Tint.Accent, 0.22f);
            Anchor(light.rectTransform, new Vector2(-0.1f, -0.26f), new Vector2(1.1f, 0.70f));

            Image floor = BayImage("FloorGrid", PerspectiveGridSprite(), Tint.Accent, 0.65f);
            AnchorBottom(floor.rectTransform, 0f, 0f, 1024f, 420f);

            cellBars = BayImage("CellBars", BarsSprite(), Tint.Accent, 0.06f).gameObject;
            Image bars = cellBars.GetComponent<Image>();
            bars.type = Image.Type.Tiled;
            SetStretch(bars.rectTransform);

            // The class or archetype, huge and faint, running up the left side
            stageWatermark = Themed(CreateText(stageRect, string.Empty, 96, TextAnchor.MiddleRight, Color.white), Tint.Accent, 0.07f);
            stageWatermark.raycastTarget = false;
            stageWatermark.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform mark = stageWatermark.rectTransform;
            mark.anchorMin = mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(1f, 0f);
            mark.sizeDelta = new Vector2(BodyHeight - 110f, 110f);
            mark.anchoredPosition = new Vector2(22f + 110f, -70f);
            mark.localRotation = Quaternion.Euler(0f, 0f, 90f); // reads bottom to top

            // Ruler down the right side
            Image ruler = BayImage("Ruler", RulerSprite(), Tint.Accent, 0.5f);
            ruler.type = Image.Type.Tiled;
            RectTransform rulerRect = ruler.rectTransform;
            rulerRect.anchorMin = new Vector2(1f, 0f);
            rulerRect.anchorMax = new Vector2(1f, 1f);
            rulerRect.pivot = new Vector2(1f, 0.5f);
            rulerRect.offsetMin = new Vector2(-22f - 14f, 120f);
            rulerRect.offsetMax = new Vector2(-22f, -90f);
            Image rulerEdge = BayImage("RulerEdge", null, Tint.Accent, 0.35f);
            RectTransform edge = rulerEdge.rectTransform;
            edge.anchorMin = new Vector2(1f, 0f);
            edge.anchorMax = new Vector2(1f, 1f);
            edge.offsetMin = new Vector2(-22f - 2f, 120f);
            edge.offsetMax = new Vector2(-22f, -90f);

            // The holo pad: glow, ring (pulsing) and a dashed inner ring
            Image padGlow = BayImage("PadGlow", RingGlowSprite(620, 170), Tint.Accent, 0.45f);
            AnchorBottom(padGlow.rectTransform, 0f, PadCenterY - 85f, 620f, 170f);
            padRing = BayImage("PadRing", RingSprite(460, 92, 3f, false), Tint.Bright, 0.75f);
            AnchorBottom(padRing.rectTransform, 0f, PadCenterY - 46f, 460f, 92f);
            Image padDash = BayImage("PadDash", RingSprite(320, 56, 2f, true), Tint.Bright, 0.45f);
            AnchorBottom(padDash.rectTransform, 0f, PadCenterY - 28f, 320f, 56f);

            spriteGlow = BayImage("SpriteGlow", RadialGlowSprite(), Tint.Bright, 0.10f);
            AnchorBottom(spriteGlow.rectTransform, 0f, SpriteFeetY - 40f, 520f, 520f);

            stageSprite = CreateImage(stageRect, "Sprite", Color.white);
            stageSprite.raycastTarget = false;
            stageSprite.preserveAspect = true;
            RectTransform sprite = stageSprite.rectTransform;
            sprite.anchorMin = sprite.anchorMax = new Vector2(0.5f, 0f);
            sprite.pivot = new Vector2(0.5f, 0f);
            sprite.anchoredPosition = new Vector2(0f, SpriteFeetY);

            scanBeam = BayImage("ScanBeam", BeamSprite(), Tint.Bright, 0.8f);
            RectTransform beam = scanBeam.rectTransform;
            beam.anchorMin = new Vector2(0.08f, 1f);
            beam.anchorMax = new Vector2(0.92f, 1f);
            beam.pivot = new Vector2(0.5f, 0.5f);
            beam.sizeDelta = new Vector2(0f, 2f);

            cellHazard = CreateHazardStripe(stageRect, "HazardStripe").gameObject;
            Image hazard = cellHazard.GetComponent<Image>();
            hazard.raycastTarget = false;
            hazard.color = new Color(hazard.color.r, hazard.color.g, hazard.color.b, 0.85f);
            RectTransform stripe = hazard.rectTransform;
            stripe.anchorMin = Vector2.zero;
            stripe.anchorMax = new Vector2(1f, 0f);
            stripe.pivot = new Vector2(0.5f, 0f);
            stripe.sizeDelta = new Vector2(0f, 16f);
            stripe.anchoredPosition = Vector2.zero;

            AddCornerBrackets(stageRect, 34f, 3f, Color.white, 12f);
            foreach (Transform child in stageRect)
                if (child.name == "CornerBracket") Themed(child.GetComponent<Image>(), Tint.Bright);
            AddFrame(stageRect, Tint.Accent, 0.3f);

            // Top labels: BAY 02 // SUBJECT LOCKED ........ SCAN COMPLETE _
            bayLeftLabel = Themed(CreateText(stageRect, string.Empty, 9, TextAnchor.MiddleLeft, Color.white), Tint.Label);
            AnchorRow(bayLeftLabel.rectTransform, 0f, 0.62f, 60f, 0f, 28f, 20f);
            bayRightLabel = Themed(CreateText(stageRect, string.Empty, 9, TextAnchor.MiddleRight, Color.white), Tint.Bright);
            AnchorRow(bayRightLabel.rectTransform, 0.62f, 1f, 0f, 78f, 28f, 20f);
            bayCursor = Themed(CreateText(stageRect, "_", 9, TextAnchor.MiddleRight, Color.white), Tint.Bright);
            AnchorRow(bayCursor.rectTransform, 1f, 1f, -76f, 60f, 28f, 20f);

            // Browse: [<]  stars / UNIT 02 / 26  [>]
            prevButton = CreateArrowButton("Previous", true);
            nextButton = CreateArrowButton("Next", false);
            browseStars = CreateRect(stageRect, "Stars");
            browseStars.anchorMin = browseStars.anchorMax = new Vector2(0.5f, 0f);
            browseStars.pivot = new Vector2(0.5f, 0f);
            browseStars.sizeDelta = new Vector2(200f, 18f);
            browseStars.anchoredPosition = new Vector2(0f, 69f);
            stageCounter = Themed(CreateText(stageRect, string.Empty, 10, TextAnchor.MiddleCenter, Color.white), Tint.Label);
            RectTransform counter = stageCounter.rectTransform;
            counter.anchorMin = counter.anchorMax = new Vector2(0.5f, 0f);
            counter.pivot = new Vector2(0.5f, 0.5f);
            counter.sizeDelta = new Vector2(260f, 16f);
        }

        private Image BayImage(string objectName, Sprite sprite, Tint tint, float alpha)
        {
            Image image = CreateImage(stageRect, objectName, Color.white);
            image.sprite = sprite;
            image.raycastTarget = false;
            return Themed(image, tint, alpha);
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        /// <summary>Centred horizontally on the parent's bottom edge, <paramref name="y"/> above it.</summary>
        private static void AnchorBottom(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>
        /// A row <paramref name="top"/> below the parent's top, spanning the anchors <paramref name="fromX"/> to
        /// <paramref name="toX"/> (fractions of the width) inset by <paramref name="left"/> and <paramref name="right"/>.
        /// </summary>
        private static void AnchorRow(RectTransform rect, float fromX, float toX, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(fromX, 1f);
            rect.anchorMax = new Vector2(toX, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private Button CreateArrowButton(string objectName, bool left)
        {
            Button button = CreateButtonObject(stageRect, objectName, Color.white);
            Image border = button.GetComponent<Image>();
            border.sprite = ArrowTabSprite(56, 48, left);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(56f, 48f);

            Image fill = CreateImage(rect, "Fill", Color.white);
            fill.sprite = ArrowTabSprite(52, 44, left);
            fill.raycastTarget = false;
            fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            fill.rectTransform.sizeDelta = new Vector2(52f, 44f);
            Themed(fill, Tint.Button);
            Text arrow = Themed(CreateText(rect, left ? "<" : ">", 14, TextAnchor.MiddleCenter, Color.white), Tint.Bright);
            SetStretch(arrow.rectTransform);

            button.onClick.AddListener(() => StepEntry(left ? -1 : 1));
            AttachFeedback(button, SfxId.UiClick, AccentBright);
            ThemedButton(button, Tint.Accent, 0.45f);
            return button;
        }

        private void BuildStatusBar()
        {
            Image bar = Themed(CreateImage(galleryCard, "StatusBar", Color.white), Tint.Deep);
            bar.raycastTarget = false;
            PlaceTopLeft(bar.rectTransform, 2f, GalleryHeight - StatusBarHeight - 2f, GalleryWidth - 4f, StatusBarHeight);
            Image rule = Themed(CreateImage(galleryCard, "StatusRule", Color.white), Tint.Accent, 0.25f);
            PlaceTopLeft(rule.rectTransform, 2f, GalleryHeight - StatusBarHeight - 2f, GalleryWidth - 4f, 2f);
            statusKeysText = Themed(CreateText(galleryCard, string.Empty, 8, TextAnchor.MiddleLeft, Color.white), Tint.Label);
            PlaceTopLeft(statusKeysText.rectTransform, BodyPadX, GalleryHeight - StatusBarHeight, 1000f, StatusBarHeight - 2f);
            statusUnitText = Themed(CreateText(galleryCard, string.Empty, 8, TextAnchor.MiddleRight, Color.white), Tint.Label);
            PlaceTopLeft(statusUnitText.rectTransform, GalleryWidth - BodyPadX - 600f, GalleryHeight - StatusBarHeight, 600f, StatusBarHeight - 2f);
        }

        // ─────────────────────────────────────────────────────
        //  Dossier: words and colours
        // ─────────────────────────────────────────────────────

        private void ApplyInspectionDossier()
        {
            gallerySubtitle.text = Hostile ? "NERC FIELD COMMAND // THREAT INSPECTION" : "NERC FIELD COMMAND // UNIT INSPECTION";
            linkText.text = Hostile ? "CONTAINMENT ACTIVE" : "SECURE LINK // NERC-07";
            float linkWidth = linkText.text.Length * 8f;
            float linkX = GalleryWidth - BodyPadX - 252f - 28f - linkWidth;
            PlaceTopLeft(linkText.rectTransform, linkX, 24f, linkWidth + 8f, 16f);
            PlaceTopLeft(linkDot.rectTransform, linkX - 18f, 28f, 8f, 8f);

            rosterTitle.text = Hostile ? "THREAT ROSTER" : "SQUAD ROSTER";
            PlaceTopLeft(rosterCountText.rectTransform, 18f + rosterTitle.text.Length * 11f + 10f, 16f, 100f, 24f);
            statusKeysText.text = "[TAB] ROSTER    [<][>] BROWSE    [1][2][3] " + (Hostile ? "DIFFICULTY" : "TIER") + "    [F] FIELD NOTES    [ESC] BACK";
            cellBars.SetActive(Hostile);
            cellHazard.SetActive(Hostile);

            ApplyInspectionTheme();
            for (int i = 0; i < dossierTabs.Length; i++)
            {
                bool active = i == (int)dossier;
                SetButtonFill(dossierTabs[i], active ? Tinted(Tint.Accent) : Tinted(Tint.Raised));
                dossierTabs[i].GetComponentInChildren<Text>().color = active ? Tinted(Tint.Ink) : Tinted(Tint.Label);
            }
            ApplyDataDossier(); // ReclaimersIntelUI.InspectionData
        }

        /// <summary>The bay's words, stars and counter for the selected file (null: none).</summary>
        private void ShowBay(IntelEntry entry)
        {
            string number = entry != null && entry.FileId.Length > 3 ? entry.FileId.Substring(3) : "--";
            if (entry == null)
            {
                bayLeftLabel.text = "NO SUBJECT";
                bayRightLabel.text = "STANDBY";
            }
            else if (!Hostile)
            {
                bayLeftLabel.text = "BAY " + number + " // SUBJECT LOCKED";
                bayRightLabel.text = "SCAN COMPLETE";
            }
            else
            {
                bayLeftLabel.text = "CELL " + number + (entry.Locked ? " // UNIDENTIFIED SIGNAL" : " // HOSTILE SPECIMEN");
                bayRightLabel.text = entry.Locked ? "SCAN INCOMPLETE" : "RESTRAINT FIELD 100%";
            }

            stageWatermark.text = entry == null ? string.Empty
                : entry.Locked ? UnknownText
                : entry.Operator != null ? entry.Operator.operatorClass.ToString().ToUpperInvariant()
                : ArchetypeLabel(entry.Enemy.archetype);
            FitPixelFont(stageWatermark, 96, stageWatermark.rectTransform.sizeDelta.x); // SPECIALIST: 10 letters at 72 px

            string counter = entry == null ? string.Empty
                : (Hostile ? "SPECIMEN " : "UNIT ") + (selectedIndex + 1).ToString("00") + " / " + filtered.Count.ToString("00");
            stageCounter.text = counter;
            bool stars = entry?.Operator != null;
            float half = Mathf.Max(60f, counter.Length * 5f) + 28f + 28f;
            stageCounter.rectTransform.anchoredPosition = new Vector2(0f, stars ? 54f : 68f);
            prevButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(-half, 68f);
            nextButton.GetComponent<RectTransform>().anchoredPosition = new Vector2(half, 68f);
            prevButton.gameObject.SetActive(filtered.Count > 1);
            nextButton.gameObject.SetActive(filtered.Count > 1);
            ShowBrowseStars(stars ? CurrentRarity(entry.Operator) : 0);

            statusUnitText.text = entry == null ? string.Empty
                : !Hostile ? "OPERATIVE STATUS: READY FOR DEPLOYMENT"
                : entry.Locked ? "SPECIMEN STATUS: UNIDENTIFIED"
                : "SPECIMEN STATUS: CONTAINED";
        }

        private void ShowBrowseStars(int count)
        {
            ClearChildren(browseStars);
            Sprite star = GameplayHUDUI.LoadIconSprite("icon_star");
            float width = count * 18f + Mathf.Max(0, count - 1) * 6f;
            for (int i = 0; i < count; i++)
            {
                Image image = CreateImage(browseStars, "Star", NotesAmber);
                image.sprite = star;
                image.preserveAspect = true;
                image.raycastTarget = false;
                PlaceTopLeft(image.rectTransform, 100f - width * 0.5f + i * 24f, 0f, 18f, 18f);
            }
        }

        // ─────────────────────────────────────────────────────
        //  Roster: grouped portraits
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// Fills the rail with the dossier's units grouped by class or archetype (unmet enemies last, as UNIDENTIFIED), and
        /// <see cref="filtered"/> with them in the same order, so browsing follows the rail.
        /// </summary>
        private void BuildRoster()
        {
            ClearChildren(rosterContent);
            tileButtons.Clear();
            tileTops.Clear();
            filtered.Clear();
            scrambled.Clear();

            var groups = new List<(string name, List<IntelEntry> entries)>();
            if (Hostile)
            {
                foreach (EnemyArchetype archetype in ArchetypeOrder)
                    groups.Add((ArchetypeLabel(archetype), Entries.FindAll(e => !e.Locked && e.Enemy.archetype == archetype)));
                groups.Add(("UNIDENTIFIED", Entries.FindAll(e => e.Locked)));
            }
            else
            {
                foreach (OperatorClass operatorClass in ClassOrder)
                    groups.Add((operatorClass.ToString().ToUpperInvariant(), Entries.FindAll(e => e.Operator.operatorClass == operatorClass)));
            }

            float y = 0f;
            foreach ((string name, List<IntelEntry> entries) group in groups)
            {
                if (group.entries.Count == 0) continue;
                Text title = CreateText(rosterContent, group.name, 8, TextAnchor.MiddleLeft, Tinted(Tint.Accent));
                PlaceTopLeft(title.rectTransform, 0f, y, 200f, 12f);
                string count = group.entries.Count.ToString();
                Text number = CreateText(rosterContent, count, 8, TextAnchor.MiddleRight, Tinted(Tint.Label));
                PlaceTopLeft(number.rectTransform, RosterInnerWidth - 40f, y, 40f, 12f);
                float ruleX = group.name.Length * 8f + 8f;
                Image rule = CreateImage(rosterContent, "Rule", Tinted(Tint.Accent, 0.25f));
                rule.raycastTarget = false;
                PlaceTopLeft(rule.rectTransform, ruleX, y + 5f, RosterInnerWidth - ruleX - count.Length * 8f - 8f, 1f);
                y += 12f + RosterTileGap;

                for (int i = 0; i < group.entries.Count; i++)
                {
                    float top = y + (i / RosterColumns) * (RosterTileHeight + RosterTileGap);
                    CreateRosterTile(group.entries[i], (i % RosterColumns) * (RosterTileWidth + RosterTileGap), top);
                    tileTops.Add(top);
                }
                int rows = (group.entries.Count + RosterColumns - 1) / RosterColumns;
                y += rows * RosterTileHeight + (rows - 1) * RosterTileGap + 14f;
            }

            rosterContent.sizeDelta = new Vector2(RosterInnerWidth, Mathf.Max(0f, y - 14f));
            rosterContent.anchoredPosition = Vector2.zero;
            string units = filtered.Count + (filtered.Count == 1 ? " UNIT" : " UNITS");
            rosterCountText.text = units;
            railVerticalText.text = rosterTitle.text + " // " + filtered.Count;
        }

        private void CreateRosterTile(IntelEntry entry, float x, float y)
        {
            int index = filtered.Count;
            filtered.Add(entry);

            Button tile = CreateButtonObject(rosterContent, "Tile_" + entry.Name, Tinted(Tint.Panel));
            PlaceTopLeft(tile.GetComponent<RectTransform>(), x, y, RosterTileWidth, RosterTileHeight);
            Image border = CreateFrame(tile.transform, Tinted(Tint.Accent, 0.18f));
            border.name = "Border";

            Image portrait = CreateImage(tile.transform, "Portrait", Color.white);
            portrait.raycastTarget = false;
            portrait.rectTransform.anchorMin = portrait.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            SetPixelSprite(portrait, entry.Frames.Length > 0 ? entry.Frames[0] : null, RosterPortrait, GetIntelSpriteReferenceWidth(entry));
            SetSilhouette(portrait, entry.Locked);

            tile.onClick.AddListener(() => SelectEntry(index));
            MenuButtonFeedback feedback = AttachFeedback(tile, SfxId.UiClick, AccentBright);
            feedback.hoverScale = 1.06f;
            feedback.glowColor = Tinted(Tint.Bright, 0.6f);
            tileButtons.Add(tile);
        }

        /// <summary>The selected tile: lit, with a bright frame and a glow; the rest rest dark.</summary>
        private void HighlightTile(int index)
        {
            for (int i = 0; i < tileButtons.Count; i++)
            {
                bool on = i == index;
                Button tile = tileButtons[i];
                SetButtonFill(tile, on ? Tinted(Tint.Raised) : Tinted(Tint.Panel));
                tile.GetComponent<MenuButtonFeedback>().glowColor = Tinted(Tint.Bright, 0.6f);
                SetGlow(tile, on);
                Transform border = tile.transform.Find("Border");
                if (border != null) border.GetComponent<Image>().color = on ? Tinted(Tint.Bright) : Tinted(Tint.Accent, 0.18f);
            }
        }

        private void ScrollToTile(int index)
        {
            if (index < 0 || index >= tileTops.Count) return;
            float viewHeight = rosterScroll.viewport.rect.height;
            float contentHeight = rosterContent.sizeDelta.y;
            if (contentHeight <= viewHeight) return;

            float top = tileTops[index];
            float bottom = top + RosterTileHeight;
            float scrollY = rosterContent.anchoredPosition.y;
            if (top - 20f < scrollY) scrollY = top - 20f; // room for the group's title above the first row
            else if (bottom > scrollY + viewHeight) scrollY = bottom - viewHeight + 8f;
            rosterContent.anchoredPosition = new Vector2(0f, Mathf.Clamp(scrollY, 0f, contentHeight - viewHeight));
        }

        /// <summary>The previous or next unit, wrapping round.</summary>
        private void StepEntry(int step)
        {
            if (filtered.Count == 0) return;
            int next = ((selectedIndex < 0 ? 0 : selectedIndex) + step + filtered.Count) % filtered.Count;
            SelectEntry(next);
            ScrollToTile(next);
        }

        // ─────────────────────────────────────────────────────
        //  Layout and motion
        // ─────────────────────────────────────────────────────

        /// <summary>Places the rail, bay and data column for a rail <paramref name="t"/> open (1) or folded (0).</summary>
        private void LayoutInspection(float t)
        {
            float railWidth = Mathf.Lerp(RailClosedWidth, RailOpenWidth, t);
            PlaceTopLeft(rosterRail, BodyPadX, BodyTop, railWidth, BodyHeight);
            float bayX = BodyPadX + railWidth + BodyGap;
            PlaceTopLeft(stageRect, bayX, BodyTop, DataX - BodyGap - bayX, BodyHeight);
            PlaceTopLeft(dataRoot, DataX, BodyTop, DataWidth, BodyHeight);

            railOpenGroup.alpha = Mathf.Clamp01(t * 1.6f - 0.6f);
            railOpenGroup.interactable = railOpenGroup.blocksRaycasts = t > 0.99f;
            railOpenGroup.gameObject.SetActive(t > 0f);
            railClosedGroup.alpha = Mathf.Clamp01(1f - t * 1.6f);
            railClosedGroup.interactable = railClosedGroup.blocksRaycasts = t < 0.01f;
            railClosedGroup.gameObject.SetActive(t < 1f);
        }

        private void ToggleRoster()
        {
            rosterShown = !rosterShown;
        }

        /// <summary>As big as the bay allows at a whole-number scale, clear of the labels above and the pad's edges.</summary>
        private float StageSpriteSize() => Mathf.Min(stageRect.sizeDelta.x * 0.6f, 470f);

        private void RefreshStageSprite()
        {
            if (selectedIndex < 0 || selectedIndex >= filtered.Count || playingFrames == null || playingFrames.Length == 0) return;
            SetPixelSprite(stageSprite, playingFrames[Mathf.Clamp(frameIndex, 0, playingFrames.Length - 1)], StageSpriteSize(),
                GetIntelSpriteReferenceWidth(filtered[selectedIndex]));
            PlaceSpriteGlow();
        }

        private void PlaceSpriteGlow()
        {
            float height = stageSprite.enabled ? stageSprite.rectTransform.sizeDelta.y : 0f;
            spriteGlow.gameObject.SetActive(stageSprite.enabled);
            spriteGlow.rectTransform.anchoredPosition = new Vector2(0f, SpriteFeetY + height * 0.5f - 260f);
        }

        /// <summary>The rail sliding, the pad's pulse, the scan line, the blinking cursor and link light, and the notes fading in.</summary>
        private void AnimateInspection(float dt)
        {
            if (!galleryCard.gameObject.activeSelf) return;
            inspectionTime += dt;

            float target = rosterShown ? 1f : 0f;
            if (rosterT != target)
            {
                rosterT = Mathf.MoveTowards(rosterT, target, dt / RosterSlideDuration);
                LayoutInspection(rosterT * rosterT * (3f - 2f * rosterT));
                if (rosterT == target) RefreshStageSprite(); // the bay's new width: the sprite's new whole-number scale
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(inspectionTime * Mathf.PI * 2f / 2.6f);
            padRing.color = Tinted(Tint.Bright, 0.75f * Mathf.Lerp(0.55f, 1f, pulse));

            float sweep = Mathf.PingPong(inspectionTime / 3.2f, 1f);
            scanBeam.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Lerp(0.06f, 0.88f, sweep) * BodyHeight);

            bayCursor.enabled = Mathf.Repeat(inspectionTime, 1f) < 0.61f;
            float blinkPeriod = Hostile ? 0.9f : 1.4f; // containment blinks faster, in alarm red
            bool lit = Mathf.Repeat(inspectionTime, blinkPeriod) / blinkPeriod < 0.61f;
            Color dot = Hostile ? AlarmRed : Tinted(Tint.Bright);
            dot.a = lit ? 1f : 0.2f;
            linkDot.color = dot;

            AnimateNotes(dt); // ReclaimersIntelUI.InspectionData
        }
    }
}
