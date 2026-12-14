using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows a slider's value as a percentage ("70%") next to it. Display only.</summary>
public class SliderPercent : MonoBehaviour
{
    [SerializeField] private Slider _slider;
    [SerializeField] private TMP_Text _text;

    private void Awake()
    {
        if (_text == null) _text = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        if (_slider == null) return;
        _slider.onValueChanged.AddListener(Show);
        Show(_slider.value);
    }

    private void OnDisable()
    {
        if (_slider != null) _slider.onValueChanged.RemoveListener(Show);
    }

    private int _shown = -1;

    // The screen sets slider values silently when it opens, so also follow the slider every frame.
    private void Update()
    {
        if (_slider != null) Show(_slider.value);
    }

    private void Show(float value)
    {
        if (_text == null || _slider == null) return;
        var t = Mathf.InverseLerp(_slider.minValue, _slider.maxValue, value);
        var pct = Mathf.RoundToInt(t * 100f);
        if (pct == _shown) return;
        _shown = pct;
        _text.text = pct + "%";
    }
}
