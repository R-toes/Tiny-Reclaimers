using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using TrashTD.Core.GameLoop;
using TrashTD.Data;

namespace TrashTD.Editor
{
    /// <summary>
    /// TRASH TD, Stage Map Editor: shows a stage's map artwork in the Scene view without playing, with its lights, so lights can be
    /// placed by eye. The lights are real Light 2D objects: select one and use Unity's own Inspector and Scene handles (colour,
    /// intensity, radius, falloff, Use Normal Map). The window adds the stage-specific parts: the stage picker, adding lights
    /// snapped to a tile, and saving the lights into the stage asset (<see cref="StageData.lighting"/>), which the game builds when
    /// the stage starts. It also assigns normal maps to the stage art. Nothing here touches the open scene's saved content.
    /// </summary>
    public sealed class StageMapEditorWindow : EditorWindow
    {
        private const int ManyLightsWarning = 8;
        private static readonly Color GridColor = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color GridEdgeColor = new Color(1f, 0.85f, 0.3f, 0.9f);
        private static readonly Color LabelColor = new Color(1f, 0.95f, 0.6f, 1f);

        [SerializeField] private StageData stage;
        [SerializeField] private bool lightingEnabled;
        [SerializeField] private bool snapToTile = true;
        [SerializeField] private bool showGrid = true;
        [SerializeField] private bool normalMapsOpen = true;

        private StageData[] stages = new StageData[0];
        private string[] stageNames = new string[0];
        private Vector2 scroll;

        [MenuItem("TRASH TD/Stage Map Editor")]
        public static void Open()
        {
            var window = GetWindow<StageMapEditorWindow>("Stage Map Editor");
            window.minSize = new Vector2(360f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshStageList();
            SceneView.duringSceneGui += OnSceneGui;
            Selection.selectionChanged += Repaint;
            EditorApplication.hierarchyChanged += Repaint;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGui;
            Selection.selectionChanged -= Repaint;
            EditorApplication.hierarchyChanged -= Repaint;
        }

        private void RefreshStageList()
        {
            string[] guids = AssetDatabase.FindAssets("t:StageData", new[] { "Assets/Resources/Stages" });
            var found = new List<StageData>();
            foreach (string guid in guids)
            {
                var data = AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null) found.Add(data);
            }

            found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            stages = found.ToArray();
            stageNames = new string[stages.Length];
            for (int i = 0; i < stages.Length; i++)
                stageNames[i] = string.IsNullOrEmpty(stages[i].mapName) ? stages[i].name : $"{stages[i].name}  -  {stages[i].mapName}";
        }

        // ---------------------------------------------------------------------------------------------
        // Window
        // ---------------------------------------------------------------------------------------------

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            DrawStagePicker();
            if (stage != null)
            {
                DrawPreviewButtons();
                if (StageArtPreview.Root == null)
                {
                    EditorGUILayout.HelpBox("Load the preview to see this stage's map in the Scene view and place lights on it. " +
                                            "The preview is not saved in the scene and is removed when Play starts.", MessageType.Info);
                }
                else
                {
                    DrawLighting();
                    DrawNormalMaps();
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawStagePicker()
        {
            EditorGUILayout.Space(4f);
            int index = System.Array.IndexOf(stages, stage);
            EditorGUI.BeginChangeCheck();
            int picked = EditorGUILayout.Popup("Stage", Mathf.Max(index, 0), stageNames);
            if (EditorGUI.EndChangeCheck() && picked >= 0 && picked < stages.Length) SelectStage(stages[picked]);

            EditorGUI.BeginChangeCheck();
            StageData other = (StageData)EditorGUILayout.ObjectField("Other stage asset", stage, typeof(StageData), false);
            if (EditorGUI.EndChangeCheck() && other != stage) SelectStage(other);

            if (stage == null)
                EditorGUILayout.HelpBox("Pick a stage.", MessageType.Info);
        }

        private void SelectStage(StageData next)
        {
            stage = next;
            lightingEnabled = stage != null && stage.lighting != null && stage.lighting.enabled;
            if (StageArtPreview.Root != null) StageArtPreview.Clear();
        }

        private void DrawPreviewButtons()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(StageArtPreview.Root == null ? "Load Preview" : "Rebuild Preview")) LoadPreview();
            using (new EditorGUI.DisabledScope(StageArtPreview.Root == null))
            {
                if (GUILayout.Button("Clear Preview")) StageArtPreview.Clear();
            }
            if (GUILayout.Button("Refresh Stage List", GUILayout.Width(130f))) RefreshStageList();
            EditorGUILayout.EndHorizontal();
            showGrid = EditorGUILayout.ToggleLeft("Draw the tile grid in the Scene view", showGrid);
        }

        private void LoadPreview()
        {
            lightingEnabled = stage.lighting != null && stage.lighting.enabled;
            GameObject root = StageArtPreview.Build(stage);
            if (root != null) FrameInSceneView(root);
        }

        private void FrameInSceneView(GameObject root)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null) return;

            var bounds = new Bounds(root.transform.position, Vector3.zero);
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                bounds.Encapsulate(renderer.bounds);
            view.in2DMode = true;
            view.Frame(bounds, false);
        }

        private void DrawLighting()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Lighting", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Select a light in the list (or in the Hierarchy) and edit it with Unity's Inspector and Scene handles. " +
                                    "Turn on Scene Lighting in the Scene view's overlay to see the lights. Nothing is stored in the stage until you press Save.",
                MessageType.None);

            lightingEnabled = EditorGUILayout.ToggleLeft(
                new GUIContent("Use lights on this stage", "Off: the stage is drawn without any lights, exactly as before."), lightingEnabled);

            DrawGlobalLight();

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Point Light")) AddPointLightAtView();
            snapToTile = EditorGUILayout.ToggleLeft("Snap to tile centre", snapToTile, GUILayout.Width(150f));
            EditorGUILayout.EndHorizontal();

            List<Light2D> points = StageArtPreview.GetPointLights();
            if (points.Count == 0)
                EditorGUILayout.LabelField("No point lights yet.", EditorStyles.miniLabel);
            for (int i = 0; i < points.Count; i++) DrawPointLightRow(points[i]);

            if (points.Count > ManyLightsWarning)
                EditorGUILayout.HelpBox($"{points.Count} point lights: each one adds lighting cost, which a phone feels most. Keep it to a few, " +
                                        "or check the frame rate on a device.", MessageType.Warning);

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Save Lights To Stage"))
            {
                StageArtPreview.SaveTo(stage, lightingEnabled);
                ShowNotification(new GUIContent($"Saved {points.Count} lights to {stage.name}"));
            }
            if (GUILayout.Button("Reload Lights From Stage"))
            {
                lightingEnabled = stage.lighting != null && stage.lighting.enabled;
                StageArtPreview.ReloadLights(stage);
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawGlobalLight()
        {
            Light2D global = StageArtPreview.GetGlobalLight();
            if (global == null)
            {
                EditorGUILayout.HelpBox("The preview has no Global Light 2D. Rebuild the preview.", MessageType.Warning);
                return;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Global light", GUILayout.Width(80f));
            EditorGUI.BeginChangeCheck();
            Color color = EditorGUILayout.ColorField(GUIContent.none, global.color, true, false, false, GUILayout.Width(60f));
            float intensity = EditorGUILayout.Slider(global.intensity, 0f, 2f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(global, "Edit global light");
                global.color = color;
                global.intensity = intensity;
            }
            if (GUILayout.Button("Select", GUILayout.Width(55f))) Selection.activeGameObject = global.gameObject;
            EditorGUILayout.EndHorizontal();
        }

        private void DrawPointLightRow(Light2D light)
        {
            Vector2 tile = StageArtPreview.WorldToTile(light.transform.position);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(light.name, EditorStyles.label)) Selection.activeGameObject = light.gameObject;
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"({tile.x:0.0}, {tile.y:0.0})", EditorStyles.miniLabel, GUILayout.Width(80f));
            if (StageLightBuilder.UsesNormalMap(light)) EditorGUILayout.LabelField("normal map", EditorStyles.miniLabel, GUILayout.Width(65f));
            if (GUILayout.Button("Select", GUILayout.Width(55f))) Selection.activeGameObject = light.gameObject;
            if (GUILayout.Button("Snap", GUILayout.Width(45f))) StageArtPreview.SnapLightToTile(light);
            if (GUILayout.Button("Delete", GUILayout.Width(55f)))
            {
                Undo.DestroyObjectImmediate(light.gameObject);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void AddPointLightAtView()
        {
            Vector2 tile;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null) tile = StageArtPreview.WorldToTile(view.pivot);
            else tile = new Vector2(stage.gridWidth * 0.5f, stage.gridHeight * 0.5f);

            Light2D light = StageArtPreview.AddPointLight(tile, snapToTile);
            if (light != null) Selection.activeGameObject = light.gameObject;
        }

        // ---------------------------------------------------------------------------------------------
        // Normal maps
        // ---------------------------------------------------------------------------------------------

        private void DrawNormalMaps()
        {
            EditorGUILayout.Space(8f);
            normalMapsOpen = EditorGUILayout.Foldout(normalMapsOpen, "Normal maps (stage art)", true);
            if (!normalMapsOpen) return;

            EditorGUILayout.HelpBox("A normal map belongs to a sprite sheet: same size and layout, imported with sRGB off. " +
                                    "It only shows where a light has 'Use Normal Map' on (the list above marks those). Each assignment reimports the sheet.",
                MessageType.None);
            if (!StageLightBuilder.NormalMapsSupported)
                EditorGUILayout.HelpBox("This Unity version's Light 2D no longer exposes the normal map setting to code: tick 'Use Normal Map' on each light by hand.",
                    MessageType.Warning);

            foreach (StageArtLayer layer in StageArtLayout.GetLayers(stage, Vector3.zero, 1f, false))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(layer.Name, GUILayout.Width(150f));
                if (!StageNormalMaps.CanAssign(layer.Sprite))
                {
                    EditorGUILayout.LabelField("(not an imported sprite)", EditorStyles.miniLabel);
                    EditorGUILayout.EndHorizontal();
                    continue;
                }

                Texture2D current = StageNormalMaps.Get(layer.Sprite);
                EditorGUI.BeginChangeCheck();
                var chosen = (Texture2D)EditorGUILayout.ObjectField(current, typeof(Texture2D), false);
                bool changed = EditorGUI.EndChangeCheck();
                EditorGUILayout.EndHorizontal();

                if (changed && chosen != current)
                {
                    StageNormalMaps.Set(layer.Sprite, chosen);
                    GUIUtility.ExitGUI();
                }

                foreach (string problem in StageNormalMaps.Check(layer.Sprite, current))
                    EditorGUILayout.HelpBox(problem, MessageType.Warning);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Scene view
        // ---------------------------------------------------------------------------------------------

        private void OnSceneGui(SceneView view)
        {
            if (stage == null || StageArtPreview.Root == null) return;

            StageArtPreview.GetGridFrame(out Vector3 bottomLeft, out float cell);
            if (showGrid)
            {
                float width = stage.gridWidth * cell;
                float height = stage.gridHeight * cell;
                Handles.color = GridColor;
                for (int x = 1; x < stage.gridWidth; x++)
                    Handles.DrawLine(bottomLeft + new Vector3(x * cell, 0f, 0f), bottomLeft + new Vector3(x * cell, height, 0f));
                for (int y = 1; y < stage.gridHeight; y++)
                    Handles.DrawLine(bottomLeft + new Vector3(0f, y * cell, 0f), bottomLeft + new Vector3(width, y * cell, 0f));

                Handles.color = GridEdgeColor;
                Handles.DrawLine(bottomLeft, bottomLeft + new Vector3(width, 0f, 0f));
                Handles.DrawLine(bottomLeft + new Vector3(width, 0f, 0f), bottomLeft + new Vector3(width, height, 0f));
                Handles.DrawLine(bottomLeft + new Vector3(width, height, 0f), bottomLeft + new Vector3(0f, height, 0f));
                Handles.DrawLine(bottomLeft + new Vector3(0f, height, 0f), bottomLeft);
            }

            var labelStyle = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = LabelColor } };
            foreach (Light2D light in StageArtPreview.GetPointLights())
            {
                Vector2 tile = StageArtPreview.WorldToTile(light.transform.position);
                Handles.Label(light.transform.position + new Vector3(0.1f, 0.1f, 0f) * cell,
                    $"{light.name} ({tile.x:0.0}, {tile.y:0.0})", labelStyle);
            }
        }
    }
}
