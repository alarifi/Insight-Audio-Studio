using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using AudioStudio.Core.Interfaces;
using AudioStudio.Core.Models;
using AudioStudio.Presentation.Helpers;
using AudioStudio.Presentation.Services;

namespace AudioStudio.Presentation.ViewModels
{
    public class AudioTrimmerViewModel : ViewModelBase
    {
        private readonly IAudioProcessorService _audioProcessor;
        private readonly IStorageService _storageService;
        private readonly ISettingsService? _settingsService;

        private string _inputFilePath = string.Empty;
        private string _waveformImagePath = string.Empty;
        
        private TimeSpan _startTime = TimeSpan.Zero;
        private TimeSpan _endTime = TimeSpan.Zero;
        private TimeSpan _totalDuration = TimeSpan.Zero;

        private string _selectedFormat = "Source";
        private int _selectedBitrate = 320;
        private bool _isConverting = false;
        private string _statusText = string.Empty;
        
        private int _outputFolderMode = 0;
        private string _customOutputFolder = string.Empty;

        private bool _fadeIn = false;
        private bool _fadeOut = false;
        private bool _keepMetadata = true;
        private int _segmentModeIndex;
        private TimeSpan _playbackPosition = TimeSpan.Zero;
        private bool _draftStartSet;
        private bool _draftEndSet;
        private int _nextSegmentNumber = 1;
        private AudioSegmentItem? _editingSegment;

        public ObservableCollection<OperationLogItem> OperationsLog { get; } = new ObservableCollection<OperationLogItem>();
        public ObservableCollection<AudioSegmentItem> Segments { get; } = new ObservableCollection<AudioSegmentItem>();

        public AudioTrimmerViewModel(IAudioProcessorService audioProcessor, IStorageService storageService, ISettingsService? settingsService = null)
        {
            _audioProcessor = audioProcessor;
            _storageService = storageService;
            _settingsService = settingsService;
            _statusText = LanguageService.IsArabic ? "جاهز للعمل" : "Ready";

            LanguageService.LanguageChanged += _ =>
            {
                if (!IsConverting)
                {
                    StatusText = Translator.GetString("EngineReadyWork", LanguageService.IsArabic ? "جاهز للعمل" : "Ready");
                }
            };

            TrimCommand = new RelayCommand(async _ => await TrimAsync(), _ => CanProcessSegments());
            OpenOutputCommand = new RelayCommand(_ => OpenFile(OutputDirectoryPath), _ => Directory.Exists(OutputDirectoryPath));
            BrowseCommand = new RelayCommand(_ => BrowseAndSelectFile());
            ClearSelectionCommand = new RelayCommand(_ => ClearSelection(), _ => HasSelectedFile);
            ClearLogCommand = new RelayCommand(_ => OperationsLog.Clear());
            AddSegmentCommand = new RelayCommand(_ => AddSegment(), _ => CanAddSegment());
            RemoveSegmentCommand = new RelayCommand(parameter => RemoveSegment(parameter as AudioSegmentItem), parameter => parameter is AudioSegmentItem);
            ClearSegmentsCommand = new RelayCommand(_ => ClearSegments(), _ => Segments.Count > 0);
            SetStartFromPlaybackCommand = new RelayCommand(_ => SetStartFromPlayback(), _ => HasSelectedFile);
            SetEndFromPlaybackCommand = new RelayCommand(_ => SetEndFromPlayback(), _ => CanSetEndFromPlayback());
            EditSegmentCommand = new RelayCommand(parameter => LoadSegmentForEditing(parameter as AudioSegmentItem), parameter => parameter is AudioSegmentItem);
            
            // Format combo box
            Formats = new ObservableCollection<string> { "Source", "MP3", "WAV", "FLAC", "M4A", "AAC", "OGG", "OPUS" };
        }

        public ObservableCollection<string> Formats { get; }

        public string InputFilePath
        {
            get => _inputFilePath;
            set
            {
                if (SetProperty(ref _inputFilePath, value))
                {
                    NotifyPresentationProperties();
                }
            }
        }

        public string WaveformImagePath
        {
            get => _waveformImagePath;
            set => SetProperty(ref _waveformImagePath, value);
        }

        public TimeSpan StartTime
        {
            get => _startTime;
            set
            {
                TimeSpan maximum = TotalDuration;
                if (EndTime > TimeSpan.Zero)
                    maximum = EndTime - TimeSpan.FromMilliseconds(1);
                if (maximum < TimeSpan.Zero)
                    maximum = TimeSpan.Zero;

                value = Clamp(value, TimeSpan.Zero, maximum);
                if (SetProperty(ref _startTime, value))
                {
                    OnPropertyChanged(nameof(TrimDuration));
                    OnPropertyChanged(nameof(StartTimeText));
                    OnPropertyChanged(nameof(TrimDurationText));
                    RaiseSegmentCommandStates();
                }
            }
        }

        public TimeSpan EndTime
        {
            get => _endTime;
            set
            {
                if (TotalDuration <= TimeSpan.Zero)
                {
                    value = TimeSpan.Zero;
                }
                else
                {
                    TimeSpan minimum = StartTime + TimeSpan.FromMilliseconds(1);
                    if (minimum > TotalDuration)
                        minimum = TotalDuration;
                    value = Clamp(value, minimum, TotalDuration);
                }

                if (SetProperty(ref _endTime, value))
                {
                    OnPropertyChanged(nameof(TrimDuration));
                    OnPropertyChanged(nameof(EndTimeText));
                    OnPropertyChanged(nameof(TrimDurationText));
                    RaiseSegmentCommandStates();
                }
            }
        }

        public TimeSpan TotalDuration
        {
            get => _totalDuration;
            set
            {
                if (value < TimeSpan.Zero)
                    value = TimeSpan.Zero;

                if (SetProperty(ref _totalDuration, value))
                {
                    OnPropertyChanged(nameof(TotalDurationText));
                    OnPropertyChanged(nameof(TotalDurationSeconds));
                    if (_endTime > value)
                        EndTime = value;
                    RaiseSegmentCommandStates();
                }
            }
        }

        public TimeSpan TrimDuration => EndTime - StartTime;
        public string StartTimeText => TimecodeFormatter.Format(StartTime);
        public string EndTimeText => TimecodeFormatter.Format(EndTime);
        public string TrimDurationText => TimecodeFormatter.Format(TrimDuration);

        public string PlaybackPositionText => TimecodeFormatter.Format(PlaybackPosition);
        public string TotalDurationText => TimecodeFormatter.Format(TotalDuration);
        public double PlaybackPositionSeconds => PlaybackPosition.TotalSeconds;
        public double TotalDurationSeconds => TotalDuration.TotalSeconds;

        public TimeSpan PlaybackPosition
        {
            get => _playbackPosition;
            private set
            {
                value = Clamp(value, TimeSpan.Zero, TotalDuration);
                if (SetProperty(ref _playbackPosition, value))
                {
                    OnPropertyChanged(nameof(PlaybackPositionText));
                    OnPropertyChanged(nameof(PlaybackPositionSeconds));
                    // The end-marker and Add Segment commands depend on the
                    // current playback position. Refresh them on every seek/tick.
                    RaiseSegmentCommandStates();
                }
            }
        }

        public int SegmentModeIndex
        {
            get => _segmentModeIndex;
            set
            {
                if (SetProperty(ref _segmentModeIndex, Math.Clamp(value, 0, 1)))
                    RaiseSegmentCommandStates();
            }
        }

        public bool ExtractSegments => SegmentModeIndex == 0;
        public bool HasDraftStart => _draftStartSet;
        public bool HasDraftEnd => _draftEndSet;
        public string CurrentSegmentLabel => string.Format(
            Translator.GetString(_editingSegment == null ? "TrimmerCurrentSegment" : "TrimmerEditingSegment", "تعيين المقطع {0}"),
            _editingSegment?.Number ?? _nextSegmentNumber);
        public string SegmentActionText => Translator.GetString(
            _editingSegment == null ? "TrimmerAddSegment" : "TrimmerUpdateSegment",
            _editingSegment == null ? "إضافة مقطع" : "تحديث المقطع");

        public bool CommitStartTimeText(string text)
        {
            if (!TimecodeFormatter.TryParse(text, out TimeSpan value))
            {
                OnPropertyChanged(nameof(StartTimeText));
                return false;
            }

            StartTime = value;
            _draftStartSet = true;
            _draftEndSet = false;
            OnPropertyChanged(nameof(StartTimeText));
            OnPropertyChanged(nameof(HasDraftStart));
            OnPropertyChanged(nameof(HasDraftEnd));
            RaiseSegmentCommandStates();
            return true;
        }

        public bool CommitEndTimeText(string text)
        {
            if (!TimecodeFormatter.TryParse(text, out TimeSpan value))
            {
                OnPropertyChanged(nameof(EndTimeText));
                return false;
            }

            if (!_draftStartSet || value <= StartTime)
            {
                OnPropertyChanged(nameof(EndTimeText));
                StatusText = Translator.GetString("TrimmerSetStartFirst", "حدد بداية المقطع أولًا ثم النهاية.");
                return false;
            }

            EndTime = value;
            _draftEndSet = EndTime > StartTime;
            OnPropertyChanged(nameof(EndTimeText));
            OnPropertyChanged(nameof(HasDraftEnd));
            RaiseSegmentCommandStates();
            return true;
        }

        private void ClearSelection()
        {
            InputFilePath = string.Empty;
            WaveformImagePath = string.Empty;
            TotalDuration = TimeSpan.Zero;
            StartTime = TimeSpan.Zero;
            EndTime = TimeSpan.Zero;
            PlaybackPosition = TimeSpan.Zero;
            Segments.Clear();
            ResetDraftState();
            _nextSegmentNumber = 1;
            StatusText = Translator.GetString("EngineReady", "Ready");
            OnPropertyChanged(nameof(StartTimeText));
            OnPropertyChanged(nameof(EndTimeText));
            OnPropertyChanged(nameof(TrimDurationText));
            OnPropertyChanged(nameof(PlaybackPositionText));
            OnPropertyChanged(nameof(TotalDurationText));
            OnPropertyChanged(nameof(TotalDurationSeconds));
            OnPropertyChanged(nameof(ExtractSegments));
            ((RelayCommand)ClearSegmentsCommand).RaiseCanExecuteChanged();
        }

        private void NotifyPresentationProperties()
        {
            ((RelayCommand)TrimCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ClearSelectionCommand).RaiseCanExecuteChanged();
            RaiseSegmentCommandStates();
            OnPropertyChanged(nameof(HasSelectedFile));
            OnPropertyChanged(nameof(SelectedFileName));
            OnPropertyChanged(nameof(SelectedFileFormat));
            OnPropertyChanged(nameof(SelectedFileSize));
            OnPropertyChanged(nameof(OutputDirectoryPath));
        }

        public string SelectedFormat
        {
            get => _selectedFormat;
            set => SetProperty(ref _selectedFormat, value);
        }

        public int SelectedBitrate
        {
            get => _selectedBitrate;
            set => SetProperty(ref _selectedBitrate, value);
        }

        public bool IsConverting
        {
            get => _isConverting;
            set { if (SetProperty(ref _isConverting, value)) RaiseSegmentCommandStates(); }
        }

        public string StatusText
        {
            get => _statusText;
            set => SetProperty(ref _statusText, value);
        }

        public int OutputFolderMode
        {
            get => _outputFolderMode;
            set
            {
                if (SetProperty(ref _outputFolderMode, value))
                {
                    if (value == 3)
                    {
                        var dlg = new Microsoft.Win32.OpenFolderDialog
                        {
                            Title = Application.Current.TryFindResource("CommonChooseFolder")?.ToString()
                                ?? "Choose folder"
                        };
                        if (dlg.ShowDialog() == true) _customOutputFolder = dlg.FolderName;
                        else if (string.IsNullOrEmpty(_customOutputFolder)) OutputFolderMode = 0;
                    }
                    OnPropertyChanged(nameof(OutputDirectoryPath));
                }
            }
        }

        public string OutputDirectoryPathFormatted => PathHelper.FormatDisplayPath(OutputDirectoryPath);
        public string OutputDirectoryPath {
            get
            {
                if (OutputFolderMode == 3 && !string.IsNullOrEmpty(_customOutputFolder)) return _customOutputFolder;

                if (HasSelectedFile)
                {
                    string firstFileDir = Path.GetDirectoryName(InputFilePath) ?? string.Empty;
                    if (OutputFolderMode == 1 && !string.IsNullOrEmpty(firstFileDir)) return firstFileDir;
                    if (OutputFolderMode == 2 && !string.IsNullOrEmpty(firstFileDir)) return Path.Combine(firstFileDir, "Trimmed");
                }

                return _storageService.GetTaskOutputDirectory("Audio Trimmer", InputFilePath);
            }
        }

        public bool HasSelectedFile => !string.IsNullOrEmpty(InputFilePath) && File.Exists(InputFilePath);
        public string SelectedFileName => HasSelectedFile ? Path.GetFileName(InputFilePath) : string.Empty;
        public string SelectedFileFormat => HasSelectedFile ? Path.GetExtension(InputFilePath).ToUpperInvariant().TrimStart('.') : string.Empty;
        public string SelectedFileSize => HasSelectedFile ? $"{new FileInfo(InputFilePath).Length / 1024.0 / 1024.0:F1} MB" : string.Empty;

        public bool FadeIn { get => _fadeIn; set => SetProperty(ref _fadeIn, value); }
        public bool FadeOut { get => _fadeOut; set => SetProperty(ref _fadeOut, value); }
        public bool KeepMetadata { get => _keepMetadata; set => SetProperty(ref _keepMetadata, value); }

        public ICommand TrimCommand { get; }
        public ICommand OpenOutputCommand { get; }
        public ICommand BrowseCommand { get; }
        public ICommand ClearSelectionCommand { get; }
        public ICommand ClearLogCommand { get; }
        public ICommand AddSegmentCommand { get; }
        public ICommand RemoveSegmentCommand { get; }
        public ICommand ClearSegmentsCommand { get; }
        public ICommand SetStartFromPlaybackCommand { get; }
        public ICommand SetEndFromPlaybackCommand { get; }
        public ICommand EditSegmentCommand { get; }

        private void BrowseAndSelectFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Translator.GetString("SelectAudioFile", "اختر ملف الصوت"),
                Filter = "Media Files (*.mp3;*.wav;*.flac;*.aac;*.ogg;*.mp4;*.mkv;*.mov)|*.mp3;*.wav;*.flac;*.aac;*.ogg;*.mp4;*.mkv;*.mov|All Files (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                _ = LoadFileAsync(dlg.FileName);
            }
        }

        public async Task LoadFileAsync(string path)
        {
            if (!File.Exists(path)) return;

            InputFilePath = path;
            StatusText = Translator.GetString("ReadingAudioFile", "جارٍ قراءة الملف...");
            
            try
            {
                var info = await _audioProcessor.GetStreamInfoAsync(path);
                TotalDuration = TimeSpan.FromSeconds(info.DurationSeconds);
                StartTime = TimeSpan.Zero;
                EndTime = TotalDuration;
                PlaybackPosition = TimeSpan.Zero;
                Segments.Clear();
                ResetDraftState();
                _nextSegmentNumber = 1;

                // Generate waveform
                string tempDir = Path.Combine(Path.GetTempPath(), "InsightAudioStudio");
                if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);
                
                string wavePath = Path.Combine(tempDir, $"wave_{Guid.NewGuid():N}.png");
                await _audioProcessor.GenerateWaveformAsync(path, wavePath);
                
                WaveformImagePath = wavePath;
                StatusText = Translator.GetString("LogFileReadyTrim", "File ready for trimming");
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("ReadFileFailed", "فشل قراءة الملف");
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                ClearSelection();
            }
        }

        private async Task TrimAsync()
        {
            if (!HasSelectedFile) return;

            IsConverting = true;
            try
            {
                string outDir = OutputDirectoryPath;
                if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

                string baseName = Path.GetFileNameWithoutExtension(InputFilePath);
                string ext = SelectedFormat == "Source" ? Path.GetExtension(InputFilePath).TrimStart('.') : SelectedFormat.ToLowerInvariant();
                
                string outPath = Path.Combine(outDir, $"{baseName}_Trimmed.{ext}");
                int counter = 1;
                while (File.Exists(outPath))
                {
                    outPath = Path.Combine(outDir, $"{baseName}_Trimmed_{counter}.{ext}");
                    counter++;
                }

                StatusText = Translator.GetString("TrimmingAudioFile", "جارٍ قص الملف...");

                if (!TryBuildSegments(out var segments, out string validationError))
                    throw new InvalidOperationException(validationError);

                await _audioProcessor.ProcessAudioSegmentsAsync(
                    InputFilePath,
                    outPath,
                    segments,
                    ExtractSegments,
                    TotalDuration,
                    ext,
                    SelectedBitrate,
                    FadeIn,
                    FadeOut);

                OperationsLog.Insert(0, new OperationLogItem
                {
                    Message = string.Format(Translator.GetString("TrimSuccessLog", "تم قص الملف بنجاح المدة ({0})"), GetOutputDuration(segments).ToString(@"hh\:mm\:ss")),
                    Time = DateTime.Now.ToString("HH:mm:ss"),
                    IsSuccess = true
                });
                StatusText = Translator.GetString("TrimSuccess", "🎉 اكتمل القص بنجاح!");
                OnPropertyChanged(nameof(OutputDirectoryPath));
                if (_settingsService?.Settings.AutoOpenOutputFolder ?? true)
                {
                    OpenFile(outDir);
                }
            }
            catch (Exception ex)
            {
                StatusText = Translator.GetString("TrimFailed", "❌ فشل القص: ") + ex.Message;
                OperationsLog.Insert(0, new OperationLogItem { Message = $"{Translator.GetString("TrimFailed", "❌ فشل القص: ")}{ex.Message}", Time = DateTime.Now.ToString("HH:mm:ss"), IsSuccess = false });
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsConverting = false;
            }
        }

        private void OpenFile(string path)
        {
            try { if (Directory.Exists(path)) Process.Start("explorer.exe", path); } catch { }
        }

        private bool CanAddSegment()
        {
            return !IsConverting && HasSelectedFile && _draftStartSet && _draftEndSet &&
                   EndTime > StartTime && EndTime <= TotalDuration;
        }

        private bool CanProcessSegments()
        {
            return !IsConverting && HasSelectedFile && TryBuildSegments(out _, out _);
        }

        private void AddSegment()
        {
            if (!CanAddSegment())
                return;

            try
            {
                var candidate = new AudioSegment(StartTime, EndTime);
                if (Segments.Any(item => !ReferenceEquals(item, _editingSegment) &&
                                         candidate.Start < item.End && candidate.End > item.Start))
                {
                    StatusText = Translator.GetString("TrimmerOverlapWarning", "لا يمكن تداخل المقاطع المحددة.");
                    return;
                }

                bool wasEditing = _editingSegment != null;
                if (wasEditing)
                {
                    _editingSegment.Start = candidate.Start;
                    _editingSegment.End = candidate.End;
                    StatusText = Translator.GetString("TrimmerSegmentUpdated", "تم تحديث المقطع.");
                }
                else
                {
                    Segments.Add(new AudioSegmentItem(_nextSegmentNumber, candidate.Start, candidate.End));
                    _nextSegmentNumber++;
                    StatusText = string.Format(
                        Translator.GetString("TrimmerNextSegmentStatus", "تم حفظ المقطع. جاهز للمقطع {0}."),
                        _nextSegmentNumber);
                }
                ResetDraftState();
                if (!wasEditing)
                {
                    StartTime = TimeSpan.Zero;
                    EndTime = TotalDuration;
                }
                RaiseSegmentCommandStates();
            }
            catch (ArgumentException)
            {
                StatusText = Translator.GetString("TrimmerInvalidSegments", "تحقق من بداية ونهاية المقطع.");
            }
        }

        private void RemoveSegment(AudioSegmentItem? item)
        {
            if (item == null)
                return;
            Segments.Remove(item);
            if (_editingSegment == item)
                ResetDraftState();
            RaiseSegmentCommandStates();
        }

        private void ClearSegments()
        {
            Segments.Clear();
            ResetDraftState();
            _nextSegmentNumber = 1;
            OnPropertyChanged(nameof(CurrentSegmentLabel));
            RaiseSegmentCommandStates();
        }

        private void SetStartFromPlayback()
        {
            if (PlaybackPosition >= EndTime && TotalDuration > TimeSpan.Zero)
                EndTime = TimeSpan.FromTicks(Math.Min(TotalDuration.Ticks, PlaybackPosition.Ticks + TimeSpan.FromMilliseconds(1).Ticks));
            StartTime = PlaybackPosition;
            _draftStartSet = true;
            _draftEndSet = false;
            OnPropertyChanged(nameof(HasDraftStart));
            OnPropertyChanged(nameof(HasDraftEnd));
            StatusText = Translator.GetString("TrimmerStartSetStatus", "تم تعيين بداية المقطع. حدد النهاية الآن.");
            RaiseSegmentCommandStates();
        }

        private void SetEndFromPlayback()
        {
            if (!CanSetEndFromPlayback())
                return;
            if (PlaybackPosition <= StartTime && PlaybackPosition > TimeSpan.Zero)
                StartTime = TimeSpan.FromTicks(Math.Max(0, PlaybackPosition.Ticks - TimeSpan.FromMilliseconds(1).Ticks));
            EndTime = PlaybackPosition;
            _draftEndSet = EndTime > StartTime;
            OnPropertyChanged(nameof(HasDraftEnd));
            StatusText = _draftEndSet
                ? Translator.GetString("TrimmerEndSetStatus", "تم تعيين نهاية المقطع. يمكنك إضافته الآن.")
                : Translator.GetString("TrimmerInvalidSegments", "يجب أن تكون النهاية بعد البداية.");
            RaiseSegmentCommandStates();
        }

        public void UpdatePlaybackPosition(TimeSpan position)
        {
            PlaybackPosition = position;
        }

        public void SeekTo(TimeSpan position)
        {
            PlaybackPosition = position;
        }

        private bool CanSetEndFromPlayback()
        {
            return !IsConverting && HasSelectedFile && _draftStartSet && PlaybackPosition > StartTime;
        }

        private void LoadSegmentForEditing(AudioSegmentItem? item)
        {
            if (item == null)
                return;

            _editingSegment = item;
            StartTime = item.Start;
            EndTime = item.End;
            _draftStartSet = true;
            _draftEndSet = true;
            OnPropertyChanged(nameof(HasDraftStart));
            OnPropertyChanged(nameof(HasDraftEnd));
            OnPropertyChanged(nameof(CurrentSegmentLabel));
            OnPropertyChanged(nameof(SegmentActionText));
            StatusText = string.Format(
                Translator.GetString("TrimmerEditingSegmentStatus", "تعديل المقطع {0} ثم اضغط تحديث المقطع."),
                item.Number);
            RaiseSegmentCommandStates();
        }

        private void ResetDraftState()
        {
            _editingSegment = null;
            _draftStartSet = false;
            _draftEndSet = false;
            OnPropertyChanged(nameof(HasDraftStart));
            OnPropertyChanged(nameof(HasDraftEnd));
            OnPropertyChanged(nameof(CurrentSegmentLabel));
            OnPropertyChanged(nameof(SegmentActionText));
        }

        private bool TryBuildSegments(out List<AudioSegment> segments, out string error)
        {
            segments = new List<AudioSegment>();
            error = string.Empty;
            if (!HasSelectedFile || TotalDuration <= TimeSpan.Zero)
            {
                error = Translator.GetString("TrimmerNoFile", "اختر ملفًا صوتيًا أولًا.");
                return false;
            }

            if (_editingSegment != null)
            {
                error = Translator.GetString("TrimmerCommitEditFirst", "احفظ تعديل المقطع أولًا.");
                return false;
            }

            if (_draftStartSet || _draftEndSet)
            {
                error = Translator.GetString("TrimmerCommitSegmentFirst", "أكمل المقطع الحالي واضغط إضافة مقطع أولًا.");
                return false;
            }

            try
            {
                if (Segments.Count == 0)
                {
                    if (!_draftStartSet || !_draftEndSet || EndTime <= StartTime || EndTime > TotalDuration)
                    {
                        error = Translator.GetString("TrimmerInvalidSegments", "تحقق من بداية ونهاية المقطع.");
                        return false;
                    }
                    segments.Add(new AudioSegment(StartTime, EndTime));
                    return true;
                }

                var ordered = Segments.OrderBy(item => item.Start).ToList();
                TimeSpan previousEnd = TimeSpan.Zero;
                foreach (var item in ordered)
                {
                    if (item.Start < TimeSpan.Zero || item.End > TotalDuration || item.End <= item.Start)
                    {
                        error = Translator.GetString("TrimmerInvalidSegments", "تحقق من بداية ونهاية المقاطع.");
                        return false;
                    }
                    if (segments.Count > 0 && item.Start < previousEnd)
                    {
                        error = Translator.GetString("TrimmerOverlapWarning", "لا يمكن تداخل المقاطع المحددة.");
                        return false;
                    }
                    segments.Add(new AudioSegment(item.Start, item.End));
                    previousEnd = item.End;
                }
                return true;
            }
            catch (ArgumentException)
            {
                error = Translator.GetString("TrimmerInvalidSegments", "تحقق من بداية ونهاية المقاطع.");
                return false;
            }
        }

        private TimeSpan GetOutputDuration(IReadOnlyList<AudioSegment> selected)
        {
            if (ExtractSegments)
                return selected.Aggregate(TimeSpan.Zero, (sum, item) => sum + item.Duration);

            TimeSpan result = TimeSpan.Zero;
            TimeSpan cursor = TimeSpan.Zero;
            foreach (var item in selected)
            {
                result += item.Start - cursor;
                cursor = item.End;
            }
            return result + (TotalDuration - cursor);
        }

        private void RaiseSegmentCommandStates()
        {
            ((RelayCommand)TrimCommand).RaiseCanExecuteChanged();
            ((RelayCommand)AddSegmentCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ClearSegmentsCommand).RaiseCanExecuteChanged();
            ((RelayCommand)SetStartFromPlaybackCommand).RaiseCanExecuteChanged();
            ((RelayCommand)SetEndFromPlaybackCommand).RaiseCanExecuteChanged();
            ((RelayCommand)EditSegmentCommand).RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(ExtractSegments));
            OnPropertyChanged(nameof(CurrentSegmentLabel));
            OnPropertyChanged(nameof(SegmentActionText));
        }

        private static TimeSpan Clamp(TimeSpan value, TimeSpan minimum, TimeSpan maximum)
        {
            if (maximum < minimum)
                maximum = minimum;
            if (value < minimum)
                return minimum;
            if (value > maximum)
                return maximum;
            return value;
        }
    }
}
