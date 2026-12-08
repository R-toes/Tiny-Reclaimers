using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrashTD.UI
{
    /// <summary>
    /// Lets the player drag a HUD panel around by its background (mouse or finger). The panel can't leave the screen
    /// and stays where it was put until the stage is left. Buttons inside it need <see cref="Hold"/>, or a slightly
    /// moving finger would drag the panel instead of pressing them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DraggablePanel : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private RectTransform panel;
        private RectTransform attached;     // hangs outside the panel; its visible children stay on screen too
        private Vector2 grabOffset;
        private bool dragging;
        private bool moved;
        private readonly Vector3[] corners = new Vector3[4];

        public static void Attach(GameObject target, RectTransform attached = null)
        {
            var draggable = target.AddComponent<DraggablePanel>();
            draggable.panel = (RectTransform)target.transform;
            draggable.attached = attached;
        }

        /// <summary>Keeps presses on this child from dragging the panel around it.</summary>
        public static void Hold(GameObject child)
        {
            child.AddComponent<DragHold>();
        }

        /// <summary>A small row of dots at the top of the panel, to show it can be moved.</summary>
        public static void AddGrip(Transform panelTransform, float x)
        {
            var grip = new GameObject("DragGrip", typeof(RectTransform));
            grip.transform.SetParent(panelTransform, false);
            var rect = (RectTransform)grip.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -8f);
            rect.sizeDelta = new Vector2(52f, 10f);

            for (int i = 0; i < 12; i++)
            {
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                dot.transform.SetParent(grip.transform, false);
                var image = dot.GetComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0.3f);
                image.raycastTarget = false;
                var dotRect = image.rectTransform;
                dotRect.anchorMin = dotRect.anchorMax = dotRect.pivot = new Vector2(0f, 1f);
                dotRect.anchoredPosition = new Vector2(i / 2 * 10f, -(i % 2) * 6f);
                dotRect.sizeDelta = new Vector2(4f, 4f);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragging = false;
            if (eventData.button != PointerEventData.InputButton.Left) return;
            dragging = TryPointer(eventData.pressPosition, out Vector2 pointer);
            if (dragging) grabOffset = panel.anchoredPosition - pointer;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || !TryPointer(eventData.position, out Vector2 pointer)) return;
            panel.anchoredPosition = pointer + grabOffset;
            moved = true;
            KeepOnScreen();
        }

        private void LateUpdate()
        {
            // A moved panel is held on screen when the window or the panel's size changes
            if (moved) KeepOnScreen();
        }

        private bool TryPointer(Vector2 screenPosition, out Vector2 local)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)panel.parent,
                CrtDisplay.ScreenToPicture(screenPosition), camera, out local);
        }

        private void KeepOnScreen()
        {
            var screen = (RectTransform)panel.parent;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            Include(panel, screen, ref min, ref max);
            if (attached != null)
            {
                foreach (RectTransform child in attached)
                {
                    if (child.gameObject.activeSelf) Include(child, screen, ref min, ref max);
                }
            }

            // If something can't fit, its left and top edges win
            Rect bounds = screen.rect;
            var push = Vector2.zero;
            if (max.x > bounds.xMax) push.x = bounds.xMax - max.x;
            if (min.x + push.x < bounds.xMin) push.x = bounds.xMin - min.x;
            if (min.y < bounds.yMin) push.y = bounds.yMin - min.y;
            if (max.y + push.y > bounds.yMax) push.y = bounds.yMax - max.y;
            panel.anchoredPosition += push;
        }

        private void Include(RectTransform rect, RectTransform screen, ref Vector2 min, ref Vector2 max)
        {
            rect.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                Vector2 point = screen.InverseTransformPoint(corner);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
        }

        /// <summary>Takes the drag itself and does nothing with it, so the press stays a click.</summary>
        private sealed class DragHold : MonoBehaviour, IDragHandler
        {
            public void OnDrag(PointerEventData eventData) { }
        }
    }
}
