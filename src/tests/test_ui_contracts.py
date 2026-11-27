from pathlib import Path
import re

from lxml import etree


ROOT = Path(__file__).resolve().parents[1]
PRESENTATION = ROOT / "AudioStudio.Presentation"


def read(relative_path: str) -> str:
    return (PRESENTATION / relative_path).read_text(encoding="utf-8-sig")


def resource_values(language_file: str) -> dict[str, str]:
    xaml_namespace = "{http://schemas.microsoft.com/winfx/2006/xaml}"
    tree = etree.parse(str(PRESENTATION / "Resources" / language_file))
    return {
        node.attrib[xaml_namespace + "Key"]: "".join(node.itertext()).strip()
        for node in tree.getroot()
        if xaml_namespace + "Key" in node.attrib
    }


def test_sidebar_reuses_dashboard_tool_icons_and_header_language_picker_is_available():
    xaml = read("MainWindow.xaml")
    assert '<Style x:Key="SidebarNavIconStyle" TargetType="TextBlock">' in xaml
    assert '<Style x:Key="SidebarNavImageStyle" TargetType="Image">' in xaml
    assert xaml.count('Style="{StaticResource SidebarNavIconStyle}"') == 1  # Home only
    assert xaml.count('Style="{StaticResource SidebarNavImageStyle}"') == 9

    tree = etree.parse(str(PRESENTATION / "MainWindow.xaml"))
    ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}
    pickers = tree.xpath(
        ".//wpf:ComboBox[contains(@ToolTip, 'QuickLanguageSelect')]",
        namespaces=ns,
    )
    assert len(pickers) == 1
    picker = pickers[0]
    assert "AvailableLanguages" in picker.attrib["ItemsSource"]
    assert "SelectedLanguage" in picker.attrib["SelectedItem"]
    assert len(tree.xpath(".//wpf:Button[@CommandParameter='Settings']", namespaces=ns)) == 1
    assert len(tree.xpath(".//wpf:Button[@CommandParameter='About']", namespaces=ns)) == 1

    nav_panels = tree.xpath(".//wpf:Grid[@x:Name='SidebarNavigationPanel']", namespaces={**ns, "x": "http://schemas.microsoft.com/winfx/2006/xaml"})
    assert len(nav_panels) == 1
    nav = nav_panels[0]
    nav_rows = nav.xpath("./wpf:Grid.RowDefinitions/wpf:RowDefinition/@Height", namespaces=ns)
    assert nav_rows == ["Auto", "10", "*", "Auto"]

    tool_grids = tree.xpath(".//wpf:Grid[@x:Name='SidebarToolGrid']", namespaces={**ns, "x": "http://schemas.microsoft.com/winfx/2006/xaml"})
    assert len(tool_grids) == 1
    tool_grid = tool_grids[0]
    assert tool_grid.xpath("./wpf:Grid.RowDefinitions/wpf:RowDefinition/@Height", namespaces=ns) == ["*"] * 9
    sidebar_tools = tool_grid.xpath("./wpf:RadioButton", namespaces=ns)
    assert len(sidebar_tools) == 9
    assert all(button.attrib.get("Height") == "40" for button in sidebar_tools)

    # The sidebar and dashboard must use the exact same canonical PNG for every tool.
    dashboard_tree = etree.parse(str(PRESENTATION / "Views" / "HomeDashboardView.xaml"))
    cards = dashboard_tree.xpath(".//controls:ToolCard", namespaces={
        "controls": "clr-namespace:AudioStudio.Presentation.Controls"
    })
    dashboard_icons = {
        card.attrib["CommandParameter"]: card.attrib["Icon"]
        for card in cards
    }
    sidebar_icons = {}
    for button in sidebar_tools:
        images = button.xpath(".//wpf:Image", namespaces=ns)
        assert len(images) == 1
        image = images[0]
        assert image.attrib["Style"] == "{StaticResource SidebarNavImageStyle}"
        sidebar_icons[button.attrib["CommandParameter"]] = image.attrib["Source"]

    assert sidebar_icons == dashboard_icons
    assert tool_grid.xpath(".//wpf:TextBlock[@FontFamily='Segoe MDL2 Assets']", namespaces=ns) == []


def test_settings_language_selector_shows_one_localized_name():
    xaml = read("Views/SettingsView.xaml")
    assert "{DynamicResource SettingsLanguageTitle}" in xaml
    assert "{DynamicResource SettingsLanguageSubtitle}" in xaml
    assert "{DynamicResource LangArabic}" in xaml
    assert "{DynamicResource LangEnglish}" in xaml
    assert 'Text="{Binding Title}"' not in xaml

    view_model = read("ViewModels/SettingsViewModel.cs")
    assert "العربية (Arabic)" not in view_model
    assert "English (الإنجليزية)" not in view_model

    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    assert ar["SettingsLanguageTitle"] == "لغة الواجهة"
    assert ar["SettingsLanguageSubtitle"] == "اختر لغة واجهة البرنامج"
    assert en["SettingsLanguageTitle"] == "Interface Language"
    assert en["SettingsLanguageSubtitle"] == "Choose the application interface language"


def test_metadata_sections_are_equal_two_row_segments_and_labels_are_localized():
    tree = etree.parse(str(PRESENTATION / "Views" / "MetadataManagerView.xaml"))
    ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}
    grids = tree.xpath(
        ".//wpf:UniformGrid[@Columns='3' and @Rows='3']",
        namespaces=ns,
    )
    assert len(grids) == 1
    segments = grids[0].xpath("./wpf:RadioButton", namespaces=ns)
    assert len(segments) == 7
    assert all("DynamicResource Meta" in segment.attrib["Content"] for segment in segments)

    xaml = read("Views/MetadataManagerView.xaml")
    hardcoded_labels = (
        'Text="Extension"', 'Text="Bitrate"', 'Text="Sample Rate"',
        'Text="Channels"', 'Text="Encoder"', 'Text="Metadata"',
        'Text="Cover"', 'Text="Lyrics"', 'Text="Chapters"',
        'Text="Conductor"', 'Text="Grouping"', 'Text="Encoded By"',
        'Text="Language"', 'Text="Album Sort"', 'Text="Artist Sort"',
        'Text="Title Sort"', 'Text="Mood"', 'Text="Search"',
        'Text="Template"', 'Text="File Name"', 'Text="Size"',
        'Text="Duration"', 'Text="Codec"',
        'Content="Front Cover"', 'Content="Back Cover"',
        'Content="Artist"', 'Content="Media"', 'Content="Leaflet"',
        'Content="Band"', 'Content="Composer"', 'Content="Conductor"',
        'Content="Illustration"', 'Content="Other"',
    )
    assert [label for label in hardcoded_labels if label in xaml] == []

    keys = (
        "MetaExtension", "MetaBitrate", "MetaSampleRate", "MetaChannels",
        "MetaEncoder", "MetaMetadataVersion", "MetaCover", "MetaLyrics",
        "MetaChapters", "MetaConductor", "MetaGrouping", "MetaEncodedBy",
        "MetaLanguage", "MetaAlbumSort", "MetaArtistSort", "MetaTitleSort",
        "MetaMood", "MetaSearch", "MetaNameTemplate", "CommonFileLabel",
        "CommonSizeLabel", "CommonDurationLabel", "MetaCodec",
        "MetaCoverFront", "MetaCoverBack", "MetaCoverArtist", "MetaCoverMedia",
        "MetaCoverLeaflet", "MetaCoverBand", "MetaCoverComposer",
        "MetaCoverConductor", "MetaCoverIllustration", "MetaCoverOther",
        "MetaRecognition", "MetaRecognitionLocalTitle", "MetaRecognitionOnlineTitle",
        "MetaRecognitionSource", "MetaRecognitionConfidence", "MetaRecognitionStatus",
    )
    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    assert all(re.search(r"[\u0600-\u06ff]", ar[key]) for key in keys)
    assert all(not re.search(r"[\u0600-\u06ff]", en[key]) for key in keys)
    assert ar["MetaHeader"] == "محرر معلومات الصوت"
    assert en["MetaHeader"] == "Metadata Editor"


def test_metadata_technical_info_has_one_canonical_panel_and_files_fill_available_space():
    tree = etree.parse(str(PRESENTATION / "Views" / "MetadataManagerView.xaml"))
    ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}

    assert tree.xpath(
        ".//wpf:TextBlock[contains(@Text, 'MetaTechFile')]",
        namespaces=ns,
    ) == []
    assert len(tree.xpath(
        ".//wpf:RadioButton[contains(@IsChecked, 'ConverterParameter=Technical')]",
        namespaces=ns,
    )) == 1
    technical_panels = tree.xpath(
        ".//wpf:Border[contains(@Visibility, 'IsTechnicalVisible')]",
        namespaces=ns,
    )
    assert len(technical_panels) == 1
    technical_panel = technical_panels[0]
    preserved_bindings = (
        "SelectedFile.FileName", "SelectedFile.Extension", "SelectedFile.Size",
        "SelectedFile.Duration", "SelectedFile.Codec", "SelectedFile.Bitrate",
        "SelectedFile.SampleRate", "SelectedFile.Channels", "SelectedFile.Encoder",
        "SelectedFile.MetadataVersion", "SelectedFile.HasCover",
        "SelectedFile.HasLyrics", "SelectedFile.HasChapters",
    )
    panel_markup = etree.tostring(technical_panel, encoding="unicode")
    assert [binding for binding in preserved_bindings if binding not in panel_markup] == []

    files_heading = tree.xpath(
        ".//wpf:TextBlock[contains(@Text, 'MetaFiles')]",
        namespaces=ns,
    )[0]
    files_panel = files_heading.xpath(
        "ancestor::wpf:Grid[@Grid.Column='0'][1]",
        namespaces=ns,
    )[0]
    row_heights = files_panel.xpath(
        "./wpf:Grid.RowDefinitions/wpf:RowDefinition/@Height",
        namespaces=ns,
    )
    assert row_heights == ["*", "Auto"]
    file_lists = files_panel.xpath(".//wpf:ListView", namespaces=ns)
    assert len(file_lists) == 1
    assert "Height" not in file_lists[0].attrib
    assert "MinHeight" not in file_lists[0].attrib
    mini_player = files_panel.xpath(
        ".//wpf:TextBlock[contains(@Text, 'MetaMiniPlayer')]/ancestor::wpf:Border[1]",
        namespaces=ns,
    )
    assert len(mini_player) == 1
    assert mini_player[0].attrib["Grid.Row"] == "1"


def test_metadata_file_list_is_checkbox_plus_name_only_and_technical_is_default():
    tree = etree.parse(str(PRESENTATION / "Views" / "MetadataManagerView.xaml"))
    ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}

    file_lists = tree.xpath(".//wpf:ListView[contains(@ItemsSource, 'Files')]", namespaces=ns)
    assert len(file_lists) == 1
    file_list = file_lists[0]
    assert file_list.attrib.get("ScrollViewer.HorizontalScrollBarVisibility") == "Disabled"
    list_item_style = tree.xpath(".//wpf:Style[@TargetType='ListViewItem']", namespaces=ns)[0]
    assert len(list_item_style.xpath("./wpf:Setter[@Property='HorizontalContentAlignment' and @Value='Stretch']", namespaces=ns)) == 1
    assert file_list.xpath(".//wpf:GridViewColumn", namespaces=ns) == []
    assert len(file_list.xpath(".//wpf:CheckBox[contains(@IsChecked, 'IsSelected')]", namespaces=ns)) == 1
    assert len(file_list.xpath(".//wpf:TextBlock[contains(@Text, 'FileName')]", namespaces=ns)) == 1
    markup = etree.tostring(file_list, encoding="unicode")
    for removed_binding in ("Duration", "Size", "Status"):
        assert f"Binding {removed_binding}" not in markup

    vm = read("ViewModels/MetadataManagerViewModel.cs")
    assert 'private string _currentSection = "Technical";' in vm
    assert 'CurrentSection = "Technical";' in vm


def test_metadata_recognition_is_suggestion_only_with_online_opt_in():
    xaml = read("Views/MetadataManagerView.xaml")
    vm = read("ViewModels/MetadataManagerViewModel.cs")
    service = read("Services/MetadataRecognitionService.cs")

    assert "ConverterParameter=Recognition" in xaml
    assert 'IsChecked="{Binding OnlineRecognitionEnabled}"' in xaml
    assert 'Command="{Binding RecognizeMetadataCommand}"' in xaml
    assert 'Command="{Binding ApplyRecognitionCommand}"' in xaml
    assert 'Command="{Binding ApplyRecognitionToSelectedCommand}"' in xaml
    assert "private bool _onlineRecognitionEnabled;" in vm
    assert "ApplyToAllSelected = false;" in vm
    assert "var targets = ApplyToAllSelected" in vm
    assert "foreach (var file in targets)" in vm
    assert "CreateLocalSuggestion" in service
    assert "Path.GetFileNameWithoutExtension" in service
    assert "INSIGHT_ACOUSTID_CLIENT_KEY" in service
    assert 'Path.Combine(_storageService.GetToolsDirectory(), "fpcalc.exe")' in service
    assert "https://api.acoustid.org/v2/lookup" in service
    assert "FormUrlEncodedContent" in service
    assert "Http.PostAsync(url, content, cancellationToken)" in service
    assert "https://musicbrainz.org/ws/2/recording/" in service
    assert "MusicBrainzGate" in service
    assert "TimeSpan.FromSeconds(1)" in service
    assert "process.Kill(entireProcessTree: true)" in service
    assert "TagLib" not in service  # tag reading stays in the existing metadata service
    assert "SaveAsync" not in service  # recognition never writes tags directly

    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    for key in (
        "MetaRecognition", "MetaRecognitionDescription", "MetaRecognitionLocalTitle",
        "MetaRecognitionOnlineTitle", "MetaRecognitionPrivacyNote",
        "MetaRecognitionApplyCurrent", "MetaRecognitionApplySelected",
    ):
        assert re.search(r"[\u0600-\u06ff]", ar[key])
        assert not re.search(r"[\u0600-\u06ff]", en[key])


def test_enhancement_batch_mode_is_automatic_sequential_and_cancel_safe():
    xaml = read("Views/AudioEnhancementView.xaml")
    codebehind = read("Views/AudioEnhancementView.xaml.cs")
    vm = read("ViewModels/AudioEnhancementViewModel.cs")
    service = (ROOT / "AudioStudio.Infrastructure" / "Services" / "AudioEnhancementService.cs").read_text()
    interface = (ROOT / "AudioStudio.Core" / "Interfaces" / "IAudioEnhancementService.cs").read_text()

    assert 'AllowMultipleFiles="True"' in xaml
    assert 'FilesSelected="FileDropZone_FilesSelected"' in xaml
    assert "vm.LoadFiles(files);" in codebehind
    assert "BatchItems = new ObservableCollection<BatchEnhancementItem>();" in vm
    assert "public bool IsBatchMode => BatchItems.Count > 1;" in vm
    assert "foreach (var item in BatchItems)" in vm
    assert "Task.WhenAll" not in vm
    assert "await _enhancementService.EnhanceAudioAsync(" in vm
    assert "MakeUniqueOutputPath" in vm
    assert "_Enhanced.mp3" in vm
    assert "catch (OperationCanceledException)" in vm
    assert "IProgress<int>? progress" in interface
    assert "-progress pipe:1 -nostats" in service
    assert "ebur128=framelog=verbose:peak=true" in service
    assert "Math.Clamp((settings.NoiseReductionPercent / 100.0) * 90.0, 0.01, 90.0)" in service
    assert "adeclick=w=55:o=75:a=2:t=" in service
    assert ":b=2:m=s" in service
    assert service.count("process.Kill(entireProcessTree: true)") >= 2
    assert "catch (OperationCanceledException)" in service
    assert "TryDeletePartialOutput(outputPath);" in service
    assert 'Text="{Binding EnhancementActionText}"' in xaml
    assert "EnhancementBatchQueueTitle" in xaml
    assert "ProgressValue" in xaml
    assert "OutputPath" in xaml
    assert 'Content="Batch"' not in xaml
    assert 'Content="Batch Files"' not in xaml


def test_enhancement_preset_buttons_are_visually_clickable_and_small_height_scrolls():
    tree = etree.parse(str(PRESENTATION / "Views" / "AudioEnhancementView.xaml"))
    ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}
    scrollers = tree.xpath("./wpf:Grid/wpf:ScrollViewer[@VerticalScrollBarVisibility='Auto']", namespaces=ns)
    assert len(scrollers) == 1
    music = tree.xpath(".//wpf:Button[contains(@Command, 'ApplyMusicPresetCommand')]", namespaces=ns)[0]
    voice = tree.xpath(".//wpf:Button[contains(@Command, 'ApplyVoicePresetCommand')]", namespaces=ns)[0]
    assert music.attrib["BorderBrush"] == "#00D9FF"
    assert voice.attrib["BorderBrush"] == "#C565FF"
    assert music.attrib["Background"] != voice.attrib["Background"]
    assert len(music.xpath(".//wpf:TextBlock", namespaces=ns)) >= 2
    assert len(voice.xpath(".//wpf:TextBlock", namespaces=ns)) >= 2


def test_about_button_uses_clean_vector_info_icon():
    tree = etree.parse(str(PRESENTATION / "MainWindow.xaml"))
    ns = {
        "wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation",
        "x": "http://schemas.microsoft.com/winfx/2006/xaml",
    }
    about_buttons = tree.xpath(
        ".//wpf:Button[@CommandParameter='About']",
        namespaces=ns,
    )
    assert len(about_buttons) == 1
    about = about_buttons[0]
    assert about.xpath(".//wpf:TextBlock[@FontFamily='Segoe MDL2 Assets']", namespaces=ns) == []
    vector = about.xpath(".//wpf:Viewbox[@x:Name='AboutVectorIcon']", namespaces=ns)
    assert len(vector) == 1
    assert len(about.xpath(".//wpf:Ellipse", namespaces=ns)) == 1
    rectangles = about.xpath(".//wpf:Rectangle", namespaces=ns)
    assert len(rectangles) == 1
    assert float(rectangles[0].attrib["RadiusX"]) >= 4
    assert float(rectangles[0].attrib["RadiusY"]) >= 4
    assert len(about.xpath(".//wpf:Path", namespaces=ns)) == 1


def test_enhancement_presets_are_localized_and_apply_safe_settings_without_starting():
    xaml = read("Views/AudioEnhancementView.xaml")
    assert xaml.count('Command="{Binding ApplyMusicPresetCommand}"') == 1
    assert xaml.count('Command="{Binding ApplyVoicePresetCommand}"') == 1
    assert "{DynamicResource EnhancementMusicPreset}" in xaml
    assert "{DynamicResource EnhancementVoicePreset}" in xaml

    view_model = read("ViewModels/AudioEnhancementViewModel.cs")
    assert "public ICommand ApplyMusicPresetCommand { get; }" in view_model
    assert "public ICommand ApplyVoicePresetCommand { get; }" in view_model
    assert "ApplyMusicPresetCommand = new RelayCommand(_ => ApplyMusicPreset());" in view_model
    assert "ApplyVoicePresetCommand = new RelayCommand(_ => ApplyVoicePreset());" in view_model

    music = view_model.split("private void ApplyMusicPreset()", 1)[1].split(
        "private void ApplyVoicePreset()", 1
    )[0]
    voice = view_model.split("private void ApplyVoicePreset()", 1)[1].split(
        "private void BrowseFile()", 1
    )[0]
    common = (
        "AutoGain = true;", "NormalizeLoudness = true;", "ApplyLimiter = true;",
        "EnableNoiseReduction = true;", "EnableHumRemoval = false;",
        "EnableDeclick = false;", "ChannelBalance = 0.0;",
    )
    assert all(setting in music for setting in common)
    assert all(setting in voice for setting in common)
    assert "NoiseReductionPercent = 10;" in music
    assert "EnableVocalClarity = false;" in music
    assert "VocalClarityPercent = 5;" in music
    assert "NoiseReductionPercent = 25;" in voice
    assert "EnableVocalClarity = true;" in voice
    assert "VocalClarityPercent = 40;" in voice
    assert "EnhanceAudioAsync" not in music + voice

    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    assert ar["EnhancementMusicPreset"] == "أفضل إعداد للموسيقى"
    assert ar["EnhancementVoicePreset"] == "أفضل إعداد للكلام البشري"
    assert ar["MusicPresetApplied"] == "تم تطبيق إعداد الموسيقى"
    assert ar["VoicePresetApplied"] == "تم تطبيق إعداد الكلام البشري"
    assert en["EnhancementMusicPreset"] == "Best for Music"
    assert en["EnhancementVoicePreset"] == "Best for Speech"
    assert en["MusicPresetApplied"] == "Music preset applied"
    assert en["VoicePresetApplied"] == "Speech preset applied"


def test_remaining_visible_choice_labels_follow_the_selected_language():
    effects = read("Views/AudioEffectsView.xaml")
    for label in (
        "Stereo Wide", "Circular Motion", "Concert Hall", "Studio Room",
        "Vocal Space", "Bass Boost", "Echo", "Reverb",
    ):
        assert f'Content="{label}"' not in effects

    cover = read("Views/CoverArtView.xaml")
    assert 'Content="Original"' not in cover

    keys = (
        "EffectsPresetStereoWide", "EffectsPresetCircular", "EffectsPresetConcertHall",
        "EffectsPresetStudioRoom", "EffectsPresetVocalSpace", "EffectsPresetBassBoost",
        "EffectsPresetEcho", "EffectsPresetReverb", "CoverArtOriginalSize",
    )
    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    assert all(re.search(r"[\u0600-\u06ff]", ar[key]) for key in keys)
    assert all(not re.search(r"[\u0600-\u06ff]", en[key]) for key in keys)


def test_engine_status_chip_is_legible():
    xaml = read("MainWindow.xaml")
    status = xaml.split("<!-- Global Engine Status", 1)[1].split("</Border>", 1)[0]
    assert "ai_chip.png" in status
    assert 'Width="28" Height="28"' in status


def test_buttons_with_labels_do_not_embed_raster_or_shape_icons():
    ns = "{http://schemas.microsoft.com/winfx/2006/xaml/presentation}"
    offenders = []
    for path in sorted((PRESENTATION / "Views").glob("*.xaml")):
        tree = etree.parse(str(path))
        for button in tree.iter(ns + "Button"):
            if list(button.iter(ns + "Image")) or list(button.iter(ns + "Rectangle")):
                command = button.attrib.get("Command") or button.attrib.get("Click") or "unnamed"
                offenders.append(f"{path.name}:{button.sourceline}:{command}")
    assert offenders == []


def test_trimmer_uses_masked_colon_timecodes():
    xaml = read("Views/AudioTrimmerView.xaml")
    for name in ("StartTime", "EndTime"):
        assert f'x:Name="{name}TextBox"' in xaml
        assert f'Text="{{Binding {name}Text, Mode=OneWay}}"' in xaml
    for handler in (
        'PreviewTextInput="Timecode_PreviewTextInput"',
        'PreviewKeyDown="Timecode_PreviewKeyDown"',
        'LostFocus="Timecode_LostFocus"',
        'DataObject.Pasting="Timecode_Pasting"',
    ):
        assert xaml.count(handler) == 2
    assert xaml.count('MaxLength="12"') >= 2
    assert 'Text="{Binding TrimDurationText}"' in xaml


def test_timecode_parser_and_viewmodel_contract():
    helper = read("Helpers/TimecodeFormatter.cs")
    assert 'public const string Zero = "00:00:00:000";' in helper
    assert "input[2] != ':'" in helper
    assert "minutes > 59" in helper
    assert "seconds > 59" in helper
    assert "milliseconds > 999" in helper

    vm = read("ViewModels/AudioTrimmerViewModel.cs")
    assert "public string StartTimeText" in vm
    assert "public string EndTimeText" in vm
    assert "public string TrimDurationText" in vm
    assert "CommitStartTimeText" in vm
    assert "CommitEndTimeText" in vm
    assert "TimeSpan.FromMilliseconds(1)" in vm


def test_ready_badges_do_not_reintroduce_green_emoji_dots():
    for language in ("Lang.ar-SA.xaml", "Lang.en-US.xaml"):
        xaml = read(f"Resources/{language}")
        match = re.search(r'x:Key="StatusReadyBadge">([^<]+)<', xaml)
        assert match
        assert "🟢" not in match.group(1)


def test_all_xaml_files_are_well_formed():
    for path in PRESENTATION.rglob("*.xaml"):
        etree.parse(str(path))


def test_trimmer_supports_multi_segment_extract_remove_and_preview():
    xaml = read("Views/AudioTrimmerView.xaml")
    codebehind = read("Views/AudioTrimmerView.xaml.cs")
    vm = read("ViewModels/AudioTrimmerViewModel.cs")
    interface = (ROOT / "AudioStudio.Core" / "Interfaces" / "IAudioProcessorService.cs").read_text(encoding="utf-8")
    ffmpeg = (ROOT / "AudioStudio.Infrastructure" / "Services" / "FfmpegService.cs").read_text(encoding="utf-8")

    assert "TrimmerExtractSegments" in xaml
    assert "TrimmerRemoveSegments" in xaml
    assert 'ItemsSource="{Binding Segments}"' in xaml
    assert "PreviewPlayer" in xaml and "PlayPreview_Click" in xaml
    assert "SetStartFromPlaybackCommand" in xaml
    assert "SetEndFromPlaybackCommand" in xaml
    assert "ProcessAudioSegmentsAsync" in interface
    assert "ProcessAudioSegmentsAsync" in ffmpeg
    assert "BuildComplementIntervals" in ffmpeg
    assert "Segments" in vm and "SegmentModeIndex" in vm
    assert "UpdatePlaybackPosition" in vm
    assert "PreviewPlayer_MediaEnded" in codebehind

    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    for key in (
        "TrimmerModeTitle", "TrimmerExtractSegments", "TrimmerRemoveSegments",
        "TrimmerSegmentsTitle", "TrimmerAddSegment", "TrimmerClearSegments",
        "TrimmerPlaybackPosition", "TrimmerSetStartFromPlayback",
        "TrimmerSetEndFromPlayback", "TrimmerOverlapWarning",
        "TrimmerInvalidSegments", "TrimmerNoFile", "TrimmerSegmentAdded",
    ):
        assert key in ar and key in en
        assert re.search(r"[\u0600-\u06ff]", ar[key])
        assert not re.search(r"[\u0600-\u06ff]", en[key])


def test_trimmer_preview_is_separate_and_segments_follow_sequential_marking():
    xaml = read("Views/AudioTrimmerView.xaml")
    codebehind = read("Views/AudioTrimmerView.xaml.cs")
    vm = read("ViewModels/AudioTrimmerViewModel.cs")

    assert '<Grid Grid.Row="0" Margin="0,0,0,7" Height="160">' in xaml
    assert '<Border Grid.Row="1"' in xaml
    assert 'x:Name="SeekSlider"' in xaml
    assert 'PreviewMouseLeftButtonUp="SeekSlider_MouseLeftButtonUp"' in xaml
    assert 'x:Name="PreviewPlayer" Grid.Column="1"' in xaml
    assert 'MediaElement x:Name="PreviewPlayer"' not in xaml.split('<Border Grid.Row="1"', 1)[0]
    file_area = xaml.split('<Border Grid.Row="1"', 1)[0]
    assert "PlayPreview_Click" not in file_area
    assert "SetStartFromPlaybackCommand" not in file_area
    assert 'SetEndFromPlaybackCommand = new RelayCommand(_ => SetEndFromPlayback(), _ => CanSetEndFromPlayback())' in vm
    assert "_draftStartSet" in vm and "_draftEndSet" in vm
    assert "TrimmerCommitSegmentFirst" in vm
    assert "_nextSegmentNumber++" in vm
    assert "EditSegmentCommand" in vm
    assert "SeekSlider_MouseLeftButtonDown" in codebehind
    assert "SeekSlider_MouseLeftButtonUp" in codebehind

    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    for key in (
        "TrimmerCurrentSegment", "TrimmerEditingSegment", "TrimmerUpdateSegment",
        "TrimmerEditSegment", "TrimmerStartTimeShort", "TrimmerEndTimeShort",
        "TrimmerDurationShort", "TrimmerStartSetStatus", "TrimmerEndSetStatus",
        "TrimmerNextSegmentStatus", "TrimmerSegmentUpdated",
        "TrimmerEditingSegmentStatus", "TrimmerCommitSegmentFirst",
        "TrimmerCommitEditFirst", "TrimmerSetStartFirst",
    ):
        assert key in ar and key in en


if __name__ == "__main__":
    failures = []
    tests = [(name, value) for name, value in globals().items() if name.startswith("test_") and callable(value)]
    for name, test in tests:
        try:
            test()
            print(f"PASS {name}")
        except Exception as exc:  # small dependency-free contract runner
            failures.append((name, exc))
            print(f"FAIL {name}: {exc}")
    if failures:
        raise SystemExit(1)


def test_followup_patch_uses_one_batch_output_folder_and_opens_it():
    vm = read("ViewModels/AudioEnhancementViewModel.cs")
    assert '"Audio Enhancement",\n                "Batch"' in vm
    assert "ResolveBatchOutputDirectory()" in vm
    assert "sharedBatchDirectory: batchOutputDirectory" in vm
    assert "OpenOutputDirectory(batchOutputDirectory);" in vm
    assert "GetTaskOutputDirectory(\"Audio Enhancement\", inputPath)" in vm  # single-file behavior preserved


def test_followup_patch_fixes_small_height_and_metadata_clipping():
    main = read("MainWindow.xaml")
    assert 'Height="700" Width="1140"' in main
    assert 'MinHeight="640" MinWidth="1020"' in main

    audio = read("Views/AudioEnhancementView.xaml")
    assert 'ItemsSource="{Binding BatchItems}"' in audio
    assert 'MinHeight="140"' in audio
    assert '<Grid Grid.Row="3" Margin="0,2,0,4">' in audio

    meta = read("Views/MetadataManagerView.xaml")
    assert '<UniformGrid Columns="3" Rows="3"' in meta
    assert '<ScrollViewer Grid.Row="1" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"' in meta
    assert 'Text="{Binding RecognitionCapabilityStatus}"' in meta


def test_followup_patch_auto_recognizes_and_reports_fingerprint_capability():
    vm = read("ViewModels/MetadataManagerViewModel.cs")
    service = read("Services/MetadataRecognitionService.cs")
    assert "LoadSelectedAndMaybeRecognizeAsync" in vm
    assert "if (IsRecognitionVisible && SelectedFile != null)" in vm
    assert "RefreshRecognitionCapabilityStatus();" in vm
    assert "RecognitionCapabilityStatus" in vm
    assert "_recognitionCts?.Cancel();" in vm
    assert "ReferenceEquals(_recognitionCts, cts)" in vm
    assert "GetCapabilities()" in service
    assert "FingerprintReady" in service
    assert 'acoustid-client-key.txt' in service
    assert 'Path.Combine(_storageService.GetToolsDirectory(), "Chromaprint", "fpcalc.exe")' in service
    assert "DuplicatePrefixRegex" in service
    assert "QualityParenthesisRegex" in service
    assert "SearchMusicBrainzAsync(cleanTitle, string.Empty" in service


def test_followup_patch_language_resources_are_symmetric():
    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    keys = (
        "MetaRecognitionFingerprintReady",
        "MetaRecognitionFingerprintMissingKey",
        "MetaRecognitionFingerprintMissingTool",
        "MetaRecognitionFingerprintUnavailable",
        "MetaRecognitionFingerprintMatch",
        "MetaRecognitionTextMatch",
    )
    for key in keys:
        assert key in ar and key in en
        assert re.search(r"[\u0600-\u06ff]", ar[key])
        assert not re.search(r"[\u0600-\u06ff]", en[key])


def test_trimmer_playback_refreshes_segment_commands_and_reports_media_failures():
    vm = read("ViewModels/AudioTrimmerViewModel.cs")
    view = read("Views/AudioTrimmerView.xaml")
    codebehind = read("Views/AudioTrimmerView.xaml.cs")

    playback_block = vm.split("public TimeSpan PlaybackPosition", 1)[1].split("public int SegmentModeIndex", 1)[0]
    assert "RaiseSegmentCommandStates();" in playback_block
    assert 'MediaFailed="PreviewPlayer_MediaFailed"' in view
    assert "PreviewPlayer_MediaFailed" in codebehind


def test_trimmer_has_no_outer_initial_scroll_and_time_edits_sync_waveform_immediately():
    view = read("Views/AudioTrimmerView.xaml")
    codebehind = read("Views/AudioTrimmerView.xaml.cs")

    assert '<ScrollViewer Grid.Row="2"' not in view
    assert '<Grid Grid.Row="1" Margin="0,0,0,6">' in view
    assert 'ColumnDefinition Width="0.95*"' in view
    assert '<Border Grid.Row="2" Background="#121620"' in view
    assert 'Grid.Row="2" Grid.RowSpan="2" Background="#121620"' in view
    assert view.count('TextChanged="Timecode_TextChanged"') == 2
    assert "Timecode_TextChanged" in codebehind
    assert "SyncWaveformFromViewModel();" in codebehind


def test_trimmer_workspace_is_wider_and_processing_controls_are_in_left_rail():
    view = read("Views/AudioTrimmerView.xaml")
    workspace = view.split('<!-- Primary file and timing workspace. -->', 1)[1].split('<!-- Compact output and action rail. -->', 1)[0]
    output = view.split('<!-- Compact output and action rail. -->', 1)[1]

    assert 'ColumnDefinition Width="1.35*"' in view
    assert 'ColumnDefinition Width="0.95*"' in view
    assert 'Text="{DynamicResource TrimmerModeTitle}"' not in workspace
    assert 'Text="{DynamicResource TrimmerEffectsTitle}"' not in workspace
    assert 'Text="{DynamicResource TrimmerModeTitle}"' in output
    assert 'Text="{DynamicResource TrimmerEffectsTitle}"' in output


def test_trimmer_seek_slider_updates_position_during_drag_and_on_track_click():
    view = read("Views/AudioTrimmerView.xaml")
    codebehind = read("Views/AudioTrimmerView.xaml.cs")

    assert 'PreviewMouseMove="SeekSlider_MouseMove"' in view
    assert 'ValueChanged="SeekSlider_ValueChanged"' in view
    assert "SeekSlider_MouseMove" in codebehind
    assert "SeekSlider_ValueChanged" in codebehind
    assert "UpdateSeekSliderFromPoint" in codebehind
    assert "vm.SeekTo" in codebehind


def test_unified_output_path_resolver_and_display_formatting():
    resolver = read("../AudioStudio.Core/Interfaces/IOutputPathResolver.cs")
    assert "interface IOutputPathResolver" in resolver
    assert "ResolveOutputDirectory" in resolver
    assert "FormatDisplayPath" in resolver
    assert "GetUniqueFilePath" in resolver

    impl = read("../AudioStudio.Infrastructure/Services/OutputPathResolver.cs")
    assert "class OutputPathResolver : IOutputPathResolver" in impl
    assert "SpecialFolder.MyDocuments" in impl
    assert "Insight Audio Studio" in impl
    assert "SanitizeFileName" in impl

    # Test settings persistence
    settings_model = read("../AudioStudio.Core/Models/AppSettings.cs")
    assert "public bool AutoOpenOutputFolder { get; set; } = true;" in settings_model
    assert "DefaultOutputsDirectory" in settings_model

    settings_vm = read("ViewModels/SettingsViewModel.cs")
    assert "public bool AutoOpenOutputFolder" in settings_vm
    assert "OutputDirectoryDisplay" in settings_vm
    assert "ResetOutputFolderCommand" in settings_vm


def test_theme_contains_dark_selection_and_no_white_borders():
    theme = read("Themes/DarkGlassTheme.xaml")
    assert '<Style TargetType="ListBoxItem">' in theme
    assert '<Style TargetType="ListViewItem">' in theme
    assert 'DarkFocusVisualStyle' in theme
    # Ensure dark cyan tint background #13273D and cyan border #00F2FE
    assert 'Value="#13273D"' in theme
    assert 'Value="#00F2FE"' in theme


def test_all_views_maintain_3_row_output_architecture():
    dashboard = read("Views/DashboardView.xaml")
    assert 'Text="{Binding OutputDirectoryPathFormatted}"' in dashboard
    assert 'Command="{Binding OpenOutputsFolderCommand}"' in dashboard

    merger = read("Views/AudioMergerView.xaml")
    assert 'OutputDirectoryPathFormatted' in merger
    assert 'OpenOutputCommand' in merger

    converter = read("Views/ConverterView.xaml")
    assert 'OutputDirectoryPathFormatted' in converter
    assert 'OpenOutputCommand' in converter

    enhancement = read("Views/AudioEnhancementView.xaml")
    assert 'FinalOutputPathDisplayFormatted' in enhancement
    assert 'OpenOutputFolderCommand' in enhancement

    effects = read("Views/AudioEffectsView.xaml")
    assert 'FinalOutputPathDisplayFormatted' in effects
    assert 'OpenOutputFolderCommand' in effects
    assert '<ScrollViewer Grid.Row="1"' in effects

    meta = read("Views/MetadataManagerView.xaml")
    assert 'ResolvedSaveFolder' in meta
    assert 'OpenFolderAfterSave' in meta
    assert 'OpenFolderCommand' in meta



def test_repair_new_selection_replaces_previous_batch_and_dropzone_stays_in_sync():
    vm = read("ViewModels/AudioRepairViewModel.cs")
    codebehind = read("Views/AudioRepairView.xaml.cs")

    add_block = vm.split("public void AddFiles(string[] paths)", 1)[1].split("private void ClearSelection()", 1)[0]
    assert "InputFiles.Clear();" in add_block
    assert "Distinct(StringComparer.OrdinalIgnoreCase)" in add_block
    assert "supportedExtensions.Contains(Path.GetExtension(path))" in add_block
    assert "FileDropZone.SetFilesDisplay(vm.InputFiles.ToArray());" in codebehind


def test_repair_log_has_empty_state_compact_rows_and_localized_status_badges():
    xaml = read("Views/AudioRepairView.xaml")
    vm = read("ViewModels/AudioRepairViewModel.cs")
    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")

    assert "{DynamicResource RepairLogEmpty}" in xaml
    assert 'Text="{Binding FileName}"' in xaml
    assert 'Text="{Binding StatusLabel}"' in xaml
    assert 'Text="{Binding Format}"' in xaml
    assert 'TextTrimming="CharacterEllipsis"' in xaml
    assert "public bool HasOperationsLog" in vm
    assert 'StatusLabel = Translator.GetString("RepairLogSuccess"' in vm
    assert 'StatusLabel = Translator.GetString("RepairLogFailed"' in vm
    for key in ("RepairLogEmpty", "RepairLogSuccess", "RepairLogFailed", "RepairLogCancelled", "RepairLogSavedMp3"):
        assert key in ar and key in en
        assert re.search(r"[\u0600-\u06ff]", ar[key])
        assert not re.search(r"[\u0600-\u06ff]", en[key])


def test_enhancement_empty_queue_is_visible_before_files_and_batch_rows_have_status_kind():
    xaml = read("Views/AudioEnhancementView.xaml")
    vm = read("ViewModels/AudioEnhancementViewModel.cs")
    item = read("ViewModels/BatchEnhancementItem.cs")

    assert 'Visibility="{Binding ShowQueuePanel, Converter={StaticResource BooleanToVisibilityConverter}}"' in xaml
    assert "{DynamicResource EnhancementQueueEmptyTitle}" in xaml
    assert "{DynamicResource EnhancementQueueEmptyHint}" in xaml
    assert 'Binding="{Binding IsSelectionEmpty}" Value="True"' in xaml
    assert 'Binding="{Binding StatusKind}" Value="Processing"' in xaml
    assert 'Binding="{Binding StatusKind}" Value="Completed"' in xaml
    assert 'Binding="{Binding StatusKind}" Value="Failed"' in xaml
    assert "public bool IsSelectionEmpty => BatchItems.Count == 0;" in vm
    assert "public bool ShowQueuePanel => IsSelectionEmpty || IsBatchMode;" in vm
    assert 'item.StatusKind = "Processing";' in vm
    assert 'item.StatusKind = "Completed";' in vm
    assert 'private string _statusKind = "Waiting";' in item


def test_effects_direction_surface_is_real_canvas_with_drag_and_manual_audio_pan():
    view = read("Views/AudioEffectsView.xaml")
    codebehind = read("Views/AudioEffectsView.xaml.cs")
    vm = read("ViewModels/AudioEffectsViewModel.cs")
    model = read("../AudioStudio.Core/Models/AudioEffectSettings.cs")
    service = read("../AudioStudio.Infrastructure/Services/AudioEffectsService.cs")

    assert '<Canvas x:Name="DirectionCanvas"' in view
    assert 'MouseLeftButtonDown="DirectionCanvas_MouseLeftButtonDown"' in view
    assert 'MouseMove="DirectionCanvas_MouseMove"' in view
    assert 'MouseLeftButtonUp="DirectionCanvas_MouseLeftButtonUp"' in view
    assert 'LostMouseCapture="DirectionCanvas_LostMouseCapture"' in view
    assert 'Content="{DynamicResource EffectsManualDirection}" Tag="Fixed"' in view
    assert "vm.MovementDirection = \"Fixed\";" in codebehind
    assert "UpdateManualDirectionFromPoint" in codebehind
    assert "Canvas.SetLeft(DirectionDot" in codebehind
    assert "ManualPanPercent" in codebehind
    assert "public int ManualPanPercent" in vm
    assert "public bool IsManualDirection" in vm
    assert "public int ManualPanPercent { get; set; } = 0;" in model
    assert 'string sourceChain = "aformat=channel_layouts=stereo";' in service
    assert "[0:a]{sourceChain},asplit=2[drysrc][wetsrc]" in service
    assert "stereotools=balance_out=" in service
    assert ":bmode_out=power" in service


def test_new_ui_patch_localization_keys_match_arabic_and_english():
    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    keys = (
        "RepairLogEmpty", "RepairLogSuccess", "RepairLogFailed", "RepairLogCancelled", "RepairLogSavedMp3",
        "EffectsManualDirection", "EffectsDirectionDragHint", "EffectsManualPan",
        "EnhancementQueueEmptyTitle", "EnhancementQueueEmptyHint",
    )
    for key in keys:
        assert key in ar and key in en
        assert re.search(r"[\u0600-\u06ff]", ar[key])
        assert not re.search(r"[\u0600-\u06ff]", en[key])


def test_home_dashboard_cards_are_taller_with_separate_safe_text_zones():
    tool_tree = etree.parse(str(PRESENTATION / "Controls" / "ToolCard.xaml"))
    ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}
    root = tool_tree.getroot()
    assert root.attrib["Height"] == "154"
    assert root.attrib["MaxWidth"] == "320"
    assert root.attrib["MinWidth"] == "260"

    icon_boxes = tool_tree.xpath(".//wpf:Border[@Width='68' and @Height='68']", namespaces=ns)
    assert len(icon_boxes) == 1

    text_grids = tool_tree.xpath(
        ".//wpf:Grid[wpf:Grid.RowDefinitions/wpf:RowDefinition[@Height='24'] and "
        "wpf:Grid.RowDefinitions/wpf:RowDefinition[@Height='38']]",
        namespaces=ns,
    )
    assert len(text_grids) == 1
    text_grid = text_grids[0]
    rows = text_grid.xpath("./wpf:Grid.RowDefinitions/wpf:RowDefinition/@Height", namespaces=ns)
    assert rows == ["24", "8", "38"]

    title = text_grid.xpath("./wpf:TextBlock[@Grid.Row='0']", namespaces=ns)[0]
    description = text_grid.xpath("./wpf:TextBlock[@Grid.Row='2']", namespaces=ns)[0]
    assert title.attrib["Foreground"] == "#FFFFFF"
    assert title.attrib["TextWrapping"] == "NoWrap"
    assert description.attrib["TextWrapping"] == "Wrap"
    assert description.attrib["TextTrimming"] == "None"
    assert description.attrib["LineHeight"] == "18"
    assert description.attrib["Foreground"] == "#CCD5DF"

    dashboard_tree = etree.parse(str(PRESENTATION / "Views" / "HomeDashboardView.xaml"))
    wpf_ns = {"wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation"}
    row_sets = dashboard_tree.xpath(
        ".//wpf:Grid.RowDefinitions["
        "wpf:RowDefinition[@Height='154'] and wpf:RowDefinition[@Height='54']]",
        namespaces=wpf_ns,
    )
    assert len(row_sets) == 1
    final_rows = row_sets[0].xpath("./wpf:RowDefinition/@Height", namespaces=wpf_ns)
    assert final_rows == ["154", "54", "154", "54", "154"]

    cards = dashboard_tree.xpath(".//controls:ToolCard", namespaces={
        "controls": "clr-namespace:AudioStudio.Presentation.Controls"
    })
    assert len(cards) == 9
    assert all(card.attrib.get("Margin") == "6,0" for card in cards)
    assert sorted({card.attrib.get("Grid.Row") for card in cards}) == ["0", "2", "4"]

    ar = resource_values("Lang.ar-SA.xaml")
    en = resource_values("Lang.en-US.xaml")
    assert ar["CardDesc4"] == "مؤثرات مكانية وتجارب 3D و8D"
    assert en["CardDesc4"] == "Spatial effects and 3D/8D experiences"
    for index in range(1, 10):
        assert len(ar[f"CardDesc{index}"]) <= 42
        assert len(en[f"CardDesc{index}"]) <= 40


def test_sidebar_icons_remain_bright_and_fit_inside_fixed_navigation_rows():
    main = read("MainWindow.xaml")
    theme = read("Themes/DarkGlassTheme.xaml")

    # Dashboard artwork must remain readable in the compact rail instead of being dimmed.
    icon_style_start = main.index('<Style x:Key="SidebarNavImageStyle" TargetType="Image">')
    icon_style_end = main.index('</Style>', icon_style_start) + len('</Style>')
    icon_style = main[icon_style_start:icon_style_end]
    assert '<Setter Property="Width" Value="32"/>' in icon_style
    assert '<Setter Property="Height" Value="32"/>' in icon_style
    assert '<Setter Property="Opacity" Value="0.95"/>' in icon_style
    assert 'DropShadowEffect Color="#00D7E5" BlurRadius="4"' in icon_style

    # 40px nav rows leave a true 32px content box: 40 - (4px top + 4px bottom).
    sidebar_style_start = theme.index('<Style x:Key="SidebarButtonStyle" TargetType="RadioButton">')
    sidebar_style_end = theme.index('</Style>', sidebar_style_start) + len('</Style>')
    sidebar_style = theme[sidebar_style_start:sidebar_style_end]
    assert '<Setter Property="Padding" Value="12,4"/>' in sidebar_style
    assert '<Setter Property="FocusVisualStyle" Value="{x:Null}"/>' in sidebar_style
    assert 'Background" Value="#19202B"' in sidebar_style
    assert 'BorderBrush" Value="#31505C"' in sidebar_style
    assert 'Background" Value="#242938"' in sidebar_style
    assert 'BorderBrush" Value="{StaticResource AccentCyanBrush}"' in sidebar_style



def test_header_separates_app_tools_from_window_controls_and_uses_crisp_vectors():
    tree = etree.parse(str(PRESENTATION / "MainWindow.xaml"))
    ns = {
        "wpf": "http://schemas.microsoft.com/winfx/2006/xaml/presentation",
        "x": "http://schemas.microsoft.com/winfx/2006/xaml",
    }

    app_groups = tree.xpath(".//wpf:StackPanel[@x:Name='HeaderAppTools']", namespaces=ns)
    window_groups = tree.xpath(".//wpf:StackPanel[@x:Name='WindowCaptionControls']", namespaces=ns)
    assert len(app_groups) == 1
    assert len(window_groups) == 1

    app_group = app_groups[0]
    assert len(app_group.xpath(".//wpf:ComboBox[contains(@ToolTip, 'QuickLanguageSelect')]", namespaces=ns)) == 1
    assert len(app_group.xpath(".//wpf:Button[@CommandParameter='Settings']", namespaces=ns)) == 1
    about_buttons = app_group.xpath(".//wpf:Button[@CommandParameter='About']", namespaces=ns)
    assert len(about_buttons) == 1
    about = about_buttons[0]
    assert len(about.xpath(".//wpf:Viewbox[@x:Name='AboutVectorIcon']", namespaces=ns)) == 1
    assert about.xpath(".//wpf:TextBlock[@FontFamily='Segoe MDL2 Assets']", namespaces=ns) == []
    assert len(about.xpath(".//wpf:Ellipse", namespaces=ns)) == 1
    assert len(about.xpath(".//wpf:Rectangle", namespaces=ns)) == 1
    assert len(about.xpath(".//wpf:Path", namespaces=ns)) == 1

    window_group = window_groups[0]
    buttons = window_group.xpath("./wpf:Button", namespaces=ns)
    assert len(buttons) == 3
    assert [b.attrib.get("Click") for b in buttons] == ["Minimize_Click", "Maximize_Click", "Close_Click"]
    assert buttons[0].attrib.get("Style") == "{StaticResource WindowCaptionButtonStyle}"
    assert buttons[1].attrib.get("Style") == "{StaticResource WindowCaptionButtonStyle}"
    assert buttons[2].attrib.get("Style") == "{StaticResource WindowCloseButtonStyle}"
    assert all(len(b.xpath(".//wpf:Path", namespaces=ns)) == 1 for b in buttons)
    assert all((b.text or "").strip() == "" for b in buttons)

    xaml = read("MainWindow.xaml")
    assert '>_</Button>' not in xaml
    assert '>☐</Button>' not in xaml
    assert '>✕</Button>' not in xaml
    assert 'x:Key="WindowCaptionButtonStyle"' in xaml
    assert 'x:Key="WindowCloseButtonStyle"' in xaml
