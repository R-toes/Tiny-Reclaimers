using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The wave details panel, opened from the next-wave tab: the wave's enemy types and the selected one's file.
    public partial class GameplayHUDUI
    {
        private const float WavePanelWidth = 940f;
        private const float WavePanelHeight = 560f;
        private const float WaveListWidth = 280f;
        private const float WaveDetailX = 320f;
        private const float WaveDetailWidth = 600f;
        private const float WaveRowsTop = 78f;
        private const float WaveRowsHeight = 466f;
        private const float WaveSpriteStageSize = 190f;
        private const float WavePanelOpenTime = 0.16f;
        private static readonly Color WaveBoxColor = new Color(0.05f, 0.065f, 0.095f, 1f);
        private static readonly Color WaveRowSelectedColor = new Color(0.16f, 0.2f, 0.28f, 1f);

        private GameObject wavePanelRoot;
        private RectTransform wavePanelCard;
        private CanvasGroup wavePanelGroup;
        private Outline wavePanelRim;
        private Text wavePanelTitle;
        private Text wavePanelTotal;
        private RectTransform wavePanelList;
        private RectTransform wavePanelChips;
        private Image wavePanelSprite;
        private Text wavePanelName;
        private Text wavePanelCount;
        private Text wavePanelAbility;
        private readonly List<Image> wavePanelRows = new List<Image>();
        private readonly Text[] wavePanelValues = new Text[8];
        private Sprite[] wavePanelFrames;
        private float wavePanelFrameRate;
        private float wavePanelSpriteScale;
        private float wavePanelOpenedAt;
        private float wavePanelNextScrollAt;
        private int wavePanelIndex;
        private EnemyData wavePanelSelected; // reopening lands on the enemy last looked at

        /// <summary>True while the wave details panel is up (it takes Esc, and blocks Space and the deploy keys).</summary>
        public bool IsWaveDetailsOpen => wavePanelRoot != null && wavePanelRoot.activeSelf;

        private void CreateWavePanel(Transform root)
        {
            RectTransform panelRoot = CreateRect(root, "WaveDetails");
            Stretch(panelRoot);
            wavePanelRoot = panelRoot.gameObject;

            // A click outside the card closes it. Starts under the top bar, so pause stays reachable.
            Image backdrop = CreateImage(panelRoot, "Backdrop", new Color(0f, 0f, 0f, 0.45f));
            Stretch(backdrop.rectTransform);
            backdrop.rectTransform.offsetMax = new Vector2(0f, -90f);
            backdrop.raycastTarget = true;
            var backdropButton = backdrop.gameObject.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.navigation = new Navigation { mode = Navigation.Mode.None };
            backdropButton.onClick.AddListener(CloseWaveDetails);

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            card.transform.SetParent(panelRoot, false);
            wavePanelCard = card.GetComponent<RectTransform>();
            // Hangs where the tab was, so it reads as the tab expanding
            SetPosition(wavePanelCard, new Vector2(0f, -90f - NextWavePreviewGap), new Vector2(0.5f, 1f),
                new Vector2(WavePanelWidth, WavePanelHeight), new Vector2(0.5f, 1f));
            ApplyPanelContainer(card, PanelContainerType.Dark);
            wavePanelGroup = card.GetComponent<CanvasGroup>();
            DraggablePanel.Attach(card);
            DraggablePanel.AddGrip(card.transform, WavePanelWidth * 0.5f);
            wavePanelRim = card.AddComponent<Outline>();
            wavePanelRim.effectDistance = new Vector2(2f, -2f);

            wavePanelTitle = UiKit.CreateText(wavePanelCard, string.Empty, 20, TextAnchor.MiddleLeft, DraftColor);
            PlaceTopLeft(wavePanelTitle.rectTransform, 24f, 20f, 420f, 32f);
            wavePanelTotal = UiKit.CreateText(wavePanelCard, string.Empty, 12, TextAnchor.MiddleRight, TextDim);
            PlaceTopLeft(wavePanelTotal.rectTransform, WavePanelWidth - 340f, 20f, 250f, 32f);

            Button close = CreateButton(wavePanelCard, "CloseButton", "X", new Vector2(52f, 52f), ButtonContainerType.IconDark);
            SetPosition(close.GetComponent<RectTransform>(), new Vector2(-14f, -10f), new Vector2(1f, 1f), new Vector2(52f, 52f), new Vector2(1f, 1f));
            close.onClick.AddListener(CloseWaveDetails);
            DraggablePanel.Hold(close.gameObject);
            StyleButton(close, ButtonContainerType.IconDark, Color.white, 1.08f);

            wavePanelList = CreateRect(wavePanelCard, "EnemyList");
            PlaceTopLeft(wavePanelList, 20f, WaveRowsTop, WaveListWidth, WaveRowsHeight);

            CreateWavePanelDetail();
            wavePanelRoot.SetActive(false);
        }

        private void CreateWavePanelDetail()
        {
            Image stage = CreateImage(wavePanelCard, "SpriteStage", WaveBoxColor);
            PlaceTopLeft(stage.rectTransform, WaveDetailX, WaveRowsTop, WaveSpriteStageSize, WaveSpriteStageSize);
            wavePanelSprite = CreateImage(stage.rectTransform, "Sprite", Color.white);
            wavePanelSprite.preserveAspect = true;
            SetPosition(wavePanelSprite.rectTransform, Vector2.zero, new Vector2(0.5f, 0.5f), null, new Vector2(0.5f, 0.5f));

            float textX = WaveDetailX + WaveSpriteStageSize + 20f;
            float textWidth = WaveDetailWidth - WaveSpriteStageSize - 20f;
            wavePanelName = UiKit.CreateText(wavePanelCard, string.Empty, 18, TextAnchor.MiddleLeft, Color.white);
            PlaceTopLeft(wavePanelName.rectTransform, textX, WaveRowsTop + 22f, textWidth, 52f);
            UseBestFit(wavePanelName, 10, 18);

            wavePanelCount = UiKit.CreateText(wavePanelCard, string.Empty, 12, TextAnchor.MiddleLeft, DraftColor);
            PlaceTopLeft(wavePanelCount.rectTransform, textX, WaveRowsTop + 80f, textWidth, 24f);

            wavePanelChips = CreateRect(wavePanelCard, "Chips");
            PlaceTopLeft(wavePanelChips, textX, WaveRowsTop + 124f, textWidth, 68f);

            // Two rows of four boxes: HP ATK DEF RES, then SPEED, ATK SPD, BLOCK WT, LIFE COST
            string[] labels = { "HP", "ATK", "DEF", "RES", "SPEED", "ATK SPD", "BLOCK WT", "LIFE COST" };
            const float gap = 8f;
            float boxWidth = (WaveDetailWidth - gap * 3f) / 4f;
            for (int i = 0; i < labels.Length; i++)
            {
                Image box = CreateImage(wavePanelCard, "Box_" + labels[i], WaveBoxColor);
                PlaceTopLeft(box.rectTransform, WaveDetailX + (i % 4) * (boxWidth + gap), WaveRowsTop + 204f + (i / 4) * 66f, boxWidth, 58f);
                Text label = UiKit.CreateText(box.rectTransform, labels[i], 9, TextAnchor.MiddleCenter, TextDim);
                PlaceTopLeft(label.rectTransform, 0f, 8f, boxWidth, 14f);
                wavePanelValues[i] = UiKit.CreateText(box.rectTransform, string.Empty, 16, TextAnchor.MiddleCenter, Color.white);
                PlaceTopLeft(wavePanelValues[i].rectTransform, 0f, 28f, boxWidth, 22f);
            }

            wavePanelAbility = UiKit.CreateText(wavePanelCard, string.Empty, 11, TextAnchor.UpperLeft, new Color(0.87f, 0.9f, 0.93f, 1f));
            PlaceTopLeft(wavePanelAbility.rectTransform, WaveDetailX, WaveRowsTop + 346f, WaveDetailWidth, 120f);
            wavePanelAbility.lineSpacing = 1.4f;
            UseBestFit(wavePanelAbility, 8, 11);
        }

        /// <summary>
        /// Opens the panel on the given enemy type (an icon on the tab), or with -1 on the one last looked at if this
        /// wave has it, else the first. A placement or selection in progress is dropped.
        /// </summary>
        private void OpenWaveDetails(int index)
        {
            if (wavePanelRoot == null || nextWaveOrder.Count == 0) return;
            PlayClick();

            ClearDeckCardInfo();
            if (stageBootstrapper != null && stageBootstrapper.IsPlacementOrSelectionActive())
                stageBootstrapper.CancelPlacementOrSelection();

            wavePanelTitle.text = nextWaveTitle;
            wavePanelTitle.color = nextWaveTitleColor;
            wavePanelRim.effectColor = WithAlpha(nextWaveTitleColor, 0.7f);
            int total = 0;
            foreach (EnemyData enemy in nextWaveOrder) total += nextWaveCounts[enemy];
            wavePanelTotal.text = total + (total == 1 ? " HOSTILE" : " HOSTILES");

            BuildWavePanelRows();
            SelectWaveEnemy(index >= 0 ? index : Mathf.Max(0, nextWaveOrder.IndexOf(wavePanelSelected)));
            ClearUiFocus();

            wavePanelOpenedAt = Time.unscaledTime;
            wavePanelRoot.SetActive(true);
            AnimateWavePanel();
        }

        private void CloseWaveDetails()
        {
            if (!IsWaveDetailsOpen) return;
            wavePanelRoot.SetActive(false);
            ClearUiFocus();
        }

        /// <summary>A clicked button stays selected, and Space or Enter would then press it again.</summary>
        private static void ClearUiFocus()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>
        /// Tab opens and closes the details. While they are open, up / down (or W / S, or the mouse wheel) step through
        /// the enemies and a right-click closes.
        /// </summary>
        private void HandleWavePanelInput(Keyboard keyboard)
        {
            if (IsPaused) return;

            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
            {
                if (IsWaveDetailsOpen)
                {
                    PlayClick();
                    CloseWaveDetails();
                }
                else if (CanOpenWaveDetailsByKey())
                {
                    OpenWaveDetails(-1);
                }
                return;
            }

            if (!IsWaveDetailsOpen) return;

            if (PointerInput.SecondaryPressedThisFrame)
            {
                PlayClick();
                CloseWaveDetails();
                return;
            }

            int step = 0;
            if (keyboard != null)
            {
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) step = -1;
                else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) step = 1;
            }

            Mouse mouse = Mouse.current;
            if (step == 0 && mouse != null && Time.unscaledTime >= wavePanelNextScrollAt)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    step = scroll > 0f ? -1 : 1;
                    wavePanelNextScrollAt = Time.unscaledTime + 0.08f; // a trackpad sends a stream of small steps
                }
            }

            if (step == 0 || nextWaveOrder.Count < 2) return;
            SelectWaveEnemy((wavePanelIndex + step + nextWaveOrder.Count) % nextWaveOrder.Count);
            wavePanelRows[wavePanelIndex].GetComponent<MenuButtonFeedback>().Punch();
            PlayHover();
        }

        /// <summary>The tab is on screen and nothing else is asking for the key.</summary>
        private bool CanOpenWaveDetailsByKey()
        {
            return nextWavePreview != null && nextWavePreview.activeInHierarchy && !IsHudHidden && !IsTypingInTextField() &&
                   !IsFramiliarCopyMenuOpen && !IsEnvironmentBriefingActive && !ChoiceDialog.IsShowing &&
                   !(draftOverlayUI != null && draftOverlayUI.IsShowing) &&
                   !(discardConfirmationPanel != null && discardConfirmationPanel.activeSelf);
        }

        private void BuildWavePanelRows()
        {
            foreach (Image row in wavePanelRows)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            wavePanelRows.Clear();

            const float gap = 4f;
            // Rows shrink to fit when a wave has many types
            float height = Mathf.Min(58f, WaveRowsHeight / nextWaveOrder.Count - gap);
            for (int i = 0; i < nextWaveOrder.Count; i++)
            {
                EnemyData enemy = nextWaveOrder[i];
                Image row = CreateImage(wavePanelList, "Row_" + enemy.enemyName, WaveBoxColor);
                PlaceTopLeft(row.rectTransform, 0f, i * (height + gap), WaveListWidth, height);
                row.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                int index = i;
                button.onClick.AddListener(() =>
                {
                    SelectWaveEnemy(index);
                    ClearUiFocus();
                });
                AttachFeedback(button, Color.white, 1.02f);
                DraggablePanel.Hold(row.gameObject);

                // The bar down the left edge of the selected row
                Image marker = CreateImage(row.rectTransform, "Marker", DraftColor);
                PlaceTopLeft(marker.rectTransform, 0f, 0f, 5f, height);

                Sprite[] frames = UnitSpriteFrames.GetEnemyFrames(enemy, out _);
                Image icon = CreateImage(row.rectTransform, "Icon", Color.white);
                icon.sprite = frames.Length > 0 ? frames[0] : null;
                icon.enabled = icon.sprite != null;
                icon.preserveAspect = true;
                float iconSize = Mathf.Min(40f, height - 4f);
                PlaceTopLeft(icon.rectTransform, 8f, (height - iconSize) * 0.5f, iconSize, iconSize);

                string label = EnemyIntelProgress.IsEncountered(enemy) ? enemy.enemyName.ToUpperInvariant() : "???";
                Text nameText = UiKit.CreateText(row.rectTransform, label, 9, TextAnchor.MiddleLeft, Color.white);
                PlaceTopLeft(nameText.rectTransform, 56f, 2f, WaveListWidth - 112f, height - 4f);
                nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
                nameText.lineSpacing = 1.3f;

                Text count = UiKit.CreateText(row.rectTransform, "x" + nextWaveCounts[enemy], 12, TextAnchor.MiddleRight, DraftColor);
                PlaceTopLeft(count.rectTransform, WaveListWidth - 62f, 0f, 52f, height);

                wavePanelRows.Add(row);
            }
        }

        /// <summary>
        /// Fills the right side for one enemy type. As in Reclaimers' Intel, an enemy the player hasn't met yet shows
        /// only its sprite: name, stats and ability stay unknown.
        /// </summary>
        private void SelectWaveEnemy(int index)
        {
            if (index < 0 || index >= nextWaveOrder.Count) return;
            EnemyData enemy = nextWaveOrder[index];
            bool known = EnemyIntelProgress.IsEncountered(enemy);
            wavePanelIndex = index;
            wavePanelSelected = enemy;

            for (int i = 0; i < wavePanelRows.Count; i++)
            {
                // The hover feedback eases the row back to its base colour, so both are set
                Color rowColor = i == index ? WaveRowSelectedColor : WaveBoxColor;
                wavePanelRows[i].color = rowColor;
                wavePanelRows[i].GetComponent<MenuButtonFeedback>().SetBaseColor(rowColor);
                wavePanelRows[i].transform.Find("Marker").gameObject.SetActive(i == index);
            }

            wavePanelName.text = known ? enemy.enemyName.ToUpperInvariant() : "UNIDENTIFIED";
            wavePanelCount.text = "x" + nextWaveCounts[enemy] + " IN THIS WAVE";

            // Enemies spawn at their base stats on every difficulty (WaveManager.EnemyLevel)
            string[] values = !known ? null : new[]
            {
                enemy.baseHP.ToString(), enemy.baseATK.ToString(), enemy.baseDEF.ToString(), enemy.baseRES.ToString(),
                enemy.moveSpeed.ToString("0.##"), enemy.attackInterval.ToString("0.##") + "S",
                enemy.isUnblockable ? "-" : enemy.blockWeight.ToString(), enemy.lifePointCost.ToString()
            };
            for (int i = 0; i < wavePanelValues.Length; i++) wavePanelValues[i].text = known ? values[i] : "?";

            wavePanelAbility.text = known ? enemy.abilityDescription : "???";
            BuildWavePanelChips(known ? enemy : null);

            wavePanelFrames = UnitSpriteFrames.GetEnemyFrames(enemy, out wavePanelFrameRate);
            foreach (Sprite frame in wavePanelFrames)
                if (frame != null && frame.texture != null) frame.texture.filterMode = FilterMode.Point;

            // The largest whole-number scale that fits the stage, so the pixel art stays crisp
            Vector2 pixels = wavePanelFrames.Length > 0 ? wavePanelFrames[0].rect.size : Vector2.one;
            float longest = Mathf.Max(pixels.x, pixels.y);
            float room = WaveSpriteStageSize - 22f;
            wavePanelSpriteScale = longest > room ? room / longest : Mathf.Floor(room / longest);
            wavePanelSprite.enabled = wavePanelFrames.Length > 0;
            AnimateWavePanel();
        }

        /// <summary>Archetype (with its icon), ground or air, damage type and UNBLOCKABLE, wrapped onto two lines.</summary>
        private void BuildWavePanelChips(EnemyData enemy)
        {
            for (int i = wavePanelChips.childCount - 1; i >= 0; i--)
            {
                GameObject chip = wavePanelChips.GetChild(i).gameObject;
                chip.SetActive(false);
                Destroy(chip);
            }
            if (enemy == null) return;

            float x = 0f;
            float y = 0f;
            string archetype = enemy.archetype == EnemyArchetype.Flyer ? "AIR" : enemy.archetype.ToString().ToUpperInvariant();
            AddWaveChip(ref x, ref y, archetype, WaveColor, GetEnemyClassIconSprite(enemy));

            string movement = enemy.movementType == EnemyMovementType.Air ? "AIR" : "GROUND";
            if (movement != archetype) AddWaveChip(ref x, ref y, movement, Color.white, null);

            string damage = enemy.damageType == DamageType.Arts ? "ARTS" : enemy.damageType == DamageType.True ? "TRUE DMG" : "PHYSICAL";
            AddWaveChip(ref x, ref y, damage, PrepColor, null);

            if (enemy.isUnblockable) AddWaveChip(ref x, ref y, "UNBLOCKABLE", DraftColor, null);
        }

        private void AddWaveChip(ref float x, ref float y, string label, Color color, Sprite icon)
        {
            const int fontSize = 9;
            float iconSpace = icon != null ? 24f : 0f;
            float width = label.Length * fontSize + 20f + iconSpace;
            if (x > 0f && x + width > wavePanelChips.sizeDelta.x)
            {
                x = 0f;
                y += 36f;
            }

            Image chip = CreateImage(wavePanelChips, "Chip_" + label, WaveBoxColor);
            PlaceTopLeft(chip.rectTransform, x, y, width, 28f);
            var outline = chip.gameObject.AddComponent<Outline>();
            outline.effectColor = WithAlpha(color, 0.7f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            if (icon != null)
            {
                Image iconImage = CreateImage(chip.rectTransform, "Icon", Color.white);
                iconImage.sprite = icon;
                iconImage.preserveAspect = true;
                PlaceTopLeft(iconImage.rectTransform, 7f, 4f, 20f, 20f);
            }

            Text text = UiKit.CreateText(chip.rectTransform, label, fontSize, TextAnchor.MiddleCenter, color);
            PlaceTopLeft(text.rectTransform, iconSpace, 0f, width - iconSpace, 28f);
            x += width + 8f;
        }

        /// <summary>The card unrolling from the tab, and the selected enemy's walk loop. Unscaled time.</summary>
        private void AnimateWavePanel()
        {
            if (!IsWaveDetailsOpen) return;

            float open = EaseOutCubic(Mathf.Clamp01((Time.unscaledTime - wavePanelOpenedAt) / WavePanelOpenTime));
            wavePanelCard.localScale = new Vector3(1f, Mathf.Lerp(0.6f, 1f, open), 1f);
            wavePanelGroup.alpha = open;

            if (wavePanelFrames == null || wavePanelFrames.Length == 0) return;
            Sprite frame = wavePanelFrames[(int)(Time.unscaledTime * wavePanelFrameRate) % wavePanelFrames.Length];
            if (frame == null) return;
            wavePanelSprite.sprite = frame;
            wavePanelSprite.rectTransform.sizeDelta = frame.rect.size * wavePanelSpriteScale;
        }
    }
}
