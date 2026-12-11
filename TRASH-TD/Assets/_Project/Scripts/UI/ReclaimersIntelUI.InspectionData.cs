using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The inspection screen's data column, top to bottom (everything at a glance except the field notes):
    // - Identity: the class badge (cut corner, icon and class), the FILE line with the R-Ø7 badges, the name, and chips.
    // - COMBAT READOUT (THREAT READOUT): HP / ATK / DEF / RES as numbers over 20-segment bars, and the fact tiles. Operators
    //   show the stats at the tier picked in the loadout; enemies pick EASY / NORMAL / HARD here.
    // - LOADOUT (BEHAVIOUR): the attack range beside the skill. Operators pick BASE / UPG I / UPG II, which sets the stars,
    //   the stats, the range (upgrade tiles light up from their star) and the skill text for that tier.
    // - FIELD NOTES: a button opening the notes (and an enemy's sightings) as a dossier over this column (F, Esc closes).
    public partial class ReclaimersIntelUI
    {
        private const float IdentityHeight = 138f;
        private const float BadgeWidth = 92f;
        private const float IdentityX = BadgeWidth + 18f;
        private const float IdentityWidth = DataWidth - IdentityX;                                   // 510
        private const float ReadoutTop = IdentityHeight + 18f;                                        // 156
        private const float ReadoutHeight = 218f;
        private const float NotesButtonHeight = 56f;
        private const float LoadoutTop = ReadoutTop + ReadoutHeight + 18f;                            // 392
        private const float LoadoutHeight = BodyHeight - NotesButtonHeight - 18f - LoadoutTop;        // 370
        private const float PanelPad = 18f;
        private const float StatColumnWidth = (DataWidth - PanelPad * 2f - 22f) / 2f;                 // 281
        private const int StatSegments = 20;
        private const float RangeBoxWidth = 214f;
        private const float RangeBoxHeight = 170f;
        private const float SkillX = PanelPad + RangeBoxWidth + PanelPad;                             // 250
        private const float SkillWidth = DataWidth - PanelPad - SkillX;                               // 352
        private const float NotesFadeDuration = 0.16f;

        private static readonly string[] TierMarks = { "BASE", "UPG I", "UPG II" };
        private static readonly Color NotesPaper = Rgb(0x0D0903);
        private static readonly Color NotesInk = Rgb(0xF2DDB0);
        private static readonly Color NotesMetaInk = Rgb(0xC9A65A);
        private static readonly Color SlotPicked = Rgb(0x2B1F05);

        private sealed class StatCell
        {
            public Text Value;
            public readonly Image[] Segments = new Image[StatSegments];
        }

        private sealed class FactTile
        {
            public Image Root;
            public Text Label;
            public Text Value;
        }

        private sealed class TierSlot
        {
            public Button Button;
            public Image Frame;
            public Text Mark;
            public Text Label;
        }

        private RectTransform dataRoot;
        private Text classBadgeName;
        private Text classBadgeMark;
        private Image classBadgeIcon;
        private Text fileText;
        private Text nameText;
        private RectTransform chipRow;

        private Text readoutTitle;
        private Image readoutRule;
        private Text readoutTier;
        private readonly TierSlot[] difficultyButtons = new TierSlot[3];
        private readonly StatCell[] statCells = new StatCell[4];
        private readonly FactTile[] factTiles = new FactTile[4];

        private Text loadoutTitle;
        private Text loadoutHint;
        private Image loadoutRule;
        private RectTransform rangeGrid;
        private Text rangeReadout;
        private RectTransform rangeLegend;
        private readonly TierSlot[] tierSlots = new TierSlot[3];
        private Text skillTitle;
        private RectTransform skillHolder;
        private ScrollRect skillScroll;
        private Text abilityText;
        private string[] skillTiers = new string[3];
        private int tierCount;
        private int enemyDifficulty = 1; // kept while browsing, so enemies compare at one difficulty

        private Text notesButtonLabel;
        private RectTransform notesPanel;
        private CanvasGroup notesGroup;
        private Text notesTitle;
        private Text notesStamp;
        private Text notesMeta;
        private ScrollRect loreScroll;
        private Text loreText;
        private Text sightingsHeader;
        private Text sightedText;
        private bool notesOpen;
        private float notesFade = 1f;

        // ─────────────────────────────────────────────────────
        //  Building
        // ─────────────────────────────────────────────────────

        private void BuildDataColumn()
        {
            dataRoot = CreateRect(galleryCard, "DataColumn");
            BuildIdentity();
            BuildReadout();
            BuildLoadout();
            BuildNotesButton();
            BuildNotesPanel();
        }

        private void BuildIdentity()
        {
            Image badge = Themed(CreateImage(dataRoot, "ClassBadge", Color.white), Tint.Accent);
            badge.sprite = CutBottomRightSprite((int)BadgeWidth, (int)IdentityHeight, 20);
            badge.raycastTarget = false;
            PlaceTopLeft(badge.rectTransform, 0f, 0f, BadgeWidth, IdentityHeight);
            // The game's class icon in its own colours (a framed square: tinting it would turn it into a dark block), at 2x
            classBadgeIcon = CreateImage(badge.rectTransform, "Icon", Color.white);
            classBadgeIcon.preserveAspect = true;
            classBadgeIcon.raycastTarget = false;
            PlaceTopLeft(classBadgeIcon.rectTransform, (BadgeWidth - 64f) * 0.5f, 22f, 64f, 64f);
            classBadgeMark = Themed(CreateText(badge.rectTransform, "?", 32, TextAnchor.MiddleCenter, Color.white), Tint.Ink);
            PlaceTopLeft(classBadgeMark.rectTransform, 0f, 36f, BadgeWidth, 44f);
            classBadgeName = Themed(CreateText(badge.rectTransform, string.Empty, 8, TextAnchor.MiddleCenter, Color.white), Tint.Ink);
            classBadgeName.resizeTextForBestFit = true;
            classBadgeName.resizeTextMinSize = 6;
            classBadgeName.resizeTextMaxSize = 8;
            PlaceTopLeft(classBadgeName.rectTransform, 4f, 88f, BadgeWidth - 8f, 14f);

            fileText = Themed(CreateText(dataRoot, string.Empty, 9, TextAnchor.MiddleLeft, Color.white), Tint.Label);
            PlaceTopLeft(fileText.rectTransform, IdentityX, 0f, IdentityWidth - 110f, 34f);
            BuildClassificationCode(); // the C / B / T badges on the right of the FILE line

            Image glow = Themed(CreateImage(dataRoot, "NameGlow", Color.white), Tint.Bright, 0.07f);
            glow.sprite = RadialGlowSprite();
            glow.raycastTarget = false;
            PlaceTopLeft(glow.rectTransform, IdentityX - 40f, 30f, 480f, 84f);
            nameText = Themed(CreateText(dataRoot, string.Empty, 44, TextAnchor.MiddleLeft, Color.white), Tint.Bright);
            PlaceTopLeft(nameText.rectTransform, IdentityX, 46f, IdentityWidth, 52f);

            chipRow = CreateRect(dataRoot, "ChipRow");
            PlaceTopLeft(chipRow, IdentityX, 110f, IdentityWidth, 28f);
        }

        /// <summary>A panel with an accent border; <paramref name="cutCorner"/>: its top-right corner cut off.</summary>
        private RectTransform CreateDataPanel(string objectName, float y, float height, bool cutCorner)
        {
            Image border = Themed(CreateImage(dataRoot, objectName, Color.white), Tint.Accent, 0.3f);
            border.raycastTarget = false;
            PlaceTopLeft(border.rectTransform, 0f, y, DataWidth, height);
            Image fill = Themed(CreateImage(border.rectTransform, "Fill", Color.white), Tint.Panel);
            fill.raycastTarget = false;
            SetStretch(fill.rectTransform);
            fill.rectTransform.offsetMin = new Vector2(2f, 2f);
            fill.rectTransform.offsetMax = new Vector2(-2f, -2f);
            if (cutCorner)
            {
                border.sprite = CutTopRightSprite((int)DataWidth, (int)height, 18);
                fill.sprite = CutTopRightSprite((int)DataWidth - 4, (int)height - 4, 17);
            }
            return border.rectTransform;
        }

        private Text CreatePanelTitle(RectTransform panel, out Image rule)
        {
            Text title = Themed(CreateText(panel, string.Empty, 10, TextAnchor.MiddleLeft, Color.white), Tint.Accent);
            PlaceTopLeft(title.rectTransform, PanelPad, 14f, 300f, 18f);
            rule = Themed(CreateImage(panel, "Rule", Color.white), Tint.Accent, 0.3f);
            rule.raycastTarget = false;
            return title;
        }

        /// <summary>The header rule runs from after the title to <paramref name="rightReserve"/> short of the right edge.</summary>
        private static void PlacePanelRule(Image rule, Text title, float rightReserve)
        {
            float x = PanelPad + title.text.Length * title.fontSize + 10f;
            PlaceTopLeft(rule.rectTransform, x, 23f, Mathf.Max(0f, DataWidth - PanelPad - rightReserve - 10f - x), 1f);
        }

        private void BuildReadout()
        {
            RectTransform panel = CreateDataPanel("Readout", ReadoutTop, ReadoutHeight, true);
            readoutTitle = CreatePanelTitle(panel, out readoutRule);
            readoutTier = CreateText(panel, string.Empty, 9, TextAnchor.MiddleRight, NotesAmber);
            PlaceTopLeft(readoutTier.rectTransform, DataWidth - PanelPad - 160f, 14f, 160f, 18f);

            float x = DataWidth - PanelPad;
            for (int i = DifficultyLabels.Length - 1; i >= 0; i--)
            {
                float width = DifficultyLabels[i].Length * 8f + 20f;
                x -= width;
                difficultyButtons[i] = CreateSlot(panel, "Difficulty_" + DifficultyLabels[i], x, 9f, width, 28f, i);
                difficultyButtons[i].Mark.text = DifficultyLabels[i];
                difficultyButtons[i].Mark.fontSize = 8;
                SetStretch(difficultyButtons[i].Mark.rectTransform);
                x -= 4f;
            }

            string[] stats = { "HP", "ATK", "DEF", "RES" };
            for (int i = 0; i < stats.Length; i++)
            {
                float cellX = PanelPad + (i % 2) * (StatColumnWidth + 22f);
                float cellY = 42f + (i / 2) * 56f;
                Text label = Themed(CreateText(panel, stats[i], 10, TextAnchor.MiddleLeft, Color.white), Tint.Label);
                PlaceTopLeft(label.rectTransform, cellX, cellY + 4f, 100f, 20f);
                var cell = new StatCell
                {
                    Value = Themed(CreateText(panel, "0", 20, TextAnchor.MiddleRight, Color.white), Tint.Bright)
                };
                PlaceTopLeft(cell.Value.rectTransform, cellX + 80f, cellY, StatColumnWidth - 80f, 24f);
                float step = (StatColumnWidth + 3f) / StatSegments;
                for (int s = 0; s < StatSegments; s++)
                {
                    float left = Mathf.Round(s * step);
                    float right = Mathf.Round(s * step + step - 3f);
                    Image segment = CreateImage(panel, "Segment", Color.white);
                    segment.raycastTarget = false;
                    PlaceTopLeft(segment.rectTransform, cellX + left, cellY + 32f, right - left, 12f);
                    cell.Segments[s] = segment;
                }
                statCells[i] = cell;
            }

            for (int i = 0; i < factTiles.Length; i++)
            {
                var tile = new FactTile { Root = Themed(CreateImage(panel, "Fact", Color.white), Tint.Button) };
                tile.Root.raycastTarget = false;
                tile.Label = Themed(CreateText(tile.Root.rectTransform, string.Empty, 7, TextAnchor.MiddleCenter, Color.white), Tint.Label);
                tile.Value = Themed(CreateText(tile.Root.rectTransform, string.Empty, 13, TextAnchor.MiddleCenter, Color.white), Tint.Bright);
                factTiles[i] = tile;
            }
            LayoutFacts(3);
        }

        /// <summary>Spreads the first <paramref name="count"/> fact tiles across the readout and hides the rest.</summary>
        private void LayoutFacts(int count)
        {
            float width = (DataWidth - PanelPad * 2f - (count - 1) * 8f) / count;
            for (int i = 0; i < factTiles.Length; i++)
            {
                FactTile tile = factTiles[i];
                tile.Root.gameObject.SetActive(i < count);
                if (i >= count) continue;
                PlaceTopLeft(tile.Root.rectTransform, PanelPad + i * (width + 8f), 156f, width, 48f);
                PlaceTopLeft(tile.Label.rectTransform, 0f, 9f, width, 12f);
                PlaceTopLeft(tile.Value.rectTransform, 0f, 24f, width, 18f);
            }
        }

        private void BuildLoadout()
        {
            RectTransform panel = CreateDataPanel("Loadout", LoadoutTop, LoadoutHeight, false);
            loadoutTitle = CreatePanelTitle(panel, out loadoutRule);
            loadoutHint = Themed(CreateText(panel, string.Empty, 8, TextAnchor.MiddleRight, Color.white), Tint.Label);
            PlaceTopLeft(loadoutHint.rectTransform, DataWidth - PanelPad - 240f, 14f, 240f, 18f);

            Image box = Themed(CreateImage(panel, "RangeBox", Color.white), Tint.Deep);
            box.raycastTarget = false;
            PlaceTopLeft(box.rectTransform, PanelPad, 42f, RangeBoxWidth, RangeBoxHeight);
            rangeGrid = CreateRect(box.rectTransform, "RangeGrid");
            rangeGrid.anchorMin = rangeGrid.anchorMax = new Vector2(0.5f, 0.5f);
            rangeGrid.sizeDelta = new Vector2(RangeBoxWidth - 20f, RangeBoxHeight - 20f);
            rangeReadout = Themed(CreateText(panel, string.Empty, 8, TextAnchor.UpperLeft, Color.white), Tint.Label);
            rangeReadout.horizontalOverflow = HorizontalWrapMode.Wrap;
            rangeReadout.lineSpacing = 1.6f;
            PlaceTopLeft(rangeReadout.rectTransform, PanelPad, 42f + RangeBoxHeight + 12f, RangeBoxWidth, 30f);
            rangeLegend = CreateRect(panel, "RangeLegend");
            PlaceTopLeft(rangeLegend, PanelPad, 42f + RangeBoxHeight + 48f, RangeBoxWidth, 60f);

            float slotWidth = (SkillWidth - 16f) / 3f;
            for (int i = 0; i < tierSlots.Length; i++)
            {
                TierSlot slot = CreateSlot(panel, "Tier_" + TierMarks[i], SkillX + i * (slotWidth + 8f), 42f, slotWidth, 64f, i);
                slot.Mark.text = TierMarks[i];
                PlaceTopLeft(slot.Mark.rectTransform, 0f, 14f, slotWidth, 16f);
                slot.Label = CreateText(slot.Button.transform, string.Empty, 7, TextAnchor.MiddleCenter, Color.white);
                PlaceTopLeft(slot.Label.rectTransform, 0f, 38f, slotWidth, 12f);
                tierSlots[i] = slot;
            }

            skillTitle = CreateText(panel, string.Empty, 9, TextAnchor.MiddleLeft, NotesAmber);
            skillHolder = CreateRect(panel, "Skill");
            skillScroll = CreateTextScroll(skillHolder, "SkillScroll", new RectOffset(0, 14, 0, 6), 0f, out RectTransform content);
            abilityText = CreateNotesText(content, string.Empty, 10, Color.white);
            abilityText.lineSpacing = 1.8f;
            Themed(abilityText, Tint.Body);
            ThemeScrollbar(skillScroll); // CreateTextScroll already gave it one
        }

        /// <summary>A pick button (tier slot or difficulty): picked ones turn amber (<see cref="ShowSlotPicked"/>).</summary>
        private TierSlot CreateSlot(RectTransform parent, string objectName, float x, float y, float width, float height, int index)
        {
            var slot = new TierSlot { Button = CreateButtonObject(parent, objectName, Color.white) };
            PlaceTopLeft(slot.Button.GetComponent<RectTransform>(), x, y, width, height);
            slot.Frame = CreateFrame(slot.Button.transform, Color.white);
            slot.Mark = CreateText(slot.Button.transform, string.Empty, 12, TextAnchor.MiddleCenter, Color.white);
            slot.Button.onClick.AddListener(() => SetTier(index));
            AttachFeedback(slot.Button, SfxId.UiClick, NotesAmber);
            return slot;
        }

        private void ShowSlotPicked(TierSlot slot, bool picked)
        {
            SetButtonFill(slot.Button, picked ? SlotPicked : Tinted(Tint.Button));
            MenuButtonFeedback feedback = slot.Button.GetComponent<MenuButtonFeedback>();
            feedback.glowColor = new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.5f);
            feedback.glowAlways = picked;
            slot.Frame.color = picked ? NotesAmber : Tinted(Tint.Accent, Hostile ? 0.4f : 0.35f);
            Color text = picked ? NotesAmberText : Tinted(Tint.Label);
            slot.Mark.color = text;
            if (slot.Label != null) slot.Label.color = text;
        }

        private void BuildNotesButton()
        {
            Button button = CreateButtonObject(dataRoot, "FieldNotesButton", new Color(0.157f, 0.110f, 0.024f, 0.95f));
            PlaceTopLeft(button.GetComponent<RectTransform>(), 0f, BodyHeight - NotesButtonHeight, DataWidth, NotesButtonHeight);
            CreateFrame(button.transform, new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.55f));
            Image icon = CreateImage(button.transform, "Icon", NotesAmber);
            icon.sprite = DocumentIconSprite();
            icon.raycastTarget = false;
            PlaceTopLeft(icon.rectTransform, 20f, 16f, 24f, 24f);
            notesButtonLabel = CreateText(button.transform, string.Empty, 10, TextAnchor.MiddleLeft, NotesAmberText);
            PlaceTopLeft(notesButtonLabel.rectTransform, 60f, 0f, DataWidth - 200f, NotesButtonHeight);
            Text open = CreateText(button.transform, "[F] OPEN >", 8, TextAnchor.MiddleRight, NotesAmber);
            PlaceTopLeft(open.rectTransform, DataWidth - 20f - 120f, 0f, 120f, NotesButtonHeight);
            button.onClick.AddListener(() => OpenNotes(false));
            MenuButtonFeedback feedback = AttachFeedback(button, SfxId.UiConfirm, NotesAmber);
            feedback.hoverScale = 1.02f;
        }

        private void BuildNotesPanel()
        {
            Image paper = CreateImage(dataRoot, "FieldNotes", NotesPaper);
            notesPanel = paper.rectTransform;
            PlaceTopLeft(notesPanel, 0f, 0f, DataWidth, BodyHeight);
            notesGroup = paper.gameObject.AddComponent<CanvasGroup>();
            Image ruled = CreateImage(notesPanel, "Ruled", new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.04f));
            ruled.sprite = RuledPaperSprite();
            ruled.type = Image.Type.Tiled;
            ruled.raycastTarget = false;
            PlaceTopLeft(ruled.rectTransform, 2f, 54f, DataWidth - 4f, BodyHeight - 56f);
            CreateFrame(notesPanel, new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.7f));

            Image bar = CreateImage(notesPanel, "Header", NotesAmber);
            bar.raycastTarget = false;
            PlaceTopLeft(bar.rectTransform, 2f, 2f, DataWidth - 4f, 52f);
            Image icon = CreateImage(bar.rectTransform, "Icon", NotesPaper);
            icon.sprite = DocumentIconSprite();
            icon.raycastTarget = false;
            PlaceTopLeft(icon.rectTransform, 18f, 14f, 24f, 24f);
            notesTitle = CreateText(bar.rectTransform, string.Empty, 11, TextAnchor.MiddleLeft, NotesPaper);
            PlaceTopLeft(notesTitle.rectTransform, 56f, 0f, DataWidth - 200f, 52f);
            Button close = CreateButtonObject(bar.rectTransform, "Close", new Color(0f, 0f, 0f, 0f));
            PlaceTopLeft(close.GetComponent<RectTransform>(), DataWidth - 4f - 18f - 110f, 9f, 110f, 34f);
            CreateFrame(close.transform, NotesPaper);
            Text closeLabel = CreateText(close.transform, "CLOSE [F]", 9, TextAnchor.MiddleCenter, NotesPaper);
            SetStretch(closeLabel.rectTransform);
            close.onClick.AddListener(() => CloseNotes(false));
            AttachFeedback(close, SfxId.UiBack, NotesPaper);

            notesMeta = CreateText(notesPanel, string.Empty, 9, TextAnchor.UpperLeft, NotesMetaInk);
            notesMeta.lineSpacing = 2.3f;
            PlaceTopLeft(notesMeta.rectTransform, 34f, 84f, 340f, 72f);

            // The stamp, tilted, at the top right of the page
            RectTransform stamp = CreateRect(notesPanel, "Stamp");
            PlaceTopLeft(stamp, DataWidth - 30f - 236f, 80f, 236f, 40f);
            stamp.localRotation = Quaternion.Euler(0f, 0f, 8f);
            Image stampFrame = CreateFrame(stamp, new Color(AlarmRed.r, AlarmRed.g, AlarmRed.b, 0.55f));
            stampFrame.pixelsPerUnitMultiplier = 1f; // 3 px
            notesStamp = CreateText(stamp, string.Empty, 12, TextAnchor.MiddleCenter, new Color(AlarmRed.r, AlarmRed.g, AlarmRed.b, 0.7f));
            SetStretch(notesStamp.rectTransform);

            Image rule = CreateImage(notesPanel, "Rule", new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.35f));
            rule.raycastTarget = false;
            PlaceTopLeft(rule.rectTransform, 34f, 166f, DataWidth - 68f, 2f);

            RectTransform holder = CreateRect(notesPanel, "Body");
            PlaceTopLeft(holder, 34f, 186f, DataWidth - 52f, BodyHeight - 186f - 24f);
            loreScroll = CreateTextScroll(holder, "NotesScroll", new RectOffset(0, 22, 0, 16), 22f, out RectTransform content);
            loreText = CreateNotesText(content, string.Empty, 12, NotesInk);
            loreText.lineSpacing = 1.9f;
            sightingsHeader = CreateNotesText(content, "// CONFIRMED SIGHTINGS", 10, NotesAmber);
            sightedText = CreateNotesText(content, string.Empty, 11, NotesInk);
            sightedText.lineSpacing = 2f;
            Scrollbar scrollbar = loreScroll.verticalScrollbar;
            scrollbar.GetComponent<Image>().color = new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.12f);
            scrollbar.handleRect.GetComponent<Image>().color = new Color(NotesAmber.r, NotesAmber.g, NotesAmber.b, 0.55f);

            notesPanel.gameObject.SetActive(false);
        }

        /// <summary>A scrolling column of text filling <paramref name="parent"/> (its scrollbar shows only when it overflows).</summary>
        private static ScrollRect CreateTextScroll(RectTransform parent, string name, RectOffset padding, float spacing, out RectTransform content)
        {
            GameObject scrollObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollObject.transform.SetParent(parent, false);
            RectTransform viewport = scrollObject.GetComponent<RectTransform>();
            SetStretch(viewport);
            scrollObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // invisible, but catches the mouse wheel

            content = CreateRect(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            AttachScrollbar(scroll);
            return scroll;
        }

        // ─────────────────────────────────────────────────────
        //  Dossier words
        // ─────────────────────────────────────────────────────

        private void ApplyDataDossier()
        {
            readoutTitle.text = Hostile ? "// THREAT READOUT" : "// COMBAT READOUT";
            PlacePanelRule(readoutRule, readoutTitle, Hostile ? 180f : 100f);
            readoutTier.gameObject.SetActive(!Hostile);
            foreach (TierSlot button in difficultyButtons) button.Button.gameObject.SetActive(Hostile);

            loadoutTitle.text = Hostile ? "// BEHAVIOUR" : "// LOADOUT";
            loadoutHint.text = Hostile ? "ABILITY + ATTACK PATTERN" : "SKILL + RANGE";
            PlacePanelRule(loadoutRule, loadoutTitle, loadoutHint.text.Length * 8f);
            foreach (TierSlot slot in tierSlots) slot.Button.gameObject.SetActive(!Hostile);
            float skillTop = Hostile ? 42f : 120f;
            PlaceTopLeft(skillTitle.rectTransform, SkillX, skillTop, SkillWidth, 16f);
            PlaceTopLeft(skillHolder, SkillX, skillTop + 26f, SkillWidth, LoadoutHeight - skillTop - 26f - 14f);

            notesButtonLabel.text = Hostile ? "FIELD NOTES + SIGHTINGS // THREAT DOSSIER" : "FIELD NOTES // PERSONNEL DOSSIER";
            notesTitle.text = Hostile ? "FIELD NOTES // THREAT DOSSIER" : "FIELD NOTES // PERSONNEL DOSSIER";
            sightingsHeader.gameObject.SetActive(Hostile);
            sightedText.gameObject.SetActive(Hostile);
        }

        // ─────────────────────────────────────────────────────
        //  Identity and notes for a file
        // ─────────────────────────────────────────────────────

        /// <summary>The badge, FILE line, name, rating and chips (a locked enemy: unknowns and a scrambled name).</summary>
        private void ShowIdentity(IntelEntry entry)
        {
            Sprite icon = null;
            string className = "UNKNOWN";
            if (entry != null && !entry.Locked)
            {
                icon = entry.Operator != null ? GameplayHUDUI.GetClassIconSprite(entry.Operator.operatorClass)
                    : GameplayHUDUI.GetEnemyClassIconSprite(entry.Enemy);
                className = entry.Operator != null ? entry.Operator.operatorClass.ToString().ToUpperInvariant() : ArchetypeLabel(entry.Enemy.archetype);
            }
            classBadgeIcon.sprite = icon;
            classBadgeIcon.enabled = icon != null;
            classBadgeMark.enabled = entry != null && entry.Locked;
            classBadgeName.text = entry == null ? string.Empty : className;

            scrambled.RemoveAll(item => item.text == nameText);
            if (entry == null)
            {
                fileText.text = string.Empty;
                nameText.text = "NO ENTRIES";
                FitPixelFont(nameText, 44, IdentityWidth);
                ClearChildren(chipRow);
                ShowEntryClassification(null, false);
                return;
            }

            fileText.text = "FILE " + entry.FileId + (!Hostile ? " // RECLAIMER" : entry.Locked ? " // UNIDENTIFIED" : " // HOSTILE");
            string name = entry.Name.ToUpperInvariant();
            nameText.text = entry.Locked ? Scramble(name) : name;
            FitPixelFont(nameText, 44, IdentityWidth); // IRONHOWL MK-IX: 14 letters at 36 px
            if (entry.Locked) scrambled.Add((nameText, name));
            ShowEntryClassification(entry, entry.Locked);
            BuildChips(entry);
        }

        /// <summary>The field notes' header lines, stamp and text (and an enemy's sightings) for a file.</summary>
        private void ShowNotes(IntelEntry entry)
        {
            if (entry == null)
            {
                notesMeta.text = string.Empty;
                notesStamp.text = string.Empty;
                loreText.text = string.Empty;
                sightedText.text = string.Empty;
                return;
            }

            string subject = entry.Locked ? UnknownText : entry.Name.ToUpperInvariant();
            string kind = entry.Locked ? UnknownText
                : entry.Operator != null ? entry.Operator.operatorClass.ToString().ToUpperInvariant() : ArchetypeLabel(entry.Enemy.archetype);
            notesMeta.text = MetaLine("SUBJECT", subject) + "\n" + MetaLine("FILE", entry.FileId + " // " + kind) + "\n"
                + MetaLine("R-Ø7", entry.Locked ? UnknownText : RatingLine(entry.Operator != null ? entry.Operator.classification : entry.Enemy.classification));
            notesStamp.text = !Hostile ? "CLEARED FOR FIELD" : entry.Locked ? "UNVERIFIED" : "THREAT CONFIRMED";

            string lore = entry.Operator != null ? entry.Operator.intelLore : entry.Enemy.intelLore;
            loreText.text = entry.Locked ? UnknownText : string.IsNullOrWhiteSpace(lore) ? "No field notes recovered yet." : lore.Trim();
            if (entry.Enemy != null)
            {
                var stages = entry.Locked ? null : GetSightings(entry.Enemy);
                sightedText.text = entry.Locked ? UnknownText
                    : stages.Count > 0 ? "> " + string.Join("\n> ", stages).ToUpperInvariant()
                    : "No confirmed sightings in the field yet.";
            }
            else sightedText.text = string.Empty;
            loreScroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>"SUBJECT ..... LOCKBURN": the label dotted out to one width, so the values line up.</summary>
        private static string MetaLine(string label, string value) =>
            label + " " + new string('.', Mathf.Max(3, 12 - label.Length)) + " " + value;

        private static string RatingLine(R07Classification rating)
        {
            if (!R07Scale.IsAssessed(rating)) return "UNASSESSED";
            return BadgeCode(R07Scale.ContaminationCode(rating)) + " / " + BadgeCode(R07Scale.BiologicalCode(rating)) + " / "
                + BadgeCode(R07Scale.ThreatCode(rating));
        }

        // ─────────────────────────────────────────────────────
        //  Notes overlay
        // ─────────────────────────────────────────────────────

        private void ToggleNotes()
        {
            if (notesOpen) CloseNotes(true);
            else OpenNotes(true);
        }

        private void OpenNotes(bool playSound)
        {
            if (notesOpen) return;
            notesOpen = true;
            notesPanel.gameObject.SetActive(true);
            notesPanel.SetAsLastSibling();
            loreScroll.verticalNormalizedPosition = 1f;
            notesFade = 0f;
            AnimateNotes(0f);
            if (playSound) PlaySfx(SfxId.UiConfirm);
        }

        private void CloseNotes(bool playSound)
        {
            if (!notesOpen) return;
            notesOpen = false;
            notesPanel.gameObject.SetActive(false);
            if (playSound) PlaySfx(SfxId.UiBack);
        }

        /// <summary>The notes slide a little in from the right as they fade in.</summary>
        private void AnimateNotes(float dt)
        {
            if (!notesOpen || notesFade >= 1f && dt > 0f) return;
            notesFade = Mathf.Min(1f, notesFade + dt / NotesFadeDuration);
            float eased = 1f - (1f - notesFade) * (1f - notesFade);
            notesGroup.alpha = eased;
            notesPanel.anchoredPosition = new Vector2((1f - eased) * 24f, 0f);
        }

        // ─────────────────────────────────────────────────────
        //  Skill text per tier
        // ─────────────────────────────────────────────────────

        private static readonly Regex RichTextTag = new Regex("<[^>]+>");
        private static readonly Regex TierMarker = new Regex(@"^(base|1st upgrade|2nd upgrade)\b[^:]{0,16}:\s*", RegexOptions.IgnoreCase);

        /// <summary>
        /// Splits a skill description written as "Base (2★): ..." / "1st upgrade (3★): ..." / "2nd upgrade (4★): ..." lines
        /// into the text of each tier, without the markers or colour tags. Lines under a marker belong to it; text with no
        /// markers is all the base tier's. Pure, for the tests.
        /// </summary>
        internal static string[] SplitSkillTiers(string description)
        {
            var parts = new StringBuilder[3];
            for (int i = 0; i < parts.Length; i++) parts[i] = new StringBuilder();
            if (string.IsNullOrWhiteSpace(description)) return new[] { string.Empty, string.Empty, string.Empty };

            int tier = 0;
            foreach (string raw in description.Replace("\r", string.Empty).Split('\n'))
            {
                string line = RichTextTag.Replace(raw, string.Empty).Trim();
                if (line.Length == 0) continue;
                Match marker = TierMarker.Match(line);
                if (marker.Success)
                {
                    string name = marker.Groups[1].Value.ToLowerInvariant();
                    tier = name == "base" ? 0 : name == "1st upgrade" ? 1 : 2;
                    line = line.Substring(marker.Length);
                }
                if (line.Length == 0) continue;
                if (parts[tier].Length > 0) parts[tier].Append('\n');
                parts[tier].Append(line);
            }
            return new[] { parts[0].ToString(), parts[1].ToString(), parts[2].ToString() };
        }

        private static string StarsLabel(int stars) => stars + (stars == 1 ? " STAR" : " STARS");

        private static string TierTitle(int tier, int stars) =>
            (tier == 0 ? "BASE" : tier == 1 ? "1ST UPGRADE" : "2ND UPGRADE") + " // " + StarsLabel(stars);
    }
}
