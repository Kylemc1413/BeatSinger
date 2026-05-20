using BeatSinger.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace BeatSinger.Components;

public class FlyingTextLyricSpawner : ILyricSpawner
{
    FlyingTextSpawner textSpawner;

    public FlyingTextLyricSpawner(FlyingTextSpawner spawner) => textSpawner = spawner ?? throw new ArgumentNullException(nameof(spawner));

    public void SpawnText(string text, float duration) => SpawnText(text, duration, false, null, Plugin.Config.TextSize);

    public void SpawnText(string text, float duration, bool enableShake, Color? color, float fontSize)
    {
        // Little hack to spawn text for a chosen duration in seconds:
        // Save the initial float _duration field to a variable,
        // then set it to the chosen duration, call SpawnText, and restore the
        // previously saved duration.
        float initialDuration = textSpawner._duration;
        bool initialShake = textSpawner._shake;
        Color initialcolor = textSpawner._color;
        float initialSize = textSpawner._fontSize;
        float initialYTarget = textSpawner._targetYPos;
        float initialZTarget = textSpawner._targetZPos;
#if DEBUG
        if (Plugin.Config.VerboseLogging)
        {
            Plugin.Logger?.Info($"Text Settings:");
            Plugin.Logger?.Info($"       Duration: {duration}");
            Plugin.Logger?.Info($"   ShakeEnabled: {(enableShake ? "True" : "False")}");
            Plugin.Logger?.Info($"          Color: {(color?.ToString() ?? "Default")}");
            Plugin.Logger?.Info($"           Size: {fontSize}");
        }
#endif
        if (duration <= 0)
        {
            Plugin.Logger?.Warn($"Text '{text}' has a duration less than 0. Using 1s instead.");
            duration = 1;
        }
        textSpawner._duration = duration;
        textSpawner._shake = enableShake;
        if (color.HasValue)
            textSpawner._color = color.Value;
        if (fontSize > 0)
            textSpawner._fontSize = fontSize;

        textSpawner._targetYPos = Plugin.Config.Position.y;
        textSpawner._targetZPos = Plugin.Config.Position.z;
        textSpawner.SpawnText(Plugin.Config.Position, Quaternion.identity, Quaternion.Inverse(Quaternion.identity), text);

        // Reset values
        textSpawner._targetYPos = initialYTarget;
        textSpawner._targetZPos = initialZTarget;
        textSpawner._duration = initialDuration;
        textSpawner._shake = initialShake;
        textSpawner._color = initialcolor;
        textSpawner._fontSize = initialSize;
    }
}
