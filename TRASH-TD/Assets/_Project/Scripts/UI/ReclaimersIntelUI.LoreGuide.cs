using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // Lore files drawn as NERC reference sheets, under their text (LoreEntryData.guideStyle):
    // - RatingScale: a severity gauge (one segment per grade, green to red), then the rating table (a coloured grade badge, the
    //   classification, its description and a level meter per row), then the callout boxes (guideNotes).
    // - ClassificationCode: the combined code R-Ø7 / C-3 / B-2 / T-4 taken apart with what each part means, then a card per
    //   scale (the file's subtopics, each with a mini gauge) that opens that scale's sheet, then the callouts.
    // Everything is laid out by layout groups inside the file's text scroll, so long descriptions simply make rows taller.
    public partial class ReclaimersIntelUI
    {
        private const float GuideBadgeWidth = 96f;
        private const float GuideNameWidth = 176f;
        private const float GuideMeterWidth = 96f;
        private const float GuideGap = 18f;
        private static readonly Color GuideInk = new Color(0.05f, 0.035f, 0.01f, 1f);
        private static readonly Color GuideRowA = new Color(0.085f, 0.062f, 0.022f, 0.92f);
        private static readonly Color GuideRowB = new Color(0.055f, 0.040f, 0.014f, 0.92f);
        private static readonly Color GuideCallout = new Color(0.11f, 0.08f, 0.025f, 0.92f);
        private static readonly Color GuideMeterOff = new Color(1f, 0.75f, 0.25f, 0.12f);
        private static readonly Regex GuideCodePattern = new Regex(@"\b([CBT])-([0-9])\b");
        private static readonly Regex ParagraphBreak = new Regex(@"\n[ \t]*\n\s*");

        // One vertical rhythm for the lore pages (team 2026-12-11): lines inside a paragraph sit close, paragraphs get a fixed
        // gap a little wider than a line's (rather than a whole blank line), and blocks (text, gauge, table, callouts) a wider one.
        private const float LoreLineSpacing = 1.6f;   // 15 px text: 24 px lines
        private const float GuideLineSpacing = 1.5f;  // 12 px text: 18 px lines
        private const int GuideTextSize = 12;
        private const float LoreParagraphGap = 14f;
        private const float GuideParagraphGap = 10f;
        private const float LoreBlockGap = 28f;
        private const float GuideSectionGap = 12f;   // a heading to what it heads
        private const float GuideBulletIndent = 26f;
        private static string BulletMark => "<color=" + Hex(AmberColor) + ">></color> ";

        private RectTransform loreGuide;

        // ─────────────────────────────────────────────────────
        //  Showing
        // ─────────────────────────────────────────────────────

        private void BuildLoreGuideContainer(RectTransform bodyContent)
        {
            loreGuide = CreateRect(bodyContent, "ReferenceSheet");
            var layout = loreGuide.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = LoreBlockGap;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            loreGuide.gameObject.SetActive(false);
        }

        /// <summary>Draws the file's reference sheet (if it has one) under its text.</summary>
        private void ShowLoreGuide(LoreFile file)
        {
            ClearLoreGuide();
            if (file == null || file.GuideStyle == LoreGuideStyle.None) return;

            loreGuide.gameObject.SetActive(true);
            if (file.GuideStyle == LoreGuideStyle.RatingScale && file.GuideRows.Count > 0)
            {
                AddGuideGauge(loreGuide, file.GuideRows, 44f, true);
                AddGuideTable(file);
            }
            else if (file.GuideStyle == LoreGuideStyle.ClassificationCode)
            {
                AddCodeAnatomy();
                AddScaleCards(file);
            }
            AddGuideCallouts(file.GuideNotes);
        }

        private void ClearLoreGuide()
        {
            if (loreGuide == null) return;
            for (int i = loreGuide.childCount - 1; i >= 0; i--)
            {
                GameObject child = loreGuide.GetChild(i).gameObject;
                child.SetActive(false); // out of the layout now; Destroy only happens at the end of the frame
                Destroy(child);
            }
            loreGuide.gameObject.SetActive(false);
        }

        // ─────────────────────────────────────────────────────
        //  Rating scale
        // ─────────────────────────────────────────────────────

        /// <summary>One segment per grade, lowest to highest, coloured by severity, with the codes on them.</summary>
        private static void AddGuideGauge(RectTransform parent, IList<LoreGuideRow> rows, float height, bool caption)
        {
            if (caption) parent = GuideBox(parent, "GaugeBlock", true, new RectOffset(0, 0, 0, 0), 6f, null); // the caption hugs the gauge
            RectTransform gauge = GuideBox(parent, "Gauge", false, new RectOffset(0, 0, 0, 0), 4f, null);
            GuidePrefer(gauge, height: height);
            int top = rows.Count - 1;
            for (int i = 0; i < rows.Count; i++)
            {
                Image segment = CreateImage(gauge, "Segment_" + rows[i].code, SeverityColor(i, top));
                segment.raycastTarget = false;
                GuidePrefer(segment, flexibleWidth: 1f);
                Text code = CreateText(segment.transform, rows[i].code.Trim().ToUpperInvariant(), height >= 40f ? 12 : 9, TextAnchor.MiddleCenter, GuideInk);
                SetStretch(code.rectTransform);
            }

            if (!caption) return;
            RectTransform labels = GuideBox(parent, "GaugeCaption", false, new RectOffset(0, 0, 0, 0), 0f, null);
            GuidePrefer(labels, height: 14f);
            Text low = CreateText(labels, "LOWEST", 9, TextAnchor.MiddleLeft, HintColor);
            GuidePrefer(low, flexibleWidth: 1f);
            Text high = CreateText(labels, "HIGHEST", 9, TextAnchor.MiddleRight, HintColor);
            GuidePrefer(high, flexibleWidth: 1f);
        }

        private void AddGuideTable(LoreFile file)
        {
            RectTransform table = GuideBox(loreGuide, "RatingTable", true, new RectOffset(0, 0, 0, 0), 2f, null);

            // Column headings, lined up with the row cells
            string[] columns = file.GuideColumns;
            RectTransform head = GuideBox(table, "Columns", false, new RectOffset(0, 16, 0, 8), GuideGap, null);
            AddColumnHeading(head, Column(columns, 0, "GRADE"), GuideBadgeWidth, TextAnchor.MiddleCenter);
            AddColumnHeading(head, Column(columns, 1, "CLASSIFICATION"), GuideNameWidth, TextAnchor.MiddleLeft);
            AddColumnHeading(head, Column(columns, 2, "DESCRIPTION"), -1f, TextAnchor.MiddleLeft);
            AddColumnHeading(head, "LEVEL", GuideMeterWidth, TextAnchor.MiddleLeft);

            int top = file.GuideRows.Count - 1;
            for (int i = 0; i < file.GuideRows.Count; i++)
            {
                LoreGuideRow grade = file.GuideRows[i];
                Color color = SeverityColor(i, top);
                RectTransform row = GuideBox(table, "Grade_" + grade.code, false, new RectOffset(0, 16, 0, 0), GuideGap, i % 2 == 0 ? GuideRowA : GuideRowB);
                GuidePrefer(row, minHeight: 58f);

                Image badge = CreateImage(row, "Badge", color);
                badge.raycastTarget = false;
                GuidePrefer(badge, width: GuideBadgeWidth);
                Text code = CreateText(badge.transform, grade.code.Trim().ToUpperInvariant(), 16, TextAnchor.MiddleCenter, GuideInk);
                SetStretch(code.rectTransform);

                Text name = CreateText(row, (grade.name ?? string.Empty).Trim().ToUpperInvariant(), 12, TextAnchor.MiddleLeft, color);
                GuidePrefer(name, width: GuideNameWidth);

                RectTransform descriptionBox = GuideBox(row, "Description", true, new RectOffset(0, 0, 14, 14), 0f, null);
                GuidePrefer(descriptionBox, flexibleWidth: 1f);
                descriptionBox.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                CreateParagraphText(descriptionBox, (grade.description ?? string.Empty).Trim(), GuideTextSize, BodyColor, GuideLineSpacing);

                RectTransform meter = CreateRect(row, "Meter");
                GuidePrefer(meter, width: GuideMeterWidth);
                AddLevelMeter(meter, i, top + 1, color);
            }
        }

        /// <summary>A row of small blocks, lit up to this grade: how far up the scale it sits at a glance.</summary>
        private static void AddLevelMeter(RectTransform meter, int level, int count, Color color)
        {
            const float gap = 3f;
            float block = Mathf.Min(12f, (GuideMeterWidth - gap * (count - 1)) / Mathf.Max(1, count));
            for (int j = 0; j < count; j++)
            {
                Image cell = CreateImage(meter, "Block", j <= level ? color : GuideMeterOff);
                cell.raycastTarget = false;
                RectTransform rect = cell.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(j * (block + gap), 0f);
                rect.sizeDelta = new Vector2(block, 16f);
            }
        }

        private static void AddColumnHeading(RectTransform parent, string label, float width, TextAnchor anchor)
        {
            Text text = CreateText(parent, label.Trim().ToUpperInvariant(), 9, anchor, HintColor);
            if (width > 0f) GuidePrefer(text, width: width);
            else GuidePrefer(text, flexibleWidth: 1f);
        }

        private static string Column(string[] columns, int index, string fallback)
        {
            return columns != null && index < columns.Length && !string.IsNullOrWhiteSpace(columns[index]) ? columns[index] : fallback;
        }

        // ─────────────────────────────────────────────────────
        //  Classification code
        // ─────────────────────────────────────────────────────

        /// <summary>R-Ø7 / C-3 / B-2 / T-4 in big boxes, each with what it stands for under it.</summary>
        private void AddCodeAnatomy()
        {
            RectTransform section = AddGuideSection(loreGuide, "ANATOMY OF A CLASSIFICATION");
            RectTransform strip = GuideBox(section, "CodeAnatomy", false, new RectOffset(0, 0, 0, 0), 8f, null);
            AddCodePart(strip, R07Scale.Designation, "DESIGNATION", AmberColor);
            AddCodeSlash(strip);
            AddCodePart(strip, "C-3", "CONTAMINATION SEVERITY", SeverityColor(3, R07Scale.MaxContamination));
            AddCodeSlash(strip);
            AddCodePart(strip, "B-2", "BIOLOGICAL RESPONSE", SeverityColor(2, R07Scale.MaxBiological));
            AddCodeSlash(strip);
            AddCodePart(strip, "T-4", "THREAT ASSESSMENT", SeverityColor(4, R07Scale.MaxThreat));
        }

        private static void AddCodePart(RectTransform strip, string code, string meaning, Color color)
        {
            RectTransform part = GuideBox(strip, "Part_" + code, true, new RectOffset(0, 0, 0, 0), 8f, null);
            GuidePrefer(part, width: 0f, flexibleWidth: 1f); // all four the same width, whatever their labels


            Image box = CreateImage(part, "Box", GuideRowA);
            box.raycastTarget = false;
            GuidePrefer(box, height: 64f);
            Outline outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(2f, -2f);
            Text text = CreateText(box.transform, code, 22, TextAnchor.MiddleCenter, color);
            SetStretch(text.rectTransform);

            Text label = CreateText(part, meaning, 9, TextAnchor.UpperCenter, HintColor);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static void AddCodeSlash(RectTransform strip)
        {
            // In a column of its own so it lines up with the boxes, not with the boxes plus their labels
            RectTransform column = GuideBox(strip, "Slash", true, new RectOffset(0, 0, 0, 0), 0f, null);
            GuidePrefer(column, width: 22f);
            Text slash = CreateText(column, "/", 22, TextAnchor.MiddleCenter, HintColor);
            GuidePrefer(slash, height: 64f);
        }

        /// <summary>A card per scale (the file's subtopics with a rating table): letter, name, range, mini gauge; opens it.</summary>
        private void AddScaleCards(LoreFile file)
        {
            var scales = file.Children.FindAll(child => child.GuideRows.Count > 0);
            if (scales.Count == 0) return;
            RectTransform section = AddGuideSection(loreGuide, "THE " + (scales.Count == 3 ? "THREE " : string.Empty) + "SCALES");
            RectTransform cards = GuideBox(section, "ScaleCards", true, new RectOffset(0, 0, 0, 0), 10f, null);

            foreach (LoreFile scale in scales)
            {
                Button card = CreateButtonObject(cards, "Scale_" + scale.FileId, GuideRowA);
                var layout = card.gameObject.AddComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(0, 18, 0, 0);
                layout.spacing = GuideGap;
                layout.childControlWidth = true;
                layout.childControlHeight = true;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = true;
                GuidePrefer(card, height: 72f);
                Outline outline = card.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.3f);
                outline.effectDistance = new Vector2(2f, -2f);

                string first = scale.GuideRows[0].code.Trim().ToUpperInvariant();
                string last = scale.GuideRows[scale.GuideRows.Count - 1].code.Trim().ToUpperInvariant();
                Image letter = CreateImage(card.transform, "Letter", AmberColor);
                letter.raycastTarget = false;
                GuidePrefer(letter, width: 72f);
                Text letterText = CreateText(letter.transform, first.Substring(0, 1), 28, TextAnchor.MiddleCenter, GuideInk);
                SetStretch(letterText.rectTransform);

                RectTransform words = GuideBox(card.transform, "Words", true, new RectOffset(0, 0, 14, 14), 6f, null);
                GuidePrefer(words, width: 300f);
                Text title = CreateText(words, scale.Title.ToUpperInvariant(), 13, TextAnchor.MiddleLeft, LoreBright);
                Text range = CreateText(words, first + " TO " + last + "    // FILE " + scale.FileId, 9, TextAnchor.MiddleLeft, HintColor);

                RectTransform gaugeBox = GuideBox(card.transform, "MiniGauge", true, new RectOffset(0, 0, 22, 22), 0f, null);
                GuidePrefer(gaugeBox, flexibleWidth: 1f);
                AddGuideGauge(gaugeBox, scale.GuideRows, 28f, false);

                Text open = CreateText(card.transform, "OPEN >", 10, TextAnchor.MiddleRight, AmberColor);
                GuidePrefer(open, width: 70f);

                LoreFile target = scale;
                card.onClick.AddListener(() => OpenLoreFile(target));
                MenuButtonFeedback feedback = AttachFeedback(card, SfxId.UiClick, LoreBright);
                feedback.glowOutline = outline;
                feedback.hoverScale = 1.01f;
            }
        }

        /// <summary>Selects a file of the open tab (and scrolls the list to it), e.g. a scale card's sheet.</summary>
        private void OpenLoreFile(LoreFile file)
        {
            int index = loreFiltered.FindIndex(item => item.File == file);
            if (index < 0) return;
            SelectLore(index);
            ScrollToLoreRow(index);
        }

        // ─────────────────────────────────────────────────────
        //  Callouts
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// The notes as boxes with an amber edge: '## HEADING' starts a box (otherwise one box headed NOTE), '- ' lines are
        /// bullets, and grade codes (C-3, B-1, T-5) are coloured by severity.
        /// </summary>
        private static void AddGuideCalloutsTo(RectTransform parent, string notes)
        {
            List<(string heading, string body)> boxes = ParseCallouts(notes);
            if (boxes.Count == 0) return;
            parent = GuideBox(parent, "Callouts", true, new RectOffset(0, 0, 0, 0), 14f, null);
            foreach ((string heading, string body) in boxes)
            {
                RectTransform box = GuideBox(parent, "Callout", false, new RectOffset(0, 0, 0, 0), 0f, GuideCallout);
                Image edge = CreateImage(box, "Edge", AmberColor);
                edge.raycastTarget = false;
                GuidePrefer(edge, width: 4f);

                RectTransform content = GuideBox(box, "Content", true, new RectOffset(20, 22, 16, 18), GuideSectionGap, null);
                GuidePrefer(content, flexibleWidth: 1f);
                CreateText(content, "// " + heading, 11, TextAnchor.MiddleLeft, AmberColor);
                AddCalloutBody(content, body);
            }
        }

        /// <summary>
        /// A callout's paragraphs (split at blank lines) and bullets, each its own text so the gaps between them are set here
        /// rather than by blank lines; a bullet's wrapped lines hang under its text, not under the mark.
        /// </summary>
        private static void AddCalloutBody(RectTransform content, string body)
        {
            RectTransform blocks = GuideBox(content, "Body", true, new RectOffset(0, 0, 0, 0), GuideParagraphGap, null);
            var paragraph = new StringBuilder();
            void Flush()
            {
                if (paragraph.Length > 0) CreateParagraphText(blocks, paragraph.ToString(), GuideTextSize, BodyColor, GuideLineSpacing);
                paragraph.Clear();
            }

            foreach (string line in body.Split('\n'))
            {
                if (line.StartsWith(BulletMark))
                {
                    Flush();
                    RectTransform bullet = GuideBox(blocks, "Bullet", false, new RectOffset(0, 0, 0, 0), 0f, null);
                    bullet.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                    Text mark = CreateText(bullet, ">", GuideTextSize, TextAnchor.UpperLeft, AmberColor);
                    GuidePrefer(mark, width: GuideBulletIndent);
                    Text text = CreateParagraphText(bullet, line.Substring(BulletMark.Length), GuideTextSize, BodyColor, GuideLineSpacing);
                    GuidePrefer(text, flexibleWidth: 1f);
                }
                else if (string.IsNullOrWhiteSpace(line)) Flush();
                else
                {
                    if (paragraph.Length > 0) paragraph.Append('\n');
                    paragraph.Append(line);
                }
            }
            Flush();
        }

        /// <summary>A wrapping rich text sized by its layout (one paragraph).</summary>
        private static Text CreateParagraphText(Transform parent, string content, int size, Color color, float lineSpacing)
        {
            Text text = CreateText(parent, content, size, TextAnchor.UpperLeft, color);
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = lineSpacing;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Text split at its blank lines into paragraphs (trimmed, empty ones dropped). Pure, for the tests.</summary>
        internal static List<string> SplitParagraphs(string text)
        {
            var paragraphs = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return paragraphs;
            foreach (string part in ParagraphBreak.Split(text.Replace("\r", string.Empty)))
            {
                string paragraph = part.Trim('\n', ' ', '\t');
                if (paragraph.Length > 0) paragraphs.Add(paragraph);
            }
            return paragraphs;
        }

        /// <summary>Shows <paramref name="text"/> as one text per paragraph in <paramref name="parent"/>, reusing the pool's.</summary>
        private static void SetParagraphs(RectTransform parent, List<Text> pool, string text, int size, Color color, float lineSpacing)
        {
            List<string> paragraphs = SplitParagraphs(text);
            for (int i = 0; i < Mathf.Max(paragraphs.Count, pool.Count); i++)
            {
                if (i >= pool.Count) pool.Add(CreateParagraphText(parent, string.Empty, size, color, lineSpacing));
                bool used = i < paragraphs.Count;
                pool[i].text = used ? paragraphs[i] : string.Empty;
                pool[i].gameObject.SetActive(used);
            }
        }

        private void AddGuideCallouts(string notes) => AddGuideCalloutsTo(loreGuide, notes);

        /// <summary>Splits the notes into (heading, rich-text body) boxes. Pure, for the tests.</summary>
        internal static List<(string heading, string body)> ParseCallouts(string notes)
        {
            var boxes = new List<(string, string)>();
            if (string.IsNullOrWhiteSpace(notes)) return boxes;

            string heading = null;
            var body = new StringBuilder();
            void Flush()
            {
                string text = body.ToString().Trim('\n');
                if (heading != null || text.Length > 0) boxes.Add(((heading ?? "NOTE").Trim().ToUpperInvariant(), ColorGradeCodes(text)));
                body.Clear();
            }

            foreach (string raw in notes.Replace("\r", string.Empty).Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("## "))
                {
                    if (heading != null || body.Length > 0) Flush();
                    heading = line.Substring(3);
                    continue;
                }
                if (body.Length > 0) body.Append('\n');
                body.Append(line.StartsWith("- ") ? BulletMark + line.Substring(2) : line);
            }
            Flush();
            return boxes;
        }

        /// <summary>Colours every C-n, B-n and T-n by where it sits on its scale.</summary>
        internal static string ColorGradeCodes(string text)
        {
            return GuideCodePattern.Replace(text, match =>
            {
                char scale = match.Groups[1].Value[0];
                int level = match.Groups[2].Value[0] - '0';
                int max = scale == 'B' ? R07Scale.MaxBiological : R07Scale.MaxContamination; // C and T both run 0 to 5
                if (level > max) return match.Value;
                return "<color=" + SeverityHex(level, max) + ">" + match.Value + "</color>";
            });
        }

        // ─────────────────────────────────────────────────────
        //  Layout helpers
        // ─────────────────────────────────────────────────────

        /// <summary>A heading with what it heads kept close under it (the blocks around it keep the wider gap).</summary>
        private static RectTransform AddGuideSection(RectTransform parent, string label)
        {
            RectTransform section = GuideBox(parent, "Section", true, new RectOffset(0, 0, 0, 0), GuideSectionGap, null);
            AddGuideHeading(section, label);
            return section;
        }

        private static void AddGuideHeading(RectTransform parent, string label)
        {
            RectTransform row = GuideBox(parent, "Heading", false, new RectOffset(0, 0, 0, 0), 12f, null);
            Text text = CreateText(row, "// " + label, 11, TextAnchor.MiddleLeft, AmberColor);
            GuidePrefer(text, width: label.Length * 11f + 40f);
            Image rule = CreateImage(row, "Rule", new Color(AmberColor.r, AmberColor.g, AmberColor.b, 0.3f));
            rule.raycastTarget = false;
            GuidePrefer(rule, flexibleWidth: 1f, height: 2f);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
        }

        /// <summary>A rect with a vertical or horizontal layout group (children fill across; a row's children fill its height).</summary>
        private static RectTransform GuideBox(Transform parent, string name, bool vertical, RectOffset padding, float spacing, Color? background)
        {
            RectTransform rect = CreateRect(parent, name);
            if (background.HasValue)
            {
                Image image = rect.gameObject.AddComponent<Image>();
                image.color = background.Value;
                image.raycastTarget = false;
            }

            HorizontalOrVerticalLayoutGroup layout = vertical
                ? rect.gameObject.AddComponent<VerticalLayoutGroup>()
                : (HorizontalOrVerticalLayoutGroup)rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = vertical;
            layout.childForceExpandHeight = !vertical;
            return rect;
        }

        private static void GuidePrefer(Component target, float width = -1f, float height = -1f, float flexibleWidth = -1f, float minHeight = -1f)
        {
            LayoutElement element = target.GetComponent<LayoutElement>();
            if (element == null) element = target.gameObject.AddComponent<LayoutElement>();
            if (width >= 0f) { element.preferredWidth = width; element.minWidth = width; }
            if (height >= 0f) { element.preferredHeight = height; element.minHeight = height; }
            if (flexibleWidth >= 0f) element.flexibleWidth = flexibleWidth;
            if (minHeight >= 0f) element.minHeight = minHeight;
        }

        private static Color SeverityColor(int level, int max)
        {
            return ColorUtility.TryParseHtmlString(SeverityHex(level, max), out Color color) ? color : AmberColor;
        }
    }
}
