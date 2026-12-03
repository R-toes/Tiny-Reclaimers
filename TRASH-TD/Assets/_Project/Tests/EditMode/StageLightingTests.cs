using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using TrashTD.Core.GameLoop;
using TrashTD.Core.Grid;
using TrashTD.Data;
using TrashTD.Editor;
using TrashTD.Systems;

namespace TrashTD.Tests
{
    /// <summary>
    /// A stage's lights (StageData.lighting): off by default so a stage looks as before, built into real Light 2D objects when
    /// switched on, read back from them by the Stage Map Editor, and drawn on the same map the game draws (StageArtLayout).
    /// </summary>
    public class StageLightingTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            StageArtPreview.Clear();
            foreach (Object obj in created)
                if (obj != null) Object.DestroyImmediate(obj);
            created.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            created.Add(obj);
            return obj;
        }

        private Sprite MakeSprite(int width, int height, float pixelsPerUnit = 32f, Vector2? pivot = null)
        {
            var texture = Track(new Texture2D(width, height, TextureFormat.RGBA32, false));
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot ?? Vector2.zero, pixelsPerUnit);
            return Track(sprite);
        }

        private StageData MakeStage(bool lighting, params StagePointLight[] points)
        {
            var stage = Track(ScriptableObject.CreateInstance<StageData>());
            stage.gridWidth = 6;
            stage.gridHeight = 4;
            stage.tileLayout = new TileType[stage.gridWidth * stage.gridHeight];
            stage.lighting = new StageLighting
            {
                enabled = lighting,
                globalColor = new Color(0.4f, 0.5f, 0.9f, 1f),
                globalIntensity = 0.35f,
                pointLights = points
            };
            return stage;
        }

        private static StagePointLight Point(float x, float y, string label = "Lamp") => new StagePointLight
        {
            label = label,
            tilePosition = new Vector2(x, y),
            color = new Color(1f, 0.7f, 0.2f, 1f),
            intensity = 1.5f,
            innerRadiusTiles = 0.5f,
            outerRadiusTiles = 2.5f,
            falloff = 0.8f,
            useNormalMap = true
        };

        // ---------------------------------------------------------------------------------------------
        // The data
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void ANewStage_HasLightingSwitchedOff()
        {
            var stage = Track(ScriptableObject.CreateInstance<StageData>());

            Assert.IsNotNull(stage.lighting);
            Assert.IsFalse(stage.lighting.enabled);
            Assert.IsFalse(stage.lighting.HasPointLights);
        }

        [Test]
        public void ALightingBlockWithNothingSwitchedOn_BuildsNoLightAtAll()
        {
            StageData stage = MakeStage(false, Point(1f, 1f));

            Assert.IsNull(StageLightBuilder.Build(stage, null, Vector3.zero, 1f));
            Assert.IsNull(StageLightBuilder.Build(null, null, Vector3.zero, 1f));
        }

        // ---------------------------------------------------------------------------------------------
        // Building the lights
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void AnEnabledStage_GetsAGlobalLightAndOnePointLightPerEntry()
        {
            StageData stage = MakeStage(true, Point(1.5f, 2.5f, "Reactor"), Point(4.5f, 0.5f, ""));
            var parent = Track(new GameObject("Parent"));

            GameObject root = StageLightBuilder.Build(stage, parent.transform, Vector3.zero, 1f);

            Assert.IsNotNull(root);
            Assert.AreEqual(StageLightBuilder.RootName, root.name);
            Assert.AreSame(parent.transform, root.transform.parent);

            Light2D[] lights = root.GetComponentsInChildren<Light2D>();
            Assert.AreEqual(3, lights.Length);
            Assert.AreEqual(1, System.Array.FindAll(lights, l => l.lightType == Light2D.LightType.Global).Length);
            Assert.AreEqual(2, System.Array.FindAll(lights, l => l.lightType == Light2D.LightType.Point).Length);
            Assert.IsNotNull(root.transform.Find("Reactor"), "a labelled light keeps its label");
            Assert.IsNotNull(root.transform.Find("Point Light 2"), "an unlabelled light is numbered");
        }

        [Test]
        public void TheGlobalLight_TakesTheStagesColourAndIntensity()
        {
            StageData stage = MakeStage(true);
            GameObject root = StageLightBuilder.Build(stage, null, Vector3.zero, 1f);

            Light2D global = root.transform.Find(StageLightBuilder.GlobalLightName).GetComponent<Light2D>();

            Assert.AreEqual(Light2D.LightType.Global, global.lightType);
            Assert.AreEqual(stage.lighting.globalColor, global.color);
            Assert.AreEqual(0.35f, global.intensity, 0.0001f);
        }

        [TestCase(1f)]
        [TestCase(0.5f)]
        public void APointLight_IsPlacedAndSizedInTilesFromTheGridCorner(float cellSize)
        {
            StageData stage = MakeStage(true, Point(1.5f, 2.5f));
            var origin = new Vector3(-3f, 2f, 0f);

            GameObject root = StageLightBuilder.Build(stage, null, origin, cellSize);
            Light2D light = root.GetComponentsInChildren<Light2D>()[1];

            Assert.AreEqual(Light2D.LightType.Point, light.lightType);
            Assert.AreEqual(origin.x + 1.5f * cellSize, light.transform.position.x, 0.0001f);
            Assert.AreEqual(origin.y + 2.5f * cellSize, light.transform.position.y, 0.0001f);
            Assert.AreEqual(2.5f * cellSize, light.pointLightOuterRadius, 0.0001f);
            Assert.AreEqual(0.5f * cellSize, light.pointLightInnerRadius, 0.0001f);
            Assert.AreEqual(1.5f, light.intensity, 0.0001f);
            Assert.AreEqual(0.8f, light.falloffIntensity, 0.0001f);
            Assert.AreEqual(new Color(1f, 0.7f, 0.2f, 1f), light.color);
            Assert.AreEqual(360f, light.pointLightOuterAngle, "a round light, not a cone");
            Assert.IsFalse(light.shadowsEnabled, "shadows are expensive and unused");
        }

        [Test]
        public void TheInnerRadius_CanNotBeBiggerThanTheOuterOne()
        {
            StagePointLight point = Point(1f, 1f);
            point.innerRadiusTiles = 9f;
            point.outerRadiusTiles = 2f;
            StageData stage = MakeStage(true, point);

            Light2D light = StageLightBuilder.Build(stage, null, Vector3.zero, 1f).GetComponentsInChildren<Light2D>()[1];

            Assert.AreEqual(2f, light.pointLightOuterRadius, 0.0001f);
            Assert.AreEqual(2f, light.pointLightInnerRadius, 0.0001f);
        }

        [Test]
        public void NormalMaps_AreSwitchedOnPerLight()
        {
            Assert.IsTrue(StageLightBuilder.NormalMapsSupported,
                "Light 2D no longer has m_NormalMapQuality: StageLightBuilder.SetNormalMap needs a new way in");

            StagePointLight withNormals = Point(1f, 1f, "On");
            StagePointLight without = Point(2f, 1f, "Off");
            without.useNormalMap = false;
            StageData stage = MakeStage(true, withNormals, without);

            GameObject root = StageLightBuilder.Build(stage, null, Vector3.zero, 1f);

            Assert.IsTrue(StageLightBuilder.UsesNormalMap(root.transform.Find("On").GetComponent<Light2D>()));
            Assert.IsFalse(StageLightBuilder.UsesNormalMap(root.transform.Find("Off").GetComponent<Light2D>()));
        }

        [TestCase(1f)]
        [TestCase(0.5f)]
        public void CapturingTheLights_GivesBackWhatWasBuilt(float cellSize)
        {
            StageData stage = MakeStage(true, Point(1.5f, 2.5f, "Reactor"));
            var origin = new Vector3(4f, -1f, 0f);
            GameObject root = StageLightBuilder.Build(stage, null, origin, cellSize);

            var captured = new StageLighting();
            StageLightBuilder.CaptureGlobal(root.transform.Find(StageLightBuilder.GlobalLightName).GetComponent<Light2D>(), captured);
            StagePointLight point = StageLightBuilder.CapturePoint(root.transform.Find("Reactor").GetComponent<Light2D>(), origin, cellSize);

            Assert.AreEqual(0.35f, captured.globalIntensity, 0.0001f);
            Assert.AreEqual(stage.lighting.globalColor, captured.globalColor);
            Assert.AreEqual("Reactor", point.label);
            Assert.AreEqual(1.5f, point.tilePosition.x, 0.001f);
            Assert.AreEqual(2.5f, point.tilePosition.y, 0.001f);
            Assert.AreEqual(2.5f, point.outerRadiusTiles, 0.001f);
            Assert.AreEqual(0.5f, point.innerRadiusTiles, 0.001f);
            Assert.AreEqual(1.5f, point.intensity, 0.0001f);
            Assert.AreEqual(0.8f, point.falloff, 0.0001f);
            Assert.IsTrue(point.useNormalMap);
        }

        // ---------------------------------------------------------------------------------------------
        // The map artwork both the game and the preview draw
        // ---------------------------------------------------------------------------------------------

        private StageData MakeArtStage()
        {
            StageData stage = MakeStage(true, Point(2.5f, 1.5f));
            stage.mapVisualSprite = MakeSprite(192, 128);
            stage.backgroundVisualSprite = MakeSprite(256, 160);
            stage.boundsVisualSprite = MakeSprite(320, 224);
            stage.upperBackgroundVisualSprites = new[] { MakeSprite(192, 128), null, MakeSprite(64, 64) };
            stage.midgroundVisualSprites = new[] { MakeSprite(32, 32) };
            stage.foregroundVisualSprite = MakeSprite(192, 128);
            stage.visualTileOffset = new Vector2(1f, 0.5f);
            stage.boundsTileOffset = new Vector2(-3f, -2f);
            stage.backgroundTileOffset = new Vector2(-1f, 0f);
            return stage;
        }

        [Test]
        public void TheArtLayers_AreInTheOrderTheGameCreatesThem_AndSkipEmptySprites()
        {
            StageData stage = MakeArtStage();

            List<StageArtLayer> layers = StageArtLayout.GetLayers(stage, Vector3.zero, 1f, false);

            var names = new List<string>();
            foreach (StageArtLayer layer in layers) names.Add(layer.Name);
            CollectionAssert.AreEqual(new[]
            {
                "BoundsArtwork", "BackgroundArtwork", "MapArtwork", "UpperBackgroundArtwork_0", "UpperBackgroundArtwork_2",
                "MidgroundArtwork_0", "ForegroundArtwork"
            }, names);
        }

        [Test]
        public void TheArtLayers_UseTheStagesOffsetsAndSorting()
        {
            StageData stage = MakeArtStage();
            var corner = new Vector3(10f, 20f, 0f);
            const float cell = 0.5f;

            List<StageArtLayer> layers = StageArtLayout.GetLayers(stage, corner, cell, true);

            StageArtLayer bounds = layers[0], background = layers[1], map = layers[2], upper = layers[3], mid = layers[5], fore = layers[6];
            Assert.AreEqual(corner + new Vector3(-3f * cell, -2f * cell, 0f), bounds.TargetBottomLeft);
            Assert.AreEqual(-1, bounds.SortingOrder);
            Assert.AreEqual(corner + new Vector3(1f * cell, 0.5f * cell, 0f) + new Vector3(-1f * cell, 0f, 0f), background.TargetBottomLeft);
            Assert.IsTrue(background.AlignToSourceRect);
            Assert.IsTrue(background.AnimateAsSpriteSheet, "the animation flag is passed through");
            Assert.AreEqual(corner + new Vector3(1f * cell, 0.5f * cell, 0f), map.TargetBottomLeft);
            Assert.AreEqual(1, map.SortingOrder);
            Assert.IsTrue(upper.AlignToSourceRect);
            Assert.AreEqual(2, upper.SortingOrder);
            Assert.AreEqual(GridSorting.GroundLayerId, map.SortingLayerId);
            Assert.AreEqual(GridSpriteSorter.AirBandStart / 2, mid.SortingOrder);
            Assert.AreEqual(GridSorting.UnitsLayerId, mid.SortingLayerId);
            Assert.AreEqual(20000, fore.SortingOrder);
            Assert.AreEqual(GridSorting.DefaultLayerId, fore.SortingLayerId);
        }

        [Test]
        public void BoundsThatReplaceTheMap_TakeItsPlaceAndDropTheMapLayer()
        {
            StageData stage = MakeArtStage();
            stage.boundsReplacesMapArtwork = true;

            List<StageArtLayer> layers = StageArtLayout.GetLayers(stage, Vector3.zero, 1f, false);

            Assert.IsFalse(layers.Exists(l => l.Kind == StageArtLayerKind.Map));
            Assert.AreEqual(1, layers.Find(l => l.Kind == StageArtLayerKind.Bounds).SortingOrder);
        }

        [Test]
        public void Placing_ScalesOneArtTileToOneCell_AndPutsTheCornerOnTheTarget()
        {
            StageData stage = Track(ScriptableObject.CreateInstance<StageData>());
            Sprite sprite = MakeSprite(96, 64, 32f, new Vector2(0.5f, 0.5f));
            var art = Track(new GameObject("Art"));

            StageArtLayout.Place(art.transform, sprite, stage, 0.5f, new Vector3(2f, 3f, 0f), false);

            Assert.AreEqual(0.5f, art.transform.localScale.x, 0.0001f);
            Vector3 bottomLeft = new Vector3(art.transform.position.x + sprite.bounds.min.x * 0.5f, art.transform.position.y + sprite.bounds.min.y * 0.5f, 0f);
            Assert.AreEqual(2f, bottomLeft.x, 0.0001f);
            Assert.AreEqual(3f, bottomLeft.y, 0.0001f);
        }

        // The preview is meant to be the map as the game draws it: compare it with the game's own drawing
        [Test]
        public void ThePreview_DrawsTheSameMapAsTheGame()
        {
            StageData stage = MakeArtStage();
            var gameObject = Track(new GameObject("Bootstrapper"));
            var bootstrapper = gameObject.AddComponent<StageBootstrapper>();
            bootstrapper.gridManager = gameObject.AddComponent<GridManager>();
            bootstrapper.stageData = stage;
            bootstrapper.gridManager.InitializeFromStageData(stage);

            typeof(StageBootstrapper).GetMethod("SpawnVisualGridTiles", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bootstrapper, null);
            typeof(StageBootstrapper).GetMethod("SpawnStageLights", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bootstrapper, null);
            Transform game = gameObject.transform.Find("VisualGrid");
            Assert.IsNotNull(game);

            GameObject preview = StageArtPreview.Build(stage);
            Assert.IsNotNull(preview);
            Transform artwork = preview.transform.Find(StageArtPreview.ArtworkName);

            int compared = 0;
            foreach (StageArtLayer layer in StageArtLayout.GetLayers(stage, Vector3.zero, 1f, false))
            {
                Transform inGame = game.Find(layer.Name);
                Transform inPreview = artwork.Find(layer.Name);
                Assert.IsNotNull(inGame, "game: " + layer.Name);
                Assert.IsNotNull(inPreview, "preview: " + layer.Name);
                Assert.AreEqual(inGame.position.x, inPreview.position.x, 0.0001f, layer.Name + " x");
                Assert.AreEqual(inGame.position.y, inPreview.position.y, 0.0001f, layer.Name + " y");
                Assert.AreEqual(inGame.localScale.x, inPreview.localScale.x, 0.0001f, layer.Name + " scale");
                SpriteRenderer a = inGame.GetComponent<SpriteRenderer>(), b = inPreview.GetComponent<SpriteRenderer>();
                Assert.AreEqual(a.sortingLayerID, b.sortingLayerID, layer.Name + " sorting layer");
                Assert.AreEqual(a.sortingOrder, b.sortingOrder, layer.Name + " sorting order");
                compared++;
            }
            Assert.AreEqual(7, compared);

            // and the lights end up in the same places
            Transform gameLights = gameObject.transform.Find(StageLightBuilder.RootName);
            Assert.IsNotNull(gameLights, "the game builds the stage's lights");
            Transform previewLights = preview.transform.Find(StageLightBuilder.RootName);
            Assert.AreEqual(gameLights.childCount, previewLights.childCount);
            Assert.AreEqual(gameLights.GetChild(1).position, previewLights.GetChild(1).position);
        }

        [Test]
        public void TheGame_BuildsNoLightsForAStageThatHasThemSwitchedOff()
        {
            StageData stage = MakeArtStage();
            stage.lighting.enabled = false;
            var gameObject = Track(new GameObject("Bootstrapper"));
            var bootstrapper = gameObject.AddComponent<StageBootstrapper>();
            bootstrapper.gridManager = gameObject.AddComponent<GridManager>();
            bootstrapper.stageData = stage;

            typeof(StageBootstrapper).GetMethod("SpawnStageLights", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bootstrapper, null);

            Assert.IsNull(bootstrapper.StageLights);
            Assert.IsNull(gameObject.transform.Find(StageLightBuilder.RootName));
            Assert.AreEqual(0, gameObject.GetComponentsInChildren<Light2D>().Length);
        }

        // ---------------------------------------------------------------------------------------------
        // The Stage Map Editor's preview
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void ThePreview_ShowsTheLightsOfAStageThatHasNotSwitchedThemOnYet()
        {
            StageData stage = MakeArtStage();
            stage.lighting.enabled = false;

            GameObject preview = StageArtPreview.Build(stage);

            Assert.IsNotNull(StageArtPreview.GetGlobalLight());
            Assert.AreEqual(1, StageArtPreview.GetPointLights().Count);
            Assert.AreEqual(HideFlags.DontSave, preview.hideFlags & HideFlags.DontSave, "it is never saved into the scene");
        }

        [Test]
        public void ThePreview_IsReplacedByTheNextOne_AndClearRemovesIt()
        {
            StageData stage = MakeArtStage();

            StageArtPreview.Build(stage);
            StageArtPreview.Build(stage);
            Assert.AreEqual(1, CountNamed(StageArtPreview.RootName));

            StageArtPreview.Clear();
            Assert.IsNull(StageArtPreview.Root);
            Assert.AreEqual(0, CountNamed(StageArtPreview.RootName));
        }

        private static int CountNamed(string name)
        {
            int count = 0;
            // FindObjectsByType skips hidden / DontSave objects, which is what the preview is made of.
            foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go.name == name && go.scene.IsValid()) count++;
            return count;
        }

        [Test]
        public void AddingALight_SnapsItToTheMiddleOfATile_AndItIsSavedWithTheStage()
        {
            StageData stage = MakeArtStage();
            StageArtPreview.Build(stage);

            Light2D added = StageArtPreview.AddPointLight(new Vector2(3.2f, 1.9f), snapToTile: true);
            Assert.IsNotNull(added);
            Vector2 tile = StageArtPreview.WorldToTile(added.transform.position);
            Assert.AreEqual(3.5f, tile.x, 0.001f);
            Assert.AreEqual(1.5f, tile.y, 0.001f);
            Assert.AreEqual(2, StageArtPreview.GetPointLights().Count);

            StageArtPreview.GetGlobalLight().intensity = 0.2f;
            StageArtPreview.SaveTo(stage, enabled: true);

            Assert.IsTrue(stage.lighting.enabled);
            Assert.AreEqual(0.2f, stage.lighting.globalIntensity, 0.0001f);
            Assert.AreEqual(2, stage.lighting.pointLights.Length);
            Assert.AreEqual(3.5f, stage.lighting.pointLights[1].tilePosition.x, 0.001f);
            Assert.AreEqual(StagePointLight.DefaultOuterRadiusTiles, stage.lighting.pointLights[1].outerRadiusTiles, 0.001f);
        }

        [Test]
        public void ReloadingTheLights_PutsBackWhatTheStageHolds()
        {
            StageData stage = MakeArtStage();
            StageArtPreview.Build(stage);
            StageArtPreview.AddPointLight(new Vector2(1f, 1f), snapToTile: false);
            Assert.AreEqual(2, StageArtPreview.GetPointLights().Count);

            StageArtPreview.ReloadLights(stage);

            Assert.AreEqual(1, StageArtPreview.GetPointLights().Count);
            Assert.AreEqual(0.35f, StageArtPreview.GetGlobalLight().intensity, 0.0001f);
        }

        [Test]
        public void SnappingALight_MovesItToTheMiddleOfItsTile()
        {
            StageData stage = MakeArtStage();
            StageArtPreview.Build(stage);
            Light2D light = StageArtPreview.AddPointLight(new Vector2(2f, 2f), snapToTile: false);
            StageArtPreview.GetGridFrame(out Vector3 bottomLeft, out float cell);
            light.transform.position = bottomLeft + new Vector3(4.9f * cell, 0.1f * cell, 0f);

            StageArtPreview.SnapLightToTile(light);

            Vector2 tile = StageArtPreview.WorldToTile(light.transform.position);
            Assert.AreEqual(4.5f, tile.x, 0.001f);
            Assert.AreEqual(0.5f, tile.y, 0.001f);
        }
    }
}
