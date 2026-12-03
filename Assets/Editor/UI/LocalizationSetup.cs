using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

public static class LocalizationSetup
{
    private const string DirectoryPath = "Assets/Localization";
    private static readonly string[] Codes = { "ko", "en", "ja", "zh-Hans", "zh-Hant" };
    private static readonly string[] Prefabs = {
        "Assets/Prefabs/UI/GameSettingsPanel.prefab", "Assets/Prefabs/UI/ControlsGuide.prefab",
        "Assets/Prefabs/UI/PauseMenu.prefab", "Assets/Prefabs/UI/TitleScreen.prefab",
        "Assets/Prefabs/UI/InteractionKeyGuide.prefab", "Assets/Prefabs/NPC/Shop.prefab", "Assets/Prefabs/UI/Canvas.prefab",
        "Assets/Resources/UI/VideoCutsceneOverlay.prefab"
    };

    [MenuItem("Tools/Project K/Set Up Localization")]
    public static void SetUp()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var rows = File.ReadAllLines(DirectoryPath + "/Translations.tsv").Skip(1)
            .Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Split('\t')).ToArray();
        if (rows.Any(row => row.Length != Codes.Length + 1)) throw new InvalidOperationException("Invalid translation row.");

        if (LocalizationEditorSettings.ActiveLocalizationSettings == null)
        {
            var settings = ScriptableObject.CreateInstance<LocalizationSettings>();
            AssetDatabase.CreateAsset(settings, DirectoryPath + "/LocalizationSettings.asset");
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
        }
        var selectors = LocalizationSettings.StartupLocaleSelectors;
        selectors.Clear();
        selectors.Add(new PlayerPrefLocaleSelector { PlayerPreferenceKey = "ProjectK.Language" });
        selectors.Add(new SpecificLocaleSelector { LocaleId = new LocaleIdentifier("ko") });
        EditorUtility.SetDirty(LocalizationEditorSettings.ActiveLocalizationSettings);

        foreach (string code in Codes)
        {
            if (LocalizationEditorSettings.GetLocales().Any(locale => locale.Identifier.Code == code)) continue;
            var locale = Locale.CreateLocale(code);
            AssetDatabase.CreateAsset(locale, DirectoryPath + "/" + code + ".asset");
            LocalizationEditorSettings.AddLocale(locale);
        }

        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLocalization.Table) ??
            LocalizationEditorSettings.CreateStringTableCollection(GameLocalization.Table, DirectoryPath);
        for (int i = 0; i < Codes.Length; i++)
        {
            var table = (StringTable)collection.GetTable(Codes[i]);
            if (table == null) table = (StringTable)collection.AddNewTable(Codes[i]);
            foreach (string[] row in rows)
                if (table.GetEntry(row[0]) == null) table.AddEntry(row[0], row[i + 1].Replace("\\n", "\n"));
            EditorUtility.SetDirty(table);
        }
        collection.SetPreloadTableFlag(true);
        EditorUtility.SetDirty(collection.SharedData);
        var addressables = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
        addressables.BuildAddressablesWithPlayerBuild = UnityEditor.AddressableAssets.Settings.AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
        EditorUtility.SetDirty(addressables);
        AssetDatabase.SaveAssets();

        var lookup = rows.GroupBy(row => row[1].Replace("\\n", "\n"))
            .ToDictionary(group => group.Key, group => group.First()[0]);
        Font ja = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/NotoSansCJK/NotoSansCJKjp-Regular.otf");
        Font hans = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/NotoSansCJK/NotoSansCJKsc-Regular.otf");
        Font hant = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/NotoSansCJK/NotoSansCJKtc-Regular.otf");
        if (ja == null || hans == null || hant == null) throw new InvalidOperationException("CJK fonts have not imported.");
        foreach (string path in Prefabs) ConfigurePrefab(path, lookup, ja, hans, hant);
        ConfigureScene("Assets/Scenes/Boss1_Map.unity", "boss1_epithet", ja, hans, hant);
        ConfigureScene("Assets/Scenes/Boss2_Map.unity", "boss2_epithet", ja, hans, hant);
        ConfigureScene("Assets/Scenes/LowerTown_Map.unity", null, ja, hans, hant);
        AssetDatabase.SaveAssets();
    }

    private static void ConfigurePrefab(string path, Dictionary<string, string> lookup, Font ja, Font hans, Font hant)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var fonts = root.GetComponent<LocaleFonts>() ?? root.AddComponent<LocaleFonts>();
            fonts.Configure(ja, hans, hant);
            if (path.EndsWith("GameSettingsPanel.prefab", StringComparison.Ordinal))
            {
                AddLanguageDropdown(root, ja);
                var captionBinding = root.transform.Find("Display/Language/Label").GetComponent<LocalizedLabel>();
                if (captionBinding != null) UnityEngine.Object.DestroyImmediate(captionBinding);
                var resolutionBinding = root.transform.Find("Display/Resolution/Label").GetComponent<LocalizedLabel>();
                if (resolutionBinding != null) UnityEngine.Object.DestroyImmediate(resolutionBinding);
            }
            foreach (Text label in root.GetComponentsInChildren<Text>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(label.gameObject)) continue;
                string relative = AnimationUtility.CalculateTransformPath(label.transform, root.transform);
                if (relative.Contains("Confirmation/") || relative.Contains("DisplayMode/Label") || relative.Contains("Resolution/Label") || relative.Contains("Language/Label") ||
                    relative.EndsWith("BackHint") || relative.EndsWith("NavigationHint") ||
                    relative.EndsWith("BindingHint") || relative.EndsWith("InputHint") ||
                    relative.EndsWith("MenuHint") || relative.EndsWith("/Title")) continue;
                if (!lookup.TryGetValue(label.text, out string key) && !lookup.TryGetValue(label.text.Trim(), out key)) continue;
                if (label.GetComponent<LocalizedLabel>() == null)
                    label.gameObject.AddComponent<LocalizedLabel>().SetEntry(key);
            }
            if (path.EndsWith("/Shop.prefab", StringComparison.Ordinal))
            {
                var label = root.transform.Find("InteractionKeyGuide/PromptCanvas/Prompt/ActionLabel").GetComponent<LocalizedLabel>();
                if (label != null && label.EntryKey == "talk")
                {
                    label.SetEntry("workbench");
                    PrefabUtility.RecordPrefabInstancePropertyModifications(label);
                }
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void ConfigureScene(string path, string bossKey, Font ja, Font hans, Font hant)
    {
        var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        if (existing.IsValid() && existing.isLoaded)
            throw new InvalidOperationException("Close the scene before setting up localization: " + path);
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        try
        {
            bool changed = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (bossKey != null)
                    foreach (BossHealth boss in root.GetComponentsInChildren<BossHealth>(true))
                    {
                        if (boss.HasLocalizedEpithet) continue;
                        boss.SetEpithetLocalization(bossKey);
                        EditorUtility.SetDirty(boss);
                        changed = true;
                    }
                else
                    foreach (LowerTownIntro intro in root.GetComponentsInChildren<LowerTownIntro>(true))
                    {
                        if (intro.GetComponent<LocaleFonts>() != null) continue;
                        var fonts = intro.gameObject.AddComponent<LocaleFonts>();
                        fonts.Configure(ja, hans, hant);
                        changed = true;
                    }
            }
            if (changed)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
    }

    private static void AddLanguageDropdown(GameObject root, Font font)
    {
        Transform sound = root.transform.Find("Sound");
        Transform display = root.transform.Find("Display");
        Transform existing = display.Find("Language") ?? sound.Find("Language");
        Dropdown dropdown;
        if (existing == null)
        {
            dropdown = UnityEngine.Object.Instantiate(root.transform.Find("Display/DisplayMode").GetComponent<Dropdown>(), display);
            dropdown.name = "Language";
            foreach (Text label in dropdown.GetComponentsInChildren<Text>(true)) label.font = font;

            var heading = new GameObject("LanguageTitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            heading.transform.SetParent(display, false);
            Text text = heading.GetComponent<Text>();
            Text template = sound.Find("Volume0Title").GetComponent<Text>();
            text.font = template.font; text.fontSize = template.fontSize; text.color = template.color;
            text.alignment = TextAnchor.MiddleLeft; text.raycastTarget = false; text.text = "언어";
        }
        else dropdown = existing.GetComponent<Dropdown>();
        IndustrialUISetup.PositionSettingsLanguage(root.transform);
        var serialized = new SerializedObject(root.GetComponent<GameSettingsPanel>());
        serialized.FindProperty("language").objectReferenceValue = dropdown;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
