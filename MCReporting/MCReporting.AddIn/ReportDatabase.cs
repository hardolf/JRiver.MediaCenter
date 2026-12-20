// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using LiteDB;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The LiteDB database holding the data read from MediaCenter. The schema lives here, in code.
    /// </summary>
    /// <remarks>
    /// The database is opened per call and closed again, so Excel never holds the file between calls. Calls from
    /// several threads at once, such as price sites run in parallel, take turns.
    /// It is never in the repository, not even empty.
    /// </remarks>
    internal sealed class ReportDatabase
    {

        private const string _tracksCollection = "tracks";
        private const string _metaCollection = "meta";
        private const string _priceMatchesCollection = "priceMatches";
        private const string _priceQuotesCollection = "priceQuotes";
        private const string _exchangeRatesCollection = "exchangeRates";
        private const int _metaId = 1;

        private readonly string _path;


        /// <summary>
        /// Initializes a new instance of the <see cref="ReportDatabase"/> class.
        /// </summary>
        /// <param name="path">The database file path.</param>
        /// <exception cref="ArgumentNullException">path</exception>
        public ReportDatabase(string path)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
        }


        /// <summary>
        /// Gets a value indicating whether the database file exists, i.e. data has been refreshed at least once.
        /// </summary>
        public bool Exists => File.Exists(_path);


        /// <summary>
        /// Replaces all tracks in one transaction and records the refresh time and the columns in use.
        /// </summary>
        /// <param name="tracks">The tracks.</param>
        /// <param name="refreshedUtc">The refresh time, UTC.</param>
        /// <param name="columns">The optional columns the tracks were read with.</param>
        /// <param name="columnSourcesKey">The column sources from the settings, see <see cref="ReportSettings.ColumnSourcesKey"/>.</param>
        /// <exception cref="ArgumentNullException">tracks</exception>
        public void ReplaceTracks(IEnumerable<TrackInfo> tracks, DateTime refreshedUtc, OptionalColumns columns, string columnSourcesKey)
        {
            if (tracks is null) throw new ArgumentNullException(nameof(tracks));

            Directory.CreateDirectory(Path.GetDirectoryName(_path));

            using (Lock())
            using (var db = Open())
            {
                db.BeginTrans();

                var col = db.GetCollection<TrackInfo>(_tracksCollection);

                col.DeleteAll();
                col.InsertBulk(tracks);
                db.GetCollection<RefreshInfo>(_metaCollection).Upsert(new RefreshInfo
                {
                    Id = _metaId,
                    RefreshedUtc = refreshedUtc,
                    Columns = columns,
                    ColumnSourcesKey = columnSourcesKey,
                });
                db.Commit();
            }
        }


        /// <summary>
        /// Loads all tracks.
        /// </summary>
        /// <returns>The tracks; empty if the database does not exist.</returns>
        public IReadOnlyList<TrackInfo> LoadTracks()
        {
            if (!Exists)
                return Array.Empty<TrackInfo>();

            using (Lock())
            using (var db = Open())
                return db.GetCollection<TrackInfo>(_tracksCollection).FindAll().ToList();
        }


        /// <summary>
        /// Gets the time of the last refresh.
        /// </summary>
        /// <returns>The refresh time, UTC, or <c>null</c> if there has been none.</returns>
        public DateTime? GetRefreshedUtc()
        {
            return GetRefreshInfo()?.RefreshedUtc;
        }


        /// <summary>
        /// Gets what was recorded at the last refresh.
        /// </summary>
        /// <returns>The refresh record, or <c>null</c> if there has been no refresh.</returns>
        public RefreshInfo GetRefreshInfo()
        {
            if (!Exists)
                return null;

            using (Lock())
            using (var db = Open())
                return db.GetCollection<RefreshInfo>(_metaCollection).FindById(_metaId);
        }


        /// <summary>
        /// Gets every album's match on a price site.
        /// </summary>
        /// <param name="site">The site, such as <c>Discogs</c>.</param>
        /// <returns>The matches by album key; empty if the database does not exist.</returns>
        public IReadOnlyDictionary<string, PriceMatch> LoadPriceMatches(string site)
        {
            if (!Exists)
                return new Dictionary<string, PriceMatch>();

            using (Lock())
            using (var db = Open())
                return db.GetCollection<PriceMatch>(_priceMatchesCollection)
                    .Find(m => m.Site == site)
                    .ToDictionary(m => m.AlbumKey, AlbumRow.KeyComparer);
        }


        /// <summary>
        /// Loads all prices.
        /// </summary>
        /// <returns>The prices; empty if the database does not exist.</returns>
        public IReadOnlyList<PriceQuote> LoadPriceQuotes()
        {
            if (!Exists)
                return Array.Empty<PriceQuote>();

            using (Lock())
            using (var db = Open())
                return db.GetCollection<PriceQuote>(_priceQuotesCollection).FindAll().ToList();
        }


        /// <summary>
        /// Saves one album's result from one site in one transaction: the match, and its prices in place of the old ones.
        /// </summary>
        /// <param name="result">The result.</param>
        /// <exception cref="ArgumentNullException">result</exception>
        public void SavePriceResult(AlbumPriceResult result)
        {
            if (result?.Match is null) throw new ArgumentNullException(nameof(result));

            Directory.CreateDirectory(Path.GetDirectoryName(_path));

            var match = result.Match;

            using (Lock())
            using (var db = Open())
            {
                var quotes = db.GetCollection<PriceQuote>(_priceQuotesCollection);

                quotes.EnsureIndex(q => q.AlbumKey); // Outside the transaction; a no-op once the index exists
                db.BeginTrans();
                db.GetCollection<PriceMatch>(_priceMatchesCollection).Upsert(match);
                quotes.DeleteMany(q => (q.Site == match.Site) && (q.AlbumKey == match.AlbumKey));

                if (result.Quotes.Count > 0)
                    quotes.InsertBulk(result.Quotes);

                db.Commit();
            }
        }


        /// <summary>
        /// Deletes the prices fetched before a time; the matches stay.
        /// </summary>
        /// <param name="olderThanUtc">The time, UTC.</param>
        /// <returns>The number of prices deleted.</returns>
        public int DeletePriceQuotes(DateTime olderThanUtc)
        {
            if (!Exists)
                return 0;

            using (Lock())
            using (var db = Open())
                return db.GetCollection<PriceQuote>(_priceQuotesCollection).DeleteMany(q => q.FetchedUtc < olderThanUtc);
        }


        /// <summary>
        /// Deletes the matches and prices on one site of every album not kept, in one transaction.
        /// </summary>
        /// <param name="site">The site.</param>
        /// <param name="albumKeys">The keys of the albums to keep, see <see cref="AlbumRow.PriceKey"/>.</param>
        /// <returns>The number of matches deleted.</returns>
        /// <exception cref="ArgumentNullException">albumKeys</exception>
        public int DeleteOtherPriceResults(string site, IEnumerable<string> albumKeys)
        {
            if (albumKeys is null) throw new ArgumentNullException(nameof(albumKeys));

            if (!Exists)
                return 0;

            var keep = new HashSet<string>(albumKeys, AlbumRow.KeyComparer);

            using (Lock())
            using (var db = Open())
            {
                var matches = db.GetCollection<PriceMatch>(_priceMatchesCollection);
                var quotes = db.GetCollection<PriceQuote>(_priceQuotesCollection);
                var staleMatches = matches.Find(m => m.Site == site).Where(m => !keep.Contains(m.AlbumKey)).Select(m => m.Id).ToList();
                var staleQuotes = quotes.Find(q => q.Site == site).Where(q => !keep.Contains(q.AlbumKey)).Select(q => q.Id).ToList();

                db.BeginTrans();

                foreach (var id in staleMatches)
                    matches.Delete(id);

                foreach (var id in staleQuotes)
                    quotes.Delete(id);

                db.Commit();

                return staleMatches.Count;
            }
        }


        /// <summary>
        /// Replaces the exchange rates with newly fetched ones in one transaction.
        /// </summary>
        /// <param name="rates">The rates.</param>
        /// <exception cref="ArgumentNullException">rates</exception>
        public void SaveExchangeRates(IEnumerable<ExchangeRate> rates)
        {
            if (rates is null) throw new ArgumentNullException(nameof(rates));

            Directory.CreateDirectory(Path.GetDirectoryName(_path));

            using (Lock())
            using (var db = Open())
            {
                var col = db.GetCollection<ExchangeRate>(_exchangeRatesCollection);

                db.BeginTrans();
                col.DeleteAll();
                col.InsertBulk(rates);
                db.Commit();
            }
        }


        /// <summary>
        /// Loads the exchange rates last saved. Rates saved before 1.1.0 were Danmarks Nationalbank's, in kroner per unit;
        /// they are converted to units per euro as they are read, until <c>Get Prices</c> replaces them.
        /// </summary>
        /// <returns>The rates by currency code; empty if there are none.</returns>
        public IReadOnlyDictionary<string, ExchangeRate> LoadExchangeRates()
        {
            var ret = new Dictionary<string, ExchangeRate>(StringComparer.OrdinalIgnoreCase);

            if (!Exists)
                return ret;

            List<BsonDocument> docs;

            using (Lock())
            using (var db = Open())
                docs = db.GetCollection(_exchangeRatesCollection).FindAll().ToList();

            var dkkPerEuro = docs
                .Where(d => d["_id"].AsString == EcbRates.Euro)
                .Select(d => DkkPerUnit(d))
                .FirstOrDefault();

            foreach (var doc in docs)
            {
                var rate = new ExchangeRate
                {
                    Id = doc["_id"].AsString,
                    Name = doc["Name"].IsString ? doc["Name"].AsString : string.Empty,
                    RateDate = doc["RateDate"].IsString ? doc["RateDate"].AsString : string.Empty,
                    FetchedUtc = doc["FetchedUtc"].IsDateTime ? doc["FetchedUtc"].AsDateTime.ToUniversalTime() : DateTime.MinValue,
                    Source = doc["Source"].IsString ? doc["Source"].AsString : _oldRatesSource,
                };

                if (doc["PerEuro"].IsNumber)
                    rate.PerEuro = doc["PerEuro"].AsDecimal;
                else if ((dkkPerEuro > 0) && (DkkPerUnit(doc) > 0))
                    rate.PerEuro = dkkPerEuro / DkkPerUnit(doc);
                else
                    continue; // An old rate with no euro to convert it by

                ret[rate.Id] = rate;
            }

            return ret;
        }


        /// <summary>The source of the rates saved before 1.1.0, which have no source of their own.</summary>
        private const string _oldRatesSource = "Danmarks Nationalbank";


        /// <summary>Gets the kroner per unit of a rate saved before 1.1.0; 0 if it has none.</summary>
        private static decimal DkkPerUnit(BsonDocument doc) => doc["DkkPerUnit"].IsNumber ? doc["DkkPerUnit"].AsDecimal : 0m;


        private LiteDatabase Open()
        {
            return new LiteDatabase(new ConnectionString { Filename = _path, Connection = ConnectionType.Direct });
        }


        /// <summary>
        /// Takes the file's lock until disposed. A direct connection opens the file for itself alone, so two calls at
        /// the same time, such as two price sites saving, would fail with the file in use; they wait for each other instead.
        /// Taken and released on the same thread, as nothing is awaited while the file is open.
        /// </summary>
        private IDisposable Lock()
        {
            var gate = _locks.GetOrAdd(Path.GetFullPath(_path), _ => new object());

            Monitor.Enter(gate);

            return new Releaser(gate);
        }


        /// <summary>The lock of each database file, by its full path; one in use, but each test has a file of its own.</summary>
        private static readonly ConcurrentDictionary<string, object> _locks = new ConcurrentDictionary<string, object>(StringComparer.OrdinalIgnoreCase);


        /// <summary>
        /// Releases a file's lock.
        /// </summary>
        private sealed class Releaser : IDisposable
        {

            private object _gate;


            public Releaser(object gate)
            {
                _gate = gate;
            }


            public void Dispose()
            {
                var gate = Interlocked.Exchange(ref _gate, null);

                if (gate != null)
                    Monitor.Exit(gate);
            }

        }


        /// <summary>
        /// The single meta document.
        /// </summary>
        internal sealed class RefreshInfo
        {

            /// <summary>Gets or sets the ID; always 1.</summary>
            public int Id { get; set; }

            /// <summary>Gets or sets the refresh time, UTC.</summary>
            public DateTime RefreshedUtc { get; set; }

            /// <summary>
            /// Gets or sets the optional columns the tracks were read with; <c>null</c> in a database from before
            /// the columns became optional, which always had both.
            /// </summary>
            public OptionalColumns? Columns { get; set; }

            /// <summary>Gets or sets the column sources at the refresh; <c>null</c> in a database from before they were recorded.</summary>
            public string ColumnSourcesKey { get; set; }

        }

    }

}
