using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The Lore dossier in the inspection screen's style, in archive amber (team 2026-12-11: "the same style or at least a
    // similar style"): the same command bar (logo, RECLAIMERS' INTEL with NERC FIELD COMMAND // ARCHIVE ACCESS, the angled
    // dossier tabs with LORE lit, a blinking ARCHIVE LINK, framed < BACK and CLOSE), a FILE INDEX rail on the left holding the
    // category tabs and the file list, the open file in a framed reading bay with corner brackets and
    // ARCHIVE TERMINAL // WORLD ...... DECRYPTED _ over it, a status bar with the keys and how many files are declassified,
    // and scanlines over everything. The colours are fixed: the lore card is always amber.
    public partial class ReclaimersIntelUI
    {
        private const float LoreRailWidth = ListX + ListWidth + 18f - BodyPadX;                        // 668
        private const float LoreBayX = BodyPadX + LoreRailWidth + BodyGap;                             // 720
        private const float LoreBayWidth = GalleryWidth - BodyPadX - LoreBayX;                          // 1012
        private const float LoreBottom = BodyTop + BodyHeight - 24f;                                    // the file's text ends here
        private const float LoreTabTop = BodyTop + 44f;
        private const float LoreTabHeight = 34f;

        private static readonly Color ArchiveCard = new Color(0.071f, 0.047f, 0.016f, 1f);
        private static readonly Color ArchiveHeader = new Color(0.110f, 0.075f, 0.024f, 1f);
        private static readonly Color ArchiveDeep = new Color(0.039f, 0.027f, 0.012f, 1f);
        private static readonly Color ArchivePanel = new Color(0.102f, 0.071f, 0.024f, 1f);
        private static readonly Color ArchiveRaised = new Color(0.180f, 0.129f, 0.031f, 1f);
        private static readonly Color ArchiveIdle = new Color(0.165f, 0.114f, 0.031f, 1f);
        private static readonly Color LoreHint = new Color(0.788f, 0.651f, 0.353f, 1f);   // #C9A65A
        private static readonly Color LoreInk = new Color(0.949f, 0.867f, 0.690f, 1f);    // #F2DDB0

        private readonly Button[] loreDossierTabs = new Button[3];
        private Image loreLinkDot;
        private Text loreBayLeft;
        private Text loreBayRight;
        private Text loreBayCursor;
        private Text loreStatusText;
        private float loreTime;

        private static Color Faded(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        /// <summary>Restyles the plain card as the archive's command frame and lays down the rail and reading bay under the content.</summary>
        private void BuildLoreFrame(Text title, Image headerLine)
        {
            loreCard.GetComponent<Image>().color = ArchiveCard;
            Outline outline = loreCard.GetComponent<Outline>();
            if (outline != null) outline.effectColor = Faded(AmberColor, 0.45f);
            foreach (Transform child in loreCard)
            {
                if (child.name == "CornerBracket") child.GetComponent<Image>().color = LoreBright;
                else if (child.name == "Header") child.GetComponent<Image>().color = ArchiveHeader;
            }
            headerLine.color = Faded(AmberColor, 0.45f);

            Image glow = CreateImage(loreCard, "AmbientGlow", Faded(AmberColor, 0.08f));
            glow.sprite = RadialGlowSprite();
            glow.raycastTarget = false;
            PlaceTopLeft(glow.rectTransform, GalleryWidth * 0.6f - 900f, GalleryHeight * 0.5f - 560f, 1800f, 1120f);
            glow.transform.SetAsFirstSibling();

            // ── Command bar ──
            Image logo = CreateImage(loreCard, "Logo", AmberColor);
            logo.sprite = LogoSprite(28);
            logo.raycastTarget = false;
            PlaceTopLeft(logo.rectTransform, BodyPadX, 18f, 28f, 28f);
            title.text = "RECLAIMERS' INTEL";
            title.fontSize = 16;
            title.color = LoreBright;
            PlaceTopLeft(title.rectTransform, BodyPadX + 42f, 12f, 300f, 22f);
            Text subtitle = CreateText(loreCard, "NERC FIELD COMMAND // ARCHIVE ACCESS", 8, TextAnchor.MiddleLeft, LoreHint);
            PlaceTopLeft(subtitle.rectTransform, BodyPadX + 42f, 38f, 340f, 14f);

            string[] tabs = { "OPERATORS", "ENEMIES", "LORE" };
            float x = BodyPadX + 42f + 296f + 40f;
            for (int i = 0; i < tabs.Length; i++)
            {
                float width = tabs[i].Length * 11f + 52f;
                bool active = i == 2;
                Button tab = CreateButtonObject(loreCard, "DossierTab_" + tabs[i], active ? AmberColor : ArchiveIdle);
                tab.GetComponent<Image>().sprite = SlantSprite(Mathf.RoundToInt(width), 40, 10);
                PlaceTopLeft(tab.GetComponent<RectTransform>(), x, 12f, width, 40f);
                Text label = CreateText(tab.transform, tabs[i], 11, TextAnchor.MiddleCenter, active ? ArchiveCard : LoreHint);
                SetStretch(label.rectTransform);
                int index = i;
                if (!active) tab.onClick.AddListener(() => OpenDossier(index));
                MenuButtonFeedback feedback = AttachFeedback(tab, SfxId.UiConfirm, LoreBright);
                feedback.glowAlways = active;
                loreDossierTabs[i] = tab;
                x += width + 6f;
            }

            const string link = "ARCHIVE LINK // CLEARANCE R-Ø7";
            float linkWidth = link.Length * 8f;
            float linkX = GalleryWidth - BodyPadX - 252f - 28f - linkWidth;
            Text linkText = CreateText(loreCard, link, 8, TextAnchor.MiddleLeft, LoreHint);
            PlaceTopLeft(linkText.rectTransform, linkX, 24f, linkWidth + 8f, 16f);
            loreLinkDot = CreateImage(loreCard, "LinkDot", LoreBright);
            loreLinkDot.raycastTarget = false;
            PlaceTopLeft(loreLinkDot.rectTransform, linkX - 18f, 28f, 8f, 8f);

            Button close = CreateArchiveButton(loreCard, "CloseButton", "CLOSE", 10, SfxId.UiBack);
            PlaceTopLeft(close.GetComponent<RectTransform>(), GalleryWidth - BodyPadX - 120f, 10f, 120f, 44f);
            close.onClick.AddListener(Close);
            Button back = CreateArchiveButton(loreCard, "BackButton", "< BACK", 10, SfxId.UiBack);
            PlaceTopLeft(back.GetComponent<RectTransform>(), GalleryWidth - BodyPadX - 252f, 10f, 120f, 44f);
            back.onClick.AddListener(ShowChoice);

            // ── File index rail ──
            Image rail = CreateImage(loreCard, "FileIndex", Faded(ArchiveDeep, 0.7f));
            rail.raycastTarget = false;
            PlaceTopLeft(rail.rectTransform, BodyPadX, BodyTop, LoreRailWidth, BodyHeight);
            CreateFrame(rail.transform, Faded(AmberColor, 0.25f));
            Text railTitle = CreateText(loreCard, "FILE INDEX", 11, TextAnchor.MiddleLeft, LoreBright);
            PlaceTopLeft(railTitle.rectTransform, ListX, BodyTop + 14f, 140f, 24f);

            // ── Reading bay ──
            Image bay = CreateImage(loreCard, "ReadingBay", ArchiveDeep);
            bay.raycastTarget = false;
            RectTransform bayRect = bay.rectTransform;
            PlaceTopLeft(bayRect, LoreBayX, BodyTop, LoreBayWidth, BodyHeight);
            Image bayLight = CreateImage(bayRect, "Light", Faded(AmberColor, 0.10f));
            bayLight.sprite = RadialGlowSprite();
            bayLight.raycastTarget = false;
            Anchor(bayLight.rectTransform, new Vector2(-0.1f, 0.1f), new Vector2(1.1f, 1.1f));
            Image ruler = CreateImage(bayRect, "Ruler", Faded(AmberColor, 0.35f));
            ruler.sprite = RulerSprite();
            ruler.type = Image.Type.Tiled;
            ruler.raycastTarget = false;
            ruler.rectTransform.anchorMin = new Vector2(1f, 0f);
            ruler.rectTransform.anchorMax = new Vector2(1f, 1f);
            ruler.rectTransform.offsetMin = new Vector2(-14f - 8f, 120f);
            ruler.rectTransform.offsetMax = new Vector2(-8f, -90f);
            AddCornerBrackets(bayRect, 34f, 3f, LoreBright, 12f);
            CreateFrame(bayRect, Faded(AmberColor, 0.3f));

            loreBayLeft = CreateText(bayRect, string.Empty, 9, TextAnchor.MiddleLeft, LoreHint);
            AnchorRow(loreBayLeft.rectTransform, 0f, 0.62f, 60f, 0f, 18f, 20f);
            loreBayRight = CreateText(bayRect, string.Empty, 9, TextAnchor.MiddleRight, LoreBright);
            AnchorRow(loreBayRight.rectTransform, 0.62f, 1f, 0f, 78f, 18f, 20f);
            loreBayCursor = CreateText(bayRect, "_", 9, TextAnchor.MiddleRight, LoreBright);
            AnchorRow(loreBayCursor.rectTransform, 1f, 1f, -76f, 60f, 18f, 20f);
        }

        /// <summary>The status bar and the scanlines, built last so they sit over everything.</summary>
        private void BuildLoreFrameOverlay()
        {
            Image bar = CreateImage(loreCard, "StatusBar", ArchiveDeep);
            bar.raycastTarget = false;
            PlaceTopLeft(bar.rectTransform, 2f, GalleryHeight - StatusBarHeight - 2f, GalleryWidth - 4f, StatusBarHeight);
            Image rule = CreateImage(loreCard, "StatusRule", Faded(AmberColor, 0.25f));
            PlaceTopLeft(rule.rectTransform, 2f, GalleryHeight - StatusBarHeight - 2f, GalleryWidth - 4f, 2f);
            Text keys = CreateText(loreCard, "[<][>] CATEGORY    [UP][DOWN] BROWSE    [ESC] BACK", 8, TextAnchor.MiddleLeft, LoreHint);
            PlaceTopLeft(keys.rectTransform, BodyPadX, GalleryHeight - StatusBarHeight, 1000f, StatusBarHeight - 2f);
            loreStatusText = CreateText(loreCard, string.Empty, 8, TextAnchor.MiddleRight, LoreHint);
            PlaceTopLeft(loreStatusText.rectTransform, GalleryWidth - BodyPadX - 600f, GalleryHeight - StatusBarHeight, 600f, StatusBarHeight - 2f);

            Image scanlines = CreateImage(loreCard, "Scanlines", new Color(0f, 0f, 0f, 0.18f));
            scanlines.sprite = ScanlineSprite();
            scanlines.type = Image.Type.Tiled;
            scanlines.raycastTarget = false;
            SetStretch(scanlines.rectTransform);
        }

        /// <summary>A dark amber button with a thin frame and a label.</summary>
        private static Button CreateArchiveButton(Transform parent, string objectName, string label, int fontSize, SfxId sound)
        {
            Button button = CreateButtonObject(parent, objectName, ArchiveHeader);
            CreateFrame(button.transform, Faded(AmberColor, 0.45f));
            Text caption = CreateText(button.transform, label, fontSize, TextAnchor.MiddleCenter, LoreHint);
            SetStretch(caption.rectTransform);
            AttachFeedback(button, sound, LoreBright);
            return button;
        }

        /// <summary>A category tab: lit amber with dark text when open, dark with amber text when not.</summary>
        private static void ShowLoreTab(Button tab, bool open)
        {
            MenuButtonFeedback feedback = tab.GetComponent<MenuButtonFeedback>();
            Color fill = open ? AmberColor : ArchiveIdle;
            tab.GetComponent<Image>().color = fill;
            if (feedback != null)
            {
                feedback.SetBaseColor(fill);
                feedback.glowAlways = open;
            }
            tab.GetComponentInChildren<Text>().color = open ? ArchiveCard : LoreHint;
        }

        /// <summary>The selected file's row: lit, with a bright frame and a glow.</summary>
        private void HighlightLoreRow(int index)
        {
            for (int i = 0; i < loreRowButtons.Count; i++)
            {
                bool on = i == index;
                Button row = loreRowButtons[i];
                Color fill = on ? ArchiveRaised : ArchivePanel;
                row.GetComponent<Image>().color = fill;
                row.GetComponent<MenuButtonFeedback>().SetBaseColor(fill);
                SetGlow(row, on);
                Transform border = row.transform.Find("Border");
                if (border != null) border.GetComponent<Image>().color = on ? LoreBright : Faded(AmberColor, 0.2f);
            }
        }

        /// <summary>The reading bay's words for the open file (null: none).</summary>
        private void ShowLoreBay(LoreItem item)
        {
            string category = LoreCatalog.GetCategoryLabel(LoreTabOrder[loreFilterIndex]);
            loreBayLeft.text = item == null ? "ARCHIVE TERMINAL // " + category + " // NO FILE"
                : "ARCHIVE TERMINAL // " + category + " // FILE " + item.File.FileId;
            loreBayRight.text = item == null ? "STANDBY" : item.Locked ? "ACCESS DENIED" : "DECRYPTED";
            loreBayRight.color = item != null && item.Locked ? LoreStampColor : LoreBright;
            loreBayCursor.color = loreBayRight.color;
        }

        private void AnimateLoreFrame(float dt)
        {
            if (loreCard == null || !loreCard.gameObject.activeSelf) return;
            loreTime += dt;
            loreBayCursor.enabled = Mathf.Repeat(loreTime, 1f) < 0.61f;
            loreLinkDot.color = Faded(LoreBright, Mathf.Repeat(loreTime, 1.4f) / 1.4f < 0.61f ? 1f : 0.2f);
        }
    }
}
