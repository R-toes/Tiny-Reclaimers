using UnityEngine;
using UnityEngine.UI;

namespace TrashTD.UI
{
    /// <summary>
    /// The green liquid in the lives tube, drawn as a tiny pixel texture (one texel per art pixel of the tube's channel) that is
    /// repainted about 15 times a second: a wavy surface that never quite sits still, bubbles rising through the liquid, dark
    /// flecks drifting up, and a rock from side to side (<see cref="Slosh"/>) when a life is lost. The level it shows is set by
    /// <see cref="SetLevel"/>; the HUD eases that value, so the liquid drains smoothly. Uses the same three greens as the tube
    /// art (the old UI/bars/tube_liquid sprite) and unscaled time, so it keeps moving while the game is paused.
    ///
    /// The texture is upright (row 0 is the bottom of the tube, the column axis runs across it); the tube's own rotation turns
    /// it so the liquid fills from the left.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class LiquidTubeFill : MonoBehaviour
    {
        public const int Columns = 14;
        public const int Rows = 49;

        private const float StepSeconds = 1f / 15f;
        private const float RestRipple = 0.7f;   // surface wobble in rows when nothing is happening
        private const float DrainRipple = 0.9f;  // extra wobble while the level is falling
        private const float DrainSeconds = 0.5f;
        private const float SloshDecay = 2.2f;
        private const int BubbleCount = 7;

        // The tube_liquid art's greens: a light glass edge on the left, a dark edge on the right, mid green between
        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Edge = new Color32(0x8D, 0xFF, 0x4A, 255);
        private static readonly Color32 Body = new Color32(0x46, 0xC2, 0x2A, 255);
        private static readonly Color32 Shade = new Color32(0x1F, 0x6A, 0x1C, 255);
        private static readonly Color32 Glint = new Color32(0xD9, 0xFF, 0xA8, 255);

        private Texture2D texture;
        private Color32[] pixels;
        private float level;
        private float displayTime;
        private float stepTimer = StepSeconds;
        private float drainTimer;
        private float sloshStrength;
        private float sloshAge = 99f;

        /// <summary>Adds the liquid to <paramref name="target"/> (which should be sized to the tube's channel).</summary>
        public static LiquidTubeFill Attach(GameObject target)
        {
            return target.AddComponent<LiquidTubeFill>();
        }

        /// <summary>How full the tube is, 0 to 1. A falling level also stirs the surface for a moment.</summary>
        public void SetLevel(float ratio)
        {
            ratio = Mathf.Clamp01(ratio);
            if (ratio < level - 0.0001f) drainTimer = DrainSeconds;
            level = ratio;
            stepTimer = StepSeconds; // repaint on the next frame
        }

        /// <summary>Sets the liquid rocking from side to side; <paramref name="strength"/> 1 is a hard knock.</summary>
        public void Slosh(float strength)
        {
            sloshStrength = Mathf.Max(0f, strength);
            sloshAge = 0f;
            stepTimer = StepSeconds;
        }

        private void Awake()
        {
            var image = GetComponent<RawImage>();
            texture = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "LivesLiquid"
            };
            pixels = new Color32[Columns * Rows];
            image.texture = texture;
            image.raycastTarget = false;
            Repaint();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            displayTime += dt;
            sloshAge += dt;
            drainTimer = Mathf.Max(0f, drainTimer - dt);

            stepTimer += dt;
            if (stepTimer < StepSeconds) return;
            stepTimer = 0f;
            Repaint();
        }

        private void Repaint()
        {
            if (texture == null) return;

            float ripple = RestRipple + DrainRipple * (drainTimer / DrainSeconds);
            float slosh = sloshStrength * Mathf.Exp(-sloshAge * SloshDecay);
            Paint(pixels, level, displayTime, ripple, slosh, sloshAge);
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        /// <summary>
        /// How high the liquid reaches at <paramref name="column"/>, in rows from the bottom. <paramref name="ripple"/> is the size of
        /// the surface wobble in rows; <paramref name="slosh"/> (0 to 1, already decayed) tilts the surface like liquid rocking.
        /// </summary>
        internal static float SurfaceHeight(int column, float level, float time, float ripple, float slosh, float sloshAge)
        {
            float fill = Mathf.Clamp01(level) * Rows;
            if (fill <= 0f) return 0f;

            float wave = Mathf.Sin(time * 2.4f + column * 0.55f) * 0.6f + Mathf.Sin(time * 3.9f - column * 0.95f) * 0.4f;
            float across = (column - (Columns - 1) * 0.5f) / ((Columns - 1) * 0.5f); // -1 at the left wall, +1 at the right
            float rock = slosh * (3.2f * Mathf.Sin(sloshAge * 10f) * across + 1.2f * Mathf.Sin(column * 0.9f - sloshAge * 14f));

            // Never a hairline: any liquid at all shows at least its two surface rows
            return Mathf.Clamp(fill + wave * ripple + rock, 2f, Rows);
        }

        /// <summary>Paints the whole tube into <paramref name="target"/> (Columns x Rows, row 0 = bottom).</summary>
        internal static void Paint(Color32[] target, float level, float time, float ripple, float slosh, float sloshAge)
        {
            for (int x = 0; x < Columns; x++)
            {
                float surface = SurfaceHeight(x, level, time, ripple, slosh, sloshAge);
                int top = Mathf.CeilToInt(surface) - 1; // the highest row with liquid in it

                Color32 column = x < 2 ? Edge : x >= Columns - 2 ? Shade : Body;
                for (int y = 0; y < Rows; y++)
                {
                    Color32 color;
                    if (surface <= 0f || y > top) color = Clear;
                    else if (y == top) color = Glint;
                    else if (y == top - 1) color = Edge;
                    else color = Fleck(x, y, time) ? Shade : column;
                    target[y * Columns + x] = color;
                }

                if (surface > 0f) PaintBubbles(target, x, top, time);
            }
        }

        /// <summary>The dark flecks in the liquid; they drift up the tube so the body looks like it is moving.</summary>
        private static bool Fleck(int x, int y, float time)
        {
            if (x < 2 || x >= Columns - 2) return false; // the glass edges stay clean
            int row = y - Mathf.FloorToInt(time * 3.5f);
            uint h = (uint)(x * 73856093) ^ (uint)(row * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995u;
            h ^= h >> 15;
            return (h & 0xFF) < 12; // about 5%
        }

        /// <summary>Bubbles rise through the liquid, wobbling a little, and pop at the surface.</summary>
        private static void PaintBubbles(Color32[] target, int x, int top, float time)
        {
            for (int i = 0; i < BubbleCount; i++)
            {
                // Each bubble keeps its own column, speed and starting point
                int baseColumn = 2 + (i * 5) % (Columns - 4);
                float speed = 3f + (i * 7) % 5;
                float phase = (i * 11) % Rows;
                int bubbleColumn = Mathf.Clamp(baseColumn + Mathf.RoundToInt(Mathf.Sin(time * 2f + i * 1.7f)), 2, Columns - 3);
                if (bubbleColumn != x) continue;

                int row = Mathf.FloorToInt((phase + time * speed) % Rows);
                if (row < top - 2 && row >= 0) target[row * Columns + x] = Glint;
            }
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
        }
    }
}
