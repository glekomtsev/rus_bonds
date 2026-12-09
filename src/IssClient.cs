using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MosBondScreener
{
    internal sealed class IssClient : IDisposable
    {
        private const string HttpBase = "http://iss.moex.com";
        private const string HttpsBase = "https://iss.moex.com";
        private const int RatingsPageSize = 100;
        private const int RatingsPageParallelism = 6;

        private readonly HttpClient _http;
        private readonly HttpClient _httpProxy;
        private readonly string _cacheDirectory;

        private Dictionary<string, string> _ratingsCache;
        private DateTime _ratingsCacheTime;
        private bool _ratingsFetchFailed;

        public IssClient()
        {
            _http = CreateClient(false);
            _httpProxy = CreateClient(true);

            _cacheDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MosBondScreener");

            _ratingsCache = null;
            _ratingsCacheTime = DateTime.MinValue;
            _ratingsFetchFailed = false;
        }

        private static HttpClient CreateClient(bool useProxy)
        {
            HttpClientHandler handler = new HttpClientHandler();
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            handler.UseCookies = false;
            handler.UseProxy = useProxy;

            HttpClient client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(40);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("MosBondScreener/1.0 (Windows)");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            return client;
        }

        public async Task<List<Bond>> LoadBoardAsync(string boardId, BondSection section, CancellationToken cancellationToken)
        {
            string path = string.Format(
                CultureInfo.InvariantCulture,
                "/iss/engines/stock/markets/bonds/boards/{0}/securities.json?iss.meta=off&iss.only=securities,marketdata&lang=ru",
                boardId);

            string json = await GetJsonWithFallbackAsync(path, cancellationToken).ConfigureAwait(false);
            SaveCache(boardId, json);

            List<Bond> bonds = await Task.Run(delegate
            {
                return Parse(json, boardId, section);
            }, cancellationToken).ConfigureAwait(false);

            if (section == BondSection.Corporate)
            {
                Dictionary<string, string> ratings = await GetOfficialRatingsAsync(cancellationToken).ConfigureAwait(false);
                ApplyRatings(bonds, ratings);
            }

            return bonds;
        }

        public BondCache LoadCachedBoard(string boardId, BondSection section)
        {
            try
            {
                string file = CachePath(boardId);
                if (!File.Exists(file))
                {
                    return null;
                }

                string json = File.ReadAllText(file, Encoding.UTF8);
                List<Bond> bonds = Parse(json, boardId, section);
                if (bonds.Count == 0)
                {
                    return null;
                }

                if (section == BondSection.Corporate)
                {
                    Dictionary<string, string> ratings = LoadRatingsCacheFile();
                    ApplyRatings(bonds, ratings);
                }

                BondCache cache = new BondCache();
                cache.Bonds = bonds;
                cache.Timestamp = File.GetLastWriteTime(file);
                return cache;
            }
            catch
            {
                return null;
            }
        }

        private async Task<string> GetJsonWithFallbackAsync(string path, CancellationToken cancellationToken)
        {
            Exception firstError = null;
            string[] bases = new string[] { HttpBase, HttpsBase };
            HttpClient[] clients = new HttpClient[] { _http, _httpProxy };

            for (int c = 0; c < clients.Length; c++)
            {
                for (int i = 0; i < bases.Length; i++)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }

                    try
                    {
                        using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                        {
                            timeout.CancelAfter(TimeSpan.FromSeconds(15));
                            using (HttpResponseMessage response = await clients[c].GetAsync(
                                bases[i] + path,
                                HttpCompletionOption.ResponseContentRead,
                                timeout.Token).ConfigureAwait(false))
                            {
                                response.EnsureSuccessStatusCode();
                                string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                                string trimmed = text == null ? string.Empty : text.TrimStart();
                                if (trimmed.Length == 0 || (trimmed[0] != '{' && trimmed[0] != '['))
                                {
                                    throw new InvalidOperationException("ISS MOEX вернул неожиданный ответ.");
                                }
                                return text;
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        if (firstError == null)
                        {
                            firstError = new TimeoutException("ISS MOEX не ответил за 15 секунд.");
                        }
                    }
                    catch (Exception ex)
                    {
                        if (firstError == null)
                        {
                            firstError = ex;
                        }
                    }
                }
            }

            string detail = firstError == null ? string.Empty : " " + firstError.Message;
            throw new InvalidOperationException(
                "Не удалось подключиться к ISS MOEX (iss.moex.com). Проверьте интернет или прокси." + detail,
                firstError);
        }

        private List<Bond> Parse(string json, string boardId, BondSection section)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 100;

            Dictionary<string, object> root = serializer.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null)
            {
                throw new InvalidOperationException("Не удалось разобрать JSON от ISS MOEX.");
            }

            Dictionary<string, object> securitiesBlock = GetDictionary(root, "securities");
            Dictionary<string, object> marketDataBlock = GetDictionary(root, "marketdata");
            if (securitiesBlock == null)
            {
                throw new InvalidOperationException("В ответе ISS нет блока securities.");
            }

            string[] secColumns = GetColumns(securitiesBlock);
            string[] mdColumns = marketDataBlock == null ? new string[0] : GetColumns(marketDataBlock);
            Dictionary<string, int> secIndex = BuildIndex(secColumns);
            Dictionary<string, int> mdIndex = BuildIndex(mdColumns);

            List<object[]> secRows = GetRows(securitiesBlock);
            List<object[]> mdRows = marketDataBlock == null ? new List<object[]>() : GetRows(marketDataBlock);

            int mdSecIdIndex = GetIndex(mdIndex, "SECID");
            Dictionary<string, object[]> marketBySec = new Dictionary<string, object[]>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < mdRows.Count; i++)
            {
                object[] row = mdRows[i];
                string id = GetString(row, mdSecIdIndex);
                if (!string.IsNullOrEmpty(id))
                {
                    marketBySec[id] = row;
                }
            }

            int secIdIndex = GetIndex(secIndex, "SECID");
            int boardIndex = GetIndex(secIndex, "BOARDID");
            List<Bond> result = new List<Bond>(secRows.Count);

            for (int i = 0; i < secRows.Count; i++)
            {
                object[] secRow = secRows[i];
                string secId = GetString(secRow, secIdIndex);
                if (string.IsNullOrEmpty(secId))
                {
                    continue;
                }

                string rowBoard = GetString(secRow, boardIndex);
                if (!string.IsNullOrEmpty(rowBoard) &&
                    !string.Equals(rowBoard, boardId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                object[] mdRow;
                if (!marketBySec.TryGetValue(secId, out mdRow))
                {
                    mdRow = null;
                }

                Bond bond = ParseBond(secRow, mdRow, secIndex, mdIndex, section, boardId);
                result.Add(bond);
            }

            return result;
        }

        private Bond ParseBond(
            object[] secRow,
            object[] mdRow,
            Dictionary<string, int> secIndex,
            Dictionary<string, int> mdIndex,
            BondSection section,
            string boardId)
        {
            Bond bond = new Bond();
            bond.Section = section;
            bond.BoardId = boardId;

            bond.SecId = GetString(secRow, GetIndex(secIndex, "SECID"));
            bond.ShortName = GetString(secRow, GetIndex(secIndex, "SHORTNAME"));
            if (string.IsNullOrEmpty(bond.ShortName))
            {
                bond.ShortName = bond.SecId;
            }
            bond.SecName = GetString(secRow, GetIndex(secIndex, "SECNAME"));
            bond.Isin = GetString(secRow, GetIndex(secIndex, "ISIN"));
            bond.RegNumber = GetString(secRow, GetIndex(secIndex, "REGNUMBER"));
            bond.BoardName = GetString(secRow, GetIndex(secIndex, "BOARDNAME"));
            bond.FaceUnit = Theme.NormalizeCurrency(GetString(secRow, GetIndex(secIndex, "FACEUNIT")));
            bond.Currency = bond.FaceUnit;
            bond.BondTypeFull = GetString(secRow, GetIndex(secIndex, "BONDTYPE"));
            bond.BondTypeShort = Theme.ShortBondType(bond.BondTypeFull);
            bond.BondSubType = GetString(secRow, GetIndex(secIndex, "BONDSUBTYPE"));
            bond.IsAmortizing =
                ContainsText(bond.BondTypeFull, "\u0430\u043c\u043e\u0440\u0442\u0438\u0437\u0438\u0440\u0443") ||
                ContainsText(bond.BondSubType, "\u0430\u043c\u043e\u0440\u0442\u0438\u0437\u0438\u0440\u0443") ||
                string.Equals(bond.BondTypeShort, "\u0410\u043c\u043e\u0440\u0442\u0438\u0437.", StringComparison.Ordinal);
            bond.Sector = GetString(secRow, GetIndex(secIndex, "SECTORID"));
            bond.Status = GetString(secRow, GetIndex(secIndex, "STATUS"));
            bond.Remarks = GetString(secRow, GetIndex(secIndex, "REMARKS"));

            bond.Decimals = GetInt(secRow, GetIndex(secIndex, "DECIMALS"));
            bond.LotSize = GetInt(secRow, GetIndex(secIndex, "LOTSIZE"));
            bond.FaceValue = GetDouble(secRow, GetIndex(secIndex, "FACEVALUE"));
            if (bond.FaceValue <= 0)
            {
                bond.FaceValue = 1000.0;
            }
            bond.IssueSize = GetLong(secRow, GetIndex(secIndex, "ISSUESIZE"));
            bond.CouponPercent = GetDouble(secRow, GetIndex(secIndex, "COUPONPERCENT"));
            bond.CouponValue = GetDouble(secRow, GetIndex(secIndex, "COUPONVALUE"));
            bond.CouponPeriod = GetInt(secRow, GetIndex(secIndex, "COUPONPERIOD"));
            bond.AccruedInt = GetDouble(secRow, GetIndex(secIndex, "ACCRUEDINT"));
            bond.PrevPrice = GetDouble(secRow, GetIndex(secIndex, "PREVPRICE"));
            bond.PrevDate = GetDate(secRow, GetIndex(secIndex, "PREVDATE"));
            bond.MatDate = GetDate(secRow, GetIndex(secIndex, "MATDATE"));
            bond.NextCoupon = GetDate(secRow, GetIndex(secIndex, "NEXTCOUPON"));
            bond.OfferDate = GetDate(secRow, GetIndex(secIndex, "OFFERDATE"));
            bond.PutDate = GetDate(secRow, GetIndex(secIndex, "PUTOPTIONDATE"));
            bond.CallDate = GetDate(secRow, GetIndex(secIndex, "CALLOPTIONDATE"));
            bond.BuyBackDate = GetDate(secRow, GetIndex(secIndex, "BUYBACKDATE"));
            bond.HasOffer = bond.OfferDate.HasValue ||
                            bond.PutDate.HasValue ||
                            bond.CallDate.HasValue ||
                            ContainsText(bond.BondSubType, "\u043e\u0444\u0435\u0440\u0442");
            bond.ListLevel = GetInt(secRow, GetIndex(secIndex, "LISTLEVEL"));
            bond.MinStep = GetDouble(secRow, GetIndex(secIndex, "MINSTEP"));

            bond.Bid = GetDouble(mdRow, GetIndex(mdIndex, "BID"));
            bond.Offer = GetDouble(mdRow, GetIndex(mdIndex, "OFFER"));
            bond.Spread = GetDouble(mdRow, GetIndex(mdIndex, "SPREAD"));
            bond.Price = FirstPositive(
                GetDouble(mdRow, GetIndex(mdIndex, "LAST")),
                GetDouble(mdRow, GetIndex(mdIndex, "MARKETPRICE")),
                GetDouble(mdRow, GetIndex(mdIndex, "WAPRICE")),
                GetDouble(mdRow, GetIndex(mdIndex, "LCLOSEPRICE")),
                bond.PrevPrice);
            bond.ChangePercent = GetDouble(mdRow, GetIndex(mdIndex, "LASTCHANGEPRCNT"));
            bond.YieldRaw = GetDouble(mdRow, GetIndex(mdIndex, "YIELD"));
            bond.YieldToOffer = GetDouble(mdRow, GetIndex(mdIndex, "YIELDTOOFFER"));
            bond.ZSpread = GetDouble(mdRow, GetIndex(mdIndex, "ZSPREAD"));
            bond.DurationDays = GetDouble(mdRow, GetIndex(mdIndex, "DURATION"));
            if (bond.DurationDays <= 0)
            {
                bond.DurationDays = GetDouble(mdRow, GetIndex(mdIndex, "CALLOPTIONDURATION"));
            }
            bond.VolumeRub = FirstPositive(
                GetDouble(mdRow, GetIndex(mdIndex, "VALTODAY_RUR")),
                GetDouble(mdRow, GetIndex(mdIndex, "VALTODAY")));
            bond.Trades = GetInt(mdRow, GetIndex(mdIndex, "NUMTRADES"));
            bond.TradingStatus = GetString(mdRow, GetIndex(mdIndex, "TRADINGSTATUS"));
            bond.UpdateTime = GetString(mdRow, GetIndex(mdIndex, "UPDATETIME"));
            bond.SysTime = GetDateTime(mdRow, GetIndex(mdIndex, "SYSTIME"));

            if (bond.ChangePercent == 0 && bond.Price > 0 && bond.PrevPrice > 0)
            {
                bond.ChangePercent = (bond.Price - bond.PrevPrice) / bond.PrevPrice * 100.0;
            }

            bond.Yield = PickYield(bond, mdRow, mdIndex);
            bond.IsTraded = bond.Trades > 0 ||
                            bond.VolumeRub > 0 ||
                            bond.Bid > 0 ||
                            bond.Offer > 0;

            return bond;
        }

        private static bool ContainsText(string value, string fragment)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static double PickYield(Bond bond, object[] mdRow, Dictionary<string, int> mdIndex)
        {
            DateTime today = DateTime.Today;
            double yieldToOffer = GetDouble(mdRow, GetIndex(mdIndex, "YIELDTOOFFER"));
            if (bond.OfferDate.HasValue &&
                bond.OfferDate.Value.Date >= today &&
                yieldToOffer > 0 &&
                yieldToOffer < 100)
            {
                bond.YieldNote = "к оферте " + bond.OfferDate.Value.ToString("dd.MM.yyyy", Theme.Ru);
                return yieldToOffer;
            }

            double yield = GetDouble(mdRow, GetIndex(mdIndex, "YIELD"));
            if (yield > 0 && yield < 100)
            {
                return yield;
            }

            double yieldAtWap = GetDouble(mdRow, GetIndex(mdIndex, "YIELDATWAPRICE"));
            if (yieldAtWap > 0 && yieldAtWap < 100)
            {
                return yieldAtWap;
            }

            double closeYield = GetDouble(mdRow, GetIndex(mdIndex, "CLOSEYIELD"));
            if (closeYield > 0 && closeYield < 100)
            {
                return closeYield;
            }

            double yieldAtPrevWap = GetDouble(mdRow, GetIndex(mdIndex, "YIELDATPREVWAPRICE"));
            if (yieldAtPrevWap > 0 && yieldAtPrevWap < 100)
            {
                return yieldAtPrevWap;
            }

            double callYield = GetDouble(mdRow, GetIndex(mdIndex, "CALLOPTIONYIELD"));
            if (callYield > 0 && callYield < 100)
            {
                return callYield;
            }

            double lastCouponYield = GetDouble(mdRow, GetIndex(mdIndex, "YIELDLASTCOUPON"));
            if (lastCouponYield > 0 && lastCouponYield < 100)
            {
                return lastCouponYield;
            }

            if (yield > 0)
            {
                return yield;
            }
            if (yieldAtWap > 0)
            {
                return yieldAtWap;
            }
            return 0;
        }

        private async Task<Dictionary<string, string>> GetOfficialRatingsAsync(CancellationToken cancellationToken)
        {
            TimeSpan ttl = TimeSpan.FromHours(12);
            if (_ratingsCache != null && DateTime.Now - _ratingsCacheTime < ttl)
            {
                return _ratingsCache;
            }

            Dictionary<string, string> stale = _ratingsCache;
            if (stale == null)
            {
                stale = LoadRatingsCacheFile();
            }

            if (stale != null && DateTime.Now - _ratingsCacheTime < ttl)
            {
                _ratingsCache = stale;
                return stale;
            }

            if (_ratingsFetchFailed)
            {
                return stale ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            try
            {
                Dictionary<string, string> fresh = await FetchOfficialRatingsAsync(cancellationToken).ConfigureAwait(false);
                if (fresh.Count > 0)
                {
                    _ratingsCache = fresh;
                    _ratingsCacheTime = DateTime.Now;
                    SaveRatingsCache(fresh);
                    return fresh;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                _ratingsFetchFailed = true;
            }

            if (stale != null && stale.Count > 0)
            {
                _ratingsCache = stale;
                return stale;
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private async Task<Dictionary<string, string>> FetchOfficialRatingsAsync(CancellationToken cancellationToken)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            string firstJson = await GetJsonWithFallbackAsync(BuildRatingsPath(0), cancellationToken).ConfigureAwait(false);
            int total = ParseRatingsPage(firstJson, result);
            if (total <= RatingsPageSize)
            {
                return result;
            }

            List<int> starts = new List<int>();
            for (int start = RatingsPageSize; start < total; start += RatingsPageSize)
            {
                starts.Add(start);
            }

            for (int offset = 0; offset < starts.Count; offset += RatingsPageParallelism)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellationToken);
                }

                int count = Math.Min(RatingsPageParallelism, starts.Count - offset);
                Task<string>[] tasks = new Task<string>[count];
                for (int i = 0; i < count; i++)
                {
                    tasks[i] = GetJsonWithFallbackAsync(BuildRatingsPath(starts[offset + i]), cancellationToken);
                }

                try
                {
                    await Task.WhenAll(tasks).ConfigureAwait(false);
                }
                catch
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw new OperationCanceledException(cancellationToken);
                    }
                }

                for (int i = 0; i < tasks.Length; i++)
                {
                    if (tasks[i].Status != TaskStatus.RanToCompletion)
                    {
                        continue;
                    }
                    try
                    {
                        ParseRatingsPage(tasks[i].Result, result);
                    }
                    catch
                    {
                    }
                }
            }

            return result;
        }

        private static string BuildRatingsPath(int start)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "/iss/apps/infogrid/emission/rates.json?iss.meta=off&iss.json=extended&rates.columns=SECID%2CISIN%2CEMITTER_CREDIT_RATING&lang=ru&sort_column=SECID&sort_order=asc&sec_type=stock_corporate_bond%2Cstock_exchange_bond&start={0}&limit={1}",
                start,
                RatingsPageSize);
        }

        private static int ParseRatingsPage(string json, Dictionary<string, string> target)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 100;

            object[] root = serializer.DeserializeObject(json) as object[];
            if (root == null || root.Length < 2)
            {
                return 0;
            }

            Dictionary<string, object> block = root[1] as Dictionary<string, object>;
            if (block == null)
            {
                return 0;
            }

            int total = 0;
            object cursorValue;
            if (block.TryGetValue("rates.cursor", out cursorValue))
            {
                object[] cursor = cursorValue as object[];
                if (cursor != null && cursor.Length > 0)
                {
                    Dictionary<string, object> first = cursor[0] as Dictionary<string, object>;
                    if (first != null)
                    {
                        object totalValue;
                        if (first.TryGetValue("TOTAL", out totalValue) && totalValue != null)
                        {
                            total = Convert.ToInt32(totalValue, CultureInfo.InvariantCulture);
                        }
                    }
                }
            }

            object ratesValue;
            object[] rows = null;
            if (block.TryGetValue("rates", out ratesValue))
            {
                rows = ratesValue as object[];
            }

            if (rows == null)
            {
                return total;
            }

            for (int i = 0; i < rows.Length; i++)
            {
                Dictionary<string, object> row = rows[i] as Dictionary<string, object>;
                if (row == null)
                {
                    continue;
                }

                string secId = GetDictString(row, "SECID");
                string isin = GetDictString(row, "ISIN");
                string rating = RatingScale.Normalize(GetDictString(row, "EMITTER_CREDIT_RATING"));
                if (rating.Length == 0)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(secId) && !target.ContainsKey(secId))
                {
                    target[secId] = rating;
                }
                if (!string.IsNullOrEmpty(isin) && !target.ContainsKey(isin))
                {
                    target[isin] = rating;
                }
            }

            return total;
        }

        private static string GetDictString(Dictionary<string, object> row, string key)
        {
            object value;
            if (row != null && row.TryGetValue(key, out value) && value != null)
            {
                return Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            }
            return string.Empty;
        }

        private static void ApplyRatings(List<Bond> bonds, Dictionary<string, string> ratings)
        {
            if (bonds == null || ratings == null || ratings.Count == 0)
            {
                return;
            }

            for (int i = 0; i < bonds.Count; i++)
            {
                Bond bond = bonds[i];
                string rating = string.Empty;
                bool found = false;

                if (!string.IsNullOrEmpty(bond.SecId))
                {
                    found = ratings.TryGetValue(bond.SecId, out rating);
                }
                if (!found && !string.IsNullOrEmpty(bond.Isin))
                {
                    found = ratings.TryGetValue(bond.Isin, out rating);
                }

                if (found)
                {
                    bond.Rating = RatingScale.Normalize(rating);
                    bond.RatingIsEstimated = false;
                    bond.RatingRank = RatingScale.Rank(bond.Rating);
                    bond.RatingNote = "Рейтинг эмитента по данным MOEX ISS";
                }
            }
        }

        private string RatingsCachePath()
        {
            return Path.Combine(_cacheDirectory, "ratings_corp.json");
        }

        private Dictionary<string, string> LoadRatingsCacheFile()
        {
            try
            {
                string file = RatingsCachePath();
                if (!File.Exists(file))
                {
                    return null;
                }

                string json = File.ReadAllText(file, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                RatingsCacheFile cache = serializer.Deserialize<RatingsCacheFile>(json);
                if (cache == null || cache.Ratings == null)
                {
                    return null;
                }

                DateTime timestamp;
                if (!string.IsNullOrEmpty(cache.Timestamp) &&
                    DateTime.TryParse(cache.Timestamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp))
                {
                    _ratingsCacheTime = timestamp;
                }

                return new Dictionary<string, string>(cache.Ratings, StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                return null;
            }
        }

        private void SaveRatingsCache(Dictionary<string, string> ratings)
        {
            try
            {
                Directory.CreateDirectory(_cacheDirectory);
                RatingsCacheFile cache = new RatingsCacheFile();
                cache.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                cache.Ratings = new Dictionary<string, string>(ratings);

                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                string json = serializer.Serialize(cache);
                File.WriteAllText(RatingsCachePath(), json, new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private sealed class RatingsCacheFile
        {
            public string Timestamp { get; set; }
            public Dictionary<string, string> Ratings { get; set; }
        }

        private void SaveCache(string boardId, string json)
        {
            try
            {
                Directory.CreateDirectory(_cacheDirectory);
                File.WriteAllText(CachePath(boardId), json, new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private string CachePath(string boardId)
        {
            return Path.Combine(_cacheDirectory, "cache_" + boardId + ".json");
        }

        private static Dictionary<string, object> GetDictionary(Dictionary<string, object> root, string key)
        {
            object value;
            if (root != null && root.TryGetValue(key, out value))
            {
                return value as Dictionary<string, object>;
            }
            return null;
        }

        private static string[] GetColumns(Dictionary<string, object> block)
        {
            object value;
            if (block == null || !block.TryGetValue("columns", out value))
            {
                return new string[0];
            }
            object[] array = value as object[];
            if (array == null)
            {
                return new string[0];
            }
            string[] result = new string[array.Length];
            for (int i = 0; i < array.Length; i++)
            {
                result[i] = Convert.ToString(array[i], CultureInfo.InvariantCulture);
            }
            return result;
        }

        private static List<object[]> GetRows(Dictionary<string, object> block)
        {
            List<object[]> result = new List<object[]>();
            object value;
            if (block == null || !block.TryGetValue("data", out value))
            {
                return result;
            }
            object[] array = value as object[];
            if (array == null)
            {
                return result;
            }
            for (int i = 0; i < array.Length; i++)
            {
                object[] row = array[i] as object[];
                if (row != null)
                {
                    result.Add(row);
                }
            }
            return result;
        }

        private static Dictionary<string, int> BuildIndex(string[] columns)
        {
            Dictionary<string, int> result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < columns.Length; i++)
            {
                if (!result.ContainsKey(columns[i]))
                {
                    result[columns[i]] = i;
                }
            }
            return result;
        }

        private static int GetIndex(Dictionary<string, int> index, string name)
        {
            int value;
            if (index != null && index.TryGetValue(name, out value))
            {
                return value;
            }
            return -1;
        }

        private static object GetValue(object[] row, int index)
        {
            if (row == null || index < 0 || index >= row.Length)
            {
                return null;
            }
            return row[index];
        }

        private static string GetString(object[] row, int index)
        {
            object value = GetValue(row, index);
            if (value == null)
            {
                return string.Empty;
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
        }

        private static double GetDouble(object[] row, int index)
        {
            object value = GetValue(row, index);
            if (value == null)
            {
                return 0;
            }
            if (value is double)
            {
                return (double)value;
            }
            if (value is float)
            {
                return (float)value;
            }
            if (value is decimal)
            {
                return (double)(decimal)value;
            }
            if (value is long)
            {
                return (long)value;
            }
            if (value is int)
            {
                return (int)value;
            }
            string text = Convert.ToString(value, CultureInfo.InvariantCulture);
            double parsed;
            if (double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            if (double.TryParse(text, NumberStyles.Any, Theme.Ru, out parsed))
            {
                return parsed;
            }
            return 0;
        }

        private static int GetInt(object[] row, int index)
        {
            return (int)Math.Round(GetDouble(row, index));
        }

        private static long GetLong(object[] row, int index)
        {
            return (long)Math.Round(GetDouble(row, index));
        }

        private static DateTime? GetDate(object[] row, int index)
        {
            string text = GetString(row, index);
            if (string.IsNullOrEmpty(text) || text.StartsWith("0000", StringComparison.Ordinal))
            {
                return null;
            }
            DateTime value;
            if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
            {
                return value;
            }
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
            {
                return value;
            }
            return null;
        }

        private static DateTime? GetDateTime(object[] row, int index)
        {
            string text = GetString(row, index);
            if (string.IsNullOrEmpty(text) || text.StartsWith("0000", StringComparison.Ordinal))
            {
                return null;
            }
            DateTime value;
            if (DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
            {
                return value;
            }
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
            {
                return value;
            }
            return null;
        }

        private static double FirstPositive(params double[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] > 0)
                {
                    return values[i];
                }
            }
            return 0;
        }

        public void Dispose()
        {
            _http.Dispose();
            _httpProxy.Dispose();
        }
    }
}
