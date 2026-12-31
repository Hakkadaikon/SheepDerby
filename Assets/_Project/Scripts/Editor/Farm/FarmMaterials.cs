using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Farm;

/// <summary>牧場の材質。無地は色見本の1枚にまとめ、描画の回数を減らす。</summary>
public sealed class FarmMaterials
{
    const int Cells = 16;
    readonly Dictionary<int, int> colors = [];
    readonly Texture2D palette = new(Cells, Cells, TextureFormat.RGBA32, false);
    readonly Material matte, gloss, metal;

    public readonly Material Wood, Tin, Straw, Grass, Leaves, Wheat, Corn;

    public FarmMaterials()
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{FarmTextures.Folder}");
        AssetDatabase.Refresh();
        palette.hideFlags = HideFlags.HideAndDontSave; // シーンを新しくしても片付けられないようにする
        var saved = SavePalette();
        matte = AssetUtil.Lit("Farm/Matte", Color.white, 0.12f, map: saved);
        gloss = AssetUtil.Lit("Farm/Gloss", Color.white, 0.66f, map: saved);
        metal = AssetUtil.Lit("Farm/Metal", Color.white, 0.60f, 0.75f, map: saved);
        Wood = AssetUtil.Lit("Farm/Wood", new(0.92f, 0.86f, 0.78f), 0.06f, map: FarmTextures.Wood());
        Tin = AssetUtil.Lit("Farm/Tin", Color.white, 0.42f, 0.30f, FarmTextures.Tin());
        Straw = AssetUtil.Lit("Farm/Straw", Color.white, 0.05f, map: FarmTextures.Straw());
        Grass = Plant("Grass", FarmTextures.Tufts(), 0.10f);
        Leaves = Plant("Leaves", FarmTextures.Leaves(), 0.10f);
        Wheat = Plant("Wheat", FarmTextures.Crop(false), 0.09f);
        Corn = Plant("Corn", FarmTextures.Crop(true), 0.07f);
    }

    static Material Plant(string name, Texture2D map, float wind)
    {
        var m = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Scripts/View/Farm/Plants.shader"));
        m.SetTexture("_BaseMap", map);
        m.SetFloat("_Wind", wind);
        return AssetUtil.Save(m, $"Farm/{name}.mat");
    }

    Texture2D SavePalette()
    {
        var path = $"{AssetUtil.Root}/Farm/Palette.png";
        File.WriteAllBytes(path, palette.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        (importer.filterMode, importer.mipmapEnabled, importer.textureCompression) = (FilterMode.Point, false, TextureImporterCompression.Uncompressed);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>使った色を書き出す。全部の形を作り終えてから呼ぶ。</summary>
    public void Finish() { SavePalette(); AssetDatabase.SaveAssets(); }

    Rect Cell(int hex)
    {
        if (!colors.TryGetValue(hex, out var i))
        {
            colors[hex] = i = colors.Count;
            if (i >= Cells * Cells) throw new InvalidOperationException("色見本が足りません");
            palette.SetPixel(i % Cells, i / Cells, new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255));
        }
        return new((i % Cells + 0.5f) / Cells, (i / Cells + 0.5f) / Cells, 0, 0);
    }

    public Paint Matte(int hex) => new(matte, UvMode.Fixed, Cell(hex));
    public Paint Gloss(int hex) => new(gloss, UvMode.Fixed, Cell(hex));
    public Paint Metal(int hex) => new(metal, UvMode.Fixed, Cell(hex));
    /// <summary>木目。長い方向に目が通る。</summary>
    public Paint Plank(bool turn = false) => new(Wood, UvMode.World, new(0, 0, 1.6f, 0.5f), turn);
    public Paint Sheet(float size = 2.4f) => new(Tin, UvMode.World, new(Vector2.zero, Vector2.one / size));
    public Paint Hay(float size = 0.9f) => new(Straw, UvMode.World, new(Vector2.zero, Vector2.one / size));
    /// <summary>色を塗った板や波板。</summary>
    public Paint Tinted(string name, Material source, Color color, float size)
    {
        var m = new Material(source);
        m.SetColor("_BaseColor", color);
        return new(AssetUtil.Save(m, $"Farm/{name}.mat"), UvMode.World, new(Vector2.zero, Vector2.one / size));
    }
}

/// <summary>メッシュをまとめて入れるファイル。作り直すたびに中身を入れ替える。</summary>
public sealed class MeshStore
{
    readonly string path;

    public MeshStore(string file)
    {
        path = $"{AssetUtil.Root}/Farm/{file}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(new TextAsset(file), path);
    }

    public Mesh Save(Mesh mesh)
    {
        AssetDatabase.AddObjectToAsset(mesh, path);
        return mesh;
    }
}
