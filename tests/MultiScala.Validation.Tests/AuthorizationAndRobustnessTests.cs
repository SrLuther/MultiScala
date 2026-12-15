using MultiScala.Scheduling;
using Xunit;
using static MultiScala.Validation.Tests.Scenario;

namespace MultiScala.Validation.Tests;

public class AuthorizationAndRobustnessTests
{
    private static readonly ScheduleRequest PairReq =
        Butcher() with { PairRules = [new PairRuleInput("p", PairRuleKind.NaoFolgamMesmoDia, "e4", "e5")] };

    private static List<ScheduledCell> Base() => ValidScheduleGenerator.Generate(PairReq);

    [Fact]
    public void ExcecaoNivel2_AutorizadaTornaEscalaValida()
    {
        var ex = new AuthorizedException(RuleCodes.ParNaoFolgamJuntos, null, null, null, "Autorizado pela gerência");
        var r = ScheduleValidator.Validate(PairReq with { AuthorizedExceptions = [ex] }, Base());
        Assert.True(r.IsValid, r.Describe());
        Assert.NotEmpty(r.Violations);
        Assert.All(r.Violations, v => { Assert.Equal(RuleLevel.Politica, v.Level); Assert.True(v.Authorized); });
    }

    [Fact]
    public void ExcecaoNivel2_ComEscopoParcial_AutorizaSoOQueCasa()
    {
        // O par folga junto em 29/11, 13/12 e 27/12 (domingos da equipe A). Autoriza só 29/11.
        var ex = new AuthorizedException(RuleCodes.ParNaoFolgamJuntos, "e4", D(2026, 11, 29), SectorId, "só neste dia");
        var r = ScheduleValidator.Validate(PairReq with { AuthorizedExceptions = [ex] }, Base());
        Assert.False(r.IsValid);
        Assert.True(r.Of(RuleCodes.ParNaoFolgamJuntos).Single(v => v.Date == D(2026, 11, 29)).Authorized);
        Assert.All(r.Of(RuleCodes.ParNaoFolgamJuntos).Where(v => v.Date != D(2026, 11, 29)), v => Assert.False(v.Authorized));

        // exceção de outra pessoa não casa
        var other = ex with { EmployeeId = "e1" };
        Assert.DoesNotContain(ScheduleValidator.Validate(PairReq with { AuthorizedExceptions = [other] }, Base()).Of(RuleCodes.ParNaoFolgamJuntos), v => v.Authorized);
    }

    [Fact]
    public void ExcecaoDeOutraRegra_NaoAutoriza()
    {
        var ex = new AuthorizedException(RuleCodes.DiasConsecutivos, null, null, null, "outra regra");
        Assert.False(ScheduleValidator.Validate(PairReq with { AuthorizedExceptions = [ex] }, Base()).IsValid);
    }

    [Fact]
    public void TentativaDeExcecaoDeNivel1_ContinuaInvalida()
    {
        var req = Butcher();
        var cells = ValidScheduleGenerator.Generate(req).Set("e1", D(2026, 12, 8), DayKind.Folga); // viola SEMANA_5X2
        var ex = new AuthorizedException(RuleCodes.Semana5x2, "e1", D(2026, 12, 6), SectorId, "tentativa indevida");
        var r = ScheduleValidator.Validate(req with { AuthorizedExceptions = [ex] }, cells);
        Assert.False(r.IsValid);
        var v = r.Of(RuleCodes.Semana5x2).Single(x => x.EmployeeId == "e1");
        Assert.Equal(RuleLevel.Sistema, v.Level);
        Assert.False(v.Authorized);
    }

    [Fact]
    public void ExcecaoAutorizadaDeNivel2_NaoEscondeViolacaoDeNivel1Simultanea()
    {
        var cells = Base().Set("e1", D(2026, 12, 8), DayKind.Folga);
        var exceptions = new[]
        {
            new AuthorizedException(RuleCodes.ParNaoFolgamJuntos, null, null, null, "ok"),
            new AuthorizedException(RuleCodes.Semana5x2, null, null, null, "indevida"),
        };
        Assert.False(ScheduleValidator.Validate(PairReq with { AuthorizedExceptions = exceptions }, cells).IsValid);
    }

    // ---------- robustez ----------

    [Fact]
    public void ReferenciasQuebradas_NaoLancamExcecao_EReportam()
    {
        var req = Butcher();
        var employees = req.Employees
            .Append(new EmployeeInput("x1", "Sem Setor", "nao-existe", "g1", null, RefWeek, DayOfWeek.Saturday))
            .Append(new EmployeeInput("x2", "Sem Grupo", SectorId, "nao-existe", null, RefWeek, DayOfWeek.Saturday))
            .Append(new EmployeeInput("x3", "Retro Domingo", SectorId, "g1", null, RefWeek, DayOfWeek.Sunday))
            .ToList();
        var broken = req with
        {
            Employees = employees,
            Absences = [new AbsenceInput("a", "fantasma", D(2026, 12, 1), D(2026, 12, 2), AbsenceKind.Ferias)],
            PairRules = [new PairRuleInput("p", PairRuleKind.TrabalhamJuntas, "e1", "fantasma")],
            FixedCells = [new CellAssignment("fantasma", D(2026, 12, 1), DayKind.Folga), new CellAssignment("e1", D(2030, 1, 1), DayKind.Trabalho)],
        };
        var r = ScheduleValidator.Validate(broken, ValidScheduleGenerator.Generate(req));
        Assert.False(r.IsValid);
        Assert.True(r.Of(RuleCodes.Configuracao).Count() >= 5, r.Describe());
        Assert.All(r.Of(RuleCodes.Configuracao), v => Assert.False(v.Authorized));
    }

    [Fact]
    public void ListaDeCelulasVazia_NaoLancaExcecao_EEhInvalida()
    {
        var r = ScheduleValidator.Validate(Butcher(), []);
        Assert.False(r.IsValid);
        Assert.Equal(6 * 35, r.Of(RuleCodes.Semana5x2).Count(v => v.Message.StartsWith("Falta")));
    }

    [Fact]
    public void MesInvalido_NaoLancaExcecao()
    {
        var r = ScheduleValidator.Validate(Butcher() with { Month = 13 }, []);
        Assert.False(r.IsValid);
        Assert.True(r.Has(RuleCodes.Configuracao));
    }

    [Fact]
    public void FlagsENotasNaoSaoJulgadas()
    {
        var cells = ValidScheduleGenerator.Generate(Butcher())
            .Select(c => c with { Flags = CellFlags.Fixada | CellFlags.PrePlanejada, Note = "x" }).ToList();
        Assert.True(ScheduleValidator.Validate(Butcher(), cells).IsValid);
    }
}
