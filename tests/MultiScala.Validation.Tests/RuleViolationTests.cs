using MultiScala.Scheduling;
using Xunit;
using static MultiScala.Validation.Tests.Scenario;

namespace MultiScala.Validation.Tests;

/// <summary>Uma escala inválida por regra, partindo da escala válida de dezembro/2026. Semanas (domingos): 29/11 (equipe A), 06/12 (B), 13/12 (A), 20/12 (B), 27/12 (A).</summary>
public class RuleViolationTests
{
    private static readonly ScheduleRequest Req = Butcher();

    private static List<ScheduledCell> Base() => ValidScheduleGenerator.Generate(Req);

    private static ValidationReport Run(ScheduleRequest request, IEnumerable<ScheduledCell> cells)
        => ScheduleValidator.Validate(request, cells.ToList());

    private static void AssertHas(ValidationReport r, string code)
    {
        Assert.False(r.IsValid, "a escala deveria ser inválida");
        Assert.True(r.Has(code), $"esperava {code}; obtido: {r.Describe()}");
    }

    // ---------- estrutura ----------

    [Fact]
    public void Estrutura_CelulaFaltando()
    {
        var cells = Base().Where(c => !(c.EmployeeId == "e1" && c.Date == D(2026, 12, 8))).ToList();
        var r = Run(Req, cells);
        AssertHas(r, RuleCodes.Semana5x2);
        Assert.Contains(r.Violations, v => v.EmployeeId == "e1" && v.Date == D(2026, 12, 8) && v.Message.Contains("Falta") && v.Message.Contains("Ana"));
    }

    [Fact]
    public void Estrutura_CelulaDuplicada_ForaDoHorizonte_EColaboradorInexistente()
    {
        var cells = Base();
        cells.Add(new ScheduledCell("e1", D(2026, 12, 8), DayKind.Folga, null));
        cells.Add(new ScheduledCell("e1", D(2027, 1, 20), DayKind.Trabalho, Abertura));
        cells.Add(new ScheduledCell("fantasma", D(2026, 12, 8), DayKind.Trabalho, Abertura));
        var r = Run(Req, cells);
        Assert.False(r.IsValid);
        Assert.Equal(3, r.Of(RuleCodes.Semana5x2).Count(v => v.Message.Contains("mais de uma") || v.Message.Contains("fora do período") || v.Message.Contains("não existe")));
    }

    // ---------- nível 1 ----------

    [Fact]
    public void AusenciaNaoEFolga_AusenciaMarcadaComoTrabalho()
    {
        var absence = new AbsenceInput("a1", "e1", D(2026, 12, 8), D(2026, 12, 8), AbsenceKind.Licenca);
        AssertHas(Run(Req with { Absences = [absence] }, Base()), RuleCodes.AusenciaNaoEFolga);
    }

    [Fact]
    public void AusenciaNaoEFolga_AusenciaMarcadaSemAusenciaCadastrada()
        => AssertHas(Run(Req, Base().Set("e1", D(2026, 12, 8), DayKind.Ausencia, null)), RuleCodes.AusenciaNaoEFolga);

    [Fact]
    public void DiaFechado_TrabalhoEmDiaSemExpediente()
    {
        var closed = new SpecialDayInput(D(2026, 12, 8), "Dia fechado", HolidayMode.SemExpediente);
        AssertHas(Run(Req with { SpecialDays = [closed] }, Base()), RuleCodes.DiaFechado);
    }

    [Fact]
    public void DiaFechado_FechadoEmDiaAberto()
        => AssertHas(Run(Req, Base().Set("e1", D(2026, 12, 8), DayKind.Fechado, null)), RuleCodes.DiaFechado);

    [Fact]
    public void Semana5x2_FolgaAMais()
    {
        var r = Run(Req, Base().Set("e1", D(2026, 12, 8), DayKind.Folga));
        AssertHas(r, RuleCodes.Semana5x2);
        var v = r.Of(RuleCodes.Semana5x2).Single(x => x.EmployeeId == "e1");
        Assert.Equal(D(2026, 12, 6), v.Date); // data = domingo da semana
        Assert.Contains("Ana", v.Message);
    }

    [Fact]
    public void Semana5x2_FolgaAMenos()
        => AssertHas(Run(Req, Base().Set("e2", D(2026, 12, 6), DayKind.Folga).Set("e2", D(2026, 12, 7), DayKind.Trabalho).Set("e2", D(2026, 12, 9), DayKind.Trabalho)), RuleCodes.Semana5x2);

    [Fact]
    public void FolgaRetroativa_MarcadaComoFolgaComum()
    {
        // e1 tem retroativa na sexta 11/12 (semana de 06/12)
        Assert.Equal(D(2026, 12, 11), Retro("e1", D(2026, 12, 6)));
        var r = Run(Req, Base().Set("e1", D(2026, 12, 11), DayKind.Folga, null));
        AssertHas(r, RuleCodes.FolgaRetroativa);
        Assert.False(r.Has(RuleCodes.Semana5x2));
    }

    [Fact]
    public void FolgaRetroativa_EmDiaErrado()
    {
        var r = Run(Req, Base().Set("e1", D(2026, 12, 8), DayKind.FolgaRetroativa, null).Set("e1", D(2026, 12, 11), DayKind.Trabalho));
        AssertHas(r, RuleCodes.FolgaRetroativa);
        Assert.Equal(2, r.Of(RuleCodes.FolgaRetroativa).Count());
        Assert.False(r.Has(RuleCodes.Semana5x2));
    }

    [Fact]
    public void FolgaRetroativa_TrabalhoNaRetroativa()
        => AssertHas(Run(Req, Base().Set("e1", D(2026, 12, 11), DayKind.Trabalho).Set("e1", D(2026, 12, 8), DayKind.Folga)), RuleCodes.FolgaRetroativa);

    [Fact]
    public void DomingoQuantidade_AMais()
    {
        var r = Run(Req, Base().Set("e4", D(2026, 12, 13), DayKind.Trabalho, null)); // equipe A trabalha, e4 é de fora
        AssertHas(r, RuleCodes.DomingoQuantidade);
        Assert.Contains("exige 3", r.Of(RuleCodes.DomingoQuantidade).First().Message);
    }

    [Fact]
    public void DomingoQuantidade_AMenos()
        => AssertHas(Run(Req, Base().Set("e1", D(2026, 12, 13), DayKind.Folga)), RuleCodes.DomingoQuantidade);

    [Fact]
    public void DomingoQuantidade_Precedencia_OverrideSobreEquipeReduzidaSobrePadrao()
    {
        var sunday = D(2026, 12, 13);
        var reduced = new SpecialDayInput(sunday, "Feriado", HolidayMode.EquipeReduzida, SectorId, 2);
        var ov = new StaffingOverride(SectorId, sunday, 3);

        // equipe reduzida exige 2, a escala tem 3
        var r1 = Run(Req with { SpecialDays = [reduced] }, Base());
        Assert.Contains(r1.Of(RuleCodes.DomingoQuantidade), v => v.Date == sunday && v.Message.Contains("exige 2"));

        // override 3 vence a equipe reduzida: quantidade ok
        var r2 = Run(Req with { SpecialDays = [reduced], StaffingOverrides = [ov] }, Base());
        Assert.False(r2.Has(RuleCodes.DomingoQuantidade));

        // override 4 vence o padrão (3)
        var r3 = Run(Req with { StaffingOverrides = [ov with { ExactHeadcount = 4 }] }, Base());
        Assert.Contains(r3.Of(RuleCodes.DomingoQuantidade), v => v.Date == sunday && v.Message.Contains("exige 4"));
    }

    [Fact]
    public void DomingoQuantidade_DomingoFechadoExigeZero()
    {
        var closed = new SpecialDayInput(D(2026, 12, 13), "Fechado", HolidayMode.SemExpediente);
        var r = Run(Req with { SpecialDays = [closed] }, Base());
        AssertHas(r, RuleCodes.DomingoQuantidade);
        AssertHas(r, RuleCodes.DiaFechado);
    }

    [Fact]
    public void CoberturaSetor_SetorVazioEmDiaAberto()
    {
        var cells = Base();
        foreach (var id in Ids) cells = cells.Set(id, D(2026, 12, 9), DayKind.Folga);
        AssertHas(Run(Req, cells), RuleCodes.CoberturaSetor);
    }

    [Fact]
    public void TurnoDoGrupo_TurnoErrado_ETurnoNoDomingo()
    {
        var r = Run(Req, Base().Set("e1", D(2026, 12, 8), DayKind.Trabalho, Fechamento));
        AssertHas(r, RuleCodes.TurnoDoGrupo);
        Assert.Equal([RuleCodes.TurnoDoGrupo], r.Violations.Select(v => v.RuleCode).Distinct());

        var r2 = Run(Req, Base().Set("e1", D(2026, 12, 13), DayKind.Trabalho, Abertura));
        AssertHas(r2, RuleCodes.TurnoDoGrupo);
    }

    // ---------- nível 2 ----------

    [Fact]
    public void CoberturaTurno_TurnoAbaixoDoMinimo()
    {
        // 09/12: e2 (Abertura) já tem retroativa; e1 folgando também deixa 1 pessoa na Abertura
        var r = Run(Req, Base().Set("e1", D(2026, 12, 9), DayKind.Folga));
        AssertHas(r, RuleCodes.CoberturaTurno);
        Assert.Contains(r.Of(RuleCodes.CoberturaTurno), v => v.Date == D(2026, 12, 9) && v.Message.Contains("Abertura"));
    }

    [Fact]
    public void CoberturaTurno_NaoSeAplicaEmEquipeReduzidaNemAjuste()
    {
        var cells = Base().Set("e1", D(2026, 12, 9), DayKind.Folga);
        var reduced = new SpecialDayInput(D(2026, 12, 9), "Feriado", HolidayMode.EquipeReduzida, SectorId, 4);
        Assert.False(Run(Req with { SpecialDays = [reduced] }, cells).Has(RuleCodes.CoberturaTurno));
        var ov = new StaffingOverride(SectorId, D(2026, 12, 9), 4);
        Assert.False(Run(Req with { StaffingOverrides = [ov] }, cells).Has(RuleCodes.CoberturaTurno));
    }

    [Fact]
    public void FeriadoEquipeReduzida_QuantidadeDiferente()
    {
        var reduced = new SpecialDayInput(D(2026, 12, 9), "Feriado local", HolidayMode.EquipeReduzida, SectorId, 3);
        var r = Run(Req with { SpecialDays = [reduced] }, Base()); // 5 trabalham
        AssertHas(r, RuleCodes.FeriadoEquipeReduzida);
        Assert.Contains("exatamente 3", r.Of(RuleCodes.FeriadoEquipeReduzida).Single().Message);
    }

    [Fact]
    public void AjusteSimulado_QuantidadeDiferente_ESobrepoeEquipeReduzida()
    {
        var ov = new StaffingOverride(SectorId, D(2026, 12, 9), 6);
        AssertHas(Run(Req with { StaffingOverrides = [ov] }, Base()), RuleCodes.AjusteSimulado);

        var reduced = new SpecialDayInput(D(2026, 12, 9), "Feriado", HolidayMode.EquipeReduzida, SectorId, 3);
        var r = Run(Req with { StaffingOverrides = [ov with { ExactHeadcount = 4 }], SpecialDays = [reduced] }, Base());
        Assert.False(r.Has(RuleCodes.AjusteSimulado));
        Assert.False(r.Has(RuleCodes.FeriadoEquipeReduzida)); // o ajuste simulado tem precedência
    }

    [Fact]
    public void EquilibrioTurnos_FolgasConcentradasNumTurno()
    {
        // Cobertura mínima 1 para isolar o equilíbrio: 09/12 tem a retroativa de e2 (Abertura); e1 também folga.
        var req = Req with { Sectors = [Sector(minCoverage: 1)] };
        // Na base, 09/12 tem uma folga por turno (e2 e uma pessoa do Fechamento). Tira a do Fechamento e coloca e1: ambas as folgas ficam na Abertura.
        var cells = Base();
        foreach (var id in FechamentoIds)
            if (cells.KindAt(id, D(2026, 12, 9)) == DayKind.Folga) cells = cells.Set(id, D(2026, 12, 9), DayKind.Trabalho);
        cells = cells.Set("e1", D(2026, 12, 9), DayKind.Folga);
        var r = Run(req, cells);
        AssertHas(r, RuleCodes.EquilibrioTurnos);
        Assert.False(r.Has(RuleCodes.CoberturaTurno));

        // Com a política desligada a regra não é avaliada.
        var off = Run(req with { Policies = Policies() with { BalanceRestsAcrossShifts = false } }, cells);
        Assert.False(off.Has(RuleCodes.EquilibrioTurnos));
    }

    [Fact]
    public void EquilibrioTurnos_EscalaBaseComFolgasBalanceadasNaoViola()
        => Assert.False(Run(Req, Base()).Has(RuleCodes.EquilibrioTurnos));

    [Fact]
    public void DiasConsecutivos_LimiteBaixo()
        => AssertHas(Run(Req with { Policies = Policies() with { MaxConsecutiveWorkDays = 3 } }, Base()), RuleCodes.DiasConsecutivos);

    [Fact]
    public void DiasConsecutivos_ContaContinuidadeAntesDoHorizonte()
    {
        var cont = new ContinuityState([], [new EmployeeContinuity("e1", ConsecutiveWorkDaysBeforeStart: 10)]);
        var r = Run(Req with { Continuity = cont }, Base()); // e1 trabalha o domingo 29/11 -> 11 dias
        AssertHas(r, RuleCodes.DiasConsecutivos);
        Assert.Contains(r.Of(RuleCodes.DiasConsecutivos), v => v.EmployeeId == "e1" && v.Date == D(2026, 11, 29));
    }

    [Fact]
    public void DomingosSeguidos_DoisSeguidos()
        => AssertHas(Run(Req, Base().Set("e1", D(2026, 12, 6), DayKind.Trabalho, null)), RuleCodes.DomingosSeguidos);

    [Fact]
    public void DomingosSeguidos_ContaContinuidade()
    {
        var cont = new ContinuityState([], [new EmployeeContinuity("e1", ConsecutiveSundaysWorkedBeforeStart: 1)]);
        var r = Run(Req with { Continuity = cont }, Base());
        AssertHas(r, RuleCodes.DomingosSeguidos);
        Assert.Contains(r.Of(RuleCodes.DomingosSeguidos), v => v.EmployeeId == "e1" && v.Date == D(2026, 11, 29));
    }

    [Fact]
    public void ParNaoFolgamJuntos()
    {
        var req = Req with { PairRules = [new PairRuleInput("p", PairRuleKind.NaoFolgamMesmoDia, "e4", "e5")] };
        var r = Run(req, Base()); // e4 e e5 folgam juntos nos domingos da equipe A
        AssertHas(r, RuleCodes.ParNaoFolgamJuntos);
        Assert.Contains(r.Of(RuleCodes.ParNaoFolgamJuntos), v => v.Date == D(2026, 11, 29));
    }

    [Fact]
    public void ParTurnosDiferentes()
    {
        var req = Req with { PairRules = [new PairRuleInput("p", PairRuleKind.NaoTrabalhamMesmoTurno, "e1", "e2")] };
        AssertHas(Run(req, Base()), RuleCodes.ParTurnosDiferentes);
    }

    [Fact]
    public void ParTrabalhamJuntas_DiasDiferentes_ETurnosDiferentes()
    {
        var req = Req with { PairRules = [new PairRuleInput("p", PairRuleKind.TrabalhamJuntas, "e1", "e4")] };
        var r = Run(req, Base());
        AssertHas(r, RuleCodes.ParTrabalhamJuntas);
        Assert.Contains(r.Of(RuleCodes.ParTrabalhamJuntas), v => v.Message.Contains("trabalha e"));
        // e1 e e4 trabalham ambos em 08/12, em turnos diferentes.
        Assert.Contains(r.Of(RuleCodes.ParTrabalhamJuntas), v => v.Date == D(2026, 12, 8) && v.Message.Contains("turnos diferentes"));
    }

    [Fact]
    public void FeriasSimultaneas_AcimaDoLimite()
    {
        var req = Req with
        {
            Sectors = [Sector(maxVacations: 1)],
            Absences = [new AbsenceInput("a1", "e1", D(2026, 12, 8), D(2026, 12, 9), AbsenceKind.Ferias),
                        new AbsenceInput("a2", "e4", D(2026, 12, 9), D(2026, 12, 10), AbsenceKind.Ferias),
                        new AbsenceInput("a3", "e2", D(2026, 12, 8), D(2026, 12, 8), AbsenceKind.Licenca)] // licença não é férias
        };
        var r = Run(req, Base());
        AssertHas(r, RuleCodes.FeriasSimultaneas);
        Assert.Equal(D(2026, 12, 9), r.Of(RuleCodes.FeriasSimultaneas).Single().Date); // só 09/12 tem duas pessoas de férias
    }

    [Fact]
    public void AlteracaoAdmin_CelulaFixadaNaoRespeitada()
    {
        var fixedWork = new CellAssignment("e1", D(2026, 12, 11), DayKind.Trabalho); // na escala é a retroativa
        AssertHas(Run(Req with { FixedCells = [fixedWork] }, Base()), RuleCodes.AlteracaoAdmin);

        var fixedRest = new CellAssignment("e1", D(2026, 12, 8), DayKind.Folga); // na escala é trabalho
        AssertHas(Run(Req with { FixedCells = [fixedRest] }, Base()), RuleCodes.AlteracaoAdmin);
    }

    [Fact]
    public void AlteracaoAdmin_FolgaFixadaAceitaFolgaOuRetroativa()
    {
        var fixedRest = new CellAssignment("e1", D(2026, 12, 11), DayKind.Folga); // na escala é FolgaRetroativa
        var r = Run(Req with { FixedCells = [fixedRest] }, Base());
        Assert.True(r.IsValid, r.Describe());
    }

    [Fact]
    public void Mensagens_CitamPessoaEData()
    {
        var r = Run(Req, Base().Set("e1", D(2026, 12, 8), DayKind.Folga));
        var v = r.Violations.First(x => x.RuleCode == RuleCodes.Semana5x2);
        Assert.Contains("Ana", v.Message);
        Assert.Contains("06/12/2026", v.Message);
        Assert.Equal(SectorId, v.SectorId);
    }
}
