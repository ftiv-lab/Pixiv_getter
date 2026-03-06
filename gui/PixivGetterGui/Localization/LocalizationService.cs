using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace PixivGetterGui.Localization;

public sealed class LocalizationService : INotifyPropertyChanged
{
    private const string ResourcePrefix = "PixivGetterGui.Resources.i18n.";

    private readonly IReadOnlyDictionary<string, string> _ja;
    private readonly IReadOnlyDictionary<string, string> _en;
    private string _currentLanguage;

    private LocalizationService()
    {
        _ja = LoadDictionary(LanguageCode.Japanese);
        _en = LoadDictionary(LanguageCode.English);
        _currentLanguage = LanguageCode.Japanese;
    }

    public static LocalizationService Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentLanguage => _currentLanguage;

    public string this[string key] => Tr(key);

    public string Tr(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        if (CurrentMap.TryGetValue(key, out var current))
        {
            return current;
        }

        if (_ja.TryGetValue(key, out var ja))
        {
            return ja;
        }

        if (_en.TryGetValue(key, out var en))
        {
            return en;
        }

        return key;
    }

    public string Format(string key, params object[] args)
    {
        var template = Tr(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    public void SetLanguage(string? languageCode)
    {
        var normalized = LanguageCode.Normalize(languageCode);
        if (string.Equals(_currentLanguage, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _currentLanguage = normalized;
        OnPropertyChanged(nameof(CurrentLanguage));
        OnPropertyChanged("Item[]");
    }

    private IReadOnlyDictionary<string, string> CurrentMap =>
        _currentLanguage == LanguageCode.English ? _en : _ja;

    private static IReadOnlyDictionary<string, string> LoadDictionary(string languageCode)
    {
        var resourceName = $"{ResourcePrefix}{languageCode}.json";
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        using var doc = JsonDocument.Parse(json);

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return map;
        }

        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.String)
            {
                map[prop.Name] = prop.Value.GetString() ?? string.Empty;
            }
        }

        return map;
    }

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
