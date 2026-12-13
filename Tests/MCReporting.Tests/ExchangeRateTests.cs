// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="NationalbankRates"/> and the exchange rates in <see cref="ReportDatabase"/>, without the network.
    /// </summary>
    [TestClass]
    public class ExchangeRateTests
    {

        // As Danmarks Nationalbank answered on 2026-12-13, shortened, with its byte order mark
        private const string _xml = "﻿<?xml version=\"1.0\" encoding=\"utf-8\"?>"
            + "<exchangerates type=\"Exchange rates\" author=\"Danmarks Nationalbank\" refcur=\"DKK\" refamt=\"1\">"
            + "<dailyrates id=\"2026-12-11\">"
            + "<currency code=\"EUR\" desc=\"Euro\" rate=\"747.51\" />"
            + "<currency code=\"HUF\" desc=\"Hungarian forints\" rate=\"2.029\" />"
            + "<currency code=\"IDR\" desc=\"Indonesian rupiah\" rate=\"0.0376\" />"
            + "<currency code=\"XYZ\" desc=\"No rate today\" rate=\"-\" />"
            + "</dailyrates></exchangerates>";

        private static readonly DateTime _now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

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


        [TestMethod]
        public void Parse_ReadsRatesPer100_AsPerUnit_WithTheirDate()
        {
            var rates = ByCode(NationalbankRates.Parse(_xml, _now));

            Assert.AreEqual(7.4751m, rates["EUR"].DkkPerUnit);
            Assert.AreEqual(0.02029m, rates["HUF"].DkkPerUnit);
            Assert.AreEqual(0.000376m, rates["IDR"].DkkPerUnit);
            Assert.AreEqual("Euro", rates["EUR"].Name);
            Assert.AreEqual("2026-12-11", rates["EUR"].RateDate, "The rates' own date, not the fetch date");
            Assert.AreEqual(_now, rates["EUR"].FetchedUtc);
        }


        [TestMethod]
        public void Parse_AddsDkk_AndLeavesOutCurrenciesWithoutARate()
        {
            var rates = ByCode(NationalbankRates.Parse(_xml, _now));

            Assert.AreEqual(1m, rates["DKK"].DkkPerUnit);
            Assert.IsFalse(rates.ContainsKey("XYZ"));
            Assert.HasCount(4, rates);
        }


        [TestMethod]
        [DataRow("not xml")]
        [DataRow("<exchangerates></exchangerates>")]
        [DataRow("<exchangerates><dailyrates id=\"yesterday\"><currency code=\"EUR\" rate=\"747.51\" /></dailyrates></exchangerates>")]
        [DataRow("<exchangerates><dailyrates id=\"2026-12-11\"></dailyrates></exchangerates>")]
        public void Parse_RefusesXmlWithoutRates(string xml)
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => NationalbankRates.Parse(xml, _now));

            Assert.Contains(NationalbankRates.Source, ex.Message);
        }


        [TestMethod]
        public void ToDkk_ConvertsAndRoundsToOre_OrGivesNull()
        {
            var rates = ByCode(NationalbankRates.Parse(_xml, _now));

            Assert.AreEqual(242.94m, NationalbankRates.ToDkk(32.5m, "EUR", rates));
            Assert.AreEqual(242.94m, NationalbankRates.ToDkk(32.5m, " eur ", rates));
            Assert.AreEqual(100m, NationalbankRates.ToDkk(100m, "DKK", rates));
            Assert.IsNull(NationalbankRates.ToDkk(10m, "SEK", rates));
            Assert.IsNull(NationalbankRates.ToDkk(10m, null, rates));
            Assert.IsNull(NationalbankRates.ToDkk(10m, "EUR", null));
        }


        [TestMethod]
        public async Task Fetch_SendsAUserAgent_AndReadsTheRates()
        {
            var handler = new FakeHttpHandler().On("currencyratesxml", _xml);
            IReadOnlyList<ExchangeRate> rates;

            using (var source = new NationalbankRates(handler, () => _now))
                rates = await source.FetchAsync(CancellationToken.None);

            Assert.AreEqual(NationalbankRates.Url, handler.Requests.Single().RequestUri.ToString());
            Assert.StartsWith("MCReporting/", handler.Requests.Single().Headers.GetValues("User-Agent").First());
            Assert.AreEqual(7.4751m, ByCode(rates)["EUR"].DkkPerUnit);
        }


        [TestMethod]
        public async Task Fetch_ReportsAnHttpError()
        {
            var handler = new FakeHttpHandler().On("currencyratesxml", string.Empty, HttpStatusCode.ServiceUnavailable);

            using (var source = new NationalbankRates(handler))
            {
                var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => source.FetchAsync(CancellationToken.None));

                Assert.Contains("HTTP 503", ex.Message);
            }
        }


        [TestMethod]
        public void Database_ReplacesTheRates()
        {
            var db = new ReportDatabase(Path.Combine(_folder, "MCReporting.db"));

            Assert.IsEmpty(db.LoadExchangeRates());

            db.SaveExchangeRates(NationalbankRates.Parse(_xml, _now));
            db.SaveExchangeRates(new[] { new ExchangeRate { Id = "EUR", Name = "Euro", DkkPerUnit = 7.46m, RateDate = "2026-12-14", FetchedUtc = _now } });

            var rates = db.LoadExchangeRates();

            Assert.HasCount(1, rates);
            Assert.AreEqual(7.46m, rates["eur"].DkkPerUnit);
            Assert.AreEqual("2026-12-14", rates["EUR"].RateDate);
        }

    }

}
