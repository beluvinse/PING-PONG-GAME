using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu entrance: the words of the logo drop in one after the other, then a ball comes in from the
/// left, bounces on each word and falls out of the screen, leaving the same fading dots as the results screen.
/// </summary>
public class ArcadeMenuIntro : MonoBehaviour
{
    [Header("Logo, in the order the words arrive and get hit")]
    [SerializeField] private RectTransform[] _logoWords;
    [SerializeField] private float _logoDrop = 900f;
    [Tooltip("Pause on the empty menu, once it is really on screen, before the logo falls.")]
    [SerializeField, Min(0f)] private float _introDelay = 0.5f;

    [Header("Ball")]
    [SerializeField] private RectTransform _ball;
    [SerializeField] private Image[] _trail;
    [SerializeField] private float _trailPitch = 38f;
    [SerializeField] private float _trailLife = 0.8f;
    [SerializeField] private SoundId _bounceSound = SoundId.TableBounce;

    private Vector2[] _wordRest;
    private Coroutine _intro;
    private Sequence _logo, _rally;
    private Tween _squash;
    private float[] _born;
    private int _nextDot;
    private Vector2 _lastDrop;

    private void OnEnable()
    {
        if (_wordRest == null)
        {
            _wordRest = new Vector2[_logoWords.Length];
            for (var i = 0; i < _logoWords.Length; i++) _wordRest[i] = _logoWords[i].anchoredPosition;
        }
        PlayLogo();
    }

    private void OnDisable() => Stop();

    /// <summary>Kills everything in flight and puts the words back where they rest.</summary>
    private void Stop()
    {
        if (_intro != null) { StopCoroutine(_intro); _intro = null; }
        _logo?.Kill(); _rally?.Kill(); _squash?.Kill();
        if (_wordRest != null)
            for (var i = 0; i < _logoWords.Length; i++)
            {
                _logoWords[i].DOKill();
                _logoWords[i].anchoredPosition = _wordRest[i];
                _logoWords[i].localScale = Vector3.one;
            }
        if (_ball != null) { _ball.localScale = Vector3.one; _ball.gameObject.SetActive(false); }
        if (_trail != null) foreach (var dot in _trail) if (dot != null) dot.enabled = false;
    }

    // ------------------------------------------------------------------ logo

    private void PlayLogo()
    {
        Stop();
        _logo = DOTween.Sequence().SetUpdate(true);
        for (var i = 0; i < _logoWords.Length; i++)
        {
            var w = _logoWords[i];
            w.anchoredPosition = _wordRest[i] + Vector2.up * _logoDrop;
            var at = i * 0.35f;
            // Fall, one soft squash, one small hop: the same single bounce as the countdown numbers.
            _logo.Insert(at, w.DOAnchorPos(_wordRest[i], 0.5f).SetEase(Ease.InQuad));
            _logo.Insert(at + 0.5f, w.DOScale(new Vector3(1.06f, 0.92f, 1f), 0.09f).SetEase(Ease.OutQuad));
            _logo.Insert(at + 0.59f, w.DOScale(1f, 0.2f).SetEase(Ease.InOutQuad));
            _logo.Insert(at + 0.59f, w.DOAnchorPos(_wordRest[i] + Vector2.up * 26f, 0.13f).SetEase(Ease.OutQuad));
            _logo.Insert(at + 0.72f, w.DOAnchorPos(_wordRest[i], 0.13f).SetEase(Ease.InQuad));
        }
        _logo.OnComplete(PlayRally);
        _logo.Pause();                                   // the words wait above the screen
        _intro = StartCoroutine(PlayWhenVisible());
    }

    // The first frames of a freshly loaded scene are long, and the splash screen or the iris wipe may still
    // cover it: a tween started right away is over before anyone sees it.
    private IEnumerator PlayWhenVisible()
    {
        while (!UnityEngine.Rendering.SplashScreen.isFinished || SceneTransition.IsBusy) yield return null;

        var smooth = 0;
        var deadline = Time.realtimeSinceStartup + 2f;
        while (smooth < 3 && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
            smooth = Time.unscaledDeltaTime < 0.1f ? smooth + 1 : 0;
        }

        yield return new WaitForSecondsRealtime(_introDelay);
        _intro = null;
        _logo.Play();
    }

    // ------------------------------------------------------------------ ball

    private void PlayRally()
    {
        if (_ball == null || _logoWords.Length == 0) return;

        var space = (RectTransform)_ball.parent;
        var r = space.rect;
        var radius = _ball.rect.height * 0.5f;
        var margin = radius * 2f + 40f;

        // Contact points are read from the letters on screen, so they follow any size or resolution.
        var hits = new Vector2[_logoWords.Length];
        for (var i = 0; i < hits.Length; i++) hits[i] = TopOf(space, _logoWords[i]) + Vector2.up * (radius - 4f);

        var from = new Vector2(r.xMin - margin, hits[0].y - 40f);
        var last = hits[hits.Length - 1];
        var to = new Vector2(Mathf.Min(r.xMax + margin, last.x + r.width * 0.3f), r.yMin - margin);

        _ball.gameObject.SetActive(true);
        _ball.anchoredPosition = from;
        _lastDrop = from;

        _rally = DOTween.Sequence().SetUpdate(true);
        Leg(from, hits[0], 190f, 0.7f);
        for (var i = 0; i < hits.Length; i++)
        {
            var word = i;
            _rally.AppendCallback(() => Impact(word));
            if (i + 1 < hits.Length) Leg(hits[i], hits[i + 1], 150f, 0.68f);
        }
        Leg(last, to, 520f, 1.25f);                        // a high last bounce clears the letters on the way down
        _rally.AppendCallback(() => _ball.gameObject.SetActive(false));
    }

    // y follows a parabola with its apex 'height' above the straight line; x is steady.
    private void Leg(Vector2 p, Vector2 q, float height, float time)
    {
        _rally.Append(DOVirtual.Float(0f, 1f, time, t =>
            Move(new Vector2(Mathf.Lerp(p.x, q.x, t), Mathf.Lerp(p.y, q.y, t) + 4f * height * t * (1f - t))))
            .SetEase(Ease.Linear));
    }

    private static Vector2 TopOf(RectTransform space, RectTransform word)
    {
        var label = word.GetComponent<TMP_Text>();
        var local = new Vector2(word.rect.center.x, word.rect.yMax);
        if (label != null)
        {
            label.ForceMeshUpdate();
            float left = float.MaxValue, right = float.MinValue, top = float.MinValue;
            var info = label.textInfo;
            for (var i = 0; i < info.characterCount; i++)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                left = Mathf.Min(left, c.bottomLeft.x);
                right = Mathf.Max(right, c.topRight.x);
                top = Mathf.Max(top, c.topRight.y);
            }
            if (top > float.MinValue) local = new Vector2((left + right) * 0.5f, top);
        }
        return space.InverseTransformPoint(word.TransformPoint(local));
    }

    private void Impact(int index)
    {
        AudioManager.Play(_bounceSound);

        _squash?.Kill();
        _ball.localScale = new Vector3(1.14f, 0.86f, 1f);
        _squash = _ball.DOScale(1f, 0.28f).SetEase(Ease.OutElastic).SetUpdate(true);

        // The word takes the hit and springs back.
        var word = _logoWords[index];
        word.DOKill();
        word.anchoredPosition = _wordRest[index];
        word.localScale = new Vector3(1.03f, 0.92f, 1f);
        word.DOScale(1f, 0.45f).SetEase(Ease.OutElastic).SetUpdate(true);
        word.DOPunchAnchorPos(new Vector2(0f, -18f), 0.3f, 6, 0.5f).SetUpdate(true);
    }

    // ----------------------------------------------------------------- trail

    private void Move(Vector2 p)
    {
        _ball.anchoredPosition = p;
        if (_trail == null || _trail.Length == 0) return;

        // Drop dots along the path, evenly spaced however fast the ball goes.
        var step = p - _lastDrop;
        var dist = step.magnitude;
        if (dist < _trailPitch) return;
        var n = Mathf.FloorToInt(dist / _trailPitch);
        if (_born == null) _born = new float[_trail.Length];
        for (var i = 1; i <= n; i++)
        {
            var dot = _trail[_nextDot];
            _born[_nextDot] = Time.unscaledTime;
            dot.enabled = true;
            dot.rectTransform.anchoredPosition = _lastDrop + step / dist * (_trailPitch * i);
            _nextDot = (_nextDot + 1) % _trail.Length;
        }
        _lastDrop += step / dist * (_trailPitch * n);
    }

    private void LateUpdate()
    {
        if (_trail == null || _born == null) return;
        for (var i = 0; i < _trail.Length; i++)
        {
            var dot = _trail[i];
            if (dot == null || !dot.enabled) continue;
            var age = (Time.unscaledTime - _born[i]) / _trailLife;
            if (age >= 1f) { dot.enabled = false; continue; }
            var c = dot.color; c.a = 1f - age * age; dot.color = c;
            dot.rectTransform.localScale = Vector3.one * (1f - 0.5f * age);
        }
    }
}
