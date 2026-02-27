# JCO Volume Profile Daily

![JCO Volume Profile Daily](assets/preview.png)

A simplified daily volume profile indicator for cTrader, based on [Free Volume Profile v2.0](https://github.com/srlcarlg/free-volume-profile) by srlcarlg.
Volume calculation adapted from [FXcoder VP 10.1](https://gitlab.com/fxcoder-mql/vp) (MIT).

---

## Features

- **Current day + optional lookback** — profile resets at midnight (Server UTC or New York, DST-aware); up to 10 past days displayed simultaneously
- **3 display modes** — Normal, Gradient, Buy/Sell delta
- **Histogram anchored to first visible bar** — stays readable whatever the zoom level
- **Dynamic display width** — capped at a maximum number of bars and a percentage of the visible chart
- **Point of Control (POC)** — price with highest traded volume
- **Value Area (VA)** — standard Market Profile algorithm (default 70%)
- **Volume Zones** — automatic detection of high-volume price clusters, with extension and merge; past day zones extend to the current bar
- **Concurrent background update** — non-blocking live recalculation via background Task

---

## Installation

1. Download or clone this repository
2. Open the `.csproj` in Visual Studio / Rider, or build from the command line:
   ```
   dotnet build
   ```
3. The compiled `.algo` file is output at the solution root
4. In cTrader, go to **Automate → Indicators → Import** and select the `.algo` file

**Requirements:** .NET 6.0, cTrader 4.x

---

## Parameters

### `==== JCO Volume Profile Daily ====`

| Parameter | Default | Description |
|-----------|---------|-------------|
| Volume Mode | `Gradient` | Display style: `Normal`, `Gradient`, `Buy_Sell` |
| Day Start | `Server_Midnight` | Session boundary: `Server_Midnight` (UTC) or `New_York_Midnight` (DST-aware) |
| Row Height (pips) | `2.0` | Height of each volume row in pips (min 0.2) |
| Source Timeframe | `Minute` | Timeframe used for volume calculation (lower = more precise, slower) |
| Lookback (days) | `0` | Number of past sessions to display in addition to the current day (0 = today only, max 10) |

### `==== Histogram ====`

| Parameter | Default | Description |
|-----------|---------|-------------|
| Histogram Side | `Left` | Histogram grows from `Left` or `Right` |
| Histogram Width | `_70` | Maximum bar width as a fraction of the display span (`_15` / `_30` / `_50` / `_70` / `_100`) |
| Fill Histogram | `true` | Fill rectangles or draw outline only |
| Display Max. Width (bars) | `20` | Absolute maximum histogram width in chart bars |
| Display Max. Width (% visible) | `20` | Additional cap: histogram never exceeds this % of visible bars. The effective width is `min(MaxBars, MaxWidthPercent% of visible)` — so the histogram shrinks proportionally when the chart is zoomed out |
| Gradient Opacity | `60` | Opacity of gradient bars (5–100) |

### `==== Colors Histogram ====`

| Parameter | Default | Description |
|-----------|---------|-------------|
| Normal Color | `#B287CEEB` | Bar color in Normal mode |
| Gradient Min. Vol | `RoyalBlue` | Color for lowest volume rows in Gradient mode |
| Gradient Max. Vol | `OrangeRed` | Color for highest volume rows (POC) in Gradient mode |
| Color Buy | `#9900BFFF` | Buy volume bar color in Buy_Sell mode |
| Color Sell | `#99DC143C` | Sell volume bar color in Buy_Sell mode |

### `==== Point of Control ====`

| Parameter | Default | Description |
|-----------|---------|-------------|
| Show POC | `true` | Show/hide the POC line |
| Extend POC | `false` | Extend POC line to the next day midnight (current day only) |
| Color POC | `D0FFD700` | POC line color |
| LineStyle POC | `Lines` | Line style |
| Thickness POC | `1` | Line thickness (1–5) |

### `==== Value Area ====`

| Parameter | Default | Description |
|-----------|---------|-------------|
| Show Value Area | `true` | Show/hide VAH, VAL lines and background rectangle |
| VA Percent (%) | `70` | Percentage of total volume included in the Value Area (standard: 70%) |
| Extend VA | `false` | Extend VA lines and rectangle to the next day midnight (current day only) |
| Color VA Background | `#19F0F8FF` | Background rectangle fill color |
| Color VAH | `PowderBlue` | Value Area High line color |
| Color VAL | `PowderBlue` | Value Area Low line color |
| Opacity VA | `10` | Background rectangle opacity (5–100) |
| LineStyle VA | `LinesDots` | Line style for VAH/VAL |
| Thickness VA | `1` | Line thickness (1–5) |

### `==== Volume Zones ====`

| Parameter | Default | Description |
|-----------|---------|-------------|
| Show Volume Zones | `true` | Show/hide volume zones |
| Zone Threshold (% of max vol) | `70` | Minimum volume as % of the session max to qualify as a high-volume zone. Higher = fewer, tighter zones. Lower = more, wider zones |
| Zone Extension (rows) | `0` | Expand each detected zone by N rows above and below. Zones that touch or overlap after extension are automatically merged into one |
| Color Volume Zone | `#9370DB` | Zone rectangle color (MediumPurple) |
| Opacity Volume Zone | `30` | Zone rectangle opacity (5–100) |

---

## Concepts

### Volume Profile
Each price row accumulates the tick volume from all source bars that fall within that price range, using the OHLC distribution method (open, high, low, close weighted). The source timeframe controls precision — M1 gives a very detailed profile, M5 is faster.

### Point of Control (POC)
The price row with the highest traded volume. Considered the "fair value" of the session.

### Value Area (VA)
The price range containing a target percentage of total volume (default 70%), calculated using the standard Market Profile 2-cell comparison algorithm. Bounded by VAH (Value Area High) and VAL (Value Area Low).

### Volume Zones
Horizontal rectangles highlighting price clusters where volume exceeds a configurable threshold (default 70% of the session max). Multiple consecutive qualifying rows are grouped into a single zone. The **Zone Extension** parameter widens each zone symmetrically, and overlapping/touching zones are merged automatically.

For past days, Volume Zones extend to the current bar — making them visible as active reference levels on the live chart. POC and VA lines are bounded to the session.

These zones are particularly useful when confluent with other key levels (Fibonacci OTE, Midnight open, Pivot points) as they often represent price areas where institutional interest is concentrated.

### Lookback
When `Lookback > 0`, past sessions are computed once (cached) and redrawn at each tick. Each past day:
- Uses its own session boundaries (same midnight logic as the current day)
- Has its histogram anchored to the session's first chart bar
- Shows POC and VA bounded within the session
- Shows Volume Zones extending to the current bar

Source bars are loaded asynchronously as needed to cover the full lookback period.

### Display Width Logic
```
effectiveWidth = min(DisplayWidthBars, visibleBars × MaxWidthPercent / 100)
```
- **Zoomed in** (few visible bars): the percentage cap reduces the histogram proportionally, preventing it from dominating the screen
- **Zoomed out** (many visible bars): the bar cap keeps the histogram compact

---

## Architecture Notes

- **Day boundary**: computed from `Server.Time` at each tick — no reliance on daily bars
- **Segments**: rebuilt incrementally from the running session High/Low, anchored to the session Open price
- **Live update**: background `Task` + `lock` objects — the main thread is never blocked
- **Past day computation**: synchronous, single pass over chart bars and source bars; result cached in `SessionVPData` per session
- **History loading**: asynchronous (`LoadMoreHistoryAsync`) with a timer-based retry loop and popup notification; automatically covers the full lookback period

---

## Changelog

### v1.2.1 (2026-02-27)
- Past day Volume Zones extend to the current bar (like today)
- Past days redrawn only on new bar open or zoom/scroll change (performance)

### v1.2 (2026-02-27)
- Added Lookback parameter: display volume profile for up to 10 previous days
- Past day histograms anchored to the session's first bar (fixed position)
- Past day POC and VA lines bounded to their own session

### v1.1 (2026-02-26)
- Added Volume Zones: threshold-based high-volume areas with row extension and automatic merge
- Removed UpdateStrategy parameter (always Concurrent)
- Removed Load Type parameter (always Async)
- Moved Source Timeframe to main parameter group

### v1.0 (2026-02-26)
- Initial release
- Modes: Normal, Gradient, Buy_Sell
- Day start: Server Midnight or New York Midnight (DST-aware)
- Histogram anchored to first visible chart bar
- Dynamic display width: min(MaxBars, MaxWidthPercent% of visible)
- Default mode: Gradient, default row height: 2 pips
- POC and Value Area (standard Market Profile algorithm)
- Concurrent background update via Task + locks

---

## Credits

- **Free Volume Profile v2.0** by [srlcarlg](https://github.com/srlcarlg/free-volume-profile) — original indicator architecture
- **FXcoder VP 10.1** — OHLC volume distribution algorithm (MIT license)
