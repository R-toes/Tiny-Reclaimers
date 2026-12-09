using UnityEngine;
using TrashTD.Data;

namespace TrashTD.Operators
{
    /// <summary>
    /// Echosquire's idle loop and his 10-frame slash. The slash has three drawings with the same frames and timing: the side
    /// one (faces left, mirrored for Right) and an up and a down one for when he faces up or down the screen, so the wind-up,
    /// the impact frame and the recovery are identical whichever way he strikes. The up and down sheets are optional: without
    /// them he plays the side slash (see <see cref="ResolveAttackView"/>).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class EchosquireSpriteAnimation : MonoBehaviour, IOperatorSpriteFrames, IOperatorAttackFrames
    {

        // The attack the title-screen skirmish plays (UnitSpriteFrames.TryGetOperatorAttack)
        Sprite[] IOperatorAttackFrames.AttackAnimationFrames => attackFrames;
        float IOperatorAttackFrames.GetAttackAnimationSeconds(int frameIndex) => GetAttackFrameDuration(frameIndex);
        int IOperatorAttackFrames.AttackImpactFrame => ImpactFrameIndex;
        public const int IdleFrameCount = 8;
        public const int AttackFrameCount = 10;
        public const int ImpactFrameIndex = 5;
        public const float WindupSeconds = 0.53f;

        private static readonly float[] AttackFrameDurations =
        {
            0.14f, 0.11f, 0.17f, 0.06f, 0.05f,
            0.055f, 0.09f, 0.10f, 0.12f, 0.22f
        };

        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] attackFrames;
        [SerializeField] private Sprite[] attackUpFrames;
        [SerializeField] private Sprite[] attackDownFrames;
        [SerializeField, Min(0.01f)] private float idleFrameDuration = 0.125f;

        public Sprite[] Frames => idleFrames;
        /// <summary>The side slash. The title-screen skirmish always uses this one.</summary>
        public Sprite[] AttackFrames => attackFrames;
        public Sprite[] AttackUpFrames => attackUpFrames;
        public Sprite[] AttackDownFrames => attackDownFrames;
        /// <summary>Which drawing of the slash is playing (or played last): Left or Right for the side art, Up or Down.</summary>
        public OperatorFacing ActiveAttackView => activeView;
        public float FrameDuration => idleFrameDuration;
        public bool HasAttackAnimation => HasValidFrames(attackFrames, AttackFrameCount);
        public bool IsWindingUp => windingUp;
        public bool IsRecovering => recovering;
        public int CurrentAttackFrame => attackFrame;
        public static float AttackDuration => SumDurations(0, AttackFrameCount);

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

        /// <summary>Sets the up and down slashes (they go with <see cref="Configure"/>'s side slash).</summary>
        public void ConfigureDirectionalAttacks(Sprite[] up, Sprite[] down)
        {
            attackUpFrames = up;
            attackDownFrames = down;
        }

        /// <summary>
        /// Which drawing of the slash he plays when facing <paramref name="facing"/>: Up and Down use their own sheet when it
        /// has all <see cref="AttackFrameCount"/> frames; everything else (and an Up or Down with no art) is the side slash,
        /// which is only mirrored for Right.
        /// </summary>
        public OperatorFacing ResolveAttackView(OperatorFacing facing)
        {
            if (facing == OperatorFacing.Up && HasValidFrames(attackUpFrames, AttackFrameCount)) return OperatorFacing.Up;
            if (facing == OperatorFacing.Down && HasValidFrames(attackDownFrames, AttackFrameCount)) return OperatorFacing.Down;
            return facing == OperatorFacing.Right ? OperatorFacing.Right : OperatorFacing.Left;
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (!HasValidFrames(idleFrames, IdleFrameCount) || idleFrames.Length != IdleFrameCount)
            {
                Debug.LogError($"EchosquireSpriteAnimation requires exactly {IdleFrameCount} idle sprites.", this);
                enabled = false;
                return;
            }

            if (!HasAttackAnimation)
            {
                Debug.LogError($"EchosquireSpriteAnimation requires exactly {AttackFrameCount} attack sprites.", this);
                enabled = false;
                return;
            }

            idleFrameDuration = Mathf.Max(0.01f, idleFrameDuration);
            spriteRenderer.sprite = idleFrames[0];
        }

        public static float GetAttackFrameDuration(int frameIndex) =>
            frameIndex >= 0 && frameIndex < AttackFrameDurations.Length
                ? AttackFrameDurations[frameIndex]
                : 0f;

        /// <summary>
        /// Starts the wind-up from frame 0. <paramref name="facing"/> picks the drawing (see <see cref="ResolveAttackView"/>);
        /// the impact and the recovery then play the same drawing.
        /// </summary>
        public void BeginAttack(float timeUntilImpact, OperatorFacing facing = OperatorFacing.Left)
        {
            if (!enabled || !HasAttackAnimation || windingUp || recovering || timeUntilImpact <= 0f)
                return;

            activeView = ResolveAttackView(facing);
            switch (activeView)
            {
                case OperatorFacing.Up: activeAttackFrames = attackUpFrames; break;
                case OperatorFacing.Down: activeAttackFrames = attackDownFrames; break;
                default: activeAttackFrames = attackFrames; break;
            }

            windingUp = true;
            attackFrame = 0;
            attackTimer = 0f;
            windupPlaybackScale = WindupSeconds / Mathf.Min(timeUntilImpact, WindupSeconds);
            lastTransitionFrame = Time.frameCount;
            ShowAttackFrame();
        }

        public void BeginImpact()
        {
            if (!enabled || !HasAttackAnimation || recovering) return;

            windingUp = false;
            recovering = true;
            attackFrame = ImpactFrameIndex;
            attackTimer = 0f;
            lastTransitionFrame = Time.frameCount;
            ShowAttackFrame();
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
            while (windingUp && attackFrame < ImpactFrameIndex)
            {
                float duration = AttackFrameDurations[attackFrame];
                if (attackTimer < duration) return;

                attackTimer -= duration;
                if (attackFrame == ImpactFrameIndex - 1)
                {
                    attackFrame = ImpactFrameIndex;
                    attackTimer = 0f;
                    return;
                }

                attackFrame++;
                ShowAttackFrame();
            }
        }

        private void UpdateRecovery(float deltaTime)
        {
            attackTimer += deltaTime;
            while (recovering)
            {
                if (attackTimer < AttackFrameDurations[attackFrame]) return;

                attackTimer -= AttackFrameDurations[attackFrame];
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

        private static float SumDurations(int start, int end)
        {
            float duration = 0f;
            for (int i = start; i < end; i++)
                duration += AttackFrameDurations[i];
            return duration;
        }

        private static bool HasValidFrames(Sprite[] sprites, int requiredCount)
        {
            if (sprites == null || sprites.Length != requiredCount) return false;
            for (int i = 0; i < sprites.Length; i++)
                if (sprites[i] == null) return false;
            return true;
        }
    }
}
