using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;

namespace AudioStudio.Presentation.Services
{
    public sealed class MetadataRecognitionResult
    {
        public string Title { get; init; } = string.Empty;
        public string Artist { get; init; } = string.Empty;
        public string Album { get; init; } = string.Empty;
        public string Source { get; init; } = string.Empty;
        public int ConfidencePercent { get; init; }
        public bool IsOnline { get; init; }
        public bool UsedFingerprint { get; init; }
        public bool HasValues => !string.IsNullOrWhiteSpace(Title) || !string.IsNullOrWhiteSpace(Artist) || !string.IsNullOrWhiteSpace(Album);
    }

    public sealed class MetadataRecognitionCapabilities
    {
        public bool HasFpcalc { get; init; }
        public bool HasClientKey { get; init; }
        public bool FingerprintReady => HasFpcalc && HasClientKey;
    }

    public sealed class MetadataRecognitionService
    {
        private static readonly HttpClient Http = CreateHttpClient();
        private static readonly SemaphoreSlim MusicBrainzGate = new(1, 1);
        private static DateTime _lastMusicBrainzRequestUtc = DateTime.MinValue;
        private readonly IStorageService _storageService;

        private static readonly Regex DuplicatePrefixRegex = new(@"^\s*(?:\(\d{1,3}\)|\[\d{1,3}\]|\d{1,3}[\.\-_)])\s*", RegexOptions.Compiled);
        private static readonly Regex QualityParenthesisRegex = new(@"[\(\[]\s*(?:official(?:\s+music)?\s+video|official\s+audio|official\s+lyric(?:s)?(?:\s+video)?|lyrics?|lyric\s+video|audio|video|youtube|hd|full\s+hd|4k|8k|\d{3,4}p|hq|mv)\s*[\)\]]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex DuplicateSuffixRegex = new(@"\s*[\(\[]\d{1,3}[\)\]]\s*$", RegexOptions.Compiled);
        private static readonly Regex TrailingNoiseRegex = new(@"\s+(?:official(?:\s+music)?\s+video|official\s+audio|official\s+lyrics?|lyric\s+video|lyrics?|youtube|hd|full\s+hd|4k|8k|\d{3,4}p|hq|mv)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

        public MetadataRecognitionService(IStorageService storageService)
        {
            _storageService = storageService;
        }

        public MetadataRecognitionCapabilities GetCapabilities()
        {
            return new MetadataRecognitionCapabilities
            {
                HasFpcalc = !string.IsNullOrWhiteSpace(ResolveFpcalcPath()),
                HasClientKey = !string.IsNullOrWhiteSpace(ResolveAcoustIdClientKey())
            };
        }

        public MetadataRecognitionResult CreateLocalSuggestion(AudioMetadataRecord record, string filePath)
        {
            string title = CleanCandidate(record.Title);
            string artist = CleanCandidate(record.Artist);
            string album = CleanCandidate(record.Album);
            int confidence = 0;
            bool usedTags = false;
            bool usedFileName = false;
            bool usedFolder = false;

            if (!string.IsNullOrWhiteSpace(title)) { confidence += 35; usedTags = true; }
            if (!string.IsNullOrWhiteSpace(artist)) { confidence += 35; usedTags = true; }
            if (!string.IsNullOrWhiteSpace(album)) { confidence += 20; usedTags = true; }

            string baseName = CleanFileName(Path.GetFileNameWithoutExtension(filePath));
            string[] separators = new[] { " - ", " – ", " — ", " | " };
            string? separator = separators.FirstOrDefault(separatorText => baseName.Contains(separatorText, StringComparison.Ordinal));
            if (separator != null)
            {
                var parts = baseName.Split(new[] { separator }, 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2)
                {
                    if (string.IsNullOrWhiteSpace(artist))
                    {
                        artist = CleanCandidate(parts[0]);
                        confidence += 25;
                        usedFileName = !string.IsNullOrWhiteSpace(artist);
                    }

                    if (string.IsNullOrWhiteSpace(title))
                    {
                        title = CleanCandidate(parts[1]);
                        confidence += 25;
                        usedFileName = usedFileName || !string.IsNullOrWhiteSpace(title);
                    }
                }
            }
            else if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(baseName))
            {
                title = baseName;
                confidence += 18;
                usedFileName = true;
            }

            if (string.IsNullOrWhiteSpace(album))
            {
                var folder = Path.GetFileName(Path.GetDirectoryName(filePath)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                folder = CleanCandidate(folder);
                if (!string.IsNullOrWhiteSpace(folder) && !LooksGenericFolder(folder))
                {
                    album = folder;
                    confidence += 7;
                    usedFolder = true;
                }
            }

            string source = usedTags && usedFileName
                ? "LocalTagsAndName"
                : usedTags && usedFolder
                    ? "LocalTagsAndFolder"
                    : usedTags
                        ? "LocalTags"
                        : usedFileName && usedFolder
                            ? "LocalNameAndFolder"
                            : usedFileName
                                ? "LocalName"
                                : usedFolder
                                    ? "LocalFolder"
                                    : "LocalAnalysis";

            return new MetadataRecognitionResult
            {
                Title = title,
                Artist = artist,
                Album = album,
                Source = source,
                ConfidencePercent = Math.Clamp(confidence, 0, 95),
                IsOnline = false,
                UsedFingerprint = false
            };
        }

        public async Task<MetadataRecognitionResult?> RecognizeOnlineAsync(
            string filePath,
            MetadataRecognitionResult localSuggestion,
            CancellationToken cancellationToken = default)
        {
            if (GetCapabilities().FingerprintReady)
            {
                var fingerprint = await TryRecognizeWithAcoustIdAsync(filePath, cancellationToken);
                if (fingerprint?.HasValues == true)
                    return fingerprint;
            }

            string cleanTitle = CleanCandidate(localSuggestion.Title);
            string cleanArtist = CleanCandidate(localSuggestion.Artist);
            if (string.IsNullOrWhiteSpace(cleanTitle) && string.IsNullOrWhiteSpace(cleanArtist))
                return null;

            var exact = await SearchMusicBrainzAsync(cleanTitle, cleanArtist, cancellationToken);
            if (exact?.HasValues == true && exact.ConfidencePercent >= 60)
                return exact;

            if (!string.IsNullOrWhiteSpace(cleanTitle) && !string.IsNullOrWhiteSpace(cleanArtist))
            {
                var titleOnly = await SearchMusicBrainzAsync(cleanTitle, string.Empty, cancellationToken);
                if (titleOnly?.HasValues == true && titleOnly.ConfidencePercent >= 60)
                    return titleOnly;
            }

            string freeText = string.Join(" ", new[] { cleanArtist, cleanTitle }.Where(value => !string.IsNullOrWhiteSpace(value)));
            var broad = await SearchMusicBrainzFreeTextAsync(freeText, cancellationToken);
            return broad?.HasValues == true && broad.ConfidencePercent >= 50 ? broad : exact;
        }

        private async Task<MetadataRecognitionResult?> TryRecognizeWithAcoustIdAsync(string filePath, CancellationToken cancellationToken)
        {
            string clientKey = ResolveAcoustIdClientKey();
            string fpcalcPath = ResolveFpcalcPath();
            if (string.IsNullOrWhiteSpace(clientKey) || string.IsNullOrWhiteSpace(fpcalcPath))
                return null;

            var psi = new ProcessStartInfo
            {
                FileName = fpcalcPath,
                Arguments = $"-json \"{filePath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = psi };
            process.Start();
            using var registration = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited) process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Best-effort cancellation cleanup only.
                }
            });
            string json = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(json))
                return null;

            using var fpDoc = JsonDocument.Parse(json);
            if (!fpDoc.RootElement.TryGetProperty("fingerprint", out var fingerprintElement))
                return null;
            string fingerprint = fingerprintElement.GetString() ?? string.Empty;
            int duration = fpDoc.RootElement.TryGetProperty("duration", out var durationElement)
                ? (int)Math.Round(durationElement.GetDouble())
                : 0;
            if (duration <= 0 || string.IsNullOrWhiteSpace(fingerprint))
                return null;

            const string url = "https://api.acoustid.org/v2/lookup";
            using var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("client", clientKey),
                new KeyValuePair<string, string>("duration", duration.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("fingerprint", fingerprint),
                new KeyValuePair<string, string>("meta", "recordings+releases"),
                new KeyValuePair<string, string>("format", "json")
            });

            using var response = await Http.PostAsync(url, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                return null;

            var best = results[0];
            int confidence = best.TryGetProperty("score", out var score) ? (int)Math.Round(score.GetDouble() * 100) : 0;
            if (!best.TryGetProperty("recordings", out var recordings) || recordings.GetArrayLength() == 0)
                return null;

            var recording = recordings[0];
            string title = recording.TryGetProperty("title", out var t) ? t.GetString() ?? string.Empty : string.Empty;
            string artist = ReadArtist(recording);
            string album = ReadReleaseTitle(recording);

            return new MetadataRecognitionResult
            {
                Title = CleanCandidate(title),
                Artist = CleanCandidate(artist),
                Album = CleanCandidate(album),
                Source = "AcoustIdFingerprint",
                ConfidencePercent = Math.Clamp(confidence, 0, 100),
                IsOnline = true,
                UsedFingerprint = true
            };
        }

        private static async Task<MetadataRecognitionResult?> SearchMusicBrainzFreeTextAsync(string text, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            return await ExecuteMusicBrainzQueryAsync(EscapeQuery(text), cancellationToken);
        }

        private static async Task<MetadataRecognitionResult?> SearchMusicBrainzAsync(string title, string artist, CancellationToken cancellationToken)
        {
            string query = string.Empty;
            if (!string.IsNullOrWhiteSpace(title))
                query += $"recording:\"{EscapeQuery(title)}\"";
            if (!string.IsNullOrWhiteSpace(artist))
                query += (query.Length > 0 ? " AND " : string.Empty) + $"artist:\"{EscapeQuery(artist)}\"";
            if (string.IsNullOrWhiteSpace(query))
                return null;

            return await ExecuteMusicBrainzQueryAsync(query, cancellationToken);
        }

        private static async Task<MetadataRecognitionResult?> ExecuteMusicBrainzQueryAsync(string query, CancellationToken cancellationToken)
        {
            string url = "https://musicbrainz.org/ws/2/recording/?fmt=json&limit=5&query=" + Uri.EscapeDataString(query);

            await MusicBrainzGate.WaitAsync(cancellationToken);
            try
            {
                var elapsed = DateTime.UtcNow - _lastMusicBrainzRequestUtc;
                var minimumGap = TimeSpan.FromSeconds(1);
                if (elapsed < minimumGap)
                    await Task.Delay(minimumGap - elapsed, cancellationToken);

                using var response = await Http.GetAsync(url, cancellationToken);
                _lastMusicBrainzRequestUtc = DateTime.UtcNow;
                if (!response.IsSuccessStatusCode)
                    return null;

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (!doc.RootElement.TryGetProperty("recordings", out var recordings) || recordings.GetArrayLength() == 0)
                    return null;

                var recording = recordings[0];
                string resultTitle = recording.TryGetProperty("title", out var t) ? t.GetString() ?? string.Empty : string.Empty;
                string resultArtist = ReadArtist(recording);
                string resultAlbum = ReadReleaseTitle(recording);
                int confidence = recording.TryGetProperty("score", out var score) && score.TryGetInt32(out var parsedScore) ? parsedScore : 0;

                return new MetadataRecognitionResult
                {
                    Title = CleanCandidate(resultTitle),
                    Artist = CleanCandidate(resultArtist),
                    Album = CleanCandidate(resultAlbum),
                    Source = "MusicBrainzText",
                    ConfidencePercent = Math.Clamp(confidence, 0, 100),
                    IsOnline = true,
                    UsedFingerprint = false
                };
            }
            finally
            {
                MusicBrainzGate.Release();
            }
        }

        private string ResolveAcoustIdClientKey()
        {
            string env = Environment.GetEnvironmentVariable("INSIGHT_ACOUSTID_CLIENT_KEY")?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(env))
                return env;

            string[] keyFiles =
            {
                Path.Combine(_storageService.GetApplicationDataDirectory(), "acoustid-client-key.txt"),
                Path.Combine(_storageService.GetToolsDirectory(), "acoustid-client-key.txt")
            };

            foreach (string path in keyFiles)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string key = File.ReadAllText(path).Trim();
                    if (!string.IsNullOrWhiteSpace(key))
                        return key;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            return string.Empty;
        }

        private string ResolveFpcalcPath()
        {
            string[] candidates =
            {
                Path.Combine(_storageService.GetToolsDirectory(), "fpcalc.exe"),
                Path.Combine(_storageService.GetToolsDirectory(), "Chromaprint", "fpcalc.exe")
            };

            return candidates.FirstOrDefault(File.Exists) ?? string.Empty;
        }

        private static string CleanFileName(string value)
        {
            value = value.Replace('_', ' ').Replace('·', ' ');
            value = DuplicatePrefixRegex.Replace(value, string.Empty);
            value = QualityParenthesisRegex.Replace(value, string.Empty);
            value = DuplicateSuffixRegex.Replace(value, string.Empty);
            value = TrailingNoiseRegex.Replace(value, string.Empty);
            return CleanCandidate(value);
        }

        private static string CleanCandidate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string result = value.Trim();
            result = QualityParenthesisRegex.Replace(result, string.Empty);
            result = DuplicateSuffixRegex.Replace(result, string.Empty);
            result = TrailingNoiseRegex.Replace(result, string.Empty);
            result = WhitespaceRegex.Replace(result, " ");
            return result.Trim(' ', '-', '–', '—', '|', '.');
        }

        private static string ReadArtist(JsonElement recording)
        {
            if (!recording.TryGetProperty("artists", out var artists) || artists.GetArrayLength() == 0)
            {
                if (recording.TryGetProperty("artist-credit", out var artistCredit) && artistCredit.GetArrayLength() > 0)
                {
                    var credit = artistCredit[0];
                    if (credit.TryGetProperty("name", out var creditName))
                        return creditName.GetString() ?? string.Empty;
                    if (credit.TryGetProperty("artist", out var artistObject) && artistObject.TryGetProperty("name", out var artistName))
                        return artistName.GetString() ?? string.Empty;
                }
                return string.Empty;
            }

            var first = artists[0];
            return first.TryGetProperty("name", out var name) ? name.GetString() ?? string.Empty : string.Empty;
        }

        private static string ReadReleaseTitle(JsonElement recording)
        {
            if (!recording.TryGetProperty("releases", out var releases) || releases.GetArrayLength() == 0)
                return string.Empty;
            var release = releases[0];
            return release.TryGetProperty("title", out var title) ? title.GetString() ?? string.Empty : string.Empty;
        }

        private static bool LooksGenericFolder(string value)
        {
            string[] generic = new[]
            {
                "music", "audio", "downloads", "download", "desktop", "documents", "songs",
                "insight audio studio", "audio enhancement", "metadata", "enhanced", "batch"
            };
            return generic.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        private static string EscapeQuery(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("InsightAudioStudio/1.0 (https://www.insight-tools.com)");
            return client;
        }
    }
}
