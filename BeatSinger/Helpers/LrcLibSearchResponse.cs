using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
namespace BeatSinger.Helpers;

public class LrcLibSearchResponse
{
    [JsonProperty("id")]
    public int Id { get; set; }

    [JsonProperty("track_name")]
    public string TrackName { get; set; } = null!;

    [JsonProperty("artist_name")]
    public string? ArtistName { get; set; }

    [JsonProperty("album_name")]
    public string? AlbumName { get; set; }

    [JsonProperty("duration")]
    public double Duration { get; set; }

    [JsonProperty("instrumental")]
    public bool instrumental { get; set; }

    [JsonProperty("plainLyrics")]
    public string? PlainLyrics { get; set; }

    [JsonProperty("syncedLyrics")]
    public string? SyncedLyrics { get; set; }
}
