using System;
using System.Windows;

namespace AudioStudio.Presentation.Services
{
    public static class LanguageService
    {
        public static string CurrentLanguage { get; private set; } = "ar-SA";
        public static bool IsArabic => CurrentLanguage.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        public static event Action<string>? LanguageChanged;

        public static void SetLanguage(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode)) return;

            string normalized = langCode.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en-US" : "ar-SA";
            CurrentLanguage = normalized;

            var uri = new Uri($"pack://application:,,,/AudioStudio.Presentation;component/Resources/Lang.{normalized}.xaml", UriKind.Absolute);

            try
            {
                var newDict = new ResourceDictionary { Source = uri };

                bool replaced = false;
                for (int i = 0; i < Application.Current.Resources.MergedDictionaries.Count; i++)
                {
                    var md = Application.Current.Resources.MergedDictionaries[i];
                    if (md.Source != null && md.Source.OriginalString.Contains("Lang."))
                    {
                        Application.Current.Resources.MergedDictionaries[i] = newDict;
                        replaced = true;
                        break;
                    }
                }

                if (!replaced)
                {
                    Application.Current.Resources.MergedDictionaries.Add(newDict);
                }

                LanguageChanged?.Invoke(normalized);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Language Loading Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
