using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Gives everything in the restaurant a used surface instead of one flat colour.
/// Tools/surfaces.py writes the kind into the name of a material ("Teal~paint"); here that becomes a real material with the picture of
/// that kind (Tools/make_worn.py), and the model itself is told to use it, so every prefab and every scene shows the same.
public static partial class PlayerSceneBuilder
{
    const string Worn = Materials + "Worn/";

    static void WornModels()
    {
        Directory.CreateDirectory(Worn);
        AssetDatabase.Refresh();
        int models = 0, changed = 0;
        foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { Models.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
        {
            if (!path.EndsWith(".fbx") || path.Contains("/Guests/") || AssetImporter.GetAtPath(path) is not ModelImporter importer) continue;
            models++;

            string bytes = Hash128.Compute(File.ReadAllBytes(path)).ToString();
            if (importer.userData == bytes && importer.GetExternalObjectMap().Values.All(v => v)) continue;
            // back to what is in the file, or colours changed there would never arrive
            var map = importer.GetExternalObjectMap();
            foreach (var id in map.Keys) importer.RemoveRemap(id);
            if (map.Count > 0) importer.SaveAndReimport();
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Where(m => m.name.Contains('~')).ToArray())
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), WornMaterial(m.name, m.GetColor("_BaseColor")));
            importer.userData = bytes;
            importer.SaveAndReimport();
            changed++;
        }
        var all = AssetDatabase.FindAssets("t:Material", new[] { Worn.TrimEnd('/') }).Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        foreach (var m in all) Wear(m);
        AssetDatabase.SaveAssets();
        Debug.Log($"REPORT worn surfaces: {models} models, {changed} new, {all.Length} materials");
    }

    static Material WornMaterial(string name, Color color)
    {
        var part = name.Split('~');
        string colour = part[0].Split('_').Last(), kind = part[1].Split('.')[0];
        var m = Asset($"{Worn}{kind} {colour} {ColorUtility.ToHtmlStringRGB(color)}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        Wear(m);
        return m;
    }

    /// How large the picture of a kind is, how much it shines and how deep its bumps are. Everything about the look is set here.
    static void Wear(Material m)
    {
        var part = m.name.Split(' ');
        var (picture, size, shine, depth, brighter) = part[0] switch
        {
            "wood" => ("WornWood", new Vector2(1.6f, .8f), .16f, .8f, 1.12f),
            "paint" => ("WornPaint", new Vector2(2, 2), .3f, .7f, 1.1f),
            "metal" => ("WornMetal", new Vector2(1, 1), .42f, .6f, 1.12f),
            "stone" => ("WornStone", new Vector2(1, 1), .12f, .9f, 1.12f),
            "cork" => ("WornStone", new Vector2(.5f, .5f), 0f, .8f, 1.1f),
            "cloth" => ("WornCloth", new Vector2(.4f, .4f), 0f, .8f, 1.12f),
            "food" => ("WornFood", new Vector2(.3f, .3f), .12f, .7f, 1.08f),
            "china" => ("WornChina", new Vector2(.5f, .5f), .45f, .4f, 1.05f),
            "skin" => ("WornSkin", new Vector2(.4f, .4f), .18f, .6f, 1.1f),
            _ => throw new InvalidOperationException("No such surface: " + m.name),
        };
        ColorUtility.TryParseHtmlString("#" + part[2], out Color c);
        m.SetColor("_BaseColor", new Color(Mathf.Min(1, c.r * brighter), Mathf.Min(1, c.g * brighter), Mathf.Min(1, c.b * brighter)));
        var tile = new Vector2(1 / size.x, 1 / size.y);
        m.SetTexture("_BaseMap", Surface(picture));
        m.SetTextureScale("_BaseMap", tile);
        m.SetTexture("_BumpMap", Bumps(picture + "_N"));
        m.SetFloat("_BumpScale", depth);
        m.EnableKeyword("_NORMALMAP");
        m.SetFloat("_Smoothness", shine);
        m.SetFloat("_Metallic", 0);
        EditorUtility.SetDirty(m);
    }

    static Texture2D Bumps(string name)
    {
        string path = "Assets/Textures/" + name + ".png";
        if (AssetImporter.GetAtPath(path) is not TextureImporter t) throw new FileNotFoundException(path);
        if (t.textureType != TextureImporterType.NormalMap)
        {
            t.textureType = TextureImporterType.NormalMap;
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 8;
            t.filterMode = FilterMode.Trilinear;
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
