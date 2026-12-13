using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrashTD.UI
{
    /// <summary>
    /// A push button on a control deck: its cap sinks into the well while held (or when tapped from the keyboard),
    /// brightens under the pointer and goes dark while the button can't be used. Uses unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public class ConsoleKey : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        private const float Travel = 8f;
        private const float TapTime = 0.12f;

        private Button button;
        private RectTransform cap;
        private Image face, side, topLight;
        private Text label;
        private Color faceColor, inkColor;
        private Color? disabledColor;
        private Vector2 capRest;
        private bool hovered, held, latched;
        private float tappedUntil;

        public void Bind(Button owner, RectTransform capRect, Image faceImage, Image sideImage, Image topLightImage,
            Text caption, Color color, Color ink)
        {
            button = owner;
            cap = capRect;
            face = faceImage;
            side = sideImage;
            topLight = topLightImage;
            label = caption;
            faceColor = color;
            inkColor = ink;
            capRest = cap.anchoredPosition;
            Refresh();
        }

        /// <summary>What the cap shows while the button can't be used; null is the normal colour, unlit.</summary>
        public void SetDisabledColor(Color? color)
        {
            disabledColor = color;
            Refresh();
        }

        /// <summary>A latched key stays down and darker, like the chosen one of a row of channel keys.</summary>
        public void SetLatched(bool on)
        {
            latched = on;
            Refresh();
        }

        /// <summary>Presses the cap briefly, for keyboard shortcuts.</summary>
        public void Tap()
        {
            tappedUntil = Time.unscaledTime + TapTime;
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (button == null || cap == null) return;

            bool usable = button.interactable;
            bool down = latched || Time.unscaledTime < tappedUntil || (held && usable);
            cap.anchoredPosition = capRest + new Vector2(0f, down ? -Travel : 0f);

            Color color = usable ? faceColor : disabledColor ?? Color.Lerp(faceColor, Color.black, 0.6f);
            if (latched) color = Color.Lerp(color, Color.black, 0.45f);
            else if (usable && hovered) color = Color.Lerp(color, Color.white, 0.14f);
            face.color = color;
            side.color = Color.Lerp(color, Color.black, 0.55f);
            topLight.color = Color.Lerp(color, Color.white, usable ? 0.35f : 0.12f);

            // A disabled cap with its own colour (blocked) keeps a readable white caption
            label.color = usable ? inkColor
                : disabledColor.HasValue ? Color.white : Color.Lerp(faceColor, Color.white, 0.2f);
        }

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            held = false;
        }

        public void OnPointerDown(PointerEventData eventData) => held = true;

        public void OnPointerUp(PointerEventData eventData) => held = false;

        private void OnDisable()
        {
            hovered = false;
            held = false;
            tappedUntil = 0f;
        }
    }
}
