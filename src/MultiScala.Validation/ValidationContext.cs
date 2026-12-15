using System.Globalization;
using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Índices e utilitários compartilhados pelas regras. Interno ao validador.</summary>
internal sealed class ValidationContext
{
    private static readonly string[] WeekdayNames = ["domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado"];

    private readonly Dictionary<string, List<AbsenceInput>> _absences = new();
    private readonly List<Violation> _violations = new();

    public ValidationContext(ScheduleRequest request, ScheduleHorizon horizon, IReadOnlyList<ScheduledCell> cells)
    {
        Request = request;
        Horizon = horizon;
        Policies = request.Policies ?? new PolicySettings();
        CellList = cells ?? [];
    }

    public ScheduleRequest Request { get; }
    public ScheduleHorizon Horizon { get; }
    public PolicySettings Policies { get; }
    public IReadOnlyList<ScheduledCell> CellList { get; }

    public Dictionary<string, SectorInput> Sectors { get; } = new();
    public Dictionary<string, EmployeeInput> Employees { get; } = new();
    /// <summary>Colaboradores cujo setor e grupo existem (os únicos avaliados pelas regras).</summary>
    public List<EmployeeInput> ValidEmployees { get; } = new();
    public Dictionary<string, List<EmployeeInput>> BySector { get; } = new();
    public Dictionary<(string Employee, DateOnly Date), ScheduledCell> Cells { get; } = new();
    private readonly Dictionary<string, string> _shiftOfEmployee = new();

    public IReadOnlyList<Violation> Violations => _violations;

    // ---------- registro de violações ----------

    public static RuleLevel LevelFor(string code)
        => code == RuleCodes.Configuracao ? RuleLevel.Sistema : RuleCatalog.LevelOf(code);

    public void Add(string code, string message, string? employeeId = null, DateOnly? date = null, string? sectorId = null)
        => _violations.Add(new Violation(code, LevelFor(code), message, employeeId, date, sectorId, false));

    public void Replace(IEnumerable<Violation> violations)
    {
        var list = violations.ToList();
        _violations.Clear();
        _violations.AddRange(list);
    }

    // ---------- indexação ----------

    public void Index()
    {
        foreach (var s in Request.Sectors ?? [])
            if (!Sectors.TryAdd(s.Id, s))
                Add(RuleCodes.Configuracao, $"O setor '{s.Name}' aparece repetido na configuração.", sectorId: s.Id);

        foreach (var e in Request.Employees ?? [])
        {
            if (!Employees.TryAdd(e.Id, e))
            {
                Add(RuleCodes.Configuracao, $"O colaborador '{e.Name}' aparece repetido na configuração.", e.Id);
                continue;
            }

            if (!Sectors.TryGetValue(e.SectorId, out var sector))
            {
                Add(RuleCodes.Configuracao, $"{e.Name} pertence a um setor que não existe na configuração; ele não pôde ser conferido.", e.Id);
                continue;
            }

            var group = sector.Groups?.FirstOrDefault(g => g.Id == e.GroupId);
            if (group is null)
            {
                Add(RuleCodes.Configuracao, $"{e.Name} está em um grupo que não existe no setor {sector.Name}; ele não pôde ser conferido.", e.Id, sectorId: sector.Id);
                continue;
            }

            if (sector.Shifts?.All(t => t.Id != group.ShiftId) != false)
            {
                Add(RuleCodes.Configuracao, $"O grupo {group.Name} do setor {sector.Name} aponta para um turno que não existe; {e.Name} não pôde ser conferido.", e.Id, sectorId: sector.Id);
                continue;
            }

            ValidEmployees.Add(e);
            _shiftOfEmployee[e.Id] = group.ShiftId;
            if (!BySector.TryGetValue(sector.Id, out var list)) BySector[sector.Id] = list = new();
            list.Add(e);
        }

        foreach (var a in Request.Absences ?? [])
        {
            if (!Employees.ContainsKey(a.EmployeeId))
            {
                Add(RuleCodes.Configuracao, $"Uma ausência ({a.Start:dd/MM/yyyy} a {a.End:dd/MM/yyyy}) cita um colaborador que não existe.", a.EmployeeId);
                continue;
            }
            if (!_absences.TryGetValue(a.EmployeeId, out var list)) _absences[a.EmployeeId] = list = new();
            list.Add(a);
        }

        var seen = new HashSet<(string, DateOnly)>();
        foreach (var c in CellList)
        {
            if (!Employees.ContainsKey(c.EmployeeId))
            {
                Add(RuleCodes.Semana5x2, $"Há uma célula do dia {Fmt(c.Date)} para um colaborador que não existe na solicitação (código '{c.EmployeeId}').", c.EmployeeId, c.Date);
                continue;
            }
            if (c.Date < Horizon.Start || c.Date > Horizon.End)
            {
                Add(RuleCodes.Semana5x2, $"A célula de {Name(c.EmployeeId)} em {Fmt(c.Date)} está fora do período da escala ({Fmt(Horizon.Start)} a {Fmt(Horizon.End)}).", c.EmployeeId, c.Date);
                continue;
            }
            if (!seen.Add((c.EmployeeId, c.Date)))
            {
                Add(RuleCodes.Semana5x2, $"{Name(c.EmployeeId)} tem mais de uma célula no dia {Fmt(c.Date)}.", c.EmployeeId, c.Date);
                continue;
            }
            Cells[(c.EmployeeId, c.Date)] = c;
        }

        foreach (var e in ValidEmployees)
            foreach (var d in Horizon.Days())
                if (!Cells.ContainsKey((e.Id, d)))
                    Add(RuleCodes.Semana5x2, $"Falta a célula de {e.Name} no dia {Fmt(d)}.", e.Id, d, e.SectorId);
    }

    // ---------- consultas ----------

    public string Name(string employeeId) => Employees.TryGetValue(employeeId, out var e) ? e.Name : employeeId;

    public string SectorName(string sectorId) => Sectors.TryGetValue(sectorId, out var s) ? s.Name : sectorId;

    public string? ShiftOf(string employeeId) => _shiftOfEmployee.GetValueOrDefault(employeeId);

    public string ShiftName(string sectorId, string? shiftId)
        => shiftId is null ? "turno único" : Sectors[sectorId].Shifts.FirstOrDefault(t => t.Id == shiftId)?.Name ?? shiftId;

    public ScheduledCell? Cell(string employeeId, DateOnly date) => Cells.GetValueOrDefault((employeeId, date));

    public static bool IsRest(ScheduledCell? c) => c is { Kind: DayKind.Folga or DayKind.FolgaRetroativa };

    public static bool IsWork(ScheduledCell? c) => c is { Kind: DayKind.Trabalho };

    public bool IsAbsent(string employeeId, DateOnly d)
        => _absences.TryGetValue(employeeId, out var list) && list.Any(a => a.Start <= d && d <= a.End);

    public bool IsVacation(string employeeId, DateOnly d)
        => _absences.TryGetValue(employeeId, out var list) && list.Any(a => a.Kind == AbsenceKind.Ferias && a.Start <= d && d <= a.End);

    /// <summary>Dia sem expediente para o setor (feriado fechado ou dia fechado, geral ou do setor).</summary>
    public bool SectorClosed(string sectorId, DateOnly d)
        => (Request.SpecialDays ?? []).Any(s => s.Date == d && s.Mode == HolidayMode.SemExpediente && (s.SectorId is null || s.SectorId == sectorId));

    public bool IsOpen(EmployeeInput e, DateOnly d) => !IsAbsent(e.Id, d) && !SectorClosed(e.SectorId, d);

    /// <summary>Equipe reduzida no setor e dia; <c>null</c> se não houver. A quantidade pode vir nula (configuração incompleta).</summary>
    public SpecialDayInput? ReducedDay(string sectorId, DateOnly d)
    {
        var matches = (Request.SpecialDays ?? []).Where(s => s.Date == d && s.Mode == HolidayMode.EquipeReduzida && (s.SectorId is null || s.SectorId == sectorId)).ToList();
        return matches.FirstOrDefault(s => s.SectorId == sectorId) ?? matches.FirstOrDefault();
    }

    public StaffingOverride? OverrideFor(string sectorId, DateOnly d)
        => (Request.StaffingOverrides ?? []).FirstOrDefault(o => o.SectorId == sectorId && o.Date == d);

    public int WorkCount(string sectorId, DateOnly d)
        => BySector.TryGetValue(sectorId, out var list) ? list.Count(e => IsWork(Cell(e.Id, d))) : 0;

    // ---------- formatação ----------

    public static string Fmt(DateOnly d)
        => $"{d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} ({WeekdayNames[(int)d.DayOfWeek]})";

    public static string FmtPlain(DateOnly d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
