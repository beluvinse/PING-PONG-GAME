using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Left and right arrows for a swatch row that has more options than fit. Each press moves one
/// page; the arrows hide themselves when everything already fits (or at either end).
/// The chosen swatch is brought into view when the screen opens.
/// </summary>
public class SwatchPager : MonoBehaviour
{
    [SerializeField] private ScrollRect _scroll;
    [SerializeField] private OptionSwatchGroup _group;
    [SerializeField] private Button _left;
    [SerializeField] private Button _right;
    [Tooltip("Soft edges over the row, shown on the side where there is more to scroll to.")]
    [SerializeField] private GameObject _leftFade;
    [SerializeField] private GameObject _rightFade;
    [SerializeField] private float _slideTime = 0.32f;

    private Tween _tween;

    private void Awake()
    {
        if (_left != null) _left.onClick.AddListener(() => Page(-1));
        if (_right != null) _right.onClick.AddListener(() => Page(1));
        if (_scroll != null) _scroll.onValueChanged.AddListener(_ => Refresh());
    }

    private void OnEnable() => StartCoroutine(Settle());

    private void OnDisable() => _tween?.Kill();

    private IEnumerator Settle()
    {
        yield return null;
        yield return null;                                        // layout groups finish first
        if (_scroll == null) yield break;

        var span = Span;
        if (span > 0f && _group != null)
        {
            var page = PageWidth;
            var chosen = (_group.Selected + 0.5f) * Pitch;        // where the chosen swatch sits along the row
            var pageIndex = Mathf.FloorToInt(chosen / Mathf.Max(1f, page));
            _scroll.horizontalNormalizedPosition = Mathf.Clamp01(pageIndex * Step / span);
        }
        Refresh();
    }

    private float ViewWidth => _scroll.viewport != null ? _scroll.viewport.rect.width : ((RectTransform)_scroll.transform).rect.width;
    private float Span => Mathf.Max(0f, _scroll.content.rect.width - ViewWidth);

    private float Pitch
    {
        get
        {
            var layout = _scroll.content.GetComponent<HorizontalLayoutGroup>();
            var first = _scroll.content.childCount > 0 ? (RectTransform)_scroll.content.GetChild(0) : null;
            return first == null ? 1f : first.rect.width + (layout != null ? layout.spacing : 0f);
        }
    }

    private float PageWidth => Mathf.Max(1f, Mathf.Floor(ViewWidth / Pitch)) * Pitch;
    private float Step => PageWidth;

    private void Page(int direction)
    {
        var span = Span;
        if (span <= 0f) return;
        var target = Mathf.Clamp01(_scroll.horizontalNormalizedPosition + direction * Step / span);
        _tween?.Kill();
        _tween = DOTween.To(() => _scroll.horizontalNormalizedPosition, v => _scroll.horizontalNormalizedPosition = v, target, _slideTime)
            .SetEase(Ease.OutCubic).SetUpdate(true);
    }

    private void Refresh()
    {
        var overflow = Span > 1f;
        var n = _scroll.horizontalNormalizedPosition;
        var more = overflow && n * Span > 12f;
        var after = overflow && (1f - n) * Span > 12f;
        if (_left != null) _left.gameObject.SetActive(more);
        if (_right != null) _right.gameObject.SetActive(after);
        if (_leftFade != null) _leftFade.SetActive(more);
        if (_rightFade != null) _rightFade.SetActive(after);
    }
}
