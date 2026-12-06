using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>
    /// The defeat screen: the whole display loses its signal. Static floods the full screen and the game behind it drops to
    /// a dim, frozen picture; then, "YOU DIED" style, a black band opens across the middle and a huge SIGNAL LOST fades in
    /// slowly, creeping larger, with recurring glitch bursts (colour-split ghosts, jitter, tearing bars). Nothing else is on
    /// screen until two small buttons (RETRY, STAGE SELECT) appear at the bottom. Enter or R retries.
    ///
    /// Built in code under <see cref="StageResultsUI"/>'s canvas and driven on unscaled time (the game is stopped). A click or
    /// key skips to the end, but not in the first moments, so a key the player was already pressing cannot skip it.
    /// </summary>
    internal sealed class SignalLostScreen : MonoBehaviour
    {
        // Timeline, in seconds after the signal is lost
        internal const float TitleStart = 1.0f;
        internal const float TitleFull = 2.8f;
        internal const float ButtonsStart = 3.6f;
        internal const float EndTime = ButtonsStart + 0.6f;
        private const float SkipGrace = 0.8f;

        private const float DimAlpha = 0.95f;
        private const float BandHeight = 400f;
        private const float TitleSize = 150f;
        private const int TearBarCount = 4;

        private static readonly Color Blood = new Color(0.86f, 0.15f, 0.17f, 1f);
        private static readonly Color Cyan = new Color(0.3f, 0.95f, 1f, 1f);
        private static readonly Color ButtonText = new Color(0.78f, 0.62f, 0.62f, 1f);
        private static readonly Color ButtonIdle = new Color(0.07f, 0.02f, 0.02f, 0.9f);
        private static readonly Color SelectedLabel = new Color(0.06f, 0.01f, 0.01f, 1f);

        private Image dim;
        private RawImage noise;
        private Image band;
        private Image rollBar;
        private readonly Image[] tearBars = new Image[TearBarCount];
        private Text titleRed;
        private Text titleCyan;
        private Text title;
        private RectTransform buttonRow;
        private CanvasGroup buttonGroup;
        private Button retryButton;
        private Button selectButton;

        private Action onRetry;
        private Action onStageSelect;
        private float elapsed;
        private bool skipRequested;
        private bool introDone;
        private float glitchTimer;
        private float glitchLeft;

        private static Texture2D noiseTexture;
        private static Sprite bandSprite;

        internal bool IntroDone => introDone;

        internal static SignalLostScreen Create(Transform parent, Action onRetry, Action onStageSelect)
        {
            var go = new GameObject("SignalLostScreen", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            SetStretch((RectTransform)go.transform);
            SignalLostScreen screen = go.AddComponent<SignalLostScreen>();
            screen.onRetry = onRetry;
            screen.onStageSelect = onStageSelect;
            screen.Build();
            go.SetActive(false);
            return screen;
        }

        internal void Show()
        {
            elapsed = 0f;
            skipRequested = false;
            introDone = false;
            glitchTimer = 0.5f;
            glitchLeft = 0f;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Apply(0f);
        }

        // ─────────────────────────────────────────────────────
        //  Timing (static functions, so the numbers are testable)
        // ─────────────────────────────────────────────────────

        /// <summary>How visible the title is, 0 to 1: nothing at first, then a slow fade-in.</summary>
        internal static float TitleAlpha(float t)
        {
            float k = Mathf.Clamp01((t - TitleStart) / (TitleFull - TitleStart));
            return k * k * (3f - 2f * k);
        }

        /// <summary>The title's size multiplier: it keeps creeping larger for as long as the screen is up.</summary>
        internal static float TitleScale(float t)
        {
            return 0.94f + 0.14f * Mathf.Clamp01(t / 12f);
        }

        /// <summary>How strong the full-screen static is: a hard flash when the signal drops, then it settles to a faint crawl.</summary>
        internal static float StaticAlpha(float t)
        {
            if (t < 0.2f) return 0.95f;
            if (t < 1.5f) return Mathf.Lerp(0.55f, 0.1f, (t - 0.2f) / 1.3f);
            return 0.09f;
        }

        // ─────────────────────────────────────────────────────
        //  Update
        // ─────────────────────────────────────────────────────

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            HandleInput();

            if (!introDone)
            {
                elapsed = skipRequested ? EndTime : elapsed + dt;
                if (elapsed >= EndTime)
                {
                    elapsed = EndTime;
                    introDone = true;
                    SetButtonsInteractable(true);
                }
            }
            else
            {
                elapsed += dt; // the title keeps creeping
            }

            UpdateGlitch(dt);
            Apply(elapsed);
        }

        private void UpdateGlitch(float dt)
        {
            glitchLeft = Mathf.Max(0f, glitchLeft - dt);
            glitchTimer -= dt;
            if (glitchTimer > 0f) return;

            glitchLeft = UnityEngine.Random.Range(0.1f, 0.22f);
            // More often while the title is still coming in
            glitchTimer = elapsed < TitleFull ? UnityEngine.Random.Range(0.35f, 0.8f) : UnityEngine.Random.Range(1.4f, 3.2f);
        }

        private void Apply(float t)
        {
            bool glitching = glitchLeft > 0f || (t < TitleFull && t > 0.2f && UnityEngine.Random.value < 0.08f);
            Vector2 size = ((RectTransform)transform).rect.size;

            // The picture drops to a dim, frozen backdrop
            dim.color = new Color(0f, 0f, 0f, DimAlpha * Mathf.Clamp01(t / 0.12f));

            // Full-screen static, chunky and crawling
            noise.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, Mathf.Max(1f, size.x / 256f), Mathf.Max(1f, size.y / 256f));
            float staticAlpha = StaticAlpha(t);
            if (introDone || t >= 1.5f) staticAlpha = 0.07f + UnityEngine.Random.value * 0.05f;
            if (glitching) staticAlpha += 0.25f;
            noise.color = new Color(1f, 1f, 1f, Mathf.Clamp01(staticAlpha));

            // A black band opens across the middle (the title sits on it); it flickers during a glitch
            float bandK = Mathf.Clamp01((t - 0.5f) / 0.9f);
            band.color = new Color(0f, 0f, 0f, bandK * (glitching && UnityEngine.Random.value < 0.4f ? 0.5f : 1f));
            band.rectTransform.sizeDelta = new Vector2(0f, BandHeight * Mathf.Lerp(0.4f, 1f, bandK));

            // A faint rolling bar, like a TV losing its hold
            float roll = Mathf.Repeat(Time.unscaledTime * 0.11f, 1f);
            rollBar.rectTransform.anchoredPosition = new Vector2(0f, -roll * (size.y + 160f) + 80f);
            rollBar.color = new Color(1f, 1f, 1f, 0.045f * Mathf.Clamp01(t / 0.6f));

            // Tearing bars appear only during a glitch
            for (int i = 0; i < TearBarCount; i++)
            {
                Image bar = tearBars[i];
                bool on = glitching && i < 1 + (int)(UnityEngine.Random.value * TearBarCount);
                if (!on)
                {
                    bar.color = Color.clear;
                    continue;
                }

                float height = UnityEngine.Random.Range(5f, 46f);
                bar.rectTransform.sizeDelta = new Vector2(0f, height);
                bar.rectTransform.anchoredPosition = new Vector2(UnityEngine.Random.Range(-40f, 40f), -UnityEngine.Random.value * size.y);
                Color tint = UnityEngine.Random.value < 0.5f ? Color.white : Cyan;
                bar.color = new Color(tint.r, tint.g, tint.b, UnityEngine.Random.Range(0.1f, 0.32f));
            }

            // The title: slow fade-in and creep; a burst shoves it sideways and splits its colours
            float alpha = TitleAlpha(t);
            if (glitching && UnityEngine.Random.value < 0.25f) alpha *= 0.3f; // a dropout
            float scale = TitleScale(t);
            float jitterX = glitching ? UnityEngine.Random.Range(-24f, 24f) : 0f;
            float jitterY = glitching ? UnityEngine.Random.Range(-4f, 4f) : 0f;
            float split = glitching ? UnityEngine.Random.Range(10f, 26f) : 4f;
            float ghostAlpha = alpha * (glitching ? 0.65f : 0.16f);

            title.color = new Color(Blood.r, Blood.g, Blood.b, alpha);
            titleRed.color = new Color(1f, 0.1f, 0.1f, ghostAlpha);
            titleCyan.color = new Color(Cyan.r, Cyan.g, Cyan.b, ghostAlpha);
            title.rectTransform.anchoredPosition = new Vector2(jitterX * 0.4f, jitterY);
            titleRed.rectTransform.anchoredPosition = new Vector2(jitterX + split, jitterY - 2f);
            titleCyan.rectTransform.anchoredPosition = new Vector2(jitterX - split, jitterY + 2f);
            title.rectTransform.localScale = titleRed.rectTransform.localScale = titleCyan.rectTransform.localScale = Vector3.one * scale;

            // Buttons come last, small and quiet
            float buttonsK = EaseOutCubic(Mathf.Clamp01((t - ButtonsStart) / 0.5f));
            buttonGroup.alpha = buttonsK;
            buttonRow.anchoredPosition = new Vector2(0f, 150f - (1f - buttonsK) * 20f);
        }

        private void HandleInput()
        {
            Keyboard keyboard = Keyboard.current;
            bool anyKey = keyboard != null && keyboard.anyKey.wasPressedThisFrame;
            bool click = PointerInput.PressedThisFrame;

            if (!introDone)
            {
                if ((anyKey || click) && elapsed >= SkipGrace) skipRequested = true;
                return;
            }

            if (keyboard == null) return;
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame)
                onRetry?.Invoke();
        }

        private void SetButtonsInteractable(bool value)
        {
            foreach (Button button in new[] { retryButton, selectButton })
            {
                button.interactable = value;
                button.GetComponent<CanvasGroup>().blocksRaycasts = value;
            }
        }

        // ─────────────────────────────────────────────────────
        //  Build
        // ─────────────────────────────────────────────────────

        private void Build()
        {
            dim = CreateImage(transform, "Dim", Color.clear);
            SetStretch(dim.rectTransform);
            dim.raycastTarget = true; // nothing underneath can be clicked

            noise = new GameObject("Static", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            noise.transform.SetParent(transform, false);
            SetStretch(noise.rectTransform);
            noise.texture = GetNoiseTexture();
            noise.raycastTarget = false;
            noise.color = Color.clear;

            band = CreateImage(transform, "Band", Color.clear);
            band.sprite = GetBandSprite();
            band.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            band.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            band.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            band.rectTransform.sizeDelta = new Vector2(0f, BandHeight);
            band.rectTransform.anchoredPosition = Vector2.zero;

            rollBar = CreateImage(transform, "RollBar", Color.clear);
            rollBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            rollBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            rollBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            rollBar.rectTransform.sizeDelta = new Vector2(0f, 160f);

            titleRed = CreateTitle("TitleRed");
            titleCyan = CreateTitle("TitleCyan");
            title = CreateTitle("Title");
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(0f, -6f);

            for (int i = 0; i < TearBarCount; i++)
            {
                tearBars[i] = CreateImage(transform, "Tear" + i, Color.clear);
                RectTransform rect = tearBars[i].rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
            }

            buttonRow = CreateRect(transform, "Buttons");
            buttonRow.anchorMin = buttonRow.anchorMax = new Vector2(0.5f, 0f);
            buttonRow.pivot = new Vector2(0.5f, 0.5f);
            buttonRow.sizeDelta = new Vector2(760f, 64f);
            buttonGroup = buttonRow.gameObject.AddComponent<CanvasGroup>();

            retryButton = CreateButton("RetryButton", "RETRY", -190f, true, () => onRetry?.Invoke());
            selectButton = CreateButton("StageSelectButton", "STAGE SELECT", 190f, false, () => onStageSelect?.Invoke());
            SetButtonsInteractable(false);
        }

        private Text CreateTitle(string objectName)
        {
            Text text = CreateText(transform, "SIGNAL LOST", (int)TitleSize, TextAnchor.MiddleCenter, Color.clear);
            text.gameObject.name = objectName;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(2000f, 240f);
            rect.anchoredPosition = Vector2.zero;
            return text;
        }

        private Button CreateButton(string objectName, string label, float centerX, bool primary, UnityEngine.Events.UnityAction onClick)
        {
            var buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            buttonObject.transform.SetParent(buttonRow, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(centerX, 0f);
            rect.sizeDelta = new Vector2(340f, 64f);
            buttonObject.GetComponent<Image>().color = primary ? Blood : ButtonIdle;

            Text text = CreateText(buttonObject.transform, label, 18, TextAnchor.MiddleCenter, primary ? SelectedLabel : ButtonText);
            SetStretch(text.rectTransform);

            Button button = buttonObject.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(onClick);

            MenuButtonFeedback feedback = buttonObject.AddComponent<MenuButtonFeedback>();
            feedback.hoverScale = 1.04f;
            feedback.respondToFocus = false;
            feedback.glowColor = new Color(Blood.r, Blood.g, Blood.b, 0.9f);
            feedback.glowAlways = primary;
            feedback.SetBaseColor(primary ? Blood : ButtonIdle);
            feedback.Hovered = () => AudioManager.Instance?.PlaySfx(SfxId.UiHover, 0.7f, UnityEngine.Random.Range(0.97f, 1.03f));
            feedback.Clicked = () => AudioManager.Instance?.PlaySfx(SfxId.UiConfirm, 1f, 1f);
            Outline outline = buttonObject.AddComponent<Outline>();
            outline.useGraphicAlpha = false;
            outline.effectDistance = new Vector2(2f, -2f);
            outline.effectColor = new Color(Blood.r, Blood.g, Blood.b, primary ? 0.9f : 0.35f);
            feedback.glowOutline = outline;
            return button;
        }

        private static Texture2D GetNoiseTexture()
        {
            if (noiseTexture != null) return noiseTexture;
            const int size = 64;
            noiseTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };
            var pixels = new Color32[size * size];
            var random = new System.Random(1337);
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)random.Next(0, 256);
                pixels[i] = new Color32(v, v, v, (byte)(random.Next(0, 3) == 0 ? 255 : 0));
            }
            noiseTexture.SetPixels32(pixels);
            noiseTexture.Apply();
            return noiseTexture;
        }

        /// <summary>A vertical strip that is solid across the middle and fades to nothing at the top and bottom edges.</summary>
        private static Sprite GetBandSprite()
        {
            if (bandSprite != null) return bandSprite;
            const int height = 64;
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < height; y++)
            {
                float edge = Mathf.Min(y, height - 1 - y) / (height * 0.5f); // 0 at the edges, 1 in the middle
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.45f));
                texture.SetPixel(0, y, new Color(0f, 0f, 0f, a));
            }
            texture.Apply();
            bandSprite = Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), 100f);
            return bandSprite;
        }
    }
}
