using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Presentation only: a row of dots that fill as a side scores toward the match target.
/// Reads MatchController's public scores; never writes to it.
/// </summary>
public class ScorePips : MonoBehaviour
{
    [SerializeField] private MatchController _matchController;
    [SerializeField] private bool _player = true;
    [SerializeField] private Image[] _pips;
    [SerializeField] private Color _on = Color.white;
    [SerializeField] private Color _off = Color.gray;
    [Tooltip("Fill from the last dot to the first (the right-hand side's mirror).")]
    [SerializeField] private bool _fillFromEnd;

    private int _shown = -1;

    private void LateUpdate()
    {
        if (_matchController == null || _pips == null) return;
        var score = Mathf.Clamp(_player ? _matchController.playerScore : _matchController.aiScore, 0, _pips.Length);
        if (score == _shown) return;
        var previous = _shown;
        _shown = score;
        for (var i = 0; i < _pips.Length; i++)
        {
            if (_pips[i] == null) continue;
            var lit = _fillFromEnd ? i >= _pips.Length - score : i < score;
            _pips[i].color = lit ? _on : _off;
            var justLit = lit && previous >= 0 && score > previous && (_fillFromEnd ? i >= _pips.Length - score && i < _pips.Length - previous : i >= previous && i < score);
            if (justLit)
            {
                _pips[i].rectTransform.DOKill();
                _pips[i].rectTransform.localScale = Vector3.one * 1.8f;
                _pips[i].rectTransform.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
            }
        }
    }
}
