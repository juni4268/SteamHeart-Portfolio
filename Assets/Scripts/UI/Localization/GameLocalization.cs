using UnityEngine.Localization.Settings;

public static class GameLocalization
{
    public const string Table = "Game";

    public static string Get(string key, params object[] arguments)
    {
        string value = LocalizationSettings.StringDatabase.GetLocalizedString(Table, key);
        return arguments.Length == 0 ? value : string.Format(value, arguments);
    }
}
