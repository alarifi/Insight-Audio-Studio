using System.Collections.ObjectModel;

namespace AudioStudio.Core.Models
{
    public class AudioMetadataRecord
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
        public string Size { get; set; } = string.Empty;
        public string Duration { get; set; } = string.Empty;
        public string Codec { get; set; } = string.Empty;
        public string Bitrate { get; set; } = string.Empty;
        public string SampleRate { get; set; } = string.Empty;
        public string Channels { get; set; } = string.Empty;
        public string Encoder { get; set; } = string.Empty;
        public string MetadataVersion { get; set; } = string.Empty;
        public bool HasCover { get; set; }
        public bool HasLyrics { get; set; }
        public bool HasChapters { get; set; }

        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Album { get; set; } = string.Empty;
        public string AlbumArtist { get; set; } = string.Empty;
        public int TrackNumber { get; set; }
        public int TotalTracks { get; set; }
        public int DiscNumber { get; set; }
        public int TotalDiscs { get; set; }
        public int Year { get; set; }
        public string Genre { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string Composer { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public string Copyright { get; set; } = string.Empty;
        public string Lyrics { get; set; } = string.Empty;
        public string Conductor { get; set; } = string.Empty;
        public string Grouping { get; set; } = string.Empty;
        public string EncodedBy { get; set; } = string.Empty;
        public string AlbumSort { get; set; } = string.Empty;
        public string ArtistSort { get; set; } = string.Empty;
        public string TitleSort { get; set; } = string.Empty;
        public string Mood { get; set; } = string.Empty;
        public string Language { get; set; } = string.Empty;

        public string CoverPreviewPath { get; set; } = string.Empty;
        public string CoverName { get; set; } = string.Empty;
        public string CoverType { get; set; } = string.Empty;
        public string CoverSize { get; set; } = string.Empty;
        public string CoverResolution { get; set; } = string.Empty;
        public string CoverDpi { get; set; } = string.Empty;
        public string CoverFormat { get; set; } = string.Empty;
        public string CoverAspectRatio { get; set; } = string.Empty;
        public string CoverSourcePath { get; set; } = string.Empty;
        public byte[]? CoverBytes { get; set; }

        public ObservableCollection<string> SuggestedGenres { get; } = new()
        {
            "Pop", "Rock", "Classical", "Jazz", "Electronic", "Hip-Hop", "Rap", "Folk", "Traditional", "World",
            "Country", "Blues", "Reggae", "Soundtrack", "Podcast", "Speech", "Audiobook", "Instrumental", "Nasheed", "Arabic", "Other"
        };
    }
}
