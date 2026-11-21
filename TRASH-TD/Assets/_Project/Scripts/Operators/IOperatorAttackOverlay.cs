using UnityEngine;

namespace TrashTD.Operators
{
    /// <summary>
    /// Optional companion to <see cref="IOperatorAttackFrames"/>: an effect layer drawn over the attack frames, frame
    /// for frame, on the same pivot (Mlem's tongue). Same frame count as the attack, so frame i of one goes with frame
    /// i of the other.
    /// </summary>
    public interface IOperatorAttackOverlay
    {
        Sprite[] AttackOverlayFrames { get; }
    }
}
