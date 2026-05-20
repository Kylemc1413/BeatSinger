using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.Components.Settings;
using BeatSaberMarkupLanguage.Parser;
using BeatSaberMarkupLanguage.TypeHandlers.Settings;
using BeatSinger.Helpers;
using HMUI;
using IPA.Utilities;
using IPA.Utilities.Async;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BeatSinger.UI;

public class ModifiersUI : NotifiableBase
{
    public static ModifiersUI Instance { get; set; }

    private const string DefaultFetchMessage = "Fetch Online";

    [UIComponent("OffsetSlider")]
    protected SliderSetting _offsetSlider;

    public ModifiersUI()
    {
        Instance = this;
        Plugin.Config.EnabledChanged += OnEnabledChanged;
        Plugin.SelectedLevelChanged += OnSelectedLevelChanged;
        FetchMessage = DefaultFetchMessage;
        FetchEnabled = !LyricsFetcher.FetchInProgress;
        LyricsFetcher.LyricsOnlineFetchStarted += OnOnlineFetchStarted;
        LyricsFetcher.LyricsOnlineFetchFinished += OnOnlineFetchFinished;
    }
    private void NotifyEnabledChanged()
    {
        NotifyPropertyChanged(nameof(Enabled));
        NotifyPropertyChanged(nameof(ConfigEnabled));
        NotifyPropertyChanged(nameof(FetchEnabled));
    }
    private void OnEnabledChanged(object sender, EventArgs _)
    {
        NotifyEnabledChanged();
    }

    private void OnSelectedLevelChanged(object sender, LyricsFetchedEventArgs e)
    {
        Subtitles = e.Subtitles;
        SongName = e.BeatmapLevel.songName;
        FetchMessage = DefaultFetchMessage;
    }

    private void OnOnlineFetchFinished(object sender, LyricsFetchedEventArgs e)
    {
        FetchEnabled = true;
    }

    private void OnOnlineFetchStarted(object sender, BeatmapLevel e)
    {
        FetchEnabled = false;
    }

    private string _songName;
    [UIValue(nameof(SongName))]
    public string SongName
    {
        get { return _songName ?? "N/A"; }
        set
        {
            if (_songName == value) return;
            _songName = value;
            NotifyPropertyChanged();
        }
    }

    [UIValue(nameof(Enabled))]
    public bool Enabled
    {
        get => Plugin.Config.DisplayLyrics;
        set
        {
            Plugin.Config.DisplayLyrics = value;
            NotifyEnabledChanged();
        }
    }
    private float _timeOffset;

    [UIValue(nameof(TimeOffset))]
    public float TimeOffset
    {
        get { return _timeOffset; }
        set
        {
            if (_timeOffset == value) return;
            _timeOffset = value;
            if (Subtitles != null)
                Subtitles.TimeOffset = value;
            NotifyPropertyChanged();
        }
    }

    public float OffsetMax
    {
        get => 15f;
    }

    public float OffsetMin
    {
        get => -15f;
    }

    private float _timeScale;

    [UIValue(nameof(TimeScale))]
    public float TimeScale
    {
        get { return _timeScale; }
        set
        {
            if (_timeScale == value) return;
            _timeScale = value;
            if (Subtitles != null)
                Subtitles.TimeScale = value;
            NotifyPropertyChanged();
        }
    }

    private bool _configEnabled;

    [UIValue(nameof(ConfigEnabled))]
    public bool ConfigEnabled
    {
        get { return _configEnabled && Enabled && (Subtitles?.Count ?? 0) > 0; }
        set
        {
            if (_configEnabled == value) return;
            _configEnabled = value;
            NotifyPropertyChanged();
            NotifyPropertyChanged(nameof(FetchEnabled));
        }
    }
    private bool _fetchEnabled;
    [UIValue(nameof(FetchEnabled))]
    public bool FetchEnabled
    {
        get => _fetchEnabled && !ConfigEnabled && Enabled;
        set
        {
            _fetchEnabled = value;
            NotifyPropertyChanged();
        }
    }

    private string _fetchMessage;
    [UIValue(nameof(FetchMessage))]
    public string FetchMessage
    {
        get => _fetchMessage;
        set
        {
            _fetchMessage = value;
            NotifyPropertyChanged();
        }
    }

    private SubtitleContainer _subtitles;

    public SubtitleContainer Subtitles
    {
        get { return _subtitles; }
        private set
        {
            if (_subtitles != value)
            {
                _subtitles = value;
                if (value != null)
                {
                    _timeOffset = Subtitles.TimeOffset;
                    _timeScale = Subtitles.TimeScale;
                }
                else
                {
                    _timeOffset = 0;
                    _timeScale = 1;
                }
                NotifyPropertyChanged();
                NotifyPropertyChanged(nameof(TimeOffset));
                NotifyPropertyChanged(nameof(TimeScale));
            }
            ConfigEnabled = (value?.Count ?? 0) > 0;

        }
    }

    [UIAction("SaveSettings")]
    public void SaveSettings()
    {
        SubtitleContainer container = Plugin.SelectedLevelSubtitles;
        if (container == null)
            return;
        try
        {
            if (!Plugin.SelectedLevel.hasPrecalculatedData)
            {
                var customLevelPath = Plugin.SelectedLevel.GetCustomLevelPath();
                if (Directory.Exists(customLevelPath))
                {
                    string lyricsPath = Path.Combine(customLevelPath, "lyrics.lrc");
                    File.WriteAllText(lyricsPath, container.ToLrcString());
                    Plugin.Logger?.Info($"Updated lyrics file at '{lyricsPath}'");
                }
            }
        }
        catch (Exception e)
        {
            Plugin.Logger?.Error($"Error saving song lyric settings: {e.Message}");
            Plugin.Logger?.Debug(e);
        }
    }

    [UIAction("Fetch")]
    public async Task FetchSubtitles()
    {
        FetchMessage = DefaultFetchMessage;
        SubtitleContainer container = SubtitleContainer.Empty;

        await LyricsFetcher.FetchOnlineLyrics(Plugin.SelectedLevel, container);

        if (container.Count == 0)
            FetchMessage = "No Lyrics found.";
    }

    [UIAction("PlaySong")]
    public void PlaySong()
    {
        if (LyricPreviewController == null)
        {
            LyricPreviewController = new GameObject("BeatSinger_PreviewPlayer").AddComponent<LyricPreviewController>();
        }
        else if (Plugin.SubtitlesLoaded)
            LyricPreviewController.gameObject.SetActive(!LyricPreviewController.gameObject.activeSelf);
        else
            LyricPreviewController.gameObject.SetActive(false);

        NotifyPropertyChanged(nameof(PlayButtonText));
    }

    [UIValue(nameof(PlayButtonText))]
    public string PlayButtonText => (LyricPreviewController?.gameObject.activeSelf ?? false) ? "Stop" : "Test Song";

    LyricPreviewController LyricPreviewController;

    [UIAction("formatter-percent")]
    public string FloatToPercent(float val) => val.ToString("P");
}
