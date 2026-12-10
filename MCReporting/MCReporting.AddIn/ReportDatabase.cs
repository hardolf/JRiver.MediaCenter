// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using LiteDB;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The LiteDB database holding the data read from MediaCenter. The schema lives here, in code.
    /// </summary>
    /// <remarks>
    /// The database is opened per call and closed again, so Excel never holds the file between calls.
    /// It is never in the repository, not even empty.
    /// </remarks>
    internal sealed class ReportDatabase
    {

        private const string _tracksCollection = "tracks";
        private const string _metaCollection = "meta";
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

            using (var db = Open())
                return db.GetCollection<RefreshInfo>(_metaCollection).FindById(_metaId);
        }


        private LiteDatabase Open()
        {
            return new LiteDatabase(new ConnectionString { Filename = _path, Connection = ConnectionType.Direct });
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
