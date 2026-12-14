using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Life for the avatar preview in the options screen: a slow idle breath, a squash-and-stretch when the
/// expression changes (the new face appears at the peak of the squash) and a soft cross-fade when the
/// skin colour changes. Visual only: it never writes to <see cref="GameOptions"/>.
/// </summary>
public class AvatarPreviewFx : MonoBehaviour
{
    [SerializeField] private Image _body;
    [SerializeField] private Image _face;

    [Header("Idle")]
    [SerializeField] private float _breathAmount = 0.014f;
    [SerializeField] private float _breathPeriod = 3.2f;

    [Header("Change")]
    [SerializeField] private float _colorFade = 0.28f;
    [SerializeField] private float _squash = 0.14f;

    private Vector3 _base;
    private Vector2 _pulse = Vector2.one;
    private Tween _pulseTween;
    private Tween _fadeTween;
    private Image _ghost;

    private void Awake() => _base = transform.localScale;

    private void OnDisable()
    {
        _pulseTween?.Kill(); _fadeTween?.Kill();
        _pulse = Vector2.one;
        transform.localScale = _base;
        if (_ghost != null) _ghost.enabled = false;
    }

    private void Update()
    {
        var b = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / _breathPeriod) * _breathAmount;
        transform.localScale = new Vector3(_base.x * _pulse.x * (1f + b), _base.y * _pulse.y * (1f - b), _base.z);
    }

    /// <summary>Shows a stored choice with no animation (the screen is opening).</summary>
    public void Snap(Sprite body, Sprite face)
    {
        _pulseTween?.Kill(); _fadeTween?.Kill();
        _pulse = Vector2.one;
        if (_ghost != null) _ghost.enabled = false;
        Set(_body, body); Set(_face, face);
    }

    public void ChangeSkin(Sprite body)
    {
        if (_body == null || _body.sprite == body) return;
        if (!isActiveAndEnabled || _body.sprite == null) { Set(_body, body); return; }

        EnsureGhost();
        _fadeTween?.Kill();
        _ghost.sprite = _body.sprite;
        _ghost.color = Color.white;
        _ghost.enabled = true;
        Set(_body, body);
        _fadeTween = _ghost.DOFade(0f, _colorFade).SetEase(Ease.OutQuad).SetUpdate(true)
            .OnComplete(() => _ghost.enabled = false);
    }

    public void ChangeExpression(Sprite face)
    {
        if (_face == null || _face.sprite == face) return;
        if (!isActiveAndEnabled) { Set(_face, face); return; }

        _pulseTween?.Kill();
        var s = _squash;
        _pulseTween = DOTween.Sequence().SetUpdate(true)
            .Append(DOTween.To(() => _pulse, v => _pulse = v, new Vector2(1f + s, 1f - s), 0.08f).SetEase(Ease.OutQuad))
            .AppendCallback(() => Set(_face, face))
            .Append(DOTween.To(() => _pulse, v => _pulse = v, new Vector2(1f - s * 0.6f, 1f + s * 0.8f), 0.10f).SetEase(Ease.OutQuad))
            .Append(DOTween.To(() => _pulse, v => _pulse = v, Vector2.one, 0.22f).SetEase(Ease.OutBack, 2f));
    }

    private static void Set(Image image, Sprite sprite)
    {
        if (image == null) return;
        image.sprite = sprite;
        image.enabled = sprite != null;
    }

    private void EnsureGhost()
    {
        if (_ghost != null) return;
        var go = new GameObject("BodyFade", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_body.transform.parent, false);
        rt.SetSiblingIndex(_body.transform.GetSiblingIndex() + 1);       // above the body, below the face
        var src = _body.rectTransform;
        rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
        rt.offsetMin = src.offsetMin; rt.offsetMax = src.offsetMax;
        _ghost = go.GetComponent<Image>();
        _ghost.raycastTarget = false;
        _ghost.preserveAspect = _body.preserveAspect;
        _ghost.type = _body.type;
    }
}
