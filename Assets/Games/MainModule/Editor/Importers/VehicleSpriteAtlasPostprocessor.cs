using System;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

public sealed class VehicleSpriteAtlasPostprocessor : AssetPostprocessor
{
    private const string GeneratedAtlasDirectory = "Assets/Atlas(AutoGenerate)/MainModule/";
    private const string VehicleSpriteDirectory = "Assets/Games/MainModule/Art/Sprites/";
    private const int MipmapPadding = 16;

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        foreach (var path in importedAssets)
        {
            if (!path.StartsWith(GeneratedAtlasDirectory, StringComparison.Ordinal)
                || !path.EndsWith(".spriteatlas", StringComparison.Ordinal)) continue;

            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if (!atlas || !HasOnlyMipmappedVehicleSprites(atlas)) continue;

            var texture = atlas.GetTextureSettings();
            var packing = atlas.GetPackingSettings();
            if (texture.generateMipMaps && texture.filterMode == FilterMode.Trilinear
                && packing.padding >= MipmapPadding) continue;

            // XFAB recreates these atlases when it builds asset bundles.
            texture.generateMipMaps = true;
            texture.filterMode = FilterMode.Trilinear;
            packing.padding = Mathf.Max(packing.padding, MipmapPadding);
            atlas.SetTextureSettings(texture);
            atlas.SetPackingSettings(packing);
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssetIfDirty(atlas);
        }
    }

    private static bool HasOnlyMipmappedVehicleSprites(SpriteAtlas atlas)
    {
        var sprites = atlas.GetPackables();
        if (sprites.Length == 0) return false;

        foreach (var sprite in sprites)
        {
            var path = AssetDatabase.GetAssetPath(sprite);
            if (!path.StartsWith(VehicleSpriteDirectory + "Enemies/", StringComparison.Ordinal)
                && !path.StartsWith(VehicleSpriteDirectory + "Player/", StringComparison.Ordinal)) return false;

            if (AssetImporter.GetAtPath(path) is not TextureImporter importer
                || !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear) return false;
        }

        return true;
    }
}
