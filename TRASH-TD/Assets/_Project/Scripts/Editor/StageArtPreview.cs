using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using TrashTD.Core.GameLoop;
using TrashTD.Core.Grid;
using TrashTD.Data;

namespace TrashTD.Editor
{
    /// <summary>
    /// Draws a stage's map artwork and lights in the open scene without playing, for the Stage Map Editor. The artwork's layers and
    /// placement come from <see cref="StageArtLayout"/> (the same code the game draws the map with), the lights are real
    /// Light 2D objects built by <see cref="StageLightBuilder"/>, so Unity's own light Inspector and Scene handles work on them.
    /// The preview is never saved into the scene (<see cref="HideFlags.DontSave"/>) and is removed when Play starts.
    /// </summary>
    [InitializeOnLoad]
    public static class StageArtPreview
    {
        public const string RootName = "Stage Map Preview (editor only)";
        public const string ArtworkName = "Artwork";

        private static readonly List<Object> createdObjects = new List<Object>();

        static StageArtPreview()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            // The game draws the map itself; a preview left in the scene would double it
            if (change == PlayModeStateChange.ExitingEditMode) Clear();
        }

        /// <summary>The preview's root object, or null when no preview is loaded.</summary>
        public static GameObject Root => GameObject.Find(RootName);

        /// <summary>The grid's bottom-left corner and cell size the game will use (a GridManager in the scene, else its defaults).</summary>
        public static void GetGridFrame(out Vector3 bottomLeft, out float cellSize)
        {
            GridManager gridManager = Object.FindAnyObjectByType<GridManager>();
            cellSize = gridManager != null ? gridManager.CellSize : 1f;
            bottomLeft = gridManager != null ? gridManager.GridOrigin : Vector3.zero;
        }

        /// <summary>Builds the stage's artwork and lights, replacing any preview already loaded.</summary>
        public static GameObject Build(StageData stage)
        {
            Clear();
            if (stage == null) return null;

            GetGridFrame(out Vector3 bottomLeft, out float cellSize);
            var root = new GameObject(RootName);
            var artwork = new GameObject(ArtworkName);
            artwork.transform.SetParent(root.transform, false);

            bool animateBackground = stage.environment == StageEnvironment.Sandstorm;
            foreach (StageArtLayer layer in StageArtLayout.GetLayers(stage, bottomLeft, cellSize, animateBackground))
            {
                var layerObject = new GameObject(layer.Name);
                layerObject.transform.SetParent(artwork.transform, false);

                Sprite sprite = layer.AnimateAsSpriteSheet ? FirstFrameOf(stage, layer.Sprite) : layer.Sprite;
                var renderer = layerObject.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingLayerID = layer.SortingLayerId;
                renderer.sortingOrder = layer.SortingOrder;
                StageArtLayout.Place(layerObject.transform, sprite, stage, cellSize, layer.TargetBottomLeft, layer.AlignToSourceRect);
            }

            // The lights are shown even for a stage that has not switched them on yet: this is where they are set up
            StageLightBuilder.Build(stage, root.transform, bottomLeft, cellSize, ignoreEnabledFlag: true);
            MarkNotSaved(root);
            return root;
        }

        /// <summary>Removes the preview (artwork and lights) from the scene.</summary>
        public static void Clear()
        {
            GameObject root = Root;
            if (root != null) Object.DestroyImmediate(root);

            for (int i = 0; i < createdObjects.Count; i++)
                if (createdObjects[i] != null) Object.DestroyImmediate(createdObjects[i]);
            createdObjects.Clear();
        }

        // Stage 3's background is a sheet of animation frames; the preview shows the first one, like the game's first frame
        private static Sprite FirstFrameOf(StageData stage, Sprite sheet)
        {
            Texture2D texture = sheet.texture;
            int frameWidth = stage.backgroundFrameSize.x > 0 ? stage.backgroundFrameSize.x : 448;
            int frameHeight = stage.backgroundFrameSize.y > 0 ? stage.backgroundFrameSize.y : 224;
            if (texture == null || texture.width % frameWidth != 0 || texture.height != frameHeight) return sheet;

            Vector2 pivot = new Vector2(sheet.pivot.x / sheet.rect.width, sheet.pivot.y / sheet.rect.height);
            Sprite frame = Sprite.Create(texture, new Rect(0f, 0f, frameWidth, frameHeight), pivot,
                sheet.pixelsPerUnit, 0, SpriteMeshType.FullRect, sheet.border);
            frame.hideFlags = HideFlags.DontSave;
            createdObjects.Add(frame);
            return frame;
        }

        private static void MarkNotSaved(GameObject root)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                child.gameObject.hideFlags = HideFlags.DontSave;
        }

        // ---------------------------------------------------------------------------------------------
        // The lights in the preview
        // ---------------------------------------------------------------------------------------------

        public static Transform LightsRoot
        {
            get
            {
                GameObject root = Root;
                return root != null ? root.transform.Find(StageLightBuilder.RootName) : null;
            }
        }

        public static Light2D GetGlobalLight()
        {
            Transform lights = LightsRoot;
            if (lights == null) return null;
            foreach (Light2D light in lights.GetComponentsInChildren<Light2D>(true))
                if (light.lightType == Light2D.LightType.Global) return light;
            return null;
        }

        public static List<Light2D> GetPointLights()
        {
            var result = new List<Light2D>();
            Transform lights = LightsRoot;
            if (lights == null) return result;
            foreach (Light2D light in lights.GetComponentsInChildren<Light2D>(true))
                if (light.lightType == Light2D.LightType.Point) result.Add(light);
            return result;
        }

        public static Vector2 WorldToTile(Vector3 world)
        {
            GetGridFrame(out Vector3 bottomLeft, out float cellSize);
            return new Vector2((world.x - bottomLeft.x) / cellSize, (world.y - bottomLeft.y) / cellSize);
        }

        /// <summary>The middle of the tile that contains <paramref name="tilePosition"/>.</summary>
        public static Vector2 SnapToTileCentre(Vector2 tilePosition)
        {
            return new Vector2(Mathf.Floor(tilePosition.x) + 0.5f, Mathf.Floor(tilePosition.y) + 0.5f);
        }

        /// <summary>Adds a point light at <paramref name="tilePosition"/> (tiles from the grid's bottom-left corner).</summary>
        public static Light2D AddPointLight(Vector2 tilePosition, bool snapToTile)
        {
            Transform lights = LightsRoot;
            if (lights == null) return null;

            if (snapToTile) tilePosition = SnapToTileCentre(tilePosition);
            GetGridFrame(out Vector3 bottomLeft, out float cellSize);

            string lightName = $"Point Light {GetPointLights().Count + 1}";
            Light2D light = StageLightBuilder.CreateLight(lightName, lights);
            StageLightBuilder.ApplyPoint(light, StagePointLight.CreateDefault(tilePosition, lightName), bottomLeft, cellSize);
            light.gameObject.hideFlags = HideFlags.DontSave;
            Undo.RegisterCreatedObjectUndo(light.gameObject, "Add stage light");
            return light;
        }

        public static void SnapLightToTile(Light2D light)
        {
            GetGridFrame(out Vector3 bottomLeft, out float cellSize);
            Vector2 tile = SnapToTileCentre(WorldToTile(light.transform.position));
            Undo.RecordObject(light.transform, "Snap stage light");
            light.transform.position = bottomLeft + new Vector3(tile.x * cellSize, tile.y * cellSize, light.transform.position.z);
        }

        /// <summary>Reads the lights in the preview back into a <see cref="StageLighting"/> (tiles from the grid's bottom-left corner).</summary>
        public static StageLighting Capture(bool enabled)
        {
            GetGridFrame(out Vector3 bottomLeft, out float cellSize);
            var lighting = new StageLighting { enabled = enabled };

            Light2D global = GetGlobalLight();
            if (global != null) StageLightBuilder.CaptureGlobal(global, lighting);

            List<Light2D> points = GetPointLights();
            lighting.pointLights = new StagePointLight[points.Count];
            for (int i = 0; i < points.Count; i++)
                lighting.pointLights[i] = StageLightBuilder.CapturePoint(points[i], bottomLeft, cellSize);
            return lighting;
        }

        /// <summary>Writes the preview's lights into the stage asset and saves it.</summary>
        public static void SaveTo(StageData stage, bool enabled)
        {
            if (stage == null || Root == null) return;

            Undo.RecordObject(stage, "Save stage lights");
            stage.lighting = Capture(enabled);
            EditorUtility.SetDirty(stage);
            if (EditorUtility.IsPersistent(stage)) AssetDatabase.SaveAssetIfDirty(stage);
        }

        /// <summary>Throws away the lights in the preview and builds them again from the stage asset.</summary>
        public static void ReloadLights(StageData stage)
        {
            if (stage == null) return;
            GameObject root = Root;
            if (root == null) return;

            Transform lights = LightsRoot;
            if (lights != null) Object.DestroyImmediate(lights.gameObject);

            GetGridFrame(out Vector3 bottomLeft, out float cellSize);
            StageLightBuilder.Build(stage, root.transform, bottomLeft, cellSize, ignoreEnabledFlag: true);
            MarkNotSaved(root);
        }
    }
}
