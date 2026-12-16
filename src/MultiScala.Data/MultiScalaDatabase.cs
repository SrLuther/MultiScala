using System.Globalization;
using Microsoft.Data.Sqlite;

namespace MultiScala.Data;

public static class DatabasePaths
{
    /// <summary>Banco do novo núcleo. Nunca é o banco antigo (multiscala.db) nem fica na pasta do executável.</summary>
    public static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiScala", "v2");
    public static string DefaultDatabase => Path.Combine(DefaultDirectory, "multiscala-v2.db");
    public static string LogDirectory => Path.Combine(DefaultDirectory, "logs");

    public static void EnsureSafe(string path)
    {
        var full = Path.GetFullPath(path);
        if (string.Equals(Path.GetFileName(full), "multiscala.db", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("O banco do sistema antigo não pode ser usado pelo novo núcleo.");
        var baseDir = Path.GetFullPath(AppContext.BaseDirectory);
        if (full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("O banco de dados não pode ficar na pasta do programa.");
    }

}

/// <summary>Conexão única com o banco local, criação do esquema (versão 1) e migração com backup prévio verificado.</summary>
public sealed partial class MultiScalaStore : IDisposable
{
    public const int CurrentSchemaVersion = 2;
    private readonly SqliteConnection _conn;
    private readonly object _sync = new();

    public string DatabasePath { get; }
    /// <summary>Preenchido quando uma migração gerou backup ao abrir.</summary>
    public string? MigrationBackupPath { get; private set; }
    public string CurrentUser { get; set; } = "Administrador";

    private MultiScalaStore(string path, SqliteConnection conn) { DatabasePath = path; _conn = conn; }

    /// <summary>Abre (ou cria, se não existir) o banco. Nunca sobrescreve um banco existente.</summary>
    public static MultiScalaStore Open(string? path = null)
    {
        path = Path.GetFullPath(path ?? DatabasePaths.DefaultDatabase);
        DatabasePaths.EnsureSafe(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var existed = File.Exists(path) && new FileInfo(path).Length > 0;
        var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, ForeignKeys = true }.ToString());
        conn.Open();
        var store = new MultiScalaStore(path, conn);
        try
        {
            var version = store.Scalar<long>("PRAGMA user_version");
            if (version > CurrentSchemaVersion)
                throw new InvalidOperationException($"O banco foi criado por uma versão mais nova do programa (esquema {version}).");
            if (version == 0)
            {
                if (existed) throw new InvalidOperationException("O arquivo existente não é um banco do MultiScala (versão 2) e não será alterado.");
                store.CreateSchema();
            }
            else if (version < CurrentSchemaVersion)
            {
                store.MigrationBackupPath = store.CreateVerifiedBackup();
                store.Migrate((int)version);
            }
        }
        catch { conn.Dispose(); throw; }
        return store;
    }

    public void Dispose() { lock (_sync) _conn.Dispose(); }

    private void CreateSchema()
    {
        lock (_sync)
        {
            using var tx = _conn.BeginTransaction();
            foreach (var stmt in SchemaV1.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                ExecInternal(stmt, tx);
            foreach (var step in Migrations)
                foreach (var stmt in step.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    ExecInternal(stmt, tx);
            ExecInternal($"PRAGMA user_version = {CurrentSchemaVersion}", tx);
            tx.Commit();
        }
        Audit("Banco criado", $"Esquema versão {CurrentSchemaVersion}.");
    }

    /// <summary>Etapas de migração: o índice 0 leva do esquema 1 ao 2, e assim por diante. Bancos novos aplicam todas.</summary>
    private static readonly string[] Migrations =
    [
        // 1 -> 2: ajuste inicial (dias do mês anterior informados antes da primeira escala)
        "CREATE TABLE InitialDays(EmployeeId INTEGER NOT NULL REFERENCES Employees(Id) ON DELETE CASCADE, Date TEXT NOT NULL, Kind TEXT NOT NULL, PRIMARY KEY(EmployeeId, Date))",
    ];

    private void Migrate(int from)
    {
        if (Migrations.Length != CurrentSchemaVersion - 1) throw new InvalidOperationException("Etapas de migração incompletas.");
        lock (_sync)
        {
            using var tx = _conn.BeginTransaction();
            for (var v = from; v < CurrentSchemaVersion; v++)
                foreach (var stmt in Migrations[v - 1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    ExecInternal(stmt, tx);
            ExecInternal($"PRAGMA user_version = {CurrentSchemaVersion}", tx);
            tx.Commit();
        }
        Audit("Banco atualizado", $"Esquema {from} -> {CurrentSchemaVersion}; cópia de segurança: {MigrationBackupPath}");
    }

    /// <summary>Cópia consistente do banco (API de backup do SQLite) conferida com integrity_check. Remove a cópia se falhar.</summary>
    public string CreateVerifiedBackup(string? directory = null)
    {
        directory ??= Path.Combine(Path.GetDirectoryName(DatabasePath)!, "backups");
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, $"multiscala-v2-{DateTime.Now:yyyyMMdd-HHmmss-fff}.db");
        lock (_sync)
        {
            using (var dest = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false }.ToString()))
            {
                dest.Open();
                _conn.BackupDatabase(dest);
            }
        }
        try
        {
            using var check = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false, Mode = SqliteOpenMode.ReadOnly }.ToString());
            check.Open();
            using var cmd = check.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check";
            var result = Convert.ToString(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            if (result != "ok") throw new InvalidOperationException($"A cópia de segurança não passou na verificação: {result}");
        }
        catch
        {
            try { File.Delete(target); } catch { /* melhor esforço */ }
            throw;
        }
        return target;
    }

    // ---- utilitários de acesso ----
    internal static SqliteParameter P(string name, object? value) => new(name, value switch
    {
        null => DBNull.Value,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime t => t.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
        bool b => b ? 1 : 0,
        Enum e => e.ToString(),
        _ => value
    });

    private int ExecInternal(string sql, SqliteTransaction? tx, params SqliteParameter[] ps)
    {
        using var cmd = _conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var p in ps) cmd.Parameters.Add(p);
        return cmd.ExecuteNonQuery();
    }

    internal int Exec(string sql, params SqliteParameter[] ps) { lock (_sync) return ExecInternal(sql, _tx, ps); }

    internal T Scalar<T>(string sql, params SqliteParameter[] ps)
    {
        lock (_sync)
        {
            using var cmd = _conn.CreateCommand();
            cmd.Transaction = _tx;
            cmd.CommandText = sql;
            foreach (var p in ps) cmd.Parameters.Add(p);
            var v = cmd.ExecuteScalar();
            if (v is null || v is DBNull) return default!;
            return (T)Convert.ChangeType(v, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), CultureInfo.InvariantCulture);
        }
    }

    internal long Insert(string sql, params SqliteParameter[] ps)
    {
        lock (_sync)
        {
            ExecInternal(sql, _tx, ps);
            using var cmd = _conn.CreateCommand();
            cmd.Transaction = _tx;
            cmd.CommandText = "SELECT last_insert_rowid()";
            return (long)cmd.ExecuteScalar()!;
        }
    }

    internal List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params SqliteParameter[] ps)
    {
        lock (_sync)
        {
            using var cmd = _conn.CreateCommand();
            cmd.Transaction = _tx;
            cmd.CommandText = sql;
            foreach (var p in ps) cmd.Parameters.Add(p);
            using var r = cmd.ExecuteReader();
            var list = new List<T>();
            while (r.Read()) list.Add(map(r));
            return list;
        }
    }

    private SqliteTransaction? _tx;

    /// <summary>Executa várias operações de forma atômica.</summary>
    public void InTransaction(Action work)
    {
        lock (_sync)
        {
            if (_tx is not null) { work(); return; }
            _tx = _conn.BeginTransaction();
            try { work(); _tx.Commit(); }
            catch { _tx.Rollback(); throw; }
            finally { _tx.Dispose(); _tx = null; }
        }
    }

    internal static DateOnly D(SqliteDataReader r, int i) => DateOnly.ParseExact(r.GetString(i), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    internal static DateOnly? DN(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : D(r, i);
    internal static long? LN(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt64(i);
    internal static int? IN(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);
    internal static string? SN(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    internal static DateTime T(SqliteDataReader r, int i) => DateTime.ParseExact(r.GetString(i), "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    internal static TEnum E<TEnum>(SqliteDataReader r, int i) where TEnum : struct, Enum => Enum.Parse<TEnum>(r.GetString(i));

    private const string SchemaV1 = """
CREATE TABLE Settings(Key TEXT PRIMARY KEY, Value TEXT NOT NULL);
CREATE TABLE Sectors(Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE COLLATE NOCASE, SundayHeadcount INTEGER NOT NULL DEFAULT 1 CHECK(SundayHeadcount >= 0), MaxSimultaneousVacations INTEGER NULL, AlternationMode TEXT NOT NULL DEFAULT 'Fixa', RotationOrder TEXT NOT NULL DEFAULT '');
CREATE TABLE Shifts(Id INTEGER PRIMARY KEY AUTOINCREMENT, SectorId INTEGER NOT NULL REFERENCES Sectors(Id) ON DELETE CASCADE, Name TEXT NOT NULL, MinCoverage INTEGER NOT NULL DEFAULT 1 CHECK(MinCoverage >= 0), SortOrder INTEGER NOT NULL DEFAULT 0);
CREATE TABLE OperationalGroups(Id INTEGER PRIMARY KEY AUTOINCREMENT, SectorId INTEGER NOT NULL REFERENCES Sectors(Id) ON DELETE CASCADE, Name TEXT NOT NULL, SortOrder INTEGER NOT NULL DEFAULT 0);
CREATE TABLE MonthlyGroupShifts(Year INTEGER NOT NULL, Month INTEGER NOT NULL, GroupId INTEGER NOT NULL REFERENCES OperationalGroups(Id) ON DELETE CASCADE, ShiftId INTEGER NOT NULL REFERENCES Shifts(Id) ON DELETE CASCADE, PRIMARY KEY(Year, Month, GroupId));
CREATE TABLE SundayTeams(Id INTEGER PRIMARY KEY AUTOINCREMENT, SectorId INTEGER NOT NULL REFERENCES Sectors(Id) ON DELETE CASCADE, Name TEXT NOT NULL, SortOrder INTEGER NOT NULL DEFAULT 0);
CREATE TABLE Employees(Id INTEGER PRIMARY KEY AUTOINCREMENT, SectorId INTEGER NOT NULL REFERENCES Sectors(Id) ON DELETE CASCADE, Name TEXT NOT NULL, Role TEXT NULL, GroupId INTEGER NULL REFERENCES OperationalGroups(Id) ON DELETE SET NULL, SundayTeamId INTEGER NULL REFERENCES SundayTeams(Id) ON DELETE SET NULL, RetroWeekStart TEXT NOT NULL, RetroDay INTEGER NOT NULL CHECK(RetroDay BETWEEN 1 AND 6), Active INTEGER NOT NULL DEFAULT 1);
CREATE TABLE SpecialAbsenceTypes(Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE COLLATE NOCASE, DaysGranted INTEGER NOT NULL CHECK(DaysGranted >= 1));
CREATE TABLE Absences(Id INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeId INTEGER NOT NULL REFERENCES Employees(Id) ON DELETE CASCADE, StartDate TEXT NOT NULL, EndDate TEXT NOT NULL, Kind TEXT NOT NULL, Label TEXT NULL, CHECK(EndDate >= StartDate));
CREATE TABLE SpecialDays(Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Name TEXT NOT NULL, Mode TEXT NOT NULL, SectorId INTEGER NULL REFERENCES Sectors(Id) ON DELETE CASCADE, ReducedHeadcount INTEGER NULL, Source TEXT NOT NULL DEFAULT 'manual');
CREATE TABLE PairRules(Id INTEGER PRIMARY KEY AUTOINCREMENT, Kind TEXT NOT NULL, EmployeeA INTEGER NOT NULL REFERENCES Employees(Id) ON DELETE CASCADE, EmployeeB INTEGER NOT NULL REFERENCES Employees(Id) ON DELETE CASCADE, CHECK(EmployeeA <> EmployeeB));
CREATE TABLE AuthorizedExceptions(Id INTEGER PRIMARY KEY AUTOINCREMENT, Year INTEGER NOT NULL, Month INTEGER NOT NULL, RuleCode TEXT NOT NULL, EmployeeId INTEGER NULL, Date TEXT NULL, SectorId INTEGER NULL, Justification TEXT NOT NULL CHECK(length(trim(Justification)) > 0), UserName TEXT NOT NULL, CreatedAt TEXT NOT NULL);
CREATE TABLE Schedules(Id INTEGER PRIMARY KEY AUTOINCREMENT, Year INTEGER NOT NULL, Month INTEGER NOT NULL, Status TEXT NOT NULL DEFAULT 'Rascunho', CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL, PublishedAt TEXT NULL, UNIQUE(Year, Month));
CREATE TABLE ScheduleCells(ScheduleId INTEGER NOT NULL REFERENCES Schedules(Id) ON DELETE CASCADE, EmployeeId INTEGER NOT NULL REFERENCES Employees(Id) ON DELETE CASCADE, Date TEXT NOT NULL, Kind TEXT NOT NULL, ShiftId INTEGER NULL, Flags INTEGER NOT NULL DEFAULT 0, Note TEXT NULL, RealizedKind TEXT NULL, PRIMARY KEY(ScheduleId, EmployeeId, Date));
CREATE TABLE InitialSectorState(SectorId INTEGER PRIMARY KEY REFERENCES Sectors(Id) ON DELETE CASCADE, LastSundayTeamId INTEGER NULL, LastReducedHolidayWorkers TEXT NOT NULL DEFAULT '');
CREATE TABLE InitialEmployeeState(EmployeeId INTEGER PRIMARY KEY REFERENCES Employees(Id) ON DELETE CASCADE, ConsecutiveWorkDays INTEGER NOT NULL DEFAULT 0, ConsecutiveSundays INTEGER NOT NULL DEFAULT 0, RecentSundays INTEGER NOT NULL DEFAULT 0, RecentSaturdaysOff INTEGER NOT NULL DEFAULT 0, ExtraSundaysOwed INTEGER NOT NULL DEFAULT 0);
CREATE TABLE AuditLog(Id INTEGER PRIMARY KEY AUTOINCREMENT, At TEXT NOT NULL, UserName TEXT NOT NULL, Action TEXT NOT NULL, Details TEXT NOT NULL);
CREATE INDEX IX_Employees_Sector ON Employees(SectorId);
CREATE INDEX IX_Absences_Employee ON Absences(EmployeeId);
CREATE INDEX IX_Cells_Date ON ScheduleCells(ScheduleId, Date);
""";

    /// <summary>Nomes das tabelas do esquema (para testes e diagnóstico).</summary>
    public IReadOnlyList<string> TableNames() =>
        Query("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name", r => r.GetString(0));

    public long SchemaVersion => Scalar<long>("PRAGMA user_version");
}

