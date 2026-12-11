using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The command frame in a fixed palette, for the lore archive (amber): the card restyled with an ambient glow, the command
    // bar (logo, RECLAIMERS' INTEL and a subtitle, optional angled dossier tabs, a blinking link light, framed CLOSE and
    // optional < BACK), the status bar and the scanlines. The inspection screen builds the same frame itself, themed, because
    // its colours follow the open dossier (ReclaimersIntelUI.Inspection). The dossier picker is a console of its own
    // (ReclaimersIntelUI.Choice).
    public partial class ReclaimersIntelUI
    {
        private struct FramePalette
        {
            public Color Accent;
            public Color Bright;
            public Color Label;
            public Color Card;
            public Color Header;
            public Color Deep;
            public Color Idle;
        }

        // A property, not a static field: it reads colours from other partial files, whose initialisation order is not fixed
        private static FramePalette ArchivePalette => new FramePalette
        {
            Accent = AmberColor, Bright = LoreBright, Label = LoreHint,
            Card = ArchiveCard, Header = ArchiveHeader, Deep = ArchiveDeep, Idle = ArchiveIdle
        };

        /// <summary>
        /// Restyles a card from CreateCard in <paramref name="palette"/> and builds its command bar. <paramref name="activeTab"/>:
        /// the lit dossier tab (0 operators, 1 enemies, 2 lore), or -1 for no tabs. Returns the link light, for blinking.
        /// </summary>
        private Image BuildFrameBar(RectTransform card, Text title, Image headerLine, FramePalette palette, string subtitle,
            string link, int activeTab, bool withBack)
        {
            float width = card.sizeDelta.x;
            float height = card.sizeDelta.y;

            card.GetComponent<Image>().color = palette.Card;
            Outline outline = card.GetComponent<Outline>();
            if (outline != null) outline.effectColor = Faded(palette.Accent, 0.45f);
            foreach (Transform child in card)
            {
                if (child.name == "CornerBracket") child.GetComponent<Image>().color = palette.Bright;
                else if (child.name == "Header") child.GetComponent<Image>().color = palette.Header;
            }
            headerLine.color = Faded(palette.Accent, 0.45f);

            Image glow = CreateImage(card, "AmbientGlow", Faded(palette.Accent, 0.08f));
            glow.sprite = RadialGlowSprite();
            glow.raycastTarget = false;
            PlaceTopLeft(glow.rectTransform, width * 0.55f - 900f, height * 0.55f - 560f, 1800f, 1120f);
            glow.transform.SetAsFirstSibling();

            Image logo = CreateImage(card, "Logo", palette.Accent);
            logo.sprite = LogoSprite(28);
            logo.raycastTarget = false;
            PlaceTopLeft(logo.rectTransform, BodyPadX, 18f, 28f, 28f);
            title.text = "RECLAIMERS' INTEL";
            title.fontSize = 16;
            title.color = palette.Bright;
            PlaceTopLeft(title.rectTransform, BodyPadX + 42f, 12f, 300f, 22f);
            Text subtitleText = CreateText(card, subtitle, 8, TextAnchor.MiddleLeft, palette.Label);
            PlaceTopLeft(subtitleText.rectTransform, BodyPadX + 42f, 38f, 340f, 14f);

            if (activeTab >= 0)
            {
                string[] tabs = { "OPERATORS", "ENEMIES", "LORE" };
                float x = BodyPadX + 42f + 296f + 40f;
                for (int i = 0; i < tabs.Length; i++)
                {
                    float tabWidth = tabs[i].Length * 11f + 52f;
                    bool active = i == activeTab;
                    Button tab = CreateButtonObject(card, "DossierTab_" + tabs[i], active ? palette.Accent : palette.Idle);
                    tab.GetComponent<Image>().sprite = SlantSprite(Mathf.RoundToInt(tabWidth), 40, 10);
                    PlaceTopLeft(tab.GetComponent<RectTransform>(), x, 12f, tabWidth, 40f);
                    Text label = CreateText(tab.transform, tabs[i], 11, TextAnchor.MiddleCenter, active ? palette.Card : palette.Label);
                    SetStretch(label.rectTransform);
                    int index = i;
                    if (!active) tab.onClick.AddListener(() => OpenDossier(index));
                    AttachFeedback(tab, SfxId.UiConfirm, palette.Bright).glowAlways = active;
                    x += tabWidth + 6f;
                }
            }

            float buttonsWidth = withBack ? 252f : 120f;
            float linkWidth = link.Length * 8f;
            float linkX = width - BodyPadX - buttonsWidth - 28f - linkWidth;
            Text linkText = CreateText(card, link, 8, TextAnchor.MiddleLeft, palette.Label);
            PlaceTopLeft(linkText.rectTransform, linkX, 24f, linkWidth + 8f, 16f);
            Image linkDot = CreateImage(card, "LinkDot", palette.Bright);
            linkDot.raycastTarget = false;
            PlaceTopLeft(linkDot.rectTransform, linkX - 18f, 28f, 8f, 8f);

            Button close = CreatePaletteButton(card, "CloseButton", "CLOSE", 10, SfxId.UiBack, palette);
            PlaceTopLeft(close.GetComponent<RectTransform>(), width - BodyPadX - 120f, 10f, 120f, 44f);
            close.onClick.AddListener(Close);
            if (withBack)
            {
                Button back = CreatePaletteButton(card, "BackButton", "< BACK", 10, SfxId.UiBack, palette);
                PlaceTopLeft(back.GetComponent<RectTransform>(), width - BodyPadX - 252f, 10f, 120f, 44f);
                back.onClick.AddListener(ShowChoice);
            }
            return linkDot;
        }

        /// <summary>The status bar along the card's bottom: <paramref name="keys"/> on the left; returns the right-hand text.</summary>
        private static Text BuildFrameStatusBar(RectTransform card, FramePalette palette, string keys)
        {
            float width = card.sizeDelta.x;
            float height = card.sizeDelta.y;
            Image bar = CreateImage(card, "StatusBar", palette.Deep);
            bar.raycastTarget = false;
            PlaceTopLeft(bar.rectTransform, 2f, height - StatusBarHeight - 2f, width - 4f, StatusBarHeight);
            Image rule = CreateImage(card, "StatusRule", Faded(palette.Accent, 0.25f));
            PlaceTopLeft(rule.rectTransform, 2f, height - StatusBarHeight - 2f, width - 4f, 2f);
            Text keysText = CreateText(card, keys, 8, TextAnchor.MiddleLeft, palette.Label);
            PlaceTopLeft(keysText.rectTransform, BodyPadX, height - StatusBarHeight, 1000f, StatusBarHeight - 2f);
            Text right = CreateText(card, string.Empty, 8, TextAnchor.MiddleRight, palette.Label);
            PlaceTopLeft(right.rectTransform, width - BodyPadX - 640f, height - StatusBarHeight, 640f, StatusBarHeight - 2f);
            return right;
        }

        /// <summary>Faint dark lines over the whole card (build last, so they sit over everything).</summary>
        private static void AddScanlines(RectTransform card)
        {
            Image scanlines = CreateImage(card, "Scanlines", new Color(0f, 0f, 0f, 0.18f));
            scanlines.sprite = ScanlineSprite();
            scanlines.type = Image.Type.Tiled;
            scanlines.raycastTarget = false;
            SetStretch(scanlines.rectTransform);
        }

        /// <summary>A dark button with a thin accent frame and a label, in a fixed palette.</summary>
        private static Button CreatePaletteButton(Transform parent, string objectName, string label, int fontSize, SfxId sound,
            FramePalette palette)
        {
            Button button = CreateButtonObject(parent, objectName, palette.Header);
            CreateFrame(button.transform, Faded(palette.Accent, 0.45f));
            Text caption = CreateText(button.transform, label, fontSize, TextAnchor.MiddleCenter, palette.Label);
            SetStretch(caption.rectTransform);
            AttachFeedback(button, sound, palette.Bright);
            return button;
        }

        /// <summary>The link light: on for 61% of each <paramref name="period"/>, nearly off for the rest.</summary>
        private static void BlinkLinkDot(Image dot, Color bright, float time, float period = 1.4f)
        {
            if (dot != null) dot.color = Faded(bright, Mathf.Repeat(time, period) / period < 0.61f ? 1f : 0.2f);
        }
    }
}
