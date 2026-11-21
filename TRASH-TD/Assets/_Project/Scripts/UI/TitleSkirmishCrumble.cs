using System;
using UnityEngine;
using UnityEngine.Rendering;
using TrashTD.Combat;

namespace TrashTD.UI
{
    /// <summary>
    /// The pixel disintegration operators die with (<see cref="SpriteDisintegration"/>), for a UI image: a snapshot of
    /// the frame crumbles from the top down into jumbled pixels, and every released chunk is handed to the caller as a
    /// falling dot. Same recipe and timing, but plain data, so the title screen's skirmish can run it on UI images.
    /// </summary>
    internal sealed class TitleSkirmishCrumble
    {
        public const float Seconds = 1.1f;

        private const float StepSeconds = 1f / 15f;
        private const float ReleaseRandomness = 0.6f;

        private readonly Color32[] pixels;
        private readonly float[] thresholds;
        private readonly bool[] released;
        private readonly Texture2D texture;
        private readonly int width;
        private readonly int height;
        private readonly int chunkSize;
        private readonly int chunksX;
        private readonly int chunksY;
        private float elapsed;
        private float stepTimer;

        /// <summary>The snapshot to show in place of the frame; it loses pixels as the crumble goes.</summary>
        public Sprite Sprite { get; }

        public int Width => width;
        public int Height => height;

        /// <summary>The size of a released chunk, in sprite pixels.</summary>
        public int ChunkSize => chunkSize;

        /// <summary>Snapshots <paramref name="source"/>. Null when it cannot be read (no graphics device, a failed readback).</summary>
        public static TitleSkirmishCrumble Create(Sprite source)
        {
            if (source == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;

            Color32[] read = SpriteDisintegration.ReadSprite(source, false, out int w, out int h);
            return read == null ? null : new TitleSkirmishCrumble(source, read, w, h);
        }

        private TitleSkirmishCrumble(Sprite source, Color32[] read, int w, int h)
        {
            pixels = read;
            width = w;
            height = h;

            // Big sprites crumble in bigger chunks, so the number of falling dots stays small
            chunkSize = Mathf.Max(2, Mathf.CeilToInt(Mathf.Max(w, h) / 20f));

            texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            Sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(source.pivot.x / w, source.pivot.y / h),
                source.pixelsPerUnit, 0, SpriteMeshType.FullRect);

            chunksX = Mathf.CeilToInt(w / (float)chunkSize);
            chunksY = Mathf.CeilToInt(h / (float)chunkSize);
            thresholds = new float[chunksX * chunksY];
            released = new bool[thresholds.Length];
            for (int y = 0; y < chunksY; y++)
            {
                float fromTop = 1f - (y + 0.5f) / chunksY;
                for (int x = 0; x < chunksX; x++)
                {
                    thresholds[y * chunksX + x] = Mathf.Lerp(fromTop, UnityEngine.Random.value, ReleaseRandomness);
                }
            }
        }

        /// <summary>
        /// Moves the crumble on. <paramref name="emit"/> gets the centre of each released chunk (in sprite pixels, origin
        /// at the bottom left) and its colour. Returns false once the crumble is over.
        /// </summary>
        public bool Advance(float dt, Action<Vector2, Color32> emit)
        {
            elapsed += dt;
            stepTimer += dt;
            if (stepTimer >= StepSeconds)
            {
                stepTimer = 0f;
                float progress = Mathf.Clamp01(elapsed / Seconds);
                Scramble(progress);
                ReleaseChunks(progress, emit);
                texture.SetPixels32(pixels);
                texture.Apply(false);
            }

            return elapsed < Seconds;
        }

        /// <summary>Swaps nearby solid pixels, so the body looks more jumbled as it goes.</summary>
        private void Scramble(float progress)
        {
            int swaps = Mathf.RoundToInt(Mathf.Lerp(2f, 24f, progress));
            int radius = 1 + Mathf.RoundToInt(progress * 3f);
            for (int i = 0; i < swaps; i++)
            {
                int x = UnityEngine.Random.Range(0, width);
                int y = UnityEngine.Random.Range(0, height);
                int otherX = x + UnityEngine.Random.Range(-radius, radius + 1);
                int otherY = y + UnityEngine.Random.Range(-radius, radius + 1);
                if (otherX < 0 || otherY < 0 || otherX >= width || otherY >= height) continue;

                // Solid pixels only: filling a released chunk would leave a pixel nothing ever removes.
                int a = y * width + x;
                int b = otherY * width + otherX;
                if (pixels[a].a == 0 || pixels[b].a == 0) continue;
                (pixels[a], pixels[b]) = (pixels[b], pixels[a]);
            }
        }

        private void ReleaseChunks(float progress, Action<Vector2, Color32> emit)
        {
            for (int chunkY = 0; chunkY < chunksY; chunkY++)
            {
                for (int chunkX = 0; chunkX < chunksX; chunkX++)
                {
                    int chunk = chunkY * chunksX + chunkX;
                    if (released[chunk] || thresholds[chunk] > progress) continue;
                    released[chunk] = true;
                    ReleaseChunk(chunkX * chunkSize, chunkY * chunkSize, emit);
                }
            }
        }

        private void ReleaseChunk(int startX, int startY, Action<Vector2, Color32> emit)
        {
            Color32 color = default;
            bool hasPixel = false;
            int endX = Mathf.Min(startX + chunkSize, width);
            int endY = Mathf.Min(startY + chunkSize, height);
            for (int y = startY; y < endY; y++)
            {
                for (int x = startX; x < endX; x++)
                {
                    int index = y * width + x;
                    if (pixels[index].a == 0) continue;
                    if (!hasPixel) color = pixels[index];
                    hasPixel = true;
                    pixels[index] = default;
                }
            }

            if (hasPixel) emit?.Invoke(new Vector2(startX + chunkSize * 0.5f, startY + chunkSize * 0.5f), color);
        }

        /// <summary>Frees the snapshot texture and sprite.</summary>
        public void Dispose()
        {
            DestroyObject(Sprite);
            DestroyObject(texture);
        }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(target);
            else UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
