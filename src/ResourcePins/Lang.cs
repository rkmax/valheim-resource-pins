namespace ResourcePins;

/// <summary>Picks the English or Spanish text each time it is shown, from the game's current language.</summary>
internal static class Lang
{
    internal static string T(string en, string es) =>
        Localization.instance?.GetSelectedLanguage() == "Spanish" ? es : en;
}
