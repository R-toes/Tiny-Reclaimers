using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The NERC R-Ø7 Classification System in the Intel: the combined code (R-Ø7 / C-3 / B-2 / T-4) on the right of a file's
    // FILE line, and a "// R-Ø7 CLASSIFICATION" breakdown (code, rating, scale) in its notes. Operator and enemy files show it
    // in the gallery, site files in the lore dossier. Each code is coloured by how far up its own scale it sits, so the three
    // read independently: a C-5 can sit next to a T-0.
    public partial class ReclaimersIntelUI
    {
        private const string ClassificationHeader = "// R-Ø7 CLASSIFICATION";
        private const string ClassificationPending = "PENDING NERC REVIEW";
        private const int ClassificationNamePad = 14;

        private Text classCodeText;
        private Text classHeader;
        private Text classText;

        /// <summary>The colour of a level on its scale: clinical green at 0, amber in the middle, alarm red at the top.</summary>
        private static string SeverityHex(int level, int max)
        {
            float f = max > 0 ? Mathf.Clamp01(level / (float)max) : 0f;
            if (f <= 0f) return "#7FE3A0";
            if (f <= 0.34f) return "#C9E070";
            if (f <= 0.67f) return "#FFC040";
            if (f < 1f) return "#FF8A3D";
            return "#FF4D4D";
        }

        private static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

        /// <summary>"R-Ø7 / C-3 / B-2 / T-4" with each code in its severity colour (greyed out while unassessed or unknown).</summary>
        private static string RichClassificationCode(R07Classification rating, bool hidden = false)
        {
            bool known = !hidden && R07Scale.IsAssessed(rating);
            R07Classification shown = known ? rating : null;
            return R07Scale.Designation
                   + " / " + Colored(R07Scale.ContaminationCode(shown), known, R07Scale.Contamination(rating), R07Scale.MaxContamination)
                   + " / " + Colored(R07Scale.BiologicalCode(shown), known, R07Scale.Biological(rating), R07Scale.MaxBiological)
                   + " / " + Colored(R07Scale.ThreatCode(shown), known, R07Scale.Threat(rating), R07Scale.MaxThreat);
        }

        private static string Colored(string code, bool known, int level, int max)
        {
            return "<color=" + (known ? SeverityHex(level, max) : Hex(HintColor)) + ">" + code + "</color>";
        }

        /// <summary>
        /// One line per scale: code, rating and the scale's name, e.g. "C-3  SEVERE        CONTAMINATION SEVERITY". The font is
        /// monospaced, so padding lines the columns up. An unassessed record reads PENDING NERC REVIEW.
        /// </summary>
        private static string ClassificationBreakdown(R07Classification rating)
        {
            if (!R07Scale.IsAssessed(rating)) return "<color=" + Hex(HintColor) + ">" + R07Scale.Format(null) + "\n" + ClassificationPending + "</color>";

            var text = new StringBuilder();
            AppendScale(text, R07Scale.ContaminationCode(rating), R07Scale.ContaminationName(rating), "CONTAMINATION SEVERITY",
                R07Scale.Contamination(rating), R07Scale.MaxContamination);
            text.Append('\n');
            AppendScale(text, R07Scale.BiologicalCode(rating), R07Scale.BiologicalName(rating), "BIOLOGICAL RESPONSE",
                R07Scale.Biological(rating), R07Scale.MaxBiological);
            text.Append('\n');
            AppendScale(text, R07Scale.ThreatCode(rating), R07Scale.ThreatName(rating), "THREAT ASSESSMENT",
                R07Scale.Threat(rating), R07Scale.MaxThreat);
            return text.ToString();
        }

        private static void AppendScale(StringBuilder text, string code, string name, string scale, int level, int max)
        {
            string hex = SeverityHex(level, max);
            text.Append("<color=").Append(hex).Append('>').Append(code).Append("  ")
                .Append(name.ToUpperInvariant().PadRight(ClassificationNamePad)).Append("</color>")
                .Append("<color=").Append(Hex(HintColor)).Append('>').Append(scale).Append("</color>");
        }

        // ── Gallery (operators and enemies) ──

        private void BuildClassificationCode()
        {
            classCodeText = CreateText(galleryCard, string.Empty, 10, TextAnchor.MiddleRight, LabelColor);
            classCodeText.supportRichText = true;
            PlaceTopLeft(classCodeText.rectTransform, InfoX, 88f, InfoWidth, 20f);
        }

        private void BuildClassificationNotes(RectTransform notesContent)
        {
            classHeader = CreateNotesText(notesContent, ClassificationHeader, 12, AccentColor);
            classText = CreateNotesText(notesContent, string.Empty, NotesFontSize, BodyColor);
            classText.supportRichText = true;
        }

        /// <summary>Shows a unit's rating; a locked (unmet) enemy shows only unknowns.</summary>
        private void ShowEntryClassification(IntelEntry entry, bool locked)
        {
            R07Classification rating = entry == null ? null : entry.Operator != null ? entry.Operator.classification : entry.Enemy?.classification;
            classCodeText.text = entry == null ? string.Empty : RichClassificationCode(rating, locked);
            classHeader.gameObject.SetActive(entry != null);
            classText.gameObject.SetActive(entry != null);
            classText.text = locked ? UnknownText : ClassificationBreakdown(rating);
        }
    }
}
