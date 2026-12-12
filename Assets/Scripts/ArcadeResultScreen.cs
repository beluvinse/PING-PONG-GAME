using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Presentation of the results screen, one component for both outcomes.
///
///  - Layout: the screen is authored for a loss (text and buttons right, scores left). On a win the two
///    groups swap sides by a fixed shift, so nothing is duplicated.
///  - Ball: a yellow ball enters from off-screen, bounces on the WINNER's disc, flies to the loser's disc,
///    bounces again and drops out of the screen. Contact points are read from the discs' real rects when the
///    ball starts, so they follow any size or resolution. Dots appear behind it and fade out.
///  - Each hit squashes the ball a touch and gives the disc a small elastic reaction; the number is a child
///    of the disc, so it moves as part of the same unit.
///
/// Everything is DOTween with unscaled time, plays once per screen, and is killed and restored on hide.
/// </summary>
public class ArcadeResultScreen : MonoBehaviour
{
    [Header("Discs (YOU left, CPU right)")]
    [SerializeField] private RectTransform _playerDisc;
    [SerializeField] private RectTransform _opponentDisc;
    [SerializeField] private TMP_Text _playerValue;
    [SerializeField] private TMP_Text _opponentValue;

    [Header("Layout groups (authored for a loss)")]
    [SerializeField] private RectTransform[] _textGroup;       // title + buttons
    [SerializeField] private RectTransform[] _scoreGroup;      // heading + both discs
    [SerializeField] private float _textShiftOnWin = -1056f;
    [SerializeField] private float _scoreShiftOnWin = 860f;

    [Header("Ball")]
    [SerializeField] private RectTransform _ball;
    [SerializeField] private RectTransform _dotsRoot;
    [SerializeField] private Image[] _dots;
    [SerializeField] private float _dotPitch = 38f;
    [SerializeField] private float _dotLife = 0.8f;

    private Vector2[] _textRest, _scoreRest;
    private Sequence _seq;
    private Tween _hitA, _hitB, _squash;
    private int _nextDot;
    private float[] _dotBorn;
    private Vector2 _lastDrop;
    private bool _dropping;
    private bool _won;

    private void Cache()
    {
        if (_textRest != null) return;
        _textRest = new Vector2[_textGroup.Length];
        for (var i = 0; i < _textGroup.Length; i++) _textRest[i] = _textGroup[i].anchoredPosition;
        _scoreRest = new Vector2[_scoreGroup.Length];
        for (var i = 0; i < _scoreGroup.Length; i++) _scoreRest[i] = _scoreGroup[i].anchoredPosition;
    }

    /// <summary>Sets the composition for this result. Call before the screen becomes visible.</summary>
    public void Prepare(bool playerWon)
    {
        Cache();
        Stop();
        _won = playerWon;
        for (var i = 0; i < _textGroup.Length; i++)
            _textGroup[i].anchoredPosition = _textRest[i] + Vector2.right * (playerWon ? _textShiftOnWin : 0f);
        for (var i = 0; i < _scoreGroup.Length; i++)
            _scoreGroup[i].anchoredPosition = _scoreRest[i] + Vector2.right * (playerWon ? _scoreShiftOnWin : 0f);
        if (_ball != null) _ball.gameObject.SetActive(false);
        foreach (var d in _dots) if (d != null) d.enabled = false;
    }

    private void LateUpdate()
    {
        // The score number is a child of its disc and follows its size, so it reads as one piece.
        FitValue(_playerDisc, _playerValue);
        FitValue(_opponentDisc, _opponentValue);
        FadeDots();
    }

    private static void FitValue(RectTransform disc, TMP_Text value)
    {
        if (disc == null || value == null) return;
        value.fontSize = Mathf.Max(24f, disc.rect.height * 0.58f);
    }

    // ------------------------------------------------------------------ ball

    /// <summary>Starts the entrance. Both discs must already be at their final size.</summary>
    public void PlayBall()
    {
        if (_ball == null || _playerDisc == null || _opponentDisc == null) return;
        KillBall();

        var space = (RectTransform)_ball.parent;
        var r = space.rect;
        var radius = _ball.rect.height * 0.5f;

        var winner = _won ? _playerDisc : _opponentDisc;
        var loser = _won ? _opponentDisc : _playerDisc;
        var a = RestPoint(space, winner, radius);
        var b = RestPoint(space, loser, radius);

        // Win: in from the top left, out at the bottom right. Loss: mirrored.
        var dir = _won ? 1f : -1f;
        var margin = radius * 2f + 40f;
        var from = new Vector2(_won ? r.xMin - margin : r.xMax + margin, r.yMax + margin);
        var to = new Vector2(_won ? r.xMax + margin : r.xMin - margin, r.yMin - margin);
        // The way in is steep so the first bounce lands on the winner; the way out keeps its direction.
        from.x = Mathf.Clamp(a.x - dir * (r.width * 0.28f), r.xMin - margin, r.xMax + margin);

        var hop = Mathf.Max(220f, Mathf.Abs(a.x - b.x) * 0.45f);
        var firstDrop = Mathf.Abs(from.y - a.y);

        _ball.gameObject.SetActive(true);
        _ball.localScale = Vector3.one;
        _ball.anchoredPosition = from;
        _dropping = true; _lastDrop = from;

        _seq = DOTween.Sequence().SetUpdate(true);
        // 1. fall onto the winner: x steady, y accelerating
        _seq.Append(DOVirtual.Float(0f, 1f, Mathf.Lerp(0.45f, 0.7f, firstDrop / 1400f), t =>
            Move(new Vector2(Mathf.Lerp(from.x, a.x, t), Mathf.Lerp(from.y, a.y, t * t)))).SetEase(Ease.Linear));
        _seq.AppendCallback(() => Impact(winner, 1f));
        // 2. parabola to the loser: rises, slows at the top, falls faster
        _seq.Append(DOVirtual.Float(0f, 1f, 0.82f, t =>
            Move(Arc(a, b, hop, t))).SetEase(Ease.Linear));
        _seq.AppendCallback(() => Impact(loser, 1f));
        // 3. hop and fall out of the screen
        var exitHop = Mathf.Max(380f, hop * 1.45f);   // a ping-pong ball is light: it bounces high off the loser
        _seq.Append(DOVirtual.Float(0f, 1f, 1.35f, t =>
            Move(Arc(b, to, exitHop, t))).SetEase(Ease.Linear));
        _seq.AppendCallback(() => { _dropping = false; _ball.gameObject.SetActive(false); });
    }

    // y follows a parabola with its apex 'height' above the straight line; x is steady.
    private static Vector2 Arc(Vector2 p, Vector2 q, float height, float t) =>
        new Vector2(Mathf.Lerp(p.x, q.x, t), Mathf.Lerp(p.y, q.y, t) + 4f * height * t * (1f - t));

    private static Vector2 RestPoint(RectTransform space, RectTransform disc, float ballRadius)
    {
        var world = disc.TransformPoint(new Vector3(disc.rect.center.x, disc.rect.yMax, 0f));
        var local = (Vector2)space.InverseTransformPoint(world);
        return local + Vector2.up * (ballRadius - 3f);
    }

    private void Move(Vector2 p)
    {
        _ball.anchoredPosition = p;
        if (!_dropping) return;
        // Drop dots along the path, evenly spaced however fast the ball goes.
        var step = p - _lastDrop;
        var dist = step.magnitude;
        if (dist < _dotPitch) return;
        var n = Mathf.FloorToInt(dist / _dotPitch);
        for (var i = 1; i <= n; i++) Drop(_lastDrop + step / dist * (_dotPitch * i));
        _lastDrop += step / dist * (_dotPitch * n);
    }

    private void Drop(Vector2 at)
    {
        if (_dots == null || _dots.Length == 0) return;
        var dot = _dots[_nextDot];
        if (_dotBorn == null) _dotBorn = new float[_dots.Length];
        _dotBorn[_nextDot] = Time.unscaledTime;
        dot.enabled = true;
        dot.rectTransform.anchoredPosition = at;
        dot.rectTransform.localScale = Vector3.one;
        _nextDot = (_nextDot + 1) % _dots.Length;
    }

    private void FadeDots()
    {
        if (_dots == null || _dotBorn == null) return;
        for (var i = 0; i < _dots.Length; i++)
        {
            if (_dots[i] == null || !_dots[i].enabled) continue;
            var age = (Time.unscaledTime - _dotBorn[i]) / _dotLife;
            if (age >= 1f) { _dots[i].enabled = false; continue; }
            var c = _dots[i].color; c.a = 1f - age * age;
            _dots[i].color = c;
            _dots[i].rectTransform.localScale = Vector3.one * (1f - 0.5f * age);
        }
    }

    // --------------------------------------------------------------- impacts

    private void Impact(RectTransform disc, float strength)
    {
        AudioManager.Play(SoundId.TableBounce);

        _squash?.Kill();
        _ball.localScale = new Vector3(1f + 0.14f * strength, 1f - 0.14f * strength, 1f);
        _squash = _ball.DOScale(1f, 0.28f).SetEase(Ease.OutElastic).SetUpdate(true);

        // The disc takes the hit on its top edge (its pivot is at the bottom) and springs back.
        ref var tween = ref (disc == _playerDisc ? ref _hitA : ref _hitB);
        tween?.Kill();
        disc.localScale = new Vector3(1f + 0.05f * strength, 1f - 0.08f * strength, 1f);
        tween = disc.DOScale(1f, 0.5f).SetEase(Ease.OutElastic).SetUpdate(true);
    }

    // -------------------------------------------------------------- cleanup

    private void KillBall()
    {
        _seq?.Kill(); _squash?.Kill(); _hitA?.Kill(); _hitB?.Kill();
        _dropping = false;
        if (_ball != null) { _ball.localScale = Vector3.one; }
        if (_playerDisc != null) _playerDisc.localScale = Vector3.one;
        if (_opponentDisc != null) _opponentDisc.localScale = Vector3.one;
    }

    /// <summary>Cancels the animation and restores everything it touched.</summary>
    public void Stop()
    {
        KillBall();
        if (_ball != null) _ball.gameObject.SetActive(false);
        if (_dots != null) foreach (var d in _dots) if (d != null) d.enabled = false;
        _nextDot = 0;
    }

    private void OnDisable() => Stop();
}
