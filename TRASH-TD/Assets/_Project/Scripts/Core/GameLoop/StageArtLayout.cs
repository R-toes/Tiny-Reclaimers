using System.Collections.Generic;
using UnityEngine;
using TrashTD.Core.Grid;
using TrashTD.Data;
using TrashTD.Systems;

namespace TrashTD.Core.GameLoop
{
    public enum StageArtLayerKind
    {
        Bounds,
        Background,
        Map,
        UpperBackground,
        Midground,
        Foreground
    }

    /// <summary>One piece of a stage's artwork: what to draw, where its bottom-left corner goes and how it sorts.</summary>
    public readonly struct StageArtLayer
    {
        public readonly StageArtLayerKind Kind;
        public readonly string Name;
        public readonly Sprite Sprite;
        public readonly int SortingLayerId;
        public readonly int SortingOrder;
        /// <summary>World position of the layer's bottom-left corner (before <see cref="AlignToSourceRect"/>).</summary>
        public readonly Vector3 TargetBottomLeft;
        /// <summary>The sprite is a piece cut from a bigger sheet: keep its place in that sheet.</summary>
        public readonly bool AlignToSourceRect;
        /// <summary>The sprite is a sheet of animation frames (Stage 3's background).</summary>
        public readonly bool AnimateAsSpriteSheet;
        public readonly bool OnGround;

        public StageArtLayer(StageArtLayerKind kind, string name, Sprite sprite, int sortingLayerId, int sortingOrder,
            Vector3 targetBottomLeft, bool alignToSourceRect, bool animateAsSpriteSheet, bool onGround)
        {
            Kind = kind;
            Name = name;
            Sprite = sprite;
            SortingLayerId = sortingLayerId;
            SortingOrder = sortingOrder;
            TargetBottomLeft = targetBottomLeft;
            AlignToSourceRect = alignToSourceRect;
            AnimateAsSpriteSheet = animateAsSpriteSheet;
            OnGround = onGround;
        }
    }

    /// <summary>One layer of a stage's picture (<see cref="StageArtLayout.GetPicture"/>), placed in art pixels.</summary>
    public sealed class StagePictureLayer
    {
        public StageArtLayerKind Kind;
        /// <summary>The artwork; null for the border darkening, which is made from the stage's numbers.</summary>
        public Sprite Sprite;
        public bool IsBorderDarkening;
        /// <summary>Where the layer goes, in art pixels from the picture's bottom-left corner.</summary>
        public Rect PixelRect;
        /// <summary>Above zero when <see cref="Sprite"/> is a sheet of frames played left to right (Stage 3's background).</summary>
        public Vector2Int FrameSize;
    }

    /// <summary>A stage as the game draws it, without units or weather: its art layers back to front, in art pixels.</summary>
    public sealed class StagePicture
    {
        public Vector2 PixelSize;
        public readonly List<StagePictureLayer> Layers = new List<StagePictureLayer>();
    }

    /// <summary>
    /// Where a stage's map artwork goes. The game (<c>StageBootstrapper.SpawnVisualGridTiles</c>) and the Stage Map Editor's
    /// preview both take their layers and placement from here, so the preview is the map as it is drawn in play.
    /// </summary>
    public static class StageArtLayout
    {
        /// <summary>Bottom-left corner of the grid in world space (cell (0, 0) is centred half a cell in from it).</summary>
        public static Vector3 GetGridBottomLeft(GridManager gridManager)
        {
            return gridManager.GridToWorldPosition(0, 0) - new Vector3(gridManager.CellSize * 0.5f, gridManager.CellSize * 0.5f, 0f);
        }

        /// <summary>
        /// Every layer the stage draws, back to front in creation order: the bounds art, the background, the map, the upper
        /// backgrounds, the midground overlays and the foreground. Layers with no sprite are left out.
        /// </summary>
        public static List<StageArtLayer> GetLayers(StageData stage, Vector3 gridBottomLeft, float cellSize, bool animateBackground)
        {
            var layers = new List<StageArtLayer>();
            if (stage == null) return layers;

            Vector3 targetBottomLeft = gridBottomLeft + new Vector3(stage.visualTileOffset.x * cellSize, stage.visualTileOffset.y * cellSize, 0f);
            int groundLayer = GridSorting.GroundLayerId;

            // The scenery around the playable map. Normally it sits behind everything (the map art covers its middle);
            // when it is the extended ground layer itself (Stage 3) it takes the map artwork's place above the background.
            bool boundsReplaceMap = stage.boundsVisualSprite != null && stage.boundsReplacesMapArtwork;
            if (stage.boundsVisualSprite != null)
            {
                Vector3 boundsBottomLeft = gridBottomLeft + new Vector3(stage.boundsTileOffset.x * cellSize, stage.boundsTileOffset.y * cellSize, 0f);
                layers.Add(new StageArtLayer(StageArtLayerKind.Bounds, "BoundsArtwork", stage.boundsVisualSprite,
                    groundLayer, boundsReplaceMap ? 1 : -1, boundsBottomLeft, false, false, true));
            }

            if (stage.backgroundVisualSprite != null)
            {
                layers.Add(new StageArtLayer(StageArtLayerKind.Background, "BackgroundArtwork", stage.backgroundVisualSprite,
                    groundLayer, 0,
                    targetBottomLeft + new Vector3(stage.backgroundTileOffset.x * cellSize, stage.backgroundTileOffset.y * cellSize, 0f),
                    true, animateBackground, true));
            }

            if (stage.mapVisualSprite != null && !boundsReplaceMap)
            {
                layers.Add(new StageArtLayer(StageArtLayerKind.Map, "MapArtwork", stage.mapVisualSprite,
                    groundLayer, 1, targetBottomLeft, false, false, true));
            }

            if (stage.upperBackgroundVisualSprites != null)
            {
                for (int i = 0; i < stage.upperBackgroundVisualSprites.Length; i++)
                {
                    if (stage.upperBackgroundVisualSprites[i] == null) continue;
                    layers.Add(new StageArtLayer(StageArtLayerKind.UpperBackground, $"UpperBackgroundArtwork_{i}",
                        stage.upperBackgroundVisualSprites[i], groundLayer, 2, targetBottomLeft, true, false, true));
                }
            }

            if (stage.midgroundVisualSprites != null)
            {
                for (int i = 0; i < stage.midgroundVisualSprites.Length; i++)
                {
                    if (stage.midgroundVisualSprites[i] == null) continue;
                    layers.Add(new StageArtLayer(StageArtLayerKind.Midground, $"MidgroundArtwork_{i}",
                        stage.midgroundVisualSprites[i], GridSorting.UnitsLayerId, GridSpriteSorter.AirBandStart / 2,
                        targetBottomLeft, false, false, false));
                }
            }

            if (stage.foregroundVisualSprite != null)
            {
                layers.Add(new StageArtLayer(StageArtLayerKind.Foreground, "ForegroundArtwork", stage.foregroundVisualSprite,
                    GridSorting.DefaultLayerId, 20000, targetBottomLeft, false, false, false));
            }

            return layers;
        }

        /// <summary>
        /// The stage as a still picture for menus (the Intel's lore files): the layers <see cref="GetLayers"/> gives, plus the
        /// border darkening of stages with scenery around the field, in the order the game sorts them, cut to the area the
        /// gameplay camera can show (the grid, the map art and the bounds art, as <c>StageBootstrapper.CenterCameraOnGrid</c>).
        /// Weather, units and lights are not part of it. Null when the stage has no artwork.
        /// </summary>
        public static StagePicture GetPicture(StageData stage)
        {
            if (stage == null) return null;
            List<StageArtLayer> layers = GetLayers(stage, Vector3.zero, 1f, stage.environment == StageEnvironment.Sandstorm);
            if (layers.Count == 0) return null;

            float pixelPerTile = stage.visualTilePixelSize > 0 ? stage.visualTilePixelSize : 32f;
            Rect area = Rect.MinMaxRect(0f, 0f, stage.gridWidth, stage.gridHeight);
            if (stage.mapVisualSprite != null)
                area = Union(area, new Rect(stage.visualTileOffset, stage.mapVisualSprite.rect.size / pixelPerTile));
            Rect bounds = stage.boundsVisualSprite != null
                ? new Rect(stage.boundsTileOffset, stage.boundsVisualSprite.rect.size / pixelPerTile)
                : Rect.zero;
            if (stage.boundsVisualSprite != null) area = Union(area, bounds);

            var sorted = new List<(int key, int index, StagePictureLayer layer)>();
            foreach (StageArtLayer layer in layers)
            {
                Sprite sprite = layer.Sprite;
                Vector2 size = sprite.rect.size;
                Vector2 sourceOffset = layer.AlignToSourceRect ? sprite.rect.position : Vector2.zero;
                Vector2Int frameSize = Vector2Int.zero;
                if (layer.AnimateAsSpriteSheet && TryGetFrameSize(stage, sprite, out frameSize))
                {
                    size = frameSize;
                    sourceOffset = Vector2.zero; // the game's frames are cut from the texture's bottom-left
                }

                Vector2 bottomLeft = ((Vector2)layer.TargetBottomLeft - area.min) * pixelPerTile + sourceOffset;
                sorted.Add((SortKey(layer), sorted.Count, new StagePictureLayer
                {
                    Kind = layer.Kind,
                    Sprite = sprite,
                    PixelRect = new Rect(bottomLeft, size),
                    FrameSize = frameSize
                }));
            }

            if (StageBootstrapper.StageHasPlayableBorderDarkening(stage))
            {
                sorted.Add((StageBootstrapper.PlayableBorderDarkeningSortingOrder, sorted.Count, new StagePictureLayer
                {
                    Kind = StageArtLayerKind.Bounds,
                    IsBorderDarkening = true,
                    PixelRect = new Rect((bounds.min - area.min) * pixelPerTile, stage.boundsVisualSprite.rect.size)
                }));
            }

            sorted.Sort((a, b) => a.key != b.key ? a.key.CompareTo(b.key) : a.index.CompareTo(b.index));
            var picture = new StagePicture { PixelSize = area.size * pixelPerTile };
            foreach (var entry in sorted) picture.Layers.Add(entry.layer);
            return picture;
        }

        /// <summary>
        /// The frame size of an animated background sheet: <see cref="StageData.backgroundFrameSize"/> (448 x 224 when unset),
        /// when the sheet is a row of whole frames of that size, as the game requires.
        /// </summary>
        public static bool TryGetFrameSize(StageData stage, Sprite sheet, out Vector2Int frameSize)
        {
            frameSize = new Vector2Int(
                stage != null && stage.backgroundFrameSize.x > 0 ? stage.backgroundFrameSize.x : 448,
                stage != null && stage.backgroundFrameSize.y > 0 ? stage.backgroundFrameSize.y : 224);
            Texture2D texture = sheet != null ? sheet.texture : null;
            bool valid = texture != null && texture.width % frameSize.x == 0 && texture.height == frameSize.y;
            if (!valid) frameSize = Vector2Int.zero;
            return valid;
        }

        // Ground layers sort by their order (bounds behind or above the background, map, upper backgrounds), the border
        // darkening sits at 3 above them, then the midground overlays (units layer) and the foreground in front of everything.
        private static int SortKey(StageArtLayer layer)
        {
            return layer.Kind switch
            {
                StageArtLayerKind.Midground => 1000,
                StageArtLayerKind.Foreground => 2000,
                _ => layer.SortingOrder
            };
        }

        private static Rect Union(Rect a, Rect b)
        {
            return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
        }

        /// <summary>
        /// Scales and positions an artwork object so one tile of the art covers one grid cell and the art's bottom-left corner
        /// lands on <paramref name="targetBottomLeft"/> (plus the sprite's own place in its sheet when it is aligned to it).
        /// </summary>
        public static void Place(Transform artwork, Sprite placedSprite, StageData stage, float cellSize,
            Vector3 targetBottomLeft, bool alignToSourceRect)
        {
            float pixelPerTile = stage.visualTilePixelSize > 0 ? stage.visualTilePixelSize : 32f;
            float spriteUnitsPerTile = pixelPerTile / placedSprite.pixelsPerUnit;
            float tileScale = cellSize / spriteUnitsPerTile;
            Vector3 artworkScale = new Vector3(tileScale, tileScale, 1f);
            artwork.localScale = artworkScale;

            Vector3 sourceOffset = alignToSourceRect
                ? new Vector3(placedSprite.rect.x, placedSprite.rect.y, 0f) * (cellSize / pixelPerTile)
                : Vector3.zero;
            artwork.position = targetBottomLeft + sourceOffset
                - Vector3.Scale(placedSprite.bounds.min, artworkScale);
        }
    }
}
