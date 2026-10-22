using System.Globalization;

namespace NMB_HlabSystem_Backend_.Services
{
    public sealed class TrendSeriesInput
    {
        public string TestName { get; init; } = "";
        public string Unit { get; init; } = "";
        public decimal RangeMin { get; init; }
        public decimal RangeMax { get; init; }
        public List<TrendPointInput> Points { get; init; } = new();
    }

    public sealed class TrendPointInput
    {
        public DateTime Date { get; init; }
        public decimal Value { get; init; }
        public string ResultData { get; init; } = "";
        public string? Flag { get; init; }
    }

    public sealed class TrendChart
    {
        public string Heading { get; init; } = "";
        public string Caption { get; init; } = "";
        public bool SharedScale { get; init; }
        public string YMaxLabel { get; init; } = "";
        public string YMidLabel { get; init; } = "";
        public string YMinLabel { get; init; } = "";
        public string XAxisTitle { get; init; } = "Date";
        public string YAxisTitle { get; init; } = "Result";
        public double Width { get; init; }
        public double Height { get; init; }
        public double PlotLeft { get; init; }
        public double PlotTop { get; init; }
        public double PlotWidth { get; init; }
        public double PlotHeight { get; init; }
        public double AxisBottom { get; init; }
        public TrendBand? Band { get; init; }
        public List<TrendLegendItem> Legend { get; init; } = new();
        public List<TrendLine> Lines { get; init; } = new();
        public List<TrendDot> Dots { get; init; } = new();
        public List<string> DateLabels { get; init; } = new();
        public List<TrendReading> Readings { get; init; } = new();

        public static TrendChart Build(IReadOnlyList<TrendSeriesInput> series, DateTime from, DateTime to)
        {
            const double width = 720, height = 320, padL = 78, padR = 24, padT = 22, padB = 58;
            var plotW = width - padL - padR;
            var plotH = height - padT - padB;
            var palette = new[] { "#7a3030", "#2a5080", "#1b7a3a", "#b86e00", "#6c3fa0", "#0e7490" };

            var usable = series.Where(s => s.Points.Count > 0).ToList();
            var shared = usable.Count <= 1
                || usable.Select(s => s.Unit.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1;

            double sharedMin = 0, sharedMax = 1;
            if (shared && usable.Count > 0)
            {
                var values = usable.SelectMany(s => s.Points.Select(p => (double)p.Value))
                    .Concat(usable.Select(s => (double)s.RangeMin))
                    .Concat(usable.Select(s => (double)s.RangeMax))
                    .ToList();
                sharedMin = values.Min();
                sharedMax = values.Max();
                Pad(ref sharedMin, ref sharedMax);
            }

            var dates = usable.SelectMany(s => s.Points.Select(p => p.Date.Date)).Distinct().OrderBy(d => d).ToList();
            double X(DateTime date)
            {
                if (dates.Count <= 1) return padL + plotW / 2;
                var index = dates.IndexOf(date.Date);
                return padL + plotW * index / (dates.Count - 1);
            }

            double Y(double value, double min, double max) =>
                padT + plotH - (value - min) / (max - min) * plotH;

            var legend = new List<TrendLegendItem>();
            var lines = new List<TrendLine>();
            var dots = new List<TrendDot>();
            var readings = new List<TrendReading>();
            TrendBand? band = null;

            for (var s = 0; s < usable.Count; s++)
            {
                var seriesItem = usable[s];
                var color = palette[s % palette.Length];
                double min = sharedMin, max = sharedMax;
                if (!shared)
                {
                    var values = seriesItem.Points.Select(p => (double)p.Value)
                        .Append((double)seriesItem.RangeMin)
                        .Append((double)seriesItem.RangeMax)
                        .ToList();
                    min = values.Min();
                    max = values.Max();
                    Pad(ref min, ref max);
                }

                var ordered = seriesItem.Points.OrderBy(p => p.Date).ToList();
                var coords = ordered.Select(p => (X(p.Date), Y((double)p.Value, min, max))).ToList();
                var baseline = padT + plotH;
                var area = coords.Count == 0
                    ? ""
                    : $"M {F(coords[0].Item1)},{F(baseline)} "
                      + string.Join(" ", coords.Select(c => $"L {F(c.Item1)},{F(c.Item2)}"))
                      + $" L {F(coords[^1].Item1)},{F(baseline)} Z";
                lines.Add(new TrendLine
                {
                    Color = color,
                    Points = string.Join(" ", coords.Select(c => $"{F(c.Item1)},{F(c.Item2)}")),
                    Area = area
                });

                foreach (var point in ordered)
                {
                    var abnormal = !string.IsNullOrWhiteSpace(point.Flag);
                    var x = X(point.Date);
                    var y = Y((double)point.Value, min, max);
                    var valueText = string.IsNullOrWhiteSpace(point.ResultData)
                        ? point.Value.ToString("0.##", CultureInfo.InvariantCulture)
                        : point.ResultData;
                    dots.Add(new TrendDot
                    {
                        X = x,
                        Y = y,
                        Color = color,
                        Abnormal = abnormal,
                        Label = valueText,
                        Title = $"{seriesItem.TestName} · {point.Date:dd MMM yyyy} · {valueText} {seriesItem.Unit}".Trim()
                    });
                    readings.Add(new TrendReading
                    {
                        Date = point.Date,
                        TestName = seriesItem.TestName,
                        Result = $"{valueText} {seriesItem.Unit}".Trim(),
                        Flag = string.IsNullOrWhiteSpace(point.Flag) ? "Normal" : point.Flag!,
                        Reference = $"{seriesItem.RangeMin:0.##} – {seriesItem.RangeMax:0.##} {seriesItem.Unit}".Trim()
                    });
                }

                legend.Add(new TrendLegendItem
                {
                    Color = color,
                    Label = $"{seriesItem.TestName} ({seriesItem.Unit}) · range {seriesItem.RangeMin:0.##}–{seriesItem.RangeMax:0.##}"
                });

                if (usable.Count == 1)
                {
                    var top = Y((double)seriesItem.RangeMax, min, max);
                    var bottom = Y((double)seriesItem.RangeMin, min, max);
                    band = new TrendBand
                    {
                        X = padL,
                        Y = Math.Min(top, bottom),
                        Width = plotW,
                        Height = Math.Max(0, Math.Abs(bottom - top))
                    };
                }
            }

            var names = usable.Select(s => Short(s.TestName)).ToList();
            var headingNames = names.Count switch
            {
                0 => "Results",
                1 => names[0],
                2 => $"{names[0]} & {names[1]}",
                _ => string.Join(", ", names.Take(names.Count - 1)) + " & " + names[^1]
            };

            return new TrendChart
            {
                Heading = $"{headingNames} between {from:d MMMM yyyy} and {to:d MMMM yyyy}",
                Caption = shared
                    ? "Hover a point to see the result. A red outline means it is outside the reference range."
                        + (usable.Count == 1 ? " The green band is that test's reference range." : "")
                    : "These tests use different units, so each line is drawn on its own scale. Hover a point to see the result and its unit. A red outline means it is outside that test's reference range.",
                SharedScale = shared,
                YMaxLabel = shared && usable.Count > 0 ? F(sharedMax) : "",
                YMidLabel = shared && usable.Count > 0 ? F((sharedMin + sharedMax) / 2) : "",
                YMinLabel = shared && usable.Count > 0 ? F(sharedMin) : "",
                XAxisTitle = "Date",
                YAxisTitle = shared && usable.Count > 0
                    ? (string.IsNullOrWhiteSpace(usable[0].Unit) ? "Result" : $"Result ({usable[0].Unit})")
                    : "Result (each test on its own scale)",
                Width = width,
                Height = height,
                PlotLeft = padL,
                PlotTop = padT,
                PlotWidth = plotW,
                PlotHeight = plotH,
                AxisBottom = padT + plotH,
                Band = band,
                Legend = legend,
                Lines = lines,
                Dots = dots,
                DateLabels = dates.Select(d => d.ToString("dd MMM")).ToList(),
                Readings = readings
                    .OrderBy(r => r.TestName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.Date)
                    .ToList()
            };
        }

        private static void Pad(ref double min, ref double max)
        {
            var pad = (max - min) * 0.18;
            if (pad <= 0) pad = Math.Max(1, Math.Abs(max) * 0.1);
            min -= pad;
            max += pad;
            if (min == max) max = min + 1;
        }

        private static string Short(string name)
        {
            var trimmed = name.Trim();
            return trimmed.Length <= 14 ? trimmed : trimmed[..12].TrimEnd() + "..";
        }

        private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public sealed class TrendLegendItem
    {
        public string Color { get; init; } = "#7a3030";
        public string Label { get; init; } = "";
    }

    public sealed class TrendLine
    {
        public string Color { get; init; } = "#7a3030";
        public string Points { get; init; } = "";
        public string Area { get; init; } = "";
    }

    public sealed class TrendDot
    {
        public double X { get; init; }
        public double Y { get; init; }
        public string Color { get; init; } = "#7a3030";
        public bool Abnormal { get; init; }
        public string Label { get; init; } = "";
        public string Title { get; init; } = "";
    }

    public sealed class TrendBand
    {
        public double X { get; init; }
        public double Y { get; init; }
        public double Width { get; init; }
        public double Height { get; init; }
    }

    public sealed class TrendReading
    {
        public DateTime Date { get; init; }
        public string TestName { get; init; } = "";
        public string Result { get; init; } = "";
        public string Flag { get; init; } = "";
        public string Reference { get; init; } = "";
    }
}
