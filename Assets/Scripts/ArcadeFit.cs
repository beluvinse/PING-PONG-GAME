using UnityEngine;

/// <summary>
/// Keeps a screen's composition intact when the canvas is not 16:9. The canvas matches width, so
/// only its height changes: shorter canvases (ultra-wide) scale the content down to fit, taller ones
/// (4:3, 16:10) leave extra room. Bottom mode additionally pins the composition to the bottom edge,
/// which a floor line needs. Works on children of a screen, never on its background.
/// </summary>
[DisallowMultipleComponent]
public class ArcadeFit : MonoBehaviour
{
    public enum Mode { Center, Bottom }

    [SerializeField] private Mode _mode = Mode.Center;
    [SerializeField] private float _designHeight = 1080f;

    private RectTransform _rt;
    private RectTransform _canvas;
    private Vector2 _rest;
    private bool _cached;

    private void OnEnable()
    {
        _rt = (RectTransform)transform;
        var c = GetComponentInParent<Canvas>();
        _canvas = c != null ? c.rootCanvas.transform as RectTransform : null;
        if (!_cached) { _rest = _rt.anchoredPosition; _cached = true; }
        Apply();
    }

    private void OnDisable()
    {
        if (_rt != null && _cached) { _rt.localScale = Vector3.one; _rt.anchoredPosition = _rest; }
    }

    private void LateUpdate() => Apply();

    private void Apply()
    {
        if (_rt == null || _canvas == null) return;
        var h = _canvas.rect.height;
        if (h <= 1f) return;
        var s = Mathf.Min(1f, h / _designHeight);
        var shift = _mode == Mode.Bottom ? -Mathf.Max(0f, h * 0.5f - _designHeight * 0.5f * s) : 0f;
        _rt.localScale = new Vector3(s, s, 1f);
        _rt.anchoredPosition = _rest * s + new Vector2(0f, shift);
    }
}
