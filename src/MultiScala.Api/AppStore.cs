using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MultiScala.Infrastructure;

namespace MultiScala.Api;

public sealed class AppStore(AppConfiguration configuration)
{
    private static readonly (string Id, string Name, string Abbreviation, string Description, bool BlocksWork, bool CountsAsOrdinaryDayOff, string Color)[] BuiltInAbsenceCategories =
    [
        ("ordinary_off", "Folga ordinária", "FO", "Folga regular contabilizada na regra 5×2.", true, true, "#3B82F6"),
        ("compensatory_off", "Folga compensatória", "FC", "Folga compensatória; confirme as regras aplicáveis antes de usar.", true, true, "#60A5FA"),
        ("special_off", "Folga especial", "FE", "Folga especial, com efeitos configuráveis.", true, true, "#93C5FD"),
        ("vacation", "Férias", "FER", "Período cadastrado de férias.", true, false, "#22C55E"),
        ("marriage_leave", "Licença por casamento", "LC", "Categoria configurável; não determina elegibilidade legal.", true, false, "#F472B6"),
        ("bereavement_leave", "Licença por falecimento", "LF", "Categoria configurável; não determina elegibilidade legal.", true, false, "#6B7280"),
        ("maternity_leave", "Licença-maternidade", "LM", "Categoria configurável; não determina elegibilidade legal.", true, false, "#EC4899"),
        ("paternity_leave", "Licença-paternidade", "LP", "Categoria configurável; não determina elegibilidade legal.", true, false, "#8B5CF6"),
        ("adoption_leave", "Licença por adoção", "LA", "Categoria configurável; não determina elegibilidade legal.", true, false, "#A78BFA"),
        ("medical_leave", "Afastamento médico", "AM", "Categoria configurável; mantenha informações clínicas privadas.", true, false, "#EF4444"),
        ("social_security_leave", "Afastamento previdenciário", "AP", "Categoria configurável; não determina elegibilidade legal.", true, false, "#F87171"),
        ("work_accident_leave", "Afastamento por acidente de trabalho", "AT", "Categoria configurável; mantenha informações sensíveis privadas.", true, false, "#DC2626"),
        ("blood_donation", "Doação voluntária de sangue", "DS", "Categoria configurável; verifique os requisitos aplicáveis.", true, false, "#F59E0B"),
        ("court_appearance", "Comparecimento judicial", "CJ", "Categoria configurável; verifique os requisitos aplicáveis.", true, false, "#D97706"),
        ("electoral_duty", "Alistamento eleitoral", "AE", "Categoria configurável; verifique os requisitos aplicáveis.", true, false, "#10B981"),
        ("military_duty", "Obrigação relacionada ao serviço militar", "SM", "Categoria configurável; verifique os requisitos aplicáveis.", true, false, "#059669"),
        ("preventive_exam", "Exame preventivo", "EP", "Categoria configurável; verifique os requisitos aplicáveis.", true, false, "#06B6D4"),
        ("family_accompaniment", "Acompanhamento familiar", "AF", "Categoria configurável; verifique os requisitos aplicáveis.", true, false, "#0891B2"),
        ("paid_leave", "Licença remunerada", "LR", "Categoria configurável; não determina elegibilidade legal.", true, false, "#7C3AED"),
        ("unpaid_leave", "Licença não remunerada", "LN", "Categoria configurável; não determina elegibilidade legal.", true, false, "#6D28D9"),
        ("justified_absence", "Ausência justificada", "AJ", "Categoria configurável; não determina efeitos legais.", true, false, "#F97316"),
        ("unjustified_absence", "Ausência injustificada", "AI", "Categoria configurável; não determina efeitos legais.", true, false, "#B45309"),
        ("additional_rest", "Descanso adicional", "DA", "Descanso adicional, com efeitos configuráveis.", true, true, "#14B8A6"),
        ("other", "Outros", "OUT", "Categoria personalizada configurável pelo administrador.", true, false, "#71717A"),
        ("leave", "Afastamento (legado)", "LEG", "Categoria legada mantida por compatibilidade.", true, false, "#78716C"),
        ("blocked", "Indisponibilidade (legado)", "IND", "Categoria legada mantida por compatibilidade.", true, false, "#374151"),
        ("preferred_off", "Folga preferencial (legado)", "FP", "Preferência legada de folga.", false, false, "#84CC16"),
        ("required_off", "Folga obrigatória (legado)", "FOB", "Folga obrigatória legada.", true, true, "#1D4ED8"),
        ("special_occurrence", "Ocorrência especial (legado)", "OEL", "Ocorrência especial legada.", false, false, "#0F766E")
    ];

    private static readonly string Schema = """
        PRAGMA foreign_keys = ON;
        CREATE TABLE IF NOT EXISTS users (
            id TEXT PRIMARY KEY, username TEXT NOT NULL COLLATE NOCASE UNIQUE,
            password_hash TEXT NOT NULL, role TEXT NOT NULL CHECK(role IN ('Master','Administrator')),
            active INTEGER NOT NULL DEFAULT 1, created_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS sessions (
            token_hash TEXT PRIMARY KEY, user_id TEXT NOT NULL REFERENCES users(id), expires_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS departments (
            id TEXT PRIMARY KEY, name TEXT NOT NULL COLLATE NOCASE UNIQUE, active INTEGER NOT NULL DEFAULT 1,
            contract_weekly_minutes INTEGER CHECK(contract_weekly_minutes BETWEEN 1 AND 10080)
        );
        CREATE TABLE IF NOT EXISTS sunday_groups (
            id TEXT PRIMARY KEY, name TEXT NOT NULL COLLATE NOCASE, department_id TEXT NOT NULL REFERENCES departments(id),
            sunday_workers INTEGER, UNIQUE(department_id,name)
        );
        CREATE TABLE IF NOT EXISTS employees (
            id TEXT PRIMARY KEY, name TEXT NOT NULL, department_id TEXT REFERENCES departments(id), group_id TEXT REFERENCES work_groups(id), subgroup_id TEXT REFERENCES subgroups(id),
            weekly_minutes INTEGER NOT NULL DEFAULT 2520 CHECK(weekly_minutes BETWEEN 0 AND 10080),
            active INTEGER NOT NULL DEFAULT 1, created_at TEXT NOT NULL,
            contract_weekly_minutes INTEGER CHECK(contract_weekly_minutes BETWEEN 1 AND 10080),
            employment_start_date TEXT, employment_end_date TEXT,
            sunday_group_id TEXT REFERENCES sunday_groups(id),
            CHECK(employment_start_date IS NULL OR employment_start_date GLOB '????-??-??'),
            CHECK(employment_end_date IS NULL OR employment_end_date GLOB '????-??-??'),
            CHECK(employment_start_date IS NULL OR employment_end_date IS NULL OR employment_start_date <= employment_end_date)
        );
        CREATE TABLE IF NOT EXISTS work_groups (
            id TEXT PRIMARY KEY, name TEXT NOT NULL, department_id TEXT NOT NULL REFERENCES departments(id),
            min_staff INTEGER, max_staff INTEGER, monthly_invert INTEGER NOT NULL DEFAULT 0 CHECK(monthly_invert IN (0,1)),
            shift_id TEXT, alternate_shift_id TEXT,
            contract_weekly_minutes INTEGER CHECK(contract_weekly_minutes BETWEEN 1 AND 10080),
            UNIQUE(department_id,name), CHECK(min_staff IS NULL OR min_staff >= 0), CHECK(max_staff IS NULL OR max_staff >= 0),
            CHECK(min_staff IS NULL OR max_staff IS NULL OR min_staff <= max_staff)
        );
        CREATE TABLE IF NOT EXISTS subgroups (
            id TEXT PRIMARY KEY, group_id TEXT NOT NULL REFERENCES work_groups(id) ON DELETE CASCADE,
            name TEXT NOT NULL, min_staff INTEGER, max_staff INTEGER, UNIQUE(group_id,name),
            CHECK(min_staff IS NULL OR min_staff >= 0), CHECK(max_staff IS NULL OR max_staff >= 0),
            CHECK(min_staff IS NULL OR max_staff IS NULL OR min_staff <= max_staff)
        );
        CREATE TABLE IF NOT EXISTS absence_categories (
            id TEXT PRIMARY KEY, name TEXT NOT NULL COLLATE NOCASE UNIQUE,
            abbreviation TEXT NOT NULL COLLATE NOCASE UNIQUE, description TEXT NOT NULL DEFAULT '', color TEXT NOT NULL DEFAULT '#64748B',
            is_active INTEGER NOT NULL DEFAULT 1 CHECK(is_active IN (0,1)), blocks_work INTEGER NOT NULL DEFAULT 1 CHECK(blocks_work IN (0,1)),
            counts_as_ordinary_day_off INTEGER NOT NULL DEFAULT 0 CHECK(counts_as_ordinary_day_off IN (0,1)),
            included_in_scheduled_hours INTEGER NOT NULL DEFAULT 0 CHECK(included_in_scheduled_hours IN (0,1)),
            affects_rotation INTEGER NOT NULL DEFAULT 0 CHECK(affects_rotation IN (0,1)),
            publicly_visible INTEGER NOT NULL DEFAULT 0 CHECK(publicly_visible IN (0,1)),
            public_note TEXT NOT NULL DEFAULT '', private_admin_note TEXT NOT NULL DEFAULT '', is_predefined INTEGER NOT NULL DEFAULT 0 CHECK(is_predefined IN (0,1))
        );
        CREATE TABLE IF NOT EXISTS availability_records (
            id TEXT PRIMARY KEY, employee_id TEXT NOT NULL REFERENCES employees(id), start_date TEXT NOT NULL,
            end_date TEXT NOT NULL, kind TEXT NOT NULL CHECK(kind IN ('vacation','leave','blocked','preferred_off','required_off','special_occurrence')),
            blocks_work INTEGER NOT NULL CHECK(blocks_work IN (0,1)), public_note TEXT NOT NULL DEFAULT '', category_id TEXT REFERENCES absence_categories(id), category_name_snapshot TEXT, private_admin_note TEXT NOT NULL DEFAULT '',
            included_in_scheduled_hours_snapshot INTEGER NOT NULL DEFAULT 0 CHECK(included_in_scheduled_hours_snapshot IN (0,1)), affects_rotation_snapshot INTEGER NOT NULL DEFAULT 0 CHECK(affects_rotation_snapshot IN (0,1)), publicly_visible_snapshot INTEGER NOT NULL DEFAULT 0 CHECK(publicly_visible_snapshot IN (0,1)), public_note_snapshot TEXT NOT NULL DEFAULT '',
            CHECK(start_date <= end_date)
        );
        CREATE TABLE IF NOT EXISTS holidays (
            id TEXT PRIMARY KEY, holiday_date TEXT NOT NULL, name TEXT NOT NULL,
            kind TEXT NOT NULL CHECK(kind IN ('national','state','municipal','optional','custom')),
            work_allowed INTEGER NOT NULL CHECK(work_allowed IN (0,1)), UNIQUE(holiday_date,name)
        );
        CREATE TABLE IF NOT EXISTS employee_constraints (
            id TEXT PRIMARY KEY, employee_id TEXT NOT NULL REFERENCES employees(id), related_employee_id TEXT NOT NULL REFERENCES employees(id),
            kind TEXT NOT NULL CHECK(kind IN ('must_not_work_together','must_work_together','cannot_share_day_off')), UNIQUE(employee_id,related_employee_id,kind),
            CHECK(employee_id <> related_employee_id)
        );
        CREATE TABLE IF NOT EXISTS employee_hours_exceptions (
            employee_id TEXT NOT NULL REFERENCES employees(id) ON DELETE CASCADE,
            exception_date TEXT NOT NULL CHECK(exception_date GLOB '????-??-??'),
            weekly_minutes INTEGER NOT NULL CHECK(weekly_minutes BETWEEN 1 AND 10080),
            PRIMARY KEY(employee_id,exception_date)
        );
        CREATE TABLE IF NOT EXISTS employee_retroactive_rest (
            employee_id TEXT PRIMARY KEY REFERENCES employees(id) ON DELETE CASCADE,
            enabled INTEGER NOT NULL CHECK(enabled IN (0,1)), reference_day INTEGER NOT NULL CHECK(reference_day BETWEEN 1 AND 6),
            reference_week_start TEXT NOT NULL, effective_from TEXT, effective_through TEXT, updated_at TEXT NOT NULL,
            CHECK(reference_week_start GLOB '????-??-??'), CHECK(effective_from IS NULL OR effective_from GLOB '????-??-??'),
            CHECK(effective_through IS NULL OR effective_through GLOB '????-??-??'),
            CHECK(effective_from IS NULL OR effective_through IS NULL OR effective_from <= effective_through)
        );
        CREATE TABLE IF NOT EXISTS scheduling_config (
            id INTEGER PRIMARY KEY CHECK(id=1), config_json TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS schedules (
            id TEXT PRIMARY KEY, year INTEGER NOT NULL, month INTEGER NOT NULL,
            department_id TEXT REFERENCES departments(id), status TEXT NOT NULL CHECK(status IN ('draft','published')),
            created_at TEXT NOT NULL, created_by TEXT NOT NULL REFERENCES users(id), published_at TEXT,
            is_closed INTEGER NOT NULL DEFAULT 0 CHECK(is_closed IN (0,1))
        );
        CREATE TABLE IF NOT EXISTS schedule_entries (
            id TEXT PRIMARY KEY, schedule_id TEXT NOT NULL REFERENCES schedules(id) ON DELETE CASCADE,
            employee_id TEXT NOT NULL REFERENCES employees(id), work_date TEXT NOT NULL,
            status TEXT NOT NULL CHECK(status IN ('work','off')),
            start_time TEXT, break_start_time TEXT, break_end_time TEXT, end_time TEXT, break_minutes INTEGER, scheduled_minutes INTEGER,
            is_locked INTEGER NOT NULL DEFAULT 0 CHECK(is_locked IN (0,1)), is_manual_anchor INTEGER NOT NULL DEFAULT 0 CHECK(is_manual_anchor IN (0,1)), shift_id TEXT NOT NULL DEFAULT 'default',
            occurrence_included_hours INTEGER NOT NULL DEFAULT 0 CHECK(occurrence_included_hours IN (0,1)), occurrence_affects_rotation INTEGER NOT NULL DEFAULT 0 CHECK(occurrence_affects_rotation IN (0,1)), public_occurrence_note TEXT NOT NULL DEFAULT '',
            UNIQUE(schedule_id, employee_id, work_date)
        );
        CREATE TABLE IF NOT EXISTS schedule_employees (
            schedule_id TEXT NOT NULL REFERENCES schedules(id) ON DELETE CASCADE,
            employee_id TEXT NOT NULL REFERENCES employees(id),
            PRIMARY KEY(schedule_id, employee_id)
        );
        CREATE TABLE IF NOT EXISTS schedule_proposals (
            schedule_id TEXT PRIMARY KEY REFERENCES schedules(id) ON DELETE CASCADE,
            source_schedule_id TEXT NOT NULL REFERENCES schedules(id),
            created_at TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS ix_employees_department ON employees(department_id, active);
        CREATE INDEX IF NOT EXISTS ix_schedules_period ON schedules(year, month, status);
        CREATE INDEX IF NOT EXISTS ix_schedules_active_drafts ON schedules(year, month, ifnull(department_id, ''), id) WHERE status='draft' AND is_closed=0;
        CREATE INDEX IF NOT EXISTS ix_entries_date ON schedule_entries(work_date);
        CREATE TABLE IF NOT EXISTS audit_events (
            id TEXT PRIMARY KEY, user_id TEXT, event_type TEXT NOT NULL, entity_id TEXT,
            created_at TEXT NOT NULL, details TEXT NOT NULL DEFAULT ''
        );
        """;

    public string DatabasePath => configuration.GetDatabasePath();

    public DatabasePreflightDto InspectDatabasePath(string? requestedPath)
    {
        if (string.IsNullOrWhiteSpace(requestedPath)) return new(false, false, null, "invalid_path");
        string path;
        try { path = Path.GetFullPath(requestedPath.Trim()); }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) { return new(false, false, null, "invalid_path"); }
        if (!File.Exists(path)) return new(false, false, null, "missing_file");
        try
        {
            using var access = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadOnly,
                Cache = SqliteCacheMode.Private,
                Pooling = false,
                DefaultTimeout = 2
            }.ToString());
            connection.Open();
            using (var timeout = connection.CreateCommand())
            {
                timeout.CommandText = "PRAGMA busy_timeout=2000";
                timeout.ExecuteNonQuery();
            }
            using (var integrity = connection.CreateCommand())
            {
                integrity.CommandText = "PRAGMA integrity_check";
                using var reader = integrity.ExecuteReader();
                if (!reader.Read() || !string.Equals(reader.GetString(0), "ok", StringComparison.OrdinalIgnoreCase))
                    return new(false, false, null, "integrity_failed");
            }
            using var versionCommand = connection.CreateCommand();
            versionCommand.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt32(versionCommand.ExecuteScalar(), CultureInfo.InvariantCulture);
            if (version > DatabaseSchemaVersion.Current) return new(false, false, version, "future_schema");
            if (version < 1) return new(false, false, version, "unsupported_schema");

            var requiredTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "users", "sessions", "settings", "departments", "employees", "work_groups", "subgroups",
                "availability_records", "holidays", "employee_constraints", "scheduling_config", "schedules",
                "schedule_entries", "audit_events"
            };
            using (var tables = connection.CreateCommand())
            {
                tables.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var reader = tables.ExecuteReader();
                while (reader.Read()) requiredTables.Remove(reader.GetString(0));
            }
            if (requiredTables.Count != 0) return new(false, false, version, "missing_required_tables");

            using (var schemaVersion = connection.CreateCommand())
            {
                schemaVersion.CommandText = "SELECT value FROM settings WHERE key='schema_version'";
                var stored = schemaVersion.ExecuteScalar() as string;
                if (stored is not null && (!int.TryParse(stored, NumberStyles.None, CultureInfo.InvariantCulture, out var storedVersion) || storedVersion != version))
                    return new(false, false, version, "schema_version_mismatch");
            }
            using var master = connection.CreateCommand();
            master.CommandText = "SELECT COUNT(*) FROM users WHERE role='Master'";
            var configured = Convert.ToInt64(master.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
            return new(true, configured, version, "valid");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            return new(false, false, null, "locked_or_unavailable");
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 11 or 26)
        {
            return new(false, false, null, "not_sqlite_or_corrupt");
        }
        catch (SqliteException)
        {
            return new(false, false, null, "locked_or_unavailable");
        }
        catch (IOException)
        {
            return new(false, false, null, "locked_or_unavailable");
        }
        catch (UnauthorizedAccessException)
        {
            return new(false, false, null, "locked_or_unavailable");
        }
    }

    public DatabaseSelectionDto SelectDatabaseDuringSetup(string requestedPath)
    {
        if (IsConfigured()) throw new InvalidOperationException("A seleção de banco sem autenticação só está disponível antes de uma conta Master estar configurada.");
        var preflight = InspectDatabasePath(requestedPath);
        if (!preflight.Valid) throw new ArgumentException($"O banco selecionado não passou pela validação ({preflight.Reason}).");
        var path = Path.GetFullPath(requestedPath.Trim());
        configuration.SaveDatabasePath(path);
        return new(true, preflight.Configured, preflight.UserVersion);
    }

    public DatabaseSelectionDto SelectDatabaseAsMaster(string requestedPath, AppUser actor)
    {
        if (actor.Role != "Master") throw new UnauthorizedAccessException("Somente o usuário Master pode selecionar outro banco.");
        var preflight = InspectDatabasePath(requestedPath);
        if (!preflight.Valid) throw new ArgumentException($"O banco selecionado não passou pela validação ({preflight.Reason}).");
        var targetPath = Path.GetFullPath(requestedPath.Trim());
        var previousPath = Path.GetFullPath(DatabasePath);
        if (string.Equals(targetPath, previousPath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            return new(true, preflight.Configured, preflight.UserVersion);

        // Save first, then commit audit + session revocation in the old database. If
        // that transaction fails, restore the previous path before reporting failure.
        configuration.SaveDatabasePath(targetPath);
        try
        {
            using var oldConnection = OpenAt(previousPath);
            using var transaction = oldConnection.BeginTransaction();
            Execute(oldConnection, transaction, "DELETE FROM sessions;");
            Audit(oldConnection, transaction, actor.Id, "database.selection_completed", "database", $"schema={preflight.UserVersion};configured={preflight.Configured.ToString().ToLowerInvariant()}");
            transaction.Commit();
        }
        catch
        {
            configuration.SaveDatabasePath(previousPath);
            throw;
        }
        return new(true, preflight.Configured, preflight.UserVersion);
    }

    private static SqliteConnection OpenAt(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWrite,
            Cache = SqliteCacheMode.Shared,
            DefaultTimeout = 5
        }.ToString());
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    private SqliteConnection Open()
    {
        var connection = OpenAt(DatabasePath);
        try
        {
            ApplyMigrations(connection);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void ApplyMigrations(SqliteConnection connection)
    {
        using var versionCommand = connection.CreateCommand();
        versionCommand.CommandText = "PRAGMA user_version";
        var version = Convert.ToInt32(versionCommand.ExecuteScalar());
        if (version > DatabaseSchemaVersion.Current) throw new InvalidOperationException("O banco foi criado por uma versão mais recente do MultiScala.");
        if (version >= 6)
        {
            var ready = version >= DatabaseSchemaVersion.Current && SchemaObjectExists(connection, "table", "employee_retroactive_rest") && SchemaObjectExists(connection, "table", "schedule_proposals") &&
                SchemaObjectExists(connection, "table", "absence_categories") &&
                !SchemaObjectExists(connection, "index", "ux_schedules_one_draft") &&
                ColumnExists(connection, null, "work_groups", "shift_id") && ColumnExists(connection, null, "schedule_entries", "shift_id") && ColumnExists(connection, null, "schedule_entries", "is_manual_anchor") &&
                ColumnExists(connection, null, "availability_records", "category_id") && ColumnExists(connection, null, "availability_records", "category_name_snapshot") && ColumnExists(connection, null, "availability_records", "private_admin_note") && ColumnExists(connection, null, "availability_records", "public_note_snapshot") && ColumnExists(connection, null, "schedule_entries", "public_occurrence_note") &&
                ColumnExists(connection, null, "employees", "contract_weekly_minutes") && ColumnExists(connection, null, "employees", "employment_start_date") && ColumnExists(connection, null, "employees", "employment_end_date") &&
                ColumnExists(connection, null, "departments", "contract_weekly_minutes") && ColumnExists(connection, null, "work_groups", "contract_weekly_minutes") &&
                ColumnExists(connection, null, "holidays", "department_id") && ColumnExists(connection, null, "holidays", "is_active") &&
                ColumnExists(connection, null, "holidays", "required_workers") && ColumnExists(connection, null, "holidays", "maximum_workers") && ColumnExists(connection, null, "holidays", "special_start_time") &&
                ColumnExists(connection, null, "holidays", "special_end_time") && ColumnExists(connection, null, "holidays", "special_break_minutes") && SchemaObjectExists(connection, "table", "schedule_holiday_snapshots") &&
                ColumnExists(connection, null, "schedule_holiday_snapshots", "holiday_name") && ColumnExists(connection, null, "schedule_holiday_snapshots", "holiday_kind") &&
                SchemaObjectExists(connection, "table", "sunday_groups") && ColumnExists(connection, null, "employees", "sunday_group_id");
            if (ready) return;
            using var proposalTransaction = connection.BeginTransaction();
            Execute(connection, proposalTransaction, "CREATE TABLE IF NOT EXISTS schedule_proposals(schedule_id TEXT PRIMARY KEY REFERENCES schedules(id) ON DELETE CASCADE,source_schedule_id TEXT NOT NULL REFERENCES schedules(id),created_at TEXT NOT NULL);");
            Execute(connection, proposalTransaction, "DROP INDEX IF EXISTS ux_schedules_one_draft;");
            Execute(connection, proposalTransaction, "CREATE INDEX IF NOT EXISTS ix_schedules_active_drafts ON schedules(year,month,ifnull(department_id,''),id) WHERE status='draft' AND is_closed=0;");
            if (!ColumnExists(connection, proposalTransaction, "work_groups", "shift_id")) Execute(connection, proposalTransaction, "ALTER TABLE work_groups ADD COLUMN shift_id TEXT;");
            if (!ColumnExists(connection, proposalTransaction, "work_groups", "alternate_shift_id")) Execute(connection, proposalTransaction, "ALTER TABLE work_groups ADD COLUMN alternate_shift_id TEXT;");
            if (!ColumnExists(connection, proposalTransaction, "schedule_entries", "shift_id")) Execute(connection, proposalTransaction, "ALTER TABLE schedule_entries ADD COLUMN shift_id TEXT NOT NULL DEFAULT 'default';");
            ExecuteSchema8(connection, proposalTransaction);
            ExecuteSchema9(connection, proposalTransaction);
            ExecuteSchema10(connection, proposalTransaction);
            ExecuteSchema11(connection, proposalTransaction);
            ExecuteSchema12(connection, proposalTransaction);
            ExecuteSchema13(connection, proposalTransaction);
            ExecuteSchema14(connection, proposalTransaction);
            ExecuteSchema15(connection, proposalTransaction);
            ExecuteSchema16(connection, proposalTransaction);
            ExecuteSchema17(connection, proposalTransaction);
            ExecuteSchema18(connection, proposalTransaction);
            Execute(connection, proposalTransaction, $"PRAGMA user_version = {DatabaseSchemaVersion.Current};");
            Execute(connection, proposalTransaction, "INSERT OR REPLACE INTO settings(key,value) VALUES('schema_version',$version);", ("$version", DatabaseSchemaVersion.Current.ToString(CultureInfo.InvariantCulture)));
            proposalTransaction.Commit();
            return;
        }

        using var transaction = connection.BeginTransaction();
        if (version < 2)
        {
            Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS schedule_employees (schedule_id TEXT NOT NULL REFERENCES schedules(id) ON DELETE CASCADE, employee_id TEXT NOT NULL REFERENCES employees(id), PRIMARY KEY(schedule_id,employee_id));");
            Execute(connection, transaction, "INSERT OR IGNORE INTO schedule_employees(schedule_id,employee_id) SELECT DISTINCT schedule_id,employee_id FROM schedule_entries;");
        }
        if (!ColumnExists(connection, transaction, "schedules", "is_closed"))
            Execute(connection, transaction, "ALTER TABLE schedules ADD COLUMN is_closed INTEGER NOT NULL DEFAULT 0 CHECK(is_closed IN (0,1));");
        Execute(connection, transaction, "DROP INDEX IF EXISTS ux_schedules_one_draft;");
        Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS ix_schedules_active_drafts ON schedules(year,month,ifnull(department_id,''),id) WHERE status='draft' AND is_closed=0;");
        Execute(connection, transaction, Schema); if (!ColumnExists(connection, transaction, "employees", "group_id")) Execute(connection, transaction, "ALTER TABLE employees ADD COLUMN group_id TEXT REFERENCES work_groups(id);");
        if (!ColumnExists(connection, transaction, "employees", "subgroup_id")) Execute(connection, transaction, "ALTER TABLE employees ADD COLUMN subgroup_id TEXT REFERENCES subgroups(id);");
        if (!ColumnExists(connection, transaction, "schedule_entries", "start_time")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN start_time TEXT;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "break_start_time")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN break_start_time TEXT;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "break_end_time")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN break_end_time TEXT;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "end_time")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN end_time TEXT;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "break_minutes")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN break_minutes INTEGER;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "scheduled_minutes")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN scheduled_minutes INTEGER;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "is_locked")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN is_locked INTEGER NOT NULL DEFAULT 0 CHECK(is_locked IN (0,1));");
        Execute(connection, transaction, "CREATE TABLE availability_records_v5 (id TEXT PRIMARY KEY,employee_id TEXT NOT NULL REFERENCES employees(id),start_date TEXT NOT NULL,end_date TEXT NOT NULL,kind TEXT NOT NULL CHECK(kind IN ('vacation','leave','blocked','preferred_off','required_off','special_occurrence')),blocks_work INTEGER NOT NULL CHECK(blocks_work IN (0,1)),public_note TEXT NOT NULL DEFAULT '',CHECK(start_date <= end_date));");
        Execute(connection, transaction, "INSERT INTO availability_records_v5(id,employee_id,start_date,end_date,kind,blocks_work,public_note) SELECT id,employee_id,start_date,end_date,kind,blocks_work,public_note FROM availability_records;");
        Execute(connection, transaction, "DROP TABLE availability_records;");
        Execute(connection, transaction, "ALTER TABLE availability_records_v5 RENAME TO availability_records;");
        Execute(connection, transaction, "PRAGMA user_version = 5;");
        Execute(connection, transaction, "INSERT OR REPLACE INTO settings(key,value) VALUES('schema_version','5');");
        Execute(connection, transaction, "CREATE TABLE employee_constraints_v6 (id TEXT PRIMARY KEY,employee_id TEXT NOT NULL REFERENCES employees(id),related_employee_id TEXT NOT NULL REFERENCES employees(id),kind TEXT NOT NULL CHECK(kind IN ('must_not_work_together','must_work_together','cannot_share_day_off')),UNIQUE(employee_id,related_employee_id,kind),CHECK(employee_id <> related_employee_id));");
        Execute(connection, transaction, "INSERT INTO employee_constraints_v6(id,employee_id,related_employee_id,kind) SELECT id,employee_id,related_employee_id,kind FROM employee_constraints;");
        Execute(connection, transaction, "DROP TABLE employee_constraints;");
        Execute(connection, transaction, "ALTER TABLE employee_constraints_v6 RENAME TO employee_constraints;");
        Execute(connection, transaction, "PRAGMA user_version = 6;");
        Execute(connection, transaction, "INSERT OR REPLACE INTO settings(key,value) VALUES('schema_version','6');");
        if (!ColumnExists(connection, transaction, "work_groups", "shift_id")) Execute(connection, transaction, "ALTER TABLE work_groups ADD COLUMN shift_id TEXT;");
        if (!ColumnExists(connection, transaction, "work_groups", "alternate_shift_id")) Execute(connection, transaction, "ALTER TABLE work_groups ADD COLUMN alternate_shift_id TEXT;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "shift_id")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN shift_id TEXT NOT NULL DEFAULT 'default';");
        Execute(connection, transaction, "PRAGMA user_version = 7;");
        Execute(connection, transaction, "INSERT OR REPLACE INTO settings(key,value) VALUES('schema_version','7');");
        ExecuteSchema8(connection, transaction);
        ExecuteSchema9(connection, transaction);
        ExecuteSchema10(connection, transaction);
        ExecuteSchema11(connection, transaction);
        ExecuteSchema12(connection, transaction);
        ExecuteSchema13(connection, transaction);
        ExecuteSchema14(connection, transaction);
        ExecuteSchema15(connection, transaction);
        ExecuteSchema16(connection, transaction);
        ExecuteSchema17(connection, transaction);
        ExecuteSchema18(connection, transaction);
        Execute(connection, transaction, $"PRAGMA user_version = {DatabaseSchemaVersion.Current};");
        Execute(connection, transaction, "INSERT OR REPLACE INTO settings(key,value) VALUES('schema_version',$version);", ("$version", DatabaseSchemaVersion.Current.ToString(CultureInfo.InvariantCulture)));
        transaction.Commit();
    }

    private static void ExecuteSchema14(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!ColumnExists(connection, transaction, "schedule_entries", "occurrence_abbreviation"))
            Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN occurrence_abbreviation TEXT NOT NULL DEFAULT '';");
        if (!ColumnExists(connection, transaction, "schedule_entries", "occurrence_color"))
            Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN occurrence_color TEXT NOT NULL DEFAULT '';");
        Execute(connection, transaction, "UPDATE schedule_entries SET occurrence_abbreviation=COALESCE((SELECT ac.abbreviation FROM availability_records ar JOIN absence_categories ac ON ac.id=ar.category_id WHERE ar.employee_id=schedule_entries.employee_id AND ar.start_date<=schedule_entries.work_date AND ar.end_date>=schedule_entries.work_date AND ar.publicly_visible_snapshot=1 AND ac.abbreviation<>'' ORDER BY ar.start_date LIMIT 1),''),occurrence_color=COALESCE((SELECT ac.color FROM availability_records ar JOIN absence_categories ac ON ac.id=ar.category_id WHERE ar.employee_id=schedule_entries.employee_id AND ar.start_date<=schedule_entries.work_date AND ar.end_date>=schedule_entries.work_date AND ar.publicly_visible_snapshot=1 AND ac.color<>'' ORDER BY ar.start_date LIMIT 1),'');");
    }

    private static void ExecuteSchema16(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!ColumnExists(connection, transaction, "work_groups", "sync_schedules"))
            Execute(connection, transaction, "ALTER TABLE work_groups ADD COLUMN sync_schedules INTEGER NOT NULL DEFAULT 0 CHECK(sync_schedules IN (0,1));");
    }

    private static void ExecuteSchema17(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!ColumnExists(connection, transaction, "subgroups", "sync_sunday"))
            Execute(connection, transaction, "ALTER TABLE subgroups ADD COLUMN sync_sunday INTEGER NOT NULL DEFAULT 0 CHECK(sync_sunday IN (0,1));");
    }

    private static void ExecuteSchema18(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!SchemaObjectExists(connection, "table", "sunday_groups"))
            Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS sunday_groups(id TEXT PRIMARY KEY,name TEXT NOT NULL COLLATE NOCASE,department_id TEXT NOT NULL REFERENCES departments(id),sunday_workers INTEGER,UNIQUE(department_id,name));");
        if (!ColumnExists(connection, transaction, "employees", "sunday_group_id"))
            Execute(connection, transaction, "ALTER TABLE employees ADD COLUMN sunday_group_id TEXT REFERENCES sunday_groups(id);");
    }

    private static void ExecuteSchema15(SqliteConnection connection, SqliteTransaction transaction) =>
        Execute(connection, transaction, @"UPDATE absence_categories SET color = CASE abbreviation
            WHEN 'FO'  THEN '#3B82F6' WHEN 'FC'  THEN '#60A5FA' WHEN 'FE'  THEN '#93C5FD'
            WHEN 'FER' THEN '#22C55E' WHEN 'LC'  THEN '#F472B6' WHEN 'LF'  THEN '#6B7280'
            WHEN 'LM'  THEN '#EC4899' WHEN 'LP'  THEN '#8B5CF6' WHEN 'LA'  THEN '#A78BFA'
            WHEN 'AM'  THEN '#EF4444' WHEN 'AP'  THEN '#F87171' WHEN 'AT'  THEN '#DC2626'
            WHEN 'DS'  THEN '#F59E0B' WHEN 'CJ'  THEN '#D97706' WHEN 'AE'  THEN '#10B981'
            WHEN 'SM'  THEN '#059669' WHEN 'EP'  THEN '#06B6D4' WHEN 'AF'  THEN '#0891B2'
            WHEN 'LR'  THEN '#7C3AED' WHEN 'LN'  THEN '#6D28D9' WHEN 'AJ'  THEN '#F97316'
            WHEN 'AI'  THEN '#B45309' WHEN 'DA'  THEN '#14B8A6' WHEN 'OUT' THEN '#71717A'
            WHEN 'LEG' THEN '#78716C' WHEN 'IND' THEN '#374151' WHEN 'FP'  THEN '#84CC16'
            WHEN 'FOB' THEN '#1D4ED8' WHEN 'OEL' THEN '#0F766E'
            ELSE color END WHERE is_predefined=1;");

    private static void ExecuteSchema9(SqliteConnection connection, SqliteTransaction transaction) =>
        Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS employee_retroactive_rest (employee_id TEXT PRIMARY KEY REFERENCES employees(id) ON DELETE CASCADE,enabled INTEGER NOT NULL CHECK(enabled IN (0,1)),reference_day INTEGER NOT NULL CHECK(reference_day BETWEEN 1 AND 6),reference_week_start TEXT NOT NULL,effective_from TEXT,effective_through TEXT,updated_at TEXT NOT NULL,CHECK(reference_week_start GLOB '????-??-??'),CHECK(effective_from IS NULL OR effective_from GLOB '????-??-??'),CHECK(effective_through IS NULL OR effective_through GLOB '????-??-??'),CHECK(effective_from IS NULL OR effective_through IS NULL OR effective_from <= effective_through));");

    private static void ExecuteSchema10(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!ColumnExists(connection, transaction, "schedule_entries", "is_manual_anchor"))
            Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN is_manual_anchor INTEGER NOT NULL DEFAULT 0 CHECK(is_manual_anchor IN (0,1));");
    }

    private static void ExecuteSchema11(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS employee_hours_exceptions(employee_id TEXT NOT NULL REFERENCES employees(id) ON DELETE CASCADE,exception_date TEXT NOT NULL CHECK(exception_date GLOB '????-??-??'),weekly_minutes INTEGER NOT NULL CHECK(weekly_minutes BETWEEN 1 AND 10080),PRIMARY KEY(employee_id,exception_date));");
        if (!ColumnExists(connection, transaction, "departments", "contract_weekly_minutes")) Execute(connection, transaction, "ALTER TABLE departments ADD COLUMN contract_weekly_minutes INTEGER CHECK(contract_weekly_minutes BETWEEN 1 AND 10080);");
        if (!ColumnExists(connection, transaction, "work_groups", "contract_weekly_minutes")) Execute(connection, transaction, "ALTER TABLE work_groups ADD COLUMN contract_weekly_minutes INTEGER CHECK(contract_weekly_minutes BETWEEN 1 AND 10080);");
        if (!ColumnExists(connection, transaction, "employees", "contract_weekly_minutes"))
        {
            Execute(connection, transaction, "ALTER TABLE employees ADD COLUMN contract_weekly_minutes INTEGER CHECK(contract_weekly_minutes BETWEEN 1 AND 10080);");
            // Preserve the effective contract value of existing employees as their explicit individual setting.
            Execute(connection, transaction, "UPDATE employees SET contract_weekly_minutes=weekly_minutes;");
        }
        if (!ColumnExists(connection, transaction, "employees", "employment_start_date")) Execute(connection, transaction, "ALTER TABLE employees ADD COLUMN employment_start_date TEXT;");
        if (!ColumnExists(connection, transaction, "employees", "employment_end_date")) Execute(connection, transaction, "ALTER TABLE employees ADD COLUMN employment_end_date TEXT;");
    }

    private static void ExecuteSchema12(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!ColumnExists(connection, transaction, "availability_records", "included_in_scheduled_hours_snapshot")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN included_in_scheduled_hours_snapshot INTEGER NOT NULL DEFAULT 0 CHECK(included_in_scheduled_hours_snapshot IN (0,1));");
        if (!ColumnExists(connection, transaction, "availability_records", "affects_rotation_snapshot")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN affects_rotation_snapshot INTEGER NOT NULL DEFAULT 0 CHECK(affects_rotation_snapshot IN (0,1));");
        if (!ColumnExists(connection, transaction, "availability_records", "publicly_visible_snapshot")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN publicly_visible_snapshot INTEGER NOT NULL DEFAULT 0 CHECK(publicly_visible_snapshot IN (0,1));");
        if (!ColumnExists(connection, transaction, "availability_records", "public_note_snapshot")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN public_note_snapshot TEXT NOT NULL DEFAULT ''; ");
        Execute(connection, transaction, "UPDATE availability_records SET included_in_scheduled_hours_snapshot=COALESCE((SELECT included_in_scheduled_hours FROM absence_categories c WHERE c.id=availability_records.category_id),0),affects_rotation_snapshot=COALESCE((SELECT affects_rotation FROM absence_categories c WHERE c.id=availability_records.category_id),0),publicly_visible_snapshot=COALESCE((SELECT publicly_visible FROM absence_categories c WHERE c.id=availability_records.category_id),0),public_note_snapshot=CASE WHEN COALESCE((SELECT publicly_visible FROM absence_categories c WHERE c.id=availability_records.category_id),0)=1 THEN COALESCE(NULLIF(availability_records.public_note,''),(SELECT public_note FROM absence_categories c WHERE c.id=availability_records.category_id),'') ELSE '' END;");
        if (!ColumnExists(connection, transaction, "schedule_entries", "occurrence_included_hours")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN occurrence_included_hours INTEGER NOT NULL DEFAULT 0 CHECK(occurrence_included_hours IN (0,1));");
        if (!ColumnExists(connection, transaction, "schedule_entries", "occurrence_affects_rotation")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN occurrence_affects_rotation INTEGER NOT NULL DEFAULT 0 CHECK(occurrence_affects_rotation IN (0,1));");
        if (!ColumnExists(connection, transaction, "schedule_entries", "public_occurrence_note")) Execute(connection, transaction, "ALTER TABLE schedule_entries ADD COLUMN public_occurrence_note TEXT NOT NULL DEFAULT ''; ");
        Execute(connection, transaction, "UPDATE schedule_entries SET occurrence_included_hours=COALESCE((SELECT MAX(a.included_in_scheduled_hours_snapshot) FROM availability_records a WHERE a.employee_id=schedule_entries.employee_id AND a.start_date<=schedule_entries.work_date AND a.end_date>=schedule_entries.work_date),0),occurrence_affects_rotation=COALESCE((SELECT MAX(a.affects_rotation_snapshot) FROM availability_records a WHERE a.employee_id=schedule_entries.employee_id AND a.start_date<=schedule_entries.work_date AND a.end_date>=schedule_entries.work_date),0),public_occurrence_note=COALESCE((SELECT group_concat(a.public_note_snapshot,'; ') FROM availability_records a WHERE a.employee_id=schedule_entries.employee_id AND a.start_date<=schedule_entries.work_date AND a.end_date>=schedule_entries.work_date AND a.publicly_visible_snapshot=1 AND a.public_note_snapshot<>''),'');");
    }

    private static void ExecuteSchema13(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (ColumnExists(connection, transaction, "holidays", "department_id") && ColumnExists(connection, transaction, "holidays", "is_active"))
        {
            if (!ColumnExists(connection, transaction, "holidays", "required_workers")) Execute(connection, transaction, "ALTER TABLE holidays ADD COLUMN required_workers INTEGER CHECK(required_workers BETWEEN 0 AND 10000);");
            if (!ColumnExists(connection, transaction, "holidays", "maximum_workers")) Execute(connection, transaction, "ALTER TABLE holidays ADD COLUMN maximum_workers INTEGER CHECK(maximum_workers BETWEEN 0 AND 10000);");
            if (!ColumnExists(connection, transaction, "holidays", "special_start_time")) Execute(connection, transaction, "ALTER TABLE holidays ADD COLUMN special_start_time TEXT;");
            if (!ColumnExists(connection, transaction, "holidays", "special_end_time")) Execute(connection, transaction, "ALTER TABLE holidays ADD COLUMN special_end_time TEXT;");
            if (!ColumnExists(connection, transaction, "holidays", "special_break_minutes")) Execute(connection, transaction, "ALTER TABLE holidays ADD COLUMN special_break_minutes INTEGER CHECK(special_break_minutes BETWEEN 0 AND 1440);");
            Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS schedule_holiday_snapshots(schedule_id TEXT NOT NULL REFERENCES schedules(id) ON DELETE CASCADE,holiday_date TEXT NOT NULL,is_holiday INTEGER NOT NULL CHECK(is_holiday IN (0,1)),work_allowed INTEGER,required_workers INTEGER,maximum_workers INTEGER,special_start_time TEXT,special_end_time TEXT,special_break_minutes INTEGER,holiday_name TEXT,holiday_kind TEXT,PRIMARY KEY(schedule_id,holiday_date));");
            if (!ColumnExists(connection, transaction, "schedule_holiday_snapshots", "holiday_name")) Execute(connection, transaction, "ALTER TABLE schedule_holiday_snapshots ADD COLUMN holiday_name TEXT;");
            if (!ColumnExists(connection, transaction, "schedule_holiday_snapshots", "holiday_kind")) Execute(connection, transaction, "ALTER TABLE schedule_holiday_snapshots ADD COLUMN holiday_kind TEXT;");
            Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS ix_holidays_scope_date_active ON holidays(department_id,holiday_date,is_active);");
            Execute(connection, transaction, "DROP INDEX IF EXISTS ux_holidays_global_date_name;");
            Execute(connection, transaction, "DROP INDEX IF EXISTS ux_holidays_sector_date_name;");
            Execute(connection, transaction, "CREATE UNIQUE INDEX ux_holidays_global_date_name ON holidays(holiday_date,name) WHERE department_id IS NULL AND is_active=1;");
            Execute(connection, transaction, "CREATE UNIQUE INDEX ux_holidays_sector_date_name ON holidays(holiday_date,name,department_id) WHERE department_id IS NOT NULL AND is_active=1;");
            return;
        }
        Execute(connection, transaction, "DROP TABLE IF EXISTS holidays_v13;");
        Execute(connection, transaction, "CREATE TABLE holidays_v13 (id TEXT PRIMARY KEY,holiday_date TEXT NOT NULL,name TEXT NOT NULL,kind TEXT NOT NULL CHECK(kind IN ('national','state','municipal','optional','custom')),work_allowed INTEGER NOT NULL CHECK(work_allowed IN (0,1)),department_id TEXT REFERENCES departments(id) ON DELETE CASCADE,is_active INTEGER NOT NULL DEFAULT 1 CHECK(is_active IN (0,1)),required_workers INTEGER CHECK(required_workers BETWEEN 0 AND 10000),maximum_workers INTEGER CHECK(maximum_workers BETWEEN 0 AND 10000),special_start_time TEXT,special_end_time TEXT,special_break_minutes INTEGER CHECK(special_break_minutes BETWEEN 0 AND 1440),CHECK(maximum_workers IS NULL OR required_workers IS NULL OR maximum_workers>=required_workers),CHECK((special_start_time IS NULL AND special_end_time IS NULL) OR (special_start_time GLOB '[0-2][0-9]:[0-5][0-9]' AND special_end_time GLOB '[0-2][0-9]:[0-5][0-9]')));");
        Execute(connection, transaction, "INSERT INTO holidays_v13(id,holiday_date,name,kind,work_allowed,department_id,is_active) SELECT id,holiday_date,name,kind,work_allowed,NULL,1 FROM holidays;");
        Execute(connection, transaction, "DROP TABLE holidays;");
        Execute(connection, transaction, "ALTER TABLE holidays_v13 RENAME TO holidays;");
        Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS ix_holidays_scope_date_active ON holidays(department_id,holiday_date,is_active);");
        Execute(connection, transaction, "CREATE UNIQUE INDEX IF NOT EXISTS ux_holidays_global_date_name ON holidays(holiday_date,name) WHERE department_id IS NULL AND is_active=1;");
        Execute(connection, transaction, "CREATE UNIQUE INDEX IF NOT EXISTS ux_holidays_sector_date_name ON holidays(holiday_date,name,department_id) WHERE department_id IS NOT NULL AND is_active=1;");
        Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS schedule_holiday_snapshots(schedule_id TEXT NOT NULL REFERENCES schedules(id) ON DELETE CASCADE,holiday_date TEXT NOT NULL,is_holiday INTEGER NOT NULL CHECK(is_holiday IN (0,1)),work_allowed INTEGER,required_workers INTEGER,maximum_workers INTEGER,special_start_time TEXT,special_end_time TEXT,special_break_minutes INTEGER,holiday_name TEXT,holiday_kind TEXT,PRIMARY KEY(schedule_id,holiday_date));");
    }

    private static void ExecuteSchema8(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, "CREATE TABLE IF NOT EXISTS absence_categories (id TEXT PRIMARY KEY,name TEXT NOT NULL COLLATE NOCASE UNIQUE,abbreviation TEXT NOT NULL COLLATE NOCASE UNIQUE,description TEXT NOT NULL DEFAULT '',color TEXT NOT NULL DEFAULT '#64748B',is_active INTEGER NOT NULL DEFAULT 1 CHECK(is_active IN (0,1)),blocks_work INTEGER NOT NULL DEFAULT 1 CHECK(blocks_work IN (0,1)),counts_as_ordinary_day_off INTEGER NOT NULL DEFAULT 0 CHECK(counts_as_ordinary_day_off IN (0,1)),included_in_scheduled_hours INTEGER NOT NULL DEFAULT 0 CHECK(included_in_scheduled_hours IN (0,1)),affects_rotation INTEGER NOT NULL DEFAULT 0 CHECK(affects_rotation IN (0,1)),publicly_visible INTEGER NOT NULL DEFAULT 0 CHECK(publicly_visible IN (0,1)),public_note TEXT NOT NULL DEFAULT '',private_admin_note TEXT NOT NULL DEFAULT '',is_predefined INTEGER NOT NULL DEFAULT 0 CHECK(is_predefined IN (0,1)));");
        if (!ColumnExists(connection, transaction, "availability_records", "category_id")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN category_id TEXT REFERENCES absence_categories(id);");
        if (!ColumnExists(connection, transaction, "availability_records", "category_name_snapshot")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN category_name_snapshot TEXT;");
        if (!ColumnExists(connection, transaction, "availability_records", "private_admin_note")) Execute(connection, transaction, "ALTER TABLE availability_records ADD COLUMN private_admin_note TEXT NOT NULL DEFAULT '';");
        SeedAbsenceCategories(connection, transaction);
    }

    private static void SeedAbsenceCategories(SqliteConnection connection, SqliteTransaction transaction)
    {
        foreach (var category in BuiltInAbsenceCategories)
            Execute(connection, transaction,
                "INSERT OR IGNORE INTO absence_categories(id,name,abbreviation,description,color,is_active,blocks_work,counts_as_ordinary_day_off,included_in_scheduled_hours,affects_rotation,publicly_visible,public_note,private_admin_note,is_predefined) VALUES($id,$name,$abbr,$description,$color,1,$blocks,$ordinary,0,0,0,'','',1);",
                ("$id", category.Id), ("$name", category.Name), ("$abbr", category.Abbreviation), ("$description", category.Description),
                ("$color", category.Color), ("$blocks", category.BlocksWork ? 1 : 0), ("$ordinary", category.CountsAsOrdinaryDayOff ? 1 : 0));
    }

    private static bool ColumnExists(SqliteConnection connection, SqliteTransaction? transaction, string table, string column)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA table_info({table})";
        using var reader = command.ExecuteReader();
        while (reader.Read())
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool SchemaObjectExists(SqliteConnection connection, string type, string name)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type=$type AND name=$name LIMIT 1";
        command.Parameters.AddWithValue("$type", type);
        command.Parameters.AddWithValue("$name", name);
        return command.ExecuteScalar() is not null;
    }

    private static SchedulingConfigDto DefaultSchedulingConfig => new(2520, 2, 504, null, null, [], [], [], []);

    private static SchedulingConfigDto NormalizeSchedulingConfig(SchedulingConfigDto? config) => config is null
        ? DefaultSchedulingConfig
        : config with { DailyStaffing = config.DailyStaffing ?? [], Shifts = config.Shifts ?? [], ShiftExceptions = config.ShiftExceptions ?? [], RestDayRules = config.RestDayRules ?? [] };

    private static SchedulingConfigDto ReadSchedulingConfig(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT config_json FROM scheduling_config WHERE id=1";
        var json = command.ExecuteScalar() as string;
        return NormalizeSchedulingConfig(json is null ? null : JsonSerializer.Deserialize<SchedulingConfigDto>(json));
    }

    private static HashSet<DateOnly> GetUnavailableDates(SqliteConnection connection, SqliteTransaction? transaction, string employeeId, string? departmentId, DateOnly from, DateOnly through, bool includeCurrentHolidayPolicy = true)
    {
        var blocked = new HashSet<DateOnly>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "SELECT start_date,end_date FROM availability_records WHERE employee_id=$employee AND blocks_work=1 AND kind!='preferred_off' AND start_date<=$through AND end_date>=$from";
            command.Parameters.AddWithValue("$employee", employeeId);
            command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var start = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var end = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                for (var date = start < from ? from : start; date <= end && date <= through; date = date.AddDays(1)) blocked.Add(date);
            }
        }
        if (includeCurrentHolidayPolicy) using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "SELECT h.holiday_date FROM holidays h WHERE h.work_allowed=0 AND h.is_active=1 AND h.holiday_date BETWEEN $from AND $through AND (h.department_id IS NULL OR h.department_id=$department) AND (h.department_id IS NOT NULL OR NOT EXISTS(SELECT 1 FROM holidays scoped WHERE scoped.department_id=$department AND scoped.holiday_date=h.holiday_date AND scoped.is_active=1))";
            command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var reader = command.ExecuteReader();
            while (reader.Read()) blocked.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        return blocked;
    }

    private static HashSet<DateOnly> GetNonWorkingHolidayDates(SqliteConnection connection, SqliteTransaction? transaction, string? departmentId, DateOnly from, DateOnly through)
    {
        var dates = new HashSet<DateOnly>();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT h.holiday_date FROM holidays h WHERE h.work_allowed=0 AND h.is_active=1 AND h.holiday_date BETWEEN $from AND $through AND (h.department_id IS NULL OR h.department_id=$department) AND (h.department_id IS NOT NULL OR NOT EXISTS(SELECT 1 FROM holidays scoped WHERE scoped.department_id=$department AND scoped.holiday_date=h.holiday_date AND scoped.is_active=1))";
        command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var reader = command.ExecuteReader();
        while (reader.Read()) dates.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        return dates;
    }

    private static HashSet<DateOnly> GetPreferredOffDates(SqliteConnection connection, SqliteTransaction? transaction, string employeeId, DateOnly from, DateOnly through)
    {
        var dates = new HashSet<DateOnly>();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT start_date,end_date FROM availability_records WHERE employee_id=$employee AND kind IN ('preferred_off','required_off') AND start_date<=$through AND end_date>=$from";
        command.Parameters.AddWithValue("$employee", employeeId);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var start = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var end = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            for (var date = start < from ? from : start; date <= end && date <= through; date = date.AddDays(1)) dates.Add(date);
        }
        return dates;
    }

    private void EnsureDepartmentById(string id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM departments WHERE id=$id AND active=1";
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteScalar() is null) throw new ArgumentException("Setor não encontrado ou inativo.");
    }

    private static object? Scalar(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return command.ExecuteScalar();
    }

    private static void ValidateStaffBounds(int? minStaff, int? maxStaff)
    {
        if (minStaff is < 0 or > 10000 || maxStaff is < 0 or > 10000 || (minStaff.HasValue && maxStaff.HasValue && minStaff > maxStaff))
            throw new ArgumentException("Limites de equipe devem ser não negativos e o mínimo não pode superar o máximo.");
    }

    private static void ValidateIsoDate(string value, string label)
    {
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ArgumentException($"Informe {label} no formato yyyy-MM-dd.");
    }

    private static void ValidateAvailability(AvailabilityRequest request)
    {
        ValidateIsoDate(request.StartDate, "uma data inicial");
        ValidateIsoDate(request.EndDate, "uma data final");
        if (request.StartDate.CompareTo(request.EndDate) > 0) throw new ArgumentException("A data inicial não pode ser posterior à final.");
        if (request.Kind is not ("vacation" or "leave" or "blocked" or "preferred_off" or "required_off" or "special_occurrence")) throw new ArgumentException("Tipo de indisponibilidade inválido.");
        if (request.CategoryId is null && request.Kind is ("vacation" or "leave" or "blocked" or "required_off") && !request.BlocksWork) throw new ArgumentException("Férias, afastamentos, bloqueios e folgas obrigatórias devem impedir a escalação para trabalho.");
        if (request.PublicNote?.Length > 240) throw new ArgumentException("A observação pública pode conter no máximo 240 caracteres.");
        if (request.PrivateAdminNote?.Length > 500) throw new ArgumentException("A observação administrativa pode conter no máximo 500 caracteres.");
    }

    private static void ValidateAbsenceCategory(AbsenceCategoryRequest request)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        ValidateName(request.Name, 100, "categoria de ausência");
        if (string.IsNullOrWhiteSpace(request.Abbreviation) || request.Abbreviation.Trim().Length > 12 || request.Abbreviation.Any(char.IsControl))
            throw new ArgumentException("A sigla da categoria deve conter de 1 a 12 caracteres válidos.");
        if (request.Description is null) throw new ArgumentException("Informe a descrição da categoria.");
        if (request.Description.Length > 500) throw new ArgumentException("A descrição da categoria pode conter no máximo 500 caracteres.");
        if (string.IsNullOrWhiteSpace(request.Color) || request.Color.Length != 7 || request.Color[0] != '#' || !request.Color.AsSpan(1).ToString().All(Uri.IsHexDigit))
            throw new ArgumentException("A cor deve usar o formato hexadecimal #RRGGBB.");
        if (request.PublicNote?.Length > 500 || request.PrivateAdminNote?.Length > 500)
            throw new ArgumentException("As observações da categoria podem conter no máximo 500 caracteres.");
        if (request.CountsAsOrdinaryDayOff && !request.BlocksWork)
            throw new ArgumentException("Uma categoria que conta como folga ordinária também deve impedir trabalho.");
    }

    private static void ValidateHoliday(HolidayRequest request)
    {
        ValidateIsoDate(request.Date, "a data do feriado");
        ValidateName(request.Name, 160, "nome do feriado");
        if (request.Kind is not ("national" or "state" or "municipal" or "optional" or "custom")) throw new ArgumentException("Categoria de feriado inválida.");
    }

    private sealed record EffectiveHoliday(string Name, string Kind, bool WorkAllowed, int? RequiredWorkers, int? MaximumWorkers, string? StartTime, string? EndTime, int? BreakMinutes);

    private static void ValidateHolidayOverrides(HolidayRequest request)
    {
        if (request.RequiredWorkers is < 0 or > 10000 || request.MaximumWorkers is < 0 or > 10000 || request.MaximumWorkers.HasValue && !request.RequiredWorkers.HasValue || request.RequiredWorkers.HasValue && request.MaximumWorkers.HasValue && request.MaximumWorkers < request.RequiredWorkers)
            throw new ArgumentException("Dimensionamento especial inválido; informe mínimo e máximo coerentes.");
        if ((request.SpecialStartTime is null) != (request.SpecialEndTime is null)) throw new ArgumentException("Informe início e fim do expediente especial juntos.");
        if (request.SpecialStartTime is not null)
        {
            if (!TimeOnly.TryParseExact(request.SpecialStartTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) || !TimeOnly.TryParseExact(request.SpecialEndTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) || start >= end)
                throw new ArgumentException("Horas especiais inválidas; use HH:mm com fim posterior ao início.");
            if (request.SpecialBreakMinutes is < 0 || request.SpecialBreakMinutes > (int)(end - start).TotalMinutes) throw new ArgumentException("Intervalo especial excede a duração do expediente.");
        }
        else if (request.SpecialBreakMinutes.HasValue) throw new ArgumentException("Informe o intervalo somente junto com o expediente especial.");
        if (!request.WorkAllowed && (request.RequiredWorkers.HasValue || request.SpecialStartTime is not null)) throw new ArgumentException("Feriado fechado não pode definir expediente ou dimensionamento de trabalho.");
    }

    private static Dictionary<DateOnly, EffectiveHoliday> GetEffectiveHolidays(SqliteConnection connection, SqliteTransaction? transaction, string? departmentId, DateOnly from, DateOnly through)
    {
        var result = new Dictionary<DateOnly, EffectiveHoliday>();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT holiday_date,name,kind,work_allowed,required_workers,maximum_workers,special_start_time,special_end_time,special_break_minutes,department_id FROM holidays WHERE is_active=1 AND holiday_date BETWEEN $from AND $through AND (department_id IS NULL OR department_id=$department) ORDER BY CASE WHEN department_id IS NULL THEN 0 ELSE 1 END";
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (departmentId is null && !reader.IsDBNull(9)) continue;
            result[DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture)] = new(
                reader.GetString(1), reader.GetString(2), reader.GetInt64(3) == 1, reader.IsDBNull(4) ? null : reader.GetInt32(4), reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetInt32(8));
        }
        return result;
    }

    private static Dictionary<DateOnly, EffectiveHoliday> GetHolidayPoliciesForSchedule(SqliteConnection connection, SqliteTransaction? transaction, string scheduleId, string? departmentId, DateOnly from, DateOnly through)
    {
        using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = "SELECT COUNT(*) FROM schedule_holiday_snapshots WHERE schedule_id=$schedule";
        exists.Parameters.AddWithValue("$schedule", scheduleId);
        if (Convert.ToInt64(exists.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            return GetEffectiveHolidays(connection, transaction, departmentId, from, through);
        var result = new Dictionary<DateOnly, EffectiveHoliday>();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT holiday_date,holiday_name,holiday_kind,work_allowed,required_workers,maximum_workers,special_start_time,special_end_time,special_break_minutes FROM schedule_holiday_snapshots WHERE schedule_id=$schedule AND is_holiday=1 AND holiday_date BETWEEN $from AND $through";
        command.Parameters.AddWithValue("$schedule", scheduleId);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$through", through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var reader = command.ExecuteReader();
        while (reader.Read()) result[DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture)] = new(
            reader.GetString(1), reader.GetString(2), reader.GetInt64(3) == 1, reader.IsDBNull(4) ? null : reader.GetInt32(4), reader.IsDBNull(5) ? null : reader.GetInt32(5),
            reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetInt32(8));
        return result;
    }

    private static bool HolidayScopeOccupied(SqliteConnection connection, SqliteTransaction transaction, string date, string? departmentId, string? excludeId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT 1 FROM holidays WHERE holiday_date=$date AND department_id IS $department AND is_active=1 AND ($exclude IS NULL OR id<>$exclude) LIMIT 1";
        command.Parameters.AddWithValue("$date", date);
        command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("$exclude", (object?)excludeId ?? DBNull.Value);
        return command.ExecuteScalar() is not null;
    }

    private static int ValidateShift(int dayOfWeek, string startValue, string endValue, int breakMinutes, string? breakStartValue, string? breakEndValue)
    {
        if (dayOfWeek is < 0 or > 6 || !TimeOnly.TryParseExact(startValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) || !TimeOnly.TryParseExact(endValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end) || start >= end || breakMinutes is < 0 or > 1440)
            throw new ArgumentException("Horário inválido. Use dia 0–6, HH:mm e término posterior ao início.");
        var elapsed = (int)(end - start).TotalMinutes;
        if (breakStartValue is null && breakEndValue is null)
        {
            if (breakMinutes > elapsed) throw new ArgumentException("O intervalo não pode superar a duração do turno.");
            return elapsed - breakMinutes;
        }
        if (breakStartValue is null || breakEndValue is null || !TimeOnly.TryParseExact(breakStartValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var breakStart) || !TimeOnly.TryParseExact(breakEndValue, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var breakEnd) || breakStart < start || breakEnd <= breakStart || breakEnd > end)
            throw new ArgumentException("Informe ambos os horários de intervalo dentro do turno.");
        var actualBreak = (int)(breakEnd - breakStart).TotalMinutes;
        if (breakMinutes != 0 && breakMinutes != actualBreak) throw new ArgumentException("A duração do intervalo não corresponde aos horários informados.");
        return elapsed - actualBreak;
    }

    private static string NormalizeShiftId(string? shiftId) => string.IsNullOrWhiteSpace(shiftId) ? "default" : shiftId.Trim();


    private static ShiftRuleDto? ResolveShift(SchedulingConfigDto config, DateOnly date, string? requestedShiftId = null)
    {
        var shiftId = NormalizeShiftId(requestedShiftId);
        var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var exception = config.ShiftExceptions?.LastOrDefault(item => item.Date == dateText && NormalizeShiftId(item.ShiftId) == shiftId);
        if (exception is not null) return new((int)date.DayOfWeek, exception.StartTime, exception.EndTime, exception.BreakMinutes, exception.BreakStartTime, exception.BreakEndTime, shiftId, exception.Name);
        return config.Shifts.FirstOrDefault(item => item.DayOfWeek == (int)date.DayOfWeek && NormalizeShiftId(item.ShiftId) == shiftId);
    }

    private static string EffectiveGroupShiftId(bool monthlyInvert, string? shiftId, string? alternateShiftId, int month)
    {
        var primary = NormalizeShiftId(shiftId);
        if (!monthlyInvert || shiftId is null && alternateShiftId is null) return primary;
        var alternate = NormalizeShiftId(alternateShiftId);
        if (primary == "default" || alternate == "default" || primary == alternate)
            throw new InvalidOperationException("Um grupo com inversão mensal precisa de dois identificadores de turno diferentes e configurados.");
        return month % 2 == 0 ? alternate : primary;
    }

    private static string ResolveEmployeeShiftId(SqliteConnection connection, SqliteTransaction transaction, string employeeId, int month)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COALESCE(g.monthly_invert,0),g.shift_id,g.alternate_shift_id FROM employees e LEFT JOIN work_groups g ON g.id=e.group_id WHERE e.id=$employee";
        command.Parameters.AddWithValue("$employee", employeeId);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("O colaborador associado à entrada não foi encontrado.");
        return EffectiveGroupShiftId(reader.GetInt64(0) == 1, reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), month);
    }

    private static void ValidateConfiguredShiftForValidation(SchedulingConfigDto config, string shiftId, DateOnly date, List<ScheduleValidationIssue> issues)
    {
        if (shiftId != "default" && ResolveShift(config, date, shiftId) is null)
            issues.Add(new("unknown_staffing_shift", "error", $"O turno '{shiftId}' não possui horário configurado para {date:yyyy-MM-dd}.", null, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
    }

    public bool IsConfigured()
    {
        var path = DatabasePath;
        if (!File.Exists(path)) return false;
        try
        {
            using var connection = OpenAt(path);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM users WHERE role = 'Master'";
            return Convert.ToInt64(command.ExecuteScalar()) > 0;
        }
        catch (SqliteException) { return false; }
    }

    public int GetCurrentDatabaseSchemaVersion()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public AppUser CreateInitialMaster(string username, string password, string companyName, string? requestedPath)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Trim().Length > 100) throw new ArgumentException("Informe um nome de usuário válido.");
        if (string.IsNullOrEmpty(password) || password.Length < 12 || password.Length > 256) throw new ArgumentException("A senha deve ter entre 12 e 256 caracteres.");
        if (string.IsNullOrWhiteSpace(companyName) || companyName.Trim().Length > 160) throw new ArgumentException("Informe um nome de empresa válido.");

        var path = string.IsNullOrWhiteSpace(requestedPath) ? DatabasePath : Path.GetFullPath(requestedPath.Trim());
        var directory = Path.GetDirectoryName(path) ?? throw new ArgumentException("O caminho do banco é inválido.");
        Directory.CreateDirectory(directory);
        if (File.Exists(path))
        {
            var preflight = InspectDatabasePath(path);
            if (!preflight.Valid) throw new ArgumentException($"O banco existente não passou pela validação ({preflight.Reason}).");
            if (preflight.Configured) throw new InvalidOperationException("O banco existente já possui uma conta Master; entre pela tela de login.");
            using (var existing = OpenAt(path))
            {
                ApplyMigrations(existing);
                using var transaction = existing.BeginTransaction();
                if (Convert.ToInt64(Scalar(existing, transaction, "SELECT COUNT(*) FROM users") ?? 0, CultureInfo.InvariantCulture) != 0)
                    throw new InvalidOperationException("A configuração inicial só pode adicionar o primeiro Master a um banco sem contas de usuário.");
                Execute(existing, transaction, Schema);
                SeedAbsenceCategories(existing, transaction);
                var user = new AppUser(Guid.NewGuid().ToString("D"), username.Trim(), "Master");
                Execute(existing, transaction, "INSERT INTO users(id,username,password_hash,role,created_at) VALUES($id,$username,$hash,'Master',$created);",
                    ("$id", user.Id), ("$username", user.Username), ("$hash", PasswordHash.Create(password)), ("$created", Now()));
                Execute(existing, transaction, "INSERT INTO settings(key,value) VALUES('company_name',$name) ON CONFLICT(key) DO UPDATE SET value=excluded.value;", ("$name", companyName.Trim()));
                Execute(existing, transaction, "INSERT INTO settings(key,value) VALUES('schema_version',$version) ON CONFLICT(key) DO UPDATE SET value=excluded.value;", ("$version", DatabaseSchemaVersion.Current.ToString(CultureInfo.InvariantCulture)));
                Audit(existing, transaction, user.Id, "setup.completed", user.Id, "Primeira conta Master adicionada ao banco existente validado.");
                transaction.Commit();
                if (!string.IsNullOrWhiteSpace(requestedPath)) configuration.SaveDatabasePath(path);
                return user;
            }
        }

        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) { }
        using (var connection = OpenAt(path))
        {
            Execute(connection, null, $"PRAGMA journal_mode = WAL; PRAGMA user_version = {DatabaseSchemaVersion.Current};");
            using var transaction = connection.BeginTransaction();
            Execute(connection, transaction, Schema);
            SeedAbsenceCategories(connection, transaction);
            var user = new AppUser(Guid.NewGuid().ToString("D"), username.Trim(), "Master");
            Execute(connection, transaction, "INSERT INTO users(id,username,password_hash,role,created_at) VALUES($id,$username,$hash,'Master',$created);",
                ("$id", user.Id), ("$username", user.Username), ("$hash", PasswordHash.Create(password)), ("$created", Now()));
            Execute(connection, transaction, "INSERT INTO settings(key,value) VALUES('company_name',$name),('schema_version',$version);", ("$name", companyName.Trim()), ("$version", DatabaseSchemaVersion.Current.ToString(CultureInfo.InvariantCulture)));
            Audit(connection, transaction, user.Id, "setup.completed", user.Id, "Conta Master inicial criada.");
            transaction.Commit();
            if (!string.IsNullOrWhiteSpace(requestedPath)) configuration.SaveDatabasePath(path);
            return user;
        }
    }

    public string? GetPasswordHash(string username)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT password_hash FROM users WHERE username=$username COLLATE NOCASE AND active=1";
        command.Parameters.AddWithValue("$username", username);
        return command.ExecuteScalar() as string;
    }

    public AppUser? GetUser(string username)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,username,role FROM users WHERE username=$username COLLATE NOCASE AND active=1";
        command.Parameters.AddWithValue("$username", username);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new AppUser(reader.GetString(0), reader.GetString(1), reader.GetString(2)) : null;
    }

    public void CreateSession(AppUser user, string token)
    {
        using var connection = Open();
        Execute(connection, null, "DELETE FROM sessions WHERE expires_at <= $now", ("$now", Now()));
        Execute(connection, null, "INSERT INTO sessions(token_hash,user_id,expires_at) VALUES($token,$user,$expires)",
            ("$token", TokenHash(token)), ("$user", user.Id), ("$expires", DateTimeOffset.UtcNow.AddHours(12).ToString("O")));
    }

    public AppUser? FindSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT u.id,u.username,u.role FROM sessions s JOIN users u ON u.id=s.user_id WHERE s.token_hash=$hash AND s.expires_at>$now AND u.active=1";
        command.Parameters.AddWithValue("$hash", TokenHash(token));
        command.Parameters.AddWithValue("$now", Now());
        using var reader = command.ExecuteReader();
        return reader.Read() ? new AppUser(reader.GetString(0), reader.GetString(1), reader.GetString(2)) : null;
    }

    public void RevokeSession(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        using var connection = Open();
        Execute(connection, null, "DELETE FROM sessions WHERE token_hash=$hash", ("$hash", TokenHash(token)));
    }

    public string? GetCompanyName()
    {
        if (!IsConfigured()) return null;
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM settings WHERE key='company_name'";
        return command.ExecuteScalar() as string;
    }

    public void SetCompanyName(string companyName, AppUser actor)
    {
        ValidateName(companyName, 160, "nome da empresa");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO settings(key,value) VALUES('company_name',$name) ON CONFLICT(key) DO UPDATE SET value=excluded.value", ("$name", companyName.Trim()));
        Audit(connection, transaction, actor.Id, "company.name_updated", "company", "Nome empresarial atualizado.");
        transaction.Commit();
    }

    public string? GetCompanyLogoFileName()
    {
        if (!IsConfigured()) return null;
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM settings WHERE key='company_logo_file'";
        var name = command.ExecuteScalar() as string;
        return name is not null && (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) && Path.GetFileName(name) == name ? name : null;
    }

    public void SetCompanyLogoFileName(string fileName, AppUser actor)
    {
        if (Path.GetFileName(fileName) != fileName || !(fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Arquivo de logomarca inválido.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO settings(key,value) VALUES('company_logo_file',$file) ON CONFLICT(key) DO UPDATE SET value=excluded.value", ("$file", fileName));
        Audit(connection, transaction, actor.Id, "company.logo_updated", "company", "Logomarca atualizada.");
        transaction.Commit();
    }

    public void ClearCompanyLogo(AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "DELETE FROM settings WHERE key='company_logo_file'");
        Audit(connection, transaction, actor.Id, "company.logo_removed", "company", "Logomarca removida.");
        transaction.Commit();
    }

    public IReadOnlyList<AdminAccountDto> ListAdministratorAccounts()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,username,active,created_at FROM users WHERE role='Administrator' ORDER BY username COLLATE NOCASE";
        using var reader = command.ExecuteReader();
        var accounts = new List<AdminAccountDto>();
        while (reader.Read()) accounts.Add(new(reader.GetString(0), reader.GetString(1), reader.GetInt64(2) == 1, reader.GetString(3)));
        return accounts;
    }

    public AdminAccountDto CreateAdministrator(AdminCreateRequest request, AppUser actor)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Trim().Length > 100) throw new ArgumentException("Informe um nome de usuário válido.");
        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 12 || request.Password.Length > 256) throw new ArgumentException("A senha deve ter entre 12 e 256 caracteres.");
        var id = Guid.NewGuid().ToString("D");
        var createdAt = Now();
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO users(id,username,password_hash,role,active,created_at) VALUES($id,$username,$hash,'Administrator',1,$created)",
            ("$id", id), ("$username", request.Username.Trim()), ("$hash", PasswordHash.Create(request.Password)), ("$created", createdAt));
        Audit(connection, transaction, actor.Id, "administrator.created", id, "Conta administrativa criada pelo Master.");
        transaction.Commit();
        return new(id, request.Username.Trim(), true, createdAt);
    }

    public bool SetAdministratorActive(string id, bool active, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var changed = Execute(connection, transaction, "UPDATE users SET active=$active WHERE id=$id AND role='Administrator'", ("$active", active ? 1 : 0), ("$id", id));
        if (changed == 0) return false;
        if (!active) Execute(connection, transaction, "DELETE FROM sessions WHERE user_id=$id", ("$id", id));
        Audit(connection, transaction, actor.Id, active ? "administrator.activated" : "administrator.deactivated", id, "");
        transaction.Commit();
        return true;
    }

    public bool ResetAdministratorPassword(string id, string newPassword, AppUser actor)
    {
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 12 || newPassword.Length > 256) throw new ArgumentException("A senha deve ter entre 12 e 256 caracteres.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var changed = Execute(connection, transaction, "UPDATE users SET password_hash=$hash WHERE id=$id AND role='Administrator'", ("$hash", PasswordHash.Create(newPassword)), ("$id", id));
        if (changed == 0) return false;
        Execute(connection, transaction, "DELETE FROM sessions WHERE user_id=$id", ("$id", id));
        Audit(connection, transaction, actor.Id, "administrator.password_reset", id, "Credenciais redefinidas pelo Master; sessões existentes encerradas.");
        transaction.Commit();
        return true;
    }

    public void InvalidateAllSessions()
    {
        using var connection = Open();
        Execute(connection, null, "DELETE FROM sessions");
    }

    public IReadOnlyList<DepartmentDto> ListDepartments()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,active,contract_weekly_minutes FROM departments ORDER BY name COLLATE NOCASE";
        using var reader = command.ExecuteReader();
        var items = new List<DepartmentDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetInt64(2) == 1, reader.IsDBNull(3) ? null : reader.GetInt32(3)));
        return items;
    }

    public DepartmentDto AddDepartment(string name, AppUser actor, int? contractWeeklyMinutes = null)
    {
        ValidateName(name, 100, "setor");
        ValidateContractWeeklyMinutes(contractWeeklyMinutes);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO departments(id,name,contract_weekly_minutes) VALUES($id,$name,$minutes)", ("$id", id), ("$name", name.Trim()), ("$minutes", (object?)contractWeeklyMinutes ?? DBNull.Value));
        Audit(connection, transaction, actor.Id, "department.created", id, "");
        transaction.Commit();
        return new(id, name.Trim(), true, contractWeeklyMinutes);
    }

    public DepartmentDto? UpdateDepartment(string id, string name, bool active, AppUser actor, int? contractWeeklyMinutes = null)
    {
        ValidateName(name, 100, "setor");
        ValidateContractWeeklyMinutes(contractWeeklyMinutes);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "UPDATE departments SET name=$name,active=$active,contract_weekly_minutes=$minutes WHERE id=$id", ("$name", name.Trim()), ("$active", active ? 1 : 0), ("$minutes", (object?)contractWeeklyMinutes ?? DBNull.Value), ("$id", id));
        if (count == 0) return null;
        Audit(connection, transaction, actor.Id, "department.updated", id, "");
        transaction.Commit();
        return new(id, name.Trim(), active, contractWeeklyMinutes);
    }

    public bool DeactivateDepartment(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "UPDATE departments SET active=0 WHERE id=$id AND active=1", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "department.deactivated", id, "");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<EmployeeDto> ListEmployees(string? departmentId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT e.id,e.name,e.department_id,d.name,COALESCE(e.contract_weekly_minutes,g.contract_weekly_minutes,d.contract_weekly_minutes,$global),e.active,e.group_id,e.subgroup_id,e.contract_weekly_minutes,e.employment_start_date,e.employment_end_date,e.sunday_group_id,sg.name FROM employees e LEFT JOIN departments d ON d.id=e.department_id LEFT JOIN work_groups g ON g.id=e.group_id LEFT JOIN sunday_groups sg ON sg.id=e.sunday_group_id WHERE ($department IS NULL OR e.department_id=$department) ORDER BY e.name COLLATE NOCASE";
        command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
        command.Parameters.AddWithValue("$global", GetSchedulingConfig().WeeklyMinutes);
        using var reader = command.ExecuteReader();
        var items = new List<EmployeeDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetInt32(4), reader.GetInt64(5) == 1, reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetInt32(8), reader.IsDBNull(9) ? null : reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetString(10), reader.IsDBNull(11) ? null : reader.GetString(11), reader.IsDBNull(12) ? null : reader.GetString(12)));
        return items;
    }

    public EmployeeDto AddEmployee(string name, string? departmentId, int weeklyMinutes, AppUser actor, string? groupId = null, string? subgroupId = null, int? contractWeeklyMinutes = null, string? employmentStartDate = null, string? employmentEndDate = null, string? sundayGroupId = null)
    {
        ValidateName(name, 160, "nome do colaborador");
        ValidateWeeklyMinutes(weeklyMinutes);
        ValidateContractWeeklyMinutes(contractWeeklyMinutes);
        ValidateEmploymentDates(employmentStartDate, employmentEndDate);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureDepartment(connection, transaction, departmentId);
        EnsureGroupAssignment(connection, transaction, departmentId, groupId, subgroupId);
        Execute(connection, transaction, "INSERT INTO employees(id,name,department_id,group_id,subgroup_id,weekly_minutes,created_at,contract_weekly_minutes,employment_start_date,employment_end_date,sunday_group_id) VALUES($id,$name,$department,$group,$subgroup,$minutes,$created,$contract,$start,$end,$sunday)", ("$id", id), ("$name", name.Trim()), ("$department", (object?)departmentId ?? DBNull.Value), ("$group", (object?)groupId ?? DBNull.Value), ("$subgroup", (object?)subgroupId ?? DBNull.Value), ("$minutes", weeklyMinutes), ("$created", Now()), ("$contract", (object?)contractWeeklyMinutes ?? DBNull.Value), ("$start", (object?)employmentStartDate ?? DBNull.Value), ("$end", (object?)employmentEndDate ?? DBNull.Value), ("$sunday", (object?)sundayGroupId ?? DBNull.Value));
        Audit(connection, transaction, actor.Id, "employee.created", id, "");
        transaction.Commit();
        var departmentName = DepartmentName(departmentId);
        return new(id, name.Trim(), departmentId, departmentName, contractWeeklyMinutes ?? weeklyMinutes, true, groupId, subgroupId, contractWeeklyMinutes, employmentStartDate, employmentEndDate, sundayGroupId);
    }

    public EmployeeDto? UpdateEmployee(string id, string name, string? departmentId, int weeklyMinutes, bool active, AppUser actor, string? groupId = null, string? subgroupId = null, int? contractWeeklyMinutes = null, string? employmentStartDate = null, string? employmentEndDate = null, string? sundayGroupId = null)
    {
        ValidateName(name, 160, "nome do colaborador");
        ValidateWeeklyMinutes(weeklyMinutes);
        ValidateContractWeeklyMinutes(contractWeeklyMinutes);
        ValidateEmploymentDates(employmentStartDate, employmentEndDate);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureDepartment(connection, transaction, departmentId);
        EnsureGroupAssignment(connection, transaction, departmentId, groupId, subgroupId);
        var count = Execute(connection, transaction, "UPDATE employees SET name=$name,department_id=$department,group_id=$group,subgroup_id=$subgroup,weekly_minutes=$minutes,contract_weekly_minutes=$contract,employment_start_date=$start,employment_end_date=$end,active=$active,sunday_group_id=$sunday WHERE id=$id", ("$name", name.Trim()), ("$department", (object?)departmentId ?? DBNull.Value), ("$group", (object?)groupId ?? DBNull.Value), ("$subgroup", (object?)subgroupId ?? DBNull.Value), ("$minutes", weeklyMinutes), ("$contract", (object?)contractWeeklyMinutes ?? DBNull.Value), ("$start", (object?)employmentStartDate ?? DBNull.Value), ("$end", (object?)employmentEndDate ?? DBNull.Value), ("$active", active ? 1 : 0), ("$sunday", (object?)sundayGroupId ?? DBNull.Value), ("$id", id));
        if (count == 0) return null;
        Audit(connection, transaction, actor.Id, "employee.updated", id, "");
        transaction.Commit();
        return new(id, name.Trim(), departmentId, DepartmentName(departmentId), contractWeeklyMinutes ?? weeklyMinutes, active, groupId, subgroupId, contractWeeklyMinutes, employmentStartDate, employmentEndDate, sundayGroupId);
    }

    public bool DeactivateEmployee(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "UPDATE employees SET active=0 WHERE id=$id AND active=1", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "employee.deactivated", id, "");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<EmployeeHoursExceptionDto> ListEmployeeHoursExceptions(string employeeId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT employee_id,exception_date,weekly_minutes FROM employee_hours_exceptions WHERE employee_id=$employee ORDER BY exception_date";
        command.Parameters.AddWithValue("$employee", employeeId);
        using var reader = command.ExecuteReader();
        var exceptions = new List<EmployeeHoursExceptionDto>();
        while (reader.Read()) exceptions.Add(new(reader.GetString(0), reader.GetString(1), reader.GetInt32(2)));
        return exceptions;
    }

    public EmployeeHoursExceptionDto SaveEmployeeHoursException(string employeeId, string date, int weeklyMinutes, AppUser actor)
    {
        ValidateIsoDate(date, "data da exceção de jornada");
        ValidateContractWeeklyMinutes(weeklyMinutes);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (Scalar(connection, transaction, "SELECT 1 FROM employees WHERE id=$id", ("$id", employeeId)) is null)
            throw new ArgumentException("Colaborador não encontrado.");
        Execute(connection, transaction, "INSERT INTO employee_hours_exceptions(employee_id,exception_date,weekly_minutes) VALUES($employee,$date,$minutes) ON CONFLICT(employee_id,exception_date) DO UPDATE SET weekly_minutes=excluded.weekly_minutes",
            ("$employee", employeeId), ("$date", date), ("$minutes", weeklyMinutes));
        Audit(connection, transaction, actor.Id, "employee.hours_exception_saved", employeeId, $"data={date};minutos_semanais={weeklyMinutes}");
        transaction.Commit();
        return new(employeeId, date, weeklyMinutes);
    }

    public bool DeleteEmployeeHoursException(string employeeId, string date, AppUser actor)
    {
        ValidateIsoDate(date, "data da exceção de jornada");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var deleted = Execute(connection, transaction, "DELETE FROM employee_hours_exceptions WHERE employee_id=$employee AND exception_date=$date", ("$employee", employeeId), ("$date", date));
        if (deleted == 0) return false;
        Audit(connection, transaction, actor.Id, "employee.hours_exception_deleted", employeeId, $"data={date}");
        transaction.Commit();
        return true;
    }

    public SchedulingConfigDto GetSchedulingConfig()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT config_json FROM scheduling_config WHERE id=1";
        var json = command.ExecuteScalar() as string;
        return NormalizeSchedulingConfig(json is null ? null : JsonSerializer.Deserialize<SchedulingConfigDto>(json));
    }

    public SchedulingConfigDto SaveSchedulingConfig(SchedulingConfigUpdate update, AppUser actor)
    {
        if (update.WeeklyMinutes is < 1 or > 10080) throw new ArgumentException("Jornada semanal deve estar entre 1 e 10.080 minutos.");
        if (update.DaysOffPerWeek != 2) throw new ArgumentException("O regime atual exige exatamente duas folgas por semana (5×2).");
        if (update.TargetWorkMinutesPerShift is < 1 or > 1440) throw new ArgumentException("Duração prevista do turno deve estar entre 1 e 1.440 minutos.");
        if (update.SundayStaffing is < 0 or > 10000 || update.MaxConsecutiveWorkDays is < 1 or > 7) throw new ArgumentException("Dimensionamento de domingo ou limite de dias consecutivos inválido.");
        if (update.StrictSundayRotation && update.SundayStaffing is null)
            throw new ArgumentException("Strict Sunday rotation requires configured Sunday staffing.");
        var daily = update.DailyStaffing ?? [];
        foreach (var item in daily)
        {
            var hasDate = !string.IsNullOrWhiteSpace(item.Date);
            var hasWeekday = item.DayOfWeek.HasValue;
            if (hasDate == hasWeekday)
                throw new ArgumentException("Each staffing rule must specify either a date or a weekday, but not both.");
            if (hasDate) ValidateIsoDate(item.Date!, "data de dimensionamento");
            if (item.DayOfWeek is < 0 or > 6)
                throw new ArgumentException("Staffing weekday must be from 0 (Sunday) through 6 (Saturday).");
            if (item.RequiredWorkers is < 0 or > 10000) throw new ArgumentException("A quantidade diária deve estar entre 0 e 10.000.");
            if (item.MaximumWorkers is < 0 or > 10000 || item.MaximumWorkers is { } maximum && maximum < item.RequiredWorkers) throw new ArgumentException("O limite máximo diário deve ser maior ou igual ao mínimo e não pode exceder 10.000.");
            if (item.DepartmentId is not null) EnsureDepartmentById(item.DepartmentId);
            if (item.ShiftId is not null) ValidateShiftId(item.ShiftId);
        }
        if (daily.Select(item => (item.Date, item.DayOfWeek, item.DepartmentId, item.GroupId, item.SubgroupId, ShiftId: item.ShiftId is null ? null : NormalizeShiftId(item.ShiftId))).Distinct().Count() != daily.Count)
            throw new ArgumentException("Duplicate staffing rules are not allowed for the same date or weekday and scope.");
        var shifts = update.Shifts ?? [];
        if (shifts.Select(shift => (shift.DayOfWeek, ShiftId: NormalizeShiftId(shift.ShiftId))).Distinct().Count() != shifts.Count) throw new ArgumentException("Não pode haver mais de um horário habitual para o mesmo turno no mesmo dia da semana.");
        foreach (var shift in shifts)
        {
            ValidateShiftId(shift.ShiftId);
            _ = ValidateShift(shift.DayOfWeek, shift.StartTime, shift.EndTime, shift.BreakMinutes, shift.BreakStartTime, shift.BreakEndTime);
        }
        var exceptions = update.ShiftExceptions ?? [];
        if (exceptions.Select(item => (item.Date, ShiftId: NormalizeShiftId(item.ShiftId))).Distinct().Count() != exceptions.Count) throw new ArgumentException("Não pode haver mais de uma exceção de horário para o mesmo turno na mesma data.");
        foreach (var item in exceptions)
        {
            ValidateIsoDate(item.Date, "data da exceção de horário");
            ValidateShiftId(item.ShiftId);
            _ = ValidateShift((int)DateOnly.ParseExact(item.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayOfWeek, item.StartTime, item.EndTime, item.BreakMinutes, item.BreakStartTime, item.BreakEndTime);
        }
        foreach (var demand in daily.Where(item => item.ShiftId is not null))
        {
            var date = demand.Date is null ? (DateOnly?)null : DateOnly.ParseExact(demand.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var weekday = demand.DayOfWeek ?? (int)date!.Value.DayOfWeek;
            var shiftId = NormalizeShiftId(demand.ShiftId);
            if (shiftId != "default" && !shifts.Any(shift => shift.DayOfWeek == weekday && NormalizeShiftId(shift.ShiftId) == shiftId)
                && (date is null || !exceptions.Any(exception => exception.Date == demand.Date && NormalizeShiftId(exception.ShiftId) == shiftId)))
                throw new ArgumentException(date is null
                    ? $"O turno '{shiftId}' não possui horário semanal configurado para o dia da semana {weekday} (0=domingo)."
                    : $"O turno '{shiftId}' não possui horário semanal para {date:yyyy-MM-dd} nem exceção nessa data.");
        }
        var restDayRules = update.RestDayRules ?? [];
        if (restDayRules.Any(rule => rule.DayOfWeek is < 0 or > 6 || rule.MaximumOff is < 0 or > 10000 || rule.MinimumOff is < 0 or > 10000 || rule.MinimumOff > rule.MaximumOff))
            throw new ArgumentException("As regras de folga devem usar dia da semana de 0 (domingo) a 6 (sábado), mínimo opcional entre 0 e o máximo, e máximo entre 0 e 10.000.");
        if (restDayRules.Select(rule => (rule.DayOfWeek, rule.DepartmentId, rule.GroupId, rule.SubgroupId, ShiftId: rule.ShiftId is null ? null : NormalizeShiftId(rule.ShiftId))).Distinct().Count() != restDayRules.Count)
            throw new ArgumentException("Não pode haver regras de folga duplicadas para o mesmo dia e escopo.");
        using (var scopeConnection = Open())
            foreach (var rule in restDayRules)
            {
                if (rule.DepartmentId is not null) EnsureDepartmentById(rule.DepartmentId);
                EnsureDemandGroup(scopeConnection, null, rule.DepartmentId, rule.GroupId, rule.SubgroupId);
                if (rule.ShiftId is not null) ValidateShiftId(rule.ShiftId);
            }
        var dto = new SchedulingConfigDto(update.WeeklyMinutes, update.DaysOffPerWeek, update.TargetWorkMinutesPerShift, update.SundayStaffing, update.MaxConsecutiveWorkDays, daily, shifts, exceptions, restDayRules, update.StrictSundayRotation);
        var jsonConfig = JsonSerializer.Serialize(dto);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var item in daily) EnsureDemandGroup(connection, transaction, item.DepartmentId, item.GroupId, item.SubgroupId);
        Execute(connection, transaction, "INSERT INTO scheduling_config(id,config_json) VALUES(1,$json) ON CONFLICT(id) DO UPDATE SET config_json=excluded.config_json", ("$json", jsonConfig));
        Audit(connection, transaction, actor.Id, "scheduling_config.updated", "1", "Regras e dimensionamento de escala atualizados.");
        transaction.Commit();
        return dto;
    }

    private static void ValidateShiftId(string shiftId)
    {
        if (string.IsNullOrWhiteSpace(shiftId) || shiftId.Trim().Length > 80 || shiftId.Any(char.IsControl))
            throw new ArgumentException("O identificador do turno deve conter de 1 a 80 caracteres válidos.");
    }

    private static void ValidateGroupShift(WorkGroupRequest request)
    {
        if (request.ShiftId is not null) ValidateShiftId(request.ShiftId);
        if (request.AlternateShiftId is not null) ValidateShiftId(request.AlternateShiftId);
        if (request.MonthlyInvert && (request.ShiftId is null) != (request.AlternateShiftId is null))
            throw new ArgumentException("Para alternar turnos mensalmente, informe o turno padrão e o turno alternativo.");
        if (request.MonthlyInvert && request.ShiftId is not null && NormalizeShiftId(request.ShiftId) == NormalizeShiftId(request.AlternateShiftId))
            throw new ArgumentException("O turno padrão e o turno alternativo precisam ser diferentes.");
        if (!request.MonthlyInvert && request.AlternateShiftId is not null)
            throw new ArgumentException("O turno alternativo só pode ser informado quando a inversão mensal estiver ativa.");
    }

    public IReadOnlyList<WorkGroupDto> ListWorkGroups(string? departmentId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,department_id,min_staff,max_staff,monthly_invert,shift_id,alternate_shift_id,contract_weekly_minutes,sync_schedules FROM work_groups WHERE ($department IS NULL OR department_id=$department) ORDER BY name COLLATE NOCASE";
        command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<WorkGroupDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetInt32(4), reader.GetInt64(5) == 1, reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetInt32(8), reader.GetInt64(9) == 1));
        return items;
    }

    public WorkGroupDto AddWorkGroup(WorkGroupRequest request, AppUser actor)
    {
        ValidateName(request.Name, 100, "nome do grupo");
        ValidateStaffBounds(request.MinStaff, request.MaxStaff);
        ValidateGroupShift(request);
        ValidateContractWeeklyMinutes(request.ContractWeeklyMinutes);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureDepartment(connection, transaction, request.DepartmentId);
        Execute(connection, transaction, "INSERT INTO work_groups(id,name,department_id,min_staff,max_staff,monthly_invert,shift_id,alternate_shift_id,contract_weekly_minutes,sync_schedules) VALUES($id,$name,$department,$min,$max,$invert,$shift,$alternate,$minutes,$sync)",
            ("$id", id), ("$name", request.Name.Trim()), ("$department", request.DepartmentId), ("$min", (object?)request.MinStaff ?? DBNull.Value), ("$max", (object?)request.MaxStaff ?? DBNull.Value), ("$invert", request.MonthlyInvert ? 1 : 0), ("$shift", (object?)request.ShiftId ?? DBNull.Value), ("$alternate", (object?)request.AlternateShiftId ?? DBNull.Value), ("$minutes", (object?)request.ContractWeeklyMinutes ?? DBNull.Value), ("$sync", request.SyncSchedules ? 1 : 0));
        Audit(connection, transaction, actor.Id, "group.created", id, "");
        transaction.Commit();
        return new(id, request.Name.Trim(), request.DepartmentId, request.MinStaff, request.MaxStaff, request.MonthlyInvert, request.ShiftId, request.AlternateShiftId, request.ContractWeeklyMinutes, request.SyncSchedules);
    }

    public WorkGroupDto? UpdateWorkGroup(string id, WorkGroupRequest request, AppUser actor)
    {
        ValidateName(request.Name, 100, "nome do grupo");
        ValidateStaffBounds(request.MinStaff, request.MaxStaff);
        ValidateGroupShift(request);
        ValidateContractWeeklyMinutes(request.ContractWeeklyMinutes);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureDepartment(connection, transaction, request.DepartmentId);
        var count = Execute(connection, transaction, "UPDATE work_groups SET name=$name,department_id=$department,min_staff=$min,max_staff=$max,monthly_invert=$invert,shift_id=$shift,alternate_shift_id=$alternate,contract_weekly_minutes=$minutes,sync_schedules=$sync WHERE id=$id",
            ("$name", request.Name.Trim()), ("$department", request.DepartmentId), ("$min", (object?)request.MinStaff ?? DBNull.Value), ("$max", (object?)request.MaxStaff ?? DBNull.Value), ("$invert", request.MonthlyInvert ? 1 : 0), ("$shift", (object?)request.ShiftId ?? DBNull.Value), ("$alternate", (object?)request.AlternateShiftId ?? DBNull.Value), ("$minutes", (object?)request.ContractWeeklyMinutes ?? DBNull.Value), ("$sync", request.SyncSchedules ? 1 : 0), ("$id", id));
        if (count == 0) return null;
        Audit(connection, transaction, actor.Id, "group.updated", id, "");
        transaction.Commit();
        return new(id, request.Name.Trim(), request.DepartmentId, request.MinStaff, request.MaxStaff, request.MonthlyInvert, request.ShiftId, request.AlternateShiftId, request.ContractWeeklyMinutes, request.SyncSchedules);
    }

    public bool DeleteWorkGroup(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var groupName = Scalar(connection, transaction, "SELECT name FROM work_groups WHERE id=$id", ("$id", id)) as string;
        if (groupName is null) return false;
        var subgroupCount = Convert.ToInt32(Scalar(connection, transaction, "SELECT COUNT(*) FROM subgroups WHERE group_id=$id", ("$id", id)), CultureInfo.InvariantCulture);
        var unassignedEmployees = Execute(connection, transaction, "UPDATE employees SET group_id=NULL,subgroup_id=NULL WHERE group_id=$id", ("$id", id));
        var count = Execute(connection, transaction, "DELETE FROM work_groups WHERE id=$id", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "group.deleted", id, $"nome={groupName};subgrupos_removidos={subgroupCount};colaboradores_desvinculados={unassignedEmployees};colaboradores_e_escalas_preservados=1");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<SundayGroupDto> ListSundayGroups(string? departmentId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,department_id,sunday_workers FROM sunday_groups WHERE ($department IS NULL OR department_id=$department) ORDER BY name COLLATE NOCASE";
        command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<SundayGroupDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt32(3)));
        return items;
    }

    public SundayGroupDto AddSundayGroup(SundayGroupRequest request, AppUser actor)
    {
        ValidateName(request.Name, 100, "nome do grupo domingo");
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureDepartment(connection, transaction, request.DepartmentId);
        Execute(connection, transaction, "INSERT INTO sunday_groups(id,name,department_id,sunday_workers) VALUES($id,$name,$department,$workers)",
            ("$id", id), ("$name", request.Name.Trim()), ("$department", request.DepartmentId), ("$workers", (object?)request.SundayWorkers ?? DBNull.Value));
        Audit(connection, transaction, actor.Id, "sunday_group.created", id, "");
        transaction.Commit();
        return new(id, request.Name.Trim(), request.DepartmentId, request.SundayWorkers);
    }

    public SundayGroupDto? UpdateSundayGroup(string id, SundayGroupRequest request, AppUser actor)
    {
        ValidateName(request.Name, 100, "nome do grupo domingo");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureDepartment(connection, transaction, request.DepartmentId);
        var count = Execute(connection, transaction, "UPDATE sunday_groups SET name=$name,department_id=$department,sunday_workers=$workers WHERE id=$id",
            ("$name", request.Name.Trim()), ("$department", request.DepartmentId), ("$workers", (object?)request.SundayWorkers ?? DBNull.Value), ("$id", id));
        if (count == 0) return null;
        Audit(connection, transaction, actor.Id, "sunday_group.updated", id, "");
        transaction.Commit();
        return new(id, request.Name.Trim(), request.DepartmentId, request.SundayWorkers);
    }

    public bool DeleteSundayGroup(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var name = Scalar(connection, transaction, "SELECT name FROM sunday_groups WHERE id=$id", ("$id", id)) as string;
        if (name is null) return false;
        Execute(connection, transaction, "UPDATE employees SET sunday_group_id=NULL WHERE sunday_group_id=$id", ("$id", id));
        var count = Execute(connection, transaction, "DELETE FROM sunday_groups WHERE id=$id", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "sunday_group.deleted", id, $"nome={name}");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<SubgroupDto> ListSubgroups(string groupId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,group_id,min_staff,max_staff,sync_sunday FROM subgroups WHERE group_id=$group ORDER BY name COLLATE NOCASE";
        command.Parameters.AddWithValue("$group", groupId);
        using var reader = command.ExecuteReader();
        var items = new List<SubgroupDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetInt32(4), reader.GetInt64(5) == 1));
        return items;
    }

    public SubgroupDto AddSubgroup(string groupId, SubgroupRequest request, AppUser actor)
    {
        ValidateName(request.Name, 100, "nome do subgrupo");
        ValidateStaffBounds(request.MinStaff, request.MaxStaff);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (Scalar(connection, transaction, "SELECT 1 FROM work_groups WHERE id=$id", ("$id", groupId)) is null) throw new ArgumentException("Grupo não encontrado.");
        Execute(connection, transaction, "INSERT INTO subgroups(id,name,group_id,min_staff,max_staff,sync_sunday) VALUES($id,$name,$group,$min,$max,$sync)", ("$id", id), ("$name", request.Name.Trim()), ("$group", groupId), ("$min", (object?)request.MinStaff ?? DBNull.Value), ("$max", (object?)request.MaxStaff ?? DBNull.Value), ("$sync", request.SyncSunday ? 1 : 0));
        Audit(connection, transaction, actor.Id, "subgroup.created", id, groupId);
        transaction.Commit();
        return new(id, request.Name.Trim(), groupId, request.MinStaff, request.MaxStaff, request.SyncSunday);
    }

    public SubgroupDto? UpdateSubgroup(string id, SubgroupRequest request, AppUser actor)
    {
        ValidateName(request.Name, 100, "nome do subgrupo");
        ValidateStaffBounds(request.MinStaff, request.MaxStaff);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var groupId = Scalar(connection, transaction, "SELECT group_id FROM subgroups WHERE id=$id", ("$id", id)) as string;
        if (groupId is null) return null;
        Execute(connection, transaction, "UPDATE subgroups SET name=$name,min_staff=$min,max_staff=$max,sync_sunday=$sync WHERE id=$id", ("$name", request.Name.Trim()), ("$min", (object?)request.MinStaff ?? DBNull.Value), ("$max", (object?)request.MaxStaff ?? DBNull.Value), ("$sync", request.SyncSunday ? 1 : 0), ("$id", id));
        Audit(connection, transaction, actor.Id, "subgroup.updated", id, "");
        transaction.Commit();
        return new(id, request.Name.Trim(), groupId, request.MinStaff, request.MaxStaff, request.SyncSunday);
    }

    public bool DeleteSubgroup(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "DELETE FROM subgroups WHERE id=$id", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "subgroup.deleted", id, "");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<EmployeeConstraintDto> ListEmployeeConstraints(string? employeeId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,employee_id,related_employee_id,kind FROM employee_constraints WHERE ($employee IS NULL OR employee_id=$employee OR related_employee_id=$employee) ORDER BY kind,employee_id,related_employee_id";
        command.Parameters.AddWithValue("$employee", (object?)employeeId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<EmployeeConstraintDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        return items;
    }

    public EmployeeConstraintDto AddEmployeeConstraint(EmployeeConstraintRequest request, AppUser actor)
    {
        if (request.Kind is not ("must_not_work_together" or "must_work_together" or "cannot_share_day_off") || request.EmployeeId == request.RelatedEmployeeId)
            throw new ArgumentException("Informe dois colaboradores distintos e um tipo de relação suportado.");
        var employeeId = string.CompareOrdinal(request.EmployeeId, request.RelatedEmployeeId) < 0 ? request.EmployeeId : request.RelatedEmployeeId;
        var relatedId = employeeId == request.EmployeeId ? request.RelatedEmployeeId : request.EmployeeId;
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (Scalar(connection, transaction, "SELECT COUNT(*) FROM employees WHERE id IN ($a,$b) AND active=1", ("$a", employeeId), ("$b", relatedId)) is not long activeCount || activeCount != 2)
            throw new ArgumentException("Os dois colaboradores devem existir e estar ativos.");
        Execute(connection, transaction, "INSERT INTO employee_constraints(id,employee_id,related_employee_id,kind) VALUES($id,$a,$b,$kind)", ("$id", id), ("$a", employeeId), ("$b", relatedId), ("$kind", request.Kind));
        Audit(connection, transaction, actor.Id, "employee_constraint.created", id, request.Kind);
        transaction.Commit();
        return new(id, employeeId, relatedId, request.Kind);
    }

    public bool DeleteEmployeeConstraint(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "DELETE FROM employee_constraints WHERE id=$id", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "employee_constraint.deleted", id, "");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<RetroactiveRestDto> ListRetroactiveRestConfigs(string? employeeId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT employee_id,enabled,reference_day,reference_week_start,effective_from,effective_through,updated_at FROM employee_retroactive_rest WHERE ($employee IS NULL OR employee_id=$employee) ORDER BY employee_id";
        command.Parameters.AddWithValue("$employee", (object?)employeeId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<RetroactiveRestDto>();
        while (reader.Read()) items.Add(ReadRetroactiveRest(reader));
        return items;
    }

    public RetroactiveRestDto SaveRetroactiveRestConfig(string employeeId, RetroactiveRestRequest request, AppUser actor)
    {
        RetroactiveRestCycle.ValidateReference(ParseDateOnly(request.ReferenceWeekStart, "semana de referência"), (DayOfWeek)request.ReferenceDay);
        var referenceWeekStart = ParseDateOnly(request.ReferenceWeekStart, "semana de referência").ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var effectiveFrom = NormalizeOptionalDate(request.EffectiveFrom, "início da vigência");
        var effectiveThrough = NormalizeOptionalDate(request.EffectiveThrough, "fim da vigência");
        if (effectiveFrom is not null && effectiveThrough is not null && string.CompareOrdinal(effectiveFrom, effectiveThrough) > 0)
            throw new ArgumentException("O início da vigência não pode ser posterior ao fim.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (Scalar(connection, transaction, "SELECT 1 FROM employees WHERE id=$employee", ("$employee", employeeId)) is null)
            throw new ArgumentException("O colaborador não existe.");
        var updatedAt = Now();
        Execute(connection, transaction, "INSERT INTO employee_retroactive_rest(employee_id,enabled,reference_day,reference_week_start,effective_from,effective_through,updated_at) VALUES($employee,$enabled,$day,$week,$from,$through,$updated) ON CONFLICT(employee_id) DO UPDATE SET enabled=excluded.enabled,reference_day=excluded.reference_day,reference_week_start=excluded.reference_week_start,effective_from=excluded.effective_from,effective_through=excluded.effective_through,updated_at=excluded.updated_at",
            ("$employee", employeeId), ("$enabled", request.Enabled ? 1 : 0), ("$day", request.ReferenceDay), ("$week", referenceWeekStart),
            ("$from", (object?)effectiveFrom ?? DBNull.Value), ("$through", (object?)effectiveThrough ?? DBNull.Value), ("$updated", updatedAt));
        Audit(connection, transaction, actor.Id, "retroactive_rest.updated", employeeId,
            $"enabled={request.Enabled};referenceDay={request.ReferenceDay};referenceWeekStart={referenceWeekStart};effectiveFrom={effectiveFrom};effectiveThrough={effectiveThrough}");
        transaction.Commit();
        return new(employeeId, request.Enabled, request.ReferenceDay, referenceWeekStart, effectiveFrom, effectiveThrough, updatedAt);
    }

    public bool DeleteRetroactiveRestConfig(string employeeId, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "DELETE FROM employee_retroactive_rest WHERE employee_id=$employee", ("$employee", employeeId));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "retroactive_rest.deleted", employeeId, "");
        transaction.Commit();
        return true;
    }

    private static RetroactiveRestDto ReadRetroactiveRest(SqliteDataReader reader) => new(
        reader.GetString(0), reader.GetInt64(1) == 1, reader.GetInt32(2), reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetString(6));

    private static DateOnly ParseDateOnly(string value, string label)
    {
        ValidateIsoDate(value, label);
        return DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string? NormalizeOptionalDate(string? value, string label) => string.IsNullOrWhiteSpace(value)
        ? null
        : ParseDateOnly(value, label).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static AbsenceCategoryDto ReadAbsenceCategory(SqliteDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
        reader.GetInt64(5) == 1, reader.GetInt64(6) == 1, reader.GetInt64(7) == 1, reader.GetInt64(8) == 1,
        reader.GetInt64(9) == 1, reader.GetInt64(10) == 1,
        reader.IsDBNull(11) || reader.GetString(11).Length == 0 ? null : reader.GetString(11),
        reader.IsDBNull(12) || reader.GetString(12).Length == 0 ? null : reader.GetString(12));

    public IReadOnlyList<AbsenceCategoryDto> ListAbsenceCategories(bool includeInactive = true)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,abbreviation,description,color,is_active,blocks_work,counts_as_ordinary_day_off,included_in_scheduled_hours,affects_rotation,publicly_visible,public_note,private_admin_note FROM absence_categories WHERE ($inactive=1 OR is_active=1) ORDER BY is_predefined DESC,name COLLATE NOCASE,id";
        command.Parameters.AddWithValue("$inactive", includeInactive ? 1 : 0);
        using var reader = command.ExecuteReader();
        var categories = new List<AbsenceCategoryDto>();
        while (reader.Read()) categories.Add(ReadAbsenceCategory(reader));
        return categories;
    }

    public AbsenceCategoryDto AddAbsenceCategory(AbsenceCategoryRequest request, AppUser actor)
    {
        ValidateAbsenceCategory(request);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO absence_categories(id,name,abbreviation,description,color,is_active,blocks_work,counts_as_ordinary_day_off,included_in_scheduled_hours,affects_rotation,publicly_visible,public_note,private_admin_note,is_predefined) VALUES($id,$name,$abbr,$description,$color,$active,$blocks,$ordinary,$hours,$rotation,$visible,$public,$private,0)",
            ("$id", id), ("$name", request.Name.Trim()), ("$abbr", request.Abbreviation.Trim()), ("$description", request.Description.Trim()), ("$color", request.Color.ToUpperInvariant()),
            ("$active", request.IsActive ? 1 : 0), ("$blocks", request.BlocksWork ? 1 : 0), ("$ordinary", request.CountsAsOrdinaryDayOff ? 1 : 0),
            ("$hours", request.IncludedInScheduledHours ? 1 : 0), ("$rotation", request.AffectsRotation ? 1 : 0), ("$visible", request.PubliclyVisible ? 1 : 0),
            ("$public", request.PublicNote?.Trim() ?? ""), ("$private", request.PrivateAdminNote?.Trim() ?? ""));
        Audit(connection, transaction, actor.Id, "absence_category.created", id, request.Name.Trim());
        transaction.Commit();
        return new(id, request.Name.Trim(), request.Abbreviation.Trim(), request.Description.Trim(), request.Color.ToUpperInvariant(), request.IsActive,
            request.BlocksWork, request.CountsAsOrdinaryDayOff, request.IncludedInScheduledHours, request.AffectsRotation, request.PubliclyVisible,
            request.PublicNote?.Trim(), request.PrivateAdminNote?.Trim());
    }

    public AbsenceCategoryDto? UpdateAbsenceCategory(string id, AbsenceCategoryRequest request, AppUser actor)
    {
        ValidateAbsenceCategory(request);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var changed = Execute(connection, transaction, "UPDATE absence_categories SET name=$name,abbreviation=$abbr,description=$description,color=$color,is_active=$active,blocks_work=$blocks,counts_as_ordinary_day_off=$ordinary,included_in_scheduled_hours=$hours,affects_rotation=$rotation,publicly_visible=$visible,public_note=$public,private_admin_note=$private WHERE id=$id",
            ("$name", request.Name.Trim()), ("$abbr", request.Abbreviation.Trim()), ("$description", request.Description.Trim()), ("$color", request.Color.ToUpperInvariant()),
            ("$active", request.IsActive ? 1 : 0), ("$blocks", request.BlocksWork ? 1 : 0), ("$ordinary", request.CountsAsOrdinaryDayOff ? 1 : 0),
            ("$hours", request.IncludedInScheduledHours ? 1 : 0), ("$rotation", request.AffectsRotation ? 1 : 0), ("$visible", request.PubliclyVisible ? 1 : 0),
            ("$public", request.PublicNote?.Trim() ?? ""), ("$private", request.PrivateAdminNote?.Trim() ?? ""), ("$id", id));
        if (changed == 0) return null;
        Audit(connection, transaction, actor.Id, "absence_category.updated", id, request.Name.Trim());
        transaction.Commit();
        return new(id, request.Name.Trim(), request.Abbreviation.Trim(), request.Description.Trim(), request.Color.ToUpperInvariant(), request.IsActive,
            request.BlocksWork, request.CountsAsOrdinaryDayOff, request.IncludedInScheduledHours, request.AffectsRotation, request.PubliclyVisible,
            request.PublicNote?.Trim(), request.PrivateAdminNote?.Trim());
    }

    public bool DeleteAbsenceCategory(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var changed = Execute(connection, transaction, "UPDATE absence_categories SET is_active=0 WHERE id=$id AND is_active=1", ("$id", id));
        if (changed == 0) return false;
        Audit(connection, transaction, actor.Id, "absence_category.deactivated", id, "Categoria desativada; registros históricos foram preservados.");
        transaction.Commit();
        return true;
    }

    private static (string Id, string Name, string Kind, bool BlocksWork, bool CountsAsOrdinaryDayOff, bool IncludedInScheduledHours, bool AffectsRotation, bool PubliclyVisible, string PublicNote)? ResolveAvailabilityCategory(SqliteConnection connection, SqliteTransaction transaction, string? categoryId, bool allowInactive = false)
    {
        if (categoryId is null) return null;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id,name,blocks_work,counts_as_ordinary_day_off,included_in_scheduled_hours,affects_rotation,publicly_visible,public_note FROM absence_categories WHERE id=$id AND ($inactive=1 OR is_active=1)";
        command.Parameters.AddWithValue("$id", categoryId);
        command.Parameters.AddWithValue("$inactive", allowInactive ? 1 : 0);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new ArgumentException("Categoria de ausência inexistente ou inativa.");
        var id = reader.GetString(0);
        var name = reader.GetString(1);
        var blocksWork = reader.GetInt64(2) == 1;
        var countsAsOff = reader.GetInt64(3) == 1;
        var legacyKind = id is "vacation" or "leave" or "blocked" or "preferred_off" or "required_off" or "special_occurrence"
            ? id
            : countsAsOff ? "required_off" : "special_occurrence";
        return (id, name, legacyKind, blocksWork || countsAsOff, countsAsOff, reader.GetInt64(4) == 1, reader.GetInt64(5) == 1, reader.GetInt64(6) == 1, reader.IsDBNull(7) ? "" : reader.GetString(7));
    }

    public IReadOnlyList<AvailabilityDto> ListAvailability(string? employeeId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT a.id,a.employee_id,a.start_date,a.end_date,a.kind,a.blocks_work,a.public_note,a.category_id,COALESCE(a.category_name_snapshot,c.name),a.private_admin_note FROM availability_records a LEFT JOIN absence_categories c ON c.id=a.category_id WHERE ($employee IS NULL OR a.employee_id=$employee) ORDER BY a.start_date,a.employee_id";
        command.Parameters.AddWithValue("$employee", (object?)employeeId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<AvailabilityDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetInt64(5) == 1,
            reader.IsDBNull(6) || reader.GetString(6).Length == 0 ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) || reader.GetString(9).Length == 0 ? null : reader.GetString(9)));
        return items;
    }

    public AvailabilityDto AddAvailability(AvailabilityRequest request, AppUser actor)
    {
        ValidateAvailability(request);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (Scalar(connection, transaction, "SELECT 1 FROM employees WHERE id=$id AND active=1", ("$id", request.EmployeeId)) is null) throw new ArgumentException("Colaborador ativo não encontrado.");
        var category = ResolveAvailabilityCategory(connection, transaction, request.CategoryId);
        var kind = category?.Kind ?? request.Kind;
        var blocksWork = category?.BlocksWork ?? request.BlocksWork;
        var privateNote = request.PrivateAdminNote?.Trim() ?? "";
        var publicSnapshot = category is { PubliclyVisible: true } visibleCategory
            ? string.IsNullOrWhiteSpace(request.PublicNote) ? visibleCategory.PublicNote : request.PublicNote.Trim()
            : "";
        Execute(connection, transaction, "INSERT INTO availability_records(id,employee_id,start_date,end_date,kind,blocks_work,public_note,category_id,category_name_snapshot,private_admin_note,included_in_scheduled_hours_snapshot,affects_rotation_snapshot,publicly_visible_snapshot,public_note_snapshot) VALUES($id,$employee,$start,$end,$kind,$blocks,$note,$category,$categoryName,$private,$hours,$rotation,$visible,$publicSnapshot)",
            ("$id", id), ("$employee", request.EmployeeId), ("$start", request.StartDate), ("$end", request.EndDate), ("$kind", kind), ("$blocks", blocksWork ? 1 : 0),
            ("$note", request.PublicNote?.Trim() ?? ""), ("$category", (object?)request.CategoryId ?? DBNull.Value), ("$categoryName", (object?)category?.Name ?? DBNull.Value), ("$private", privateNote),
            ("$hours", category?.IncludedInScheduledHours == true ? 1 : 0), ("$rotation", category?.AffectsRotation == true ? 1 : 0), ("$visible", category?.PubliclyVisible == true ? 1 : 0), ("$publicSnapshot", publicSnapshot));
        Audit(connection, transaction, actor.Id, "availability.created", id, kind);
        transaction.Commit();
        return new(id, request.EmployeeId, request.StartDate, request.EndDate, kind, blocksWork, request.PublicNote?.Trim(), category?.Id, category?.Name, privateNote.Length == 0 ? null : privateNote);
    }

    public AvailabilityDto? UpdateAvailability(string id, AvailabilityRequest request, AppUser actor)
    {
        ValidateAvailability(request);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var existingCategoryId = Scalar(connection, transaction, "SELECT category_id FROM availability_records WHERE id=$id", ("$id", id)) as string;
        var category = ResolveAvailabilityCategory(connection, transaction, request.CategoryId, request.CategoryId is not null && request.CategoryId == existingCategoryId);
        var kind = category?.Kind ?? request.Kind;
        var blocksWork = category?.BlocksWork ?? request.BlocksWork;
        var privateNote = request.PrivateAdminNote?.Trim() ?? "";
        var publicSnapshot = category is { PubliclyVisible: true } visibleCategory
            ? string.IsNullOrWhiteSpace(request.PublicNote) ? visibleCategory.PublicNote : request.PublicNote.Trim()
            : "";
        var count = Execute(connection, transaction, "UPDATE availability_records SET employee_id=$employee,start_date=$start,end_date=$end,kind=$kind,blocks_work=$blocks,public_note=$note,category_id=$category,category_name_snapshot=$categoryName,private_admin_note=$private,included_in_scheduled_hours_snapshot=$hours,affects_rotation_snapshot=$rotation,publicly_visible_snapshot=$visible,public_note_snapshot=$publicSnapshot WHERE id=$id AND EXISTS(SELECT 1 FROM employees WHERE id=$employee AND active=1)",
            ("$employee", request.EmployeeId), ("$start", request.StartDate), ("$end", request.EndDate), ("$kind", kind), ("$blocks", blocksWork ? 1 : 0),
            ("$note", request.PublicNote?.Trim() ?? ""), ("$category", (object?)request.CategoryId ?? DBNull.Value), ("$categoryName", (object?)category?.Name ?? DBNull.Value), ("$private", privateNote),
            ("$hours", category?.IncludedInScheduledHours == true ? 1 : 0), ("$rotation", category?.AffectsRotation == true ? 1 : 0), ("$visible", category?.PubliclyVisible == true ? 1 : 0), ("$publicSnapshot", publicSnapshot), ("$id", id));
        if (count == 0) return null;
        Audit(connection, transaction, actor.Id, "availability.updated", id, kind);
        transaction.Commit();
        return new(id, request.EmployeeId, request.StartDate, request.EndDate, kind, blocksWork, request.PublicNote?.Trim(), category?.Id, category?.Name, privateNote.Length == 0 ? null : privateNote);
    }

    public bool DeleteAvailability(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "DELETE FROM availability_records WHERE id=$id", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "availability.deleted", id, "");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<HolidayDto> ListHolidays(int? year = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT h.id,h.holiday_date,h.name,h.kind,h.work_allowed,h.department_id,d.name,h.is_active,h.required_workers,h.maximum_workers,h.special_start_time,h.special_end_time,h.special_break_minutes FROM holidays h LEFT JOIN departments d ON d.id=h.department_id WHERE ($year IS NULL OR substr(h.holiday_date,1,4)=$year) ORDER BY h.holiday_date,h.name COLLATE NOCASE,d.name COLLATE NOCASE";
        command.Parameters.AddWithValue("$year", (object?)(year?.ToString("D4", CultureInfo.InvariantCulture)) ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<HolidayDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetInt64(4) == 1, reader.IsDBNull(5) ? null : reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetInt64(7) == 1, reader.IsDBNull(8) ? null : reader.GetInt32(8), reader.IsDBNull(9) ? null : reader.GetInt32(9), reader.IsDBNull(10) ? null : reader.GetString(10), reader.IsDBNull(11) ? null : reader.GetString(11), reader.IsDBNull(12) ? null : reader.GetInt32(12)));
        return items;
    }

    public HolidayCatalogImportResult ImportNationalHolidays(int year, AppUser actor)
    {
        var catalog = NationalHolidayCatalog.ForYear(year);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var added = 0;
        foreach (var item in catalog)
        {
            var id = Guid.NewGuid().ToString("D");
            added += Execute(connection, transaction,
                "INSERT INTO holidays(id,holiday_date,name,kind,work_allowed,department_id,is_active) SELECT $id,$date,$name,'national',0,NULL,1 WHERE NOT EXISTS(SELECT 1 FROM holidays WHERE holiday_date=$date AND department_id IS NULL AND is_active=1)",
                ("$id", id), ("$date", item.Date), ("$name", item.Name));
        }
        var skipped = catalog.Count - added;
        Audit(connection, transaction, actor.Id, "holiday.national_catalog_imported", year.ToString(CultureInfo.InvariantCulture), $"Adicionados: {added}; ignorados por já existir registro na data: {skipped}.");
        transaction.Commit();
        return new HolidayCatalogImportResult(year, added, skipped);
    }

    public HolidayDto AddHoliday(HolidayRequest request, AppUser actor)
    {
        ValidateHoliday(request);
        ValidateHolidayOverrides(request);
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (request.IsActive && HolidayScopeOccupied(connection, transaction, request.Date, request.DepartmentId, null)) throw new ArgumentException("Já existe uma regra ativa para essa data e escopo.");
        Execute(connection, transaction, "INSERT INTO holidays(id,holiday_date,name,kind,work_allowed,department_id,is_active,required_workers,maximum_workers,special_start_time,special_end_time,special_break_minutes) VALUES($id,$date,$name,$kind,$work,$department,$active,$required,$maximum,$start,$end,$break)", ("$id", id), ("$date", request.Date), ("$name", request.Name.Trim()), ("$kind", request.Kind), ("$work", request.WorkAllowed ? 1 : 0), ("$department", (object?)request.DepartmentId ?? DBNull.Value), ("$active", request.IsActive ? 1 : 0), ("$required", (object?)request.RequiredWorkers ?? DBNull.Value), ("$maximum", (object?)request.MaximumWorkers ?? DBNull.Value), ("$start", (object?)request.SpecialStartTime ?? DBNull.Value), ("$end", (object?)request.SpecialEndTime ?? DBNull.Value), ("$break", (object?)request.SpecialBreakMinutes ?? DBNull.Value));
        Audit(connection, transaction, actor.Id, "holiday.created", id, request.Kind);
        transaction.Commit();
        return new(id, request.Date, request.Name.Trim(), request.Kind, request.WorkAllowed, request.DepartmentId, null, request.IsActive, request.RequiredWorkers, request.MaximumWorkers, request.SpecialStartTime, request.SpecialEndTime, request.SpecialBreakMinutes);
    }

    public HolidayDto? UpdateHoliday(string id, HolidayRequest request, AppUser actor)
    {
        ValidateHoliday(request);
        ValidateHolidayOverrides(request);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (request.IsActive && HolidayScopeOccupied(connection, transaction, request.Date, request.DepartmentId, id)) throw new ArgumentException("Já existe uma regra ativa para essa data e escopo.");
        var count = Execute(connection, transaction, "UPDATE holidays SET holiday_date=$date,name=$name,kind=$kind,work_allowed=$work,department_id=$department,is_active=$active,required_workers=$required,maximum_workers=$maximum,special_start_time=$start,special_end_time=$end,special_break_minutes=$break WHERE id=$id", ("$date", request.Date), ("$name", request.Name.Trim()), ("$kind", request.Kind), ("$work", request.WorkAllowed ? 1 : 0), ("$department", (object?)request.DepartmentId ?? DBNull.Value), ("$active", request.IsActive ? 1 : 0), ("$required", (object?)request.RequiredWorkers ?? DBNull.Value), ("$maximum", (object?)request.MaximumWorkers ?? DBNull.Value), ("$start", (object?)request.SpecialStartTime ?? DBNull.Value), ("$end", (object?)request.SpecialEndTime ?? DBNull.Value), ("$break", (object?)request.SpecialBreakMinutes ?? DBNull.Value), ("$id", id));
        if (count == 0) return null;
        Audit(connection, transaction, actor.Id, "holiday.updated", id, request.Kind);
        transaction.Commit();
        return new(id, request.Date, request.Name.Trim(), request.Kind, request.WorkAllowed, request.DepartmentId, null, request.IsActive, request.RequiredWorkers, request.MaximumWorkers, request.SpecialStartTime, request.SpecialEndTime, request.SpecialBreakMinutes);
    }

    public bool DeleteHoliday(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "UPDATE holidays SET is_active=0 WHERE id=$id AND is_active=1", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "holiday.deactivated", id, "");
        transaction.Commit();
        return true;
    }

    public IReadOnlyList<AuditEventDto> ListAuditEvents(int limit = 200)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT a.id,a.user_id,u.username,a.event_type,a.entity_id,a.created_at,a.details FROM audit_events a LEFT JOIN users u ON u.id=a.user_id ORDER BY a.created_at DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));
        using var reader = command.ExecuteReader();
        var items = new List<AuditEventDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), reader.GetString(6)));
        return items;
    }

    public void RecordSystemAudit(string? userId, string eventType, string? entityId, string details)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO audit_events(id,user_id,event_type,entity_id,created_at,details) VALUES($id,$user,$type,$entity,$created,$details)",
            ("$id", Guid.NewGuid().ToString("D")), ("$user", (object?)userId ?? DBNull.Value), ("$type", eventType), ("$entity", (object?)entityId ?? DBNull.Value), ("$created", Now()), ("$details", details));
        transaction.Commit();
    }

    public IReadOnlyList<ScheduleSummaryDto> ListSchedules(bool publicOnly = false, int? year = null, int? month = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT s.id,s.year,s.month,s.department_id,d.name,CASE WHEN s.is_closed=1 THEN 'closed' ELSE s.status END,s.created_at,(SELECT p.source_schedule_id FROM schedule_proposals p WHERE p.schedule_id=s.id) FROM schedules s LEFT JOIN departments d ON d.id=s.department_id WHERE ($publicOnly=0 OR (s.status='published' AND s.is_closed=0)) AND ($year IS NULL OR s.year=$year) AND ($month IS NULL OR s.month=$month) ORDER BY s.year DESC,s.month DESC,d.name COLLATE NOCASE";
        command.Parameters.AddWithValue("$publicOnly", publicOnly ? 1 : 0);
        command.Parameters.AddWithValue("$year", (object?)year ?? DBNull.Value);
        command.Parameters.AddWithValue("$month", (object?)month ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var items = new List<ScheduleSummaryDto>();
        while (reader.Read()) items.Add(new(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7)));
        return items;
    }

    public ScheduleDto? GetSchedule(string id, bool publicOnly = false)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT s.id,s.year,s.month,s.department_id,d.name,CASE WHEN s.is_closed=1 THEN 'closed' ELSE s.status END,s.created_at,(SELECT p.source_schedule_id FROM schedule_proposals p WHERE p.schedule_id=s.id) FROM schedules s LEFT JOIN departments d ON d.id=s.department_id WHERE s.id=$id AND ($publicOnly=0 OR (s.status='published' AND s.is_closed=0))";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$publicOnly", publicOnly ? 1 : 0);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        var summary = new ScheduleSummaryDto(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7));
        reader.Close();
        var entries = ListEntries(connection, id, publicOnly);
        return new(summary.Id, summary.Year, summary.Month, summary.DepartmentId, summary.DepartmentName, summary.Status, summary.CreatedAt, entries, summary.SourceScheduleId);
    }

    public IReadOnlyList<PublicScheduleDto> ListPublicSchedules(int year, int month)
    {
        var publicSchedules = ListSchedules(publicOnly: true, year, month);
        return publicSchedules.Select(summary =>
        {
            var schedule = GetSchedule(summary.Id)!;
            var occurrenceData = ListScheduleOccurrenceData(schedule.Id);
            var holidayLabels = ListScheduleHolidayLabels(schedule.Id, publishedOnly: true);
            var entries = schedule.Entries.Select(entry =>
            {
                var holiday = holidayLabels.GetValueOrDefault(entry.Date);
                var occurrence = occurrenceData.GetValueOrDefault((entry.EmployeeId, entry.Date));
                return new PublicScheduleEntryDto(entry.EmployeeName, entry.Date, entry.Status, entry.Status == "work" ? entry.StartTime : null, entry.Status == "work" ? entry.EndTime : null,
                    occurrence.Note, holiday.Name, holiday.Kind, occurrence.Abbreviation, occurrence.Color);
            }).ToArray();
            return new PublicScheduleDto(schedule.Year, schedule.Month, schedule.DepartmentName, schedule.Status, entries);
        }).ToArray();
    }

    public IReadOnlyDictionary<string, (string? Name, string? Kind)> ListScheduleHolidayLabels(string scheduleId, bool publishedOnly = false)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT h.holiday_date,h.holiday_name,h.holiday_kind FROM schedule_holiday_snapshots h JOIN schedules s ON s.id=h.schedule_id WHERE h.schedule_id=$schedule AND h.is_holiday=1 AND ($published=0 OR (s.status='published' AND s.is_closed=0)) ORDER BY h.holiday_date";
        command.Parameters.AddWithValue("$schedule", scheduleId);
        command.Parameters.AddWithValue("$published", publishedOnly ? 1 : 0);
        using var reader = command.ExecuteReader();
        var result = new Dictionary<string, (string? Name, string? Kind)>(StringComparer.Ordinal);
        while (reader.Read()) result[reader.GetString(0)] = (reader.IsDBNull(1) ? null : reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2));
        return result;
    }

    public IReadOnlyDictionary<(string EmployeeId, string Date), string> ListScheduleOccurrenceNotes(string scheduleId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT employee_id,work_date,public_occurrence_note FROM schedule_entries WHERE schedule_id=$schedule AND public_occurrence_note<>'' AND EXISTS(SELECT 1 FROM schedules WHERE id=$schedule AND status='published' AND is_closed=0)";
        command.Parameters.AddWithValue("$schedule", scheduleId);
        using var reader = command.ExecuteReader();
        var result = new Dictionary<(string EmployeeId, string Date), string>();
        while (reader.Read()) result[(reader.GetString(0), reader.GetString(1))] = reader.GetString(2);
        return result;
    }

    public IReadOnlyDictionary<(string EmployeeId, string Date), (string? Note, string? Abbreviation, string? Color)> ListScheduleOccurrenceData(string scheduleId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT employee_id,work_date,public_occurrence_note,occurrence_abbreviation,occurrence_color FROM schedule_entries WHERE schedule_id=$schedule AND (public_occurrence_note<>'' OR occurrence_abbreviation<>'') AND EXISTS(SELECT 1 FROM schedules WHERE id=$schedule AND status='published' AND is_closed=0)";
        command.Parameters.AddWithValue("$schedule", scheduleId);
        using var reader = command.ExecuteReader();
        var result = new Dictionary<(string EmployeeId, string Date), (string? Note, string? Abbreviation, string? Color)>();
        while (reader.Read())
        {
            var note = reader.IsDBNull(2) ? null : reader.GetString(2);
            var abbr = reader.IsDBNull(3) ? null : reader.GetString(3);
            var color = reader.IsDBNull(4) ? null : reader.GetString(4);
            result[(reader.GetString(0), reader.GetString(1))] = (string.IsNullOrEmpty(note) ? null : note, string.IsNullOrEmpty(abbr) ? null : abbr, string.IsNullOrEmpty(color) ? null : color);
        }
        return result;
    }

    public ScheduleDto? GenerateScheduleProposal(string sourceScheduleId, AppUser actor, int patternOffset = 0, CancellationToken cancellationToken = default)
    {
        using var connection = Open();
        using var source = connection.CreateCommand();
        source.CommandText = "SELECT year,month,department_id FROM schedules WHERE id=$id";
        source.Parameters.AddWithValue("$id", sourceScheduleId);
        using var reader = source.ExecuteReader();
        if (!reader.Read()) return null;
        var year = reader.GetInt32(0);
        var month = reader.GetInt32(1);
        var departmentId = reader.IsDBNull(2) ? null : reader.GetString(2);
        reader.Close();
        return GenerateSchedule(year, month, departmentId, actor, patternOffset, cancellationToken, sourceScheduleId);
    }

    public ScheduleDto GenerateSchedule(int year, int month, string? departmentId, AppUser actor, int patternOffset = 0, CancellationToken cancellationToken = default, string? sourceScheduleId = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (year < 2000 || year > 2100 || month is < 1 or > 12) throw new ArgumentException("Ano ou mês inválido.");
        if (patternOffset is < 0 or > 6) throw new ArgumentException("A variação deve estar entre 1 e 7.");
        var id = Guid.NewGuid().ToString("D");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        cancellationToken.ThrowIfCancellationRequested();
        EnsureDepartment(connection, transaction, departmentId);
        var lockedStatuses = new Dictionary<(string EmployeeId, DateOnly Date), (string Status, string ShiftId)>();
        var manualAnchors = new HashSet<(string EmployeeId, DateOnly Date)>();
        var explicitlyLockedStatuses = new HashSet<(string EmployeeId, DateOnly Date)>();
        var sourceStatuses = new Dictionary<(string EmployeeId, DateOnly Date), string>();
        if (sourceScheduleId is not null)
        {
            using var source = connection.CreateCommand();
            source.Transaction = transaction;
            source.CommandText = "SELECT year,month,department_id,status,is_closed FROM schedules WHERE id=$id";
            source.Parameters.AddWithValue("$id", sourceScheduleId);
            using var reader = source.ExecuteReader();
            if (!reader.Read()) throw new InvalidOperationException("O rascunho de origem não existe mais.");
            var sourceMatches = reader.GetInt32(0) == year && reader.GetInt32(1) == month && (reader.IsDBNull(2) ? null : reader.GetString(2)) == departmentId;
            var sourceIsEditable = reader.GetString(3) == "draft" && reader.GetInt64(4) == 0;
            reader.Close();
            if (!sourceMatches) throw new InvalidOperationException("O período ou setor do rascunho de origem foi alterado.");
            if (!sourceIsEditable) throw new InvalidOperationException("Somente um rascunho aberto pode originar uma nova proposta.");
            using var locks = connection.CreateCommand();
            locks.Transaction = transaction;
            locks.CommandText = "SELECT employee_id,work_date,status,shift_id,is_locked,is_manual_anchor FROM schedule_entries WHERE schedule_id=$id";
            locks.Parameters.AddWithValue("$id", sourceScheduleId);
            using var lockReader = locks.ExecuteReader();
            while (lockReader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var key = (lockReader.GetString(0), DateOnly.ParseExact(lockReader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture));
                var status = lockReader.GetString(2);
                sourceStatuses[key] = status;
                var isManualAnchor = lockReader.GetInt64(5) == 1;
                if (isManualAnchor) manualAnchors.Add(key);
                if (lockReader.GetInt64(4) == 1) explicitlyLockedStatuses.Add(key);
                if (lockReader.GetInt64(4) == 1 || isManualAnchor)
                    lockedStatuses[key] = (status, lockReader.IsDBNull(3) ? "default" : NormalizeShiftId(lockReader.GetString(3)));
            }
        }
        using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT 1 FROM schedules s WHERE s.year=$year AND s.month=$month AND s.department_id IS $department AND s.status='draft' AND s.is_closed=0 AND ($source IS NULL OR s.id<>$source) AND NOT EXISTS(SELECT 1 FROM schedule_proposals p WHERE p.schedule_id=s.id) LIMIT 1";
            exists.Parameters.AddWithValue("$year", year);
            exists.Parameters.AddWithValue("$month", month);
            exists.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            exists.Parameters.AddWithValue("$source", (object?)sourceScheduleId ?? DBNull.Value);
            if (exists.ExecuteScalar() is not null) throw new InvalidOperationException("Já existe uma escala para este período e setor. Não foi sobrescrita.");
        }

        var employees = new List<(string Id, string Name, string? GroupId, string? SubgroupId, int WeeklyMinutes, bool MonthlyInvert, string? ShiftId, string? AlternateShiftId)>();
        var first = new DateOnly(year, month, 1);
        var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var config = ReadSchedulingConfig(connection, transaction);
        var employmentPeriods = new Dictionary<string, (DateOnly? Start, DateOnly? End)>(StringComparer.Ordinal);
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "SELECT e.id,e.name,e.group_id,e.subgroup_id,COALESCE(e.contract_weekly_minutes,g.contract_weekly_minutes,d.contract_weekly_minutes,$global),COALESCE(g.monthly_invert,0),g.shift_id,g.alternate_shift_id,e.employment_start_date,e.employment_end_date FROM employees e LEFT JOIN departments d ON d.id=e.department_id LEFT JOIN work_groups g ON g.id=e.group_id WHERE e.active=1 AND ($department IS NULL OR e.department_id=$department) AND (e.employment_start_date IS NULL OR e.employment_start_date<=$last) AND (e.employment_end_date IS NULL OR e.employment_end_date>=$first) ORDER BY e.name COLLATE NOCASE,e.id";
            command.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            command.Parameters.AddWithValue("$global", config.WeeklyMinutes);
            command.Parameters.AddWithValue("$first", first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$last", last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                employees.Add((reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetInt32(4), reader.GetInt64(5) == 1, reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7)));
                employmentPeriods[reader.GetString(0)] = (reader.IsDBNull(8) ? null : ParseDateOnly(reader.GetString(8), "data de admissão"), reader.IsDBNull(9) ? null : ParseDateOnly(reader.GetString(9), "data de desligamento"));
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (employees.Count == 0) throw new InvalidOperationException("Cadastre ao menos um colaborador ativo antes de gerar a escala.");

        var employeeDepartmentIds = new Dictionary<string, string?>(StringComparer.Ordinal);
        using (var employeeDepartments = connection.CreateCommand())
        {
            employeeDepartments.Transaction = transaction;
            employeeDepartments.CommandText = "SELECT id,department_id FROM employees WHERE active=1 AND ($department IS NULL OR department_id=$department)";
            employeeDepartments.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            using var reader = employeeDepartments.ExecuteReader();
            while (reader.Read()) employeeDepartmentIds[reader.GetString(0)] = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        var employeeIds = employees.Select(employee => employee.Id).ToHashSet(StringComparer.Ordinal);
        var missingLockedEmployees = lockedStatuses.Keys.Select(key => key.EmployeeId).Distinct(StringComparer.Ordinal).Where(employeeId => !employeeIds.Contains(employeeId)).ToArray();
        if (missingLockedEmployees.Length > 0) throw new InvalidOperationException("A proposta não pode preservar bloqueios: há colaboradores bloqueados que não pertencem mais à equipe ativa deste setor.");
        var mustWorkTogether = new List<(string EmployeeId, string RelatedEmployeeId)>();
        var cannotShareDayOff = new List<(string EmployeeId, string RelatedEmployeeId)>();
        using (var constraints = connection.CreateCommand())
        {
            constraints.Transaction = transaction;
            constraints.CommandText = "SELECT employee_id,related_employee_id,kind FROM employee_constraints";
            using var reader = constraints.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var employeeId = reader.GetString(0);
                var relatedEmployeeId = reader.GetString(1);
                var kind = reader.GetString(2);
                if (!employeeIds.Contains(employeeId) || !employeeIds.Contains(relatedEmployeeId)) continue;
                if (kind == "must_not_work_together")
                    throw new InvalidOperationException($"A restrição obrigatória entre {employees.First(item => item.Id == employeeId).Name} e {employees.First(item => item.Id == relatedEmployeeId).Name} é incompatível com o regime 5×2: em uma semana de sete dias, dois colaboradores que trabalham cinco dias necessariamente trabalham juntos em pelo menos três dias.");
                if (kind == "must_work_together") mustWorkTogether.Add((employeeId, relatedEmployeeId));
                else if (kind == "cannot_share_day_off") cannotShareDayOff.Add((employeeId, relatedEmployeeId));
            }
        }
        var componentParent = employees.ToDictionary(employee => employee.Id, employee => employee.Id, StringComparer.Ordinal);
        string FindComponent(string employeeId)
        {
            var root = employeeId;
            while (componentParent[root] != root) root = componentParent[root];
            while (componentParent[employeeId] != employeeId)
            {
                var parent = componentParent[employeeId];
                componentParent[employeeId] = root;
                employeeId = parent;
            }
            return root;
        }
        foreach (var (employeeId, relatedEmployeeId) in mustWorkTogether)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var firstRoot = FindComponent(employeeId);
            var secondRoot = FindComponent(relatedEmployeeId);
            if (firstRoot != secondRoot) componentParent[secondRoot] = firstRoot;
        }
        // Grupos com sync_schedules=1: todos os membros compartilham os mesmos dias de folga.
        using (var syncCmd = connection.CreateCommand())
        {
            syncCmd.Transaction = transaction;
            syncCmd.CommandText = "SELECT id FROM work_groups WHERE sync_schedules=1";
            using var syncReader = syncCmd.ExecuteReader();
            while (syncReader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var syncGroupId = syncReader.GetString(0);
                var members = employees.Where(e => e.GroupId == syncGroupId).Select(e => e.Id).ToList();
                for (var i = 1; i < members.Count; i++)
                {
                    var r1 = FindComponent(members[0]);
                    var r2 = FindComponent(members[i]);
                    if (r1 != r2) componentParent[r2] = r1;
                }
            }
        }
        // Subgrupos com sync_sunday=1: membros compartilham o mesmo status no domingo de cada semana.
        var sundaySyncSubgroups = new List<List<string>>();
        using (var ssg = connection.CreateCommand())
        {
            ssg.Transaction = transaction;
            ssg.CommandText = "SELECT id FROM subgroups WHERE sync_sunday=1";
            using var ssgReader = ssg.ExecuteReader();
            while (ssgReader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sgId = ssgReader.GetString(0);
                var members = employees.Where(e => e.SubgroupId == sgId).Select(e => e.Id).ToList();
                if (members.Count > 1) sundaySyncSubgroups.Add(members);
            }
        }
        var employeeComponents = employees.GroupBy(employee => FindComponent(employee.Id), StringComparer.Ordinal)
            .Select(group => group.OrderBy(employee => employee.Name, StringComparer.OrdinalIgnoreCase).ThenBy(employee => employee.Id, StringComparer.Ordinal).ToArray())
            .ToArray();
        var componentByEmployee = employeeComponents.SelectMany(component => component.Select(employee => (employee.Id, Component: component)))
            .ToDictionary(item => item.Id, item => item.Component, StringComparer.Ordinal);

        var holidayPolicies = GetEffectiveHolidays(connection, transaction, departmentId, first, last);
        var createdAt = Now();
        Execute(connection, transaction, "INSERT INTO schedules(id,year,month,department_id,status,created_at,created_by) VALUES($id,$year,$month,$department,'draft',$created,$user)",
            ("$id", id), ("$year", year), ("$month", month), ("$department", (object?)departmentId ?? DBNull.Value), ("$created", createdAt), ("$user", actor.Id));
        var daysInMonth = DateTime.DaysInMonth(year, month);
        for (var snapshotDate = first; snapshotDate <= last; snapshotDate = snapshotDate.AddDays(1))
        {
            var hasHoliday = holidayPolicies.TryGetValue(snapshotDate, out var holidaySnapshot);
            Execute(connection, transaction, "INSERT INTO schedule_holiday_snapshots(schedule_id,holiday_date,is_holiday,work_allowed,required_workers,maximum_workers,special_start_time,special_end_time,special_break_minutes,holiday_name,holiday_kind) VALUES($schedule,$date,$holiday,$work,$required,$maximum,$start,$end,$break,$name,$kind)",
                ("$schedule", (object)id), ("$date", (object)snapshotDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$holiday", (object)(hasHoliday ? 1 : 0)),
                ("$work", hasHoliday ? (object)(holidaySnapshot!.WorkAllowed ? 1 : 0) : DBNull.Value),
                ("$required", hasHoliday ? (object?)holidaySnapshot!.RequiredWorkers ?? DBNull.Value : DBNull.Value),
                ("$maximum", hasHoliday ? (object?)holidaySnapshot!.MaximumWorkers ?? DBNull.Value : DBNull.Value),
                ("$start", hasHoliday ? (object?)holidaySnapshot!.StartTime ?? DBNull.Value : DBNull.Value),
                ("$end", hasHoliday ? (object?)holidaySnapshot!.EndTime ?? DBNull.Value : DBNull.Value),
                ("$break", hasHoliday ? (object?)holidaySnapshot!.BreakMinutes ?? DBNull.Value : DBNull.Value),
                ("$name", hasHoliday ? (object)holidaySnapshot!.Name : DBNull.Value), ("$kind", hasHoliday ? (object)holidaySnapshot!.Kind : DBNull.Value));
        }
        var employeeShiftIds = employees.ToDictionary(employee => employee.Id, employee => EffectiveGroupShiftId(employee.MonthlyInvert, employee.ShiftId, employee.AlternateShiftId, month), StringComparer.Ordinal);
        // Célula bloqueada com turno sem horário configurado é aceita no rascunho; o validador expõe o problema.
        foreach (var (employeeId, relatedEmployeeId) in mustWorkTogether)
            if (employeeShiftIds[employeeId] != employeeShiftIds[relatedEmployeeId])
                throw new InvalidOperationException("Uma relação 'trabalhar juntos' não pode ligar colaboradores atribuídos a turnos diferentes no período.");
        var nonWorkingHolidays = GetNonWorkingHolidayDates(connection, transaction, departmentId, first.AddDays(-(int)first.DayOfWeek), last.AddDays(6 - (int)last.DayOfWeek));
        var retroactiveRestByEmployee = new Dictionary<string, RetroactiveRestDto>(StringComparer.Ordinal);
        using (var retroactive = connection.CreateCommand())
        {
            retroactive.Transaction = transaction;
            retroactive.CommandText = "SELECT employee_id,enabled,reference_day,reference_week_start,effective_from,effective_through,updated_at FROM employee_retroactive_rest WHERE employee_id IN (SELECT id FROM employees WHERE active=1 AND ($department IS NULL OR department_id=$department))";
            retroactive.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            using var reader = retroactive.ExecuteReader();
            while (reader.Read()) retroactiveRestByEmployee[reader.GetString(0)] = ReadRetroactiveRest(reader);
        }
        DateOnly? RequiredRetroactiveDate(string employeeId, DateOnly weekStart)
        {
            if (!retroactiveRestByEmployee.TryGetValue(employeeId, out var setting) || !setting.Enabled) return null;
            var referenceWeek = ParseDateOnly(setting.ReferenceWeekStart, "semana de referência");
            var date = RetroactiveRestCycle.GetRequiredDate(weekStart, referenceWeek, (DayOfWeek)setting.ReferenceDay);
            // Inclusive effective dates qualify the computed occurrence, not the whole week.
            if (!RetroactiveRestCycle.IsEffective(date, setting.Enabled,
                setting.EffectiveFrom is null ? null : ParseDateOnly(setting.EffectiveFrom, "início da vigência"),
                setting.EffectiveThrough is null ? null : ParseDateOnly(setting.EffectiveThrough, "fim da vigência"))) return null;
            // A deliberately locked work cell is an occurrence-specific administrator override.
            if (lockedStatuses.TryGetValue((employeeId, date), out var locked) && locked.Status == "work") return null;
            return date;
        }
        var staticStaffingMinimums = new List<(int Required, string GroupId, string? SubgroupId)>();
        using (var groupMinimums = connection.CreateCommand())
        {
            groupMinimums.Transaction = transaction;
            groupMinimums.CommandText = "SELECT id,min_staff FROM work_groups WHERE department_id=$department AND min_staff IS NOT NULL";
            groupMinimums.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            using var reader = groupMinimums.ExecuteReader();
            while (reader.Read()) staticStaffingMinimums.Add((reader.GetInt32(1), reader.GetString(0), null));
        }
        using (var subgroupMinimums = connection.CreateCommand())
        {
            subgroupMinimums.Transaction = transaction;
            subgroupMinimums.CommandText = "SELECT g.id,s.id,s.min_staff FROM subgroups s JOIN work_groups g ON g.id=s.group_id WHERE g.department_id=$department AND s.min_staff IS NOT NULL";
            subgroupMinimums.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            using var reader = subgroupMinimums.ExecuteReader();
            while (reader.Read()) staticStaffingMinimums.Add((reader.GetInt32(2), reader.GetString(0), reader.GetString(1)));
        }
        var adjacentStates = new Dictionary<(string EmployeeId, DateOnly Date), string>();
        using (var adjacentCommand = connection.CreateCommand())
        {
            adjacentCommand.Transaction = transaction;
            adjacentCommand.CommandText = "SELECT e.employee_id,e.work_date,e.status FROM schedule_entries e JOIN schedules s ON s.id=e.schedule_id WHERE s.department_id IS $department AND e.work_date BETWEEN $from AND $through ORDER BY s.created_at DESC";
            adjacentCommand.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            adjacentCommand.Parameters.AddWithValue("$from", first.AddDays(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            adjacentCommand.Parameters.AddWithValue("$through", last.AddDays(6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var adjacentReader = adjacentCommand.ExecuteReader();
            while (adjacentReader.Read())
            {
                if (!DateOnly.TryParseExact(adjacentReader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var adjacentDate)) continue;
                var key = (adjacentReader.GetString(0), adjacentDate);
                if (employees.Any(employee => employee.Id == key.Item1) && !adjacentStates.ContainsKey(key)) adjacentStates[key] = adjacentReader.GetString(2);
            }
        }
        // Sunday rotation is derived only from published schedules. Drafts can be
        // regenerated or discarded without advancing the sector's rotation.
        var sundayWorkCount = employees.ToDictionary(employee => employee.Id, _ => 0);
        using (var rotationCommand = connection.CreateCommand())
        {
            rotationCommand.Transaction = transaction;
            rotationCommand.CommandText = """
                SELECT e.employee_id,COUNT(DISTINCT e.work_date)
                FROM schedule_entries e JOIN schedules s ON s.id=e.schedule_id
                WHERE s.department_id IS $department AND s.status='published'
                  AND (e.status='work' OR e.occurrence_affects_rotation=1) AND strftime('%w',e.work_date)='0' AND e.work_date < $first
                GROUP BY e.employee_id
                """;
            rotationCommand.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            rotationCommand.Parameters.AddWithValue("$first", first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var rotationReader = rotationCommand.ExecuteReader();
            while (rotationReader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (sundayWorkCount.ContainsKey(rotationReader.GetString(0)))
                    sundayWorkCount[rotationReader.GetString(0)] = rotationReader.GetInt32(1);
            }
        }
        var entries = new Dictionary<(string EmployeeId, DateOnly Date), string>();
        var offDaysByEmployeeWeek = new Dictionary<(string EmployeeId, DateOnly WeekStart), HashSet<DateOnly>>();
        var blockedByEmployee = new Dictionary<string, HashSet<DateOnly>>();
        var preferredByEmployee = new Dictionary<string, HashSet<DateOnly>>();
        bool MatchesRestDayScope((string Id, string Name, string? GroupId, string? SubgroupId, int WeeklyMinutes, bool MonthlyInvert, string? ShiftId, string? AlternateShiftId) employee, RestDayRuleDto rule, DateOnly date) =>
            (rule.DepartmentId is null || employeeDepartmentIds.GetValueOrDefault(employee.Id) == rule.DepartmentId)
            && (rule.GroupId is null || employee.GroupId == rule.GroupId)
            && (rule.SubgroupId is null || employee.SubgroupId == rule.SubgroupId)
            && (rule.ShiftId is null || ShiftIdFor(employee.Id, date) == NormalizeShiftId(rule.ShiftId));
        bool ExceedsConsecutiveLimit(string employeeId, DateOnly weekStart, HashSet<DateOnly> candidateOffDays)
        {
            if (config.MaxConsecutiveWorkDays is not { } limit) return false;
            var streak = 0;
            for (var day = weekStart.AddDays(-6); day <= weekStart.AddDays(6); day = day.AddDays(1))
            {
                string? status;
                if (day >= weekStart && day <= weekStart.AddDays(6)) status = candidateOffDays.Contains(day) ? "off" : "work";
                else if (entries.TryGetValue((employeeId, day), out var existing)) status = existing;
                else if (adjacentStates.TryGetValue((employeeId, day), out var adjacentStatus)) status = adjacentStatus;
                else status = null;
                if (status is null || status == "off") streak = 0;
                else if (++streak > limit && day >= first) return true;
            }
            return false;
        }
        foreach (var employee in employees)
        {
            cancellationToken.ThrowIfCancellationRequested();
            blockedByEmployee[employee.Id] = GetUnavailableDates(connection, transaction, employee.Id, departmentId, first.AddDays(-(int)first.DayOfWeek), last.AddDays(6 - (int)last.DayOfWeek));
            preferredByEmployee[employee.Id] = GetPreferredOffDates(connection, transaction, employee.Id, first.AddDays(-(int)first.DayOfWeek), last.AddDays(6 - (int)last.DayOfWeek));
        }
        var rotationAffectedDates = new HashSet<(string EmployeeId, DateOnly Date)>();
        using (var rotationOccurrences = connection.CreateCommand())
        {
            rotationOccurrences.Transaction = transaction;
            rotationOccurrences.CommandText = "SELECT employee_id,start_date,end_date FROM availability_records WHERE affects_rotation_snapshot=1 AND start_date<=$last AND end_date>=$first";
            rotationOccurrences.Parameters.AddWithValue("$first", first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            rotationOccurrences.Parameters.AddWithValue("$last", last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var occurrenceReader = rotationOccurrences.ExecuteReader();
            while (occurrenceReader.Read())
            {
                var employeeId = occurrenceReader.GetString(0);
                var start = DateOnly.ParseExact(occurrenceReader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var end = DateOnly.ParseExact(occurrenceReader.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                for (var affectedDate = start < first ? first : start; affectedDate <= (end > last ? last : end); affectedDate = affectedDate.AddDays(1))
                    rotationAffectedDates.Add((employeeId, affectedDate));
            }
        }
        var firstWeek = first.AddDays(-(int)first.DayOfWeek);
        var finalWeek = last.AddDays(-(int)last.DayOfWeek);
        foreach (var employee in employees)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Execute(connection, transaction, "INSERT INTO schedule_employees(schedule_id,employee_id) VALUES($schedule,$employee)", ("$schedule", id), ("$employee", employee.Id));
        }
        var constrainedComponentOrder = employeeComponents
            .OrderByDescending(component => cannotShareDayOff.Count(pair => component.Any(member => member.Id == pair.EmployeeId || member.Id == pair.RelatedEmployeeId)))
            .ThenBy(component => component.Min(member => sundayWorkCount[member.Id]))
            .ThenBy(component => component[0].Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(component => component[0].Id, StringComparer.Ordinal)
            .ToArray();
        IEnumerable<(int Required, string? GroupId, string? SubgroupId, string? ShiftId, bool SundayRotation)> DemandsFor(DateOnly date)
        {
            if (holidayPolicies.TryGetValue(date, out var holidayPolicy) && holidayPolicy.RequiredWorkers is { } holidayRequired)
            {
                if (holidayPolicy.WorkAllowed) yield return (holidayRequired, null, null, null, false);
                yield break;
            }
            // No-expediente holidays suspend ordinary daily, Sunday, group and subgroup coverage.
            if (nonWorkingHolidays.Contains(date)) yield break;
            var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            foreach (var demand in config.DailyStaffing.Where(item => (item.Date == dateText || item.DayOfWeek == (int)date.DayOfWeek) && (item.DepartmentId is null || item.DepartmentId == departmentId)))
                yield return (demand.RequiredWorkers, demand.GroupId, demand.SubgroupId, demand.ShiftId is null ? null : NormalizeShiftId(demand.ShiftId), false);
            if (date.DayOfWeek == DayOfWeek.Sunday && config.SundayStaffing is { } sundayRequired)
                yield return (sundayRequired, null, null, null, true);
            foreach (var minimum in staticStaffingMinimums)
                yield return (minimum.Required, minimum.GroupId, minimum.SubgroupId, null, false);
        }
        string ShiftIdFor(string employeeId, DateOnly date) => lockedStatuses.TryGetValue((employeeId, date), out var lockedCell) && lockedCell.Status == "work" ? lockedCell.ShiftId : employeeShiftIds[employeeId];
        bool InScope((string Id, string Name, string? GroupId, string? SubgroupId, int WeeklyMinutes, bool MonthlyInvert, string? ShiftId, string? AlternateShiftId) employee, DateOnly date, string? groupId, string? subgroupId, string? shiftId = null) =>
            (!(employmentPeriods[employee.Id].Start is { } start && date < start) && !(employmentPeriods[employee.Id].End is { } end && date > end))
            && (groupId is null || employee.GroupId == groupId) && (subgroupId is null || employee.SubgroupId == subgroupId) && (shiftId is null || ShiftIdFor(employee.Id, date) == shiftId);
        bool MeetsDailyMinimums(IReadOnlyDictionary<string, HashSet<DateOnly>> selectedOffDays, DateOnly weekStart)
        {
            foreach (var day in Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => day >= first && day <= last))
                foreach (var demand in DemandsFor(day))
                {
                    var available = employees.Count(employee => InScope(employee, day, demand.GroupId, demand.SubgroupId, demand.ShiftId)
                        && selectedOffDays.TryGetValue(componentByEmployee[employee.Id][0].Id, out var offDays) && !offDays.Contains(day));
                    if (available >= demand.Required) continue;
                    return false;
                }
            return true;
        }
        for (var weekStart = firstWeek; weekStart <= finalWeek; weekStart = weekStart.AddDays(7))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var leastSundayWorkCount = sundayWorkCount.Values.Min();
            var candidateOptions = new Dictionary<string, List<HashSet<DateOnly>>>(StringComparer.Ordinal);
            foreach (var component in constrainedComponentOrder)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var employee = component[0];
                var employeeIndex = employees.FindIndex(item => item.Id == employee.Id);
                var absoluteWeek = (weekStart.DayNumber - new DateOnly(1, 1, 7).DayNumber) / 7;
                var mandatoryEmploymentRest = Enumerable.Range(0, 7).Select(weekStart.AddDays)
                    .Where(day => component.Any(member => (employmentPeriods[member.Id].Start is { } start && day < start) || (employmentPeriods[member.Id].End is { } end && day > end)))
                    .ToHashSet();
                var restSlots = Math.Max(0, 2 - mandatoryEmploymentRest.Count);
                var eligibleRestDays = Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => !mandatoryEmploymentRest.Contains(day)).ToArray();
                var candidates = Enumerable.Range(0, 1 << eligibleRestDays.Length)
                    .Select(mask => new HashSet<DateOnly>(mandatoryEmploymentRest.Concat(eligibleRestDays.Where((_, index) => (mask & (1 << index)) != 0))))
                    .Where(off => off.Count == mandatoryEmploymentRest.Count + restSlots)
                    .Where(off => component.All(member => Enumerable.Range(0, 7).Select(weekStart.AddDays).All(day => !blockedByEmployee[member.Id].Contains(day) || off.Contains(day))))
                    .Where(off => component.All(member => Enumerable.Range(0, 7).Select(weekStart.AddDays).All(day => !lockedStatuses.TryGetValue((member.Id, day), out var lockedCell) || (lockedCell.Status == "off") == off.Contains(day))))
                    .Where(off => component.All(member => Enumerable.Range(0, 7).Select(weekStart.AddDays).All(day => day >= first && day <= last || !adjacentStates.TryGetValue((member.Id, day), out var previousStatus) || (previousStatus == "off") == off.Contains(day))))
                    .Where(off => component.All(member => RequiredRetroactiveDate(member.Id, weekStart) is not { } required || off.Contains(required)))
                    .Where(off => component.All(member => !ExceedsConsecutiveLimit(member.Id, weekStart, off)))
                    .Where(off => !cannotShareDayOff.Any(pair => component.Any(member => member.Id == pair.EmployeeId) && component.Any(member => member.Id == pair.RelatedEmployeeId)))
                    .OrderByDescending(off => component.Sum(member =>
                    {
                        var memberIndex = employees.FindIndex(item => item.Id == member.Id);
                        var legacyPatternInvert = member.MonthlyInvert && member.ShiftId is null && member.AlternateShiftId is null && month % 2 == 0 ? 3 : 0;
                        var firstOff = Mod(memberIndex + absoluteWeek + patternOffset + legacyPatternInvert, 7);
                        var secondOff = Mod(firstOff + 3, 7);
                        var sunday = weekStart.AddDays((int)DayOfWeek.Sunday);
                        var needsSundayCoverage = sunday >= first && sunday <= last && !nonWorkingHolidays.Contains(sunday) && config.SundayStaffing is { } sundayRequired
                            && entries.Count(pair => pair.Key.Date == sunday && pair.Value == "work") < sundayRequired;
                        var sourceStatusesPreserved = Enumerable.Range(0, 7)
                            .Select(weekStart.AddDays)
                            .Where(day => day >= first && day <= last)
                            .Count(day => sourceStatuses.TryGetValue((member.Id, day), out var sourceStatus)
                                && (sourceStatus == "off") == off.Contains(day));
                        return sourceStatusesPreserved * 100_000
                            + off.Count(day => (int)day.DayOfWeek == firstOff || (int)day.DayOfWeek == secondOff) * 1000
                            + off.Count(day => preferredByEmployee[member.Id].Contains(day)) * 200
                            + (needsSundayCoverage && !off.Contains(sunday) ? 2000 : 0)
                            - (!off.Any(day => day.DayOfWeek == DayOfWeek.Sunday) ? Math.Max(0, sundayWorkCount[member.Id] - leastSundayWorkCount) * 1000 : 0);
                    }))
                    .ThenBy(off => off.Min().DayNumber)
                    .ToList();
                candidateOptions[component[0].Id] = candidates;
            }

            HashSet<string>? strictSundayWorkers = null;
            if (config.StrictSundayRotation && config.SundayStaffing is { } strictTarget
                && weekStart >= first && weekStart <= last && !nonWorkingHolidays.Contains(weekStart))
            {
                var forcedComponents = constrainedComponentOrder.Where(component => component.Any(member =>
                        lockedStatuses.TryGetValue((member.Id, weekStart), out var locked) && locked.Status == "work"))
                    .ToArray();
                var selectedComponentKeys = forcedComponents.Select(component => component[0].Id).ToHashSet(StringComparer.Ordinal);
                strictSundayWorkers = forcedComponents.SelectMany(component => component).Select(member => member.Id).ToHashSet(StringComparer.Ordinal);
                var remaining = Math.Max(0, strictTarget - strictSundayWorkers.Count);
                var selectableComponents = constrainedComponentOrder
                    .Where(component => !selectedComponentKeys.Contains(component[0].Id)
                        && component.All(member => !lockedStatuses.TryGetValue((member.Id, weekStart), out var locked) || locked.Status != "off")
                        && candidateOptions[component[0].Id].Any(off => !off.Contains(weekStart)))
                    .OrderBy(component => component.Max(member => sundayWorkCount[member.Id]))
                    .ThenBy(component => component.Sum(member => sundayWorkCount[member.Id]))
                    .ThenBy(component => component[0].Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(component => component[0].Id, StringComparer.Ordinal)
                    .ToArray();
                foreach (var component in selectableComponents)
                {
                    if (component.Length > remaining) continue;
                    selectedComponentKeys.Add(component[0].Id);
                    foreach (var member in component) strictSundayWorkers.Add(member.Id);
                    remaining -= component.Length;
                    if (remaining == 0) break;
                }
                if (remaining > 0)
                {
                    // Melhor esforço: registrar inconsistência mas continuar geração.
                    Console.Error.WriteLine($"[warn] Rodízio estrito de domingo em {weekStart:yyyy-MM-dd}: necessários {strictTarget}, selecionados {strictTarget - remaining}.");
                }
                foreach (var component in constrainedComponentOrder)
                {
                    var key = component[0].Id;
                    candidateOptions[key] = candidateOptions[key]
                        .Where(off => component.All(member => off.Contains(weekStart) == !strictSundayWorkers.Contains(member.Id)))
                        .ToList();
                }
            }

            var chosenOffDays = new Dictionary<string, HashSet<DateOnly>>(StringComparer.Ordinal);
            var searchNodes = 0;
            const int maximumSearchNodes = 250_000;
            var candidateIndexes = new int[constrainedComponentOrder.Length];
            var componentIndex = 0;
            bool ExceedsDailyMaximum(string currentComponentKey, HashSet<DateOnly> candidate)
            {
                foreach (var day in Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => day >= first && day <= last))
                {
                    if (nonWorkingHolidays.Contains(day)) continue;
                    var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    foreach (var demand in config.DailyStaffing.Where(item => (item.Date == dateText || item.DayOfWeek == (int)day.DayOfWeek) && item.MaximumWorkers.HasValue && (item.DepartmentId is null || item.DepartmentId == departmentId)))
                    {
                        var shiftId = demand.ShiftId is null ? null : NormalizeShiftId(demand.ShiftId);
                        var serving = 0;
                        foreach (var employee in employees)
                        {
                            if (demand.GroupId is not null && employee.GroupId != demand.GroupId || demand.SubgroupId is not null && employee.SubgroupId != demand.SubgroupId || shiftId is not null && ShiftIdFor(employee.Id, day) != shiftId) continue;
                            var componentKey = componentByEmployee[employee.Id][0].Id;
                            HashSet<DateOnly>? assignedOff = componentKey == currentComponentKey ? candidate : chosenOffDays.GetValueOrDefault(componentKey);
                            if (assignedOff is not null && !assignedOff.Contains(day)) serving++;
                        }
                        if (serving > demand.MaximumWorkers!.Value) return true;
                    }
                    if (holidayPolicies.TryGetValue(day, out var specialHoliday) && specialHoliday.MaximumWorkers is { } holidayMaximum)
                    {
                        var holidayServing = employees.Count(employee => InScope(employee, day, null, null)
                            && (componentByEmployee[employee.Id][0].Id == currentComponentKey
                                ? !candidate.Contains(day)
                                : chosenOffDays.TryGetValue(componentByEmployee[employee.Id][0].Id, out var chosen) && !chosen.Contains(day)));
                        if (holidayServing > holidayMaximum) return true;
                    }
                    // Enforce sunday_staffing as a hard maximum even without StrictSundayRotation.
                    if (day.DayOfWeek == DayOfWeek.Sunday && config.SundayStaffing is { } sundayMax && strictSundayWorkers is null)
                    {
                        var sundayWorking = employees.Count(employee =>
                        {
                            var ck = componentByEmployee[employee.Id][0].Id;
                            var offSet = ck == currentComponentKey ? candidate : chosenOffDays.GetValueOrDefault(ck);
                            return offSet is not null && !offSet.Contains(day);
                        });
                        if (sundayWorking > sundayMax) return true;
                    }
                }
                return false;
            }
            bool ExceedsRestDayMaximum(string currentComponentKey, HashSet<DateOnly> candidate)
            {
                foreach (var day in Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => day >= first && day <= last))
                {
                    if (nonWorkingHolidays.Contains(day)) continue;
                    foreach (var rule in config.RestDayRules!.Where(rule => rule.DayOfWeek == (int)day.DayOfWeek))
                    {
                        var offCount = 0;
                        foreach (var employee in employees)
                        {
                            if (!MatchesRestDayScope(employee, rule, day)) continue;
                            var componentKey = componentByEmployee[employee.Id][0].Id;
                            var assignedOff = componentKey == currentComponentKey ? candidate : chosenOffDays.GetValueOrDefault(componentKey);
                            if (assignedOff?.Contains(day) == true) offCount++;
                        }
                        if (offCount > rule.MaximumOff) return true;
                    }
                }
                return false;
            }
            bool CanStillMeetRestDayMinimums(string currentComponentKey, HashSet<DateOnly> candidate)
            {
                foreach (var day in Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => day >= first && day <= last
                    && weekStart >= first && weekStart.AddDays(6) <= last && !nonWorkingHolidays.Contains(day)))
                    foreach (var rule in config.RestDayRules!.Where(rule => rule.DayOfWeek == (int)day.DayOfWeek && rule.MinimumOff.HasValue))
                    {
                        var possibleOff = 0;
                        foreach (var employee in employees)
                        {
                            if (!MatchesRestDayScope(employee, rule, day)) continue;
                            var key = componentByEmployee[employee.Id][0].Id;
                            if (key == currentComponentKey)
                            {
                                if (candidate.Contains(day)) possibleOff++;
                            }
                            else if (chosenOffDays.TryGetValue(key, out var assigned))
                            {
                                if (assigned.Contains(day)) possibleOff++;
                            }
                            else if (candidateOptions.TryGetValue(key, out var options) && options.Any(option => option.Contains(day)))
                            {
                                // Optimistic upper bound: prune only when remaining components
                                // cannot possibly reach this date's minimum.
                                possibleOff++;
                            }
                        }
                        if (possibleOff < rule.MinimumOff!.Value) return false;
                    }
                return true;
            }
            bool CanStillMeetDailyMinimums(DateOnly weekStart)
            {
                foreach (var day in Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => day >= first && day <= last))
                    foreach (var demand in DemandsFor(day))
                    {
                        var possibleWorkers = 0;
                        foreach (var employee in employees)
                        {
                            if (!InScope(employee, day, demand.GroupId, demand.SubgroupId, demand.ShiftId)) continue;
                            var key = componentByEmployee[employee.Id][0].Id;
                            if (chosenOffDays.TryGetValue(key, out var assignedOff))
                            {
                                if (!assignedOff.Contains(day)) possibleWorkers++;
                            }
                            else if (candidateOptions.TryGetValue(key, out var options) && options.Any(option => !option.Contains(day)))
                            {
                                // This is an optimistic upper bound: it prunes only when even
                                // the remaining components cannot satisfy a required minimum.
                                possibleWorkers++;
                            }
                        }
                        if (possibleWorkers >= demand.Required) continue;
                        return false;
                    }
                return true;
            }
            if (constrainedComponentOrder.Length > 0) searchNodes = 1;
            while (componentIndex >= 0 && componentIndex <= constrainedComponentOrder.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (componentIndex == constrainedComponentOrder.Length)
                {
                    if (MeetsDailyMinimums(chosenOffDays, weekStart) && CanStillMeetRestDayMinimums(string.Empty, [])) break;
                    componentIndex--;
                    continue;
                }
                var component = constrainedComponentOrder[componentIndex];
                var key = component[0].Id;
                var options = candidateOptions[key];
                var selectedCandidate = false;
                while (candidateIndexes[componentIndex] < options.Count)
                {
                    var candidate = options[candidateIndexes[componentIndex]++];
                    var conflicts = cannotShareDayOff.Any(pair =>
                    {
                        var employeeIsCurrent = component.Any(member => member.Id == pair.EmployeeId);
                        var relatedIsCurrent = component.Any(member => member.Id == pair.RelatedEmployeeId);
                        if (employeeIsCurrent && relatedIsCurrent) return true;
                        if (!employeeIsCurrent && !relatedIsCurrent) return false;
                        var otherId = employeeIsCurrent ? pair.RelatedEmployeeId : pair.EmployeeId;
                        var otherComponentKey = componentByEmployee[otherId][0].Id;
                        return chosenOffDays.TryGetValue(otherComponentKey, out var otherOffDays)
                            && candidate.Any(day => !nonWorkingHolidays.Contains(day) && otherOffDays.Contains(day));
                    });
                    if (conflicts) continue;
                    if (ExceedsDailyMaximum(key, candidate)) continue;
                    if (ExceedsRestDayMaximum(key, candidate)) continue;
                    if (!CanStillMeetRestDayMinimums(key, candidate)) continue;
                    chosenOffDays[key] = candidate;
                    if (!CanStillMeetDailyMinimums(weekStart))
                    {
                        chosenOffDays.Remove(key);
                        continue;
                    }
                    componentIndex++;
                    if (componentIndex < constrainedComponentOrder.Length)
                    {
                        if (++searchNodes > maximumSearchNodes)
                        {
                            componentIndex = -1;
                            break;
                        }
                        candidateIndexes[componentIndex] = 0;
                    }
                    selectedCandidate = true;
                    break;
                }
                if (selectedCandidate) continue;

                candidateIndexes[componentIndex] = 0;
                chosenOffDays.Remove(key);
                componentIndex--;
            }

            if (componentIndex != constrainedComponentOrder.Length)
            {
                // Best-effort draft (Section 11): assign off days relaxing staffing/demand/rotation/rest-rule
                // constraints, but ALWAYS honour the Sunday staffing decision (strictSundayWorkers).
                var daysInWeek = Enumerable.Range(0, 7).Select(weekStart.AddDays).ToList();
                var sundayBE = weekStart.AddDays((int)DayOfWeek.Sunday);
                // Count how many components already have Sunday as a work day.
                var sundayWorkersChosen = chosenOffDays.Values.Count(off => !off.Contains(sundayBE));
                var sundayCapacity = config.SundayStaffing;
                foreach (var component in constrainedComponentOrder)
                {
                    var key = component[0].Id;
                    if (chosenOffDays.ContainsKey(key)) continue;
                    // Determine whether this component must rest on Sunday.
                    bool mustRestSunday = false;
                    bool mustWorkSunday = false;
                    if (strictSundayWorkers is not null)
                    {
                        mustWorkSunday = component.All(m => strictSundayWorkers.Contains(m.Id));
                        mustRestSunday = !mustWorkSunday;
                    }
                    else if (sundayCapacity.HasValue && sundayBE >= first && sundayBE <= last && !nonWorkingHolidays.Contains(sundayBE))
                    {
                        // No strict pre-assignment: enforce the capacity cap in best-effort.
                        mustRestSunday = sundayWorkersChosen >= sundayCapacity.Value;
                    }
                    var freeDays = daysInWeek
                        .Where(day => component.All(member =>
                            (!lockedStatuses.TryGetValue((member.Id, day), out var le) || le.Status != "work")
                            && !blockedByEmployee[member.Id].Contains(day))
                            && (!mustRestSunday || day != sundayBE)
                            && (!mustWorkSunday || day == sundayBE || daysInWeek.Count(d => d != sundayBE) >= 1))
                        .Take(2).ToHashSet();
                    // If mustWorkSunday, ensure Sunday is NOT an off day.
                    if (mustWorkSunday) freeDays.Remove(sundayBE);
                    // If mustRestSunday and sunday slipped in, swap it out.
                    if (mustRestSunday && freeDays.Contains(sundayBE))
                    {
                        freeDays.Remove(sundayBE);
                        var alt = daysInWeek.FirstOrDefault(d => d != sundayBE && !freeDays.Contains(d)
                            && component.All(m => !lockedStatuses.TryGetValue((m.Id, d), out var le3) || le3.Status != "work"));
                        if (alt != default) freeDays.Add(alt);
                    }
                    if (freeDays.Count < 2)
                        freeDays = daysInWeek
                            .Where(day => component.All(member =>
                                !lockedStatuses.TryGetValue((member.Id, day), out var le2) || le2.Status != "work"))
                            .Take(2).ToHashSet();
                    if (freeDays.Count < 2)
                        freeDays = daysInWeek.Take(2).ToHashSet();
                    chosenOffDays[key] = freeDays;
                    if (!freeDays.Contains(sundayBE)) sundayWorkersChosen++;
                }
            }
            // Reconciliar subgrupos com sync_sunday: dentro da semana, alinhar o status de domingo.
            if (sundaySyncSubgroups.Count > 0)
            {
                var sundayDate = weekStart.AddDays((int)DayOfWeek.Sunday);
                foreach (var sgMembers in sundaySyncSubgroups)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var componentKeys = sgMembers
                        .Where(id => componentByEmployee.ContainsKey(id))
                        .Select(id => componentByEmployee[id][0].Id)
                        .Distinct(StringComparer.Ordinal)
                        .Where(k => chosenOffDays.ContainsKey(k))
                        .ToList();
                    if (componentKeys.Count < 2) continue;
                    int withSunday = componentKeys.Count(k => chosenOffDays[k].Contains(sundayDate));
                    bool targetSunday = withSunday * 2 >= componentKeys.Count; // majority decides
                    foreach (var cKey in componentKeys)
                    {
                        var days = chosenOffDays[cKey];
                        if (days.Contains(sundayDate) == targetSunday) continue;
                        var cArr = componentByEmployee.Values.FirstOrDefault(c => c.Length > 0 && c[0].Id == cKey) ?? [];
                        if (targetSunday)
                        {
                            var toRemove = days.Where(d => d != sundayDate)
                                .FirstOrDefault(d => !cArr.Any(m => lockedStatuses.TryGetValue((m.Id, d), out var le) && le.Status == "work"));
                            if (toRemove != default)
                            {
                                var nd = new HashSet<DateOnly>(days) { sundayDate };
                                nd.Remove(toRemove);
                                chosenOffDays[cKey] = nd;
                            }
                        }
                        else
                        {
                            var wkDays = Enumerable.Range(0, 7).Select(weekStart.AddDays).ToList();
                            var firstId = cArr.Length > 0 ? cArr[0].Id : string.Empty;
                            var replacement = wkDays.Where(d => d != sundayDate && !days.Contains(d))
                                .FirstOrDefault(d => !cArr.Any(m => lockedStatuses.TryGetValue((m.Id, d), out var le) && le.Status == "work")
                                    && (string.IsNullOrEmpty(firstId) || !blockedByEmployee[firstId].Contains(d)));
                            if (replacement != default)
                            {
                                var nd = new HashSet<DateOnly>(days);
                                nd.Remove(sundayDate);
                                nd.Add(replacement);
                                chosenOffDays[cKey] = nd;
                            }
                        }
                    }
                }
            }
            foreach (var component in constrainedComponentOrder)
            {
                var chosen = chosenOffDays[component[0].Id];
                foreach (var member in component)
                {
                    offDaysByEmployeeWeek[(member.Id, weekStart)] = new HashSet<DateOnly>(chosen);
                    for (var offset = 0; offset < 7; offset++)
                    {
                        var date = weekStart.AddDays(offset);
                        if (date < first || date > last) continue;
                        entries[(member.Id, date)] = chosen.Contains(date) ? "off" : "work";
                    }
                    var sunday = weekStart.AddDays((int)DayOfWeek.Sunday);
                    if (sunday >= first && sunday <= last && (!chosen.Contains(sunday) || rotationAffectedDates.Contains((member.Id, sunday)))) sundayWorkCount[member.Id]++;
                }
            }
            // Section 8: Non-working holidays are unconditional rest days for all employees.
            // 8.1 (holiday = retroactive rest): holiday already in solver's chosen off days; override is a no-op.
            // 8.2 (holiday ≠ retroactive rest): holiday becomes an additional rest beyond the two ordinary ones.
            foreach (var member in employees)
            {
                for (var dayOffset = 0; dayOffset < 7; dayOffset++)
                {
                    var day = weekStart.AddDays(dayOffset);
                    if (day >= first && day <= last && nonWorkingHolidays.Contains(day))
                        entries[(member.Id, day)] = "off";
                }
            }
        }
        int CountServing(DateOnly date, string? groupId, string? subgroupId, string? shiftId = null) => entries.Count(pair => pair.Key.Date == date && pair.Value == "work" && InScope(employees.First(item => item.Id == pair.Key.EmployeeId), date, groupId, subgroupId, shiftId));
        foreach (var date in Enumerable.Range(1, daysInMonth).Select(day => new DateOnly(year, month, day)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var demand in DemandsFor(date))
            {
                if (demand.ShiftId is not null && ResolveShift(config, date, demand.ShiftId) is null) continue; // turno sem config para esta data: pula demanda
                var serving = CountServing(date, demand.GroupId, demand.SubgroupId, demand.ShiftId);
                while (serving < demand.Required)
                {
                    var weekStart = date.AddDays(-(int)date.DayOfWeek);
                    var moved = false;
                    foreach (var employee in employees.Where(employee => InScope(employee, date, demand.GroupId, demand.SubgroupId, demand.ShiftId))
                        .OrderBy(employee => demand.SundayRotation ? sundayWorkCount[employee.Id] : 0)
                        .ThenBy(employee => employee.Name, StringComparer.OrdinalIgnoreCase).ThenBy(employee => employee.Id, StringComparer.Ordinal))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var component = componentByEmployee[employee.Id];
                        if (!component.All(member => InScope(member, date, demand.GroupId, demand.SubgroupId, demand.ShiftId))) continue;
                        var offs = offDaysByEmployeeWeek[(employee.Id, weekStart)];
                        if (!offs.Contains(date) || component.Any(member => RequiredRetroactiveDate(member.Id, weekStart) == date)
                            || component.Any(member => blockedByEmployee[member.Id].Contains(date)) || component.Any(member => lockedStatuses.ContainsKey((member.Id, date)))) continue;
                        foreach (var replacementOff in Enumerable.Range(0, 7).Select(weekStart.AddDays).Where(day => day != date && day >= first && day <= last && entries[(employee.Id, day)] == "work" && component.All(member => !blockedByEmployee[member.Id].Contains(day) && !lockedStatuses.ContainsKey((member.Id, day)))))
                        {
                            var wouldBreakOtherDemand = DemandsFor(replacementOff).Any(other =>
                            {
                                var affected = component.Count(member => InScope(member, replacementOff, other.GroupId, other.SubgroupId, other.ShiftId));
                                return affected > 0 && CountServing(replacementOff, other.GroupId, other.SubgroupId, other.ShiftId) - affected < other.Required;
                            });
                            if (wouldBreakOtherDemand) continue;
                            var wouldExceedMaximum = config.DailyStaffing.Where(item => (item.Date == date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) || item.DayOfWeek == (int)date.DayOfWeek) && item.MaximumWorkers.HasValue && (item.DepartmentId is null || item.DepartmentId == departmentId))
                                .Any(item =>
                                {
                                    var shiftId = item.ShiftId is null ? null : NormalizeShiftId(item.ShiftId);
                                    var moved = component.Count(member => InScope(member, date, item.GroupId, item.SubgroupId, shiftId));
                                    return moved > 0 && CountServing(date, item.GroupId, item.SubgroupId, shiftId) + moved > item.MaximumWorkers!.Value;
                                });
                            if (!wouldExceedMaximum && holidayPolicies.TryGetValue(date, out var specialHoliday) && specialHoliday.MaximumWorkers is { } holidayMaximum)
                                wouldExceedMaximum = CountServing(date, null, null) + component.Count(member => !offs.Contains(date)) > holidayMaximum;
                            if (wouldExceedMaximum) continue;
                            var wouldViolateRestDayRule = config.RestDayRules!.Any(rule =>
                            {
                                var countOnReplacement = employees.Count(member => MatchesRestDayScope(member, rule, replacementOff)
                                    && (entries.GetValueOrDefault((member.Id, replacementOff)) == "off" || component.Any(movedMember => movedMember.Id == member.Id)));
                                var countOnSource = employees.Count(member => MatchesRestDayScope(member, rule, date)
                                    && entries.GetValueOrDefault((member.Id, date)) == "off"
                                    && !component.Any(movedMember => movedMember.Id == member.Id));
                                var sourceWeek = date.AddDays(-(int)date.DayOfWeek);
                                var sourceWeekIsComplete = sourceWeek >= first && sourceWeek.AddDays(6) <= last;
                                return rule.DayOfWeek == (int)replacementOff.DayOfWeek && countOnReplacement > rule.MaximumOff
                                    || sourceWeekIsComplete && rule.DayOfWeek == (int)date.DayOfWeek && rule.MinimumOff.HasValue && countOnSource < rule.MinimumOff.Value;
                            });
                            if (wouldViolateRestDayRule) continue;
                            var adjustedOffDays = new HashSet<DateOnly>(offs) { replacementOff };
                            adjustedOffDays.Remove(date);
                            if (component.Any(member => ExceedsConsecutiveLimit(member.Id, weekStart, adjustedOffDays))) continue;
                            var breaksDayOffRelation = cannotShareDayOff.Any(pair =>
                            {
                                var currentIsEmployee = component.Any(member => member.Id == pair.EmployeeId);
                                var currentIsRelated = component.Any(member => member.Id == pair.RelatedEmployeeId);
                                if (currentIsEmployee && currentIsRelated) return true;
                                if (!currentIsEmployee && !currentIsRelated) return false;
                                var peerId = currentIsEmployee ? pair.RelatedEmployeeId : pair.EmployeeId;
                                return !nonWorkingHolidays.Contains(replacementOff)
                                    && offDaysByEmployeeWeek[(peerId, weekStart)].Contains(replacementOff);
                            });
                            if (breaksDayOffRelation) continue;
                            offs.Remove(date);
                            offs.Add(replacementOff);
                            foreach (var member in component)
                            {
                                offDaysByEmployeeWeek[(member.Id, weekStart)] = new HashSet<DateOnly>(offs);
                                entries[(member.Id, date)] = "work";
                                entries[(member.Id, replacementOff)] = "off";
                                if (date.DayOfWeek == DayOfWeek.Sunday && !rotationAffectedDates.Contains((member.Id, date))) sundayWorkCount[member.Id]++;
                                if (replacementOff.DayOfWeek == DayOfWeek.Sunday && !rotationAffectedDates.Contains((member.Id, replacementOff))) sundayWorkCount[member.Id]--;
                            }
                            serving = CountServing(date, demand.GroupId, demand.SubgroupId, demand.ShiftId);
                            moved = true;
                            break;
                        }
                        if (moved) break;
                    }
                    // Best-effort draft: leave the unmet demand for the validator to flag.
                    if (!moved) break;
                }
            }
        }
        foreach (var ((employeeId, date), status) in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var shiftId = status == "work" ? lockedStatuses.TryGetValue((employeeId, date), out var lockedCell) ? lockedCell.ShiftId : employeeShiftIds[employeeId] : "default";
            var shift = ResolveShift(config, date, status == "work" ? shiftId : employeeShiftIds[employeeId]);
            if (status == "work" && holidayPolicies.TryGetValue(date, out var holidayHours) && holidayHours.StartTime is { } holidayStart && holidayHours.EndTime is { } holidayEnd)
                shift = new ShiftRuleDto((int)date.DayOfWeek, holidayStart, holidayEnd, holidayHours.BreakMinutes ?? 0, ShiftId: shiftId);
            // Se o turno não tem horário configurado para esta data (ex: turno sem domingo configurado),
            // usa TargetWorkMinutesPerShift como fallback em vez de lançar exceção. O horário pode ser
            // configurado depois; o validador sinalizará a ausência sem bloquear a geração do rascunho.
            var shiftMinutes = shift is null ? config.TargetWorkMinutesPerShift : ValidateShift((int)date.DayOfWeek, shift.StartTime, shift.EndTime, shift.BreakMinutes, shift.BreakStartTime, shift.BreakEndTime);
            var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var hoursOccurrence = Convert.ToInt64(Scalar(connection, transaction, "SELECT COALESCE(MAX(included_in_scheduled_hours_snapshot),0) FROM availability_records WHERE employee_id=$employee AND start_date<=$date AND end_date>=$date", ("$employee", employeeId), ("$date", dateText)) ?? 0) == 1;
            var rotationOccurrence = Convert.ToInt64(Scalar(connection, transaction, "SELECT COALESCE(MAX(affects_rotation_snapshot),0) FROM availability_records WHERE employee_id=$employee AND start_date<=$date AND end_date>=$date", ("$employee", employeeId), ("$date", dateText)) ?? 0) == 1;
            var publicOccurrenceNote = Scalar(connection, transaction, "SELECT COALESCE(group_concat(public_note_snapshot,'; '),'') FROM availability_records WHERE employee_id=$employee AND start_date<=$date AND end_date>=$date AND publicly_visible_snapshot=1 AND public_note_snapshot<>''", ("$employee", employeeId), ("$date", dateText)) as string ?? "";
            var occurrenceAbbreviation = Scalar(connection, transaction, "SELECT COALESCE((SELECT ac.abbreviation FROM availability_records ar JOIN absence_categories ac ON ac.id=ar.category_id WHERE ar.employee_id=$employee AND ar.start_date<=$date AND ar.end_date>=$date AND ar.publicly_visible_snapshot=1 AND ac.abbreviation<>'' ORDER BY ar.start_date LIMIT 1),'')", ("$employee", employeeId), ("$date", dateText)) as string ?? "";
            var occurrenceColor = Scalar(connection, transaction, "SELECT COALESCE((SELECT ac.color FROM availability_records ar JOIN absence_categories ac ON ac.id=ar.category_id WHERE ar.employee_id=$employee AND ar.start_date<=$date AND ar.end_date>=$date AND ar.publicly_visible_snapshot=1 AND ac.color<>'' ORDER BY ar.start_date LIMIT 1),'')", ("$employee", employeeId), ("$date", dateText)) as string ?? "";
            var minutesToStore = status == "work" || hoursOccurrence ? shiftMinutes : (int?)null;
            Execute(connection, transaction, "INSERT INTO schedule_entries(id,schedule_id,employee_id,work_date,status,start_time,break_start_time,break_end_time,end_time,break_minutes,scheduled_minutes,is_locked,is_manual_anchor,shift_id,occurrence_included_hours,occurrence_affects_rotation,public_occurrence_note,occurrence_abbreviation,occurrence_color) VALUES($id,$schedule,$employee,$date,$status,$start,$breakStart,$breakEnd,$end,$breakMinutes,$minutes,$locked,$manualAnchor,$shift,$hours,$rotation,$publicNote,$abbr,$color)",
                ("$id", Guid.NewGuid().ToString("D")), ("$schedule", id), ("$employee", employeeId), ("$date", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$status", status),
                ("$start", (object?)shift?.StartTime ?? DBNull.Value), ("$breakStart", (object?)shift?.BreakStartTime ?? DBNull.Value), ("$breakEnd", (object?)shift?.BreakEndTime ?? DBNull.Value),
                ("$end", status == "work" ? (object?)shift?.EndTime ?? DBNull.Value : DBNull.Value), ("$breakMinutes", status == "work" && shift is not null ? shift.BreakMinutes : DBNull.Value), ("$minutes", (object?)minutesToStore ?? DBNull.Value), ("$shift", shiftId),
                ("$locked", explicitlyLockedStatuses.Contains((employeeId, date)) ? 1 : 0),
                ("$manualAnchor", manualAnchors.Contains((employeeId, date)) ? 1 : 0), ("$hours", hoursOccurrence ? 1 : 0), ("$rotation", rotationOccurrence ? 1 : 0), ("$publicNote", publicOccurrenceNote),
                ("$abbr", occurrenceAbbreviation), ("$color", occurrenceColor));
        }
        if (sourceScheduleId is not null)
            Execute(connection, transaction, "INSERT INTO schedule_proposals(schedule_id,source_schedule_id,created_at) VALUES($schedule,$source,$created)", ("$schedule", id), ("$source", sourceScheduleId), ("$created", Now()));
        cancellationToken.ThrowIfCancellationRequested();
        Audit(connection, transaction, actor.Id, sourceScheduleId is null ? "schedule.generated" : "schedule.reproposed", id,
            $"{year:D4}-{month:D2};variação={patternOffset + 1};origem={sourceScheduleId ?? "nova"};bloqueios={lockedStatuses.Count}");
        cancellationToken.ThrowIfCancellationRequested();
        transaction.Commit();
        return GetSchedule(id)!;
    }

    public bool CloseSchedule(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var count = Execute(connection, transaction, "UPDATE schedules SET is_closed=1 WHERE id=$id AND is_closed=0 AND status IN ('draft','published')", ("$id", id));
        if (count == 0) return false;
        Audit(connection, transaction, actor.Id, "schedule.closed", id, "Encerrada pelo administrador; registro histórico preservado.");
        transaction.Commit();
        return true;
    }

    public SchedulePublishResult? PublishSchedule(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var validation = ValidateSchedule(connection, transaction, id);
        if (validation is null) return null;
        using var statusCommand = connection.CreateCommand();
        statusCommand.Transaction = transaction;
        statusCommand.CommandText = "SELECT status,is_closed FROM schedules WHERE id=$id";
        statusCommand.Parameters.AddWithValue("$id", id);
        using var statusReader = statusCommand.ExecuteReader();
        if (!statusReader.Read()) return null;
        var status = statusReader.GetString(0);
        var isClosed = statusReader.GetInt32(1) != 0;
        statusReader.Close();
        if (isClosed) return new(false, false, validation, Closed: true);
        if (status != "draft") return new(false, status == "published", validation);
        if (!validation.IsValid) return new(false, false, validation);

        // Keep exactly one current official revision for a sector and period. Prior
        // publications remain in history, but are atomically closed before this one
        // is promoted so public projections cannot mix revisions.
        using (var priorCommand = connection.CreateCommand())
        {
            priorCommand.Transaction = transaction;
            priorCommand.CommandText = "SELECT id FROM schedules WHERE id<>$id AND year=(SELECT year FROM schedules WHERE id=$id) AND month=(SELECT month FROM schedules WHERE id=$id) AND department_id IS (SELECT department_id FROM schedules WHERE id=$id) AND status='published' AND is_closed=0";
            priorCommand.Parameters.AddWithValue("$id", id);
            using var priorReader = priorCommand.ExecuteReader();
            var priorIds = new List<string>();
            while (priorReader.Read()) priorIds.Add(priorReader.GetString(0));
            priorReader.Close();
            foreach (var priorId in priorIds)
            {
                Execute(connection, transaction, "UPDATE schedules SET is_closed=1 WHERE id=$id AND status='published' AND is_closed=0", ("$id", priorId));
                Audit(connection, transaction, actor.Id, "schedule.superseded", priorId, $"replaced_by={id}");
            }
        }

        Execute(connection, transaction, "UPDATE schedules SET status='published',published_at=$now WHERE id=$id AND status='draft' AND is_closed=0", ("$now", Now()), ("$id", id));
        Audit(connection, transaction, actor.Id, "schedule.published", id, "");
        transaction.Commit();
        return new(true, false, validation);
    }

    public ScheduleValidationDto? ValidateSchedule(string id)
    {
        using var connection = Open();
        return ValidateSchedule(connection, null, id);
    }

    public ScheduleEntryDto? UpdateScheduleEntry(string scheduleId, string entryId, string status, AppUser actor, string? shiftIdOverride = null)
    {
        if (status is not ("work" or "off")) throw new ArgumentException("Status deve ser 'work' ou 'off'.");
        if (shiftIdOverride is not null && status != "work") throw new ArgumentException("Um turno só pode ser atribuído a uma entrada de trabalho.");
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var current = GetEntry(connection, transaction, scheduleId, entryId);
        if (current is null || current.IsLocked || current.IsManualAnchor) return null;
        var date = DateOnly.ParseExact(current.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var config = ReadSchedulingConfig(connection, transaction);
        var holidayDepartmentId = Scalar(connection, transaction, "SELECT department_id FROM schedules WHERE id=$schedule", ("$schedule", scheduleId)) as string;
        var holidayForDate = GetHolidayPoliciesForSchedule(connection, transaction, scheduleId, holidayDepartmentId, date, date);
        var employeeShiftId = status == "work" ? NormalizeShiftId(shiftIdOverride ?? ResolveEmployeeShiftId(connection, transaction, current.EmployeeId, date.Month)) : "default";
        if (shiftIdOverride is not null) ValidateShiftId(shiftIdOverride);
        var shift = status == "work" ? ResolveShift(config, date, employeeShiftId) : null;
        if (status == "work" && holidayForDate.TryGetValue(date, out var holidayHours) && holidayHours.StartTime is { } specialStart && holidayHours.EndTime is { } specialEnd)
            shift = new ShiftRuleDto((int)date.DayOfWeek, specialStart, specialEnd, holidayHours.BreakMinutes ?? 0, ShiftId: employeeShiftId);
        // Se o turno não tem horário configurado para esta data (ex: ABE/ABERTURA sem domingo configurado),
        // usa TargetWorkMinutesPerShift como fallback para permitir a edição manual. O usuário pode
        // configurar o horário do turno depois; a publicação sinalizará via aviso se necessário.
        var minutes = status == "work" ? shift is null ? config.TargetWorkMinutesPerShift : ValidateShift((int)date.DayOfWeek, shift.StartTime, shift.EndTime, shift.BreakMinutes, shift.BreakStartTime, shift.BreakEndTime) : (int?)null;
        var changed = Execute(connection, transaction,
            "UPDATE schedule_entries SET status=$status,start_time=$start,break_start_time=$breakStart,break_end_time=$breakEnd,end_time=$end,break_minutes=$breakMinutes,scheduled_minutes=$minutes,shift_id=$shift,is_locked=0,is_manual_anchor=1 WHERE id=$entry AND schedule_id=$schedule AND is_locked=0 AND is_manual_anchor=0 AND EXISTS(SELECT 1 FROM schedules WHERE id=$schedule AND status='draft' AND is_closed=0)",
            ("$status", status), ("$start", (object?)shift?.StartTime ?? DBNull.Value), ("$breakStart", (object?)shift?.BreakStartTime ?? DBNull.Value), ("$breakEnd", (object?)shift?.BreakEndTime ?? DBNull.Value), ("$end", (object?)shift?.EndTime ?? DBNull.Value),
            ("$breakMinutes", shift is null ? DBNull.Value : shift.BreakMinutes), ("$minutes", (object?)minutes ?? DBNull.Value), ("$shift", employeeShiftId), ("$entry", entryId), ("$schedule", scheduleId));
        if (changed == 0) return null;
        Audit(connection, transaction, actor.Id, shiftIdOverride is null ? "schedule.entry_status_updated" : "schedule.entry_shift_overridden", entryId,
            shiftIdOverride is null ? $"{status};bloqueio_manual=1" : $"{status};turno={employeeShiftId};bloqueio_manual=1");
        var updated = GetEntry(connection, transaction, scheduleId, entryId);
        transaction.Commit();
        return updated;
    }

    public ScheduleEntryDto? SetScheduleEntryLock(string scheduleId, string entryId, bool isLocked, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var changed = Execute(connection, transaction, "UPDATE schedule_entries SET is_locked=$locked,is_manual_anchor=0 WHERE id=$entry AND schedule_id=$schedule AND EXISTS(SELECT 1 FROM schedules WHERE id=$schedule AND status='draft' AND is_closed=0)",
            ("$locked", isLocked ? 1 : 0), ("$entry", entryId), ("$schedule", scheduleId));
        if (changed == 0) return null;
        Audit(connection, transaction, actor.Id, isLocked ? "schedule.entry_locked" : "schedule.entry_unlocked", entryId, isLocked ? "excecao_explicita=1" : "ancora_manual_removida=1");
        var result = GetEntry(connection, transaction, scheduleId, entryId);
        transaction.Commit();
        return result;
    }

    private static ScheduleEntryDto? GetEntry(SqliteConnection connection, SqliteTransaction transaction, string scheduleId, string entryId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT e.id,e.employee_id,emp.name,e.work_date,e.status,e.start_time,e.break_start_time,e.break_end_time,e.end_time,e.break_minutes,e.scheduled_minutes,e.is_locked,e.shift_id,e.is_manual_anchor FROM schedule_entries e JOIN employees emp ON emp.id=e.employee_id WHERE e.schedule_id=$schedule AND e.id=$entry";
        command.Parameters.AddWithValue("$schedule", scheduleId);
        command.Parameters.AddWithValue("$entry", entryId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadScheduleEntry(reader) : null;
    }

    private static ScheduleValidationDto? ValidateSchedule(SqliteConnection connection, SqliteTransaction? transaction, string id)
    {
        int year;
        int month;
        string? departmentId;
        using (var schedule = connection.CreateCommand())
        {
            schedule.Transaction = transaction;
            schedule.CommandText = "SELECT year,month,department_id FROM schedules WHERE id=$id";
            schedule.Parameters.AddWithValue("$id", id);
            using var reader = schedule.ExecuteReader();
            if (!reader.Read()) return null;
            year = reader.GetInt32(0);
            month = reader.GetInt32(1);
            departmentId = reader.IsDBNull(2) ? null : reader.GetString(2);
        }

        var issues = new List<ScheduleValidationIssue>();
        var employees = new Dictionary<string, string>();
        var employeeAssignments = new Dictionary<string, (string? DepartmentId, string? GroupId, string? SubgroupId)>();
        var employeeEmploymentPeriods = new Dictionary<string, (DateOnly? Start, DateOnly? End)>(StringComparer.Ordinal);
        using (var roster = connection.CreateCommand())
        {
            roster.Transaction = transaction;
            roster.CommandText = "SELECT se.employee_id,e.name,e.department_id,e.group_id,e.subgroup_id,e.employment_start_date,e.employment_end_date FROM schedule_employees se JOIN employees e ON e.id=se.employee_id WHERE se.schedule_id=$id ORDER BY e.name COLLATE NOCASE";
            roster.Parameters.AddWithValue("$id", id);
            using var reader = roster.ExecuteReader();
            while (reader.Read())
            {
                employees[reader.GetString(0)] = reader.GetString(1);
                employeeAssignments[reader.GetString(0)] = (reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4));
                employeeEmploymentPeriods[reader.GetString(0)] = (reader.IsDBNull(5) ? null : ParseDateOnly(reader.GetString(5), "data de admissão"), reader.IsDBNull(6) ? null : ParseDateOnly(reader.GetString(6), "data de desligamento"));
            }
        }
        if (employees.Count == 0) issues.Add(new("no_employees", "error", "A escala não possui colaboradores associados."));

        var entriesByEmployeeAndDate = new Dictionary<(string EmployeeId, string Date), List<string>>();
        var shiftsByEmployeeAndDate = new Dictionary<(string EmployeeId, string Date), string>();
        var lockedEntries = new HashSet<(string EmployeeId, string Date)>();
        var explicitlyLockedEntries = new HashSet<(string EmployeeId, string Date)>();
        var timeSnapshots = new Dictionary<(string EmployeeId, string Date), (int? Minutes, string? Start, string? End, bool IncludedHours, bool AffectsRotation, int? BreakMinutes)>();
        using (var entryCommand = connection.CreateCommand())
        {
            entryCommand.Transaction = transaction;
            entryCommand.CommandText = "SELECT employee_id,work_date,status,scheduled_minutes,start_time,end_time,shift_id,is_locked,is_manual_anchor,occurrence_included_hours,occurrence_affects_rotation,break_minutes FROM schedule_entries WHERE schedule_id=$id ORDER BY work_date,employee_id";
            entryCommand.Parameters.AddWithValue("$id", id);
            using var reader = entryCommand.ExecuteReader();
            while (reader.Read())
            {
                var employeeId = reader.GetString(0);
                var dateText = reader.GetString(1);
                var entryStatus = reader.GetString(2);
                timeSnapshots[(employeeId, dateText)] = (reader.IsDBNull(3) ? null : reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetInt64(9) == 1, reader.GetInt64(10) == 1, reader.IsDBNull(11) ? null : reader.GetInt32(11));
                shiftsByEmployeeAndDate[(employeeId, dateText)] = reader.IsDBNull(6) ? "default" : NormalizeShiftId(reader.GetString(6));
                if (reader.GetInt32(7) != 0 || reader.GetInt32(8) != 0) lockedEntries.Add((employeeId, dateText));
                if (reader.GetInt32(7) != 0 && reader.GetInt32(8) == 0) explicitlyLockedEntries.Add((employeeId, dateText));
                if (!employees.ContainsKey(employeeId))
                    issues.Add(new("unexpected_employee", "error", "Há uma entrada para colaborador que não consta no quadro congelado da escala.", employeeId, dateText));

                if (!DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    issues.Add(new("invalid_date", "error", "A data da entrada não está no formato ISO yyyy-MM-dd.", employeeId, dateText));
                    continue;
                }
                if (date.Year != year || date.Month != month)
                    issues.Add(new("date_outside_period", "error", "A data da entrada está fora do mês da escala.", employeeId, dateText));

                var key = (employeeId, dateText);
                if (!entriesByEmployeeAndDate.TryGetValue(key, out var statuses)) entriesByEmployeeAndDate[key] = statuses = [];
                statuses.Add(entryStatus);
            }
        }

        var firstDay = new DateOnly(year, month, 1);
        var lastDay = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        foreach (var employeeId in employees.Keys)
        {
            for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
            {
                var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (!entriesByEmployeeAndDate.TryGetValue((employeeId, dateText), out var statuses))
                    issues.Add(new("missing_entry", "error", "Falta uma entrada de trabalho ou folga para esta data.", employeeId, dateText));
                else if (statuses.Count > 1)
                    issues.Add(new("duplicate_entry", "error", "Há mais de uma entrada para o mesmo colaborador e data.", employeeId, dateText));
            }
        }

        var config = ReadSchedulingConfig(connection, transaction);
        var holidayPolicies = GetHolidayPoliciesForSchedule(connection, transaction, id, departmentId, firstDay, lastDay);
        var nonWorkingHolidays = holidayPolicies.Where(item => !item.Value.WorkAllowed).Select(item => item.Key).ToHashSet();
        string AssignedShiftFor(string employeeId, DateOnly date)
        {
            var weekStart = date.AddDays(-(int)date.DayOfWeek);
            var sameWeek = shiftsByEmployeeAndDate
                .Where(pair => pair.Key.EmployeeId == employeeId && pair.Value != "default"
                    && DateOnly.TryParseExact(pair.Key.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var workedDate)
                    && workedDate >= weekStart && workedDate <= weekStart.AddDays(6)
                    && entriesByEmployeeAndDate.GetValueOrDefault(pair.Key) is { Count: 1 } statuses && statuses[0] == "work")
                .Select(pair => pair.Value).FirstOrDefault();
            return sameWeek ?? shiftsByEmployeeAndDate
                .Where(pair => pair.Key.EmployeeId == employeeId && pair.Value != "default"
                    && entriesByEmployeeAndDate.GetValueOrDefault(pair.Key) is { Count: 1 } statuses && statuses[0] == "work")
                .Select(pair => pair.Value).FirstOrDefault() ?? "default";
        }
        var retroactiveRestByEmployee = new Dictionary<string, RetroactiveRestDto>(StringComparer.Ordinal);
        using (var retroactive = connection.CreateCommand())
        {
            retroactive.Transaction = transaction;
            retroactive.CommandText = "SELECT employee_id,enabled,reference_day,reference_week_start,effective_from,effective_through,updated_at FROM employee_retroactive_rest";
            using var reader = retroactive.ExecuteReader();
            while (reader.Read()) retroactiveRestByEmployee[reader.GetString(0)] = ReadRetroactiveRest(reader);
        }
        foreach (var (employeeId, setting) in retroactiveRestByEmployee.Where(item => item.Value.Enabled && employees.ContainsKey(item.Key)))
        {
            var referenceWeek = ParseDateOnly(setting.ReferenceWeekStart, "semana de referência");
            DateOnly? effectiveFrom = setting.EffectiveFrom is null ? null : ParseDateOnly(setting.EffectiveFrom, "início da vigência");
            DateOnly? effectiveThrough = setting.EffectiveThrough is null ? null : ParseDateOnly(setting.EffectiveThrough, "fim da vigência");
            for (var retroWeekStart = firstDay.AddDays(-(int)firstDay.DayOfWeek); retroWeekStart <= lastDay; retroWeekStart = retroWeekStart.AddDays(7))
            {
                var requiredDate = RetroactiveRestCycle.GetRequiredDate(retroWeekStart, referenceWeek, (DayOfWeek)setting.ReferenceDay);
                if (requiredDate < firstDay || requiredDate > lastDay || !RetroactiveRestCycle.IsEffective(requiredDate, true, effectiveFrom, effectiveThrough)) continue;
                var dateText = requiredDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var isWork = entriesByEmployeeAndDate.GetValueOrDefault((employeeId, dateText)) is { Count: 1 } status && status[0] == "work";
                // Only a deliberate admin lock is an exception; PATCH-created anchors must still satisfy the retroactive cycle.
                if (isWork && !explicitlyLockedEntries.Contains((employeeId, dateText)))
                    issues.Add(new("retroactive_rest_mismatch", "error", $"A folga retroativa prevista para {dateText} foi alterada para trabalho. Bloqueie a exceção pontual ou restaure a folga.", employeeId, dateText));
            }
        }
        if (config.StrictSundayRotation && config.SundayStaffing is { } strictSundayTarget)
        {
            var priorSundayWork = employees.Keys.ToDictionary(employeeId => employeeId, _ => 0, StringComparer.Ordinal);
            using (var history = connection.CreateCommand())
            {
                history.Transaction = transaction;
                history.CommandText = "SELECT e.employee_id,COUNT(DISTINCT e.work_date) FROM schedule_entries e JOIN schedules s ON s.id=e.schedule_id WHERE s.department_id IS $department AND s.status='published' AND (e.status='work' OR e.occurrence_affects_rotation=1) AND strftime('%w',e.work_date)='0' AND e.work_date < $first GROUP BY e.employee_id";
                history.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
                history.Parameters.AddWithValue("$first", firstDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                using var historyReader = history.ExecuteReader();
                while (historyReader.Read())
                    if (priorSundayWork.ContainsKey(historyReader.GetString(0))) priorSundayWork[historyReader.GetString(0)] = historyReader.GetInt32(1);
            }
            var sundayAvailability = new Dictionary<(string EmployeeId, DateOnly Sunday), bool>();
            bool IsSundayEligible(string employeeId, DateOnly sunday)
            {
                if (sundayAvailability.TryGetValue((employeeId, sunday), out var cached)) return cached;
                var sundayText = sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (lockedEntries.Contains((employeeId, sundayText))
                    && entriesByEmployeeAndDate.GetValueOrDefault((employeeId, sundayText))?.FirstOrDefault() == "off")
                    return sundayAvailability[(employeeId, sunday)] = false;
                if (GetUnavailableDates(connection, transaction, employeeId, employeeAssignments[employeeId].DepartmentId, sunday, sunday).Contains(sunday))
                    return sundayAvailability[(employeeId, sunday)] = false;
                if (config.MaxConsecutiveWorkDays is not { } maximum)
                    return sundayAvailability[(employeeId, sunday)] = true;

                // A collaborator already at the consecutive-work limit before this Sunday
                // is not eligible for this rotation turn. Unknown pre-period history ends
                // the observed streak, matching generation's conservative boundary handling.
                var streak = 0;
                for (var previous = sunday.AddDays(-1); streak < maximum; previous = previous.AddDays(-1))
                {
                    var previousText = previous.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    string? previousStatus = null;
                    if (previous >= firstDay)
                        previousStatus = entriesByEmployeeAndDate.GetValueOrDefault((employeeId, previousText))?.FirstOrDefault();
                    else
                    {
                        using var previousCommand = connection.CreateCommand();
                        previousCommand.Transaction = transaction;
                        previousCommand.CommandText = "SELECT e.status FROM schedule_entries e JOIN schedules s ON s.id=e.schedule_id WHERE e.employee_id=$employee AND e.work_date=$date AND s.department_id IS $department AND s.status='published' ORDER BY s.created_at DESC LIMIT 1";
                        previousCommand.Parameters.AddWithValue("$employee", employeeId);
                        previousCommand.Parameters.AddWithValue("$date", previousText);
                        previousCommand.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
                        previousStatus = previousCommand.ExecuteScalar() as string;
                    }
                    if (previousStatus != "work") break;
                    streak++;
                }
                return sundayAvailability[(employeeId, sunday)] = streak < maximum;
            }
            foreach (var sunday in Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(number => new DateOnly(year, month, number))
                .Where(day => day.DayOfWeek == DayOfWeek.Sunday && !nonWorkingHolidays.Contains(day)))
            {
                var sundayText = sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var statuses = employees.Keys.ToDictionary(employeeId => employeeId,
                    employeeId => entriesByEmployeeAndDate.GetValueOrDefault((employeeId, sundayText))?.FirstOrDefault(), StringComparer.Ordinal);
                var working = statuses.Where(pair => pair.Value == "work").Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
                var forcedWork = working.Where(employeeId => lockedEntries.Contains((employeeId, sundayText))).ToHashSet(StringComparer.Ordinal);
                if (working.Count > strictSundayTarget && working.Any(employeeId => !forcedWork.Contains(employeeId)))
                    issues.Add(new("sunday_staffing_excess", "warning", $"O rodízio estrito permite no máximo {strictSundayTarget} colaboradores trabalhando neste domingo; {working.Count} estão escalados.", null, sundayText));
                var eligible = employees.Keys.Where(employeeId => IsSundayEligible(employeeId, sunday)).ToArray();
                foreach (var selected in working.Where(employeeId => !forcedWork.Contains(employeeId)))
                {
                    var skippedEarlierTurn = eligible.FirstOrDefault(notSelected => !working.Contains(notSelected)
                        && priorSundayWork[notSelected] < priorSundayWork[selected]);
                    if (skippedEarlierTurn is not null)
                        issues.Add(new("sunday_rotation_order", "error", $"O rodízio estrito foi violado em {sunday:dd/MM/yyyy}: {employees[selected]} ({priorSundayWork[selected]} participações anteriores) trabalhou antes de {employees[skippedEarlierTurn]} ({priorSundayWork[skippedEarlierTurn]} participações anteriores), que ainda tinha prioridade neste ciclo.", selected, sundayText));
                }
                foreach (var employeeId in employees.Keys.Where(employeeId => working.Contains(employeeId)
                    || timeSnapshots.GetValueOrDefault((employeeId, sundayText)).AffectsRotation)) priorSundayWork[employeeId]++;
            }
        }
        foreach (var day in Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(number => new DateOnly(year, month, number)))
        {
            var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (nonWorkingHolidays.Contains(day)) continue;
            foreach (var rule in config.RestDayRules!.Where(rule => rule.DayOfWeek == (int)day.DayOfWeek))
            {
                var count = employees.Keys.Count(employeeId =>
                    (rule.DepartmentId is null || employeeAssignments[employeeId].DepartmentId == rule.DepartmentId)
                    && (rule.GroupId is null || employeeAssignments[employeeId].GroupId == rule.GroupId)
                    && (rule.SubgroupId is null || employeeAssignments[employeeId].SubgroupId == rule.SubgroupId)
                    && (rule.ShiftId is null || AssignedShiftFor(employeeId, day) == NormalizeShiftId(rule.ShiftId))
                    && entriesByEmployeeAndDate.TryGetValue((employeeId, dateText), out var statuses)
                    && statuses.Count == 1 && statuses[0] == "off");
                if (count > rule.MaximumOff)
                    issues.Add(new("rest_day_limit", "error", $"Limite de folgas excedido para {(DayOfWeek)rule.DayOfWeek}: {count} colaboradores em folga, máximo configurado {rule.MaximumOff} no escopo.", null, dateText));
                var restWeekStart = day.AddDays(-(int)day.DayOfWeek);
                var completeWeek = restWeekStart >= firstDay && restWeekStart.AddDays(6) <= lastDay;
                if (completeWeek && rule.MinimumOff is { } minimum && count < minimum)
                    issues.Add(new("rest_day_limit", "error", $"Folgas abaixo do mínimo para {(DayOfWeek)rule.DayOfWeek}: {count} colaboradores em folga, mínimo configurado {minimum} no escopo.", null, dateText));
            }
        }
        foreach (var employeeId in employees.Keys)
        {
            // Holiday closure is evaluated from this schedule's immutable holiday snapshot below;
            // only employee availability is read live, so later holiday edits cannot rewrite history.
            var unavailable = GetUnavailableDates(connection, transaction, employeeId, employeeAssignments[employeeId].DepartmentId, firstDay, lastDay, includeCurrentHolidayPolicy: false);
            var streak = 0;
            for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
            {
                var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var statuses = entriesByEmployeeAndDate.GetValueOrDefault((employeeId, dateText));
                var working = statuses is { Count: 1 } && statuses[0] == "work";
                if (working && holidayPolicies.TryGetValue(day, out var holidayHours) && holidayHours.StartTime is { } expectedStart && holidayHours.EndTime is { } expectedEnd
                    && timeSnapshots.TryGetValue((employeeId, dateText), out var holidaySnapshot)
                    && (holidaySnapshot.Start != expectedStart || holidaySnapshot.End != expectedEnd || holidaySnapshot.BreakMinutes != (holidayHours.BreakMinutes ?? 0)))
                    issues.Add(new("holiday_special_hours_mismatch", "error", $"O horÃ¡rio deve respeitar o expediente especial do feriado {expectedStart}â€“{expectedEnd}.", employeeId, dateText));
                if (working && nonWorkingHolidays.Contains(day))
                    issues.Add(new("holiday_closed_sector", "error", "Colaborador escalado em data de feriado configurada como fechamento para este setor.", employeeId, dateText));
                else if (working && unavailable.Contains(day) && !nonWorkingHolidays.Contains(day))
                    issues.Add(new("blocked_availability", "error", "Colaborador escalado em data bloqueada por férias, afastamento, indisponibilidade ou feriado.", employeeId, dateText));
                streak = working ? streak + 1 : 0;
                if (config.MaxConsecutiveWorkDays is { } maxDays && streak > maxDays)
                    issues.Add(new("consecutive_work_limit", "error", $"O limite configurado de {maxDays} dias consecutivos foi excedido.", employeeId, dateText));
            }
        }
        int CountScheduled(DateOnly date, string? groupId, string? subgroupId, string? shiftId = null)
        {
            var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return entriesByEmployeeAndDate.Count(pair => pair.Key.Date == dateText && pair.Value.Count == 1 && pair.Value[0] == "work" && employees.ContainsKey(pair.Key.EmployeeId) &&
                (groupId is null || employeeAssignments[pair.Key.EmployeeId].GroupId == groupId) && (subgroupId is null || employeeAssignments[pair.Key.EmployeeId].SubgroupId == subgroupId) &&
                (shiftId is null || shiftsByEmployeeAndDate.GetValueOrDefault(pair.Key, "default") == shiftId));
        }
        foreach (var day in Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(number => new DateOnly(year, month, number)))
        {
            var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            // The employee-availability pass above still rejects work on a closed holiday.
            // Ordinary staffing and group bounds do not apply when the operation is closed.
            if (nonWorkingHolidays.Contains(day)) continue;
            if (holidayPolicies.TryGetValue(day, out var holidayPolicy) && holidayPolicy.RequiredWorkers is { } holidayRequired)
            {
                var holidayScheduled = CountScheduled(day, null, null);
                if (holidayScheduled < holidayRequired) issues.Add(new("holiday_staffing_shortage", "error", $"Dimensionamento especial do feriado insuficiente: {holidayScheduled} escalados para mÃ­nimo de {holidayRequired}.", null, dateText));
                if (holidayPolicy.MaximumWorkers is { } holidayMaximum && holidayScheduled > holidayMaximum) issues.Add(new("holiday_staffing_excess", "error", $"Dimensionamento especial do feriado acima do mÃ¡ximo: {holidayScheduled} escalados para mÃ¡ximo de {holidayMaximum}.", null, dateText));
                continue;
            }
            foreach (var demand in config.DailyStaffing.Where(item => (item.Date == dateText || item.DayOfWeek == (int)day.DayOfWeek) && (item.DepartmentId is null || item.DepartmentId == departmentId)))
            {
                var shiftId = demand.ShiftId is null ? null : NormalizeShiftId(demand.ShiftId);
                if (shiftId is not null) ValidateConfiguredShiftForValidation(config, shiftId, day, issues);
                var scheduled = CountScheduled(day, demand.GroupId, demand.SubgroupId, shiftId);
                var scope = shiftId is null ? "" : $" no turno '{shiftId}'";
                // Dimensionamento insuficiente em domingo é apenas aviso (não bloqueia publicação quando o administrador
                // editou manualmente e aceita a situação); em outros dias permanece como erro.
                if (scheduled < demand.RequiredWorkers) issues.Add(new(shiftId is null ? "daily_staffing_shortage" : "shift_staffing_shortage", day.DayOfWeek == DayOfWeek.Sunday ? "warning" : "error", $"Dimensionamento insuficiente{scope}: {scheduled} escalados para mínimo de {demand.RequiredWorkers} no escopo configurado.", null, dateText));
                if (demand.MaximumWorkers is { } maximum && scheduled > maximum) issues.Add(new(shiftId is null ? "daily_staffing_excess" : "shift_staffing_excess", "error", $"Dimensionamento acima do máximo{scope}: {scheduled} escalados para máximo de {maximum} no escopo configurado.", null, dateText));
            }
            if (day.DayOfWeek == DayOfWeek.Sunday && config.SundayStaffing is { } sundayTarget)
            {
                var scheduled = CountScheduled(day, null, null);
                // Aviso em vez de erro: o administrador pode aceitar um domingo com equipe reduzida e publicar assim mesmo.
                if (scheduled < sundayTarget) issues.Add(new("sunday_staffing_shortage", "warning", $"Dimensionamento insuficiente no domingo: {scheduled} escalados para {sundayTarget} necessários.", null, dateText));
            }
            using var groupCommand = connection.CreateCommand();
            groupCommand.Transaction = transaction;
            groupCommand.CommandText = "SELECT id,name,min_staff,max_staff FROM work_groups WHERE department_id=$department";
            groupCommand.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            using (var groupReader = groupCommand.ExecuteReader())
            {
                while (groupReader.Read())
                {
                    var groupId = groupReader.GetString(0);
                    var groupName = groupReader.GetString(1);
                    var min = groupReader.IsDBNull(2) ? (int?)null : groupReader.GetInt32(2);
                    var max = groupReader.IsDBNull(3) ? (int?)null : groupReader.GetInt32(3);
                    var count = CountScheduled(day, groupId, null);
                    if (min.HasValue && !nonWorkingHolidays.Contains(day) && count < min.Value) issues.Add(new("group_min_staff", "error", $"Grupo {groupName}: {count} escalados, mínimo configurado {min.Value}.", null, dateText));
                    if (max.HasValue && count > max.Value) issues.Add(new("group_max_staff", "error", $"Grupo {groupName}: {count} escalados, máximo configurado {max.Value}.", null, dateText));
                }
            }
            using var subgroupCommand = connection.CreateCommand();
            subgroupCommand.Transaction = transaction;
            subgroupCommand.CommandText = "SELECT g.id,g.name,s.id,s.name,s.min_staff,s.max_staff FROM subgroups s JOIN work_groups g ON g.id=s.group_id WHERE g.department_id=$department";
            subgroupCommand.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            using (var subgroupReader = subgroupCommand.ExecuteReader())
            {
                while (subgroupReader.Read())
                {
                    var groupId = subgroupReader.GetString(0);
                    var groupName = subgroupReader.GetString(1);
                    var subgroupId = subgroupReader.GetString(2);
                    var subgroupName = subgroupReader.GetString(3);
                    var min = subgroupReader.IsDBNull(4) ? (int?)null : subgroupReader.GetInt32(4);
                    var max = subgroupReader.IsDBNull(5) ? (int?)null : subgroupReader.GetInt32(5);
                    var count = CountScheduled(day, groupId, subgroupId);
                    if (min.HasValue && !nonWorkingHolidays.Contains(day) && count < min.Value) issues.Add(new("subgroup_min_staff", "error", $"Subgrupo {groupName}/{subgroupName}: {count} escalados, mínimo configurado {min.Value}.", null, dateText));
                    if (max.HasValue && count > max.Value) issues.Add(new("subgroup_max_staff", "error", $"Subgrupo {groupName}/{subgroupName}: {count} escalados, máximo configurado {max.Value}.", null, dateText));
                }
            }
        }
        using (var constraintCommand = connection.CreateCommand())
        {
            constraintCommand.Transaction = transaction;
            constraintCommand.CommandText = "SELECT employee_id,related_employee_id,kind FROM employee_constraints";
            using var reader = constraintCommand.ExecuteReader();
            while (reader.Read())
            {
                var employeeA = reader.GetString(0);
                var employeeB = reader.GetString(1);
                var kind = reader.GetString(2);
                if (!employees.ContainsKey(employeeA) || !employees.ContainsKey(employeeB)) continue;
                foreach (var day in Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(number => new DateOnly(year, month, number)))
                {
                    if (nonWorkingHolidays.Contains(day)) continue;
                    var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var a = entriesByEmployeeAndDate.GetValueOrDefault((employeeA, dateText)) is { Count: 1 } aEntries && aEntries[0] == "work";
                    var b = entriesByEmployeeAndDate.GetValueOrDefault((employeeB, dateText)) is { Count: 1 } bEntries && bEntries[0] == "work";
                    var aOff = entriesByEmployeeAndDate.GetValueOrDefault((employeeA, dateText)) is { Count: 1 } aOffEntries && aOffEntries[0] == "off";
                    var bOff = entriesByEmployeeAndDate.GetValueOrDefault((employeeB, dateText)) is { Count: 1 } bOffEntries && bOffEntries[0] == "off";
                    if ((kind == "must_not_work_together" && a && b) || (kind == "must_work_together" && a != b)
                        || (kind == "cannot_share_day_off" && aOff && bOff))
                        issues.Add(new("employee_relationship", "error", "Uma restrição obrigatória entre colaboradores foi violada.", employeeA, dateText));
                }
            }
        }
        var adjacentStatuses = new Dictionary<(string EmployeeId, string Date), string>();
        var adjacentTimeSnapshots = new Dictionary<(string EmployeeId, string Date), (string? Start, string? End)>();
        using (var adjacent = connection.CreateCommand())
        {
            adjacent.Transaction = transaction;
            adjacent.CommandText = "SELECT e.employee_id,e.work_date,e.status,e.start_time,e.end_time FROM schedule_entries e JOIN schedules s ON s.id=e.schedule_id WHERE e.schedule_id<>$id AND s.department_id IS $department AND e.work_date BETWEEN $from AND $through ORDER BY s.created_at DESC";
            adjacent.Parameters.AddWithValue("$id", id);
            adjacent.Parameters.AddWithValue("$department", (object?)departmentId ?? DBNull.Value);
            adjacent.Parameters.AddWithValue("$from", firstDay.AddDays(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            adjacent.Parameters.AddWithValue("$through", lastDay.AddDays(6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            using var reader = adjacent.ExecuteReader();
            while (reader.Read())
            {
                var key = (reader.GetString(0), reader.GetString(1));
                if (!employees.ContainsKey(key.Item1) || adjacentStatuses.ContainsKey(key)) continue;
                adjacentStatuses[key] = reader.GetString(2);
                adjacentTimeSnapshots[key] = (reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4));
            }
        }
        var completeWeekStarts = new List<DateOnly>();
        var boundaryWeeks = 0;
        var weekStart = firstDay.AddDays(-(int)firstDay.DayOfWeek);
        while (weekStart <= lastDay)
        {
            var weekEnd = weekStart.AddDays(6);
            if (weekStart >= firstDay && weekEnd <= lastDay) completeWeekStarts.Add(weekStart);
            weekStart = weekStart.AddDays(7);
        }

        var weeksToValidate = Enumerable.Range(0, (int)((lastDay.AddDays(6 - (int)lastDay.DayOfWeek).DayNumber - firstDay.AddDays(-(int)firstDay.DayOfWeek).DayNumber) / 7) + 1)
            .Select(index => firstDay.AddDays(-(int)firstDay.DayOfWeek).AddDays(index * 7)).ToArray();
        var unevaluatedBoundaryWeeks = new HashSet<DateOnly>();
        foreach (var sunday in weeksToValidate)
        {
            foreach (var (employeeId, employeeName) in employees)
            {
                var employment = employeeEmploymentPeriods[employeeId];
                if (employment.Start is { } employmentStart && sunday < employmentStart
                    || employment.End is { } employmentEnd && sunday.AddDays(6) > employmentEnd)
                    continue; // A partial admission/termination week is not a complete 5x2 accounting week.
                var workCount = 0;
                var offCount = 0;
                var closedHolidayCount = 0;
                var complete = true;
                var isBoundaryWeek = sunday < firstDay || sunday.AddDays(6) > lastDay;
                for (var dayOffset = 0; dayOffset < 7; dayOffset++)
                {
                    var dateText = sunday.AddDays(dayOffset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    string? status = null;
                    if (DateOnly.ParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture) >= firstDay && DateOnly.ParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture) <= lastDay)
                    {
                        var statuses = entriesByEmployeeAndDate.GetValueOrDefault((employeeId, dateText));
                        if (statuses is { Count: 1 }) status = statuses[0];
                    }
                    else adjacentStatuses.TryGetValue((employeeId, dateText), out status);
                    if (status is null)
                    {
                        complete = false;
                        continue;
                    }
                    if (nonWorkingHolidays.Contains(sunday.AddDays(dayOffset)))
                    {
                        closedHolidayCount++;
                        continue;
                    }
                    if (status == "work") workCount++;
                    else if (status == "off") offCount++;
                }
                if (isBoundaryWeek && !complete) unevaluatedBoundaryWeeks.Add(sunday);
                if (complete && (workCount != 5 || offCount + closedHolidayCount != 2))
                    issues.Add(new("weekly_balance", "error", $"{employeeName} deve manter 5 dias trabalhados e 2 dias de descanso na semana completa; fechamento empresarial conta como descanso semanal ({sunday:yyyy-MM-dd} a {sunday.AddDays(6):yyyy-MM-dd}).", employeeId, sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
        }
        boundaryWeeks = unevaluatedBoundaryWeeks.Count;

        var employeeMetrics = new List<EmployeeScheduleMetricsDto>();
        foreach (var (employeeId, employeeName) in employees)
        {
            var weeklyMinutes = 0;
            using (var employeeCommand = connection.CreateCommand())
            {
                employeeCommand.Transaction = transaction;
                employeeCommand.CommandText = "SELECT COALESCE(e.contract_weekly_minutes,g.contract_weekly_minutes,d.contract_weekly_minutes,$global) FROM employees e LEFT JOIN work_groups g ON g.id=e.group_id LEFT JOIN departments d ON d.id=e.department_id WHERE e.id=$id";
                employeeCommand.Parameters.AddWithValue("$global", config.WeeklyMinutes);
                employeeCommand.Parameters.AddWithValue("$id", employeeId);
                weeklyMinutes = Convert.ToInt32(employeeCommand.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture);
            }
            var dailyMinutes = new List<(DateOnly Date, int Minutes)>();
            var workDays = 0;
            var offDays = 0;
            var sundays = 0;
            var holidaysWorked = 0;
            var vacationDays = 0;
            var specialDays = 0;
            for (var day = firstDay; day <= lastDay; day = day.AddDays(1))
            {
                var dateText = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var status = entriesByEmployeeAndDate.GetValueOrDefault((employeeId, dateText));
                if (status is not { Count: 1 }) continue;
                if (status[0] == "off")
                {
                    if (!nonWorkingHolidays.Contains(DateOnly.ParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture))) offDays++;
                    if (timeSnapshots.TryGetValue((employeeId, dateText), out var offSnapshot) && offSnapshot.IncludedHours && offSnapshot.Minutes is { } includedMinutes)
                        dailyMinutes.Add((day, includedMinutes));
                    continue;
                }
                if (status[0] != "work") continue;
                workDays++;
                if (day.DayOfWeek == DayOfWeek.Sunday) sundays++;
                if (timeSnapshots.TryGetValue((employeeId, dateText), out var snapshot)) dailyMinutes.Add((day, snapshot.Minutes ?? config.TargetWorkMinutesPerShift));
                else dailyMinutes.Add((day, config.TargetWorkMinutesPerShift));
                // This counter is deliberately incremented only in the work-status path above.
                // Keep the established HolidaysWorked API property truthful and backward-compatible.
                if (Scalar(connection, transaction, "SELECT COUNT(*) FROM holidays h WHERE h.holiday_date=$date AND h.is_active=1 AND (h.department_id IS NULL OR h.department_id=$department) AND (h.department_id IS NOT NULL OR NOT EXISTS(SELECT 1 FROM holidays scoped WHERE scoped.holiday_date=h.holiday_date AND scoped.department_id=$department AND scoped.is_active=1))", ("$date", dateText), ("$department", (object?)employeeAssignments.GetValueOrDefault(employeeId).DepartmentId ?? DBNull.Value)) is long holidayCount && holidayCount > 0) holidaysWorked++;
                using var occurrenceCommand = connection.CreateCommand();
                occurrenceCommand.Transaction = transaction;
                occurrenceCommand.CommandText = "SELECT kind FROM availability_records WHERE employee_id=$employee AND start_date<=$date AND end_date>=$date";
                occurrenceCommand.Parameters.AddWithValue("$employee", employeeId);
                occurrenceCommand.Parameters.AddWithValue("$date", dateText);
                using var occurrenceReader = occurrenceCommand.ExecuteReader();
                while (occurrenceReader.Read())
                {
                    if (occurrenceReader.GetString(0) == "vacation") vacationDays++;
                    if (occurrenceReader.GetString(0) == "special_occurrence") specialDays++;
                }
            }
            var monthMinutes = dailyMinutes.Sum(item => item.Minutes);
            var maximumDailyMinutes = dailyMinutes.Count == 0 ? 0 : dailyMinutes.Max(item => item.Minutes);
            var maximumWeeklyMinutes = dailyMinutes.GroupBy(item => item.Date.AddDays(-(int)item.Date.DayOfWeek)).Select(group => group.Sum(item => item.Minutes)).DefaultIfEmpty(0).Max();
            var datedContractMinutes = new Dictionary<string, int>(StringComparer.Ordinal);
            using (var hoursExceptions = connection.CreateCommand())
            {
                hoursExceptions.Transaction = transaction;
                hoursExceptions.CommandText = "SELECT exception_date,weekly_minutes FROM employee_hours_exceptions WHERE employee_id=$employee AND exception_date BETWEEN $first AND $last";
                hoursExceptions.Parameters.AddWithValue("$employee", employeeId);
                hoursExceptions.Parameters.AddWithValue("$first", firstDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                hoursExceptions.Parameters.AddWithValue("$last", lastDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                using var exceptionReader = hoursExceptions.ExecuteReader();
                while (exceptionReader.Read()) datedContractMinutes[exceptionReader.GetString(0)] = exceptionReader.GetInt32(1);
            }
            var monthlyEstimate = (int)Math.Round(Enumerable.Range(1, DateTime.DaysInMonth(year, month))
                .Sum(day => datedContractMinutes.GetValueOrDefault(new DateOnly(year, month, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), weeklyMinutes) / 7d), MidpointRounding.AwayFromZero);
            if (maximumDailyMinutes > 480) issues.Add(new("daily_hours_advisory", "warning", $"A maior jornada diária programada é {maximumDailyMinutes} minutos; revise limites, horas extras, atividade e instrumento coletivo aplicáveis. Métrica consultiva, não parecer de conformidade.", employeeId));
            if (maximumWeeklyMinutes > weeklyMinutes) issues.Add(new("weekly_hours_advisory", "warning", $"A maior soma semanal encontrada no calendário do mês é {maximumWeeklyMinutes} minutos, acima dos {weeklyMinutes} minutos contratuais informados; revise compensações e regras aplicáveis. Métrica consultiva.", employeeId));
            var minimumRest = int.MaxValue;
            var orderedWorkDays = dailyMinutes.OrderBy(item => item.Date).ToArray();
            for (var index = 1; index < orderedWorkDays.Length; index++)
            {
                var prior = orderedWorkDays[index - 1];
                var current = orderedWorkDays[index];
                var priorSnapshot = timeSnapshots.GetValueOrDefault((employeeId, prior.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                var currentSnapshot = timeSnapshots.GetValueOrDefault((employeeId, current.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                if (priorSnapshot.End is null || currentSnapshot.Start is null || !TimeOnly.TryParseExact(priorSnapshot.End, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var priorEnd) || !TimeOnly.TryParseExact(currentSnapshot.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var currentStart)) continue;
                var priorEndAt = prior.Date.ToDateTime(priorEnd);
                if (priorEnd <= TimeOnly.ParseExact(priorSnapshot.Start ?? "00:00", "HH:mm", CultureInfo.InvariantCulture)) priorEndAt = priorEndAt.AddDays(1);
                var currentStartAt = current.Date.ToDateTime(currentStart);
                var rest = (int)(currentStartAt - priorEndAt).TotalMinutes;
                if (rest >= 0) minimumRest = Math.Min(minimumRest, rest);
                if (rest >= 0 && rest < 660) issues.Add(new("daily_rest_advisory", "warning", $"Intervalo entre jornadas observado: {rest} minutos; revise o parâmetro aplicável e os instrumentos coletivos. Esta métrica é consultiva, não um parecer de conformidade.", employeeId, current.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
            var weeklyRests = new List<int>();
            foreach (var sunday in weeksToValidate)
            {
                var intervals = new List<(DateTime Start, DateTime End)>();
                var complete = true;
                for (var offset = -1; offset <= 7; offset++)
                {
                    var date = sunday.AddDays(offset);
                    var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    string? status;
                    (string? Start, string? End) snapshot;
                    if (date >= firstDay && date <= lastDay)
                    {
                        var dayStatuses = entriesByEmployeeAndDate.GetValueOrDefault((employeeId, dateText));
                        status = dayStatuses is { Count: 1 } ? dayStatuses[0] : null;
                        var currentSnapshot = timeSnapshots.GetValueOrDefault((employeeId, dateText));
                        snapshot = (currentSnapshot.Start, currentSnapshot.End);
                    }
                    else
                    {
                        adjacentStatuses.TryGetValue((employeeId, dateText), out status);
                        snapshot = adjacentTimeSnapshots.GetValueOrDefault((employeeId, dateText));
                    }
                    if (offset is >= 0 and <= 6 && status is null) complete = false;
                    if (status != "work" || snapshot.Start is null || snapshot.End is null || !TimeOnly.TryParseExact(snapshot.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) || !TimeOnly.TryParseExact(snapshot.End, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)) continue;
                    var startAt = date.ToDateTime(start);
                    var endAt = date.ToDateTime(end);
                    if (end <= start) endAt = endAt.AddDays(1);
                    intervals.Add((startAt, endAt));
                }
                if (!complete) continue;
                var orderedIntervals = intervals.OrderBy(item => item.Start).ToArray();
                if (orderedIntervals.Length < 2) continue;
                var maxContinuousRest = orderedIntervals.Zip(orderedIntervals.Skip(1), (prior, next) => (int)(next.Start - prior.End).TotalMinutes).Where(minutes => minutes >= 0).DefaultIfEmpty(0).Max();
                weeklyRests.Add(maxContinuousRest);
                if (maxContinuousRest < 1440) issues.Add(new("weekly_rest_advisory", "warning", $"Maior intervalo contínuo de descanso observado na semana: {maxContinuousRest} minutos; confirme a regra semanal aplicável à atividade, localidade e instrumento coletivo. Métrica consultiva.", employeeId, sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
            if (monthMinutes != monthlyEstimate) issues.Add(new("monthly_hours_difference", "warning", $"Carga programada {monthMinutes} min versus estimativa contratual proporcional {monthlyEstimate} min; a diferença não é compensada automaticamente.", employeeId));
            employeeMetrics.Add(new(employeeId, employeeName, monthMinutes, weeklyMinutes, monthMinutes - monthlyEstimate, workDays, offDays, sundays, holidaysWorked, vacationDays, specialDays,
                minimumRest == int.MaxValue ? 0 : minimumRest, 660, weeklyRests.Count == 0 ? null : weeklyRests.Min(), maximumDailyMinutes, maximumWeeklyMinutes));
        }

        var orderedIssues = issues
            .DistinctBy(issue => (issue.Code, issue.EmployeeId, issue.Date, issue.Message))
            .OrderBy(issue => issue.Date, StringComparer.Ordinal)
            .ThenBy(issue => issue.EmployeeId, StringComparer.Ordinal)
            .ThenBy(issue => issue.Code, StringComparer.Ordinal)
            .ToArray();
        var valid = orderedIssues.All(issue => issue.Severity != "error");
        return new(valid, completeWeekStarts.Count, boundaryWeeks, "structural_5x2_and_configured_constraints_with_consultative_time_metrics", orderedIssues, employeeMetrics);
    }

    public ScheduleDto? RestoreSchedule(string id, AppUser actor)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var old = GetScheduleForCopy(connection, transaction, id);
        if (old is null || old.Status != "published") return null;
        using (var existingDraft = connection.CreateCommand())
        {
            existingDraft.Transaction = transaction;
            existingDraft.CommandText = "SELECT s.id FROM schedules s WHERE s.year=$year AND s.month=$month AND s.department_id IS $department AND s.status='draft' AND s.is_closed=0 AND NOT EXISTS(SELECT 1 FROM schedule_proposals p WHERE p.schedule_id=s.id) LIMIT 1";
            existingDraft.Parameters.AddWithValue("$year", old.Year);
            existingDraft.Parameters.AddWithValue("$month", old.Month);
            existingDraft.Parameters.AddWithValue("$department", (object?)old.DepartmentId ?? DBNull.Value);
            if (existingDraft.ExecuteScalar() is string existingDraftId)
                throw new InvalidOperationException($"Já existe um rascunho para este período e setor (ID {existingDraftId}). Abra o rascunho existente em Escalas > Existentes; a restauração não foi repetida.");
        }
        var newId = Guid.NewGuid().ToString("D");
        Execute(connection, transaction, "INSERT INTO schedules(id,year,month,department_id,status,created_at,created_by) VALUES($id,$year,$month,$department,'draft',$created,$user)",
            ("$id", newId), ("$year", old.Year), ("$month", old.Month), ("$department", (object?)old.DepartmentId ?? DBNull.Value), ("$created", Now()), ("$user", actor.Id));
        Execute(connection, transaction, "INSERT INTO schedule_entries(id,schedule_id,employee_id,work_date,status,start_time,break_start_time,break_end_time,end_time,break_minutes,scheduled_minutes,is_locked,is_manual_anchor,shift_id,occurrence_included_hours,occurrence_affects_rotation,public_occurrence_note,occurrence_abbreviation,occurrence_color) SELECT lower(hex(randomblob(4)))||'-'||lower(hex(randomblob(2)))||'-4'||substr(lower(hex(randomblob(2))),2)||'-'||substr('89ab',abs(random())%4+1,1)||substr(lower(hex(randomblob(2))),2)||'-'||lower(hex(randomblob(6))),$newId,employee_id,work_date,status,start_time,break_start_time,break_end_time,end_time,break_minutes,scheduled_minutes,is_locked,is_manual_anchor,shift_id,occurrence_included_hours,occurrence_affects_rotation,public_occurrence_note,occurrence_abbreviation,occurrence_color FROM schedule_entries WHERE schedule_id=$oldId", ("$newId", newId), ("$oldId", id));
        Execute(connection, transaction, "INSERT INTO schedule_employees(schedule_id,employee_id) SELECT $newId,employee_id FROM schedule_employees WHERE schedule_id=$oldId", ("$newId", newId), ("$oldId", id));
        Execute(connection, transaction, "INSERT INTO schedule_holiday_snapshots(schedule_id,holiday_date,is_holiday,work_allowed,required_workers,maximum_workers,special_start_time,special_end_time,special_break_minutes,holiday_name,holiday_kind) SELECT $newId,holiday_date,is_holiday,work_allowed,required_workers,maximum_workers,special_start_time,special_end_time,special_break_minutes,holiday_name,holiday_kind FROM schedule_holiday_snapshots WHERE schedule_id=$oldId", ("$newId", newId), ("$oldId", id));
        Audit(connection, transaction, actor.Id, "schedule.restored_as_draft", newId, id);
        transaction.Commit();
        return GetSchedule(newId);
    }

    private ScheduleDto? GetScheduleForCopy(SqliteConnection connection, SqliteTransaction transaction, string id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id,year,month,department_id,status FROM schedules WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetString(3), null, reader.GetString(4), "", []);
    }

    private static IReadOnlyList<ScheduleEntryDto> ListEntries(SqliteConnection connection, string scheduleId, bool publicOnly)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT e.id,e.employee_id,emp.name,e.work_date,e.status,e.start_time,e.break_start_time,e.break_end_time,e.end_time,e.break_minutes,e.scheduled_minutes,e.is_locked,e.shift_id,e.is_manual_anchor,e.occurrence_abbreviation,e.occurrence_color FROM schedule_entries e JOIN employees emp ON emp.id=e.employee_id WHERE e.schedule_id=$schedule AND ($publicOnly=0 OR emp.active=1) ORDER BY e.work_date,emp.name COLLATE NOCASE";
        command.Parameters.AddWithValue("$schedule", scheduleId);
        command.Parameters.AddWithValue("$publicOnly", publicOnly ? 1 : 0);
        using var reader = command.ExecuteReader();
        var entries = new List<ScheduleEntryDto>();
        while (reader.Read()) entries.Add(ReadScheduleEntry(reader));
        return entries;
    }

    private static ScheduleEntryDto ReadScheduleEntry(SqliteDataReader reader) => new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.IsDBNull(9) ? null : reader.GetInt32(9), reader.IsDBNull(10) ? null : reader.GetInt32(10), reader.GetInt64(11) == 1, reader.FieldCount > 12 && !reader.IsDBNull(12) ? NormalizeShiftId(reader.GetString(12)) : "default", reader.FieldCount > 13 && !reader.IsDBNull(13) && reader.GetInt64(13) == 1,
        reader.FieldCount > 14 && !reader.IsDBNull(14) && reader.GetString(14).Length > 0 ? reader.GetString(14) : null,
        reader.FieldCount > 15 && !reader.IsDBNull(15) && reader.GetString(15).Length > 0 ? reader.GetString(15) : null);

    private string? DepartmentName(string? id)
    {
        if (id is null) return null;
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM departments WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteScalar() as string;
    }

    private static void EnsureDepartment(SqliteConnection connection, SqliteTransaction transaction, string? id)
    {
        if (id is null) return;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT active FROM departments WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        var result = command.ExecuteScalar();
        if (result is null || Convert.ToInt64(result) != 1) throw new ArgumentException("Setor não encontrado ou inativo.");
    }

    private static void EnsureGroupAssignment(SqliteConnection connection, SqliteTransaction transaction, string? departmentId, string? groupId, string? subgroupId)
    {
        if (groupId is null && subgroupId is not null) throw new ArgumentException("Selecione um grupo antes de vincular um subgrupo.");
        if (groupId is not null)
        {
            var groupDepartment = Scalar(connection, transaction, "SELECT department_id FROM work_groups WHERE id=$id", ("$id", groupId)) as string;
            if (groupDepartment is null || departmentId is null || groupDepartment != departmentId) throw new ArgumentException("O grupo deve pertencer ao setor do colaborador.");
        }
        if (subgroupId is not null)
        {
            var subgroupGroup = Scalar(connection, transaction, "SELECT group_id FROM subgroups WHERE id=$id", ("$id", subgroupId)) as string;
            if (subgroupGroup != groupId) throw new ArgumentException("O subgrupo deve pertencer ao grupo selecionado.");
        }
    }

    private static void EnsureDemandGroup(SqliteConnection connection, SqliteTransaction? transaction, string? departmentId, string? groupId, string? subgroupId)
    {
        if (groupId is null && subgroupId is not null) throw new ArgumentException("O dimensionamento por subgrupo precisa identificar o grupo.");
        if (groupId is not null)
        {
            var groupDepartmentId = Scalar(connection, transaction, "SELECT department_id FROM work_groups WHERE id=$id", ("$id", groupId)) as string;
            if (groupDepartmentId is null) throw new ArgumentException("O grupo do dimensionamento não existe.");
            if (departmentId is not null && groupDepartmentId != departmentId) throw new ArgumentException("O setor do dimensionamento deve corresponder ao setor do grupo selecionado.");
        }
        if (subgroupId is not null && Scalar(connection, transaction, "SELECT 1 FROM subgroups WHERE id=$subgroup AND group_id=$group", ("$subgroup", subgroupId), ("$group", groupId!)) is null)
            throw new ArgumentException("O subgrupo do dimensionamento não pertence ao grupo selecionado.");
    }

    private static void ValidateName(string name, int max, string label)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > max) throw new ArgumentException($"Informe um {label} válido (até {max} caracteres).");
    }

    private static void ValidateWeeklyMinutes(int minutes)
    {
        if (minutes is < 0 or > 10080) throw new ArgumentException("Jornada semanal deve estar entre 0 e 10.080 minutos.");
    }

    private static void ValidateContractWeeklyMinutes(int? minutes)
    {
        if (minutes is < 1 or > 10080) throw new ArgumentException("Jornada contratual semanal deve estar entre 1 e 10.080 minutos ou permanecer sem valor para herdar a configuração.");
    }

    private static void ValidateEmploymentDates(string? startDate, string? endDate)
    {
        if (startDate is not null) ValidateIsoDate(startDate, "data de admissão");
        if (endDate is not null) ValidateIsoDate(endDate, "data de desligamento");
        if (startDate is not null && endDate is not null && string.CompareOrdinal(startDate, endDate) > 0)
            throw new ArgumentException("A data de desligamento não pode anteceder a data de admissão.");
    }

    private static void Audit(SqliteConnection connection, SqliteTransaction transaction, string userId, string type, string entityId, string details) =>
        Execute(connection, transaction, "INSERT INTO audit_events(id,user_id,event_type,entity_id,created_at,details) VALUES($id,$user,$type,$entity,$created,$details)",
            ("$id", Guid.NewGuid().ToString("D")), ("$user", userId), ("$type", type), ("$entity", entityId), ("$created", Now()), ("$details", details));

    private static int Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        return command.ExecuteNonQuery();
    }

    private static string TokenHash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static string Now() => DateTimeOffset.UtcNow.ToString("O");
    private static int Mod(int value, int modulo) => (value % modulo + modulo) % modulo;
}
