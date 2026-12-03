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
