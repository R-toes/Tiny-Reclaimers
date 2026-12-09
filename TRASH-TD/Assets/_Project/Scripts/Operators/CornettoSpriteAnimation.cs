using UnityEngine;

namespace TrashTD.Operators
{
    /// <summary>
    /// Cornetto's idle loop (14 frames) and his 16-frame mortar shot: he rears back and tips his cone into a tube (frames 0 to
    /// 6), fires on frame 7 (the muzzle flash), then settles back down (8 to 15). The art faces left and is mirrored for Right.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class CornettoSpriteAnimation : MonoBehaviour, IOperatorSpriteFrames, IOperatorAttackFrames
    {
        // The attack the title-screen skirmish plays (UnitSpriteFrames.TryGetOperatorAttack)
        Sprite[] IOperatorAttackFrames.AttackAnimationFrames => attackFrames;
        float IOperatorAttackFrames.GetAttackAnimationSeconds(int frameIndex) => GetAttackFrameDuration(frameIndex);
        int IOperatorAttackFrames.AttackImpactFrame => FireFrameIndex;

        public const int IdleFrameCount = 14;
        public const int AttackFrameCount = 16;
        public const int FireFrameIndex = 7;

        /// <summary>Frames 0 to 6 (the sum of their durations): how long before the shell leaves the animation starts.</summary>
        public const float WindupDuration = 0.49f;

        // Where the shell leaves the fire frame, in pixels from its bottom-left corner (the flash at the tube's mouth)
        public const float MuzzlePixelX = 14f;
        public const float MuzzlePixelY = 32f;

        private static readonly float[] AttackFrameDurations =
        {
            0.07f, 0.07f, 0.07f, 0.07f, 0.07f, 0.07f, 0.07f,
            0.06f,
            0.06f, 0.06f, 0.06f, 0.06f, 0.07f, 0.07f, 0.08f, 0.10f
        };

        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] attackFrames;
        [SerializeField, Min(0.01f)] private float idleFrameDuration = 0.12f;

        public Sprite[] Frames => idleFrames;
        public Sprite[] AttackFrames => attackFrames;
        public float FrameDuration => idleFrameDuration;
        public bool IsWindingUp => windingUp;
        public bool IsRecovering => recovering;
        public int CurrentAttackFrame => attackFrame;
        public bool HasAttackAnimation => attackFrames != null && attackFrames.Length == AttackFrameCount;

        private SpriteRenderer spriteRenderer;
        private int idleFrame;
        private float idleTimer;
        private bool windingUp;
        private bool recovering;
        private int attackFrame;
        private float attackTimer;
        private float windupPlaybackScale = 1f;
        private int lastTransitionFrame = -1;

        public void Configure(Sprite[] idle, Sprite[] attack)
        {
            idleFrames = idle;
            attackFrames = attack;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            idleFrame = 0;
            idleTimer = 0f;
            CancelAttack();
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (!HasValidFrames(idleFrames, 2))
            {
                Debug.LogError("CornettoSpriteAnimation requires at least two assigned idle sprites.", this);
                enabled = false;
                return;
            }

            if (!HasValidFrames(attackFrames, AttackFrameCount) || attackFrames.Length != AttackFrameCount)
            {
                Debug.LogError($"CornettoSpriteAnimation requires exactly {AttackFrameCount} assigned attack sprites.", this);
                enabled = false;
                return;
            }

            idleFrameDuration = Mathf.Max(0.01f, idleFrameDuration);
            ShowIdleFrame();
        }

        private static bool HasValidFrames(Sprite[] sprites, int minimumCount)
        {
            if (sprites == null || sprites.Length < minimumCount) return false;
            for (int i = 0; i < sprites.Length; i++)
                if (sprites[i] == null) return false;
            return true;
        }

        public static float GetAttackFrameDuration(int frameIndex)
        {
            return frameIndex >= 0 && frameIndex < AttackFrameDurations.Length
                ? AttackFrameDurations[frameIndex]
                : 0f;
        }

        public static float AttackDuration
        {
            get
            {
                float duration = 0f;
                for (int i = 0; i < AttackFrameDurations.Length; i++)
                    duration += AttackFrameDurations[i];
                return duration;
            }
        }

        /// <summary>
        /// Starts the wind-up from frame 0, sped up or slowed down to end as the shot is due (<paramref name="timeUntilFire"/>
        /// seconds from now, at most <see cref="WindupDuration"/>).
        /// </summary>
        public void BeginAttack(float timeUntilFire)
        {
            if (!enabled || !HasAttackAnimation || windingUp || recovering || timeUntilFire <= 0f)
                return;

            windingUp = true;
            attackFrame = 0;
            attackTimer = 0f;
            windupPlaybackScale = WindupDuration / Mathf.Min(timeUntilFire, WindupDuration);
            lastTransitionFrame = Time.frameCount;
            ShowAttackFrame();
        }

        /// <summary>The shell leaves: jumps to the flash frame, then plays the rest of the animation.</summary>
        public void Fire()
        {
            if (!enabled || !HasAttackAnimation) return;

            windingUp = false;
            recovering = true;
            attackFrame = FireFrameIndex;
            attackTimer = 0f;
            lastTransitionFrame = Time.frameCount;
            ShowAttackFrame();
        }

        /// <summary>The mouth of the tube on the fire frame, mirrored with the sprite.</summary>
        public Vector3 GetMuzzleWorldPosition()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null || spriteRenderer.sprite == null) return transform.position;

            Sprite sprite = spriteRenderer.sprite;
            Vector2 pivot = sprite.pivot;
            float pixelsPerUnit = sprite.pixelsPerUnit;
            Vector3 localPoint = new Vector3(
                (MuzzlePixelX - pivot.x) / pixelsPerUnit,
                (MuzzlePixelY - pivot.y) / pixelsPerUnit,
                0f);

            if (spriteRenderer.flipX) localPoint.x = -localPoint.x;
            return spriteRenderer.transform.TransformPoint(localPoint);
        }

        public void CancelWindup()
        {
            if (!windingUp) return;

            windingUp = false;
            attackTimer = 0f;
            lastTransitionFrame = Time.frameCount;
            ShowIdleFrame();
        }

        public void CancelAttack()
        {
            windingUp = false;
            recovering = false;
            attackTimer = 0f;
            lastTransitionFrame = Time.frameCount;
            ShowIdleFrame();
        }

        private void Update()
        {
            if (Time.frameCount == lastTransitionFrame) return;

            if (windingUp)
            {
                UpdateWindup(Time.deltaTime);
                return;
            }

            if (recovering)
            {
                UpdateRecovery(Time.deltaTime);
                return;
            }

            idleTimer += Time.deltaTime;
            if (idleTimer < idleFrameDuration) return;

            int elapsedFrames = Mathf.FloorToInt(idleTimer / idleFrameDuration);
            idleTimer %= idleFrameDuration;
            idleFrame = (idleFrame + elapsedFrames) % idleFrames.Length;
            ShowIdleFrame();
        }

        private void UpdateWindup(float deltaTime)
        {
            attackTimer += deltaTime * windupPlaybackScale;
            while (windingUp && attackFrame < FireFrameIndex)
            {
                float duration = AttackFrameDurations[attackFrame];
                if (attackTimer < duration) return;

                attackTimer -= duration;
                attackFrame++;
                ShowAttackFrame();
            }
        }

        private void UpdateRecovery(float deltaTime)
        {
            attackTimer += deltaTime;
            while (recovering)
            {
                float duration = AttackFrameDurations[attackFrame];
                if (attackTimer < duration) return;

                attackTimer -= duration;
                attackFrame++;
                if (attackFrame >= AttackFrameCount)
                {
                    recovering = false;
                    idleTimer = 0f;
                    ShowIdleFrame();
                    return;
                }

                ShowAttackFrame();
            }
        }

        private void ShowAttackFrame()
        {
            if (spriteRenderer != null) spriteRenderer.sprite = attackFrames[attackFrame];
        }

        private void ShowIdleFrame()
        {
            if (spriteRenderer != null && idleFrames != null && idleFrames.Length > 0)
                spriteRenderer.sprite = idleFrames[idleFrame];
        }
    }
}
