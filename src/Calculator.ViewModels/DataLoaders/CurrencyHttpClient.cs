// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Threading.Tasks;
using Windows.Data.Json;

namespace CalculatorApp.ViewModel.DataLoaders
{
    public sealed class CurrencyHttpClient
    {
#if VIEWMODEL_FOR_UT
        public static bool ForceWebFailure = false;
#endif

        // Keep HttpClient field to ensure Windows.Web.Http assembly is referenced
        // (required for .NET Native AOT compilation stability).
        private static readonly Windows.Web.Http.HttpClient _sharedClient = CreateClient();
        private string _responseLanguage;

        // The CDN lets clients keep the "latest" file for a week, so the HTTP cache is bypassed.
        // The loader has its own one day cache.
        private static Windows.Web.Http.HttpClient CreateClient()
        {
            var filter = new Windows.Web.Http.Filters.HttpBaseProtocolFilter();
            filter.CacheControl.ReadBehavior = Windows.Web.Http.Filters.HttpCacheReadBehavior.NoCache;
            filter.CacheControl.WriteBehavior = Windows.Web.Http.Filters.HttpCacheWriteBehavior.NoCache;
            return new Windows.Web.Http.HttpClient(filter);
        }

        // Unit tests set this to get the fixed data below instead of downloading rates.
        public static bool UseMockData = false;

        // Mock data matching the C++ open-source calculator behavior (fictional planet currencies).
        // The upstream fwlink URLs are dead, so we use hardcoded data as the C++ version does.
        private const string MockCurrencyStaticData = @"[
  { ""CountryCode"": ""MAR"", ""CountryName"": ""Mars"", ""CurrencyCode"": ""MAR"", ""CurrencyName"": ""The Martian Dollar"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""MON"", ""CountryName"": ""Moon"", ""CurrencyCode"": ""MON"", ""CurrencyName"": ""Moon Bucks"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""NEP"", ""CountryName"": ""Neptune"", ""CurrencyCode"": ""NEP"", ""CurrencyName"": ""Space Coins"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""SAT"", ""CountryName"": ""Saturn"", ""CurrencyCode"": ""SAT"", ""CurrencyName"": ""Rings"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""URA"", ""CountryName"": ""Uranus"", ""CurrencyCode"": ""URA"", ""CurrencyName"": ""Galaxy Credits"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""VEN"", ""CountryName"": ""Venus"", ""CurrencyCode"": ""VEN"", ""CurrencyName"": ""Venusian Seashells"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""JUP"", ""CountryName"": ""Jupiter"", ""CurrencyCode"": ""JUP"", ""CurrencyName"": ""Gas Money"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""MER"", ""CountryName"": ""Mercury"", ""CurrencyCode"": ""MER"", ""CurrencyName"": ""Sun Notes"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""TEST1"", ""CountryName"": ""Test No Fractional Digits"", ""CurrencyCode"": ""JPY"", ""CurrencyName"": ""Test No Fractional Digits"", ""CurrencySymbol"": ""¤"" },
  { ""CountryCode"": ""TEST2"", ""CountryName"": ""Test Fractional Digits"", ""CurrencyCode"": ""JOD"", ""CurrencyName"": ""Test Fractional Digits"", ""CurrencySymbol"": ""¤"" }
]";

        private const string MockCurrencyConverterData = @"[
  { ""An"": ""MAR"", ""Rt"": 1.00 },
  { ""An"": ""MON"", ""Rt"": 0.50 },
  { ""An"": ""NEP"", ""Rt"": 0.00125 },
  { ""An"": ""SAT"", ""Rt"": 0.25 },
  { ""An"": ""URA"", ""Rt"": 2.75 },
  { ""An"": ""VEN"", ""Rt"": 900.00 },
  { ""An"": ""JUP"", ""Rt"": 1.23456789123456789 },
  { ""An"": ""MER"", ""Rt"": 2.00 },
  { ""An"": ""JPY"", ""Rt"": 0.00125 },
  { ""An"": ""JOD"", ""Rt"": 0.25 }
]";

        // Daily rates from the public-domain (CC0) exchange-api; the second address is its official fallback.
        private static readonly string[] RateUrls =
        {
            "https://cdn.jsdelivr.net/npm/@fawazahmed0/currency-api@latest/v1/currencies/usd.min.json",
            "https://latest.currency-api.pages.dev/v1/currencies/usd.min.json"
        };

        private string BuildMetadata()
        {
            bool russian = _responseLanguage != null && _responseLanguage.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
            var array = new JsonArray();
            foreach (string row in CurrencyList.Rows)
            {
                var field = row.Split('|');
                array.Add(new JsonObject
                {
                    ["CountryCode"] = JsonValue.CreateStringValue(field[0]),
                    ["CountryName"] = JsonValue.CreateStringValue(field[russian ? 2 : 1]),
                    ["CurrencyCode"] = JsonValue.CreateStringValue(field[0]),
                    ["CurrencyName"] = JsonValue.CreateStringValue(field[russian ? 4 : 3]),
                    ["CurrencySymbol"] = JsonValue.CreateStringValue(field[5])
                });
            }
            return array.Stringify();
        }

        // Throws when neither address answers; the loader then reports the failure or keeps its cache.
        private static async Task<string> DownloadRatiosAsync()
        {
            Exception failure = null;
            foreach (string url in RateUrls)
            {
                try
                {
                    var rates = JsonObject.Parse(await _sharedClient.GetStringAsync(new Uri(url))).GetNamedObject("usd");
                    var array = new JsonArray();
                    foreach (string row in CurrencyList.Rows)
                    {
                        string code = row.Substring(0, 3);
                        double rate = rates.GetNamedNumber(code.ToLowerInvariant(), 0);
                        if (rate > 0)
                        {
                            array.Add(new JsonObject
                            {
                                ["An"] = JsonValue.CreateStringValue(code),
                                ["Rt"] = JsonValue.CreateNumberValue(rate)
                            });
                        }
                    }
                    return array.Stringify();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            }
            throw failure;
        }

        public void Initialize(string sourceCurrencyCode, string responseLanguage)
        {
            _responseLanguage = responseLanguage;
        }

        public Task<string> GetCurrencyMetadataAsync()
        {
#if VIEWMODEL_FOR_UT
            if (ForceWebFailure)
            {
                return Task.FromException<string>(new Exception("Forced web failure for unit testing"));
            }
#endif
            return UseMockData ? Task.FromResult(MockCurrencyStaticData) : Task.FromResult(BuildMetadata());
        }

        public Task<string> GetCurrencyRatiosAsync()
        {
#if VIEWMODEL_FOR_UT
            if (ForceWebFailure)
            {
                return Task.FromException<string>(new Exception("Forced web failure for unit testing"));
            }
#endif
            return UseMockData ? Task.FromResult(MockCurrencyConverterData) : DownloadRatiosAsync();
        }
    }
}
