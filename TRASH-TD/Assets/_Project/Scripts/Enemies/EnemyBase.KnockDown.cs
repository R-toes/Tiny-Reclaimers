using UnityEngine;
using TrashTD.Combat;
using TrashTD.Data;

namespace TrashTD.Enemies
{
    // Knocked out of the sky: a flyer forced onto the ground for a while (Cornetto's every-4th shell).
    public partial class EnemyBase
    {
        private static readonly Color KnockDownTextColor = new Color(1f, 0.62f, 0.12f);

        private float groundedTimer;

        /// <summary>
        /// True while a knocked-down flyer lies on the ground: it is stunned, ground operators can hit it
        /// (<see cref="IsWithinMeleeReach"/>), and it takes off again when the timer runs out.
        /// </summary>
        public bool IsGrounded => groundedTimer > 0f && !isDead;

        /// <summary>
        /// Knocks a flying enemy to the ground and stuns it for <paramref name="seconds"/>. Ground enemies are
        /// unaffected. Returns whether it was knocked down (or kept down longer).
        /// </summary>
        public bool KnockDown(float seconds)
        {
            if (isDead || isInsideHole || isDevoured || seconds <= 0f) return false;
            if (data == null || data.movementType != EnemyMovementType.Air) return false;

            bool alreadyDown = groundedTimer > 0f;
            groundedTimer = Mathf.Max(groundedTimer, seconds);
            ApplyStun(seconds);
            if (!alreadyDown)
            {
                FloatingCombatNumber.ShowText(VisualPosition, "GROUNDED", KnockDownTextColor, this);
                OnKnockedDown();
            }

            return true;
        }

        /// <summary>The flyer has just been knocked down. Flyers drop their sprite to the ground here.</summary>
        protected virtual void OnKnockedDown() { }

        private void UpdateKnockDown(float deltaTime)
        {
            if (groundedTimer <= 0f) return;
            groundedTimer = Mathf.Max(0f, groundedTimer - deltaTime);
        }

        private void ResetKnockDown()
        {
            groundedTimer = 0f;
        }
    }
}
