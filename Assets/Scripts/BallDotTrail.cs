using UnityEngine;

/// <summary>
/// Presentation only: the ball leaves a dotted trail (small discs) instead of a smooth ribbon.
/// It follows the old TrailRenderer's emitting flag, so BallController needs no changes:
/// dots appear while the rally is live and are cleared when it ends.
/// </summary>
public class BallDotTrail : MonoBehaviour
{
    [SerializeField] private TrailRenderer _trail;
    [SerializeField] private ParticleSystem _dots;

    private bool _wasEmitting;

    private void LateUpdate()
    {
        if (_trail == null || _dots == null) return;
        var on = _trail.emitting;
        if (on == _wasEmitting) return;
        _wasEmitting = on;
        var emission = _dots.emission;
        emission.enabled = on;
        if (!on) _dots.Clear();
    }
}
