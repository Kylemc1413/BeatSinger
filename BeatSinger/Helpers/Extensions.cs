using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BeatSinger.Helpers;

public static class Extensions
{
    public static string GetCustomLevelPath(this BeatmapLevel level)
    {
        return SongCore.Loader.CustomLevelLoader._loadedBeatmapSaveData[level.levelID].customLevelFolderInfo.folderPath;
    }

    public static string ToLrcString(this SubtitleContainer subtitles)
    {
        var stringBuilder = new StringBuilder();
        foreach (var subtitle in subtitles)
        {
            stringBuilder.AppendLine($"[{TimeSpan.FromSeconds(subtitle.Time)}] {subtitle.Text}");
        }
        return stringBuilder.ToString();
    }

    public static void RaiseEventSafe(this EventHandler e, object sender, string eventName)
    {
        EventHandler[] handlers = e?.GetInvocationList().Select(d => (EventHandler)d).ToArray()
            ?? Array.Empty<EventHandler>();
        for (int i = 0; i < handlers.Length; i++)
        {
            try
            {
                handlers[i].Invoke(sender, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                Plugin.Logger?.Error($"Error in {eventName} handlers '{handlers[i]?.Method.Name}': {ex.Message}");
                Plugin.Logger?.Debug(ex);
            }
        }
    }

    public static void RaiseEventSafe<TArgs>(this EventHandler<TArgs> e, object? sender, TArgs args, string eventName)
    {
        EventHandler<TArgs>[] handlers = e?.GetInvocationList().Select(d => (EventHandler<TArgs>)d).ToArray()
            ?? Array.Empty<EventHandler<TArgs>>();
        for (int i = 0; i < handlers.Length; i++)
        {
            try
            {
                handlers[i].Invoke(sender, args);
            }
            catch (Exception ex)
            {
                Plugin.Logger?.Error($"Error in {eventName} handlers '{handlers[i]?.Method.Name}': {ex.Message}");
                Plugin.Logger?.Debug(ex);
            }
        }
    }
}
