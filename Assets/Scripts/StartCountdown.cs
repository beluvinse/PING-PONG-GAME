using System;
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// "3, 2, 1, GO!" as four images shown one after another on a single Image,
/// driven by one DOTween sequence. Each step pops in, holds, and pops out; when
/// the last one clears, the finished callbacks fire so the match can start.
/// Drop it on the countdown object and hook <see cref="onFinished"/>.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class StartCountdown : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Leave empty to use an Image on this object or its children.")]
    [SerializeField] private Image _display;
    [Tooltip("Optional. When set, the steps are written as text instead of sprites, and the Image is hidden.")]
    [SerializeField] private TMP_Text _label;
    [SerializeField] private string[] _labels = { "3", "2", "1", "GO!" };

    [Header("Steps")]
    [Tooltip("Shown in order: 3, 2, 1 and the GO! image last. An empty slot is a blank beat.")]
    [SerializeField] private Sprite[] _steps = new Sprite[4];
    [Tooltip("Each image takes its own pixel size, so a wide GO! is not squeezed into the same box as a 3.")]
    [SerializeField] private bool _useNativeSize = true;
    [Tooltip("Multiplies that native size, to resize every step at once.")]
    [SerializeField] private float _nativeSizeScale = 1f;

    [Header("Bounce (text mode)")]
    [Tooltip("How high above its resting place each number starts its fall.")]
    [SerializeField] private float _dropHeight = 300f;
    [Tooltip("The little hop after the first impact.")]
    [SerializeField] private float _hopHeight = 44f;
    [Tooltip("Half the height of a glyph, so a squash stays planted on the 'floor' under the number.")]
    [SerializeField] private float _glyphHalfHeight = 175f;

    [Header("Timing (seconds, per step)")]
    [Tooltip("Waits for the scene wipe to finish before counting.")]
    [SerializeField] private bool _waitForSceneTransition = true;
    [SerializeField] private float _startDelay = 0.15f;
    [SerializeField] private float _popIn = 0.25f;
    [SerializeField] private float _hold = 0.35f;
    [SerializeField] private float _popOut = 0.2f;

    [Header("Motion")]
    [SerializeField] private float _fromScale = 0.4f;
    [SerializeField] private float _toScale = 1.7f;
    [SerializeField] private Ease _popInEase = Ease.OutBack;
    [SerializeField] private Ease _popOutEase = Ease.InBack;
    [Tooltip("On means the countdown still runs while the game is frozen (timeScale 0).")]
    [SerializeField] private bool _useUnscaledTime = true;

    /// <summary>Named subclass so the sprite event shows up in the Inspector.</summary>
    [Serializable] public class StepEvent : UnityEvent<Sprite> { }

    [Header("Events")]
    [Tooltip("Fires once per step, with the image about to be shown.")]
    public StepEvent onStep;
    [Tooltip("Fires when 'GO!' has cleared the screen.")]
    public UnityEvent onFinished;

    /// <summary>Raised when the count begins, and when GO! starts to leave (text mode).</summary>
    public event Action Started;
    public event Action GoLeaving;

    /// <summary>Same as <see cref="onFinished"/>, for wiring from code.</summary>
    public event Action Finished;

    /// <summary>True from the first number until 'GO!' clears.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>How long a full run takes, start delay included.</summary>
    public float TotalDuration =>
        _startDelay + StepCount * (_popIn + _hold + _popOut);

    private bool TextMode => _label != null && _labels != null && _labels.Length > 0;
    private int StepCount => TextMode ? _labels.Length : (_steps == null ? 0 : _steps.Length);

    private CanvasGroup _group;
    private RectTransform _rect;
    private Sequence _sequence;

    // Pose of the number while it bounces: height above rest, squash scale, opacity.
    private Vector2 _labelHome;
    private float _lift, _alpha = 1f;
    private Vector2 _scale = Vector2.one;
    private bool _homesCached;

    private void CacheHomes()
    {
        if (_homesCached) return;
        _homesCached = true;
        if (TextMode) _labelHome = _label.rectTransform.anchoredPosition;
    }

    private void ApplyPose()
    {
        if (!TextMode) return;
        var rt = _label.rectTransform;
        // Scaling is about the centre; lifting by the lost half-height keeps the squash sitting on the floor.
        rt.anchoredPosition = _labelHome + new Vector2(0f, _lift - (1f - _scale.y) * _glyphHalfHeight);
        rt.localScale = new Vector3(_scale.x, _scale.y, 1f);
        _label.alpha = _alpha;
    }

    private void HideAll()
    {
        if (_group != null) _group.alpha = 0f;
        if (TextMode) { _alpha = 0f; ApplyPose(); }
    }

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _rect = (RectTransform)transform;
        if (_display == null) _display = GetComponentInChildren<Image>(true);

        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;
        CacheHomes();
        HideAll();
    }

    private void OnEnable() => StartCoroutine(PlayWhenReady());

    private void OnDisable()
    {
        // Tweens outlive a disabled object otherwise, and would pop the label
        // back up on the next scene.
        _sequence?.Kill();
        _sequence = null;
        IsRunning = false;
        if (_group != null) HideAll();
    }

    private IEnumerator PlayWhenReady()
    {
        if (_waitForSceneTransition)
            while (SceneTransition.IsBusy) yield return null;

        Play();
    }

    /// <summary>Restarts the countdown from the first step.</summary>
    public void Play()
    {
        if (_display == null && !TextMode)
        {
            Debug.LogWarning($"{name}: StartCountdown has no Image to show the steps on.", this);
            return;
        }

        _sequence?.Kill();
        IsRunning = true;
        CacheHomes();
        _group.alpha = TextMode ? 1f : 0f;        // text mode fades the number itself
        if (TextMode) { _alpha = 0f; ApplyPose(); }

        _sequence = DOTween.Sequence()
            .SetUpdate(_useUnscaledTime)      // keeps counting while timeScale is 0
            .SetId(this);
        Started?.Invoke();

        _sequence.AppendInterval(_startDelay);

        for (var i = 0; i < StepCount; i++)
            AppendStep(_sequence, i, last: i == StepCount - 1);

        _sequence.OnComplete(() =>
        {
            if (TextMode) HideAll();
            IsRunning = false;
            _sequence = null;
            onFinished?.Invoke();
            Finished?.Invoke();
        });
    }

    /// <summary>Stops the countdown where it is, without firing the callbacks.</summary>
    public void Cancel()
    {
        _sequence?.Kill();
        _sequence = null;
        IsRunning = false;
        HideAll();
    }

    private Tween To(Vector2 target, float time, Ease ease) =>
        DOTween.To(() => _scale, v => { _scale = v; ApplyPose(); }, target, time).SetEase(ease);

    private Tween Lift(float target, float time, Ease ease) =>
        DOTween.To(() => _lift, v => { _lift = v; ApplyPose(); }, target, time).SetEase(ease);

    // One number: it falls, hits the floor and squashes, hops once, lands again softly and settles.
    // The same three phases as before (in / hold / out), so the countdown lasts exactly as long as it did.
    private void AppendBounceStep(Sequence sequence, int index, bool last)
    {
        var fall = _popIn * 0.36f; var squash = _popIn * 0.12f; var up = _popIn * 0.20f;
        var down = _popIn * 0.16f; var settle = _popIn * 0.16f;

        sequence.AppendCallback(() =>
        {
            _label.enabled = true;
            _label.text = _labels[index];
            _lift = _dropHeight; _alpha = 1f; _scale = new Vector2(0.94f, 1.08f);   // a little stretched while it falls
            ApplyPose();
            onStep?.Invoke(null);
        });

        sequence.Append(Lift(0f, fall, Ease.InQuad));                                // gravity: it speeds up
        sequence.AppendCallback(() => AudioManager.Play(last ? SoundId.CountdownGo : SoundId.CountdownTick));   // sound on the impact
        sequence.Append(To(new Vector2(last ? 1.28f : 1.2f, last ? 0.72f : 0.8f), squash, Ease.OutQuad));       // impact
        sequence.Append(Lift(_hopHeight * (last ? 1.5f : 1f), up, Ease.OutQuad))
                .Join(To(new Vector2(0.96f, 1.06f), up, Ease.OutQuad));              // rebound, stretching
        sequence.Append(Lift(0f, down, Ease.InQuad))
                .Join(To(new Vector2(1.06f, 0.94f), down, Ease.InQuad));             // second, softer landing
        sequence.Append(To(Vector2.one, settle, Ease.OutBack));                      // recovery

        sequence.AppendInterval(_hold);

        if (last)
        {
            // GO! leaves fast and forward: it swells past the camera while the serve line fades with it.
            sequence.AppendCallback(() => GoLeaving?.Invoke());       // whatever shares the screen leaves with GO!
            var o = DOTween.Sequence();
            o.Join(To(new Vector2(2.1f, 2.1f), _popOut, Ease.InQuad));
            o.Join(Lift(70f, _popOut, Ease.InQuad));
            o.Join(DOTween.To(() => _alpha, v => { _alpha = v; ApplyPose(); }, 0f, _popOut).SetEase(Ease.InQuad));
            sequence.Append(o);
        }
        else
        {
            var o = DOTween.Sequence();
            o.Join(Lift(36f, _popOut, Ease.InQuad));
            o.Join(To(new Vector2(0.92f, 1.1f), _popOut, Ease.InQuad));
            o.Join(DOTween.To(() => _alpha, v => { _alpha = v; ApplyPose(); }, 0f, _popOut).SetEase(Ease.InQuad));
            sequence.Append(o);
        }
    }

    private void AppendStep(Sequence sequence, int index, bool last)
    {
        if (TextMode) { AppendBounceStep(sequence, index, last); return; }

        var sprite = TextMode || _steps == null || index >= _steps.Length ? null : _steps[index];

        // The callback swaps the sprite (or the text), so every step reuses the
        // same graphic and the sequence stays one object instead of four.
        sequence.AppendCallback(() =>
        {
            if (TextMode)
            {
                if (_display != null) _display.enabled = false;
                _label.enabled = true;
                _label.text = _labels[index];
            }
            else
            {
                _display.sprite = sprite;
                _display.enabled = sprite != null;       // an Image with no sprite draws a white box
                if (sprite != null && _useNativeSize)
                {
                    _display.SetNativeSize();
                    _display.rectTransform.sizeDelta *= _nativeSizeScale;
                }
            }

            AudioManager.Play(last ? SoundId.CountdownGo : SoundId.CountdownTick);
            _rect.localScale = Vector3.one * _fromScale;
            onStep?.Invoke(sprite);
        });

        sequence.Append(_rect.DOScale(1f, _popIn).SetEase(_popInEase))
                .Join(_group.DOFade(1f, _popIn * 0.6f));

        sequence.AppendInterval(_hold);

        sequence.Append(_rect.DOScale(_toScale, _popOut).SetEase(_popOutEase))
                .Join(_group.DOFade(0f, _popOut));
    }
}
