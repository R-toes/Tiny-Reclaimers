using UnityEngine;
using UnityEngine.UI;
using static TrashTD.UI.MachineKit;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The monitor the inspection and lore screens are shown on (team 2026-12-11: "so the whole menu would look like its inside
    // the screen of a machine", "use the whole screen for the border", then "add some details that would make it feel and look
    // like a machine"): steel from the picker console's parts (ReclaimersIntelUI.Choice; the draft console's look) filling the
    // whole canvas, so no background shows: brushed grain, edges darkened with grime. The screen is set into it a little
    // above centre (a drop shadow, a recessed bevel, an ink edge), between two bolted side rails with vent grilles, under a
    // row of screws. The lip below holds a steel control strip (green power lamp, speaker grille, a data
    // slot, two dials, vents) between hazard-striped end caps. No text on it. Both cards sit in the screen, so they pop in
    // inside the bezel; the screen and everything round it scale down when the canvas is too small (very wide screens).
    public partial class ReclaimersIntelUI
    {
        private const float MonitorEdge = 6f;      // the ink edge round the screen
        private const float MonitorBevel = 3f;     // the recessed bevel outside it
        private const float MonitorTop = 22f;      // steel above the screen, at least (with the lip, the screen fits 1080 at full size)
        private const float MonitorLip = 60f;      // steel below it, at least: the control strip
        private const float MonitorSide = 28f;     // steel left and right of it, at least
        private const float MountWidth = GalleryWidth + (MonitorEdge + MonitorBevel) * 2f;    // 1778
        private const float MountHeight = GalleryHeight + (MonitorEdge + MonitorBevel) * 2f;  // 998
        private const float RailWidth = 40f;
        private const float RailGap = 14f;         // between a side rail and the screen's bevel
        private const float RailReach = 600f;      // rails run this far past the screen, off the canvas's edge

        private RectTransform monitorHousing;
        private RectTransform monitorMount;
        private CanvasGroup monitorScreenGroup;
        private Image monitorCover;     // the screen still dark below the sweeping line
        private Image monitorScanBar;
        private float monitorRedrawTime = MonitorRedrawDuration;

        private const float MonitorRedrawDuration = 0.3f;

        /// <summary>Builds the housing and moves the inspection and lore cards into its screen.</summary>
        private void BuildMonitorHousing()
        {
            Image housing = CreateImage(panel.transform, "IntelMonitor", Metal);
            housing.raycastTarget = true;
            monitorHousing = housing.rectTransform;
            SetStretch(monitorHousing);

            Image grain = CreateImage(monitorHousing, "Grain", new Color(0f, 0f, 0f, 0.22f));
            grain.sprite = SteelGrainSprite();
            grain.type = Image.Type.Tiled;
            grain.raycastTarget = false;
            SetStretch(grain.rectTransform);
            Image grime = CreateImage(monitorHousing, "Grime", new Color(0f, 0f, 0f, 0.5f));
            grime.sprite = EdgeShadeSprite();
            grime.raycastTarget = false;
            SetStretch(grime.rectTransform);

            // Everything round the screen is placed from the mount's top-left and scales with it
            monitorMount = CreateRect(monitorHousing, "ScreenMount");
            monitorMount.anchorMin = monitorMount.anchorMax = monitorMount.pivot = new Vector2(0.5f, 0.5f);
            monitorMount.sizeDelta = new Vector2(MountWidth, MountHeight);
            Transform mount = monitorMount;

            ConsoleBox(mount, "Shadow", 6f, 8f, MountWidth, MountHeight, new Color(0f, 0f, 0f, 0.4f));
            BuildSideRail(mount, -RailGap - RailWidth);
            BuildSideRail(mount, MountWidth + RailGap);
            for (float x = 90f; x < MountWidth - 60f; x += 200f) ConsoleScrew(mount, x, -MonitorTop + 4f);

            // The recessed bevel (dark above and left, light below and right) round the ink edge
            ConsoleBox(mount, "BevelTop", 0f, 0f, MountWidth, MonitorBevel, MetalLo);
            ConsoleBox(mount, "BevelLeft", 0f, 0f, MonitorBevel, MountHeight, MetalLo);
            ConsoleBox(mount, "BevelBottom", 0f, MountHeight - MonitorBevel, MountWidth, MonitorBevel, MetalHi);
            ConsoleBox(mount, "BevelRight", MountWidth - MonitorBevel, 0f, MonitorBevel, MountHeight, MetalHi);
            ConsoleShape(mount, "ScreenEdge", MonitorBevel, MonitorBevel, MountWidth - MonitorBevel * 2f, MountHeight - MonitorBevel * 2f, Ink);

            BuildControlStrip(mount);

            RectTransform screen = CreateRect(mount, "Screen");
            PlaceTopLeft(screen, MonitorBevel + MonitorEdge, MonitorBevel + MonitorEdge, GalleryWidth, GalleryHeight);
            foreach (RectTransform card in new[] { galleryCard, loreCard })
            {
                card.SetParent(screen, false);
                SetCentered(card, GalleryWidth, GalleryHeight);
                // The screen's edge is the bezel now: the card's own outline and outside corner brackets go
                Outline outline = card.GetComponent<Outline>();
                if (outline != null) outline.enabled = false;
                foreach (Transform child in card)
                    if (child.name == "CornerBracket") child.gameObject.SetActive(false);
            }

            // Over the cards: the redraw's dark cover and its sweeping line
            monitorScreenGroup = screen.gameObject.AddComponent<CanvasGroup>();
            monitorCover = ConsoleBox(screen, "RedrawCover", 0f, 0f, GalleryWidth, GalleryHeight, Ink);
            monitorScanBar = ConsoleBox(screen, "RedrawLine", 0f, 0f, GalleryWidth, 6f, Color.white);
            monitorCover.gameObject.SetActive(false);
            monitorScanBar.gameObject.SetActive(false);
            monitorHousing.gameObject.SetActive(false);
        }

        /// <summary>
        /// The screen redraws, as the draft console's monitor does: the new file flickers in behind a bright line, in the
        /// dossier's colour, sweeping down the screen. The housing round it stays put.
        /// </summary>
        private void RedrawMonitor(Color line)
        {
            monitorRedrawTime = 0f;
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

        /// <summary>A bolted steel rail beside the screen, running off the canvas at both ends, with a vent grille halfway.</summary>
        private static void BuildSideRail(Transform mount, float x)
        {
            float top = -RailReach, height = MountHeight + RailReach * 2f;
            Image rail = SteelPlate(mount, "SideRail", x, top, RailWidth, height, Metal, MetalHi, MetalLo);
            for (float y = 40f; y < MountHeight; y += 160f)
                ConsoleScrew(rail.transform, (RailWidth - 15f) * 0.5f, RailReach + y);

            float grilleTop = RailReach + MountHeight * 0.5f - 90f;
            ConsoleShape(rail.transform, "Grille", 5f, grilleTop, RailWidth - 10f, 180f, Ink);
            for (int i = 0; i < 17; i++)
                ConsoleBox(rail.transform, "Slat", 9f, grilleTop + 8f + i * 10f, RailWidth - 18f, 4f, MetalLo);
        }

        /// <summary>
        /// The lip under the screen: hazard-striped end caps and a steel strip with the power lamp, a speaker grille, a data slot
        /// in the middle, two dials and vents.
        /// </summary>
        private static void BuildControlStrip(Transform mount)
        {
            const float capWidth = 44f;
            float y = MountHeight + 10f, height = MonitorLip - 20f;
            foreach (float x in new[] { 0f, MountWidth - capWidth })
            {
                ConsoleShape(mount, "EndCapEdge", x, y, capWidth, height, Ink);
                Image stripes = ConsoleBox(mount, "EndCap", x + 4f, y + 4f, capWidth - 8f, height - 8f, HazardYellow);
                stripes.sprite = HazardStripeSprite();
                stripes.type = Image.Type.Tiled;
            }

            float stripX = capWidth + 16f, stripWidth = MountWidth - (capWidth + 16f) * 2f;
            Image strip = SteelPlate(mount, "Strip", stripX + 3f, y + 3f, stripWidth - 6f, height - 6f, Metal, MetalHi, MetalLo);
            Transform face = strip.transform;
            float middle = (height - 6f) * 0.5f;

            CreateConsoleLamp(face, 24f, middle, 12f).Set(LampGreen, true);

            // Speaker grille: a grid of small holes
            for (int column = 0; column < 14; column++)
                for (int row = 0; row < 3; row++)
                    ConsoleBox(face, "Hole", 52f + column * 7f, middle - 10f + row * 7f, 4f, 4f, Ink);

            // The data slot, in the middle
            float slotX = (stripWidth - 6f) * 0.5f - 130f;
            ConsoleBox(face, "Slot", slotX, middle - 5f, 260f, 10f, Ink);
            ConsoleBox(face, "SlotLip", slotX + 6f, middle - 1f, 248f, 3f, Metal);

            // Two dials, then vents
            float right = stripWidth - 6f;
            foreach (float x in new[] { right - 236f, right - 196f })
            {
                ConsoleShape(face, "Dial", x, middle - 13f, 26f, 26f, Ink);
                ConsoleShape(face, "DialFace", x + 3f, middle - 10f, 20f, 20f, MetalHi);
                ConsoleBox(face, "DialMark", x + 12f, middle - 8f, 2f, 9f, Ink);
            }
            for (int i = 0; i < 9; i++) ConsoleBox(face, "Vent", right - 142f + i * 13f, middle - 9f, 6f, 18f, Ink);
        }

        /// <summary>
        /// Shows or hides the housing. Shown, the screen is scaled to fit the canvas (never above 1) with the steel margins round
        /// it, and sits a little above centre so the lip below is the deeper one.
        /// </summary>
        private void ShowMonitor(bool on)
        {
            monitorHousing.gameObject.SetActive(on);
            if (!on) return;
            Vector2 canvas = monitorHousing.rect.size;
            float scale = Mathf.Clamp(Mathf.Min(
                (canvas.x - MonitorSide * 2f) / MountWidth,
                (canvas.y - MonitorTop - MonitorLip) / MountHeight), 0.1f, 1f);
            monitorMount.localScale = Vector3.one * scale;
            monitorMount.anchoredPosition = new Vector2(0f, (MonitorLip - MonitorTop) * 0.5f * scale);
        }
    }
}
