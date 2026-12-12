using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Redraws the avatar art as flat shapes: twelve skin discs with an ink ring and twelve
/// faces built from dots, capsules and arcs with a paper halo so they read on any skin.
/// The files are overwritten in place, so every reference (catalog, saved choices by
/// sprite name, prefabs) keeps working.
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

        foreach (var f in Faces())
            WriteFace($"{AvatarDir}/{f.file}.png", f.shapes);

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

    // ----------------------------------------------------------------- faces

    // Colour ids: 1 ink, 2 red (tongue), 3 blue (tear), 4 white (teeth)
    class Shape { public Func<Vector2, bool> test; public int color; }

    static Func<Vector2, bool> Disc(float cx, float cy, float r) =>
        p => (p - new Vector2(cx, cy)).sqrMagnitude <= r * r;

    static Func<Vector2, bool> Capsule(float ax, float ay, float bx, float by, float w)
    {
        var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
        return p =>
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) <= w * 0.5f;
        };
    }

    static Func<Vector2, bool> Arc(float cx, float cy, float r, float a0, float a1, float w)
    {
        var c = new Vector2(cx, cy);
        var capA = c + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * r;
        var capB = c + new Vector2(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * r;
        return p =>
        {
            var d = p - c;
            var ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (ang < a0) ang += 360f;
            var inSector = ang >= a0 && ang <= a1 || ang - 360f >= a0 && ang - 360f <= a1;
            if (inSector && Mathf.Abs(d.magnitude - r) <= w * 0.5f) return true;
            return (p - capA).magnitude <= w * 0.5f || (p - capB).magnitude <= w * 0.5f;
        };
    }

    // Lower half of a disc: the open mouth of a smile.
    static Func<Vector2, bool> Mouth(float cx, float cy, float r) =>
        p => p.y <= cy && (p - new Vector2(cx, cy)).sqrMagnitude <= r * r;

    static Func<Vector2, bool> And(Func<Vector2, bool> a, Func<Vector2, bool> b) => p => a(p) && b(p);

    static Shape S1(Func<Vector2, bool> t, int color = 1) => new Shape { test = t, color = color };

    static IEnumerable<Shape> Chevrons(float y)
    {
        yield return S1(Capsule(40, y + 16, 80, y, 11));
        yield return S1(Capsule(80, y, 40, y - 16, 11));
        yield return S1(Capsule(216, y + 16, 176, y, 11));
        yield return S1(Capsule(176, y, 216, y - 16, 11));
    }

    static IEnumerable<(string file, List<Shape> shapes)> Faces()
    {
        var eyes = new Func<float, float, List<Shape>>((y, r) => new List<Shape> { S1(Disc(62, y, r)), S1(Disc(194, y, r)) });
        var happyEyes = new Func<List<Shape>>(() => new List<Shape> { S1(Arc(62, 64, 20, 25, 155, 10)), S1(Arc(194, 64, 20, 25, 155, 10)) });

        var annoyed = eyes(70, 12);
        annoyed.Add(S1(Capsule(38, 98, 90, 84, 11)));
        annoyed.Add(S1(Capsule(218, 98, 166, 84, 11)));
        annoyed.Add(S1(Capsule(100, 28, 156, 28, 11)));
        yield return ("Annoyed", annoyed);

        var bigSmile = eyes(78, 14);
        bigSmile.Add(S1(Mouth(128, 50, 42)));
        yield return ("Big Smile", bigSmile);

        var content = happyEyes();
        content.Add(S1(Arc(128, 50, 30, 215, 325, 10)));
        yield return ("Content", content);

        var grin = eyes(78, 14);
        grin.Add(S1(Mouth(128, 54, 52)));
        grin.Add(S1(And(Mouth(128, 54, 52), p => p.y >= 38), 4));
        yield return ("Grin", grin);

        var joyful = happyEyes();
        joyful.Add(S1(Mouth(128, 56, 38)));
        joyful.Add(S1(And(Mouth(128, 56, 38), Disc(128, 20, 18)), 2));
        yield return ("Joyful", joyful);

        var laughing = new List<Shape>(Chevrons(76));
        laughing.Add(S1(Mouth(128, 58, 42)));
        laughing.Add(S1(And(Mouth(128, 58, 42), Disc(128, 20, 20)), 2));
        yield return ("Laughing", laughing);

        var sad = eyes(68, 12);
        sad.Add(S1(Capsule(38, 86, 90, 100, 11)));
        sad.Add(S1(Capsule(218, 86, 166, 100, 11)));
        sad.Add(S1(Arc(128, 4, 32, 50, 130, 10)));
        sad.Add(S1(Disc(206, 40, 10), 3));
        yield return ("Sad", sad);

        var smug = new List<Shape>
        {
            S1(And(Disc(62, 80, 15), p => p.y <= 80)), S1(And(Disc(194, 80, 15), p => p.y <= 80)),
            S1(Capsule(44, 82, 82, 82, 9)), S1(Capsule(176, 82, 212, 82, 9)),
            S1(Capsule(96, 32, 150, 32, 10)), S1(Capsule(150, 32, 168, 48, 10)),
        };
        yield return ("Smug", smug);

        var squint = new List<Shape>(Chevrons(78));
        squint.Add(S1(Mouth(128, 60, 46)));
        yield return ("Squint Laugh", squint);

        var surprised = eyes(74, 15);
        surprised.Add(S1(Arc(62, 92, 22, 45, 135, 9)));
        surprised.Add(S1(Arc(194, 92, 22, 45, 135, 9)));
        surprised.Add(S1(Disc(128, 30, 17)));
        yield return ("Surprised", surprised);

        var wink = new List<Shape> { S1(Disc(62, 76, 13)), S1(Arc(194, 82, 17, 205, 335, 10)) };
        wink.Add(S1(Mouth(128, 56, 34)));
        wink.Add(S1(Disc(146, 28, 16), 2));
        yield return ("Wink Tongue", wink);

        var happy = eyes(76, 13);
        happy.Add(S1(Arc(128, 56, 36, 215, 325, 11)));
        yield return ("Happy", happy);
    }

    static void WriteFace(string path, List<Shape> shapes)
    {
        const int W = 264, H = 84, S = 3, Halo = 0;
        const float Scale = 0.75f, OffX = 36f;   // 256x112 design space -> 192x84, centred
        var sw = W * S; var sh = H * S;
        var color = new byte[sw * sh];                       // 0 empty, else colour id
        for (var y = 0; y < sh; y++)
            for (var x = 0; x < sw; x++)
            {
                var p = new Vector2(((x + 0.5f) / S - OffX) / Scale, ((y + 0.5f) / S) / Scale);
                foreach (var s in shapes) if (s.test(p)) color[y * sw + x] = (byte)s.color;
            }

        // Paper halo: stamp a disc around every feature sample, behind everything.
        var halo = new bool[sw * sh];
        var r = Halo * S;
        var offsets = new List<Vector2Int>();
        for (var dy = -r; dy <= r; dy++)
            for (var dx = -r; dx <= r; dx++)
                if (dx * dx + dy * dy <= r * r) offsets.Add(new Vector2Int(dx, dy));
        for (var y = 0; y < sh; y++)
            for (var x = 0; x < sw; x++)
            {
                if (color[y * sw + x] == 0) continue;
                foreach (var o in offsets)
                {
                    int nx = x + o.x, ny = y + o.y;
                    if (nx >= 0 && ny >= 0 && nx < sw && ny < sh) halo[ny * sw + nx] = true;
                }
            }

        var px = new Color32[W * H];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                float rr = 0, gg = 0, bb = 0, aa = 0;
                for (var sy = 0; sy < S; sy++)
                    for (var sx = 0; sx < S; sx++)
                    {
                        var i = (y * S + sy) * sw + x * S + sx;
                        Color c;
                        switch (color[i])
                        {
                            case 1: c = ArcadeAssets.Night; break;
                            case 2: c = ArcadeAssets.Coral; break;
                            case 3: c = ArcadeAssets.Cyan; break;
                            case 4: c = ArcadeAssets.Lilac; break;
                            default:
                                if (!halo[i]) continue;
                                c = ArcadeAssets.Lilac; break;
                        }
                        rr += c.r; gg += c.g; bb += c.b; aa += 1f;
                    }
                if (aa <= 0f) { px[y * W + x] = new Color32(255, 255, 255, 0); continue; }
                px[y * W + x] = new Color32((byte)(rr / aa * 255), (byte)(gg / aa * 255), (byte)(bb / aa * 255), (byte)(aa / (S * S) * 255));
            }
        Write(path, W, H, px);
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
