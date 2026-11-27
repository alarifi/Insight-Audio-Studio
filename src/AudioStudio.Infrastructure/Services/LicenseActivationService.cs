using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using Microsoft.Win32;

namespace AudioStudio.Infrastructure.Services
{
    public class LicenseActivationService : ILicenseService
    {
        public const string ProductId = "insight-audio-studio";
        private static readonly Uri BaseUri = new("https://software.insight-ye.com/api/license/");
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly string _licenseFilePath;
        private readonly string _fingerprint;
        private LicenseInfo _currentLicense;
        private string? _lastErrorMessage;

        public LicenseActivationService(IStorageService storageService)
        {
            _licenseFilePath = Path.Combine(storageService.GetApplicationDataDirectory(), "license.dat");
            _fingerprint = ComputeHardwareFingerprint();
            _currentLicense = LoadLicense();
        }

        public string HardwareFingerprint => _fingerprint;
        public string? LastErrorMessage => _lastErrorMessage;

        public async Task<LicenseInfo> GetCurrentLicenseAsync()
        {
            if (_currentLicense.IsActivated && !string.IsNullOrWhiteSpace(_currentLicense.LicenseKey))
            {
                // Verify with Hub in the background or online
                await VerifyOnlineAsync(_currentLicense.LicenseKey, silent: true);
            }
            return _currentLicense;
        }

        public async Task<bool> ActivateLicenseAsync(string key)
        {
            _lastErrorMessage = null;
            if (string.IsNullOrWhiteSpace(key))
            {
                _lastErrorMessage = "Please enter a valid license key.";
                return false;
            }

            key = key.Trim();
            if (key.Length < 8 || key.Length > 100)
            {
                _lastErrorMessage = "License key must be between 8 and 100 characters.";
                return false;
            }

            try
            {
                var payload = new
                {
                    serialKey = key,
                    product = ProductId,
                    hardwareFingerprint = _fingerprint,
                    appVersion = "1.0.0",
                    osInfo = Environment.OSVersion.VersionString
                };

                using var response = await PostAsync("activate", payload);
                var result = await ReadAsync<ActivationResponse>(response);

                if (!response.IsSuccessStatusCode || result == null || !result.Success)
                {
                    _lastErrorMessage = result?.Message ?? $"Server rejected the key (HTTP {(int)response.StatusCode}).";
                    return false;
                }

                // Verify token contents match product and serial key
                var tokenProduct = ReadTokenProperty(result.Token, "product");
                var tokenKey = ReadTokenProperty(result.Token, "key");

                if (!string.Equals(tokenProduct, ProductId, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(tokenKey) && !string.Equals(tokenKey, key, StringComparison.OrdinalIgnoreCase)))
                {
                    // Rollback device registration if token mismatches
                    try
                    {
                        using var undo = await PostAsync("unbind-device", new { serialKey = key, product = ProductId, hardwareFingerprint = _fingerprint });
                    }
                    catch { }

                    _lastErrorMessage = "This key was issued for another INSIGHT product.";
                    return false;
                }

                _currentLicense = new LicenseInfo
                {
                    IsActivated = true,
                    LicenseKey = key,
                    LicenseHolder = "Licensed User",
                    Edition = result.LicenseType switch
                    {
                        "trial" => "Insight Audio Studio (Trial)",
                        "giveaway" => "Insight Audio Studio (Giveaway Edition)",
                        "business" => "Insight Audio Studio (Business Edition)",
                        _ => "Insight Audio Studio Pro"
                    },
                    ExpiryDate = result.ExpiresAt,
                    StatusMessage = result.Message ?? "License activated successfully!",
                    Token = result.Token,
                    DevicesActivated = result.DevicesActivated,
                    MaxDevices = result.MaxDevices > 0 ? result.MaxDevices : 1,
                    HardwareFingerprint = _fingerprint
                };

                SaveLicenseState(new PersistedLicenseState
                {
                    SerialKey = key,
                    Token = result.Token,
                    Edition = _currentLicense.Edition,
                    ExpiresAt = result.ExpiresAt,
                    DevicesActivated = result.DevicesActivated,
                    MaxDevices = _currentLicense.MaxDevices,
                    LastVerifiedUtc = DateTime.UtcNow
                });

                return true;
            }
            catch (HttpRequestException ex)
            {
                _lastErrorMessage = $"Connection to license server failed: {ex.Message}";
                return false;
            }
            catch (TaskCanceledException)
            {
                _lastErrorMessage = "Connection timed out. Please check your internet connection.";
                return false;
            }
            catch (Exception ex)
            {
                _lastErrorMessage = $"Activation error: {ex.Message}";
                return false;
            }
        }

        public async Task DeactivateLicenseAsync()
        {
            _lastErrorMessage = null;
            var currentKey = _currentLicense.LicenseKey;

            if (!string.IsNullOrWhiteSpace(currentKey))
            {
                try
                {
                    using var response = await PostAsync("unbind-device", new
                    {
                        serialKey = currentKey,
                        hardwareFingerprint = _fingerprint,
                        product = ProductId
                    });
                }
                catch { }
            }

            ClearSavedLicense();

            _currentLicense = new LicenseInfo
            {
                IsActivated = false,
                LicenseKey = string.Empty,
                LicenseHolder = "Free / Trial User",
                Edition = "Trial Edition",
                ExpiryDate = DateTime.Now.AddDays(14),
                StatusMessage = "Device successfully deactivated.",
                HardwareFingerprint = _fingerprint
            };
        }

        private async Task VerifyOnlineAsync(string serialKey, bool silent = true)
        {
            try
            {
                var payload = new
                {
                    serialKey = serialKey,
                    product = ProductId,
                    hardwareFingerprint = _fingerprint,
                    signedToken = _currentLicense.Token
                };

                using var response = await PostAsync("verify", payload);
                var result = await ReadAsync<VerificationResponse>(response);

                if (response.IsSuccessStatusCode && result != null && result.Valid && result.Success)
                {
                    _currentLicense.IsActivated = true;
                    _currentLicense.ExpiryDate = result.ExpiresAt;
                    _currentLicense.StatusMessage = result.ExpiresAt == null
                        ? "Insight Audio Studio Pro · Lifetime License"
                        : $"Insight Audio Studio Pro · Expires {result.ExpiresAt:yyyy-MM-dd}";

                    SaveLicenseState(new PersistedLicenseState
                    {
                        SerialKey = serialKey,
                        Token = _currentLicense.Token,
                        Edition = _currentLicense.Edition,
                        ExpiresAt = result.ExpiresAt,
                        DevicesActivated = _currentLicense.DevicesActivated,
                        MaxDevices = _currentLicense.MaxDevices,
                        LastVerifiedUtc = DateTime.UtcNow
                    });
                }
                else if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.NotFound)
                {
                    // Revoked, expired, unlinked, or product mismatch
                    _currentLicense.IsActivated = false;
                    _currentLicense.StatusMessage = result?.Message ?? "License is no longer valid for this device.";
                    ClearSavedLicense();
                }
                else
                {
                    // Server temporary error - maintain offline grace if not expired
                    EvaluateOfflineGrace();
                }
            }
            catch
            {
                // Offline or unreachable - maintain offline grace
                EvaluateOfflineGrace();
            }
        }

        private void EvaluateOfflineGrace()
        {
            if (_currentLicense.ExpiryDate.HasValue && _currentLicense.ExpiryDate.Value < DateTime.UtcNow)
            {
                _currentLicense.IsActivated = false;
                _currentLicense.StatusMessage = "License has expired.";
            }
            else
            {
                // Retain activated state with offline note
                _currentLicense.IsActivated = true;
                _currentLicense.StatusMessage = "Activated (Offline Mode)";
            }
        }

        private static async Task<HttpResponseMessage> PostAsync(string endpoint, object body)
        {
            using var content = JsonContent.Create(body);
            return await Http.PostAsync(new Uri(BaseUri, endpoint), content);
        }

        private static async Task<T?> ReadAsync<T>(HttpResponseMessage response)
        {
            try
            {
                return await response.Content.ReadFromJsonAsync<T>(JsonOptions);
            }
            catch
            {
                return default;
            }
        }

        private static string? ReadTokenProperty(string? token, string propertyName)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            try
            {
                var parts = token.Split('.');
                if (parts.Length != 3) return null;

                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight(payload.Length + ((4 - payload.Length % 4) % 4), '=');

                using var doc = JsonDocument.Parse(Convert.FromBase64String(payload));
                return doc.RootElement.TryGetProperty(propertyName, out var prop) ? prop.GetString() : null;
            }
            catch
            {
                return null;
            }
        }

        private LicenseInfo LoadLicense()
        {
            try
            {
                if (File.Exists(_licenseFilePath))
                {
                    var encryptedBytes = File.ReadAllBytes(_licenseFilePath);
                    byte[] plainBytes;
                    try
                    {
                        plainBytes = DecryptBytes(encryptedBytes);
                    }
                    catch
                    {
                        // Fallback in case raw unencrypted json was stored
                        plainBytes = encryptedBytes;
                    }

                    var state = JsonSerializer.Deserialize<PersistedLicenseState>(plainBytes, JsonOptions);
                    if (state != null && !string.IsNullOrWhiteSpace(state.SerialKey))
                    {
                        bool isExpired = state.ExpiresAt.HasValue && state.ExpiresAt.Value < DateTime.UtcNow;
                        return new LicenseInfo
                        {
                            IsActivated = !isExpired,
                            LicenseKey = state.SerialKey,
                            LicenseHolder = "Licensed User",
                            Edition = string.IsNullOrWhiteSpace(state.Edition) ? "Insight Audio Studio Pro" : state.Edition,
                            ExpiryDate = state.ExpiresAt,
                            StatusMessage = isExpired ? "License expired" : "Activated",
                            Token = state.Token,
                            DevicesActivated = state.DevicesActivated,
                            MaxDevices = state.MaxDevices > 0 ? state.MaxDevices : 1,
                            HardwareFingerprint = _fingerprint
                        };
                    }
                }
            }
            catch { }

            return new LicenseInfo
            {
                IsActivated = false,
                LicenseKey = string.Empty,
                LicenseHolder = "Free / Trial User",
                Edition = "Trial Edition",
                ExpiryDate = DateTime.Now.AddDays(14),
                StatusMessage = "Unactivated Trial Version",
                HardwareFingerprint = _fingerprint
            };
        }

        private void SaveLicenseState(PersistedLicenseState state)
        {
            try
            {
                var dir = Path.GetDirectoryName(_licenseFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
                var encryptedBytes = EncryptBytes(jsonBytes);
                File.WriteAllBytes(_licenseFilePath, encryptedBytes);
            }
            catch { }
        }

        private byte[] EncryptBytes(byte[] plain)
        {
            using var aes = Aes.Create();
            aes.Key = SHA256.HashData(Encoding.UTF8.GetBytes(ProductId + "|" + _fingerprint));
            aes.GenerateIV();
            using var ms = new MemoryStream();
            ms.Write(aes.IV, 0, aes.IV.Length);
            using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
            {
                cs.Write(plain, 0, plain.Length);
            }
            return ms.ToArray();
        }

        private byte[] DecryptBytes(byte[] encrypted)
        {
            using var aes = Aes.Create();
            aes.Key = SHA256.HashData(Encoding.UTF8.GetBytes(ProductId + "|" + _fingerprint));
            byte[] iv = new byte[aes.BlockSize / 8];
            Array.Copy(encrypted, 0, iv, 0, iv.Length);
            aes.IV = iv;
            using var ms = new MemoryStream();
            using (var cs = new CryptoStream(new MemoryStream(encrypted, iv.Length, encrypted.Length - iv.Length), aes.CreateDecryptor(), CryptoStreamMode.Read))
            {
                cs.CopyTo(ms);
            }
            return ms.ToArray();
        }

        private void ClearSavedLicense()
        {
            try
            {
                if (File.Exists(_licenseFilePath))
                {
                    File.Delete(_licenseFilePath);
                }
            }
            catch { }
        }

        private static string ComputeHardwareFingerprint()
        {
            try
            {
                string? machineId = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string;
                string raw = !string.IsNullOrWhiteSpace(machineId)
                    ? machineId.Trim()
                    : Environment.MachineName + "|" + Environment.UserName;

                using var sha = SHA256.Create();
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(ProductId + "|" + raw));
                return Convert.ToHexString(hash);
            }
            catch
            {
                return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ProductId + "|" + Environment.MachineName)));
            }
        }

        private sealed class PersistedLicenseState
        {
            public string SerialKey { get; set; } = string.Empty;
            public string? Token { get; set; }
            public string? Edition { get; set; }
            public DateTime? ExpiresAt { get; set; }
            public int DevicesActivated { get; set; }
            public int MaxDevices { get; set; }
            public DateTime LastVerifiedUtc { get; set; }
        }

        private sealed class ActivationResponse
        {
            [JsonPropertyName("success")] public bool Success { get; set; }
            [JsonPropertyName("message")] public string? Message { get; set; }
            [JsonPropertyName("token")] public string? Token { get; set; }
            [JsonPropertyName("licenseType")] public string? LicenseType { get; set; }
            [JsonPropertyName("expiresAt")] public DateTime? ExpiresAt { get; set; }
            [JsonPropertyName("devicesActivated")] public int DevicesActivated { get; set; }
            [JsonPropertyName("maxDevices")] public int MaxDevices { get; set; }
        }

        private sealed class VerificationResponse
        {
            [JsonPropertyName("success")] public bool Success { get; set; }
            [JsonPropertyName("valid")] public bool Valid { get; set; }
            [JsonPropertyName("message")] public string? Message { get; set; }
            [JsonPropertyName("expiresAt")] public DateTime? ExpiresAt { get; set; }
        }
    }
}
