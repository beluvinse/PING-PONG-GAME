using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// The big "POINT!" that drops in when somebody scores, in the colour of who scored.
/// Presentation only: it listens to the match and never touches it.
/// </summary>
public class PointBanner : MonoBehaviour
{
    [SerializeField] private MatchController _matchController;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private Color _playerColor = new Color(1f, 0.353f, 0.31f);
    [SerializeField] private Color _opponentColor = new Color(0.561f, 0.749f, 1f);
    [SerializeField, Min(0f)] private float _dropHeight = 220f;
    [SerializeField, Min(0f)] private float _hold = 0.55f;

    private Sequence _sequence;
    private Vector2 _home;

    private void Awake()
    {
        _home = _label.rectTransform.anchoredPosition;
        _label.enabled = false;
    }

    private void OnEnable()
    {
        if (_matchController != null) _matchController.OnPointWon += Show;
    }

    private void OnDisable()
    {
        if (_matchController != null) _matchController.OnPointWon -= Show;
        _sequence?.Kill();
        _label.enabled = false;
    }

    private void Show(MatchController.Side scorer)
    {
        // The winning point goes straight to the results screen.
        if (_matchController.IsMatchOver()) return;

        var rect = _label.rectTransform;
        _sequence?.Kill();
        _label.enabled = true;
        _label.color = scorer == MatchController.Side.Player ? _playerColor : _opponentColor;
        _label.alpha = 0f;
        rect.anchoredPosition = _home + Vector2.up * _dropHeight;
        rect.localScale = new Vector3(0.85f, 1.15f, 1f);

        // A ball's bounce: fall, squash on impact, hop back, settle. Then it floats off.
        _sequence = DOTween.Sequence().SetUpdate(true);
        _sequence.Append(rect.DOAnchorPos(_home, 0.2f).SetEase(Ease.InQuad));
        _sequence.Join(_label.DOFade(1f, 0.1f));
        _sequence.Append(rect.DOScale(new Vector3(1.2f, 0.78f, 1f), 0.08f).SetEase(Ease.OutQuad));
        _sequence.Append(rect.DOScale(new Vector3(0.95f, 1.06f, 1f), 0.12f).SetEase(Ease.OutQuad));
        _sequence.Join(rect.DOAnchorPos(_home + Vector2.up * 36f, 0.12f).SetEase(Ease.OutQuad));
        _sequence.Append(rect.DOScale(Vector3.one, 0.14f).SetEase(Ease.InOutQuad));
        _sequence.Join(rect.DOAnchorPos(_home, 0.14f).SetEase(Ease.InQuad));
        _sequence.AppendInterval(_hold);
        _sequence.Append(rect.DOAnchorPos(_home + Vector2.up * 60f, 0.22f).SetEase(Ease.InQuad));
        _sequence.Join(_label.DOFade(0f, 0.22f));
        _sequence.OnComplete(() => _label.enabled = false);
    }
}
