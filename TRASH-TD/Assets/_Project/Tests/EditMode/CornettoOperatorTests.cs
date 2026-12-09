using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using TrashTD.Combat;
using TrashTD.Core.Grid;
using TrashTD.Data;
using TrashTD.Enemies;
using TrashTD.Operators;
using TrashTD.Systems;

namespace TrashTD.Tests
{
    /// <summary>
    /// Cornetto, the mortar sniper: a 3x3 range that starts on the third tile, area damage where the shell lands, and every
    /// 4th attack a screech that hurts everything in range and knocks every flyer there to the ground, stunned (where
    /// ground operators can hit them).
    /// </summary>
    public class CornettoOperatorTests
    {
        private const string DataPath = "Assets/_Project/Data/Operators/OP_Sniper_Cornetto.asset";
        private const string PrefabPath = "Assets/_Project/Prefabs/Operators/Prefab_OP_Cornetto.prefab";

        private GameObject gridObject;
        private GridManager gridManager;
        private GameObject enemyManagerObject;
        private EnemyManager enemyManager;
        private StageData stageData;
        private OperatorData cornettoData;
        private GameObject cornettoObject;
        private CornettoOperator cornetto;
        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();
        private List<Vector3> path;

        [SetUp]
        public void SetUp()
        {
            gridObject = new GameObject("TestGridManager");
            gridManager = gridObject.AddComponent<GridManager>();
            stageData = ScriptableObject.CreateInstance<StageData>();
            stageData.gridWidth = 10;
            stageData.gridHeight = 3;
            stageData.tileLayout = new TileType[30];
            for (int i = 0; i < 30; i++) stageData.tileLayout[i] = TileType.HighGround;
            gridManager.InitializeFromStageData(stageData);

            enemyManagerObject = new GameObject("TestEnemyManager");
            enemyManager = enemyManagerObject.AddComponent<EnemyManager>();
            enemyManager.Initialize(gridManager);
            typeof(EnemyManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).SetValue(null, enemyManager);

            path = new List<Vector3>();
            for (int x = 0; x < 10; x++) path.Add(gridManager.GridToWorldPosition(x, 1));

            // A copy of the real asset, so a test can change it without touching the file
            cornettoData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<OperatorData>(DataPath));
            cornettoObject = new GameObject("TestCornetto");
            cornetto = cornettoObject.AddComponent<CornettoOperator>();
            cornetto.Initialize(cornettoData, OperatorRarity.Star2, OperatorFacing.Right);
            Assert.IsTrue(cornetto.Deploy(gridManager.GetCell(0, 1)));
        }

        [TearDown]
        public void TearDown()
        {
            typeof(EnemyManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).SetValue(null, null);
            TestUtility.ClearSingletons();
            foreach (CornettoMortarShell shell in Object.FindObjectsByType<CornettoMortarShell>())
                Object.DestroyImmediate(shell.gameObject);
            foreach (GameObject o in objects)
                if (o != null) Object.DestroyImmediate(o);
            foreach (Object a in assets)
                if (a != null) Object.DestroyImmediate(a);
            objects.Clear();
            assets.Clear();

            if (cornettoObject != null) Object.DestroyImmediate(cornettoObject);
            if (cornettoData != null) Object.DestroyImmediate(cornettoData);
            if (enemyManagerObject != null) Object.DestroyImmediate(enemyManagerObject);
            if (gridObject != null) Object.DestroyImmediate(gridObject);
            if (stageData != null) Object.DestroyImmediate(stageData);
        }

        private EnemyBase CreateEnemy(int cellX, int cellY = 1, EnemyMovementType movement = EnemyMovementType.Ground,
            int hp = 1000, int def = 10)
        {
            var data = ScriptableObject.CreateInstance<EnemyData>();
            data.enemyName = movement == EnemyMovementType.Air ? "TestFlyer" : "TestGrunt";
            data.archetype = movement == EnemyMovementType.Air ? EnemyArchetype.Flyer : EnemyArchetype.Grunt;
            data.movementType = movement;
            data.baseHP = hp;
            data.baseATK = 20;
            data.baseDEF = def;
            assets.Add(data);

            var enemyObject = new GameObject($"TestEnemy{cellX}_{cellY}");
            objects.Add(enemyObject);
            enemyObject.AddComponent<SpriteRenderer>();
            var enemy = enemyObject.AddComponent<GruntEnemy>();
            enemy.Initialize(data, 1);
            enemy.SetGridManager(gridManager);
            enemy.SetPath(path);
            enemy.transform.position = gridManager.GridToWorldPosition(cellX, cellY);
            enemyManager.RegisterActiveEnemyForTesting(enemy);
            return enemy;
        }

        private EnemyBase FindTarget()
        {
            return (EnemyBase)typeof(SniperOperator)
                .GetMethod("FindTarget", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(cornetto, null);
        }

        /// <summary>Runs the enemy's stun and knock-down timers forward.</summary>
        private static void Tick(EnemyBase enemy, float seconds)
        {
            typeof(EnemyBase).GetMethod("UpdateChillStatus", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(enemy, new object[] { seconds });
        }

        // ---------------------------------------------------------------------------------------------
        // Data, prefab, art
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Data_IsATwoStarRangedSniperWithAThreeByThreeRangeFromTheThirdTile()
        {
            OperatorData data = AssetDatabase.LoadAssetAtPath<OperatorData>(DataPath);
            Assert.IsNotNull(data);
            Assert.AreEqual("Cornetto", data.operatorName);
            Assert.AreEqual(OperatorClass.Sniper, data.operatorClass);
            Assert.AreEqual(OperatorRarity.Star2, data.baseRarity);
            Assert.AreEqual(OperatorPosition.Ranged, data.position);
            Assert.AreEqual(DamageType.Physical, data.damageType);
            Assert.AreEqual(0, data.blockCount);

            Assert.AreEqual(9, data.rangePattern.Length);
            foreach (Vector2Int cell in data.rangePattern)
            {
                Assert.GreaterOrEqual(cell.x, 3, "Nothing within the 2 tiles in front of him.");
                Assert.LessOrEqual(cell.x, 5);
                Assert.LessOrEqual(Mathf.Abs(cell.y), 1);
            }

            Assert.IsNotNull(data.portrait);
            Assert.IsNotNull(data.operatorPrefab);
        }

        [Test]
        public void Prefab_HasAllFramesAtTheSamePixelsPerUnitWithTheBodyOnThePivot()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<CornettoOperator>());

            var animation = prefab.GetComponent<CornettoSpriteAnimation>();
            Assert.IsNotNull(animation);
            Assert.AreEqual(CornettoSpriteAnimation.IdleFrameCount, animation.Frames.Length);
            Assert.AreEqual(CornettoSpriteAnimation.AttackFrameCount, animation.AttackFrames.Length);

            foreach (Sprite frame in animation.Frames)
            {
                Assert.AreEqual(new Vector2(48f, 32f), frame.rect.size);
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(new Vector2(24f, 16f), frame.pivot);
            }

            // The attack sheet is 8 px taller (the raised tube) with his feet on the same row
            foreach (Sprite frame in animation.AttackFrames)
            {
                Assert.AreEqual(new Vector2(48f, 40f), frame.rect.size);
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(new Vector2(24f, 16f), frame.pivot);
            }
        }

        [Test]
        public void AttackTiming_WindupEndsOnTheFlashFrame()
        {
            Assert.AreEqual(7, CornettoSpriteAnimation.FireFrameIndex);

            float windup = 0f;
            float total = 0f;
            for (int i = 0; i < CornettoSpriteAnimation.AttackFrameCount; i++)
            {
                float duration = CornettoSpriteAnimation.GetAttackFrameDuration(i);
                Assert.Greater(duration, 0f, $"frame {i}");
                total += duration;
                if (i < CornettoSpriteAnimation.FireFrameIndex) windup += duration;
            }

            Assert.AreEqual(CornettoSpriteAnimation.WindupDuration, windup, 0.0001f);
            Assert.AreEqual(total, CornettoSpriteAnimation.AttackDuration, 0.0001f);
            Assert.Less(total, AssetDatabase.LoadAssetAtPath<OperatorData>(DataPath).attackInterval,
                "The animation fits inside the attack interval.");
            Assert.AreEqual(0f, CornettoSpriteAnimation.GetAttackFrameDuration(CornettoSpriteAnimation.AttackFrameCount), 0.0001f);
        }

        [Test]
        public void Fire_ShowsTheFlashFrameAndPutsTheMuzzleAboveAndInFrontOfTheBody()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            objects.Add(instance);
            instance.transform.position = new Vector3(4f, 5f, 0f);
            var animation = instance.GetComponent<CornettoSpriteAnimation>();
            TestUtility.CallAwake(animation); // edit mode does not run Awake, which finds the SpriteRenderer
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();

            animation.BeginAttack(CornettoSpriteAnimation.WindupDuration);
            Assert.IsTrue(animation.IsWindingUp);
            Assert.AreSame(animation.AttackFrames[0], spriteRenderer.sprite);

            animation.Fire();
            Assert.IsTrue(animation.IsRecovering);
            Assert.AreSame(animation.AttackFrames[CornettoSpriteAnimation.FireFrameIndex], spriteRenderer.sprite);

            // The art faces left: the tube's mouth is 10 px left of and 16 px above the pivot; mirrored for Right
            Assert.AreEqual(new Vector3(4f - 10f / 32f, 5f + 16f / 32f, 0f), animation.GetMuzzleWorldPosition());
            spriteRenderer.flipX = true;
            Assert.AreEqual(new Vector3(4f + 10f / 32f, 5f + 16f / 32f, 0f), animation.GetMuzzleWorldPosition());
        }

        [Test]
        public void Prefab_HasTheScreechFramesWithTheBodyOnThePivot()
        {
            var animation = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<CornettoSpriteAnimation>();
            Assert.AreEqual(CornettoSpriteAnimation.ScreechFrameCount, animation.ScreechFrames.Length);
            Assert.IsTrue(animation.HasScreechAnimation);

            // 96x56 frames with his 48x32 body at the bottom centre: the same body position as the idle art
            foreach (Sprite frame in animation.ScreechFrames)
            {
                Assert.AreEqual(new Vector2(96f, 56f), frame.rect.size);
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(new Vector2(48f, 16f), frame.pivot);
            }
        }

        [Test]
        public void ScreechTiming_WindupEndsOnTheFrameTheWavesLeave()
        {
            Assert.AreEqual(6, CornettoSpriteAnimation.ScreechFrameIndex);

            float windup = 0f;
            float total = 0f;
            for (int i = 0; i < CornettoSpriteAnimation.ScreechFrameCount; i++)
            {
                float duration = CornettoSpriteAnimation.GetScreechFrameDuration(i);
                Assert.Greater(duration, 0f, $"frame {i}");
                total += duration;
                if (i < CornettoSpriteAnimation.ScreechFrameIndex) windup += duration;
            }

            Assert.AreEqual(CornettoSpriteAnimation.ScreechWindupDuration, windup, 0.0001f);
            Assert.AreEqual(total, CornettoSpriteAnimation.ScreechDuration, 0.0001f);
            Assert.Less(total, AssetDatabase.LoadAssetAtPath<OperatorData>(DataPath).attackInterval);
            Assert.AreEqual(CornettoSpriteAnimation.ScreechWindupDuration, CornettoSpriteAnimation.GetWindupDuration(true), 0.0001f);
            Assert.AreEqual(CornettoSpriteAnimation.WindupDuration, CornettoSpriteAnimation.GetWindupDuration(false), 0.0001f);
        }

        [Test]
        public void ScreechAnimation_PlaysTheSirenFrames_ButOnlyWhenAsked()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            objects.Add(instance);
            var animation = instance.GetComponent<CornettoSpriteAnimation>();
            TestUtility.CallAwake(animation);
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();

            animation.BeginAttack(CornettoSpriteAnimation.ScreechWindupDuration, true);
            Assert.IsTrue(animation.IsScreeching);
            Assert.AreSame(animation.ScreechFrames[0], spriteRenderer.sprite);
            animation.Fire(true);
            Assert.AreSame(animation.ScreechFrames[CornettoSpriteAnimation.ScreechFrameIndex], spriteRenderer.sprite);

            animation.CancelAttack();
            animation.BeginAttack(CornettoSpriteAnimation.WindupDuration);
            Assert.IsFalse(animation.IsScreeching);
            Assert.AreSame(animation.AttackFrames[0], spriteRenderer.sprite);

            // With no wind-up, Fire picks the animation itself
            animation.CancelAttack();
            animation.Fire(true);
            Assert.AreSame(animation.ScreechFrames[CornettoSpriteAnimation.ScreechFrameIndex], spriteRenderer.sprite);

            // Without the siren sheet the 4th attack plays the mortar animation
            animation.CancelAttack();
            animation.ConfigureScreech(null);
            animation.Fire(true);
            Assert.AreSame(animation.AttackFrames[CornettoSpriteAnimation.FireFrameIndex], spriteRenderer.sprite);
        }

        // ---------------------------------------------------------------------------------------------
        // Range
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Range_SkipsTheTwoTilesInFront_ThenCoversAThreeByThreeSquare()
        {
            // He stands on (0, 1) facing right: his square is x 3 to 5, y 0 to 2
            for (int x = 1; x <= 2; x++)
                Assert.IsFalse(TargetsEnemyAt(x, 1), $"{x} tile(s) in front is the dead zone.");

            foreach (int x in new[] { 3, 4, 5 })
                foreach (int y in new[] { 0, 1, 2 })
                    Assert.IsTrue(TargetsEnemyAt(x, y), $"({x}, {y}) is inside the square.");

            Assert.IsFalse(TargetsEnemyAt(6, 1), "6 tiles in front is out of range.");
            Assert.IsFalse(TargetsEnemyAt(0, 0), "Nothing behind or beside him.");
        }

        /// <summary>Puts one enemy on the cell, sees whether he would shoot it, then parks it out of range.</summary>
        private bool TargetsEnemyAt(int x, int y)
        {
            EnemyBase enemy = CreateEnemy(x, y);
            bool targeted = FindTarget() == enemy;
            enemy.transform.position = gridManager.GridToWorldPosition(9, 0);
            return targeted;
        }

        [Test]
        public void ItAimsAtFlyersFirst()
        {
            CreateEnemy(4);
            EnemyBase flyer = CreateEnemy(5, 1, EnemyMovementType.Air);
            Assert.AreSame(flyer, FindTarget());
        }

        // ---------------------------------------------------------------------------------------------
        // The blast
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void Blast_HitsTheLandingTileAndTheTilesBesideIt_ForPhysicalDamage()
        {
            EnemyBase center = CreateEnemy(4);
            EnemyBase beside = CreateEnemy(5);
            EnemyBase diagonal = CreateEnemy(5, 2);
            EnemyBase far = CreateEnemy(6);
            int fullHP = center.CurrentHP;

            cornetto.ApplyBlast(center.transform.position, CornettoOperator.BlastRadiusTiles * gridManager.CellSize);

            int expected = CornettoOperator.GetBlastDamage(cornetto.CurrentATK, center.CurrentDEF);
            Assert.Greater(expected, 0);
            Assert.AreEqual(fullHP - expected, center.CurrentHP);
            Assert.AreEqual(fullHP - expected, beside.CurrentHP);
            Assert.AreEqual(fullHP, diagonal.CurrentHP, "The diagonal is just outside the blast.");
            Assert.AreEqual(fullHP, far.CurrentHP);
        }

        [Test]
        public void Blast_GrowsToTheWhole3x3SquareAtFourStars()
        {
            Assert.IsFalse(cornetto.HasSecondUpgrade);
            Assert.AreEqual(CornettoOperator.BlastRadiusTiles, cornetto.BlastRadiusInTiles);
            SetRarity(OperatorRarity.Star4);
            Assert.IsTrue(cornetto.HasSecondUpgrade);
            Assert.AreEqual(CornettoOperator.UpgradedBlastRadiusTiles, cornetto.BlastRadiusInTiles);

            EnemyBase center = CreateEnemy(4);
            EnemyBase diagonal = CreateEnemy(5, 2);
            EnemyBase beside = CreateEnemy(3);
            EnemyBase twoAway = CreateEnemy(6);
            int fullHP = center.CurrentHP;

            cornetto.ApplyBlast(center.transform.position, cornetto.BlastRadiusInTiles * gridManager.CellSize);

            int expected = CornettoOperator.GetBlastDamage(cornetto.CurrentATK, center.CurrentDEF);
            Assert.AreEqual(fullHP - expected, center.CurrentHP);
            Assert.AreEqual(fullHP - expected, beside.CurrentHP);
            Assert.AreEqual(fullHP - expected, diagonal.CurrentHP, "The diagonals are inside the 3x3 square.");
            Assert.AreEqual(fullHP, twoAway.CurrentHP, "Two tiles out is still safe.");
        }

        [Test]
        public void Blast_DamageFollowsTheFormula()
        {
            Assert.AreEqual(Mathf.Max(110 - 10, Mathf.RoundToInt(110 * 0.05f)), CornettoOperator.GetBlastDamage(110, 10));
            Assert.AreEqual(Mathf.RoundToInt(110 * 0.05f), CornettoOperator.GetBlastDamage(110, 500), "Never below 5%.");
        }

        // ---------------------------------------------------------------------------------------------
        // Every 4th attack: the screech
        // ---------------------------------------------------------------------------------------------

        private static int ShellCount() => Object.FindObjectsByType<CornettoMortarShell>().Length;

        [Test]
        public void EveryFourthAttack_IsAScreechInsteadOfAShell()
        {
            Assert.AreEqual(4, CornettoOperator.AttacksPerScreech);
            EnemyBase target = CreateEnemy(4);

            for (int attack = 1; attack <= 3; attack++)
            {
                Assert.IsFalse(cornetto.IsNextAttackScreech);
                cornetto.Attack(target);
                Assert.AreEqual(attack, cornetto.AttacksSinceScreech);
                Assert.AreEqual(attack, ShellCount(), "A shell for each of the first three.");
            }

            int hpBefore = target.CurrentHP;
            Assert.IsTrue(cornetto.IsNextAttackScreech);
            cornetto.Attack(target);
            Assert.AreEqual(0, cornetto.AttacksSinceScreech, "The screech resets the count.");
            Assert.AreEqual(3, ShellCount(), "The 4th attack fires no shell.");
            Assert.Less(target.CurrentHP, hpBefore, "It still hurts the target at once.");

            Assert.IsFalse(cornetto.IsNextAttackScreech);
            cornetto.Attack(target);
            Assert.AreEqual(1, cornetto.AttacksSinceScreech);
            Assert.AreEqual(4, ShellCount());
        }

        [Test]
        public void Screech_HitsEveryEnemyInTheRangeGridForReducedDamage_AndNothingOutsideIt()
        {
            // He stands on (0, 1) facing right: the grid is x 3 to 5, y 0 to 2. These two are far apart (no blast reaches both).
            EnemyBase near = CreateEnemy(3, 0);
            EnemyBase corner = CreateEnemy(5, 2);
            EnemyBase deadZone = CreateEnemy(2, 1);
            EnemyBase beyond = CreateEnemy(6, 1);
            int fullHP = near.CurrentHP;

            Assert.AreEqual(2, cornetto.ApplyScreech());

            int expected = CornettoOperator.GetScreechDamage(cornetto.CurrentATK, near.CurrentDEF);
            Assert.Greater(expected, 0);
            Assert.AreEqual(fullHP - expected, near.CurrentHP, "Ground enemies are hurt too.");
            Assert.AreEqual(fullHP - expected, corner.CurrentHP);
            Assert.AreEqual(fullHP, deadZone.CurrentHP);
            Assert.AreEqual(fullHP, beyond.CurrentHP);
            Assert.IsFalse(near.IsGrounded, "Ground enemies are not knocked down.");
            Assert.IsFalse(near.IsStunned);
        }

        [Test]
        public void Screech_DealsLessThanAShell()
        {
            Assert.AreEqual(0.5f, CornettoOperator.ScreechDamageMultiplier);
            Assert.Less(CornettoOperator.GetScreechDamage(85, 6), CornettoOperator.GetBlastDamage(85, 6));
            Assert.AreEqual(DamageCalculator.CalculateDamage(Mathf.RoundToInt(85 * 0.5f), 6), CornettoOperator.GetScreechDamage(85, 6));
        }

        [Test]
        public void Screech_GroundsAndStunsEveryFlyerInTheRangeGrid()
        {
            EnemyBase flyerA = CreateEnemy(3, 0, EnemyMovementType.Air);
            EnemyBase flyerB = CreateEnemy(5, 2, EnemyMovementType.Air);
            EnemyBase farFlyer = CreateEnemy(8, 1, EnemyMovementType.Air);
            EnemyBase grunt = CreateEnemy(4, 1);

            cornetto.ApplyScreech();

            foreach (EnemyBase flyer in new[] { flyerA, flyerB })
            {
                Assert.IsTrue(flyer.IsGrounded);
                Assert.IsTrue(flyer.IsStunned);
            }

            Assert.IsFalse(farFlyer.IsGrounded, "Only flyers in his range fall.");
            Assert.IsFalse(grunt.IsGrounded);
            Assert.IsFalse(grunt.IsStunned);
        }

        private void SetRarity(OperatorRarity rarity) =>
            typeof(OperatorBase).GetField("currentRarity", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(cornetto, rarity);

        [Test]
        public void Screech_DoesNotSlowAnyoneAtTwoStars()
        {
            Assert.IsFalse(cornetto.HasFirstUpgrade);
            EnemyBase grunt = CreateEnemy(4, 1);
            float speed = grunt.CurrentMoveSpeed;

            cornetto.ApplyScreech();

            Assert.AreEqual(speed, grunt.CurrentMoveSpeed, 0.0001f);
        }

        [Test]
        public void Screech_SlowsTheGroundEnemiesInRangeFromThreeStars_ButNotThoseOutsideOrTheFlyers()
        {
            SetRarity(OperatorRarity.Star3);
            Assert.IsTrue(cornetto.HasFirstUpgrade);
            EnemyBase grunt = CreateEnemy(4, 1);
            EnemyBase outside = CreateEnemy(8, 1);
            EnemyBase flyer = CreateEnemy(5, 0, EnemyMovementType.Air);
            float speed = grunt.CurrentMoveSpeed;
            float flyerSpeed = flyer.CurrentMoveSpeed;

            cornetto.ApplyScreech();

            Assert.AreEqual(speed * CornettoOperator.ScreechSlowMultiplier, grunt.CurrentMoveSpeed, 0.0001f);
            Assert.IsFalse(grunt.IsStunned, "A slow, not a stun.");
            Assert.AreEqual(Color.white, grunt.GetComponent<SpriteRenderer>().color, "No blue chill tint.");
            Assert.IsNull(grunt.transform.Find("IceStatusVisual"), "No frost: he has no ice powers.");
            Assert.AreEqual(speed, outside.CurrentMoveSpeed, 0.0001f);
            Assert.IsTrue(flyer.IsGrounded, "Flyers still fall.");
            Assert.AreEqual(flyerSpeed, flyer.CurrentMoveSpeed, 0.0001f, "Flyers are knocked down, not slowed.");
        }

        [Test]
        public void ScreechSlow_WearsOffAfterItsDuration()
        {
            SetRarity(OperatorRarity.Star3);
            EnemyBase grunt = CreateEnemy(4, 1);
            float speed = grunt.CurrentMoveSpeed;

            cornetto.ApplyScreech();
            Tick(grunt, CornettoOperator.ScreechSlowSeconds - 0.5f);
            Assert.AreEqual(speed * CornettoOperator.ScreechSlowMultiplier, grunt.CurrentMoveSpeed, 0.0001f);

            Tick(grunt, 1f);
            Assert.AreEqual(speed, grunt.CurrentMoveSpeed, 0.0001f);
        }

        [Test]
        public void PlainSlow_StacksWithChill_AndLeavesNoTint()
        {
            EnemyBase grunt = CreateEnemy(4, 1);
            float speed = grunt.CurrentMoveSpeed;

            grunt.ApplyChill(1f, 0.5f, 3f, 1000f, 0f);
            grunt.ApplyPlainSlow(0.75f, 1f);
            Assert.AreEqual(speed * 0.5f * 0.75f, grunt.CurrentMoveSpeed, 0.0001f);

            Tick(grunt, 1.5f); // the plain slow is over, the chill is not
            Assert.AreEqual(speed * 0.5f, grunt.CurrentMoveSpeed, 0.0001f);
            Tick(grunt, 2f);
            Assert.AreEqual(speed, grunt.CurrentMoveSpeed, 0.0001f);
        }

        [Test]
        public void SecondUpgrade_AddsTwentyFivePercentDamage_AndTenPercentAttackSpeed()
        {
            int atk = cornetto.CurrentATK;
            float interval = cornetto.GetAttackInterval();
            Assert.IsFalse(cornetto.HasSecondUpgrade);

            SetRarity(OperatorRarity.Star4);

            Assert.AreEqual(Mathf.RoundToInt(atk * 1.25f), cornetto.CurrentATK);
            Assert.AreEqual(interval / 1.1f, cornetto.GetAttackInterval(), 0.0001f);
            Assert.Greater(cornetto.CurrentATK, atk);
        }

        [Test]
        public void SecondUpgrade_ShellsAndScreechUseTheBoostedATK()
        {
            SetRarity(OperatorRarity.Star4);
            EnemyBase grunt = CreateEnemy(4, 1);
            int fullHP = grunt.CurrentHP;

            cornetto.ApplyScreech();

            Assert.AreEqual(fullHP - CornettoOperator.GetScreechDamage(cornetto.CurrentATK, grunt.CurrentDEF), grunt.CurrentHP);
        }

        [Test]
        public void ShellBlast_NeverSlows()
        {
            SetRarity(OperatorRarity.Star3);
            EnemyBase grunt = CreateEnemy(4, 1);
            float speed = grunt.CurrentMoveSpeed;

            cornetto.ApplyBlast(grunt.transform.position, CornettoOperator.BlastRadiusTiles * gridManager.CellSize);

            Assert.AreEqual(speed, grunt.CurrentMoveSpeed, 0.0001f);
        }

        [Test]
        public void ShellBlast_DoesNotKnockFlyersDown()
        {
            EnemyBase flyer = CreateEnemy(4, 1, EnemyMovementType.Air);
            int fullHP = flyer.CurrentHP;

            cornetto.ApplyBlast(flyer.transform.position, CornettoOperator.BlastRadiusTiles * gridManager.CellSize);

            Assert.Less(flyer.CurrentHP, fullHP, "It still takes the damage.");
            Assert.IsFalse(flyer.IsGrounded);
            Assert.IsFalse(flyer.IsStunned);
        }

        [Test]
        public void AKnockedDownFlyer_TakesOffAgainWhenTheStunEnds()
        {
            EnemyBase flyer = CreateEnemy(4, 1, EnemyMovementType.Air);
            Assert.IsTrue(flyer.KnockDown(CornettoOperator.KnockdownSeconds));
            Assert.IsTrue(flyer.IsGrounded);

            Tick(flyer, CornettoOperator.KnockdownSeconds - 0.1f);
            Assert.IsTrue(flyer.IsGrounded);
            Assert.IsTrue(flyer.IsStunned);

            Tick(flyer, 0.2f);
            Assert.IsFalse(flyer.IsGrounded);
            Assert.IsFalse(flyer.IsStunned);
        }

        [Test]
        public void GroundEnemiesCannotBeKnockedDown()
        {
            EnemyBase grunt = CreateEnemy(4);
            Assert.IsFalse(grunt.KnockDown(2f));
            Assert.IsFalse(grunt.IsGrounded);
            Assert.IsFalse(grunt.IsStunned);
        }

        [Test]
        public void WhileDown_GroundMeleeOperatorsCanHitTheFlyer_AndOnlyThen()
        {
            var guardData = ScriptableObject.CreateInstance<OperatorData>();
            guardData.operatorName = "TestGuard";
            guardData.operatorClass = OperatorClass.Guard;
            guardData.position = OperatorPosition.Melee;
            guardData.baseATK = 60;
            guardData.attackInterval = 1f;
            assets.Add(guardData);
            var guardObject = new GameObject("TestGuard");
            objects.Add(guardObject);
            var guard = guardObject.AddComponent<GuardOperator>();
            guard.Initialize(guardData, OperatorRarity.Star1, OperatorFacing.Right);

            EnemyBase flyer = CreateEnemy(4, 1, EnemyMovementType.Air);
            int fullHP = flyer.CurrentHP;
            Assert.IsFalse(guard.CanAttackTarget(flyer), "A flyer in the air is out of a guard's reach.");
            Assert.IsFalse(flyer.TryTakeAttackDamage(50, DamageType.Physical, guard));
            Assert.AreEqual(fullHP, flyer.CurrentHP);

            flyer.KnockDown(2f);
            Assert.IsTrue(flyer.IsWithinMeleeReach);
            Assert.IsTrue(guard.CanAttackTarget(flyer), "Lying on the ground it can be attacked.");
            Assert.IsTrue(flyer.TryTakeAttackDamage(50, DamageType.Physical, guard));
            Assert.Less(flyer.CurrentHP, fullHP);

            Tick(flyer, 3f);
            Assert.IsFalse(flyer.IsWithinMeleeReach);
            Assert.IsFalse(guard.CanAttackTarget(flyer), "Back in the air, out of reach again.");
        }
    }
}
