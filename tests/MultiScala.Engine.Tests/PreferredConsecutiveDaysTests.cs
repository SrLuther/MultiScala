using MultiScala.Scheduling;
using Xunit;

namespace MultiScala.Engine.Tests;

/// <summary>
/// Virada da folga retroativa de segunda para sábado (caso relatado na avaliação de 15/12/2026, com nomes fictícios):
/// com limite rígido de 6 dias seguidos o mês é impossível; com preferido 6 e máximo 7 o motor fecha a escala,
/// passa de 6 só onde precisa e avisa.
/// </summary>
public sealed class PreferredConsecutiveDaysTests
{
    private static Scenario Virada()
    {
        var s = new Scenario();
        s.Sectors.Add(new SectorInput("ACO", "Açougue",
            [new("ABE", "Abertura", 2), new("FEC", "Fechamento", 2)],
            [new("G1", "Grupo A", "ABE"), new("G2", "Grupo B", "FEC")],
            [new("E1", "Equipe 1", 1), new("E2", "Equipe 2", 2)],
            SundayHeadcount: 3));
        void Add(string id, string group, string team, DayOfWeek retro) =>
            s.Employees.Add(new EmployeeInput(id, "Pessoa " + id, "ACO", group, team, Scenario.RefWeek, retro));
        Add("P1", "G2", "E2", DayOfWeek.Monday);
        Add("P2", "G2", "E1", DayOfWeek.Thursday);
        Add("P3", "G1", "E1", DayOfWeek.Saturday);
        Add("P4", "G2", "E2", DayOfWeek.Friday);
        Add("P5", "G1", "E1", DayOfWeek.Tuesday);
        Add("P6", "G1", "E2", DayOfWeek.Wednesday);
        s.SectorContinuity.Add(new SectorContinuity("ACO", "E2", []));
        return s;
    }

    [Fact]
    public void Limite_rigido_de_6_torna_a_virada_impossivel()
    {
        var s = Virada();
        s.Policies = new PolicySettings(MaxConsecutiveWorkDays: 6);
        var r = Check.Motor.Generate(s.Request());
        Assert.Equal(ResultStatus.Inviavel, r.Status);
    }

    [Fact]
    public void Preferido_6_e_maximo_7_fecha_a_escala_e_avisa_cada_sequencia_de_7()
    {
        var s = Virada();
        s.Policies = new PolicySettings(MaxConsecutiveWorkDays: 7, PreferredConsecutiveWorkDays: 6);
        var request = s.Request();
        var r = Check.GenerateValid(request); // validador independente confere o limite rígido de 7

        var streaks = Streaks(r).ToList();
        Assert.All(streaks, x => Assert.True(x.Length <= 7));
        var over = streaks.Where(x => x.Length > 6).ToList();
        Assert.NotEmpty(over); // a virada exige pelo menos uma sequência de 7
        var warnings = r.Diagnostics.Where(d => d.RuleCode == RuleCodes.DiasSeguidosAcimaPreferido).ToList();
        Assert.Equal(over.Count, warnings.Count);
        Assert.All(warnings, w => Assert.Equal(DiagnosticSeverity.Aviso, w.Severity));
    }

    [Fact]
    public void Sem_necessidade_o_motor_nao_passa_do_preferido()
    {
        // Cenário folgado (o Açougue padrão dos testes fecha com 6): o preferido não deve ser ultrapassado.
        var s = Scenario.Acougue();
        s.Policies = new PolicySettings(MaxConsecutiveWorkDays: 7, PreferredConsecutiveWorkDays: 6);
        var r = Check.GenerateValid(s.Request());
        Assert.DoesNotContain(r.Diagnostics, d => d.RuleCode == RuleCodes.DiasSeguidosAcimaPreferido);
        Assert.All(Streaks(r), x => Assert.True(x.Length <= 6));
    }

    private static IEnumerable<(string Emp, int Length)> Streaks(ScheduleResult r)
    {
        foreach (var g in r.Cells.GroupBy(c => c.EmployeeId))
        {
            var run = 0;
            foreach (var c in g.OrderBy(c => c.Date))
            {
                if (c.Kind == DayKind.Trabalho) { run++; continue; }
                if (run > 0) yield return (g.Key, run);
                run = 0;
            }
            if (run > 0) yield return (g.Key, run);
        }
    }
}
