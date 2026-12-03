using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

public sealed class LocalizationTests
{
    [Test]
    public void AllLocalesHaveTranslationsAndMatchingFormatArguments()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(GameLocalization.Table);
        Assert.That(collection, Is.Not.Null);
        var korean = (StringTable)collection.GetTable("ko");
        Assert.That(korean, Is.Not.Null);
        foreach (string code in new[] { "en", "ja", "zh-Hans", "zh-Hant" })
        {
            var table = (StringTable)collection.GetTable(code);
            Assert.That(table, Is.Not.Null, code);
            foreach (var key in collection.SharedData.Entries)
            {
                var source = korean.GetEntry(key.Id);
                var translated = table.GetEntry(key.Id);
                Assert.That(source, Is.Not.Null, key.Key);
                Assert.That(translated?.Value, Is.Not.Null.And.Not.Empty, code + ": " + key.Key);
                string[] Arguments(string value) => Regex.Matches(value, @"\{\d+\}")
                    .Cast<Match>().Select(match => match.Value).OrderBy(value => value).ToArray();
                Assert.That(Arguments(translated.Value), Is.EqualTo(Arguments(source.Value)), code + ": " + key.Key);
            }
        }
    }

    [Test]
    public void SettingsLanguageAndResolutionCaptionsAreControlledByDropdowns()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/GameSettingsPanel.prefab");
        var panel = new SerializedObject(prefab.GetComponent<GameSettingsPanel>());
        foreach (string property in new[] { "language", "resolution", "displayMode" })
        {
            var dropdown = (Dropdown)panel.FindProperty(property).objectReferenceValue;
            Assert.That(dropdown, Is.Not.Null, property);
            Assert.That(dropdown.captionText.GetComponent<LocalizedLabel>(), Is.Null, property);
        }
    }
}
