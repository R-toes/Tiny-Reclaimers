using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using TrashTD.Operators;
using TrashTD.Systems;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // Building the developer picker and the cards (faces and backs; their textures are in CardArt).
    public partial class CardDraftOverlayUI
    {
#if UNITY_EDITOR || DEBUG
        private void BuildDeveloperPicker()
        {
            developerPickerRoot = new GameObject(
                "DeveloperOperatorPicker",
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup));
            developerPickerRoot.transform.SetParent(overlayRoot.transform, false);
            var rootRect = developerPickerRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            developerPickerRoot.GetComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.92f);

            var panel = new GameObject("PickerPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(developerPickerRoot.transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(760f, 820f);
            GameplayHUDUI.ApplyPanelContainer(panel, GameplayHUDUI.PanelContainerType.Metal);

            var panelBorder = panel.AddComponent<Outline>();
            panelBorder.effectColor = new Color(0.82f, 0.65f, 1f, 0.35f);
            panelBorder.effectDistance = new Vector2(2f, -2f);

            var title = MakeText(panel.transform, "Title", "DEVELOPER PICKER", 26,
                TextAnchor.MiddleCenter, new Color(0.82f, 0.65f, 1f, 1f));
            title.fontStyle = FontStyle.Bold;
            var titleRect = title.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -20f);
            titleRect.sizeDelta = new Vector2(480f, 38f);

            var closeButton = MakeButton(panel.transform, "CloseButton", "CLOSE",
                new Vector2(110f, 40f), GameplayHUDUI.ButtonContainerType.Danger, "icon_close");
            var closeRect = closeButton.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-20f, -18f);
            closeRect.sizeDelta = new Vector2(110f, 40f);
            closeButton.onClick.AddListener(() => developerPickerRoot.SetActive(false));
            AttachFeedback(closeButton, Color.white, 1.04f);

            var hint = MakeText(panel.transform, "Hint", "Choose an operator from this stage's draft pool.",
                14, TextAnchor.MiddleCenter, STAT_LABEL_COLOR);
            var hintRect = hint.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.5f, 1f);
            hintRect.anchorMax = new Vector2(0.5f, 1f);
            hintRect.pivot = new Vector2(0.5f, 1f);
            hintRect.anchoredPosition = new Vector2(0f, -60f);
            hintRect.sizeDelta = new Vector2(680f, 26f);

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(panel.transform, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = new Vector2(0f, 0f);
            viewportRect.anchorMax = new Vector2(1f, 1f);
            viewportRect.offsetMin = new Vector2(20f, 20f);
            viewportRect.offsetMax = new Vector2(-20f, -96f);
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.18f);
            viewport.GetComponent<Mask>().showMaskGraphic = true;

            var scrollRect = panel.AddComponent<ScrollRect>();
            scrollRect.viewport = viewportRect;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 35f;

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            developerPickerList = content.transform;
            scrollRect.content = contentRect;
            developerPickerRoot.SetActive(false);
        }

        private void ShowDeveloperPicker()
        {
            if (draftSystem == null || developerPickerRoot == null) return;

            if (developerPickerPopulated)
            {
                developerPickerRoot.SetActive(true);
                return;
            }

            IReadOnlyList<OperatorData> operators = draftSystem.AvailableOperatorPool;
            int addedCount = 0;
            if (operators != null)
            {
                var sortedOperators = operators
                    .Where(op => op != null)
                    .OrderBy(op => op.operatorClass)
                    .ThenBy(op => (int)op.baseRarity)
                    .ThenBy(op => op.operatorName)
                    .ToList();

                for (int i = 0; i < sortedOperators.Count; i++)
                {
                    OperatorData opData = sortedOperators[i];
                    int stars = Mathf.Clamp((int)opData.baseRarity, 1, 5);

                    Button option = MakeButton(
                        developerPickerList,
                        $"Operator_{addedCount}",
                        $"{opData.operatorName}  |  {opData.operatorClass}  |  {new string('★', stars)}",
                        new Vector2(680f, 64f),
                        CARD_BG);
                    option.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
                    option.onClick.AddListener(() => SelectDeveloperOperator(opData));
                    AttachFeedback(option, GetRarityColor(stars), 1.02f);
                    addedCount++;
                }
            }

            if (addedCount == 0)
            {
                Debug.LogError("CardDraftOverlayUI: Developer picker has no operators in the active draft pool.");
                var emptyText = MakeText(developerPickerList, "EmptyPool",
                    "No operators are available in the active draft pool.", 16, TextAnchor.MiddleCenter, Color.white);
                emptyText.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            }

            developerPickerPopulated = true;
            developerPickerRoot.SetActive(true);
        }

#if UNITY_EDITOR || DEBUG
        public void OpenDeveloperOperatorPicker()
        {
            ShowDeveloperPicker();
        }
#endif

        private void SelectDeveloperOperator(OperatorData operatorData)
        {
            if (draftSystem == null || !draftSystem.SetDeveloperOffer(operatorData))
            {
                Debug.LogError("CardDraftOverlayUI: Could not set the requested developer draft offer.");
                return;
            }

            developerPickerRoot.SetActive(false);
            selectedCardIndex = -1;
            UpdateConfirmButton();
        }
#endif

        /// <summary>
        /// A draft card laid out like a futuristic ID card (positions are pixels from the top-left of the 390x570 card):
        /// rarity border with a lanyard slot and vents, name plate with the class gem and a data chip, photo window
        /// with the stars on its lower edge, type line, role field with a barcode, and a signal trace and seal. Stats are left
        /// to the details panel.
        /// </summary>
        private void BuildCard(Transform parent, int index)
        {
            // Card root. Anchored to the container's center; its position is driven by
            // the shuffle/deal animation (cardSlots) rather than a layout group.
            var cardObj = new GameObject($"Card_{index}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            cardObj.transform.SetParent(parent, false);
            var cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(CardWidth, CardHeight);
            cardRect.anchoredPosition = Vector2.zero;
            cardRects[index] = cardRect;

            // The root is covered by whichever face is showing; its outline is the hover / selection glow.
            var cardImg = cardObj.GetComponent<Image>();
            cardImg.sprite = GetCardShapeSprite();
            cardImg.type = Image.Type.Sliced;
            cardImg.color = CARD_BG;

            var cardBtn = cardObj.GetComponent<Button>();
            int capturedIndex = index;
            cardBtn.onClick.AddListener(() => OnCardClicked(capturedIndex));
            cardButtonsArr[index] = cardBtn;

            // Hover / press / selection visuals come from MenuButtonFeedback (replaces the color tint).
            cardFeedbacks[index] = AttachFeedback(cardBtn, ACCENT_COLOR, 1.03f);
            cardGroups[index] = cardObj.GetComponent<CanvasGroup>();

            cardPanels[index] = cardObj;
            cardRarityParts[index] = new List<TintedPart>();

            // The front of the card lives under one container so the whole face can be shown/hidden when the
            // card flips. It is the card's dark outer edge, and masks the shine sweep to the card's shape.
            Image frontImage = CreateShape(cardObj.transform, $"Front_{index}", CARD_INK, GetCardShapeSprite());
            StretchFill(frontImage.rectTransform);
            frontImage.gameObject.AddComponent<Mask>();
            Transform front = frontImage.transform;
            cardFronts[index] = frontImage.gameObject;

            // --- Rarity border with a bevel, and the card stock inside it ---
            Image border = CreateShape(front, "Border", Color.white, GetCardShapeSprite());
            PlaceTopLeft(border, 4f, 4f, CardWidth - 8f, CardHeight - 8f);
            AddRarityPart(index, border, 1f, -0.12f);

            Image[] bevel = CreateBevel(border.transform); // top, bottom, left, right
            AddRarityPart(index, bevel[0], 1f, 0.55f);
            AddRarityPart(index, bevel[1], 1f, -0.55f);
            AddRarityPart(index, bevel[2], 1f, 0.55f);
            AddRarityPart(index, bevel[3], 1f, -0.55f);
            AddRarityPart(index, AddCardHardware(front), 1f, 0.55f);

            Image stock = CreateShape(front, "Stock", Color.white, GetPlateShapeSprite());
            PlaceTopLeft(stock, 16f, 16f, CardWidth - 32f, CardHeight - 32f);
            AddRarityPart(index, stock, 1f, -0.8f);

            BuildCardArt(front, index);
            BuildCardNameBanner(front, index);

            // --- Rarity stars, set into the lower edge of the art ---
            Image starEdge = CreateShape(front, "StarEdge", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(starEdge, (CardWidth - 232f) * 0.5f, 354f, 232f, 36f);
            Image starPlate = CreateShape(starEdge.transform, "StarPlate", Color.white, GetPlateShapeSprite());
            PlaceTopLeft(starPlate, 3f, 3f, 226f, 30f);
            AddRarityPart(index, starPlate, 1f, -0.72f);

            rarityTexts[index] = MakeText(front, $"Rarity_{index}", "", 24, TextAnchor.MiddleCenter, STAR_COLOR);
            PlaceTopLeft(rarityTexts[index], (CardWidth - 232f) * 0.5f, 354f, 232f, 36f);

            // --- Type line: class on the left, position on the right ---
            Image typeLine = CreateShape(front, "TypeLine", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(typeLine, 23f, 394f, CardWidth - 46f, 32f);

            classNameTexts[index] = MakeText(typeLine.transform, $"ClassName_{index}", "", 14, TextAnchor.MiddleLeft, CLASS_COLOR);
            StretchTopRT(classNameTexts[index], 14f, 14f, 0f, 32f);

            positionTexts[index] = MakeText(typeLine.transform, $"Position_{index}", "", 14, TextAnchor.MiddleRight, RANGED_COLOR);
            StretchTopRT(positionTexts[index], 14f, 14f, 0f, 32f);

            // --- Role field with a barcode ---
            Image textBox = CreateShape(front, "TextBox", PLATE_BG, GetPlateShapeSprite());
            PlaceTopLeft(textBox, 23f, 432f, CardWidth - 46f, 68f);
            Image roleBar = CreatePlainImage(textBox.transform, "Accent", Color.white);
            PlaceTopLeft(roleBar, 0f, 10f, 4f, 48f);
            AddRarityPart(index, roleBar, 1f);

            Text roleLabel = MakeText(textBox.transform, "RoleLabel", "ROLE", 8, TextAnchor.UpperLeft, STAT_LABEL_COLOR);
            PlaceTopLeft(roleLabel, 14f, 10f, 120f, 12f);

            roleTexts[index] = MakeText(textBox.transform, $"Role_{index}", "", 14, TextAnchor.MiddleLeft, STAT_VALUE_COLOR);
            roleTexts[index].lineSpacing = 1.3f;
            roleTexts[index].resizeTextForBestFit = true;
            roleTexts[index].resizeTextMinSize = 10;
            roleTexts[index].resizeTextMaxSize = 14;
            PlaceTopLeft(roleTexts[index], 14f, 24f, CardWidth - 46f - 14f - 76f, 36f);

            Image barcode = CreatePlainImage(textBox.transform, "Barcode", new Color(1f, 1f, 1f, 0.32f));
            barcode.sprite = GetBarcodeSprite();
            PlaceTopLeft(barcode, CardWidth - 46f - 68f, 14f, 56f, 40f);

            BuildCardIdStrip(front, index);

            // --- Shine sweep: a slanted light band that crosses the face (on reveal, and now and then on 3★+) ---
            Image shine = CreatePlainImage(front, $"Shine_{index}", new Color(1f, 1f, 1f, 0.16f));
            PositionRT(shine, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(70f, CardHeight * 1.5f));
            shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            shineRects[index] = shine.rectTransform;
            shine.gameObject.SetActive(false);

            // Shade over a card while another one is selected
            cardDims[index] = CreatePlainImage(front, $"Dim_{index}", new Color(0f, 0f, 0f, 0.35f));
            StretchFill(cardDims[index].rectTransform);
            cardDims[index].enabled = false;

            // --- The back of the card (shown until the player clicks it) ---
            BuildCardBack(cardObj.transform, index);

            // --- "SELECTED" ribbon straddling the card's top edge, clear of the art ---
            Image ribbon = CreateShape(cardObj.transform, $"SelectedRibbon_{index}", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(ribbon, (CardWidth - 196f) * 0.5f, -16f, 196f, 32f);
            Image ribbonFill = CreateShape(ribbon.transform, "Fill", ACCENT_BRIGHT, GetPlateShapeSprite());
            PlaceTopLeft(ribbonFill, 3f, 3f, 190f, 26f);
            Text selected = MakeText(ribbonFill.transform, "Label", "✓ SELECTED", 13, TextAnchor.MiddleCenter, CARD_INK);
            StretchFill(selected.rectTransform);
            selectedRibbons[index] = ribbon.gameObject;
            ribbon.gameObject.SetActive(false);

            // Brief color flash that plays when the card turns over
            cardFlashes[index] = CreateShape(cardObj.transform, $"Flash_{index}", new Color(1f, 1f, 1f, 0f), GetCardShapeSprite());
            StretchFill(cardFlashes[index].rectTransform);

            // Cards start face-down
            cardFronts[index].SetActive(false);
        }

        /// <summary>
        /// The illustration: a rarity-coloured sky, a scanner reticle, the industrial zone's skyline, the ground and the
        /// operator standing on its shadow, framed by corner brackets like an ID photo being scanned.
        /// </summary>
        private void BuildCardArt(Transform front, int index)
        {
            Image artEdge = CreatePlainImage(front, "ArtEdge", CARD_INK);
            PlaceTopLeft(artEdge, ArtMargin - 4f, ArtTop - 4f, ArtWidth + 8f, ArtHeight + 8f);

            Image art = CreatePlainImage(front, $"Art_{index}", Color.white);
            art.gameObject.AddComponent<RectMask2D>();
            PlaceTopLeft(art, ArtMargin, ArtTop, ArtWidth, ArtHeight);
            AddRarityPart(index, art, 1f, -0.68f);

            Image sky = CreatePlainImage(art.transform, "Horizon", Color.white);
            sky.sprite = GetHorizonSprite();
            StretchFill(sky.rectTransform);
            AddRarityPart(index, sky, 0.65f);

            Image reticle = CreatePlainImage(art.transform, "Reticle", Color.white);
            reticle.sprite = GetReticleSprite();
            StretchFill(reticle.rectTransform);
            AddRarityPart(index, reticle, 0.5f, 0.45f);

            Image glow = CreatePlainImage(art.transform, "Glow", Color.white);
            glow.sprite = GetGlowSprite();
            PositionRT(glow, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(320f, 300f));
            AddRarityPart(index, glow, 0.55f, 0.2f);

            Image skyline = CreatePlainImage(art.transform, "Skyline", Color.white);
            skyline.sprite = GetSkylineSprite();
            PositionRT(skyline, new Vector2(0f, CardGroundHeight + 40f), new Vector2(0.5f, 0f), new Vector2(ArtWidth, 80f));
            AddRarityPart(index, skyline, 0.9f, -0.78f);

            Image ground = CreatePlainImage(art.transform, "Ground", Color.white);
            PositionRT(ground, new Vector2(0f, CardGroundHeight * 0.5f), new Vector2(0.5f, 0f), new Vector2(ArtWidth, CardGroundHeight));
            AddRarityPart(index, ground, 1f, -0.78f);

            Image groundEdge = CreatePlainImage(art.transform, "GroundEdge", Color.white);
            PositionRT(groundEdge, new Vector2(0f, CardGroundHeight - 2f), new Vector2(0.5f, 0f), new Vector2(ArtWidth, 4f));
            AddRarityPart(index, groundEdge, 1f, -0.2f);

            Image shadow = CreatePlainImage(art.transform, "Shadow", new Color(0f, 0f, 0f, 0.5f));
            shadow.sprite = GetShadowSprite();
            PositionRT(shadow, new Vector2(0f, 36f), new Vector2(0.5f, 0f), new Vector2(176f, 32f));

            // Placeholder initial (shown when the operator has no portrait art)
            portraitFallbackTexts[index] = MakeText(art.transform, $"PortraitFallback_{index}", "?", 140,
                TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.10f));
            StretchFill(portraitFallbackTexts[index].rectTransform);

            // Portrait sprite: centered in the art, size set per sprite in SetPortrait()
            Image portrait = CreatePlainImage(art.transform, $"Portrait_{index}", Color.white);
            PositionRT(portrait, new Vector2(0f, PortraitRaise), new Vector2(0.5f, 0.5f), PortraitFitArea);
            portraitImages[index] = portrait;

            // Corner brackets over the photo
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector2(c & 1, (c & 2) >> 1);
                var inward = new Vector2(corner.x > 0.5f ? -1f : 1f, corner.y > 0.5f ? -1f : 1f);
                for (int arm = 0; arm < 2; arm++)
                {
                    var size = arm == 0 ? new Vector2(24f, 4f) : new Vector2(4f, 24f);
                    Image bracket = CreatePlainImage(art.transform, $"Bracket_{c}_{arm}", Color.white);
                    PositionRT(bracket, Vector2.Scale(inward, size * 0.5f + new Vector2(8f, 8f)), corner, size);
                    AddRarityPart(index, bracket, 1f, 0.5f);
                }
            }
        }

        /// <summary>The name on a steel plate with a data chip, and the class icon in a gem over its left end.</summary>
        private void BuildCardNameBanner(Transform front, int index)
        {
            Image bannerEdge = CreateShape(front, "NameEdge", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(bannerEdge, 23f, 23f, CardWidth - 46f, 52f);
            Image banner = CreateShape(bannerEdge.transform, "NameBanner", PLATE_BG, GetPlateShapeSprite());
            PlaceTopLeft(banner, 3f, 3f, CardWidth - 52f, 46f);
            Image bannerLine = CreatePlainImage(banner.transform, "Accent", Color.white);
            PlaceTopLeft(bannerLine, 8f, 43f, CardWidth - 68f, 3f);
            AddRarityPart(index, bannerLine, 1f);

            Text nameLabel = MakeText(banner.transform, "NameLabel", "OPERATOR", 8, TextAnchor.UpperLeft, STAT_LABEL_COLOR);
            PlaceTopLeft(nameLabel, 52f, 7f, 120f, 12f);

            nameTexts[index] = MakeText(banner.transform, $"Name_{index}", "", 20, TextAnchor.MiddleLeft, STAT_VALUE_COLOR);
            nameTexts[index].resizeTextForBestFit = true;
            nameTexts[index].resizeTextMinSize = 12;
            nameTexts[index].resizeTextMaxSize = 20;
            PlaceTopLeft(nameTexts[index], 52f, 18f, CardWidth - 52f - 52f - 48f, 24f);

            Image chip = CreatePlainImage(banner.transform, "Chip", Color.white);
            chip.sprite = GetChipSprite();
            PlaceTopLeft(chip, CardWidth - 52f - 42f, 10f, 32f, 24f);

            Image gemEdge = CreateShape(front, "GemEdge", CARD_INK, GetCardShapeSprite());
            PlaceTopLeft(gemEdge, 8f, 18f, 62f, 62f);
            Image gemRing = CreateShape(gemEdge.transform, "GemRing", Color.white, GetCardShapeSprite());
            PlaceTopLeft(gemRing, 3f, 3f, 56f, 56f);
            AddRarityPart(index, gemRing, 1f, 0.2f);
            Image gemCore = CreateShape(gemRing.transform, "GemCore", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(gemCore, 5f, 5f, 46f, 46f);

            classBadgeIcons[index] = CreatePlainImage(gemCore.transform, $"ClassIcon_{index}", Color.white);
            classBadgeIcons[index].preserveAspect = true;
            PlaceTopLeft(classBadgeIcons[index], 5f, 5f, 36f, 36f);
        }

        /// <summary>
        /// The foot of the ID card: the operator's live signal and a holographic globe seal. Operators are creatures
        /// and machines, so nothing here may assume they have hands.
        /// </summary>
        private void BuildCardIdStrip(Transform front, int index)
        {
            Image field = CreateShape(front, "SignalField", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(field, 23f, 506f, 297f, 42f);
            Text label = MakeText(field.transform, "Label", "SIGNAL", 8, TextAnchor.MiddleLeft, STAT_LABEL_COLOR);
            PlaceTopLeft(label, 12f, 0f, 60f, 42f);

            var trace = new GameObject($"Signal_{index}", typeof(RectTransform), typeof(RawImage));
            trace.transform.SetParent(field.transform, false);
            signalImages[index] = trace.GetComponent<RawImage>(); // scrolls in AnimateCards
            signalImages[index].raycastTarget = false;
            PlaceTopLeft(signalImages[index], 70f, 6f, SignalWidth * 2f, SignalHeight * 2f);

            Image seal = CreateShape(front, "SealBox", CARD_INK, GetPlateShapeSprite());
            PlaceTopLeft(seal, CardWidth - 23f - 42f, 506f, 42f, 42f);
            hologramImages[index] = CreatePlainImage(seal.transform, "Hologram", Color.white); // colour shifts in AnimateCards
            hologramImages[index].sprite = GetHologramSprite();
            PlaceTopLeft(hologramImages[index], 4f, 4f, 34f, 34f);
        }

        /// <summary>
        /// Card back: the same ID card shell as the front, circuit traces running out from the Tiny Reclaimers
        /// emblem, screws, a RECLAIMER FILE plate and a barcode. It looks the same for every card, so it never
        /// gives away the rarity.
        /// </summary>
        private void BuildCardBack(Transform card, int index)
        {
            Image backImage = CreateShape(card, $"Back_{index}", CARD_INK, GetCardShapeSprite());
            StretchFill(backImage.rectTransform);
            Transform back = backImage.transform;
            cardBacks[index] = backImage.gameObject;

            Color accentDark = Color.Lerp(ACCENT_COLOR, Color.black, 0.45f);

            Image border = CreateShape(back, "Border", accentDark, GetCardShapeSprite());
            PlaceTopLeft(border, 4f, 4f, CardWidth - 8f, CardHeight - 8f);
            Image[] bevel = CreateBevel(border.transform); // top, bottom, left, right
            bevel[0].color = bevel[2].color = ACCENT_BRIGHT;
            bevel[1].color = bevel[3].color = Color.Lerp(ACCENT_COLOR, Color.black, 0.75f);
            AddCardHardware(back).color = ACCENT_BRIGHT;

            Image panel = CreateShape(back, "Panel", BACK_BG, GetPlateShapeSprite());
            PlaceTopLeft(panel, 18f, 18f, CardWidth - 36f, CardHeight - 36f);

            Image circuit = CreatePlainImage(panel.transform, "Circuit", new Color(ACCENT_COLOR.r, ACCENT_COLOR.g, ACCENT_COLOR.b, 0.5f));
            circuit.sprite = GetCircuitSprite();
            StretchFill(circuit.rectTransform);

            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector2(c & 1, (c & 2) >> 1);
                Image screw = CreatePlainImage(panel.transform, $"Screw_{c}", Color.white);
                screw.sprite = GetScrewSprite();
                PositionRT(screw, new Vector2(corner.x > 0.5f ? -20f : 20f, corner.y > 0.5f ? -20f : 20f), corner, new Vector2(15f, 15f));
            }

            // The glow behind the emblem pulses (see AnimateCards)
            backEmblems[index] = CreatePlainImage(back, "EmblemGlow", new Color(ACCENT_COLOR.r, ACCENT_COLOR.g, ACCENT_COLOR.b, 0.25f));
            backEmblems[index].sprite = GetGlowSprite();
            PositionRT(backEmblems[index], new Vector2(0f, EmblemRaise), new Vector2(0.5f, 0.5f), new Vector2(380f, 380f));

            Sprite emblem = LoadUiSprite(CardEmblemPath, Vector4.zero);
            if (emblem != null)
            {
                Image emblemImage = CreatePlainImage(back, "Emblem", Color.white);
                emblemImage.sprite = emblem;
                PositionRT(emblemImage, new Vector2(0f, EmblemRaise), new Vector2(0.5f, 0.5f), new Vector2(EmblemSize, EmblemSize));
            }
            else
            {
                Debug.LogError($"CardDraftOverlayUI: emblem sprite '{CardEmblemPath}' could not be loaded.");
            }

            Image titleEdge = CreateShape(back, "TitleEdge", CARD_INK, GetPlateShapeSprite());
            PositionRT(titleEdge, new Vector2(0f, -211f), new Vector2(0.5f, 0.5f), new Vector2(268f, 44f));
            Image title = CreateShape(titleEdge.transform, "TitlePlate", PLATE_BG, GetPlateShapeSprite());
            PlaceTopLeft(title, 3f, 3f, 262f, 38f);
            var fileText = MakeText(title.transform, "BackFile", "RECLAIMER FILE", 15, TextAnchor.MiddleCenter, ACCENT_BRIGHT);
            StretchFill(fileText.rectTransform);

            Image barcode = CreatePlainImage(back, "Barcode", new Color(ACCENT_COLOR.r, ACCENT_COLOR.g, ACCENT_COLOR.b, 0.6f));
            barcode.sprite = GetBarcodeSprite();
            PlaceTopLeft(barcode, (CardWidth - 112f) * 0.5f, CardHeight - 44f, 112f, 14f);
        }

        /// <summary>Highlight and shadow lines just inside a card border, stopping short of its cut corners.</summary>
        private static Image[] CreateBevel(Transform border)
        {
            float width = CardWidth - 8f;
            float height = CardHeight - 8f;
            var lines = new[]
            {
                new Rect(22f, 5f, width - 44f, 3f), new Rect(22f, height - 8f, width - 44f, 3f),
                new Rect(5f, 22f, 3f, height - 44f), new Rect(width - 8f, 22f, 3f, height - 44f)
            };

            var bevel = new Image[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                bevel[i] = CreatePlainImage(border, $"Bevel_{i}", Color.white);
                PlaceTopLeft(bevel[i], lines[i].x, lines[i].y, lines[i].width, lines[i].height);
            }
            return bevel;
        }

        /// <summary>
        /// The ID card's hardware, cut into the border: a lanyard slot at the top and vent slits on both sides.
        /// Returns the slot's lower lip, for the caller to colour.
        /// </summary>
        private static Image AddCardHardware(Transform face)
        {
            Image slot = CreatePlainImage(face, "LanyardSlot", CARD_INK);
            PlaceTopLeft(slot, (CardWidth - 84f) * 0.5f, 5f, 84f, 10f);
            Image lip = CreatePlainImage(face, "SlotLip", Color.white);
            PlaceTopLeft(lip, (CardWidth - 76f) * 0.5f, 15f, 76f, 2f);

            for (int vent = 0; vent < 6; vent++)
            {
                Image slit = CreatePlainImage(face, $"Vent_{vent}", CARD_INK);
                PlaceTopLeft(slit, vent < 3 ? 8f : CardWidth - 16f, 432f + (vent % 3) * 14f, 8f, 8f);
            }
            return lip;
        }

        /// <param name="shade">-1 to 1: how far the rarity colour is pushed to black (negative) or white.</param>
        private void AddRarityPart(int index, Image image, float alpha, float shade = 0f)
        {
            cardRarityParts[index].Add(new TintedPart { image = image, alpha = alpha, shade = shade });
        }

        /// <summary>Recolours a card's border, stock and art in its rarity colour, keeping each part's shade and alpha.</summary>
        private void TintRarityParts(int index, Color color)
        {
            foreach (TintedPart part in cardRarityParts[index])
            {
                Color tint = Color.Lerp(color, part.shade < 0f ? Color.black : Color.white, Mathf.Abs(part.shade));
                tint.a = part.alpha;
                part.image.color = tint;
            }
        }

        private static Image CreatePlainImage(Transform parent, string name, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A plain image with stepped (pixel) rounded corners.</summary>
        private static Image CreateShape(Transform parent, string name, Color color, Sprite shape)
        {
            Image image = CreatePlainImage(parent, name, color);
            image.sprite = shape;
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>Small squares in the four corners, <paramref name="inset"/> from the edges.</summary>
        private static Image[] CreateCornerNotches(Transform parent, float inset, float size, Color color)
        {
            var notches = new Image[4];
            for (int c = 0; c < 4; c++)
            {
                var corner = new Vector2(c & 1, (c & 2) >> 1);
                Image notch = CreatePlainImage(parent, $"Notch_{c}", color);
                RectTransform rect = notch.rectTransform;
                rect.anchorMin = corner;
                rect.anchorMax = corner;
                rect.pivot = corner;
                rect.sizeDelta = new Vector2(size, size);
                rect.anchoredPosition = new Vector2(corner.x > 0.5f ? -inset : inset, corner.y > 0.5f ? -inset : inset);
                notches[c] = notch;
            }
            return notches;
        }

        /// <summary>Hollow rectangle made of four thin strips, inset from the edges of its parent.</summary>
        private static Image[] CreateFrame(Transform parent, float inset, float thickness, Color color)
        {
            var strips = new Image[4];
            for (int side = 0; side < 4; side++)
            {
                var strip = new GameObject($"Frame_{side}", typeof(RectTransform), typeof(Image));
                strip.transform.SetParent(parent, false);
                var rect = strip.GetComponent<RectTransform>();

                switch (side)
                {
                    case 0: // top
                        rect.anchorMin = new Vector2(0f, 1f);
                        rect.anchorMax = new Vector2(1f, 1f);
                        rect.offsetMin = new Vector2(inset, -(inset + thickness));
                        rect.offsetMax = new Vector2(-inset, -inset);
                        break;
                    case 1: // bottom
                        rect.anchorMin = new Vector2(0f, 0f);
                        rect.anchorMax = new Vector2(1f, 0f);
                        rect.offsetMin = new Vector2(inset, inset);
                        rect.offsetMax = new Vector2(-inset, inset + thickness);
                        break;
                    case 2: // left
                        rect.anchorMin = new Vector2(0f, 0f);
                        rect.anchorMax = new Vector2(0f, 1f);
                        rect.offsetMin = new Vector2(inset, inset);
                        rect.offsetMax = new Vector2(inset + thickness, -inset);
                        break;
                    default: // right
                        rect.anchorMin = new Vector2(1f, 0f);
                        rect.anchorMax = new Vector2(1f, 1f);
                        rect.offsetMin = new Vector2(-(inset + thickness), inset);
                        rect.offsetMax = new Vector2(-inset, -inset);
                        break;
                }

                var image = strip.GetComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                strips[side] = image;
            }
            return strips;
        }
    }
}
