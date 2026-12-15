using MultiScala.Scheduling;
using Xunit;
using static MultiScala.Validation.Tests.Scenario;

namespace MultiScala.Validation.Tests;

/// <summary>Rodízio dominical (5.1). Domingos de dezembro/2026: 29/11 (A), 06/12 (B), 13/12 (A), 20/12 (B), 27/12 (A).</summary>
public class SundayRotationTests
{
    private static readonly ScheduleRequest Req = Butcher();
    private static readonly DateOnly Nov29 = D(2026, 11, 29);

    private static ValidationReport Run(ScheduleRequest r, List<ScheduledCell> c) => ScheduleValidator.Validate(r, c);

    private static List<ScheduledCell> SwapTeamsOn06Dec()
    {
        var cells = ValidScheduleGenerator.Generate(Req);
        foreach (var id in AberturaIds) cells = cells.Set(id, D(2026, 12, 6), DayKind.Trabalho, null);
        foreach (var id in FechamentoIds) cells = cells.Set(id, D(2026, 12, 6), DayKind.Folga);
        return cells;
    }

    [Fact]
    public void EquipeErradaNoDomingo_ViolaRodizio_ComQuantidadeCerta()
    {
        var r = Run(Req, SwapTeamsOn06Dec()); // 06/12 é da equipe B; a equipe A trabalha
        Assert.True(r.Has(RuleCodes.RodizioDominical), r.Describe());
        Assert.False(r.Has(RuleCodes.DomingoQuantidade));
        Assert.Equal(3, r.Of(RuleCodes.RodizioDominical).Count(v => v.Date == D(2026, 12, 6)));
    }

    [Fact]
    public void ContinuidadeDoMesAnterior_DefineAPrimeiraEquipe()
    {
        // Se a última equipe do mês anterior foi a A, o primeiro domingo (29/11) é da B: a escala base fica inválida.
        var contA = new ContinuityState([new SectorContinuity(SectorId, TeamA, [])], []);
        var r = Run(Req with { Continuity = contA }, ValidScheduleGenerator.Generate(Req));
        Assert.True(r.Has(RuleCodes.RodizioDominical), r.Describe());

        // E com a última equipe B, a base continua válida.
        var contB = new ContinuityState([new SectorContinuity(SectorId, TeamB, [])], []);
        var ok = Run(Req with { Continuity = contB }, ValidScheduleGenerator.Generate(Req));
        Assert.True(ok.IsValid, ok.Describe());
    }

    [Fact]
    public void RodizioDesligado_NaoAvalia()
    {
        var off = Req with { Policies = Policies() with { EnforceSundayTeamRotation = false, MaxConsecutiveSundays = null } };
        Assert.False(Run(off, SwapTeamsOn06Dec()).Has(RuleCodes.RodizioDominical));
    }

    [Fact]
    public void EquipeDesfalcada_PessoaDeForaCompletaODomingo_NaoViolaRodizio()
    {
        // 29/11 é da equipe A (e1, e2, e3). e2 está de licença: D = {e1, e3}, q = 3 -> as duas trabalham e uma pessoa de fora completa.
        var req = Req with { Absences = [new AbsenceInput("a", "e2", Nov29, Nov29, AbsenceKind.Licenca)] };
        var cells = ValidScheduleGenerator.Generate(req)
            .Set("e2", Nov29, DayKind.Ausencia, null)
            .Set("e4", Nov29, DayKind.Trabalho, null);
        var r = Run(req, cells);
        Assert.False(r.Has(RuleCodes.RodizioDominical), r.Describe());
        Assert.False(r.Has(RuleCodes.DomingoQuantidade), r.Describe());
    }

    [Fact]
    public void EquipeDesfalcada_MembroDisponivelFolgandoEForaTrabalhando_Viola()
    {
        var req = Req with { Absences = [new AbsenceInput("a", "e2", Nov29, Nov29, AbsenceKind.Licenca)] };
        var cells = ValidScheduleGenerator.Generate(req)
            .Set("e2", Nov29, DayKind.Ausencia, null)
            .Set("e1", Nov29, DayKind.Folga)
            .Set("e4", Nov29, DayKind.Trabalho, null)
            .Set("e5", Nov29, DayKind.Trabalho, null);
        var r = Run(req, cells);
        Assert.Contains(r.Of(RuleCodes.RodizioDominical), v => v.EmployeeId == "e1" && v.Date == Nov29);
        Assert.False(r.Has(RuleCodes.DomingoQuantidade));
    }

    [Fact]
    public void EquipeCompleta_PessoaDeForaNaoPodeTrabalhar()
    {
        var cells = ValidScheduleGenerator.Generate(Req).Set("e3", Nov29, DayKind.Folga).Set("e4", Nov29, DayKind.Trabalho, null);
        var r = Run(Req, cells);
        Assert.Contains(r.Violations, v => v.RuleCode == RuleCodes.RodizioDominical && v.EmployeeId == "e4");
    }

    [Fact]
    public void FolgaFixadaPeloAdministrador_TornaOMembroIndisponivel_EPermiteCompletarComDeFora()
    {
        // e3 (equipe A) tem folga fixada em 29/11; e4 trabalha no lugar.
        var fixedRest = new CellAssignment("e3", Nov29, DayKind.Folga);
        var cells = ValidScheduleGenerator.Generate(Req).Set("e3", Nov29, DayKind.Folga).Set("e4", Nov29, DayKind.Trabalho, null);

        var comFixacao = Run(Req with { FixedCells = [fixedRest] }, cells);
        Assert.False(comFixacao.Has(RuleCodes.RodizioDominical), comFixacao.Describe());
        Assert.False(comFixacao.Has(RuleCodes.AlteracaoAdmin));

        // sem a fixação, e3 estaria disponível e a troca viola o rodízio.
        Assert.True(Run(Req, cells).Has(RuleCodes.RodizioDominical));

        // FolgaRetroativa fixada também torna o membro indisponível.
        var fixedRetro = Run(Req with { FixedCells = [fixedRest with { Kind = DayKind.FolgaRetroativa }] }, cells);
        Assert.False(fixedRetro.Has(RuleCodes.RodizioDominical));
    }

    [Fact]
    public void FolgaFixada_DeUmMembro_NaoLiberaOutroMembroDisponivel()
    {
        // Fixação de e3 não libera e1: se e1 (disponível) folga e e4 + e5 entram, e1 ainda viola.
        var fixedRest = new CellAssignment("e3", Nov29, DayKind.Folga);
        var cells = ValidScheduleGenerator.Generate(Req)
            .Set("e3", Nov29, DayKind.Folga).Set("e1", Nov29, DayKind.Folga)
            .Set("e4", Nov29, DayKind.Trabalho, null).Set("e5", Nov29, DayKind.Trabalho, null);
        var r = Run(Req with { FixedCells = [fixedRest] }, cells);
        Assert.Contains(r.Of(RuleCodes.RodizioDominical), v => v.EmployeeId == "e1");
    }
}
