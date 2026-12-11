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
    // Building the dossier: the plain cards, restyled by the picker (ReclaimersIntelUI.Choice), the inspection screen (its frame
    // is ReclaimersIntelUI.Inspection, its data column ReclaimersIntelUI.InspectionData) and the lore archive.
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
            BuildMonitorHousing(); // ReclaimersIntelUI.Monitor: the inspection and lore cards go into its screen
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
