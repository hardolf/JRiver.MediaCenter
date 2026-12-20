// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// What one price site knows about one album: where it is on the site and which releases are priced.
    /// </summary>
    /// <remarks>
    /// Kept permanently, so an album is looked up on the site only once. For Discogs, master and release IDs are CC0
    /// data that may be stored freely.
    /// </remarks>
    internal sealed class PriceMatch
    {

        /// <summary>Gets or sets the ID: <see cref="Site"/> and <see cref="AlbumKey"/>, see <see cref="CreateId"/>.</summary>
        public string Id { get; set; }

        /// <summary>Gets or sets the site, such as <c>Discogs</c>.</summary>
        public string Site { get; set; }

        /// <summary>Gets or sets the album, see <see cref="AlbumRow.PriceKey"/>.</summary>
        public string AlbumKey { get; set; }

        /// <summary>Gets or sets the site's format searched for, such as <c>Vinyl/LP</c>; empty for any.</summary>
        public string Format { get; set; }

        /// <summary>
        /// Gets or sets the settings the releases were picked by, such as <c>US,Denmark,UK|1965-1982|3</c>. When the
        /// settings change, the releases are picked again, without a new search.
        /// </summary>
        public string Selection { get; set; }

        /// <summary>
        /// Gets or sets how the releases were picked when not as the settings ask, such as
        /// <c>no release from 1965-1982, used others</c>; empty if as asked.
        /// </summary>
        public string Note { get; set; }

        /// <summary>Gets or sets the Discogs master ID; <c>null</c> if none was found, or the album is a release without a master.</summary>
        public int? MasterId { get; set; }

        /// <summary>Gets or sets the releases priced; empty if none.</summary>
        public List<int> ReleaseIds { get; set; } = new List<int>();

        /// <summary>
        /// Gets or sets each priced release's short description, such as <c>US 1973</c>, in the order of
        /// <see cref="ReleaseIds"/>; empty, or an empty text, where unknown.
        /// </summary>
        public List<string> ReleaseLabels { get; set; } = new List<string>();

        /// <summary>Gets or sets how many sales the prices are worked out from, on a site that prices by sales such as
        /// Tradera; <c>null</c> on the others.</summary>
        public int? SoldCount { get; set; }

        /// <summary>Gets or sets the address of the album on the site, opened from a price cell; empty if none.</summary>
        public string Url { get; set; }

        /// <summary>
        /// Gets or sets why the album has no price, such as <c>no match</c>; empty if it has one. An album that the site
        /// has no prices for by its nature starts with <see cref="NotPricedPrefix"/>; that is no issue to the user.
        /// </summary>
        public string Issue { get; set; }

        /// <summary>Gets or sets when the album was last looked up or priced, UTC.</summary>
        public DateTime CheckedUtc { get; set; }


        /// <summary>
        /// Creates the ID of a match.
        /// </summary>
        /// <param name="site">The site.</param>
        /// <param name="albumKey">The album key.</param>
        /// <returns>The ID.</returns>
        public static string CreateId(string site, string albumKey) => site + AlbumRow.KeySeparator + albumKey;


        /// <summary>The start of <see cref="Issue"/> for an album the site does not price by its nature, such as a download.</summary>
        public const string NotPricedPrefix = "not priced: ";

        /// <summary>The <see cref="Issue"/> of an album the user has excluded in the settings.</summary>
        public const string Excluded = NotPricedPrefix + "excluded in MCReporting.ini";


        /// <summary>
        /// Tells whether an issue says that the site does not price such an album, so nothing is wrong with it.
        /// </summary>
        /// <param name="issue">The issue.</param>
        /// <returns><c>true</c> if it does.</returns>
        public static bool IsNotPriced(string issue) => (issue ?? string.Empty).StartsWith(NotPricedPrefix, StringComparison.Ordinal);

    }


    /// <summary>
    /// One price of one release, in the site's currency.
    /// </summary>
    internal sealed class PriceQuote
    {

        /// <summary>Gets or sets the ID, assigned by the database.</summary>
        public int Id { get; set; }

        /// <summary>Gets or sets the site, such as <c>Discogs</c>.</summary>
        public string Site { get; set; }

        /// <summary>Gets or sets the album, see <see cref="AlbumRow.PriceKey"/>.</summary>
        public string AlbumKey { get; set; }

        /// <summary>Gets or sets the release priced.</summary>
        public int ReleaseId { get; set; }

        /// <summary>Gets or sets the condition code, such as <c>VG+</c>.</summary>
        public string Condition { get; set; }

        /// <summary>Gets or sets the price.</summary>
        public decimal Value { get; set; }

        /// <summary>Gets or sets the currency code, such as <c>EUR</c>.</summary>
        public string Currency { get; set; }

        /// <summary>Gets or sets when the price was fetched, UTC; shown beside it, as Discogs' terms ask.</summary>
        public DateTime FetchedUtc { get; set; }

    }


    /// <summary>
    /// The result of pricing one album on one site.
    /// </summary>
    internal sealed class AlbumPriceResult
    {

        /// <summary>Gets or sets the match, new or updated.</summary>
        public PriceMatch Match { get; set; }

        /// <summary>Gets or sets the prices; empty if none.</summary>
        public IReadOnlyList<PriceQuote> Quotes { get; set; } = Array.Empty<PriceQuote>();

    }

}
