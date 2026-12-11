using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The Lore dossier: its own card with tabs and a list of files on the left and the open file on the right (a picture in a
    // frame sized to it, see ReclaimersIntelUI.LorePicture, then the title and tag, and the text). Files come from LoreCatalog;
    // a locked file shows a scrambled title, a darkened picture, redacted text and what opens it.
    public partial class ReclaimersIntelUI
    {
        private sealed class LoreItem
        {
            public LoreFile File;
            public bool Locked;
        }

        private const float LoreRowHeight = 76f;
        private const float LoreRowGap = 8f;
        private const float LoreListPadding = 12f;
        private const float LoreSubtopicIndent = 36f;   // how far a subtopic's row sits in from its main topic's
        private const float LoreImageTop = 84f;
        private const float LoreImageMargin = 16f;
        private const int LoreBodyFontSize = 15;
        private const int LoreRedactionBars = 11;
        private const float LoreRedactionBarStep = 30f;
        private const float LoreHeadingHeight = 112f;   // file id, title and tag line, from the heading's top to the text
        private static readonly Color LoreLockedImageTint = new Color(0.16f, 0.13f, 0.09f, 1f);
        private static readonly Color LoreStampColor = new Color(0.95f, 0.33f, 0.30f, 0.9f);
        private static readonly Color LoreRedactionColor = new Color(0.30f, 0.22f, 0.08f, 0.9f);

        private RectTransform loreCard;
        private RectTransform loreTabRow;
        private Text loreListCount;
        private ScrollRect loreListScroll;
        private RectTransform loreListContent;
        private Text loreStamp;
        private Text loreFileText;
        private Text loreClassText;
        private Text loreTitleText;
        private Text loreTagText;
        private Image loreRule;
        private ScrollRect loreBodyScroll;
        private RectTransform loreBodyParagraphs;
        private readonly List<Text> loreBodyLines = new List<Text>(); // one per paragraph (SetParagraphs)
        private RectTransform loreRedaction;
        private Text loreHintText;
        private readonly List<Image> loreRedactionBars = new List<Image>();
        private readonly List<Button> loreTabButtons = new List<Button>();
        private readonly List<Button> loreRowButtons = new List<Button>();
        private readonly List<RectTransform> loreRowSlots = new List<RectTransform>();
        private readonly List<LoreItem> loreItems = new List<LoreItem>();
        private readonly List<LoreItem> loreFiltered = new List<LoreItem>();
        private int loreFilterIndex;
        private int loreSelected = -1;
        private bool loreLoaded;

        private static readonly LoreCategory[] LoreTabOrder =
        {
            LoreCategory.World, LoreCategory.Factions, LoreCategory.Zone, LoreCategory.Sites
        };

        // ─────────────────────────────────────────────────────
        //  Data
        // ─────────────────────────────────────────────────────

        /// <summary>Loads the files once, then re-checks which are locked and updates the dossier's count and cover.</summary>
        private void RefreshLore()
        {
            if (!loreLoaded)
            {
                loreLoaded = true;
                foreach (LoreFile file in LoreCatalog.LoadAll())
                {
                    loreItems.Add(new LoreItem { File = file });
                    if (file.Image != null && file.Image.texture != null) file.Image.texture.filterMode = FilterMode.Point;
                }
                SetPixelSprite(loreSprite, CreateLoreCoverSprite(), 256f);
            }

            int open = 0;
            foreach (LoreItem item in loreItems)
            {
                item.Locked = !LoreCatalog.IsUnlocked(item.File);
                if (!item.Locked) open++;
            }
            loreCount.text = open + " / " + loreItems.Count + " FILES DECLASSIFIED";
        }

        // ─────────────────────────────────────────────────────
        //  Build
        // ─────────────────────────────────────────────────────

        private void BuildLoreCard()
        {
            loreCard = CreateCard("IntelLoreCard", GalleryWidth, GalleryHeight, "RECLAIMERS' INTEL // LORE", out Text title, out Image headerLine);
            title.color = LoreBright;
            headerLine.color = new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.55f);

            Button closeButton = CreateHeaderButton(loreCard, "CloseButton", "CLOSE", GalleryWidth - Padding - 140f, 140f);
            closeButton.onClick.AddListener(Close);
            Button backButton = CreateHeaderButton(loreCard, "BackButton", "< BACK", GalleryWidth - Padding - 140f - 16f - 160f, 160f);
            backButton.onClick.AddListener(ShowChoice);

            // ── Left: tabs + file list ──
            loreTabRow = CreateRect(loreCard, "TabRow");
            PlaceTopLeft(loreTabRow, ListX, 84f, ListWidth, 40f);
            BuildLoreTabs();

            loreListCount = CreateText(loreCard, string.Empty, 10, TextAnchor.MiddleLeft, HintColor);
            PlaceTopLeft(loreListCount.rectTransform, ListX, 136f, ListWidth, 20f);

            loreListScroll = CreateVerticalScroll(loreCard, "FileListScroll", ListX, GridTop, ListWidth, GalleryHeight - GridTop - 32f,
                new Color(0f, 0f, 0f, 0.18f), out loreListContent);
            var list = loreListContent.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset((int)LoreListPadding, (int)LoreListPadding + 8, (int)LoreListPadding, (int)LoreListPadding);
            list.spacing = LoreRowGap;
            list.childControlWidth = true;
            list.childControlHeight = false;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;

            Image divider = CreateImage(loreCard, "Divider", new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.3f));
            PlaceTopLeft(divider.rectTransform, DetailX - 24f, 84f, 2f, GalleryHeight - 116f);

            BuildLoreDocument();
            loreCard.gameObject.SetActive(false);
        }

        private void BuildLoreTabs()
        {
            var labels = new List<string>();
            foreach (LoreCategory category in LoreTabOrder) labels.Add(LoreCatalog.GetCategoryLabel(category));

            const int fontSize = 9;
            const float tabGap = 6f;
            float textWidth = 0f;
            foreach (string label in labels) textWidth += label.Length * fontSize;
            float padding = Mathf.Max(8f, (ListWidth - textWidth - tabGap * (labels.Count - 1)) / (labels.Count * 2f));

            float x = 0f;
            for (int i = 0; i < labels.Count; i++)
            {
                float width = labels[i].Length * fontSize + padding * 2f;
                Button tab = CreateButtonObject(loreTabRow, "Tab_" + labels[i], LoreButton);
                PlaceTopLeft(tab.GetComponent<RectTransform>(), x, 0f, width, 40f);
                Text text = CreateText(tab.transform, labels[i], fontSize, TextAnchor.MiddleCenter, LabelColor);
                SetStretch(text.rectTransform);
                int captured = i;
                tab.onClick.AddListener(() => SetLoreFilter(captured));
                AttachFeedback(tab, SfxId.UiClick, LoreBright);
                loreTabButtons.Add(tab);
                x += width + tabGap;
            }
        }

        private void BuildLoreDocument()
        {
            float width = DetailWidth;

            // ── Picture (the frame is sized to it per file: ShowLorePicture) ──
            loreFrame = CreateImage(loreCard, "PictureFrame", LoreStage);
            Image grid = CreateImage(loreFrame.rectTransform, "Grid", new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.07f));
            grid.sprite = GetGridSprite();
            grid.type = Image.Type.Tiled;
            grid.pixelsPerUnitMultiplier = 0.25f;
            SetStretch(grid.rectTransform);
            AddCornerBrackets(loreFrame.rectTransform, 18f, 3f, new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.9f), 4f);

            lorePicture = CreateRect(loreFrame.rectTransform, "Picture");
            lorePicture.anchorMin = lorePicture.anchorMax = lorePicture.pivot = new Vector2(0.5f, 0.5f);
            lorePicture.anchoredPosition = Vector2.zero;
            lorePicture.gameObject.AddComponent<RectMask2D>();

            loreStamp = CreateText(loreFrame.rectTransform, "CLASSIFIED", 44, TextAnchor.MiddleCenter, LoreStampColor);
            SetStretch(loreStamp.rectTransform);
            loreStamp.rectTransform.localEulerAngles = new Vector3(0f, 0f, 6f);
            Outline stampOutline = loreStamp.gameObject.AddComponent<Outline>();
            stampOutline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            stampOutline.effectDistance = new Vector2(3f, -3f);

            // ── Heading (placed under the picture per file: LayoutLoreDocument) ──
            loreFileText = CreateText(loreCard, string.Empty, 10, TextAnchor.MiddleLeft, HintColor);
            loreClassText = CreateText(loreCard, string.Empty, 10, TextAnchor.MiddleRight, LabelColor); // a site's R-Ø7 code
            loreClassText.supportRichText = true;
            loreTitleText = CreateText(loreCard, string.Empty, 28, TextAnchor.MiddleLeft, LoreBright);
            loreTitleText.horizontalOverflow = HorizontalWrapMode.Overflow;
            loreTagText = CreateText(loreCard, string.Empty, 11, TextAnchor.MiddleLeft, AmberColor);
            loreRule = CreateImage(loreCard, "TitleRule", new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.35f));

            // ── Text (scrolls when long) ──
            loreBodyScroll = CreateVerticalScroll(loreCard, "BodyScroll", DetailX, 0f, width, 100f,
                new Color(0f, 0f, 0f, 0.22f), out RectTransform bodyContent);
            var layout = bodyContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 28, 20, 24);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = LoreBlockGap; // the text to its reference sheet
            loreBodyParagraphs = CreateRect(bodyContent, "Paragraphs");
            var paragraphs = loreBodyParagraphs.gameObject.AddComponent<VerticalLayoutGroup>();
            paragraphs.spacing = LoreParagraphGap;
            paragraphs.childControlWidth = true;
            paragraphs.childControlHeight = true;
            paragraphs.childForceExpandWidth = true;
            paragraphs.childForceExpandHeight = false;
            BuildLoreGuideContainer(bodyContent); // a reference sheet's tables and callouts, under the text

            // ── Redacted view for a locked file ──
            loreRedaction = CreateRect(loreCard, "Redaction");
            loreHintText = CreateText(loreRedaction, string.Empty, 12, TextAnchor.MiddleLeft, AmberColor);
            PlaceTopLeft(loreHintText.rectTransform, 20f, 18f, width - 40f, 24f);
            for (int i = 0; i < LoreRedactionBars; i++)
            {
                Image bar = CreateImage(loreRedaction, "RedactionBar", LoreRedactionColor);
                loreRedactionBars.Add(bar);
            }
            loreRedaction.gameObject.SetActive(false);
            LayoutLoreDocument(LoreImageTop, true);
        }

        /// <summary>
        /// Puts the file id, title, tag line, rule and text (or its redaction) under the picture, from <paramref name="top"/>
        /// down; the text gets the rest of the card's height. Without a tag line the text moves up into its space.
        /// </summary>
        private void LayoutLoreDocument(float top, bool hasTag)
        {
            float width = DetailWidth;
            PlaceTopLeft(loreFileText.rectTransform, DetailX, top, width, 20f);
            PlaceTopLeft(loreClassText.rectTransform, DetailX, top, width, 20f);
            PlaceTopLeft(loreTitleText.rectTransform, DetailX, top + 24f, width, 40f);
            PlaceTopLeft(loreTagText.rectTransform, DetailX, top + 70f, width, 20f);
            float bodyTop = top + (hasTag ? LoreHeadingHeight : LoreHeadingHeight - 26f);
            PlaceTopLeft(loreRule.rectTransform, DetailX, bodyTop - 14f, width, 2f);

            float bodyHeight = Mathf.Max(80f, GalleryHeight - bodyTop - 32f);
            PlaceTopLeft((RectTransform)loreBodyScroll.transform, DetailX, bodyTop, width, bodyHeight);
            PlaceTopLeft(loreRedaction, DetailX, bodyTop, width, bodyHeight);
        }

        /// <summary>A vertical scroll view (mask, wheel, thin amber scrollbar) whose content grows with what is put in it.</summary>
        private static ScrollRect CreateVerticalScroll(RectTransform parent, string name, float x, float y, float width, float height,
            Color background, out RectTransform content)
        {
            GameObject scrollObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollObject.transform.SetParent(parent, false);
            RectTransform viewport = scrollObject.GetComponent<RectTransform>();
            PlaceTopLeft(viewport, x, y, width, height);
            scrollObject.GetComponent<Image>().color = background;

            content = CreateRect(scrollObject.transform, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            AttachScrollbar(scroll);
            if (scroll.verticalScrollbar != null)
            {
                scroll.verticalScrollbar.GetComponent<Image>().color = new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.12f);
                scroll.verticalScrollbar.targetGraphic.color = new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.55f);
            }
            return scroll;
        }

        // ─────────────────────────────────────────────────────
        //  Showing
        // ─────────────────────────────────────────────────────

        private void ShowLore()
        {
            choiceCard.gameObject.SetActive(false);
            galleryCard.gameObject.SetActive(false);
            loreCard.gameObject.SetActive(true);
            playingFrames = null;
            SetLoreFilter(0);
            PopIn(loreCard);
        }

        private void SetLoreFilter(int index)
        {
            loreFilterIndex = Mathf.Clamp(index, 0, LoreTabOrder.Length - 1);
            loreFiltered.Clear();
            foreach (LoreItem item in loreItems)
            {
                if (item.File.Category == LoreTabOrder[loreFilterIndex]) loreFiltered.Add(item);
            }

            for (int i = 0; i < loreTabButtons.Count; i++) SetToggleVisual(loreTabButtons[i], i == loreFilterIndex, AmberColor, LoreButton);
            loreListCount.text = loreFiltered.Count + (loreFiltered.Count == 1 ? " FILE" : " FILES") + "    [ARROWS] BROWSE";

            BuildLoreRows();
            loreListScroll.verticalNormalizedPosition = 1f;
            loreSelected = -1;
            if (loreFiltered.Count > 0) SelectLore(0);
            else ShowEmptyLore();
        }

        private void BuildLoreRows()
        {
            foreach (RectTransform slot in loreRowSlots) Destroy(slot.gameObject);
            loreRowSlots.Clear();
            loreRowButtons.Clear();
            scrambled.Clear(); // the row titles go with the rows; SelectLore re-adds the document title

            for (int i = 0; i < loreFiltered.Count; i++)
            {
                LoreItem item = loreFiltered[i];
                LoreFile file = item.File;

                // A full-width slot in the list; the row sits in it, indented by how deep the topic is
                RectTransform slot = CreateRect(loreListContent, "Slot_" + file.FileId);
                slot.gameObject.AddComponent<LayoutElement>().preferredHeight = LoreRowHeight;
                slot.sizeDelta = new Vector2(0f, LoreRowHeight);
                loreRowSlots.Add(slot);
                float indent = file.Depth * LoreSubtopicIndent;
                if (file.Depth > 0) AddSubtopicConnector(slot, file, indent);

                Button row = CreateButtonObject(slot, "File_" + file.FileId, LorePanel);
                RectTransform rect = row.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(indent, 0f);
                rect.offsetMax = Vector2.zero;
                Outline outline = row.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.25f);
                outline.effectDistance = new Vector2(2f, -2f);

                Image bar = CreateImage(rect, "AccentBar", new Color(AmberColor.r, AmberColor.g, AmberColor.b, item.Locked ? 0.25f : 0.8f));
                PlaceTopLeft(bar.rectTransform, 0f, 0f, file.Depth > 0 ? 2f : 4f, LoreRowHeight);

                Text id = CreateText(rect, "FILE " + file.FileId, 9, TextAnchor.MiddleLeft, new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.75f));
                PlaceTopLeft(id.rectTransform, 20f, 12f, 260f, 18f);
                // The tab already names the category: a row only flags a locked file, or how many subtopics a topic holds
                string flag = item.Locked ? "CLASSIFIED" : file.Children.Count > 0 ? file.Children.Count + (file.Children.Count == 1 ? " SUBFILE" : " SUBFILES") : null;
                if (flag != null)
                {
                    Text tag = CreateText(rect, flag, 9, TextAnchor.MiddleRight, item.Locked ? LoreStampColor : HintColor);
                    tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = tag.rectTransform.pivot = new Vector2(1f, 1f);
                    tag.rectTransform.anchoredPosition = new Vector2(-16f, -12f);
                    tag.rectTransform.sizeDelta = new Vector2(220f, 18f);
                }

                string titleText = file.Title.ToUpperInvariant();
                Text title = CreateText(rect, item.Locked ? Scramble(titleText) : titleText, file.Depth > 0 ? 12 : 13, TextAnchor.MiddleLeft, item.Locked ? HintColor : LoreBright);
                if (item.Locked) scrambled.Add((title, titleText));
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                title.verticalOverflow = VerticalWrapMode.Truncate;
                title.rectTransform.anchorMin = new Vector2(0f, 1f);
                title.rectTransform.anchorMax = new Vector2(1f, 1f);
                title.rectTransform.pivot = new Vector2(0f, 1f);
                title.rectTransform.offsetMin = new Vector2(20f, -LoreRowHeight + 8f);
                title.rectTransform.offsetMax = new Vector2(-16f, -36f);

                int captured = i;
                row.onClick.AddListener(() => SelectLore(captured));
                MenuButtonFeedback feedback = AttachFeedback(row, SfxId.UiClick, LoreBright);
                feedback.glowOutline = outline;
                feedback.hoverScale = 1.02f;
                loreRowButtons.Add(row);
            }
        }

        /// <summary>
        /// The tree line in front of a subtopic: down from the row above (through the gap between rows) to this row's middle,
        /// on past it when a later sibling follows, and across into the row.
        /// </summary>
        private static void AddSubtopicConnector(RectTransform slot, LoreFile file, float indent)
        {
            var color = new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.45f);
            float x = indent - LoreSubtopicIndent * 0.5f;
            List<LoreFile> siblings = file.Parent.Children;
            bool last = siblings[siblings.Count - 1] == file;
            float bottom = last ? LoreRowHeight * 0.5f : LoreRowHeight;

            Image down = CreateImage(slot, "TreeLine", color);
            down.raycastTarget = false;
            PlaceTopLeft(down.rectTransform, x, -LoreRowGap, 2f, bottom + LoreRowGap + 1f);
            Image across = CreateImage(slot, "TreeBranch", color);
            across.raycastTarget = false;
            PlaceTopLeft(across.rectTransform, x, LoreRowHeight * 0.5f - 1f, indent - x, 2f);
        }

        private void SelectLore(int index)
        {
            if (index < 0 || index >= loreFiltered.Count) return;
            loreSelected = index;
            for (int i = 0; i < loreRowButtons.Count; i++) SetGlow(loreRowButtons[i], i == index);

            LoreItem item = loreFiltered[index];
            LoreFile file = item.File;
            scrambled.RemoveAll(entry => entry.text == loreTitleText);

            float top = ShowLorePicture(file, item.Locked);
            loreTagText.text = item.Locked ? string.Empty : file.Tag.ToUpperInvariant();
            loreClassText.text = file.Classification != null ? RichClassificationCode(file.Classification, item.Locked) : string.Empty;
            LayoutLoreDocument(top, item.Locked || !string.IsNullOrEmpty(loreTagText.text));

            if (item.Locked)
            {
                loreFileText.text = "FILE " + file.FileId + "    // CLASSIFIED";
                string template = file.Title.ToUpperInvariant();
                loreTitleText.text = Scramble(template);
                scrambled.Add((loreTitleText, template));
                loreTitleText.color = HintColor;
                loreBodyScroll.gameObject.SetActive(false);
                ClearLoreGuide();
                ShowRedaction(file);
                return;
            }

            // The open tab names the category; a subtopic names its main topic
            loreFileText.text = "FILE " + file.FileId + (file.Parent != null ? "    // " + file.Parent.Title.ToUpperInvariant() : string.Empty);
            loreTitleText.text = file.Title.ToUpperInvariant();
            loreTitleText.color = LoreBright;
            loreRedaction.gameObject.SetActive(false);
            loreBodyScroll.gameObject.SetActive(true);
            string body = string.IsNullOrWhiteSpace(file.Body) ? "No records recovered yet." : file.Body;
            if (file.Classification != null)
                body += "\n\n<color=" + Hex(AmberColor) + ">" + ClassificationHeader + "</color>\n" + ClassificationBreakdown(file.Classification);
            SetLoreBody(body);
            ShowLoreGuide(file);
            loreBodyScroll.verticalNormalizedPosition = 1f;
        }

        private void SetLoreBody(string body) =>
            SetParagraphs(loreBodyParagraphs, loreBodyLines, body, LoreBodyFontSize, BodyColor, LoreLineSpacing);

        /// <summary>Blacked-out lines in place of the text (a different pattern per file), under what opens it.</summary>
        private void ShowRedaction(LoreFile file)
        {
            loreRedaction.gameObject.SetActive(true);
            string hint = LoreCatalog.GetUnlockHint(file);
            loreHintText.text = string.IsNullOrEmpty(hint) ? "// CLASSIFIED" : "// " + hint;

            int seed = 17;
            foreach (char c in file.FileId) seed = seed * 31 + c;
            var random = new System.Random(seed);
            float fullWidth = DetailWidth - 40f;
            float height = loreRedaction.rect.height;
            for (int i = 0; i < loreRedactionBars.Count; i++)
            {
                bool paragraphEnd = i % 4 == 3;
                float widthFraction = paragraphEnd ? 0.3f + (float)random.NextDouble() * 0.3f : 0.75f + (float)random.NextDouble() * 0.25f;
                float y = 64f + i * LoreRedactionBarStep;
                loreRedactionBars[i].gameObject.SetActive(y + 16f <= height);
                PlaceTopLeft(loreRedactionBars[i].rectTransform, 20f, y, fullWidth * widthFraction, 16f);
            }
        }

        private void ShowEmptyLore()
        {
            scrambled.RemoveAll(entry => entry.text == loreTitleText);
            LayoutLoreDocument(ShowLorePicture(null, false), false);
            loreFileText.text = string.Empty;
            loreClassText.text = string.Empty;
            loreTitleText.text = "NO FILES";
            loreTitleText.color = LoreBright;
            loreTagText.text = string.Empty;
            SetLoreBody(string.Empty);
            ClearLoreGuide();
            loreRedaction.gameObject.SetActive(false);
            loreBodyScroll.gameObject.SetActive(true);
        }

        // ─────────────────────────────────────────────────────
        //  Keyboard
        // ─────────────────────────────────────────────────────

        /// <summary>Up / down browse the files, left / right switch tabs.</summary>
        private void HandleLoreKeyboard(Keyboard keyboard)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                int tabs = LoreTabOrder.Length;
                int step = keyboard.leftArrowKey.wasPressedThisFrame ? -1 : 1;
                PlaySfx(SfxId.UiClick);
                SetLoreFilter((loreFilterIndex + step + tabs) % tabs);
                return;
            }

            if (loreFiltered.Count == 0) return;
            int move = 0;
            if (keyboard.upArrowKey.wasPressedThisFrame) move = -1;
            else if (keyboard.downArrowKey.wasPressedThisFrame) move = 1;
            if (move == 0) return;

            int next = Mathf.Clamp((loreSelected < 0 ? 0 : loreSelected) + move, 0, loreFiltered.Count - 1);
            if (next == loreSelected) return;
            PlaySfx(SfxId.UiHover);
            SelectLore(next);
            ScrollToLoreRow(next);
        }

        private void ScrollToLoreRow(int index)
        {
            Canvas.ForceUpdateCanvases();
            float viewHeight = loreListScroll.viewport.rect.height;
            float contentHeight = loreListContent.rect.height;
            if (contentHeight <= viewHeight) return;

            float top = LoreListPadding + index * (LoreRowHeight + LoreRowGap);
            float bottom = top + LoreRowHeight;
            float scrollY = loreListContent.anchoredPosition.y;
            if (top < scrollY) scrollY = top - 8f;
            else if (bottom > scrollY + viewHeight) scrollY = bottom - viewHeight + 8f;
            loreListContent.anchoredPosition = new Vector2(loreListContent.anchoredPosition.x, Mathf.Clamp(scrollY, 0f, contentHeight - viewHeight));
        }
    }
}
