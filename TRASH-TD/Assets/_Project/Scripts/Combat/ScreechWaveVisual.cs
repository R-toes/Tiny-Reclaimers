using UnityEngine;

namespace TrashTD.Combat
{
    /// <summary>
    /// Cornetto's screech: a few circle waves, one after another, each a ring that opens out from the centre of the
    /// area to its edge and fades. Drawn with the shockwave ring frames, so it stays crisp pixel art. Runs on scaled time.
    /// </summary>
    public sealed class ScreechWaveVisual : MonoBehaviour
    {
        public const int WaveCount = 4;
        public const float WaveInterval = 0.11f; // Between the start of one wave and the next
        public const float WaveDuration = 0.4f;  // One wave, from the centre to the edge
        private const float FadePortion = 0.45f; // The last part of a wave's life, spent fading
        private const int SortingOrder = 26;     // Same layer as the AoE shockwave

        private SpriteRenderer[] rings;
        private Sprite[] frames;
        private Color color;
        private float elapsed;

        /// <summary>Plays the waves around center, the last one reaching radius (world units).</summary>
        public static void Play(Vector3 center, float radius, Color color)
        {
            if (radius <= 0f) return;

            var visualObject = new GameObject("ScreechWaveVisual");
            visualObject.transform.position = PixelParticles.Snap(center);
            var visual = visualObject.AddComponent<ScreechWaveVisual>();

            int radiusPx = Mathf.Max(3, Mathf.RoundToInt(radius * CombatFxArt.PixelsPerUnit));
            visual.frames = CombatFxArt.ShockwaveFrames(radiusPx);
            visual.color = color;
            visual.rings = new SpriteRenderer[WaveCount];
            for (int i = 0; i < WaveCount; i++)
            {
                var ringObject = new GameObject("Wave");
                ringObject.transform.SetParent(visualObject.transform, false);
                var ring = ringObject.AddComponent<SpriteRenderer>();
                ring.sortingOrder = SortingOrder;
                ring.enabled = false;
                visual.rings[i] = ring;
            }
            visual.Apply();
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= TotalDuration)
            {
                Destroy(gameObject);
                return;
            }

            Apply();
        }

        public static float TotalDuration => (WaveCount - 1) * WaveInterval + WaveDuration;

        private void Apply()
        {
            for (int i = 0; i < rings.Length; i++)
            {
                float t = (elapsed - i * WaveInterval) / WaveDuration;
                bool live = t >= 0f && t < 1f;
                rings[i].enabled = live;
                if (!live) continue;

                rings[i].sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(t * frames.Length))];
                Color ringColor = Color.Lerp(color, Color.white, 0.35f * (1f - t));
                ringColor.a = t < 1f - FadePortion ? 1f : (1f - t) / FadePortion;
                rings[i].color = ringColor;
            }
        }
    }
}
