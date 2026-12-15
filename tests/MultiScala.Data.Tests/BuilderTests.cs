using MultiScala.Data;
using MultiScala.Scheduling;
using Xunit;

namespace MultiScala.Data.Tests;

public class BuilderTests
{
    private static ScheduledCell Cell(long emp, DateOnly d, DayKind k, long? shift = null, CellFlags f = CellFlags.None) =>
        new(emp.ToString(), d, k, shift?.ToString(), f);

    [Fact]
    public void MontaPedidoComSetoresColaboradoresEDisposicaoDoMes()
    {
        using var db = new TestDb();
        var seed = db.SeedBasic(2027, 1);
        db.Store.SaveSpecialDay(new SpecialDayRow(0, new DateOnly(2027, 1, 1), "Confraternização", HolidayMode.SemExpediente, null, null, "nacional"));
        db.Store.SavePairRule(new PairRuleRow(0, PairRuleKind.NaoFolgamMesmoDia, seed.Emp1, seed.Emp2));
        db.Store.SaveAbsence(new AbsenceRow(0, seed.Emp1, new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 20), AbsenceKind.Ferias, null));
        db.Store.SaveAbsence(new AbsenceRow(0, seed.Emp2, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 5), AbsenceKind.Licenca, null)); // fora do horizonte
        db.Store.AddException(2027, 1, RuleCodes.DiasConsecutivos, seed.Emp1, null, null, "teste");

        var req = new ScheduleRequestBuilder(db.Store).Build(2027, 1);

        Assert.Equal(new DateOnly(2026, 12, 27), req.Horizon.Start); // 1/1/2027 é sexta
        Assert.Equal(new DateOnly(2027, 2, 6), req.Horizon.End);
        var sector = Assert.Single(req.Sectors);
        Assert.Equal(2, sector.Shifts.Count);
        Assert.Equal(seed.ShiftM.ToString(), sector.Groups.Single(g => g.Name == "Grupo A").ShiftId);
        Assert.Equal(seed.ShiftT.ToString(), sector.Groups.Single(g => g.Name == "Grupo B").ShiftId);
        Assert.Equal(2, req.Employees.Count);
        Assert.Single(req.Absences);
        Assert.Single(req.SpecialDays);
        Assert.Single(req.PairRules);
        Assert.Single(req.AuthorizedExceptions);
        Assert.Empty(req.FixedCells);
        Assert.Empty(req.Baseline);
    }

    [Fact]
    public void GrupoSemDisposicaoNoMesFicaComTurnoVazio()
    {
        using var db = new TestDb();
        db.SeedBasic(2026, 12);
        var req = new ScheduleRequestBuilder(db.Store).Build(2027, 1);
        Assert.All(req.Sectors.Single().Groups, g => Assert.Equal("", g.ShiftId));
    }

    [Fact]
    public void ColaboradorInativoNaoEntraNoPedido()
    {
        using var db = new TestDb();
        var seed = db.SeedBasic();
        var e = db.Store.GetEmployee(seed.Emp2)!;
        db.Store.SaveEmployee(e with { Active = false });
        var req = new ScheduleRequestBuilder(db.Store).Build(2026, 12);
        Assert.Single(req.Employees);
    }

    private static void SeedDecember(TestDb db, TestDb.Seed s, bool publish)
    {
        var cells = new List<ScheduledCell>();
        for (var d = new DateOnly(2026, 11, 29); d <= new DateOnly(2027, 1, 2); d = d.AddDays(1))
        {
            // Ana (equipe 1): domingos 29/11, 6/12 e 27/12 de folga; sábado 5/12 de folga; resto trabalho.
            var anaOff = d == new DateOnly(2026, 11, 29) || d == new DateOnly(2026, 12, 6) || d == new DateOnly(2026, 12, 27) || d == new DateOnly(2026, 12, 5);
            cells.Add(Cell(s.Emp1, d, anaOff ? DayKind.Folga : DayKind.Trabalho, anaOff || d.DayOfWeek == DayOfWeek.Sunday ? null : s.ShiftM));
            // Bruno (equipe 2): folga nos domingos 20/12 e 27/12.
            var brunoOff = d == new DateOnly(2026, 12, 20) || d == new DateOnly(2026, 12, 27);
            cells.Add(Cell(s.Emp2, d, brunoOff ? DayKind.Folga : DayKind.Trabalho, brunoOff || d.DayOfWeek == DayOfWeek.Sunday ? null : s.ShiftT));
        }
        db.Store.SaveDraft(2026, 12, cells, "Rascunho gerado", "teste");
        if (publish) db.Store.Publish(2026, 12);
    }

    [Fact]
    public void ContinuidadeVemDaEscalaPublicadaNaViradaDezembroJaneiro()
    {
        using var db = new TestDb();
        var s = db.SeedBasic(2027, 1);
        SeedDecember(db, s, publish: true);
        // estado inicial cadastrado deve ser ignorado quando há escala publicada
        db.Store.SaveEmployeeState(new EmployeeStateRow(s.Emp1, 99, 99, 4, 4, 5));
        db.Store.SaveSectorState(new SectorStateRow(s.Sector, s.TeamB, [s.Emp2]));

        var req = new ScheduleRequestBuilder(db.Store).Build(2027, 1);

        // Células fixas: 27/12 a 31/12 (antes do dia 1) de cada colaborador
        Assert.Equal(10, req.FixedCells.Count);
        Assert.All(req.FixedCells, c => Assert.InRange(c.Date, new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 31)));
        Assert.Contains(req.FixedCells, c => c.EmployeeId == s.Emp1.ToString() && c.Date == new DateOnly(2026, 12, 27) && c.Kind == DayKind.Folga);

        var ana = req.Continuity.Employees.Single(e => e.EmployeeId == s.Emp1.ToString());
        Assert.Equal(20, ana.ConsecutiveWorkDaysBeforeStart);        // 7/12 a 26/12
        Assert.Equal(2, ana.ConsecutiveSundaysWorkedBeforeStart);    // 13/12 e 20/12
        Assert.Equal(2, ana.RecentSundaysWorked);
        Assert.Equal(1, ana.RecentSaturdaysOff);                     // 5/12
        Assert.Equal(0, ana.ExtraSundaysOwed);

        var sector = req.Continuity.Sectors.Single();
        Assert.Equal(s.TeamA.ToString(), sector.LastSundayTeamId);   // 20/12: só a Ana (equipe 1) trabalhou
    }

    [Fact]
    public void RealizadoSubstituiOPlanejadoNaContinuidade()
    {
        using var db = new TestDb();
        var s = db.SeedBasic(2027, 1);
        SeedDecember(db, s, publish: true);
        db.Store.SetRealized(2026, 12, s.Emp1, new DateOnly(2026, 12, 26), DayKind.Folga);
        var req = new ScheduleRequestBuilder(db.Store).Build(2027, 1);
        Assert.Equal(0, req.Continuity.Employees.Single(e => e.EmployeeId == s.Emp1.ToString()).ConsecutiveWorkDaysBeforeStart);
        Assert.Equal(2, req.Continuity.Employees.Single(e => e.EmployeeId == s.Emp1.ToString()).RecentSaturdaysOff); // sábados 26/12 (realizado) e 5/12
    }

    [Fact]
    public void SemEscalaPublicadaUsaEstadoInicialCadastrado()
    {
        using var db = new TestDb();
        var s = db.SeedBasic(2027, 1);
        SeedDecember(db, s, publish: false); // rascunho NÃO conta como continuidade
        db.Store.SaveEmployeeState(new EmployeeStateRow(s.Emp1, 3, 1, 2, 1, 1));
        db.Store.SaveSectorState(new SectorStateRow(s.Sector, s.TeamB, [s.Emp2]));

        var req = new ScheduleRequestBuilder(db.Store).Build(2027, 1);

        Assert.Empty(req.FixedCells);
        var ana = req.Continuity.Employees.Single();
        Assert.Equal(new EmployeeContinuity(s.Emp1.ToString(), 3, 1, 2, 1, 1), ana);
        Assert.Equal(s.TeamB.ToString(), req.Continuity.Sectors.Single().LastSundayTeamId);
        Assert.Equal([s.Emp2.ToString()], req.Continuity.Sectors.Single().LastReducedHolidayWorkers);
        Assert.Equal(ScheduleStatus.Rascunho, db.Store.GetScheduleHeader(2026, 12)!.Status);
    }

    [Fact]
    public void RascunhoDoMesGeraBaseECelulasFixadasPeloAdministrador()
    {
        using var db = new TestDb();
        var s = db.SeedBasic(2026, 12);
        var d = new DateOnly(2026, 12, 9);
        db.Store.SaveDraft(2026, 12, [Cell(s.Emp1, d, DayKind.Folga, null, CellFlags.Fixada), Cell(s.Emp2, d, DayKind.Trabalho, s.ShiftT)], "Rascunho gerado", "teste");
        var req = new ScheduleRequestBuilder(db.Store).Build(2026, 12);
        Assert.Single(req.FixedCells);
        Assert.Equal(s.Emp1.ToString(), req.FixedCells[0].EmployeeId);
        Assert.Equal(2, req.Baseline.Count);
    }

    [Fact]
    public void DiasPrePlanejadosDoMesSeguinteEntramNaBase()
    {
        using var db = new TestDb();
        var s = db.SeedBasic(2026, 12);
        // janeiro/2027 já tem rascunho com 27/12..31/12 pré-planejados
        db.Store.SaveDraft(2027, 1, [Cell(s.Emp1, new DateOnly(2026, 12, 30), DayKind.Folga, null)], "Rascunho gerado", "teste");
        var req = new ScheduleRequestBuilder(db.Store).Build(2026, 12);
        Assert.Contains(req.Baseline, c => c.Date == new DateOnly(2026, 12, 30) && c.Kind == DayKind.Folga);
    }

    [Fact]
    public void PedidoDeRodizioUsaTurnosDoMesAnterior()
    {
        using var db = new TestDb();
        var s = db.SeedBasic(2026, 12); // dezembro: A=Manhã, B=Tarde
        var r = new ScheduleRequestBuilder(db.Store).BuildRotationRequest(s.Sector, 2027, 1);
        Assert.Equal(s.ShiftM.ToString(), r.Sector.Groups.Single(g => g.Name == "Grupo A").ShiftId);
        Assert.Equal(AlternationMode.Fixa, r.Mode);
        Assert.Equal(2, r.Employees.Count);
    }
}
