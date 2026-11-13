using UnityEditor;
using UnityEngine;

public static class PixelArtImportFixer
{
    private const string ArtFolder = "Assets/Art";
    private const int PixelsPerUnit = 16;

    [MenuItem("Tools/Pixel Art/Fix All Art Imports")]
    public static void FixAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder });
        int changed = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) continue;
                if (importer.textureType != TextureImporterType.Sprite) continue;

                bool needsFix = importer.filterMode != FilterMode.Point
                    || importer.textureCompression != TextureImporterCompression.Uncompressed
                    || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit)
                    || importer.mipmapEnabled;
                if (!needsFix) continue;

                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
                changed++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        Debug.Log($"Pixel art import fix: updated {changed} of {guids.Length} textures in {ArtFolder}.");
    }
}
