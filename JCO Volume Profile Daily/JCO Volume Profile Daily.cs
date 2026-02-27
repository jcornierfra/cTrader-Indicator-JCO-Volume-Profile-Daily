// =====================================================
// JCO Volume Profile Daily
// =====================================================
// Version: 1.2.1
// Date: 2026-02-27
// GitHub: https://github.com/jcornierfra/cTrader-Indicator-JCO-Volume-Profile-Daily
//
// Simplified daily volume profile indicator.
// Modes: Normal, Gradient (default), Buy_Sell
// Current day + optional lookback — Server Midnight or New York Midnight (DST-aware).
// POC, Value Area and Volume Zones configurable via parameters.
//
// Based on Free Volume Profile v2.0 by srlcarlg.
//   - https://ctrader.com/products/277
//   - https://github.com/srlcarlg/srl-ctrader-indicators
// Volume calculation from FXcoder's VP 10.1 (MIT).
//
// Changelog:
// v1.2.1 (2026-02-27)
//   - Past day Volume Zones extend to the current bar (like today)
//   - Past days redrawn only on new bar open or zoom/scroll change
//
// v1.2 (2026-02-27)
//   - Added Lookback parameter: display volume profile for N previous days
//   - Past day histograms anchored to session first bar (fixed)
//   - Past day POC/VA bounded to their own session
//
// v1.1 (2026-02-26)
//   - Added Volume Zones: threshold-based high-volume areas
//     with row extension and automatic merge when zones touch
//   - Removed UpdateStrategy parameter (always Concurrent)
//   - Removed Load Type parameter (always Async)
//   - Moved Source Timeframe to main parameter group
//
// v1.0 (2026-02-26)
//   - Initial release
//   - Modes: Normal, Gradient, Buy_Sell
//   - Day start: Server Midnight or New York Midnight
//   - Histogram anchored to first visible chart bar
//   - Dynamic display width: min(MaxBars, MaxWidthPercent% of visible)
//   - Default mode: Gradient, default row height: 2 pips
//   - POC and Value Area (standard Market Profile algorithm)
//   - Concurrent background update via Task + locks
// =====================================================

using cAlgo.API;
using cAlgo.API.Indicators;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace cAlgo
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class JCOVolumeProfileDaily : Indicator
    {
        // ===== ENUMS =====

        public enum VolumeMode_Data
        {
            Normal,
            Gradient,
            Buy_Sell,
        }

        public enum DayStartMode_Data
        {
            Server_Midnight,
            New_York_Midnight,
        }

        public enum HistSide_Data
        {
            Left,
            Right,
        }

        public enum HistWidth_Data
        {
            _15,
            _30,
            _50,
            _70,
            _100,
        }

        // ===== PARAMETERS =====

        [Parameter("Volume Mode:", DefaultValue = VolumeMode_Data.Gradient, Group = "==== JCO Volume Profile Daily ====")]
        public VolumeMode_Data VolumeMode_Input { get; set; }

        [Parameter("Day Start:", DefaultValue = DayStartMode_Data.Server_Midnight, Group = "==== JCO Volume Profile Daily ====")]
        public DayStartMode_Data DayStartMode_Input { get; set; }

        [Parameter("Row Height (pips):", DefaultValue = 2.0, MinValue = 0.2, Group = "==== JCO Volume Profile Daily ====")]
        public double RowHeightPips { get; set; }

        [Parameter("Source Timeframe:", DefaultValue = "Minute", Group = "==== JCO Volume Profile Daily ====")]
        public TimeFrame SourceTimeframe { get; set; }

        [Parameter("Lookback (days):", DefaultValue = 0, MinValue = 0, MaxValue = 10, Group = "==== JCO Volume Profile Daily ====")]
        public int Lookback { get; set; }

        // ==== Histogram ====

        [Parameter("Histogram Side:", DefaultValue = HistSide_Data.Left, Group = "==== Histogram ====")]
        public HistSide_Data HistSide_Input { get; set; }

        [Parameter("Histogram Width:", DefaultValue = HistWidth_Data._70, Group = "==== Histogram ====")]
        public HistWidth_Data HistWidth_Input { get; set; }

        [Parameter("Fill Histogram:", DefaultValue = true, Group = "==== Histogram ====")]
        public bool FillHistogram { get; set; }

        [Parameter("Display Max. Width (bars):", DefaultValue = 20, MinValue = 5, MaxValue = 500, Group = "==== Histogram ====")]
        public int DisplayWidthBars { get; set; }

        [Parameter("Display Max. Width (% visible):", DefaultValue = 20, MinValue = 5, MaxValue = 100, Group = "==== Histogram ====")]
        public int MaxWidthPercent { get; set; }

        [Parameter("Gradient Opacity:", DefaultValue = 60, MinValue = 5, MaxValue = 100, Group = "==== Histogram ====")]
        public int OpacityHist { get; set; }

        // ==== Colors Histogram ====

        [Parameter("Normal Color:", DefaultValue = "#B287CEEB", Group = "==== Colors Histogram ====")]
        public Color HistColor { get; set; }

        [Parameter("Gradient Min. Vol:", DefaultValue = "RoyalBlue", Group = "==== Colors Histogram ====")]
        public Color ColorGradient_Min { get; set; }

        [Parameter("Gradient Max. Vol:", DefaultValue = "OrangeRed", Group = "==== Colors Histogram ====")]
        public Color ColorGradient_Max { get; set; }

        [Parameter("Color Buy:", DefaultValue = "#9900BFFF", Group = "==== Colors Histogram ====")]
        public Color BuyColor { get; set; }

        [Parameter("Color Sell:", DefaultValue = "#99DC143C", Group = "==== Colors Histogram ====")]
        public Color SellColor { get; set; }

        // ==== Point of Control ====

        [Parameter("Show POC:", DefaultValue = true, Group = "==== Point of Control ====")]
        public bool ShowPOC { get; set; }

        [Parameter("Extend POC:", DefaultValue = false, Group = "==== Point of Control ====")]
        public bool ExtendPOC { get; set; }

        [Parameter("Color POC:", DefaultValue = "D0FFD700", Group = "==== Point of Control ====")]
        public Color ColorPOC { get; set; }

        [Parameter("LineStyle POC:", DefaultValue = LineStyle.Lines, Group = "==== Point of Control ====")]
        public LineStyle LineStylePOC { get; set; }

        [Parameter("Thickness POC:", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "==== Point of Control ====")]
        public int ThicknessPOC { get; set; }

        // ==== Value Area ====

        [Parameter("Show Value Area:", DefaultValue = true, Group = "==== Value Area ====")]
        public bool ShowVA { get; set; }

        [Parameter("VA Percent (%):", DefaultValue = 70, MinValue = 1, MaxValue = 100, Group = "==== Value Area ====")]
        public int PercentVA { get; set; }

        [Parameter("Extend VA:", DefaultValue = false, Group = "==== Value Area ====")]
        public bool ExtendVA { get; set; }

        [Parameter("Color VA Background:", DefaultValue = "#19F0F8FF", Group = "==== Value Area ====")]
        public Color VAColor { get; set; }

        [Parameter("Color VAH:", DefaultValue = "PowderBlue", Group = "==== Value Area ====")]
        public Color ColorVAH { get; set; }

        [Parameter("Color VAL:", DefaultValue = "PowderBlue", Group = "==== Value Area ====")]
        public Color ColorVAL { get; set; }

        [Parameter("Opacity VA:", DefaultValue = 10, MinValue = 5, MaxValue = 100, Group = "==== Value Area ====")]
        public int OpacityVA { get; set; }

        [Parameter("LineStyle VA:", DefaultValue = LineStyle.LinesDots, Group = "==== Value Area ====")]
        public LineStyle LineStyleVA { get; set; }

        [Parameter("Thickness VA:", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "==== Value Area ====")]
        public int ThicknessVA { get; set; }

        // ==== Volume Zones ====

        [Parameter("Show Volume Zones:", DefaultValue = true, Group = "==== Volume Zones ====")]
        public bool ShowVolumeZones { get; set; }

        [Parameter("Zone Threshold (% of max vol):", DefaultValue = 70, MinValue = 10, MaxValue = 100, Group = "==== Volume Zones ====")]
        public int VolumeZoneThreshold { get; set; }

        [Parameter("Zone Extension (rows):", DefaultValue = 0, MinValue = 0, MaxValue = 50, Group = "==== Volume Zones ====")]
        public int ZoneExtendRows { get; set; }

        [Parameter("Color Volume Zone:", DefaultValue = "#9370DB", Group = "==== Volume Zones ====")]
        public Color ColorVolumeZone { get; set; }

        [Parameter("Opacity Volume Zone:", DefaultValue = 30, MinValue = 5, MaxValue = 100, Group = "==== Volume Zones ====")]
        public int OpacityVolumeZone { get; set; }

        // ===== PAST SESSION DATA =====

        private class SessionVPData
        {
            public DateTime SessionStart;
            public DateTime SessionEnd;
            public string Prefix;
            public int FirstBarIndex = -1;
            public int LastBarIndex  = -1;
            public List<double> Segments          = new();
            public Dictionary<double, double> Volumes     = new();
            public Dictionary<double, double> VolumesUp   = new();
            public Dictionary<double, double> VolumesDown = new();
            public bool IsComputed  = false;
            public int PrevZoneCount = 0;
        }

        // ===== PRIVATE FIELDS =====

        private const string NOTIFY_CAPTION = "JCO Volume Profile Daily";

        private TimeZoneInfo _nyTimeZone;
        private Bars Source_Bars;
        private double rowHeight;

        // Price segments (rows)
        private List<double> Segments_VP = new();
        private double _todayHigh = double.MinValue;
        private double _todayLow = double.MaxValue;
        private double _todayOpen = 0;

        // Volume dictionaries (main VP)
        private Dictionary<double, double> VP_VolumesRank = new();
        private Dictionary<double, double> VP_VolumesRank_Up = new();
        private Dictionary<double, double> VP_VolumesRank_Down = new();

        // State
        private bool _isUpdateVP = false;
        private bool _isEndChart = false;
        private double _prevUpdatePrice = 0;
        private int _clearIdx_MainVP = 0;
        private bool _isPriceBased = false;

        // Performance source index
        private int _startIdx_Source = 0;
        private int _lastIdx_Source = 0;

        // Concurrent VP update
        private CancellationTokenSource _cts;
        private Task _mainVPTask;
        private readonly object _lockMainVP = new();
        private readonly object _lockSource = new();
        private readonly object _lockBar = new();
        private bool _liveVP_RunWorker = false;
        private List<Bar> _barsSourceList = new();
        private DateTime[] _barsTimeArray = Array.Empty<DateTime>();
        private int _liveStartIndex = 0;
        private List<double> _workerSegments = new();

        // Volume zones cleanup tracking (current day)
        private int _prevZoneCount = 0;

        // Past days
        private List<SessionVPData> _pastDays = new();
        private DateTime _lastTodayStart = default;
        private int _pastDaysLastBarCount = 0;
        private int _pastDaysLastFirstVisible = -1;
        private int _pastDaysLastLastVisible = -1;

        // Async loading
        private bool _startAsyncLoading = false;
        private bool _isLoadingComplete = false;
        private bool _isAsyncLoading = false;
        private PopupNotification _asyncBarsPopup = null;

        // ===== INITIALIZE =====

        protected override void Initialize()
        {
            // New York timezone (handles DST automatically on Windows)
            try { _nyTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); }
            catch
            {
                try { _nyTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); }
                catch { _nyTimeZone = null; }
            }

            rowHeight = Symbol.PipSize * RowHeightPips;

            Source_Bars = MarketData.GetBars(SourceTimeframe);

            // Track bar openings for live update
            Bars.BarOpened += (_) =>
            {
                _isUpdateVP = true;
                _prevUpdatePrice = _.Bars.LastBar.Close;
            };

            string tfStr = Chart.TimeFrame.ToString();
            _isPriceBased = tfStr.Contains("Renko") || tfStr.Contains("Range") || tfStr.Contains("Tick");

            DrawOnScreen("Calculating...");
            DrawOnScreen2("Taking too long? Increase the Row Height (pips)");
        }

        // ===== CALCULATE =====

        public override void Calculate(int index)
        {
            if (!IsLastBar)
            {
                DrawOnScreen("");
                DrawOnScreen2("");
            }

            // Only process bars from today
            DateTime todayStartUtc = GetSessionStartUtc();
            if (Bars.OpenTimes[index] < todayStartUtc)
                return;

            // Find the bar index corresponding to today's start
            int startIndex = Bars.OpenTimes.GetIndexByTime(todayStartUtc);

            // Clean VP dicts at the first bar of the day
            if (index == startIndex ||
                (index - 1) == startIndex && _isPriceBased ||
                (index - 1) == startIndex && (index - 1) != _clearIdx_MainVP)
                CleanUp_MainVP(index, startIndex);

            // Update today's high/low and rebuild price segments
            CreateSegments(index, startIndex);

            if (!IsLastBar)
            {
                VolumeProfile(startIndex, index);
                _isUpdateVP = true;
            }
            else
            {
                LiveVP_Concurrent(startIndex, index);

                if (!_isEndChart)
                {
                    LoadMoreHistory_IfNeeded();
                    _isEndChart = true;
                }

                // Past days
                if (Lookback > 0)
                {
                    DateTime todayStart = GetSessionStartUtc();

                    // Rebuild list when day changes
                    if (todayStart != _lastTodayStart)
                    {
                        CleanupPastDays();
                        _pastDays.Clear();
                        _lastTodayStart = todayStart;

                        for (int n = 1; n <= Lookback; n++)
                            _pastDays.Add(new SessionVPData
                            {
                                SessionStart = GetSessionStartUtc(n),
                                SessionEnd   = GetSessionStartUtc(n - 1),
                                Prefix       = $"D{n}",
                            });
                    }

                    // Redraw only when a new bar opened or the visible range changed (zoom/scroll)
                    int firstVis = Chart.FirstVisibleBarIndex;
                    int lastVis  = Chart.LastVisibleBarIndex;
                    bool needRedraw = Bars.Count      != _pastDaysLastBarCount
                                   || firstVis        != _pastDaysLastFirstVisible
                                   || lastVis         != _pastDaysLastLastVisible;

                    foreach (var d in _pastDays)
                    {
                        if (!d.IsComputed)
                        {
                            ComputePastDay(d);
                            needRedraw = true;
                        }
                        if (needRedraw)
                            DrawPastDay(d);
                    }

                    if (needRedraw)
                    {
                        _pastDaysLastBarCount      = Bars.Count;
                        _pastDaysLastFirstVisible  = firstVis;
                        _pastDaysLastLastVisible   = lastVis;
                    }
                }
            }
        }

        // ===== DAY START =====

        private DateTime GetSessionStartUtc(int daysAgo = 0)
        {
            DateTime nowUtc = Server.Time;

            if (DayStartMode_Input == DayStartMode_Data.Server_Midnight)
                return nowUtc.Date.AddDays(-daysAgo);

            // New York midnight
            if (_nyTimeZone == null)
                return nowUtc.Date.AddDays(-daysAgo);

            DateTime nowNy = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, _nyTimeZone);
            DateTime nyMidnight = nowNy.Date.AddDays(-daysAgo);
            return TimeZoneInfo.ConvertTimeToUtc(nyMidnight, _nyTimeZone);
        }

        // ===== CLEANUP =====

        private void CleanUp_MainVP(int index, int startIndex)
        {
            if (!IsLastBar)
                _startIdx_Source = _lastIdx_Source;

            VP_VolumesRank.Clear();
            VP_VolumesRank_Up.Clear();
            VP_VolumesRank_Down.Clear();

            _prevZoneCount = 0;
            _clearIdx_MainVP = index == startIndex ? index : (index - 1);
        }

        private void CleanupPastDays()
        {
            foreach (var data in _pastDays)
            {
                // Histogram bars
                for (int i = 0; i < data.Segments.Count; i++)
                {
                    Chart.RemoveObject($"{data.Prefix}_{i}_VP_Normal");
                    Chart.RemoveObject($"{data.Prefix}_{i}_VP_Buy");
                    Chart.RemoveObject($"{data.Prefix}_{i}_VP_Sell");
                }

                // POC + VA
                Chart.RemoveObject($"{data.Prefix}_POC");
                Chart.RemoveObject($"{data.Prefix}_VAH");
                Chart.RemoveObject($"{data.Prefix}_VAL");
                Chart.RemoveObject($"{data.Prefix}_RectVA");

                // Zones
                for (int i = 0; i < data.PrevZoneCount; i++)
                    Chart.RemoveObject($"{data.Prefix}_VZ_{i}");
            }
        }

        // ===== SEGMENTS =====

        private void CreateSegments(int index, int startIndex)
        {
            bool needRebuild = false;

            if (index == startIndex)
            {
                _todayHigh = double.MinValue;
                _todayLow = double.MaxValue;
                _todayOpen = Bars.OpenPrices[index];
                needRebuild = true;
            }

            if (Bars.HighPrices[index] > _todayHigh)
            {
                _todayHigh = Bars.HighPrices[index];
                needRebuild = true;
            }
            if (Bars.LowPrices[index] < _todayLow)
            {
                _todayLow = Bars.LowPrices[index];
                needRebuild = true;
            }

            if (!needRebuild) return;
            if (_todayHigh == double.MinValue || _todayLow == double.MaxValue) return;

            List<double> segs = new();
            double prev = _todayOpen;
            while (prev >= (_todayLow - rowHeight))
            {
                segs.Add(prev);
                prev = Math.Abs(prev - rowHeight);
            }
            prev = _todayOpen;
            while (prev <= (_todayHigh + rowHeight))
            {
                segs.Add(prev);
                prev = Math.Abs(prev + rowHeight);
            }
            Segments_VP = segs.OrderBy(x => x).ToList();
        }

        // ===== VOLUME PROFILE (main) =====

        private void VolumeProfile(int iStart, int index, bool isLoop = false, bool drawOnly = false)
        {
            if (!drawOnly)
                VP_Bars(index);

            if (Segments_VP.Count == 0 || isLoop)
                return;

            // X-axis boundaries — anchor to first visible bar (but not before day start)
            int visibleStart = Math.Max(iStart, Chart.FirstVisibleBarIndex);
            DateTime x1_Start = Bars.OpenTimes[visibleStart];

            // Effective width: capped at DisplayWidthBars and at MaxWidthPercent% of visible chart
            int visibleBars = Chart.LastVisibleBarIndex - Chart.FirstVisibleBarIndex + 1;
            int fromPercent = (int)(visibleBars * MaxWidthPercent / 100.0);
            int effectiveWidth = Math.Min(DisplayWidthBars, fromPercent);

            int displayEndIdx = visibleStart + effectiveWidth;
            DateTime x_displayEnd;
            if (displayEndIdx < Bars.Count)
            {
                x_displayEnd = Bars.OpenTimes[displayEndIdx];
            }
            else if (Bars.Count >= 2)
            {
                // Extrapolate beyond the last bar
                TimeSpan barDur = Bars.OpenTimes[Bars.Count - 1] - Bars.OpenTimes[Bars.Count - 2];
                x_displayEnd = Bars.OpenTimes[Bars.Count - 1]
                    .AddTicks(barDur.Ticks * (displayEndIdx - Bars.Count + 1));
            }
            else
            {
                x_displayEnd = Bars.OpenTimes[index];
            }

            double maxLength = x_displayEnd.Subtract(x1_Start).TotalMilliseconds;
            if (maxLength <= 0) return;

            // Width ratios
            double maxWidth = HistWidth_Input switch
            {
                HistWidth_Data._15 => 1.25,
                HistWidth_Data._30 => 1.50,
                HistWidth_Data._50 => 2.0,
                _ => 3.0
            };
            double maxHalfWidth = HistWidth_Input switch
            {
                HistWidth_Data._15 => 1.12,
                HistWidth_Data._30 => 1.25,
                HistWidth_Data._50 => 1.40,
                _ => 1.75
            };

            double proportion_VP = maxLength - (maxLength / maxWidth);
            if (HistWidth_Input == HistWidth_Data._100)
                proportion_VP = maxLength;

            bool useGradient = VolumeMode_Input == VolumeMode_Data.Gradient;
            bool isBuySell = VolumeMode_Input == VolumeMode_Data.Buy_Sell;
            bool histRight = HistSide_Input == HistSide_Data.Right;
            string prefix = $"{iStart}";

            double maxNormal = !isBuySell && VP_VolumesRank.Any() ? VP_VolumesRank.Values.Max() : 0;
            double buyMax = isBuySell && VP_VolumesRank_Up.Any() ? VP_VolumesRank_Up.Values.Max() : 0;
            double sellMax = isBuySell && VP_VolumesRank_Down.Any() ? VP_VolumesRank_Down.Values.Max() : 0;
            double maxSide = Math.Max(buyMax, sellMax);

            for (int i = 0; i < Segments_VP.Count; i++)
            {
                double priceKey = Segments_VP[i];
                if (!VP_VolumesRank.ContainsKey(priceKey)) continue;

                double lowerY = priceKey - rowHeight;
                double upperY = priceKey;

                if (!isBuySell)
                {
                    // Normal or Gradient
                    double vol = VP_VolumesRank[priceKey];
                    if (maxNormal <= 0) continue;

                    double dynLength = (vol * proportion_VP) / maxNormal;
                    DateTime x2 = x1_Start.AddMilliseconds(dynLength);

                    Color histColor = HistColor;
                    if (useGradient)
                    {
                        double intensity = vol / maxNormal;
                        int A = (int)(2.55 * OpacityHist);
                        int R = (int)Math.Round(ColorGradient_Min.R + (ColorGradient_Max.R - ColorGradient_Min.R) * intensity);
                        int G = (int)Math.Round(ColorGradient_Min.G + (ColorGradient_Max.G - ColorGradient_Min.G) * intensity);
                        int B = (int)Math.Round(ColorGradient_Min.B + (ColorGradient_Max.B - ColorGradient_Min.B) * intensity);
                        histColor = Color.FromArgb(A, R, G, B);
                    }

                    ChartRectangle rect = Chart.DrawRectangle($"{prefix}_{i}_VP_Normal", x1_Start, lowerY, x2, upperY, histColor);
                    if (FillHistogram) rect.IsFilled = true;

                    if (histRight)
                    {
                        rect.Time1 = x_displayEnd;
                        rect.Time2 = x_displayEnd.AddMilliseconds(-dynLength);
                    }
                }
                else
                {
                    // Buy vs Sell
                    if (maxSide <= 0) continue;

                    double currentBuy = VP_VolumesRank_Up.ContainsKey(priceKey) ? VP_VolumesRank_Up[priceKey] : 0;
                    double currentSell = VP_VolumesRank_Down.ContainsKey(priceKey) ? VP_VolumesRank_Down[priceKey] : 0;

                    double dynBuy = (currentBuy * (maxLength - (maxLength / maxHalfWidth))) / maxSide;
                    double dynSell = (currentSell * proportion_VP) / maxSide;

                    ChartRectangle buyRect = Chart.DrawRectangle($"{prefix}_{i}_VP_Buy", x1_Start, lowerY, x1_Start.AddMilliseconds(dynBuy), upperY, BuyColor);
                    ChartRectangle sellRect = Chart.DrawRectangle($"{prefix}_{i}_VP_Sell", x1_Start, lowerY, x1_Start.AddMilliseconds(dynSell), upperY, SellColor);

                    if (FillHistogram) { buyRect.IsFilled = true; sellRect.IsFilled = true; }

                    if (histRight)
                    {
                        buyRect.Time1 = x_displayEnd;
                        buyRect.Time2 = x_displayEnd.AddMilliseconds(-dynBuy);
                        sellRect.Time1 = x_displayEnd;
                        sellRect.Time2 = x_displayEnd.AddMilliseconds(-dynSell);
                    }
                }
            }

            // Draw VA + POC
            if (VP_VolumesRank.Count > 0 && (ShowVA || ShowPOC))
                Draw_VA_POC(prefix, x1_Start, x_displayEnd);

            // Draw volume zones
            if (VP_VolumesRank.Count > 0)
                Draw_VolumeZones(x1_Start, Bars.OpenTimes[index], prefix, Segments_VP, VP_VolumesRank, ref _prevZoneCount);
        }

        // ===== VP BARS (volume calculation) =====

        /*
            The Volume Calculation is exported, with adaptations, from FXcoder's VP 10.1.
            https://gitlab.com/fxcoder-mql/vp
        */
        private void VP_Bars(int index)
        {
            DateTime startTime = Bars.OpenTimes[index];
            DateTime endTime = IsLastBar && Bars.OpenTimes[index] == Bars.LastBar.OpenTime
                ? Source_Bars.LastBar.OpenTime
                : Bars.OpenTimes[index + 1];

            int startSrcIdx = !IsLastBar ? _lastIdx_Source : _startIdx_Source;
            bool trackBuySell = VolumeMode_Input == VolumeMode_Data.Buy_Sell;

            for (int k = startSrcIdx; k < Source_Bars.Count; ++k)
            {
                Bar volBar = Source_Bars[k];

                if (volBar.OpenTime < startTime || volBar.OpenTime > endTime)
                {
                    if (volBar.OpenTime > endTime)
                    {
                        _lastIdx_Source = k;
                        break;
                    }
                    continue;
                }

                bool isBullish = volBar.Close >= volBar.Open;
                // OHLC average tick volume
                double avgVol = volBar.TickVolume / (volBar.Open + volBar.High + volBar.Low + volBar.Close / 4.0);

                if (isBullish)
                {
                    for (int i = 0; i < Segments_VP.Count; i++)
                    {
                        double seg = Segments_VP[i];
                        if (seg <= volBar.Open && seg >= volBar.Low)
                            AddVolume(seg, avgVol, true, trackBuySell);
                        if (seg <= volBar.High && seg >= volBar.Low)
                            AddVolume(seg, avgVol, true, trackBuySell);
                        if (seg <= volBar.High && seg >= volBar.Close)
                            AddVolume(seg, avgVol, true, trackBuySell);
                    }
                }
                else
                {
                    for (int i = 0; i < Segments_VP.Count; i++)
                    {
                        double seg = Segments_VP[i];
                        if (seg >= volBar.Open && seg <= volBar.High)
                            AddVolume(seg, avgVol, false, trackBuySell);
                        if (seg <= volBar.High && seg >= volBar.Low)
                            AddVolume(seg, avgVol, false, trackBuySell);
                        if (seg >= volBar.Low && seg <= volBar.Close)
                            AddVolume(seg, avgVol, false, trackBuySell);
                    }
                }
            }

            void AddVolume(double priceKey, double vol, bool bullish, bool bs)
            {
                if (!VP_VolumesRank.ContainsKey(priceKey))
                    VP_VolumesRank.Add(priceKey, vol);
                else
                    VP_VolumesRank[priceKey] += vol;

                if (!bs) return;

                if (bullish)
                {
                    if (!VP_VolumesRank_Up.ContainsKey(priceKey))
                        VP_VolumesRank_Up.Add(priceKey, vol);
                    else
                        VP_VolumesRank_Up[priceKey] += vol;
                }
                else
                {
                    if (!VP_VolumesRank_Down.ContainsKey(priceKey))
                        VP_VolumesRank_Down.Add(priceKey, vol);
                    else
                        VP_VolumesRank_Down[priceKey] += vol;
                }
            }
        }

        // ===== PAST DAYS COMPUTATION =====

        private void ComputePastDay(SessionVPData data)
        {
            data.Segments.Clear();
            data.Volumes.Clear();
            data.VolumesUp.Clear();
            data.VolumesDown.Clear();
            data.FirstBarIndex = -1;
            data.LastBarIndex  = -1;

            // 1. Find session bounds on chart timeframe
            double sessionHigh = double.MinValue;
            double sessionLow  = double.MaxValue;
            double sessionOpen = 0;

            for (int i = 0; i < Bars.Count; i++)
            {
                DateTime t = Bars.OpenTimes[i];
                if (t < data.SessionStart) continue;
                if (t >= data.SessionEnd) break;

                if (data.FirstBarIndex == -1)
                {
                    data.FirstBarIndex = i;
                    sessionOpen = Bars.OpenPrices[i];
                }

                data.LastBarIndex = i;

                if (Bars.HighPrices[i] > sessionHigh) sessionHigh = Bars.HighPrices[i];
                if (Bars.LowPrices[i] < sessionLow)  sessionLow  = Bars.LowPrices[i];
            }

            if (data.FirstBarIndex == -1 || sessionHigh == double.MinValue)
            {
                data.IsComputed = true;
                return;
            }

            // 2. Build segments from session open (same logic as CreateSegments)
            var segs = new List<double>();
            double prev = sessionOpen;
            while (prev >= sessionLow - rowHeight)
            {
                segs.Add(prev);
                prev = Math.Abs(prev - rowHeight);
            }
            prev = sessionOpen;
            while (prev <= sessionHigh + rowHeight)
            {
                segs.Add(prev);
                prev = Math.Abs(prev + rowHeight);
            }
            data.Segments = segs.OrderBy(x => x).ToList();

            // 3. Accumulate volume from source bars within the session
            bool trackBS = VolumeMode_Input == VolumeMode_Data.Buy_Sell;

            for (int k = 0; k < Source_Bars.Count; k++)
            {
                Bar volBar = Source_Bars[k];
                if (volBar.OpenTime < data.SessionStart) continue;
                if (volBar.OpenTime >= data.SessionEnd) break;

                bool isBullish = volBar.Close >= volBar.Open;
                double avgVol = volBar.TickVolume / (volBar.Open + volBar.High + volBar.Low + volBar.Close / 4.0);

                for (int i = 0; i < data.Segments.Count; i++)
                {
                    double seg = data.Segments[i];
                    if (isBullish)
                    {
                        if (seg <= volBar.Open && seg >= volBar.Low) AddVol(seg, avgVol, true, trackBS);
                        if (seg <= volBar.High && seg >= volBar.Low) AddVol(seg, avgVol, true, trackBS);
                        if (seg <= volBar.High && seg >= volBar.Close) AddVol(seg, avgVol, true, trackBS);
                    }
                    else
                    {
                        if (seg >= volBar.Open && seg <= volBar.High) AddVol(seg, avgVol, false, trackBS);
                        if (seg <= volBar.High && seg >= volBar.Low) AddVol(seg, avgVol, false, trackBS);
                        if (seg >= volBar.Low && seg <= volBar.Close) AddVol(seg, avgVol, false, trackBS);
                    }
                }
            }

            data.IsComputed = true;

            void AddVol(double priceKey, double vol, bool bullish, bool bs)
            {
                if (!data.Volumes.ContainsKey(priceKey)) data.Volumes[priceKey] = vol;
                else data.Volumes[priceKey] += vol;

                if (!bs) return;
                if (bullish)
                {
                    if (!data.VolumesUp.ContainsKey(priceKey)) data.VolumesUp[priceKey] = vol;
                    else data.VolumesUp[priceKey] += vol;
                }
                else
                {
                    if (!data.VolumesDown.ContainsKey(priceKey)) data.VolumesDown[priceKey] = vol;
                    else data.VolumesDown[priceKey] += vol;
                }
            }
        }

        // ===== PAST DAY DRAWING =====

        private void DrawPastDay(SessionVPData data)
        {
            if (!data.IsComputed || data.FirstBarIndex < 0 || data.Segments.Count == 0 || data.Volumes.Count == 0)
                return;

            DateTime xLeft  = Bars.OpenTimes[data.FirstBarIndex];
            DateTime xRight = Bars.OpenTimes[data.LastBarIndex];

            // Histogram width — same logic as current day but anchored to session first bar
            int visibleBars = Chart.LastVisibleBarIndex - Chart.FirstVisibleBarIndex + 1;
            int fromPercent = (int)(visibleBars * MaxWidthPercent / 100.0);
            int effectiveWidth = Math.Min(DisplayWidthBars, fromPercent);

            int displayEndIdx = data.FirstBarIndex + effectiveWidth;
            DateTime x_histEnd;
            if (displayEndIdx < Bars.Count)
            {
                x_histEnd = Bars.OpenTimes[displayEndIdx];
            }
            else if (Bars.Count >= 2)
            {
                TimeSpan barDur = Bars.OpenTimes[Bars.Count - 1] - Bars.OpenTimes[Bars.Count - 2];
                x_histEnd = Bars.OpenTimes[Bars.Count - 1].AddTicks(barDur.Ticks * (displayEndIdx - Bars.Count + 1));
            }
            else
            {
                x_histEnd = xLeft;
            }

            double maxLength = x_histEnd.Subtract(xLeft).TotalMilliseconds;
            if (maxLength <= 0) return;

            double maxWidth = HistWidth_Input switch
            {
                HistWidth_Data._15 => 1.25,
                HistWidth_Data._30 => 1.50,
                HistWidth_Data._50 => 2.0,
                _ => 3.0
            };
            double maxHalfWidth = HistWidth_Input switch
            {
                HistWidth_Data._15 => 1.12,
                HistWidth_Data._30 => 1.25,
                HistWidth_Data._50 => 1.40,
                _ => 1.75
            };

            double proportion_VP = maxLength - (maxLength / maxWidth);
            if (HistWidth_Input == HistWidth_Data._100)
                proportion_VP = maxLength;

            bool useGradient = VolumeMode_Input == VolumeMode_Data.Gradient;
            bool isBuySell   = VolumeMode_Input == VolumeMode_Data.Buy_Sell;
            bool histRight   = HistSide_Input == HistSide_Data.Right;
            string prefix    = data.Prefix;

            double maxNormal = !isBuySell && data.Volumes.Any() ? data.Volumes.Values.Max() : 0;
            double buyMax    = isBuySell && data.VolumesUp.Any()   ? data.VolumesUp.Values.Max()   : 0;
            double sellMax   = isBuySell && data.VolumesDown.Any() ? data.VolumesDown.Values.Max() : 0;
            double maxSide   = Math.Max(buyMax, sellMax);

            for (int i = 0; i < data.Segments.Count; i++)
            {
                double priceKey = data.Segments[i];
                if (!data.Volumes.ContainsKey(priceKey)) continue;

                double lowerY = priceKey - rowHeight;
                double upperY = priceKey;

                if (!isBuySell)
                {
                    double vol = data.Volumes[priceKey];
                    if (maxNormal <= 0) continue;

                    double dynLength = (vol * proportion_VP) / maxNormal;
                    DateTime x2 = xLeft.AddMilliseconds(dynLength);

                    Color histColor = HistColor;
                    if (useGradient)
                    {
                        double intensity = vol / maxNormal;
                        int A = (int)(2.55 * OpacityHist);
                        int R = (int)Math.Round(ColorGradient_Min.R + (ColorGradient_Max.R - ColorGradient_Min.R) * intensity);
                        int G = (int)Math.Round(ColorGradient_Min.G + (ColorGradient_Max.G - ColorGradient_Min.G) * intensity);
                        int B = (int)Math.Round(ColorGradient_Min.B + (ColorGradient_Max.B - ColorGradient_Min.B) * intensity);
                        histColor = Color.FromArgb(A, R, G, B);
                    }

                    ChartRectangle rect = Chart.DrawRectangle($"{prefix}_{i}_VP_Normal", xLeft, lowerY, x2, upperY, histColor);
                    if (FillHistogram) rect.IsFilled = true;

                    if (histRight)
                    {
                        rect.Time1 = x_histEnd;
                        rect.Time2 = x_histEnd.AddMilliseconds(-dynLength);
                    }
                }
                else
                {
                    if (maxSide <= 0) continue;

                    double currentBuy  = data.VolumesUp.ContainsKey(priceKey)   ? data.VolumesUp[priceKey]   : 0;
                    double currentSell = data.VolumesDown.ContainsKey(priceKey) ? data.VolumesDown[priceKey] : 0;

                    double dynBuy  = (currentBuy  * (maxLength - (maxLength / maxHalfWidth))) / maxSide;
                    double dynSell = (currentSell * proportion_VP) / maxSide;

                    ChartRectangle buyRect  = Chart.DrawRectangle($"{prefix}_{i}_VP_Buy",  xLeft, lowerY, xLeft.AddMilliseconds(dynBuy),  upperY, BuyColor);
                    ChartRectangle sellRect = Chart.DrawRectangle($"{prefix}_{i}_VP_Sell", xLeft, lowerY, xLeft.AddMilliseconds(dynSell), upperY, SellColor);

                    if (FillHistogram) { buyRect.IsFilled = true; sellRect.IsFilled = true; }

                    if (histRight)
                    {
                        buyRect.Time1  = x_histEnd; buyRect.Time2  = x_histEnd.AddMilliseconds(-dynBuy);
                        sellRect.Time1 = x_histEnd; sellRect.Time2 = x_histEnd.AddMilliseconds(-dynSell);
                    }
                }
            }

            // POC + VA bounded to this session
            if (data.Volumes.Count > 0 && (ShowVA || ShowPOC))
                Draw_VA_POC(prefix, xLeft, xRight, data.Segments, data.Volumes, isPastDay: true);

            // Zones extend to the current (rightmost) bar
            DateTime xZoneRight = Bars.OpenTimes[Bars.Count - 1];
            if (data.Volumes.Count > 0)
                Draw_VolumeZones(xLeft, xZoneRight, prefix, data.Segments, data.Volumes, ref data.PrevZoneCount);
        }

        // ===== LIVE UPDATE (concurrent) =====

        private void LiveVP_Concurrent(int startIndex, int index)
        {
            double price = Bars.ClosePrices[index];
            bool update = Math.Abs(price - _prevUpdatePrice) >= (rowHeight * 2) || _isUpdateVP;

            if (update)
            {
                if (Bars.Count > _barsTimeArray.Length)
                    lock (_lockBar)
                        _barsTimeArray = Bars.OpenTimes.ToArray();

                lock (_lockSource)
                {
                    _barsSourceList = new List<Bar>(Source_Bars);
                    _workerSegments = new List<double>(Segments_VP);
                }

                _liveVP_RunWorker = true;
            }

            _cts ??= new CancellationTokenSource();
            _mainVPTask ??= Task.Run(() => LiveVP_Worker(_cts.Token));
            _liveStartIndex = startIndex;

            if (index != startIndex)
                lock (_lockMainVP)
                    VolumeProfile(startIndex, index, false, true);
        }

        private void LiveVP_Worker(CancellationToken token)
        {
            var Worker_Normal = new Dictionary<double, double>();
            var Worker_Up = new Dictionary<double, double>();
            var Worker_Down = new Dictionary<double, double>();

            DateTime lastTime = new();
            IEnumerable<DateTime> TimesCopy = Array.Empty<DateTime>();
            IEnumerable<Bar> BarsCopy = new List<Bar>();

            while (!token.IsCancellationRequested)
            {
                if (!_liveVP_RunWorker)
                {
                    Thread.Sleep(100);
                    continue;
                }

                try
                {
                    Worker_Normal = new();
                    Worker_Up = new();
                    Worker_Down = new();

                    int startIdx = _liveStartIndex;
                    DateTime lastBarTime = GetByInvoke(() => Bars.LastBar.OpenTime);

                    if (lastTime != lastBarTime)
                    {
                        lock (_lockBar)
                            TimesCopy = _barsTimeArray.Skip(startIdx);
                        lastTime = lastBarTime;
                    }
                    int endIdx = TimesCopy.Count();

                    IEnumerable<Bar> srcCopy;
                    List<double> segCopy;
                    lock (_lockSource)
                    {
                        srcCopy = _barsSourceList.Skip(_startIdx_Source);
                        segCopy = new List<double>(_workerSegments);
                    }
                    BarsCopy = srcCopy;

                    bool trackBS = VolumeMode_Input == VolumeMode_Data.Buy_Sell;

                    for (int i = 0; i < endIdx; i++)
                        Worker_VP_Bars(i, i == endIdx - 1, segCopy, BarsCopy, trackBS);

                    lock (_lockMainVP)
                    {
                        VP_VolumesRank = Worker_Normal;
                        VP_VolumesRank_Up = Worker_Up;
                        VP_VolumesRank_Down = Worker_Down;

                        _isUpdateVP = false;
                        try { _prevUpdatePrice = BarsCopy.Last().Close; } catch { }
                    }
                }
                catch (Exception e) { Print($"[JCO VP Daily] Worker error: {e.Message}"); }

                _liveVP_RunWorker = false;
            }

            void Worker_VP_Bars(int idx, bool isLast, List<double> segs, IEnumerable<Bar> bars, bool trackBS)
            {
                DateTime startTime = TimesCopy.ElementAt(idx);
                DateTime endTime = isLast ? bars.Last().OpenTime : TimesCopy.ElementAt(idx + 1);

                foreach (Bar volBar in bars)
                {
                    if (volBar.OpenTime < startTime || volBar.OpenTime > endTime)
                    {
                        if (volBar.OpenTime > endTime) break;
                        continue;
                    }

                    bool isBullish = volBar.Close >= volBar.Open;
                    double avgVol = volBar.TickVolume / (volBar.Open + volBar.High + volBar.Low + volBar.Close / 4.0);

                    if (isBullish)
                    {
                        foreach (double seg in segs)
                        {
                            if (seg <= volBar.Open && seg >= volBar.Low) AddW(seg, avgVol, true, trackBS);
                            if (seg <= volBar.High && seg >= volBar.Low) AddW(seg, avgVol, true, trackBS);
                            if (seg <= volBar.High && seg >= volBar.Close) AddW(seg, avgVol, true, trackBS);
                        }
                    }
                    else
                    {
                        foreach (double seg in segs)
                        {
                            if (seg >= volBar.Open && seg <= volBar.High) AddW(seg, avgVol, false, trackBS);
                            if (seg <= volBar.High && seg >= volBar.Low) AddW(seg, avgVol, false, trackBS);
                            if (seg >= volBar.Low && seg <= volBar.Close) AddW(seg, avgVol, false, trackBS);
                        }
                    }
                }

                void AddW(double priceKey, double vol, bool bullish, bool bs)
                {
                    if (!Worker_Normal.ContainsKey(priceKey)) Worker_Normal.Add(priceKey, vol);
                    else Worker_Normal[priceKey] += vol;

                    if (!bs) return;
                    if (bullish)
                    {
                        if (!Worker_Up.ContainsKey(priceKey)) Worker_Up.Add(priceKey, vol);
                        else Worker_Up[priceKey] += vol;
                    }
                    else
                    {
                        if (!Worker_Down.ContainsKey(priceKey)) Worker_Down.Add(priceKey, vol);
                        else Worker_Down[priceKey] += vol;
                    }
                }
            }
        }

        // ===== DESTROY =====

        protected override void OnDestroy()
        {
            CleanupPastDays();
            _cts?.Cancel();
        }

        // ===== VOLUME ZONES DRAWING =====

        private void Draw_VolumeZones(DateTime xLeft, DateTime xRight, string prefix,
            List<double> segs, Dictionary<double, double> vols, ref int prevZoneCount)
        {
            // Remove zones from previous draw
            for (int i = 0; i < prevZoneCount; i++)
                Chart.RemoveObject($"{prefix}_VZ_{i}");

            if (!ShowVolumeZones || vols.Count == 0)
            {
                prevZoneCount = 0;
                return;
            }

            double maxVol = vols.Values.Max();
            double threshold = maxVol * VolumeZoneThreshold / 100.0;
            int alpha = (int)(2.55 * OpacityVolumeZone);
            Color zoneColor = Color.FromArgb(alpha, ColorVolumeZone.R, ColorVolumeZone.G, ColorVolumeZone.B);

            // 1. Collect raw zones (consecutive segments above threshold)
            var rawZones = new List<(double bottom, double top)>();
            bool inZone = false;
            double zoneBottom = 0;
            double zoneTop = 0;

            for (int i = 0; i < segs.Count; i++)
            {
                double priceKey = segs[i];
                bool above = vols.ContainsKey(priceKey) && vols[priceKey] >= threshold;

                if (above && !inZone)
                {
                    zoneBottom = priceKey - rowHeight;
                    zoneTop = priceKey;
                    inZone = true;
                }
                else if (above && inZone)
                {
                    zoneTop = priceKey;
                }
                else if (!above && inZone)
                {
                    rawZones.Add((zoneBottom, zoneTop));
                    inZone = false;
                }
            }
            if (inZone)
                rawZones.Add((zoneBottom, zoneTop));

            // 2. Extend each zone by ZoneExtendRows rows above and below
            if (ZoneExtendRows > 0)
            {
                double extend = ZoneExtendRows * rowHeight;
                for (int i = 0; i < rawZones.Count; i++)
                    rawZones[i] = (rawZones[i].bottom - extend, rawZones[i].top + extend);
            }

            // 3. Merge zones that touch or overlap (zones are already sorted bottom-up)
            var merged = new List<(double bottom, double top)>();
            foreach (var z in rawZones)
            {
                if (merged.Count == 0 || z.bottom > merged[^1].top)
                    merged.Add(z);
                else
                    merged[^1] = (merged[^1].bottom, Math.Max(merged[^1].top, z.top));
            }

            // 4. Draw
            int zoneIdx = 0;
            foreach (var z in merged)
            {
                ChartRectangle r = Chart.DrawRectangle($"{prefix}_VZ_{zoneIdx++}", xLeft, z.bottom, xRight, z.top, zoneColor);
                r.IsFilled = true;
            }

            prevZoneCount = zoneIdx;
        }

        // ===== VA + POC DRAWING =====

        private void Draw_VA_POC(string prefix, DateTime x1_Start, DateTime xBar,
            List<double> segs = null, Dictionary<double, double> vols = null, bool isPastDay = false)
        {
            double[] va = VA_Calculation(segs, vols);
            if (va == null || va.Length < 3) return;

            double priceVAL = va[0];
            double priceVAH = va[1];
            double pricePOC = va[2];

            // Extension endpoint (next day midnight) — only for current day
            DateTime extDate = isPastDay ? xBar : GetSessionStartUtc().AddDays(1);

            if (ShowPOC || ShowVA)
            {
                ChartTrendLine pocLine = Chart.DrawTrendLine($"{prefix}_POC", x1_Start, pricePOC - rowHeight, xBar, pricePOC - rowHeight, ColorPOC);
                pocLine.LineStyle = LineStylePOC;
                pocLine.Thickness = ThicknessPOC;
                pocLine.Comment = "POC";
                if (!isPastDay && ExtendPOC) pocLine.Time2 = extDate;
            }

            if (ShowVA)
            {
                ChartTrendLine vahLine = Chart.DrawTrendLine($"{prefix}_VAH", x1_Start, priceVAH + rowHeight, xBar, priceVAH + rowHeight, ColorVAH);
                ChartTrendLine valLine = Chart.DrawTrendLine($"{prefix}_VAL", x1_Start, priceVAL, xBar, priceVAL, ColorVAL);

                vahLine.LineStyle = LineStyleVA; vahLine.Thickness = ThicknessVA; vahLine.Comment = "VAH";
                valLine.LineStyle = LineStyleVA; valLine.Thickness = ThicknessVA; valLine.Comment = "VAL";

                int vaAlpha = (int)(2.55 * OpacityVA);
                Color vaFill = Color.FromArgb(vaAlpha, VAColor.R, VAColor.G, VAColor.B);
                ChartRectangle rectVA = Chart.DrawRectangle($"{prefix}_RectVA", x1_Start, priceVAL, xBar, priceVAH + rowHeight, vaFill);
                rectVA.IsFilled = true;

                if (!isPastDay && ExtendVA)
                {
                    vahLine.Time2 = extDate;
                    valLine.Time2 = extDate;
                    rectVA.Time2 = extDate;
                }
            }
        }

        // ===== VA CALCULATION (standard Market Profile) =====

        /*
            Standard Market Profile Value Area calculation.
            Reference: https://onlinelibrary.wiley.com/doi/pdf/10.1002/9781118659724.app1
        */
        private double[] VA_Calculation(List<double> segs = null, Dictionary<double, double> vols = null)
        {
            segs ??= Segments_VP;
            vols ??= VP_VolumesRank;

            if (vols.Count < 4) return null;

            // Find POC (Point of Control = price with maximum volume)
            double maxVol = vols.Values.Max();
            double pricePOC = 0;
            foreach (var kv in vols)
                if (kv.Value == maxVol) { pricePOC = kv.Key; break; }

            double totalVol = vols.Values.Sum();
            double targetVA = Math.Round((PercentVA * totalVol) / 100.0);

            // Prices above and below POC, sorted from POC outward
            List<double> upKeys = segs
                .Where(p => vols.ContainsKey(p) && p > pricePOC)
                .OrderBy(p => p).ToList();

            List<double> downKeys = segs
                .Where(p => vols.ContainsKey(p) && p < pricePOC)
                .OrderByDescending(p => p).ToList();

            if (!upKeys.Any() || !downKeys.Any())
                return new[] { pricePOC - rowHeight * 2, pricePOC + rowHeight / 2, pricePOC };

            double sumVA = maxVol;
            double priceVAH = pricePOC;
            double priceVAL = pricePOC;

            int uIdx = 0;
            int dIdx = 0;

            while (sumVA < targetVA)
            {
                // Sum of next 2 prices above current VAH
                double sum2Up = 0;
                int nextUi = uIdx;
                while (nextUi < upKeys.Count && nextUi < uIdx + 2)
                    sum2Up += vols[upKeys[nextUi++]];

                // Sum of next 2 prices below current VAL
                double sum2Down = 0;
                int nextDi = dIdx;
                while (nextDi < downKeys.Count && nextDi < dIdx + 2)
                    sum2Down += vols[downKeys[nextDi++]];

                if (sum2Up == 0 && sum2Down == 0) break;

                if (sum2Up >= sum2Down && uIdx < upKeys.Count)
                {
                    // Expand upward
                    for (int k = uIdx; k < nextUi; k++)
                    {
                        sumVA += vols[upKeys[k]];
                        priceVAH = upKeys[k];
                    }
                    uIdx = nextUi;
                }
                else if (dIdx < downKeys.Count)
                {
                    // Expand downward
                    for (int k = dIdx; k < nextDi; k++)
                    {
                        sumVA += vols[downKeys[k]];
                        priceVAL = downKeys[k];
                    }
                    dIdx = nextDi;
                }
                else break;
            }

            return new[] { priceVAL, priceVAH, pricePOC };
        }

        // ===== HISTORY LOADING =====

        public void LoadMoreHistory_IfNeeded()
        {
            DateTime loadTarget = GetSessionStartUtc(Lookback);

            if (Source_Bars.OpenTimes.FirstOrDefault() > loadTarget)
            {
                _startAsyncLoading = false;
                _isLoadingComplete = false;
                _isAsyncLoading = true;
                Timer.Start(TimeSpan.FromSeconds(0.5));
            }
        }

        protected override void OnTimer()
        {
            if (!_isAsyncLoading) return;

            if (!_startAsyncLoading)
            {
                _asyncBarsPopup = Notifications.ShowPopup(
                    NOTIFY_CAPTION,
                    $"[{Symbol.Name}] Loading async {SourceTimeframe.ShortName} bars...",
                    PopupNotificationState.InProgress);
            }

            if (!_isLoadingComplete)
            {
                DateTime loadTarget = GetSessionStartUtc(Lookback);

                Source_Bars.LoadMoreHistoryAsync(args =>
                {
                    DateTime firstDate = args.Bars.FirstOrDefault().OpenTime;
                    if (firstDate != default && firstDate <= loadTarget)
                    {
                        if (_asyncBarsPopup.State != PopupNotificationState.Success)
                            _asyncBarsPopup.Complete(PopupNotificationState.Success);
                        _isLoadingComplete = true;
                    }
                });

                _startAsyncLoading = true;
            }
            else
            {
                // Reload complete - recalculate current day
                _startIdx_Source = 0;
                _lastIdx_Source = 0;
                _isUpdateVP = true;
                _isAsyncLoading = false;

                // Recompute past days with newly loaded data
                foreach (var d in _pastDays)
                    d.IsComputed = false;

                Timer.Stop();
            }
        }

        // ===== UTILITIES =====

        /*
            GetByInvoke: safely access cTrader objects from background threads.
            Code generated by LLM, adapted from Free Volume Profile v2.0.
        */
        public T GetByInvoke<T>(Func<T> func)
        {
            T result = default;
            var done = new ManualResetEventSlim(false);
            BeginInvokeOnMainThread(() =>
            {
                try { result = func(); }
                finally { done.Set(); }
            });
            done.Wait();
            return result;
        }

        private void DrawOnScreen(string msg)
        {
            Chart.DrawStaticText("jco_msg1", msg, VerticalAlignment.Top, HorizontalAlignment.Center, Color.LightBlue);
        }

        private void DrawOnScreen2(string msg)
        {
            Chart.DrawStaticText("jco_msg2", msg, VerticalAlignment.Top, HorizontalAlignment.Left, Color.LightBlue);
        }
    }
}
