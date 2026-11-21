using UnityEngine;

namespace TrashTD.Operators
{
    /// <summary>
    /// An operator prefab's main attack animation, so screens outside a stage (the title-screen skirmish) can play the
    /// same attack without instantiating the prefab. Implemented explicitly next to <see cref="IOperatorSpriteFrames"/>
    /// by the operators whose attack art has a clear moment of impact. Read it with
    /// <c>UnitSpriteFrames.TryGetOperatorAttack</c>.
    /// </summary>
    public interface IOperatorAttackFrames
    {
        /// <summary>The attack frames, in order. Null or incomplete when the prefab has no attack art.</summary>
        Sprite[] AttackAnimationFrames { get; }

        /// <summary>How long frame <paramref name="frameIndex"/> is shown in gameplay, in seconds.</summary>
        float GetAttackAnimationSeconds(int frameIndex);

        /// <summary>The frame where the blow lands or the shot leaves (gameplay's strike / fire / release frame).</summary>
        int AttackImpactFrame { get; }
    }
}
