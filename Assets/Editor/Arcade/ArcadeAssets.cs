using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Everything the Retro Arcade Pop skin draws with, generated in code: a full-radius
/// pill (9-slice), a disc, a ring, a handful of icons, the two font assets and the
/// countdown material. Re-running it overwrites the same files.
/// </summary>
public static class ArcadeAssets
{
    public const string Dir = "Assets/Art/UI/Arcade";
    public const string DisplayTtf = "Assets/Art/Fonts/BagelFatOne-Regular.ttf";
    public const string LabelTtf = "Assets/Art/Fonts/MPLUSRounded1c-ExtraBold.ttf";

    public static readonly Color Night = H("2C1249");      // a plum violet: the one background of every screen
    public static readonly Color Floor = H("17093A");
    public static readonly Color Violet = H("3D2C85");
    public static readonly Color Coral = H("FF5A4F");
    public static readonly Color Cyan = H("8FBFFF");
    public static readonly Color Sun = H("FFC93C");
    public static readonly Color Lilac = H("EDE7F7");

    public static Color H(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }

    public class Kit
    {
        public Sprite Pill, Disc, Ring, Solid, IconPlay, IconRestart, IconSettings, IconBack;
        public TMP_FontAsset Display;   // Bagel Fat One: logo, titles, scores, primary actions
        public TMP_FontAsset Label;     // M PLUS Rounded 1c ExtraBold: labels and secondary buttons
        public Material Countdown;      // Bagel with a night outline, for the big 3-2-1
    }

    public static Kit Build()
    {
        Directory.CreateDirectory(Dir);
        var kit = new Kit
        {
            Pill = MakePill("ar-pill"),
            Disc = MakeDisc("ar-disc", 256, 0),
            Ring = MakeDisc("ar-ring", 128, 14),
            Solid = MakeSolid("ar-solid"),
            IconPlay = MakeIcon("ar-icon-play", PlayShapes()),
            IconRestart = MakeIcon("ar-icon-restart", RestartShapes()),
            IconSettings = MakeIcon("ar-icon-settings", SettingsShapes()),
            IconBack = MakeIcon("ar-icon-back", BackShapes()),
        };
        kit.Display = EnsureFont("BagelFatOne SDF", DisplayTtf, 110, 10, 2048, DisplayCharset);
        kit.Label = EnsureFont("MPlusRounded SDF", LabelTtf, 64, 8, 1024, LabelCharset);
        kit.Countdown = EnsureOutlineMaterial(kit.Display, "Bagel Countdown", Night, 0.2f);
        AssetDatabase.SaveAssets();
        return kit;
    }

    // ---------------------------------------------------------------- sprites

    const int Super = 4;

    static Sprite MakePill(string name)
    {
        // 130 px, 64 px borders, 2 px of stretchable middle: a full-radius capsule at any size
        // once Image.pixelsPerUnitMultiplier is set to 128 / height.
        const int size = 130;
        const float r = 64f;
        var px = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float cov = 0;
                for (var sy = 0; sy < Super; sy++)
                    for (var sx = 0; sx < Super; sx++)
                    {
                        var px_ = x + (sx + 0.5f) / Super - half;
                        var py_ = y + (sy + 0.5f) / Super - half;
                        var qx = Mathf.Abs(px_) - (half - r);
                        var qy = Mathf.Abs(py_) - (half - r);
                        var d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                        if (d <= 0f) cov++;
                    }
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cov / (Super * Super) * 255f));
            }
        return Save(name, size, size, px, new Vector4(64, 64, 64, 64), TextureWrapMode.Clamp, true, FilterMode.Bilinear);
    }

    static Sprite MakeDisc(string name, int size, int ringWidth)
    {
        var px = new Color32[size * size];
        var c = size * 0.5f;
        var rOut = size * 0.5f - 0.5f;
        var rIn = ringWidth > 0 ? rOut - ringWidth : -1f;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float cov = 0;
                for (var sy = 0; sy < Super; sy++)
                    for (var sx = 0; sx < Super; sx++)
                    {
                        var dx = x + (sx + 0.5f) / Super - c;
                        var dy = y + (sy + 0.5f) / Super - c;
                        var d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d <= rOut && d > rIn) cov++;
                    }
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cov / (Super * Super) * 255f));
            }
        return Save(name, size, size, px, Vector4.zero, TextureWrapMode.Clamp, true, FilterMode.Bilinear);
    }

    static Sprite MakeSolid(string name)
    {
        var px = new Color32[16];
        for (var i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
        return Save(name, 4, 4, px, Vector4.zero, TextureWrapMode.Clamp, true, FilterMode.Point);
    }

    // ------------------------------------------------------------------ icons

    // Icons are unions of simple shapes on a 128 px canvas (y up), drawn white and tinted in the UI.
    static Func<Vector2, bool> Cap(float ax, float ay, float bx, float by, float w)
    {
        var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
        return p =>
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) <= w * 0.5f;
        };
    }

    static Func<Vector2, bool> Dsc(float cx, float cy, float r) => p => (p - new Vector2(cx, cy)).sqrMagnitude <= r * r;

    static Func<Vector2, bool> Poly(params Vector2[] v) => p =>
    {
        var inside = false;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x)
                inside = !inside;
        return inside;
    };

    static Func<Vector2, bool> ArcS(float cx, float cy, float r, float a0, float a1, float w)
    {
        var c = new Vector2(cx, cy);
        return p =>
        {
            var d = p - c;
            var ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (ang < a0) ang += 360f;
            if (ang > a0 + (a1 - a0)) return false;
            return Mathf.Abs(d.magnitude - r) <= w * 0.5f;
        };
    }

    static List<Func<Vector2, bool>> PlayShapes()
    {
        var a = new Vector2(40, 26); var b = new Vector2(40, 102); var c = new Vector2(104, 64);
        return new List<Func<Vector2, bool>>
        {
            Poly(a, b, c), Cap(a.x, a.y, b.x, b.y, 16), Cap(b.x, b.y, c.x, c.y, 16), Cap(c.x, c.y, a.x, a.y, 16),
        };
    }

    static List<Func<Vector2, bool>> RestartShapes()
    {
        // Open circular arrow: arc from 60 to 340 degrees, head at the 60 degree end.
        var cx = 64f; var cy = 62f; var r = 36f;
        var end = new Vector2(cx + r * Mathf.Cos(60 * Mathf.Deg2Rad), cy + r * Mathf.Sin(60 * Mathf.Deg2Rad));
        var dir = new Vector2(Mathf.Sin(60 * Mathf.Deg2Rad), -Mathf.Cos(60 * Mathf.Deg2Rad));   // clockwise tangent
        var tip = end + dir * 18f;
        var back = -dir;
        Vector2 Rot(Vector2 v, float deg) { var rad = deg * Mathf.Deg2Rad; return new Vector2(v.x * Mathf.Cos(rad) - v.y * Mathf.Sin(rad), v.x * Mathf.Sin(rad) + v.y * Mathf.Cos(rad)); }
        var b1 = tip + Rot(back, 40) * 26f;
        var b2 = tip + Rot(back, -40) * 26f;
        return new List<Func<Vector2, bool>>
        {
            ArcS(cx, cy, r, 60, 340, 14), Dsc(cx + r * Mathf.Cos(340 * Mathf.Deg2Rad), cy + r * Mathf.Sin(340 * Mathf.Deg2Rad), 7),
            Cap(tip.x, tip.y, b1.x, b1.y, 14), Cap(tip.x, tip.y, b2.x, b2.y, 14),
        };
    }

    static List<Func<Vector2, bool>> SettingsShapes() => new List<Func<Vector2, bool>>
    {
        Cap(18, 64, 110, 64, 12), Dsc(48, 64, 22),
    };

    static List<Func<Vector2, bool>> BackShapes() => new List<Func<Vector2, bool>>
    {
        Cap(32, 64, 104, 64, 14), Cap(32, 64, 64, 96, 14), Cap(32, 64, 64, 32, 14),
    };

    static Sprite MakeIcon(string name, List<Func<Vector2, bool>> shapes)
    {
        const int size = 128;
        var px = new Color32[size * size];
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float cov = 0;
                for (var sy = 0; sy < Super; sy++)
                    for (var sx = 0; sx < Super; sx++)
                    {
                        var p = new Vector2(x + (sx + 0.5f) / Super, y + (sy + 0.5f) / Super);
                        foreach (var s in shapes) if (s(p)) { cov++; break; }
                    }
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cov / (Super * Super) * 255f));
            }
        return Save(name, size, size, px, Vector4.zero, TextureWrapMode.Clamp, true, FilterMode.Bilinear);
    }

    static Sprite Save(string name, int w, int h, Color32[] px, Vector4 border, TextureWrapMode wrap, bool fullRect, FilterMode filter)
    {
        var path = $"{Dir}/{name}.png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spriteBorder = border;
        imp.spritePixelsPerUnit = 100;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.wrapMode = wrap;
        imp.filterMode = filter;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteMeshType = fullRect ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ------------------------------------------------------------------ fonts

    const string DisplayCharset =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"
        + "áéíóúüñÁÉÍÓÚÜÑ¡¿·–";

    const string LabelCharset =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~"
        + "áéíóúüñÁÉÍÓÚÜÑ¡¿·•–→←";

    static TMP_FontAsset EnsureFont(string name, string ttf, int sampling, int padding, int atlas, string charset)
    {
        var path = $"{Dir}/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null) return existing;

        var src = AssetDatabase.LoadAssetAtPath<Font>(ttf);
        var fa = TMP_FontAsset.CreateFontAsset(src, sampling, padding, GlyphRenderMode.SDFAA, atlas, atlas, AtlasPopulationMode.Dynamic, true);
        fa.name = name;
        AssetDatabase.CreateAsset(fa, path);
        fa.material.name = name + " Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        foreach (var t in fa.atlasTextures)
        {
            t.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(t, fa);
        }

        fa.TryAddCharacters(charset, out var missing);
        if (!string.IsNullOrEmpty(missing)) Debug.LogWarning(name + " is missing: " + missing);

        // Freeze the atlas so a build never rasterises glyphs at runtime.
        var so = new SerializedObject(fa);
        so.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return fa;
    }

    // Material colours set from code are taken as linear; ours are sRGB picks.
    static Color ToShader(Color c) => PlayerSettings.colorSpace == ColorSpace.Linear ? c.linear : c;

    static Material EnsureOutlineMaterial(TMP_FontAsset font, string name, Color outline, float width)
    {
        var path = $"{Dir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(font.material) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = font.material.shader;
        mat.SetTexture("_MainTex", font.atlasTexture);
        mat.DisableKeyword("UNDERLAY_ON");
        mat.SetColor("_OutlineColor", ToShader(outline));
        mat.SetFloat("_OutlineWidth", width);
        mat.EnableKeyword("OUTLINE_ON");
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
