using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NMB_HlabSystem_Backend_.Services
{
    /// <summary>
    /// Writes a real, openable PDF without a third-party library.
    /// </summary>
    /// <remarks>
    /// The project has no PDF dependency and cannot take one, so this emits the minimum
    /// structure a reader needs: a catalogue, a page tree, one content stream per page and the
    /// two standard Helvetica faces, followed by a byte-accurate cross-reference table.
    /// It covers headings, paragraphs, ruled columns and page breaks - enough for lab reports,
    /// and deliberately nothing more.
    /// </remarks>
    public sealed class PdfBuilder
    {
        // A4 in PostScript points.
        private const float PageWidth = 595f;
        private const float PageHeight = 842f;
        private const float Margin = 48f;
        private const float BottomLimit = 72f;
        private const string Organisation = "NMB Health Laboratory";

        private readonly List<StringBuilder> _pages = new();
        private StringBuilder _content = new();
        private float _y = PageHeight - Margin;
        private int _pageNumber;
        private bool _breaking;
        private bool _drawingHeader;
        private string[]? _headerCells;
        private float[]? _headerWidths;

        private readonly string _title;
        private readonly string _subtitle;
        private readonly DateTime _generated = DateTime.Now;

        public PdfBuilder(string title, string subtitle = "")
        {
            _title = title;
            _subtitle = subtitle;
            StartPage();
        }

        public float ContentWidth => PageWidth - (Margin * 2);

        // ── Content ────────────────────────────────────────────

        public PdfBuilder Heading(string text)
        {
            // A new section ends the table, so its header is not repeated underneath.
            _headerCells = null;
            _headerWidths = null;
            // Keep the heading with the first rows that follow it.
            Require(84);
            Draw(text, Margin, _y, 13, bold: true);
            _y -= 18;
            return this;
        }

        public PdfBuilder SubHeading(string text)
        {
            Require(40);
            Draw(text, Margin, _y, 11, bold: true);
            _y -= 15;
            return this;
        }

        public PdfBuilder Text(string text, bool bold = false, float size = 9.5f)
        {
            foreach (var line in Wrap(text, ContentWidth, size))
            {
                Require(size + 4);
                Draw(line, Margin, _y, size, bold);
                _y -= size + 3.5f;
            }
            return this;
        }

        public PdfBuilder Space(float points = 8)
        {
            _y -= points;
            return this;
        }

        public PdfBuilder Rule()
        {
            Require(10);
            _y -= 4;
            _content.Append(CultureInfo.InvariantCulture,
                $"0.75 w 0.80 0.80 0.80 RG {F(Margin)} {F(_y)} m {F(PageWidth - Margin)} {F(_y)} l S\n");
            _y -= 8;
            return this;
        }

        /// <summary>Draws one table row. Widths are in points and must sum to at most the content width.</summary>
        public PdfBuilder Row(IReadOnlyList<string> cells, IReadOnlyList<float> widths, bool bold = false, float size = 9f)
        {
            Require(size + 6);
            var x = Margin;
            for (var i = 0; i < cells.Count && i < widths.Count; i++)
            {
                Draw(Truncate(cells[i] ?? "", widths[i] - 6, size), x, _y, size, bold);
                x += widths[i];
            }
            _y -= size + 5;
            return this;
        }

        /// <summary>A header row with a rule beneath it, repeated whenever the table spills to a new page.</summary>
        public PdfBuilder TableHeader(IReadOnlyList<string> cells, IReadOnlyList<float> widths)
        {
            _headerCells = cells.Select(c => c ?? "").ToArray();
            _headerWidths = widths.ToArray();
            DrawTableHeader();
            return this;
        }

        private void DrawTableHeader()
        {
            if (_headerCells == null || _headerWidths == null || _drawingHeader) return;
            _drawingHeader = true;
            if (!_breaking) Require(28);
            Row(_headerCells, _headerWidths, bold: true, size: 8.5f);
            _y += 2;
            Rule();
            _drawingHeader = false;
        }

        // ── Layout plumbing ────────────────────────────────────

        private void Require(float height)
        {
            if (_y - height < BottomLimit) NewPage();
        }

        private void NewPage()
        {
            if (_breaking) return;
            _breaking = true;
            _pages.Add(_content);
            StartPage();
            if (!_drawingHeader)
                DrawTableHeader();
            _breaking = false;
        }

        private void StartPage()
        {
            _content = new StringBuilder();
            _pageNumber++;
            _y = PageHeight - Margin;

            var continued = _pageNumber > 1;
            Draw(_title, Margin, _y, continued ? 11f : 16f, bold: true);
            _y -= continued ? 14 : 20;

            if (!continued && !string.IsNullOrWhiteSpace(_subtitle))
            {
                foreach (var line in Wrap(_subtitle, ContentWidth, 9))
                {
                    Draw(line, Margin, _y, 9, bold: false, grey: true);
                    _y -= 12;
                }
            }
            else if (continued)
            {
                Draw(Organisation, Margin, _y, 8, bold: false, grey: true);
                _y -= 12;
            }

            _content.Append(CultureInfo.InvariantCulture,
                $"1 w 0.48 0.19 0.19 RG {F(Margin)} {F(_y)} m {F(PageWidth - Margin)} {F(_y)} l S\n");
            _y -= 16;
        }

        private void Draw(string text, float x, float y, float size, bool bold, bool grey = false) =>
            DrawTo(_content, text, x, y, size, bold, grey);

        private static void DrawTo(StringBuilder target, string text, float x, float y, float size, bool bold, bool grey)
        {
            var font = bold ? "/F2" : "/F1";
            var colour = grey ? "0.42 0.42 0.42 rg" : "0 0 0 rg";
            target.Append(CultureInfo.InvariantCulture,
                $"BT {colour} {font} {F(size)} Tf {F(x)} {F(y)} Td ({Escape(text)}) Tj ET\n");
        }

        private void AppendFooter(StringBuilder page, int number, int total)
        {
            page.Append(CultureInfo.InvariantCulture,
                $"0.6 w 0.75 0.75 0.75 RG {F(Margin)} 42 m {F(PageWidth - Margin)} 42 l S\n");

            const float y = 28f;
            DrawTo(page, Organisation, Margin, y, 8, false, true);

            var generated = "Generated " + _generated.ToString("dd MMM yyyy HH:mm");
            DrawTo(page, generated, PageWidth / 2 - Width(generated, 8) / 2, y, 8, false, true);

            var pageLabel = $"Page {number} of {total}";
            DrawTo(page, pageLabel, PageWidth - Margin - Width(pageLabel, 8), y, 8, false, true);
        }

        // Helvetica averages a little under half the point size per character. Good enough for
        // wrapping and truncation; nothing here needs typographic precision.
        private static float Width(string text, float size) => text.Length * size * 0.5f;

        private static string Truncate(string text, float maxWidth, float size)
        {
            if (Width(text, size) <= maxWidth) return text;

            var max = Math.Max(1, (int)(maxWidth / (size * 0.5f)) - 1);
            return text.Length <= max ? text : text[..max] + "\u2026";
        }

        private static List<string> Wrap(string text, float maxWidth, float size)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text)) { lines.Add(""); return lines; }

            var current = new StringBuilder();
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = current.Length == 0 ? word : $"{current} {word}";
                if (Width(candidate, size) > maxWidth && current.Length > 0)
                {
                    lines.Add(current.ToString());
                    current.Clear().Append(word);
                }
                else
                {
                    current.Clear().Append(candidate);
                }
            }

            lines.Add(current.ToString());
            return lines;
        }

        private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>PDF literal strings need their delimiters escaped, and this writer is Latin-1 only.</summary>
        private static string Escape(string text)
        {
            var sb = new StringBuilder(text.Length + 8);
            foreach (var ch in text)
            {
                switch (ch)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '(': sb.Append("\\("); break;
                    case ')': sb.Append("\\)"); break;
                    case '\u2013':
                    case '\u2014': sb.Append('-'); break;
                    case '\u2026': sb.Append("..."); break;

                    // Lab units lean on characters WinAnsi does not carry. Flatten the common
                    // ones rather than dropping them, so "x10^9/L" still reads as a unit.
                    case '\u00d7': sb.Append('x'); break;
                    case '\u2070': sb.Append("^0"); break;
                    case '\u00b9': sb.Append("^1"); break;
                    case '\u00b2': sb.Append("^2"); break;
                    case '\u00b3': sb.Append("^3"); break;
                    case '\u2074': sb.Append("^4"); break;
                    case '\u2075': sb.Append("^5"); break;
                    case '\u2076': sb.Append("^6"); break;
                    case '\u2077': sb.Append("^7"); break;
                    case '\u2078': sb.Append("^8"); break;
                    case '\u2079': sb.Append("^9"); break;
                    case '\u03bc': sb.Append('u'); break;

                    default:
                        sb.Append(ch <= 255 ? ch : '?');
                        break;
                }
            }
            return sb.ToString();
        }

        // ── Serialisation ──────────────────────────────────────

        public byte[] Build()
        {
            var pages = new List<StringBuilder>(_pages) { _content };
            for (var i = 0; i < pages.Count; i++)
                AppendFooter(pages[i], i + 1, pages.Count);

            // Object ids: 1 catalogue, 2 page tree, then a page/content pair per page,
            // and the two fonts last.
            var pageIds = new List<int>();
            var contentIds = new List<int>();
            for (var i = 0; i < pages.Count; i++)
            {
                pageIds.Add(3 + (i * 2));
                contentIds.Add(4 + (i * 2));
            }
            var regularFontId = 3 + (pages.Count * 2);
            var boldFontId = regularFontId + 1;

            var offsets = new List<int> { 0 };
            var output = new StringBuilder();
            output.Append("%PDF-1.4\n");

            void Emit(int id, string content)
            {
                while (offsets.Count <= id) offsets.Add(0);
                offsets[id] = Encoding.Latin1.GetByteCount(output.ToString());
                output.Append(CultureInfo.InvariantCulture, $"{id} 0 obj\n{content}\nendobj\n");
            }

            Emit(1, "<< /Type /Catalog /Pages 2 0 R >>");

            var kids = string.Join(" ", pageIds.ConvertAll(id => $"{id} 0 R"));
            Emit(2, $"<< /Type /Pages /Kids [{kids}] /Count {pages.Count} >>");

            for (var i = 0; i < pages.Count; i++)
            {
                Emit(pageIds[i],
                    $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(PageWidth)} {F(PageHeight)}] " +
                    $"/Contents {contentIds[i]} 0 R /Resources << /Font << /F1 {regularFontId} 0 R /F2 {boldFontId} 0 R >> >> >>");

                var stream = pages[i].ToString();
                Emit(contentIds[i],
                    $"<< /Length {Encoding.Latin1.GetByteCount(stream)} >>\nstream\n{stream}endstream");
            }

            Emit(regularFontId, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            Emit(boldFontId, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");

            var xrefOffset = Encoding.Latin1.GetByteCount(output.ToString());
            var count = boldFontId + 1;

            output.Append(CultureInfo.InvariantCulture, $"xref\n0 {count}\n");
            output.Append("0000000000 65535 f \n");
            for (var id = 1; id < count; id++)
                output.Append(CultureInfo.InvariantCulture, $"{offsets[id]:D10} 00000 n \n");

            output.Append(CultureInfo.InvariantCulture,
                $"trailer\n<< /Size {count} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");

            return Encoding.Latin1.GetBytes(output.ToString());
        }
    }
}

