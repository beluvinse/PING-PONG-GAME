using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Redraws the twelve skin discs as flat colours. The files are overwritten in place, so every
/// reference (catalog, saved choices by sprite name, prefabs) keeps working.
/// The expression sprites are hand-made art and are deliberately not generated here.
/// </summary>
public static class ArcadeAvatars
{
    const string AvatarDir = "Assets/Art/Icons/Avatars";

    static readonly (string file, string hex)[] Skins =
    {
        ("sphere-01-porcelain.png", "F7E7DD"), ("sphere-02-blush 1.png", "F4B8B0"), ("sphere-03-cream 1.png", "FBE3B4"),
        ("sphere-04-peach 1.png", "F2B987"), ("sphere-05-tan 1.png", "D49A62"), ("sphere-06-cocoa 1.png", "8A5A3C"),
        ("sphere-07-black 1.png", "5C5C5C"), ("sphere-08-sky 1.png", "6EC1F2"), ("sphere-09-rose 1.png", "F27BA0"),
        ("sphere-10-butter 1.png", "FFE066"), ("sphere-11-lilac 1.png", "B7A0F2"), ("sphere-12-mint 1.png", "8FE0A8"),
    };

    [MenuItem("Tools/Ping Pong/Regenerate Arcade Avatars")]
    public static void Run()
    {
        foreach (var (file, hex) in Skins)
            WriteDisc($"{AvatarDir}/bg/{file}", ArcadeAssets.H(hex), false);
        WriteDisc($"{AvatarDir}/bg/white sphere.png", Color.white, false);

        AssetDatabase.SaveAssets();
    }

    // ----------------------------------------------------------------- skins

    static void WriteDisc(string path, Color fill, bool ring)
    {
        const int size = 256, S = 3;
        var px = new Color32[size * size];
        var c = (size - 1) * 0.5f;
        var rOut = size * 0.5f - 1f;
        var rIn = rOut - 16f;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float a = 0, inner = 0;
                for (var sy = 0; sy < S; sy++)
                    for (var sx = 0; sx < S; sx++)
                    {
                        var dx = x + (sx + 0.5f) / S - 0.5f - c;
                        var dy = y + (sy + 0.5f) / S - 0.5f - c;
                        var d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d <= rOut) a++;
                        if (d <= rIn) inner++;
                    }
                a /= S * S; inner /= S * S;
                if (a <= 0f) { px[y * size + x] = new Color32(255, 255, 255, 0); continue; }
                var col = ring ? Color.Lerp(ArcadeAssets.Night, fill, inner / a) : fill;
                px[y * size + x] = new Color32((byte)(col.r * 255), (byte)(col.g * 255), (byte)(col.b * 255), (byte)(a * 255));
            }
        Write(path, size, size, px);
    }

    static void Write(string path, int w, int h, Color32[] px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }
}
