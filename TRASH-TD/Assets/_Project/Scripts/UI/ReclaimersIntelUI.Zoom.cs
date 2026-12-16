using UnityEngine;
using UnityEngine.InputSystem;

namespace TrashTD.UI
{
    // The way into a file and back (team 2026-12-17: "zoom in on the screen in the picker since the actual menu is like a
    // screen already"). OPEN: the picker grows round its CRT, easing, until the glass sits on the monitor's screen (0.36 s);
    // then the monitor fades in over it with its screen flooded in the glass's glow (0.12 s), which hides the jump from the
    // picker's big pixels to the frame's; then the file opens and the monitor's own redraw sweeps it in. BACK runs the same in
    // reverse and leaves the picker on that file. Only these two zoom: the tabs inside the monitor just redraw, and CLOSE
    // closes straight away. A click, a tap or a key skips to the end. Unscaled time, since Intel also opens from the pause menu.
    public partial class ReclaimersIntelUI
    {
        private const float ZoomGrowSeconds = 0.36f;
        private const float ZoomBlendSeconds = 0.12f;

        private enum ZoomDirection { None, In, Out }

        private ZoomDirection zoomDirection;
        private float zoomTime;
        private int zoomDossier;
        private CanvasGroup choiceGroup;
        private Vector2 zoomGlass;   // the picker's glass centre, in the picker's own units from its centre
        private Vector2 zoomTarget;  // the monitor screen's centre, in the panel's units from its centre
        private float zoomScale;     // the picker's scale when its glass covers the screen

        private bool IsZooming => zoomDirection != ZoomDirection.None;

        /// <summary>OPEN on the picker: zoom into its screen, then open file <paramref name="index"/>.</summary>
        private void StartZoomIn(int index)
        {
            zoomDossier = index;
            lastDossier = index;
            BeginZoom(ZoomDirection.In);
            galleryCard.gameObject.SetActive(false);
            loreCard.gameObject.SetActive(false);
            FloodMonitor(ScreenShadowColors[index]);
            SetMonitorChannel(index);
            monitorGroup.alpha = 0f;
            ApplyZoom(0f);
        }

        /// <summary>BACK from a file: flood the screen, fade the monitor off the zoomed picker, and zoom back out to it.</summary>
        private void StartZoomOut()
        {
            int index = OpenChannel;
            lastDossier = index;
            CloseNotes(false);
            playingFrames = null;
            hoveredPick = -1;
            choiceCard.gameObject.SetActive(true);
            SetChoiceFocus(index, false);
            BeginZoom(ZoomDirection.Out);
            galleryCard.gameObject.SetActive(false);
            loreCard.gameObject.SetActive(false);
            FloodMonitor(ScreenShadowColors[index]);
            ApplyZoom(0f);
        }

        private void BeginZoom(ZoomDirection direction)
        {
            zoomDirection = direction;
            zoomTime = 0f;
            activeCard = null;          // no pop-in on top of the zoom
            panelGroup.alpha = 1f;
            ShowMonitor(true);          // lays the screen out, so it can be measured
            MeasureZoom();
            monitorGroup.blocksRaycasts = false;
            choiceGroup.blocksRaycasts = false;
        }

        /// <summary>Where the picker's glass has to go: the monitor screen's centre and size in the panel.</summary>
        private void MeasureZoom()
        {
            var panelRect = (RectTransform)panel.transform;
            var corners = new Vector3[4];
            monitorScreen.GetWorldCorners(corners);
            Vector2 low = panelRect.InverseTransformPoint(corners[0]);
            Vector2 high = panelRect.InverseTransformPoint(corners[2]);
            zoomTarget = (low + high) * 0.5f;

            // The glass is placed from the picker's top-left (PlaceTopLeft: anchoredPosition is (x, -y))
            RectTransform glass = consoleScreen.rectTransform;
            Vector2 glassSize = glass.rect.size, cardSize = choiceCard.rect.size, at = glass.anchoredPosition;
            zoomGlass = new Vector2(at.x + (glassSize.x - cardSize.x) * 0.5f, at.y + (cardSize.y - glassSize.y) * 0.5f);
            zoomScale = ((high.x - low.x) / glassSize.x + (high.y - low.y) / glassSize.y) * 0.5f;
        }

        private static float EaseInOut(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;

        /// <summary>The picker at zoom <paramref name="k"/> (0 as it sits, 1 with its glass on the monitor's screen).</summary>
        private void PlacePickerZoom(float k)
        {
            float scale = Mathf.Lerp(1f, zoomScale, k);
            Vector2 centre = Vector2.Lerp(zoomGlass, zoomTarget, k);
            choiceCard.localScale = Vector3.one * scale;
            choiceCard.anchoredPosition = centre - zoomGlass * scale;
        }

        /// <summary>Runs the zoom; returns true while it plays (input then only skips it).</summary>
        private bool AnimateZoom(float dt)
        {
            if (!IsZooming) return false;
            bool skip = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                        (Pointer.current != null && Pointer.current.press.wasPressedThisFrame);
            zoomTime = skip ? ZoomGrowSeconds + ZoomBlendSeconds : zoomTime + dt;
            ApplyZoom(zoomTime);
            return true;
        }

        private void ApplyZoom(float time)
        {
            float total = ZoomGrowSeconds + ZoomBlendSeconds;
            if (zoomDirection == ZoomDirection.In)
            {
                PlacePickerZoom(EaseInOut(Mathf.Clamp01(time / ZoomGrowSeconds)));
                monitorGroup.alpha = Mathf.Clamp01((time - ZoomGrowSeconds) / ZoomBlendSeconds);
                if (time >= total) FinishZoom();
            }
            else if (zoomDirection == ZoomDirection.Out)
            {
                monitorGroup.alpha = 1f - Mathf.Clamp01(time / ZoomBlendSeconds);
                PlacePickerZoom(EaseInOut(1f - Mathf.Clamp01((time - ZoomBlendSeconds) / ZoomGrowSeconds)));
                if (time >= total) FinishZoom();
            }
        }

        private void FinishZoom()
        {
            ZoomDirection direction = zoomDirection;
            ResetZoom();
            if (direction == ZoomDirection.In)
            {
                OpenDossier(zoomDossier); // hides the picker; the file redraws onto the screen
            }
            else
            {
                ShowMonitor(false);
                monitorCover.gameObject.SetActive(false);
            }
        }

        /// <summary>Puts everything back where it rests (also when Intel closes mid-zoom).</summary>
        private void ResetZoom()
        {
            zoomDirection = ZoomDirection.None;
            choiceCard.localScale = Vector3.one;
            choiceCard.anchoredPosition = Vector2.zero;
            choiceGroup.blocksRaycasts = true;
            monitorGroup.alpha = 1f;
            monitorGroup.blocksRaycasts = true;
        }
    }
}
