using UnityEngine;
using UnityEngine.UI;
using static TrashTD.UI.MachineKit;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The monitor the inspection and lore screens are shown on (team 2026-12-11: "so the whole menu would look like its inside
    // the screen of a machine", "use the whole screen for the border"; redrawn 2026-12-17 as the picker's screen frame, so the
    // picker can zoom into its screen and land here, ReclaimersIntelUI.Zoom). The frame is one pixel-art sprite from
    // Resources/UI/IntelConsole (monitor_frame, drawn by Tools/intel_console_art.py) at 4 canvas pixels per art pixel, 1920 x 1080:
    // steel with bolted side plates, the hood round the glass (visor lip, rounded bezel, corner screws), the glass's ink rim and
    // dithered dark corners, and a control strip under it (speaker grille, power lamp, a lamp for each file, vents) over a
    // hazard-striped lip. The files screen is set into the glass at its full 1760 x 980; the channel lamps and a glint in the
    // glass's corner follow the open file. Steel (monitor_steel, tiled at the same pixel size) fills any canvas wider or taller
    // than the frame, with grime round the edges; the frame and screen scale down together when the canvas is smaller.
    public partial class ReclaimersIntelUI
    {
        // The frame's layout in art pixels (python Tools/intel_console_art.py --layout)
        private const int MonitorArtWidth = 480;
        private const int MonitorArtHeight = 270;
        private static readonly Vector2Int MonitorGlassAt = new Vector2Int(20, 8);
        private static readonly Vector2Int[] MonitorLampCentres = { new Vector2Int(230, 262), new Vector2Int(240, 262), new Vector2Int(250, 262) };
        private static readonly Vector2Int MonitorGlintAt = new Vector2Int(24, 11);
        private const float MonitorWidth = MonitorArtWidth * ArtScale;    // 1920
        private const float MonitorHeight = MonitorArtHeight * ArtScale;  // 1080
        private const float MonitorRedrawDuration = 0.3f;

        private RectTransform monitorHousing;
        private CanvasGroup monitorGroup;
        private RectTransform monitorMount;
        private RectTransform monitorScreen;
        private CanvasGroup monitorScreenGroup;
        private Image monitorCover;     // the screen still dark below the sweeping line (or flooded, as the picker zooms in)
        private Image monitorScanBar;
        private Image monitorGlint;
        private readonly Image[] monitorLamps = new Image[DossierCount];
        private float monitorRedrawTime = MonitorRedrawDuration;

        /// <summary>Builds the housing and moves the inspection and lore cards into its screen.</summary>
        private void BuildMonitorHousing()
        {
            Image housing = CreateImage(panel.transform, "IntelMonitor", Color.white);
            housing.sprite = LoadConsoleSprite("monitor_steel");
            housing.type = Image.Type.Tiled;
            housing.pixelsPerUnitMultiplier = 1f / ArtScale; // one texel to four canvas pixels, as the frame
            housing.raycastTarget = true;
            monitorHousing = housing.rectTransform;
            SetStretch(monitorHousing);
            monitorGroup = housing.gameObject.AddComponent<CanvasGroup>();
            Image grime = CreateImage(monitorHousing, "Grime", new Color(0f, 0f, 0f, 0.5f));
            grime.sprite = EdgeShadeSprite();
            SetStretch(grime.rectTransform);

            // The frame and the screen in it are placed from the mount's top-left and scale together
            monitorMount = CreateRect(monitorHousing, "ScreenMount");
            monitorMount.anchorMin = monitorMount.anchorMax = monitorMount.pivot = new Vector2(0.5f, 0.5f);
            monitorMount.sizeDelta = new Vector2(MonitorWidth, MonitorHeight);
            Transform mount = monitorMount;

            float screenX = MonitorGlassAt.x * ArtScale, screenY = MonitorGlassAt.y * ArtScale;
            Image glassBack = CreateImage(mount, "GlassBack", Ink);
            PlaceTopLeft(glassBack.rectTransform, screenX, screenY, GalleryWidth, GalleryHeight);

            monitorScreen = CreateRect(mount, "Screen");
            PlaceTopLeft(monitorScreen, screenX, screenY, GalleryWidth, GalleryHeight);
            foreach (RectTransform card in new[] { galleryCard, loreCard })
            {
                card.SetParent(monitorScreen, false);
                SetCentered(card, GalleryWidth, GalleryHeight);
                // The glass's rim is the edge now: the card's own outline and outside corner brackets go
                Outline outline = card.GetComponent<Outline>();
                if (outline != null) outline.enabled = false;
                foreach (Transform child in card)
                    if (child.name == "CornerBracket") child.gameObject.SetActive(false);
            }

            // Over the cards: the redraw's dark cover and its sweeping line
            monitorScreenGroup = monitorScreen.gameObject.AddComponent<CanvasGroup>();
            monitorCover = CreateImage(monitorScreen, "RedrawCover", Ink);
            PlaceTopLeft(monitorCover.rectTransform, 0f, 0f, GalleryWidth, GalleryHeight);
            monitorScanBar = CreateImage(monitorScreen, "RedrawLine", Color.white);
            PlaceTopLeft(monitorScanBar.rectTransform, 0f, 0f, GalleryWidth, 6f);
            monitorCover.gameObject.SetActive(false);
            monitorScanBar.gameObject.SetActive(false);

            // The frame over the screen's edges, the glint and the channel lamps
            PlaceArt(mount, "Frame", LoadConsoleSprite("monitor_frame"), 0, 0);
            monitorGlint = PlaceArt(mount, "Glint", LoadConsoleSprite("monitor_glint"), MonitorGlintAt.x, MonitorGlintAt.y);
            for (int i = 0; i < DossierCount; i++)
                monitorLamps[i] = PlaceArt(mount, "ChannelLamp_" + DossierKeys[i], dossierArt[i].LampOff,
                    MonitorLampCentres[i].x - 1, MonitorLampCentres[i].y - 1);
            monitorHousing.gameObject.SetActive(false);
        }

        /// <summary>The channel lamps and the glint show file <paramref name="index"/> (0 Operators, 1 Hostiles, 2 Lore).</summary>
        private void SetMonitorChannel(int index)
        {
            for (int i = 0; i < DossierCount; i++) monitorLamps[i].sprite = i == index ? dossierArt[i].LampOn : dossierArt[i].LampOff;
            Color glint = ScreenNameColors[index];
            monitorGlint.color = new Color(glint.r, glint.g, glint.b, 0.35f);
        }

        /// <summary>The open file's index on the channel lamps.</summary>
        private int OpenChannel => loreCard.gameObject.activeSelf ? 2 : dossier == Dossier.Operators ? 0 : 1;

        /// <summary>
        /// The screen redraws, as the draft console's monitor does: the new file flickers in behind a bright line, in the
        /// dossier's colour, sweeping down the screen. The housing round it stays put.
        /// </summary>
        private void RedrawMonitor(Color line)
        {
            SetMonitorChannel(OpenChannel);
            monitorRedrawTime = 0f;
            monitorCover.color = Ink;
            monitorScanBar.color = new Color(line.r, line.g, line.b, 0.7f);
            monitorCover.gameObject.SetActive(true);
            monitorScanBar.gameObject.SetActive(true);
            AnimateMonitor(0f);
        }

        private void AnimateMonitor(float dt)
        {
            if (monitorRedrawTime >= MonitorRedrawDuration) return;
            monitorRedrawTime += dt;
            float k = Mathf.Clamp01(monitorRedrawTime / MonitorRedrawDuration);
            bool dropout = k < 0.4f && (int)(monitorRedrawTime * 36f) % 2 == 1;
            monitorScreenGroup.alpha = Mathf.Clamp01(0.2f + k * 2.5f) * (dropout ? 0.55f : 1f);
            float lineY = GalleryHeight * k;
            PlaceTopLeft(monitorCover.rectTransform, 0f, lineY, GalleryWidth, GalleryHeight - lineY);
            monitorScanBar.rectTransform.anchoredPosition = new Vector2(0f, -lineY + 3f);
            if (k < 1f) return;
            monitorScreenGroup.alpha = 1f;
            monitorCover.gameObject.SetActive(false);
            monitorScanBar.gameObject.SetActive(false);
        }

        /// <summary>The screen filled with one colour: the picker's glass glow as it lands on the monitor (ReclaimersIntelUI.Zoom).</summary>
        private void FloodMonitor(Color color)
        {
            monitorRedrawTime = MonitorRedrawDuration;
            monitorScreenGroup.alpha = 1f;
            monitorCover.color = color;
            PlaceTopLeft(monitorCover.rectTransform, 0f, 0f, GalleryWidth, GalleryHeight);
            monitorCover.gameObject.SetActive(true);
            monitorScanBar.gameObject.SetActive(false);
        }

        /// <summary>Shows or hides the housing. Shown, the frame and its screen are scaled to fit the canvas (never above 1), centred.</summary>
        private void ShowMonitor(bool on)
        {
            monitorHousing.gameObject.SetActive(on);
            if (!on) return;
            Vector2 canvas = monitorHousing.rect.size;
            float scale = Mathf.Clamp(Mathf.Min(canvas.x / MonitorWidth, canvas.y / MonitorHeight), 0.1f, 1f);
            monitorMount.localScale = Vector3.one * scale;
            monitorMount.anchoredPosition = Vector2.zero;
        }
    }
}
