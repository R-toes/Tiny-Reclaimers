using UnityEngine;
using TrashTD.Data;

namespace TrashTD.Operators
{
    /// <summary>
    /// Qihou's idle loop and his 11-frame chi paw strike. The strike has three drawings with the same frames and timing: the
    /// side one (faces left, mirrored for Right) and an up and a down one for when he faces up or down the screen. The up
    /// and down sheets are optional: without them he plays the side strike (see <see cref="ResolveAttackView"/>).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class QihouSpriteAnimation : MonoBehaviour, IOperatorSpriteFrames, IOperatorAttackFrames
    {

        // The attack the title-screen skirmish plays (UnitSpriteFrames.TryGetOperatorAttack)
        Sprite[] IOperatorAttackFrames.AttackAnimationFrames => attackFrames;
        float IOperatorAttackFrames.GetAttackAnimationSeconds(int frameIndex) => GetAttackFrameDuration(frameIndex);
        int IOperatorAttackFrames.AttackImpactFrame => StrikeFrameIndex;
        public const int AttackFrameCount = 11;
        public const int StrikeFrameIndex = 5;
        public const float WindupDuration = 0.35f;
        // Where the chi paw leaves the strike frame, in pixels from its bottom-left corner
        public const float StrikePointX = 22f;
        public const float StrikePointY = 20f;
        public const float UpStrikePointX = 9f;
        public const float UpStrikePointY = 23f;
        public const float DownStrikePointX = 22f;
        public const float DownStrikePointY = 17f;

        private static readonly float[] AttackFrameDurations =
        {
            0.10f, 0.10f, 0.05f, 0.05f, 0.05f, 0.05f,
            0.05f, 0.05f, 0.03f, 0.04f, 0.10f
        };

        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] attackFrames;
        [SerializeField] private Sprite[] attackUpFrames;
        [SerializeField] private Sprite[] attackDownFrames;
        [SerializeField, Min(0.01f)] private float idleFrameDuration = 0.1f;

        public Sprite[] Frames => idleFrames;
        /// <summary>The side strike. The title-screen skirmish always uses this one.</summary>
        public Sprite[] AttackFrames => attackFrames;
        public Sprite[] AttackUpFrames => attackUpFrames;
        public Sprite[] AttackDownFrames => attackDownFrames;
        /// <summary>Which drawing of the strike is playing (or played last): Left or Right for the side art, Up or Down.</summary>
        public OperatorFacing ActiveAttackView => activeView;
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
        private OperatorFacing activeView = OperatorFacing.Left;
        private Sprite[] activeAttackFrames;

        public void Configure(Sprite[] idle, Sprite[] attack)
        {
            idleFrames = idle;
            attackFrames = attack;
            activeAttackFrames = null;
            activeView = OperatorFacing.Left;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            idleFrame = 0;
            idleTimer = 0f;
            CancelAttack();
        }

        /// <summary>Sets the up and down strikes (they go with <see cref="Configure"/>'s side strike).</summary>
        public void ConfigureDirectionalAttacks(Sprite[] up, Sprite[] down)
        {
            attackUpFrames = up;
            attackDownFrames = down;
        }

        /// <summary>
        /// Which drawing of the strike he plays when facing <paramref name="facing"/>: Up and Down use their own sheet when
        /// it has all <see cref="AttackFrameCount"/> frames; everything else (and an Up or Down with no art) is the side
        /// strike, which is only mirrored for Right.
        /// </summary>
        public OperatorFacing ResolveAttackView(OperatorFacing facing)
        {
            if (facing == OperatorFacing.Up && HasFullStrike(attackUpFrames)) return OperatorFacing.Up;
            if (facing == OperatorFacing.Down && HasFullStrike(attackDownFrames)) return OperatorFacing.Down;
            return facing == OperatorFacing.Right ? OperatorFacing.Right : OperatorFacing.Left;
        }

        private static bool HasFullStrike(Sprite[] sprites) =>
            HasValidFrames(sprites, AttackFrameCount) && sprites.Length == AttackFrameCount;

        private void UseView(OperatorFacing facing)
        {
            activeView = ResolveAttackView(facing);
            switch (activeView)
            {
                case OperatorFacing.Up: activeAttackFrames = attackUpFrames; break;
                case OperatorFacing.Down: activeAttackFrames = attackDownFrames; break;
                default: activeAttackFrames = attackFrames; break;
            }
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (!HasValidFrames(idleFrames, 2))
            {
                Debug.LogError("QihouSpriteAnimation requires at least two assigned idle sprites.", this);
                enabled = false;
                return;
            }

            if (!HasValidFrames(attackFrames, AttackFrameCount) || attackFrames.Length != AttackFrameCount)
            {
                Debug.LogError($"QihouSpriteAnimation requires exactly {AttackFrameCount} assigned attack sprites.", this);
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
        /// Starts the wind-up from frame 0. <paramref name="facing"/> picks the drawing (see <see cref="ResolveAttackView"/>);
        /// the strike and the recovery then play the same drawing.
        /// </summary>
        public void BeginAttack(float timeUntilStrike, OperatorFacing facing = OperatorFacing.Left)
        {
            if (!enabled || !HasAttackAnimation || windingUp || recovering || timeUntilStrike <= 0f)
                return;

            UseView(facing);
            windingUp = true;
            attackFrame = 0;
            attackTimer = 0f;
            windupPlaybackScale = WindupDuration / Mathf.Min(timeUntilStrike, WindupDuration);
            lastTransitionFrame = Time.frameCount;
            ShowAttackFrame();
        }

        /// <summary>Jumps to the strike frame. <paramref name="facing"/> is only used when no wind-up chose a drawing.</summary>
        public void Strike(OperatorFacing facing = OperatorFacing.Left)
        {
            if (!enabled || !HasAttackAnimation) return;

            if (!windingUp) UseView(facing);
            windingUp = false;
            recovering = true;
            attackFrame = StrikeFrameIndex;
            attackTimer = 0f;
            lastTransitionFrame = Time.frameCount;
            ShowAttackFrame();
        }

        public Vector3 GetStrikePointWorldPosition()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null || spriteRenderer.sprite == null) return transform.position;

            Sprite strikeSprite = spriteRenderer.sprite;
            Vector2 pivot = strikeSprite.pivot;
            float pixelsPerUnit = strikeSprite.pixelsPerUnit;
            Vector2 point = activeView == OperatorFacing.Up ? new Vector2(UpStrikePointX, UpStrikePointY)
                : activeView == OperatorFacing.Down ? new Vector2(DownStrikePointX, DownStrikePointY)
                : new Vector2(StrikePointX, StrikePointY);
            Vector3 localPoint = new Vector3(
                (point.x - pivot.x) / pixelsPerUnit,
                (point.y - pivot.y) / pixelsPerUnit,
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
            while (windingUp && attackFrame < StrikeFrameIndex)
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
            Sprite[] frames = activeAttackFrames ?? attackFrames;
            if (spriteRenderer != null) spriteRenderer.sprite = frames[attackFrame];
            ApplyFlip(true);
        }

        private void ShowIdleFrame()
        {
            if (spriteRenderer != null && idleFrames != null && idleFrames.Length > 0)
                spriteRenderer.sprite = idleFrames[idleFrame];
            ApplyFlip(false);
        }
        private OperatorBase owner;

        /// <summary>
        /// Mirrors the sprite for what is on screen: an attack is drawn facing left and mirrored when it points right, whatever
        /// way he was placed; any other frame follows the way he was placed. Left alone when there is no operator on this object.
        /// </summary>
        private void ApplyFlip(bool attacking)
        {
            if (owner == null) owner = GetComponent<OperatorBase>();
            if (owner == null || spriteRenderer == null) return;

            spriteRenderer.flipX = attacking ? activeView == OperatorFacing.Right : owner.Facing == OperatorFacing.Right;
        }
    }
}
