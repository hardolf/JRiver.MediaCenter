// Authors: Bent, with Claude Opus 5.5 (Anthropic)

namespace MediaCenter.MCReporting
{

    /// <summary>
    /// One audio file from MediaCenter, reduced to what the report needs. Stored in the database.
    /// </summary>
    internal sealed class TrackInfo
    {

        /// <summary>Gets or sets the MediaCenter file key; the database ID.</summary>
        public int Id { get; set; }

        /// <summary>Gets or sets MediaCenter's <c>Album Artist (auto)</c>.</summary>
        public string AlbumArtist { get; set; } = string.Empty;

        /// <summary>Gets or sets the album.</summary>
        public string Album { get; set; } = string.Empty;

        /// <summary>Gets or sets MediaCenter's <c>Date (year)</c>; empty when the file has no date.</summary>
        public string Year { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the media: the name of the source playlist the file is in, or the value of the source field;
        /// several names joined with <c>" + "</c>; <see cref="AlbumBuilder.None"/> if it has none. Empty when the
        /// Media column is not used.
        /// </summary>
        public string Media { get; set; } = string.Empty;

        /// <summary>Gets or sets a value indicating whether the file is borrowed, by the borrowed playlist or field.</summary>
        public bool Borrowed { get; set; }

        /// <summary>
        /// Gets or sets the folder of the file, MediaCenter's <c>Filename (path)</c>. It keeps two copies of an album
        /// apart when the Media column is not used.
        /// </summary>
        public string Folder { get; set; } = string.Empty;

    }

}
