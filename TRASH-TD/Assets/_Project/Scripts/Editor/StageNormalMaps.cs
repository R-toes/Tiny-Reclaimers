using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TrashTD.Editor
{
    /// <summary>
    /// Reads and sets the normal map of a stage art sprite. A normal map is a sprite sheet's secondary texture named "_NormalMap"
    /// (the Sprite Editor's Secondary Textures panel); the Lit sprite material then lights it when a light has "Use Normal Map" on.
    /// The normal map must be the same size and layout as the sheet it belongs to.
    /// </summary>
    public static class StageNormalMaps
    {
        public const string SecondaryTextureName = "_NormalMap";

        private static TextureImporter GetImporter(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return null;
            string path = AssetDatabase.GetAssetPath(sprite.texture);
            return string.IsNullOrEmpty(path) ? null : AssetImporter.GetAtPath(path) as TextureImporter;
        }

        /// <summary>True when the sprite's texture is an asset whose importer can hold a normal map.</summary>
        public static bool CanAssign(Sprite sprite) => GetImporter(sprite) != null;

        /// <summary>The sprite sheet's normal map, or null when it has none.</summary>
        public static Texture2D Get(Sprite sprite)
        {
            TextureImporter importer = GetImporter(sprite);
            if (importer == null) return null;

            SecondarySpriteTexture[] secondary = importer.secondarySpriteTextures;
            if (secondary == null) return null;
            foreach (SecondarySpriteTexture entry in secondary)
                if (entry.name == SecondaryTextureName) return entry.texture;
            return null;
        }

        /// <summary>Sets (or, with null, removes) the sprite sheet's normal map and reimports the sheet.</summary>
        public static bool Set(Sprite sprite, Texture2D normalMap)
        {
            TextureImporter importer = GetImporter(sprite);
            if (importer == null) return false;

            var entries = new List<SecondarySpriteTexture>(importer.secondarySpriteTextures ?? new SecondarySpriteTexture[0]);
            entries.RemoveAll(entry => entry.name == SecondaryTextureName);
            if (normalMap != null)
                entries.Add(new SecondarySpriteTexture { name = SecondaryTextureName, texture = normalMap });

            importer.secondarySpriteTextures = entries.ToArray();
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>Things wrong with using <paramref name="normalMap"/> for <paramref name="sprite"/>'s sheet (empty when it looks fine).</summary>
        public static List<string> Check(Sprite sprite, Texture2D normalMap)
        {
            var problems = new List<string>();
            if (sprite == null || normalMap == null) return problems;

            Texture2D sheet = sprite.texture;
            if (sheet != null && (sheet.width != normalMap.width || sheet.height != normalMap.height))
                problems.Add($"The normal map is {normalMap.width}x{normalMap.height} but the sheet is {sheet.width}x{sheet.height}: they must match.");

            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normalMap)) is TextureImporter normalImporter && normalImporter.sRGBTexture)
                problems.Add("The normal map is imported as a colour (sRGB) texture. Untick 'sRGB (Color Texture)' on it, or its lighting will be wrong.");
            return problems;
        }
    }
}
