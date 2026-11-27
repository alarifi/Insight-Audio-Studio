using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;
using Microsoft.Win32;

namespace AudioStudio.Presentation.ViewModels
{
    public class MetadataManagerViewModel : ViewModelBase
    {
        private readonly MetadataTagService _metadataService;
        private readonly MetadataRecognitionService _recognitionService;
        private readonly CoverArtService _coverArtService;
        private readonly CoverMetadataService _coverMetadataService;
        private readonly ImageProcessorService _imageProcessor;
        private readonly IAudioProcessorService _audioProcessor;
        private readonly IAudioPreviewService _previewService;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private MetadataFileItem? _selectedFile;
        private MetadataEditModel _current = new();
        private string _currentSection = "Technical";
        private string _statusText = LanguageService.IsArabic ? "جاهز للعمل" : "Ready";
        private bool _isBusy;
        private string _saveFolderMode = "Insight";
        private string _customFolder = string.Empty;
        private string _outputFileName = string.Empty;
        private string _outputPathDisplay = string.Empty;
        private string _renameTemplate = "{Title}_Metadata";
        private string _renamePreview = string.Empty;
        private string _selectedCoverType = "Front Cover";
        private string _coverPreviewInfo = string.Empty;
        private ImageSource? _coverPreviewSource;
        private string _previewSegmentPath = string.Empty;
        private string _miniPlayerStatus = LanguageService.IsArabic ? "جاهز" : "Ready";
        private string _searchText = string.Empty;
        private bool _applyToAllSelected = true;
        private bool _openFolderAfterSave = true;
        private bool _onlineRecognitionEnabled;
        private string _recognitionTitle = string.Empty;
        private string _recognitionArtist = string.Empty;
        private string _recognitionAlbum = string.Empty;
        private string _recognitionSource = string.Empty;
        private string _recognitionConfidence = string.Empty;
        private string _recognitionStatus = string.Empty;
        private string _recognitionCapabilityStatus = string.Empty;
        private bool _hasRecognitionSuggestion;
        private CancellationTokenSource? _recognitionCts;

        public MetadataManagerViewModel(
            MetadataTagService metadataService,
            MetadataRecognitionService recognitionService,
            CoverArtService coverArtService,
            CoverMetadataService coverMetadataService,
            ImageProcessorService imageProcessor,
            IAudioProcessorService audioProcessor,
            IAudioPreviewService previewService,
            IStorageService storageService,
            ISettingsService? settingsService = null)
        {
            _metadataService = metadataService;
            _recognitionService = recognitionService;
            _coverArtService = coverArtService;
            _coverMetadataService = coverMetadataService;
            _imageProcessor = imageProcessor;
            _audioProcessor = audioProcessor;
            _previewService = previewService;
            _storageService = storageService;
            _settingsService = settingsService;
            if (_settingsService != null)
            {
                _openFolderAfterSave = _settingsService.Settings.AutoOpenOutputFolder;
            }
            Files = new ObservableCollection<MetadataFileItem>();
            SelectFilesCommand = new RelayCommand(_ => BrowseFiles());
            RemoveSelectedCommand = new RelayCommand(_ => RemoveSelected());
            RemoveAllCommand = new RelayCommand(_ => Files.Clear());
            SelectAllCommand = new RelayCommand(_ => SelectAll(true));
            InvertSelectionCommand = new RelayCommand(_ => InvertSelection());
            MoveUpCommand = new RelayCommand(_ => MoveSelection(-1));
            MoveDownCommand = new RelayCommand(_ => MoveSelection(1));
            SaveCommand = new RelayCommand(async _ => await SaveAsync(), _ => !IsBusy && (Files.Any(f => f.IsSelected) || SelectedFile != null));
            ResetCommand = new RelayCommand(async _ => await ReloadSelectedAsync(), _ => SelectedFile != null);
            CancelCommand = new RelayCommand(_ => RevertCurrent());
            OpenFolderCommand = new RelayCommand(_ => OpenCurrentFolder(), _ => Directory.Exists(ResolvedSaveFolder));
            AddCoverCommand = new RelayCommand(_ => PickCover(replaceExisting: false));
            ReplaceCoverCommand = new RelayCommand(_ => PickCover(replaceExisting: true));
            RemoveCoverCommand = new RelayCommand(_ => Current.RemoveCover = true);
            ExtractCoverCommand = new RelayCommand(async _ => await ExtractCoverAsync(), _ => SelectedFile?.HasCover == true);
            CopyCoverCommand = new RelayCommand(_ => CopyCoverToClipboard(), _ => CoverPreviewSource != null);
            PasteCoverCommand = new RelayCommand(_ => PasteCoverFromClipboard(), _ => CanPasteCoverFromClipboard());
            PlayPreviewCommand = new RelayCommand(_ => PlayPreview());
            PausePreviewCommand = new RelayCommand(_ => PausePreview());
            StopPreviewCommand = new RelayCommand(_ => StopPreview());
            RecognizeMetadataCommand = new RelayCommand(async _ => await RecognizeMetadataAsync(), _ => SelectedFile != null && !IsBusy);
            ApplyRecognitionCommand = new RelayCommand(_ => ApplyRecognitionToCurrent(), _ => HasRecognitionSuggestion);
            ApplyRecognitionToSelectedCommand = new RelayCommand(_ => ApplyRecognitionToSelected(), _ => HasRecognitionSuggestion && Files.Any(f => f.IsSelected));

            _customFolder = _storageService.GetOutputsDirectory();
            _outputFileName = "Original_Metadata";
            _renamePreview = _outputFileName;
            CurrentSection = "Technical";
            Current.CoverType = _selectedCoverType;
            RefreshRecognitionCapabilityStatus();
            RefreshFolderAndPreview();

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsBusy)
                {
                    StatusText = Translator.GetString("EngineReadyWork", LanguageService.IsArabic ? "جاهز للعمل" : "Ready");
                    MiniPlayerStatus = Translator.GetString("EngineReady", LanguageService.IsArabic ? "جاهز" : "Ready");
                }
                OnPropertyChanged(nameof(ResolvedSaveFolderFormatted));
            };
        }

        public ObservableCollection<MetadataFileItem> Files { get; }

        public MetadataFileItem? SelectedFile
        {
            get => _selectedFile;
            set
            {
                if (!SetProperty(ref _selectedFile, value)) return;
                _recognitionCts?.Cancel();
                ClearRecognitionSuggestion();
                _ = LoadSelectedAndMaybeRecognizeAsync();
                OnPropertyChanged(nameof(CanShowFileInfo));
            }
        }

        public MetadataEditModel Current
        {
            get => _current;
            set => SetProperty(ref _current, value);
        }

        public string CurrentSection
        {
            get => _currentSection;
            set
            {
                if (!SetProperty(ref _currentSection, value)) return;
                OnPropertyChanged(nameof(IsBasicVisible));
                OnPropertyChanged(nameof(IsAdvancedVisible));
                OnPropertyChanged(nameof(IsCoverVisible));
                OnPropertyChanged(nameof(IsBatchVisible));
                OnPropertyChanged(nameof(IsTechnicalVisible));
                OnPropertyChanged(nameof(IsRenameVisible));
                OnPropertyChanged(nameof(IsRecognitionVisible));
                if (IsRecognitionVisible && SelectedFile != null)
                    _ = RecognizeMetadataAsync();
            }
        }

        public bool IsBasicVisible => string.Equals(CurrentSection, "Basic", StringComparison.OrdinalIgnoreCase);
        public bool IsAdvancedVisible => string.Equals(CurrentSection, "Advanced", StringComparison.OrdinalIgnoreCase);
        public bool IsCoverVisible => string.Equals(CurrentSection, "Cover", StringComparison.OrdinalIgnoreCase);
        public bool IsBatchVisible => string.Equals(CurrentSection, "Batch", StringComparison.OrdinalIgnoreCase);
        public bool IsTechnicalVisible => string.Equals(CurrentSection, "Technical", StringComparison.OrdinalIgnoreCase);
        public bool IsRenameVisible => string.Equals(CurrentSection, "Rename", StringComparison.OrdinalIgnoreCase);
        public bool IsRecognitionVisible => string.Equals(CurrentSection, "Recognition", StringComparison.OrdinalIgnoreCase);
        public bool CanShowFileInfo => SelectedFile != null;

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (SetProperty(ref _isBusy, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        public string SaveFolderMode
        {
            get => _saveFolderMode;
            set
            {
                if (string.Equals(value, "Custom", StringComparison.OrdinalIgnoreCase))
                {
                    var dialog = new OpenFolderDialog
                    {
                        Title = Application.Current.TryFindResource("CommonChooseFolder")?.ToString()
                            ?? "Choose folder"
                    };

                    if (dialog.ShowDialog() != true)
                    {
                        OnPropertyChanged();
                        return;
                    }

                    CustomFolder = dialog.FolderName;
                }

                if (!SetProperty(ref _saveFolderMode, value)) return;
                RefreshFolderAndPreview();
            }
        }

        public string CustomFolder
        {
            get => _customFolder;
            set
            {
                if (!SetProperty(ref _customFolder, value)) return;
                RefreshFolderAndPreview();
            }
        }

        public string OutputFileName
        {
            get => _outputFileName;
            set
            {
                if (!SetProperty(ref _outputFileName, value)) return;
                RefreshFolderAndPreview();
            }
        }

        public string OutputPathDisplay
        {
            get => _outputPathDisplay;
            set => SetProperty(ref _outputPathDisplay, value);
        }

        public string RenameTemplate
        {
            get => _renameTemplate;
            set
            {
                if (!SetProperty(ref _renameTemplate, value)) return;
                RefreshRenamePreview();
            }
        }

        public string RenamePreview
        {
            get => _renamePreview;
            set => SetProperty(ref _renamePreview, value);
        }

        public string SelectedCoverType
        {
            get => _selectedCoverType;
            set
            {
                if (!SetProperty(ref _selectedCoverType, value)) return;
                Current.CoverType = value;
            }
        }

        public string CoverPreviewInfo
        {
            get => _coverPreviewInfo;
            set => SetProperty(ref _coverPreviewInfo, value);
        }

        public ImageSource? CoverPreviewSource
        {
            get => _coverPreviewSource;
            set => SetProperty(ref _coverPreviewSource, value);
        }

        public string MiniPlayerStatus
        {
            get => _miniPlayerStatus;
            set => SetProperty(ref _miniPlayerStatus, value);
        }

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value);
        }

        public bool ApplyToAllSelected
        {
            get => _applyToAllSelected;
            set
            {
                if (SetProperty(ref _applyToAllSelected, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool OpenFolderAfterSave
        {
            get => _openFolderAfterSave;
            set => SetProperty(ref _openFolderAfterSave, value);
        }

        public bool OnlineRecognitionEnabled
        {
            get => _onlineRecognitionEnabled;
            set
            {
                if (!SetProperty(ref _onlineRecognitionEnabled, value)) return;
                RefreshRecognitionCapabilityStatus();
                if (IsRecognitionVisible && SelectedFile != null)
                    _ = RecognizeMetadataAsync();
            }
        }

        public string RecognitionTitle { get => _recognitionTitle; set => SetProperty(ref _recognitionTitle, value); }
        public string RecognitionArtist { get => _recognitionArtist; set => SetProperty(ref _recognitionArtist, value); }
        public string RecognitionAlbum { get => _recognitionAlbum; set => SetProperty(ref _recognitionAlbum, value); }
        public string RecognitionSource { get => _recognitionSource; set => SetProperty(ref _recognitionSource, value); }
        public string RecognitionConfidence { get => _recognitionConfidence; set => SetProperty(ref _recognitionConfidence, value); }
        public string RecognitionStatus { get => _recognitionStatus; set => SetProperty(ref _recognitionStatus, value); }
        public string RecognitionCapabilityStatus { get => _recognitionCapabilityStatus; set => SetProperty(ref _recognitionCapabilityStatus, value); }
        public bool HasRecognitionSuggestion
        {
            get => _hasRecognitionSuggestion;
            set
            {
                if (SetProperty(ref _hasRecognitionSuggestion, value))
                    CommandManager.InvalidateRequerySuggested();
            }
        }

        public string ResolvedSaveFolder => SaveFolderMode switch
        {
            "Source" => SelectedFile != null ? Path.GetDirectoryName(SelectedFile.FilePath) ?? _customFolder : _customFolder,
            "SubFolder" => SelectedFile != null ? Path.Combine(Path.GetDirectoryName(SelectedFile.FilePath) ?? _customFolder, "Metadata") : Path.Combine(_customFolder, "Metadata"),
            "Custom" => string.IsNullOrWhiteSpace(CustomFolder) ? _customFolder : CustomFolder,
            _ => _storageService.GetTaskOutputDirectory("Metadata", SelectedFile?.FilePath)
        };

        public string ResolvedSaveFolderFormatted => PathHelper.FormatDisplayPath(ResolvedSaveFolder);

        public ICommand SelectFilesCommand { get; }
        public ICommand RemoveSelectedCommand { get; }
        public ICommand RemoveAllCommand { get; }
        public ICommand SelectAllCommand { get; }
        public ICommand InvertSelectionCommand { get; }
        public ICommand MoveUpCommand { get; }
        public ICommand MoveDownCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand ResetCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand OpenFolderCommand { get; }
        public ICommand AddCoverCommand { get; }
        public ICommand ReplaceCoverCommand { get; }
        public ICommand RemoveCoverCommand { get; }
        public ICommand ExtractCoverCommand { get; }
        public ICommand CopyCoverCommand { get; }
        public ICommand PasteCoverCommand { get; }
        public ICommand PlayPreviewCommand { get; }
        public ICommand PausePreviewCommand { get; }
        public ICommand StopPreviewCommand { get; }
        public ICommand RecognizeMetadataCommand { get; }
        public ICommand ApplyRecognitionCommand { get; }
        public ICommand ApplyRecognitionToSelectedCommand { get; }

        public async Task LoadFilesAsync(IEnumerable<string> paths)
        {
            foreach (var path in paths.Where(File.Exists))
            {
                if (Files.Any(f => string.Equals(f.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var file = new MetadataFileItem
                {
                    FilePath = path,
                    FileName = Path.GetFileName(path),
                    Extension = Path.GetExtension(path).TrimStart('.').ToUpperInvariant(),
                    IsSelected = true,
                    Status = Translator.GetString("ReadingAudioFile", "Reading...")
                };

                Files.Add(file);
                await PopulateFileAsync(file);
            }

            SelectedFile ??= Files.FirstOrDefault(f => f.IsSelected) ?? Files.FirstOrDefault();
            RefreshFolderAndPreview();
            RefreshRenamePreview();
            OnPropertyChanged(nameof(CanShowFileInfo));
        }

        private void BrowseFiles()
        {
            var dlg = new OpenFileDialog
            {
                Title = Translator.GetString("SelectAudioFilesPrompt", "اختر ملفات الصوت"),
                Multiselect = true,
                Filter = "Audio Files|*.mp3;*.flac;*.wav;*.m4a;*.aac;*.ogg;*.opus;*.wma|All Files|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                _ = LoadFilesAsync(dlg.FileNames);
            }
        }

        private async Task PopulateFileAsync(MetadataFileItem item)
        {
            try
            {
                var record = await _metadataService.ReadAsync(item.FilePath);
                item.Record = record;
                item.Size = record.Size;
                item.Duration = record.Duration;
                item.Codec = record.Codec;
                item.Bitrate = record.Bitrate;
                item.SampleRate = record.SampleRate;
                item.Channels = record.Channels;
                item.Encoder = record.Encoder;
                item.MetadataVersion = record.MetadataVersion;
                item.HasCover = record.HasCover;
                item.HasLyrics = record.HasLyrics;
                item.HasChapters = record.HasChapters;
                item.Status = Translator.GetString("EngineReady", "Ready");

                if (SelectedFile == item)
                {
                    ApplyRecordToEditor(record);
                    await RefreshCoverPreviewAsync(record);
                }
            }
            catch (Exception ex)
            {
                item.Status = Translator.GetString("OperationFailed", "Failed");
                Debug.WriteLine(ex);
            }
        }

        private async Task LoadSelectedAndMaybeRecognizeAsync()
        {
            await LoadSelectedAsync();
            if (IsRecognitionVisible && SelectedFile != null)
                await RecognizeMetadataAsync();
        }

        private async Task LoadSelectedAsync()
        {
            if (SelectedFile?.Record == null)
            {
                if (SelectedFile != null)
                {
                    await PopulateFileAsync(SelectedFile);
                }
                return;
            }

            ApplyRecordToEditor(SelectedFile.Record);
            await RefreshCoverPreviewAsync(SelectedFile.Record);
            RefreshFolderAndPreview();
            RefreshRenamePreview();
            MiniPlayerStatus = Translator.GetString("EngineReady", "Ready");
        }

        private void ApplyRecordToEditor(AudioMetadataRecord record)
        {
            var editable = new MetadataEditModel();
            editable.LoadFrom(record);
            editable.CoverType = SelectedCoverType;
            editable.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MetadataEditModel.CoverType))
                {
                    SelectedCoverType = editable.CoverType;
                    RefreshRenamePreview();
                }
                else if (e.PropertyName == nameof(MetadataEditModel.Title) ||
                         e.PropertyName == nameof(MetadataEditModel.Artist) ||
                         e.PropertyName == nameof(MetadataEditModel.Album) ||
                         e.PropertyName == nameof(MetadataEditModel.TrackNumber))
                {
                    RefreshRenamePreview();
                }
            };

            Current = editable;
            SelectedCoverType = editable.CoverType;
        }

        private async Task RefreshCoverPreviewAsync(AudioMetadataRecord record)
        {
            try
            {
                CoverPreviewSource = null;
                CoverPreviewInfo = string.Empty;

                if (record.HasCover && !string.IsNullOrWhiteSpace(record.CoverPreviewPath) && File.Exists(record.CoverPreviewPath))
                {
                    CoverPreviewSource = await _imageProcessor.LoadImageAsync(record.CoverPreviewPath);
                    CoverPreviewInfo = $"{record.CoverName}\n{record.CoverResolution}\n{record.CoverFormat}\n{record.CoverSize}";
                }
                else
                {
                    CoverPreviewInfo = Translator.GetString("NoEmbeddedCover", "لا يوجد غلاف مضمن");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                CoverPreviewInfo = Translator.GetString("LoadPreviewFailed", "تعذر تحميل المعاينة");
            }
        }

        private void RefreshFolderAndPreview()
        {
            if (SelectedFile == null)
            {
                OutputPathDisplay = string.Empty;
                return;
            }

            var folder = ResolvedSaveFolder;
            Directory.CreateDirectory(folder);
            var baseName = Path.GetFileNameWithoutExtension(SelectedFile.FileName);
            OutputFileName = string.IsNullOrWhiteSpace(OutputFileName) ? $"{baseName}_Metadata" : OutputFileName;
            OutputPathDisplay = Path.Combine(folder, $"{OutputFileName}{Path.GetExtension(SelectedFile.FilePath)}");
            OnPropertyChanged(nameof(ResolvedSaveFolder));
            OnPropertyChanged(nameof(ResolvedSaveFolderFormatted));
            RefreshRenamePreview();
        }

        private void RefreshRenamePreview()
        {
            if (SelectedFile == null)
            {
                RenamePreview = string.Empty;
                return;
            }

            var file = SelectedFile.Record ?? new AudioMetadataRecord { FileName = SelectedFile.FileName };
            var title = string.IsNullOrWhiteSpace(Current.Title) ? Path.GetFileNameWithoutExtension(file.FileName) : Current.Title;
            var artist = string.IsNullOrWhiteSpace(Current.Artist) ? "Unknown Artist" : Current.Artist;
            var album = string.IsNullOrWhiteSpace(Current.Album) ? "Unknown Album" : Current.Album;
            var track = string.IsNullOrWhiteSpace(Current.TrackNumber) ? "1" : Current.TrackNumber;

            var preview = RenameTemplate
                .Replace("{Title}", Sanitize(title))
                .Replace("{Artist}", Sanitize(artist))
                .Replace("{Album}", Sanitize(album))
                .Replace("{Track}", Sanitize(track));

            RenamePreview = string.IsNullOrWhiteSpace(preview) ? $"{Sanitize(Path.GetFileNameWithoutExtension(file.FileName))}_Metadata" : preview;
        }

        private static string Sanitize(string value)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(c, '_');
            }
            return value.Trim();
        }

        private void SelectAll(bool selected)
        {
            foreach (var file in Files)
                file.IsSelected = selected;
        }

        private void InvertSelection()
        {
            foreach (var file in Files)
                file.IsSelected = !file.IsSelected;
        }

        private void MoveSelection(int delta)
        {
            if (SelectedFile == null) return;
            int index = Files.IndexOf(SelectedFile);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= Files.Count) return;
            Files.Move(index, target);
        }

        private void RemoveSelected()
        {
            for (int i = Files.Count - 1; i >= 0; i--)
            {
                if (Files[i].IsSelected)
                {
                    Files.RemoveAt(i);
                }
            }

            SelectedFile = Files.FirstOrDefault();
            RefreshFolderAndPreview();
        }

        private async Task ReloadSelectedAsync()
        {
            if (SelectedFile == null) return;
            await PopulateFileAsync(SelectedFile);
            if (SelectedFile.Record != null)
            {
                ApplyRecordToEditor(SelectedFile.Record);
            }
        }

        private void RevertCurrent()
        {
            _ = ReloadSelectedAsync();
        }

        private async Task RecognizeMetadataAsync()
        {
            var selected = SelectedFile;
            if (selected == null) return;

            _recognitionCts?.Cancel();
            _recognitionCts?.Dispose();
            var cts = new CancellationTokenSource();
            _recognitionCts = cts;

            IsBusy = true;
            RefreshRecognitionCapabilityStatus();
            RecognitionStatus = Translator.GetString("MetaRecognitionAnalyzing", "Analyzing metadata...");
            try
            {
                var record = selected.Record ?? await _metadataService.ReadAsync(selected.FilePath);
                cts.Token.ThrowIfCancellationRequested();
                if (!ReferenceEquals(SelectedFile, selected)) return;

                selected.Record = record;
                var local = _recognitionService.CreateLocalSuggestion(record, selected.FilePath);
                var result = local;

                if (OnlineRecognitionEnabled)
                {
                    RecognitionStatus = Translator.GetString("MetaRecognitionOnlineSearching", "Searching online...");
                    try
                    {
                        var online = await _recognitionService.RecognizeOnlineAsync(selected.FilePath, local, cts.Token);
                        cts.Token.ThrowIfCancellationRequested();
                        if (!ReferenceEquals(SelectedFile, selected)) return;

                        if (online?.HasValues == true)
                        {
                            result = online;
                            RecognitionStatus = online.UsedFingerprint
                                ? Translator.GetString("MetaRecognitionFingerprintMatch", "Fingerprint match found. Review before applying.")
                                : Translator.GetString("MetaRecognitionTextMatch", "MusicBrainz text match found. Review before applying.");
                        }
                        else
                        {
                            RecognitionStatus = Translator.GetString("MetaRecognitionOnlineNoMatch", "No online match; local suggestion shown.");
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                        RecognitionStatus = Translator.GetString("MetaRecognitionOnlineFallback", "Online lookup failed; local suggestion shown.");
                    }
                }

                cts.Token.ThrowIfCancellationRequested();
                if (!ReferenceEquals(SelectedFile, selected)) return;
                SetRecognitionSuggestion(result);
                if (!HasRecognitionSuggestion)
                {
                    RecognitionStatus = Translator.GetString("MetaRecognitionNoSuggestion", "No reliable suggestion found.");
                }
                else if (string.IsNullOrWhiteSpace(RecognitionStatus) ||
                         RecognitionStatus == Translator.GetString("MetaRecognitionAnalyzing", "Analyzing metadata...") ||
                         RecognitionStatus == Translator.GetString("MetaRecognitionOnlineSearching", "Searching online..."))
                {
                    RecognitionStatus = Translator.GetString("MetaRecognitionReady", "Suggestion ready. Review before applying.");
                }
            }
            catch (OperationCanceledException)
            {
                // A newer file/setting selection superseded this recognition request.
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                if (ReferenceEquals(SelectedFile, selected))
                {
                    ClearRecognitionSuggestion();
                    RecognitionStatus = Translator.GetString("MetaRecognitionFailed", "Metadata recognition failed.");
                }
            }
            finally
            {
                if (ReferenceEquals(_recognitionCts, cts))
                {
                    _recognitionCts = null;
                    cts.Dispose();
                    IsBusy = false;
                }
            }
        }

        private void RefreshRecognitionCapabilityStatus()
        {
            var capabilities = _recognitionService.GetCapabilities();
            RecognitionCapabilityStatus = capabilities.FingerprintReady
                ? Translator.GetString("MetaRecognitionFingerprintReady", "Audio fingerprinting is ready: AcoustID + MusicBrainz.")
                : capabilities.HasFpcalc
                    ? Translator.GetString("MetaRecognitionFingerprintMissingKey", "Fingerprint tool is available, but the AcoustID client key is not configured. Online mode will use MusicBrainz text search.")
                    : capabilities.HasClientKey
                        ? Translator.GetString("MetaRecognitionFingerprintMissingTool", "AcoustID key is configured, but fpcalc is missing. Online mode will use MusicBrainz text search.")
                        : Translator.GetString("MetaRecognitionFingerprintUnavailable", "Audio fingerprinting is not configured. Online mode will use MusicBrainz text search.");
        }

        private void SetRecognitionSuggestion(MetadataRecognitionResult result)
        {
            RecognitionTitle = result.Title;
            RecognitionArtist = result.Artist;
            RecognitionAlbum = result.Album;
            RecognitionSource = LocalizeRecognitionSource(result.Source, result.UsedFingerprint);
            RecognitionConfidence = result.ConfidencePercent > 0 ? $"{result.ConfidencePercent}%" : Translator.GetString("NotAvailable", "N/A");
            HasRecognitionSuggestion = result.HasValues;
        }

        private void ClearRecognitionSuggestion()
        {
            RecognitionTitle = string.Empty;
            RecognitionArtist = string.Empty;
            RecognitionAlbum = string.Empty;
            RecognitionSource = string.Empty;
            RecognitionConfidence = string.Empty;
            RecognitionStatus = string.Empty;
            HasRecognitionSuggestion = false;
        }

        private static string LocalizeRecognitionSource(string sourceCode, bool usedFingerprint)
        {
            if (usedFingerprint)
                return Translator.GetString("MetaRecognitionSourceFingerprint", "AcoustID / MusicBrainz fingerprint");

            return sourceCode switch
            {
                "MusicBrainzText" => Translator.GetString("MetaRecognitionSourceMusicBrainz", "MusicBrainz online search"),
                "LocalTagsAndName" => Translator.GetString("MetaRecognitionSourceTagsName", "Embedded tags + file name"),
                "LocalTagsAndFolder" => Translator.GetString("MetaRecognitionSourceTagsFolder", "Embedded tags + folder"),
                "LocalTags" => Translator.GetString("MetaRecognitionSourceTags", "Embedded tags"),
                "LocalNameAndFolder" => Translator.GetString("MetaRecognitionSourceNameFolder", "File name + folder"),
                "LocalName" => Translator.GetString("MetaRecognitionSourceName", "File name"),
                "LocalFolder" => Translator.GetString("MetaRecognitionSourceFolder", "Folder"),
                _ => Translator.GetString("MetaRecognitionSourceLocal", "Local analysis")
            };
        }

        private void ApplyRecognitionToCurrent()
        {
            if (!HasRecognitionSuggestion) return;
            if (!string.IsNullOrWhiteSpace(RecognitionTitle)) Current.Title = RecognitionTitle;
            if (!string.IsNullOrWhiteSpace(RecognitionArtist)) Current.Artist = RecognitionArtist;
            if (!string.IsNullOrWhiteSpace(RecognitionAlbum)) Current.Album = RecognitionAlbum;
            ApplyToAllSelected = false;
            RecognitionStatus = Translator.GetString("MetaRecognitionAppliedCurrent", "Suggestion applied to the current editor. Save to write changes.");
        }

        private void ApplyRecognitionToSelected()
        {
            if (!HasRecognitionSuggestion) return;
            ApplyRecognitionToCurrent();
            ApplyToAllSelected = true;
            RecognitionStatus = string.Format(
                Translator.GetString("MetaRecognitionAppliedSelectedFormat", "Suggestion prepared for {0} selected files. Save to write changes."),
                Files.Count(f => f.IsSelected));
        }

        private async Task SaveAsync()
        {
            var targets = ApplyToAllSelected
                ? Files.Where(f => f.IsSelected).ToArray()
                : SelectedFile != null
                    ? new[] { SelectedFile }
                    : Array.Empty<MetadataFileItem>();

            if (targets.Length == 0)
            {
                MessageBox.Show(Translator.GetString("SelectAtLeastOneFile", "اختر ملفاً واحداً على الأقل."), "Insight Audio Studio", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!string.IsNullOrWhiteSpace(Current.YearValidationMessage))
            {
                MessageBox.Show(Current.YearValidationMessage, "Insight Audio Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            IsBusy = true;
            StatusText = Translator.GetString("SavingMetadata", "جارٍ حفظ البيانات الوصفية...");
            try
            {
                foreach (var file in targets)
                {
                    var sourceRecord = file.Record ?? await _metadataService.ReadAsync(file.FilePath);
                    var edited = Current.ToRecord(sourceRecord);
                    string outputPath = BuildOutputPath(file, edited);
                    string? coverPath = edited.HasCover ? edited.CoverPreviewPath : null;

                    if (Current.RemoveCover)
                    {
                        coverPath = null;
                    }
                    else if (!string.IsNullOrWhiteSpace(Current.CoverPath) && File.Exists(Current.CoverPath))
                    {
                        coverPath = Current.CoverPath;
                    }

                    await _metadataService.SaveAsync(file.FilePath, outputPath, edited, Current.RemoveCover, coverPath);
                    file.Status = Translator.GetString("SavedStatus", "تم الحفظ");
                }

                StatusText = Translator.GetString("MetadataSavedSuccess", "تم حفظ التعديلات بنجاح");
                RefreshFolderAndPreview();

                if (OpenFolderAfterSave)
                {
                    OpenCurrentFolder();
                }
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("MetadataSaveFailed", "فشل الحفظ");
                MessageBox.Show(ex.Message, "Insight Audio Studio", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private string BuildOutputPath(MetadataFileItem file, AudioMetadataRecord edited)
        {
            var folder = ResolvedSaveFolder;
            Directory.CreateDirectory(folder);
            var baseName = string.IsNullOrWhiteSpace(RenamePreview) ? $"{Path.GetFileNameWithoutExtension(file.FileName)}_Metadata" : RenamePreview;
            var ext = Path.GetExtension(file.FilePath);
            var path = Path.Combine(folder, $"{baseName}{ext}");
            int i = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(folder, $"{baseName}_{i}{ext}");
                i++;
            }

            return path;
        }

        private async Task ExtractCoverAsync()
        {
            if (SelectedFile == null) return;
            var dlg = new SaveFileDialog
            {
                Title = "استخراج الغلاف",
                Filter = "PNG|*.png|JPG|*.jpg|WEBP|*.webp",
                FileName = $"{Path.GetFileNameWithoutExtension(SelectedFile.FileName)}_Cover.png"
            };

            if (dlg.ShowDialog() != true)
                return;

            try
            {
                StatusText = "جارٍ استخراج الغلاف...";
                await _metadataService.ExtractCoverAsync(SelectedFile.FilePath, dlg.FileName);
                StatusText = "تم استخراج الغلاف";
                OpenSelectedInExplorer(dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Insight Audio Studio", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PickCover(bool replaceExisting)
        {
            var dlg = new OpenFileDialog
            {
                Title = replaceExisting ? "استبدال الغلاف" : "إضافة غلاف",
                Filter = "Image Files|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.tiff;*.tif|All Files|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                Current.CoverPath = dlg.FileName;
                Current.RemoveCover = false;
                SelectedCoverType = "Front Cover";
                _ = RefreshCoverFromExternalAsync(dlg.FileName);
                StatusText = replaceExisting ? "تم تحديد صورة للاستبدال" : "تم تحديد صورة جديدة";
            }
        }

        private async Task RefreshCoverFromExternalAsync(string path)
        {
            try
            {
                CoverPreviewSource = await _imageProcessor.LoadImageAsync(path);
                CoverPreviewInfo = $"{Path.GetFileName(path)}\n{Path.GetExtension(path).TrimStart('.').ToUpperInvariant()}";
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private void CopyCoverToClipboard()
        {
            if (CoverPreviewSource == null) return;
            Clipboard.SetImage((BitmapSource)CoverPreviewSource);
            MiniPlayerStatus = "تم نسخ الغلاف";
        }

        private static bool CanPasteCoverFromClipboard()
        {
            try
            {
                return Clipboard.ContainsImage();
            }
            catch
            {
                return false;
            }
        }

        private void PasteCoverFromClipboard()
        {
            if (!Clipboard.ContainsImage())
                return;

            var image = Clipboard.GetImage();
            if (image == null)
                return;

            var temp = Path.Combine(_storageService.GetTempDirectory(), $"pasted_cover_{Guid.NewGuid():N}.png");
            try
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = File.Create(temp);
                encoder.Save(stream);
                Current.CoverPath = temp;
                _ = RefreshCoverFromExternalAsync(temp);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private void OpenCurrentFolder()
        {
            var folder = ResolvedSaveFolder;
            if (Directory.Exists(folder))
            {
                ShellHelper.OpenFolder(folder);
            }
        }

        private void OpenSelectedInExplorer(string path)
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
        }

        private void PlayPreview()
        {
            if (SelectedFile == null) return;
            if (string.IsNullOrWhiteSpace(_previewSegmentPath) || !File.Exists(_previewSegmentPath))
            {
                _ = CreatePreviewAsync();
                return;
            }

            MiniPlayerStatus = "تشغيل المعاينة";
        }

        private async Task CreatePreviewAsync()
        {
            if (SelectedFile == null) return;
            try
            {
                var temp = Path.Combine(_storageService.GetTempDirectory(), $"preview_{Guid.NewGuid():N}.wav");
                _previewSegmentPath = await _previewService.CreatePreviewSegmentAsync(SelectedFile.FilePath, temp, 0, 15);
                MiniPlayerStatus = "تم تجهيز المعاينة";
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        private void PausePreview() => MiniPlayerStatus = "إيقاف مؤقت";
        private void StopPreview() => MiniPlayerStatus = "متوقف";
    }
}
