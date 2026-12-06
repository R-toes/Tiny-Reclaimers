using NUnit.Framework;
using TrashTD.Enemies;
using UnityEditor;
using UnityEngine;

namespace TrashTD.Tests
{
    public class GruntSpriteAnimationTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Enemies/Prefab_Enemy_Grunt.prefab";
        private const string SheetPath = "Assets/_Project/Art/Enemies/Trash Bag/Trash Bag Enemy Sheet.png";

        [Test]
        public void SludgeGruntSheet_IsSlicedIntoFourFramesOfThirtyTwoPixels()
        {
            int count = 0;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(SheetPath))
            {
                if (!(asset is Sprite sprite)) continue;
                count++;
                Assert.AreEqual(32f, sprite.rect.width, sprite.name);
                Assert.AreEqual(32f, sprite.rect.height, sprite.name);
            }
            Assert.AreEqual(4, count, "the sheet has four frames");
        }

        [Test]
        public void Prefab_PlaysAllFourFramesOfTheSheetInOrder()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GruntSpriteAnimation animation = prefab.GetComponent<GruntSpriteAnimation>();
            Assert.IsNotNull(animation);
            Assert.AreEqual(4, animation.Frames.Length);
            for (int i = 0; i < animation.Frames.Length; i++)
            {
                Assert.IsNotNull(animation.Frames[i], "frame " + i);
                Assert.AreEqual(i * 32f, animation.Frames[i].rect.x, "frame " + i + " is cell " + i + " of the sheet");
                Assert.AreEqual(AssetDatabase.GetAssetPath(animation.Frames[i]), SheetPath);
            }
            Assert.AreEqual(animation.Frames[0], prefab.GetComponent<SpriteRenderer>().sprite, "it starts on frame 0");
            Assert.Greater(animation.FrameDuration, 0f);
        }

        [Test]
        public void AnyFrameCountFromTwoUpIsValid_ButNotFewerOrMissingOnes()
        {
            Sprite a = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
            Sprite b = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
            try
            {
                Assert.IsFalse(GruntSpriteAnimation.HasValidFrames(null));
                Assert.IsFalse(GruntSpriteAnimation.HasValidFrames(new[] { a }));
                Assert.IsFalse(GruntSpriteAnimation.HasValidFrames(new[] { a, null }));
                Assert.IsTrue(GruntSpriteAnimation.HasValidFrames(new[] { a, b }));
                Assert.IsTrue(GruntSpriteAnimation.HasValidFrames(new[] { a, b, a }));
                Assert.IsTrue(GruntSpriteAnimation.HasValidFrames(new[] { a, b, a, b }));
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }
    }
}
