using NUnit.Framework;
using TrashTD.Data;
using TrashTD.Enemies;
using TrashTD.Systems;
using UnityEditor;
using UnityEngine;

namespace TrashTD.Tests
{
    public class RareEnemyLookTests
    {
        private const string DataPath = "Assets/_Project/Data/Enemies/Enemy_Grunt_Sludge.asset";

        private static EnemyData Sludge() => AssetDatabase.LoadAssetAtPath<EnemyData>(DataPath);

        [Test]
        public void SludgeGrunt_HasAFourFrameRareLook_WiderThanTheNormalOne()
        {
            EnemyData data = Sludge();
            Assert.AreEqual(4, data.rareVariantFrames.Length);
            Assert.That(data.rareVariantChance, Is.InRange(0.01f, 0.2f), "rare, but it does happen");

            for (int i = 0; i < data.rareVariantFrames.Length; i++)
            {
                Sprite frame = data.rareVariantFrames[i];
                Assert.IsNotNull(frame, "frame " + i);
                Assert.AreEqual(new Rect(i * 48f, 0f, 48f, 32f), frame.rect);
                Assert.AreEqual(data.sprite.pixelsPerUnit, frame.pixelsPerUnit, "same size on screen as the normal bag");
                // the pivot is on the same body pixel as the normal frame's, so the bag does not jump sideways
                Assert.AreEqual(data.sprite.pivot.x, frame.pivot.x, 0.01f);
                Assert.AreEqual(data.sprite.pivot.y, frame.pivot.y, 0.01f);
                Assert.AreEqual(FilterMode.Point, frame.texture.filterMode);
            }
        }

        [Test]
        public void TheRoll_PicksOnlyTheRareSliceOfSpawns()
        {
            EnemyData data = Sludge();
            Assert.IsTrue(EnemyManager.RollsRareLook(data, 0f));
            Assert.IsTrue(EnemyManager.RollsRareLook(data, data.rareVariantChance - 0.001f));
            Assert.IsFalse(EnemyManager.RollsRareLook(data, data.rareVariantChance + 0.001f));
            Assert.IsFalse(EnemyManager.RollsRareLook(data, 1f));
        }

        [Test]
        public void EnemiesWithoutARareLook_NeverRollIt()
        {
            var plain = ScriptableObject.CreateInstance<EnemyData>();
            try
            {
                Assert.IsFalse(EnemyManager.RollsRareLook(plain, 0f));
                plain.rareVariantChance = 1f;
                Assert.IsFalse(EnemyManager.RollsRareLook(plain, 0f), "a chance without frames does nothing");
                Assert.IsFalse(EnemyManager.RollsRareLook(null, 0f));
            }
            finally
            {
                Object.DestroyImmediate(plain);
            }
        }

        [Test]
        public void ApplyingTheLook_SwapsTheWalkCycleAndKeepsEffectsOnTheBag()
        {
            EnemyData data = Sludge();
            GameObject enemyObject = Object.Instantiate(data.enemyPrefab);
            try
            {
                EnemyBase enemy = enemyObject.GetComponent<EnemyBase>();
                GruntSpriteAnimation walk = enemyObject.GetComponent<GruntSpriteAnimation>();

                EnemyManager.ApplyRareLook(enemy, data);

                CollectionAssert.AreEqual(data.rareVariantFrames, walk.Frames);
                Assert.AreEqual(data.rareVariantFrames[0], enemyObject.GetComponent<SpriteRenderer>().sprite);
                Assert.IsTrue(enemy.AnchorVisualsOnPivot);
                Assert.AreEqual(enemyObject.transform.position, enemy.VisualPosition, "not dragged out toward the arm");
            }
            finally
            {
                Object.DestroyImmediate(enemyObject);
            }
        }
    }
}
