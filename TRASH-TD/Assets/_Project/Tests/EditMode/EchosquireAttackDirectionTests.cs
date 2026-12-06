using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TrashTD.Data;
using TrashTD.Operators;

namespace TrashTD.Tests
{
    /// <summary>
    /// Echosquire's slash has three drawings with the same 10 frames and timing: the side art (64x32, faces left, mirrored for
    /// right) and the up and down sheets (48x64). These tests pin down that the sheets are sliced and imported like the other
    /// sprite sheets, that the prefab holds all three, that facing picks the drawing, and that the art lines up with his idle
    /// pose (frame 0 is the idle pose, his feet stay on one row) so the wind-up and impact timing carry over.
    /// </summary>
    public class EchosquireAttackDirectionTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Operators/Prefab_OP_Echosquire.prefab";
        private const string ArtFolder = "Assets/_Project/Art/Operators/Echosquire/";
        private const string SideSheet = "Echosquire_Attack_Aligned_64x32";
        private const string IdleSheet = "Echosquire_Idle_Aligned_64x32";
        private const string UpSheet = "Echosquire_Attack_Up_Sheet";
        private const string DownSheet = "Echosquire_Attack_Down_Sheet";

        private GameObject host;
        private EchosquireSpriteAnimation prefabAnimation;

        [SetUp]
        public void SetUp()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            prefabAnimation = prefab.GetComponent<EchosquireSpriteAnimation>();
            Assert.IsNotNull(prefabAnimation);
        }

        [TearDown]
        public void TearDown()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private EchosquireSpriteAnimation CreateAnimation(bool withDirectionalSheets)
        {
            host = new GameObject("TestEchosquireAnimation");
            host.AddComponent<SpriteRenderer>();
            var animation = host.AddComponent<EchosquireSpriteAnimation>();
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
            Assert.AreEqual(EchosquireSpriteAnimation.AttackFrameCount, prefabAnimation.AttackFrames.Length);
            Assert.AreEqual(EchosquireSpriteAnimation.AttackFrameCount, prefabAnimation.AttackUpFrames.Length);
            Assert.AreEqual(EchosquireSpriteAnimation.AttackFrameCount, prefabAnimation.AttackDownFrames.Length);
        }

        [Test]
        public void UpAndDownFrames_AreFixedCellsWithTheirPivotWhereTheIdleArtPutsHisBody()
        {
            // The idle and side cells (64x32) pivot at their centre, with his feet on row 1: 15 px under the pivot. In the 48x64
            // cells his feet are on row 1 of the up sheet and row 25 of the down sheet, so the pivots are 16 and 40 up, and
            // centred sideways (his body is the same 28 px wide, 12 px in from the left, as in the idle cell's 16 px margin).
            AssertFrames(prefabAnimation.AttackUpFrames, UpSheet, new Vector2(48f, 64f), new Vector2(24f, 16f));
            AssertFrames(prefabAnimation.AttackDownFrames, DownSheet, new Vector2(48f, 64f), new Vector2(24f, 40f));
            AssertFrames(prefabAnimation.AttackFrames, SideSheet, new Vector2(64f, 32f), new Vector2(32f, 16f));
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
            Assert.AreEqual(EchosquireSpriteAnimation.AttackFrameCount, sprites);
        }

        [Test]
        public void UpAndDownSheets_StartAndEndOnTheIdlePose_WhichStaysWhereTheIdleArtPutsIt()
        {
            // Frame 0 and the last frame are the idle pose. The pivots only keep him planted if that pose sits at the same
            // place relative to the pivot as in the idle cell, so this compares the pixels' place under each pivot.
            Texture2D idle = ReadPng(ArtFolder + IdleSheet + ".png");
            Texture2D up = ReadPng(ArtFolder + UpSheet + ".png");
            Texture2D down = ReadPng(ArtFolder + DownSheet + ".png");
            try
            {
                Assert.AreEqual(512, idle.width);
                Assert.AreEqual(32, idle.height);
                Assert.AreEqual(10 * 48, up.width);
                Assert.AreEqual(64, up.height);
                Assert.AreEqual(10 * 48, down.width);
                Assert.AreEqual(64, down.height);

                // The idle pose relative to the pivot of its 64x32 cell
                Vector2Int idleSize = BodyBox(idle, 0, 64, 32, out Vector2Int idleMin);
                Vector2Int idleFromPivot = idleMin - new Vector2Int(32, 16);

                foreach (int frame in new[] { 0, EchosquireSpriteAnimation.AttackFrameCount - 1 })
                {
                    Vector2Int upSize = BodyBox(up, frame, 48, 64, out Vector2Int upMin);
                    Assert.AreEqual(idleSize, upSize, $"up frame {frame} is the idle pose");
                    Assert.AreEqual(idleFromPivot, upMin - new Vector2Int(24, 16), $"up frame {frame} sits where the idle art does");

                    Vector2Int downSize = BodyBox(down, frame, 48, 64, out Vector2Int downMin);
                    Assert.AreEqual(idleSize, downSize, $"down frame {frame} is the idle pose");
                    Assert.AreEqual(idleFromPivot, downMin - new Vector2Int(24, 40), $"down frame {frame} sits where the idle art does");
                }
            }
            finally
            {
                Object.DestroyImmediate(idle);
                Object.DestroyImmediate(up);
                Object.DestroyImmediate(down);
            }
        }

        [Test]
        public void TheSlashReachesFurthestOnTheImpactFrames_WhicheverWayItPoints()
        {
            // The wind-up, impact and recovery timing is shared, so the blade has to be out furthest around the impact frame
            // (frames 3-6) and back in by the first and last frames.
            Texture2D up = ReadPng(ArtFolder + UpSheet + ".png");
            Texture2D down = ReadPng(ArtFolder + DownSheet + ".png");
            try
            {
                int frames = EchosquireSpriteAnimation.AttackFrameCount;
                int impact = EchosquireSpriteAnimation.ImpactFrameIndex;
                for (int frame = 0; frame < frames; frame++)
                {
                    BodyBox(up, frame, 48, 64, out Vector2Int upMin, out int upTop);
                    Assert.LessOrEqual(upMin.y, 1, $"up frame {frame}: his feet moved");
                    if (frame == 0 || frame == frames - 1)
                        Assert.Less(upTop, 40, $"up frame {frame}: the blade is in");
                }

                int upImpactTop = TopRow(up, impact, 48, 64);
                Assert.Greater(upImpactTop, TopRow(up, 0, 48, 64) + 10, "up: the slash is out on the impact frame");
                Assert.Greater(upImpactTop, TopRow(up, frames - 1, 48, 64) + 10, "up: the slash is back in by the last frame");

                int downImpactBottom = BottomRow(down, impact, 48, 64);
                Assert.Less(downImpactBottom, BottomRow(down, 0, 48, 64) - 10, "down: the stab is out on the impact frame");
                Assert.Less(downImpactBottom, BottomRow(down, frames - 1, 48, 64) - 10, "down: the stab is back in by the last frame");
                foreach (int frame in new[] { 0, 1, frames - 2, frames - 1 })
                    Assert.AreEqual(25, BottomRow(down, frame, 48, 64), $"down frame {frame}: his feet moved");
            }
            finally
            {
                Object.DestroyImmediate(up);
                Object.DestroyImmediate(down);
            }
        }

        // Texture reads need isReadable, which the sheets don't enable: read the PNG file itself instead
        private static Texture2D ReadPng(string path)
        {
            Assert.IsTrue(System.IO.File.Exists(path), path);
            var copy = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(copy.LoadImage(System.IO.File.ReadAllBytes(path)), path);
            return copy;
        }

        /// <summary>Size and lowest-left corner (from the cell's bottom-left) of the opaque pixels of one cell.</summary>
        private static Vector2Int BodyBox(Texture2D sheet, int frame, int cellWidth, int cellHeight, out Vector2Int min)
        {
            return BodyBox(sheet, frame, cellWidth, cellHeight, out min, out _);
        }

        private static Vector2Int BodyBox(Texture2D sheet, int frame, int cellWidth, int cellHeight, out Vector2Int min, out int top)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int y = 0; y < cellHeight; y++)
            {
                for (int x = 0; x < cellWidth; x++)
                {
                    if (sheet.GetPixel(frame * cellWidth + x, y).a <= 0f) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            Assert.AreNotEqual(int.MaxValue, minX, $"frame {frame} is empty");
            min = new Vector2Int(minX, minY);
            top = maxY;
            return new Vector2Int(maxX - minX + 1, maxY - minY + 1);
        }

        private static int TopRow(Texture2D sheet, int frame, int cellWidth, int cellHeight)
        {
            BodyBox(sheet, frame, cellWidth, cellHeight, out _, out int top);
            return top;
        }

        private static int BottomRow(Texture2D sheet, int frame, int cellWidth, int cellHeight)
        {
            BodyBox(sheet, frame, cellWidth, cellHeight, out Vector2Int min, out _);
            return min.y;
        }

        // ---------------------------------------------------------------------------------------------
        // Which drawing plays
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Facing_PicksTheMatchingDrawing()
        {
            EchosquireSpriteAnimation animation = CreateAnimation(true);

            Assert.AreEqual(OperatorFacing.Up, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Down, animation.ResolveAttackView(OperatorFacing.Down));
            Assert.AreEqual(OperatorFacing.Right, animation.ResolveAttackView(OperatorFacing.Right));
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Left));
        }

        [Test]
        public void WithoutUpAndDownArt_TheSideSlashStillPlays()
        {
            EchosquireSpriteAnimation animation = CreateAnimation(false);

            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Up));
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(OperatorFacing.Down));
            Assert.AreEqual(OperatorFacing.Right, animation.ResolveAttackView(OperatorFacing.Right));

            animation.BeginAttack(EchosquireSpriteAnimation.WindupSeconds, OperatorFacing.Up);
            Assert.IsTrue(animation.IsWindingUp);
            Assert.AreSame(prefabAnimation.AttackFrames[0], host.GetComponent<SpriteRenderer>().sprite);
        }

        [Test]
        public void AnIncompleteUpOrDownSheet_IsNotUsed()
        {
            EchosquireSpriteAnimation animation = CreateAnimation(false);
            var shortUp = new Sprite[EchosquireSpriteAnimation.AttackFrameCount - 1];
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
            EchosquireSpriteAnimation animation = CreateAnimation(true);
            var body = host.GetComponent<SpriteRenderer>();
            Sprite[] sheet = facing == OperatorFacing.Up ? prefabAnimation.AttackUpFrames
                : facing == OperatorFacing.Down ? prefabAnimation.AttackDownFrames
                : prefabAnimation.AttackFrames;

            animation.BeginAttack(EchosquireSpriteAnimation.WindupSeconds, facing);
            Assert.IsTrue(animation.IsWindingUp);
            Assert.AreEqual(animation.ResolveAttackView(facing), animation.ActiveAttackView);
            Assert.AreSame(sheet[0], body.sprite, "the wind-up starts on frame 0 of the drawing for " + facing);

            animation.BeginImpact();
            Assert.IsTrue(animation.IsRecovering);
            Assert.AreEqual(EchosquireSpriteAnimation.ImpactFrameIndex, animation.CurrentAttackFrame);
            Assert.AreSame(sheet[EchosquireSpriteAnimation.ImpactFrameIndex], body.sprite,
                "the impact frame comes from the same drawing for " + facing);
        }

        [Test]
        public void EachAttackPicksItsDrawingAgain()
        {
            EchosquireSpriteAnimation animation = CreateAnimation(true);
            var body = host.GetComponent<SpriteRenderer>();

            animation.BeginAttack(EchosquireSpriteAnimation.WindupSeconds, OperatorFacing.Up);
            animation.CancelAttack();
            animation.BeginAttack(EchosquireSpriteAnimation.WindupSeconds, OperatorFacing.Down);
            Assert.AreEqual(OperatorFacing.Down, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackDownFrames[0], body.sprite);

            animation.CancelAttack();
            animation.BeginAttack(EchosquireSpriteAnimation.WindupSeconds, OperatorFacing.Right);
            Assert.AreEqual(OperatorFacing.Right, animation.ActiveAttackView);
            Assert.AreSame(prefabAnimation.AttackFrames[0], body.sprite);
        }
    }
}
