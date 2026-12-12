using DG.Tweening;
using UnityEngine;

/// <summary>
/// Entrance for a screen: each piece slides in from its own side with a small overshoot, one after the
/// other. Every time the screen is enabled it restarts cleanly from the resting layout (tweens are killed
/// on disable and positions restored), so opening and closing quickly cannot stack or leave things offset.
/// </summary>
public class ArcadeStagger : MonoBehaviour
{
    [System.Serializable]
    public struct Item
    {
        public RectTransform rect;
        public Vector2 from;
    }

    [SerializeField] private Item[] _items;
    [SerializeField] private float _step = 0.055f;
    [SerializeField] private float _duration = 0.42f;

    private Vector2[] _rest;
    private CanvasGroup[] _groups;

    private void Cache()
    {
        if (_rest != null || _items == null) return;
        _rest = new Vector2[_items.Length];
        _groups = new CanvasGroup[_items.Length];
        for (var i = 0; i < _items.Length; i++)
        {
            if (_items[i].rect == null) continue;
            _rest[i] = _items[i].rect.anchoredPosition;
            var g = _items[i].rect.GetComponent<CanvasGroup>();
            if (g == null) g = _items[i].rect.gameObject.AddComponent<CanvasGroup>();
            _groups[i] = g;
        }
    }

    private void OnEnable()
    {
        Cache();
        if (_rest == null) return;
        for (var i = 0; i < _items.Length; i++)
        {
            var rect = _items[i].rect;
            if (rect == null) continue;
            rect.DOKill();
            _groups[i].DOKill();
            rect.anchoredPosition = _rest[i] + _items[i].from;
            _groups[i].alpha = 0f;
            var delay = i * _step;
            rect.DOAnchorPos(_rest[i], _duration).SetDelay(delay).SetEase(Ease.OutBack, 1.25f).SetUpdate(true);
            _groups[i].DOFade(1f, _duration * 0.5f).SetDelay(delay).SetUpdate(true);
        }
    }

    private void OnDisable()
    {
        if (_rest == null) return;
        for (var i = 0; i < _items.Length; i++)
        {
            if (_items[i].rect == null) continue;
            _items[i].rect.DOKill();
            _groups[i].DOKill();
            _items[i].rect.anchoredPosition = _rest[i];
            _groups[i].alpha = 1f;
        }
    }
}
