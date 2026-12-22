// SPDX-FileCopyrightText: 2026 Gépkalauz contributors
// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Gepkalauz.Core.Localization;

namespace Gepkalauz.App.Localization;

/// <summary>The current language, switchable while the app runs. XAML uses <c>{l:T Key}</c>.</summary>
public sealed class Loc : INotifyPropertyChanged
{
    private Loc()
    {
    }

    public static Loc Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public Texts Texts { get; private set; } = Texts.For("system");

    public string this[string key] => Texts[key];

    /// <summary>"system", "hu" or "en".</summary>
    public void SetLanguage(string choice)
    {
        Texts = Texts.For(choice);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Texts)));
    }

    public static string Get(string key) => Instance.Texts[key];

    public static string F(string key, params object?[] args) => Instance.Texts.F(key, args);
}

/// <summary><c>{l:T Key}</c>: a text that follows the language setting.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class T : MarkupExtension
{
    public T(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
