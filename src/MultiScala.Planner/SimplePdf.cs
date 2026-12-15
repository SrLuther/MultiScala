using System.Globalization;
using System.Text;
using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

/// <summary>Escritor de PDF mínimo (fontes padrão Helvetica, sem dependências). Coordenadas com origem no canto superior esquerdo.</summary>
internal sealed class SimplePdf
{
    public const float PageWidth = 842, PageHeight = 595; // A4 paisagem

    public sealed class Page
    {
        private readonly StringBuilder _sb = new();
        private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        public void FillRect(float x, float y, float w, float h, float r, float g, float b) =>
            _sb.Append(CultureInfo.InvariantCulture, $"{F(r)} {F(g)} {F(b)} rg {F(x)} {F(PageHeight - y - h)} {F(w)} {F(h)} re f\n");

        public void Line(float x1, float y1, float x2, float y2, float width = 0.5f) =>
            _sb.Append(CultureInfo.InvariantCulture, $"0.6 G {F(width)} w {F(x1)} {F(PageHeight - y1)} m {F(x2)} {F(PageHeight - y2)} l S\n");

        public void Text(float x, float baselineY, float size, string text, bool bold = false)
        {
            var sb = new StringBuilder();
            foreach (var ch in text)
            {
                var c = ch switch { '—' or '–' => '-', '→' => '>', _ => ch };
                if (c > 255) c = '?';
                if (c is '\\' or '(' or ')') sb.Append('\\');
                sb.Append(c);
            }
            _sb.Append(CultureInfo.InvariantCulture, $"0 g BT /{(bold ? "F2" : "F1")} {F(size)} Tf {F(x)} {F(PageHeight - baselineY)} Td ({sb}) Tj ET\n");
        }

        public static float Width(string text, float size) => text.Length * size * 0.55f;
        internal string Content => _sb.ToString();
    }

    private readonly List<Page> _pages = [];

    public Page AddPage()
    {
        var p = new Page();
        _pages.Add(p);
        return p;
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
        Obj(1, "<< /Type /Catalog /Pages 2 0 R >>");
        Obj(2, $"<< /Type /Pages /Kids [{string.Join(' ', pageIds.Select(i => $"{i} 0 R"))}] /Count {_pages.Count} >>");
        Obj(3, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Obj(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        for (var i = 0; i < _pages.Count; i++)
        {
            var content = _pages[i].Content;
            var bytes = latin1.GetBytes(content);
            Obj(5 + i * 2, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth} {PageHeight}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + i * 2} 0 R >>");
            offsets.Add(ms.Position);
            Write($"{6 + i * 2} 0 obj\n<< /Length {bytes.Length} >>\nstream\n");
            ms.Write(bytes);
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
    /// <summary>Um setor por página (continua em outra página se houver muitas pessoas); só os dias do mês escolhido.</summary>
    public static byte[] Build(string company, int year, int month, bool published, IReadOnlyList<SectorRow> sectors, IReadOnlyList<EmployeeRow> employees,
        IReadOnlyList<ScheduledCell> cells, IReadOnlyList<ShiftRow> shifts, IReadOnlyList<AbsenceRow> absences)
    {
        var pdf = new SimplePdf();
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var map = cells.ToDictionary(c => (c.EmployeeId, c.Date));
        const float left = 28, top = 86, nameW = 150, rowH = 17;
        var dayW = (SimplePdf.PageWidth - left * 2 - nameW) / daysInMonth;
        var rowsPerPage = (int)((SimplePdf.PageHeight - top - 52) / rowH) - 1;
        var title = $"Escala de {char.ToUpper(AppState.MonthName(month)[0], CultureInfo.CurrentCulture)}{AppState.MonthName(month)[1..]} de {year}";

        foreach (var sector in sectors)
        {
            var people = employees.Where(e => e.SectorId == sector.Id && (e.Active || cells.Any(c => c.EmployeeId == e.Id.ToString(CultureInfo.InvariantCulture)))).OrderBy(e => e.Name).ToList();
            if (people.Count == 0) continue;
            var sectorShifts = shifts.Where(s => s.SectorId == sector.Id).ToList();
            var chunks = people.Chunk(rowsPerPage).ToList();
            for (var pageNo = 0; pageNo < chunks.Count; pageNo++)
            {
                var page = pdf.AddPage();
                page.Text(left, 30, 14, string.IsNullOrWhiteSpace(company) ? "MultiScala" : company, bold: true);
                page.Text(left, 48, 11, $"{title} — Setor {sector.Name}" + (chunks.Count > 1 ? $" (parte {pageNo + 1} de {chunks.Count})" : ""), bold: true);
                page.Text(left, 62, 8, published ? "Escala publicada" : "RASCUNHO — ainda não publicada");
                page.Text(left, 74, 7, "T = trabalho (letra do turno)   F = folga   R = folga retroativa   X = fechado   FER = férias   LIC = licença   AFA = afastamento   AUS = ausência especial");
                page.Text(left, top + 10, 8, "Colaborador", bold: true);
                for (var d = 1; d <= daysInMonth; d++)
                {
                    var date = new DateOnly(year, month, d);
                    var x = left + nameW + (d - 1) * dayW;
                    if (date.DayOfWeek == DayOfWeek.Sunday) page.FillRect(x, top, dayW, rowH * (chunks[pageNo].Length + 1), 1f, .93f, .65f);
                    page.Text(x + 2, top + 8, 6, AppState.DayAbbr(date.DayOfWeek)[..1]);
                    page.Text(x + 2, top + 15, 7, d.ToString("00", CultureInfo.InvariantCulture), bold: true);
                }
                var y = top + rowH;
                foreach (var e in chunks[pageNo])
                {
                    page.Line(left, y, SimplePdf.PageWidth - left, y);
                    page.Text(left + 2, y + 12, 8, e.Name.Length > 28 ? e.Name[..28] : e.Name);
                    for (var d = 1; d <= daysInMonth; d++)
                    {
                        var date = new DateOnly(year, month, d);
                        var x = left + nameW + (d - 1) * dayW;
                        map.TryGetValue((e.Id.ToString(CultureInfo.InvariantCulture), date), out var cell);
                        if (cell is null) continue;
                        var text = CellText.Of(cell, sectorShifts, absences.Where(a => a.EmployeeId == e.Id).ToList());
                        if (cell.Kind is DayKind.Fechado or DayKind.Ausencia) page.FillRect(x, y + 1, dayW, rowH - 1, .85f, .85f, .85f);
                        page.Text(x + 2, y + 12, text.Length > 2 ? 6 : 8, text, bold: cell.Kind == DayKind.Trabalho);
                    }
                    y += rowH;
                }
                page.Line(left, y, SimplePdf.PageWidth - left, y);
                for (var d = 0; d <= daysInMonth; d++)
                {
                    var x = left + nameW + d * dayW;
                    page.Line(x, top, x, y, 0.25f);
                }
                page.Line(left + nameW, top, left + nameW, y);
                page.Text(left, SimplePdf.PageHeight - 18, 7, $"Gerado em {DateTime.Now:dd/MM/yyyy HH:mm} pelo MultiScala {AppState.Version} (prévia do novo motor)");
            }
        }
        return pdf.Build();
    }
}

internal static class CellText
{
    public static string Of(ScheduledCell c, IReadOnlyList<ShiftRow> sectorShifts, IReadOnlyList<AbsenceRow> employeeAbsences)
    {
        switch (c.Kind)
        {
            case DayKind.Trabalho:
                if (c.ShiftId is null || !long.TryParse(c.ShiftId, CultureInfo.InvariantCulture, out var id)) return "T";
                var shift = sectorShifts.FirstOrDefault(s => s.Id == id);
                return shift is null ? "T" : "T·" + Ui.Abbrev(shift.Name, sectorShifts.Select(s => s.Name));
            case DayKind.Folga: return "F";
            case DayKind.FolgaRetroativa: return "R";
            case DayKind.Fechado: return "X";
            case DayKind.FolgaFeriado: return "FF";
            default:
                var a = employeeAbsences.FirstOrDefault(x => c.Date >= x.Start && c.Date <= x.End);
                return a?.Kind switch { AbsenceKind.Ferias => "FER", AbsenceKind.Licenca => "LIC", AbsenceKind.Afastamento => "AFA", _ => "AUS" };
        }
    }
}
