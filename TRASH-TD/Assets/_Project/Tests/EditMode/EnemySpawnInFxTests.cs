using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using TrashTD.Combat;
using TrashTD.Data;
using TrashTD.Enemies;
using TrashTD.Systems;

namespace TrashTD.Tests
{
    /// <summary>
    /// The enemy spawn-in effect. Reading the sprite and drawing the overlay only run in play mode, so these tests cover what can
    /// be checked without it: the length by enemy size, which renderer is treated as the enemy's body, and that nothing is
    /// created in edit mode. How it looks is for Play mode.
    /// </summary>
    public class EnemySpawnInFxTests
    {
        [Test]
        public void BiggerEnemiesTakeLongerToArrive_WithinTheLimits()
        {
            Assert.AreEqual(EnemySpawnInFx.MinSeconds, EnemySpawnInFx.GetDuration(16f), 0.0001f, "small sprites are clamped to the shortest");
            Assert.AreEqual(EnemySpawnInFx.MinSeconds, EnemySpawnInFx.GetDuration(32f), 0.0001f);
            Assert.AreEqual(EnemySpawnInFx.MaxSeconds, EnemySpawnInFx.GetDuration(128f), 0.0001f);
            Assert.AreEqual(EnemySpawnInFx.MaxSeconds, EnemySpawnInFx.GetDuration(512f), 0.0001f, "bosses are clamped to the longest");

            float previous = 0f;
            for (float pixels = 32f; pixels <= 128f; pixels += 16f)
            {
                float seconds = EnemySpawnInFx.GetDuration(pixels);
                Assert.GreaterOrEqual(seconds, previous);
                previous = seconds;
            }

            Assert.Less(EnemySpawnInFx.MaxSeconds, 0.6f, "never long enough to get in the way of play");
        }

        [Test]
        public void TheBody_IsTheRaisedVisualWhenThereIsOne_OtherwiseTheEnemysOwnRenderer()
        {
            var plain = new GameObject("PlainEnemy");
            var raised = new GameObject("RaisedEnemy");
            try
            {
                SpriteRenderer own = plain.AddComponent<SpriteRenderer>();
                Assert.AreSame(own, EnemySpawnInFx.FindBody(plain));

                // A raised enemy hides its own renderer and draws a child called EnemyVisual
                raised.AddComponent<SpriteRenderer>().enabled = false;
                var visual = new GameObject("EnemyVisual");
                visual.transform.SetParent(raised.transform, false);
                SpriteRenderer raisedRenderer = visual.AddComponent<SpriteRenderer>();
                Assert.AreSame(raisedRenderer, EnemySpawnInFx.FindBody(raised));
            }
            finally
            {
                Object.DestroyImmediate(plain);
                Object.DestroyImmediate(raised);
            }
        }

        [Test]
        public void AnEnemyWithNoRenderer_HasNoBody()
        {
            var empty = new GameObject("NoRenderer");
            try
            {
                Assert.IsNull(EnemySpawnInFx.FindBody(empty));
                Assert.IsNull(EnemySpawnInFx.FindBody(null));
            }
            finally
            {
                Object.DestroyImmediate(empty);
            }
        }

        [Test]
        public void SpawnEnemy_StillSpawnsAnEnemyThatWalks_WithTheSpawnInCallInPlace()
        {
            var managerObject = new GameObject("TestEnemyManager");
            var data = ScriptableObject.CreateInstance<EnemyData>();
            EnemyBase spawned = null;
            try
            {
                EnemyManager manager = TestUtility.AddAwakened<EnemyManager>(managerObject);
                data.enemyName = "Test Grunt";
                data.archetype = EnemyArchetype.Grunt;
                data.baseHP = 100;
                data.baseATK = 10;
                data.moveSpeed = 1f;

                spawned = manager.SpawnEnemy(data, new List<Vector3> { Vector3.zero, Vector3.right }, 0);

                Assert.IsNotNull(spawned);
                Assert.AreEqual(1, manager.ActiveEnemies.Count);
                Assert.IsNull(GameObject.Find("EnemySpawnIn"), "no overlay is created in edit mode");
            }
            finally
            {
                if (spawned != null) Object.DestroyImmediate(spawned.gameObject);
                TestUtility.ClearSingletons();
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void OutsidePlayMode_TheEffectDoesNothing()
        {
            var enemy = new GameObject("TestEnemy");
            Texture2D texture = null;
            Sprite sprite = null;
            try
            {
                var renderer = enemy.AddComponent<SpriteRenderer>();
                texture = new Texture2D(4, 4);
                sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
                renderer.sprite = sprite;

                Assert.DoesNotThrow(() => EnemySpawnInFx.Play(enemy));
                Assert.DoesNotThrow(() => EnemySpawnInFx.Play(null));
                Assert.IsNull(GameObject.Find("EnemySpawnIn"));
                Assert.IsTrue(renderer.enabled, "the enemy's own renderer is never touched");
            }
            finally
            {
                Object.DestroyImmediate(enemy);
                if (sprite != null) Object.DestroyImmediate(sprite);
                if (texture != null) Object.DestroyImmediate(texture);
            }
        }
    }
}
