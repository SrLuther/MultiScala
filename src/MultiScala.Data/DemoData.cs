using MultiScala.Scheduling;

namespace MultiScala.Data;

/// <summary>
/// Dados FICTÍCIOS para avaliação rápida (opção --demo, somente com banco vazio) e para testes.
/// Nenhum dado real de colaboradores. Três setores típicos: açougue, frios e padaria.
/// </summary>
public static class DemoData
{
    private static readonly DateOnly RefWeek = new(2026, 11, 29); // domingo de referência das retroativas

    private static readonly DayOfWeek[] Cycle =
        [DayOfWeek.Saturday, DayOfWeek.Thursday, DayOfWeek.Tuesday, DayOfWeek.Friday, DayOfWeek.Wednesday, DayOfWeek.Monday];

    public static void Seed(MultiScalaStore store, int year, int month)
    {
        if (store.ListSectors().Count > 0) return;
        store.SetCompanyName("Empresa de Exemplo");
        // Preferido 6 dias seguidos; até 7 só quando não houver outra forma (virada da retroativa de segunda para sábado).
        store.SavePolicies(store.GetPolicies() with { MaxConsecutiveWorkDays = 7, PreferredConsecutiveWorkDays = 6 });

        // Açougue: 6 pessoas, abertura/fechamento (mínimo 2 cada), 3 por domingo, 2 equipes dominicais.
        Sector(store, year, month, "Açougue", sunday: 3,
            shifts: [("Abertura", 2), ("Fechamento", 2)],
            people: [("Açougueiro 1", 0, 0), ("Açougueiro 2", 0, 0), ("Açougueiro 3", 0, 1), ("Açougueiro 4", 1, 0), ("Açougueiro 5", 1, 1), ("Açougueiro 6", 1, 1)],
            role: "Açougueiro");
        // Frios: 5 pessoas, abertura/fechamento (mínimo 1 cada), 2 por domingo, 2 equipes.
        Sector(store, year, month, "Frios", sunday: 2,
            shifts: [("Abertura", 1), ("Fechamento", 1)],
            people: [("Frios 1", 0, 0), ("Frios 2", 0, 1), ("Frios 3", 0, 0), ("Frios 4", 1, 1), ("Frios 5", 1, 0)],
            role: "Balconista");
        // Padaria: 8 pessoas, três turnos com coberturas diferentes, 3 por domingo, 2 equipes.
        Sector(store, year, month, "Padaria", sunday: 3,
            shifts: [("Madrugada", 1), ("Manhã", 2), ("Tarde", 1)],
            people: [("Padeiro 1", 0, 0), ("Padeiro 2", 0, 1), ("Padaria 3", 1, 0), ("Padaria 4", 1, 1), ("Padaria 5", 1, 0), ("Padaria 6", 2, 1), ("Padaria 7", 2, 0), ("Padaria 8", 1, 1)],
            role: "Padeiro");

        foreach (var (date, name) in new[] { (new DateOnly(2026, 12, 25), "Natal"), (new DateOnly(2027, 1, 1), "Confraternização Universal") })
            store.SaveSpecialDay(new SpecialDayRow(0, date, name, HolidayMode.SemExpediente, null, null, "nacional"));
    }

    private static void Sector(MultiScalaStore store, int year, int month, string name, int sunday,
        (string Name, int Min)[] shifts, (string Name, int Group, int Team)[] people, string role)
    {
        // Dois turnos com grupos iguais: alternância rotativa. Três turnos com grupos desiguais: fixa.
        var sector = store.SaveSector(new SectorRow(0, name, sunday, 1, shifts.Length == 2 ? AlternationMode.Rotativa : AlternationMode.Fixa, []));
        var shiftIds = shifts.Select((s, i) => store.SaveShift(new ShiftRow(0, sector, s.Name, s.Min, i))).ToArray();
        var groupIds = shifts.Select((_, i) => store.SaveGroup(new GroupRow(0, sector, $"Grupo {(char)('A' + i)}", i))).ToArray();
        var teams = new[] { store.SaveTeam(new TeamRow(0, sector, "Equipe 1", 1)), store.SaveTeam(new TeamRow(0, sector, "Equipe 2", 2)) };
        store.SaveArrangement(year, month, sector, groupIds.Select((g, i) => (g, shiftIds[i])).ToDictionary(x => x.g, x => x.Item2));
        for (var i = 0; i < people.Length; i++)
        {
            var p = people[i];
            store.SaveEmployee(new EmployeeRow(0, sector, p.Name, role, groupIds[p.Group], teams[p.Team], RefWeek, Cycle[i % Cycle.Length], true));
        }
    }
}
