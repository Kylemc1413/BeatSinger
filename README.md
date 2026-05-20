Beat Singer
===========

[![Video](Video.gif)](https://youtu.be/95n0W1IpHFs)

Displays song lyrics in-game.

> **Note**: Some songs loaded using [BeatSaver Downloader](https://github.com/andruzzzhka/BeatSaverDownloader) have invalid metadata, and thus won't be recognized.  
> If you want to use them anyway, you'll have to edit their metadata manually so that the song and artist names are valid.

## Installation
* Requires [`SongCore`](https://github.com/Kylemc1413/SongCore), [`BS_Utils`](https://github.com/Kylemc1413/Beat-Saber-Utils), and [`BeatSaberMarkupLanguage`](https://github.com/monkeymanboy/BeatSaberMarkupLanguage), available on [BeatMods](https://beatmods.com/#/mods).
* Drop [`BeatSinger.dll`](https://github.com/71/BeatSinger/releases) into the `Beat Saber/Plugins` directory.

## Usage
- When lyrics for a song can be found, the message "lyrics found" will be shown at the beginning of the level song.
- Lyrics are automatically looked up using [lrcLib](https://lrclib.net); you do not need to add them yourself.

## Ingame Configuration
### Mod Settings Menu
![Mod Settings Menu](modSettings.png)

The Mod Settings Menu allows you to customize how the lyrics are displayed, by adding delaying their start/end, customizing elements of the lyric text such as Style/Position/Color, and modifying whether fetched lyrics are automatically saved to the song folder when loading into a song

### Gameplay Setup Menu
![Gameplay Setup Menu](gameplaySetup.png)

The Gameplay setup menu for the mod allows for fetching and previewing lyrics outside of the song, adjusting the timing of the lyrics, and saving the modified timings to the lyrics file in the song folder

### Custom lyrics
Even though lyrics can be looked up automatically, it can be interesting to have
custom lyrics either for quality, or for offline access.

BeatSinger will thus load lyrics in the following order:
1. File named `lyrics.lrc` in the directory of the song.
2. File named `lyrics.srt` in the directory of the song.
3. Online resolution.
   * Songs fetched from online services will be saved to the song folder as `lyrics.json` if `SaveFetchedLyrics` is enabled in the config file.

#### LRC files must have the following format:
- Offset is optional and will modify the time of each subtitle when loading the file, offset is not used when saying files from in-game
```lrc
[offset:1.05]
[00:18.37] Never gonna give you up.
[00:22.10] Never gonna let you down.
[00:25.18] 
```

#### SRT files must have the following format:
```srt
1
00:00:22,791 --> 00:00:26,229
Never gonna give you up.
Never gonna let you down.

2
00:00:30,023 --> 00:00:32,272
Never gonna run away...
And desert you.

...
```
