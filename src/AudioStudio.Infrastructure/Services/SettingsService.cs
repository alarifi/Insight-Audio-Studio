using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Infrastructure.Services
{
    public class SettingsService : ISettingsService
    {
        private readonly string _settingsFilePath;
        private readonly object _lock = new();
        private AppSettings _currentSettings;

        public event Action<AppSettings>? SettingsChanged;

        public SettingsService(IStorageService storageService)
        {
            _settingsFilePath = Path.Combine(storageService.GetApplicationDataDirectory(), "settings.json");
            _currentSettings = LoadSettings();
        }

        public AppSettings Settings => _currentSettings;

        public string GetDefaultBaseOutputsDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Insight Audio Studio");
        }

        public void SaveSettings()
        {
            lock (_lock)
            {
                try
                {
                    string dir = Path.GetDirectoryName(_settingsFilePath)!;
                    Directory.CreateDirectory(dir);
                    string json = JsonSerializer.Serialize(_currentSettings, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(_settingsFilePath, json);
                }
                catch { }
            }
            SettingsChanged?.Invoke(_currentSettings);
        }

        public async Task SaveSettingsAsync()
        {
            await Task.Run(() => SaveSettings());
        }

        private AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    string json = File.ReadAllText(_settingsFilePath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        if (string.IsNullOrWhiteSpace(loaded.DefaultOutputsDirectory))
                        {
                            loaded.DefaultOutputsDirectory = GetDefaultBaseOutputsDirectory();
                        }
                        return loaded;
                    }
                }
            }
            catch { }

            var fallback = new AppSettings
            {
                DefaultOutputsDirectory = GetDefaultBaseOutputsDirectory(),
                AutoOpenOutputFolder = true,
                UILanguage = "ar-SA"
            };
            return fallback;
        }
    }
}
