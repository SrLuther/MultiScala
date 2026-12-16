using System.Globalization;
using MultiScala.Data;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

internal enum PendingLevel { Obrigatoria, Aviso, Informacao }

internal sealed record PendingItem(PendingLevel Level, string Text, string Target);

internal static class PendingService
{
    public static string ConfirmKey(int year, int month) => $"LastWeekConfirmed.{year:D4}-{month:D2}";
    public static string InitialSkippedKey(int year, int month) => $"InitialAdjustSkipped.{year:D4}-{month:D2}";
    public static string HolidaysKey(int year) => $"HolidaysReviewed.{year:D4}";

    public static List<PendingItem> Compute(AppState app)
    {
        var s = app.Store;
        var year = app.Year;
        var month = app.Month;
        var label = AppState.MonthLabelOf(year, month);
        var list = new List<PendingItem>();
        var sectors = s.ListSectors();
        var shifts = s.ListShifts();
        var groups = s.ListGroups();
        var teams = s.ListTeams();
        var employees = s.ListEmployees();
        var active = employees.Where(e => e.Active).ToList();
        var arrangement = s.GetArrangement(year, month);
        var policies = s.GetPolicies();

        if (string.IsNullOrWhiteSpace(s.CompanyName))
            list.Add(new PendingItem(PendingLevel.Informacao, "Informe o nome da empresa (aparece no PDF da escala).", "politicas"));
        if (s.GetSetting("PoliciesReviewed") != "1")
            list.Add(new PendingItem(PendingLevel.Aviso, "Revise e salve as políticas da empresa (o programa usa valores padrão até você confirmar).", "politicas"));
        if (s.GetSetting(HolidaysKey(year)) != "1")
            list.Add(new PendingItem(PendingLevel.Aviso, $"Confira os feriados de {year}: marque quais têm equipe reduzida ou sem expediente.", "politicas"));

        if (sectors.Count == 0)
            list.Add(new PendingItem(PendingLevel.Obrigatoria, "Cadastre ao menos um setor.", "setores"));

        foreach (var sec in sectors)
        {
            var secShifts = shifts.Where(x => x.SectorId == sec.Id).ToList();
            var secGroups = groups.Where(x => x.SectorId == sec.Id).ToList();
            var secTeams = teams.Where(x => x.SectorId == sec.Id).ToList();
            var secEmployees = active.Where(e => e.SectorId == sec.Id).ToList();
            if (secShifts.Count == 0) list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Setor {sec.Name} sem turnos.", "turnos-grupos"));
            if (secGroups.Count == 0) list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Setor {sec.Name} sem grupos operacionais.", "turnos-grupos"));
            if (secEmployees.Count == 0) list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Setor {sec.Name} sem colaboradores ativos.", "colaboradores"));
            if (policies.EnforceSundayTeamRotation && secTeams.Count == 0 && secEmployees.Count > 0)
                list.Add(new PendingItem(PendingLevel.Aviso, $"Setor {sec.Name} sem equipes dominicais (o rodízio de domingos fica desligado para ele).", "turnos-grupos"));
            if (secGroups.Count > 0 && secShifts.Count > 0 && secGroups.Any(g => !arrangement.ContainsKey(g.Id)))
                list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Faltam grupos de {label} no setor {sec.Name}: defina em qual turno cada grupo fica.", "turnos-grupos"));
            if (sec.SundayHeadcount > secEmployees.Count && secEmployees.Count > 0)
                list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Setor {sec.Name}: o domingo pede {sec.SundayHeadcount} pessoas, mas só há {secEmployees.Count} colaboradores ativos.", "setores"));
        }

        foreach (var e in active)
        {
            if (e.GroupId is null) list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Colaborador {e.Name} sem grupo.", "colaboradores"));
            else if (!groups.Any(g => g.Id == e.GroupId)) list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Colaborador {e.Name} com grupo inválido.", "colaboradores"));
            if (e.SundayTeamId is null && policies.EnforceSundayTeamRotation && teams.Any(t => t.SectorId == e.SectorId))
                list.Add(new PendingItem(PendingLevel.Aviso, $"Colaborador {e.Name} sem equipe dominical.", "colaboradores"));
        }

        // Ausências que afetam domingos do mês
        var horizon = ScheduleHorizon.For(year, month);
        var names = employees.ToDictionary(e => e.Id, e => e.Name);
        foreach (var a in s.ListAbsences().Where(a => a.End >= horizon.Start && a.Start <= horizon.End && names.ContainsKey(a.EmployeeId)))
        {
            var sundays = horizon.Days().Count(d => d.DayOfWeek == DayOfWeek.Sunday && d >= a.Start && d <= a.End);
            if (sundays > 0)
                list.Add(new PendingItem(PendingLevel.Informacao, $"{AppState.AbsenceLabel(a)} de {names[a.EmployeeId]} afetam {sundays} domingo{(sundays > 1 ? "s" : "")} em {label}.", "colaboradores"));
        }

        // Continuidade com o mês anterior
        var prev = new DateOnly(year, month, 1).AddMonths(-1);
        var prevHeader = s.GetScheduleHeader(prev.Year, prev.Month);
        if (prevHeader is not null)
        {
            if (s.GetSetting(ConfirmKey(year, month)) != "1")
                list.Add(new PendingItem(PendingLevel.Obrigatoria, $"Confirme a última semana de {AppState.MonthLabelOf(prev.Year, prev.Month)} antes de gerar {label}.", "gerar"));
            if (prevHeader.Status != ScheduleStatus.Publicada)
                list.Add(new PendingItem(PendingLevel.Aviso, $"A escala de {AppState.MonthLabelOf(prev.Year, prev.Month)} ainda não foi publicada; {label} será gerada com a situação inicial cadastrada.", "gerar"));
        }
        if (prevHeader is not { Status: ScheduleStatus.Publicada } && active.Count > 0 && s.GetScheduleHeader(year, month) is null
            && app.Builder.InitialDays(year, month).Count == 0 && s.GetSetting(InitialSkippedKey(year, month)) != "1")
            list.Add(new PendingItem(PendingLevel.Aviso, $"Faça o ajuste inicial: informe como foram os últimos dias de {AppState.MonthLabelOf(prev.Year, prev.Month)} (botão \"Ajuste inicial\" na aba Gerar escala) para {label} começar coerente com a realidade.", "gerar"));

        var header = s.GetScheduleHeader(year, month);
        if (header is null && !list.Any(p => p.Level == PendingLevel.Obrigatoria))
            list.Add(new PendingItem(PendingLevel.Informacao, $"Tudo pronto para gerar o rascunho de {label}.", "gerar"));
        else if (header is { Status: ScheduleStatus.Rascunho })
            list.Add(new PendingItem(PendingLevel.Informacao, $"Há um rascunho de {label}: confira, valide e publique.", "gerar"));
        else if (header is { Status: ScheduleStatus.Publicada })
            list.Add(new PendingItem(PendingLevel.Informacao, $"A escala de {label} está publicada.", "gerar"));
        return list;
    }
}
