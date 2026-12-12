using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Press feel for the arcade buttons, driven by springs so it stays coherent when the player
/// hovers, clicks and leaves quickly: nothing is "restarted", the spring just chases a new target.
///
///  - hover: a small lift with a little overshoot
///  - press: squash (wider, lower) and, for paddle-shaped buttons, the paddle pulls back
///  - release: the squash snaps back past rest (a hit), then settles
///
/// It moves the object it sits on, so put it on the root of whatever has to move as one piece
/// (the play paddle's face carries its handle as a child). It also tints the graphics itself, so
/// the whole unit lights up together; set the Selectable's transition to None.
/// Purely visual: it never touches what the button does.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIPressFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
                               IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    [Header("Scale")]
    [SerializeField] private float _hoverScale = 1.04f;
    [SerializeField] private Vector2 _pressScale = new Vector2(1.05f, 0.9f);

    [Header("Swing (paddle-shaped buttons)")]
    [Tooltip("Degrees. The button leans this way on hover, pulls back on press and swings through on release. 0 = no rotation.")]
    [SerializeField] private float _swing = 0f;

    [Header("Tint")]
    [Tooltip("Empty = the Graphic on this object. Include every piece that has to light up together.")]
    [SerializeField] private Graphic[] _tint;
    [SerializeField] private float _hoverLighten = 0.14f;
    [SerializeField] private float _pressDarken = 0.16f;
    [SerializeField] private Color _darkTone = new Color(0.1f, 0.04f, 0.22f, 1f);

    [Header("Spring")]
    [SerializeField] private float _stiffness = 380f;
    [SerializeField] private float _damping = 21f;

    private Selectable _selectable;
    private Color[] _base;
    private bool _hover, _down, _selected;
    private Vector2 _scale = Vector2.one, _scaleVel;
    private float _angle, _angleVel;
    private float _mix;          // +1 hover, -1 pressed, 0 rest

    private void Awake() => _selectable = GetComponent<Selectable>();

    private void OnEnable()
    {
        _hover = _down = _selected = false;
        _scale = Vector2.one; _scaleVel = Vector2.zero;
        _angle = _angleVel = 0f; _mix = 0f;
        // A Selectable that tints on its own would fight this: leave the colour to it.
        if (_selectable != null && _selectable.transition == Selectable.Transition.ColorTint) _tint = new Graphic[0];
        else if (_tint == null || _tint.Length == 0)
        {
            var own = GetComponent<Graphic>();
            _tint = own != null ? new[] { own } : new Graphic[0];
        }
        _base = new Color[_tint.Length];
        for (var i = 0; i < _tint.Length; i++) _base[i] = _tint[i] != null ? _tint[i].color : Color.white;
        Apply();
    }

    private void OnDisable()
    {
        ((RectTransform)transform).localScale = Vector3.one;
        ((RectTransform)transform).localRotation = Quaternion.identity;
        if (_tint == null || _base == null) return;
        for (var i = 0; i < _tint.Length; i++) if (_tint[i] != null) _tint[i].color = _base[i];
    }

    public void OnPointerEnter(PointerEventData e) { _hover = true; _scaleVel += new Vector2(1.6f, 1.6f); _angleVel += _swing * 4f; }
    public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) _down = true; }
    public void OnSelect(BaseEventData e) => _selected = true;
    public void OnDeselect(BaseEventData e) => _selected = false;

    public void OnPointerUp(PointerEventData e)
    {
        if (!_down) return;
        _down = false;
        Hit();
    }

    /// <summary>The snap after a press, also usable from outside (a ball landing on the paddle).</summary>
    public void Hit()
    {
        _scaleVel += new Vector2(-3.2f, 5.5f);
        _angleVel += _swing * 55f;
    }

    private bool Live => _selectable == null || _selectable.IsInteractable();

    private void Update()
    {
        // Unscaled, so it works while paused, and clamped so a hitch cannot blow the spring up.
        var dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        if (dt <= 0f) return;

        var live = Live;
        var hovered = live && (_hover || _selected);
        var pressed = live && _down;

        Vector2 targetScale = pressed ? _pressScale : hovered ? Vector2.one * _hoverScale : Vector2.one;
        var targetAngle = pressed ? -_swing : hovered ? _swing * 0.3f : 0f;
        var targetMix = pressed ? -1f : hovered ? 1f : 0f;

        // Semi-implicit Euler, two substeps for stability at low frame rates.
        var h = dt * 0.5f;
        for (var i = 0; i < 2; i++)
        {
            _scaleVel += ((targetScale - _scale) * _stiffness - _scaleVel * _damping) * h;
            _scale += _scaleVel * h;
            _angleVel += ((targetAngle - _angle) * _stiffness - _angleVel * _damping) * h;
            _angle += _angleVel * h;
        }
        _mix = Mathf.MoveTowards(_mix, targetMix, dt * 9f);

        Apply();
    }

    private void Apply()
    {
        var rt = (RectTransform)transform;
        rt.localScale = new Vector3(_scale.x, _scale.y, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, _angle);

        if (_tint == null || _base == null) return;
        var live = Live;
        for (var i = 0; i < _tint.Length; i++)
        {
            if (_tint[i] == null) continue;
            var c = _base[i];
            if (_mix > 0f) c = Color.Lerp(c, Color.white, _hoverLighten * _mix);
            else if (_mix < 0f) c = Color.Lerp(c, _darkTone, _pressDarken * -_mix);
            if (!live) c.a = _base[i].a * 0.4f; else c.a = _base[i].a;
            _tint[i].color = c;
        }
    }
}
