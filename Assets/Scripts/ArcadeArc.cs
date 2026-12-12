using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A crisp circular arc drawn as UI geometry (no texture, so it is sharp at any size and costs almost nothing).
/// Used for the big decorative sweeps behind the menu. Purely decorative: never catches clicks.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class ArcadeArc : MaskableGraphic
{
    [SerializeField] private Vector2 _center = Vector2.zero;      // relative to this rect's pivot
    [SerializeField] private float _radius = 1000f;
    [SerializeField] private float _thickness = 16f;
    [SerializeField] private float _startDegrees = 0f;
    [SerializeField] private float _endDegrees = 90f;
    [SerializeField] private int _segments = 120;

    [Header("Ambient life (very subtle)")]
    [Tooltip("The arc breathes in and out by this many pixels. 0 = still.")]
    [SerializeField] private float _driftAmplitude = 0f;
    [SerializeField] private float _driftPeriod = 8f;
    [SerializeField] private float _driftPhase = 0f;
    [Tooltip("Fraction its opacity swells and fades (0.2 = 20%). 0 = steady.")]
    [SerializeField] private float _pulseAmount = 0f;
    [SerializeField] private float _pulsePeriod = 5.5f;

    private float _liveRadius;
    private Color _liveColor;

    public void SetMotion(float amplitude, float period, float phase, float pulse, float pulsePeriod)
    {
        _driftAmplitude = amplitude; _driftPeriod = period; _driftPhase = phase; _pulseAmount = pulse; _pulsePeriod = pulsePeriod;
    }

    protected override void OnEnable() { base.OnEnable(); _liveRadius = _radius; }

    private void Update()
    {
        if (_driftAmplitude <= 0f && _pulseAmount <= 0f) return;
        var t = Time.unscaledTime;
        var r = _radius + _driftAmplitude * Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.1f, _driftPeriod) + _driftPhase);
        var a = 1f + _pulseAmount * Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.1f, _pulsePeriod) + _driftPhase * 0.5f);
        _liveRadius = r;
        _liveColor = new Color(color.r, color.g, color.b, color.a * a);
        SetVerticesDirty();
    }

    public void Set(Vector2 center, float radius, float thickness, float start, float end)
    {
        _center = center; _radius = radius; _thickness = thickness; _startDegrees = start; _endDegrees = end;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var live = Application.isPlaying && (_driftAmplitude > 0f || _pulseAmount > 0f);
        var radius = live ? _liveRadius : _radius;
        Color tint = live ? _liveColor : color;
        var inner = radius - _thickness * 0.5f;
        var outer = radius + _thickness * 0.5f;
        var n = Mathf.Max(2, _segments);
        for (var i = 0; i <= n; i++)
        {
            var a = Mathf.Lerp(_startDegrees, _endDegrees, i / (float)n) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            vh.AddVert(_center + dir * inner, tint, Vector2.zero);
            vh.AddVert(_center + dir * outer, tint, Vector2.zero);
            if (i == 0) continue;
            var k = i * 2;
            vh.AddTriangle(k - 2, k - 1, k + 1);
            vh.AddTriangle(k - 2, k + 1, k);
        }
    }
}
