using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // Building the dossier: the choice card and the inspection card (its frame is ReclaimersIntelUI.Inspection, its data
    // column ReclaimersIntelUI.InspectionData).
    public partial class ReclaimersIntelUI
    {
        private void Build(Transform buttonParent, Action<Button> styleButton, Action<RectTransform> positionButton)
        {
            IntelButton = CreateTerminalButton(buttonParent, "ReclaimersIntelButton", "INTEL", 16);
            styleButton?.Invoke(IntelButton);
            positionButton?.Invoke(IntelButton.GetComponent<RectTransform>());
            IntelButton.onClick.AddListener(Open);

            Transform canvasRoot = transform.parent;
            panel = new GameObject("ReclaimersIntelPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            panel.transform.SetParent(canvasRoot, false);
            SetStretch(panel.GetComponent<RectTransform>());
            panel.GetComponent<Image>().color = DimColor;
            panelGroup = panel.GetComponent<CanvasGroup>();

            BuildChoiceCard();
            BuildGalleryCard();
            BuildLoreCard();
            panel.SetActive(false);
        }

        private RectTransform CreateCard(string name, float width, float height, string title, out Text titleText, out Image headerLine)
        {
            Image cardImage = CreateImage(panel.transform, name, CardColor);
            cardImage.raycastTarget = true;
            RectTransform card = cardImage.rectTransform;
            SetCentered(card, width, height);
            Outline outline = cardImage.gameObject.AddComponent<Outline>();
            outline.effectColor = LineColor;
            outline.effectDistance = new Vector2(2f, -2f);
            AddCornerBrackets(card, 26f, 3f, AccentBright, -7f);

            Image header = CreateImage(card, "Header", HeaderColor);
            PlaceTopLeft(header.rectTransform, 0f, 0f, width, HeaderHeight);
            headerLine = CreateImage(card, "HeaderLine", LineColor);
            PlaceTopLeft(headerLine.rectTransform, 0f, HeaderHeight, width, 2f);

            titleText = CreateText(header.transform, title, 20, TextAnchor.MiddleLeft, AccentBright);
            PlaceTopLeft(titleText.rectTransform, Padding - 8f, 0f, width * 0.6f, HeaderHeight);
            return card;
        }

        private void BuildChoiceCard()
        {
            choiceCard = CreateCard("IntelChoiceCard", ChoiceWidth, ChoiceHeight, "RECLAIMERS' INTEL", out _, out _);

            Button closeButton = CreateHeaderButton(choiceCard, "CloseButton", "CLOSE", ChoiceWidth - Padding - 140f, 140f);
            closeButton.onClick.AddListener(Close);

            Text subtitle = CreateText(choiceCard, "// SELECT A DOSSIER", 12, TextAnchor.MiddleLeft, AccentColor);
            PlaceTopLeft(subtitle.rectTransform, Padding, 84f, 300f, 24f);
            Image rule = CreateImage(choiceCard, "SubtitleRule", new Color(LineColor.r, LineColor.g, LineColor.b, 0.3f));
            PlaceTopLeft(rule.rectTransform, Padding + 260f, 95f, ChoiceWidth - Padding * 2f - 260f, 2f);

            operatorsOption = CreateDossierOption("OperatorsOption", Padding, "DOSSIER 01", "OPERATORS", "PERSONNEL FILE",
                AccentColor, AccentBright, PanelColor, StageColor, false, out operatorsSprite, out operatorsCount);
            enemiesOption = CreateDossierOption("EnemiesOption", Padding + OptionWidth + OptionGap, "DOSSIER 02", "ENEMIES", "THREAT FILE",
                HostileColor, HostileBright, HostilePanel, new Color(0.03f, 0.012f, 0.014f, 1f), true, out enemiesSprite, out enemiesCount);
            loreOption = CreateDossierOption("LoreOption", Padding + (OptionWidth + OptionGap) * 2f, "DOSSIER 03", "LORE", "ARCHIVE FILE",
                AmberColor, LoreBright, LorePanel, LoreStage, false, out loreSprite, out loreCount);

            Button[] options = { operatorsOption, enemiesOption, loreOption };
            for (int i = 0; i < options.Length; i++)
            {
                int captured = i;
                options[i].onClick.AddListener(() => OpenDossier(captured));
                options[i].GetComponent<MenuButtonFeedback>().Hovered += () => SetChoiceFocus(captured, false);
            }

            Text hint = CreateText(choiceCard, "[ARROWS] SELECT    [ENTER] OPEN    [ESC] CLOSE", 10, TextAnchor.MiddleCenter, HintColor);
            PlaceTopLeft(hint.rectTransform, 0f, ChoiceHeight - 44f, ChoiceWidth, 24f);
        }

        private Button CreateDossierOption(string objectName, float x, string tag, string title, string fileLabel, Color accent, Color bright,
            Color fill, Color stageColor, bool hostile, out Image coverSprite, out Text countText)
        {
            Button option = CreateButtonObject(choiceCard, objectName, fill);
            RectTransform rect = option.GetComponent<RectTransform>();
            PlaceTopLeft(rect, x, 124f, OptionWidth, OptionHeight);
            Outline frame = option.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color(accent.r, accent.g, accent.b, 0.55f);
            frame.effectDistance = new Vector2(2f, -2f);
            AddCornerBrackets(rect, 20f, 3f, bright, -6f);

            Text tagText = CreateText(rect, tag, 10, TextAnchor.MiddleLeft, new Color(accent.r, accent.g, accent.b, 0.85f));
            PlaceTopLeft(tagText.rectTransform, 20f, 14f, 200f, 20f);
            Text classified = CreateText(rect, fileLabel, 10, TextAnchor.MiddleRight, new Color(accent.r, accent.g, accent.b, 0.6f));
            PlaceTopLeft(classified.rectTransform, OptionWidth - 220f, 14f, 200f, 20f);

            // Sprite on a gridded stage, still (no animation on the picker)
            float stageSize = 300f;
            CreateSpriteStage(rect, (OptionWidth - stageSize) * 0.5f, 44f, stageSize, accent, hostile, out Image stageBack, out coverSprite, out _);
            stageBack.color = stageColor;

            Text titleText = CreateText(rect, title, 28, TextAnchor.MiddleCenter, bright);
            PlaceTopLeft(titleText.rectTransform, 0f, 356f, OptionWidth, 40f);
            countText = CreateText(rect, string.Empty, 11, TextAnchor.MiddleCenter, new Color(accent.r, accent.g, accent.b, 0.85f));
            PlaceTopLeft(countText.rectTransform, 0f, 400f, OptionWidth, 20f);

            if (hostile)
            {
                Image stripe = CreateHazardStripe(rect, "HazardStripe");
                PlaceTopLeft(stripe.rectTransform, 0f, OptionHeight - 14f, OptionWidth, 14f);
            }
            else
            {
                Image bar = CreateImage(rect, "AccentBar", new Color(accent.r, accent.g, accent.b, 0.8f));
                PlaceTopLeft(bar.rectTransform, 0f, OptionHeight - 6f, OptionWidth, 6f);
            }

            MenuButtonFeedback feedback = AttachFeedback(option, SfxId.UiConfirm, bright);
            feedback.hoverScale = 1.03f;
            feedback.glowOutline = frame;
            feedback.glowColor = new Color(bright.r, bright.g, bright.b, 1f);
            return option;
        }

        private void SetChoiceFocus(int index, bool playSound = true)
        {
            if (index == choiceFocus) return;
            choiceFocus = index;
            if (playSound && index >= 0) PlaySfx(SfxId.UiHover);
            SetGlow(operatorsOption, index == 0);
            SetGlow(enemiesOption, index == 1);
            SetGlow(loreOption, index == 2);
        }

        private const int DossierCount = 3;

        /// <summary>Opens dossier 0 (Operators), 1 (Enemies) or 2 (Lore).</summary>
        private void OpenDossier(int index)
        {
            if (index == 2) ShowLore();
            else ShowGallery(index == 0 ? Dossier.Operators : Dossier.Enemies);
        }

        private static void SetGlow(Button button, bool on)
        {
            if (button == null) return;
            MenuButtonFeedback feedback = button.GetComponent<MenuButtonFeedback>();
            if (feedback != null) feedback.glowAlways = on;
        }

        private void BuildGalleryCard()
        {
            galleryCard = CreateCard("IntelGalleryCard", GalleryWidth, GalleryHeight, string.Empty, out galleryTitle, out galleryHeaderLine);
            BuildInspection(); // ReclaimersIntelUI.Inspection
        }

        /// <summary>
        /// Adds a thin, dim scrollbar along the right edge of a vertical scroll view. It only shows when the
        /// content is longer than the view, so it doubles as the "this scrolls" hint.
        /// </summary>
        private static void AttachScrollbar(ScrollRect scroll)
        {
            const float width = 4f;
            const float inset = 3f;

            GameObject barObject = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            barObject.transform.SetParent(scroll.transform, false);
            RectTransform barRect = barObject.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(1f, 0.5f);
            barRect.sizeDelta = new Vector2(width, -inset * 2f);
            barRect.anchoredPosition = new Vector2(-inset, 0f);

            Image track = barObject.GetComponent<Image>();
            track.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.12f);

            GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleObject.transform.SetParent(barObject.transform, false);
            RectTransform handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.sizeDelta = Vector2.zero;
            Image handle = handleObject.GetComponent<Image>();
            handle.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.55f);

            Scrollbar bar = barObject.GetComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handleRect;
            bar.targetGraphic = handle;

            scroll.verticalScrollbar = bar;
            // AutoHide (not ...AndExpandViewport) keeps the text width fixed whether or not the bar shows
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private Text CreateNotesText(RectTransform parent, string content, int size, Color color)
        {
            Text text = CreateText(parent, content, size, TextAnchor.UpperLeft, color);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.45f;
            return text;
        }

        // ─────────────────────────────────────────────────────
        //  Inspection: dossier
        // ─────────────────────────────────────────────────────

        private bool Hostile => dossier == Dossier.Enemies;
        private Color Accent => Hostile ? HostileColor : AccentColor;
        private Color Bright => Hostile ? HostileBright : AccentBright;
        private List<IntelEntry> Entries => Hostile ? enemyEntries : operatorEntries;

        private void ApplyDossierTheme() => ApplyInspectionDossier();
    }
}
