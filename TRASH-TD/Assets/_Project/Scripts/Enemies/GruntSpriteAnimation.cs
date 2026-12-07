using UnityEngine;

namespace TrashTD.Enemies
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class GruntSpriteAnimation : MonoBehaviour, IEnemySpriteFrames
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float frameDuration = 0.3f;

        private SpriteRenderer spriteRenderer;
        private EnemyBase enemyBase;
        private float frameTimer;
        private int currentFrame;

        public Sprite[] Frames => frames;
        public float FrameDuration => frameDuration;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            enemyBase = GetComponent<EnemyBase>();

            if (!HasValidFrames(frames) || frameDuration <= 0f)
            {
                Debug.LogError($"{nameof(GruntSpriteAnimation)} requires at least two sprites (none missing) and a positive frame duration.", this);
                enabled = false;
                return;
            }

            currentFrame = 0;
            frameTimer = 0f;
            spriteRenderer.sprite = frames[currentFrame];
        }

        /// <summary>Swaps in another walk cycle (the rare look) and shows its first frame. Ignores an unusable set.</summary>
        public bool UseFrames(Sprite[] replacement)
        {
            if (!HasValidFrames(replacement)) return false;

            frames = replacement;
            currentFrame = 0;
            frameTimer = 0f;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.sprite = frames[0];
            return true;
        }

        /// <summary>Any number of frames from two up: the Sludge Grunt sheet has four.</summary>
        internal static bool HasValidFrames(Sprite[] frames)
        {
            if (frames == null || frames.Length < 2) return false;
            for (int i = 0; i < frames.Length; i++)
                if (frames[i] == null) return false;
            return true;
        }

        private void Update()
        {
            // Grunts with their own sheet (EnemyData.animationFrames, e.g. Tick-Torque) are animated by EnemyBase
            if (enemyBase != null && enemyBase.Data != null &&
                enemyBase.Data.animationFrames != null && enemyBase.Data.animationFrames.Length > 1)
            {
                return;
            }

            frameTimer += Time.deltaTime;
            if (frameTimer < frameDuration)
                return;

            int elapsedFrames = Mathf.FloorToInt(frameTimer / frameDuration);
            frameTimer %= frameDuration;
            currentFrame = (currentFrame + elapsedFrames) % frames.Length;
            spriteRenderer.sprite = frames[currentFrame];
        }
    }
}
