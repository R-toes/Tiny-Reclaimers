using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using TrashTD.Data;

namespace TrashTD.Core.GameLoop
{
    /// <summary>
    /// Turns a stage's <see cref="StageLighting"/> into real Light 2D objects (a Global Light 2D and one Light 2D per point
    /// light) and reads them back. The game builds them when a stage starts; the Stage Map Editor builds the same objects in
    /// the editor so they can be placed with Unity's own light tools, then saves them back with the Capture methods.
    /// Positions and radii are stored in tiles; here they are scaled by the grid's cell size.
    /// </summary>
    public static class StageLightBuilder
    {
        public const string RootName = "StageLights";
        public const string GlobalLightName = "Global Light";

        // Light 2D has no public setter for its normal map quality (the Inspector writes the serialized field), so it is set
        // through the field. If a Unity update renames it, lights are still created, just without normal maps.
        private static readonly FieldInfo NormalMapQualityField =
            typeof(Light2D).GetField("m_NormalMapQuality", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool warnedAboutNormalMaps;

        /// <summary>False when this Unity version's Light 2D no longer has the field normal maps are set through.</summary>
        public static bool NormalMapsSupported => NormalMapQualityField != null;

        /// <summary>
        /// Creates the stage's lights under <paramref name="parent"/> and returns their root, or null when the stage has no lights
        /// (no stage, or lighting switched off). The editor preview passes <paramref name="ignoreEnabledFlag"/> to show the lights
        /// of a stage that has not switched them on yet.
        /// </summary>
        public static GameObject Build(StageData stage, Transform parent, Vector3 gridBottomLeft, float cellSize,
            bool ignoreEnabledFlag = false)
        {
            if (stage == null) return null;
            StageLighting lighting = stage.lighting;
            if (!ignoreEnabledFlag && (lighting == null || !lighting.enabled)) return null;
            if (lighting == null) lighting = new StageLighting();

            var root = new GameObject(RootName);
            if (parent != null) root.transform.SetParent(parent, true);

            Light2D global = CreateLight(GlobalLightName, root.transform);
            ApplyGlobal(global, lighting);

            StagePointLight[] points = lighting.pointLights;
            for (int i = 0; points != null && i < points.Length; i++)
            {
                StagePointLight point = points[i];
                if (point == null) continue;

                string lightName = string.IsNullOrEmpty(point.label) ? $"Point Light {i + 1}" : point.label;
                Light2D light = CreateLight(lightName, root.transform);
                ApplyPoint(light, point, gridBottomLeft, cellSize);
            }

            return root;
        }

        /// <summary>A new, empty Light 2D object under <paramref name="parent"/>.</summary>
        public static Light2D CreateLight(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<Light2D>();
        }

        public static void ApplyGlobal(Light2D light, StageLighting lighting)
        {
            light.lightType = Light2D.LightType.Global;
            light.color = lighting.globalColor;
            light.intensity = Mathf.Max(0f, lighting.globalIntensity);
        }

        public static void ApplyPoint(Light2D light, StagePointLight point, Vector3 gridBottomLeft, float cellSize)
        {
            light.lightType = Light2D.LightType.Point;
            light.transform.position = gridBottomLeft + new Vector3(point.tilePosition.x * cellSize, point.tilePosition.y * cellSize, 0f);
            light.color = point.color;
            light.intensity = Mathf.Max(0f, point.intensity);

            float outer = Mathf.Max(0f, point.outerRadiusTiles) * cellSize;
            float inner = Mathf.Clamp(point.innerRadiusTiles * cellSize, 0f, outer);
            light.pointLightOuterRadius = outer;
            light.pointLightInnerRadius = inner;
            light.pointLightInnerAngle = 360f;
            light.pointLightOuterAngle = 360f;
            light.falloffIntensity = point.falloff;
            light.shadowsEnabled = false;
            SetNormalMap(light, point.useNormalMap);
        }

        /// <summary>Reads a Global Light 2D back into <paramref name="lighting"/>'s global colour and intensity.</summary>
        public static void CaptureGlobal(Light2D light, StageLighting lighting)
        {
            lighting.globalColor = light.color;
            lighting.globalIntensity = light.intensity;
        }

        /// <summary>Reads a point Light 2D back into stage data (tiles from the grid's bottom-left corner).</summary>
        public static StagePointLight CapturePoint(Light2D light, Vector3 gridBottomLeft, float cellSize)
        {
            float cell = cellSize > 0f ? cellSize : 1f;
            Vector3 position = light.transform.position - gridBottomLeft;
            return new StagePointLight
            {
                label = light.gameObject.name,
                tilePosition = new Vector2(position.x / cell, position.y / cell),
                color = light.color,
                intensity = light.intensity,
                innerRadiusTiles = light.pointLightInnerRadius / cell,
                outerRadiusTiles = light.pointLightOuterRadius / cell,
                falloff = light.falloffIntensity,
                useNormalMap = UsesNormalMap(light)
            };
        }

        public static bool UsesNormalMap(Light2D light)
        {
            return light.normalMapQuality != Light2D.NormalMapQuality.Disabled;
        }

        /// <summary>Switches the light's normal map lighting on (the cheaper Fast quality) or off.</summary>
        public static void SetNormalMap(Light2D light, bool on)
        {
            if (NormalMapQualityField == null)
            {
                if (on && !warnedAboutNormalMaps)
                {
                    warnedAboutNormalMaps = true;
                    Debug.LogWarning("StageLightBuilder: this Unity version's Light 2D has no 'm_NormalMapQuality' field, so stage lights cannot use normal maps from code. Tick 'Use Normal Map' on the lights by hand.");
                }
                return;
            }

            NormalMapQualityField.SetValue(light, on ? Light2D.NormalMapQuality.Fast : Light2D.NormalMapQuality.Disabled);
        }
    }
}
