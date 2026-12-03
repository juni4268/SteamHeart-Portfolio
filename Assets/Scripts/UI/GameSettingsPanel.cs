using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

// Shared by the title and pause menus; all controls are editable Prefab objects.
public sealed class GameSettingsPanel : MonoBehaviour
{
    [SerializeField] private RectTransform[] controlColumns;
    [SerializeField] private Button[] resetButtons;
    [SerializeField] private Slider[] volumeSliders;
    [SerializeField] private Text[] volumeLabels;
    [SerializeField] private Dropdown displayMode;
    [SerializeField] private Dropdown resolution;
    [SerializeField] private Dropdown language;
    [SerializeField] private Toggle vSync;
    [SerializeField] private Toggle interactionKeys;
    [SerializeField] private Toggle damageNumbers;
    [SerializeField] private Toggle enemyHealthBars;
    [SerializeField] private Toggle bossHealthBar;
    [SerializeField] private Toggle autoSkipWatchedCutscenes;
    [SerializeField] private Button backButton;
    [SerializeField] private MenuConfirmationDialog displayConfirmation;

    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
    private static readonly string[] LocaleCodes = { "ko", "en", "ja", "zh-Hans", "zh-Hant" };
    private static readonly string[] LocaleNames = { "한국어", "English", "日本語", "简体中文", "繁體中文" };
    private InputAction switchPaneAction;
    private Text navigationHint;
    private float displayConfirmationDeadline;
    public Selectable FirstSelection => volumeSliders[0];
    public event Action BackRequested;

    private void Awake()
    {
        navigationHint = transform.Find("NavigationHint")?.GetComponent<Text>();
        switchPaneAction = new InputAction("SwitchSettingsPane", InputActionType.Button, "<Keyboard>/tab");
        switchPaneAction.AddBinding("<Gamepad>/rightShoulder");
        switchPaneAction.performed += _ => SwitchFocusPane();
        for (int i = 0; i < resetButtons.Length; i++)
        {
            int index = i;
            resetButtons[i].onClick.AddListener(() =>
            {
                if ((SettingsCategory)index == SettingsCategory.Display)
                    PreviewDisplay(Screen.currentResolution.width, Screen.currentResolution.height, true, resetButtons[index], true);
                else GameSettings.ResetCategory((SettingsCategory)index);
            });
        }
        for (int i = 0; i < volumeSliders.Length; i++)
        {
            int index = i;
            volumeSliders[i].onValueChanged.AddListener(value =>
            {
                if (index == 0) GameSettings.SetMasterVolume(value);
                else GameSettings.SetChannelVolume((GameAudioChannel)(index - 1), value);
            });
        }
        displayMode.onValueChanged.AddListener(value => PreviewDisplay(GameSettings.ResolutionWidth,
            GameSettings.ResolutionHeight, value == 0, displayMode));
        resolution.onValueChanged.AddListener(value => PreviewDisplay(resolutions[value].x,
            resolutions[value].y, GameSettings.Fullscreen, resolution));
        if (language != null)
        {
            language.ClearOptions();
            language.AddOptions(LocaleNames.ToList());
            language.onValueChanged.AddListener(value =>
            {
                Locale locale = LocalizationSettings.AvailableLocales.GetLocale(LocaleCodes[value]);
                if (locale != null)
                {
                    LocalizationSettings.SelectedLocale = locale;
                    PlayerPrefs.SetString("ProjectK.Language", LocaleCodes[value]);
                    PlayerPrefs.Save();
                }
            });
        }
        vSync.onValueChanged.AddListener(GameSettings.SetVSync);
        interactionKeys.onValueChanged.AddListener(GameSettings.SetInteractionKeys);
        damageNumbers.onValueChanged.AddListener(GameSettings.SetDamageNumbers);
        enemyHealthBars.onValueChanged.AddListener(GameSettings.SetEnemyHealthBars);
        bossHealthBar.onValueChanged.AddListener(GameSettings.SetBossHealthBar);
        autoSkipWatchedCutscenes.onValueChanged.AddListener(GameSettings.SetAutoSkipWatchedCutscenes);
        backButton.onClick.AddListener(() => { if (!TryCloseConfirmation()) BackRequested?.Invoke(); });
    }

    private void OnEnable()
    {
        switchPaneAction.Enable();
        LastInputDevice.Changed += RefreshNavigationHint;
        LocalizationSettings.SelectedLocaleChanged += RefreshLanguage;
        RefreshLanguage(LocalizationSettings.SelectedLocale);
        RefreshNavigationHint();
        GameSettings.Changed += Refresh;
        RefreshResolutions();
        ConfigureNavigation();
        Refresh();
    }

    private void OnDisable()
    {
        displayConfirmation.TryCancel();
        switchPaneAction.Disable();
        LastInputDevice.Changed -= RefreshNavigationHint;
        LocalizationSettings.SelectedLocaleChanged -= RefreshLanguage;
        GameSettings.Changed -= Refresh;
        GameSettings.Save();
    }

    private void OnDestroy() => switchPaneAction?.Dispose();

    private void RefreshNavigationHint()
    {
        if (navigationHint == null) return;
        string key = LastInputDevice.IsGamepad ? PlayerKeyBindings.GamepadDisplayName("<Gamepad>/rightShoulder") : "Tab";
        navigationHint.text = GameLocalization.Get("nav_hint", key);
    }

    private void RefreshLanguage(Locale locale)
    {
        if (language != null)
            language.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(LocaleCodes, locale?.Identifier.Code)));
        displayMode.ClearOptions();
        displayMode.AddOptions(new List<string> { GameLocalization.Get("fullscreen"), GameLocalization.Get("windowed") });
        displayMode.SetValueWithoutNotify(GameSettings.Fullscreen ? 0 : 1);
        RefreshNavigationHint();
    }

    private void SwitchFocusPane()
    {
        if (displayConfirmation.IsOpen) return;
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return;
        UIAudio.PlayMove();

        GameObject selected = eventSystem.currentSelectedGameObject;
        TryCloseDropdown();
        for (int i = 0; i < controlColumns.Length; i++)
        {
            if (selected == null || !selected.transform.IsChildOf(controlColumns[i])) continue;
            FirstControl(controlColumns[(i + 1) % controlColumns.Length]).Select();
            return;
        }
        FirstSelection.Select();
    }

    private static Selectable FirstControl(RectTransform column) =>
        column.GetComponentsInChildren<Selectable>().First(control => control.IsActive() && control.IsInteractable());

    private void ConfigureNavigation()
    {
        var columns = controlColumns.Select(column => column.GetComponentsInChildren<Selectable>()
            .Where(control => control.enabled && control.gameObject.activeInHierarchy && control.interactable).ToArray()).ToArray();
        for (int column = 0; column < controlColumns.Length; column++)
        {
            // Ignore parent CanvasGroup transitions, but exclude inactive dropdown templates.
            var controls = columns[column];
            for (int row = 0; row < controls.Length; row++)
                SetNavigation(controls[row], row > 0 ? controls[row - 1] : null,
                    row + 1 < controls.Length ? controls[row + 1] : backButton,
                    column > 0 && columns[column - 1].Length > 0 ? columns[column - 1][0] : null,
                    column + 1 < columns.Length && columns[column + 1].Length > 0 ? columns[column + 1][0] : null);
        }
        SetNavigation(backButton, resetButtons[resetButtons.Length - 1], null, resetButtons[0]);
    }

    private static void SetNavigation(Selectable control, Selectable up, Selectable down,
        Selectable left = null, Selectable right = null)
    {
        // uGUI sliders change value only when that direction has no navigation target.
        if (control is Slider)
        {
            left = null;
            right = null;
        }
        control.navigation = new Navigation { mode = Navigation.Mode.Explicit,
            selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };
    }

    private void RefreshResolutions()
    {
        resolutions.Clear();
        resolutions.AddRange(Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct());
        var current = new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight);
        if (!resolutions.Contains(current)) resolutions.Add(current);
        resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        resolution.ClearOptions();
        resolution.AddOptions(resolutions.Select(r => $"{r.x} × {r.y}").ToList());
    }

    private void Refresh()
    {
        float[] volumes = { GameSettings.MasterVolume, GameSettings.MusicVolume,
            GameSettings.EffectsVolume, GameSettings.UIVolume };
        for (int i = 0; i < volumes.Length; i++)
        {
            volumeSliders[i].SetValueWithoutNotify(volumes[i]);
            volumeLabels[i].text = Percent(volumes[i]);
        }
        displayMode.SetValueWithoutNotify(GameSettings.Fullscreen ? 0 : 1);
        var current = new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight);
        if (!resolutions.Contains(current)) RefreshResolutions();
        resolution.SetValueWithoutNotify(Mathf.Max(0, resolutions.IndexOf(current)));
        vSync.SetIsOnWithoutNotify(GameSettings.VSync);
        interactionKeys.SetIsOnWithoutNotify(GameSettings.ShowInteractionKeys);
        damageNumbers.SetIsOnWithoutNotify(GameSettings.ShowDamageNumbers);
        enemyHealthBars.SetIsOnWithoutNotify(GameSettings.ShowEnemyHealthBars);
        bossHealthBar.SetIsOnWithoutNotify(GameSettings.ShowBossHealthBar);
        autoSkipWatchedCutscenes.SetIsOnWithoutNotify(GameSettings.AutoSkipWatchedCutscenes);
    }

    private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

    private void PreviewDisplay(int width, int height, bool fullscreen, Selectable selection, bool resetVSync = false)
    {
        if (displayConfirmation.IsOpen) return;
        if (width == GameSettings.ResolutionWidth && height == GameSettings.ResolutionHeight
            && fullscreen == GameSettings.Fullscreen)
        {
            if (resetVSync) GameSettings.SetVSync(true);
            return;
        }

        var previousResolution = new Vector2Int(Screen.width, Screen.height);
        FullScreenMode previousMode = Screen.fullScreenMode;
        Screen.SetResolution(width, height, fullscreen);
        // Keep unconfirmed display changes out of PlayerPrefs, even if another system saves.
        displayConfirmationDeadline = Time.unscaledTime + 15f;
        displayConfirmation.Show(GameLocalization.Get("display_confirm"), GameLocalization.Get("display_question"),
            GameLocalization.Get("display_revert", 15), GameLocalization.Get("keep"), GameLocalization.Get("revert"), selection, accepted =>
            {
                displayConfirmationDeadline = 0f;
                if (accepted)
                {
                    GameSettings.SetFullscreen(fullscreen);
                    GameSettings.SetResolution(width, height);
                    if (resetVSync) GameSettings.SetVSync(true);
                    GameSettings.Save();
                }
                else Screen.SetResolution(previousResolution.x, previousResolution.y, previousMode);
                Refresh();
            });
    }

    private void Update()
    {
        if (!displayConfirmation.IsOpen) return;
        int seconds = Mathf.Clamp(Mathf.CeilToInt(displayConfirmationDeadline - Time.unscaledTime), 0, 15);
        if (seconds <= 0) displayConfirmation.TryCancel();
        else displayConfirmation.SetDetail(GameLocalization.Get("display_revert", seconds));
    }

    public bool TryCloseConfirmation() => displayConfirmation.TryCancel();

    public bool TryCloseDropdown()
    {
        foreach (Dropdown dropdown in new[] { displayMode, resolution, language })
        {
            if (dropdown == null) continue;
            // uGUI adds an active child Canvas for the open option list.
            if (dropdown.GetComponentInChildren<Canvas>() != null)
            {
                dropdown.Hide();
                UIAudio.PlayBack();
                return true;
            }
        }
        return false;
    }
}
