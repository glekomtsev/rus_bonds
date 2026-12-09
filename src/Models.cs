using System;
using System.Collections.Generic;

namespace MosBondScreener
{
    internal enum BondSection
    {
        Ofz = 0,
        Corporate = 1,
        Coupons = 2
    }

    internal sealed class Bond
    {
        public BondSection Section { get; set; }

        public string SecId { get; set; }
        public string ShortName { get; set; }
        public string SecName { get; set; }
        public string Isin { get; set; }
        public string RegNumber { get; set; }
        public string BoardId { get; set; }
        public string BoardName { get; set; }
        public string Currency { get; set; }
        public string FaceUnit { get; set; }
        public string BondTypeFull { get; set; }
        public string BondTypeShort { get; set; }
        public string BondSubType { get; set; }
        public string Sector { get; set; }
        public string TradingStatus { get; set; }
        public string Status { get; set; }
        public string Remarks { get; set; }
        public string Rating { get; set; }
        public string RatingNote { get; set; }
        public bool RatingIsEstimated { get; set; }
        public int RatingRank { get; set; }

        public double Price { get; set; }
        public double PrevPrice { get; set; }
        public double ChangePercent { get; set; }
        public double Yield { get; set; }
        public double YieldRaw { get; set; }
        public double YieldToOffer { get; set; }
        public string YieldNote { get; set; }
        public double ZSpread { get; set; }
        public double DurationDays { get; set; }
        public double CouponPercent { get; set; }
        public double CouponValue { get; set; }
        public int CouponPeriod { get; set; }
        public double AccruedInt { get; set; }
        public double FaceValue { get; set; }
        public double VolumeRub { get; set; }
        public double Bid { get; set; }
        public double Offer { get; set; }
        public double Spread { get; set; }
        public double MinStep { get; set; }

        public int Trades { get; set; }
        public int ListLevel { get; set; }
        public int LotSize { get; set; }
        public int Decimals { get; set; }
        public long IssueSize { get; set; }

        public DateTime? MatDate { get; set; }
        public DateTime? NextCoupon { get; set; }
        public DateTime? OfferDate { get; set; }
        public DateTime? PutDate { get; set; }
        public DateTime? CallDate { get; set; }
        public DateTime? BuyBackDate { get; set; }
        public DateTime? PrevDate { get; set; }
        public DateTime? SysTime { get; set; }
        public string UpdateTime { get; set; }

        public bool IsTraded { get; set; }
        public bool IsAmortizing { get; set; }
        public bool HasOffer { get; set; }
        public bool IsTop { get; set; }
        public double Score { get; set; }
        public string TopReason { get; set; }
        public string ScoreDetails { get; set; }

        public double TotalReturnPercent { get; set; }
        public double TotalReturnAnnual { get; set; }
        public int CouponsLeft { get; set; }
        public double MaturityYears { get; set; }

        public Bond()
        {
            SecId = string.Empty;
            ShortName = string.Empty;
            SecName = string.Empty;
            Isin = string.Empty;
            RegNumber = string.Empty;
            BoardId = string.Empty;
            BoardName = string.Empty;
            Currency = "RUB";
            FaceUnit = "RUB";
            BondTypeFull = string.Empty;
            BondTypeShort = "\u041f\u0440\u043e\u0447.";
            BondSubType = string.Empty;
            Sector = string.Empty;
            TradingStatus = string.Empty;
            Status = string.Empty;
            Remarks = string.Empty;
            Rating = string.Empty;
            RatingNote = string.Empty;
            RatingIsEstimated = false;
            RatingRank = 0;
            YieldNote = string.Empty;
            UpdateTime = string.Empty;
            TopReason = string.Empty;
            ScoreDetails = string.Empty;
        }
    }

    internal sealed class TopSelectionInfo
    {
        public int CandidateCount { get; set; }
        public int SelectedCount { get; set; }
        public double MedianYield { get; set; }
        public double MedianReturn { get; set; }
        public string SafetyLevel { get; set; }

        public TopSelectionInfo()
        {
            CandidateCount = 0;
            SelectedCount = 0;
            MedianYield = 0;
            MedianReturn = 0;
            SafetyLevel = string.Empty;
        }
    }

    internal sealed class BondCache
    {
        public List<Bond> Bonds { get; set; }
        public DateTime Timestamp { get; set; }

        public BondCache()
        {
            Bonds = new List<Bond>();
            Timestamp = DateTime.MinValue;
        }
    }
}
