using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using TrashTD.Core.GameLoop;
using TrashTD.Data;

namespace TrashTD.Tests
{
    /// <summary>
    /// StageArtLayout.GetPicture, the stage as a still picture for the Intel's site files: the area the gameplay camera can
    /// show, where each layer goes in art pixels, the game's draw order, the border darkening and Stage 3's animated sheet.
    /// </summary>
    public class StageArtPictureTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object obj in created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            created.Clear();
        }

        [Test]
        public void AStageWithoutArtwork_HasNoPicture()
        {
            StageData stage = MakeStage(4, 2, StageEnvironment.None);
            Assert.IsNull(StageArtLayout.GetPicture(stage));
            Assert.IsNull(StageArtLayout.GetPicture(null));
        }

        [Test]
        public void ThePicture_CoversTheMapArt_WhenThereIsNoBoundsArt()
        {
            StageData stage = MakeStage(4, 2, StageEnvironment.None);
            stage.mapVisualSprite = MakeSprite(128, 96);
            stage.visualTileOffset = new Vector2(0f, -1f);

            StagePicture picture = StageArtLayout.GetPicture(stage);

            Assert.AreEqual(new Vector2(128f, 96f), picture.PixelSize);
            Assert.AreEqual(1, picture.Layers.Count);
            Assert.AreEqual(new Rect(0f, 0f, 128f, 96f), picture.Layers[0].PixelRect);
        }

        [Test]
        public void BoundsArt_WidensThePicture_AndTheMapSitsInsideIt()
        {
            StageData stage = MakeStage(4, 2, StageEnvironment.None);
            stage.mapVisualSprite = MakeSprite(128, 96);
            stage.visualTileOffset = new Vector2(0f, -1f);
            stage.boundsVisualSprite = MakeSprite(192, 160);
            stage.boundsTileOffset = new Vector2(-1f, -2f);
            stage.foregroundVisualSprite = MakeSprite(128, 96);

            StagePicture picture = StageArtLayout.GetPicture(stage);

            Assert.AreEqual(new Vector2(192f, 160f), picture.PixelSize);
            CollectionAssert.AreEqual(
                new[] { StageArtLayerKind.Bounds, StageArtLayerKind.Map, StageArtLayerKind.Foreground },
                picture.Layers.ConvertAll(l => l.Kind));
            Assert.AreEqual(new Rect(0f, 0f, 192f, 160f), picture.Layers[0].PixelRect);
            Assert.AreEqual(new Rect(32f, 32f, 128f, 96f), picture.Layers[1].PixelRect, "one tile right and up from the bounds' corner");
            Assert.IsFalse(picture.Layers.Exists(l => l.IsBorderDarkening), "only stages with scenery hazards darken their borders");
        }

        [Test]
        public void ScenerySurroundedStages_DarkenTheBorder_AboveTheGround_BelowTheForeground()
        {
            StageData stage = MakeStage(4, 2, StageEnvironment.FallingItems);
            stage.mapVisualSprite = MakeSprite(128, 64);
            stage.boundsVisualSprite = MakeSprite(192, 128);
            stage.boundsTileOffset = new Vector2(-1f, -1f);
            stage.midgroundVisualSprites = new[] { MakeSprite(128, 64) };
            stage.foregroundVisualSprite = MakeSprite(128, 64);

            StagePicture picture = StageArtLayout.GetPicture(stage);

            int darkening = picture.Layers.FindIndex(l => l.IsBorderDarkening);
            Assert.AreEqual(2, darkening, "after the bounds and the map");
            Assert.AreEqual(StageArtLayerKind.Midground, picture.Layers[3].Kind);
            Assert.AreEqual(StageArtLayerKind.Foreground, picture.Layers[4].Kind);
            Assert.AreEqual(new Rect(0f, 0f, 192f, 128f), picture.Layers[darkening].PixelRect, "the darkening covers the bounds art");
        }

        [Test]
        public void ProjectStages_EveryRealStageHasAPicture_InsideItsOwnArea()
        {
            foreach (StageData stage in Resources.LoadAll<StageData>("Stages"))
            {
                if (!LoreCatalog.IsSite(stage)) continue;
                StagePicture picture = StageArtLayout.GetPicture(stage);
                Assert.IsNotNull(picture, stage.stageId + " has artwork");
                Assert.Greater(picture.PixelSize.x, 0f);
                Assert.Greater(picture.PixelSize.y, 0f);
                foreach (StagePictureLayer layer in picture.Layers)
                {
                    if (layer.Kind == StageArtLayerKind.Foreground || layer.Kind == StageArtLayerKind.Midground) continue; // may overhang; masked
                    Assert.GreaterOrEqual(layer.PixelRect.xMin, -0.01f, stage.stageId + " " + layer.Kind);
                    Assert.GreaterOrEqual(layer.PixelRect.yMin, -0.01f, stage.stageId + " " + layer.Kind);
                    Assert.LessOrEqual(layer.PixelRect.xMax, picture.PixelSize.x + 0.01f, stage.stageId + " " + layer.Kind);
                    Assert.LessOrEqual(layer.PixelRect.yMax, picture.PixelSize.y + 0.01f, stage.stageId + " " + layer.Kind);
                }
            }
        }

        [Test]
        public void Stage3_PlaysItsBackgroundSheet_AndItsBoundsArtTakesTheMapsPlace()
        {
            StageData stage = Resources.Load<StageData>("Stages/STAGE_03");
            Assume.That(stage != null && stage.backgroundVisualSprite != null && stage.boundsReplacesMapArtwork);

            StagePicture picture = StageArtLayout.GetPicture(stage);

            StagePictureLayer background = picture.Layers.Find(l => l.Kind == StageArtLayerKind.Background);
            Assert.AreEqual(stage.backgroundFrameSize, background.FrameSize);
            Assert.AreEqual((Vector2)stage.backgroundFrameSize, background.PixelRect.size);
            Assert.IsFalse(picture.Layers.Exists(l => l.Kind == StageArtLayerKind.Map));
            Assert.Greater(picture.Layers.FindIndex(l => l.Kind == StageArtLayerKind.Bounds),
                picture.Layers.FindIndex(l => l.Kind == StageArtLayerKind.Background), "the ground is drawn over the waterfalls");
        }

        private StageData MakeStage(int width, int height, StageEnvironment environment)
        {
            StageData stage = Track(ScriptableObject.CreateInstance<StageData>());
            stage.gridWidth = width;
            stage.gridHeight = height;
            stage.environment = environment;
            stage.visualTilePixelSize = 32;
            return stage;
        }

        private Sprite MakeSprite(int width, int height)
        {
            Texture2D texture = Track(new Texture2D(width, height));
            return Track(Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.zero, 100f));
        }

        private T Track<T>(T obj) where T : Object
        {
            created.Add(obj);
            return obj;
        }
    }
}
