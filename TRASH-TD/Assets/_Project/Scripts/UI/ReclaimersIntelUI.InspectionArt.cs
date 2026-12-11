using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrashTD.UI
{
    // The inspection screens' shapes, drawn in code once and cached (white, tinted by the Image): angled tabs and cut-corner
    // panels (polygons), the holo pad's rings, a soft glow, the perspective floor grid, scanlines, ruler ticks, containment
    // bars, a hollow frame, the scan beam, a small document icon, the picker console's plates, screws, monitor lines and
    // hazard stripes, and the monitor housing's steel grain and grime. Sizes match where they are shown, so the pixel-art
    // look holds; the floor and the glows are smooth (bilinear) because they stretch.
    public partial class ReclaimersIntelUI
    {
        private static readonly Dictionary<string, Sprite> inspectionArt = new Dictionary<string, Sprite>();

        /// <summary>
        /// A white sprite whose alpha is <paramref name="alphaAt"/>(x, y), y counted from the TOP row. <paramref name="repeat"/>:
        /// for a Tiled Image (a repeating texture is tiled in one quad; a clamped one becomes a quad per tile).
        /// </summary>
        private static Sprite ArtSprite(string key, int width, int height, Func<int, int, float> alphaAt,
            bool smooth = false, Vector4 border = default, bool repeat = false)
        {
            if (inspectionArt.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Intel_" + key,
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
            inspectionArt[key] = sprite;
            return sprite;
        }

        // ── Polygons (points in pixels from the top-left) ──

        private static Sprite PolygonSprite(string key, int width, int height, Vector2[] points)
        {
            return ArtSprite("poly_" + key + "_" + width + "x" + height, width, height,
                (x, y) => InsidePolygon(new Vector2(x + 0.5f, y + 0.5f), points) ? 1f : 0f);
        }

        private static bool InsidePolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>A parallelogram leaning right (the dossier tabs).</summary>
        private static Sprite SlantSprite(int width, int height, int slant) => PolygonSprite("slant" + slant, width, height,
            new[] { new Vector2(slant, 0), new Vector2(width, 0), new Vector2(width - slant, height), new Vector2(0, height) });

        /// <summary>A rectangle with its top-right corner cut off (the readout panel).</summary>
        private static Sprite CutTopRightSprite(int width, int height, int cut) => PolygonSprite("cutTR" + cut, width, height,
            new[] { new Vector2(0, 0), new Vector2(width - cut, 0), new Vector2(width, cut), new Vector2(width, height), new Vector2(0, height) });

        /// <summary>A rectangle with its bottom-right corner cut off (the class badge).</summary>
        private static Sprite CutBottomRightSprite(int width, int height, int cut) => PolygonSprite("cutBR" + cut, width, height,
            new[] { new Vector2(0, 0), new Vector2(width, 0), new Vector2(width, height - cut), new Vector2(width - cut, height), new Vector2(0, height) });

        /// <summary>A tab pointing left or right (the browse buttons).</summary>
        private static Sprite ArrowTabSprite(int width, int height, bool left)
        {
            const int tip = 14;
            return PolygonSprite(left ? "arrowL" : "arrowR", width, height, left
                ? new[] { new Vector2(tip, 0), new Vector2(width, 0), new Vector2(width, height), new Vector2(tip, height), new Vector2(0, height * 0.5f) }
                : new[] { new Vector2(0, 0), new Vector2(width - tip, 0), new Vector2(width, height * 0.5f), new Vector2(width - tip, height), new Vector2(0, height) });
        }

        /// <summary>A square-cornered logo mark: two opposite corners cut.</summary>
        private static Sprite LogoSprite(int size) => PolygonSprite("logo", size, size,
            new[] { new Vector2(0, 0), new Vector2(size * 0.7f, 0), new Vector2(size, size * 0.3f), new Vector2(size, size), new Vector2(size * 0.3f, size), new Vector2(0, size * 0.7f) });

        // ── Holo pad ──

        /// <summary>An ellipse outline <paramref name="thickness"/> pixels wide; dashed: every other 9° arc only.</summary>
        private static Sprite RingSprite(int width, int height, float thickness, bool dashed)
        {
            float rx = width * 0.5f - thickness, ry = height * 0.5f - thickness;
            return ArtSprite("ring" + (dashed ? "D" : "") + thickness + "_" + width + "x" + height, width, height, (x, y) =>
            {
                float px = x + 0.5f - width * 0.5f, py = y + 0.5f - height * 0.5f;
                // distance from the outline: the ellipse's implicit value over its gradient (even all the way round)
                float f = px * px / (rx * rx) + py * py / (ry * ry) - 1f;
                float gx = 2f * px / (rx * rx), gy = 2f * py / (ry * ry);
                float distance = Mathf.Abs(f) / Mathf.Max(0.0001f, Mathf.Sqrt(gx * gx + gy * gy));
                if (distance > thickness * 0.5f) return 0f;
                if (!dashed) return 1f;
                float angle = Mathf.Atan2(py / ry, px / rx) * Mathf.Rad2Deg + 180f;
                return Mathf.FloorToInt(angle / 9f) % 2 == 0 ? 1f : 0f;
            });
        }

        /// <summary>A soft halo around an ellipse (the pad's glow).</summary>
        private static Sprite RingGlowSprite(int width, int height)
        {
            return ArtSprite("ringGlow_" + width + "x" + height, width, height, (x, y) =>
            {
                float dx = (x + 0.5f - width * 0.5f) / (width * 0.36f), dy = (y + 0.5f - height * 0.5f) / (height * 0.36f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // fades to nothing before the texture's edge (the halo alone still reaches it, which drew a hard box)
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1.38f - d) / 0.5f));
                return Mathf.Exp(-(d - 1f) * (d - 1f) * 9f) * edge;
            }, true);
        }

        /// <summary>A round glow, bright in the middle and gone at the edge.</summary>
        private static Sprite RadialGlowSprite()
        {
            const int size = 128;
            return ArtSprite("radial", size, size, (x, y) =>
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                return (1f - r) * (1f - r);
            }, true);
        }

        // ── Bay furniture ──

        /// <summary>
        /// A floor grid in perspective: rows close together towards the horizon, columns meeting at a point above the top,
        /// fading out upwards. Lines are white at about a third; the Image tints them.
        /// </summary>
        private static Sprite PerspectiveGridSprite()
        {
            const int width = 1024, height = 420;
            const float horizon = height * 1.3f; // above the top, so the lines never visibly meet
            const float cell = 56f;              // a column's width at the bottom edge
            const float rowStep = 0.2f;    // rows about as deep as the columns are wide near the bottom
            return ArtSprite("floorGrid", width, height, (x, y) =>
            {
                float fromBottom = height - (y + 0.5f);
                float z = 1f / (1f - fromBottom / horizon); // depth: 1 at the bottom
                float fade = Mathf.Pow(1f - fromBottom / height, 1.3f);

                float column = (x + 0.5f - width * 0.5f) * z / cell;
                float columnPixels = Mathf.Abs(column - Mathf.Round(column)) * cell / z;
                float row = (z - 1f) / rowStep;
                float rowPixels = Mathf.Abs(row - Mathf.Round(row)) * rowStep * horizon / (z * z);
                bool line = columnPixels < 1f || rowPixels < 0.9f;
                return line ? 0.34f * fade : 0f;
            }, true);
        }

        /// <summary>1 px dark lines every 3 px, tiled over the whole card.</summary>
        private static Sprite ScanlineSprite() => ArtSprite("scanlines", 4, 3, (x, y) => y == 0 ? 1f : 0f, repeat: true);

        /// <summary>A tick every 24 px down a ruler.</summary>
        private static Sprite RulerSprite() => ArtSprite("ruler", 14, 24, (x, y) => y < 2 ? 1f : 0f, repeat: true);

        /// <summary>Thin vertical bars every 120 px (an enemy's containment cell).</summary>
        private static Sprite BarsSprite() => ArtSprite("bars", 120, 4, (x, y) => x < 3 ? 1f : 0f, repeat: true);

        /// <summary>A faint rule every 30 px (the field-notes paper).</summary>
        private static Sprite RuledPaperSprite() => ArtSprite("paper", 4, 30, (x, y) => y == 29 ? 1f : 0f, repeat: true);

        /// <summary>A hollow square, 9-sliced, for frames and the stamp.</summary>
        private static Sprite FrameSprite() => ArtSprite("frame", 12, 12,
            (x, y) => x < 3 || y < 3 || x > 8 || y > 8 ? 1f : 0f, false, new Vector4(3f, 3f, 3f, 3f));

        /// <summary>A beam brightest in the middle (the scan line).</summary>
        private static Sprite BeamSprite() => ArtSprite("beam", 64, 2, (x, y) => 1f - Mathf.Abs((x + 0.5f) / 32f - 1f), true);

        // ── Console hardware (the dossier picker, drawn like CardDraftOverlayUI's console) ──

        /// <summary>A 9-sliced box whose corners are cut in two 4 px steps (the draft console's plate shape).</summary>
        private static Sprite SteppedPlateSprite()
        {
            int[] cuts = { 2, 1 };
            return ArtSprite("steppedPlate", 24, 24, (x, y) =>
            {
                int column = Mathf.Min(x, 23 - x) / 4, row = Mathf.Min(y, 23 - y) / 4;
                return row < cuts.Length && column < cuts[row] ? 0f : 1f;
            }, false, new Vector4(8f, 8f, 8f, 8f));
        }

        /// <summary>A 5 px screw head with its corners off; <see cref="ScrewSlotSprite"/> is drawn over it.</summary>
        private static Sprite ScrewHeadSprite() => ArtSprite("screwHead", 5, 5, (x, y) => (x == 0 || x == 4) && (y == 0 || y == 4) ? 0f : 1f);

        /// <summary>The screw's slot, a short diagonal.</summary>
        private static Sprite ScrewSlotSprite() => ArtSprite("screwSlot", 5, 5, (x, y) => x == 4 - y && x > 0 && x < 4 ? 1f : 0f);

        /// <summary>One line every 4 px (the console monitors' scanlines).</summary>
        private static Sprite ScreenLineSprite() => ArtSprite("screenLines", 4, 4, (x, y) => y == 0 ? 1f : 0f, repeat: true);

        /// <summary>Diagonal hazard stripes in 4 px steps, tiling every 32 px (yellow over an ink box behind).</summary>
        private static Sprite HazardStripeSprite() => ArtSprite("hazardStripes", 32, 32,
            (x, y) => (x / 4 + 7 - y / 4) % 8 < 4 ? 1f : 0f, repeat: true);

        /// <summary>Brushed steel: faint horizontal streaks of uneven length and a few specks, tiled (tinted dark).</summary>
        private static Sprite SteelGrainSprite() => ArtSprite("steelGrain", 128, 128, (x, y) =>
        {
            float streak = GrainHash(y, x / 37 + (y % 3) * 11);
            float speck = GrainHash(x * 7 + 3, y * 13 + 5) > 0.985f ? 0.8f : 0f;
            return Mathf.Max(streak * streak * 0.6f, speck);
        }, repeat: true);

        /// <summary>Clear in the middle, darkening towards the edges (grime on the monitor's steel; stretched, so smooth).</summary>
        private static Sprite EdgeShadeSprite() => ArtSprite("edgeShade", 64, 64, (x, y) =>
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

        /// <summary>A small document with a folded corner and two lines of text, as pixel art.</summary>
        private static Sprite DocumentIconSprite()
        {
            string[] rows =
            {
                "#######.....",
                "#.....##....",
                "#.....#.#...",
                "#.....####..",
                "#........#..",
                "#.######.#..",
                "#........#..",
                "#.######.#..",
                "#........#..",
                "#.####...#..",
                "#........#..",
                "##########..",
            };
            return ArtSprite("docIcon", 12, 12, (x, y) => rows[y][x] == '#' ? 1f : 0f);
        }
    }
}
