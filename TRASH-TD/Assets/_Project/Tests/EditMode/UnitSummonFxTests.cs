using NUnit.Framework;
using UnityEngine;
using TrashTD.Combat;
using TrashTD.Core.Grid;
using TrashTD.Data;
using TrashTD.Operators;
using TrashTD.Systems;

namespace TrashTD.Tests
{
    /// <summary>
    /// The deploy effect (<see cref="UnitDropFx"/>: the operator drops in and lands with dust) and the retreat effect
    /// (<see cref="UnitSummonFx"/>: it turns mint and dissolves upward). The sprite-reading and drawing parts only run in play
    /// mode, so these tests cover what can be checked without it: the fall, squash and sweep maths, that nothing is created in
    /// edit mode, and that deploying and retreating still work with the effect calls in place. How it looks is for Play mode.
    /// </summary>
    public class UnitSummonFxTests
    {
        private GameObject gridObject;
        private GameObject deckObject;
        private GameObject operatorManagerObject;
        private PlayerDeck playerDeck;
        private OperatorManager operatorManager;
        private StageData stageData;
        private OperatorData operatorData;
        private OperatorBase deployedOperator;

        [SetUp]
        public void SetUp()
        {
            gridObject = new GameObject("TestGridManager");
            var gridManager = gridObject.AddComponent<GridManager>();
            stageData = ScriptableObject.CreateInstance<StageData>();
            stageData.gridWidth = 2;
            stageData.gridHeight = 1;
            stageData.tileLayout = new[] { TileType.HighGround, TileType.HighGround };
            gridManager.InitializeFromStageData(stageData);

            deckObject = new GameObject("TestPlayerDeck");
            playerDeck = TestUtility.AddAwakened<PlayerDeck>(deckObject);

            operatorManagerObject = new GameObject("TestOperatorManager");
            operatorManager = TestUtility.AddAwakened<OperatorManager>(operatorManagerObject);

            operatorData = ScriptableObject.CreateInstance<OperatorData>();
            operatorData.operatorName = "TestSniper";
            operatorData.operatorClass = OperatorClass.Sniper;
            operatorData.position = OperatorPosition.Ranged;
        }

        [TearDown]
        public void TearDown()
        {
            TestUtility.ClearSingletons();
            if (deployedOperator != null) Object.DestroyImmediate(deployedOperator.gameObject);
            if (operatorManagerObject != null) Object.DestroyImmediate(operatorManagerObject);
            if (deckObject != null) Object.DestroyImmediate(deckObject);
            if (gridObject != null) Object.DestroyImmediate(gridObject);
            if (stageData != null) Object.DestroyImmediate(stageData);
            if (operatorData != null) Object.DestroyImmediate(operatorData);
        }

        // ---------------------------------------------------------------------------------------------
        // The maths
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void ACleanSweep_ReleasesChunksFromTheBottomRowUp()
        {
            float[] thresholds = UnitSummonFx.BuildThresholds(4, 6, 0f, () => 0.5f);

            for (int y = 1; y < 6; y++)
                Assert.Greater(thresholds[y * 4], thresholds[(y - 1) * 4], $"row {y} goes after row {y - 1}");

            // Every chunk of a row goes at the same moment when nothing is random
            for (int x = 1; x < 4; x++)
                Assert.AreEqual(thresholds[0], thresholds[x], 0.0001f);
        }

        [Test]
        public void TheSweepIsTheReverseOfTheDeathCrumble_WhichGoesFromTheTopDown()
        {
            // SpriteDisintegration releases the top row first (threshold 1 - row/rows); this sweep releases the bottom row first
            float[] thresholds = UnitSummonFx.BuildThresholds(2, 8, 0.3f, () => 0.5f);
            Assert.Less(thresholds[0], thresholds[thresholds.Length - 1], "the feet go before the head");
        }

        [Test]
        public void Randomness_BlendsTheSweepWithNoiseAndStaysInsideTheEffect()
        {
            int calls = 0;
            float[] thresholds = UnitSummonFx.BuildThresholds(5, 5, 1f, () => (++calls % 10) / 10f);

            Assert.AreEqual(25, thresholds.Length);
            foreach (float threshold in thresholds)
            {
                Assert.GreaterOrEqual(threshold, 0f);
                Assert.LessOrEqual(threshold, 1f);
            }

            float[] mixed = UnitSummonFx.BuildThresholds(5, 5, 0.45f, () => 1f);
            foreach (float threshold in mixed)
                Assert.LessOrEqual(threshold, 1f);
        }

        [Test]
        public void RecallTint_GoesFromTheArtsOwnColoursToFullMintByAboutHalfWay()
        {
            Assert.AreEqual(0f, UnitSummonFx.RecallTint(0f), 0.0001f);
            Assert.AreEqual(1f, UnitSummonFx.RecallTint(0.45f), 0.0001f);
            Assert.AreEqual(1f, UnitSummonFx.RecallTint(1f), 0.0001f);

            float previous = -1f;
            for (float progress = 0f; progress <= 0.45f; progress += 0.05f)
            {
                float tint = UnitSummonFx.RecallTint(progress);
                Assert.GreaterOrEqual(tint, previous);
                previous = tint;
            }
        }

        [Test]
        public void TheRecallAndTheDropAreShort_SoTheyNeverGetInTheWayOfPlay()
        {
            Assert.Greater(UnitSummonFx.RecallSeconds, 0f);
            Assert.Less(UnitSummonFx.RecallSeconds, 0.5f);
            Assert.Greater(UnitDropFx.FallSeconds + UnitDropFx.SquashSeconds, 0f);
            Assert.Less(UnitDropFx.FallSeconds + UnitDropFx.SquashSeconds, 0.5f);
        }

        [Test]
        public void TheFall_StartsHighSpeedsUpAndEndsOnTheTile()
        {
            Assert.AreEqual(UnitDropFx.DropHeight, UnitDropFx.FallOffset(0f), 0.0001f);
            Assert.AreEqual(0f, UnitDropFx.FallOffset(1f), 0.0001f);
            Assert.AreEqual(UnitDropFx.DropHeight, UnitDropFx.FallOffset(-1f), 0.0001f, "before the start it is still at the top");
            Assert.AreEqual(0f, UnitDropFx.FallOffset(2f), 0.0001f, "after the end it stays on the tile");

            // Gravity: it covers more ground each tenth of the fall than the one before
            float previousDrop = 0f;
            for (int step = 0; step < 10; step++)
            {
                float drop = UnitDropFx.FallOffset(step / 10f) - UnitDropFx.FallOffset((step + 1) / 10f);
                Assert.Greater(drop, previousDrop, $"step {step} is faster than the one before");
                previousDrop = drop;
            }
        }

        [Test]
        public void TheLandingSquash_IsWideAndShortThenSettlesToNormal()
        {
            Vector2 hard = UnitDropFx.SquashScale(0.1f);
            Vector2 soft = UnitDropFx.SquashScale(0.7f);

            Assert.Greater(hard.x, 1f);
            Assert.Less(hard.y, 1f);
            Assert.Less(soft.x, hard.x, "the second half is a smaller squash");
            Assert.Greater(soft.y, hard.y);
            Assert.AreEqual(Vector2.one, UnitDropFx.SquashScale(1f));
            Assert.AreEqual(Vector2.one, UnitDropFx.SquashScale(-0.5f));
        }

        [Test]
        public void TheFallSnapsToWholeArtPixels()
        {
            for (float value = 0f; value <= 1.5f; value += 0.037f)
            {
                float snapped = UnitDropFx.Quantize(value);
                float pixels = snapped / CombatFxArt.Pixel;
                Assert.AreEqual(Mathf.Round(pixels), pixels, 0.001f, $"{value} snaps to a whole pixel");
                Assert.LessOrEqual(Mathf.Abs(snapped - value), CombatFxArt.Pixel * 0.5f + 0.0001f);
            }
        }

        [Test]
        public void HeavierClassesLandHarder()
        {
            float defender = UnitDropFx.GetImpactStrength(OperatorClass.Defender);
            float guard = UnitDropFx.GetImpactStrength(OperatorClass.Guard);
            float sniper = UnitDropFx.GetImpactStrength(OperatorClass.Sniper);
            float medic = UnitDropFx.GetImpactStrength(OperatorClass.Medic);

            Assert.Greater(defender, guard);
            Assert.Greater(guard, sniper);
            Assert.Greater(sniper, medic);
            Assert.AreEqual(sniper, UnitDropFx.GetImpactStrength(OperatorClass.Caster));
            Assert.AreEqual(sniper, UnitDropFx.GetImpactStrength(OperatorClass.Specialist));
            Assert.Greater(medic, 0f);
        }

        // ---------------------------------------------------------------------------------------------
        // Edit mode: nothing is created, nothing breaks
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void OutsidePlayMode_TheEffectsDoNothing()
        {
            var host = new GameObject("TestBody");
            Texture2D texture = null;
            Sprite sprite = null;
            try
            {
                var renderer = host.AddComponent<SpriteRenderer>();
                texture = new Texture2D(4, 4);
                sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
                renderer.sprite = sprite;

                Assert.DoesNotThrow(() => UnitDropFx.Play(renderer, 1.5f));
                Assert.DoesNotThrow(() => UnitSummonFx.PlayRecall(renderer, true));
                Assert.DoesNotThrow(() => UnitDropFx.Play(null));
                Assert.DoesNotThrow(() => UnitSummonFx.PlayRecall(null));

                Assert.IsNull(GameObject.Find("UnitDrop"));
                Assert.IsNull(GameObject.Find("UnitRecall"));
                Assert.IsTrue(renderer.enabled, "the body is never hidden when no effect plays");
            }
            finally
            {
                Object.DestroyImmediate(host);
                if (sprite != null) Object.DestroyImmediate(sprite);
                if (texture != null) Object.DestroyImmediate(texture);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DeployingAndRetreating_StillWork_WithOrWithoutTheDeployEffect(bool playEffect)
        {
            var card = new DraftCard(operatorData, OperatorRarity.Star1);
            playerDeck.AddCard(card);

            Assert.IsTrue(operatorManager.TryDeployOperator(card, new Vector2Int(0, 0), OperatorFacing.Right,
                out deployedOperator, playEffect));
            Assert.IsTrue(deployedOperator.IsDeployed);
            Assert.AreEqual(1, operatorManager.DeployedOperators.Count);

            TestUtility.ExpectEditModeDestroy();
            operatorManager.RetreatOperator(deployedOperator);

            Assert.AreEqual(0, operatorManager.DeployedOperators.Count);
            Assert.IsNull(GameObject.Find("UnitRecall"));
        }

        [Test]
        public void BodyRenderer_IsTheOperatorsOwnSpriteRenderer()
        {
            var card = new DraftCard(operatorData, OperatorRarity.Star1);
            playerDeck.AddCard(card);
            Assert.IsTrue(operatorManager.TryDeployOperator(card, new Vector2Int(0, 0), OperatorFacing.Left, out deployedOperator, false));

            SpriteRenderer own = deployedOperator.GetComponent<SpriteRenderer>();
            if (own != null) Assert.AreSame(own, deployedOperator.BodyRenderer);
            else Assert.IsNull(deployedOperator.BodyRenderer);
        }
    }
}
