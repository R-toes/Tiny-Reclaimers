using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The phase banner (PREPARATION and INVADING): building it, showing it and animating it.
    public partial class GameplayHUDUI
    {
        private const float BannerHeight = 128f;
        private const float BannerHazardHeight = 12f;
        private const int BannerTitleSize = 60;
        private const float BannerTitleY = 0f;

        private CanvasGroup phaseBannerGroup;
        private CanvasGroup phaseBannerContentGroup;
        private RectTransform phaseBannerRect;
        private RectTransform phaseBannerBackdrop;
        private RectTransform phaseBannerContent;
        private RawImage phaseBannerGlow;
        private Image phaseBannerFlash;
        private RawImage[] phaseBannerStripes;
        private Image[] phaseBannerAccents;
        private RawImage[] phaseBannerChevrons;
        private Text phaseBannerTitle;
        private Text phaseBannerTitleGhost;
        private Color phaseBannerColor = Color.white;
        private bool phaseBannerGlitch;
        private Coroutine bannerRoutine;

        /// <summary>
        /// A band across the screen, one look for both phases (only the colour changes): marching hazard stripes,
        /// chevrons chasing in toward the title, a flash and a title that slams in. The only text is the title: the
        /// wave number and its enemies are already on the top bar and the next-wave tab. Never takes clicks.
        /// </summary>
        private void CreatePhaseBanner(Transform root)
        {
            var bannerRoot = new GameObject("PhaseBanner", typeof(RectTransform), typeof(CanvasGroup));
            bannerRoot.transform.SetParent(root, false);
            phaseBannerRect = bannerRoot.GetComponent<RectTransform>();
            phaseBannerRect.anchorMin = new Vector2(0f, 0.62f);
            phaseBannerRect.anchorMax = new Vector2(1f, 0.62f);
            phaseBannerRect.pivot = new Vector2(0.5f, 0.5f);
            phaseBannerRect.sizeDelta = new Vector2(0f, BannerHeight);
            phaseBannerRect.anchoredPosition = Vector2.zero;

            phaseBannerGroup = bannerRoot.GetComponent<CanvasGroup>();
            phaseBannerGroup.alpha = 0f;
            phaseBannerGroup.interactable = false;
            phaseBannerGroup.blocksRaycasts = false;

            CreateBannerBackdrop(bannerRoot.transform);
            CreateBannerContent(bannerRoot.transform);
        }

        private void CreateBannerBackdrop(Transform bannerRoot)
        {
            phaseBannerBackdrop = CreateRect(bannerRoot, "Backdrop");
            Stretch(phaseBannerBackdrop);

            Stretch(CreateImage(phaseBannerBackdrop, "Band", new Color(0.024f, 0.035f, 0.055f, 0.91f)).rectTransform);

            phaseBannerGlow = CreateBannerRawImage(phaseBannerBackdrop, "Glow", GetBannerGlowTexture());
            SetPosition(phaseBannerGlow.rectTransform, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(1240f, BannerHeight), new Vector2(0.5f, 0.5f));

            Image scanlines = CreateImage(phaseBannerBackdrop, "Scanlines", Color.white);
            scanlines.sprite = GetScanlineSprite();
            scanlines.type = Image.Type.Tiled;
            Stretch(scanlines.rectTransform);

            phaseBannerStripes = new RawImage[2];
            phaseBannerAccents = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                float edge = i == 0 ? 1f : 0f;     // anchor: top, then bottom
                float inward = i == 0 ? -1f : 1f;  // direction from that edge into the band
                string side = i == 0 ? "Top" : "Bottom";

                // One 16-texel stripe period per 24 canvas units, scrolled in AnimateBanner
                phaseBannerStripes[i] = CreateBannerRawImage(phaseBannerBackdrop, side + "Stripes", GetBannerStripeTexture());
                PlaceBannerRail(phaseBannerStripes[i].rectTransform, edge, 0f, BannerHazardHeight);
                phaseBannerStripes[i].uvRect = new Rect(0f, 0f, 1920f / 24f, BannerHazardHeight / 24f);

                phaseBannerAccents[i] = CreateImage(phaseBannerBackdrop, side + "Line", Color.white);
                PlaceBannerRail(phaseBannerAccents[i].rectTransform, edge, inward * (BannerHazardHeight + 2f), 2f);
            }

            phaseBannerFlash = CreateImage(phaseBannerBackdrop, "Flash", Color.clear);
            Stretch(phaseBannerFlash.rectTransform);
        }

        private void CreateBannerContent(Transform bannerRoot)
        {
            var content = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
            content.transform.SetParent(bannerRoot, false);
            phaseBannerContent = content.GetComponent<RectTransform>();
            Stretch(phaseBannerContent);
            phaseBannerContentGroup = content.GetComponent<CanvasGroup>();

            // Three chevrons a side, inner to outer; the right side is mirrored
            phaseBannerChevrons = new RawImage[6];
            for (int i = 0; i < phaseBannerChevrons.Length; i++)
            {
                RawImage chevron = CreateBannerRawImage(phaseBannerContent, "Chevron" + i, GetBannerChevronTexture());
                SetPosition(chevron.rectTransform, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(24f, 36f), new Vector2(0.5f, 0.5f));
                chevron.rectTransform.localScale = new Vector3(i < 3 ? 1f : -1f, 1f, 1f);
                phaseBannerChevrons[i] = chevron;
            }

            phaseBannerTitleGhost = CreateBannerText(phaseBannerContent, "BannerTitleGhost", BannerTitleSize, BannerTitleY, new Vector2(1200f, 80f));
            phaseBannerTitleGhost.gameObject.SetActive(false);

            phaseBannerTitle = CreateBannerText(phaseBannerContent, "BannerTitle", BannerTitleSize, BannerTitleY, new Vector2(1200f, 80f));
            var titleShadow = phaseBannerTitle.gameObject.AddComponent<Shadow>();
            titleShadow.effectDistance = new Vector2(5f, -5f);
        }

        /// <summary>
        /// Wave start: "INVADING". The final wave is a deeper red and glitches. Called as the wave phase begins, before
        /// WaveManager advances.
        /// </summary>
        private void ShowWaveBanner()
        {
            int total = waveManager != null ? waveManager.TotalWaves : 0;
            bool final = total > 0 && gameManager != null && gameManager.GetCurrentWaveIndex() + 1 >= total;
            ShowPhaseBanner("INVADING", final ? LifeColor : WaveColor, glitch: final);
        }

        private void ShowPhaseBanner(string title, Color color, bool glitch = false)
        {
            if (phaseBannerGroup == null) return;

            phaseBannerColor = color;
            phaseBannerGlitch = glitch;

            foreach (RawImage stripe in phaseBannerStripes) stripe.color = WithAlpha(color, 0.92f);
            foreach (Image accent in phaseBannerAccents) accent.color = WithAlpha(color, 0.85f);

            phaseBannerTitle.text = title;
            phaseBannerTitle.color = color;
            phaseBannerTitle.GetComponent<Shadow>().effectColor = new Color(color.r * 0.28f, color.g * 0.28f, color.b * 0.28f, 1f);
            phaseBannerTitleGhost.text = title;
            phaseBannerTitleGhost.gameObject.SetActive(glitch);

            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(PhaseBannerRoutine());
        }

        /// <summary>
        /// The band snaps open (height 0 to full), the content arrives, holds, then the band collapses. Unscaled time
        /// scaled by the game speed (1x / 2x / 3x), so at higher speeds the banner plays and clears faster; it doesn't
        /// freeze while paused.
        /// </summary>
        private IEnumerator PhaseBannerRoutine()
        {
            const float openTime = 0.22f;
            const float hold = 1.45f;
            const float closeTime = 0.25f;
            const float total = openTime + hold + closeTime;

            float titleHalfWidth = phaseBannerTitle.text.Length * BannerTitleSize * 0.5f;
            float t = 0f;
            while (t < total)
            {
                float speed = gameManager != null ? Mathf.Max(1f, gameManager.GameSpeed) : 1f;
                float dt = Time.unscaledDeltaTime * speed;
                t += dt;

                bool closing = t >= openTime + hold;
                float open;
                if (t < openTime) open = EaseOutCubic(t / openTime);
                else if (!closing) open = 1f;
                else open = 1f - EaseOutCubic(Mathf.Clamp01((t - openTime - hold) / closeTime));

                phaseBannerGroup.alpha = Mathf.Clamp01(open * 1.5f);
                phaseBannerBackdrop.localScale = new Vector3(1f, Mathf.Max(0.001f, open), 1f);
                phaseBannerContentGroup.alpha = closing ? open : Mathf.Clamp01((t - openTime * 0.4f) / (openTime * 0.6f));

                AnimateBanner(t, dt, titleHalfWidth);
                AnimateBannerGlitch(t);

                yield return null;
            }

            phaseBannerGroup.alpha = 0f;
            phaseBannerContent.anchoredPosition = Vector2.zero;
            bannerRoutine = null;
        }

        /// <summary>The title slams in with a flash, the stripes march and the chevrons chase inward.</summary>
        private void AnimateBanner(float t, float dt, float titleHalfWidth)
        {
            float slam = Mathf.Clamp01((t - 0.1f) / 0.3f);
            phaseBannerTitle.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(1.5f, 1f, EaseOutBack(slam));
            phaseBannerFlash.color = new Color(1f, 1f, 1f, 0.28f * (1f - Mathf.Clamp01((t - 0.12f) / 0.18f)));

            // Marching stripes (opposite directions top / bottom)
            for (int i = 0; i < phaseBannerStripes.Length; i++)
            {
                Rect uv = phaseBannerStripes[i].uvRect;
                uv.x += (i == 0 ? 1f : -1f) * dt * 1.6f;
                phaseBannerStripes[i].uvRect = uv;
            }

            float slideIn = (1f - EaseOutCubic(Mathf.Clamp01((t - 0.1f) / 0.35f))) * 180f;
            int lit = 2 - (int)(Mathf.Repeat(t * 2.5f, 1f) * 3f); // outer, middle, inner
            for (int i = 0; i < phaseBannerChevrons.Length; i++)
            {
                int step = i % 3;
                float x = titleHalfWidth + 56f + step * 40f + slideIn;
                phaseBannerChevrons[i].rectTransform.anchoredPosition = new Vector2(i < 3 ? -x : x, BannerTitleY);
                phaseBannerChevrons[i].color = WithAlpha(phaseBannerColor, step == lit ? 1f : 0.3f);
            }

            phaseBannerGlow.color = WithAlpha(phaseBannerColor, 0.18f + 0.06f * Mathf.Sin(t * 12f));
        }

        /// <summary>Final-wave glitch: the content and a cyan ghost of the title jitter in short bursts.</summary>
        private void AnimateBannerGlitch(float t)
        {
            if (!phaseBannerGlitch)
            {
                phaseBannerContent.anchoredPosition = Vector2.zero;
                return;
            }

            bool burst = Mathf.Repeat(t, 0.6f) < 0.12f;
            Vector2 jitter = burst ? new Vector2(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(-2f, 2f)) : Vector2.zero;
            Vector2 basePos = phaseBannerTitle.rectTransform.anchoredPosition;
            phaseBannerContent.anchoredPosition = jitter * 0.5f;
            phaseBannerTitleGhost.rectTransform.anchoredPosition = basePos + (burst ? new Vector2(-jitter.x - 4f, 2f) : new Vector2(-3f, 0f));
            phaseBannerTitleGhost.color = new Color(0.3f, 0.95f, 1f, burst ? 0.75f : 0.25f);
            phaseBannerTitleGhost.rectTransform.localScale = phaseBannerTitle.rectTransform.localScale;
        }

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        private static RawImage CreateBannerRawImage(Transform parent, string name, Texture texture)
        {
            var imageObject = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Centred, unwrapped, regular weight (faux bold smears the pixel font).</summary>
        private static Text CreateBannerText(Transform parent, string name, int size, float y, Vector2 box)
        {
            Text text = UiKit.MakeText(parent, name, string.Empty, size, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal,
                HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow, false);
            SetPosition(text.rectTransform, new Vector2(0f, y), new Vector2(0.5f, 0.5f), box, new Vector2(0.5f, 0.5f));
            return text;
        }

        /// <summary>A strip across the whole width, hugging the top (edge 1) or bottom (edge 0) and moved by offset.</summary>
        private static void PlaceBannerRail(RectTransform rect, float edge, float offset, float height)
        {
            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, offset);
        }

        private static Texture2D bannerStripeTexture;
        private static Texture2D bannerChevronTexture;
        private static Texture2D bannerGlowTexture;

        /// <summary>White diagonal stripes on a near-black base (tinted per banner), wrap-repeat for scrolling.</summary>
        private static Texture2D GetBannerStripeTexture()
        {
            if (bannerStripeTexture != null) return bannerStripeTexture;
            bannerStripeTexture = CreateBannerTexture(16, 16, FilterMode.Point, TextureWrapMode.Repeat,
                (x, y) => (x + y) % 16 < 8 ? new Color32(255, 255, 255, 255) : new Color32(20, 14, 16, 255));
            return bannerStripeTexture;
        }

        /// <summary>A pixel ">" two texels thick, 6x9.</summary>
        private static Texture2D GetBannerChevronTexture()
        {
            if (bannerChevronTexture != null) return bannerChevronTexture;
            bannerChevronTexture = CreateBannerTexture(6, 9, FilterMode.Point, TextureWrapMode.Clamp, (x, y) =>
            {
                int tip = 4 - Mathf.Abs(y - 4);
                return x == tip || x == tip + 1 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            });
            return bannerChevronTexture;
        }

        /// <summary>A soft white spot, strongest in the middle: the glow behind the title.</summary>
        private static Texture2D GetBannerGlowTexture()
        {
            if (bannerGlowTexture != null) return bannerGlowTexture;
            const int width = 64;
            const int height = 32;
            bannerGlowTexture = CreateBannerTexture(width, height, FilterMode.Bilinear, TextureWrapMode.Clamp, (x, y) =>
            {
                float kx = 1f - Mathf.Abs((x + 0.5f) / width * 2f - 1f);
                float ky = 1f - Mathf.Abs((y + 0.5f) / height * 2f - 1f);
                return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * kx * kx * (0.35f + 0.65f * ky)));
            });
            return bannerGlowTexture;
        }

        private static Texture2D CreateBannerTexture(int width, int height, FilterMode filter, TextureWrapMode wrap,
            System.Func<int, int, Color32> pixel)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = wrap };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel(x, y);
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
