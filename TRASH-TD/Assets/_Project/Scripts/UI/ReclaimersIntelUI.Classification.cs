using UnityEngine;
using UnityEngine.UI;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The NERC R-Ø7 Classification System on a record: three square badges, C1 B4 T3, right-aligned on the file's FILE line,
    // with nothing else (the scales themselves are explained in the lore dossier's WLD-04 files). Operator and enemy files
    // show them in the gallery, site files in the lore dossier. Each badge is filled with the colour of how far up its own
    // scale it sits, so the three read independently: a C5 can sit next to a T0. Unknown (unassessed, or a locked file): C? B? T?.
    public partial class ReclaimersIntelUI
    {
        private const float ClassBadgeSize = 30f;
        private const float ClassBadgeGap = 6f;
        private const int ClassBadgeFontSize = 12;
        private static readonly Color ClassBadgeUnknown = new Color(0.45f, 0.78f, 0.56f, 0.16f);

        private sealed class ClassBadges
        {
            public RectTransform Root;
            public readonly Image[] Boxes = new Image[3];
            public readonly Text[] Codes = new Text[3];
        }

        private ClassBadges galleryBadges;
        private ClassBadges loreBadges;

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

        /// <summary>A badge's text: the scale's letter and level with no dash ("C3"), or "C?" when unknown. Pure, for the tests.</summary>
        internal static string BadgeCode(string code) => string.IsNullOrEmpty(code) ? "?" : code.Replace("-", string.Empty);

        // ─────────────────────────────────────────────────────
        //  Badges
        // ─────────────────────────────────────────────────────

        /// <summary>Three squares, right-aligned to <paramref name="right"/> and centred on <paramref name="centerY"/>.</summary>
        private static ClassBadges BuildClassBadges(Transform parent, float right, float centerY)
        {
            var badges = new ClassBadges { Root = CreateRect(parent, "R07Classification") };
            PlaceClassBadges(badges, right, centerY);
            for (int i = 0; i < 3; i++)
            {
                Image box = CreateImage(badges.Root, "Badge", ClassBadgeUnknown);
                box.raycastTarget = false;
                PlaceTopLeft(box.rectTransform, i * (ClassBadgeSize + ClassBadgeGap), 0f, ClassBadgeSize, ClassBadgeSize);
                Text code = CreateText(box.transform, string.Empty, ClassBadgeFontSize, TextAnchor.MiddleCenter, HintColor);
                code.raycastTarget = false;
                SetStretch(code.rectTransform);
                badges.Boxes[i] = box;
                badges.Codes[i] = code;
            }
            badges.Root.gameObject.SetActive(false);
            return badges;
        }

        private static void PlaceClassBadges(ClassBadges badges, float right, float centerY)
        {
            float width = ClassBadgeSize * 3f + ClassBadgeGap * 2f;
            PlaceTopLeft(badges.Root, right - width, centerY - ClassBadgeSize * 0.5f, width, ClassBadgeSize);
        }

        /// <summary>
        /// Shows <paramref name="rating"/> on the badges; <paramref name="hidden"/> (a locked file) or an unassessed rating shows
        /// C? B? T?. <paramref name="show"/> false hides them (a file with no rating, or no file).
        /// </summary>
        private static void ShowClassBadges(ClassBadges badges, R07Classification rating, bool hidden, bool show = true)
        {
            badges.Root.gameObject.SetActive(show);
            if (!show) return;

            bool known = !hidden && R07Scale.IsAssessed(rating);
            R07Classification shown = known ? rating : null;
            SetBadge(badges, 0, R07Scale.ContaminationCode(shown), known, R07Scale.Contamination(rating), R07Scale.MaxContamination);
            SetBadge(badges, 1, R07Scale.BiologicalCode(shown), known, R07Scale.Biological(rating), R07Scale.MaxBiological);
            SetBadge(badges, 2, R07Scale.ThreatCode(shown), known, R07Scale.Threat(rating), R07Scale.MaxThreat);
        }

        private static void SetBadge(ClassBadges badges, int index, string code, bool known, int level, int max)
        {
            badges.Codes[index].text = BadgeCode(code);
            if (known && ColorUtility.TryParseHtmlString(SeverityHex(level, max), out Color color))
            {
                badges.Boxes[index].color = color;
                badges.Codes[index].color = GuideInk;
            }
            else
            {
                badges.Boxes[index].color = ClassBadgeUnknown;
                badges.Codes[index].color = HintColor;
            }
        }

        // ── Gallery (operators and enemies) ──

        private void BuildClassificationCode()
        {
            galleryBadges = BuildClassBadges(galleryCard, InfoX + InfoWidth, 98f); // on the FILE line, clear of the name under it
        }

        /// <summary>Shows a unit's rating; a locked (unmet) enemy shows only unknowns.</summary>
        private void ShowEntryClassification(IntelEntry entry, bool locked)
        {
            R07Classification rating = entry == null ? null : entry.Operator != null ? entry.Operator.classification : entry.Enemy?.classification;
            ShowClassBadges(galleryBadges, rating, locked, entry != null);
        }
    }
}
