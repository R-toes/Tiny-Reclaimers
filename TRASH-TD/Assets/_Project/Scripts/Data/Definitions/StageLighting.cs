using System;
using UnityEngine;

namespace TrashTD.Data
{
    /// <summary>
    /// The lights a stage is drawn with. They are stored on the stage's <see cref="StageData"/> and created when the stage
    /// starts (<c>StageLightBuilder</c>); the Stage Map Editor (TRASH TD, Stage Map Editor) edits them next to the map art.
    /// With <see cref="enabled"/> off no light exists at all and the stage looks exactly as it did before lights were added.
    /// Only sprites that use the Lit material react to lights (the map art, units and most scenery); effects drawn with the
    /// Unlit shader stay at full brightness on purpose.
    /// </summary>
    [Serializable]
    public class StageLighting
    {
        [Tooltip("Create this stage's lights when it starts. Off means no lights at all: the stage looks exactly as before.")]
        public bool enabled;

        [Header("Global light")]
        [Tooltip("The light every Lit sprite receives. White at intensity 1 leaves the art as drawn; dim or tint it for night, dusk or a hazard glow. " +
                 "Without it, point lights would sit on a black screen.")]
        public Color globalColor = Color.white;

        [Min(0f)] public float globalIntensity = 1f;

        [Header("Point lights")]
        public StagePointLight[] pointLights = new StagePointLight[0];

        public bool HasPointLights => pointLights != null && pointLights.Length > 0;
    }

    /// <summary>One round light on a stage (a lamp, a glowing reactor, a hazard sign). Sizes and positions are in tiles.</summary>
    [Serializable]
    public class StagePointLight
    {
        public const float DefaultOuterRadiusTiles = 3f;
        public const float DefaultFalloff = 0.5f;

        [Tooltip("A name for the Stage Map Editor's list (nothing in the game reads it).")]
        public string label;

        [Tooltip("Position in tiles from the grid's bottom-left corner, the same origin the map art uses. (0.5, 0.5) is the middle of the bottom-left tile.")]
        public Vector2 tilePosition;

        public Color color = Color.white;

        [Min(0f)] public float intensity = 1f;

        [Tooltip("Radius in tiles that is fully lit.")]
        [Min(0f)] public float innerRadiusTiles;

        [Tooltip("Radius in tiles where the light reaches nothing.")]
        [Min(0f)] public float outerRadiusTiles = DefaultOuterRadiusTiles;

        [Tooltip("How quickly the light fades between the inner and outer radius (Light 2D's Falloff Strength).")]
        [Range(0f, 1f)] public float falloff = DefaultFalloff;

        [Tooltip("Light the sprites' normal maps (stage art only for now). Costs an extra lighting pass per light: keep it on only where the shading shows.")]
        public bool useNormalMap;

        /// <summary>A new light with the default look at <paramref name="tilePosition"/>.</summary>
        public static StagePointLight CreateDefault(Vector2 tilePosition, string label = null)
        {
            return new StagePointLight { label = label, tilePosition = tilePosition };
        }
    }
}
