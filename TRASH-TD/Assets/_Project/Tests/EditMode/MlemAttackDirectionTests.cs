using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TrashTD.Data;
using TrashTD.Operators;

namespace TrashTD.Tests
{
    /// <summary>
    /// Mlem's tongue attack has three versions with the same 12 frames and timing: the side art (80x40, faces left,
    /// mirrored for right) and the up and down sheets (40x88). These tests pin down that the sheets are sliced and imported the
    /// same way as the other sprite sheets, that the prefab holds all three, and that facing picks the version and moves the
    /// grip points (where caught enemies hang and where his mouth is) to match.
    /// </summary>
    public class MlemAttackDirectionTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Operators/Prefab_OP_Mlem.prefab";
        private const string ArtFolder = "Assets/_Project/Art/Operators/Mlem/";

        private GameObject host;
        private MlemSpriteAnimation prefabAnimation;

        [SetUp]
        public void SetUp()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            prefabAnimation = prefab.GetComponent<MlemSpriteAnimation>();
            Assert.IsNotNull(prefabAnimation);
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private MlemSpriteAnimation CreateAnimation(bool withDirectionalSheets)
        {
            host = new GameObject("TestMlemAnimation");
            var animation = host.AddComponent<MlemSpriteAnimation>();
            animation.Configure(prefabAnimation.Frames, prefabAnimation.DigestFrames, prefabAnimation.AttackFrames, prefabAnimation.AttackFxFrames);
            if (withDirectionalSheets)
                animation.ConfigureDirectionalAttacks(prefabAnimation.AttackUpFrames, prefabAnimation.AttackDownFrames);
            return animation;
        }

        // ---------------------------------------------------------------------------------------------
        // The art and the prefab
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Prefab_HoldsAFullSetOfFramesForEveryDirection()
        {
            Assert.AreEqual(MlemSpriteAnimation.AttackFrameCount, prefabAnimation.AttackFrames.Length);
            Assert.AreEqual(MlemSpriteAnimation.AttackFrameCount, prefabAnimation.AttackUpFrames.Length);
            Assert.AreEqual(MlemSpriteAnimation.AttackFrameCount, prefabAnimation.AttackDownFrames.Length);
            Assert.AreEqual(MlemSpriteAnimation.AttackFrameCount, prefabAnimation.AttackFxFrames.Length);
        }

        [Test]
        public void UpAndDownFrames_AreFixedCellsWithTheirPivotOnHisBodyCentre()
        {
            // His body is 16 px above its feet in every animation (the side attack pivots at 0.8, 0.4 of 80x40: 64, 16). In the
            // taller cells his feet sit at y=1 on the up sheet and y=49 on the down sheet, so the pivot is 16 and 64 px up.
            AssertFrames(prefabAnimation.AttackUpFrames, "Mlem_Attack_Up_Sheet", new Vector2(40f, 88f), new Vector2(20f, 16f));
            AssertFrames(prefabAnimation.AttackDownFrames, "Mlem_Attack_Down_Sheet", new Vector2(40f, 88f), new Vector2(20f, 64f));
            AssertFrames(prefabAnimation.AttackFrames, "Mlem_Attack_Sheet", new Vector2(80f, 40f), new Vector2(64f, 16f));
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

        [TestCase("Mlem_Attack_Sheet")]
        [TestCase("Mlem_Attack_Up_Sheet")]
        [TestCase("Mlem_Attack_Down_Sheet")]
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
            Assert.AreEqual(12, sprites);
        }

        // ---------------------------------------------------------------------------------------------
        // Which version plays
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Facing_PicksTheMatchingVersion()
        {
            MlemSpriteAnimation animation = CreateAnimation(true);

            Assert.AreEqual(OperatorFacing.Up, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Down, animation.ResolveAttackView(OperatorFacing.Down));
            Assert.AreEqual(OperatorFacing.Right, animation.ResolveAttackView(OperatorFacing.Right));
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Left));
        }

        [Test]
        public void WithoutUpAndDownArt_TheSideAttackStillPlays()
        {
            MlemSpriteAnimation animation = CreateAnimation(false);

            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Down));
            Assert.AreEqual(OperatorFacing.Right, animation.ResolveAttackView(OperatorFacing.Right));
        }

        [Test]
        public void PlayAttack_StartsOnTheFirstFrameOfTheChosenSheet_AndOnlyTheSideAttackDrawsEffects()
        {
            MlemSpriteAnimation animation = CreateAnimation(true);
            var body = host.GetComponent<SpriteRenderer>();

            animation.PlayAttack(OperatorFacing.Up);
            Assert.IsTrue(animation.IsAttacking);
            Assert.AreEqual(OperatorFacing.Up, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackUpFrames[0], body.sprite);

            animation.CancelAttack();
            animation.PlayAttack(OperatorFacing.Down);
            Assert.AreEqual(OperatorFacing.Down, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackDownFrames[0], body.sprite);

            animation.CancelAttack();
            animation.PlayAttack(OperatorFacing.Right);
            Assert.AreEqual(OperatorFacing.Right, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackFrames[0], body.sprite);
        }

        [Test]
        public void TheGrabAndChompFramesAreTheSameInEveryVersion()
        {
            // The events come from the frame numbers, so every sheet's tongue has to be fully out (grab) and the mouth closed
            // (chomp) on the same frames: the tongue is tallest on frames 4-5 and back to just his body on the chomp frame.
            Assert.AreEqual(4, prefabAnimation.GrabFrame);
            Assert.AreEqual(7, prefabAnimation.ChompFrame);

            AssertTongueOut(ArtFolder + "Mlem_Attack_Up_Sheet.png", 40, 88, vertical: true);
            AssertTongueOut(ArtFolder + "Mlem_Attack_Down_Sheet.png", 40, 88, vertical: true);
            AssertTongueOut(ArtFolder + "Mlem_Attack_Sheet.png", 80, 40, vertical: false);
        }

        private void AssertTongueOut(string path, int cellWidth, int cellHeight, bool vertical)
        {
            Assert.IsTrue(System.IO.File.Exists(path), path);

            // Texture reads need isReadable, which the sheets don't enable: read the PNG file itself instead
            var copy = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.IsTrue(copy.LoadImage(System.IO.File.ReadAllBytes(path)), path);
                int[] reach = new int[12];
                for (int frame = 0; frame < 12; frame++)
                {
                    int min = int.MaxValue, max = int.MinValue;
                    for (int y = 0; y < cellHeight; y++)
                    {
                        for (int x = 0; x < cellWidth; x++)
                        {
                            if (copy.GetPixel(frame * cellWidth + x, y).a <= 0f) continue;
                            int along = vertical ? y : x;
                            if (along < min) min = along;
                            if (along > max) max = along;
                        }
                    }
                    reach[frame] = max - min + 1;
                }

                // The tongue is longest on frames 4-5 (the grab is frame 5), then reels in and is gone on the chomp frame
                Assert.Greater(reach[3], 60, path + " frame 4 (tongue out)");
                Assert.Greater(reach[4], 60, path + " frame 5 (grab)");
                Assert.Greater(reach[5], reach[6], path + " frame 6 is longer than frame 7 (reeling in)");
                Assert.Greater(reach[6], reach[7], path + " frame 7 is longer than the chomp frame");
                Assert.Less(reach[7], 40, path + " chomp frame (just his body)");
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // Grip points and his mouth
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void GripPoints_ReelTheCatchInTowardHisMouth_InEveryVersion()
        {
            foreach (OperatorFacing view in new[] { OperatorFacing.Left, OperatorFacing.Right, OperatorFacing.Up, OperatorFacing.Down })
            {
                float previous = float.MaxValue;
                for (int i = 0; i < MlemSpriteAnimation.GripPixels.Length; i++)
                {
                    float distance = MlemSpriteAnimation.GetGripOffsetPixels(view, i).magnitude;
                    Assert.Less(distance, previous, $"{view} grip {i} is closer to him than grip {i - 1}");
                    previous = distance;
                }

                // The tongue reaches about two tiles (32 px each) and the mouth is within half a tile of his centre
                Assert.That(MlemSpriteAnimation.GetGripOffsetPixels(view, 0).magnitude, Is.InRange(48f, 72f), view + " reach");
                Assert.Less(MlemSpriteAnimation.GetGripOffsetPixels(view, 3).magnitude, 16f, view + " mouth");
            }
        }

        [Test]
        public void GripPoints_PointTheWayTheTongueGoes()
        {
            Assert.Less(MlemSpriteAnimation.GetGripOffsetPixels(OperatorFacing.Left, 0).x, -48f);
            Assert.Greater(MlemSpriteAnimation.GetGripOffsetPixels(OperatorFacing.Right, 0).x, 48f);
            Assert.Greater(MlemSpriteAnimation.GetGripOffsetPixels(OperatorFacing.Up, 0).y, 48f);
            Assert.Less(MlemSpriteAnimation.GetGripOffsetPixels(OperatorFacing.Down, 0).y, -48f);

            // The side table is written from his feet at 16 px up; the offsets are from his centre
            Assert.AreEqual(MlemSpriteAnimation.GripPixels[0].y - MlemSpriteAnimation.PivotHeightPixels,
                MlemSpriteAnimation.GetGripOffsetPixels(OperatorFacing.Left, 0).y, 0.0001f);
        }

        [TestCase(OperatorFacing.Right, 1f, 0f)]
        [TestCase(OperatorFacing.Left, -1f, 0f)]
        [TestCase(OperatorFacing.Up, 0f, 1f)]
        [TestCase(OperatorFacing.Down, 0f, -1f)]
        public void HisMouth_IsInFrontOfHim_WhicheverWayHeFaces(OperatorFacing facing, float dirX, float dirY)
        {
            host = new GameObject("TestMlem");
            var mlem = host.AddComponent<MlemOperator>();
            var animation = host.AddComponent<MlemSpriteAnimation>();
            animation.Configure(prefabAnimation.Frames, prefabAnimation.DigestFrames, prefabAnimation.AttackFrames, prefabAnimation.AttackFxFrames);
            animation.ConfigureDirectionalAttacks(prefabAnimation.AttackUpFrames, prefabAnimation.AttackDownFrames);
            mlem.SetFacing(facing);

            Vector3 toMouth = mlem.GetMouthPosition() - host.transform.position;

            // Within a few pixels of the line he faces along, and on the side he faces (not always exactly on his centre)
            if (dirX != 0f)
            {
                Assert.Greater(toMouth.x * dirX, 0.2f, facing + " mouth is in front");
                Assert.Less(Mathf.Abs(toMouth.y), 0.1f, facing + " mouth is level with him");
            }
            else
            {
                Assert.Greater(toMouth.y * dirY, 0f, facing + " mouth is in front");
                Assert.Less(Mathf.Abs(toMouth.x), 0.1f, facing + " mouth is in line with him");
            }
        }
    }
}
