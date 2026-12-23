/* MOS Bond Screener - web app
 * Data source: MOEX ISS (iss.moex.com)
 * Web version: MOEX ISS data with live WebSocket updates.
 */
(() => {
  'use strict';

  // -------------------------
  // Utilities / formatting
  // -------------------------
  const RU = 'ru-RU';
  const TODAY = () => {
    const d = new Date();
    return new Date(d.getFullYear(), d.getMonth(), d.getDate());
  };

  function clamp(v, min, max) { return v < min ? min : (v > max ? max : v); }
  function isFiniteNum(v) { return typeof v === 'number' && isFinite(v); }

  function parseNum(text) {
    if (text == null) return NaN;
    let s = String(text).trim();
    if (!s) return NaN;
    s = s.replace(/[\s\u00A0%\u20BD$]/g, '').replace(',', '.');
    const n = Number(s);
    return isFinite(n) ? n : NaN;
  }

  function fmtNum(v, digits = 2) {
    if (!isFiniteNum(v)) return '—';
    return v.toLocaleString(RU, { minimumFractionDigits: digits, maximumFractionDigits: digits });
  }
  function fmtInt(v) {
    if (!isFiniteNum(v)) return '—';
    return Math.round(v).toLocaleString(RU);
  }
  function fmtPrice(v) {
    if (!isFiniteNum(v) || v <= 0) return '—';
    return v.toLocaleString(RU, { minimumFractionDigits: v < 10 ? 3 : 2, maximumFractionDigits: v < 10 ? 3 : 2 });
  }
  function fmtPct(v, digits = 2) {
    if (!isFiniteNum(v) || v === 0) return '—';
    return v.toLocaleString(RU, { minimumFractionDigits: digits, maximumFractionDigits: digits }) + '%';
  }
  function fmtPctSigned(v, digits = 2) {
    if (!isFiniteNum(v) || v === 0) return '0,00%';
    const sign = v > 0 ? '+' : '';
    return sign + v.toLocaleString(RU, { minimumFractionDigits: digits, maximumFractionDigits: digits }) + '%';
  }
  function fmtMoney0(v) {
    if (!isFiniteNum(v) || Math.abs(v) < 0.0001) return '—';
    return Math.round(v).toLocaleString(RU) + '\u00A0₽';
  }
  function fmtMoney2(v) {
    if (!isFiniteNum(v) || v <= 0) return '—';
    return v.toLocaleString(RU, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + '\u00A0₽';
  }
  function fmtCompactMoney(v) {
    if (!isFiniteNum(v) || v <= 0) return '—';
    if (v >= 1e9) return (v / 1e9).toLocaleString(RU, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' млрд';
    if (v >= 1e6) return (v / 1e6).toLocaleString(RU, { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + ' млн';
    if (v >= 1e3) return (v / 1e3).toLocaleString(RU, { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + ' тыс';
    return Math.round(v).toLocaleString(RU);
  }
  function fmtDate(d) {
    if (!(d instanceof Date) || isNaN(d)) return '—';
    const dd = String(d.getDate()).padStart(2, '0');
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    return dd + '.' + mm + '.' + d.getFullYear();
  }
  function fmtDateTime(d) {
    if (!(d instanceof Date) || isNaN(d)) return '—';
    const dd = String(d.getDate()).padStart(2, '0');
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const hh = String(d.getHours()).padStart(2, '0');
    const mi = String(d.getMinutes()).padStart(2, '0');
    return dd + '.' + mm + '.' + d.getFullYear() + ' ' + hh + ':' + mi;
  }
  function fmtYears(y) {
    if (!isFiniteNum(y) || y <= 0) return '—';
    const digits = y < 1 ? 2 : 1;
    return y.toLocaleString(RU, { minimumFractionDigits: digits, maximumFractionDigits: digits }) + ' г.';
  }

  function parseDate(text) {
    if (!text) return null;
    const s = String(text).trim();
    if (!s || s.startsWith('0000')) return null;
    // yyyy-mm-dd or yyyy-mm-dd hh:mm:ss
    const m = s.match(/^(\d{4})-(\d{2})-(\d{2})(?:[ T](\d{2}):(\d{2}):(\d{2}))?/);
    if (m) {
      const y = +m[1], mo = +m[2] - 1, da = +m[3];
      const hh = m[4] ? +m[4] : 0, mi = m[5] ? +m[5] : 0, ss = m[6] ? +m[6] : 0;
      const d = new Date(y, mo, da, hh, mi, ss);
      return isNaN(d) ? null : d;
    }
    const d = new Date(s);
    return isNaN(d) ? null : d;
  }

  function containsText(value, fragment) {
    return !!value && String(value).toLowerCase().indexOf(String(fragment).toLowerCase()) >= 0;
  }

  function normalizeCurrency(faceUnit) {
    if (!faceUnit) return 'RUB';
    const v = String(faceUnit).trim().toUpperCase();
    if (v === 'SUR' || v === 'RUB' || v === 'RUR') return 'RUB';
    return v;
  }

  function shortBondType(fullType) {
    if (!fullType) return 'Проч.';
    const v = String(fullType).toLowerCase();
    if (v.includes('плавающ')) return 'Флоатер';
    if (v.includes('амортиз')) return 'Амортиз.';
    if (v.includes('индексир') || v.includes('линкер')) return 'Линкер';
    if (v.includes('дисконт')) return 'Дисконт';
    if (v.includes('фиксирован')) return 'Фикс.';
    return 'Проч.';
  }

  function escapeHtml(s) {
    return String(s == null ? '' : s)
      .replace(/&/g, '&amp;').replace(/</g, '&lt;')
      .replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  }

  function downloadText(filename, text, mime) {
    const blob = new Blob([text], { type: mime || 'text/plain;charset=utf-8' });
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    setTimeout(() => { URL.revokeObjectURL(a.href); a.remove(); }, 0);
  }

  function debounce(fn, ms) {
    let t = null;
    return function (...args) {
      clearTimeout(t);
      t = setTimeout(() => fn.apply(this, args), ms);
    };
  }
  // -------------------------
  // Rating scale
  // -------------------------
  const RatingScale = (() => {
    const levels = [
      'AAA','AA+','AA','AA-','A+','A','A-',
      'BBB+','BBB','BBB-','BB+','BB','BB-',
      'B+','B','B-','CCC+','CCC','CCC-','CC','C','D'
    ];
    const ranks = {};
    for (let i = 0; i < levels.length; i++) ranks[levels[i]] = levels.length - i;

    const filterLevels = [
      'без','D','C','CC','CCC-','CCC','CCC+','B-','B','B+',
      'BB-','BB','BB+','BBB-','BBB','BBB+','A-','A','A+','AA-','AA','AA+','AAA'
    ];

    function normalize(raw) {
      if (!raw) return '';
      let v = String(raw).trim().toUpperCase();
      if (!v) return '';
      if (v.includes('ОТОЗВАН') || v === 'NR' || v === 'НЕТ' || v === '-' || v === '—' || v === 'N/A') return '';
      v = v.replace(/[\(\[].*?[\)\]]/g, '');
      v = v.replace(/\|.*?\|/g, '');
      v = v.replace(/\s+/g, '');
      const m = v.match(/(AAA|AA\+|AA-|AA|A\+|A-|A|BBB\+|BBB-|BBB|BB\+|BB-|BB|B\+|B-|B|CCC\+|CCC-|CCC|CC|C|D)/);
      if (!m) return '';
      const rating = m[1];
      return Object.prototype.hasOwnProperty.call(ranks, rating) ? rating : '';
    }

    function rank(rating) {
      if (!rating) return 0;
      return ranks[rating] || 0;
    }

    function group(rating) {
      const v = normalize(rating);
      if (!v) return '';
      if (v.startsWith('CCC')) return 'CCC';
      if (v.startsWith('CC') || v === 'C' || v === 'D') return 'CC/C';
      return v.substring(0, 1);
    }

    function groupBounds(g) {
      if (!g || g === 'без' || g === 'Без' || g.toLowerCase() === 'без рейтинга') return { min: 0, max: 0, ok: true };
      const map = {
        'CC/C': [1,3], 'CCC': [4,6], 'B': [7,9], 'BB': [10,12],
        'BBB': [13,15], 'A': [16,18], 'AA': [19,21], 'AAA': [22,22]
      };
      const b = map[g];
      if (!b) return { min: 0, max: 0, ok: false };
      return { min: b[0], max: b[1], ok: true };
    }

    function fromSpread(zSpread) {
      if (zSpread <= 0.0) return 'AAA';
      if (zSpread <= 0.5) return 'AA+';
      if (zSpread <= 1.0) return 'AA';
      if (zSpread <= 1.5) return 'AA-';
      if (zSpread <= 2.0) return 'A+';
      if (zSpread <= 2.5) return 'A';
      if (zSpread <= 3.0) return 'A-';
      if (zSpread <= 3.5) return 'BBB+';
      if (zSpread <= 4.0) return 'BBB';
      if (zSpread <= 5.0) return 'BBB-';
      if (zSpread <= 6.0) return 'BB+';
      if (zSpread <= 7.5) return 'BB';
      if (zSpread <= 9.0) return 'BB-';
      if (zSpread <= 11.0) return 'B+';
      if (zSpread <= 14.0) return 'B';
      if (zSpread <= 18.0) return 'B-';
      if (zSpread <= 24.0) return 'CCC+';
      if (zSpread <= 30.0) return 'CCC';
      if (zSpread <= 40.0) return 'CCC-';
      if (zSpread <= 55.0) return 'CC';
      return 'C';
    }

    function fromYield(yieldVal) {
      if (yieldVal <= 8.0) return 'AAA';
      if (yieldVal <= 9.0) return 'AA+';
      if (yieldVal <= 10.0) return 'AA';
      if (yieldVal <= 11.0) return 'AA-';
      if (yieldVal <= 12.0) return 'A+';
      if (yieldVal <= 13.0) return 'A';
      if (yieldVal <= 14.0) return 'A-';
      if (yieldVal <= 15.5) return 'BBB+';
      if (yieldVal <= 17.0) return 'BBB';
      if (yieldVal <= 19.0) return 'BBB-';
      if (yieldVal <= 21.0) return 'BB+';
      if (yieldVal <= 24.0) return 'BB';
      if (yieldVal <= 27.0) return 'BB-';
      if (yieldVal <= 30.0) return 'B+';
      if (yieldVal <= 34.0) return 'B';
      if (yieldVal <= 38.0) return 'B-';
      if (yieldVal <= 45.0) return 'CCC+';
      if (yieldVal <= 55.0) return 'CCC';
      if (yieldVal <= 65.0) return 'CCC-';
      if (yieldVal <= 80.0) return 'CC';
      return 'C';
    }

    function estimate(zSpread, yieldVal) {
      if (zSpread > 0.0) return fromSpread(zSpread);
      if (yieldVal > 0) return fromYield(yieldVal);
      return '';
    }

    return { levels, filterLevels, normalize, rank, group, groupBounds, fromSpread, fromYield, estimate };
  })();
  // -------------------------
  // ISS client (MOEX)
  // -------------------------
  const IssClient = (() => {
    const BASE = 'https://iss.moex.com';
    const RATINGS_PAGE = 100;
    const RATINGS_PAR = 6;

    function toNum(v) {
      if (v == null || v === '') return 0;
      if (typeof v === 'number') return isFinite(v) ? v : 0;
      const n = Number(String(v).replace(',', '.'));
      return isFinite(n) ? n : 0;
    }
    function toInt(v) { return Math.round(toNum(v)); }
    function toLong(v) { return Math.round(toNum(v)); }
    function toStr(v) { return v == null ? '' : String(v).trim(); }

    function getColIndex(columns) {
      const map = Object.create(null);
      for (let i = 0; i < columns.length; i++) {
        const k = String(columns[i]).toUpperCase();
        if (!(k in map)) map[k] = i;
      }
      return map;
    }
    function gi(index, name) { const i = index[name.toUpperCase()]; return i == null ? -1 : i; }
    function gv(row, idx) { return (!row || idx < 0 || idx >= row.length) ? null : row[idx]; }
    function gs(row, idx) { return toStr(gv(row, idx)); }
    function gn(row, idx) { return toNum(gv(row, idx)); }
    function gint(row, idx) { return toInt(gv(row, idx)); }
    function glong(row, idx) { return toLong(gv(row, idx)); }
    function gd(row, idx) { return parseDate(gs(row, idx)); }

    function firstPositive(...vals) {
      for (const v of vals) if (v > 0) return v;
      return 0;
    }

    function pickYield(bond, mdRow, mdIndex) {
      const yOffer = gn(mdRow, gi(mdIndex, 'YIELDTOOFFER'));
      const today = TODAY();
      if (bond.offerDate && bond.offerDate >= today && yOffer > 0 && yOffer < 100) {
        bond.yieldNote = 'к оферте ' + fmtDate(bond.offerDate);
        return yOffer;
      }
      const y = gn(mdRow, gi(mdIndex, 'YIELD'));
      if (y > 0 && y < 100) return y;
      const yWap = gn(mdRow, gi(mdIndex, 'YIELDATWAPRICE'));
      if (yWap > 0 && yWap < 100) return yWap;
      const yClose = gn(mdRow, gi(mdIndex, 'CLOSEYIELD'));
      if (yClose > 0 && yClose < 100) return yClose;
      const yPrevWap = gn(mdRow, gi(mdIndex, 'YIELDATPREVWAPRICE'));
      if (yPrevWap > 0 && yPrevWap < 100) return yPrevWap;
      const yCall = gn(mdRow, gi(mdIndex, 'CALLOPTIONYIELD'));
      if (yCall > 0 && yCall < 100) return yCall;
      const yLastCoupon = gn(mdRow, gi(mdIndex, 'YIELDLASTCOUPON'));
      if (yLastCoupon > 0 && yLastCoupon < 100) return yLastCoupon;
      if (y > 0) return y;
      if (yWap > 0) return yWap;
      return 0;
    }

    function parseBond(secRow, mdRow, secIndex, mdIndex, section, boardId) {
      const bond = {
        section,
        boardId,
        secId: gs(secRow, gi(secIndex, 'SECID')),
        shortName: gs(secRow, gi(secIndex, 'SHORTNAME')),
        secName: gs(secRow, gi(secIndex, 'SECNAME')),
        isin: gs(secRow, gi(secIndex, 'ISIN')),
        regNumber: gs(secRow, gi(secIndex, 'REGNUMBER')),
        boardName: gs(secRow, gi(secIndex, 'BOARDNAME')),
        faceUnit: normalizeCurrency(gs(secRow, gi(secIndex, 'FACEUNIT'))),
        currency: '',
        bondTypeFull: gs(secRow, gi(secIndex, 'BONDTYPE')),
        bondTypeShort: '',
        bondSubType: gs(secRow, gi(secIndex, 'BONDSUBTYPE')),
        sector: gs(secRow, gi(secIndex, 'SECTORID')),
        tradingStatus: '',
        status: gs(secRow, gi(secIndex, 'STATUS')),
        remarks: gs(secRow, gi(secIndex, 'REMARKS')),
        rating: '',
        ratingNote: '',
        ratingIsEstimated: false,
        ratingRank: 0,
        price: 0, prevPrice: 0, changePercent: 0, yield: 0, yieldRaw: 0, yieldToOffer: 0,
        yieldNote: '',
        zSpread: 0, durationDays: 0, couponPercent: 0, couponValue: 0, couponPeriod: 0,
        accruedInt: 0, faceValue: 0, volumeRub: 0, bid: 0, offer: 0, spread: 0, minStep: 0,
        trades: 0, listLevel: 0, lotSize: 0, decimals: 0, issueSize: 0,
        matDate: null, nextCoupon: null, offerDate: null, putDate: null, callDate: null, buyBackDate: null, prevDate: null, sysTime: null,
        updateTime: '',
        isTraded: false, isAmortizing: false, hasOffer: false, isTop: false,
        score: 0, topReason: '', scoreDetails: '',
        totalReturnPercent: 0, totalReturnAnnual: 0, couponsLeft: 0, maturityYears: 0
      };

      if (!bond.shortName) bond.shortName = bond.secId;
      bond.currency = bond.faceUnit;
      bond.bondTypeShort = shortBondType(bond.bondTypeFull);
      bond.isAmortizing = containsText(bond.bondTypeFull, 'амортиз') ||
        containsText(bond.bondSubType, 'амортиз') ||
        bond.bondTypeShort === 'Амортиз.';
      bond.decimals = gint(secRow, gi(secIndex, 'DECIMALS'));
      bond.lotSize = gint(secRow, gi(secIndex, 'LOTSIZE'));
      bond.faceValue = gn(secRow, gi(secIndex, 'FACEVALUE')) || 1000;
      bond.issueSize = glong(secRow, gi(secIndex, 'ISSUESIZE'));
      bond.couponPercent = gn(secRow, gi(secIndex, 'COUPONPERCENT'));
      bond.couponValue = gn(secRow, gi(secIndex, 'COUPONVALUE'));
      bond.couponPeriod = gint(secRow, gi(secIndex, 'COUPONPERIOD'));
      bond.accruedInt = gn(secRow, gi(secIndex, 'ACCRUEDINT'));
      bond.prevPrice = gn(secRow, gi(secIndex, 'PREVPRICE'));
      bond.prevDate = gd(secRow, gi(secIndex, 'PREVDATE'));
      bond.matDate = gd(secRow, gi(secIndex, 'MATDATE'));
      bond.nextCoupon = gd(secRow, gi(secIndex, 'NEXTCOUPON'));
      bond.offerDate = gd(secRow, gi(secIndex, 'OFFERDATE'));
      bond.putDate = gd(secRow, gi(secIndex, 'PUTOPTIONDATE'));
      bond.callDate = gd(secRow, gi(secIndex, 'CALLOPTIONDATE'));
      bond.buyBackDate = gd(secRow, gi(secIndex, 'BUYBACKDATE'));
      bond.hasOffer = !!(bond.offerDate || bond.putDate || bond.callDate || containsText(bond.bondSubType, 'оферт'));
      bond.listLevel = gint(secRow, gi(secIndex, 'LISTLEVEL'));
      bond.minStep = gn(secRow, gi(secIndex, 'MINSTEP'));

      bond.bid = gn(mdRow, gi(mdIndex, 'BID'));
      bond.offer = gn(mdRow, gi(mdIndex, 'OFFER'));
      bond.spread = gn(mdRow, gi(mdIndex, 'SPREAD'));
      bond.price = firstPositive(
        gn(mdRow, gi(mdIndex, 'LAST')),
        gn(mdRow, gi(mdIndex, 'MARKETPRICE')),
        gn(mdRow, gi(mdIndex, 'WAPRICE')),
        gn(mdRow, gi(mdIndex, 'LCLOSEPRICE')),
        bond.prevPrice
      );
      bond.changePercent = gn(mdRow, gi(mdIndex, 'LASTCHANGEPRCNT'));
      bond.yieldRaw = gn(mdRow, gi(mdIndex, 'YIELD'));
      bond.yieldToOffer = gn(mdRow, gi(mdIndex, 'YIELDTOOFFER'));
      bond.zSpread = gn(mdRow, gi(mdIndex, 'ZSPREAD'));
      bond.durationDays = gn(mdRow, gi(mdIndex, 'DURATION'));
      if (bond.durationDays <= 0) bond.durationDays = gn(mdRow, gi(mdIndex, 'CALLOPTIONDURATION'));
      bond.volumeRub = firstPositive(gn(mdRow, gi(mdIndex, 'VALTODAY_RUR')), gn(mdRow, gi(mdIndex, 'VALTODAY')));
      bond.trades = gint(mdRow, gi(mdIndex, 'NUMTRADES'));
      bond.tradingStatus = gs(mdRow, gi(mdIndex, 'TRADINGSTATUS'));
      bond.updateTime = gs(mdRow, gi(mdIndex, 'UPDATETIME'));
      bond.sysTime = parseDate(gs(mdRow, gi(mdIndex, 'SYSTIME')));

      if (bond.changePercent === 0 && bond.price > 0 && bond.prevPrice > 0) {
        bond.changePercent = (bond.price - bond.prevPrice) / bond.prevPrice * 100;
      }
      bond.yield = pickYield(bond, mdRow, mdIndex);
      bond.isTraded = bond.trades > 0 || bond.volumeRub > 0 || bond.bid > 0 || bond.offer > 0;
      return bond;
    }

    function parseBoard(json, boardId, section) {
      const root = typeof json === 'string' ? JSON.parse(json) : json;
      if (!root || typeof root !== 'object') throw new Error('Не удалось разобрать JSON от ISS MOEX.');
      const secBlock = root.securities;
      const mdBlock = root.marketdata;
      if (!secBlock) throw new Error('В ответе ISS нет блока securities.');

      const secColumns = (secBlock.columns || []).map(String);
      const mdColumns = mdBlock && mdBlock.columns ? mdBlock.columns.map(String) : [];
      const secIndex = getColIndex(secColumns);
      const mdIndex = getColIndex(mdColumns);
      const secRows = Array.isArray(secBlock.data) ? secBlock.data : [];
      const mdRows = mdBlock && Array.isArray(mdBlock.data) ? mdBlock.data : [];

      const mdSecIdIdx = gi(mdIndex, 'SECID');
      const marketBySec = new Map();
      for (const row of mdRows) {
        const id = gs(row, mdSecIdIdx);
        if (id) marketBySec.set(id, row);
      }

      const secIdIdx = gi(secIndex, 'SECID');
      const boardIdx = gi(secIndex, 'BOARDID');
      const out = [];
      for (const secRow of secRows) {
        const secId = gs(secRow, secIdIdx);
        if (!secId) continue;
        const rowBoard = gs(secRow, boardIdx);
        if (rowBoard && rowBoard.toUpperCase() !== boardId.toUpperCase()) continue;
        const mdRow = marketBySec.get(secId) || null;
        out.push(parseBond(secRow, mdRow, secIndex, mdIndex, section, boardId));
      }
      return out;
    }

    async function fetchJson(url, timeoutMs = 20000) {
      const ctrl = new AbortController();
      const t = setTimeout(() => ctrl.abort(), timeoutMs);
      try {
        const res = await fetch(url, { signal: ctrl.signal, headers: { 'Accept': 'application/json' } });
        if (!res.ok) throw new Error('HTTP ' + res.status);
        const text = await res.text();
        const trimmed = text.trimStart();
        if (!trimmed || (trimmed[0] !== '{' && trimmed[0] !== '[')) throw new Error('ISS вернул не JSON');
        return JSON.parse(text);
      } finally {
        clearTimeout(t);
      }
    }

    async function loadBoard(boardId, section) {
      const url = BASE + '/iss/engines/stock/markets/bonds/boards/' + encodeURIComponent(boardId) +
        '/securities.json?iss.meta=off&iss.only=securities,marketdata&lang=ru';
      const json = await fetchJson(url);
      const bonds = parseBoard(json, boardId, section);
      saveCache(boardId, json);
      return bonds;
    }
    function cacheKey(boardId) { return 'mosbond_cache_' + boardId; }
    function ratingsCacheKey() { return 'mosbond_ratings_corp'; }

    function saveCache(boardId, jsonObj) {
      try {
        localStorage.setItem(cacheKey(boardId), JSON.stringify({
          ts: Date.now(),
          data: jsonObj
        }));
      } catch (_) { /* ignore quota */ }
    }

    function loadCache(boardId, section, maxAgeMs) {
      try {
        const raw = localStorage.getItem(cacheKey(boardId));
        if (!raw) return null;
        const obj = JSON.parse(raw);
        if (!obj || !obj.data) return null;
        if (maxAgeMs && Date.now() - (obj.ts || 0) > maxAgeMs) return null;
        const bonds = parseBoard(obj.data, boardId, section);
        if (!bonds.length) return null;
        return { bonds, ts: obj.ts || 0 };
      } catch (_) {
        return null;
      }
    }

    function saveRatingsCache(mapObj) {
      try {
        localStorage.setItem(ratingsCacheKey(), JSON.stringify({ ts: Date.now(), ratings: mapObj }));
      } catch (_) {}
    }

    function loadRatingsCache(maxAgeMs) {
      try {
        const raw = localStorage.getItem(ratingsCacheKey());
        if (!raw) return null;
        const obj = JSON.parse(raw);
        if (!obj || !obj.ratings) return null;
        if (maxAgeMs && Date.now() - (obj.ts || 0) > maxAgeMs) return null;
        return { ratings: obj.ratings, ts: obj.ts || 0 };
      } catch (_) {
        return null;
      }
    }

    function applyRatings(bonds, ratingsMap) {
      if (!bonds || !ratingsMap) return;
      for (const bond of bonds) {
        let rating = '';
        let found = false;
        if (bond.secId && ratingsMap[bond.secId]) { rating = ratingsMap[bond.secId]; found = true; }
        if (!found && bond.isin && ratingsMap[bond.isin]) { rating = ratingsMap[bond.isin]; found = true; }
        if (found) {
          bond.rating = RatingScale.normalize(rating);
          bond.ratingIsEstimated = false;
          bond.ratingRank = RatingScale.rank(bond.rating);
          bond.ratingNote = 'Рейтинг эмитента по данным MOEX ISS';
        }
      }
    }

    async function fetchRatings() {
      const cached = loadRatingsCache(12 * 60 * 60 * 1000);
      if (cached && cached.ratings) return cached.ratings;

      const stale = loadRatingsCache(Infinity);
      try {
        const result = Object.create(null);
        const firstUrl = BASE + '/iss/apps/infogrid/emission/rates.json?iss.meta=off&iss.json=extended&rates.columns=SECID%2CISIN%2CEMITTER_CREDIT_RATING&lang=ru&sort_column=SECID&sort_order=asc&sec_type=stock_corporate_bond%2Cstock_exchange_bond&start=0&limit=' + RATINGS_PAGE;
        const first = await fetchJson(firstUrl);
        const total = parseRatingsPage(first, result);
        if (total > RATINGS_PAGE) {
          const starts = [];
          for (let s = RATINGS_PAGE; s < total; s += RATINGS_PAGE) starts.push(s);
          for (let i = 0; i < starts.length; i += RATINGS_PAR) {
            const chunk = starts.slice(i, i + RATINGS_PAR);
            const pages = await Promise.all(chunk.map(start => {
              const url = BASE + '/iss/apps/infogrid/emission/rates.json?iss.meta=off&iss.json=extended&rates.columns=SECID%2CISIN%2CEMITTER_CREDIT_RATING&lang=ru&sort_column=SECID&sort_order=asc&sec_type=stock_corporate_bond%2Cstock_exchange_bond&start=' + start + '&limit=' + RATINGS_PAGE;
              return fetchJson(url).catch(() => null);
            }));
            for (const p of pages) {
              if (p) { try { parseRatingsPage(p, result); } catch (_) {} }
            }
          }
        }
        if (Object.keys(result).length > 0) {
          saveRatingsCache(result);
          return result;
        }
      } catch (_) {
        // fall back to stale cache
      }
      return (stale && stale.ratings) ? stale.ratings : Object.create(null);
    }

    function parseRatingsPage(json, target) {
      const root = typeof json === 'string' ? JSON.parse(json) : json;
      if (!Array.isArray(root) || root.length < 2) return 0;
      const block = root[1];
      if (!block || typeof block !== 'object') return 0;

      let total = 0;
      const cursor = block['rates.cursor'];
      if (Array.isArray(cursor) && cursor[0] && cursor[0].TOTAL != null) {
        total = Number(cursor[0].TOTAL) || 0;
      }
      const rows = block.rates;
      if (!Array.isArray(rows)) return total;
      for (const row of rows) {
        if (!row || typeof row !== 'object') continue;
        const secId = toStr(row.SECID);
        const isin = toStr(row.ISIN);
        const rating = RatingScale.normalize(toStr(row.EMITTER_CREDIT_RATING));
        if (!rating) continue;
        if (secId && !target[secId]) target[secId] = rating;
        if (isin && !target[isin]) target[isin] = rating;
      }
      return total;
    }

    return { loadBoard, loadCache, fetchRatings, applyRatings, parseBoard };
  })();
  // -------------------------
  // Analyzer
  // -------------------------
  const Analyzer = (() => {
    function computeHoldReturn(bond) {
      bond.totalReturnPercent = 0;
      bond.totalReturnAnnual = 0;
      bond.couponsLeft = 0;
      bond.maturityYears = 0;
      if (!bond.matDate || !(bond.price > 0) || !(bond.faceValue > 0)) return;

      const today = TODAY();
      const maturity = new Date(bond.matDate.getFullYear(), bond.matDate.getMonth(), bond.matDate.getDate());
      const days = (maturity - today) / 86400000;
      if (days <= 30) return;

      const years = days / 365.25;
      const purchase = (bond.price / 100) * bond.faceValue + Math.max(0, bond.accruedInt || 0);
      if (purchase <= 0) return;

      const period = (bond.couponPeriod > 10) ? bond.couponPeriod : 365;
      let firstCoupon;
      if (bond.nextCoupon && bond.nextCoupon > today) {
        firstCoupon = new Date(bond.nextCoupon.getFullYear(), bond.nextCoupon.getMonth(), bond.nextCoupon.getDate());
      } else {
        firstCoupon = new Date(today.getTime() + period * 86400000);
      }

      let couponValue = bond.couponValue || 0;
      if (couponValue <= 0 && bond.couponPercent > 0) {
        couponValue = (bond.couponPercent / 100) * bond.faceValue * period / 365.25;
      }

      let coupons = 0;
      if (couponValue > 0 && firstCoupon <= maturity) {
        let date = new Date(firstCoupon.getTime());
        while (date <= maturity && coupons < 240) {
          coupons++;
          date = new Date(date.getTime() + period * 86400000);
        }
      }

      const received = coupons * couponValue + bond.faceValue;
      const profit = received - purchase;
      bond.maturityYears = years;
      bond.couponsLeft = coupons;
      bond.totalReturnPercent = (profit / purchase) * 100;
      const growth = 1 + profit / purchase;
      if (growth > 0) {
        bond.totalReturnAnnual = (Math.pow(growth, 1 / years) - 1) * 100;
      }
    }

    function score(bonds) {
      if (!bonds) return;
      for (const bond of bonds) {
        bond.isTop = false;
        bond.topReason = '';
        bond.score = 0;
        bond.scoreDetails = 'ТОП выбирается по доходности среди бумаг, прошедших фильтры.';
        computeHoldReturn(bond);
      }
    }

    function assignRatings(bonds, section) {
      if (!bonds) return;
      for (const bond of bonds) {
        const official = bond.ratingIsEstimated ? '' : RatingScale.normalize(bond.rating);
        if (official) {
          bond.rating = official;
          bond.ratingIsEstimated = false;
          bond.ratingRank = RatingScale.rank(official);
          if (!bond.ratingNote) bond.ratingNote = 'Рейтинг эмитента по данным MOEX ISS';
          continue;
        }
        bond.rating = '';
        bond.ratingRank = 0;
        bond.ratingIsEstimated = false;

        if (section !== 'corp') {
          bond.ratingNote = '';
          continue;
        }

        const estimated = RatingScale.estimate(bond.zSpread || 0, bond.yield || 0);
        if (!estimated) {
          bond.ratingNote = 'Нет данных для оценки рейтинга';
          continue;
        }
        bond.rating = estimated;
        bond.ratingIsEstimated = true;
        bond.ratingRank = RatingScale.rank(estimated);
        if (bond.zSpread > 0) {
          bond.ratingNote = 'Расчётная оценка по Z-спреду ' + fmtNum(bond.zSpread, 2) + '%';
        } else {
          bond.ratingNote = 'Расчётная оценка по доходности ' + fmtNum(bond.yield, 2) + '%';
        }
      }
    }

    function median(values) {
      if (!values.length) return 0;
      const a = values.slice().sort((x, y) => x - y);
      const mid = Math.floor(a.length / 2);
      return a.length % 2 === 1 ? a[mid] : (a[mid - 1] + a[mid]) / 2;
    }

    function rankMap(list, selector, higherIsBetter) {
      const result = new Map();
      const values = [];
      for (const b of list) {
        const v = selector(b);
        if (isFiniteNum(v)) values.push({ b, v });
      }
      values.sort((a, b) => a.v - b.v);
      const count = values.length;
      let index = 0;
      while (index < count) {
        let last = index;
        while (last + 1 < count && values[last + 1].v === values[index].v) last++;
        const middle = (index + last) / 2;
        const percentile = count <= 1 ? 1 : middle / (count - 1);
        const value = higherIsBetter ? percentile : (1 - percentile);
        for (let k = index; k <= last; k++) result.set(values[k].b, value);
        index = last + 1;
      }
      return result;
    }

    function getRank(ranks, bond, fallback) {
      return ranks.has(bond) ? ranks.get(bond) : fallback;
    }

    function yieldMetric(bond) { return Math.max(bond.yield || 0, 0); }
    function returnMetric(bond) { return Math.min(Math.max(bond.totalReturnAnnual || 0, 0), 40); }

    function buildTopReason(bond) {
      const reasons = [];
      if (bond.yield > 0) reasons.push('Доходность ' + fmtPct(bond.yield, 2));
      if (bond.totalReturnAnnual > 0) reasons.push('Доходность ' + fmtPct(bond.totalReturnAnnual, 2) + ' годовых');
      if (bond.rating) reasons.push((bond.ratingIsEstimated ? '~' : '') + 'Рейтинг ' + bond.rating);
      if (reasons.length === 0) reasons.push('Подходит под фильтры');
      return reasons.slice(0, 3).join(', ');
    }

    function buildTopDetails(bond) {
      let result = 'ТОП выбирается по доходности. Балл не используется.\n' +
        'Текущая доходность: ' + fmtPct(bond.yield, 2);
      if (bond.totalReturnAnnual > 0) {
        result += '\nДоходность к погашению: ' + fmtPct(bond.totalReturnAnnual, 2) + ' годовых (' +
          fmtPct(bond.totalReturnPercent, 2) + ' за срок)';
      }
      if (bond.trades > 0) result += '\nСделок за день: ' + fmtInt(bond.trades);
      if (bond.volumeRub > 0) result += '\nОбъём: ' + fmtInt(bond.volumeRub) + ' ₽';
      result += '\nБалл (место по доходности): ' + fmtNum(bond.score || 0, 1) + '/100';
      return result;
    }

    function sortByYield(bonds) {
      bonds.sort((a, b) => {
        const byYield = (b.yield || 0) - (a.yield || 0);
        if (byYield !== 0) return byYield;
        const byReturn = (b.totalReturnAnnual || 0) - (a.totalReturnAnnual || 0);
        if (byReturn !== 0) return byReturn;
        return String(a.secId).localeCompare(String(b.secId));
      });
    }

    function selectTop(all, visible, section) {
      const info = { candidateCount: 0, selectedCount: 0, medianYield: 0, medianReturn: 0, safetyLevel: '' };
      if (!all) return info;
      for (const b of all) { b.isTop = false; b.topReason = ''; }
      if (!visible || visible.length === 0) return info;

      const maxTopYield = 100.0;
      const pool = [];
      for (const b of visible) {
        if (b.yield > 0 && b.yield <= maxTopYield && b.price > 0) pool.push(b);
      }
      if (pool.length === 0) return info;

      info.candidateCount = pool.length;
      info.medianYield = median(pool.map(yieldMetric));
      const withReturn = pool.filter(b => (b.totalReturnAnnual || 0) > 0);
      info.medianReturn = withReturn.length > 0 ? median(withReturn.map(returnMetric)) : info.medianYield;

      const yRank = rankMap(pool, yieldMetric, true);
      for (const bond of pool) {
        const rank = getRank(yRank, bond, 0.5);
        bond.score = clamp(100 * rank, 0, 100);
        bond.topReason = buildTopReason(bond);
        bond.scoreDetails = buildTopDetails(bond);
      }

      const investmentGrade = [];
      const speculative = [];
      for (const bond of pool) {
        const hasReturn = (bond.totalReturnAnnual || 0) > 0;
        if (bond.trades > 0 && hasReturn) {
          if ((bond.ratingRank || 0) >= 11) investmentGrade.push(bond);
          else if ((bond.ratingRank || 0) >= 8) speculative.push(bond);
        }
      }

      const candidates = investmentGrade.length > 0 ? investmentGrade
        : (speculative.length > 0 ? speculative : pool.slice());

      info.safetyLevel = section === 'ofz'
        ? 'ОФЗ в отборе по доходности (без риска)'
        : (investmentGrade.length > 0
          ? 'Инвестиционный уровень с ОК (BB- и выше) в отборе по доходности'
          : (speculative.length > 0
            ? 'Спекулятивный уровень (B- и выше) в отборе по доходности'
            : 'По бумагам без фильтра в отборе по доходности'));

      sortByYield(candidates);
      const take = Math.min(6, candidates.length);
      for (let i = 0; i < take; i++) candidates[i].isTop = true;
      info.selectedCount = take;
      return info;
    }

    return { computeHoldReturn, score, assignRatings, selectTop, sortByYield, buildTopDetails };
  })();
  // -------------------------
  // Coupon planner
  // -------------------------
  const CouponPlanner = (() => {
    const MAX_SELECTED = 6;
    const SHORTLIST_SIZE = 40;
    const MAX_ALLOCATION_STEPS = 240;
    const HORIZON = 12;
    const MAX_ALTERNATIVES = 4;

    const monthTitles = ['Янв','Фев','Мар','Апр','Май','Июн','Июл','Авг','Сен','Окт','Ноя','Дек'];
    const monthShorts = ['янв','фев','мар','апр','май','июн','июл','авг','сен','окт','ноя','дек'];

    function monthNameTitle(m) { return monthTitles[((m - 1) % 12 + 12) % 12]; }
    function monthNameShort(m) { return monthShorts[((m - 1) % 12 + 12) % 12]; }

    function sum(arr) { let s = 0; for (let i = 0; i < arr.length; i++) s += arr[i]; return s; }

    function monthOffset(date, today) {
      return (date.getFullYear() - today.getFullYear()) * 12 + (date.getMonth() - today.getMonth());
    }

    function buildMonthSet(coupons) {
      const months = [];
      for (let i = 0; i < coupons.length; i++) if (coupons[i] > 0) months.push(i);
      return months;
    }

    function buildCouponVector(bond, coupon, today, horizonEnd) {
      const vector = new Array(HORIZON).fill(0);
      let firstCoupon = null;
      const period = (bond.couponPeriod > 10) ? bond.couponPeriod : 365;
      let date;
      if (bond.nextCoupon && bond.nextCoupon > today) {
        date = new Date(bond.nextCoupon.getFullYear(), bond.nextCoupon.getMonth(), bond.nextCoupon.getDate());
      } else {
        date = new Date(today.getFullYear(), today.getMonth(), today.getDate() + period);
      }
      if (bond.matDate && date > bond.matDate) return { vector, firstCoupon: null };

      let guard = 0;
      while (date < horizonEnd && guard++ < 240) {
        if (bond.matDate && date > bond.matDate) break;
        const m = monthOffset(date, today);
        if (m >= 0 && m < HORIZON) {
          if (!firstCoupon) firstCoupon = new Date(date.getTime());
          vector[m] += coupon;
        }
        date = new Date(date.getFullYear(), date.getMonth(), date.getDate() + period);
      }
      return { vector, firstCoupon };
    }

    function normalizeScores(pool) {
      let minY = Infinity, maxY = -Infinity;
      for (const c of pool) { if (c.yield < minY) minY = c.yield; if (c.yield > maxY) maxY = c.yield; }
      for (const c of pool) {
        c.yieldScore = (maxY <= minY) ? 0.5 : clamp((c.yield - minY) / (maxY - minY), 0, 1);
      }
    }

    function shortlist(pool) {
      const sorted = pool.slice().sort((a, b) => {
        if (b.yield !== a.yield) return b.yield - a.yield;
        if (b.returnAnnual !== a.returnAnnual) return b.returnAnnual - a.returnAnnual;
        return b.monthsCovered - a.monthsCovered;
      });
      return sorted.slice(0, Math.min(SHORTLIST_SIZE, sorted.length));
    }

    function isSelected(selected, candidate) {
      return selected.indexOf(candidate) >= 0;
    }

    function coveredAfterAdd(counts, months) {
      const covered = new Array(counts.length).fill(false);
      let result = 0;
      for (let i = 0; i < counts.length; i++) { if (counts[i] > 0) { covered[i] = true; result++; } }
      for (let i = 0; i < months.length; i++) {
        const m = months[i];
        if (m >= 0 && m < covered.length && !covered[m]) { covered[m] = true; result++; }
      }
      return result;
    }

    function spreadAfterAdd(counts, months) {
      let total = 0;
      for (let i = 0; i < counts.length; i++) total += counts[i];
      total += months.length;
      const mean = total / counts.length;
      let result = 0;
      for (let i = 0; i < counts.length; i++) {
        let value = counts[i];
        for (let m = 0; m < months.length; m++) if (months[m] === i) value++;
        const diff = value - mean;
        result += diff * diff;
      }
      return result;
    }

    function coversAllMonths(selected) {
      if (!selected) return false;
      const covered = new Array(HORIZON).fill(false);
      for (const c of selected) {
        if (!c || !c.monthSet) continue;
        for (const m of c.monthSet) if (m >= 0 && m < HORIZON) covered[m] = true;
      }
      return covered.every(Boolean);
    }

    function select(shortlistArr) {
      const selected = [];
      const counts = new Array(HORIZON).fill(0);
      while (selected.length < MAX_SELECTED) {
        let best = null;
        let bestScore = -Infinity;
        for (const c of shortlistArr) {
          if (isSelected(selected, c)) continue;
          const coveredAfter = coveredAfterAdd(counts, c.monthSet);
          const spreadAfter = spreadAfterAdd(counts, c.monthSet);
          const balance = 1.0 / (1.0 + spreadAfter / HORIZON);
          const cadenceBonus = (c.monthsCovered === 2) ? 1.0 : 0.0;
          const score = 100.0 * coveredAfter + 20.0 * cadenceBonus + 10.0 * c.yieldScore + 0.5 * balance;
          if (score > bestScore) { bestScore = score; best = c; }
        }
        if (!best) break;
        selected.push(best);
        for (const m of best.monthSet) counts[m]++;
      }
      return selected;
    }
    function hasAffordablePayer(selected, month, remaining) {
      for (const c of selected) {
        if (c.unitCoupons[month] > 1e-9 && c.unitCost <= remaining + 1e-6) return true;
      }
      return false;
    }

    function lowestPayableMonth(selected, monthly, payable, remaining) {
      let result = -1;
      let best = Infinity;
      for (let m = 0; m < HORIZON; m++) {
        if (!payable[m] || monthly[m] >= best - 1e-9) continue;
        if (!hasAffordablePayer(selected, m, remaining)) continue;
        best = monthly[m];
        result = m;
      }
      return result;
    }

    function bestPayer(selected, month, remaining) {
      let best = -1;
      let bestScore = -Infinity;
      for (let i = 0; i < selected.length; i++) {
        const c = selected[i];
        const add = c.unitCoupons[month];
        if (add <= 1e-9 || c.unitCost > remaining + 1e-6) continue;
        const score = add / c.unitCost;
        if (score > bestScore) { bestScore = score; best = i; }
      }
      return best;
    }

    function addUnits(target, unit, units) {
      for (let i = 0; i < target.length; i++) target[i] += unit[i] * units;
    }

    function allocate(selected, budget) {
      const count = selected.length;
      const monthly = new Array(HORIZON).fill(0);
      const payable = new Array(HORIZON).fill(false);
      let remaining = budget;

      for (const c of selected) {
        c.units = 0;
        for (let m = 0; m < HORIZON; m++) if (c.unitCoupons[m] > 1e-9) payable[m] = true;
      }

      // Сначала покупаем по одному лоту каждой бумаги
      for (const c of selected) {
        if (remaining + 1e-6 >= c.unitCost) {
          c.units = 1;
          remaining -= c.unitCost;
          addUnits(monthly, c.unitCoupons, 1);
        }
      }

      let guard = 0;
      while (remaining > 1e-6 && guard++ < 20000) {
        const monthIndex = lowestPayableMonth(selected, monthly, payable, remaining);
        if (monthIndex < 0) break;

        const minValue = monthly[monthIndex];
        let maxPayable = 0;
        for (let m = 0; m < HORIZON; m++) if (payable[m] && monthly[m] > maxPayable) maxPayable = monthly[m];

        const balanced = (maxPayable - minValue) <= Math.max(1.0, maxPayable * 1e-6);
        if (balanced && maxPayable > 1e-6) break;

        const bestIndex = bestPayer(selected, monthIndex, remaining);
        if (bestIndex < 0) break;

        const chosen = selected[bestIndex];
        const perLot = chosen.unitCoupons[monthIndex];
        if (perLot <= 1e-9) break;

        let nextValue = Infinity;
        for (let m = 0; m < HORIZON; m++) {
          if (!payable[m]) continue;
          if (monthly[m] > minValue + 1e-9 && monthly[m] < nextValue) nextValue = monthly[m];
        }

        const raise = nextValue === Infinity ? 0 : (nextValue - minValue);
        let lots = raise > 1e-9 ? Math.ceil(raise / perLot) : 1;
        if (lots < 1) lots = 1;
        const affordable = Math.floor((remaining + 1e-6) / chosen.unitCost);
        const block = Math.min(lots, affordable);
        if (block <= 0) break;

        chosen.units += block;
        remaining -= block * chosen.unitCost;
        addUnits(monthly, chosen.unitCoupons, block);
      }

      // Пропорциональное добивание остатка
      for (let pass = 0; pass < 4 && remaining > 1e-6; pass++) {
        let funded = 0;
        for (const c of selected) funded += c.units * c.unitCost;
        if (funded <= 1e-6) break;
        const scale = (funded + remaining) / funded;
        let added = false;
        for (const c of selected) {
          if (c.units <= 0) continue;
          let extra = Math.floor(c.units * (scale - 1.0) + 1e-9);
          if (extra <= 0) continue;
          const affordable = Math.floor((remaining + 1e-6) / c.unitCost);
          if (extra > affordable) extra = affordable;
          if (extra <= 0) continue;
          c.units += extra;
          remaining -= extra * c.unitCost;
          added = true;
        }
        if (!added) break;
      }

      // Остаток добиваем бумагой с лучшим купоном на рубль
      for (let step = 0; step < MAX_ALLOCATION_STEPS && remaining > 1e-6; step++) {
        let bestIndex = -1;
        let bestRate = -1;
        for (let i = 0; i < count; i++) {
          const c = selected[i];
          if (c.unitCost > remaining + 1e-6) continue;
          const rate = sum(c.unitCoupons) / c.unitCost;
          if (rate > bestRate) { bestRate = rate; bestIndex = i; }
        }
        if (bestIndex < 0) break;
        selected[bestIndex].units += 1;
        remaining -= selected[bestIndex].unitCost;
      }
    }
    function monthsText(months, start) {
      if (!months || months.length === 0) return '-';
      const out = [];
      for (const m of months) {
        const calendarMonth = ((start.getMonth()) + m) % 12 + 1;
        out.push(monthNameShort(calendarMonth));
      }
      return out.join(', ');
    }

    function coversAllMonthSet(candidate, months) {
      if (!candidate || !candidate.monthSet || !months || months.length === 0) return false;
      for (const need of months) {
        let found = false;
        for (const has of candidate.monthSet) { if (has === need) { found = true; break; } }
        if (!found) return false;
      }
      return true;
    }

    function buildAlternativeReason(selected, alternative, yieldDelta) {
      if (!selected || !alternative) return '';
      if (yieldDelta > 0.005) {
        const why = alternative.monthsCovered > selected.monthsCovered
          ? 'но у неё ' + alternative.monthsCovered + ' выплат в год против ' + selected.monthsCovered + ', из-за чего купоны распределялись бы менее равномерно'
          : 'но выбранная лучше выравнивает месяцы с таким же графиком';
        return 'Не выбрана: доходность выше на ' + fmtNum(yieldDelta, 2) + ' п.п., ' + why + '. Можно рассмотреть вручную.';
      }
      if (yieldDelta < -0.005) {
        return 'Не выбрана: доходность ниже на ' + fmtNum(Math.abs(yieldDelta), 2) + ' п.п. при том же графике выплат.';
      }
      return 'Не выбрана: доходность примерно такая же; выбранная бумага лучше по ровности графика.';
    }

    function buildAlternatives(current, selected, pool, start) {
      const result = [];
      if (!current || !pool || !current.monthSet) return result;
      const matches = [];
      for (const c of pool) {
        if (!c || c === current) continue;
        if (isSelected(selected, c)) continue;
        if (coversAllMonthSet(c, current.monthSet)) matches.push(c);
      }
      matches.sort((a, b) => {
        if (b.yield !== a.yield) return b.yield - a.yield;
        return b.returnAnnual - a.returnAnnual;
      });
      const take = Math.min(MAX_ALTERNATIVES, matches.length);
      for (let i = 0; i < take; i++) {
        const c = matches[i];
        const yieldDelta = c.yield - current.yield;
        result.push({
          bond: c.bond,
          yield: c.yield,
          price: c.bond.price,
          lotPrice: c.unitCost,
          couponPerLot: c.couponPerBond * c.bondsPerUnit,
          monthsText: monthsText(c.monthSet, start),
          monthsCovered: c.monthsCovered,
          yieldDelta,
          reason: buildAlternativeReason(current, c, yieldDelta)
        });
      }
      return result;
    }

    function buildSelectionReason(selected, alternatives, start) {
      if (!selected) return '';
      const months = monthsText(selected.monthSet, start);
      let bestAlt = null;
      for (const alt of (alternatives || [])) {
        if (!alt) continue;
        if (!bestAlt || alt.yield > bestAlt.yield) bestAlt = alt;
      }
      const hasHigherYieldAlt = bestAlt && bestAlt.yield > selected.yield + 0.005;
      const payouts = String(selected.monthsCovered);

      if (!hasHigherYieldAlt) {
        return 'Выбрана: лучшая доходность среди бумаг с выплатами в эти месяцы (' + months +
          ') и ровным числом выплат (' + payouts + ' выплат в год). Сравнение — см. таблицу ОФЗ.';
      }
      const diff = bestAlt.yield - selected.yield;
      const why = bestAlt.monthsCovered > selected.monthsCovered
        ? 'у альтернативы ' + bestAlt.monthsCovered + ' выплат в год против ' + payouts + ', из-за чего купоны распределяются менее равномерно'
        : 'у выбранной удачнее баланс месяцев при том же графике';
      return 'Выбрана: покрывает ' + months + ' ровно ' + payouts +
        ' выплатами в год — это даёт ровный купон. Есть выше на ' +
        fmtNum(diff, 2) + ' п.п., но ' + why + '. Альтернативы ниже в таблице.';
    }

    function buildCandidates(bonds, start, horizonEnd) {
      const result = [];
      const today = TODAY();
      for (const bond of (bonds || [])) {
        if (!bond || bond.section !== 'ofz') continue;
        if (bond.isAmortizing || !(bond.price > 0) || !(bond.faceValue > 0)) continue;
        if (bond.matDate && bond.matDate <= horizonEnd) continue;
        if (!(bond.yield > 0) && !(bond.totalReturnAnnual > 0)) continue;

        const type = shortBondType(bond.bondTypeFull);
        if (type === 'Флоатер' || type === 'Линкер' || type === 'Дисконт') continue;

        let coupon = bond.couponValue || 0;
        if (coupon <= 0 && bond.couponPercent > 0) {
          const period = (bond.couponPeriod > 10) ? bond.couponPeriod : 365;
          coupon = (bond.couponPercent / 100) * bond.faceValue * period / 365.25;
        }
        if (coupon <= 0) continue;

        const cv = buildCouponVector(bond, coupon, today, horizonEnd);
        const coupons = cv.vector;
        const firstCoupon = cv.firstCoupon;
        if (sum(coupons) <= 0 || !firstCoupon) continue;

        const bondsPerUnit = Math.max(1, bond.lotSize || 1);
        const costPerBond = (bond.price / 100) * bond.faceValue + Math.max(0, bond.accruedInt || 0);
        if (costPerBond <= 0) continue;

        const unitCoupons = new Array(HORIZON).fill(0);
        for (let m = 0; m < HORIZON; m++) unitCoupons[m] = coupons[m] * bondsPerUnit;

        const c = {
          bond,
          coupons,
          unitCoupons,
          unitCost: costPerBond * bondsPerUnit,
          bondsPerUnit,
          units: 0,
          couponPerBond: coupon,
          yieldScore: 0,
          yield: bond.yield > 0 ? bond.yield : Math.max(0, bond.totalReturnAnnual || 0),
          returnAnnual: (bond.totalReturnAnnual > 0) ? bond.totalReturnAnnual : (bond.yield > 0 ? bond.yield : 0),
          firstCoupon,
          monthSet: buildMonthSet(coupons),
          monthsCovered: 0
        };
        c.monthsCovered = c.monthSet.length;
        result.push(c);
      }
      return result;
    }
    function buildPlan(bonds, budget) {
      const plan = {
        items: [],
        monthly: new Array(12).fill(0),
        complete: false,
        spent: 0,
        leftover: 0,
        annualIncome: 0,
        annualYieldPercent: 0,
        averageMonthly: 0,
        minMonthly: 0,
        maxMonthly: 0,
        minBudget: 0,
        warning: ''
      };

      if (!bonds || bonds.length === 0) {
        plan.warning = 'Данные ОФЗ ещё не загружены.';
        return plan;
      }
      if (!(budget > 0)) {
        plan.warning = 'Введите сумму инвестиций.';
        return plan;
      }

      const today = TODAY();
      const start = new Date(today.getFullYear(), today.getMonth(), 1);
      const horizonEnd = new Date(start.getFullYear(), start.getMonth() + HORIZON, 1);

      const pool = buildCandidates(bonds, start, horizonEnd);
      if (pool.length === 0) {
        plan.warning = 'Нет подходящих ОФЗ с купонными выплатами в ближайшие 12 месяцев.';
        return plan;
      }

      normalizeScores(pool);

      const semiAnnual = pool.filter(c => c.monthsCovered === 2);
      let selected = null;
      if (semiAnnual.length >= 6) {
        const shortlistSemi = shortlist(semiAnnual);
        selected = select(shortlistSemi);
      }
      if (!selected || selected.length < 6 || !coversAllMonths(selected)) {
        const shortlistAll = shortlist(pool);
        const fallback = select(shortlistAll);
        if (!selected || !coversAllMonths(selected)) selected = fallback;
      }
      if (!selected || selected.length === 0) {
        plan.warning = 'Не удалось подобрать ОФЗ по текущим данным.';
        return plan;
      }

      allocate(selected, budget);

      // Fill plan
      const rolling = new Array(HORIZON).fill(0);
      let spent = 0;
      let minBudget = 0;
      for (const c of selected) {
        const item = {
          bond: c.bond,
          monthsText: monthsText(c.monthSet, start),
          lotPrice: c.unitCost,
          couponPerLot: c.couponPerBond * c.bondsPerUnit,
          paymentsPerYear: c.bond.couponPeriod > 10 ? Math.max(1, Math.round(365.25 / c.bond.couponPeriod)) : 2,
          quantity: c.units,
          cost: c.units * c.unitCost,
          annualCoupon: sum(c.unitCoupons) * c.units,
          sharePercent: 0,
          yield: c.yield,
          reason: '',
          alternatives: []
        };
        item.alternatives = buildAlternatives(c, selected, pool, start);
        item.reason = buildSelectionReason(c, item.alternatives, start);
        for (let m = 0; m < HORIZON; m++) rolling[m] += c.unitCoupons[m] * c.units;
        spent += item.cost;
        minBudget += c.unitCost;
        if (item.quantity > 0) plan.items.push(item);
      }

      const total = sum(rolling);
      for (let m = 0; m < HORIZON; m++) {
        const calendarMonth = ((start.getMonth()) + m) % 12;
        plan.monthly[calendarMonth] += rolling[m];
      }

      let min = Infinity, max = -Infinity, covered = 0;
      for (let m = 0; m < 12; m++) {
        if (plan.monthly[m] > 0.0001) covered++;
        if (plan.monthly[m] < min) min = plan.monthly[m];
        if (plan.monthly[m] > max) max = plan.monthly[m];
      }

      plan.complete = covered === 12;
      plan.spent = spent;
      plan.leftover = Math.max(0, budget - spent);
      plan.annualIncome = total;
      plan.annualYieldPercent = spent > 0 ? (total / spent) * 100 : 0;
      plan.averageMonthly = total / 12;
      plan.minMonthly = min === Infinity ? 0 : min;
      plan.maxMonthly = max === -Infinity ? 0 : max;
      plan.minBudget = minBudget;

      for (const item of plan.items) {
        item.sharePercent = spent > 0 ? (item.cost / spent * 100) : 0;
      }

      if (plan.items.length === 0) {
        plan.warning = 'На заданную сумму не удалось купить ни одного лота ОФЗ.';
      } else if (plan.items.length < MAX_SELECTED) {
        if (selected.length < MAX_SELECTED) {
          plan.warning = 'Подобрано ' + plan.items.length + ' из 6 бумаг: не хватает подходящих бумаг.';
        } else {
          plan.warning = 'На эту сумму хватает только на ' + plan.items.length +
            ' из 6 бумаг. Для всех 6 нужно минимум ' + fmtMoney0(minBudget) + '.';
        }
      } else if (!plan.complete) {
        plan.warning = 'Не все 12 месяцев покрыты купонами: в доступных ОФЗ совпадают графики выплат.';
      } else {
        plan.warning = '';
      }

      if (pool.length < MAX_SELECTED && !plan.warning) {
        plan.warning = 'Доступно только ' + pool.length + ' подходящих ОФЗ.';
      }

      return plan;
    }

    return { buildPlan, buildCouponVector, monthNameTitle, monthNameShort };
  })();
  // -------------------------
  // App state / UI
  // -------------------------
  const PORTFOLIO_KEY = 'mosbond_portfolio_v1';

  const state = {
    tab: 'ofz', // 'ofz' | 'corp' | 'coupons' | 'portfolio'
    ofz: [],
    corp: [],
    loaded: { ofz: false, corp: false },
    loading: { ofz: false, corp: false },
    updated: { ofz: null, corp: null },
    error: { ofz: '', corp: '' },
    sort: {
      ofz: { key: 'yield', dir: 'desc' },
      corp: { key: 'yield', dir: 'desc' }
    },
    selectedSecId: { ofz: null, corp: null },
    plan: null,
    portfolio: loadPortfolio()
  };

  function loadPortfolio() {
    try {
      const raw = localStorage.getItem(PORTFOLIO_KEY);
      if (!raw) return [];
      const arr = JSON.parse(raw);
      if (!Array.isArray(arr)) return [];
      return arr
        .filter(it => it && it.secId && isFiniteNum(it.lots) && it.lots > 0)
        .map(it => ({ secId: String(it.secId), section: it.section === 'corp' ? 'corp' : 'ofz', lots: Math.max(1, Math.round(it.lots)) }));
    } catch (_) {
      return [];
    }
  }

  function savePortfolio() {
    try { localStorage.setItem(PORTFOLIO_KEY, JSON.stringify(state.portfolio)); } catch (_) {}
  }

  const el = (id) => document.getElementById(id);

  const ui = {
    statusPill: el('statusPill'),
    statusDot: el('statusDot'),
    statusText: el('statusText'),
    tabs: el('tabs'),
    updatedLabel: el('updatedLabel'),
    // bonds view
    viewBonds: el('view-bonds'),
    viewCoupons: el('view-coupons'),
    viewPortfolio: el('view-portfolio'),
    searchInput: el('searchInput'),
    typeFilter: el('typeFilter'),
    yieldMin: el('yieldMin'),
    yieldMax: el('yieldMax'),
    yearsMin: el('yearsMin'),
    yearsMax: el('yearsMax'),
    onlyTraded: el('onlyTraded'),
    onlyWithYield: el('onlyWithYield'),
    resetFiltersBtn: el('resetFiltersBtn'),
    exportBondsBtn: el('exportBondsBtn'),
    corpFilters: el('corpFilters'),
    ofzFilters: el('ofzFilters'),
    ratingMin: el('ratingMin'),
    ratingMax: el('ratingMax'),
    onlyRated: el('onlyRated'),
    topInfo: el('topInfo'),
    topInfoOfz: el('topInfoOfz'),
    bondsHead: el('bondsHead'),
    bondsBody: el('bondsBody'),
    bondsEmpty: el('bondsEmpty'),
    bondsFooter: el('bondsFooter'),
    // detail
    detailTitle: el('detailTitle'),
    detailSub: el('detailSub'),
    detailKicker: el('detailKicker'),
    detailMoexLink: el('detailMoexLink'),
    detailBadges: el('detailBadges'),
    detailMetrics: el('detailMetrics'),
    detailReason: el('detailReason'),
    // coupons
    budgetInput: el('budgetInput'),
    calcCouponsBtn: el('calcCouponsBtn'),
    mSpent: el('mSpent'),
    mLeft: el('mLeft'),
    mAnnual: el('mAnnual'),
    mAvg: el('mAvg'),
    mRange: el('mRange'),
    coverageLabel: el('coverageLabel'),
    couponChart: el('couponChart'),
    couponBody: el('couponBody'),
    couponEmpty: el('couponEmpty'),
    couponFooter: el('couponFooter'),
    exportCouponsBtn: el('exportCouponsBtn'),
    // portfolio
    portfolioSearch: el('portfolioSearch'),
    portfolioLots: el('portfolioLots'),
    portfolioSuggest: el('portfolioSuggest'),
    exportPortfolioBtn: el('exportPortfolioBtn'),
    pfValue: el('pfValue'),
    pfYield: el('pfYield'),
    pfAnnual: el('pfAnnual'),
    pfYtm: el('pfYtm'),
    pfDuration: el('pfDuration'),
    pfChartLabel: el('pfChartLabel'),
    pfChart: el('pfChart'),
    portfolioBody: el('portfolioBody'),
    portfolioEmpty: el('portfolioEmpty'),
    portfolioFooter: el('portfolioFooter'),
    portfolioBreakdown: el('portfolioBreakdown'),
    countOfz: el('count-ofz'),
    countCorp: el('count-corp'),
    countCoupons: el('count-coupons'),
    countPortfolio: el('count-portfolio')
  };

  function currentSection() { return state.tab === 'corp' ? 'corp' : 'ofz'; }
  function currentBonds() { return currentSection() === 'corp' ? state.corp : state.ofz; }

  function setStatus(kind, text) {
    ui.statusDot.className = 'status-dot ' + (kind || '');
    ui.statusText.textContent = text;
  }

  function setLoading(section, loading) {
    state.loading[section] = loading;
    const any = state.loading.ofz || state.loading.corp;
    if (any) {
      const which = state.loading.ofz && state.loading.corp ? 'ОФЗ и корп.' : (state.loading.ofz ? 'ОФЗ' : 'корпоративные');
      setStatus('loading', 'Загружаю ' + which + '...');
    } else if (state.error.ofz || state.error.corp) {
      setStatus('error', 'Ошибка загрузки');
    } else {
      setStatus('ok', state.wsConnected ? 'Данные актуальны · live' : 'Данные актуальны');
    }
  }

  function moexUrl(bond) {
    if (!bond || !bond.secId) return 'https://www.moex.com/';
    const sec = encodeURIComponent(bond.secId);
    const board = encodeURIComponent(bond.boardId || (bond.section === 'corp' ? 'TQCB' : 'TQOB'));
    return 'https://www.moex.com/ru/issue.aspx?board=' + board + '&code=' + sec;
  }

  function bondDisplayName(bond) {
    return bond.shortName || bond.secName || bond.secId || '—';
  }
  // Narrow tables: only the most important columns are shown.
  // Full data remains in the detail panel and in CSV exports.
  const columns = {
    ofz: [
      { key: 'secId', label: 'Тикер', type: 'str', width: '9%' },
      { key: 'shortName', label: 'Бумага', type: 'str', name: true, width: '25%' },
      { key: 'price', label: 'Цена, %', type: 'num', width: '10%', fmt: v => fmtPrice(v) },
      { key: 'yield', label: 'Доходн., %', type: 'num', width: '10%', fmt: v => fmtPct(v, 2) },
      { key: 'couponPercent', label: 'Купон, %', type: 'num', width: '10%', fmt: v => fmtPct(v, 2) },
      { key: 'matDate', label: 'Погашение', type: 'date', width: '12%', fmt: v => fmtDate(v) },
      { key: 'volumeRub', label: 'Объём', type: 'num', width: '14%', fmt: v => v > 0 ? fmtCompactMoney(v) : '—' },
      { key: 'score', label: 'Балл', type: 'num', width: '10%', fmt: v => v > 0 ? fmtNum(v, 1) : '—' }
    ],
    corp: [
      { key: 'secId', label: 'Тикер', type: 'str', width: '8%' },
      { key: 'shortName', label: 'Бумага', type: 'str', name: true, width: '20%' },
      { key: 'rating', label: 'Рейтинг', type: 'rating', width: '10%' },
      { key: 'price', label: 'Цена, %', type: 'num', width: '10%', fmt: v => fmtPrice(v) },
      { key: 'yield', label: 'Доходн., %', type: 'num', width: '10%', fmt: v => fmtPct(v, 2) },
      { key: 'zSpread', label: 'Z-спред', type: 'num', width: '10%', fmt: v => v > 0 ? fmtNum(v, 2) : '—' },
      { key: 'totalReturnAnnual', label: 'К погаш.', type: 'num', width: '10%', fmt: v => v > 0 ? fmtPct(v, 1) : '—' },
      { key: 'matDate', label: 'Погашение', type: 'date', width: '12%', fmt: v => fmtDate(v) },
      { key: 'score', label: 'Балл', type: 'num', width: '10%', fmt: v => v > 0 ? fmtNum(v, 1) : '—' }
    ]
  };

  // CSV keeps the full data set even though the on-screen table is compact.
  const exportColumns = {
    ofz: [
      ['Тикер', b => b.secId], ['Бумага', b => b.shortName], ['ISIN', b => b.isin],
      ['Тип', b => b.bondTypeShort], ['Цена, %', b => b.price], ['Доходность, %', b => b.yield],
      ['Купон, %', b => b.couponPercent], ['НКД, ₽', b => b.accruedInt], ['Погашение', b => fmtDate(b.matDate)],
      ['Срок, лет', b => b.maturityYears], ['Дюрация, дн.', b => b.durationDays],
      ['Объём, ₽', b => b.volumeRub], ['Сделки', b => b.trades], ['Изменение, %', b => b.changePercent],
      ['Балл', b => b.score], ['Почему в ТОП', b => b.topReason]
    ],
    corp: [
      ['Тикер', b => b.secId], ['Бумага', b => b.shortName], ['ISIN', b => b.isin],
      ['Рейтинг', b => b.rating ? (b.ratingIsEstimated ? '~' + b.rating : b.rating) : ''],
      ['Примечание рейтинга', b => b.ratingNote], ['Тип', b => b.bondTypeShort],
      ['Цена, %', b => b.price], ['Доходность, %', b => b.yield], ['Z-спред, %', b => b.zSpread],
      ['К погаш., % годовых', b => b.totalReturnAnnual], ['Купон, %', b => b.couponPercent],
      ['НКД, ₽', b => b.accruedInt], ['Погашение', b => fmtDate(b.matDate)],
      ['Срок, лет', b => b.maturityYears], ['Дюрация, дн.', b => b.durationDays],
      ['Объём, ₽', b => b.volumeRub], ['Сделки', b => b.trades], ['Изменение, %', b => b.changePercent],
      ['Балл', b => b.score], ['Почему в ТОП', b => b.topReason]
    ]
  };

  function getSortValue(bond, key, type) {
    const v = bond[key];
    if (type === 'date') return v instanceof Date ? v.getTime() : -Infinity;
    if (type === 'rating') return bond.ratingRank || 0;
    if (type === 'num') return isFiniteNum(v) ? v : -Infinity;
    return String(v || '').toLowerCase();
  }

  function sortBonds(bonds, sort) {
    const section = currentSection();
    const col = columns[section].find(c => c.key === sort.key) || columns[section][0];
    const dir = sort.dir === 'asc' ? 1 : -1;
    const arr = bonds.slice();
    arr.sort((a, b) => {
      // TOP first always? No, keep table sorting predictable but preserve score visibility.
      const va = getSortValue(a, col.key, col.type);
      const vb = getSortValue(b, col.key, col.type);
      let cmp = 0;
      if (typeof va === 'string' || typeof vb === 'string') cmp = String(va).localeCompare(String(vb), 'ru');
      else cmp = (va === vb ? 0 : (va < vb ? -1 : 1));
      if (cmp !== 0) return cmp * dir;
      // tie-breakers
      const y = (b.yield || 0) - (a.yield || 0);
      if (y !== 0) return y;
      return String(a.secId).localeCompare(String(b.secId));
    });
    return arr;
  }

  function passesFilters(bond, section) {
    const q = ui.searchInput.value.trim().toLowerCase();
    if (q) {
      const hay = [bond.secId, bond.shortName, bond.secName, bond.isin, bond.regNumber].join(' ').toLowerCase();
      if (!hay.includes(q)) return false;
    }

    const type = ui.typeFilter.value;
    if (type && bond.bondTypeShort !== type) return false;

    const yMin = parseNum(ui.yieldMin.value);
    const yMax = parseNum(ui.yieldMax.value);
    if (isFiniteNum(yMin) && (bond.yield || 0) < yMin) return false;
    if (isFiniteNum(yMax) && (bond.yield || 0) > yMax) return false;

    const yrMin = parseNum(ui.yearsMin.value);
    const yrMax = parseNum(ui.yearsMax.value);
    const years = bond.maturityYears || 0;
    if (isFiniteNum(yrMin) && years < yrMin) return false;
    if (isFiniteNum(yrMax) && years > yrMax) return false;

    if (ui.onlyTraded.checked && !bond.isTraded) return false;
    if (ui.onlyWithYield.checked && !(bond.yield > 0)) return false;

    if (section === 'corp') {
      const minR = ui.ratingMin.value || 'без';
      const maxR = ui.ratingMax.value || 'AAA';
      const onlyRated = ui.onlyRated.checked;
      const rank = bond.ratingRank || 0;
      const minRank = (minR === 'без') ? 0 : RatingScale.rank(minR);
      const maxRank = (maxR === 'без') ? 0 : RatingScale.rank(maxR);
      const lo = Math.min(minRank, maxRank);
      const hi = Math.max(minRank, maxRank);

      if (onlyRated && rank <= 0) return false;
      if (!(minR === 'без' && maxR === 'AAA' && !onlyRated)) {
        // filter by rank range; "без" (rank 0) only passes when range includes 0
        if (rank === 0) {
          if (lo > 0) return false; // range excludes unrated
        } else {
          if (rank < lo || rank > hi) return false;
        }
      }
    }

    return true;
  }

  function getVisibleBonds() {
    const section = currentSection();
    const source = currentBonds();
    const filtered = source.filter(b => passesFilters(b, section));
    // compute TOP on filtered set
    Analyzer.selectTop(source, filtered, section);
    return sortBonds(filtered, state.sort[section]);
  }
  function renderHead() {
    const section = currentSection();
    const cols = columns[section];
    const sort = state.sort[section];
    ui.bondsHead.innerHTML =
      '<colgroup>' + cols.map(c => '<col style="width:' + c.width + '">').join('') + '</colgroup>' +
      '<tr>' + cols.map(col => {
        const sorted = sort.key === col.key;
        const arrow = sorted ? (sort.dir === 'asc' ? '▲' : '▼') : '↕';
        const cls = (col.type === 'num' || col.type === 'date' || col.type === 'rating' ? 'num ' : '') + (sorted ? 'sorted' : '');
        return '<th class="' + cls + '" data-key="' + escapeHtml(col.key) + '">' +
          escapeHtml(col.label) + '<span class="sort">' + arrow + '</span></th>';
      }).join('') + '</tr>';
  }

  function cellClass(col, bond) {
    const classes = [];
    if (col.type === 'num' || col.type === 'date' || col.type === 'rating') classes.push('num');
    if (col.name) classes.push('name-cell');
    if (col.muted || col.key === 'isin') classes.push('isin-cell');
    if (col.color === 'change') {
      if ((bond.changePercent || 0) > 0) classes.push('pos');
      else if ((bond.changePercent || 0) < 0) classes.push('neg');
    }
    if (col.key === 'yield' && bond.yield > 0) classes.push('pos');
    if (col.key === 'score') classes.push('muted-cell');
    return classes.join(' ');
  }

  function renderCell(col, bond) {
    if (col.key === 'shortName') {
      const name = escapeHtml(bondDisplayName(bond));
      const top = bond.isTop ? '<span class="badge-top">ТОП</span>' : '';
      const sub = bond.secName && bond.secName !== bond.shortName
        ? '<div style="color:#7f93aa;font-size:11px;font-weight:500;margin-top:2px;overflow:hidden;text-overflow:ellipsis;">' + escapeHtml(bond.secName) + '</div>'
        : '';
      return name + top + sub;
    }
    if (col.key === 'rating') {
      if (!bond.rating) return '<span class="muted-cell">—</span>';
      const est = bond.ratingIsEstimated ? '<span class="badge-est" title="' + escapeHtml(bond.ratingNote || 'Расчётная оценка') + '">~</span>' : '';
      return '<span class="' + (bond.ratingIsEstimated ? 'warn' : '') + '">' + escapeHtml(bond.rating) + '</span>' + est;
    }
    if (col.type === 'date') return escapeHtml(col.fmt ? col.fmt(bond[col.key]) : fmtDate(bond[col.key]));
    if (col.type === 'num') {
      const v = bond[col.key];
      return escapeHtml(col.fmt ? col.fmt(v) : fmtNum(v, 2));
    }
    return escapeHtml(String(bond[col.key] || '—'));
  }

  function renderBondsTable() {
    const section = currentSection();
    const rows = getVisibleBonds();
    const cols = columns[section];

    ui.bondsBody.innerHTML = rows.map(bond => {
      const selected = state.selectedSecId[section] === bond.secId ? ' selected' : '';
      const top = bond.isTop ? ' top-row' : '';
      return '<tr class="' + (top + selected).trim() + '" data-secid="' + escapeHtml(bond.secId) + '">' +
        cols.map(col => '<td class="' + cellClass(col, bond) + '">' + renderCell(col, bond) + '</td>').join('') +
        '</tr>';
    }).join('');

    ui.bondsEmpty.classList.toggle('show', rows.length === 0);
    if (rows.length === 0) {
      const hasData = currentBonds().length > 0;
      ui.bondsEmpty.querySelector('.empty-title').textContent = hasData ? 'Ничего не найдено' : 'Нет данных';
      ui.bondsEmpty.querySelector('.empty-text').textContent = hasData
        ? 'Попробуйте ослабить фильтры или очистить поиск.'
        : 'Данные загружаются автоматически с MOEX.';
    }

    ui.bondsFooter.textContent = 'Показано: ' + rows.length.toLocaleString(RU) + ' из ' + currentBonds().length.toLocaleString(RU);
    renderTopInfo(rows);
    syncSelectionAfterRender(rows);
  }

  function renderTopInfo(visibleRows) {
    const section = currentSection();
    const source = currentBonds();
    const topCount = source.filter(b => b.isTop).length;
    // Recompute info for the currently filtered set (selectTop was called in getVisibleBonds)
    // We need the info object; easiest to recompute.
    const filtered = source.filter(b => passesFilters(b, section));
    const info = Analyzer.selectTop(source, filtered, section); // restore top flags consistently
    // but we already sorted/used rows; recompute is cheap.

    const target = section === 'corp' ? ui.topInfo : ui.topInfoOfz;
    if (!filtered.length) { target.innerHTML = ''; return; }
    const parts = [];
    parts.push('<b>ТОП ' + info.selectedCount + '</b> из ' + info.candidateCount + ' кандидатов');
    if (info.medianYield > 0) parts.push('медиана доходности ' + fmtPct(info.medianYield, 2));
    if (info.safetyLevel) parts.push(escapeHtml(info.safetyLevel));
    target.innerHTML = parts.join(' · ');
  }

  function syncSelectionAfterRender(rows) {
    const section = currentSection();
    const sel = state.selectedSecId[section];
    let bond = rows.find(b => b.secId === sel) || null;
    if (!bond && rows.length > 0) {
      bond = rows.find(b => b.isTop) || rows[0];
      state.selectedSecId[section] = bond.secId;
      // mark selected row
      ui.bondsBody.querySelectorAll('tr[data-secid]').forEach(tr => {
        tr.classList.toggle('selected', tr.getAttribute('data-secid') === bond.secId);
      });
    }
    renderDetail(bond);
  }

  function renderDetail(bond) {
    if (!bond) {
      ui.detailKicker.textContent = 'Детали';
      ui.detailTitle.textContent = 'Выберите бумагу';
      ui.detailSub.textContent = currentBonds().length ? 'Кликните по строке в таблице' : 'Загрузите данные, чтобы посмотреть детали';
      ui.detailMoexLink.style.display = 'none';
      ui.detailBadges.innerHTML = '';
      ui.detailMetrics.innerHTML = '';
      ui.detailReason.textContent = 'ТОП выбирается по доходности среди бумаг, прошедших фильтры. Балл — это позиция по доходности (0–100), а не отдельный рейтинг.';
      return;
    }

    ui.detailKicker.textContent = (bond.section === 'corp' ? 'Корпоративная облигация' : 'ОФЗ') + ' · ' + (bond.boardId || '');
    ui.detailTitle.textContent = bondDisplayName(bond);
    ui.detailSub.textContent = [bond.secId, bond.isin, bond.secName].filter(Boolean).join(' · ');
    ui.detailMoexLink.href = moexUrl(bond);
    ui.detailMoexLink.style.display = '';

    const badges = [];
    if (bond.isTop) badges.push('<span class="pill gold">ТОП по доходности</span>');
    if (bond.rating) badges.push('<span class="pill ' + (bond.ratingIsEstimated ? 'gold' : 'green') + '">' + (bond.ratingIsEstimated ? '~ ' : '') + 'Рейтинг ' + escapeHtml(bond.rating) + '</span>');
    if (bond.bondTypeShort) badges.push('<span class="pill blue">' + escapeHtml(bond.bondTypeShort) + '</span>');
    if (bond.isTraded) badges.push('<span class="pill green">Торгуется</span>');
    else badges.push('<span class="pill red">Нет сделок</span>');
    if (bond.yieldNote) badges.push('<span class="pill">' + escapeHtml(bond.yieldNote) + '</span>');
    ui.detailBadges.innerHTML = badges.join('');

    const metrics = [
      ['Цена', fmtPrice(bond.price) + ' %'],
      ['Доходность', fmtPct(bond.yield, 2)],
      ['Купон', fmtPct(bond.couponPercent, 2)],
      ['НКД', bond.accruedInt > 0 ? fmtNum(bond.accruedInt, 2) + ' ₽' : '—'],
      ['Погашение', fmtDate(bond.matDate)],
      ['Срок', fmtYears(bond.maturityYears)],
      ['Дюрация', bond.durationDays > 0 ? fmtInt(bond.durationDays) + ' дн.' : '—'],
      ['Номинал', bond.faceValue > 0 ? fmtNum(bond.faceValue, 2) + ' ₽' : '—'],
      ['Объём', bond.volumeRub > 0 ? fmtCompactMoney(bond.volumeRub) + ' ₽' : '—'],
      ['Сделки', bond.trades > 0 ? fmtInt(bond.trades) : '—'],
      ['Z-спред', bond.zSpread > 0 ? fmtNum(bond.zSpread, 2) + ' %' : '—'],
      ['К погашению (годовых)', bond.totalReturnAnnual > 0 ? fmtPct(bond.totalReturnAnnual, 2) : '—'],
      ['Изменение', isFiniteNum(bond.changePercent) && bond.changePercent !== 0 ? fmtPctSigned(bond.changePercent, 2) : '—'],
      ['Лот', bond.lotSize > 0 ? fmtInt(bond.lotSize) : '—'],
      ['След. купон', fmtDate(bond.nextCoupon)],
      ['Оферта', fmtDate(bond.offerDate)],
      ['Выпуск', bond.issueSize > 0 ? fmtInt(bond.issueSize) : '—'],
      ['Обновлено', bond.sysTime ? fmtDateTime(bond.sysTime) : (bond.updateTime || '—')]
    ];

    ui.detailMetrics.innerHTML = metrics.map(m => {
      const label = escapeHtml(m[0]);
      const val = escapeHtml(String(m[1]));
      let cls = 'dm-value';
      if (m[0] === 'Доходность' && bond.yield > 0) cls += ' green';
      if (m[0] === 'Изменение') cls += bond.changePercent > 0 ? ' green' : (bond.changePercent < 0 ? ' red' : '');
      if (m[0].startsWith('К погашению') && bond.totalReturnAnnual > 0) cls += ' green';
      if (val === '—') cls += ' muted';
      return '<div class="dm"><div class="dm-label">' + label + '</div><div class="' + cls + '">' + val + '</div></div>';
    }).join('');

    const reason = (bond.isTop ? ('Почему в ТОП:\n' + (bond.topReason || '—') + '\n\n') : '') +
      (bond.scoreDetails || Analyzer.buildTopDetails(bond)) +
      (bond.ratingNote ? ('\n\nРейтинг: ' + bond.ratingNote) : '');
    ui.detailReason.textContent = reason;
  }
  function populateTypeFilter() {
    const section = currentSection();
    const bonds = currentBonds();
    const prev = ui.typeFilter.value;
    const types = Array.from(new Set(bonds.map(b => b.bondTypeShort).filter(Boolean)));
    // keep a stable friendly order
    const order = ['Фикс.', 'Флоатер', 'Амортиз.', 'Линкер', 'Дисконт', 'Проч.'];
    types.sort((a, b) => {
      const ia = order.indexOf(a); const ib = order.indexOf(b);
      if (ia !== -1 || ib !== -1) return (ia === -1 ? 999 : ia) - (ib === -1 ? 999 : ib);
      return a.localeCompare(b, 'ru');
    });
    ui.typeFilter.innerHTML = '<option value="">Все типы</option>' +
      types.map(t => '<option value="' + escapeHtml(t) + '">' + escapeHtml(t) + '</option>').join('');
    if (types.includes(prev)) ui.typeFilter.value = prev;
  }

  function populateRatingFilters() {
    const opts = RatingScale.filterLevels.map(r => {
      const label = r === 'без' ? 'Без рейтинга' : r;
      return '<option value="' + escapeHtml(r) + '">' + escapeHtml(label) + '</option>';
    }).join('');
    ui.ratingMin.innerHTML = opts;
    ui.ratingMax.innerHTML = opts;
    ui.ratingMin.value = 'без';
    ui.ratingMax.value = 'AAA';
  }

  function updateTabCounts() {
    ui.countOfz.textContent = String(state.ofz.length);
    ui.countCorp.textContent = String(state.corp.length);
    ui.countCoupons.textContent = String(state.plan && state.plan.items ? state.plan.items.length : 0);
    ui.countPortfolio.textContent = String(state.portfolio.length);
  }

  function updateUpdatedLabel() {
    const section = currentSection() === 'coupons' ? 'ofz' : currentSection();
    const ts = state.updated[section];
    if (!ts) { ui.updatedLabel.textContent = 'Данные: —'; return; }
    const d = new Date(ts);
    ui.updatedLabel.textContent = 'Данные: ' + fmtDateTime(d);
  }

  function switchTab(tab) {
    state.tab = tab;
    document.querySelectorAll('.tab[data-tab]').forEach(btn => {
      btn.classList.toggle('active', btn.getAttribute('data-tab') === tab);
    });

    const isBonds = tab === 'ofz' || tab === 'corp';
    ui.viewBonds.classList.toggle('active', isBonds);
    ui.viewCoupons.classList.toggle('active', tab === 'coupons');
    ui.viewPortfolio.classList.toggle('active', tab === 'portfolio');

    ui.corpFilters.style.display = tab === 'corp' ? '' : 'none';
    ui.ofzFilters.style.display = tab === 'ofz' ? '' : 'none';

    if (isBonds) {
      populateTypeFilter();
      renderHead();
      renderBondsTable();
    } else if (tab === 'coupons') {
      ensurePlan();
      renderPlan();
    } else {
      renderPortfolio();
    }
    updateUpdatedLabel();
  }

  function refreshCurrent() {
    if (state.tab === 'coupons' || state.tab === 'portfolio') {
      loadSection('ofz', true);
      loadSection('corp', true);
    } else {
      loadSection(currentSection(), true);
    }
  }

  async function loadSection(section, force) {
    if (state.loading[section]) return;
    // Use cache on first load for instant UI
    if (!force && !state.loaded[section]) {
      const cached = IssClient.loadCache(section === 'corp' ? 'TQCB' : 'TQOB', section, 30 * 60 * 1000);
      if (cached) {
        applyLoadedBonds(section, cached.bonds, cached.ts, true);
      }
    }

    setLoading(section, true);
    try {
      const board = section === 'corp' ? 'TQCB' : 'TQOB';
      const bonds = await IssClient.loadBoard(board, section);
      if (section === 'corp') {
        try {
          const ratings = await IssClient.fetchRatings();
          IssClient.applyRatings(bonds, ratings);
        } catch (_) { /* ratings are optional */ }
      }
      Analyzer.score(bonds, section);
      Analyzer.assignRatings(bonds, section);
      // compute returns for all (score already computed but ensure hold return present)
      for (const b of bonds) Analyzer.computeHoldReturn(b);
      applyLoadedBonds(section, bonds, Date.now(), false);
      state.error[section] = '';
    } catch (e) {
      console.error('Load failed', section, e);
      state.error[section] = e && e.message ? e.message : String(e);
      if (!state.loaded[section]) {
        // keep empty
      }
      setStatus('error', 'Ошибка: ' + (state.error[section] || 'не удалось загрузить'));
    } finally {
      setLoading(section, false);
      // If other section still has error but this succeeded, status already set by setLoading.
      if (!state.loading.ofz && !state.loading.corp) {
        if (state.error.ofz && state.error.corp) setStatus('error', 'Ошибка загрузки');
        else if (state.error.ofz || state.error.corp) setStatus('error', 'Часть данных не загружена');
        else setStatus('ok', state.wsConnected ? 'Данные актуальны · live' : 'Данные актуальны');
      }
      if (state.tab === 'coupons') { ensurePlan(true); renderPlan(); }
      else if (state.tab === 'portfolio') renderPortfolio();
      else { renderHead(); renderBondsTable(); }
      updateTabCounts();
      updateUpdatedLabel();
    }
  }

  function applyLoadedBonds(section, bonds, ts, fromCache) {
    // normalize/sort baseline
    for (const b of bonds) {
      if (!b.bondTypeShort) b.bondTypeShort = shortBondType(b.bondTypeFull);
      if (b.yield == null) b.yield = 0;
      if (b.price == null) b.price = 0;
    }
    Analyzer.score(bonds, section);
    Analyzer.assignRatings(bonds, section);
    for (const b of bonds) Analyzer.computeHoldReturn(b);

    if (section === 'corp') state.corp = bonds;
    else state.ofz = bonds;
    state.loaded[section] = state.loaded[section] || !fromCache || bonds.length > 0;
    state.updated[section] = ts;

    // refresh type filter if this is active section
    if ((state.tab === section) || (state.tab === 'coupons' && section === 'ofz')) {
      if (state.tab === section) populateTypeFilter();
    }
    updateTabCounts();
    updateUpdatedLabel();

    if (state.tab === section) {
      renderHead();
      renderBondsTable();
    }
    if ((state.tab === 'coupons' || state.tab === 'portfolio') && (section === 'ofz' || section === 'corp')) {
      // plan / portfolio will be refreshed by caller
    }
  }
  // -------------------------
  // Coupon UI
  // -------------------------
  function ensurePlan(force) {
    if (state.plan && !force) return;
    const budget = parseNum(ui.budgetInput.value);
    state.plan = CouponPlanner.buildPlan(state.ofz, isFiniteNum(budget) && budget > 0 ? budget : 0);
    updateTabCounts();
  }

  function renderPlan() {
    ensurePlan();
    const plan = state.plan;
    if (!plan) return;

    ui.mSpent.textContent = fmtMoney0(plan.spent);
    ui.mLeft.textContent = fmtMoney0(plan.leftover);
    const annualPct = isFiniteNum(plan.annualYieldPercent) && plan.annualYieldPercent > 0
      ? fmtPct(plan.annualYieldPercent)
      : '-';
    ui.mAnnual.innerHTML = escapeHtml(fmtMoney0(plan.annualIncome)) +
      '<span class="metric-sub">' + escapeHtml(annualPct) + ' годовых</span>';
    ui.mAvg.textContent = fmtMoney0(plan.averageMonthly);
    ui.mRange.textContent = fmtMoney0(plan.minMonthly) + ' / ' + fmtMoney0(plan.maxMonthly);

    // Chart
    const maxVal = Math.max(0, ...plan.monthly);
    ui.couponChart.innerHTML = plan.monthly.map((v, idx) => {
      const h = maxVal > 0 ? Math.max(v > 0 ? 3 : 2, Math.round((v / maxVal) * 150)) : 2;
      const cls = v > 0 ? '' : ' empty';
      const val = v > 0 ? fmtMoney0(v) : '—';
      return '<div class="chart-col">' +
        '<div class="chart-val">' + escapeHtml(val) + '</div>' +
        '<div class="chart-bar-wrap"><div class="chart-bar' + cls + '" style="height:' + h + 'px" title="' + escapeHtml(CouponPlanner.monthNameTitle(idx + 1) + ': ' + fmtMoney0(v)) + '"></div></div>' +
        '<div class="chart-month">' + escapeHtml(CouponPlanner.monthNameTitle(idx + 1)) + '</div>' +
      '</div>';
    }).join('');

    // Coverage
    let covered = 0;
    for (const v of plan.monthly) if (v > 0.0001) covered++;
    if (plan.complete) {
      ui.coverageLabel.textContent = '✓ 12/12 месяцев покрыто';
      ui.coverageLabel.className = 'chart-coverage ok';
    } else {
      ui.coverageLabel.textContent = '⚠ ' + covered + '/12 месяцев покрыто';
      ui.coverageLabel.className = 'chart-coverage warn';
    }

    // Table
    ui.couponBody.innerHTML = '';
    const rows = [];
    for (const item of plan.items) {
      rows.push(renderCouponRow(item, null));
      if (item.alternatives) {
        for (const alt of item.alternatives) rows.push(renderCouponRow(item, alt));
      }
    }
    ui.couponBody.innerHTML = rows.join('');
    ui.couponEmpty.classList.toggle('show', plan.items.length === 0);
    if (plan.items.length === 0) {
      const title = state.ofz.length === 0 ? 'Данные ОФЗ не загружены' : 'Нет подходящих бумаг';
      const text = state.ofz.length === 0 ? 'Данные загружаются автоматически с MOEX.' : (plan.warning || 'Попробуйте изменить сумму.');
      ui.couponEmpty.querySelector('.empty-title').textContent = title;
      ui.couponEmpty.querySelector('.empty-text').textContent = text;
    }

    // Footer
    let lots = 0;
    for (const item of plan.items) lots += (item.quantity || 0);
    let footer = 'Итого: ' + plan.items.length + ' бумаг · ' + lots.toLocaleString(RU) + ' лот. · ' +
      fmtMoney0(plan.spent) + ' · купон за год ' + fmtMoney0(plan.annualIncome);
    const altCount = plan.items.reduce((n, it) => n + ((it.alternatives && it.alternatives.length) || 0), 0);
    if (altCount > 0) footer += '  ·  ↳ альтернативы по тем же месяцам';
    if (plan.warning) footer = '⚠ ' + plan.warning + '  ·  ' + footer;
    ui.couponFooter.textContent = footer;
  }

  function renderCouponRow(item, alt) {
    const bond = alt ? alt.bond : item.bond;
    const isAlt = !!alt;
    const trClass = isAlt ? 'alt-row' : '';
    const name = (isAlt ? '↳ ' : '') + bondDisplayName(bond);
    const months = isAlt ? alt.monthsText : item.monthsText;
    const lot = isAlt ? alt.lotPrice : item.lotPrice;
    const coupon = isAlt ? alt.couponPerLot : item.couponPerLot;
    const y = isAlt ? alt.yield : (item.yield > 0 ? item.yield : bond.yield);
    const delta = isAlt ? alt.yieldDelta : null;
    const qty = isAlt ? null : item.quantity;
    const cost = isAlt ? null : item.cost;
    const annual = isAlt ? null : item.annualCoupon;
    const reason = isAlt ? alt.reason : item.reason;
    const nameTitle = [bond.secId, bond.isin, bond.secName].filter(Boolean).join(' · ');
    const deltaTitle = delta == null ? '' : (delta > 0 ? '+' : (delta < 0 ? '−' : '')) + fmtNum(Math.abs(delta), 2) + ' п.п.';
    const yieldTitle = (isAlt && delta != null)
      ? fmtPct(y, 2) + ' (Δ ' + deltaTitle + ')'
      : fmtPct(y, 2);

    return '<tr class="' + trClass + '" data-secid="' + escapeHtml(bond.secId) + '" data-board="' + escapeHtml(bond.boardId || 'TQOB') + '">' +
      '<td class="cyan months-cell" title="' + escapeHtml(months || '') + '">' + escapeHtml(months || '-') + '</td>' +
      '<td class="name-cell" title="' + escapeHtml(nameTitle) + '">' + escapeHtml(name) + '</td>' +
      '<td class="num">' + escapeHtml(lot > 0 ? fmtInt(lot) : '—') + '</td>' +
      '<td class="num">' + escapeHtml(coupon > 0 ? fmtNum(coupon, 2) : '—') + '</td>' +
      '<td class="num ' + (y > 0 ? 'pos' : '') + '" title="' + escapeHtml(yieldTitle) + '">' + escapeHtml(y > 0 ? fmtPct(y, 1) : '—') + '</td>' +
      '<td class="num accent-cell">' + (qty != null ? escapeHtml(fmtInt(qty)) : '<span class="muted-cell">—</span>') + '</td>' +
      '<td class="num">' + (cost != null && cost > 0 ? escapeHtml(fmtInt(cost)) : '<span class="muted-cell">—</span>') + '</td>' +
      '<td class="num">' + (annual != null && annual > 0 ? escapeHtml(fmtInt(annual)) : '<span class="muted-cell">—</span>') + '</td>' +
      '<td class="reason-cell" title="' + escapeHtml(reason || '') + '">' + escapeHtml(reason || '') + '</td>' +
    '</tr>';
  }
  // -------------------------
  // CSV export
  // -------------------------
  function csvEscape(v) {
    const s = String(v == null ? '' : v);
    if (/[;"\r\n]/.test(s)) return '"' + s.replace(/"/g, '""') + '"';
    return s;
  }

  function exportBondsCsv() {
    const section = currentSection();
    const rows = getVisibleBonds();
    if (!rows.length) { alert('Нет данных для экспорта.'); return; }
    const cols = exportColumns[section];
    const lines = [cols.map(c => c[0]).map(csvEscape).join(';')];
    for (const b of rows) {
      const row = cols.map(c => {
        const v = c[1](b);
        if (typeof v === 'number') return isFiniteNum(v) ? String(v).replace('.', ',') : '';
        return v == null ? '' : String(v);
      });
      lines.push(row.map(csvEscape).join(';'));
    }
    const name = (section === 'corp' ? 'corp_bonds_' : 'ofz_bonds_') + new Date().toISOString().slice(0,16).replace(/[-:T]/g,'') + '.csv';
    downloadText(name, '\uFEFF' + lines.join('\r\n'), 'text/csv;charset=utf-8');
  }

  function exportPlanCsv() {
    const plan = state.plan;
    if (!plan || !plan.items.length) { alert('Нет данных для экспорта.'); return; }
    const lines = [];
    lines.push(['Месяцы','Бумага','ISIN','Цена, %','Лот, ₽','Купон, ₽','Доходность, %','Дельта, п.п.','Кол-во','Стоимость, ₽','Купон/год, ₽','Доля, %','Причина'].map(csvEscape).join(';'));
    for (const item of plan.items) {
      lines.push([
        item.monthsText,
        item.bond.shortName,
        item.bond.isin,
        n2(item.bond.price),
        n0(item.lotPrice),
        n2(item.couponPerLot),
        n2(item.yield > 0 ? item.yield : item.bond.yield),
        '',
        String(item.quantity),
        n0(item.cost),
        n0(item.annualCoupon),
        n2(item.sharePercent),
        item.reason || ''
      ].map(csvEscape).join(';'));
      if (item.alternatives) {
        for (const alt of item.alternatives) {
          lines.push([
            alt.monthsText,
            '  ↳ ' + alt.bond.shortName,
            alt.bond.isin,
            n2(alt.price),
            n0(alt.lotPrice),
            n2(alt.couponPerLot),
            n2(alt.yield),
            n2(alt.yieldDelta),
            '',
            '',
            '',
            '',
            alt.reason || ''
          ].map(csvEscape).join(';'));
        }
      }
    }
    lines.push('');
    lines.push(['Месяц','Купон, ₽'].map(csvEscape).join(';'));
    for (let m = 0; m < 12; m++) {
      lines.push([CouponPlanner.monthNameTitle(m + 1), n0(plan.monthly[m])].map(csvEscape).join(';'));
    }
    downloadText('coupon_portfolio_' + new Date().toISOString().slice(0,16).replace(/[-:T]/g,'') + '.csv', '\uFEFF' + lines.join('\r\n'), 'text/csv;charset=utf-8');
  }

  // -------------------------
  // Portfolio UI
  // -------------------------
  function portfolioBond(item) {
    const primary = item.section === 'corp' ? state.corp : state.ofz;
    const other = item.section === 'corp' ? state.ofz : state.corp;
    return primary.find(b => b.secId === item.secId) || other.find(b => b.secId === item.secId) || null;
  }

  function portfolioUnits(bond, lots) {
    return Math.max(1, Math.round(lots)) * (bond.lotSize > 0 ? bond.lotSize : 1);
  }

  function portfolioCost(bond, units) {
    if (!(bond.price > 0)) return 0;
    return (bond.price / 100) * (bond.faceValue > 0 ? bond.faceValue : 1000) * units;
  }

  function portfolioCouponInfo(bond, today) {
    const face = bond.faceValue > 0 ? bond.faceValue : 1000;
    const annualByPercent = (bond.couponPercent || 0) / 100 * face;
    let period = bond.couponPeriod > 10 ? bond.couponPeriod : 0;
    // MOEX sometimes omits COUPONPERIOD: infer it from COUPONVALUE vs annual coupon
    if (!period && bond.couponValue > 0 && annualByPercent > 0) {
      const est = Math.round(365.25 * bond.couponValue / annualByPercent);
      if (est >= 20 && est <= 366) period = est;
    }
    if (!period) period = 365;
    const perPeriod = bond.couponValue > 0 ? bond.couponValue : annualByPercent * period / 365.25;

    let firstDate;
    if (bond.nextCoupon && bond.nextCoupon > today) {
      firstDate = new Date(bond.nextCoupon.getFullYear(), bond.nextCoupon.getMonth(), bond.nextCoupon.getDate());
    } else if (bond.matDate) {
      // Align approximate schedule to maturity when NEXTCOUPON is missing or stale
      let d = new Date(bond.matDate.getFullYear(), bond.matDate.getMonth(), bond.matDate.getDate());
      let guard = 0;
      while (d > today && guard++ < 120) d = new Date(d.getFullYear(), d.getMonth(), d.getDate() - period);
      while (d < today && guard++ < 120) d = new Date(d.getFullYear(), d.getMonth(), d.getDate() + period);
      firstDate = d;
    } else {
      firstDate = new Date(today.getFullYear(), today.getMonth(), today.getDate() + period);
    }
    return { period, perPeriod, firstDate };
  }

  function portfolioAnnualCoupon(bond, units, info) {
    const c = info || portfolioCouponInfo(bond, TODAY());
    return c.perPeriod * units * (365.25 / c.period);
  }

  function renderPortfolioSuggest() {
    const q = ui.portfolioSearch.value.trim().toLowerCase();
    const all = state.ofz.concat(state.corp);
    let list;
    if (!q) {
      list = all.filter(b => b.isTop).slice(0, 8);
      if (!list.length) list = all.slice(0, 8);
    } else {
      list = all.filter(b => [b.secId, b.shortName, b.secName, b.isin].some(v => containsText(v, q))).slice(0, 12);
    }
    if (!list.length) {
      ui.portfolioSuggest.innerHTML = '<div class="suggest-empty">' +
        (all.length ? 'Ничего не найдено' : 'Данные ещё загружаются...') + '</div>';
      return;
    }
    ui.portfolioSuggest.innerHTML = list.map(b => {
      const inPortfolio = state.portfolio.some(it => it.secId === b.secId);
      const meta = [fmtPct(b.yield, 2), fmtPrice(b.price) + ' %', b.section === 'corp' ? 'Корп.' : 'ОФЗ'].filter(Boolean).join(' · ');
      return '<div class="suggest-item" data-secid="' + escapeHtml(b.secId) + '" data-section="' + escapeHtml(b.section) + '">' +
        '<div class="suggest-main"><span class="suggest-ticker">' + escapeHtml(b.secId) + '</span>' +
        '<span class="suggest-name">' + escapeHtml(bondDisplayName(b)) + '</span></div>' +
        '<div class="suggest-meta">' + escapeHtml(meta) + '</div>' +
        '<button class="btn btn-small" data-add="' + escapeHtml(b.secId) + '">' + (inPortfolio ? '+ ещё' : 'Добавить') + '</button>' +
        '</div>';
    }).join('');
  }

  function addToPortfolio(secId, section, lots) {
    const qty = clamp(Math.round(parseNum(lots) || 1), 1, 100000);
    const existing = state.portfolio.find(it => it.secId === secId);
    if (existing) existing.lots = clamp(existing.lots + qty, 1, 100000);
    else state.portfolio.push({ secId, section: section === 'corp' ? 'corp' : 'ofz', lots: qty });
    savePortfolio();
    updateTabCounts();
    renderPortfolioSuggest();
    renderPortfolio();
  }

  function renderPortfolio() {
    renderPortfolioSuggest();
    const items = state.portfolio.map(it => ({ item: it, bond: portfolioBond(it) })).filter(x => x.bond);
    const today = TODAY();
    const infos = new Map();
    for (const x of items) infos.set(x.item.secId, portfolioCouponInfo(x.bond, today));
    const totalCost = items.reduce((s, x) => s + portfolioCost(x.bond, portfolioUnits(x.bond, x.item.lots)), 0);
    const totalAnnual = items.reduce((s, x) => s + portfolioAnnualCoupon(x.bond, portfolioUnits(x.bond, x.item.lots), infos.get(x.item.secId)), 0);
    const wYield = totalCost > 0 ? items.reduce((s, x) => {
      const c = portfolioCost(x.bond, portfolioUnits(x.bond, x.item.lots));
      return s + (x.bond.yield || 0) * c;
    }, 0) / totalCost : 0;
    const wYtm = totalCost > 0 ? items.reduce((s, x) => {
      const c = portfolioCost(x.bond, portfolioUnits(x.bond, x.item.lots));
      return s + (x.bond.totalReturnAnnual || 0) * c;
    }, 0) / totalCost : 0;
    const wDurDays = totalCost > 0 ? items.reduce((s, x) => {
      const c = portfolioCost(x.bond, portfolioUnits(x.bond, x.item.lots));
      return s + (x.bond.durationDays || 0) * c;
    }, 0) / totalCost : 0;

    ui.pfValue.textContent = totalCost > 0 ? fmtMoney0(totalCost) : '—';
    ui.pfYield.textContent = wYield > 0 ? fmtPct(wYield, 2) : '—';
    ui.pfAnnual.textContent = totalAnnual > 0 ? fmtMoney0(totalAnnual) : '—';
    ui.pfYtm.textContent = wYtm > 0 ? fmtPct(wYtm, 2) : '—';
    ui.pfDuration.textContent = wDurDays > 0 ? fmtYears(wDurDays / 365.25) : '—';

    // Monthly coupon calendar
    const horizonEnd = new Date(today.getFullYear(), today.getMonth() + 12, today.getDate());
    const monthly = new Array(12).fill(0);
    for (const x of items) {
      const units = portfolioUnits(x.bond, x.item.lots);
      const info = infos.get(x.item.secId);
      const proxy = Object.assign({}, x.bond, { couponPeriod: info.period, nextCoupon: info.firstDate });
      const v = CouponPlanner.buildCouponVector(proxy, info.perPeriod * units, today, horizonEnd);
      for (let m = 0; m < 12; m++) monthly[m] += v.vector[m];
    }
    const yearSum = monthly.reduce((a, b) => a + b, 0);
    ui.pfChartLabel.textContent = yearSum > 0 ? 'За 12 мес.: ' + fmtMoney0(yearSum) : 'Нет купонов';
    ui.pfChartLabel.className = 'chart-coverage' + (yearSum > 0 ? ' ok' : ' warn');
    const maxVal = Math.max(0, ...monthly);
    ui.pfChart.innerHTML = monthly.map((v, idx) => {
      const h = maxVal > 0 ? Math.max(v > 0 ? 3 : 2, Math.round((v / maxVal) * 150)) : 2;
      return '<div class="chart-col">' +
        '<div class="chart-val">' + (v > 0 ? fmtMoney0(v) : '') + '</div>' +
        '<div class="chart-bar-wrap"><div class="chart-bar' + (v > 0 ? '' : ' empty') + '" style="height:' + h + 'px"></div></div>' +
        '<div class="chart-month">' + escapeHtml(CouponPlanner.monthNameShort(idx + 1)) + '</div>' +
        '</div>';
    }).join('');

    // Holdings table
    ui.portfolioBody.innerHTML = items.map(({ item, bond }) => {
      const units = portfolioUnits(bond, item.lots);
      const cost = portfolioCost(bond, units);
      const info = infos.get(item.secId);
      const annual = portfolioAnnualCoupon(bond, units, info);
      const weight = totalCost > 0 ? (cost / totalCost * 100) : 0;
      return '<tr data-secid="' + escapeHtml(item.secId) + '">' +
        '<td>' + escapeHtml(bond.secId) + '</td>' +
        '<td class="name-cell" title="' + escapeHtml(bondDisplayName(bond)) + '">' + escapeHtml(bondDisplayName(bond)) + '</td>' +
        '<td class="num lots-cell"><input type="number" min="1" step="1" value="' + item.lots + '" data-lots="' + escapeHtml(item.secId) + '"></td>' +
        '<td class="num">' + escapeHtml(fmtPrice(bond.price)) + '</td>' +
        '<td class="num pos">' + escapeHtml(fmtPct(bond.yield, 2)) + '</td>' +
        '<td class="num">' + escapeHtml(fmtPct(bond.couponPercent, 2)) + '</td>' +
        '<td class="num">' + escapeHtml(fmtDate(bond.matDate)) + '</td>' +
        '<td class="num">' + escapeHtml(fmtMoney0(cost)) + '</td>' +
        '<td class="num accent-cell">' + escapeHtml(fmtMoney0(annual)) + '</td>' +
        '<td><button class="btn-remove" data-remove="' + escapeHtml(item.secId) + '" title="Убрать из портфеля">×</button></td>' +
        '</tr>';
    }).join('');
    ui.portfolioEmpty.classList.toggle('show', items.length === 0);
    const missing = state.portfolio.filter(it => !portfolioBond(it));
    ui.portfolioFooter.textContent = 'Позиций: ' + items.length +
      (totalCost > 0 ? ' · доля крупнейшей: ' + fmtPct(Math.max(0, ...items.map(x => portfolioCost(x.bond, portfolioUnits(x.bond, x.item.lots)) / totalCost * 100)), 1) : '') +
      (missing.length ? ' · без данных MOEX: ' + missing.length : '');

    // Breakdown
    const ofzCost = items.filter(x => x.bond.section === 'ofz').reduce((s, x) => s + portfolioCost(x.bond, portfolioUnits(x.bond, x.item.lots)), 0);
    const corpCost = totalCost - ofzCost;
    const topWeight = items.length && totalCost > 0
      ? items.slice().sort((a, b) => portfolioCost(b.bond, portfolioUnits(b.bond, b.item.lots)) - portfolioCost(a.bond, portfolioUnits(a.bond, a.item.lots)))[0]
      : null;
    const noCoupons = items.filter(x => !((x.bond.couponPercent || 0) > 0 || (x.bond.couponValue || 0) > 0));
    ui.portfolioBreakdown.innerHTML = items.length
      ? '<div class="breakdown-title">Структура портфеля</div><div class="breakdown-rows">' +
        '<div class="breakdown-item">ОФЗ: <b>' + (totalCost > 0 ? fmtPct(ofzCost / totalCost * 100, 1) : '—') + '</b></div>' +
        '<div class="breakdown-item">Корпоративные: <b>' + (totalCost > 0 ? fmtPct(corpCost / totalCost * 100, 1) : '—') + '</b></div>' +
        (topWeight ? '<div class="breakdown-item">Крупнейшая позиция: <b>' + escapeHtml(topWeight.bond.secId) + ' (' + fmtPct(portfolioCost(topWeight.bond, portfolioUnits(topWeight.bond, topWeight.item.lots)) / totalCost * 100, 1) + ')</b></div>' : '') +
        (wYield > 0 && wYtm > 0 ? '<div class="breakdown-item">Разница текущей и к погашению: <b>' + fmtPctSigned(wYtm - wYield, 2) + '</b></div>' : '') +
        (noCoupons.length ? '<div class="breakdown-item">Без купона по данным MOEX: <b>' + noCoupons.map(x => escapeHtml(x.bond.secId)).join(', ') + '</b> (дисконтные / без периодических выплат)</div>' : '') +
        (missing.length ? '<div class="breakdown-item">Нет данных MOEX (обновите страницу): <b>' + missing.map(it => escapeHtml(it.secId)).join(', ') + '</b></div>' : '') +
        '</div>'
      : (missing.length ? '<div class="breakdown-title">Сохранённые позиции без данных MOEX</div><div class="breakdown-rows"><div class="breakdown-item"><b>' + missing.map(it => escapeHtml(it.secId)).join(', ') + '</b> — обновите страницу и дождитесь загрузки</div></div>' : '');
  }

  function exportPortfolioCsv() {
    const rows = [['Тикер','Бумага','Секция','Лотов','Цена, %','Доходность, %','Купон, %','Погашение','Стоимость, ₽','Купон/год, ₽']];
    for (const item of state.portfolio) {
      const bond = portfolioBond(item);
      if (!bond) {
        rows.push([item.secId, '', item.section === 'corp' ? 'Корп.' : 'ОФЗ', item.lots, '', '', '', '', '', '']);
        continue;
      }
      const units = portfolioUnits(bond, item.lots);
      rows.push([
        bond.secId, bondDisplayName(bond), bond.section === 'corp' ? 'Корп.' : 'ОФЗ',
        item.lots, n2(bond.price), n2(bond.yield), n2(bond.couponPercent),
        fmtDate(bond.matDate), n0(portfolioCost(bond, units)), n0(portfolioAnnualCoupon(bond, units))
      ]);
    }
    downloadText('my_portfolio_' + new Date().toISOString().slice(0, 10) + '.csv',
      '\uFEFF' + rows.map(r => r.map(csvEscape).join(';')).join('\r\n'), 'text/csv;charset=utf-8');
  }

  function n2(v) { return isFiniteNum(v) ? v.toFixed(2).replace('.', ',') : ''; }
  function n0(v) { return isFiniteNum(v) ? String(Math.round(v)) : ''; }

  // -------------------------
  // Events
  // -------------------------
  function wireEvents() {
    ui.tabs.addEventListener('click', (e) => {
      const btn = e.target.closest('.tab[data-tab]');
      if (!btn) return;
      switchTab(btn.getAttribute('data-tab'));
    });


    ui.searchInput.addEventListener('input', debounce(() => { renderHead(); renderBondsTable(); }, 150));
    ui.typeFilter.addEventListener('change', () => { renderHead(); renderBondsTable(); });
    ui.yieldMin.addEventListener('input', debounce(() => { renderHead(); renderBondsTable(); }, 200));
    ui.yieldMax.addEventListener('input', debounce(() => { renderHead(); renderBondsTable(); }, 200));
    ui.yearsMin.addEventListener('input', debounce(() => { renderHead(); renderBondsTable(); }, 200));
    ui.yearsMax.addEventListener('input', debounce(() => { renderHead(); renderBondsTable(); }, 200));
    ui.onlyTraded.addEventListener('change', () => { renderHead(); renderBondsTable(); });
    ui.onlyWithYield.addEventListener('change', () => { renderHead(); renderBondsTable(); });
    ui.ratingMin.addEventListener('change', () => { renderHead(); renderBondsTable(); });
    ui.ratingMax.addEventListener('change', () => { renderHead(); renderBondsTable(); });
    ui.onlyRated.addEventListener('change', () => { renderHead(); renderBondsTable(); });

    ui.resetFiltersBtn.addEventListener('click', () => {
      ui.searchInput.value = '';
      ui.typeFilter.value = '';
      ui.yieldMin.value = '';
      ui.yieldMax.value = '';
      ui.yearsMin.value = '';
      ui.yearsMax.value = '';
      ui.onlyTraded.checked = true;
      ui.onlyWithYield.checked = true;
      ui.ratingMin.value = 'без';
      ui.ratingMax.value = 'AAA';
      ui.onlyRated.checked = false;
      renderHead(); renderBondsTable();
    });

    ui.exportBondsBtn.addEventListener('click', exportBondsCsv);
    ui.exportCouponsBtn.addEventListener('click', exportPlanCsv);
    ui.exportPortfolioBtn.addEventListener('click', exportPortfolioCsv);

    ui.bondsHead.addEventListener('click', (e) => {
      const th = e.target.closest('th[data-key]');
      if (!th) return;
      const key = th.getAttribute('data-key');
      const section = currentSection();
      const sort = state.sort[section];
      if (sort.key === key) sort.dir = sort.dir === 'asc' ? 'desc' : 'asc';
      else { sort.key = key; sort.dir = (key === 'shortName' || key === 'secId' || key === 'isin' || key === 'bondTypeShort' || key === 'rating') ? 'asc' : 'desc'; }
      renderHead();
      renderBondsTable();
    });

    ui.bondsBody.addEventListener('click', (e) => {
      const tr = e.target.closest('tr[data-secid]');
      if (!tr) return;
      const secId = tr.getAttribute('data-secid');
      const section = currentSection();
      state.selectedSecId[section] = secId;
      ui.bondsBody.querySelectorAll('tr').forEach(r => r.classList.toggle('selected', r.getAttribute('data-secid') === secId));
      const bond = currentBonds().find(b => b.secId === secId);
      renderDetail(bond || null);
    });

    ui.bondsBody.addEventListener('dblclick', (e) => {
      const tr = e.target.closest('tr[data-secid]');
      if (!tr) return;
      const secId = tr.getAttribute('data-secid');
      const bond = currentBonds().find(b => b.secId === secId);
      if (bond) window.open(moexUrl(bond), '_blank', 'noopener');
    });

    // Coupons
    const recalc = debounce(() => { ensurePlan(true); renderPlan(); }, 300);
    ui.budgetInput.addEventListener('input', recalc);
    ui.budgetInput.addEventListener('keydown', (e) => {
      if (e.key === 'Enter') { e.preventDefault(); ensurePlan(true); renderPlan(); }
    });
    ui.calcCouponsBtn.addEventListener('click', () => { ensurePlan(true); renderPlan(); });

    ui.couponBody.addEventListener('dblclick', (e) => {
      const tr = e.target.closest('tr[data-secid]');
      if (!tr) return;
      const secId = tr.getAttribute('data-secid');
      // Prefer ofz list; fall back to any
      const bond = state.ofz.find(b => b.secId === secId) || state.corp.find(b => b.secId === secId);
      if (bond) window.open(moexUrl(bond), '_blank', 'noopener');
    });

    // Portfolio
    const refreshSuggest = debounce(renderPortfolioSuggest, 120);
    ui.portfolioSearch.addEventListener('input', refreshSuggest);
    ui.portfolioSuggest.addEventListener('click', (e) => {
      const btn = e.target.closest('button[data-add]');
      if (!btn) return;
      const row = btn.closest('.suggest-item');
      if (!row) return;
      addToPortfolio(row.getAttribute('data-secid'), row.getAttribute('data-section'), ui.portfolioLots.value);
    });
    ui.portfolioSearch.addEventListener('keydown', (e) => {
      if (e.key !== 'Enter') return;
      e.preventDefault();
      const first = ui.portfolioSuggest.querySelector('.suggest-item');
      if (first) addToPortfolio(first.getAttribute('data-secid'), first.getAttribute('data-section'), ui.portfolioLots.value);
    });
    ui.portfolioBody.addEventListener('change', (e) => {
      const input = e.target.closest('input[data-lots]');
      if (!input) return;
      const lots = Math.round(parseNum(input.value));
      const item = state.portfolio.find(it => it.secId === input.getAttribute('data-lots'));
      if (!item) return;
      item.lots = isFiniteNum(lots) && lots >= 1 ? clamp(lots, 1, 100000) : 1;
      savePortfolio();
      renderPortfolio();
    });
    ui.portfolioBody.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' && e.target.matches('input[data-lots]')) e.target.blur();
    });
    ui.portfolioBody.addEventListener('click', (e) => {
      const btn = e.target.closest('button[data-remove]');
      if (!btn) return;
      const secId = btn.getAttribute('data-remove');
      state.portfolio = state.portfolio.filter(it => it.secId !== secId);
      savePortfolio();
      updateTabCounts();
      renderPortfolio();
    });
    ui.portfolioBody.addEventListener('dblclick', (e) => {
      const tr = e.target.closest('tr[data-secid]');
      if (!tr) return;
      const bond = portfolioBond({ secId: tr.getAttribute('data-secid') });
      if (bond) window.open(moexUrl(bond), '_blank', 'noopener');
    });

    // Keyboard shortcuts
    document.addEventListener('keydown', (e) => {
      if ((e.ctrlKey || e.metaKey) && (e.key === 'f' || e.key === 'а')) {
        // handle both layouts roughly
        if (state.tab === 'coupons') {
          e.preventDefault();
          ui.budgetInput.focus();
          ui.budgetInput.select();
        } else if (state.tab === 'portfolio') {
          e.preventDefault();
          ui.portfolioSearch.focus();
          ui.portfolioSearch.select();
        } else {
          e.preventDefault();
          ui.searchInput.focus();
          ui.searchInput.select();
        }
      }
      if ((e.ctrlKey || e.metaKey) && (e.key === 'e' || e.key === 'у')) {
        e.preventDefault();
        if (state.tab === 'coupons') exportPlanCsv();
        else if (state.tab === 'portfolio') exportPortfolioCsv();
        else exportBondsCsv();
      }
    });
  }


  // -------------------------
  // Live updates (WebSocket)
  // -------------------------
  const LiveUpdates = (() => {
    let ws = null;
    let retryMs = 1000;
    let timer = null;
    let stopped = false;
    let pollTimer = null;

    function wsUrl() {
      const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
      return proto + '//' + location.host + '/ws';
    }

    function scheduleReconnect() {
      if (stopped) return;
      clearTimeout(timer);
      timer = setTimeout(connect, retryMs);
      retryMs = Math.min(retryMs * 2, 30000);
    }

    function triggerRefresh(section) {
      if (section === 'ofz' || section === 'corp') {
        loadSection(section, true);
      } else {
        loadSection('ofz', true);
        setTimeout(() => loadSection('corp', true), 400);
      }
    }

    function setLiveStatus(connected) {
      state.wsConnected = connected;
      if (!state.loading.ofz && !state.loading.corp && !state.error.ofz && !state.error.corp && state.loaded.ofz) {
        setStatus(connected ? 'ok' : '', connected ? 'Данные актуальны · live' : 'Ожидание соединения...');
      }
    }

    function onMessage(ev) {
      let msg = null;
      try { msg = JSON.parse(ev.data); } catch (_) { msg = { type: String(ev.data || '') }; }
      if (!msg) return;
      if (msg.type === 'hello' || msg.type === 'refresh' || msg.type === 'update') {
        if (msg.refresh === false) return;
        triggerRefresh(msg.section);
      }
    }

    function connect() {
      if (stopped || !('WebSocket' in window)) {
        if (!pollTimer) pollTimer = setInterval(() => triggerRefresh(), 5 * 60 * 1000);
        return;
      }
      try {
        ws = new WebSocket(wsUrl());
      } catch (_) {
        scheduleReconnect();
        return;
      }
      ws.onopen = () => { retryMs = 1000; setLiveStatus(true); };
      ws.onmessage = onMessage;
      ws.onclose = () => { setLiveStatus(false); scheduleReconnect(); };
      ws.onerror = () => { try { ws.close(); } catch (_) { } };
    }

    function start() {
      stopped = false;
      const isGitHubPages = /(^|\.)github\.io$/.test(location.hostname);
      if (!isGitHubPages) connect();
      // GitHub Pages has no WS endpoint; poll every 2 min there, otherwise safety net every 15 min
      const pollMs = isGitHubPages ? 2 * 60 * 1000 : 15 * 60 * 1000;
      if (!pollTimer) pollTimer = setInterval(() => { if (!state.loading.ofz && !state.loading.corp) triggerRefresh(); }, pollMs);
    }

    function stop() {
      stopped = true;
      clearTimeout(timer);
      clearInterval(pollTimer);
      pollTimer = null;
      try { ws && ws.close(); } catch (_) { }
    }

    return { start, stop, triggerRefresh };
  })();
  // -------------------------
  // Init
  // -------------------------
  function init() {
    populateRatingFilters();
    wireEvents();
    renderHead();
    renderBondsTable();
    renderPortfolio();
    setStatus('', 'Загрузка...');
    updateTabCounts();
    updateUpdatedLabel();

    // Load initial data (OFZ first, corp lazily but also useful; load both)
    loadSection('ofz', false);
    loadSection('corp', false);
    LiveUpdates.start();
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
  else init();

})();
