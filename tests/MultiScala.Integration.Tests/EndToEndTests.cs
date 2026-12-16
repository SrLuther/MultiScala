using MultiScala.Data;
using MultiScala.Engine;
using MultiScala.Scheduling;
using MultiScala.Validation;
using Xunit;

namespace MultiScala.Integration.Tests;

/// <summary>Banco SQLite → construtor do pedido → motor → validador independente → publicação → mês seguinte.</summary>
public sealed class EndToEndTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "multiscala-e2e-" + Guid.NewGuid().ToString("N"));
    private readonly SchedulingEngine _engine = new();

    public EndToEndTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private ScheduleResult GenerateValidated(MultiScalaStore store, int year, int month)
    {
        var builder = new ScheduleRequestBuilder(store);
        var request = builder.Build(year, month, new SolveOptions(10));
        var result = _engine.Generate(request);
        Assert.True(result.Status == ResultStatus.Solucionado,
            $"{month:D2}/{year}: {result.Status}: " + string.Join(" | ", result.Diagnostics.Select(d => $"[{d.RuleCode}] {d.Message}")));
        var report = ScheduleValidator.Validate(request, result.Cells);
        Assert.True(report.IsValid, $"{month:D2}/{year} reprovada: " + string.Join(" | ", report.Violations.Where(v => !v.Authorized).Take(10).Select(v => $"[{v.RuleCode}] {v.Message}")));
        return result;
    }

    [Fact]
    public void Dados_de_exemplo_dezembro_janeiro_e_fevereiro_com_continuidade_pelo_banco()
    {
        using var store = MultiScalaStore.Open(Path.Combine(_dir, "e2e.db"));
        DemoData.Seed(store, 2026, 12);

        var dec = GenerateValidated(store, 2026, 12);
        store.SaveDraft(2026, 12, dec.Cells, "Rascunho gerado", "teste");
        store.Publish(2026, 12);

        // Janeiro: disposição sugerida pelo motor (rotativa) e confirmada, como na tela.
        var builder = new ScheduleRequestBuilder(store);
        foreach (var sector in store.ListSectors())
        {
            var rotation = builder.BuildRotationRequest(sector.Id, 2027, 1);
            var suggestion = _engine.SuggestGroupShifts(rotation);
            // Sugestão inviável nunca é aplicada sozinha: aqui o "administrador" mantém a disposição anterior.
            var groups = suggestion.Viable ? suggestion.Groups : rotation.Sector.Groups;
            store.SaveArrangement(2027, 1, sector.Id, groups.ToDictionary(g => long.Parse(g.Id), g => long.Parse(g.ShiftId)));
        }
        var jan = GenerateValidated(store, 2027, 1);

        // A semana dividida 27/12–31/12 é exatamente a escala publicada de dezembro.
        var decMap = dec.Cells.ToDictionary(c => (c.EmployeeId, c.Date));
        foreach (var c in jan.Cells.Where(c => c.Date < new DateOnly(2027, 1, 1)))
            Assert.Equal(decMap[(c.EmployeeId, c.Date)].Kind == DayKind.Trabalho, c.Kind == DayKind.Trabalho);

        store.SaveDraft(2027, 1, jan.Cells, "Rascunho gerado", "teste");
        store.Publish(2027, 1);
        foreach (var sector in store.ListSectors())
        {
            var rotation = builder.BuildRotationRequest(sector.Id, 2027, 2);
            var suggestion = _engine.SuggestGroupShifts(rotation);
            var groups = suggestion.Viable ? suggestion.Groups : rotation.Sector.Groups;
            store.SaveArrangement(2027, 2, sector.Id, groups.ToDictionary(g => long.Parse(g.Id), g => long.Parse(g.ShiftId)));
        }
        GenerateValidated(store, 2027, 2);
    }

    [Fact]
    public void Primeira_escala_usa_o_ajuste_inicial_do_fim_de_dezembro()
    {
        using var store = MultiScalaStore.Open(Path.Combine(_dir, "inicial.db"));
        DemoData.Seed(store, 2026, 12);
        // "Dezembro real" (feito fora do programa): uma pessoa de férias de 14/12 a 31/12, volta em janeiro.
        var vacationer = store.ListEmployees().Single(e => e.Name == "Padaria 8"); // turno Manhã tem 4 pessoas para mínimo 2
        var vacation = store.SaveAbsence(new AbsenceRow(0, vacationer.Id, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 31), AbsenceKind.Ferias, null));
        var dec = GenerateValidated(store, 2026, 12);
        store.DeleteAbsence(vacation); // no programa só existe o que o administrador digita no ajuste inicial
        var (from, to) = ScheduleRequestBuilder.InitialRange(2027, 1);
        var days = new List<InitialDayRow>();
        foreach (var c in dec.Cells.Where(c => c.Date >= from && c.Date <= to))
        {
            InitialDayKind? k = c.Kind switch
            {
                DayKind.Trabalho => InitialDayKind.Trabalho,
                DayKind.Folga => InitialDayKind.Folga,
                DayKind.FolgaRetroativa => InitialDayKind.FolgaRetroativa,
                DayKind.Ausencia => InitialDayKind.Ferias,
                _ => null,
            };
            if (k is { } kind) days.Add(new(long.Parse(c.EmployeeId), c.Date, kind));
        }
        Assert.Contains(days, d => d.EmployeeId == vacationer.Id && d.Kind == InitialDayKind.Ferias);
        store.SaveInitialDays(from, to, days);
        Assert.Null(store.GetScheduleHeader(2026, 12)); // nenhuma escala de dezembro no programa
        foreach (var sector in store.ListSectors())
            store.SaveArrangement(2027, 1, sector.Id, store.GetArrangement(2026, 12).Where(g => store.ListGroups(sector.Id).Any(x => x.Id == g.Key)).ToDictionary());

        var jan = GenerateValidated(store, 2027, 1);

        var informed = days.ToDictionary(d => (d.EmployeeId.ToString(), d.Date));
        foreach (var c in jan.Cells.Where(c => c.Date < new DateOnly(2027, 1, 1)))
        {
            var want = informed[(c.EmployeeId, c.Date)].Kind;
            if (want == InitialDayKind.Ferias) Assert.Equal(DayKind.Ausencia, c.Kind);
            else Assert.Equal(want == InitialDayKind.Trabalho, c.Kind == DayKind.Trabalho);
        }
    }

    [Fact]
    public void Edicao_manual_no_rascunho_salvo_e_validada()
    {
        using var store = MultiScalaStore.Open(Path.Combine(_dir, "edit.db"));
        DemoData.Seed(store, 2027, 1);
        var jan = GenerateValidated(store, 2027, 1);
        store.SaveDraft(2027, 1, jan.Cells, "Rascunho gerado", "teste");

        var sunday = new DateOnly(2027, 1, 17);
        var worker = jan.Cells.First(c => c.Date == sunday && c.Kind == DayKind.Trabalho);
        var request = new ScheduleRequestBuilder(store).Build(2027, 1, new SolveOptions(10));
        var edit = new CellAssignment(worker.EmployeeId, sunday, DayKind.Folga);
        var re = _engine.Reoptimize(request, jan.Cells, [edit]);
        Assert.Equal(ResultStatus.Solucionado, re.Status);
        Assert.True(ScheduleValidator.Validate(request with { FixedCells = [.. request.FixedCells, edit] }, re.Cells).IsValid);
        Assert.All(re.Changes, c => Assert.InRange(c.Date, sunday, sunday.AddDays(6)));
    }
}
