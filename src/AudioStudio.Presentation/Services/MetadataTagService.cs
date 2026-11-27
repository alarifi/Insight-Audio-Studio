using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.Services
{
    public class MetadataTagService
    {
        private readonly IAudioProcessorService _audioProcessor;
        private readonly CoverMetadataService _coverMetadataService;

        public MetadataTagService(IAudioProcessorService audioProcessor, CoverMetadataService coverMetadataService)
        {
            _audioProcessor = audioProcessor;
            _coverMetadataService = coverMetadataService;
        }

        public async Task<AudioMetadataRecord> ReadAsync(string filePath, CancellationToken cancellationToken = default)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("Audio file was not found.", filePath);

            var stream = await _audioProcessor.GetStreamInfoAsync(filePath, cancellationToken);
            var info = new FileInfo(filePath);
            var record = new AudioMetadataRecord
            {
                FilePath = filePath,
                FileName = info.Name,
                Extension = Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant(),
                Size = FormatBytes(info.Length),
                Duration = TimeSpan.FromSeconds(stream.DurationSeconds).ToString(@"hh\:mm\:ss"),
                Codec = stream.Format,
                Bitrate = stream.Bitrate > 0 ? $"{stream.Bitrate} kbps" : Translator.GetString("NotAvailable", "غير متوفر"),
                SampleRate = stream.SampleRate > 0 ? $"{stream.SampleRate} Hz" : Translator.GetString("NotAvailable", "غير متوفر"),
                Channels = stream.Channels > 0 ? stream.Channels.ToString() : Translator.GetString("NotAvailable", "غير متوفر"),
                Encoder = string.Empty,
                MetadataVersion = string.Empty
            };

            var tagData = await Task.Run(() =>
            {
                using var tagFile = TagLib.File.Create(filePath);
                var tag = tagFile.Tag;

                return new
                {
                    Title = tag.Title ?? string.Empty,
                    Artist = tag.FirstPerformer ?? string.Empty,
                    Album = tag.Album ?? string.Empty,
                    AlbumArtist = tag.FirstAlbumArtist ?? string.Empty,
                    TrackNumber = (int)tag.Track,
                    TotalTracks = (int)tag.TrackCount,
                    DiscNumber = (int)tag.Disc,
                    TotalDiscs = (int)tag.DiscCount,
                    Year = (int)tag.Year,
                    Genre = tag.FirstGenre ?? string.Empty,
                    Comment = tag.Comment ?? string.Empty,
                    Composer = tag.FirstComposer ?? string.Empty,
                    Publisher = tag.Publisher ?? string.Empty,
                    Copyright = tag.Copyright ?? string.Empty,
                    Lyrics = tag.Lyrics ?? string.Empty,
                    HasCover = tag.Pictures != null && tag.Pictures.Length > 0,
                    HasLyrics = !string.IsNullOrWhiteSpace(tag.Lyrics),
                    HasChapters = tagFile.TagTypes.ToString().Contains("Chapter", StringComparison.OrdinalIgnoreCase),
                    Encoder = tagFile.TagTypes.ToString(),
                    MetadataVersion = tagFile.TagTypes.ToString(),
                    Picture = tag.Pictures?.FirstOrDefault()
                };
            }, cancellationToken);

            record.Title = tagData.Title;
            record.Artist = tagData.Artist;
            record.Album = tagData.Album;
            record.AlbumArtist = tagData.AlbumArtist;
            record.TrackNumber = tagData.TrackNumber;
            record.TotalTracks = tagData.TotalTracks;
            record.DiscNumber = tagData.DiscNumber;
            record.TotalDiscs = tagData.TotalDiscs;
            record.Year = tagData.Year;
            record.Genre = tagData.Genre;
            record.Comment = tagData.Comment;
            record.Composer = tagData.Composer;
            record.Publisher = tagData.Publisher;
            record.Copyright = tagData.Copyright;
            record.Lyrics = tagData.Lyrics;
            record.HasCover = tagData.HasCover;
            record.HasLyrics = tagData.HasLyrics;
            record.HasChapters = tagData.HasChapters;
            record.Encoder = tagData.Encoder;
            record.MetadataVersion = tagData.MetadataVersion;

            if (tagData.HasCover && tagData.Picture != null)
            {
                var coverPreview = await _coverMetadataService.ExtractEmbeddedCoverPreviewAsync(filePath, cancellationToken);
                record.CoverPreviewPath = coverPreview.EmbeddedPreviewPath;
                record.CoverBytes = tagData.Picture.Data.Data;
                record.CoverType = tagData.Picture.Type.ToString();
                record.CoverFormat = tagData.Picture.MimeType ?? string.Empty;
                record.CoverName = Path.GetFileName(record.CoverPreviewPath);
                record.CoverSize = tagData.Picture.Data.Count > 0 ? FormatBytes(tagData.Picture.Data.Count) : string.Empty;
                record.CoverResolution = coverPreview.Width > 0 && coverPreview.Height > 0 ? $"{coverPreview.Width} × {coverPreview.Height}" : string.Empty;
                record.CoverDpi = "96";
                record.CoverAspectRatio = coverPreview.Width > 0 && coverPreview.Height > 0 ? $"{coverPreview.Width}:{coverPreview.Height}" : string.Empty;
            }

            return record;
        }

        public async Task SaveAsync(string sourcePath, string outputPath, AudioMetadataRecord record, bool removeCover,
            string? coverPath = null, string coverType = "Front Cover", CancellationToken cancellationToken = default)
        {
            if (!File.Exists(sourcePath))
                throw new FileNotFoundException("Audio file was not found.", sourcePath);

            await Task.Run(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
                if (!string.Equals(sourcePath, outputPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(sourcePath, outputPath, true);
                }

                using var tagFile = TagLib.File.Create(outputPath);
                var tag = tagFile.Tag;

                tag.Title = record.Title?.Trim() ?? string.Empty;
                tag.Performers = string.IsNullOrWhiteSpace(record.Artist) ? Array.Empty<string>() : new[] { record.Artist.Trim() };
                tag.Album = record.Album?.Trim() ?? string.Empty;
                tag.AlbumArtists = string.IsNullOrWhiteSpace(record.AlbumArtist) ? Array.Empty<string>() : new[] { record.AlbumArtist.Trim() };
                tag.Track = (uint)Math.Max(0, record.TrackNumber);
                tag.TrackCount = (uint)Math.Max(0, record.TotalTracks);
                tag.Disc = (uint)Math.Max(0, record.DiscNumber);
                tag.DiscCount = (uint)Math.Max(0, record.TotalDiscs);
                tag.Year = (uint)Math.Clamp(record.Year, 0, 9999);
                tag.Genres = string.IsNullOrWhiteSpace(record.Genre) ? Array.Empty<string>() : new[] { record.Genre.Trim() };
                tag.Comment = record.Comment?.Trim() ?? string.Empty;
                tag.Composers = string.IsNullOrWhiteSpace(record.Composer) ? Array.Empty<string>() : new[] { record.Composer.Trim() };
                tag.Publisher = record.Publisher?.Trim() ?? string.Empty;
                tag.Copyright = record.Copyright?.Trim() ?? string.Empty;
                tag.Lyrics = record.Lyrics?.Trim() ?? string.Empty;

                if (removeCover)
                {
                    tag.Pictures = Array.Empty<TagLib.IPicture>();
                }
                else if (!string.IsNullOrWhiteSpace(coverPath) && File.Exists(coverPath))
                {
                    tag.Pictures = new[] { CreatePicture(coverPath, coverType) };
                }

                tagFile.Save();
            }, cancellationToken);
        }

        public async Task<string> ExtractCoverAsync(string audioPath, string outputPath, CancellationToken cancellationToken = default)
        {
            return await _coverMetadataService.ExtractEmbeddedCoverPreviewAsync(audioPath, cancellationToken)
                .ContinueWith(async t =>
                {
                    var preview = await t;
                    if (string.IsNullOrWhiteSpace(preview.EmbeddedPreviewPath) || !File.Exists(preview.EmbeddedPreviewPath))
                        throw new InvalidOperationException("No embedded cover artwork was found.");
                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
                    File.Copy(preview.EmbeddedPreviewPath, outputPath, true);
                    return outputPath;
                }, cancellationToken).Unwrap();
        }

        private static TagLib.Picture CreatePicture(string path, string coverType)
        {
            var picture = new TagLib.Picture(new TagLib.ByteVector(File.ReadAllBytes(path)));
            picture.Type = ParsePictureType(coverType);
            picture.Description = Path.GetFileName(path);
            picture.MimeType = GetMimeType(path);
            return picture;
        }

        private static TagLib.PictureType ParsePictureType(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return TagLib.PictureType.FrontCover;

            var normalized = value.Replace(" ", string.Empty, StringComparison.Ordinal);
            return Enum.TryParse<TagLib.PictureType>(normalized, true, out var parsed)
                ? parsed
                : TagLib.PictureType.FrontCover;
        }

        private static string GetMimeType(string path)
        {
            return Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".bmp" => "image/bmp",
                ".tif" or ".tiff" => "image/tiff",
                _ => "image/jpeg"
            };
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] sizes = ["B", "KB", "MB", "GB"];
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len /= 1024;
            }

            return $"{len:0.##} {sizes[order]}";
        }
    }
}
