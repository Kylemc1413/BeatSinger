using IPA;
using IPALogger = IPA.Logging.Logger;
using UnityEngine.SceneManagement;
using BeatSinger.UI;
using BeatSinger.Helpers;
using System;
using System.IO;
using IPA.Loader;
using SongCore.Data;

namespace BeatSinger;

/// <summary>
///   Entry point of the plugin.
/// </summary>
[Plugin(RuntimeOptions.DynamicInit)]
public sealed class Plugin
{
    private static BeatmapLevel _selectedLevel;
    internal static BeatmapLevel SelectedLevel
    {
        get => _selectedLevel;
    }

    internal static IPALogger Logger;
    internal static PluginMetadata PluginMetadata;
    internal static SettingsUI Config;
    private static ModifiersUI _modifierConfig;

    private static SubtitleContainer selectedLevelSubtitles;
    /// <summary>
    /// Do not use an empty container and add subtitles after without raising <see cref="SelectedLevelChanged"/>,
    /// <see cref="ModifiersUI"/> will not update it's enabled state properly.
    /// </summary>
    internal static SubtitleContainer SelectedLevelSubtitles { get => selectedLevelSubtitles; }
    internal static bool SubtitlesLoaded => (selectedLevelSubtitles?.Count ?? 0) > 0;

    internal static event EventHandler<LyricsFetchedEventArgs> SelectedLevelChanged;

    [Init]
    public Plugin(IPALogger ipaLogger, PluginMetadata pluginMetadata)
    {
        Logger = ipaLogger;
        PluginMetadata = pluginMetadata;
    }

    [OnEnable]
    public void OnEnabled()
    {
        SubscribeEvents();
        SongCore.Collections.RegisterCapability("BeatSinger");
    }

    private void BSEvents_earlyMenuSceneLoadedFresh(ScenesTransitionSetupDataSO obj)
    {
        Config = new SettingsUI();
        Config.Load();
        BeatSaberMarkupLanguage.Settings.BSMLSettings.Instance.AddSettingsMenu(PluginMetadata.Name, "BeatSinger.UI.SettingsView.bsml", Config);

        _modifierConfig = new ModifiersUI();
        BeatSaberMarkupLanguage.GameplaySetup.GameplaySetup.Instance.AddTab(PluginMetadata.Name, "BeatSinger.UI.ModifiersView.bsml", _modifierConfig);
    }

    [OnDisable]
    public void OnDisabled()
    {
        UnsubscribeEvents();
        SongCore.Collections.DeregisterCapability("BeatSinger");
    }

    [OnExit]
    public void OnApplicationQuit()
    {
        Config.Save();
    }

    public static SubtitleContainer GetSubtitlesForLevel(BeatmapLevel customLevel)
    {
        if (customLevel == null)
            return null;
        try
        {
            if (LyricsFetcher.TryGetLocalLyrics(customLevel, out SubtitleContainer subtitles))
            {
                return subtitles;
            }
        }
        catch (Exception e)
        {
            Logger?.Error($"Error loading local lyrics for '{customLevel?.songName}': {e.Message}");
            Logger?.Debug(e);
        }
        return null;
    }

    private void SubscribeEvents()
    {
        UnsubscribeEvents();
        BS_Utils.Utilities.BSEvents.earlyMenuSceneLoadedFresh += BSEvents_earlyMenuSceneLoadedFresh;
        BS_Utils.Utilities.BSEvents.gameSceneActive += OnGameSceneActive;
        BS_Utils.Utilities.BSEvents.levelSelected += OnLevelSelected;
        BS_Utils.Utilities.BSEvents.menuSceneActive += OnMenuSceneActive;
        LyricsFetcher.LyricsOnlineFetchFinished += OnLyricsFetched;
    }

    private void UnsubscribeEvents()
    {
        BS_Utils.Utilities.BSEvents.earlyMenuSceneLoadedFresh -= BSEvents_earlyMenuSceneLoadedFresh;
        BS_Utils.Utilities.BSEvents.gameSceneActive -= OnGameSceneActive;
        BS_Utils.Utilities.BSEvents.levelSelected -= OnLevelSelected;
        BS_Utils.Utilities.BSEvents.menuSceneActive -= OnMenuSceneActive;
        LyricsFetcher.LyricsOnlineFetchFinished -= OnLyricsFetched;
    }

    private void OnLyricsFetched(object sender, LyricsFetchedEventArgs e)
    {
        if (SelectedLevel == e.BeatmapLevel)
        {
            selectedLevelSubtitles = e.Subtitles;
            SelectedLevelChanged.RaiseEventSafe(this, new LyricsFetchedEventArgs(e.BeatmapLevel, e.Subtitles), nameof(SelectedLevelChanged));
        }
    }

    private void OnMenuSceneActive()
    {
        if (SelectedLevelSubtitles == null && SelectedLevel != null && !SelectedLevel.hasPrecalculatedData)
        {
            SubtitleContainer subtitles = GetSubtitlesForLevel(SelectedLevel);
            selectedLevelSubtitles = subtitles;
            if (subtitles != null)
            {
                string fileName = subtitles.Source;
                if (!string.IsNullOrWhiteSpace(fileName) && fileName.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                    fileName = Path.GetFileName(fileName);
                Logger?.Info($"Local subtitles loaded for '{SelectedLevel.songName}' from {fileName}");
            }
            SelectedLevelChanged.RaiseEventSafe(this, new LyricsFetchedEventArgs(SelectedLevel, subtitles), nameof(SelectedLevelChanged));
        }
    }

    private void OnLevelSelected(LevelCollectionViewController _, BeatmapLevel level)
    {
        if (Config.VerboseLogging)
            Plugin.Logger?.Debug($"Level selected: {level?.songName}");
        _selectedLevel = level;
        selectedLevelSubtitles = null;
        if (_selectedLevel is not null && !_selectedLevel.hasPrecalculatedData)
        {
            SubtitleContainer subtitles = GetSubtitlesForLevel(_selectedLevel);
            selectedLevelSubtitles = subtitles;
            if (subtitles != null)
            {
                string fileName = subtitles.Source;
                if (!string.IsNullOrWhiteSpace(fileName) && fileName.IndexOfAny(Path.GetInvalidPathChars()) < 0)
                    fileName = Path.GetFileName(fileName);
                Logger?.Info($"Local subtitles loaded for '{_selectedLevel.songName}' from {fileName}");
            }
            else
            {
                if (Config.VerboseLogging)
                    Logger?.Info($"No local subtitles for '{_selectedLevel.songName}'");
            }
        }
        else
        {
            if (Config.VerboseLogging)
                Logger?.Info($"'{level.songName}' is not a custom level.");
        }

        SelectedLevelChanged.RaiseEventSafe(this, new LyricsFetchedEventArgs(_selectedLevel, selectedLevelSubtitles), nameof(SelectedLevelChanged));
    }

    private void OnGameSceneActive()
    {
        Scene gameScene = SceneManager.GetActiveScene();
        GameLyricsComponent lyricsComponent = gameScene.GetRootGameObjects()[0].AddComponent<GameLyricsComponent>();
    }
}
