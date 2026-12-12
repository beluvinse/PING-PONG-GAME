using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Main menu motion. The logo drops in once. After that, now and then, the paddle hits a ball:
///
///  1. a ball enters from the top right and falls towards the paddle (real ballistics: a launch velocity is
///     solved so it arrives at the contact point at the right moment, then gravity does the rest)
///  2. the paddle winds up (anticipation)
///  3. at the exact frame of contact the ball bounces off the paddle's real surface (reflection about the
///     paddle's current normal, plus the swing), the paddle kicks, a tiny ring flashes and a hit sound plays
///  4. the ball flies off up and to the left under gravity and the paddle settles back
///
/// Contact is computed from the disc's actual position, size and rotation when the ball is launched, so it
/// stays right if the layout changes. The paddle itself is moved only by <see cref="UIPressFeedback"/>
/// (the single owner of its springs), so idle hits, hover and click never fight over its transform.
/// Clicking Play uses the same machinery, faster and harder, and loads the scene just after the hit.
/// </summary>
public class ArcadeMenuIntro : MonoBehaviour
{
    [Header("Logo entrance")]
    [SerializeField] private RectTransform[] _logoWords;
    [SerializeField] private float _logoDrop = 900f;

    [Header("Paddle")]
    [Tooltip("The round face of the paddle: contact is computed against it.")]
    [SerializeField] private RectTransform _disc;
    [SerializeField] private UIPressFeedback _paddle;

    [Header("Ball (lives above the paddle)")]
    [SerializeField] private RectTransform _ball;
    [SerializeField] private float _entryMargin = 120f;

    [Header("Physics")]
    [Tooltip("Pixels per second squared.")]
    [SerializeField] private float _gravity = 2600f;
    [Tooltip("Seconds from entering the screen to touching the paddle.")]
    [SerializeField] private float _flightTime = 0.8f;
    [Range(0.3f, 1.2f)]
    [SerializeField] private float _restitution = 0.85f;
    [Tooltip("Extra speed the swing gives the ball, along the paddle's normal (px/s).")]
    [SerializeField] private float _swingBoost = 900f;

    [Header("Paddle motion")]
    [SerializeField] private float _windUpTime = 0.22f;
    [SerializeField] private float _windUpAngle = -9f;
    [SerializeField] private Vector2 _windUpOffset = new Vector2(10f, -12f);
    [Tooltip("Angular velocity (deg/s) given at contact.")]
    [SerializeField] private float _hitAngularKick = 620f;
    [Tooltip("Positional velocity (px/s) given at contact.")]
    [SerializeField] private Vector2 _hitShove = new Vector2(-300f, 230f);

    [Header("Impact")]
    [SerializeField] private float _ballSquash = 0.16f;
    [SerializeField] private RectTransform _impactRing;
    [SerializeField] private float _ringDuration = 0.26f;
    [SerializeField] private float _ringSize = 1.25f;
    [SerializeField] private SoundId _hitSound = SoundId.PaddleHit;

    [Header("Trail (short, fades behind the ball)")]
    [SerializeField] private Image[] _trail;
    [SerializeField] private float _trailPitch = 30f;
    [SerializeField] private float _trailLife = 0.22f;

    [Header("Rhythm")]
    [Tooltip("Seconds after the logo lands before the first hit.")]
    [SerializeField] private float _firstDelay = 1.4f;
    [SerializeField] private float _restMin = 5f;
    [SerializeField] private float _restMax = 9f;

    [Header("Click on Play")]
    [SerializeField] private float _clickFlightTime = 0.36f;
    [SerializeField] private float _clickBoost = 1900f;
    [SerializeField] private float _clickKickScale = 1.9f;
    [Tooltip("Seconds between the hit and loading the game.")]
    [SerializeField] private float _clickHold = 0.3f;

    private Vector2[] _wordRest;
    private Sequence _logo;
    private Tween _drive, _ringTween, _squash;
    private float _nextHit;
    private bool _busy, _logoDone, _clicked;
    private Vector2 _lastDrop;
    private float[] _born;
    private int _nextDot;
    private bool _flying;

    /// <summary>True while a click strike is running; further clicks are ignored.</summary>
    public bool Busy => _clicked;

    private void OnEnable()
    {
        if (_wordRest == null)
        {
            _wordRest = new Vector2[_logoWords.Length];
            for (var i = 0; i < _logoWords.Length; i++) _wordRest[i] = _logoWords[i].anchoredPosition;
        }
        _clicked = false;
        PlayLogo();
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
        HideBall();
    }

    private void KillAll()
    {
        _logo?.Kill(); _drive?.Kill(); _ringTween?.Kill(); _squash?.Kill();
        _busy = false; _flying = false;
        if (_paddle != null) _paddle.SetPose(0f, Vector2.zero);
        foreach (var w in _logoWords) if (w != null) w.DOKill();
    }

    // ------------------------------------------------------------------ logo

    private void PlayLogo()
    {
        KillAll();
        _logoDone = false;
        _logo = DOTween.Sequence().SetUpdate(true);
        for (var i = 0; i < _logoWords.Length; i++)
        {
            var w = _logoWords[i];
            w.anchoredPosition = _wordRest[i] + Vector2.up * _logoDrop;
            w.localScale = Vector3.one;
            var at = 0.08f + (_logoWords.Length - 1 - i) * 0.22f;   // the lower word lands first, the upper drops onto it
            _logo.Insert(at, w.DOAnchorPos(_wordRest[i], 0.62f).SetEase(Ease.OutBounce));
            _logo.Insert(at + 0.36f, w.DOScale(new Vector3(1.04f, 0.94f, 1f), 0.07f).SetEase(Ease.OutQuad));
            _logo.Insert(at + 0.43f, w.DOScale(1f, 0.22f).SetEase(Ease.OutElastic));
        }
        _logo.OnComplete(() => { _logoDone = true; _nextHit = Time.unscaledTime + _firstDelay; });
        HideBall();
    }

    // -------------------------------------------------------------- scheduler

    private void Update()
    {
        if (_disc == null || !_disc.gameObject.activeInHierarchy)
        {
            // The menu screen is hidden (settings are open): drop whatever is in flight.
            if (_busy && !_clicked) { _drive?.Kill(); _busy = false; _flying = false; HideBall(); }
            return;
        }
        if (!_logoDone || _busy || _clicked) return;
        if (Time.unscaledTime < _nextHit) return;
        if (_paddle != null && _paddle.Engaged) { _nextHit = Time.unscaledTime + 1f; return; }   // the player is using it
        Strike(_flightTime, _swingBoost, 1f, null, 0f);
    }

    /// <summary>The click version: harder, faster, and calls <paramref name="then"/> just after the hit.</summary>
    public void StrikeAndThen(Action then)
    {
        if (_clicked) return;
        _clicked = true;
        _drive?.Kill(); _busy = false;
        Strike(_clickFlightTime, _clickBoost, _clickKickScale, then, _clickHold);
    }

    // ----------------------------------------------------------------- strike

    private void Strike(float flight, float boost, float kickScale, Action then, float hold)
    {
        if (_ball == null || _disc == null) return;
        var space = (RectTransform)_ball.parent;
        var r = space.rect;
        var ballR = _ball.rect.height * 0.5f;

        // Contact point from the disc's real geometry (position, size and rotation right now).
        var centre = (Vector2)space.InverseTransformPoint(_disc.TransformPoint(_disc.rect.center));
        var edge = (Vector2)space.InverseTransformPoint(_disc.TransformPoint(_disc.rect.center + Vector2.right * _disc.rect.width * 0.5f));
        var radius = Vector2.Distance(centre, edge);
        var n = ((Vector2)space.InverseTransformDirection(_disc.up)).normalized;        // the face's outward normal
        var contact = centre + n * (radius + ballR);

        // Enter from the top right; solve the launch velocity that lands on the contact point after 'flight'.
        var a = new Vector2(0f, -_gravity);
        var start = new Vector2(r.xMax + _entryMargin, r.yMax + _entryMargin);
        var v0 = (contact - start - 0.5f * a * flight * flight) / flight;
        var vIn = v0 + a * flight;

        // Bounce: reflect about the paddle's normal, damped, and add what the swing gives.
        var vOut = vIn - (1f + _restitution) * Vector2.Dot(vIn, n) * n + n * boost;

        // How long until it leaves the screen after the hit.
        var after = 0.2f;
        while (after < 3f)
        {
            var p = contact + vOut * after + 0.5f * a * after * after;
            if (p.y > r.yMax + _entryMargin || p.x < r.xMin - _entryMargin || p.y < r.yMin - _entryMargin) break;
            after += 1f / 60f;
        }

        _busy = true; _flying = true;
        var hit = false; var windUp = false;
        _ball.gameObject.SetActive(true);
        _ball.localScale = Vector3.one;
        _ball.anchoredPosition = start;
        _lastDrop = start;
        var total = flight + after;

        _drive = DOVirtual.Float(0f, total, total, t =>
        {
            if (!windUp && t >= flight - _windUpTime)
            {
                windUp = true;
                if (_paddle != null) _paddle.SetPose(_windUpAngle, _windUpOffset);
            }
            Vector2 p;
            if (t < flight) p = start + v0 * t + 0.5f * a * t * t;
            else
            {
                if (!hit) { hit = true; Impact(contact, n, kickScale, then, hold); }
                var d = t - flight;
                p = contact + vOut * d + 0.5f * a * d * d;
            }
            _ball.anchoredPosition = p;
            DropTrail(p);
        }).SetEase(Ease.Linear).SetUpdate(true).OnComplete(() =>
        {
            _flying = false; _busy = false;
            HideBall();
            _nextHit = Time.unscaledTime + UnityEngine.Random.Range(_restMin, _restMax);
        });
    }

    private void Impact(Vector2 point, Vector2 normal, float kickScale, Action then, float hold)
    {
        AudioManager.Play(_hitSound);

        if (_paddle != null)
        {
            _paddle.SetPose(0f, Vector2.zero);                       // release the wind-up: the springs snap through
            _paddle.Kick(_hitAngularKick * kickScale, _hitShove * kickScale, new Vector2(-1.2f, 2.2f) * kickScale);
        }

        _squash?.Kill();
        // Flatten along the normal for an instant, then spring back. Subtle.
        var s = _ballSquash * Mathf.Min(1.5f, kickScale);
        _ball.localScale = new Vector3(1f + s, 1f - s, 1f);
        _squash = _ball.DOScale(1f, 0.22f).SetEase(Ease.OutElastic).SetUpdate(true);

        if (_impactRing != null)
        {
            _ringTween?.Kill();
            _impactRing.gameObject.SetActive(true);
            _impactRing.anchoredPosition = point - normal * (_ball.rect.height * 0.5f);
            _impactRing.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg - 90f);
            var img = _impactRing.GetComponent<Image>();
            _impactRing.localScale = Vector3.one * 0.4f;
            SetAlpha(img, 0.9f);
            _ringTween = DOTween.Sequence().SetUpdate(true)
                .Join(_impactRing.DOScale(_ringSize, _ringDuration).SetEase(Ease.OutCubic))
                .Join(DOVirtual.Float(0.9f, 0f, _ringDuration, v => SetAlpha(img, v)))
                .OnComplete(() => _impactRing.gameObject.SetActive(false));
        }

        if (then != null) DOVirtual.DelayedCall(hold, () => then(), true);
    }

    // ------------------------------------------------------------------ trail

    private void DropTrail(Vector2 p)
    {
        if (_trail == null || _trail.Length == 0) return;
        var step = p - _lastDrop;
        var dist = step.magnitude;
        if (dist < _trailPitch) return;
        var n = Mathf.FloorToInt(dist / _trailPitch);
        if (_born == null) _born = new float[_trail.Length];
        for (var i = 1; i <= n; i++)
        {
            var at = _lastDrop + step / dist * (_trailPitch * i);
            var dot = _trail[_nextDot];
            _born[_nextDot] = Time.unscaledTime;
            dot.enabled = true;
            dot.rectTransform.anchoredPosition = at;
            _nextDot = (_nextDot + 1) % _trail.Length;
        }
        _lastDrop += step / dist * (_trailPitch * n);
    }

    private void LateUpdate()
    {
        if (_trail == null || _born == null) return;
        for (var i = 0; i < _trail.Length; i++)
        {
            if (_trail[i] == null || !_trail[i].enabled) continue;
            var age = (Time.unscaledTime - _born[i]) / _trailLife;
            if (age >= 1f) { _trail[i].enabled = false; continue; }
            SetAlpha(_trail[i], 0.7f * (1f - age));
            _trail[i].rectTransform.localScale = Vector3.one * (1f - 0.6f * age);
        }
    }

    private static void SetAlpha(Image img, float a)
    {
        if (img == null) return;
        var c = img.color; c.a = a; img.color = c;
    }

    private void HideBall()
    {
        if (_ball != null) { _ball.DOKill(); _ball.localScale = Vector3.one; _ball.gameObject.SetActive(false); }
        if (_impactRing != null) _impactRing.gameObject.SetActive(false);
        if (_trail != null) foreach (var t in _trail) if (t != null) t.enabled = false;
    }
}
