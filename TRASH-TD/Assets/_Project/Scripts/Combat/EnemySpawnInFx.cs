using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TrashTD.Combat
{
    /// <summary>
    /// The spawn-in effect for enemies: a bright red-white silhouette covers the enemy as it appears and loses pixel chunks from the
    /// feet up, so the real enemy shows through from the feet upward, with red pixels floating off and a flash and ring where it
    /// arrives. It is the hostile counterpart of the operators' deploy and retreat effects (those are mint).
    ///
    /// Only a visual: the enemy is spawned and walking at once (wave timing is untouched) and the effect is an overlay that follows
    /// it. The overlay lives on its own object and is not a child of the enemy, because the enemy's animation code writes its
    /// frames into every child sprite renderer. Runs on scaled time, like the other combat effects. Does nothing outside play
    /// mode, so EditMode tests never create one.
    /// </summary>
    public sealed class EnemySpawnInFx : MonoBehaviour
    {
        public const float MinSeconds = 0.28f;
        public const float MaxSeconds = 0.5f;

        private const float StepSeconds = 1f / 30f;
        private const int ChunkSize = 2;
        private const float Randomness = 0.35f;
        private const float SparkChance = 0.3f;
        private const int MaxCachedSprites = 64;

        private static readonly Color32 SilhouetteColor = new Color32(255, 214, 205, 255);
        private static readonly Color Hostile = new Color(1f, 0.32f, 0.26f, 1f);

        // Reading a sprite goes through the GPU, and the same few enemy sprites spawn over and over: read each only once
        private struct Snapshot
        {
            public Color32[] Pixels;
            public int Width;
            public int Height;
            public int LowestRow;
        }

        private static readonly Dictionary<Sprite, Snapshot> Cache = new Dictionary<Sprite, Snapshot>();

        private SpriteRenderer body;
        private SpriteRenderer view;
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
        private float duration;
        private float elapsed;
        private float stepTimer;
        private Texture2D texture;
        private Sprite snapshot;

        /// <summary>How long the spawn-in lasts for a sprite this many pixels tall: bigger enemies take longer, up to <see cref="MaxSeconds"/>.</summary>
        internal static float GetDuration(float heightPixels)
        {
            return Mathf.Lerp(MinSeconds, MaxSeconds, Mathf.InverseLerp(32f, 128f, heightPixels));
        }

        /// <summary>The renderer that draws the enemy: its raised "EnemyVisual" sprite when it has one, otherwise its own.</summary>
        internal static SpriteRenderer FindBody(GameObject enemy)
        {
            if (enemy == null) return null;

            Transform visual = enemy.transform.Find("EnemyVisual");
            SpriteRenderer raised = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            return raised != null ? raised : enemy.GetComponent<SpriteRenderer>();
        }

        /// <summary>Starts the spawn-in for a just-spawned enemy. Does nothing outside play mode or if its sprite cannot be read.</summary>
        public static void Play(GameObject enemy)
        {
            if (!Application.isPlaying) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            SpriteRenderer drawn = FindBody(enemy);
            if (drawn == null || drawn.sprite == null || !drawn.enabled) return;
            if (!TryGetSnapshot(drawn.sprite, out Snapshot read)) return;

            // A flyer hovers over its shadow, so no ring on the ground for it
            bool grounded = enemy.transform.Find("AirShadow") == null;
            new GameObject("EnemySpawnIn").AddComponent<EnemySpawnInFx>().Begin(drawn, read, grounded);
        }

        private static bool TryGetSnapshot(Sprite sprite, out Snapshot result)
        {
            if (Cache.TryGetValue(sprite, out result) && result.Pixels != null) return true;

            Color32[] read = SpriteDisintegration.ReadSprite(sprite, false, out int w, out int h);
            if (read == null) return false;

            int lowest = -1;
            for (int i = 0; i < read.Length && lowest < 0; i++)
                if (read[i].a != 0) lowest = i / w;
            if (lowest < 0) return false;

            if (Cache.Count >= MaxCachedSprites) Cache.Clear();
            result = new Snapshot { Pixels = read, Width = w, Height = h, LowestRow = lowest };
            Cache[sprite] = result;
            return true;
        }

        private void Begin(SpriteRenderer drawn, Snapshot read, bool grounded)
        {
            body = drawn;
            original = read.Pixels;
            pixels = new Color32[original.Length];
            width = read.Width;
            height = read.Height;
            pivot = drawn.sprite.pivot;
            pixelsPerUnit = drawn.sprite.pixelsPerUnit;
            duration = GetDuration(height);

            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            snapshot = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(pivot.x / width, pivot.y / height),
                pixelsPerUnit, 0, SpriteMeshType.FullRect);
            view = gameObject.AddComponent<SpriteRenderer>();
            view.sprite = snapshot;

            chunksX = Mathf.CeilToInt(width / (float)ChunkSize);
            chunksY = Mathf.CeilToInt(height / (float)ChunkSize);
            thresholds = UnitSummonFx.BuildThresholds(chunksX, chunksY, Randomness, () => Random.value);
            released = new bool[thresholds.Length];

            Follow();
            Render(0f);

            // Where it arrives: a red star flash, and a ring on the ground for walkers
            Vector2 feet = (Vector2)transform.position + Vector2.down * ((pivot.y - read.LowestRow) / pixelsPerUnit * transform.localScale.y);
            CombatFx.Flash(feet + Vector2.up * 0.15f, Hostile, height >= 64);
            if (grounded) CombatFx.Pop(feet, Hostile);
        }

        /// <summary>Keeps the overlay exactly on the enemy as it walks, turns and animates.</summary>
        private void Follow()
        {
            Transform source = body.transform;
            transform.SetPositionAndRotation(source.position, source.rotation);
            transform.localScale = source.lossyScale;
            view.flipX = body.flipX;
            view.flipY = body.flipY;
            view.enabled = body.enabled && body.gameObject.activeInHierarchy;

            SortingGroup group = body.GetComponentInParent<SortingGroup>();
            view.sortingLayerID = group != null ? group.sortingLayerID : body.sortingLayerID;
            view.sortingOrder = (group != null ? group.sortingOrder : body.sortingOrder) + 1;
        }

        private void LateUpdate()
        {
            // The enemy died or left before the effect finished
            if (body == null)
            {
                Destroy(gameObject);
                return;
            }

            Follow();

            elapsed += Time.deltaTime;
            stepTimer += Time.deltaTime;
            if (stepTimer < StepSeconds) return;
            stepTimer = 0f;

            float progress = Mathf.Clamp01(elapsed / duration);
            Render(progress);
            if (progress >= 1f) Destroy(gameObject);
        }

        private void Render(float progress)
        {
            ReleaseChunks(progress);

            for (int y = 0; y < height; y++)
            {
                int chunkRow = (y / ChunkSize) * chunksX;
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    byte alpha = original[index].a;
                    pixels[index] = alpha == 0 || released[chunkRow + x / ChunkSize]
                        ? default
                        : new Color32(SilhouetteColor.r, SilhouetteColor.g, SilhouetteColor.b, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false);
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

        /// <summary>A red pixel that floats up from where a chunk of the silhouette just went.</summary>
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
            if (view.flipX) local.x = -local.x;

            PixelParticles.Emit(new PixelParticle
            {
                Position = transform.TransformPoint(local),
                Velocity = new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.25f, 0.7f)),
                Life = Random.Range(0.25f, 0.45f),
                Gravity = -0.6f, // negative: they float up
                Drag = 1.4f,
                StartColor = Hostile,
                EndColor = new Color(Hostile.r, Hostile.g, Hostile.b, 0f),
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
