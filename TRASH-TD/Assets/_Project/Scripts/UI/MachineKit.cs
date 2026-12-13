using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>
    /// Machine hardware for panels built in code, drawn like the draft screen's command console (CardDraftOverlayUI.Console):
    /// steel plates in a 3 px ink outline with bevels and stepped corners, screws, indicator lamps, ConsoleKey push buttons,
    /// hazard stripes, monitor scanlines, brushed grain and grime. Used by the Intel picker console and monitor
    /// (ReclaimersIntelUI.Choice, .Monitor), the Settings housing (AudioSettingsUI.Machine) and the act selection console
    /// (ActWorldMapScreen). Positions are in pixels from
    /// the parent's top-left (PlaceTopLeft). The textures are generated once, white, and tinted by the Image.
    /// </summary>
    internal static class MachineKit
    {
        // The draft console's steel and lamps (CardDraftOverlayUI)
        internal static Color Metal => new Color(0.17f, 0.20f, 0.26f, 1f);
        internal static Color MetalHi => new Color(0.30f, 0.35f, 0.43f, 1f);
        internal static Color MetalLo => new Color(0.07f, 0.085f, 0.115f, 1f);
        internal static Color Ink => new Color(0.035f, 0.035f, 0.05f, 1f);
        internal static Color SignFace => new Color(0.055f, 0.07f, 0.10f, 1f);
        internal static Color PlateValue => new Color(0.95f, 0.95f, 0.98f, 1f);
        internal static Color LampGreen => new Color(0.30f, 0.95f, 0.58f, 1f);
        internal static Color LampAmber => new Color(0.98f, 0.72f, 0.16f, 1f);
        internal static Color LampRed => new Color(0.92f, 0.27f, 0.24f, 1f);
        internal static Color ScrewHead => new Color(0.50f, 0.58f, 0.68f, 1f);
        internal static Color KeyGrey => new Color(0.40f, 0.43f, 0.50f, 1f);
        internal static Color HazardYellow => new Color(0.98f, 0.80f, 0.18f, 1f);

        /// <summary>An indicator light: a lens in a dark socket, with a halo and a shine while lit.</summary>
        internal sealed class ConsoleLamp
        {
            public Image Halo;
            public Image Lens;
            public Image Shine;

            public void Set(Color color, bool lit)
            {
                Halo.enabled = lit;
                Halo.color = new Color(color.r, color.g, color.b, 0.55f);
                Shine.enabled = lit;
                Shine.color = Color.Lerp(color, Color.white, 0.75f);
                Lens.color = lit ? color : Color.Lerp(color, Color.black, 0.78f);
            }
        }

        /// <summary>
        /// A monitor redrawing: the new picture flickers in behind a bright line sweeping down the screen, which uncovers it. Made
        /// after the screen's own content, so its cover lies on top.
        /// </summary>
        internal sealed class MonitorRedraw
        {
            private const float Duration = 0.3f;

            private readonly CanvasGroup group;
            private readonly Image cover;   // the screen still dark below the sweeping line
            private readonly Image line;
            private readonly float width, height;
            private float time = Duration;

            public MonitorRedraw(RectTransform screen, float screenWidth, float screenHeight)
            {
                width = screenWidth;
                height = screenHeight;
                group = screen.gameObject.AddComponent<CanvasGroup>();
                cover = ConsoleBox(screen, "RedrawCover", 0f, 0f, width, height, Ink);
                line = ConsoleBox(screen, "RedrawLine", 0f, 0f, width, 6f, Color.white);
                cover.gameObject.SetActive(false);
                line.gameObject.SetActive(false);
            }

            public void Start(Color lineColor)
            {
                time = 0f;
                line.color = new Color(lineColor.r, lineColor.g, lineColor.b, 0.7f);
                cover.gameObject.SetActive(true);
                line.gameObject.SetActive(true);
                Tick(0f);
            }

            public void Tick(float dt)
            {
                if (time >= Duration) return;
                time += dt;
                float k = Mathf.Clamp01(time / Duration);
                bool dropout = k < 0.4f && (int)(time * 36f) % 2 == 1;
                group.alpha = Mathf.Clamp01(0.2f + k * 2.5f) * (dropout ? 0.55f : 1f);
                float lineY = height * k;
                PlaceTopLeft(cover.rectTransform, 0f, lineY, width, height - lineY);
                line.rectTransform.anchoredPosition = new Vector2(0f, -lineY + 3f);
                if (k < 1f) return;
                group.alpha = 1f;
                cover.gameObject.SetActive(false);
                line.gameObject.SetActive(false);
            }
        }

        /// <summary>Brushed grain and grimy edges over a full-canvas steel image.</summary>
        internal static void AddSteelWear(Transform housing)
        {
            Image grain = CreateImage(housing, "Grain", new Color(0f, 0f, 0f, 0.22f));
            grain.sprite = SteelGrainSprite();
            grain.type = Image.Type.Tiled;
            grain.raycastTarget = false;
            SetStretch(grain.rectTransform);
            Image grime = CreateImage(housing, "Grime", new Color(0f, 0f, 0f, 0.5f));
            grime.sprite = EdgeShadeSprite();
            grime.raycastTarget = false;
            SetStretch(grime.rectTransform);
        }

        internal static Image ConsoleBox(Transform parent, string objectName, float x, float y, float width, float height, Color color)
        {
            Image image = CreateImage(parent, objectName, color);
            image.raycastTarget = false;
            PlaceTopLeft(image.rectTransform, x, y, width, height);
            return image;
        }

        /// <summary>A box with stepped, cut-off corners.</summary>
        internal static Image ConsoleShape(Transform parent, string objectName, float x, float y, float width, float height, Color color)
        {
            Image image = ConsoleBox(parent, objectName, x, y, width, height, color);
            image.sprite = SteppedPlateSprite();
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A bevelled steel plate in a 3 px ink outline. Returns its face, for children placed from its corner.</summary>
        internal static Image SteelPlate(Transform parent, string objectName, float x, float y, float width, float height,
            Color face, Color highlight, Color shadow)
        {
            Image edge = ConsoleShape(parent, objectName, x - 3f, y - 3f, width + 6f, height + 6f, Ink);
            Image plate = ConsoleShape(edge.transform, "Face", 3f, 3f, width, height, face);
            ConsoleBox(plate.transform, "Top", 8f, 0f, width - 16f, 3f, highlight);
            ConsoleBox(plate.transform, "Left", 0f, 8f, 3f, height - 16f, highlight);
            ConsoleBox(plate.transform, "Bottom", 8f, height - 3f, width - 16f, 3f, shadow);
            ConsoleBox(plate.transform, "Right", width - 3f, 8f, 3f, height - 16f, shadow);
            return plate;
        }

        internal static void ConsoleScrew(Transform parent, float x, float y)
        {
            Image head = ConsoleBox(parent, "Screw", x, y, 15f, 15f, ScrewHead);
            head.sprite = ScrewHeadSprite();
            ConsoleBox(head.transform, "Slot", 0f, 0f, 15f, 15f, Ink).sprite = ScrewSlotSprite();
        }

        internal static ConsoleLamp CreateConsoleLamp(Transform parent, float centreX, float centreY, float size)
        {
            var lamp = new ConsoleLamp();
            lamp.Halo = ConsoleBox(parent, "Halo", centreX - size * 2f, centreY - size * 2f, size * 4f, size * 4f, Color.clear);
            lamp.Halo.sprite = GlowSprite();
            float half = size * 0.5f;
            ConsoleShape(parent, "Socket", centreX - half - 3f, centreY - half - 3f, size + 6f, size + 6f, Ink);
            lamp.Lens = ConsoleBox(parent, "Lens", centreX - half, centreY - half, size, size, Color.black);
            lamp.Shine = ConsoleBox(parent, "Shine", centreX - half + 3f, centreY - half + 2f, size * 0.3f, size * 0.22f, Color.white);
            return lamp;
        }

        internal static Text PlateText(Transform parent, string content, int size, float x, float y, float width, float height,
            Color color, TextAnchor anchor)
        {
            Text text = CreateText(parent, content, size, anchor, color);
            text.raycastTarget = false;
            PlaceTopLeft(text.rectTransform, x, y, width, height);
            return text;
        }

        /// <summary>A push button: a dark well, the cap's side wall and its face, which <see cref="ConsoleKey"/> sinks when pressed.</summary>
        internal static Button CreateConsoleKey(Transform parent, string objectName, string caption, float x, float y,
            float width, float height, Color color, Color ink, int fontSize)
        {
            Image well = ConsoleShape(parent, objectName, x - 8f, y - 8f, width + 16f, height + 22f, Ink);
            well.raycastTarget = true;
            Button button = well.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            RectTransform cap = UiKit.CreateRect(well.transform, "Cap");
            PlaceTopLeft(cap, 8f, 8f, width, height);
            Image side = ConsoleShape(cap, "Side", 0f, 10f, width, height, color);
            Image face = ConsoleShape(cap, "Face", 0f, 0f, width, height, color);
            Image topLight = ConsoleBox(face.transform, "TopLight", 10f, 4f, width - 20f, 4f, color);
            ConsoleBox(face.transform, "BottomShade", 10f, height - 8f, width - 20f, 4f, new Color(0f, 0f, 0f, 0.2f));
            Text label = PlateText(face.transform, caption, fontSize, 10f, 8f, width - 20f, height - 16f, ink, TextAnchor.MiddleCenter);

            well.gameObject.AddComponent<ConsoleKey>().Bind(button, face.rectTransform, face, side, topLight, label, color, ink);
            return button;
        }

        // ── Textures ──

        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        /// <summary>A white sprite whose alpha is <paramref name="alphaAt"/>(x, y), y counted from the TOP row; cached by key.</summary>
        private static Sprite ArtSprite(string key, int width, int height, Func<int, int, float> alphaAt,
            bool smooth = false, Vector4 border = default, bool repeat = false)
        {
            if (sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Machine_" + key,
                filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[(height - 1 - y) * width + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alphaAt(x, y)) * 255f));
            texture.SetPixels32(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
            sprites[key] = sprite;
            return sprite;
        }

        /// <summary>A round glow, bright in the middle and gone at the edge (lamp halos).</summary>
        internal static Sprite GlowSprite() => ArtSprite("glow", 64, 64, (x, y) =>
        {
            float dx = (x + 0.5f) / 32f - 1f, dy = (y + 0.5f) / 32f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            return a * a;
        }, true);

        /// <summary>A 9-sliced box whose corners are cut in two 4 px steps (the draft console's plate shape).</summary>
        internal static Sprite SteppedPlateSprite()
        {
            int[] cuts = { 2, 1 };
            return ArtSprite("steppedPlate", 24, 24, (x, y) =>
            {
                int column = Mathf.Min(x, 23 - x) / 4, row = Mathf.Min(y, 23 - y) / 4;
                return row < cuts.Length && column < cuts[row] ? 0f : 1f;
            }, false, new Vector4(8f, 8f, 8f, 8f));
        }

        /// <summary>A 5 px screw head with its corners off; <see cref="ScrewSlotSprite"/> is drawn over it.</summary>
        internal static Sprite ScrewHeadSprite() => ArtSprite("screwHead", 5, 5, (x, y) => (x == 0 || x == 4) && (y == 0 || y == 4) ? 0f : 1f);

        /// <summary>The screw's slot, a short diagonal.</summary>
        internal static Sprite ScrewSlotSprite() => ArtSprite("screwSlot", 5, 5, (x, y) => x == 4 - y && x > 0 && x < 4 ? 1f : 0f);

        /// <summary>A solid disc this many art pixels across (stage markers, drawn at 4 px each).</summary>
        internal static Sprite PixelDiscSprite(int size) => ArtSprite("disc" + size, size, size, (x, y) =>
        {
            float centre = (size - 1) * 0.5f, dx = x - centre, dy = y - centre;
            return dx * dx + dy * dy <= size * size * 0.25f ? 1f : 0f;
        });

        /// <summary>Television static, tiled: every pixel its own brightness, mostly dark.</summary>
        internal static Sprite StaticNoiseSprite() => ArtSprite("staticNoise", 128, 128, (x, y) =>
        {
            float value = GrainHash(x * 31 + 17, y * 57 + 29);
            return value * value;
        }, repeat: true);

        /// <summary>One line every 4 px (the console monitors' scanlines).</summary>
        internal static Sprite ScreenLineSprite() => ArtSprite("screenLines", 4, 4, (x, y) => y == 0 ? 1f : 0f, repeat: true);

        /// <summary>Diagonal hazard stripes in 4 px steps, tiling every 32 px (yellow over an ink box behind).</summary>
        internal static Sprite HazardStripeSprite() => ArtSprite("hazardStripes", 32, 32,
            (x, y) => (x / 4 + 7 - y / 4) % 8 < 4 ? 1f : 0f, repeat: true);

        /// <summary>Brushed steel: faint horizontal streaks of uneven length and a few specks, tiled (tinted dark).</summary>
        internal static Sprite SteelGrainSprite() => ArtSprite("steelGrain", 128, 128, (x, y) =>
        {
            float streak = GrainHash(y, x / 37 + (y % 3) * 11);
            float speck = GrainHash(x * 7 + 3, y * 13 + 5) > 0.985f ? 0.8f : 0f;
            return Mathf.Max(streak * streak * 0.6f, speck);
        }, repeat: true);

        /// <summary>Clear in the middle, darkening towards the edges (grime on the monitor's steel; stretched, so smooth).</summary>
        internal static Sprite EdgeShadeSprite() => ArtSprite("edgeShade", 64, 64, (x, y) =>
        {
            float dx = Mathf.Abs((x + 0.5f) / 32f - 1f), dy = Mathf.Abs((y + 0.5f) / 32f - 1f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, Mathf.Max(dx, dy)));
        }, true);

        /// <summary>A repeatable 0..1 value for a pair of integers.</summary>
        private static float GrainHash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
