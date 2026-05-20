using SongCore;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace BeatSinger;

using BeatmapSaveDataVersion4;
using BeatSinger.Helpers;
using Newtonsoft.Json;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Web;

/// <summary>
///   Provides utilities for asynchronously fetching lyrics.
/// </summary>
public static class LyricsFetcher
{
    public static Lazy<HttpClient> lrcLibClient = new(CreateLrcLibClient);

    public static event EventHandler<BeatmapLevel?> LyricsOnlineFetchStarted;
    public static event EventHandler<LyricsFetchedEventArgs?> LyricsOnlineFetchFinished;
    public static bool FetchInProgress { get; private set; }

    private static HttpClient CreateLrcLibClient()
    {
        var client = new HttpClient()
        {
            BaseAddress = new Uri("https://lrclib.net/api/"),
            Timeout = TimeSpan.FromSeconds(30)
        };
        client.DefaultRequestHeaders.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("application/json"));
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"{Plugin.PluginMetadata.Name} {Plugin.PluginMetadata.HVersion} ({Plugin.PluginMetadata.PluginSourceLink})");
            return client;
    }

    // https://www.itworkman.com/detailed-explanation-of-c-parsing-lrc-lyrics-file/
    private static void PopulateFromLrc(string lrcString, SubtitleContainer container, float offset = 0)
    {
        if (offset != 0)
            container.TimeOffset = offset;

        var subtitles = new List<Subtitle>();
        using (var stringReader = new StringReader(lrcString))
        {
            string line;
            while((line = stringReader.ReadLine()) != null)
            {
                try
                {
                    if (line.StartsWith("[offset:"))
                    {
                        container.TimeOffset = float.Parse(line.Split(':')[1].TrimEnd(']'));
                    }
                    else
                    {
                        Regex textRegex = new Regex(@".*](.*)");
                        Match textMatch = textRegex.Match(line);
                        string subtitle = textMatch.Groups[1].Value;
                        Regex timeRegex = new Regex(@"\[([0-9.:]*)\]", RegexOptions.Compiled);
                        MatchCollection timeMatches = timeRegex.Matches(line);
                        foreach (Match item in timeMatches)
                        {
                            double time = TimeSpan.Parse("00:" + item.Groups[1].Value).TotalSeconds;
                            subtitles.Add(new Subtitle(subtitle, (float)time));
                        }
                    }
                }
                catch
                {
                    continue;
                }
            }
        }

        container.SetSubtitles(subtitles);
    }




    /// <summary>
    ///   Creates a <see cref="SubtitleContainer"/> from an SRT file. Return null if unsuccessful.
    /// </summary>
    /// <param name="reader"></param>
    /// <returns></returns>
    private static void PopulateFromSrt(TextReader reader, List<Subtitle> subtitles)
    {
        // Parse using a simple state machine:
        //   0: Parsing number
        //   1: Parsing start / end time
        //   2: Parsing text
        byte state = 0;
        bool invalid = false;
        float startTime = 0f,
              endTime = 0f;

        StringBuilder text = new StringBuilder();
        string line;
        int lineNumber = 0;
        while ((line = reader.ReadLine()) != null && !invalid)
        {
            lineNumber++;
            switch (state)
            {
                case 0:
                    if (string.IsNullOrWhiteSpace(line))
                        // No number found; continue in same state.
                        continue;

                    if (!int.TryParse(line, out int _))
                    {
                        Plugin.Logger?.Warn($"Line {lineNumber}: {line} is not an integer.");
                        invalid = true;
                        break;
                    }

                    // Number found; continue to next state.
                    state = 1;
                    break;

                case 1:
                    Match m = Regex.Match(line, @"(\d+):(\d+):(\d+,\d+) *--> *(\d+):(\d+):(\d+,\d+)");

                    if (!m.Success)
                    {
                        Plugin.Logger?.Error($"Invalid line in SRT file, line {lineNumber}: '{line}'");
                        invalid = true;
                        break;
                    }
                    startTime = int.Parse(m.Groups[1].Value) * 3600
                              + int.Parse(m.Groups[2].Value) * 60
                              + float.Parse(m.Groups[3].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);

                    endTime = int.Parse(m.Groups[4].Value) * 3600
                            + int.Parse(m.Groups[5].Value) * 60
                            + float.Parse(m.Groups[6].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);

                    // Subtitle start / end found; continue to next state.
                    state = 2;
                    break;

                case 2:
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        // End of text; continue to next state.
                        subtitles.Add(new Subtitle(text.ToString(), startTime, endTime));
                        text.Length = 0;
                        state = 0;
                    }
                    else
                    {
                        // Continuation of text; continue in same state.
                        text.AppendLine(line);
                    }

                    break;

                default:
                    // Shouldn't happen.
                    throw new Exception($"Invalid syntax in SRT file on line {lineNumber}: '{line}'");
            }
        }
        // From https://github.com/y0100100012/BeatSinger/blob/59b49b16b28d30a270d72df3e691d0d923dd2a14/BeatSinger/Helpers/LyricsFetcher.cs#L151
        //Add Last Subtitle if end is reached with text not empty
        if (text.Length != 0)
        {
            subtitles.Add(new Subtitle(text.ToString(), startTime, endTime));
            //             Debug.Log($"{text}   {startTime}   {endTime}");
            text.Length = 0;
            state = 0;
        }
        if (invalid)
        {
            Plugin.Logger?.Warn("Invalid subtiles file found, cancelling load...");
            subtitles.Clear();
        }
    }

    /// <summary>
    ///   Fetches the lyrics of the given song on the local file system and, if they're found,
    ///   populates the given list.
    /// </summary>
    public static bool TryGetLocalLyrics(BeatmapLevel level, out SubtitleContainer container)
    {
        container = SubtitleContainer.Empty;
        if (level == null)
            return false;
        string songDirectory = level.GetCustomLevelPath();
        Plugin.Logger?.Debug($"Song directory: {songDirectory}.");
        if (string.IsNullOrWhiteSpace(songDirectory) || !Directory.Exists(songDirectory))
            return false;

        // Find LRC Lyrics
        string lrcFile = Path.Combine(songDirectory, "lyrics.lrc");
        if (File.Exists(lrcFile))
        {
            Plugin.Logger.Info($"Reading Lyrics file {lrcFile}");
            PopulateFromLrc(File.ReadAllText(lrcFile), container);
            Plugin.Logger.Info($"Count {container.Count}");
            container.Source = lrcFile;
            container.SourceType = LyricSource.File_LRC;
            if (container.Count > 0)
                return true;
        }

        // Find SRT lyrics
        string srtFile = Path.Combine(songDirectory, "lyrics.srt");

        if (File.Exists(srtFile))
        {
            using (FileStream fs = File.OpenRead(srtFile))
            using (StreamReader reader = new StreamReader(fs))
            {
                List<Subtitle> subtitles = new List<Subtitle>();
                PopulateFromSrt(reader, subtitles);
                container.Source = srtFile;
                container.SourceType = LyricSource.File_SRT;
                if (subtitles.Count > 0)
                {
                    container.SetSubtitles(subtitles);
                    return true;
                }
            }
        }
        return false;
    }

    public static async Task FetchOnlineLyrics(BeatmapLevel level, SubtitleContainer container)
    {
        LyricsOnlineFetchStarted.RaiseEventSafe(null, level, nameof(LyricsOnlineFetchStarted));
        Plugin.Logger?.Debug($"Searching for lyrics for {level.songName} by {level.songAuthorName}");
        FetchInProgress = true;
        try
        {
            // Get LrcLib lyrics, First trying to include song subname, then omitting it if no results are found
            var lrcLyrics = await SearchLrcLibForLyricsAsync(level, true);
            if (lrcLyrics == null)
                lrcLyrics = await SearchLrcLibForLyricsAsync(level, false);

            if (lrcLyrics != null)
            {
                float offset = 0;

                var songDurationDifference = lrcLyrics.Duration - level.songDuration;
                if(songDurationDifference < 0 && songDurationDifference > -5)
                {
                    offset = Math.Abs((float)songDurationDifference) * 0.75f;
                    Plugin.Logger.Debug($"Setting Automatic offset of {offset} for online lyrics");
                }
                PopulateFromLrc(lrcLyrics.SyncedLyrics!, container, offset);
            }
            if (container.Subtitles.Length != 0)
            {
                container.Source = "lrcLib";
                container.SourceType = LyricSource.Online_LrcLib;

                string songDir = level.GetCustomLevelPath();
                if (Plugin.Config.SaveFetchedLyrics)
                {
                    if (!string.IsNullOrEmpty(songDir))
                    {

                        string lyricsPath = Path.Combine(songDir, "lyrics.lrc");
                        try
                        {
                            if (!File.Exists(lyricsPath))
                            {
                                File.WriteAllText(lyricsPath, container.ToLrcString());
                                Plugin.Logger?.Debug($"Saved fetched lyrics to '{lyricsPath}'");
                            }
                            else
                                Plugin.Logger?.Warn($"Unable to save lyrics, file already exists: '{lyricsPath}'");
                        }
                        catch (Exception e)
                        {
                            Plugin.Logger?.Error($"Error saving fetched lyrics to '{lyricsPath}': {e.Message}");
                            Plugin.Logger?.Debug(e);
                        }
                    }
                    else
                        Plugin.Logger?.Warn($"Unable save lyrics, song directory couldn't be determined.");
                }
                else
                {
                    Plugin.Logger.Debug($"No Lyrics found online for song {level.songName} {level.songSubName} - {level.songAuthorName}");
                }
            }
        }
        catch(Exception ex)
        {
            Plugin.Logger.Warn(ex);
        }
        finally
        {
            FetchInProgress = false;
            LyricsOnlineFetchFinished.RaiseEventSafe(null, new LyricsFetchedEventArgs(level, container), nameof(LyricsOnlineFetchFinished));
        }
    }

    private static async Task<LrcLibSearchResponse> SearchLrcLibForLyricsAsync(BeatmapLevel level, bool includeSubName)
    {
        var response = await lrcLibClient.Value.GetAsync($"search?track_name={HttpUtility.UrlEncode(level.songName + (includeSubName && !string.IsNullOrWhiteSpace(level.songSubName) ? $" {level.songSubName}" : ""))}&artist_name={HttpUtility.UrlEncode(level.songAuthorName)}");

        LrcLibSearchResponse result = null;

        if (response.IsSuccessStatusCode)
        {
            var responseString = await response.Content.ReadAsStringAsync();
            var results = JsonConvert.DeserializeObject<List<LrcLibSearchResponse>>(responseString);

             result = results.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.SyncedLyrics));
        }

        return result;
    } 
}

public class LyricsFetchedEventArgs
{
    public readonly BeatmapLevel BeatmapLevel;
    public readonly SubtitleContainer Subtitles;
    public LyricsFetchedEventArgs(BeatmapLevel level, SubtitleContainer subtitles)
    {
        BeatmapLevel = level;
        Subtitles = subtitles;
    }
}