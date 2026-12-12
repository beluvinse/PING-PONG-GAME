using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The one owner of a button's feel. Everything that moves a button (hover, press, release, and any
/// scripted "pose" such as a paddle winding up) goes through the same springs, so the pieces never fight
/// over scale, rotation or position: they just push the spring targets or give it a kick.
///
///  - hover / press: tilt and scale towards a target, with a little overshoot
///  - release: an angular and positional kick, so it snaps like a stroke
///  - pose / kick: set from code (the menu paddle winds up before hitting the ball)
///
/// The component sits on the object that receives the pointer (the Button), while the thing that moves can
/// be a child ("visual"). The hit area stays still even when the visual swings or jumps.
/// Springs use unscaled time, so it works while the game is paused. Purely visual.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UIPressFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
                               IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    [Header("What moves")]
    [Tooltip("Empty = this object. For a button whose hit area must not move, point this at a child that holds the art.")]
    [SerializeField] private RectTransform _visual;

    [Header("Scale")]
    [SerializeField] private float _hoverScale = 1.04f;
    [SerializeField] private Vector2 _pressScale = new Vector2(1.05f, 0.9f);

    [Header("Tilt (degrees, + = counter-clockwise)")]
    [SerializeField] private float _hoverAngle = 0f;
    [SerializeField] private float _pressAngle = 0f;
    [Tooltip("Angular velocity (deg/s) added when a press is released. 0 = none.")]
    [SerializeField] private float _releaseKick = 0f;
    [Tooltip("Positional kick (px/s) added when a press is released.")]
    [SerializeField] private Vector2 _releaseShove = Vector2.zero;

    [Header("Ambient breathing (idle only)")]
    [Tooltip("Degrees of slow sway while nothing is happening. 0 = none.")]
    [SerializeField] private float _breathAngle = 0f;
    [Tooltip("Fraction the size swells and relaxes (0.012 = 1.2%).")]
    [SerializeField] private float _breathScale = 0f;
    [SerializeField] private float _breathPeriod = 3.4f;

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
    private Vector2 _pos, _posVel;
    private Vector2 _restPos;
    private bool _movedPos;
    private float _mix;                              // +1 hover, -1 pressed, 0 rest
    private float _ambient;                          // 1 = idle breathing fully on, 0 = off (hover, press, scripted pose)
    private float _extAngle;                         // scripted pose
    private Vector2 _extPos;

    private RectTransform Visual => _visual != null ? _visual : (RectTransform)transform;

    /// <summary>True while the pointer is on the button or it is pressed: scripted animations should wait.</summary>
    public bool Engaged => _hover || _down;

    private void Awake() => _selectable = GetComponent<Selectable>();

    private void OnEnable()
    {
        _hover = _down = _selected = false;
        _scale = Vector2.one; _scaleVel = Vector2.zero;
        _angle = _angleVel = 0f; _mix = 0f;
        _pos = _posVel = Vector2.zero; _extAngle = 0f; _extPos = Vector2.zero; _ambient = 0f;
        _restPos = Visual.anchoredPosition;
        _movedPos = false;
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
        var v = Visual;
        v.localScale = Vector3.one;
        v.localRotation = Quaternion.identity;
        if (_movedPos) v.anchoredPosition = _restPos;
        if (_tint == null || _base == null) return;
        for (var i = 0; i < _tint.Length; i++) if (_tint[i] != null) _tint[i].color = _base[i];
    }

    public void OnPointerEnter(PointerEventData e) { _hover = true; _scaleVel += new Vector2(1.6f, 1.6f); }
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

    /// <summary>The snap after a press; also usable from code.</summary>
    public void Hit()
    {
        _scaleVel += new Vector2(-3.2f, 5.5f);
        _angleVel += _releaseKick;
        _posVel += _releaseShove;
    }

    /// <summary>A scripted pose the springs chase (e.g. a wind-up). (0, zero) releases it.</summary>
    public void SetPose(float angle, Vector2 offset) { _extAngle = angle; _extPos = offset; }

    /// <summary>Instant push on the springs: angular velocity (deg/s), position velocity (px/s), scale velocity.</summary>
    public void Kick(float angularVelocity, Vector2 positionVelocity, Vector2 scaleVelocity)
    {
        _angleVel += angularVelocity; _posVel += positionVelocity; _scaleVel += scaleVelocity;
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
        // Idle breathing fades out whenever the button is being used or a scripted pose is active,
        // so the ambient motion never competes with hover, press or the ball strike.
        var calm = !hovered && !pressed && Mathf.Abs(_extAngle) < 0.01f && _extPos.sqrMagnitude < 0.01f;
        _ambient = Mathf.MoveTowards(_ambient, calm ? 1f : 0f, dt * (calm ? 0.8f : 4f));
        var wave = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.1f, _breathPeriod));
        targetScale *= 1f + _breathScale * wave * _ambient;
        var targetAngle = (pressed ? _pressAngle : hovered ? _hoverAngle : 0f) + _extAngle + _breathAngle * wave * _ambient;
        var targetMix = pressed ? -1f : hovered ? 1f : 0f;

        var h = dt * 0.5f;                       // two substeps for stability at low frame rates
        for (var i = 0; i < 2; i++)
        {
            _scaleVel += ((targetScale - _scale) * _stiffness - _scaleVel * _damping) * h;
            _scale += _scaleVel * h;
            _angleVel += ((targetAngle - _angle) * _stiffness - _angleVel * _damping) * h;
            _angle += _angleVel * h;
            _posVel += ((_extPos - _pos) * _stiffness - _posVel * _damping) * h;
            _pos += _posVel * h;
        }
        _mix = Mathf.MoveTowards(_mix, targetMix, dt * 9f);

        Apply();
    }

    private void Apply()
    {
        var v = Visual;
        v.localScale = new Vector3(_scale.x, _scale.y, 1f);
        v.localRotation = Quaternion.Euler(0f, 0f, _angle);
        if (_pos.sqrMagnitude > 0.0004f || _movedPos)
        {
            v.anchoredPosition = _restPos + _pos;
            _movedPos = _pos.sqrMagnitude > 0.0004f;
            if (!_movedPos) v.anchoredPosition = _restPos;
        }

        if (_tint == null || _base == null) return;
        var live = Live;
        for (var i = 0; i < _tint.Length; i++)
        {
            if (_tint[i] == null) continue;
            var c = _base[i];
            if (_mix > 0f) c = Color.Lerp(c, Color.white, _hoverLighten * _mix);
            else if (_mix < 0f) c = Color.Lerp(c, _darkTone, _pressDarken * -_mix);
            c.a = live ? _base[i].a : _base[i].a * 0.4f;
            _tint[i].color = c;
        }
    }
}
