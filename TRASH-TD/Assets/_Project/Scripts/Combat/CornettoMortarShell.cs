using System;
using UnityEngine;
using TrashTD.Enemies;

namespace TrashTD.Combat
{
    /// <summary>
    /// A mortar shell lobbed from Cornetto's tube: it climbs in a high arc, drops on its target and calls
    /// <c>onLand</c> with the spot it came down on (where the caller draws the blast and deals the damage). It is the
    /// ground spot under the target that is followed, so a moving enemy is still hit. The shot that knocks flyers down
    /// is bigger and glows. Runs on scaled time.
    /// </summary>
    public sealed class CornettoMortarShell : MonoBehaviour
    {
        /// <summary>Seconds from the muzzle to the landing, whatever the distance (a mortar shell is slow).</summary>
        public const float FlightSeconds = 0.6f;

        private const float TrailInterval = 0.04f;
        private const int SortingOrder = 40;

        private static Sprite shellSprite;

        private SpriteRenderer body;
        private SpriteRenderer glow;
        private Vector3 start;
        private Vector3 landing;
        private EnemyBase target;
        private float arcHeight;
        private float elapsed;
        private float trailTimer;
        private Vector3 lastPosition;
        private Color color;
        private Action<Vector3> onLand;

        public static void Fire(Vector3 start, EnemyBase target, Vector3 fallbackLanding, float cellSize, Color color,
            bool heavy, Action<Vector3> onLand)
        {
            var shell = new GameObject("CornettoMortarShell");
            shell.transform.position = start;
            shell.AddComponent<CornettoMortarShell>().Initialize(start, target, fallbackLanding, cellSize, color, heavy, onLand);
        }

        private void Initialize(Vector3 from, EnemyBase enemy, Vector3 fallbackLanding, float cellSize, Color shellColor,
            bool heavy, Action<Vector3> callback)
        {
            start = from;
            target = enemy;
            landing = enemy != null ? enemy.transform.position : fallbackLanding;
            onLand = callback;
            color = shellColor;
            lastPosition = from;
            arcHeight = Mathf.Max(1.2f, Vector3.Distance(from, landing) * 0.9f) * Mathf.Max(0.0001f, cellSize);
            transform.localScale = Vector3.one * (heavy ? 1.4f : 1f);

            body = CreateLayer("Shell", Color.white, SortingOrder + 1);
            if (heavy)
            {
                glow = CreateLayer("Glow", new Color(color.r, color.g, color.b, 0.45f), SortingOrder);
                glow.transform.localScale = Vector3.one * 1.9f;
            }
        }

        private SpriteRenderer CreateLayer(string layerName, Color layerColor, int sortingOrder)
        {
            var layer = new GameObject(layerName);
            layer.transform.SetParent(transform, false);
            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sprite = GetShellSprite();
            renderer.color = layerColor;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (target != null && !target.IsDead) landing = target.transform.position;

            float progress = Mathf.Clamp01(elapsed / FlightSeconds);
            Vector3 ground = Vector3.Lerp(start, landing, progress);
            Vector3 position = ground + Vector3.up * (arcHeight * 4f * progress * (1f - progress));
            transform.position = position;

            Vector3 travel = position - lastPosition;
            if (travel.sqrMagnitude > 0.000001f)
            {
                float angle = Mathf.Atan2(travel.y, travel.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }

            lastPosition = position;

            trailTimer += Time.deltaTime;
            if (trailTimer >= TrailInterval)
            {
                trailTimer = 0f;
                CombatFx.Smoke(position, new Color(0.85f, 0.8f, 0.75f, 0.55f), 1, 0.05f, 0.35f);
            }

            if (progress < 1f) return;

            Action<Vector3> callback = onLand;
            onLand = null;
            Destroy(gameObject);
            callback?.Invoke(landing);
        }

        /// <summary>A small round shell: steel body, a darker underside and a bright glint.</summary>
        private static Sprite GetShellSprite()
        {
            if (shellSprite != null) return shellSprite;

            const int size = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CornettoShellTexture",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 offset = new Vector2(x, y) - center;
                    // An egg: a little longer than it is wide, pointing up
                    float distance = Mathf.Sqrt(offset.x * offset.x * 1.5f + offset.y * offset.y * 0.8f);
                    if (distance > 4.4f) continue;

                    Color32 shade = distance > 3.5f ? new Color32(36, 30, 44, 255)
                        : offset.y < -1.5f ? new Color32(86, 88, 104, 255)
                        : new Color32(150, 154, 172, 255);
                    if (offset.x < -0.6f && offset.y > 0.5f && distance < 3.2f) shade = new Color32(232, 236, 248, 255);
                    pixels[y * size + x] = shade;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            shellSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 32f);
            shellSprite.name = "CornettoShell";
            return shellSprite;
        }
    }
}
