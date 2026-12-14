using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class OptionSwatchGroup : MonoBehaviour
{
    private const string HIGHLIGHT_NAME = "Highlight";

    [Serializable]
    public class Swatch
    {
        public Button button;
        [Tooltip("Enabled while this swatch is the chosen one. Its GameObject stays active.")]
        public Image highlight;
        public Image fill;
    }

    [Tooltip("Every child of this becomes a swatch at runtime, overriding the list below. "
             + "Leave empty to use the list - right-click the component > Fill Swatches From Children fills it.")]
    [SerializeField] private Transform _container;
    [SerializeField] private Swatch[] _swatches;

    [Tooltip("One ring that slides to the chosen swatch. When set, the per-swatch highlights stay hidden.")]
    [SerializeField] private RectTransform _selector;
    [SerializeField] private float _slideTime = 0.28f;

    public event Action<int> SelectionChanged;

    public int Selected { get; private set; }

    public int Count
    {
        get
        {
            Init();
            return _swatches == null ? 0 : _swatches.Length;
        }
    }

    private bool _initialized;
    private RectTransform _target;          // the slot the ring belongs to
    private Vector3 _slideFrom;             // where the ring was, relative to that slot, when it started sliding
    private float _slide = 1f;
    private Tween _slideTween;

    private void Awake() => Init();

    /// <summary>
    /// Lazy on purpose. When the options screen switches on, Unity runs Awake and
    /// OnEnable across its objects in no fixed order, so OptionsMenu can ask for
    /// the current selection before this component's own Awake has happened.
    /// </summary>
    private void Init()
    {
        if (_initialized) return;
        _initialized = true;

        if (_container != null)
            _swatches = Collect(_container);

        if (_swatches == null) return;

        // Only the assigned ring may show: a second "Selector" left in the row would be a static duplicate.
        if (_selector != null && _selector.parent != null)
            foreach (Transform sibling in _selector.parent)
                if (sibling != _selector && sibling.name == "Selector") sibling.gameObject.SetActive(false);

        for (var i = 0; i < _swatches.Length; i++)
        {
            var index = i;                          // captured per iteration
            if (_swatches[i].button != null)
                _swatches[i].button.onClick.AddListener(() => Select(index));
        }
    }

    /// <summary>
    /// One swatch per child. Handles both layouts in the project:
    /// the generated one, a Button on the child with a "Highlight" child as the
    /// ring; and Swatch.prefab, where the root Image is the ring and the Button
    /// sits on an Image inside it.
    /// </summary>
    private static Swatch[] Collect(Transform container)
    {
        var swatches = new List<Swatch>();

        foreach (Transform child in container)
        {
            var button = child.GetComponentInChildren<Button>(true);
            if (button == null) continue;

            Image highlight = null;
            var named = child.Find(HIGHLIGHT_NAME);
            if (named != null)
                highlight = named.GetComponent<Image>();
            else if (button.transform != child)
                highlight = child.GetComponent<Image>();

            swatches.Add(new Swatch
            {
                button = button,
                highlight = highlight,
                fill = button.GetComponent<Image>()
            });
        }

        return swatches.ToArray();
    }

    /// <summary>The image on that swatch, or null if that slot is empty.</summary>
    public Image FillAt(int index) =>
        index >= 0 && index < Count ? _swatches[index].fill : null;

    /// <summary>Pass notify: false to show a stored choice without firing events.</summary>
    public void Select(int index, bool notify = true)
    {
        if (Count == 0) return;

        Selected = Mathf.Clamp(index, 0, Count - 1);

        // Only the Image component flips; the highlight's GameObject has to stay
        // active in the scene or the ring never shows.
        for (var i = 0; i < _swatches.Length; i++)
            if (_swatches[i].highlight != null)
                _swatches[i].highlight.enabled = _selector == null && i == Selected;

        MoveSelector(notify);

        // Only a real pick makes a sound: notify is false when a stored choice
        // is being shown again as the screen opens.
        if (!notify) return;

        AudioManager.Play(SoundId.AvatarSelect);
        SelectionChanged?.Invoke(Selected);
    }

    private void MoveSelector(bool animate)
    {
        if (_selector == null) return;
        var sw = _swatches[Selected];
        var target = sw.highlight != null ? sw.highlight.rectTransform : sw.button != null ? sw.button.transform as RectTransform : null;
        if (target == null) return;
        // The ring is sized like the swatch's own slot (the old highlight), so it always wraps it.
        _selector.gameObject.SetActive(true);
        _selector.DOKill();
        _slideTween?.Kill();
        _slideFrom = _selector.position - target.position;
        _target = target;
        if (!animate || !isActiveAndEnabled) { _slide = 1f; _selector.localScale = Vector3.one; FollowTarget(); return; }
        _slide = 0f;
        _slideTween = DOTween.To(() => _slide, v => _slide = v, 1f, _slideTime).SetEase(Ease.OutBack, 1.4f).SetUpdate(true);
        _selector.localScale = new Vector3(1.18f, 0.9f, 1f);                       // a small stretch as it leaves
        _selector.DOScale(1f, _slideTime).SetEase(Ease.OutElastic, 1f, 0.6f).SetUpdate(true);
    }

    // Every frame, not once: the row can scroll while the ring is still sliding, or long after.
    private void LateUpdate() => FollowTarget();

    private void FollowTarget()
    {
        if (_selector == null || _target == null) return;
        _selector.position = _target.position + _slideFrom * (1f - _slide);

        var ring = _selector.GetComponent<Graphic>();
        var mask = _target.GetComponentInParent<RectMask2D>();
        var view = mask != null ? mask.rectTransform : _target.GetComponentInParent<Mask>()?.rectTransform;
        if (ring == null || view == null) return;
        // A swatch cut off by the row's edge (or scrolled away) takes its ring with it.
        var x = view.InverseTransformPoint(_target.TransformPoint(_target.rect.center)).x;
        var half = _target.rect.width * 0.4f;
        ring.enabled = x - half >= view.rect.xMin && x + half <= view.rect.xMax;
    }

    private void OnEnable()
    {
        // Scroll views and layout groups settle a frame later: re-seat the ring on the chosen swatch.
        if (_selector != null && _swatches != null) StartCoroutine(Reseat());
    }

    private System.Collections.IEnumerator Reseat()
    {
        yield return null;
        MoveSelector(false);
    }

#if UNITY_EDITOR
    /// <summary>
    /// Right-click the component header > "Fill Swatches From Children". Writes the
    /// list from the Container's children (or this object's, when Container is
    /// empty) using the same rules as the runtime collection. Undoable.
    /// </summary>
    [ContextMenu("Fill Swatches From Children")]
    private void FillSwatchesFromChildren()
    {
        UnityEditor.Undo.RecordObject(this, "Fill Swatches From Children");
        _swatches = Collect(_container != null ? _container : transform);

        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);

        var missingHighlight = 0;
        foreach (var swatch in _swatches)
            if (swatch.highlight == null) missingHighlight++;

        Debug.Log($"{name}: {_swatches.Length} swatches added to the list"
                  + (missingHighlight > 0 ? $", {missingHighlight} without a highlight Image." : "."), this);
    }
#endif

    private void OnDestroy()
    {
        if (_swatches == null) return;

        foreach (var swatch in _swatches)
            if (swatch.button != null)
                swatch.button.onClick.RemoveAllListeners();
    }
}
