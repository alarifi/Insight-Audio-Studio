using System.Collections.ObjectModel;
using System.Windows;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;

namespace AudioStudio.Presentation.ViewModels
{
    public class MetadataEditModel : ViewModelBase
    {
        private string _title = string.Empty;
        private string _artist = string.Empty;
        private string _album = string.Empty;
        private string _albumArtist = string.Empty;
        private string _trackNumber = string.Empty;
        private string _totalTracks = string.Empty;
        private string _discNumber = string.Empty;
        private string _totalDiscs = string.Empty;
        private string _yearText = string.Empty;
        private string _genre = string.Empty;
        private string _comment = string.Empty;
        private string _composer = string.Empty;
        private string _publisher = string.Empty;
        private string _copyright = string.Empty;
        private string _lyrics = string.Empty;
        private string _conductor = string.Empty;
        private string _grouping = string.Empty;
        private string _encodedBy = string.Empty;
        private string _albumSort = string.Empty;
        private string _artistSort = string.Empty;
        private string _titleSort = string.Empty;
        private string _mood = string.Empty;
        private string _language = string.Empty;
        private bool _applyCoverChanges = true;
        private bool _removeCover;
        private string _coverType = "Front Cover";
        private string _coverPath = string.Empty;
        private string _coverStatus = L("MetaNoEmbeddedCover", "لا يوجد غلاف مضمن");

        public ObservableCollection<string> SuggestedGenres { get; } = new()
        {
            "Pop", "Rock", "Classical", "Jazz", "Electronic", "Hip-Hop", "Rap", "Folk", "Traditional", "World",
            "Country", "Blues", "Reggae", "Soundtrack", "Podcast", "Speech", "Audiobook", "Instrumental", "Nasheed", "Arabic", "Other"
        };

        public string Title { get => _title; set => SetProperty(ref _title, value); }
        public string Artist { get => _artist; set => SetProperty(ref _artist, value); }
        public string Album { get => _album; set => SetProperty(ref _album, value); }
        public string AlbumArtist { get => _albumArtist; set => SetProperty(ref _albumArtist, value); }
        public string TrackNumber { get => _trackNumber; set => SetProperty(ref _trackNumber, value); }
        public string TotalTracks { get => _totalTracks; set => SetProperty(ref _totalTracks, value); }
        public string DiscNumber { get => _discNumber; set => SetProperty(ref _discNumber, value); }
        public string TotalDiscs { get => _totalDiscs; set => SetProperty(ref _totalDiscs, value); }
        public string YearText { get => _yearText; set { if (SetProperty(ref _yearText, value)) OnPropertyChanged(nameof(YearValidationMessage)); } }
        public string Genre { get => _genre; set => SetProperty(ref _genre, value); }
        public string Comment { get => _comment; set => SetProperty(ref _comment, value); }
        public string Composer { get => _composer; set => SetProperty(ref _composer, value); }
        public string Publisher { get => _publisher; set => SetProperty(ref _publisher, value); }
        public string Copyright { get => _copyright; set => SetProperty(ref _copyright, value); }
        public string Lyrics { get => _lyrics; set => SetProperty(ref _lyrics, value); }
        public string Conductor { get => _conductor; set => SetProperty(ref _conductor, value); }
        public string Grouping { get => _grouping; set => SetProperty(ref _grouping, value); }
        public string EncodedBy { get => _encodedBy; set => SetProperty(ref _encodedBy, value); }
        public string AlbumSort { get => _albumSort; set => SetProperty(ref _albumSort, value); }
        public string ArtistSort { get => _artistSort; set => SetProperty(ref _artistSort, value); }
        public string TitleSort { get => _titleSort; set => SetProperty(ref _titleSort, value); }
        public string Mood { get => _mood; set => SetProperty(ref _mood, value); }
        public string Language { get => _language; set => SetProperty(ref _language, value); }

        public bool ApplyCoverChanges { get => _applyCoverChanges; set => SetProperty(ref _applyCoverChanges, value); }
        public bool RemoveCover { get => _removeCover; set => SetProperty(ref _removeCover, value); }
        public string CoverType { get => _coverType; set => SetProperty(ref _coverType, value); }
        public string CoverPath { get => _coverPath; set => SetProperty(ref _coverPath, value); }
        public string CoverStatus { get => _coverStatus; set => SetProperty(ref _coverStatus, value); }

        public string YearValidationMessage
        {
            get
            {
                if (string.IsNullOrWhiteSpace(YearText))
                    return string.Empty;
                if (!int.TryParse(YearText, out int year))
                    return L("MetaYearNumeric", "يجب أن تكون السنة رقمًا.");
                return year is >= 0 and <= 9999 ? string.Empty : L("MetaYearRange", "يجب أن تكون السنة بين 0 و9999.");
            }
        }

        public void LoadFrom(AudioMetadataRecord record)
        {
            Title = record.Title;
            Artist = record.Artist;
            Album = record.Album;
            AlbumArtist = record.AlbumArtist;
            TrackNumber = record.TrackNumber > 0 ? record.TrackNumber.ToString() : string.Empty;
            TotalTracks = record.TotalTracks > 0 ? record.TotalTracks.ToString() : string.Empty;
            DiscNumber = record.DiscNumber > 0 ? record.DiscNumber.ToString() : string.Empty;
            TotalDiscs = record.TotalDiscs > 0 ? record.TotalDiscs.ToString() : string.Empty;
            YearText = record.Year > 0 ? record.Year.ToString() : string.Empty;
            Genre = record.Genre;
            Comment = record.Comment;
            Composer = record.Composer;
            Publisher = record.Publisher;
            Copyright = record.Copyright;
            Lyrics = record.Lyrics;
            Conductor = record.Conductor;
            Grouping = record.Grouping;
            EncodedBy = record.EncodedBy;
            AlbumSort = record.AlbumSort;
            ArtistSort = record.ArtistSort;
            TitleSort = record.TitleSort;
            Mood = record.Mood;
            Language = record.Language;
            CoverStatus = record.HasCover
                ? L("MetaEmbeddedCoverPresent", "يوجد غلاف مضمن")
                : L("MetaNoEmbeddedCover", "لا يوجد غلاف مضمن");
            CoverPath = record.CoverPreviewPath;
            ApplyCoverChanges = true;
            RemoveCover = false;
            CoverType = string.IsNullOrWhiteSpace(record.CoverType) ? "Front Cover" : record.CoverType;
        }

        public AudioMetadataRecord ToRecord(AudioMetadataRecord baseline)
        {
            baseline.Title = Title;
            baseline.Artist = Artist;
            baseline.Album = Album;
            baseline.AlbumArtist = AlbumArtist;
            baseline.TrackNumber = TryInt(TrackNumber);
            baseline.TotalTracks = TryInt(TotalTracks);
            baseline.DiscNumber = TryInt(DiscNumber);
            baseline.TotalDiscs = TryInt(TotalDiscs);
            baseline.Year = TryInt(YearText);
            baseline.Genre = Genre;
            baseline.Comment = Comment;
            baseline.Composer = Composer;
            baseline.Publisher = Publisher;
            baseline.Copyright = Copyright;
            baseline.Lyrics = Lyrics;
            baseline.Conductor = Conductor;
            baseline.Grouping = Grouping;
            baseline.EncodedBy = EncodedBy;
            baseline.AlbumSort = AlbumSort;
            baseline.ArtistSort = ArtistSort;
            baseline.TitleSort = TitleSort;
            baseline.Mood = Mood;
            baseline.Language = Language;
            return baseline;
        }

        private static int TryInt(string? value)
        {
            return int.TryParse(value, out var parsed) ? parsed : 0;
        }

        private static string L(string key, string fallback)
            => Application.Current?.TryFindResource(key)?.ToString() ?? fallback;
    }
}
