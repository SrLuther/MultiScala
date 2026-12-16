using MultiScala.Scheduling;
using Xunit;
using static MultiScala.Engine.Tests.Check;

namespace MultiScala.Engine.Tests;

public sealed class EngineScenarioTests
{
    private static IReadOnlyList<GroupInput> Rotate(IReadOnlyList<GroupInput> groups, string sectorId)
    {
        var shifts = groups.Select(g => g.ShiftId).Distinct().ToList();
        return groups.Select(g => g with { ShiftId = shifts[(shifts.IndexOf(g.ShiftId) + 1) % shifts.Count] }).ToList();
    }

    // Seção 9.2 — açougue sintético por 3 meses seguidos.
    [Fact]
    public void Acougue_tres_meses_seguidos_com_continuidade_e_alternancia()
    {
        var request = Scenario.Acougue(2027, 1).Request();
        var result = GenerateValid(request);
        for (var i = 0; i < 2; i++)
        {
            var next = NextMonth(request, result, Rotate);
            var nextResult = GenerateValid(next);
            // Alternância mensal: quem era abertura passa a fechamento.
            var a1Shift = nextResult.Cells.First(c => c.EmployeeId == "A1" && c.Kind == DayKind.Trabalho && c.ShiftId is not null && next.Horizon.InMonth(c.Date)).ShiftId;
            Assert.Equal(next.Sectors[0].Groups.Single(g => g.Id == "G1").ShiftId, a1Shift);
            // A semana dividida no início é a mesma escala publicada do mês anterior.
            foreach (var f in next.FixedCells)
                Assert.Equal(f.Kind == DayKind.Trabalho, Cell(nextResult, f.EmployeeId, f.Date).Kind == DayKind.Trabalho);
            request = next; result = nextResult;
        }
    }

    [Fact]
    public void Rodizio_dominical_alterna_equipes_inteiras()
    {
        var s = Scenario.Acougue(2027, 1);
        s.SectorContinuity.Add(new("ACO", "EB", []));
        var r = GenerateValid(s.Request());
        var sundays = r.Cells.Where(c => c.Date.DayOfWeek == DayOfWeek.Sunday && c.Kind == DayKind.Trabalho).GroupBy(c => c.Date).OrderBy(g => g.Key).ToList();
        var expected = "EA";
        foreach (var g in sundays)
        {
            Assert.Equal(3, g.Count());
            Assert.All(g, c => Assert.Equal(expected, s.Employees.Single(e => e.Id == c.EmployeeId).SundayTeamId));
            expected = expected == "EA" ? "EB" : "EA";
        }
    }

    // Seção 9.3 — equipes ímpares/desiguais, mais de duas equipes, três turnos, grupo único.
    [Theory]
    [InlineData(new[] { 4, 3 }, new[] { 2, 1 }, 3, 2)]      // equipes ímpares e desiguais (7 pessoas, 3 por domingo)
    [InlineData(new[] { 4, 5 }, new[] { 2, 2 }, 3, 3)]      // três equipes dominicais
    [InlineData(new[] { 3, 4, 3 }, new[] { 1, 2, 1 }, 2, 3)] // três turnos com coberturas diferentes
    [InlineData(new[] { 5 }, new[] { 2 }, 2, 2)]            // grupo único (sem alternância)
    public void Setores_variados_geram_escala_valida(int[] perShift, int[] cover, int sunday, int teams)
    {
        var s = Scenario.Generic("S", perShift, cover, sunday, teams);
        GenerateValid(s.Request());
    }

    [Fact]
    public void Varios_setores_na_mesma_escala()
    {
        var s = Scenario.Acougue();
        Scenario.AddGeneric(s, "FRI", [3, 3], [1, 1], 2, 2);
        Scenario.AddGeneric(s, "PAD", [4, 3], [2, 1], 3, 2);
        GenerateValid(s.Request());
    }

    [Fact]
    public void Alternancia_rotativa_inviavel_avisa_e_propoe_alternativa()
    {
        // Turno 1 exige 3; grupo 2 tem só 2 pessoas: girar os grupos deixa o turno 1 descoberto.
        var s = Scenario.Generic("S", [4, 2], [2, 1], 2, 0);
        var sector = s.Sectors[0] with { Shifts = [new("ST0", "Turno 1", 3), new("ST1", "Turno 2", 1)] };
        var suggestion = Motor.SuggestGroupShifts(new GroupRotationRequest(2027, 1, sector, AlternationMode.Rotativa, [], s.Employees, s.Absences, s.SpecialDays));
        Assert.False(suggestion.Viable);
        Assert.NotEmpty(suggestion.Warnings);
        Assert.NotEmpty(suggestion.Alternatives);
        var fixa = Motor.SuggestGroupShifts(new GroupRotationRequest(2027, 1, sector, AlternationMode.Fixa, [], s.Employees, s.Absences, s.SpecialDays));
        Assert.Equal(sector.Groups, fixa.Groups);
    }

    // Seção 9.4 / 6.2 — o administrador tira alguém do domingo.
    [Fact]
    public void Edicao_manual_do_domingo_muda_o_minimo_sem_cascata()
    {
        var s = Scenario.Acougue(2027, 1);
        var request = s.Request();
        var original = GenerateValid(request);
        var sunday = new DateOnly(2027, 1, 10);
        var worker = original.Cells.First(c => c.Date == sunday && c.Kind == DayKind.Trabalho).EmployeeId;
        var edit = new CellAssignment(worker, sunday, DayKind.Folga);
        var re = Motor.Reoptimize(request, original.Cells, [edit]);
        var after = request with { FixedCells = [.. request.FixedCells, edit] };
        AssertValid(after, re);
        Assert.Equal(DayKind.Folga, Cell(re, worker, sunday).Kind);
        Assert.True(Cell(re, worker, sunday).Flags.HasFlag(CellFlags.Fixada));
        // A retroativa da pessoa continua no mesmo lugar.
        var week = Enumerable.Range(0, 7).Select(i => sunday.AddDays(i)).ToList();
        foreach (var d in week)
            if (Cell(original, worker, d).Kind == DayKind.FolgaRetroativa) Assert.Equal(DayKind.FolgaRetroativa, Cell(re, worker, d).Kind);
        // Sem cascata: todas as mudanças ficam na mesma semana e são poucas.
        Assert.All(re.Changes, c => Assert.Contains(c.Date, week));
        Assert.InRange(re.Changes.Count, 2, 8);
    }

    // Seção 9.5 — domingo acima do limite.
    [Fact]
    public void Edicao_que_poe_domingo_acima_do_limite_e_rejeitada()
    {
        var s = Scenario.Acougue(2027, 1);
        var request = s.Request();
        var original = GenerateValid(request);
        var sunday = new DateOnly(2027, 1, 10);
        var resting = original.Cells.First(c => c.Date == sunday && c.Kind == DayKind.Folga).EmployeeId;
        var workers = original.Cells.Where(c => c.Date == sunday && c.Kind == DayKind.Trabalho).Select(c => new CellAssignment(c.EmployeeId, sunday, DayKind.Trabalho));
        var re = Motor.Reoptimize(request, original.Cells, [.. workers, new CellAssignment(resting, sunday, DayKind.Trabalho)]);
        Assert.Equal(ResultStatus.Inviavel, re.Status);
        Assert.Contains(re.Diagnostics, d => d.RuleCode == RuleCodes.DomingoQuantidade && d.Severity == DiagnosticSeverity.Erro);
        Assert.Empty(re.Cells);
    }

    [Fact]
    public void Motor_nunca_gera_domingo_fora_da_quantidade()
    {
        var s = Scenario.Generic("S", [5, 5], [2, 2], 4, 0);
        var r = GenerateValid(s.Request());
        foreach (var g in r.Cells.Where(c => c.Date.DayOfWeek == DayOfWeek.Sunday).GroupBy(c => c.Date))
            Assert.Equal(4, g.Count(c => c.Kind == DayKind.Trabalho));
    }

    // Seção 9.6 — férias.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Semana_parcial_de_ferias(bool keepTwo)
    {
        var s = Scenario.Acougue(2027, 1);
        s.Policies = s.Policies with { PartialWeekKeepsTwoRests = keepTwo };
        s.Sectors[0] = s.Sectors[0] with { Shifts = [new("ABE", "Abertura", 1), new("FEC", "Fechamento", 1)] };
        // Férias de quarta 13/01 até sábado 23/01 (termina no fim de semana).
        s.Absences.Add(new AbsenceInput("F1", "A4", new(2027, 1, 13), new(2027, 1, 23), AbsenceKind.Ferias));
        var r = GenerateValid(s.Request());
        Assert.All(r.Cells.Where(c => c.EmployeeId == "A4" && c.Date >= new DateOnly(2027, 1, 13) && c.Date <= new DateOnly(2027, 1, 23)),
            c => Assert.Equal(DayKind.Ausencia, c.Kind));
        var firstWeekRests = r.Cells.Count(c => c.EmployeeId == "A4" && c.Date >= new DateOnly(2027, 1, 10) && c.Date <= new DateOnly(2027, 1, 12) && c.Kind is DayKind.Folga or DayKind.FolgaRetroativa);
        Assert.Equal(keepTwo ? 2 : 1, firstWeekRests);
    }

    [Fact]
    public void Excecao_formal_de_domingo_com_ausencia_completa_com_outra_equipe()
    {
        var s = Scenario.Acougue(2027, 1);
        s.Policies = s.Policies with { MaxConsecutiveSundays = 3 };
        s.Sectors[0] = s.Sectors[0] with { Shifts = [new("ABE", "Abertura", 1), new("FEC", "Fechamento", 1)] };
        // A1 (equipe A) de férias por três semanas: domingos da equipe A ficam com 2 de 3.
        s.Absences.Add(new AbsenceInput("F1", "A1", new(2027, 1, 3), new(2027, 1, 23), AbsenceKind.Ferias));
        var request = s.Request();
        Assert.Contains(Motor.PreCheck(request), d => d.RuleCode == RuleCodes.ExcecaoFormalDomingo);
        var r = GenerateValid(request);
        var extras = r.Cells.Where(c => c.Flags.HasFlag(CellFlags.DomingoExtraCobertura)).ToList();
        Assert.NotEmpty(extras);
        Assert.All(extras, c => Assert.NotEqual("EA", s.Employees.Single(e => e.Id == c.EmployeeId).SundayTeamId));
    }

    [Fact]
    public void Varias_ausencias_simultaneas_sem_gente_suficiente_avisam_antes()
    {
        var s = Scenario.Acougue(2027, 1);
        foreach (var id in new[] { "A1", "A2", "A3", "A4" })
            s.Absences.Add(new AbsenceInput("F" + id, id, new(2027, 1, 9), new(2027, 1, 11), AbsenceKind.Ferias));
        var r = Motor.Generate(s.Request());
        Assert.Equal(ResultStatus.Inviavel, r.Status);
        Assert.Equal("PreCheck", r.Statistics.SolverStatus);
        Assert.Contains(r.Diagnostics, d => d.RuleCode == RuleCodes.DomingoQuantidade && d.Date == new DateOnly(2027, 1, 10));
    }

    // Seção 9.7 — feriados.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Feriado_sem_expediente(bool extraRest)
    {
        var s = Scenario.Acougue(2027, 1);
        s.Policies = s.Policies with { ClosedDayIsExtraRest = extraRest };
        s.SpecialDays.Add(new SpecialDayInput(new(2027, 1, 1), "Confraternização Universal", HolidayMode.SemExpediente));
        if (!extraRest)
        {
            // Política desligada: na semana do feriado cada pessoa só tem a retroativa, então todas teriam de
            // trabalhar no domingo 27/12, que admite exatamente 3. Configuração incompatível, detectada antes.
            var bad = Motor.Generate(s.Request());
            Assert.Equal(ResultStatus.Inviavel, bad.Status);
            Assert.Equal("PreCheck", bad.Statistics.SolverStatus);
            Assert.Contains(bad.Diagnostics, d => d.Date == new DateOnly(2026, 12, 27) && d.ConfigTarget == "politicas");
            Assert.All(bad.WeeklyTargets.Where(t => t.WeekStart == new DateOnly(2026, 12, 27)), t => Assert.Equal(1, t.RestsRequired));
            return;
        }
        var r = GenerateValid(s.Request());
        Assert.All(r.Cells.Where(c => c.Date == new DateOnly(2027, 1, 1)), c => Assert.Equal(DayKind.Fechado, c.Kind));
        // Semana 27/12–02/01: com descanso extra, quem não tem retroativa na sexta mantém 2 folgas além do feriado.
        foreach (var t in r.WeeklyTargets.Where(t => t.WeekStart == new DateOnly(2026, 12, 27)))
        {
            var expected = extraRest ? (t.RetroDate == new DateOnly(2027, 1, 1) ? 1 : 2) : 1;
            Assert.Equal(expected, t.RestsRequired);
        }
    }

    [Fact]
    public void Feriado_com_equipe_reduzida_respeita_quantidade_e_rodizio()
    {
        var improved = 0; var feasible = 0;
        foreach (var day in new[] { new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 13), new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 26), new DateOnly(2027, 1, 27) })
        {
            var free = Workers(day, []);
            if (free is null) continue; // conflito real neste dia (explicado); não serve para medir o rodízio
            feasible++;
            var rotated = Workers(day, free)!;
            Assert.True(rotated.Count(free.Contains) <= free.Count);
            if (rotated.Count(free.Contains) < free.Count) improved++;
        }
        // Quem trabalhou no último feriado reduzido tem prioridade de folga no próximo (quando há escolha).
        Assert.True(feasible >= 2, "Poucos dias viáveis para medir o rodízio.");
        Assert.True(improved > 0, "O rodízio entre feriados não teve efeito em nenhum dia.");

        static List<string>? Workers(DateOnly day, IReadOnlyList<string> lastWorkers)
        {
            var s = Scenario.Generic("S", [5, 5], [2, 2], 3, 2);
            s.SpecialDays.Add(new SpecialDayInput(day, "Feriado municipal", HolidayMode.EquipeReduzida, "S", 4));
            s.SectorContinuity.Add(new("S", null, lastWorkers));
            s.TimeLimit = 5;
            var req = s.Request();
            var r = Motor.Generate(req with { Options = req.Options with { ExplainInfeasibility = false } });
            if (r.Status == ResultStatus.Inviavel) return null;
            AssertValid(req, r);
            var w = r.Cells.Where(c => c.Date == day && c.Kind == DayKind.Trabalho).ToList();
            Assert.Equal(4, w.Count);
            return w.Select(c => c.EmployeeId).ToList();
        }

    }

    // Seção 9.8 — regra entre pessoas que impede a geração.
    [Fact]
    public void Feriado_reduzido_da_descanso_a_mais_a_quem_nao_trabalha()
    {
        // Equipe reduzida de 2 em 20/01: quem não trabalha recebe FolgaFeriado (descanso a mais, seção 4.1).
        // Antes dessa regra, este cenário era impossível (6 pessoas gastando folga no mesmo dia).
        var s = Scenario.Acougue(2027, 1);
        var day = new DateOnly(2027, 1, 20);
        s.SpecialDays.Add(new SpecialDayInput(day, "Feriado municipal", HolidayMode.EquipeReduzida, "ACO", 2));
        var r = GenerateValid(s.Request());
        var cells = r.Cells.Where(c => c.Date == day).ToList();
        Assert.Equal(2, cells.Count(c => c.Kind == DayKind.Trabalho));
        Assert.All(cells.Where(c => c.Kind != DayKind.Trabalho), c => Assert.Contains(c.Kind, new[] { DayKind.FolgaFeriado, DayKind.FolgaRetroativa }));
        Assert.Contains(cells, c => c.Kind == DayKind.FolgaFeriado);
    }
    [Fact]
    public void Regra_entre_pessoas_impossivel_e_diagnosticada_e_excecao_resolve()
    {
        var s = Scenario.Acougue(2027, 1);
        // A1 e A4 têm a mesma referência de retroativa (sábado): não podem "não folgar juntos".
        s.Employees[3] = s.Employees[3] with { RetroReferenceDay = DayOfWeek.Saturday };
        s.Pairs.Add(new PairRuleInput("P1", PairRuleKind.NaoFolgamMesmoDia, "A1", "A4"));
        var r = Motor.Generate(s.Request());
        Assert.Equal(ResultStatus.Inviavel, r.Status);
        var d = Assert.Single(r.Diagnostics, x => x.RuleCode == RuleCodes.ParNaoFolgamJuntos);
        Assert.Equal(RuleLevel.Politica, d.Level);

        // Regra que só o solver descobre: A2 e A3 "trabalham juntas" com retroativas diferentes → pré-verificação.
        var s2 = Scenario.Acougue(2027, 1);
        s2.Pairs.Add(new PairRuleInput("P2", PairRuleKind.NaoTrabalhamMesmoTurno, "A1", "A2"));
        s2.Pairs.Add(new PairRuleInput("P3", PairRuleKind.NaoTrabalhamMesmoTurno, "A1", "A3"));
        var r2 = Motor.Generate(s2.Request());
        Assert.Equal(ResultStatus.Inviavel, r2.Status);
        Assert.Contains(r2.Diagnostics, x => x.RuleCode == RuleCodes.ParTurnosDiferentes);
        Assert.NotEqual("PreCheck", r2.Statistics.SolverStatus);
    }

    // Seção 9.9 — configuração incompatível detectada antes.
    [Fact]
    public void Configuracao_incompativel_detectada_antes_de_gerar()
    {
        var s = Scenario.Generic("S", [2], [1], 3, 0);
        var r = Motor.Generate(s.Request());
        Assert.Equal(ResultStatus.Inviavel, r.Status);
        Assert.Equal("PreCheck", r.Statistics.SolverStatus);
        Assert.Contains(r.Diagnostics, d => d.RuleCode == RuleCodes.DomingoQuantidade && d.ConfigTarget is not null);
    }

    // Seção 9.10 — tempo e falha interna, separados de "impossível".
    [Fact]
    public void Cancelamento_e_tempo_nao_sao_confundidos_com_impossivel()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var r = Motor.Generate(Scenario.Acougue().Request(), cts.Token);
        Assert.Equal(ResultStatus.TempoEsgotado, r.Status);
        Assert.Empty(r.Cells);
    }

    [Fact]
    public void Falha_interna_e_diagnosticada_sem_rascunho()
    {
        var bad = Scenario.Acougue().Request() with { Sectors = null! };
        var r = Motor.Generate(bad);
        Assert.Equal(ResultStatus.FalhaInterna, r.Status);
        Assert.Empty(r.Cells);
        Assert.Contains(r.Diagnostics, d => d.RuleCode == RuleCodes.FalhaInterna);
    }

    // Seção 9.11 — simulação não altera a origem.
    [Fact]
    public void Simulacao_nao_altera_origem_e_cumpre_a_necessidade()
    {
        var s = Scenario.Acougue(2027, 1);
        var request = s.Request();
        var original = GenerateValid(request);
        var snapshot = original.Cells.ToList();
        var day = new DateOnly(2027, 1, 14);
        var need = new StaffingOverride("ACO", day, 5);
        var sim = Motor.Simulate(request, original.Cells, need);
        AssertValid(request with { StaffingOverrides = [need] }, sim);
        Assert.Equal(5, sim.Cells.Count(c => c.Date == day && c.Kind == DayKind.Trabalho));
        Assert.Equal(snapshot, original.Cells);
        Assert.Empty(request.StaffingOverrides);
        Assert.Contains(sim.Diagnostics, d => d.RuleCode == RuleCodes.AjusteSimulado && d.Severity == DiagnosticSeverity.Info);
    }

    // Seção 9.12 — virada de mês e de ano com semana dividida.
    [Fact]
    public void Virada_de_ano_dezembro_para_janeiro()
    {
        var s = Scenario.Acougue(2026, 12);
        s.SpecialDays.Add(new SpecialDayInput(new(2026, 12, 25), "Natal", HolidayMode.SemExpediente));
        s.SpecialDays.Add(new SpecialDayInput(new(2027, 1, 1), "Confraternização Universal", HolidayMode.SemExpediente));
        var dec = s.Request();
        var decResult = GenerateValid(dec);
        Assert.Equal(new DateOnly(2027, 1, 2), decResult.HorizonEnd);
        var jan = NextMonth(dec, decResult);
        Assert.Equal(new DateOnly(2026, 12, 27), jan.Horizon.Start);
        var janResult = GenerateValid(jan);
        foreach (var d in Enumerable.Range(0, 5).Select(i => new DateOnly(2026, 12, 27).AddDays(i)))
            foreach (var e in dec.Employees)
                Assert.Equal(Cell(decResult, e.Id, d).Kind, Cell(janResult, e.Id, d).Kind);
    }

    [Fact]
    public void Retroativa_segue_o_ciclo_de_seis_semanas()
    {
        var r = GenerateValid(Scenario.Acougue(2027, 1).Request());
        // A1: referência sábado na semana de 29/11/2026 → 06/12 sex, 13/12 qui, 20/12 qua, 27/12 ter, 03/01 seg, 10/01 sáb.
        Assert.Equal(DayKind.FolgaRetroativa, Cell(r, "A1", new DateOnly(2026, 12, 29)).Kind);
        Assert.Equal(DayKind.FolgaRetroativa, Cell(r, "A1", new DateOnly(2027, 1, 4)).Kind);
        Assert.Equal(DayKind.FolgaRetroativa, Cell(r, "A1", new DateOnly(2027, 1, 16)).Kind);
    }

    [Fact]
    public void Desempenho_setor_de_quinze_pessoas()
    {
        var s = Scenario.Generic("S", [8, 7], [3, 3], 5, 3);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        GenerateValid(s.Request());
        Assert.True(sw.Elapsed.TotalSeconds < 30, $"Levou {sw.Elapsed.TotalSeconds:F1} s");
    }
}
