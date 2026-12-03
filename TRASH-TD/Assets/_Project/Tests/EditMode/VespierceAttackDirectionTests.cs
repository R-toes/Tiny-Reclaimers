using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TrashTD.Data;
using TrashTD.Operators;

namespace TrashTD.Tests
{
    /// <summary>
    /// Vespierce's thrust has three drawings with the same 14 frames and timing: the side art (64x32, faces left, mirrored for
    /// right) and the up and down sheets (40x64 and 40x72). These tests pin down that the sheets are sliced and imported the
    /// same way as the other sprite sheets, that the prefab holds all three, that facing picks the drawing, and that the art
    /// lines up (feet on one row, blade reaching furthest on the impact frames) so the wind-up and impact timing carry over.
    /// </summary>
    public class VespierceAttackDirectionTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Operators/Prefab_OP_Vespierce.prefab";
        private const string ArtFolder = "Assets/_Project/Art/Operators/Vespierce/";
        private const string SideSheet = "Vespierce Attack Sheet";
        private const string UpSheet = "Vespierce_Attack_Up_Sheet";
        private const string DownSheet = "Vespierce_Attack_Down_Sheet";

        private GameObject host;
        private VespierceSpriteAnimation prefabAnimation;

        [SetUp]
        public void SetUp()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            prefabAnimation = prefab.GetComponent<VespierceSpriteAnimation>();
            Assert.IsNotNull(prefabAnimation);
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private VespierceSpriteAnimation CreateAnimation(bool withDirectionalSheets)
        {
            host = new GameObject("TestVespierceAnimation");
            host.AddComponent<SpriteRenderer>();
            var animation = host.AddComponent<VespierceSpriteAnimation>();
            animation.Configure(prefabAnimation.Frames, prefabAnimation.AttackFrames);
            if (withDirectionalSheets)
                animation.ConfigureDirectionalAttacks(prefabAnimation.AttackUpFrames, prefabAnimation.AttackDownFrames);
            TestUtility.CallAwake(animation);
            return animation;
        }

        // ---------------------------------------------------------------------------------------------
        // The art and the prefab
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Prefab_HoldsAFullSetOfFramesForEveryDirection()
        {
            Assert.AreEqual(VespierceSpriteAnimation.AttackFrameCount, prefabAnimation.AttackFrames.Length);
            Assert.AreEqual(VespierceSpriteAnimation.AttackFrameCount, prefabAnimation.AttackUpFrames.Length);
            Assert.AreEqual(VespierceSpriteAnimation.AttackFrameCount, prefabAnimation.AttackDownFrames.Length);
        }

        [Test]
        public void UpAndDownFrames_AreFixedCellsWithTheirPivotOnHisBodyCentre()
        {
            // His body is 16 px above its feet in every animation (the side thrust pivots at 45, 16 of 64x32). In the taller
            // cells his feet sit on the bottom row of the up sheet and 24 px up on the down sheet, so the pivots are 16 and 40.
            AssertFrames(prefabAnimation.AttackUpFrames, UpSheet, new Vector2(40f, 64f), new Vector2(20f, 16f));
            AssertFrames(prefabAnimation.AttackDownFrames, DownSheet, new Vector2(40f, 72f), new Vector2(20f, 40f));
            AssertFrames(prefabAnimation.AttackFrames, SideSheet, new Vector2(64f, 32f), new Vector2(45f, 16f));
        }

        private static void AssertFrames(Sprite[] frames, string sheetName, Vector2 cell, Vector2 pivot)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                Sprite frame = frames[i];
                Assert.IsNotNull(frame, $"{sheetName} frame {i}");
                Assert.AreEqual($"{sheetName}_{i}", frame.name);
                Assert.AreEqual(cell.x, frame.rect.width, $"{sheetName} frame {i} width");
                Assert.AreEqual(cell.y, frame.rect.height, $"{sheetName} frame {i} height");
                Assert.AreEqual(i * cell.x, frame.rect.x, $"{sheetName} frame {i} x");
                Assert.AreEqual(0f, frame.rect.y, $"{sheetName} frame {i} y");
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(pivot.x, frame.pivot.x, 0.01f, $"{sheetName} frame {i} pivot x");
                Assert.AreEqual(pivot.y, frame.pivot.y, 0.01f, $"{sheetName} frame {i} pivot y");
            }
        }

        [TestCase(SideSheet)]
        [TestCase(UpSheet)]
        [TestCase(DownSheet)]
        public void AttackSheets_ShareTheOtherSheetsImportSettings(string sheet)
        {
            TextureImporter importer = AssetImporter.GetAtPath(ArtFolder + sheet + ".png") as TextureImporter;
            Assert.IsNotNull(importer, sheet);
            Assert.AreEqual(32, importer.spritePixelsPerUnit);
            Assert.AreEqual(FilterMode.Point, importer.filterMode);
            Assert.AreEqual(SpriteImportMode.Multiple, importer.spriteImportMode);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.IsFalse(importer.mipmapEnabled);

            int sprites = 0;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ArtFolder + sheet + ".png"))
                if (asset is Sprite) sprites++;
            Assert.AreEqual(VespierceSpriteAnimation.AttackFrameCount, sprites);
        }

        [Test]
        public void EveryDrawing_HasHisFeetOnOneRowAndTheBladeReachingFurthestOnTheImpactFrames()
        {
            // The pivot only keeps him planted if his feet are on the same row in every frame of a sheet; the lunge frames
            // (5-11) don't move them either. The wind-up/impact/recovery timing is shared, so the blade has to be out furthest
            // on the impact frame and the frames around it, whichever way it points.
            AssertArt(ArtFolder + UpSheet + ".png", 40, 64, feetFromBottom: 0, Reach.Up);
            AssertArt(ArtFolder + DownSheet + ".png", 40, 72, feetFromBottom: 24, Reach.Down);
            AssertArt(ArtFolder + SideSheet + ".png", 64, 32, feetFromBottom: 0, Reach.Left);
        }

        private enum Reach { Left, Up, Down }

        private static void AssertArt(string path, int cellWidth, int cellHeight, int feetFromBottom, Reach direction)
        {
            Assert.IsTrue(System.IO.File.Exists(path), path);

            // Texture reads need isReadable, which the sheets don't enable: read the PNG file itself instead
            var copy = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(copy.LoadImage(System.IO.File.ReadAllBytes(path)), path);
                int frames = VespierceSpriteAnimation.AttackFrameCount;
                Assert.AreEqual(frames * cellWidth, copy.width, path + " width");
                Assert.AreEqual(cellHeight, copy.height, path + " height");

                int[] reach = new int[frames];
                for (int frame = 0; frame < frames; frame++)
                {
                    int lowest = int.MaxValue, highest = int.MinValue, leftmost = int.MaxValue;
                    for (int y = 0; y < cellHeight; y++)
                    {
                        for (int x = 0; x < cellWidth; x++)
                        {
                            if (copy.GetPixel(frame * cellWidth + x, y).a <= 0f) continue;
                            if (y < lowest) lowest = y;
                            if (y > highest) highest = y;
                            if (x < leftmost) leftmost = x;
                        }
                    }

                    Assert.AreNotEqual(int.MaxValue, lowest, $"{path} frame {frame} is empty");
                    // Down frames 3-4 hop and the lunge frames put the blade below his feet, so only the frames where his feet
                    // are on the ground (the stance, the recovery and the up/side lunges) have a fixed bottom row
                    bool feetOnGround = direction != Reach.Down || frame <= 2 || frame >= 12;
                    if (feetOnGround)
                        Assert.AreEqual(feetFromBottom, lowest, $"{path} frame {frame}: his feet moved");

                    switch (direction)
                    {
                        case Reach.Up: reach[frame] = highest; break;
                        case Reach.Down: reach[frame] = -lowest; break;
                        default: reach[frame] = -leftmost; break;
                    }
                }

                int impact = VespierceSpriteAnimation.ImpactFrameIndex;
                for (int frame = 0; frame < frames; frame++)
                {
                    if (frame >= impact - 1 && frame <= impact + 2) continue;
                    Assert.GreaterOrEqual(reach[impact], reach[frame] - 3,
                        $"{path}: the blade is out further on frame {frame} than on the impact frame");
                }

                // The stance and the recovery have the blade in; the impact has it out well beyond that (the down blade only drops 15 px past his feet)
                Assert.Greater(reach[impact], reach[0] + 12, path + " the blade is out on the impact frame");
                Assert.Greater(reach[impact], reach[frames - 1] + 12, path + " the blade is back in by the last frame");
                Assert.Greater(reach[impact], reach[impact - 3] + 8, path + " the blade is still winding up three frames earlier");
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Which drawing plays
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Facing_PicksTheMatchingDrawing()
        {
            VespierceSpriteAnimation animation = CreateAnimation(true);

            Assert.AreEqual(OperatorFacing.Up, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Down, animation.ResolveAttackView(OperatorFacing.Down));
            Assert.AreEqual(OperatorFacing.Right, animation.ResolveAttackView(OperatorFacing.Right));
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Left));
        }

        [Test]
        public void WithoutUpAndDownArt_TheSideThrustStillPlays()
        {
            VespierceSpriteAnimation animation = CreateAnimation(false);

            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Down));
            Assert.AreEqual(OperatorFacing.Right, animation.ResolveAttackView(OperatorFacing.Right));

            animation.BeginAttack(VespierceSpriteAnimation.WindupSeconds, OperatorFacing.Up);
            Assert.IsTrue(animation.IsWindingUp);
            Assert.AreSame(prefabAnimation.AttackFrames[0], host.GetComponent<SpriteRenderer>().sprite);
        }

        [Test]
        public void AnIncompleteUpOrDownSheet_IsNotUsed()
        {
            VespierceSpriteAnimation animation = CreateAnimation(false);
            var shortUp = new Sprite[VespierceSpriteAnimation.AttackFrameCount - 1];
            System.Array.Copy(prefabAnimation.AttackUpFrames, shortUp, shortUp.Length);
            animation.ConfigureDirectionalAttacks(shortUp, prefabAnimation.AttackDownFrames);

            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Down, animation.ResolveAttackView(OperatorFacing.Down));
        }

        [TestCase(OperatorFacing.Up)]
        [TestCase(OperatorFacing.Down)]
        [TestCase(OperatorFacing.Left)]
        [TestCase(OperatorFacing.Right)]
        public void TheWindupAndTheImpactFrame_PlayTheSameDrawing(OperatorFacing facing)
        {
            VespierceSpriteAnimation animation = CreateAnimation(true);
            var body = host.GetComponent<SpriteRenderer>();
            Sprite[] sheet = facing == OperatorFacing.Up ? prefabAnimation.AttackUpFrames
                : facing == OperatorFacing.Down ? prefabAnimation.AttackDownFrames
                : prefabAnimation.AttackFrames;

            animation.BeginAttack(VespierceSpriteAnimation.WindupSeconds, facing);
            Assert.IsTrue(animation.IsWindingUp);
            Assert.AreEqual(animation.ResolveAttackView(facing), animation.ActiveAttackView);
            Assert.AreSame(sheet[0], body.sprite, "the wind-up starts on frame 0 of the drawing for " + facing);

            animation.BeginImpact();
            Assert.IsTrue(animation.IsRecovering);
            Assert.AreEqual(VespierceSpriteAnimation.ImpactFrameIndex, animation.CurrentAttackFrame);
            Assert.AreSame(sheet[VespierceSpriteAnimation.ImpactFrameIndex], body.sprite,
                "the impact frame comes from the same drawing for " + facing);
        }

        [Test]
        public void EachAttackPicksItsDrawingAgain()
        {
            VespierceSpriteAnimation animation = CreateAnimation(true);
            var body = host.GetComponent<SpriteRenderer>();

            animation.BeginAttack(VespierceSpriteAnimation.WindupSeconds, OperatorFacing.Up);
            animation.CancelAttack();
            animation.BeginAttack(VespierceSpriteAnimation.WindupSeconds, OperatorFacing.Down);
            Assert.AreEqual(OperatorFacing.Down, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackDownFrames[0], body.sprite);

            animation.CancelAttack();
            animation.BeginAttack(VespierceSpriteAnimation.WindupSeconds, OperatorFacing.Right);
            Assert.AreEqual(OperatorFacing.Right, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackFrames[0], body.sprite);
        }
    }
}
