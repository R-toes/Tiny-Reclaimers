using UnityEngine;
using UnityEngine.Rendering;
using TrashTD.Core.Grid;
using TrashTD.Data;

namespace TrashTD.Combat
{
    /// <summary>
    /// The deploy effect: the operator drops in from above its tile, a shadow growing on the ground as it comes down, and lands with
    /// a short squash, a star flash, a ring and a kick of dust. Heavier classes land harder (<see cref="GetImpactStrength"/>).
    ///
    /// Only a visual: the operator is placed and fully live the moment it is deployed. While the effect plays, the operator's own
    /// body sprite is hidden and a copy of its sprite does the falling (the real unit is never moved, because the hit shake adjusts
    /// its position and two effects would fight over it). The body is shown again when the effect ends, however it ends. Runs on
    /// scaled time, like the other combat effects. Does nothing outside play mode, so EditMode tests never create one.
    /// </summary>
    public sealed class UnitDropFx : MonoBehaviour
    {
        public const float FallSeconds = 0.22f;
        public const float SquashSeconds = 0.09f;
        public const float DropHeight = 1.5f;

        private const float FadeInSeconds = 0.04f;
        private const int ShadowSortingOrder = 3; // Ground layer: above the map art, below every unit

        private static readonly Color DustColor = new Color(0.74f, 0.70f, 0.62f, 0.85f);
        private static readonly Color Mint = new Color(0.55f, 1f, 0.82f, 1f);

        private static Sprite shadowSprite;

        private SpriteRenderer source;
        private bool sourceWasEnabled;
        private SpriteRenderer view;
        private SpriteRenderer shadow;
        private Vector3 basePosition;
        private Vector3 baseScale;
        private float feetBelowPivot;
        private float impact;
        private float elapsed;
        private bool landed;

        /// <summary>How hard an operator of this class lands: 1 is normal. Bigger means more dust and a wider kick.</summary>
        public static float GetImpactStrength(OperatorClass operatorClass)
        {
            switch (operatorClass)
            {
                case OperatorClass.Defender: return 1.5f;
                case OperatorClass.Guard: return 1.2f;
                case OperatorClass.Medic: return 0.75f;
                default: return 1f;
            }
        }

        /// <summary>Height above the tile at <paramref name="t"/> (0 to 1 of the fall): starts at <see cref="DropHeight"/>, speeds up, ends at 0.</summary>
        internal static float FallOffset(float t)
        {
            t = Mathf.Clamp01(t);
            return DropHeight * (1f - t * t);
        }

        /// <summary>The landing squash at <paramref name="t"/> (0 to 1 of the squash): wide and short, then nearly settled, then 1.</summary>
        internal static Vector2 SquashScale(float t)
        {
            if (t < 0f || t >= 1f) return Vector2.one;
            return t < 0.5f ? new Vector2(1.15f, 0.8f) : new Vector2(1.05f, 0.92f);
        }

        /// <summary>Snaps a height to whole art pixels, so the falling sprite stays crisp like everything else.</summary>
        internal static float Quantize(float value)
        {
            return Mathf.Round(value / CombatFxArt.Pixel) * CombatFxArt.Pixel;
        }

        /// <summary>
        /// Starts the drop for the operator whose body renderer is <paramref name="body"/> (already placed and facing).
        /// Does nothing outside play mode, or if the sprite cannot be read.
        /// </summary>
        public static void Play(SpriteRenderer body, float impactStrength = 1f)
        {
            if (!Application.isPlaying || body == null || body.sprite == null || !body.enabled) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;

            Sprite sprite = body.sprite;
            Color32[] read = SpriteDisintegration.ReadSprite(sprite, false, out int w, out int h);
            if (read == null) return;

            // Where the feet are: the lowest row with any solid pixel, measured from the sprite's pivot
            int lowestRow = -1;
            for (int i = 0; i < read.Length && lowestRow < 0; i++)
                if (read[i].a != 0) lowestRow = i / w;
            if (lowestRow < 0) return;

            var go = new GameObject("UnitDrop");
            go.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
            go.transform.localScale = body.transform.lossyScale;
            go.AddComponent<UnitDropFx>().Begin(body, (sprite.pivot.y - lowestRow) / sprite.pixelsPerUnit, impactStrength);
        }

        private void Begin(SpriteRenderer body, float feetBelowPivotUnits, float impactStrength)
        {
            source = body;
            sourceWasEnabled = body.enabled;
            basePosition = transform.position;
            baseScale = transform.localScale;
            feetBelowPivot = Mathf.Max(0f, feetBelowPivotUnits * baseScale.y);
            impact = Mathf.Max(0.25f, impactStrength);

            view = gameObject.AddComponent<SpriteRenderer>();
            view.sprite = body.sprite;
            view.flipX = body.flipX;
            view.flipY = body.flipY;
            view.sharedMaterial = body.sharedMaterial; // keeps a Framiliar copy's grey

            // Units are ordered per tile by the SortingGroup on the unit. In the air it passes in front of the tiles above its own.
            SortingGroup group = body.GetComponentInParent<SortingGroup>();
            view.sortingLayerID = group != null ? group.sortingLayerID : body.sortingLayerID;
            view.sortingOrder = (group != null ? group.sortingOrder : body.sortingOrder) + 1;

            var shadowObject = new GameObject("DropShadow");
            shadowObject.transform.SetParent(transform, false);
            shadow = shadowObject.AddComponent<SpriteRenderer>();
            shadow.sprite = GetShadowSprite();
            shadow.sortingLayerID = GridSorting.GroundLayerId;
            shadow.sortingOrder = ShadowSortingOrder;

            body.enabled = false; // the copy falls instead
            Apply(0f);
        }

        private Vector3 FeetPosition => basePosition + Vector3.down * feetBelowPivot;

        private void Update()
        {
            // The operator was retreated or killed while it was still coming down: nothing is left to land
            if (source == null)
            {
                Destroy(gameObject);
                return;
            }

            elapsed += Time.deltaTime;

            if (elapsed < FallSeconds)
            {
                Apply(elapsed / FallSeconds);
                EmitTrail();
                return;
            }

            if (!landed) Land();

            float squashT = (elapsed - FallSeconds) / SquashSeconds;
            if (squashT >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            // Shrinks toward the feet, so they stay planted on the tile
            Vector2 squash = SquashScale(squashT);
            transform.localScale = new Vector3(baseScale.x * squash.x, baseScale.y * squash.y, baseScale.z);
            transform.position = basePosition + Vector3.down * (feetBelowPivot * (1f - squash.y));
            SetShadow(1f, Mathf.Lerp(0.4f, 0f, Mathf.Clamp01(squashT)));
        }

        /// <summary>One frame of the fall: <paramref name="t"/> is 0 to 1 over <see cref="FallSeconds"/>.</summary>
        private void Apply(float t)
        {
            transform.localScale = baseScale;
            transform.position = basePosition + Vector3.up * Quantize(FallOffset(t));
            view.color = new Color(1f, 1f, 1f, Mathf.Clamp01(elapsed / FadeInSeconds));
            SetShadow(Mathf.Lerp(0.4f, 1f, t), Mathf.Lerp(0.15f, 0.4f, t));
        }

        private void SetShadow(float scale, float alpha)
        {
            // The shadow stays on the ground at the feet whatever the unit's own squash does
            shadow.transform.position = FeetPosition;
            shadow.transform.localScale = new Vector3(scale * baseScale.x / transform.localScale.x, scale * baseScale.y / transform.localScale.y, 1f);
            shadow.color = new Color(0f, 0f, 0f, alpha);
        }

        /// <summary>A faint mint streak above the falling operator.</summary>
        private void EmitTrail()
        {
            PixelParticles.Emit(new PixelParticle
            {
                Position = transform.position + new Vector3(Random.Range(-0.16f, 0.16f) * baseScale.x, Random.Range(0.05f, 0.35f) * baseScale.y, 0f),
                Life = 0.14f,
                StartColor = new Color(Mint.r, Mint.g, Mint.b, 0.7f),
                EndColor = new Color(Mint.r, Mint.g, Mint.b, 0f),
                StartScale = 2f,
                EndScale = 1f,
                Sprite = CombatFxArt.Dot1()
            });
        }

        /// <summary>Impact: a star flash, a ring and a kick of dust at the feet.</summary>
        private void Land()
        {
            landed = true;
            view.color = Color.white;
            transform.localScale = baseScale;
            transform.position = basePosition;

            Vector2 feet = FeetPosition;
            CombatFx.Flash(feet + Vector2.up * 0.12f, Mint, impact >= 1.2f);
            CombatFx.Pop(feet, Mint);

            // Dust kicks out along the ground to both sides, with a low puff that swells and fades
            int perSide = Mathf.RoundToInt(2f + 2f * impact);
            float speed = 0.9f + 0.5f * impact;
            CombatFx.Sparks(feet, DustColor, perSide, speed, 0.28f, 0f, Vector2.right, 50f, true);
            CombatFx.Sparks(feet, DustColor, perSide, speed, 0.28f, 0f, Vector2.left, 50f, true);
            CombatFx.Smoke(feet + Vector2.up * 0.04f, DustColor, Mathf.RoundToInt(2f + 3f * impact), 0.12f + 0.06f * impact, 0.45f, 0.05f);
        }

        private static Sprite GetShadowSprite()
        {
            if (shadowSprite != null) return shadowSprite;

            const int width = 20;
            const int height = 8;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "UnitDropShadow",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f - width * 0.5f) / (width * 0.5f);
                    float ny = (y + 0.5f - height * 0.5f) / (height * 0.5f);
                    texture.SetPixel(x, y, nx * nx + ny * ny <= 1f ? Color.white : Color.clear);
                }
            }

            texture.Apply(false);
            shadowSprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 32f);
            return shadowSprite;
        }

        private void OnDestroy()
        {
            // Show the real body again however the effect ended (finished, scene change, ...)
            if (source != null) source.enabled = sourceWasEnabled;
        }
    }
}
