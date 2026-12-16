using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrashTD.UI
{
    /// <summary>
    /// A key on the Intel dossier console (ReclaimersIntelUI.Choice): a pixel-art cap that lights up and gets a ring under the pointer
    /// (or while <see cref="SetLit"/> lights it from elsewhere) and swaps to its pressed sprite, dropping its label one art pixel,
    /// while held. A click fires <see cref="Pressed"/>; <see cref="Tap"/> does the same from
    /// the keyboard, showing the cap down for a moment. Time is unscaled, since Intel also opens from the pause menu.
    /// </summary>
    internal sealed class IntelConsoleKey : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler,
        IPointerExitHandler, IPointerClickHandler
    {
        private const float TapSeconds = 0.09f;

        private Image cap;
        private Sprite upSprite;
        private Sprite hoverSprite;
        private Sprite downSprite;
        private GameObject ring;
        private RectTransform label;
        private Vector2 labelRest;
        private float labelDrop;
        private bool held;
        private bool hovered;
        private bool litFromOutside;
        private float tapTimer;

        public Action Pressed;
        public Action Hovered;

        public bool IsDown { get; private set; }

        public bool IsLit => !IsDown && (hovered || litFromOutside);

        public void Init(Image keyCap, Sprite up, Sprite hover, Sprite down, Image hoverRing, RectTransform keyLabel, float drop)
        {
            cap = keyCap;
            ring = hoverRing != null ? hoverRing.gameObject : null;
            upSprite = up;
            hoverSprite = hover;
            downSprite = down;
            label = keyLabel;
            labelRest = keyLabel != null ? keyLabel.anchoredPosition : Vector2.zero;
            labelDrop = drop;
            cap.raycastTarget = true;
            Show(false);
        }

        /// <summary>The keyboard's press: the cap goes down for a moment and the key fires.</summary>
        public void Tap()
        {
            Show(true);
            tapTimer = TapSeconds;
            Pressed?.Invoke();
        }

        /// <summary>Lights the cap as if hovered: another part that does the same thing is under the pointer.</summary>
        public void SetLit(bool lit)
        {
            litFromOutside = lit;
            Show(IsDown);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            Show(IsDown || held);
            Hovered?.Invoke();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            held = true;
            Show(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            held = false;
            if (tapTimer <= 0f) Show(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            held = false;
            Show(tapTimer > 0f);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Pressed?.Invoke();
        }

        private void OnDisable()
        {
            held = false;
            hovered = false;
            litFromOutside = false;
            tapTimer = 0f;
            if (cap != null) Show(false);
        }

        private void Update()
        {
            if (tapTimer <= 0f) return;
            tapTimer -= Time.unscaledDeltaTime;
            if (tapTimer <= 0f && !held) Show(false);
        }

        private void Show(bool down)
        {
            IsDown = down;
            bool lit = hovered || litFromOutside;
            cap.sprite = down ? downSprite : lit ? hoverSprite : upSprite;
            if (ring != null) ring.SetActive(lit);
            if (label != null) label.anchoredPosition = labelRest + (down ? new Vector2(0f, -labelDrop) : Vector2.zero);
        }
    }
}
