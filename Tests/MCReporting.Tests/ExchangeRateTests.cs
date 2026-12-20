// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using LiteDB;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="EcbRates"/>, <see cref="HomeCurrency"/> and the exchange rates in <see cref="ReportDatabase"/>,
    /// without the network.
    /// </summary>
    [TestClass]
    public class ExchangeRateTests
    {

        // As the European Central Bank answered on 2026-12-19, shortened
        private const string _xml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
            + "<gesmes:Envelope xmlns:gesmes=\"http://www.gesmes.org/xml/2002-08-01\" xmlns=\"http://www.ecb.int/vocabulary/2002-08-01/eurofxref\">"
            + "<gesmes:subject>Reference rates</gesmes:subject>"
            + "<gesmes:Sender><gesmes:name>European Central Bank</gesmes:name></gesmes:Sender>"
            + "<Cube><Cube time='2026-12-18'>"
            + "<Cube currency='USD' rate='1.0704'/>"
            + "<Cube currency='DKK' rate='7.4756'/>"
            + "<Cube currency='HUF' rate='365.70'/>"
            + "<Cube currency='XYZ' rate='-'/>"
            + "</Cube></Cube></gesmes:Envelope>";

        private static readonly DateTime _now = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

        private string _folder;


        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), "MCReporting.Tests." + Guid.NewGuid().ToString("N"));
        }


        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }


        private static IReadOnlyDictionary<string, ExchangeRate> ByCode(IEnumerable<ExchangeRate> rates)
            => rates.ToDictionary(r => r.Id, StringComparer.OrdinalIgnoreCase);


        private static HomeCurrency Home(string code) => new HomeCurrency(ByCode(EcbRates.Parse(_xml, _now)), code, ReportSettings.HomeCurrencyFromIni);


        // EcbRates

        [TestMethod]
        public void Parse_ReadsRatesPerEuro_WithTheirDateNameAndSource()
        {
            var rates = ByCode(EcbRates.Parse(_xml, _now));

            Assert.AreEqual(7.4756m, rates["DKK"].PerEuro);
            Assert.AreEqual(1.0704m, rates["USD"].PerEuro);
            Assert.AreEqual(365.70m, rates["HUF"].PerEuro);
            Assert.AreEqual("2026-12-18", rates["DKK"].RateDate, "The rates' own date, not the fetch date");
            Assert.AreEqual(_now, rates["DKK"].FetchedUtc);
            Assert.AreEqual(EcbRates.Source, rates["DKK"].Source);
            Assert.AreEqual("Danish Krone", rates["DKK"].Name, "From .NET, as the ECB gives no names");
        }


        [TestMethod]
        public void Parse_AddsTheEuro_AndLeavesOutCurrenciesWithoutARate()
        {
            var rates = ByCode(EcbRates.Parse(_xml, _now));

            Assert.AreEqual(1m, rates["EUR"].PerEuro);
            Assert.AreEqual("Euro", rates["EUR"].Name);
            Assert.IsFalse(rates.ContainsKey("XYZ"));
            Assert.HasCount(4, rates);
        }


        [TestMethod]
        [DataRow("not xml")]
        [DataRow("<Envelope></Envelope>")]
        [DataRow("<Envelope><Cube><Cube time=\"yesterday\"><Cube currency=\"USD\" rate=\"1.07\" /></Cube></Cube></Envelope>")]
        [DataRow("<Envelope><Cube><Cube time=\"2026-12-18\"></Cube></Cube></Envelope>")]
        public void Parse_RefusesXmlWithoutRates(string xml)
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => EcbRates.Parse(xml, _now));

            Assert.Contains(EcbRates.Source, ex.Message);
        }


        [TestMethod]
        public async Task Fetch_SendsAUserAgent_AndReadsTheRates()
        {
            var handler = new FakeHttpHandler().On("eurofxref-daily.xml", _xml);
            IReadOnlyList<ExchangeRate> rates;

            using (var source = new EcbRates(handler, () => _now))
                rates = await source.FetchAsync(CancellationToken.None);

            Assert.AreEqual(EcbRates.Url, handler.Requests.Single().RequestUri.ToString());
            Assert.StartsWith("MCReporting/", handler.Requests.Single().Headers.GetValues("User-Agent").First());
            Assert.AreEqual(7.4756m, ByCode(rates)["DKK"].PerEuro);
        }


        [TestMethod]
        public async Task Fetch_ReportsAnHttpError()
        {
            var handler = new FakeHttpHandler().On("eurofxref-daily.xml", string.Empty, HttpStatusCode.ServiceUnavailable);

            using (var source = new EcbRates(handler))
            {
                var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => source.FetchAsync(CancellationToken.None));

                Assert.Contains("HTTP 503", ex.Message);
            }
        }


        // HomeCurrency

        [TestMethod]
        public void Convert_GoesThroughTheEuro_AndRoundsToTwoDecimals()
        {
            var dkk = Home("DKK");

            Assert.AreEqual(242.96m, dkk.Convert(32.5m, "EUR"), "32.5 x 7.4756");
            Assert.AreEqual(242.96m, dkk.Convert(32.5m, " eur "));
            Assert.AreEqual(69.84m, dkk.Convert(10m, "USD"), "10 / 1.0704 x 7.4756");
            Assert.AreEqual(100m, dkk.Convert(100m, "DKK"), "The home currency as it is");
            Assert.AreEqual(30.36m, Home("usd").Convert(28.36m, "EUR"), "28.36 x 1.0704, the code in any case");
        }


        [TestMethod]
        public void Convert_GivesNull_WithoutARate()
        {
            var dkk = Home("DKK");

            Assert.IsNull(dkk.Convert(10m, "SEK"), "No rate for SEK");
            Assert.IsNull(dkk.Convert(10m, null));
            Assert.IsNull(new HomeCurrency(new Dictionary<string, ExchangeRate>(), "DKK", ReportSettings.HomeCurrencyFromRegion).Convert(10m, "DKK"),
                "No rates fetched yet, so no prices at all, as before 1.1.0");
        }


        [TestMethod]
        public void PerUnit_IsTheHomeCurrencyPerUnitOfAnother()
        {
            var dkk = Home("DKK");

            Assert.AreEqual(7.4756m, dkk.PerUnit("EUR"));
            Assert.AreEqual(1m, dkk.PerUnit("DKK"));
            Assert.AreEqual(Math.Round(7.4756m / 1.0704m, 6), Math.Round(dkk.PerUnit("USD").Value, 6));
            Assert.IsNull(dkk.PerUnit("SEK"));
        }


        [TestMethod]
        public void AHomeCurrencyWithoutARate_ShowsThePricesInEuro_AndSaysWhy()
        {
            var home = new HomeCurrency(ByCode(EcbRates.Parse(_xml, _now)), "ARS", ReportSettings.HomeCurrencyFromRegion);

            Assert.AreEqual("ARS", home.Wanted);
            Assert.AreEqual("EUR", home.Code);
            Assert.Contains("ARS", home.Note);
            Assert.AreEqual(32.5m, home.Convert(32.5m, "EUR"));
            Assert.AreEqual(string.Empty, Home("DKK").Note);
        }


        [TestMethod]
        public void CurrencyNames_KnowTheCurrenciesOfTheRegions()
        {
            Assert.IsTrue(CurrencyNames.IsKnown("usd"));
            Assert.IsTrue(CurrencyNames.IsKnown("EUR"));
            Assert.IsFalse(CurrencyNames.IsKnown("XYZ"));
            Assert.AreEqual("Euro", CurrencyNames.Name("EUR"));
            Assert.AreEqual(string.Empty, CurrencyNames.Name("XYZ"));
        }


        // ReportDatabase

        [TestMethod]
        public void Database_ReplacesTheRates()
        {
            var db = new ReportDatabase(Path.Combine(_folder, "MCReporting.db"));

            Assert.IsEmpty(db.LoadExchangeRates());

            db.SaveExchangeRates(EcbRates.Parse(_xml, _now));
            db.SaveExchangeRates(new[] { new ExchangeRate { Id = "DKK", Name = "Danish Krone", PerEuro = 7.46m, RateDate = "2026-12-19", FetchedUtc = _now, Source = EcbRates.Source } });

            var rates = db.LoadExchangeRates();

            Assert.HasCount(1, rates);
            Assert.AreEqual(7.46m, rates["dkk"].PerEuro);
            Assert.AreEqual("2026-12-19", rates["DKK"].RateDate);
            Assert.AreEqual(EcbRates.Source, rates["DKK"].Source);
        }


        [TestMethod]
        public void Database_ConvertsTheRatesInKroner_SavedBefore110()
        {
            var path = Path.Combine(_folder, "MCReporting.db");

            Directory.CreateDirectory(_folder);

            // As 1.0.x and the first builds of 1.1.0 saved Danmarks Nationalbank's rates
            using (var lite = new LiteDatabase(new ConnectionString { Filename = path, Connection = ConnectionType.Direct }))
            {
                var col = lite.GetCollection("exchangeRates");

                col.Insert(new BsonDocument { ["_id"] = "DKK", ["Name"] = "Danish kroner", ["DkkPerUnit"] = 1m, ["RateDate"] = "2026-12-15" });
                col.Insert(new BsonDocument { ["_id"] = "EUR", ["Name"] = "Euro", ["DkkPerUnit"] = 7.4751m, ["RateDate"] = "2026-12-15" });
                col.Insert(new BsonDocument { ["_id"] = "USD", ["Name"] = "US dollars", ["DkkPerUnit"] = 6.9846m, ["RateDate"] = "2026-12-15" });
            }

            var rates = new ReportDatabase(path).LoadExchangeRates();

            Assert.HasCount(3, rates);
            Assert.AreEqual(1m, rates["EUR"].PerEuro);
            Assert.AreEqual(7.4751m, rates["DKK"].PerEuro);
            Assert.AreEqual(Math.Round(7.4751m / 6.9846m, 6), Math.Round(rates["USD"].PerEuro, 6));
            Assert.AreEqual("Danmarks Nationalbank", rates["USD"].Source, "Shown on Master Data until Get Prices replaces them");

            var home = new HomeCurrency(rates, "DKK", ReportSettings.HomeCurrencyFromRegion);

            Assert.AreEqual(242.94m, home.Convert(32.5m, "EUR"), "The same kroner as before the update");
        }

    }

}
