using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu motion, all presentation. The logo words drop in and bounce, then a ball loops along the
/// dotted trajectory: it falls to the floor ring (squash, ring pulse), rises into the play paddle (the
/// paddle swings) and starts over. Everything is killed on disable and restored, so returning from the
/// settings screen replays it cleanly.
/// </summary>
public class ArcadeMenuIntro : MonoBehaviour
{
    [SerializeField] private RectTransform[] _logoWords;
    [SerializeField] private RectTransform _tagline;
    [SerializeField] private RectTransform _settings;
    [SerializeField] private RectTransform _ball;
    [SerializeField] private RectTransform _ring;
    [SerializeField] private RectTransform[] _path;           // dots, in travel order
    [SerializeField] private UIPressFeedback _paddle;
    [SerializeField] private float _logoDrop = 900f;

    private Vector2[] _wordRest;
    private Vector2 _taglineRest, _settingsRest;
    private Sequence _intro, _loop;
    private Tween _fall, _rise;
    private Image _ringImage;

    private void OnEnable()
    {
        if (_wordRest == null)
        {
            _wordRest = new Vector2[_logoWords.Length];
            for (var i = 0; i < _logoWords.Length; i++) _wordRest[i] = _logoWords[i].anchoredPosition;
            if (_tagline != null) _taglineRest = _tagline.anchoredPosition;
            if (_settings != null) _settingsRest = _settings.anchoredPosition;
            if (_ring != null) _ringImage = _ring.GetComponent<Image>();
        }
        PlayIntro();
    }

    private void OnDisable()
    {
        KillAll();
        if (_wordRest == null) return;
        for (var i = 0; i < _logoWords.Length; i++)
        {
            _logoWords[i].anchoredPosition = _wordRest[i];
            _logoWords[i].localScale = Vector3.one;
        }
        if (_tagline != null) { _tagline.anchoredPosition = _taglineRest; Fade(_tagline, 1f); }
        if (_settings != null) _settings.anchoredPosition = _settingsRest;
        if (_ball != null) { _ball.localScale = Vector3.one; _ball.gameObject.SetActive(true); }
        if (_ring != null) { _ring.localScale = Vector3.one; SetRingAlpha(0.6f); }
    }

    private void KillAll()
    {
        _intro?.Kill(); _loop?.Kill(); _fall?.Kill(); _rise?.Kill();
        foreach (var w in _logoWords) if (w != null) { w.DOKill(); }
        if (_tagline != null) { _tagline.DOKill(); }
        if (_settings != null) _settings.DOKill();
        if (_ball != null) _ball.DOKill();
        if (_ring != null) _ring.DOKill();
    }

    private void PlayIntro()
    {
        KillAll();
        _intro = DOTween.Sequence().SetUpdate(true);

        // Each word falls from above and lands with a squash.
        for (var i = 0; i < _logoWords.Length; i++)
        {
            var w = _logoWords[i];
            w.anchoredPosition = _wordRest[i] + Vector2.up * _logoDrop;
            w.localScale = Vector3.one;
            var at = 0.08f + (_logoWords.Length - 1 - i) * 0.22f;   // the lower word lands first, the upper one drops onto it
            _intro.Insert(at, w.DOAnchorPos(_wordRest[i], 0.62f).SetEase(Ease.OutBounce));
            _intro.Insert(at + 0.36f, w.DOScale(new Vector3(1.05f, 0.93f, 1f), 0.07f).SetEase(Ease.OutQuad));
            _intro.Insert(at + 0.43f, w.DOScale(1f, 0.22f).SetEase(Ease.OutElastic));
        }

        if (_tagline != null)
        {
            Fade(_tagline, 0f);
            _tagline.anchoredPosition = _taglineRest + Vector2.up * -24f;
            _intro.Insert(0.75f, _tagline.DOAnchorPos(_taglineRest, 0.4f).SetEase(Ease.OutCubic));
            _intro.Insert(0.75f, Group(_tagline).DOFade(1f, 0.3f));
        }
        if (_settings != null)
        {
            _settings.anchoredPosition = _settingsRest + Vector2.left * 700f;
            _intro.Insert(0.55f, _settings.DOAnchorPos(_settingsRest, 0.5f).SetEase(Ease.OutBack, 1.2f));
        }

        _intro.OnComplete(StartLoop);
        if (_ball != null) _ball.gameObject.SetActive(false);
        SetRingAlpha(0.6f);
    }

    private void StartLoop()
    {
        if (_ball == null || _path == null || _path.Length < 4) return;

        // The lowest dot is where the ball meets the floor.
        var bounce = 0;
        for (var i = 1; i < _path.Length; i++)
            if (_path[i].anchoredPosition.y < _path[bounce].anchoredPosition.y) bounce = i;
        var last = _path.Length - 1;

        _loop = DOTween.Sequence().SetUpdate(true).SetLoops(-1);
        _loop.AppendCallback(() =>
        {
            _ball.gameObject.SetActive(true);
            _ball.localScale = Vector3.zero;
            PlaceOnPath(0f);
        });
        _loop.Append(_ball.DOScale(1f, 0.25f).SetEase(Ease.OutBack));
        _loop.AppendInterval(0.15f);
        _loop.Append(DOVirtual.Float(0f, bounce, 0.95f, PlaceOnPath).SetEase(Ease.InQuad));   // gravity
        _loop.AppendCallback(Bounce);
        _loop.Append(DOVirtual.Float(bounce, last, 0.9f, PlaceOnPath).SetEase(Ease.OutQuad));
        _loop.AppendCallback(() => { if (_paddle != null) _paddle.Hit(); });
        _loop.Append(_ball.DOScale(0f, 0.12f).SetEase(Ease.InBack));
        _loop.AppendInterval(0.9f);
    }

    private void Bounce()
    {
        if (_ball != null)
        {
            _ball.DOKill();
            _ball.localScale = new Vector3(1.3f, 0.7f, 1f);
            _ball.DOScale(1f, 0.25f).SetEase(Ease.OutElastic).SetUpdate(true);
        }
        if (_ring != null)
        {
            _ring.DOKill();
            _ring.localScale = Vector3.one * 0.7f;
            SetRingAlpha(1f);
            _ring.DOScale(1.5f, 0.45f).SetEase(Ease.OutCubic).SetUpdate(true);
            DOVirtual.Float(1f, 0.6f, 0.45f, SetRingAlpha).SetUpdate(true);
        }
    }

    private void PlaceOnPath(float index)
    {
        var a = Mathf.Clamp(Mathf.FloorToInt(index), 0, _path.Length - 1);
        var b = Mathf.Min(a + 1, _path.Length - 1);
        _ball.anchoredPosition = Vector2.Lerp(_path[a].anchoredPosition, _path[b].anchoredPosition, index - a);
    }

    private void SetRingAlpha(float a)
    {
        if (_ringImage == null) return;
        var c = _ringImage.color; c.a = a; _ringImage.color = c;
    }

    private static CanvasGroup Group(RectTransform r)
    {
        var g = r.GetComponent<CanvasGroup>();
        return g != null ? g : r.gameObject.AddComponent<CanvasGroup>();
    }

    private static void Fade(RectTransform r, float a) => Group(r).alpha = a;
}
