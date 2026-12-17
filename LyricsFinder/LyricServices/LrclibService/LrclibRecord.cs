// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using Newtonsoft.Json;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// One record in the answer from LRCLIB, with the fields that LyricsFinder uses.
    /// </summary>
    internal sealed class LrclibRecord
    {

        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("trackName")]
        public string TrackName { get; set; }

        [JsonProperty("artistName")]
        public string ArtistName { get; set; }

        [JsonProperty("albumName")]
        public string AlbumName { get; set; }

        /// <summary>
        /// Gets or sets the duration in seconds.
        /// </summary>
        [JsonProperty("duration")]
        public double? Duration { get; set; }

        /// <summary>
        /// Gets or sets the lyric without time codes; <c>null</c> for an instrumental track.
        /// </summary>
        [JsonProperty("plainLyrics")]
        public string PlainLyrics { get; set; }

    }

}
