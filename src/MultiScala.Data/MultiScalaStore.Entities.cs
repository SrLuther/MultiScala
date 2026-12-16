using System.Globalization;
using MultiScala.Scheduling;

namespace MultiScala.Data;

public sealed partial class MultiScalaStore
{
    // ---------- auditoria ----------
    public void Audit(string action, string details) =>
        Exec("INSERT INTO AuditLog(At, UserName, Action, Details) VALUES(@a,@u,@ac,@d)", P("@a", DateTime.Now), P("@u", CurrentUser), P("@ac", action), P("@d", details));

    public IReadOnlyList<AuditRow> ListAudit(int limit = 500) =>
        Query("SELECT Id, At, UserName, Action, Details FROM AuditLog ORDER BY Id DESC LIMIT @n", r => new AuditRow(r.GetInt64(0), T(r, 1), r.GetString(2), r.GetString(3), r.GetString(4)), P("@n", limit));

    // ---------- configurações e políticas ----------
    public string? GetSetting(string key) => Scalar<string?>("SELECT Value FROM Settings WHERE Key=@k", P("@k", key));

    private void PutSetting(string key, string value) =>
        Exec("INSERT INTO Settings(Key, Value) VALUES(@k,@v) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value", P("@k", key), P("@v", value));

    public void SetSetting(string key, string value, bool audit = true)
    {
        PutSetting(key, value);
        if (audit) Audit("Configuração alterada", $"{key} = {value}");
    }

    public string CompanyName => GetSetting("CompanyName") ?? "";
    public void SetCompanyName(string name) => SetSetting("CompanyName", name.Trim());

    public PolicySettings GetPolicies()
    {
        var d = new PolicySettings();
        bool B(string k, bool def) => GetSetting("Policy." + k) is { } v ? v == "1" : def;
        int? I(string k) => int.TryParse(GetSetting("Policy." + k), CultureInfo.InvariantCulture, out var n) ? n : null;
        return new PolicySettings(B("ClosedDayIsExtraRest", d.ClosedDayIsExtraRest), B("PartialWeekKeepsTwoRests", d.PartialWeekKeepsTwoRests),
            B("BalanceRestsAcrossShifts", d.BalanceRestsAcrossShifts), B("EnforceSundayTeamRotation", d.EnforceSundayTeamRotation),
            I("MaxConsecutiveWorkDays"), I("MaxConsecutiveSundays"), I("PreferredConsecutiveWorkDays"));
    }

    public void SavePolicies(PolicySettings p)
    {
        InTransaction(() =>
        {
            PutSetting("Policy.ClosedDayIsExtraRest", p.ClosedDayIsExtraRest ? "1" : "0");
            PutSetting("Policy.PartialWeekKeepsTwoRests", p.PartialWeekKeepsTwoRests ? "1" : "0");
            PutSetting("Policy.BalanceRestsAcrossShifts", p.BalanceRestsAcrossShifts ? "1" : "0");
            PutSetting("Policy.EnforceSundayTeamRotation", p.EnforceSundayTeamRotation ? "1" : "0");
            Exec("DELETE FROM Settings WHERE Key IN ('Policy.MaxConsecutiveWorkDays','Policy.MaxConsecutiveSundays','Policy.PreferredConsecutiveWorkDays')");
            if (p.MaxConsecutiveWorkDays is { } w) PutSetting("Policy.MaxConsecutiveWorkDays", w.ToString(CultureInfo.InvariantCulture));
            if (p.PreferredConsecutiveWorkDays is { } pw) PutSetting("Policy.PreferredConsecutiveWorkDays", pw.ToString(CultureInfo.InvariantCulture));
            if (p.MaxConsecutiveSundays is { } s) PutSetting("Policy.MaxConsecutiveSundays", s.ToString(CultureInfo.InvariantCulture));
            Audit("Políticas alteradas", p.ToString());
        });
    }

    // ---------- setores ----------
    private static SectorRow ReadSector(Microsoft.Data.Sqlite.SqliteDataReader r) => new(r.GetInt64(0), r.GetString(1), r.GetInt32(2), IN(r, 3),
        E<AlternationMode>(r, 4), r.GetString(5).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToList());

    public IReadOnlyList<SectorRow> ListSectors() =>
        Query("SELECT Id, Name, SundayHeadcount, MaxSimultaneousVacations, AlternationMode, RotationOrder FROM Sectors ORDER BY Name", ReadSector);

    public SectorRow? GetSector(long id) =>
        Query("SELECT Id, Name, SundayHeadcount, MaxSimultaneousVacations, AlternationMode, RotationOrder FROM Sectors WHERE Id=@i", ReadSector, P("@i", id)).FirstOrDefault();

    public long SaveSector(SectorRow s)
    {
        var order = string.Join(',', s.RotationOrder);
        long id = s.Id;
        InTransaction(() =>
        {
            if (s.Id == 0)
            {
                id = Insert("INSERT INTO Sectors(Name, SundayHeadcount, MaxSimultaneousVacations, AlternationMode, RotationOrder) VALUES(@n,@h,@v,@a,@o)",
                    P("@n", s.Name.Trim()), P("@h", s.SundayHeadcount), P("@v", s.MaxSimultaneousVacations), P("@a", s.Alternation), P("@o", order));
                Audit("Setor criado", s.Name);
            }
            else
            {
                Exec("UPDATE Sectors SET Name=@n, SundayHeadcount=@h, MaxSimultaneousVacations=@v, AlternationMode=@a, RotationOrder=@o WHERE Id=@i",
                    P("@n", s.Name.Trim()), P("@h", s.SundayHeadcount), P("@v", s.MaxSimultaneousVacations), P("@a", s.Alternation), P("@o", order), P("@i", s.Id));
                Audit("Setor alterado", $"{s.Name} (domingo: {s.SundayHeadcount}, férias simultâneas: {s.MaxSimultaneousVacations?.ToString() ?? "sem limite"}, alternância: {s.Alternation})");
            }
        });
        return id;
    }

    public void DeleteSector(long id)
    {
        var name = GetSector(id)?.Name ?? id.ToString(CultureInfo.InvariantCulture);
        Exec("DELETE FROM Sectors WHERE Id=@i", P("@i", id));
        Audit("Setor removido", name);
    }

    // ---------- turnos ----------
    public IReadOnlyList<ShiftRow> ListShifts(long? sectorId = null) =>
        Query("SELECT Id, SectorId, Name, MinCoverage, SortOrder FROM Shifts WHERE (@s IS NULL OR SectorId=@s) ORDER BY SectorId, SortOrder, Id",
            r => new ShiftRow(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4)), P("@s", sectorId));

    public long SaveShift(ShiftRow s)
    {
        long id = s.Id;
        InTransaction(() =>
        {
            if (s.Id == 0)
            {
                var order = s.SortOrder != 0 ? s.SortOrder : Scalar<int>("SELECT COALESCE(MAX(SortOrder),0)+1 FROM Shifts WHERE SectorId=@s", P("@s", s.SectorId));
                id = Insert("INSERT INTO Shifts(SectorId, Name, MinCoverage, SortOrder) VALUES(@s,@n,@m,@o)", P("@s", s.SectorId), P("@n", s.Name.Trim()), P("@m", s.MinCoverage), P("@o", order));
                Audit("Turno criado", $"{s.Name} (mínimo {s.MinCoverage})");
            }
            else
            {
                Exec("UPDATE Shifts SET Name=@n, MinCoverage=@m, SortOrder=@o WHERE Id=@i", P("@n", s.Name.Trim()), P("@m", s.MinCoverage), P("@o", s.SortOrder), P("@i", s.Id));
                Audit("Turno alterado", $"{s.Name} (mínimo {s.MinCoverage})");
            }
        });
        return id;
    }

    public void DeleteShift(long id)
    {
        Exec("DELETE FROM Shifts WHERE Id=@i", P("@i", id));
        Audit("Turno removido", $"#{id}");
    }

    // ---------- grupos operacionais ----------
    public IReadOnlyList<GroupRow> ListGroups(long? sectorId = null) =>
        Query("SELECT Id, SectorId, Name, SortOrder FROM OperationalGroups WHERE (@s IS NULL OR SectorId=@s) ORDER BY SectorId, SortOrder, Id",
            r => new GroupRow(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt32(3)), P("@s", sectorId));

    public long SaveGroup(GroupRow g)
    {
        long id = g.Id;
        InTransaction(() =>
        {
            if (g.Id == 0)
            {
                var order = Scalar<int>("SELECT COALESCE(MAX(SortOrder),0)+1 FROM OperationalGroups WHERE SectorId=@s", P("@s", g.SectorId));
                id = Insert("INSERT INTO OperationalGroups(SectorId, Name, SortOrder) VALUES(@s,@n,@o)", P("@s", g.SectorId), P("@n", g.Name.Trim()), P("@o", order));
                Audit("Grupo criado", g.Name);
            }
            else
            {
                Exec("UPDATE OperationalGroups SET Name=@n, SortOrder=@o WHERE Id=@i", P("@n", g.Name.Trim()), P("@o", g.SortOrder), P("@i", g.Id));
                Audit("Grupo alterado", g.Name);
            }
        });
        return id;
    }

    public void DeleteGroup(long id)
    {
        Exec("DELETE FROM OperationalGroups WHERE Id=@i", P("@i", id));
        Audit("Grupo removido", $"#{id}");
    }

    // ---------- disposição mensal grupo -> turno ----------
    public IReadOnlyDictionary<long, long> GetArrangement(int year, int month) =>
        Query("SELECT GroupId, ShiftId FROM MonthlyGroupShifts WHERE Year=@y AND Month=@m", r => (r.GetInt64(0), r.GetInt64(1)), P("@y", year), P("@m", month)).ToDictionary(x => x.Item1, x => x.Item2);

    /// <summary>Grava a disposição dos grupos de um setor no mês (substitui a anterior daquele setor).</summary>
    public void SaveArrangement(int year, int month, long sectorId, IReadOnlyDictionary<long, long> groupToShift)
    {
        InTransaction(() =>
        {
            Exec("DELETE FROM MonthlyGroupShifts WHERE Year=@y AND Month=@m AND GroupId IN (SELECT Id FROM OperationalGroups WHERE SectorId=@s)", P("@y", year), P("@m", month), P("@s", sectorId));
            foreach (var (g, s) in groupToShift)
                Exec("INSERT INTO MonthlyGroupShifts(Year, Month, GroupId, ShiftId) VALUES(@y,@m,@g,@s)", P("@y", year), P("@m", month), P("@g", g), P("@s", s));
            Audit("Disposição dos grupos alterada", $"{month:D2}/{year}, setor #{sectorId}: " + string.Join("; ", groupToShift.Select(kv => $"grupo #{kv.Key} -> turno #{kv.Value}")));
        });
    }

    // ---------- equipes dominicais ----------
    public IReadOnlyList<TeamRow> ListTeams(long? sectorId = null) =>
        Query("SELECT Id, SectorId, Name, SortOrder FROM SundayTeams WHERE (@s IS NULL OR SectorId=@s) ORDER BY SectorId, SortOrder, Id",
            r => new TeamRow(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetInt32(3)), P("@s", sectorId));

    public long SaveTeam(TeamRow t)
    {
        long id = t.Id;
        InTransaction(() =>
        {
            if (t.Id == 0)
            {
                var order = t.SortOrder != 0 ? t.SortOrder : Scalar<int>("SELECT COALESCE(MAX(SortOrder),0)+1 FROM SundayTeams WHERE SectorId=@s", P("@s", t.SectorId));
                id = Insert("INSERT INTO SundayTeams(SectorId, Name, SortOrder) VALUES(@s,@n,@o)", P("@s", t.SectorId), P("@n", t.Name.Trim()), P("@o", order));
                Audit("Equipe dominical criada", t.Name);
            }
            else
            {
                Exec("UPDATE SundayTeams SET Name=@n, SortOrder=@o WHERE Id=@i", P("@n", t.Name.Trim()), P("@o", t.SortOrder), P("@i", t.Id));
                Audit("Equipe dominical alterada", t.Name);
            }
        });
        return id;
    }

    public void DeleteTeam(long id)
    {
        Exec("DELETE FROM SundayTeams WHERE Id=@i", P("@i", id));
        Audit("Equipe dominical removida", $"#{id}");
    }

    // ---------- colaboradores ----------
    private static EmployeeRow ReadEmployee(Microsoft.Data.Sqlite.SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), SN(r, 3), LN(r, 4), LN(r, 5), D(r, 6), (DayOfWeek)r.GetInt32(7), r.GetInt32(8) == 1);

    private const string EmployeeCols = "Id, SectorId, Name, Role, GroupId, SundayTeamId, RetroWeekStart, RetroDay, Active";

    public IReadOnlyList<EmployeeRow> ListEmployees(bool activeOnly = false) =>
        Query($"SELECT {EmployeeCols} FROM Employees WHERE (@a=0 OR Active=1) ORDER BY SectorId, Name", ReadEmployee, P("@a", activeOnly));

    public EmployeeRow? GetEmployee(long id) => Query($"SELECT {EmployeeCols} FROM Employees WHERE Id=@i", ReadEmployee, P("@i", id)).FirstOrDefault();

    public long SaveEmployee(EmployeeRow e)
    {
        if ((int)e.RetroDay is < 1 or > 6) throw new ArgumentException("A folga retroativa deve cair de segunda a sábado.");
        if (e.RetroWeekStart.DayOfWeek != DayOfWeek.Sunday) throw new ArgumentException("A semana de referência deve começar em um domingo.");
        long id = e.Id;
        InTransaction(() =>
        {
            if (e.Id == 0)
            {
                id = Insert("INSERT INTO Employees(SectorId, Name, Role, GroupId, SundayTeamId, RetroWeekStart, RetroDay, Active) VALUES(@s,@n,@r,@g,@t,@w,@d,@a)",
                    P("@s", e.SectorId), P("@n", e.Name.Trim()), P("@r", e.Role), P("@g", e.GroupId), P("@t", e.SundayTeamId), P("@w", e.RetroWeekStart), P("@d", (int)e.RetroDay), P("@a", e.Active));
                Audit("Colaborador criado", e.Name);
            }
            else
            {
                Exec("UPDATE Employees SET SectorId=@s, Name=@n, Role=@r, GroupId=@g, SundayTeamId=@t, RetroWeekStart=@w, RetroDay=@d, Active=@a WHERE Id=@i",
                    P("@s", e.SectorId), P("@n", e.Name.Trim()), P("@r", e.Role), P("@g", e.GroupId), P("@t", e.SundayTeamId), P("@w", e.RetroWeekStart), P("@d", (int)e.RetroDay), P("@a", e.Active), P("@i", e.Id));
                Audit("Colaborador alterado", $"{e.Name} (ativo: {(e.Active ? "sim" : "não")})");
            }
        });
        return id;
    }

    public void DeleteEmployee(long id)
    {
        var name = GetEmployee(id)?.Name ?? $"#{id}";
        Exec("DELETE FROM Employees WHERE Id=@i", P("@i", id));
        Audit("Colaborador removido", name);
    }

    // ---------- tipos de ausência especial ----------
    public IReadOnlyList<SpecialAbsenceTypeRow> ListSpecialAbsenceTypes() =>
        Query("SELECT Id, Name, DaysGranted FROM SpecialAbsenceTypes ORDER BY Name", r => new SpecialAbsenceTypeRow(r.GetInt64(0), r.GetString(1), r.GetInt32(2)));

    public long SaveSpecialAbsenceType(SpecialAbsenceTypeRow t)
    {
        long id = t.Id;
        InTransaction(() =>
        {
            if (t.Id == 0) id = Insert("INSERT INTO SpecialAbsenceTypes(Name, DaysGranted) VALUES(@n,@d)", P("@n", t.Name.Trim()), P("@d", t.DaysGranted));
            else Exec("UPDATE SpecialAbsenceTypes SET Name=@n, DaysGranted=@d WHERE Id=@i", P("@n", t.Name.Trim()), P("@d", t.DaysGranted), P("@i", t.Id));
            Audit("Tipo de ausência especial salvo", $"{t.Name} ({t.DaysGranted} dias)");
        });
        return id;
    }

    public void DeleteSpecialAbsenceType(long id)
    {
        Exec("DELETE FROM SpecialAbsenceTypes WHERE Id=@i", P("@i", id));
        Audit("Tipo de ausência especial removido", $"#{id}");
    }

    // ---------- ausências ----------
    public IReadOnlyList<AbsenceRow> ListAbsences(long? employeeId = null) =>
        Query("SELECT Id, EmployeeId, StartDate, EndDate, Kind, Label FROM Absences WHERE (@e IS NULL OR EmployeeId=@e) ORDER BY StartDate",
            r => new AbsenceRow(r.GetInt64(0), r.GetInt64(1), D(r, 2), D(r, 3), E<AbsenceKind>(r, 4), SN(r, 5)), P("@e", employeeId));

    public long SaveAbsence(AbsenceRow a)
    {
        if (a.End < a.Start) throw new ArgumentException("O fim da ausência não pode ser antes do início.");
        long id = a.Id;
        InTransaction(() =>
        {
            if (a.Id == 0) id = Insert("INSERT INTO Absences(EmployeeId, StartDate, EndDate, Kind, Label) VALUES(@e,@s,@f,@k,@l)", P("@e", a.EmployeeId), P("@s", a.Start), P("@f", a.End), P("@k", a.Kind), P("@l", a.Label));
            else Exec("UPDATE Absences SET StartDate=@s, EndDate=@f, Kind=@k, Label=@l WHERE Id=@i", P("@s", a.Start), P("@f", a.End), P("@k", a.Kind), P("@l", a.Label), P("@i", a.Id));
            Audit("Ausência salva", $"{GetEmployee(a.EmployeeId)?.Name}: {a.Kind} de {a.Start:dd/MM/yyyy} a {a.End:dd/MM/yyyy}");
        });
        return id;
    }

    public void DeleteAbsence(long id)
    {
        Exec("DELETE FROM Absences WHERE Id=@i", P("@i", id));
        Audit("Ausência removida", $"#{id}");
    }

    // ---------- feriados e dias especiais ----------
    public IReadOnlyList<SpecialDayRow> ListSpecialDays(int? year = null) =>
        Query("SELECT Id, Date, Name, Mode, SectorId, ReducedHeadcount, Source FROM SpecialDays WHERE (@y IS NULL OR substr(Date,1,4)=@ys) ORDER BY Date",
            r => new SpecialDayRow(r.GetInt64(0), D(r, 1), r.GetString(2), E<HolidayMode>(r, 3), LN(r, 4), IN(r, 5), r.GetString(6)),
            P("@y", year), P("@ys", year?.ToString("D4", CultureInfo.InvariantCulture)));

    public long SaveSpecialDay(SpecialDayRow d)
    {
        long id = d.Id;
        InTransaction(() =>
        {
            if (d.Id == 0) id = Insert("INSERT INTO SpecialDays(Date, Name, Mode, SectorId, ReducedHeadcount, Source) VALUES(@d,@n,@m,@s,@r,@o)",
                P("@d", d.Date), P("@n", d.Name.Trim()), P("@m", d.Mode), P("@s", d.SectorId), P("@r", d.ReducedHeadcount), P("@o", d.Source));
            else Exec("UPDATE SpecialDays SET Date=@d, Name=@n, Mode=@m, SectorId=@s, ReducedHeadcount=@r, Source=@o WHERE Id=@i",
                P("@d", d.Date), P("@n", d.Name.Trim()), P("@m", d.Mode), P("@s", d.SectorId), P("@r", d.ReducedHeadcount), P("@o", d.Source), P("@i", d.Id));
            Audit("Feriado/dia especial salvo", $"{d.Date:dd/MM/yyyy} {d.Name}: {d.Mode}");
        });
        return id;
    }

    public void DeleteSpecialDay(long id)
    {
        Exec("DELETE FROM SpecialDays WHERE Id=@i", P("@i", id));
        Audit("Feriado/dia especial removido", $"#{id}");
    }

    // ---------- regras entre pessoas ----------
    public IReadOnlyList<PairRuleRow> ListPairRules() =>
        Query("SELECT Id, Kind, EmployeeA, EmployeeB FROM PairRules ORDER BY Id", r => new PairRuleRow(r.GetInt64(0), E<PairRuleKind>(r, 1), r.GetInt64(2), r.GetInt64(3)));

    public long SavePairRule(PairRuleRow p)
    {
        long id = p.Id;
        InTransaction(() =>
        {
            if (p.Id == 0) id = Insert("INSERT INTO PairRules(Kind, EmployeeA, EmployeeB) VALUES(@k,@a,@b)", P("@k", p.Kind), P("@a", p.EmployeeA), P("@b", p.EmployeeB));
            else Exec("UPDATE PairRules SET Kind=@k, EmployeeA=@a, EmployeeB=@b WHERE Id=@i", P("@k", p.Kind), P("@a", p.EmployeeA), P("@b", p.EmployeeB), P("@i", p.Id));
            Audit("Regra entre pessoas salva", $"{p.Kind}: #{p.EmployeeA} e #{p.EmployeeB}");
        });
        return id;
    }

    public void DeletePairRule(long id)
    {
        Exec("DELETE FROM PairRules WHERE Id=@i", P("@i", id));
        Audit("Regra entre pessoas removida", $"#{id}");
    }

    // ---------- exceções autorizadas ----------
    public IReadOnlyList<ExceptionRow> ListExceptions(int? year = null, int? month = null) =>
        Query("SELECT Id, Year, Month, RuleCode, EmployeeId, Date, SectorId, Justification, UserName, CreatedAt FROM AuthorizedExceptions WHERE (@y IS NULL OR Year=@y) AND (@m IS NULL OR Month=@m) ORDER BY Id",
            r => new ExceptionRow(r.GetInt64(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), LN(r, 4), DN(r, 5), LN(r, 6), r.GetString(7), r.GetString(8), T(r, 9)),
            P("@y", year), P("@m", month));

    /// <summary>Registra exceção pontual (apenas regras de nível 2; justificativa obrigatória) e grava auditoria.</summary>
    public long AddException(int year, int month, string ruleCode, long? employeeId, DateOnly? date, long? sectorId, string justification)
    {
        if (string.IsNullOrWhiteSpace(justification)) throw new ArgumentException("Informe a justificativa da exceção.");
        if (!RuleCatalog.IsAuthorizable(ruleCode) || RuleCatalog.LevelOf(ruleCode) != RuleLevel.Politica)
            throw new InvalidOperationException("Regras do sistema não admitem exceção.");
        long id = 0;
        InTransaction(() =>
        {
            id = Insert("INSERT INTO AuthorizedExceptions(Year, Month, RuleCode, EmployeeId, Date, SectorId, Justification, UserName, CreatedAt) VALUES(@y,@m,@r,@e,@d,@s,@j,@u,@c)",
                P("@y", year), P("@m", month), P("@r", ruleCode), P("@e", employeeId), P("@d", date), P("@s", sectorId), P("@j", justification.Trim()), P("@u", CurrentUser), P("@c", DateTime.Now));
            Audit("Exceção autorizada", $"{ruleCode} em {month:D2}/{year} (pessoa #{employeeId}, data {date:dd/MM/yyyy}, setor #{sectorId}): {justification.Trim()}");
        });
        return id;
    }

    public void DeleteException(long id)
    {
        Exec("DELETE FROM AuthorizedExceptions WHERE Id=@i", P("@i", id));
        Audit("Exceção removida", $"#{id}");
    }

    // ---------- estado inicial (continuidade) ----------
    /// <summary>Dias do ajuste inicial no intervalo (inclusive).</summary>
    public IReadOnlyList<InitialDayRow> ListInitialDays(DateOnly from, DateOnly to) =>
        Query("SELECT EmployeeId, Date, Kind FROM InitialDays WHERE Date >= @f AND Date <= @t ORDER BY EmployeeId, Date",
            r => new InitialDayRow(r.GetInt64(0), D(r, 1), E<InitialDayKind>(r, 2)), P("@f", from), P("@t", to));

    /// <summary>Substitui o ajuste inicial do intervalo pelos dias informados (dias não informados ficam livres para o motor).</summary>
    public void SaveInitialDays(DateOnly from, DateOnly to, IReadOnlyList<InitialDayRow> days)
    {
        if (days.Any(d => d.Date < from || d.Date > to)) throw new ArgumentException("Há dias fora do intervalo do ajuste inicial.", nameof(days));
        InTransaction(() =>
        {
            Exec("DELETE FROM InitialDays WHERE Date >= @f AND Date <= @t", P("@f", from), P("@t", to));
            foreach (var d in days)
                Exec("INSERT INTO InitialDays(EmployeeId, Date, Kind) VALUES(@e,@d,@k)", P("@e", d.EmployeeId), P("@d", d.Date), P("@k", d.Kind));
            Audit("Ajuste inicial salvo", $"{days.Count} dia(s) informados entre {from:dd/MM/yyyy} e {to:dd/MM/yyyy}");
        });
    }

    public SectorStateRow? GetSectorState(long sectorId) =>
        Query("SELECT SectorId, LastSundayTeamId, LastReducedHolidayWorkers FROM InitialSectorState WHERE SectorId=@s",
            r => new SectorStateRow(r.GetInt64(0), LN(r, 1), r.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToList()), P("@s", sectorId)).FirstOrDefault();

    public void SaveSectorState(SectorStateRow s)
    {
        InTransaction(() =>
        {
            Exec("INSERT INTO InitialSectorState(SectorId, LastSundayTeamId, LastReducedHolidayWorkers) VALUES(@s,@t,@w) ON CONFLICT(SectorId) DO UPDATE SET LastSundayTeamId=excluded.LastSundayTeamId, LastReducedHolidayWorkers=excluded.LastReducedHolidayWorkers",
                P("@s", s.SectorId), P("@t", s.LastSundayTeamId), P("@w", string.Join(',', s.LastReducedHolidayWorkers)));
            Audit("Situação inicial do setor alterada", $"setor #{s.SectorId}");
        });
    }

    public EmployeeStateRow? GetEmployeeState(long employeeId) =>
        Query("SELECT EmployeeId, ConsecutiveWorkDays, ConsecutiveSundays, RecentSundays, RecentSaturdaysOff, ExtraSundaysOwed FROM InitialEmployeeState WHERE EmployeeId=@e",
            r => new EmployeeStateRow(r.GetInt64(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5)), P("@e", employeeId)).FirstOrDefault();

    public IReadOnlyList<EmployeeStateRow> ListEmployeeStates() =>
        Query("SELECT EmployeeId, ConsecutiveWorkDays, ConsecutiveSundays, RecentSundays, RecentSaturdaysOff, ExtraSundaysOwed FROM InitialEmployeeState",
            r => new EmployeeStateRow(r.GetInt64(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5)));

    public IReadOnlyList<SectorStateRow> ListSectorStates() =>
        Query("SELECT SectorId, LastSundayTeamId, LastReducedHolidayWorkers FROM InitialSectorState",
            r => new SectorStateRow(r.GetInt64(0), LN(r, 1), r.GetString(2).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).ToList()));

    public void SaveEmployeeState(EmployeeStateRow s)
    {
        InTransaction(() =>
        {
            Exec("INSERT INTO InitialEmployeeState(EmployeeId, ConsecutiveWorkDays, ConsecutiveSundays, RecentSundays, RecentSaturdaysOff, ExtraSundaysOwed) VALUES(@e,@w,@s,@r,@o,@x) " +
                 "ON CONFLICT(EmployeeId) DO UPDATE SET ConsecutiveWorkDays=excluded.ConsecutiveWorkDays, ConsecutiveSundays=excluded.ConsecutiveSundays, RecentSundays=excluded.RecentSundays, RecentSaturdaysOff=excluded.RecentSaturdaysOff, ExtraSundaysOwed=excluded.ExtraSundaysOwed",
                P("@e", s.EmployeeId), P("@w", s.ConsecutiveWorkDays), P("@s", s.ConsecutiveSundays), P("@r", s.RecentSundays), P("@o", s.RecentSaturdaysOff), P("@x", s.ExtraSundaysOwed));
            Audit("Situação inicial do colaborador alterada", $"colaborador #{s.EmployeeId}");
        });
    }

    // ---------- escalas ----------
    private static ScheduleRow ReadSchedule(Microsoft.Data.Sqlite.SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt32(1), r.GetInt32(2), E<ScheduleStatus>(r, 3), T(r, 4), T(r, 5), r.IsDBNull(6) ? null : T(r, 6));

    public ScheduleRow? GetScheduleHeader(int year, int month) =>
        Query("SELECT Id, Year, Month, Status, CreatedAt, UpdatedAt, PublishedAt FROM Schedules WHERE Year=@y AND Month=@m", ReadSchedule, P("@y", year), P("@m", month)).FirstOrDefault();

    public ScheduleData? GetSchedule(int year, int month)
    {
        var h = GetScheduleHeader(year, month);
        if (h is null) return null;
        var realized = new Dictionary<(string, DateOnly), DayKind>();
        var cells = Query("SELECT EmployeeId, Date, Kind, ShiftId, Flags, Note, RealizedKind FROM ScheduleCells WHERE ScheduleId=@i ORDER BY EmployeeId, Date", r =>
        {
            var emp = r.GetInt64(0).ToString(CultureInfo.InvariantCulture);
            var date = D(r, 1);
            if (!r.IsDBNull(6)) realized[(emp, date)] = E<DayKind>(r, 6);
            return new ScheduledCell(emp, date, E<DayKind>(r, 2), r.IsDBNull(3) ? null : r.GetInt64(3).ToString(CultureInfo.InvariantCulture), (CellFlags)r.GetInt32(4), SN(r, 5));
        }, P("@i", h.Id));
        return new ScheduleData(h, cells, realized);
    }

    /// <summary>Todas as escalas existentes (cabeçalhos), mais recentes primeiro.</summary>
    public IReadOnlyList<ScheduleRow> ListSchedules() =>
        Query("SELECT Id, Year, Month, Status, CreatedAt, UpdatedAt, PublishedAt FROM Schedules ORDER BY Year DESC, Month DESC", ReadSchedule);

    /// <summary>Grava o rascunho do mês, substituindo as células. Falha se o mês já estiver publicado.</summary>
    public void SaveDraft(int year, int month, IReadOnlyList<ScheduledCell> cells, string auditAction, string details)
    {
        InTransaction(() =>
        {
            var h = GetScheduleHeader(year, month);
            long id;
            var now = DateTime.Now;
            if (h is null)
                id = Insert("INSERT INTO Schedules(Year, Month, Status, CreatedAt, UpdatedAt) VALUES(@y,@m,'Rascunho',@c,@c)", P("@y", year), P("@m", month), P("@c", now));
            else
            {
                if (h.Status == ScheduleStatus.Publicada) throw new InvalidOperationException("A escala publicada é somente leitura.");
                id = h.Id;
                Exec("UPDATE Schedules SET UpdatedAt=@u WHERE Id=@i", P("@u", now), P("@i", id));
            }
            // preserva o "realizado" já informado para células que continuam existindo
            var realized = Query("SELECT EmployeeId, Date, RealizedKind FROM ScheduleCells WHERE ScheduleId=@i AND RealizedKind IS NOT NULL", r => (r.GetInt64(0), r.GetString(1), r.GetString(2)), P("@i", id))
                .ToDictionary(x => (x.Item1.ToString(CultureInfo.InvariantCulture), x.Item2), x => x.Item3);
            Exec("DELETE FROM ScheduleCells WHERE ScheduleId=@i", P("@i", id));
            foreach (var c in cells)
            {
                realized.TryGetValue((c.EmployeeId, c.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), out var rk);
                Exec("INSERT INTO ScheduleCells(ScheduleId, EmployeeId, Date, Kind, ShiftId, Flags, Note, RealizedKind) VALUES(@s,@e,@d,@k,@sh,@f,@n,@r)",
                    P("@s", id), P("@e", long.Parse(c.EmployeeId, CultureInfo.InvariantCulture)), P("@d", c.Date), P("@k", c.Kind),
                    P("@sh", c.ShiftId is null ? null : long.Parse(c.ShiftId, CultureInfo.InvariantCulture)), P("@f", (int)c.Flags), P("@n", c.Note), P("@r", rk));
            }
            Audit(auditAction, $"{month:D2}/{year}: {details}");
        });
    }

    /// <summary>Marca (ou limpa, com null) o que foi realmente cumprido num dia. O realizado substitui o planejado na continuidade.</summary>
    public void SetRealized(int year, int month, long employeeId, DateOnly date, DayKind? realized)
    {
        var h = GetScheduleHeader(year, month) ?? throw new InvalidOperationException("Não há escala para este mês.");
        Exec("UPDATE ScheduleCells SET RealizedKind=@r WHERE ScheduleId=@s AND EmployeeId=@e AND Date=@d", P("@r", realized), P("@s", h.Id), P("@e", employeeId), P("@d", date));
        Audit("Realizado informado", $"{GetEmployee(employeeId)?.Name}, {date:dd/MM/yyyy}: {(realized?.ToString() ?? "igual ao planejado")}");
    }

    public void Publish(int year, int month)
    {
        var h = GetScheduleHeader(year, month) ?? throw new InvalidOperationException("Não há rascunho para publicar.");
        if (h.Status == ScheduleStatus.Publicada) return;
        InTransaction(() =>
        {
            Exec("UPDATE Schedules SET Status='Publicada', PublishedAt=@p, UpdatedAt=@p WHERE Id=@i", P("@p", DateTime.Now), P("@i", h.Id));
            Audit("Escala publicada", $"{month:D2}/{year}");
        });
    }

    /// <summary>Volta a escala publicada para rascunho (ação consciente, registrada na auditoria).</summary>
    public void ReopenAsDraft(int year, int month)
    {
        var h = GetScheduleHeader(year, month) ?? throw new InvalidOperationException("Não há escala neste mês.");
        InTransaction(() =>
        {
            Exec("UPDATE Schedules SET Status='Rascunho', PublishedAt=NULL, UpdatedAt=@p WHERE Id=@i", P("@p", DateTime.Now), P("@i", h.Id));
            Audit("Escala reaberta para edição", $"{month:D2}/{year}");
        });
    }
}
