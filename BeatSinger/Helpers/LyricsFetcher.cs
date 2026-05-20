using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SongCore;
using UnityEngine;
using UnityEngine.Networking;

namespace BeatSinger
{
    using BeatSinger.Helpers;
    using SimpleJSON;
    using System.Threading.Tasks;

    /// <summary>
    ///   Provides utilities for asynchronously fetching lyrics.
    /// </summary>
    public static class LyricsFetcher
    {
        public static event EventHandler<BeatmapLevel> LyricsOnlineFetchStarted;
        public static event EventHandler<LyricsFetchedEventArgs> LyricsOnlineFetchFinished;
        public static bool FetchInProgress { get; private set; }
        private static void PopulateFromJson(string jsonString, List<Subtitle> subtitles)
        {
            JSONNode json = JSON.Parse(jsonString);
            JSONArray subtitlesArray;
            if (json.IsArray)
                subtitlesArray = json.AsArray;
            else
                subtitlesArray = json["subtitles"].AsArray;
            PopulateFromJson(subtitlesArray, subtitles);
        }
        private static void PopulateFromJson(JSONArray jAry, List<Subtitle> subtitles)
        {
            subtitles.Capacity = jAry.Count;

            foreach (JSONNode node in jAry)
            {
                subtitles.Add(new Subtitle(node));
            }
        }

        private static void PopulateFromJson(string jsonString, SubtitleContainer container)
        {
            JSONNode json = JSON.Parse(jsonString);
            JSONArray subtitlesArray;
            float timeScale = 1;
            if (json.IsArray)
                subtitlesArray = json.AsArray;
            else
            {
                container.TimeOffset = json["timeOffset"].AsFloat;
                timeScale = json["timeScale"].AsFloat;
                subtitlesArray = json["subtitles"].AsArray;
                if (timeScale > 0)
                    container.TimeScale = timeScale;
            }
            List<Subtitle> subtitles = new List<Subtitle>(subtitlesArray.Count);
            PopulateFromJson(subtitlesArray, subtitles);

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

            // Find JSON lyrics
            string jsonFile = Path.Combine(songDirectory, "lyrics.json");

            if (File.Exists(jsonFile))
            {
                PopulateFromJson(File.ReadAllText(jsonFile), container);
                container.Source = jsonFile;
                container.SourceType = LyricSource.File_JSON;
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
                List<Subtitle> subtitles = new List<Subtitle>();
                // Get LrcLib lyrics

                if (subtitles.Count != 0)
                {
                    container.Source = "lrcLib";
                    container.SourceType = LyricSource.Online_LrcLib;
                }

                string songDir = level.GetCustomLevelPath();
                container.SetSubtitles(subtitles);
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
                                Plugin.Logger?.Info($"Saved fetched lyrics to '{lyricsPath}'");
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
            }
            finally
            {
                FetchInProgress = false;
                LyricsOnlineFetchFinished.RaiseEventSafe(null, new LyricsFetchedEventArgs(level, container), nameof(LyricsOnlineFetchFinished));
            }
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

    /// <summary>
    /// Status codes that MusixMatch may respond with in the header.
    /// https://developer.musixmatch.com/documentation/status-codes
    /// </summary>
    public enum MusixMatchStatus
    {
        /// <summary>
        /// No status
        /// </summary>
        None = 0,
        /// <summary>
        /// The request was successful.
        /// </summary>
        Success = 200,
        /// <summary>
        /// The request had bad syntax or was inherently impossible to be satisfied.
        /// </summary>
        BadRequest = 400,
        /// <summary>
        /// Authentication failed, probably because of invalid/missing API key.
        /// </summary>
        Unauthorized = 401,
        /// <summary>
        /// The usage limit has been reached, either you exceeded per day requests limits or your balance is insufficient.
        /// </summary>
        UsageLimitReached = 402,
        /// <summary>
        /// You are not authorized to perform this operation.
        /// </summary>
        Forbidden = 403,
        /// <summary>
        /// The requested resource was not found.
        /// </summary>
        NotFound = 404,
        /// <summary>
        /// The requested method was not found.
        /// </summary>
        MethodNotFound = 405,
        /// <summary>
        /// Ops. Something were wrong.
        /// </summary>
        GeneralFailure = 500,
        /// <summary>
        /// Our system is a bit busy at the moment and your request can�t be satisfied.
        /// </summary>
        ServiceUnavailable = 503
    }
}
