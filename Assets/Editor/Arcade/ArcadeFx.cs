using UnityEditor;
using UnityEngine;

/// <summary>Arcade look for the particle effects and the ball: flat dots in the palette, no stars, no trail.</summary>
public static class ArcadeFx
{
    static readonly Color Sun = ArcadeAssets.H("FFC93C"), Coral = ArcadeAssets.H("FF5A4F"),
                          Cyan = ArcadeAssets.H("8FBFFF"), Lilac = ArcadeAssets.H("EDE7F7"), Violet = ArcadeAssets.H("3D2C85");

    [MenuItem("Tools/Ping Pong/Apply Arcade FX")]
    public static void ApplyMenu() { ApplyToOpenScene(); }

    public static void ApplyToOpenScene()
    {
        var disc = AssetDatabase.LoadAssetAtPath<Texture2D>(ArcadeAssets.Dir + "/ar-disc.png");
        if (disc == null) { Debug.LogWarning("ArcadeFx: ar-disc.png not found, run Apply Arcade Skin first."); return; }

        foreach (var ps in Object.FindObjectsOfType<ParticleSystem>(true))
        {
            var n = ps.name;
            bool win = n.StartsWith("Win") && !n.Contains("View"), twinkle = n.Contains("Twinkle"),
                 lose = n.StartsWith("Lose") && !n.Contains("View"), point = n.Contains("PointSparkles") && !n.Contains("View");
            if (!(win || twinkle || lose || point)) continue;

            var main = ps.main;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            if (rend != null && rend.sharedMaterial != null)
            {
                rend.sharedMaterial.mainTexture = disc;
                if (rend.sharedMaterial.HasProperty("_Color")) rend.sharedMaterial.SetColor("_Color", Color.white);
                EditorUtility.SetDirty(rend.sharedMaterial);
            }
            if (rend != null) rend.trailMaterial = rend.trailMaterial; // keep reference as is
            var trails = ps.trails; trails.enabled = false;
            var rot = ps.rotationOverLifetime; rot.enabled = false;
            main.startRotation = 0f;

            if (twinkle)
            {
                var e = ps.emission; e.enabled = false;
                ps.gameObject.SetActive(false);
                continue;
            }

            var mix = new Gradient();
            if (lose)
                mix.SetKeys(new[] { new GradientColorKey(Cyan, 0f), new GradientColorKey(Violet, 1f) },
                            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            else
                mix.SetKeys(new[] { new GradientColorKey(Sun, 0f), new GradientColorKey(Coral, 0.4f), new GradientColorKey(Cyan, 0.75f), new GradientColorKey(Lilac, 1f) },
                            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(mix) { mode = ParticleSystemGradientMode.RandomColor };
            var size = main.startSize;
            main.startSize = new ParticleSystem.MinMaxCurve(size.constantMin * 0.45f, size.constantMax * 0.45f);
            EditorUtility.SetDirty(ps);
        }

        // Ball: the ribbon is replaced by a dotted trail of cyan discs.
        foreach (var t in Object.FindObjectsOfType<TrailRenderer>(true))
        {
            t.enabled = false;               // still tells BallController's emitting flag, just draws nothing
            EditorUtility.SetDirty(t);
            BuildDotTrail(t, disc);
        }

        // Landing ring on the table = the arcade bounce ring: cyan (sun when the paddle lines up), soft shadow in deep violet.
        foreach (var ball in Object.FindObjectsOfType<BallController>(true))
        {
            var so = new SerializedObject(ball);
            SetColor(so, "_landingMarkerColor", new Color(Cyan.r, Cyan.g, Cyan.b, 0.95f));
            SetColor(so, "_landingAlignedColor", new Color(Sun.r, Sun.g, Sun.b, 0.95f));
            SetColor(so, "_shadowColor", new Color(0.09f, 0.035f, 0.23f, 0.45f));
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void SetColor(SerializedObject so, string field, Color c)
    {
        var p = so.FindProperty(field);
        if (p != null) p.colorValue = c;
    }

    static void BuildDotTrail(TrailRenderer trail, Texture2D disc)
    {
        var ball = trail.transform;
        var old = ball.Find("DotTrail");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var rend = ball.GetComponentInChildren<MeshRenderer>();
        var d = rend != null ? Mathf.Max(0.01f, rend.bounds.size.x) : 0.1f;

        var go = new GameObject("DotTrail");
        go.transform.SetParent(ball, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = 0.45f; main.startSpeed = 0f;
        main.startSize = d * 0.14f;
        main.startColor = Cyan;
        main.maxParticles = 64;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 1f / (d * 1.0f);
        emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var matPath = ArcadeAssets.Dir + "/ar-dot-trail.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var shader = Shader.Find("Custom/UnlitParticle");
            if (shader == null) { Debug.LogWarning("ArcadeFx: particle shader missing"); return; }
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.mainTexture = disc;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        EditorUtility.SetDirty(mat);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;

        var driver = ball.GetComponent<BallDotTrail>(); if (driver == null) driver = ball.gameObject.AddComponent<BallDotTrail>();
        var so = new SerializedObject(driver);
        so.FindProperty("_trail").objectReferenceValue = trail;
        so.FindProperty("_dots").objectReferenceValue = ps;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
