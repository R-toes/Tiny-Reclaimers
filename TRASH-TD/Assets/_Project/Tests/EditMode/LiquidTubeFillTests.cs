using NUnit.Framework;
using TrashTD.UI;
using UnityEngine;

namespace TrashTD.Tests
{
    public class LiquidTubeFillTests
    {
        private const int W = LiquidTubeFill.Columns;
        private const int H = LiquidTubeFill.Rows;

        private static Color32[] Paint(float level, float time = 0f, float ripple = 0.7f, float slosh = 0f, float sloshAge = 99f)
        {
            var pixels = new Color32[W * H];
            LiquidTubeFill.Paint(pixels, level, time, ripple, slosh, sloshAge);
            return pixels;
        }

        private static int TopRow(Color32[] pixels, int column)
        {
            for (int y = H - 1; y >= 0; y--)
                if (pixels[y * W + column].a != 0) return y;
            return -1;
        }

        [Test]
        public void EmptyTube_IsFullyTransparent()
        {
            foreach (Color32 pixel in Paint(0f)) Assert.AreEqual(0, pixel.a);
        }

        [Test]
        public void FullTube_FillsTheBottomRowAndNeverPastTheTop()
        {
            Color32[] pixels = Paint(1f, 1.3f);
            for (int x = 0; x < W; x++)
            {
                Assert.AreEqual(255, pixels[x].a, "bottom row, column " + x);
                Assert.LessOrEqual(TopRow(pixels, x), H - 1);
                Assert.GreaterOrEqual(TopRow(pixels, x), H - 3, "a full tube reaches (nearly) the top at column " + x);
            }
        }

        [Test]
        public void HalfTube_SurfaceSitsNearHalfWayAndNothingIsAboveIt()
        {
            for (float time = 0f; time < 4f; time += 0.37f)
            {
                Color32[] pixels = Paint(0.5f, time);
                for (int x = 0; x < W; x++)
                {
                    int top = TopRow(pixels, x);
                    Assert.That(top, Is.InRange(H / 2 - 3, H / 2 + 2), "column " + x + " at t=" + time);
                    for (int y = 0; y < top; y++) Assert.AreEqual(255, pixels[y * W + x].a, "hole in the liquid");
                }
            }
        }

        [Test]
        public void Surface_MovesOverTime()
        {
            bool moved = false;
            for (int x = 0; x < W && !moved; x++)
                moved = TopRow(Paint(0.5f, 0f), x) != TopRow(Paint(0.5f, 0.6f), x);
            Assert.IsTrue(moved, "the surface should wobble");
        }

        [Test]
        public void Slosh_TiltsTheSurface()
        {
            // Rocking at its peak: one wall is higher than the other
            float age = Mathf.PI / 20f; // sin(age * 10) = 1
            float left = LiquidTubeFill.SurfaceHeight(0, 0.5f, 0f, 0f, 1f, age);
            float right = LiquidTubeFill.SurfaceHeight(W - 1, 0.5f, 0f, 0f, 1f, age);
            Assert.Greater(Mathf.Abs(left - right), 3f);

            float calmLeft = LiquidTubeFill.SurfaceHeight(0, 0.5f, 0f, 0f, 0f, age);
            float calmRight = LiquidTubeFill.SurfaceHeight(W - 1, 0.5f, 0f, 0f, 0f, age);
            Assert.AreEqual(calmLeft, calmRight, 0.01f, "no slosh and no ripple: a flat surface");
        }

        [Test]
        public void AnyLiquidAtAll_StillShowsItsSurfaceRows()
        {
            Color32[] pixels = Paint(0.01f);
            for (int x = 0; x < W; x++) Assert.GreaterOrEqual(TopRow(pixels, x), 1, "column " + x);
        }

        [Test]
        public void SurfaceHeight_StaysInsideTheTube()
        {
            for (float level = 0f; level <= 1f; level += 0.1f)
                for (int x = 0; x < W; x++)
                {
                    float h = LiquidTubeFill.SurfaceHeight(x, level, 2.1f, 1.6f, 1.4f, 0.1f);
                    Assert.That(h, Is.InRange(0f, H));
                }
        }

        [Test]
        public void Attach_RepaintsFromSetLevel_AndCleansUp()
        {
            var go = new GameObject("liquid", typeof(RectTransform));
            try
            {
                LiquidTubeFill fill = LiquidTubeFill.Attach(go);
                TestUtility.CallAwake(fill);
                fill.SetLevel(0.5f);
                fill.Slosh(1f);
                Assert.IsNotNull(go.GetComponent<UnityEngine.UI.RawImage>().texture);
            }
            finally
            {
                Object.DestroyImmediate(go.GetComponent<UnityEngine.UI.RawImage>().texture); // OnDestroy does not run in edit mode
                Object.DestroyImmediate(go);
            }
        }
    }
}
