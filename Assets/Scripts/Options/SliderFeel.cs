using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The handle swells a little while it is held, and (optionally) a sound plays when it is let go,
/// so a volume change can be heard at its new level. Sits next to the Slider; changes no values.
/// </summary>
[RequireComponent(typeof(Slider))]
public class SliderFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private float _heldScale = 1.22f;
    [SerializeField] private bool _soundOnRelease;
    [SerializeField] private SoundId _releaseSound = SoundId.PaddleHit;

    private RectTransform _handle;
    private bool _held;

    private void Awake() => _handle = GetComponent<Slider>().handleRect;

    private void OnDisable()
    {
        _held = false;
        if (_handle != null) { _handle.DOKill(); _handle.localScale = Vector3.one; }
    }

    public void OnPointerDown(PointerEventData e) { _held = true; Scale(_heldScale, 0.12f, Ease.OutBack); }

    public void OnPointerUp(PointerEventData e)
    {
        if (!_held) return;
        _held = false;
        Scale(1f, 0.18f, Ease.OutBack);
        if (_soundOnRelease) AudioManager.Play(_releaseSound);
    }

    private void Scale(float s, float t, Ease ease)
    {
        if (_handle == null) return;
        _handle.DOKill();
        _handle.DOScale(s, t).SetEase(ease).SetUpdate(true);
    }
}
