using NUnit.Framework;
using TrashTD.Data;
using TrashTD.Operators;
using UnityEditor;
using UnityEngine;

namespace TrashTD.Tests
{
    public class QihouAttackAnimationTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Operators/Prefab_OP_Qihou.prefab";
        [Test]
        public void Prefab_UsesCenteredIdleAndAttackFramesAtSamePixelsPerUnit()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab);

            var animation = prefab.GetComponent<QihouSpriteAnimation>();
            Assert.IsNotNull(animation);
            Assert.IsNull(prefab.GetComponent<OperatorSpriteAnimation>());
            Assert.AreEqual(8, animation.Frames.Length);
            Assert.AreEqual(QihouSpriteAnimation.AttackFrameCount, animation.AttackFrames.Length);

            foreach (Sprite frame in animation.Frames)
            {
                Assert.AreEqual(32f, frame.rect.width);
                Assert.AreEqual(32f, frame.rect.height);
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(new Vector2(16f, 16f), frame.pivot);
            }

            foreach (Sprite frame in animation.AttackFrames)
            {
                Assert.AreEqual(64f, frame.rect.width);
                Assert.AreEqual(32f, frame.rect.height);
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(new Vector2(46f, 16f), frame.pivot);
            }
        }

        [Test]
        public void Strike_DisplaysSixthAttackFrameAtAttackStart()
        {
            Assert.AreEqual(5, QihouSpriteAnimation.StrikeFrameIndex);
            Assert.AreEqual(0.35f, QihouSpriteAnimation.WindupDuration, 0.0001f);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            var animation = instance.GetComponent<QihouSpriteAnimation>();
            TestUtility.CallAwake(animation); // edit mode does not run Awake, which finds the SpriteRenderer
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();

            animation.BeginAttack(QihouSpriteAnimation.WindupDuration);
            Assert.IsTrue(animation.IsWindingUp);
            Assert.AreSame(animation.AttackFrames[0], spriteRenderer.sprite);

            animation.Strike();
            Assert.IsFalse(animation.IsWindingUp);
            Assert.IsTrue(animation.IsRecovering);
            Assert.AreEqual(QihouSpriteAnimation.StrikeFrameIndex, animation.CurrentAttackFrame);
            Assert.AreSame(animation.AttackFrames[5], spriteRenderer.sprite);

            Object.DestroyImmediate(instance);
        }

        [Test]
        public void AttackFrameTiming_MatchesRequestedDurationsAndKeepsStrikeAtFrameFive()
        {
            float[] expectedDurations =
            {
                0.10f, 0.10f, 0.05f, 0.05f, 0.05f, 0.05f,
                0.05f, 0.05f, 0.03f, 0.04f, 0.10f
            };

            float totalDuration = 0f;
            float windupDuration = 0f;
            for (int i = 0; i < expectedDurations.Length; i++)
            {
                Assert.AreEqual(expectedDurations[i], QihouSpriteAnimation.GetAttackFrameDuration(i), 0.0001f);
                totalDuration += expectedDurations[i];
                if (i < QihouSpriteAnimation.StrikeFrameIndex)
                    windupDuration += expectedDurations[i];
            }

            Assert.AreEqual(0.67f, totalDuration, 0.0001f);
            Assert.AreEqual(totalDuration, QihouSpriteAnimation.AttackDuration, 0.0001f);
            Assert.AreEqual(QihouSpriteAnimation.WindupDuration, windupDuration, 0.0001f);
            Assert.AreEqual(0f, QihouSpriteAnimation.GetAttackFrameDuration(expectedDurations.Length), 0.0001f);
        }

        [Test]
        public void StrikePoint_IsAtThePawAndMirrorsWithFacing()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            instance.transform.position = new Vector3(4f, 5f, 0f);
            var animation = instance.GetComponent<QihouSpriteAnimation>();
            TestUtility.CallAwake(animation); // edit mode does not run Awake, which finds the SpriteRenderer
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();

            animation.Strike();
            Assert.AreEqual(new Vector3(4f - 24f / 32f, 5f + 4f / 32f, 0f),
                animation.GetStrikePointWorldPosition());

            spriteRenderer.flipX = true;
            Assert.AreEqual(new Vector3(4f + 24f / 32f, 5f + 4f / 32f, 0f),
                animation.GetStrikePointWorldPosition());

            Object.DestroyImmediate(instance);
        }

        [TestCase(OperatorFacing.Up, 16f, 9f, 23f)]
        [TestCase(OperatorFacing.Down, 24f, 22f, 17f)]
        public void VerticalFacing_PlaysItsOwnDrawingFromThePaw(OperatorFacing facing, float pivotY, float pawX, float pawY)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            var animation = instance.GetComponent<QihouSpriteAnimation>();
            TestUtility.CallAwake(animation); // edit mode does not run Awake, which finds the SpriteRenderer
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();
            Sprite[] frames = facing == OperatorFacing.Up ? animation.AttackUpFrames : animation.AttackDownFrames;

            Assert.AreEqual(QihouSpriteAnimation.AttackFrameCount, frames.Length);
            foreach (Sprite frame in frames)
            {
                Assert.AreEqual(new Vector2(32f, 64f), frame.rect.size);
                Assert.AreEqual(32f, frame.pixelsPerUnit);
                Assert.AreEqual(new Vector2(17f, pivotY), frame.pivot);
            }

            animation.BeginAttack(QihouSpriteAnimation.WindupDuration, facing);
            Assert.AreEqual(facing, animation.ActiveAttackView);
            Assert.AreSame(frames[0], spriteRenderer.sprite);

            animation.Strike(facing);
            Assert.AreSame(frames[QihouSpriteAnimation.StrikeFrameIndex], spriteRenderer.sprite);
            Assert.AreEqual(new Vector3((pawX - 17f) / 32f, (pawY - pivotY) / 32f, 0f),
                animation.GetStrikePointWorldPosition());

            // A strike with no wind-up picks the drawing itself
            animation.CancelAttack();
            animation.Strike(OperatorFacing.Left);
            Assert.AreSame(animation.AttackFrames[QihouSpriteAnimation.StrikeFrameIndex], spriteRenderer.sprite);

            // Without the sheet, that facing uses the side strike
            animation.ConfigureDirectionalAttacks(null, null);
            Assert.AreEqual(OperatorFacing.Left, animation.ResolveAttackView(facing));

            Object.DestroyImmediate(instance);
        }

        [TestCase(OperatorRarity.Star1, 4)]
        [TestCase(OperatorRarity.Star2, 3)]
        [TestCase(OperatorRarity.Star3, 2)]
        [TestCase(OperatorRarity.Star4, 2)]
        [TestCase(OperatorRarity.Star5, 2)]
        public void KnockbackStats_ScaleWithRarity(OperatorRarity rarity, int expectedHits)
        {
            var gameObject = new GameObject("QihouKnockbackFrequencyTest");
            var qihou = gameObject.AddComponent<QihouOperator>();
            var data = ScriptableObject.CreateInstance<OperatorData>();

            qihou.Initialize(data, rarity);

            Assert.AreEqual(expectedHits, qihou.HitsPerKnockback);
            Assert.AreEqual(rarity >= OperatorRarity.Star3 ? 2 : 1, qihou.KnockbackDistance);

            Object.DestroyImmediate(data);
            Object.DestroyImmediate(gameObject);
        }

        // The drawing follows where the enemy is, not the way he was placed

        [TestCase(0f, 2f, OperatorFacing.Up)]
        [TestCase(0f, -2f, OperatorFacing.Down)]
        [TestCase(2f, 0f, OperatorFacing.Right)]
        [TestCase(-2f, 0f, OperatorFacing.Left)]
        [TestCase(2f, 1f, OperatorFacing.Right)]
        [TestCase(-1f, 2f, OperatorFacing.Up)]
        [TestCase(1f, -1f, OperatorFacing.Right)] // a tie reads as beside him
        public void FacingToward_IsTheSideOrEndTheEnemyIsOn(float dx, float dy, OperatorFacing expected)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            instance.transform.position = new Vector3(4f, 5f, 0f);
            var qihou = instance.GetComponent<QihouOperator>();
            qihou.SetFacing(OperatorFacing.Up); // placed facing up, which must not matter

            Assert.AreEqual(expected, qihou.GetFacingToward(instance.transform.position + new Vector3(dx, dy, 0f)));

            Object.DestroyImmediate(instance);
        }

        [Test]
        public void FacingToward_UsesThePlacementOnlyWhenTheEnemyIsOnTopOfHim()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            var qihou = instance.GetComponent<QihouOperator>();
            qihou.SetFacing(OperatorFacing.Down);

            Assert.AreEqual(OperatorFacing.Down, qihou.GetFacingToward(instance.transform.position));

            Object.DestroyImmediate(instance);
        }

        [Test]
        public void SideStrike_IsMirroredForTheEnemysSide_NotThePlacement()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            var animation = instance.GetComponent<QihouSpriteAnimation>();
            TestUtility.CallAwake(animation);
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();
            instance.GetComponent<QihouOperator>().SetFacing(OperatorFacing.Right); // placed facing right: idle is mirrored
            Assert.IsTrue(spriteRenderer.flipX);

            animation.BeginAttack(QihouSpriteAnimation.WindupDuration, OperatorFacing.Left); // the enemy is on his left
            Assert.IsFalse(spriteRenderer.flipX, "An enemy on the left is hit with the left-facing drawing.");

            animation.CancelAttack();
            Assert.IsTrue(spriteRenderer.flipX, "Idle goes back to the way he was placed.");

            animation.BeginAttack(QihouSpriteAnimation.WindupDuration, OperatorFacing.Right);
            Assert.IsTrue(spriteRenderer.flipX);

            Object.DestroyImmediate(instance);
        }

        [Test]
        public void SideStrike_AgainstAnEnemyOnTheOtherSide_IsMirroredEvenWhenPlacedFacingLeft()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var instance = Object.Instantiate(prefab);
            var animation = instance.GetComponent<QihouSpriteAnimation>();
            TestUtility.CallAwake(animation);
            var spriteRenderer = instance.GetComponent<SpriteRenderer>();
            instance.GetComponent<QihouOperator>().SetFacing(OperatorFacing.Left);
            Assert.IsFalse(spriteRenderer.flipX);

            animation.BeginAttack(QihouSpriteAnimation.WindupDuration, OperatorFacing.Right);
            Assert.IsTrue(spriteRenderer.flipX);

            animation.CancelAttack();
            Assert.IsFalse(spriteRenderer.flipX);

            Object.DestroyImmediate(instance);
        }
    }
}
