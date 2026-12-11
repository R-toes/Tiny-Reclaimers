using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The Lore dossier's picture and cover. The frame fits what it shows: a still image (the zone map, an entry's image) or a
    // site's stage drawn layer by layer as the game draws it (StageArtLayout.GetPicture: no weather, units or lights; Stage 3's
    // background keeps playing). The file's heading and text move up or down under it; a file with no picture has no frame.
    // The cover is a classified folder drawn in code.
    public partial class ReclaimersIntelUI
    {
        private sealed class LorePictureAnimation
        {
            public Image Image;
            public Sprite[] Frames;
            public int Index;
            public float Time;
        }

        private const float LorePictureMaxWidth = DetailWidth - LoreImageMargin * 2f;
        private const float LorePictureMaxHeight = 380f;
        // A site's text is a sentence or two, so its stage may take every pixel of height the card has left above that
        private const float LoreSiteMinBodyHeight = 120f;
        private const float LoreSitePictureMaxHeight =
            GalleryHeight - 32f - LoreSiteMinBodyHeight - LoreHeadingHeight - LoreHeadingGap - LoreImageMargin * 2f - LoreImageTop;
        private const float LoreMinFrameWidth = 320f;
        private const float LoreHeadingGap = 20f;

        private Image loreFrame;
        private RectTransform lorePicture;
        private readonly List<Image> lorePictureLayers = new List<Image>();
        private readonly List<LorePictureAnimation> lorePictureAnimations = new List<LorePictureAnimation>();
        private readonly Dictionary<StageData, StagePicture> loreStagePictures = new Dictionary<StageData, StagePicture>();
        private readonly Dictionary<StageData, Sprite> loreBorderDarkening = new Dictionary<StageData, Sprite>();
        private readonly Dictionary<Sprite, Sprite[]> loreSheetFrames = new Dictionary<Sprite, Sprite[]>();
        private readonly List<Object> loreCreatedObjects = new List<Object>();

        // ─────────────────────────────────────────────────────
        //  Picture
        // ─────────────────────────────────────────────────────

        /// <summary>Shows the file's picture in a frame sized to it.</summary>
        /// <returns>Where the file's heading starts: under the frame, or at the top when there is no picture.</returns>
        private float ShowLorePicture(LoreFile file, bool locked)
        {
            ClearLorePicture();

            StagePicture stagePicture = file != null ? GetStagePicture(file.Stage) : null;
            Sprite still = file != null && stagePicture == null ? file.Image : null;
            Vector2 pixels = stagePicture != null ? stagePicture.PixelSize : still != null ? still.rect.size : Vector2.zero;
            if (pixels.x <= 0f || pixels.y <= 0f)
            {
                loreFrame.gameObject.SetActive(false);
                return LoreImageTop;
            }

            // A site's stage fills all the space its aspect ratio allows (the full width, or the full height left above a short
            // text). Other pictures keep whole-number scales when they are at least twice as small (pixel art stays crisp).
            float maxHeight = stagePicture != null ? LoreSitePictureMaxHeight : LorePictureMaxHeight;
            float scale = Mathf.Min(LorePictureMaxWidth / pixels.x, maxHeight / pixels.y);
            if (stagePicture == null && scale >= 2f) scale = Mathf.Floor(scale);
            Vector2 size = new Vector2(Mathf.Round(pixels.x * scale), Mathf.Round(pixels.y * scale));
            float frameWidth = Mathf.Max(LoreMinFrameWidth, size.x + LoreImageMargin * 2f);
            float frameHeight = size.y + LoreImageMargin * 2f;

            loreFrame.gameObject.SetActive(true);
            PlaceTopLeft(loreFrame.rectTransform, DetailX + (DetailWidth - frameWidth) * 0.5f, LoreImageTop, frameWidth, frameHeight);
            lorePicture.sizeDelta = size;
            loreStamp.gameObject.SetActive(locked);

            Color tint = locked ? LoreLockedImageTint : Color.white;
            if (stagePicture != null) BuildStagePicture(file.Stage, stagePicture, scale, tint);
            else AddLorePictureLayer(still, new Rect(Vector2.zero, still.rect.size), scale, tint);
            return LoreImageTop + frameHeight + LoreHeadingGap;
        }

        private void BuildStagePicture(StageData stage, StagePicture picture, float scale, Color tint)
        {
            foreach (StagePictureLayer layer in picture.Layers)
            {
                if (layer.IsBorderDarkening)
                {
                    Sprite darkening = GetBorderDarkening(stage);
                    if (darkening != null) AddLorePictureLayer(darkening, layer.PixelRect, scale, Color.white);
                    continue;
                }

                Sprite[] frames = layer.FrameSize.x > 0 ? GetSheetFrames(layer.Sprite, layer.FrameSize) : null;
                Image image = AddLorePictureLayer(frames != null ? frames[0] : layer.Sprite, layer.PixelRect, scale, tint);
                if (frames != null && frames.Length > 1)
                    lorePictureAnimations.Add(new LorePictureAnimation { Image = image, Frames = frames });
            }
        }

        /// <summary>One layer of the picture, placed in art pixels from its bottom-left corner (images are pooled).</summary>
        private Image AddLorePictureLayer(Sprite sprite, Rect pixelRect, float scale, Color tint)
        {
            int index = 0;
            while (index < lorePictureLayers.Count && lorePictureLayers[index].gameObject.activeSelf) index++;
            if (index == lorePictureLayers.Count)
            {
                Image created = CreateImage(lorePicture, "Layer", Color.white);
                created.raycastTarget = false;
                RectTransform createdRect = created.rectTransform;
                createdRect.anchorMin = createdRect.anchorMax = createdRect.pivot = Vector2.zero;
                lorePictureLayers.Add(created);
            }

            Image image = lorePictureLayers[index];
            image.gameObject.SetActive(true);
            image.transform.SetSiblingIndex(index);
            image.sprite = sprite;
            image.color = tint;
            image.rectTransform.anchoredPosition = pixelRect.position * scale;
            image.rectTransform.sizeDelta = pixelRect.size * scale;
            return image;
        }

        private void ClearLorePicture()
        {
            foreach (Image layer in lorePictureLayers)
            {
                layer.sprite = null;
                layer.gameObject.SetActive(false);
            }
            lorePictureAnimations.Clear();
            loreStamp.gameObject.SetActive(false);
        }

        /// <summary>Plays animated background sheets at the game's speed while the lore card is open.</summary>
        private void AnimateLorePicture(float dt)
        {
            if (lorePictureAnimations.Count == 0 || loreCard == null || !loreCard.gameObject.activeSelf) return;
            const float frameDuration = StageBootstrapper.Stage3BackgroundAnimationFrameDuration;
            foreach (LorePictureAnimation animation in lorePictureAnimations)
            {
                animation.Time += dt;
                if (animation.Time < frameDuration) continue;
                animation.Time %= frameDuration;
                animation.Index = (animation.Index + 1) % animation.Frames.Length;
                animation.Image.sprite = animation.Frames[animation.Index];
            }
        }

        private StagePicture GetStagePicture(StageData stage)
        {
            if (stage == null) return null;
            if (!loreStagePictures.TryGetValue(stage, out StagePicture picture))
            {
                picture = StageArtLayout.GetPicture(stage);
                loreStagePictures[stage] = picture;
            }
            return picture;
        }

        /// <summary>The game's darkening of the scenery outside the playable field, made once per stage.</summary>
        private Sprite GetBorderDarkening(StageData stage)
        {
            if (loreBorderDarkening.TryGetValue(stage, out Sprite sprite)) return sprite;
            sprite = null;
            Sprite bounds = stage.boundsVisualSprite;
            int width = bounds != null ? Mathf.RoundToInt(bounds.rect.width) : 0;
            int height = bounds != null ? Mathf.RoundToInt(bounds.rect.height) : 0;
            if (width > 0 && height > 0)
            {
                Texture2D texture = StageBootstrapper.CreatePlayableBorderDarkeningTexture(width, height,
                    stage.visualTilePixelSize > 0 ? stage.visualTilePixelSize : 32f,
                    stage.boundsTileOffset.x, stage.boundsTileOffset.y, stage.gridWidth, stage.gridHeight);
                sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), Vector2.zero, 100f);
                loreCreatedObjects.Add(texture);
                loreCreatedObjects.Add(sprite);
            }
            loreBorderDarkening[stage] = sprite;
            return sprite;
        }

        /// <summary>The frames of an animated background sheet, cut the way the game cuts them (left to right).</summary>
        private Sprite[] GetSheetFrames(Sprite sheet, Vector2Int frameSize)
        {
            if (loreSheetFrames.TryGetValue(sheet, out Sprite[] frames)) return frames;
            int count = Mathf.Max(1, sheet.texture.width / frameSize.x);
            frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                frames[i] = Sprite.Create(sheet.texture, new Rect(i * frameSize.x, 0f, frameSize.x, frameSize.y),
                    Vector2.zero, sheet.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                loreCreatedObjects.Add(frames[i]);
            }
            loreSheetFrames[sheet] = frames;
            return frames;
        }

        private void DestroyLoreObjects()
        {
            foreach (Object created in loreCreatedObjects)
            {
                if (created != null) Destroy(created);
            }
            loreCreatedObjects.Clear();
        }

        // ─────────────────────────────────────────────────────
        //  Cover
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// The LORE dossier's cover: a 32 x 32 pixel classified folder (papers and a Blight photo inside, a red stamp and a
        /// Blight stain on the front), drawn in code like the dossier's other art.
        /// </summary>
        private Sprite CreateLoreCoverSprite()
        {
            const int size = 32;
            var outline = new Color(0.13f, 0.07f, 0.03f);
            var back = new Color(0.55f, 0.33f, 0.10f);
            var front = new Color(0.96f, 0.70f, 0.28f);
            var light = new Color(1f, 0.85f, 0.50f);
            var shade = new Color(0.80f, 0.53f, 0.18f);
            var paper = new Color(0.94f, 0.92f, 0.84f);
            var paperShade = new Color(0.75f, 0.72f, 0.64f);
            var ink = new Color(0.50f, 0.47f, 0.40f);
            var stamp = new Color(0.86f, 0.22f, 0.20f);
            var blight = new Color(0.55f, 0.90f, 0.25f);
            var blightDark = new Color(0.28f, 0.58f, 0.16f);

            var pixels = new Color[size * size];
            // x from the left, y from the top
            void Set(int x, int y, Color color) { if (x >= 0 && x < size && y >= 0 && y < size) pixels[(size - 1 - y) * size + x] = color; }
            void Fill(int x0, int y0, int x1, int y1, Color color) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, color); }

            // Back of the folder with its tab
            Fill(2, 3, 13, 7, outline);
            Fill(2, 6, 29, 28, outline);
            Fill(3, 4, 12, 7, back);
            Fill(3, 7, 28, 27, back);

            // A sheet of paper with lines of text
            Fill(6, 5, 24, 16, outline);
            Fill(7, 6, 23, 16, paper);
            Fill(23, 6, 23, 16, paperShade);
            Fill(9, 8, 15, 8, ink);
            Fill(9, 10, 14, 10, ink);

            // A photo of a Blight growth clipped to it
            Fill(16, 7, 27, 15, outline);
            Fill(17, 8, 26, 14, paper);
            Fill(18, 9, 25, 13, blightDark);
            Fill(20, 10, 22, 12, blight);
            Fill(19, 11, 23, 11, blight);
            Set(24, 12, blight);

            // Front flap
            Fill(1, 12, 30, 29, outline);
            Fill(2, 13, 29, 28, front);
            Fill(2, 13, 29, 13, light);
            Fill(2, 13, 2, 28, light);
            Fill(3, 28, 29, 28, shade);
            Fill(29, 14, 29, 28, shade);

            // Label
            Fill(4, 15, 11, 16, paper);
            Fill(5, 16, 9, 16, ink);

            // CLASSIFIED stamp: a red box with two rows of "letters"
            Fill(7, 19, 24, 19, stamp);
            Fill(7, 25, 24, 25, stamp);
            Fill(7, 19, 7, 25, stamp);
            Fill(24, 19, 24, 25, stamp);
            for (int x = 9; x <= 22; x++)
            {
                if ((x - 9) % 3 == 2) continue;
                Set(x, 21, stamp);
                if (x <= 19) Set(x, 23, stamp);
            }

            // Blight stain dripping off the corner
            foreach (Vector2Int p in new[] { new Vector2Int(25, 25), new Vector2Int(26, 25), new Vector2Int(24, 26), new Vector2Int(27, 26),
                         new Vector2Int(23, 27), new Vector2Int(28, 27), new Vector2Int(26, 30) })
                Set(p.x, p.y, blightDark);
            foreach (Vector2Int p in new[] { new Vector2Int(25, 26), new Vector2Int(26, 26), new Vector2Int(24, 27), new Vector2Int(25, 27),
                         new Vector2Int(26, 27), new Vector2Int(27, 27), new Vector2Int(26, 28), new Vector2Int(26, 29) })
                Set(p.x, p.y, blight);

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LoreDossierCover",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.name = texture.name;
            loreCreatedObjects.Add(texture);
            loreCreatedObjects.Add(sprite);
            return sprite;
        }
    }
}
