using MultiScala.Scheduling;
using Xunit;
using static MultiScala.Validation.Tests.Scenario;

namespace MultiScala.Validation.Tests;

/// <summary>Seção 4.1: FolgaFeriado em feriado com equipe reduzida. Semana de 20/12/2026 (retroativa de Ana na quarta 23/12).</summary>
public class HolidayRestTests
{
    private static readonly DateOnly Week = D(2026, 12, 20);

    private static DateOnly Day(int offset) => Week.AddDays(offset); // 0=dom ... 6=sáb

    private static PolicySettings P(bool closedExtra = true, bool partialKeeps = true)
        => new(ClosedDayIsExtraRest: closedExtra, PartialWeekKeepsTwoRests: partialKeeps, BalanceRestsAcrossShifts: false, EnforceSundayTeamRotation: false);

    private static SpecialDayInput Reduced(int offset) => new(Day(offset), "Feriado reduzido", HolidayMode.EquipeReduzida, "solo", 1);

    private static List<ScheduledCell> Cells(ScheduleRequest req, params (int Offset, DayKind Kind)[] kinds)
    {
        var map = kinds.ToDictionary(k => Day(k.Offset), k => k.Kind);
        return req.Horizon.Days().Select(d =>
        {
            var kind = map.GetValueOrDefault(d, DayKind.Trabalho);
            return new ScheduledCell("ana", d, kind, kind == DayKind.Trabalho && d.DayOfWeek != DayOfWeek.Sunday ? "t" : null);
        }).ToList();
    }

    private static List<Violation> Weekly(ScheduleRequest req, List<ScheduledCell> cells)
        => ScheduleValidator.Validate(req, cells).Violations
            .Where(v => v.Date is { } d && d >= Week && d < Week.AddDays(7)
                        && (v.RuleCode == RuleCodes.Semana5x2 || v.RuleCode == RuleCodes.FolgaRetroativa))
            .ToList();

    // ---- política ligada, feriado reduzido na sexta 25/12, fora da retroativa ----

    [Fact]
    public void PoliticaLigada_QuemNaoTrabalhaNoFeriado_RecebeFolgaFeriado_EMantemDuasFolgas()
    {
        var req = Solo(P(closedExtra: true), special: [Reduced(5)]);
        Assert.Empty(Weekly(req, Cells(req, (5, DayKind.FolgaFeriado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
    }

    [Fact]
    public void PoliticaLigada_QuemTrabalhaNoFeriado_ContinuaComDuasFolgasNormais()
    {
        var req = Solo(P(closedExtra: true), special: [Reduced(5)]);
        Assert.Empty(Weekly(req, Cells(req, (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
    }

    [Fact]
    public void PoliticaLigada_FolgaFeriadoNaoContaEntreAsFolgasDaSemana()
    {
        var req = Solo(P(closedExtra: true), special: [Reduced(5)]);
        var v = Weekly(req, Cells(req, (5, DayKind.FolgaFeriado), (3, DayKind.FolgaRetroativa))); // só 1 folga que conta
        Assert.Contains(v, x => x.RuleCode == RuleCodes.Semana5x2 && x.Date == Week && x.Message.Contains("1 folga"));

        // folga a mais também é violação: FolgaFeriado + 3 folgas contadas
        Assert.Contains(Weekly(req, Cells(req, (5, DayKind.FolgaFeriado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga), (2, DayKind.Folga))),
            x => x.RuleCode == RuleCodes.Semana5x2);
    }

    [Fact]
    public void PoliticaLigada_FolgaComumNoFeriadoReduzido_Viola()
    {
        var req = Solo(P(closedExtra: true), special: [Reduced(5)]);
        var v = Weekly(req, Cells(req, (5, DayKind.Folga), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga)));
        Assert.Contains(v, x => x.RuleCode == RuleCodes.Semana5x2 && x.Message.Contains("folga de feriado"));
    }

    // ---- política desligada ----

    [Fact]
    public void PoliticaDesligada_NaoExisteFolgaFeriado_FolgaComumContaNormalmente()
    {
        var req = Solo(P(closedExtra: false), special: [Reduced(5)]);
        Assert.Empty(Weekly(req, Cells(req, (5, DayKind.Folga), (3, DayKind.FolgaRetroativa))));
        Assert.Contains(Weekly(req, Cells(req, (5, DayKind.FolgaFeriado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))),
            x => x.RuleCode == RuleCodes.Semana5x2 && x.Message.Contains("folga de feriado"));
    }

    // ---- feriado reduzido coincidindo com a retroativa (quarta 23/12) ----

    [Fact]
    public void FeriadoReduzidoNaRetroativa_PoliticaLigada_RetroativaContinuaERetroativa()
    {
        var req = Solo(P(closedExtra: true), special: [Reduced(3)]);
        Assert.Empty(Weekly(req, Cells(req, (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))));
        // FolgaFeriado no dia da retroativa (com alvo > 0) é inválida
        Assert.Contains(Weekly(req, Cells(req, (3, DayKind.FolgaFeriado), (1, DayKind.Folga))), x => x.RuleCode == RuleCodes.Semana5x2);
        // Folga comum no lugar da retroativa viola a retroativa
        Assert.Contains(Weekly(req, Cells(req, (3, DayKind.Folga), (1, DayKind.Folga))), x => x.RuleCode == RuleCodes.FolgaRetroativa);
    }

    [Fact]
    public void FeriadoReduzidoNaRetroativa_AlvoZero_FolgaFeriadoEPermitida()
    {
        // Ausente todos os dias menos a quarta (retroativa e feriado reduzido); sem manter duas folgas: t = 0.
        var absences = new[]
        {
            new AbsenceInput("a1", "ana", Day(0), Day(2), AbsenceKind.Ferias),
            new AbsenceInput("a2", "ana", Day(4), Day(6), AbsenceKind.Ferias),
        };
        var req = Solo(P(closedExtra: true, partialKeeps: false), absences: absences, special: [Reduced(3)]);
        var ausente = new[] { (0, DayKind.Ausencia), (1, DayKind.Ausencia), (2, DayKind.Ausencia), (4, DayKind.Ausencia), (5, DayKind.Ausencia), (6, DayKind.Ausencia) };
        Assert.Empty(Weekly(req, Cells(req, [.. ausente, (3, DayKind.FolgaFeriado)])));
        Assert.Empty(Weekly(req, Cells(req, [.. ausente, (3, DayKind.Trabalho)])));
        Assert.Contains(Weekly(req, Cells(req, [.. ausente, (3, DayKind.FolgaRetroativa)])), x => x.RuleCode == RuleCodes.FolgaRetroativa);
    }

    // ---- uso indevido ----

    [Theory]
    [InlineData(2)]  // terça, dia sem feriado
    [InlineData(0)]  // domingo
    public void FolgaFeriadoForaDeFeriadoReduzido_Viola(int offset)
    {
        var req = Solo(P(closedExtra: true), special: [Reduced(5)]);
        Assert.Contains(Weekly(req, Cells(req, (offset, DayKind.FolgaFeriado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))),
            x => x.RuleCode == RuleCodes.Semana5x2 && x.EmployeeId == "ana");
    }

    [Fact]
    public void FolgaFeriadoEmFeriadoReduzidoNoDomingo_Viola()
    {
        var req = Solo(P(closedExtra: true), special: [new SpecialDayInput(Day(0), "Domingo reduzido", HolidayMode.EquipeReduzida, "solo", 1)]);
        Assert.Contains(Weekly(req, Cells(req, (0, DayKind.FolgaFeriado), (3, DayKind.FolgaRetroativa), (1, DayKind.Folga))), x => x.RuleCode == RuleCodes.Semana5x2);
    }

    // ---- outras regras ----

    [Fact]
    public void ParNaoFolgamJuntos_FolgaFeriadoNaoContaComoFolga()
    {
        var holiday = new SpecialDayInput(D(2026, 12, 8), "Feriado", HolidayMode.EquipeReduzida, SectorId, 4);
        var req = Butcher() with { PairRules = [new PairRuleInput("p", PairRuleKind.NaoFolgamMesmoDia, "e1", "e2")], SpecialDays = [holiday] };
        var comFeriado = ValidScheduleGenerator.Generate(req).Set("e1", holiday.Date, DayKind.FolgaFeriado).Set("e2", holiday.Date, DayKind.FolgaFeriado);
        Assert.DoesNotContain(ScheduleValidator.Validate(req, comFeriado).Violations, v => v.RuleCode == RuleCodes.ParNaoFolgamJuntos && v.Date == holiday.Date);

        var comFolga = ValidScheduleGenerator.Generate(req).Set("e1", holiday.Date, DayKind.Folga).Set("e2", holiday.Date, DayKind.Folga);
        Assert.Contains(ScheduleValidator.Validate(req, comFolga).Violations, v => v.RuleCode == RuleCodes.ParNaoFolgamJuntos && v.Date == holiday.Date);
    }

    [Fact]
    public void DiasConsecutivos_FolgaFeriadoInterrompeASequencia_EJaNaoContaComoTrabalho()
    {
        var req = Solo(P(closedExtra: true) with { MaxConsecutiveWorkDays = 3 }, special: [Reduced(4)]); // quinta 24/12
        List<ScheduledCell> Build(DayKind thursday) => req.Horizon.Days().Select(d =>
        {
            DayKind k = d < Day(0) || d > Day(6) ? DayKind.Folga
                : d == Day(0) ? DayKind.Folga
                : d == Day(4) ? thursday : DayKind.Trabalho;
            return new ScheduledCell("ana", d, k, k == DayKind.Trabalho && d.DayOfWeek != DayOfWeek.Sunday ? "t" : null);
        }).ToList();

        // seg-qua (3) + FolgaFeriado + sex-sáb (2): nunca passa de 3
        Assert.DoesNotContain(ScheduleValidator.Validate(req, Build(DayKind.FolgaFeriado)).Violations, v => v.RuleCode == RuleCodes.DiasConsecutivos);
        // sem a folga: segunda a sábado são 6 seguidos
        Assert.Contains(ScheduleValidator.Validate(req, Build(DayKind.Trabalho)).Violations, v => v.RuleCode == RuleCodes.DiasConsecutivos);
    }

    [Fact]
    public void FolgaFeriado_EmDiaFechadoOuAusente_ViolaAClassificacao()
    {
        var req = Solo(P(), special: [new SpecialDayInput(Day(5), "Fechado", HolidayMode.SemExpediente)]);
        var r = ScheduleValidator.Validate(req, Cells(req, (5, DayKind.FolgaFeriado)));
        Assert.Contains(r.Violations, v => v.RuleCode == RuleCodes.DiaFechado && v.Date == Day(5));
    }
}
