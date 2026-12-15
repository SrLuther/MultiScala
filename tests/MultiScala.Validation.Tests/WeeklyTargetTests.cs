using MultiScala.Scheduling;
using Xunit;
using static MultiScala.Validation.Tests.Scenario;

namespace MultiScala.Validation.Tests;

/// <summary>Alvo semanal (seção 4) para uma colaboradora isolada (Ana). Semana de 20/12/2026: retroativa na quarta 23/12; sexta 25/12 é feriado.</summary>
public class WeeklyTargetTests
{
    private static readonly DateOnly Week = D(2026, 12, 20);

    private static DateOnly Day(int offset) => Week.AddDays(offset); // 0=dom ... 6=sáb

    private static List<ScheduledCell> Cells(ScheduleRequest req, params (int Offset, DayKind Kind)[] kinds)
    {
        var map = kinds.ToDictionary(k => Day(k.Offset), k => k.Kind);
        return req.Horizon.Days().Select(d =>
        {
            var kind = map.GetValueOrDefault(d, DayKind.Trabalho);
            return new ScheduledCell("ana", d, kind, kind == DayKind.Trabalho && d.DayOfWeek != DayOfWeek.Sunday ? "t" : null);
        }).ToList();
    }

    /// <summary>Violações das regras semanais e de classificação restritas à semana de 20/12.</summary>
    private static List<Violation> WeekViolations(ScheduleRequest req, List<ScheduledCell> cells)
        => ScheduleValidator.Validate(req, cells).Violations
            .Where(v => v.Date is { } d && d >= Week && d < Week.AddDays(7)
                        && (v.RuleCode == RuleCodes.Semana5x2 || v.RuleCode == RuleCodes.FolgaRetroativa || v.RuleCode == RuleCodes.DiaFechado || v.RuleCode == RuleCodes.AusenciaNaoEFolga))
            .ToList();

    private static PolicySettings P(bool closedExtra = true, bool partialKeeps = true)
        => new(ClosedDayIsExtraRest: closedExtra, PartialWeekKeepsTwoRests: partialKeeps, BalanceRestsAcrossShifts: false, EnforceSundayTeamRotation: false);

    private static SpecialDayInput Closed(int offset) => new(Day(offset), "Feriado", HolidayMode.SemExpediente);

    [Fact]
    public void SemanaNormal_DuasFolgas_ComARetroativa()
    {
        Assert.Equal(D(2026, 12, 23), RetroactiveCalendar.RetroDate(Week, RefWeek, DayOfWeek.Saturday));
        var req = Solo();
        Assert.Empty(WeekViolations(req, Cells(req, (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
        Assert.Contains(WeekViolations(req, Cells(req, (3, DayKind.FolgaRetroativa))), v => v.RuleCode == RuleCodes.Semana5x2);
    }

    // ---- feriado sem expediente que não coincide com a retroativa ----

    [Fact]
    public void FeriadoNaoCoincideComRetroativa_PoliticaLigada_ContinuaComDuasFolgas()
    {
        var req = Solo(P(closedExtra: true), special: [Closed(5)]);
        Assert.Empty(WeekViolations(req, Cells(req, (5, DayKind.Fechado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
        Assert.Contains(WeekViolations(req, Cells(req, (5, DayKind.Fechado), (3, DayKind.FolgaRetroativa))), v => v.RuleCode == RuleCodes.Semana5x2);
    }

    [Fact]
    public void FeriadoNaoCoincideComRetroativa_PoliticaDesligada_FeriadoSubstituiUmaFolga()
    {
        var req = Solo(P(closedExtra: false), special: [Closed(5)]);
        Assert.Empty(WeekViolations(req, Cells(req, (5, DayKind.Fechado), (3, DayKind.FolgaRetroativa))));
        Assert.Contains(WeekViolations(req, Cells(req, (5, DayKind.Fechado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))), v => v.RuleCode == RuleCodes.Semana5x2);
    }

    // ---- feriado que coincide com a retroativa ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FeriadoCoincideComRetroativa_UmaFolgaEMaisNenhumaRetroativa(bool closedExtra)
    {
        var req = Solo(P(closedExtra: closedExtra), special: [Closed(3)]); // quarta 23/12 = dia da retroativa
        Assert.Empty(WeekViolations(req, Cells(req, (3, DayKind.Fechado), (1, DayKind.Folga))));

        // FolgaRetroativa em outro dia é violação
        Assert.Contains(WeekViolations(req, Cells(req, (3, DayKind.Fechado), (1, DayKind.FolgaRetroativa))), v => v.RuleCode == RuleCodes.FolgaRetroativa);

        // duas folgas é demais
        Assert.Contains(WeekViolations(req, Cells(req, (3, DayKind.Fechado), (1, DayKind.Folga), (5, DayKind.Folga))), v => v.RuleCode == RuleCodes.Semana5x2);
    }

    [Fact]
    public void DoisDiasFechados_PoliticaDesligada_ZeroFolgas_ELigada_DuasFolgas()
    {
        var special = new[] { Closed(4), Closed(5) };
        var off = Solo(P(closedExtra: false), special: special);
        Assert.Empty(WeekViolations(off, Cells(off, (4, DayKind.Fechado), (5, DayKind.Fechado))));
        // retroativa marcada quando o alvo é zero: violação
        Assert.Contains(WeekViolations(off, Cells(off, (4, DayKind.Fechado), (5, DayKind.Fechado), (3, DayKind.FolgaRetroativa))),
            v => v.RuleCode == RuleCodes.FolgaRetroativa);

        var on = Solo(P(closedExtra: true), special: special);
        Assert.Empty(WeekViolations(on, Cells(on, (4, DayKind.Fechado), (5, DayKind.Fechado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
    }

    // ---- semana parcial por férias ----

    private static AbsenceInput Vacation(int fromOffset, int toOffset)
        => new("a", "ana", Day(fromOffset), Day(toOffset), AbsenceKind.Ferias);

    [Fact]
    public void SemanaParcial_TresDiasDeFerias_PoliticaLigada_MantemDuasFolgas()
    {
        var req = Solo(P(partialKeeps: true), absences: [Vacation(4, 6)]);
        Assert.Empty(WeekViolations(req, Cells(req, (4, DayKind.Ausencia), (5, DayKind.Ausencia), (6, DayKind.Ausencia), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
    }

    [Fact]
    public void SemanaParcial_TresDiasDeFerias_PoliticaDesligada_ProporcionalArredondaParaUma()
    {
        // t=2, A=3: 2*4/7 = 1,14 -> 1 folga (a retroativa de quarta).
        var req = Solo(P(partialKeeps: false), absences: [Vacation(4, 6)]);
        Assert.Empty(WeekViolations(req, Cells(req, (4, DayKind.Ausencia), (5, DayKind.Ausencia), (6, DayKind.Ausencia), (3, DayKind.FolgaRetroativa))));
        Assert.Contains(WeekViolations(req, Cells(req, (4, DayKind.Ausencia), (5, DayKind.Ausencia), (6, DayKind.Ausencia), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))),
            v => v.RuleCode == RuleCodes.Semana5x2);
    }

    [Fact]
    public void SemanaParcial_CincoDiasDeFerias_RetroativaNaAusencia()
    {
        // Férias de segunda a sexta (a retroativa de quarta cai na ausência). Dias abertos: domingo e sábado.
        var abs = new[] { (1, DayKind.Ausencia), (2, DayKind.Ausencia), (3, DayKind.Ausencia), (4, DayKind.Ausencia), (5, DayKind.Ausencia) };

        var ligada = Solo(P(partialKeeps: true), absences: [Vacation(1, 5)]);
        Assert.Empty(WeekViolations(ligada, Cells(ligada, [.. abs, (0, DayKind.Folga), (6, DayKind.Folga)]))); // min(2, |O|=2)

        // desligada: floor((2*2*2+7)/14) = 1 folga entre domingo e sábado; sem retroativa na semana.
        var desligada = Solo(P(partialKeeps: false), absences: [Vacation(1, 5)]);
        Assert.Empty(WeekViolations(desligada, Cells(desligada, [.. abs, (6, DayKind.Folga)])));
        Assert.Contains(WeekViolations(desligada, Cells(desligada, [.. abs, (0, DayKind.Folga), (6, DayKind.Folga)])), v => v.RuleCode == RuleCodes.Semana5x2);
    }

    [Fact]
    public void SemanaComMenosDiasAbertosQueOAlvo_ExigeNoMaximoOsDiasAbertos()
    {
        // Seis dias de ausência, só o sábado aberto, política "mantém duas": min(2, 1) = 1 folga.
        var req = Solo(P(partialKeeps: true), absences: [Vacation(0, 5)]);
        var kinds = Enumerable.Range(0, 6).Select(i => (i, DayKind.Ausencia)).Append((6, DayKind.Folga)).ToArray();
        Assert.Empty(WeekViolations(req, Cells(req, kinds)));
    }

    [Fact]
    public void SemanaTotalmenteAusente_NaoExigeFolga()
    {
        var req = Solo(P(partialKeeps: false), absences: [Vacation(0, 6)]);
        var kinds = Enumerable.Range(0, 7).Select(i => (i, DayKind.Ausencia)).ToArray();
        Assert.Empty(WeekViolations(req, Cells(req, kinds)));
    }

    [Fact]
    public void SemanaQueCruzaOAno_RetroativaNaTerca29_EFolgaComplementarEmJaneiro()
    {
        // Semana de 27/12/2026 a 02/01/2027: retroativa na terça 29/12.
        var w = D(2026, 12, 27);
        var req = Solo();
        var cells = req.Horizon.Days().Select(d =>
        {
            var kind = d == D(2026, 12, 29) ? DayKind.FolgaRetroativa : d == D(2027, 1, 1) ? DayKind.Folga : DayKind.Trabalho;
            return new ScheduledCell("ana", d, kind, kind == DayKind.Trabalho && d.DayOfWeek != DayOfWeek.Sunday ? "t" : null);
        }).ToList();
        var r = ScheduleValidator.Validate(req, cells);
        Assert.DoesNotContain(r.Violations, v => v.Date is { } d && d >= w && (v.RuleCode == RuleCodes.Semana5x2 || v.RuleCode == RuleCodes.FolgaRetroativa));
    }
}
