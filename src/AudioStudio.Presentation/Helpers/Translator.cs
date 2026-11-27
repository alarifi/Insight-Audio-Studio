using System;
using System.Windows;

namespace AudioStudio.Presentation.Helpers
{
    public static class Translator
    {
        public static string GetString(string key, string defaultText)
        {
            if (Application.Current != null)
            {
                try
                {
                    if (Application.Current.Dispatcher.CheckAccess())
                    {
                        var resource = Application.Current.TryFindResource(key) as string;
                        if (!string.IsNullOrWhiteSpace(resource)) return resource;
                    }
                    else
                    {
                        string? resource = null;
                        Application.Current.Dispatcher.Invoke(() =>
                        {
                            resource = Application.Current.TryFindResource(key) as string;
                        });
                        if (!string.IsNullOrWhiteSpace(resource)) return resource;
                    }
                }
                catch { }
            }

            if (Services.LanguageService.IsArabic)
            {
                if (key == "EngineReady" || key == "MergerReady") return "جاهز";
                if (key == "EngineReadyWork" || key == "StatusReadyBadge") return "جاهز للعمل";
                if (key == "MergerEngineReady") return "محرك الدمج جاهز";
                if (key == "LogReadyToStart") return "جاهز للبدء";
            }

            return defaultText;
        }
    }
}
