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
    // Building the overlay: its layout, the draft odds, the reroll notice and the restore button.
    public partial class CardDraftOverlayUI
    {
        // ============================
        // UI Construction
        // ============================

        private void BuildOverlay()
        {
            // Canvas
            var canvasObj = new GameObject("CardDraftOverlayCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200; // Above gameplay HUD

            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(StageWidth, StageHeight);
            // The canvas is never smaller than the stage, so the console fits every aspect ratio
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            // Root overlay panel (fullscreen dark background)
            overlayRoot = new GameObject("OverlayRoot", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            overlayRoot.transform.SetParent(canvasObj.transform, false);
            var rootRect = overlayRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            overlayRoot.GetComponent<Image>().color = BG_OVERLAY;
            overlayGroup = overlayRoot.GetComponent<CanvasGroup>();

            // The console, back to front (see CardDraftOverlayUI.Console.cs)
            BuildStage(overlayRoot.transform);
            BuildHangarWall(stageRect);
            BuildTitleSign(stageRect);
            BuildSquadCounter(stageRect);
            BuildBayBacks(CreateCardArea("BayBacks"));

            // Cards are positioned manually (not by a layout group) so the shuffle/deal animation can move them freely.
            Transform cardContainer = CreateCardArea("CardContainer");
            for (int i = 0; i < 3; i++)
            {
                BuildCard(cardContainer, i);
            }

            BuildBayFronts(CreateCardArea("BayFronts"));
            BuildDetailsPanel(stageRect);
            BuildDraftOdds(stageRect); // above the details monitor
            BuildControlDeck(stageRect);
            BuildApprovalStamp(stageRect);

#if UNITY_EDITOR || DEBUG
            if (DeveloperPickerEnabled)
            {
                developerPickButton = MakeButton(overlayRoot.transform, "DeveloperPickButton", "D",
                    new Vector2(48f, 48f), GameplayHUDUI.ButtonContainerType.Secondary);
                PositionRT(developerPickButton, new Vector2(28f, -32f), new Vector2(0f, 1f), new Vector2(48f, 48f));
                developerPickButton.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                developerPickButton.onClick.AddListener(ShowDeveloperPicker);
                AttachFeedback(developerPickButton, new Color(0.75f, 0.55f, 1f, 1f), 1.05f);
                BuildDeveloperPicker();
            }
#endif

            BuildRestoreButton(canvasObj.transform);

            // Sign / monitor / deck entrance data (positions captured after layout above)
            introRects = new[] { titleSign, squadSign, detailsPanelRect, oddsRoot, deckRoot };
            introTargets = new Vector2[introRects.Length];
            for (int i = 0; i < introRects.Length; i++) introTargets[i] = introRects[i].anchoredPosition;
            introOffsets = new[]
            {
                new Vector2(0f, 40f), new Vector2(0f, 40f), new Vector2(90f, 0f), new Vector2(0f, 40f),
                new Vector2(0f, -220f)
            };
            introDelays = new[] { 0f, 0.08f, 0.15f, 0.12f, 0.2f };
        }

        /// <summary>The area the three cards (and their bays) are laid out in; positions are from its centre.</summary>
        private Transform CreateCardArea(string name)
        {
            var area = new GameObject(name, typeof(RectTransform));
            area.transform.SetParent(stageRect, false);
            PlaceTopLeft(area.transform, CardsLeft, CardsTop, CardWidth * 3f + CardSpacing * 2f, CardHeight);
            return area.transform;
        }

        /// <summary>
        /// "DRAFT ODDS" slot machine above the details monitor: a header row (label, "ODDS UP!" tag, next boost) over a
        /// steel cabinet with one dark window per rarity (its stars over the percentage) and a lever at the right end.
        /// See UpdateDraftOdds.
        /// </summary>
        private void BuildDraftOdds(Transform parent)
        {
            var root = new GameObject("DraftOdds", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            oddsRoot = root.GetComponent<RectTransform>();
            oddsRoot.anchorMin = oddsRoot.anchorMax = new Vector2(0.5f, 1f);
            oddsRoot.pivot = new Vector2(0.5f, 1f);
            oddsRoot.anchoredPosition = new Vector2(PanelCenterX, -OddsTop);
            oddsRoot.sizeDelta = new Vector2(PanelWidth, OddsCabinetTop + OddsCabinetHeight);

            Text label = MakeText(root.transform, "Label", "DRAFT ODDS", 14, TextAnchor.MiddleLeft, STAT_LABEL_COLOR);
            PlaceTopLeft(label, 0f, 0f, 150f, 18f);

            oddsNextText = MakeText(root.transform, "NextBoost", "", 10, TextAnchor.MiddleRight, STAT_LABEL_COLOR);
            StretchTopRT(oddsNextText, 0f, 0f, 0f, 18f);

            // "ODDS UP!" tag next to the label, scaled from its centre when it pops in
            Image tag = CreatePlainImage(root.transform, "OddsUpTag", GetRarityColor(3));
            oddsUpTag = tag.rectTransform;
            oddsUpTag.anchorMin = oddsUpTag.anchorMax = new Vector2(0f, 1f);
            oddsUpTag.pivot = new Vector2(0.5f, 0.5f);
            oddsUpTag.sizeDelta = new Vector2(108f, 20f);
            oddsUpTag.anchoredPosition = new Vector2(154f + 54f, -9f);
            Text tagText = MakeText(oddsUpTag, "Text", "ODDS UP!", 12, TextAnchor.MiddleCenter, HAZARD_INK);
            tagText.fontStyle = FontStyle.Bold;
            StretchFill(tagText.rectTransform);
            oddsUpTag.gameObject.SetActive(false);

            Image cabinet = SteelPlate(root.transform, "Cabinet", 0f, OddsCabinetTop, PanelWidth, OddsCabinetHeight);
            oddsCabinet = cabinet.rectTransform;

            for (int i = 0; i < 3; i++)
            {
                var reel = new OddsReel { color = GetRarityColor(i + 1) };
                oddsReels[i] = reel;
                float x = 14f + i * (OddsWindowWidth + 12f);

                Box(cabinet.transform, $"WindowEdge{i + 1}", x, 8f, OddsWindowWidth, 62f, CARD_INK);
                Image window = Box(cabinet.transform, $"Reel{i + 1}", x + 3f, 11f, OddsWindowWidth - 6f, 56f, BG_OVERLAY);
                reel.window = window.rectTransform;

                reel.plate = Label(window.transform, $"Plate{i + 1}", new string('★', i + 1), 14,
                    0f, 3f, OddsWindowWidth - 6f, 16f, reel.color);

                // The rows scroll inside a clipped strip under the stars; at rest only the payline row is in view
                var strip = new GameObject("Strip", typeof(RectTransform), typeof(RectMask2D));
                strip.transform.SetParent(window.transform, false);
                PlaceTopLeft(strip.transform, 0f, 22f, OddsWindowWidth - 6f, 34f);

                for (int r = 0; r < OddsReelRows; r++)
                {
                    Text row = MakeText(strip.transform, $"Row{r}", "", 20, TextAnchor.MiddleCenter, STAT_VALUE_COLOR);
                    RectTransform rowRect = row.rectTransform;
                    rowRect.anchorMin = new Vector2(0f, 0.5f);
                    rowRect.anchorMax = new Vector2(1f, 0.5f);
                    rowRect.pivot = new Vector2(0.5f, 0.5f);
                    rowRect.sizeDelta = new Vector2(0f, OddsRowHeight);
                    reel.rows[r] = row;
                }
            }

            BuildOddsLever(cabinet.transform);

            oddsFlash = CreatePlainImage(cabinet.transform, "Flash", new Color(1f, 1f, 1f, 0f));
            StretchFill(oddsFlash.rectTransform);

            ApplyOdds(new DraftOdds(100f, 0f, 0f));
            RefreshOddsVisibility();
        }

        /// <summary>A stick with a lit red knob; it pivots on the cabinet's middle and flips down when pulled.</summary>
        private void BuildOddsLever(Transform cabinet)
        {
            var steel = new Color(0.70f, 0.74f, 0.80f, 1f);
            Box(cabinet, "LeverMount", 478f, 39f, 8f, 15f, steel);

            Image stick = Box(cabinet, "Lever", 0f, 0f, 8f, 27f, steel);
            oddsLever = stick.rectTransform;
            oddsLever.pivot = new Vector2(0.5f, 0f);
            oddsLever.anchoredPosition = new Vector2(482f, -39f);

            Image halo = CreatePlainImage(oddsLever, "KnobGlow", new Color(LAMP_RED.r, LAMP_RED.g, LAMP_RED.b, 0.55f));
            halo.sprite = GetGlowSprite();
            PositionRT(halo, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(64f, 64f));
            Image socket = CreateShape(oddsLever, "KnobEdge", CARD_INK, GetPlateShapeSprite());
            PositionRT(socket, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(22f, 22f));
            Image knob = Box(socket.transform, "Knob", 3f, 3f, 16f, 16f, LAMP_RED);
            Box(knob.transform, "Shine", 3f, 2f, 5f, 4f, Color.Lerp(LAMP_RED, Color.white, 0.75f));
        }

        /// <summary>
        /// RESUME, shown while the draft is minimized to view the map and edit the deck. Meanwhile the gameplay HUD's
        /// deck bar works as in Preparation: cards can be rearranged, discarded and deployed
        /// (StageBootstrapper.IsDeploymentAllowed), freeing deck slots for the card being picked.
        /// </summary>
        private void BuildRestoreButton(Transform canvasRoot)
        {
            Button back = MakeButton(canvasRoot, "BackToCardPickButton", "RESUME", new Vector2(200f, 48f), GameplayHUDUI.ButtonContainerType.Primary);
            PositionRT(back, new Vector2(0f, -24f), new Vector2(0.5f, 1f), new Vector2(200f, 48f));
            back.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            back.onClick.AddListener(() => SetMinimized(false));
            MenuButtonFeedback backFeedback = AttachFeedback(back, ACCENT_BRIGHT, 1.04f);
            backFeedback.glowAlways = true;

            restoreBar = back.gameObject;
            restoreBar.SetActive(false);
        }

        private IEnumerator MinimizeAfterClick()
        {
            yield return new WaitForEndOfFrame();
            SetMinimized(true);
        }

        /// <summary>
        /// Shown the first time REROLL is pressed in an opening draft (CardDraftSystem.IsOpeningDraft): that draft
        /// only deals 1★ operators and no Medics or Specialists, rerolls included. REROLL goes ahead, CANCEL keeps the hand. "Don't show this
        /// again" turns GameplaySettings.ShowOpeningRerollNotice off (back on in Settings → Gameplay).
        /// </summary>
        private void ShowRerollNotice()
        {
            if (rerollNoticeRoot == null) BuildRerollNotice();
            rerollNoticeDontShow = false;
            RefreshRerollNoticeCheck();
            rerollNoticeRoot.transform.SetAsLastSibling();
            rerollNoticeRoot.SetActive(true);
            PlayClick();
        }

        private void CloseRerollNotice(bool reroll)
        {
            ClearUiSelection();
            if (rerollNoticeRoot != null) rerollNoticeRoot.SetActive(false);
            if (rerollNoticeDontShow) GameplaySettings.ShowOpeningRerollNotice = false;
            if (!reroll)
            {
                PlayClick();
                return;
            }

            rerollNoticeAcknowledged = true;
            if (draftSystem != null && IsActiveGameplayCardPick() && !isShuffling) Reroll();
        }

        private void RefreshRerollNoticeCheck()
        {
            if (rerollNoticeCheck == null) return;
            Sprite sprite = LoadUiSprite(rerollNoticeDontShow ? "UI/controls/checkbox_on" : "UI/controls/checkbox_off", Vector4.zero);
            rerollNoticeCheck.sprite = sprite;
            rerollNoticeCheck.color = sprite != null ? Color.white : (rerollNoticeDontShow ? ACCENT_COLOR : new Color(1f, 1f, 1f, 0.25f));
        }

        private void BuildRerollNotice()
        {
            const float panelWidth = 760f;
            const float panelHeight = 390f;
            const float textWidth = panelWidth - 80f;

            // Full-screen dimmer: blocks the draft underneath while the notice is up
            rerollNoticeRoot = new GameObject("OpeningRerollNotice", typeof(RectTransform), typeof(Image));
            rerollNoticeRoot.transform.SetParent(overlayRoot.transform, false);
            StretchFill(rerollNoticeRoot.GetComponent<RectTransform>());
            rerollNoticeRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(rerollNoticeRoot.transform, false);
            PositionRT(panel.GetComponent<RectTransform>(), Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(panelWidth, panelHeight));
            GameplayHUDUI.ApplyPanelContainer(panel, GameplayHUDUI.PanelContainerType.Metal);

            void PlaceTop(RectTransform rect, float top, float width, float height)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -top);
                rect.sizeDelta = new Vector2(width, height);
            }

            Text title = MakeText(panel.transform, "Title", "OPENING DRAFT", 24, TextAnchor.MiddleCenter, HAZARD_YELLOW);
            title.fontStyle = FontStyle.Bold;
            PlaceTop(title.rectTransform, 28f, textWidth, 40f);

            Sprite warningSprite = GameplayHUDUI.LoadIconSprite("icon_warning");
            if (warningSprite != null)
            {
                Image icon = CreatePlainImage(panel.transform, "WarningIcon", HAZARD_YELLOW);
                icon.sprite = warningSprite;
                icon.preserveAspect = true;
                PlaceTop(icon.rectTransform, 30f, 36f, 36f);
                icon.rectTransform.anchoredPosition = new Vector2(-("OPENING DRAFT".Length * 24f) * 0.5f - 34f, -30f);
            }

            Text body = MakeText(panel.transform, "Body",
                "The first draft of every run only deals 1-star Guards, Defenders, Snipers and Casters, so " +
                "restarting for a better hand won't help. Rerolling now will only show more of the same.",
                14, TextAnchor.UpperCenter, STAT_VALUE_COLOR);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.5f;
            PlaceTop(body.rectTransform, 96f, textWidth, 120f);

            // "Don't show this again" checkbox
            const float boxSize = 24f;
            const int checkFontSize = 12;
            const string checkLabel = "DON'T SHOW THIS AGAIN";
            var toggleObj = new GameObject("DontShowAgainToggle", typeof(RectTransform), typeof(Image), typeof(Button));
            toggleObj.transform.SetParent(panel.transform, false);
            toggleObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // invisible hit area over box + label
            PlaceTop(toggleObj.GetComponent<RectTransform>(), 226f, boxSize + 10f + checkLabel.Length * checkFontSize + 8f, 32f);

            rerollNoticeCheck = CreatePlainImage(toggleObj.transform, "Box", Color.white);
            rerollNoticeCheck.preserveAspect = true;
            var boxRect = rerollNoticeCheck.rectTransform;
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(0f, 0.5f);
            boxRect.pivot = new Vector2(0f, 0.5f);
            boxRect.anchoredPosition = Vector2.zero;
            boxRect.sizeDelta = new Vector2(boxSize, boxSize);

            Text checkText = MakeText(toggleObj.transform, "Label", checkLabel, checkFontSize, TextAnchor.MiddleLeft, STAT_LABEL_COLOR);
            StretchFill(checkText.rectTransform);
            checkText.rectTransform.offsetMin = new Vector2(boxSize + 10f, 0f);

            var toggle = toggleObj.GetComponent<Button>();
            toggle.onClick.AddListener(() =>
            {
                rerollNoticeDontShow = !rerollNoticeDontShow;
                RefreshRerollNoticeCheck();
                PlayClick();
            });
            AttachFeedback(toggle, ACCENT_BRIGHT, 1.04f);

            Text settingsHint = MakeText(panel.transform, "SettingsHint", "Turn it back on in SETTINGS > GAMEPLAY.", 10,
                TextAnchor.MiddleCenter, new Color(STAT_LABEL_COLOR.r, STAT_LABEL_COLOR.g, STAT_LABEL_COLOR.b, 0.7f));
            PlaceTop(settingsHint.rectTransform, 262f, textWidth, 20f);

            Button reroll = MakeButton(panel.transform, "NoticeRerollButton", "REROLL", new Vector2(220f, 56f),
                GameplayHUDUI.ButtonContainerType.Warning);
            PlaceTop(reroll.GetComponent<RectTransform>(), panelHeight - 84f, 220f, 56f);
            reroll.GetComponent<RectTransform>().anchoredPosition = new Vector2(-125f, -(panelHeight - 84f));
            reroll.onClick.AddListener(() => CloseRerollNotice(true));
            AttachFeedback(reroll, new Color(1f, 0.85f, 0.35f, 1f), 1.05f);

            Button cancel = MakeButton(panel.transform, "NoticeCancelButton", "CANCEL", new Vector2(220f, 56f),
                GameplayHUDUI.ButtonContainerType.Dark);
            PlaceTop(cancel.GetComponent<RectTransform>(), panelHeight - 84f, 220f, 56f);
            cancel.GetComponent<RectTransform>().anchoredPosition = new Vector2(125f, -(panelHeight - 84f));
            cancel.onClick.AddListener(() => CloseRerollNotice(false));
            AttachFeedback(cancel, Color.white, 1.05f);

            rerollNoticeRoot.SetActive(false);
        }
    }
}
