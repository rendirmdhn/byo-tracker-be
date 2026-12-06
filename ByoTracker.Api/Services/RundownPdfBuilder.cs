using System.Globalization;
using System.Text;
using ByoTracker.Api.Entities;

namespace ByoTracker.Api.Services;

public static class RundownPdfBuilder
{
    private const double PageWidth = 595.0;   // A4 portrait width (pt)
    private const double PageHeight = 842.0;  // A4 portrait height (pt)
    private const double MarginX = 44.0;
    private const double MarginTop = 48.0;
    private const double MarginBottom = 48.0;
    private const double TimeColumnWidth = 90.0;
    private const double DetailStartX = MarginX + TimeColumnWidth;
    private const double DetailWidth = PageWidth - MarginX - DetailStartX;

    public static byte[] Build(
        Event ev,
        IReadOnlyList<EventActivity> activities,
        bool isInternal,
        DateTime? filterDate = null)
    {
        var filtered = (filterDate.HasValue
                ? activities.Where(a => a.ActivityDate.Date == filterDate.Value.Date)
                : activities)
            .OrderBy(a => a.ActivityDate)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Id)
            .ToList();

        var pages = new List<StringBuilder>();
        StringBuilder? current = null;
        double y = 0;

        void StartNewPage(bool drawDocumentHeader)
        {
            current = new StringBuilder();
            pages.Add(current);
            y = PageHeight - MarginTop;

            if (!drawDocumentHeader) return;

            // Brand / Eyebrow
            DrawText(current, MarginX, y, "F2", 9, 0.35, 0.42, 0.52, "BYO LIVING - WONDERS OF WEAVING");
            y -= 20;

            // Event Title (wrap if long)
            var titleLines = WrapText(ev.Title, PageWidth - MarginX * 2, 16, bold: true);
            foreach (var line in titleLines)
            {
                DrawText(current, MarginX, y, "F2", 16, 0.08, 0.12, 0.19, line);
                y -= 20;
            }

            var dateRange = $"{ev.StartDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)} - {ev.EndDate.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}";
            var modeTag = isInternal ? "Internal Rundown" : "External Rundown";
            var subLine = string.IsNullOrWhiteSpace(ev.Location)
                ? $"{dateRange}  |  {modeTag}"
                : $"{dateRange}  |  {ev.Location}  |  {modeTag}";
            DrawText(current, MarginX, y, "F1", 10, 0.35, 0.42, 0.52, subLine);
            y -= 14;

            DrawLine(current, MarginX, y, PageWidth - MarginX, y, 0.80, 0.84, 0.89, 1.0);
            y -= 20;
        }

        void EnsureSpace(double neededHeight)
        {
            if (current == null || y - neededHeight < MarginBottom)
            {
                StartNewPage(drawDocumentHeader: false);
            }
        }

        StartNewPage(drawDocumentHeader: true);

        if (filtered.Count == 0)
        {
            DrawText(current!, MarginX, y, "F1", 10, 0.40, 0.46, 0.55, "No activities scheduled for the selected date range.");
        }
        else
        {
            var grouped = filtered.GroupBy(a => a.ActivityDate.Date).OrderBy(g => g.Key);
            foreach (var dayGroup in grouped)
            {
                var dayNum = (dayGroup.Key - ev.StartDate.Date).Days + 1;
                var dateFormatted = dayGroup.Key.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);
                var dayTitle = dayNum >= 1 ? $"Day {dayNum} - {dateFormatted}" : $"Extra Date - {dateFormatted}";

                EnsureSpace(48);

                // Subtle day header bar
                DrawRect(current!, MarginX, y - 6, PageWidth - MarginX * 2, 22, 0.94, 0.96, 0.98);
                DrawText(current!, MarginX + 8, y, "F2", 11, 0.09, 0.14, 0.22, dayTitle);
                y -= 28;

                foreach (var act in dayGroup)
                {
                    var titleLines = WrapText(act.Title, DetailWidth, 10.5, bold: true);
                    var locationText = string.IsNullOrWhiteSpace(act.Location)
                        ? null
                        : string.IsNullOrWhiteSpace(act.Address)
                            ? act.Location
                            : $"{act.Location} ({act.Address})";
                    var locationLines = locationText != null
                        ? WrapText(locationText, DetailWidth, 9.5, bold: false)
                        : new List<string>();

                    var metaLines = new List<string>();
                    if (isInternal)
                    {
                        var picName = act.PicUser?.FullName ?? "Unassigned";
                        metaLines.AddRange(WrapText(
                            $"PIC: {picName}  |  {act.Participants.Count} pax  |  Status: {act.Status}",
                            DetailWidth,
                            9,
                            bold: false));
                        if (!string.IsNullOrWhiteSpace(act.Notes))
                        {
                            metaLines.AddRange(WrapText($"Notes: {act.Notes}", DetailWidth, 8.5, bold: false));
                        }
                    }

                    var blockHeight = 14
                        + (titleLines.Count * 13.5)
                        + (locationLines.Count * 12.5)
                        + (metaLines.Count * 12.0)
                        + 12;

                    EnsureSpace(blockHeight);

                    var timeRange = $"{act.StartTime} - {act.EndTime}";
                    DrawText(current!, MarginX + 4, y, "F2", 9.5, 0.25, 0.32, 0.42, timeRange);

                    var detailY = y;
                    foreach (var tl in titleLines)
                    {
                        DrawText(current!, DetailStartX, detailY, "F2", 10.5, 0.08, 0.12, 0.19, tl);
                        detailY -= 13.5;
                    }
                    foreach (var ll in locationLines)
                    {
                        DrawText(current!, DetailStartX, detailY, "F1", 9.5, 0.28, 0.35, 0.45, ll);
                        detailY -= 12.5;
                    }
                    foreach (var ml in metaLines)
                    {
                        DrawText(current!, DetailStartX, detailY, "F1", 8.8, 0.40, 0.46, 0.55, ml);
                        detailY -= 12.0;
                    }

                    y = Math.Min(y - 14, detailY) - 4;
                    DrawLine(current!, MarginX, y, PageWidth - MarginX, y, 0.89, 0.91, 0.94, 0.6);
                    y -= 14;
                }

                y -= 6;
            }
        }

        // Add footers with page numbers
        for (var i = 0; i < pages.Count; i++)
        {
            var footer = $"Generated from BYO Tracker  |  Page {i + 1} of {pages.Count}";
            DrawText(pages[i], MarginX, 24, "F1", 8, 0.52, 0.58, 0.66, footer);
        }

        return AssemblePdfDocument(pages);
    }

    private static byte[] AssemblePdfDocument(List<StringBuilder> pageContents)
    {
        // Object layout:
        // 1: Catalog
        // 2: Pages
        // 3: Font F1 (Helvetica)
        // 4: Font F2 (Helvetica-Bold)
        // 5..(5 + 2*P - 1): alternating Page object & Content stream object
        var objects = new List<string>();
        var pageObjectIds = new List<int>();
        var nextId = 5;

        for (var i = 0; i < pageContents.Count; i++)
        {
            pageObjectIds.Add(nextId);
            nextId += 2;
        }

        objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
        var kids = string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"));
        objects.Add($"<< /Type /Pages /Kids [ {kids} ] /Count {pageObjectIds.Count} >>");
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");

        for (var i = 0; i < pageContents.Count; i++)
        {
            var pageObjId = pageObjectIds[i];
            var contentObjId = pageObjId + 1;
            var streamText = pageContents[i].ToString();
            var streamByteCount = Encoding.Latin1.GetByteCount(streamText);

            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth.ToString(CultureInfo.InvariantCulture)} {PageHeight.ToString(CultureInfo.InvariantCulture)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjId} 0 R >>");
            objects.Add($"<< /Length {streamByteCount} >>\nstream\n{streamText}endstream");
        }

        using var ms = new MemoryStream();
        void WriteAscii(string text)
        {
            var bytes = Encoding.Latin1.GetBytes(text);
            ms.Write(bytes, 0, bytes.Length);
        }

        WriteAscii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");

        var offsets = new List<long> { 0 };
        for (var idx = 0; idx < objects.Count; idx++)
        {
            offsets.Add(ms.Position);
            WriteAscii($"{idx + 1} 0 obj\n{objects[idx]}\nendobj\n");
        }

        var xrefStart = ms.Position;
        WriteAscii($"xref\n0 {objects.Count + 1}\n");
        WriteAscii("0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++)
        {
            WriteAscii($"{offsets[i]:D10} 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefStart}\n%%EOF\n");
        return ms.ToArray();
    }

    private static void DrawText(
        StringBuilder sb,
        double x,
        double y,
        string fontKey,
        double size,
        double r,
        double g,
        double b,
        string text)
    {
        var escaped = EscapePdfText(SanitizePdfText(text));
        sb.Append(CultureInfo.InvariantCulture, $"BT /{fontKey} {size:0.##} Tf {r:0.###} {g:0.###} {b:0.###} rg {x:0.##} {y:0.##} Td ({escaped}) Tj ET\n");
    }

    private static void DrawLine(
        StringBuilder sb,
        double x1,
        double y1,
        double x2,
        double y2,
        double r,
        double g,
        double b,
        double lineWidth)
    {
        sb.Append(CultureInfo.InvariantCulture, $"q {r:0.###} {g:0.###} {b:0.###} RG {lineWidth:0.##} w {x1:0.##} {y1:0.##} m {x2:0.##} {y2:0.##} l S Q\n");
    }

    private static void DrawRect(
        StringBuilder sb,
        double x,
        double y,
        double w,
        double h,
        double r,
        double g,
        double b)
    {
        sb.Append(CultureInfo.InvariantCulture, $"q {r:0.###} {g:0.###} {b:0.###} rg {x:0.##} {y:0.##} {w:0.##} {h:0.##} re f Q\n");
    }

    private static string SanitizePdfText(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            switch (ch)
            {
                case '\u2013':
                case '\u2014':
                case '\u2212':
                    sb.Append('-');
                    break;
                case '\u2018':
                case '\u2019':
                    sb.Append('\'');
                    break;
                case '\u201C':
                case '\u201D':
                    sb.Append('"');
                    break;
                case '\u2022':
                    sb.Append('|');
                    break;
                case '\r':
                case '\n':
                    sb.Append(' ');
                    break;
                default:
                    sb.Append(ch <= 0xFF ? ch : '?');
                    break;
            }
        }
        return sb.ToString();
    }

    private static string EscapePdfText(string text)
        => text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static List<string> WrapText(string text, double maxWidthPt, double fontSize, bool bold)
    {
        var sanitized = SanitizePdfText(text).Trim();
        if (string.IsNullOrEmpty(sanitized)) return new List<string>();

        var avgCharFactor = bold ? 0.56 : 0.51;
        var maxChars = Math.Max(12, (int)Math.Floor(maxWidthPt / (fontSize * avgCharFactor)));

        var words = sanitized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var currentLine = new StringBuilder();

        foreach (var word in words)
        {
            if (currentLine.Length == 0)
            {
                currentLine.Append(word);
            }
            else if (currentLine.Length + 1 + word.Length <= maxChars)
            {
                currentLine.Append(' ').Append(word);
            }
            else
            {
                lines.Add(currentLine.ToString());
                currentLine.Clear();
                currentLine.Append(word);
            }
        }
        if (currentLine.Length > 0)
            lines.Add(currentLine.ToString());

        return lines;
    }
}
