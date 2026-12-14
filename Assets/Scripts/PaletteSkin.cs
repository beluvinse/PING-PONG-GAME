using UnityEngine;

/// <summary>
/// Recolors the table and both paddles by rebuilding the low-poly texture atlas
/// at runtime with a warmer palette that matches the 2D background.
///
/// Table, blue paddle and red paddle all share "low poly vhs textures.png", an
/// 8x8 grid of flat 16x16 swatches - each object just samples a different cell.
/// So one regenerated atlas recolors all three at once.
///
/// Bootstraps itself, runs in play mode only and assigns the new texture to
/// material instances, so the source PNG is never modified. Delete this script
/// to go back to the original colors.
/// </summary>
public class PaletteSkin : MonoBehaviour
{
    private const string ATLAS_NAME = "low poly vhs textures 2";
    private const int GRID = 8;
    private const int CELL = 16;

    [System.Serializable]
    public struct SwatchOverride
    {
        public string label;
        [Range(0, GRID - 1)] public int column;
        [Range(0, GRID - 1)] public int row;
        public Color color;
    }

    [Header("Palette overrides (column, row) into the 8x8 atlas")]
    [SerializeField]
    private SwatchOverride[] _overrides =
    {
        // Table: green -> soft blue. Complements the warm peach floor of the
        // background and makes the white ball read much better.
        // Net, court lines and legs: lilac / violet, from the arcade palette.
        MakeOverride("Court lines",     2, 3, "EDE7F7"),
        MakeOverride("Lines light",     7, 0, "EDE7F7"),
        MakeOverride("Lines mid",       7, 1, "8E80C9"),
        MakeOverride("Lines dark",      7, 2, "3D2C85"),

        // Flat arcade table: violet top, a dark slab and legs that melt into the background,
        // a quiet lilac line and a bright net.
        MakeOverride("Table top",       3, 0, "9157DC"),
        MakeOverride("Table mid",       3, 1, "9157DC"),
        MakeOverride("Table edge",      3, 2, "6A38B4"),
        MakeOverride("Slab and legs",   7, 3, "4A2582"),
        MakeOverride("Border and centre line", 7, 4, "E2CDFF"),
        MakeOverride("Net",             7, 5, "F4EFFA"),
        MakeOverride("Opponent paddle body", 6, 3, "8FBFFF"),

        // Opponent paddle: blue -> deep indigo, so it stays cool/"AI coloured"
        // but separates from the now-blue table.
        MakeOverride("AI paddle light", 4, 0, "8FBFFF"),
        MakeOverride("AI paddle mid",   4, 1, "25B9C0"),
        MakeOverride("AI paddle dark",  4, 2, "1A8F96"),

        // Player paddle: dark maroon -> warm coral red, matching the sunlit
        // background and popping against the blue table.
        MakeOverride("Player paddle light", 0, 0, "FF5A4F"),
        MakeOverride("Player paddle mid",   0, 1, "FF5A4F"),
        MakeOverride("Player paddle dark",  0, 2, "FF5A4F")
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<PaletteSkin>() != null) return;
        new GameObject("PaletteSkin").AddComponent<PaletteSkin>();
    }

    private void Start()
    {
        var source = FindSourceAtlas();
        if (source == null) { Debug.LogWarning($"PaletteSkin: texture '{ATLAS_NAME}' not found - colors unchanged."); return; }
        var atlas = BuildAtlas(source);
        var applied = 0;

        foreach (var renderer in FindObjectsOfType<Renderer>(true))
        {
            foreach (var material in renderer.materials)
            {
                // Reading mainTexture on a shader without a main texture logs an
                // error, so check first (the indicator quads use a texture-less
                // shader). URP shaders name it _BaseMap, built-in ones _MainTex.
                if (material == null || !(material.HasProperty("_BaseMap") || material.HasProperty("_MainTex"))) continue;
                if (material.mainTexture == null || material.mainTexture.name != ATLAS_NAME) continue;

                material.mainTexture = atlas;
                applied++;
            }
        }

        if (applied == 0)
            Debug.LogWarning($"PaletteSkin: no material using '{ATLAS_NAME}' found - colors unchanged.");
    }

    private static Texture FindSourceAtlas()
    {
        foreach (var renderer in FindObjectsOfType<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (material != null && (material.HasProperty("_BaseMap") || material.HasProperty("_MainTex"))
                    && material.mainTexture != null && material.mainTexture.name == ATLAS_NAME)
                    return material.mainTexture;
        return null;
    }

    // The art team may repaint the atlas, so the base colours come from the real texture.
    private static Color32[] ReadCellColors(Texture source)
    {
        var rt = RenderTexture.GetTemporary(GRID, GRID, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previousFilter = source.filterMode;
        source.filterMode = FilterMode.Point;
        Graphics.Blit(source, rt);
        source.filterMode = previousFilter;
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var read = new Texture2D(GRID, GRID, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, GRID, GRID), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        var pixels = read.GetPixels32();
        Destroy(read);
        return pixels;
    }

    /// <summary>Editor tooling: the recoloured atlas, so it can be saved as a real texture.</summary>
    public Texture2D Bake(Texture source) => BuildAtlas(source);

    private Texture2D BuildAtlas(Texture source)
    {
        var size = GRID * CELL;
        var atlas = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = ATLAS_NAME + " (recolored)",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var colors = BuildPalette(ReadCellColors(source));
        var pixels = new Color32[size * size];

        for (var row = 0; row < GRID; row++)
        {
            for (var column = 0; column < GRID; column++)
            {
                var swatch = (Color32)colors[row, column];

                // Row 0 is the top of the PNG, but Texture2D's y grows upward.
                var yStart = (GRID - 1 - row) * CELL;
                var xStart = column * CELL;

                for (var y = yStart; y < yStart + CELL; y++)
                {
                    var rowOffset = y * size;
                    for (var x = xStart; x < xStart + CELL; x++)
                        pixels[rowOffset + x] = swatch;
                }
            }
        }

        atlas.SetPixels32(pixels);
        atlas.Apply();
        return atlas;
    }

    private Color[,] BuildPalette(Color32[] cells)
    {
        var colors = new Color[GRID, GRID];

        // Row 0 of the PNG is the top row; Texture2D pixel rows grow upward.
        for (var row = 0; row < GRID; row++)
            for (var column = 0; column < GRID; column++)
                colors[row, column] = cells[(GRID - 1 - row) * GRID + column];

        foreach (var swatch in _overrides)
        {
            if (swatch.column < 0 || swatch.column >= GRID) continue;
            if (swatch.row < 0 || swatch.row >= GRID) continue;
            colors[swatch.row, swatch.column] = swatch.color;
        }

        return colors;
    }

    private static SwatchOverride MakeOverride(string label, int column, int row, string hex)
    {
        return new SwatchOverride
        {
            label = label,
            column = column,
            row = row,
            color = ParseHex(hex)
        };
    }

    private static Color ParseHex(string hex)
    {
        return ColorUtility.TryParseHtmlString("#" + hex, out var color) ? color : Color.magenta;
    }
}
