using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The score card on the right of the Pause screen. Opening it plays one DOTween sequence:
/// the CURRENT SCORE heading eases in, both score discs rise from below (staggered, one small overshoot),
/// then the ball drops onto the top edge of the player's disc, bounces up between the two discs and freezes
/// at the top of its arc, with its dotted path hanging in the air: time has stopped.
/// Resuming plays the rest of that arc quickly, down onto the CPU disc, while the menu leaves.
///
/// Everything is measured from the real rects of the discs and the ball. Runs on unscaled time, so it works
/// while Time.timeScale is 0, and is rebuilt from the resting layout every time the menu opens.
/// Pure presentation: it only reads the scores.
/// </summary>
public class ArcadePauseScore : MonoBehaviour
{
    [Header("Heading")]
    [SerializeField] private RectTransform _heading;

    [Header("Score discs (disc + number + label move as one)")]
    [SerializeField] private RectTransform _you;
    [SerializeField] private RectTransform _cpu;
    [SerializeField] private TMP_Text _youNumber;
    [SerializeField] private TMP_Text _cpuNumber;

    [Header("Ball and its dotted path")]
    [SerializeField] private RectTransform _ball;
    [SerializeField] private RectTransform[] _dots;

    [Header("Timing (seconds)")]
    [SerializeField] private float _headingTime = 0.28f;
    [SerializeField] private float _riseTime = 0.46f;
    [SerializeField] private float _cpuDelay = 0.10f;
    [SerializeField] private float _ballStart = 0.40f;
    [SerializeField] private float _fallTime = 0.30f;
    [SerializeField] private float _climbTime = 0.40f;
    [SerializeField] private float _resumeTime = 0.26f;

    [Header("Shape")]
    [Tooltip("Where on the player's disc the ball lands, in degrees from the top (positive = towards the CPU).")]
    [SerializeField] private float _contactAngle = 24f;
    [SerializeField] private float _arcHeight = 100f;
    [SerializeField] private float _dotSpacing = 30f;

    private Vector2 _headingRest, _youRest, _cpuRest, _p0, _p1;
    private float[] _dotU;
    private Image[] _dotImages;
    private CanvasGroup _headingGroup;
    private MatchController _match;
    private Sequence _seq;
    private Tween _resume;
    private bool _cached;
    private float _u;
    private int _revealed;
    private float _ballRadius;

    private void OnEnable() => Begin();

    private void OnDisable()
    {
        Kill();
        if (_cached) Rest();
    }

    private void Kill()
    {
        _seq?.Kill(); _seq = null;
        _resume?.Kill(); _resume = null;
        if (!_cached) return;
        _heading.DOKill(); _you.DOKill(); _cpu.DOKill(); _ball.DOKill();
        _you.localScale = Vector3.one; _cpu.localScale = Vector3.one;
    }

    private void Cache()
    {
        if (_cached) return;
        _cached = true;
        _headingRest = _heading.anchoredPosition;
        _youRest = _you.anchoredPosition;
        _cpuRest = _cpu.anchoredPosition;
        _headingGroup = _heading.GetComponent<CanvasGroup>();
        if (_headingGroup == null) _headingGroup = _heading.gameObject.AddComponent<CanvasGroup>();
        _dotImages = new Image[_dots.Length];
        for (var i = 0; i < _dots.Length; i++) _dotImages[i] = _dots[i].GetComponent<Image>();
        _ballRadius = _ball.rect.width * 0.5f * _ball.localScale.x;
        BuildPath();
    }

    // ------------------------------------------------------------------ path

    // Two ends of the arc: the ball resting on the top edge of each disc.
    private void BuildPath()
    {
        var a = Mathf.Deg2Rad * _contactAngle;
        var rYou = _you.rect.width * 0.5f * _you.localScale.x + _ballRadius;
        var rCpu = _cpu.rect.width * 0.5f * _cpu.localScale.x + _ballRadius;
        _p0 = _youRest + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * rYou;
        _p1 = _cpuRest + new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * rCpu;

        // Dots every _dotSpacing along the real arc length.
        const int samples = 240;
        var length = 0f; var prev = Path(0f);
        var cumulative = new float[samples + 1];
        for (var i = 1; i <= samples; i++)
        {
            var p = Path(2f * i / samples);
            length += Vector2.Distance(p, prev);
            cumulative[i] = length; prev = p;
        }
        _dotU = new float[_dots.Length];
        var next = _dotSpacing * 0.5f; var di = 0;
        for (var i = 1; i <= samples / 2 && di < _dots.Length; i++)                 // only the way up: what the ball has already flown
            while (di < _dots.Length && next <= cumulative[i])
            {
                _dotU[di] = 2f * (i - 1 + Mathf.InverseLerp(cumulative[i - 1], cumulative[i], next)) / samples;
                _dots[di].anchoredPosition = Path(_dotU[di]);
                di++; next += _dotSpacing;
            }
        for (; di < _dots.Length; di++) _dotU[di] = float.MaxValue;
    }

    /// <summary>The ball's position along its arc: 0 = leaving the player's disc, 1 = top, 2 = landing on the CPU disc.</summary>
    private Vector2 Path(float u)
    {
        var y = _arcHeight * (1f - (u - 1f) * (u - 1f));
        return new Vector2(Mathf.Lerp(_p0.x, _p1.x, u * 0.5f), Mathf.Lerp(_p0.y, _p1.y, u * 0.5f) + y);
    }

    // ------------------------------------------------------------------ states

    private void Rest()
    {
        _heading.anchoredPosition = _headingRest; _headingGroup.alpha = 1f;
        _you.anchoredPosition = _youRest; _cpu.anchoredPosition = _cpuRest;
        _ball.gameObject.SetActive(false);
        foreach (var d in _dots) d.localScale = Vector3.zero;
    }

    /// <summary>Starts the entrance from scratch. Safe to call at any moment.</summary>
    public void Begin()
    {
        if (_heading == null || _you == null || _cpu == null || _ball == null) return;
        Cache();
        Kill();

        if (_match == null) _match = FindObjectOfType<MatchController>();
        if (_match != null)
        {
            if (_youNumber != null) _youNumber.text = _match.playerScore.ToString();
            if (_cpuNumber != null) _cpuNumber.text = _match.aiScore.ToString();
        }

        var canvasRect = GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
        var half = canvasRect.rect.height * 0.5f;
        var below = -half - _you.rect.height * 0.5f - 260f;                  // clear of the bottom edge, label included
        var above = half + 90f;                                              // clear of the top edge

        // Initial state.
        _heading.anchoredPosition = _headingRest + new Vector2(0f, -26f);
        _headingGroup.alpha = 0f;
        _you.anchoredPosition = new Vector2(_youRest.x, below);
        _cpu.anchoredPosition = new Vector2(_cpuRest.x, below);
        _ball.gameObject.SetActive(false);
        foreach (var d in _dots) d.localScale = Vector3.zero;
        _u = 0f; _revealed = 0;

        _seq = DOTween.Sequence().SetUpdate(true);

        // 1. Heading.
        _seq.Insert(0f, _heading.DOAnchorPos(_headingRest, _headingTime).SetEase(Ease.OutCubic));
        _seq.Insert(0f, _headingGroup.DOFade(1f, _headingTime * 0.8f));

        // 2-3. Discs rise from below with one small overshoot; number and label are children, so they travel with it.
        _seq.Insert(0.08f, _you.DOAnchorPosY(_youRest.y, _riseTime).SetEase(Ease.OutBack, 0.8f));
        _seq.Insert(0.08f + _cpuDelay, _cpu.DOAnchorPosY(_cpuRest.y, _riseTime).SetEase(Ease.OutBack, 0.8f));

        // 4. The ball drops from above onto the top edge of the player's disc.
        _seq.InsertCallback(_ballStart, () =>
        {
            _ball.gameObject.SetActive(true);
            _ball.anchoredPosition = new Vector2(_p0.x, above);
        });
        _seq.Insert(_ballStart, DOTween.To(() => _ball.anchoredPosition.y, y => _ball.anchoredPosition = new Vector2(_p0.x, y), _p0.y, _fallTime)
            .SetEase(Ease.InQuad));

        // 5. Contact: the disc takes a small punch and the ball leaves.
        var contact = _ballStart + _fallTime;
        _seq.InsertCallback(contact, () =>
        {
            _you.DOKill(true);
            _you.anchoredPosition = _youRest;
            _you.DOPunchScale(Vector3.one * 0.06f, 0.30f, 6, 0.6f).SetUpdate(true);
            AudioManager.Play(SoundId.TableBounce);
        });

        // 6-7. A parabola up to its highest point, slowing to a full stop there; the dotted path appears as it goes.
        _seq.Insert(contact, DOTween.To(() => _u, SetU, 1f, _climbTime).SetEase(Ease.OutSine));
    }

    private void SetU(float u)
    {
        _u = u;
        _ball.anchoredPosition = Path(u);
        // Dots pop in as the ball passes them.
        while (_revealed < _dots.Length && _dotU[_revealed] <= u && _dotU[_revealed] <= 1f)
        {
            Pop(_revealed, 1f);
            _revealed++;
        }
    }

    private void Pop(int i, float alpha)
    {
        var c = _dotImages[i].color; c.a = alpha; _dotImages[i].color = c;
        _dots[i].DOKill();
        _dots[i].localScale = Vector3.zero;
        _dots[i].DOScale(1f, 0.14f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    // ------------------------------------------------------------------ resume

    /// <summary>The interrupted arc finishes, quickly, as the menu leaves.</summary>
    public void PlayResume()
    {
        if (!_cached || !isActiveAndEnabled) return;
        if (_seq != null && _seq.IsActive() && _seq.IsPlaying()) _seq.Complete(true);   // the entrance was still running: land it first
        _seq = null;
        _resume?.Kill();

        _u = 1f;
        _ball.gameObject.SetActive(true);
        foreach (var d in _dots) d.DOScale(0f, 0.12f).SetUpdate(true);       // the trail it left behind clears
        var seq = DOTween.Sequence().SetUpdate(true);
        seq.Append(DOTween.To(() => _u, u => { _u = u; _ball.anchoredPosition = Path(u); }, 2f, _resumeTime).SetEase(Ease.InSine));
        seq.AppendCallback(() =>
        {
            _cpu.DOKill(true);
            _cpu.anchoredPosition = _cpuRest;
            _cpu.DOPunchScale(Vector3.one * 0.05f, 0.24f, 6, 0.6f).SetUpdate(true);
            AudioManager.Play(SoundId.TableBounce);
        });
        seq.Append(_ball.DOScale(0f, 0.10f).SetEase(Ease.InBack));
        seq.OnComplete(() => { _ball.gameObject.SetActive(false); _ball.localScale = Vector3.one; });
        _resume = seq;
    }
}
