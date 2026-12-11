using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The Lore dossier in the inspection screen's style, in archive amber (team 2026-12-11: "the same style or at least a
    // similar style"): the shared command frame (ReclaimersIntelUI.CommandFrame: logo, RECLAIMERS' INTEL with NERC FIELD
    // COMMAND // ARCHIVE ACCESS, the angled dossier tabs with LORE lit, a blinking ARCHIVE LINK, framed < BACK and CLOSE, the
    // status bar, scanlines), a FILE INDEX rail on the left holding the category tabs and the file list, and the open file in
    // a framed reading bay with corner brackets and ARCHIVE TERMINAL // WORLD ...... DECRYPTED _ over it. The colours are
    // fixed: the lore card is always amber.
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
            loreLinkDot = BuildFrameBar(loreCard, title, headerLine, ArchivePalette, "NERC FIELD COMMAND // ARCHIVE ACCESS",
                "ARCHIVE LINK // CLEARANCE R-Ø7", 2, true); // ReclaimersIntelUI.CommandFrame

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
            loreStatusText = BuildFrameStatusBar(loreCard, ArchivePalette, "[<][>] CATEGORY    [UP][DOWN] BROWSE    [ESC] BACK");
            AddScanlines(loreCard);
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
            BlinkLinkDot(loreLinkDot, LoreBright, loreTime);
        }
    }
}
