using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

[RequireComponent(typeof(Text))]
public sealed class LocalizedLabel : MonoBehaviour
{
    [SerializeField] private LocalizedString text = new LocalizedString();
    private Text label;
    private bool originalBestFit;
    private int originalMinSize;
    private int originalMaxSize;

    public string EntryKey => text.TableEntryReference.Key;
    public void SetEntry(string key) => text.SetReference(GameLocalization.Table, key);

    private void Awake()
    {
        label = GetComponent<Text>();
        originalBestFit = label.resizeTextForBestFit;
        originalMinSize = label.resizeTextMinSize;
        originalMaxSize = label.resizeTextMaxSize;
    }
    private void OnEnable() => text.StringChanged += Apply;
    private void OnDisable() => text.StringChanged -= Apply;
    private void Apply(string value)
    {
        bool korean = UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale?.Identifier.Code == "ko";
        label.resizeTextForBestFit = korean ? originalBestFit : true;
        label.resizeTextMinSize = korean ? originalMinSize : Mathf.Max(5, label.fontSize - 3);
        label.resizeTextMaxSize = korean ? originalMaxSize : label.fontSize;
        label.text = value;
    }
}
