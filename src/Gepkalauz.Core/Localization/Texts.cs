// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Text.Json;

namespace Gepkalauz.Core.Localization;

/// <summary>All texts of the program in one language, and how that language writes numbers and dates.</summary>
public sealed class Texts
{
    public static readonly string[] Languages = ["en", "hu"];

    private static readonly Dictionary<string, Texts> All = Languages.ToDictionary(l => l, l => new Texts(l));

    private readonly Dictionary<string, string> _texts;

    private Texts(string language)
    {
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream($"Gepkalauz.Core.Localization.Strings.{language}.json")
            ?? throw new InvalidOperationException($"missing strings for {language}");
        _texts = JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
        Language = language;
        Culture = CultureInfo.GetCultureInfo(language == "hu" ? "hu-HU" : "en-US");
    }

    public string Language { get; }

    public CultureInfo Culture { get; }

    public IReadOnlyCollection<string> Keys => _texts.Keys;

    /// <summary>"hu" or "en"; anything else means the language of Windows.</summary>
    public static Texts For(string choice) =>
        All[choice is "hu" or "en" ? choice : CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "hu" || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "hu" ? "hu" : "en"];

    public string this[string key] => _texts.TryGetValue(key, out var s) ? s : key;

    public string F(string key, params object?[] args) => string.Format(Culture, this[key], args);

    public string Date(DateTime d) => d.ToString(this["Format_Date"], Culture);

    public string DateAndTime(DateTime d) => d.ToString(this["Format_DateTime"], Culture);

    public string YesNo(bool yes) => this[yes ? "Common_Yes" : "Common_No"];

    public string OnOff(bool on) => this[on ? "Common_On" : "Common_Off"];
}
