using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

/// <summary>Dados fictícios para avaliação rápida (somente com a opção --demo e banco vazio). Nenhum dado real.</summary>
internal static class DemoData
{
    public static void Seed(MultiScalaStore store, int year, int month)
    {
        if (store.ListSectors().Count > 0) return;
        store.SetCompanyName("Empresa de Exemplo");
        var sunday = DateOnly.FromDateTime(DateTime.Today);
        sunday = sunday.AddDays(-(int)sunday.DayOfWeek);
        foreach (var (name, headcount) in new[] { ("Açougue", 3), ("Padaria", 2) })
        {
            var sector = store.SaveSector(new SectorRow(0, name, headcount, 1, AlternationMode.Fixa, []));
            var m = store.SaveShift(new ShiftRow(0, sector, "Manhã", 2, 0));
            var t = store.SaveShift(new ShiftRow(0, sector, "Tarde", 2, 0));
            var ga = store.SaveGroup(new GroupRow(0, sector, "Grupo A", 0));
            var gb = store.SaveGroup(new GroupRow(0, sector, "Grupo B", 0));
            var teams = new[] { store.SaveTeam(new TeamRow(0, sector, "Equipe 1", 0)), store.SaveTeam(new TeamRow(0, sector, "Equipe 2", 0)) };
            store.SaveArrangement(year, month, sector, new Dictionary<long, long> { [ga] = m, [gb] = t });
            for (var i = 0; i < 8; i++)
                store.SaveEmployee(new EmployeeRow(0, sector, $"{name} Pessoa {i + 1}", "Auxiliar", i % 2 == 0 ? ga : gb, teams[i % 2],
                    sunday.AddDays(-7 * (i % 6)), (DayOfWeek)(1 + i % 6), true));
        }
    }
}
