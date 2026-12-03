using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

public sealed class LocaleFonts : MonoBehaviour
{
    [SerializeField] private Font japanese;
    [SerializeField] private Font simplifiedChinese;
    [SerializeField] private Font traditionalChinese;
    private readonly Dictionary<Text, Font> originalFonts = new Dictionary<Text, Font>();

    public void Configure(Font ja, Font hans, Font hant)
    {
        japanese = ja;
        simplifiedChinese = hans;
        traditionalChinese = hant;
    }

    private void Awake()
    {
        foreach (Text label in GetComponentsInChildren<Text>(true))
            originalFonts[label] = label.font;
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += Apply;
        Apply(LocalizationSettings.SelectedLocale);
    }

    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= Apply;

    private void Apply(Locale locale)
    {
        string code = locale == null ? "ko" : locale.Identifier.Code;
        Font font = code == "ja" ? japanese : code == "zh-Hans" ? simplifiedChinese :
            code == "zh-Hant" ? traditionalChinese : null;
        foreach (var pair in originalFonts)
            if (pair.Key != null) pair.Key.font = font != null ? font : pair.Value;
    }
}
