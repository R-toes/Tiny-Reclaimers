using UnityEngine;

namespace TrashTD.Combat
{
    /// <summary>
    /// How an operator's attack projectile looks (its <see cref="ProjectileStyle"/> and colour, or a custom sprite with a
    /// glow), so screens outside a stage, like the title-screen skirmish, can draw the real projectile without firing
    /// one. Operators report theirs through <c>OperatorBase.TryGetProjectileLook</c>.
    /// </summary>
    public sealed class ProjectileLook
    {
        public ProjectileStyle Style;
        public Color Color;

        /// <summary>A custom body sprite (Oquloct's pellet); null for the style's own sprite.</summary>
        public Sprite CustomSprite;
        public Color CustomGlow;

        public ProjectileLook(ProjectileStyle style, Color color)
        {
            Style = style;
            Color = color;
        }
    }
}
