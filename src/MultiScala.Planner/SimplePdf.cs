using System.Globalization;
using System.Text;
using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

/// <summary>
/// Escritor de PDF mínimo (fontes padrão Helvetica, imagens JPEG, sem dependências).
/// Coordenadas com origem no canto superior esquerdo.
/// </summary>
internal sealed class SimplePdf
{
    public const float PageWidth = 842, PageHeight = 595; // A4 paisagem

    public sealed class Page
    {
        private readonly StringBuilder _sb = new();
        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Rgb(Color c) => $"{F(c.R / 255f)} {F(c.G / 255f)} {F(c.B / 255f)}";

        public void FillRect(float x, float y, float w, float h, Color color) =>
            _sb.Append(CultureInfo.InvariantCulture, $"{Rgb(color)} rg {F(x)} {F(PageHeight - y - h)} {F(w)} {F(h)} re f\n");

        public void StrokeRect(float x, float y, float w, float h, Color color, float width = 0.5f) =>
            _sb.Append(CultureInfo.InvariantCulture, $"{Rgb(color)} RG {F(width)} w {F(x)} {F(PageHeight - y - h)} {F(w)} {F(h)} re S\n");

        public void Line(float x1, float y1, float x2, float y2, float width = 0.5f, Color? color = null) =>
            _sb.Append(CultureInfo.InvariantCulture, $"{Rgb(color ?? Color.FromArgb(160, 160, 160))} RG {F(width)} w {F(x1)} {F(PageHeight - y1)} m {F(x2)} {F(PageHeight - y2)} l S\n");

        /// <summary>Círculo cheio (quatro curvas de Bézier).</summary>
        public void FillCircle(float cx, float cy, float r, Color color)
        {
            const float k = 0.5523f;
            var y = PageHeight - cy;
            var o = r * k;
            _sb.Append(CultureInfo.InvariantCulture,
                $"{Rgb(color)} rg {F(cx + r)} {F(y)} m " +
                $"{F(cx + r)} {F(y + o)} {F(cx + o)} {F(y + r)} {F(cx)} {F(y + r)} c " +
                $"{F(cx - o)} {F(y + r)} {F(cx - r)} {F(y + o)} {F(cx - r)} {F(y)} c " +
                $"{F(cx - r)} {F(y - o)} {F(cx - o)} {F(y - r)} {F(cx)} {F(y - r)} c " +
                $"{F(cx + o)} {F(y - r)} {F(cx + r)} {F(y - o)} {F(cx + r)} {F(y)} c f\n");
        }

        public void Image(string name, float x, float y, float w, float h) =>
            _sb.Append(CultureInfo.InvariantCulture, $"q {F(w)} 0 0 {F(h)} {F(x)} {F(PageHeight - y - h)} cm /{name} Do Q\n");

        public void Text(float x, float baselineY, float size, string text, bool bold = false, Color? color = null)
        {
            var sb = new StringBuilder();
            foreach (var ch in text)
            {
                var c = ch switch { '—' or '–' => '-', '→' => '>', '·' => '·', _ => ch };
                if (c > 255) c = '?';
                if (c is '\\' or '(' or ')') sb.Append('\\');
                sb.Append(c);
            }
            _sb.Append(CultureInfo.InvariantCulture, $"{Rgb(color ?? Color.Black)} rg BT /{(bold ? "F2" : "F1")} {F(size)} Tf {F(x)} {F(PageHeight - baselineY)} Td ({sb}) Tj ET\n");
        }

        /// <summary>Largura aproximada do texto em Helvetica.</summary>
        public static float Width(string text, float size, bool bold = false) => text.Length * size * (bold ? 0.58f : 0.53f);

        /// <summary>Corta o texto para caber em <paramref name="maxWidth"/>, terminando em "…" (".").</summary>
        public static string Fit(string text, float size, float maxWidth, bool bold = false)
        {
            if (Width(text, size, bold) <= maxWidth) return text;
            var t = text;
            while (t.Length > 1 && Width(t + ".", size, bold) > maxWidth) t = t[..^1];
            return t.TrimEnd() + ".";
        }

        internal string Content => _sb.ToString();
    }

    private readonly List<Page> _pages = [];
    private readonly List<JpegImage> _images = [];

    public Page AddPage()
    {
        var p = new Page();
        _pages.Add(p);
        return p;
    }

    /// <summary>Registra uma imagem JPEG e devolve o nome para usar em <see cref="Page.Image"/>.</summary>
    public string AddImage(JpegImage image)
    {
        _images.Add(image);
        return "Im" + _images.Count.ToString(CultureInfo.InvariantCulture);
    }

    public byte[] Build()
    {
        var latin1 = Encoding.Latin1;
        using var ms = new MemoryStream();
        var offsets = new List<long>();
        void Write(string s) => ms.Write(latin1.GetBytes(s));
        void Obj(int id, string body) { offsets.Add(ms.Position); Write($"{id} 0 obj\n{body}\nendobj\n"); }

        Write("%PDF-1.4\n");
        var pageIds = Enumerable.Range(0, _pages.Count).Select(i => 5 + i * 2).ToList();
        var firstImageId = 5 + _pages.Count * 2;
        var xobjects = _images.Count == 0 ? "" :
            " /XObject << " + string.Join(' ', _images.Select((_, k) => $"/Im{k + 1} {firstImageId + k} 0 R")) + " >>";
        Obj(1, "<< /Type /Catalog /Pages 2 0 R >>");
        Obj(2, $"<< /Type /Pages /Kids [{string.Join(' ', pageIds.Select(i => $"{i} 0 R"))}] /Count {_pages.Count} >>");
        Obj(3, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Obj(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        for (var i = 0; i < _pages.Count; i++)
        {
            var bytes = latin1.GetBytes(_pages[i].Content);
            Obj(5 + i * 2, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth} {PageHeight}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >>{xobjects} >> /Contents {6 + i * 2} 0 R >>");
            offsets.Add(ms.Position);
            Write($"{6 + i * 2} 0 obj\n<< /Length {bytes.Length} >>\nstream\n");
            ms.Write(bytes);
            Write("\nendstream\nendobj\n");
        }
        for (var k = 0; k < _images.Count; k++)
        {
            var img = _images[k];
            offsets.Add(ms.Position);
            Write($"{firstImageId + k} 0 obj\n<< /Type /XObject /Subtype /Image /Width {img.Width} /Height {img.Height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {img.Bytes.Length} >>\nstream\n");
            ms.Write(img.Bytes);
            Write("\nendstream\nendobj\n");
        }
        var xref = ms.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in offsets) Write($"{o:D10} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return ms.ToArray();
    }
}

internal static class SchedulePdf
{
    private const float Left = 28, NameW = 78, ShiftW = 52, RowH = 17, HeadH = 22;

    /// <summary>
    /// Um calendário por setor (continua em outra página se houver muitas pessoas); só os dias do mês escolhido.
    /// Mesmo padrão visual da tela: bolinhas para trabalho/folga/retroativa, letras só para casos específicos,
    /// domingos em amarelo alaranjado e linhas alternadas.
    /// </summary>
    public static byte[] Build(string company, int year, int month, bool published, IReadOnlyList<SectorRow> sectors, IReadOnlyList<EmployeeRow> employees,
        IReadOnlyList<ScheduledCell> cells, IReadOnlyList<ShiftRow> shifts, IReadOnlyList<AbsenceRow> absences,
        JpegImage? programLogo = null, JpegImage? companyLogo = null)
    {
        var pdf = new SimplePdf();
        var programImg = programLogo is null ? null : pdf.AddImage(programLogo);
        var companyImg = companyLogo is null ? null : pdf.AddImage(companyLogo);
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var map = cells.ToDictionary(c => (c.EmployeeId, c.Date));
        const float top = 112;
        var gridLeft = Left + NameW + ShiftW;
        var dayW = (SimplePdf.PageWidth - Left - gridLeft) / daysInMonth;
        var rowsPerPage = (int)((SimplePdf.PageHeight - top - HeadH - 36) / RowH);
        var monthName = char.ToUpper(AppState.MonthName(month)[0], CultureInfo.CurrentCulture) + AppState.MonthName(month)[1..];
        var monthCells = cells.Where(c => c.Date.Year == year && c.Date.Month == month).ToList();

        foreach (var sector in sectors)
        {
            var people = employees.Where(e => e.SectorId == sector.Id && (e.Active || cells.Any(c => c.EmployeeId == e.Id.ToString(CultureInfo.InvariantCulture)))).OrderBy(e => e.Name).ToList();
            if (people.Count == 0) continue;
            var sectorShifts = shifts.Where(s => s.SectorId == sector.Id).ToList();
            var chunks = people.Chunk(rowsPerPage).ToList();
            for (var pageNo = 0; pageNo < chunks.Count; pageNo++)
            {
                var page = pdf.AddPage();
                Header(page, company, monthName, year, sector.Name, published, programImg, programLogo, companyImg, companyLogo,
                    chunks.Count > 1 ? $"parte {pageNo + 1} de {chunks.Count}" : null);
                Grid(page, year, month, daysInMonth, top, gridLeft, dayW, chunks[pageNo], map, monthCells, sectorShifts, absences);
                page.Text(Left, SimplePdf.PageHeight - 16, 7, $"Gerado em {DateTime.Now:dd/MM/yyyy HH:mm} pelo MultiScala {AppState.Version}", color: Color.DimGray);
            }
        }
        return pdf.Build();
    }

    private static void Header(SimplePdf.Page page, string company, string monthName, int year, string sector, bool published,
        string? programImg, JpegImage? programLogo, string? companyImg, JpegImage? companyLogo, string? part)
    {
        const float logoH = 46, y0 = 22;
        // Logo da empresa à esquerda (destaque), logo do MultiScala à direita.
        var x = Left;
        if (companyImg is not null && companyLogo is not null)
        {
            var w = Math.Min(160, logoH * companyLogo.Width / companyLogo.Height);
            var h = w * companyLogo.Height / companyLogo.Width;
            page.Image(companyImg, x, y0 + (logoH - h) / 2, w, h);
            x += w + 14;
        }
        var right = SimplePdf.PageWidth - Left;
        if (programImg is not null && programLogo is not null)
        {
            var w = logoH * programLogo.Width / programLogo.Height;
            page.Image(programImg, right - w, y0, w, logoH);
            right -= w + 14;
        }
        if (!string.IsNullOrWhiteSpace(company)) page.Text(x, y0 + 12, 12, company, bold: true);
        page.Text(x, y0 + 30, 16, $"Escala de {monthName} de {year}", bold: true);
        page.Text(x, y0 + 45, 11, $"Setor: {sector}" + (part is null ? "" : $"  ({part})"), bold: true, color: Color.FromArgb(40, 70, 120));
        var status = published ? "ESCALA PUBLICADA" : "RASCUNHO - ainda não publicada";
        page.Text(right - SimplePdf.Page.Width(status, 9, true), y0 + 30, 9, status, bold: true, color: published ? Color.FromArgb(30, 110, 50) : Color.FromArgb(170, 60, 20));

        // Legenda com o mesmo padrão da tela.
        var ly = 88f;
        var lx = Left;
        void Dot(string text, Color c) { page.FillCircle(lx + 4, ly - 3, 3.6f, c); page.Text(lx + 11, ly, 7.5f, text); lx += 15 + SimplePdf.Page.Width(text, 7.5f); }
        void Box(string text, Color c) { page.FillRect(lx, ly - 8, 10, 10, c); page.Text(lx + 14, ly, 7.5f, text); lx += 18 + SimplePdf.Page.Width(text, 7.5f); }
        Dot("Trabalho", ScheduleStyle.Trabalho);
        Dot("Folga", ScheduleStyle.Folga);
        Dot("Folga retroativa", ScheduleStyle.Retroativa);
        Box("Domingo", ScheduleStyle.Domingo);
        Box("X Fechado", ScheduleStyle.Fechado);
        Box("FF Folga do feriado", ScheduleStyle.FolgaFeriado);
        Box("FER Férias  LIC Licença  AFA Afastamento  AUS Ausência especial", ScheduleStyle.Ausencia);
    }

    private static void Grid(SimplePdf.Page page, int year, int month, int daysInMonth, float top, float gridLeft, float dayW,
        EmployeeRow[] people, Dictionary<(string, DateOnly), ScheduledCell> map, List<ScheduledCell> monthCells,
        IReadOnlyList<ShiftRow> sectorShifts, IReadOnlyList<AbsenceRow> absences)
    {
        var right = SimplePdf.PageWidth - Left;
        var bottom = top + HeadH + people.Length * RowH;
        var lineColor = Color.FromArgb(200, 205, 212);

        // Cabeçalho da tabela.
        page.FillRect(Left, top, right - Left, HeadH, ScheduleStyle.Cabecalho);
        page.Text(Left + 3, top + 14, 8, "Colaborador", bold: true);
        page.Text(Left + NameW + 3, top + 14, 8, "Turno", bold: true);

        // Linhas alternadas.
        for (var i = 0; i < people.Length; i++)
            page.FillRect(Left, top + HeadH + i * RowH, right - Left, RowH, ScheduleStyle.RowBack(i));

        // Domingos sempre em amarelo alaranjado (coluna inteira).
        for (var d = 1; d <= daysInMonth; d++)
        {
            var date = new DateOnly(year, month, d);
            if (date.DayOfWeek != DayOfWeek.Sunday) continue;
            var x = gridLeft + (d - 1) * dayW;
            page.FillRect(x, top, dayW, HeadH, ScheduleStyle.DomingoCabecalho);
            page.FillRect(x, top + HeadH, dayW, bottom - top - HeadH, ScheduleStyle.Domingo);
        }

        for (var d = 1; d <= daysInMonth; d++)
        {
            var date = new DateOnly(year, month, d);
            var x = gridLeft + (d - 1) * dayW;
            var abbr = AppState.DayAbbr(date.DayOfWeek)[..1];
            page.Text(x + (dayW - SimplePdf.Page.Width(abbr, 6)) / 2, top + 9, 6, abbr);
            var num = d.ToString("00", CultureInfo.InvariantCulture);
            page.Text(x + (dayW - SimplePdf.Page.Width(num, 7.5f, true)) / 2, top + 18, 7.5f, num, bold: true);
        }

        var radius = Math.Min(dayW, RowH) * 0.26f;
        var y = top + HeadH;
        foreach (var e in people)
        {
            var key = e.Id.ToString(CultureInfo.InvariantCulture);
            page.Text(Left + 3, y + 11.5f, 7.5f, SimplePdf.Page.Fit(e.Name, 7.5f, NameW - 6));
            var shift = ScheduleStyle.ShiftOf(key, monthCells, sectorShifts);
            if (shift is not null) page.Text(Left + NameW + 3, y + 11.5f, 7, SimplePdf.Page.Fit(shift.Name, 7, ShiftW - 6), color: Color.DimGray);
            var emp = absences.Where(a => a.EmployeeId == e.Id).ToList();
            for (var d = 1; d <= daysInMonth; d++)
            {
                var date = new DateOnly(year, month, d);
                if (!map.TryGetValue((key, date), out var cell)) continue;
                var x = gridLeft + (d - 1) * dayW;
                if (ScheduleStyle.SpecialBack(cell.Kind) is { } back) page.FillRect(x, y, dayW, RowH, back);
                if (ScheduleStyle.DotColor(ScheduleStyle.MarkOf(cell.Kind)) is { } dot)
                    page.FillCircle(x + dayW / 2, y + RowH / 2, radius, dot);
                else if (ScheduleStyle.Letter(cell, emp) is { } letter)
                {
                    var size = letter.Length > 2 ? 5.5f : 7f;
                    page.Text(x + (dayW - SimplePdf.Page.Width(letter, size, true)) / 2, y + 11.5f, size, letter, bold: true,
                        color: cell.Kind == DayKind.Fechado ? Color.White : Color.Black);
                }
            }
            y += RowH;
        }

        // Grade.
        for (var i = 0; i <= people.Length; i++) page.Line(Left, top + HeadH + i * RowH, right, top + HeadH + i * RowH, 0.3f, lineColor);
        for (var d = 1; d < daysInMonth; d++) page.Line(gridLeft + d * dayW, top, gridLeft + d * dayW, bottom, 0.3f, lineColor);
        page.Line(Left + NameW, top, Left + NameW, bottom, 0.3f, lineColor);
        page.Line(gridLeft, top, gridLeft, bottom, 0.6f, Color.FromArgb(150, 155, 165));
        page.StrokeRect(Left, top, right - Left, bottom - top, Color.FromArgb(150, 155, 165), 0.8f);
    }
}
