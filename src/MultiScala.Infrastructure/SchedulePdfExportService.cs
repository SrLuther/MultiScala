using System.Globalization;
using System.IO.Compression;
using System.Reflection;

namespace MultiScala.Infrastructure.Pdf;

public enum SchedulePdfFormat { Matrix, Calendar }

/// <summary>Only publication-safe schedule fields belong in this export projection.</summary>
public sealed record SchedulePdfEntry(DateOnly Date, string EmployeeName, string Status, string? StartTime = null, string? EndTime = null, string? OccurrenceCode = null, string? OccurrenceLabel = null, string? HolidayName = null);
public sealed record SchedulePdfDocument(string CompanyName, int Year, int Month, string? DepartmentName, string Status, bool IsPreview, IReadOnlyList<SchedulePdfEntry> Entries, string? PublicObservation = null, byte[]? CompanyLogoPng = null, byte[]? ProductLogoPng = null, string? Revision = null, DateTimeOffset? GeneratedAtUtc = null);

/// <summary>Small self-contained PDF writer for schedule printouts; uses built-in WinAnsi Helvetica fonts and no runtime download.</summary>
public sealed class SchedulePdfExportService
{
    public byte[] Render(SchedulePdfDocument document, SchedulePdfFormat format, bool publicProjection = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Month is < 1 or > 12 || document.Year is < 2000 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(document), "The schedule period is invalid.");
        if (publicProjection && !string.Equals(document.Status, "published", StringComparison.Ordinal))
            throw new InvalidOperationException("Public PDF export is allowed only for published schedules.");
        if (document.Entries.Any(entry => entry.Date.Year != document.Year || entry.Date.Month != document.Month))
            throw new ArgumentException("Every entry must belong to the document period.", nameof(document));

        var productLogoBytes = document.ProductLogoPng is { Length: > 0 } suppliedProductLogo ? suppliedProductLogo : FindProductLogo();
        var renderDocument = document with { ProductLogoPng = productLogoBytes, GeneratedAtUtc = document.GeneratedAtUtc ?? DateTimeOffset.UtcNow };
        var pages = format switch
        {
            SchedulePdfFormat.Matrix => BuildMatrixPages(renderDocument),
            SchedulePdfFormat.Calendar => BuildCalendarPages(renderDocument),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        var companyLogo = renderDocument.CompanyLogoPng is { Length: > 0 } companyPng ? PdfPngImage.Decode(companyPng) : null;
        var productLogo = productLogoBytes is { Length: > 0 } ? PdfPngImage.Decode(productLogoBytes) : null;
        var logo = ComposeLogos(productLogo, companyLogo);
        return PdfFile.Create(pages, logo);
    }

    private static IReadOnlyList<string> BuildMatrixPages(SchedulePdfDocument document)
    {
        var pages = new List<string>();
        var employees = document.Entries.Select(entry => entry.EmployeeName).Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var days = DateTime.DaysInMonth(document.Year, document.Month);
        var rows = employees.Select(name => new MatrixEmployee(name, Wrap(name, 26))).ToArray();
        var chunks = PackMatrixRows(rows);
        if (chunks.Count == 0) chunks = [[]];
        var dayBlocks = Enumerable.Range(0, (days + 6) / 7)
            .Select(block => Enumerable.Range(block * 7 + 1, Math.Min(7, days - block * 7)).ToArray()).ToArray();
        var totalPages = chunks.Count * dayBlocks.Length;
        foreach (var dayBlock in dayBlocks)
        {
            foreach (var chunk in chunks)
            {
                var page = new PdfPageBuilder(842, 595);
                Header(page, document, $"Matriz mensal · dias {dayBlock[0]:D2}–{dayBlock[^1]:D2}", pages.Count + 1, totalPages);
                const float left = 24, top = 120, nameWidth = 172;
                var cellWidth = (842 - left * 2 - nameWidth) / (float)dayBlock.Length;
                page.Text(left, top, 8, "COLABORADOR");
                for (var column = 0; column < dayBlock.Length; column++)
                {
                    var day = dayBlock[column];
                    var date = new DateOnly(document.Year, document.Month, day);
                    var x = left + nameWidth + column * cellWidth;
                    page.Line(x, top - 4, x, top + 425);
                    var dayHasHoliday = document.Entries.Any(entry => entry.Date == date && !string.IsNullOrWhiteSpace(entry.HolidayName));
                    if (dayHasHoliday) page.FillRect(x + 1, top - 3, cellWidth - 1, 20, 1f, .83f, .50f);
                    else if (date.DayOfWeek == DayOfWeek.Sunday) page.FillRect(x + 1, top - 3, cellWidth - 1, 20, 1f, .91f, .58f);
                    page.Text(x + 4, top, 7, day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture));
                    page.Text(x + 4, top + 9, 5.5f, date.ToString("ddd", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")).ToUpperInvariant());
                }
                var right = left + nameWidth + dayBlock.Length * cellWidth;
                page.Line(right, top - 4, right, top + 425);
                page.Line(left, top + 20, right, top + 20);
                var rowOffset = 0f;
                foreach (var employee in chunk)
                {
                    var rowHeight = Math.Max(34, employee.Lines.Length * 8 + 8);
                    var y = top + rowOffset + 7;
                    page.TextLines(left, y, 7, 8, employee.Lines);
                    for (var column = 0; column < dayBlock.Length; column++)
                    {
                        var date = new DateOnly(document.Year, document.Month, dayBlock[column]);
                        var x = left + nameWidth + column * cellWidth;
                        var entries = document.Entries.Where(entry => entry.Date == date && string.Equals(entry.EmployeeName, employee.Name, StringComparison.CurrentCultureIgnoreCase)).ToArray();
                        if (entries.Length == 0) continue;
                        var fill = date.DayOfWeek == DayOfWeek.Sunday
                            ? entries.Any(entry => entry.Status == "work") ? (1f, .94f, .72f) : (1f, .91f, .58f)
                            : entries.Any(entry => entry.Status == "work") ? (.89f, .96f, .92f) : (.90f, .94f, .99f);
                        page.FillRect(x + 1, top + rowOffset + 21, cellWidth - 1, rowHeight - 1, fill.Item1, fill.Item2, fill.Item3);
                        var cellText = entries.Select(entry =>
                        {
                            var code = !string.IsNullOrWhiteSpace(entry.OccurrenceCode) ? "A" : entry.Status.Equals("work", StringComparison.OrdinalIgnoreCase) ? "T" : StatusCode(entry.Status, null);
                            var occurrence = string.IsNullOrWhiteSpace(entry.OccurrenceLabel) ? string.Empty : " " + entry.OccurrenceLabel;
                            return code + (entry.Status.Equals("work", StringComparison.OrdinalIgnoreCase) ? " " + FormatShift(entry.StartTime, entry.EndTime) : occurrence);
                        });
                        page.TextLines(x + 4, y, 6.2f, 8, Wrap(string.Join(" / ", cellText), Math.Max(12, (int)(cellWidth / 4.2f))));
                    }
                    page.Line(left, top + rowOffset + rowHeight + 20, right, top + rowOffset + rowHeight + 20);
                    rowOffset += rowHeight;
                }
                var holidaySummary = HolidaySummary(document, dayBlock.Select(day => new DateOnly(document.Year, document.Month, day)).ToHashSet());
                if (holidaySummary.Length > 0) page.TextFit(left, 537, 790, 6, 5, holidaySummary);
                page.Text(left, 550, 6.5f, "Legenda: T trabalho · F folga · V férias · A ocorrência pública · feriado laranja · domingo amarelo");
                if (!string.IsNullOrWhiteSpace(document.PublicObservation)) page.TextFit(left, 563, 780, 6.5f, 5, "Observação pública: " + Trim(document.PublicObservation, 220));
                pages.Add(page.Content);
            }
        }
        return pages;
    }

    private static IReadOnlyList<string> BuildCalendarPages(SchedulePdfDocument document)
    {
        var pages = new List<string>();
        var weeks = BuildWeeks(document.Year, document.Month);
        var daysInMonth = DateTime.DaysInMonth(document.Year, document.Month);
        var dailyChunks = Enumerable.Range(1, daysInMonth).Select(day => PackDailyEntries(document.Entries.Where(entry => entry.Date.Day == day).OrderBy(entry => entry.EmployeeName, StringComparer.CurrentCultureIgnoreCase).ToArray())).ToArray();
        var detailPageCount = dailyChunks.Sum(chunks => chunks.Count);
        var totalPageCount = 1 + detailPageCount;
        var overview = new PdfPageBuilder(842, 595);
        Header(overview, document, "Calendário mensal — visão geral", 1, totalPageCount);
        const float left = 24, top = 130, colWidth = 113.4f, rowHeight = 68;
        var weekdays = new[] { "DOMINGO", "SEGUNDA", "TERÇA", "QUARTA", "QUINTA", "SEXTA", "SÁBADO" };
        for (var col = 0; col < 7; col++)
        {
            overview.Text(left + col * colWidth + 3, top - 10, 6.5f, weekdays[col]);
            overview.Line(left + col * colWidth, top - 15, left + col * colWidth, top + weeks.Count * rowHeight);
        }
        overview.Line(left + 7 * colWidth, top - 15, left + 7 * colWidth, top + weeks.Count * rowHeight);
        for (var weekIndex = 0; weekIndex < weeks.Count; weekIndex++)
        {
            var y = top + weekIndex * rowHeight;
            overview.Line(left, y - 15, left + 7 * colWidth, y - 15);
            for (var col = 0; col < 7; col++)
            {
                var date = weeks[weekIndex][col];
                if (date is null || date.Value.Month != document.Month) continue;
                var day = date.Value.Day;
                var dayEntries = document.Entries.Where(entry => entry.Date == date.Value).ToArray();
                var work = dayEntries.Count(entry => string.Equals(entry.Status, "work", StringComparison.OrdinalIgnoreCase));
                var off = dayEntries.Length - work;
                var cellLeft = left + col * colWidth;
                var holidayName = dayEntries.Select(entry => entry.HolidayName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
                if (holidayName is not null) overview.FillRect(cellLeft + 1, y - 14, colWidth - 1, rowHeight - 1, 1f, .86f, .64f);
                else if (col == 0) overview.FillRect(cellLeft + 1, y - 14, colWidth - 1, rowHeight - 1, 1f, .95f, .77f);
                overview.Text(left + col * colWidth + 3, y + 2, 9, day.ToString());
                overview.FillRect(cellLeft + 2, y + 12, colWidth - 4, 10, .89f, .96f, .92f);
                overview.Text(left + col * colWidth + 3, y + 14, 7, $"Trabalho: {work}");
                overview.FillRect(cellLeft + 2, y + 23, colWidth - 4, 10, .90f, .94f, .99f);
                overview.Text(left + col * colWidth + 3, y + 25, 7, $"Folga: {off}");
                if (holidayName is not null) overview.Text(left + col * colWidth + 3, y + 38, 5.5f, "Feriado: " + Trim(holidayName, 24));
                var note = string.IsNullOrWhiteSpace(document.PublicObservation) ? "" : document.PublicObservation;
                if (!string.IsNullOrWhiteSpace(note)) overview.Text(left + col * colWidth + 3, y + (holidayName is null ? 38 : 47), 5.5f, Trim(note, 32));
            }
        }
        overview.Line(left, top + weeks.Count * rowHeight - 15, left + 7 * colWidth, top + weeks.Count * rowHeight - 15);
        overview.Text(left, 572, 6.5f, "Legenda: trabalho verde · folga azul · domingo amarelo · feriado laranja. As páginas seguintes detalham horários e ocorrências públicas.");
        pages.Add(overview.Content);

        for (var day = 1; day <= daysInMonth; day++)
        {
            var date = new DateOnly(document.Year, document.Month, day);
            foreach (var chunk in dailyChunks[day - 1])
            {
                var page = new PdfPageBuilder(842, 595);
                var holidayName = chunk.Select(entry => entry.HolidayName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
                Header(page, document, $"{date:dddd, dd/MM/yyyy}", pages.Count + 1, totalPageCount);
                const float detailLeft = 32, detailTop = 118, detailRowHeight = 13;
                if (holidayName is not null) page.Text(detailLeft, detailTop - 12, 7, "FERIADO: " + Trim(holidayName, 110));
                page.Text(detailLeft, detailTop, 8, "COLABORADOR");
                page.Text(360, detailTop, 8, "ESTADO");
                page.Text(450, detailTop, 8, "HORÁRIO");
                page.Text(560, detailTop, 8, "OCORRÊNCIA PÚBLICA");
                page.Line(detailLeft, detailTop + 5, 810, detailTop + 5);
                var rowOffset = 0f;
                foreach (var entry in chunk)
                {
                    var nameLines = Wrap(entry.EmployeeName, 55);
                    var occurrenceLines = Wrap(entry.OccurrenceLabel ?? "", 45);
                    var entryRowHeight = Math.Max(detailRowHeight, Math.Max(nameLines.Length, occurrenceLines.Length) * 8 + 4);
                    var y = detailTop + rowOffset + 7;
                    page.TextLines(detailLeft, y, 7.2f, 8, nameLines);
                    page.Text(360, y, 7.2f, StatusLabel(entry.Status, entry.OccurrenceCode));
                    page.Text(450, y, 7.2f, FormatShift(entry.StartTime, entry.EndTime));
                    page.TextLines(560, y, 7.2f, 8, occurrenceLines);
                    page.Line(detailLeft, detailTop + rowOffset + entryRowHeight, 810, detailTop + rowOffset + entryRowHeight);
                    rowOffset += entryRowHeight;
                }
                if (!string.IsNullOrWhiteSpace(document.PublicObservation)) page.Text(detailLeft, 555, 7.2f, "Observação: " + Trim(document.PublicObservation, 110));
                pages.Add(page.Content);
            }
        }
        return pages;
    }

    private static string HolidaySummary(SchedulePdfDocument document, IReadOnlySet<DateOnly> dates)
    {
        var holidays = document.Entries.Where(entry => dates.Contains(entry.Date) && !string.IsNullOrWhiteSpace(entry.HolidayName))
            .GroupBy(entry => (entry.Date, Name: entry.HolidayName!.Trim()))
            .Select(group => $"{group.Key.Date:dd/MM} — {group.Key.Name}")
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return holidays.Length == 0 ? "" : "Feriados: " + Trim(string.Join("; ", holidays), 150);
    }

    private static List<DateOnly?[]> BuildWeeks(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var start = first.AddDays(-(int)first.DayOfWeek);
        var weeks = new List<DateOnly?[]>();
        for (var date = start; date <= last; date = date.AddDays(7))
        {
            var week = new DateOnly?[7];
            for (var col = 0; col < 7; col++)
            {
                var current = date.AddDays(col);
                if (current.Month == month) week[col] = current;
            }
            weeks.Add(week);
        }
        return weeks;
    }

    private static List<List<MatrixEmployee>> PackMatrixRows(IReadOnlyList<MatrixEmployee> rows)
    {
        var pages = new List<List<MatrixEmployee>>();
        var current = new List<MatrixEmployee>();
        var used = 0f;
        foreach (var row in rows)
        {
            var height = Math.Max(34, row.Lines.Length * 8 + 8);
            if (used + height > 390 && current.Count > 0) { pages.Add(current); current = []; used = 0; }
            current.Add(row);
            used += height;
        }
        if (current.Count > 0) pages.Add(current);
        return pages;
    }

    private static List<List<SchedulePdfEntry>> PackDailyEntries(IReadOnlyList<SchedulePdfEntry> entries)
    {
        var pages = new List<List<SchedulePdfEntry>>();
        var current = new List<SchedulePdfEntry>();
        var used = 0f;
        foreach (var entry in entries)
        {
            var lines = Math.Max(Wrap(entry.EmployeeName, 55).Length, Wrap(entry.OccurrenceLabel ?? "", 45).Length);
            var height = Math.Max(13, lines * 8 + 4);
            if (used + height > 420 && current.Count > 0) { pages.Add(current); current = []; used = 0; }
            current.Add(entry);
            used += height;
        }
        if (current.Count > 0) pages.Add(current);
        else pages.Add([]);
        return pages;
    }

    private static string[] Wrap(string value, int maxCharacters)
    {
        if (string.IsNullOrWhiteSpace(value)) return [""];
        var lines = new List<string>();
        var line = new System.Text.StringBuilder();
        foreach (var word in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var remaining = word;
            while (remaining.Length > maxCharacters)
            {
                if (line.Length > 0) { lines.Add(line.ToString()); line.Clear(); }
                lines.Add(remaining[..maxCharacters]);
                remaining = remaining[maxCharacters..];
            }
            if (line.Length + remaining.Length + (line.Length == 0 ? 0 : 1) > maxCharacters) { lines.Add(line.ToString()); line.Clear(); }
            if (line.Length > 0) line.Append(' ');
            line.Append(remaining);
        }
        if (line.Length > 0) lines.Add(line.ToString());
        return lines.ToArray();
    }

    private sealed record MatrixEmployee(string Name, string[] Lines);

    private static void Header(PdfPageBuilder page, SchedulePdfDocument document, string title, int pageNumber, int pageCount)
    {
        var monthName = new DateTime(document.Year, document.Month, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
        page.TextFit(24, 28, 650, 15, 5, document.CompanyName);
        page.Text(24, 49, 11, title);
        page.Text(24, 66, 8, $"{monthName}  |  Setor: {document.DepartmentName ?? "Todos"}  |  Estado: {document.Status}");
        var version = typeof(SchedulePdfExportService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "desconhecida";
        var generated = (document.GeneratedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
        var revision = string.IsNullOrWhiteSpace(document.Revision) ? "não informada" : Trim(document.Revision.Trim(), 48);
        page.Text(24, 80, 6.6f, $"MultiScala {version}  |  Gerado em {generated}  |  Revisão: {revision}");
        if (document.IsPreview) page.Text(24, 95, 10, "PRÉ-VISUALIZAÇÃO — RASCUNHO NÃO PUBLICADO");
        if (document.ProductLogoPng is { Length: > 0 } || document.CompanyLogoPng is { Length: > 0 }) page.Image(704, 19, 112, 49);
        page.Text(760, 575, 7, $"{pageNumber}/{pageCount}");
    }

    private static byte[]? FindProductLogo()
    {
        var baseDirectory = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDirectory, "Assets", "multiscala-logo.png"),
            Path.Combine(baseDirectory, "wwwroot", "assets", "multiscala-logo.png"),
            Path.Combine(baseDirectory, "wwwroot", "public", "assets", "multiscala-logo.png")
        };
        foreach (var path in candidates)
        {
            try
            {
                if (File.Exists(path)) return File.ReadAllBytes(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    private static PdfRasterImage? ComposeLogos(PdfRasterImage? product, PdfRasterImage? company)
    {
        if (product is null) return company;
        if (company is null) return product;
        const int width = 512, height = 160, margin = 8, gap = 16;
        const int boxWidth = (width - margin * 2 - gap) / 2;
        var rgb = Enumerable.Repeat((byte)255, width * height * 3).ToArray();
        Draw(product, margin, margin, boxWidth, height - margin * 2);
        Draw(company, margin + boxWidth + gap, margin, boxWidth, height - margin * 2);
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(rgb);
        return new PdfRasterImage(width, height, compressed.ToArray());

        void Draw(PdfRasterImage source, int left, int top, int maxWidth, int maxHeight)
        {
            var sourceRgb = new byte[checked(source.Width * source.Height * 3)];
            using (var input = new MemoryStream(source.CompressedRgb, writable: false))
            using (var zlib = new ZLibStream(input, CompressionMode.Decompress)) zlib.ReadExactly(sourceRgb);
            var scale = Math.Min(maxWidth / (double)source.Width, maxHeight / (double)source.Height);
            var drawWidth = Math.Max(1, (int)Math.Round(source.Width * scale));
            var drawHeight = Math.Max(1, (int)Math.Round(source.Height * scale));
            var offsetX = left + (maxWidth - drawWidth) / 2;
            var offsetY = top + (maxHeight - drawHeight) / 2;
            for (var y = 0; y < drawHeight; y++)
            {
                var sourceY = Math.Min(source.Height - 1, y * source.Height / drawHeight);
                for (var x = 0; x < drawWidth; x++)
                {
                    var sourceX = Math.Min(source.Width - 1, x * source.Width / drawWidth);
                    var from = (sourceY * source.Width + sourceX) * 3;
                    var to = ((offsetY + y) * width + offsetX + x) * 3;
                    rgb[to] = sourceRgb[from];
                    rgb[to + 1] = sourceRgb[from + 1];
                    rgb[to + 2] = sourceRgb[from + 2];
                }
            }
        }
    }

    private static string StatusCode(string status, string? occurrence) =>
        !string.IsNullOrWhiteSpace(occurrence) ? "A" : status.ToLowerInvariant() switch { "work" => "T", "off" => "F", "vacation" => "V", _ => "?" };
    private static string StatusLabel(string status, string? occurrence) =>
        !string.IsNullOrWhiteSpace(occurrence) ? "OCORRÊNCIA" : status.ToLowerInvariant() switch { "work" => "TRABALHO", "off" => "FOLGA", "vacation" => "FÉRIAS", _ => status.ToUpperInvariant() };
    private static string FormatShift(string? start, string? end) => string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end) ? "—" : $"{start}–{end}";
    private static string Trim(string value, int max) => value.Length <= max ? value : value[..Math.Max(0, max - 1)] + "…";
}

internal sealed class PdfPageBuilder(float width, float height)
{
    private readonly System.Text.StringBuilder _content = new();
    public string Content => _content.ToString();
    public void TextFit(float x, float y, float maxWidth, float maxSize, float minSize, string value)
    {
        var size = maxSize;
        while (size > minSize && value.Length * size * 0.55f > maxWidth) size -= 0.5f;
        Text(x, y, Math.Max(minSize, size), value);
    }
    public void TextLines(float x, float y, float size, float lineHeight, IReadOnlyList<string> lines)
    {
        for (var i = 0; i < lines.Count; i++) Text(x, y + i * lineHeight, size, lines[i]);
    }
    public void Image(float x, float yFromTop, float drawWidth, float drawHeight)
    {
        var bottom = height - yFromTop - drawHeight;
        _content.Append("q ").Append(N(drawWidth)).Append(" 0 0 ").Append(N(drawHeight)).Append(' ')
            .Append(N(x)).Append(' ').Append(N(bottom)).Append(" cm /Im1 Do Q\n");
    }
    public void Text(float x, float yFromTop, float size, string value)
    {
        x = Math.Clamp(x, 0, width);
        var baseline = height - yFromTop - size;
        var encoded = PdfEncoding.ToHex(value);
        _content.Append("BT /F1 ").Append(size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append(" Tf 1 0 0 1 ")
            .Append(x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
            .Append(baseline.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append(" Tm <").Append(encoded).Append("> Tj ET\n");
    }
    public void Line(float x1, float y1FromTop, float x2, float y2FromTop)
    {
        _content.Append("0.78 G 0.4 w ").Append(N(x1)).Append(' ').Append(N(height - y1FromTop)).Append(" m ")
            .Append(N(x2)).Append(' ').Append(N(height - y2FromTop)).Append(" l S\n");
    }
    public void FillRect(float xFromLeft, float yFromTop, float rectangleWidth, float rectangleHeight, float red, float green, float blue)
    {
        var bottom = height - yFromTop - rectangleHeight;
        _content.Append(N(red)).Append(' ').Append(N(green)).Append(' ').Append(N(blue)).Append(" rg ")
            .Append(N(xFromLeft)).Append(' ').Append(N(bottom)).Append(' ').Append(N(rectangleWidth)).Append(' ').Append(N(rectangleHeight)).Append(" re f\n");
    }
    private static string N(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}

internal static class PdfEncoding
{
    private static readonly System.Text.Encoding WinAnsi = Create();
    private static System.Text.Encoding Create()
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        return System.Text.Encoding.GetEncoding(1252, System.Text.EncoderFallback.ReplacementFallback, System.Text.DecoderFallback.ReplacementFallback);
    }
    public static string ToHex(string value) => Convert.ToHexString(WinAnsi.GetBytes(value.Replace("—", "-", StringComparison.Ordinal).Replace("–", "-", StringComparison.Ordinal).Replace("…", "...", StringComparison.Ordinal)));
}

internal static class PdfFile
{
    public static byte[] Create(IReadOnlyList<string> pageContents, PdfRasterImage? image)
    {
        var objects = new List<byte[]>();
        objects.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        var firstPageId = image is null ? 4 : 5;
        var kids = string.Join(' ', Enumerable.Range(0, pageContents.Count).Select(i => $"{firstPageId + i * 2} 0 R"));
        objects.Add(Ascii($"<< /Type /Pages /Kids [{kids}] /Count {pageContents.Count} >>"));
        objects.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        if (image is not null) objects.Add(ImageObject(image));
        for (var i = 0; i < pageContents.Count; i++)
        {
            var pageId = firstPageId + i * 2;
            var streamId = pageId + 1;
            var imageResources = image is null ? "" : " /XObject << /Im1 4 0 R >>";
            objects.Add(Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R >>{imageResources} >> /Contents {streamId} 0 R >>"));
            var stream = Ascii(pageContents[i]);
            using var objectBytes = new MemoryStream();
            var prefix = Ascii($"<< /Length {stream.Length} >>\nstream\n");
            objectBytes.Write(prefix);
            objectBytes.Write(stream);
            objectBytes.Write(Ascii("\nendstream"));
            objects.Add(objectBytes.ToArray());
        }

        using var output = new MemoryStream();
        output.Write(Ascii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n"));
        var offsets = new List<long> { 0 };
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(output.Position);
            output.Write(Ascii($"{i + 1} 0 obj\n"));
            output.Write(objects[i]);
            output.Write(Ascii("\nendobj\n"));
        }
        var xref = output.Position;
        output.Write(Ascii($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n"));
        foreach (var offset in offsets.Skip(1)) output.Write(Ascii($"{offset:0000000000} 00000 n \n"));
        output.Write(Ascii($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"));
        return output.ToArray();
    }
    private static byte[] ImageObject(PdfRasterImage image)
    {
        using var output = new MemoryStream();
        output.Write(Ascii($"<< /Type /XObject /Subtype /Image /Width {image.Width} /Height {image.Height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {image.CompressedRgb.Length} >>\nstream\n"));
        output.Write(image.CompressedRgb);
        output.Write(Ascii("\nendstream"));
        return output.ToArray();
    }
    private static byte[] Ascii(string value) => System.Text.Encoding.Latin1.GetBytes(value);
}
