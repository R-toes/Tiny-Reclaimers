using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The Lore dossier's picture. The frame fits what it shows: a still image (the zone map, an entry's image) or a
    // site's stage drawn layer by layer as the game draws it (StageArtLayout.GetPicture: no weather, units or lights; Stage 3's
    // background keeps playing). The file's heading and text move up or down under it; a file with no picture has no frame.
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
            LoreBottom - LoreSiteMinBodyHeight - LoreHeadingHeight - LoreHeadingGap - LoreImageMargin * 2f - LoreImageTop;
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
    }
}
