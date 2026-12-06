using UnityEngine;
using UnityEngine.Rendering;

namespace TrashTD.Combat
{
    /// <summary>
    /// The pixel effect for retreating an operator ("recall"), the same family as <see cref="SpriteDisintegration"/> (the death
    /// crumble) but clearly a different thing: a death crumbles from the top down in the unit's own colours and the pixels fall;
    /// a recall turns the operator bright mint, lifts it and dissolves it from the feet up while its pixels float up. Deploying
    /// has its own effect, <see cref="UnitDropFx"/>.
    ///
    /// It lives on its own object and works from a snapshot of the sprite, so gameplay is never delayed: the retreated operator
    /// is destroyed at once and the effect is a copy of it. Runs on scaled time, like the crumble: it follows game speed and
    /// freezes while paused. Does nothing outside play mode, so EditMode tests never create one.
    /// </summary>
    public sealed class UnitSummonFx : MonoBehaviour
    {
        public const float RecallSeconds = 0.38f;

        private const float StepSeconds = 1f / 30f;
        private const int ChunkSize = 2;
        private const float Randomness = 0.45f;
        private const float RecallRiseUnits = 0.22f;
        private const float SparkChance = 0.35f;

        // Mint, close to the terminal green of the HUD
        private static readonly Color Mint = new Color(0.55f, 1f, 0.82f, 1f);

        private Color32[] original;
        private Color32[] pixels;
        private float[] thresholds;
        private bool[] released;
        private int width;
        private int height;
        private int chunksX;
        private int chunksY;
        private Vector2 pivot;
        private float pixelsPerUnit;
        private float elapsed;
        private float stepTimer;
        private bool flipX;
        private Vector3 startPosition;
        private Texture2D texture;
        private Sprite snapshot;

        /// <summary>Retreat effect from the frame <paramref name="source"/> is showing; call it before the operator is destroyed.</summary>
        public static void PlayRecall(SpriteRenderer source, bool grayscale = false)
        {
            if (!Application.isPlaying || source == null || source.sprite == null) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            Color32[] read = SpriteDisintegration.ReadSprite(source.sprite, grayscale, out int w, out int h);
            if (read == null) return;

            var go = new GameObject("UnitRecall");
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            go.transform.localScale = source.transform.lossyScale;
            go.AddComponent<UnitSummonFx>().Begin(source, read, w, h);
        }

        /// <summary>
        /// When each chunk of the sprite goes (0 to 1 of the effect's length). Chunks release from the bottom row up, with
        /// <paramref name="randomness"/> (0 = a clean sweep, 1 = pure noise) mixed in. <paramref name="random"/> returns 0 to 1.
        /// </summary>
        internal static float[] BuildThresholds(int chunksX, int chunksY, float randomness, System.Func<float> random)
        {
            var result = new float[chunksX * chunksY];
            for (int y = 0; y < chunksY; y++)
            {
                float fromBottom = (y + 0.5f) / chunksY;
                for (int x = 0; x < chunksX; x++)
                    result[y * chunksX + x] = Mathf.Lerp(fromBottom, random(), randomness);
            }

            return result;
        }

        /// <summary>How far a retreating operator has turned mint at <paramref name="progress"/> (it is fully mint by 45%).</summary>
        internal static float RecallTint(float progress)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / 0.45f));
        }

        private void Begin(SpriteRenderer source, Color32[] read, int w, int h)
        {
            original = read;
            pixels = new Color32[read.Length];
            width = w;
            height = h;
            flipX = source.flipX;
            pivot = source.sprite.pivot;
            pixelsPerUnit = source.sprite.pixelsPerUnit;
            startPosition = transform.position;

            texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            snapshot = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(pivot.x / w, pivot.y / h),
                pixelsPerUnit, 0, SpriteMeshType.FullRect);

            var view = gameObject.AddComponent<SpriteRenderer>();
            view.sprite = snapshot;
            view.flipX = source.flipX;
            view.flipY = source.flipY;

            // Units are ordered per tile by the SortingGroup on the unit, not by their renderer.
            SortingGroup group = source.GetComponentInParent<SortingGroup>();
            view.sortingLayerID = group != null ? group.sortingLayerID : source.sortingLayerID;
            view.sortingOrder = group != null ? group.sortingOrder : source.sortingOrder;

            chunksX = Mathf.CeilToInt(w / (float)ChunkSize);
            chunksY = Mathf.CeilToInt(h / (float)ChunkSize);
            thresholds = BuildThresholds(chunksX, chunksY, Randomness, () => Random.value);
            released = new bool[thresholds.Length];

            Render(0f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            stepTimer += Time.deltaTime;
            if (stepTimer < StepSeconds) return;
            stepTimer = 0f;

            float progress = Mathf.Clamp01(elapsed / RecallSeconds);
            Render(progress);

            if (progress >= 1f) Destroy(gameObject);
        }

        private void Render(float progress)
        {
            float eased = progress * progress;
            transform.position = startPosition + Vector3.up * (RecallRiseUnits * eased);

            ReleaseChunks(progress);

            float tint = RecallTint(progress);
            for (int y = 0; y < height; y++)
            {
                int chunkRow = (y / ChunkSize) * chunksX;
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    Color32 color = original[index];
                    if (color.a == 0 || released[chunkRow + x / ChunkSize])
                    {
                        pixels[index] = default;
                        continue;
                    }

                    pixels[index] = TintTowardsMint(color, tint);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private static Color32 TintTowardsMint(Color32 color, float amount)
        {
            // Keeps the art's own light and dark, so the shape stays readable while it goes mint
            float light = 0.55f + 0.45f * ((color.r * 77 + color.g * 150 + color.b * 29) >> 8) / 255f;
            byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(color.r, Mint.r * light * 255f, amount));
            byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(color.g, Mint.g * light * 255f, amount));
            byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(color.b, Mint.b * light * 255f, amount));
            return new Color32(r, g, b, color.a);
        }

        private void ReleaseChunks(float progress)
        {
            for (int chunkY = 0; chunkY < chunksY; chunkY++)
            {
                for (int chunkX = 0; chunkX < chunksX; chunkX++)
                {
                    int chunk = chunkY * chunksX + chunkX;
                    if (released[chunk] || thresholds[chunk] > progress) continue;
                    released[chunk] = true;
                    if (Random.value < SparkChance) EmitSpark(chunkX * ChunkSize, chunkY * ChunkSize);
                }
            }
        }

        /// <summary>A mint pixel that floats up from where a chunk of the sprite just went.</summary>
        private void EmitSpark(int startX, int startY)
        {
            bool hasPixel = false;
            int endX = Mathf.Min(startX + ChunkSize, width);
            int endY = Mathf.Min(startY + ChunkSize, height);
            for (int y = startY; y < endY && !hasPixel; y++)
                for (int x = startX; x < endX; x++)
                    if (original[y * width + x].a != 0) { hasPixel = true; break; }
            if (!hasPixel) return;

            var local = new Vector2((startX + ChunkSize * 0.5f - pivot.x) / pixelsPerUnit, (startY + ChunkSize * 0.5f - pivot.y) / pixelsPerUnit);
            if (flipX) local.x = -local.x;

            PixelParticles.Emit(new PixelParticle
            {
                Position = transform.TransformPoint(local),
                Velocity = new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.5f, 1.1f)),
                Life = Random.Range(0.25f, 0.45f),
                Gravity = -1.0f, // negative: they float up
                Drag = 1.4f,
                StartColor = Mint,
                EndColor = new Color(Mint.r, Mint.g, Mint.b, 0f),
                StartScale = ChunkSize,
                EndScale = 1f,
                Sprite = CombatFxArt.Dot1()
            });
        }

        private void OnDestroy()
        {
            if (snapshot != null) Destroy(snapshot);
            if (texture != null) Destroy(texture);
        }
    }
}
