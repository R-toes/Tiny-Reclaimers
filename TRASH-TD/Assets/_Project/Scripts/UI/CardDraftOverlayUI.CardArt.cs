using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrashTD.UI
{
    // The textures the draft cards and console are drawn with, generated in code (owned by this overlay and destroyed with it).
    public partial class CardDraftOverlayUI
    {
        private const int CardPixel = 4; // canvas pixels per "pixel" of the card's shapes

        private Sprite cardShapeSprite;
        private Sprite plateShapeSprite;
        private Sprite glowSprite;
        private Sprite horizonSprite;
        private Sprite reticleSprite;
        private Sprite circuitSprite;
        private Sprite chipSprite;
        private Sprite barcodeSprite;
        private Sprite screwSprite;
        private Sprite hologramSprite;
        private readonly Dictionary<string, Sprite> signalSprites = new Dictionary<string, Sprite>();

        private const int SignalWidth = 107;
        private const int SignalHeight = 15;
        private Sprite skylineSprite;
        private Sprite shadowSprite;
        private Sprite wallSprite;
        private Sprite lightConeSprite;
        private Sprite stripeSprite;
        private Sprite scanlineSprite;

        private Sprite GetCardShapeSprite()
        {
            if (cardShapeSprite == null) cardShapeSprite = CreateCutSprite("Card Shape", new[] { 5, 4, 3, 2, 1 });
            return cardShapeSprite;
        }

        private Sprite GetPlateShapeSprite()
        {
            if (plateShapeSprite == null) plateShapeSprite = CreateCutSprite("Card Plate", new[] { 2, 1 });
            return plateShapeSprite;
        }

        /// <summary>A 9-sliced box with stepped, cut-off corners. <paramref name="cuts"/>[row] = pixels missing from each end.</summary>
        private static Sprite CreateCutSprite(string name, int[] cuts)
        {
            int border = cuts[0] * CardPixel;
            int size = border * 2 + CardPixel * 2;
            return CreateGeneratedSprite(name, size, size, FilterMode.Point, (x, y) =>
            {
                int column = Mathf.Min(x, size - 1 - x) / CardPixel;
                int row = Mathf.Min(y, size - 1 - y) / CardPixel;
                return row < cuts.Length && column < cuts[row] ? Color.clear : Color.white;
            }, new Vector4(border, border, border, border));
        }

        private Sprite GetGlowSprite()
        {
            if (glowSprite == null)
            {
                glowSprite = CreateGeneratedSprite("Card Glow", 64, 64, FilterMode.Bilinear, (x, y) =>
                {
                    float dx = (x + 0.5f) / 32f - 1f;
                    float dy = (y + 0.5f) / 32f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    return new Color(1f, 1f, 1f, a * a);
                });
            }
            return glowSprite;
        }

        /// <summary>Banded sky: clear at the top, strongest at the bottom.</summary>
        private Sprite GetHorizonSprite()
        {
            if (horizonSprite == null)
            {
                horizonSprite = CreateGeneratedSprite("Card Horizon", 1, 12, FilterMode.Point,
                    (x, y) => new Color(1f, 1f, 1f, 1f - y / 11f));
            }
            return horizonSprite;
        }

        /// <summary>
        /// Scanner reticle behind the operator, on a 168x144 canvas (half the art window): a dashed ring, tick
        /// marks, two thin rings and crosshair arms.
        /// </summary>
        private Sprite GetReticleSprite()
        {
            if (reticleSprite == null)
            {
                reticleSprite = CreateGeneratedSprite("Card Reticle", 168, 144, FilterMode.Point, (x, y) =>
                {
                    float dx = x + 0.5f - 84f;
                    float dy = y + 0.5f - 76f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float turn = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f;

                    bool lit = Mathf.Abs(radius - 46f) < 0.6f
                        || (radius >= 55f && radius < 59f && Mathf.Repeat(turn * 12f, 1f) < 0.7f)
                        || (radius >= 62f && radius < 67f && Mathf.Repeat(turn * 48f, 1f) < 0.18f)
                        || Mathf.Abs(radius - 71f) < 0.6f
                        || (Mathf.Abs(radius - 86f) < 1.2f && Mathf.Repeat(turn * 8f + 0.25f, 1f) < 0.5f)
                        || (radius > 71f && (Mathf.Abs(dx) < 0.6f || Mathf.Abs(dy) < 0.6f));
                    return lit ? Color.white : Color.clear;
                });
            }
            return reticleSprite;
        }

        // Circuit traces for one quarter of the card back, as points measured out from the emblem's centre.
        private static readonly Vector2Int[][] CircuitTraces =
        {
            new[] { new Vector2Int(3, 38), new Vector2Int(3, 48), new Vector2Int(11, 56) },
            new[] { new Vector2Int(13, 36), new Vector2Int(13, 44), new Vector2Int(31, 62), new Vector2Int(31, 70) },
            new[] { new Vector2Int(24, 30), new Vector2Int(42, 48), new Vector2Int(42, 66) },
            new[] { new Vector2Int(32, 20), new Vector2Int(38, 26), new Vector2Int(50, 26), new Vector2Int(50, 40) },
            new[] { new Vector2Int(38, 7), new Vector2Int(52, 7) }
        };

        /// <summary>Traces ending in solder pads, mirrored into all four quarters (3 canvas pixels per texel).</summary>
        private Sprite GetCircuitSprite()
        {
            if (circuitSprite != null) return circuitSprite;

            const int width = 118, height = 178, centreY = 94; // the emblem sits a little above the middle
            var lit = new bool[width * height];

            void Plot(Vector2Int p)
            {
                for (int mirror = 0; mirror < 4; mirror++)
                {
                    int x = (mirror & 1) == 0 ? width / 2 + p.x : width / 2 - 1 - p.x;
                    int y = (mirror & 2) == 0 ? centreY + p.y : centreY - 1 - p.y;
                    if (x >= 0 && x < width && y >= 0 && y < height) lit[y * width + x] = true;
                }
            }

            foreach (Vector2Int[] trace in CircuitTraces)
            {
                for (int i = 1; i < trace.Length; i++)
                {
                    Vector2Int point = trace[i - 1];
                    Plot(point);
                    while (point != trace[i]) // segments are straight or at 45 degrees
                    {
                        point += new Vector2Int(Math.Sign(trace[i].x - point.x), Math.Sign(trace[i].y - point.y));
                        Plot(point);
                    }
                }

                Vector2Int end = trace[trace.Length - 1];
                for (int px = -2; px <= 2; px++)
                {
                    for (int py = -2; py <= 2; py++)
                    {
                        if (Mathf.Max(Mathf.Abs(px), Mathf.Abs(py)) == 2) Plot(end + new Vector2Int(px, py));
                    }
                }
            }

            circuitSprite = CreateGeneratedSprite("Card Circuit", width, height, FilterMode.Point,
                (x, y) => lit[y * width + x] ? Color.white : Color.clear);
            return circuitSprite;
        }

        /// <summary>A gold ID chip with its contact lines.</summary>
        private Sprite GetChipSprite()
        {
            if (chipSprite == null)
            {
                var gold = new Color(0.86f, 0.69f, 0.28f, 1f);
                var dark = new Color(0.42f, 0.30f, 0.09f, 1f);
                chipSprite = CreateGeneratedSprite("Card Chip", 16, 12, FilterMode.Point, (x, y) =>
                {
                    if ((x == 0 || x == 15) && (y == 0 || y == 11)) return Color.clear;
                    bool contact = x == 5 || x == 10 || ((y == 3 || y == 8) && (x < 5 || x > 10)) || (y == 6 && x > 5 && x < 10);
                    return contact ? dark : gold;
                });
            }
            return chipSprite;
        }

        private const string BarcodePattern = "1101001110100110101110010101";

        private Sprite GetBarcodeSprite()
        {
            if (barcodeSprite == null)
            {
                barcodeSprite = CreateGeneratedSprite("Card Barcode", BarcodePattern.Length, 1, FilterMode.Point,
                    (x, y) => BarcodePattern[x] == '1' ? Color.white : Color.clear);
            }
            return barcodeSprite;
        }

        /// <summary>A small wireframe globe over faint diagonal bands: the card's holographic seal.</summary>
        private Sprite GetHologramSprite()
        {
            if (hologramSprite == null)
            {
                hologramSprite = CreateGeneratedSprite("Card Hologram", 17, 17, FilterMode.Point, (x, y) =>
                {
                    int dx = x - 8;
                    int dy = y - 8;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    if (radius > 8.4f) return Color.clear;

                    int meridian = Mathf.RoundToInt(4f * Mathf.Sqrt(Mathf.Max(0f, 1f - dy * dy / 70f)));
                    bool wire = radius > 7.3f || dx == 0 || dy == 0 || Mathf.Abs(dy) == 4 || Mathf.Abs(dx) == meridian;
                    return new Color(1f, 1f, 1f, wire ? 1f : ((x + y) % 6 < 2 ? 0.4f : 0.15f));
                });
            }
            return hologramSprite;
        }

        /// <summary>
        /// One loop of a heartbeat-like trace, repeating sideways. The name picks the beats, so each operator
        /// has its own signal.
        /// </summary>
        private Texture GetSignalTexture(string operatorName)
        {
            string name = operatorName ?? "";
            if (signalSprites.TryGetValue(name, out Sprite cached) && cached != null) return cached.texture;

            uint state = 2166136261u; // FNV-1a of the name
            foreach (char letter in name) state = unchecked((state ^ letter) * 16777619u);
            int Next(int count)
            {
                state = unchecked(state * 1103515245u + 12345u);
                return (int)((state >> 16) % (uint)count);
            }

            const int middle = SignalHeight / 2;
            var levels = new int[SignalWidth];
            for (int x = 0; x < SignalWidth; x++) levels[x] = middle;

            int beats = 2 + Next(2);
            int span = SignalWidth / beats;
            for (int beat = 0; beat < beats; beat++)
            {
                int start = beat * span + 4 + Next(Mathf.Max(1, span - 22));
                int peak = 4 + Next(4);
                int dip = 3 + Next(4);
                var shape = new[] // (columns after the start, rows off the middle)
                {
                    new Vector2Int(0, 0), new Vector2Int(3, 1 + Next(2)), new Vector2Int(5, 0), new Vector2Int(8, peak),
                    new Vector2Int(11, -dip), new Vector2Int(14, 0), new Vector2Int(16, 1 + Next(3)), new Vector2Int(18, 0)
                };
                for (int i = 1; i < shape.Length; i++)
                {
                    for (int x = shape[i - 1].x; x <= shape[i].x && start + x < SignalWidth; x++)
                    {
                        float t = Mathf.InverseLerp(shape[i - 1].x, shape[i].x, x);
                        levels[start + x] = middle + Mathf.RoundToInt(Mathf.Lerp(shape[i - 1].y, shape[i].y, t));
                    }
                }
            }

            // Each column reaches back to the one before it, so the line has no gaps
            Sprite sprite = CreateGeneratedSprite("Card Signal", SignalWidth, SignalHeight, FilterMode.Point, (x, y) =>
            {
                int from = levels[(x + SignalWidth - 1) % SignalWidth];
                int to = levels[x];
                bool lit = y == to || (y > Mathf.Min(from, to) && y < Mathf.Max(from, to));
                return lit ? Color.white : Color.clear;
            });
            sprite.texture.wrapMode = TextureWrapMode.Repeat;
            signalSprites[name] = sprite;
            return sprite.texture;
        }

        /// <summary>A slotted screw head.</summary>
        private Sprite GetScrewSprite()
        {
            if (screwSprite == null)
            {
                var head = new Color(0.50f, 0.58f, 0.68f, 1f);
                screwSprite = CreateGeneratedSprite("Card Screw", 5, 5, FilterMode.Point, (x, y) =>
                {
                    if ((x == 0 || x == 4) && (y == 0 || y == 4)) return Color.clear;
                    return x == y && x > 0 && x < 4 ? CARD_INK : head;
                });
            }
            return screwSprite;
        }

        // Skyline blocks as (left, width, height) on an 84x20 canvas. The far row is drawn fainter.
        private static readonly Vector3Int[] SkylineFar =
        {
            new Vector3Int(0, 9, 8), new Vector3Int(14, 4, 17), new Vector3Int(22, 12, 10), new Vector3Int(47, 7, 13),
            new Vector3Int(58, 3, 18), new Vector3Int(63, 3, 15), new Vector3Int(73, 11, 9)
        };

        private static readonly Vector3Int[] SkylineNear =
        {
            new Vector3Int(0, 5, 11), new Vector3Int(5, 8, 5), new Vector3Int(9, 3, 14), new Vector3Int(19, 7, 6),
            new Vector3Int(32, 5, 4), new Vector3Int(44, 6, 5), new Vector3Int(53, 12, 7), new Vector3Int(69, 3, 12),
            new Vector3Int(72, 12, 6)
        };

        /// <summary>Silhouette of the industrial zone: sheds and chimneys, taller at the sides than behind the operator.</summary>
        private Sprite GetSkylineSprite()
        {
            if (skylineSprite == null)
            {
                skylineSprite = CreateGeneratedSprite("Card Skyline", 84, 20, FilterMode.Point, (x, y) =>
                {
                    if (InSkyline(SkylineNear, x, y)) return Color.white;
                    return InSkyline(SkylineFar, x, y) ? new Color(1f, 1f, 1f, 0.55f) : Color.clear;
                });
            }
            return skylineSprite;
        }

        private static bool InSkyline(Vector3Int[] blocks, int x, int y)
        {
            foreach (Vector3Int block in blocks)
            {
                if (x >= block.x && x < block.x + block.y && y < block.z) return true;
            }
            return false;
        }

        /// <summary>Flat pixel ellipse under the operator.</summary>
        private Sprite GetShadowSprite()
        {
            if (shadowSprite == null)
            {
                shadowSprite = CreateGeneratedSprite("Card Shadow", 44, 8, FilterMode.Point, (x, y) =>
                {
                    float dx = (x + 0.5f) / 22f - 1f;
                    float dy = (y + 0.5f) / 4f - 1f;
                    return dx * dx + dy * dy <= 1f ? Color.white : Color.clear;
                });
            }
            return shadowSprite;
        }

        /// <summary>The hangar wall's shading: flat bands, lighter at the top.</summary>
        private Sprite GetWallSprite()
        {
            if (wallSprite == null)
            {
                var top = new Color(0.115f, 0.14f, 0.185f, 1f);
                var bottom = new Color(0.045f, 0.058f, 0.08f, 1f);
                wallSprite = CreateGeneratedSprite("Hangar Wall", 1, 36, FilterMode.Point,
                    (x, y) => Color.Lerp(bottom, top, y / 35f));
            }
            return wallSprite;
        }

        /// <summary>A work lamp's light on a 125x58 canvas: a wedge that is brightest in the middle and fades out at its sides and towards the floor.</summary>
        private Sprite GetLightConeSprite()
        {
            if (lightConeSprite == null)
            {
                // Smooth, not banded: the beam fades out across its width and towards the floor, so it has no hard edges.
                lightConeSprite = CreateGeneratedSprite("Light Cone", 125, 58, FilterMode.Bilinear, (x, y) =>
                {
                    float depth = 1f - y / 57f;
                    float off = Mathf.Abs((x + 0.5f) * 4f - 250f);
                    float halfWidth = Mathf.Lerp(30f, 250f, depth);
                    float side = 1f - Mathf.SmoothStep(0f, 1f, off / halfWidth);
                    float floorFade = 1f - Mathf.SmoothStep(0.45f, 1f, depth);
                    return new Color(1f, 1f, 1f, 0.17f * side * floorFade);
                });
            }
            return lightConeSprite;
        }

        /// <summary>Diagonal hazard stripes that tile every 32 canvas pixels.</summary>
        private Sprite GetStripeSprite()
        {
            if (stripeSprite == null)
            {
                stripeSprite = CreateGeneratedSprite("Hazard Stripes", 8, 8, FilterMode.Point,
                    (x, y) => (x + y) % 8 < 4 ? HAZARD_YELLOW : CARD_INK, default, 25f);
                stripeSprite.texture.wrapMode = TextureWrapMode.Repeat;
            }
            return stripeSprite;
        }

        /// <summary>One dark line every 4 canvas pixels, tiled over the details monitor.</summary>
        private Sprite GetScanlineSprite()
        {
            if (scanlineSprite == null)
            {
                scanlineSprite = CreateGeneratedSprite("Monitor Scanlines", 4, 4, FilterMode.Point,
                    (x, y) => y == 0 ? new Color(0f, 0f, 0f, 0.28f) : Color.clear);
                scanlineSprite.texture.wrapMode = TextureWrapMode.Repeat;
            }
            return scanlineSprite;
        }

        /// <summary>100 pixels per unit, so an Image shows it at its pixel size on the 1080p canvas.</summary>
        private static Sprite CreateGeneratedSprite(string name, int width, int height, FilterMode filter,
            Func<int, int, Color> pixel, Vector4 border = default, float pixelsPerUnit = 100f)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++) pixels[y * width + x] = pixel(x, y);
            }
            texture.SetPixels(pixels);
            texture.Apply();

            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0,
                SpriteMeshType.FullRect, border);
        }

        private void DestroyCardSprites()
        {
            DestroyGeneratedSprite(cardShapeSprite);
            DestroyGeneratedSprite(plateShapeSprite);
            DestroyGeneratedSprite(glowSprite);
            DestroyGeneratedSprite(horizonSprite);
            DestroyGeneratedSprite(reticleSprite);
            DestroyGeneratedSprite(circuitSprite);
            DestroyGeneratedSprite(chipSprite);
            DestroyGeneratedSprite(barcodeSprite);
            DestroyGeneratedSprite(screwSprite);
            DestroyGeneratedSprite(hologramSprite);
            foreach (Sprite signal in signalSprites.Values) DestroyGeneratedSprite(signal);
            DestroyGeneratedSprite(skylineSprite);
            DestroyGeneratedSprite(shadowSprite);
            DestroyGeneratedSprite(wallSprite);
            DestroyGeneratedSprite(lightConeSprite);
            DestroyGeneratedSprite(stripeSprite);
            DestroyGeneratedSprite(scanlineSprite);
            DestroyShutterSprites();
        }

        private static void DestroyGeneratedSprite(Sprite sprite)
        {
            if (sprite == null) return;
            if (sprite.texture != null) Destroy(sprite.texture);
            Destroy(sprite);
        }
    }
}
