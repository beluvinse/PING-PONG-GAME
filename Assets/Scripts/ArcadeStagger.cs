using System;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Entrance and exit for a screen. Each piece slides in from its own side with a small overshoot, one after
/// the other; closing plays the same motion in reverse (last in, first out) and then fades the whole screen.
/// Every time the screen is enabled it restarts cleanly from the resting layout (tweens are killed on disable
/// and positions restored), so opening and closing quickly cannot stack or leave things offset.
/// </summary>
public class ArcadeStagger : MonoBehaviour
{
    [Serializable]
    public struct Item
    {
        public RectTransform rect;
        public Vector2 from;
    }

    [SerializeField] private Item[] _items;
    [SerializeField] private float _step = 0.055f;
    [SerializeField] private float _duration = 0.42f;
    [Tooltip("Exit: how long each piece takes to leave, and the delay between pieces.")]
    [SerializeField] private float _exitDuration = 0.26f;
    [SerializeField] private float _exitStep = 0.04f;

    private Vector2[] _rest;
    private CanvasGroup[] _groups;
    private CanvasGroup _root;
    private Sequence _out;

    /// <summary>True while the exit animation is running.</summary>
    public bool Closing { get; private set; }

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
        _root = GetComponent<CanvasGroup>();
        if (_root == null) _root = gameObject.AddComponent<CanvasGroup>();
    }

    private void OnEnable()
    {
        Cache();
        if (_rest == null) return;
        CancelOut();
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
        CancelOut();
        Restore();
    }

    private void Restore()
    {
        for (var i = 0; i < _items.Length; i++)
        {
            if (_items[i].rect == null) continue;
            _items[i].rect.DOKill();
            _groups[i].DOKill();
            _items[i].rect.anchoredPosition = _rest[i];
            _groups[i].alpha = 1f;
        }
        if (_root != null) { _root.DOKill(); _root.alpha = 1f; _root.blocksRaycasts = true; }
    }

    /// <summary>The entrance in reverse. <paramref name="done"/> runs when everything has left.</summary>
    public void PlayOut(Action done)
    {
        if (Closing) return;
        Cache();
        if (_rest == null || !gameObject.activeInHierarchy) { done?.Invoke(); return; }

        Closing = true;
        _root.blocksRaycasts = false;                           // nothing can be clicked while it leaves
        var n = _items.Length;
        _out = DOTween.Sequence().SetUpdate(true);
        for (var i = 0; i < n; i++)
        {
            var rect = _items[i].rect;
            if (rect == null) continue;
            rect.DOKill(); _groups[i].DOKill();
            var delay = (n - 1 - i) * _exitStep;                // last in, first out
            _out.Insert(delay, rect.DOAnchorPos(_rest[i] + _items[i].from, _exitDuration).SetEase(Ease.InBack, 1.1f));
            _out.Insert(delay + _exitDuration * 0.4f, _groups[i].DOFade(0f, _exitDuration * 0.6f));
        }
        var total = _out.Duration(false);
        _out.Insert(Mathf.Max(0f, total - 0.14f), _root.DOFade(0f, 0.14f));      // art and background go last
        _out.OnComplete(() => { Closing = false; done?.Invoke(); });
    }

    /// <summary>Stops an exit that is in progress (the screen is opening again).</summary>
    public void CancelOut()
    {
        if (_out != null) { _out.Kill(); _out = null; }
        if (Closing)
        {
            Closing = false;
            if (_rest != null) Restore();
        }
    }
}
