using MultiScala.Scheduling;
using Xunit;

namespace MultiScala.Validation.Tests;

public class ValidScheduleTests
{
    [Fact]
    public void Dezembro2026_CruzaOAno_EscalaCompletaEValida()
    {
        var request = Scenario.Butcher(2026, 12);
        Assert.Equal(new DateOnly(2026, 11, 29), request.Horizon.Start);
        Assert.Equal(new DateOnly(2027, 1, 2), request.Horizon.End);

        var cells = ValidScheduleGenerator.Generate(request);
        Assert.Equal(6 * 35, cells.Count);
        Assert.Contains(cells, c => c.Date == new DateOnly(2027, 1, 1));

        var report = ScheduleValidator.Validate(request, cells);
        Assert.True(report.IsValid, report.Describe());
        Assert.Empty(report.Violations);
    }

    [Fact]
    public void Dezembro2026_ConfereOPadraoDeCadaSemana()
    {
        // Confere à mão o gerador: 5 semanas, cada pessoa com exatamente 2 folgas por semana.
        var request = Scenario.Butcher(2026, 12);
        var cells = ValidScheduleGenerator.Generate(request);
        foreach (var e in Scenario.Ids)
            foreach (var w in request.Horizon.WeekStarts())
                Assert.Equal(2, cells.Count(c => c.EmployeeId == e && c.Date >= w && c.Date < w.AddDays(7)
                                                 && c.Kind is DayKind.Folga or DayKind.FolgaRetroativa));
        // Domingos: 3 trabalhando, alternando A e B.
        var sundays = request.Horizon.Days().Where(d => d.DayOfWeek == DayOfWeek.Sunday).ToList();
        foreach (var s in sundays) Assert.Equal(3, cells.Count(c => c.Date == s && c.Kind == DayKind.Trabalho));
        Assert.Equal(Scenario.TeamA, Scenario.Employees().First(e => e.Id == cells.First(c => c.Date == sundays[0] && c.Kind == DayKind.Trabalho).EmployeeId).SundayTeamId);
    }

    [Fact]
    public void VinteEDoisMeses_DeJunho2026_SaoValidos_IncluindoDeltasNegativosDaRetroativa()
    {
        for (var i = 0; i < 22; i++)
        {
            var first = new DateOnly(2026, 6, 1).AddMonths(i);
            var request = Scenario.Butcher(first.Year, first.Month);
            var report = ScheduleValidator.Validate(request, ValidScheduleGenerator.Generate(request));
            Assert.True(report.IsValid, $"{first:MM/yyyy}: {report.Describe()}");
        }
    }

    [Fact]
    public void DomingoFechado_NaoAvancaORodizio()
    {
        var closed = new SpecialDayInput(new DateOnly(2026, 12, 13), "Dia fechado", HolidayMode.SemExpediente);
        var request = Scenario.Butcher() with { SpecialDays = [closed] };

        var ok = ScheduleValidator.Validate(request, ValidScheduleGenerator.Generate(request));
        Assert.True(ok.IsValid, ok.Describe());

        // Gerador errado: conta o domingo fechado como se tivesse sido da equipe A e adianta o rodízio.
        var wrong = ScheduleValidator.Validate(request, ValidScheduleGenerator.Generate(request, closedSundaysAdvanceRotation: true));
        Assert.False(wrong.IsValid);
        Assert.True(wrong.Has(RuleCodes.RodizioDominical), wrong.Describe());
    }

    [Fact]
    public void ParNaoTrabalhamMesmoTurno_AberturaFechamento_EValido()
    {
        var request = Scenario.Butcher() with { PairRules = [new PairRuleInput("p1", PairRuleKind.NaoTrabalhamMesmoTurno, "e1", "e4")] };
        var report = ScheduleValidator.Validate(request, ValidScheduleGenerator.Generate(request));
        Assert.True(report.IsValid, report.Describe());
    }
}
