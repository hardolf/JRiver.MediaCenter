// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// One grade of Discogs' condition scale, the Goldmine standard.
    /// </summary>
    /// <remarks>
    /// The <see cref="Name"/> is the exact text Discogs uses, also as the key of a price suggestion. Discogs' "Very Good"
    /// is a worn record with audible noise; a well-kept, played record is usually "Very Good Plus".
    /// </remarks>
    internal sealed class DiscogsCondition
    {

        /// <summary>Mint.</summary>
        public static readonly DiscogsCondition Mint = new DiscogsCondition("M", "Mint (M)", "Nyskick");

        /// <summary>Near Mint.</summary>
        public static readonly DiscogsCondition NearMint = new DiscogsCondition("NM", "Near Mint (NM or M-)", "Nyskick");

        /// <summary>Very Good Plus, the default.</summary>
        public static readonly DiscogsCondition VeryGoodPlus = new DiscogsCondition("VG+", "Very Good Plus (VG+)", "Mycket gott skick");

        /// <summary>Very Good.</summary>
        public static readonly DiscogsCondition VeryGood = new DiscogsCondition("VG", "Very Good (VG)", "Gott skick");

        /// <summary>Good Plus.</summary>
        public static readonly DiscogsCondition GoodPlus = new DiscogsCondition("G+", "Good Plus (G+)", null);

        /// <summary>Good.</summary>
        public static readonly DiscogsCondition Good = new DiscogsCondition("G", "Good (G)", "Godkänt skick");

        /// <summary>Fair.</summary>
        public static readonly DiscogsCondition Fair = new DiscogsCondition("F", "Fair (F)", null);

        /// <summary>Poor.</summary>
        public static readonly DiscogsCondition Poor = new DiscogsCondition("P", "Poor (P)", null);

        /// <summary>All grades, best first.</summary>
        public static readonly IReadOnlyList<DiscogsCondition> All = new[] { Mint, NearMint, VeryGoodPlus, VeryGood, GoodPlus, Good, Fair, Poor };


        private DiscogsCondition(string code, string name, string tradera)
        {
            Code = code;
            Name = name;
            Tradera = tradera;
        }


        /// <summary>Gets the short code, as written in <c>MCReporting.ini</c>: <c>VG+</c>.</summary>
        public string Code { get; }

        /// <summary>Gets Discogs' full name: <c>Very Good Plus (VG+)</c>.</summary>
        public string Name { get; }

        /// <summary>Gets the nearest Tradera condition, an estimate; <c>null</c> where there is no close match.</summary>
        public string Tradera { get; }


        /// <summary>
        /// Parses a code (<c>VG+</c>) or a full name (<c>Very Good Plus (VG+)</c>), ignoring case and surrounding spaces.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="condition">The grade, when the result is <c>true</c>.</param>
        /// <returns><c>true</c> if the text names a grade.</returns>
        public static bool TryParse(string text, out DiscogsCondition condition)
        {
            var value = (text ?? string.Empty).Trim();

            condition = All.FirstOrDefault(c => string.Equals(c.Code, value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(c.Name, value, StringComparison.OrdinalIgnoreCase));

            return condition != null;
        }


        /// <inheritdoc/>
        public override string ToString() => Code;

    }

}
