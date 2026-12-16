using MultiScala.Data;
using MultiScala.Scheduling;
using Xunit;

namespace MultiScala.Data.Tests;

public sealed class TestDb : IDisposable
{
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "multiscala-tests-" + Guid.NewGuid().ToString("N"));
    public string DbPath => Path.Combine(Dir, "teste.db");
    public MultiScalaStore Store { get; }

    public TestDb() { Store = MultiScalaStore.Open(DbPath); }

    public void Dispose()
    {
        Store.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(Dir, true); } catch { /* arquivo temporário */ }
    }

    public record Seed(long Sector, long ShiftM, long ShiftT, long GroupA, long GroupB, long TeamA, long TeamB, long Emp1, long Emp2);

    /// <summary>Um setor, dois turnos, dois grupos, duas equipes dominicais e dois colaboradores.</summary>
    public Seed SeedBasic(int year = 2026, int month = 12)
    {
        var sector = Store.SaveSector(new SectorRow(0, "Açougue", 1, 1, AlternationMode.Fixa, []));
        var m = Store.SaveShift(new ShiftRow(0, sector, "Manhã", 1, 0));
        var t = Store.SaveShift(new ShiftRow(0, sector, "Tarde", 1, 0));
        var ga = Store.SaveGroup(new GroupRow(0, sector, "Grupo A", 0));
        var gb = Store.SaveGroup(new GroupRow(0, sector, "Grupo B", 0));
        var ta = Store.SaveTeam(new TeamRow(0, sector, "Equipe 1", 0));
        var tb = Store.SaveTeam(new TeamRow(0, sector, "Equipe 2", 0));
        var sunday = new DateOnly(2026, 11, 29); // domingo
        var e1 = Store.SaveEmployee(new EmployeeRow(0, sector, "Ana", "Açougueira", ga, ta, sunday, DayOfWeek.Tuesday, true));
        var e2 = Store.SaveEmployee(new EmployeeRow(0, sector, "Bruno", null, gb, tb, sunday, DayOfWeek.Thursday, true));
        Store.SaveArrangement(year, month, sector, new Dictionary<long, long> { [ga] = m, [gb] = t });
        return new Seed(sector, m, t, ga, gb, ta, tb, e1, e2);
    }
}

public class SchemaTests
{
    [Fact]
    public void CriaEsquemaAtualComTodasAsTabelas()
    {
        using var db = new TestDb();
        Assert.Equal(MultiScalaStore.CurrentSchemaVersion, db.Store.SchemaVersion);
        var tables = db.Store.TableNames();
        foreach (var t in new[] { "Settings", "Sectors", "Shifts", "OperationalGroups", "MonthlyGroupShifts", "SundayTeams", "Employees", "SpecialAbsenceTypes", "Absences",
                     "SpecialDays", "PairRules", "AuthorizedExceptions", "Schedules", "ScheduleCells", "InitialSectorState", "InitialEmployeeState", "InitialDays", "AuditLog" })
            Assert.Contains(t, tables);
    }

    [Fact]
    public void BancoDaVersao1EAtualizadoComCopiaDeSegurancaSemPerderDados()
    {
        var dir = Path.Combine(Path.GetTempPath(), "multiscala-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "x.db");
        using (var s = MultiScalaStore.Open(path)) s.SetCompanyName("Empresa Teste");
        // Simula um banco criado pela 1.0.x (esquema 1, sem a tabela do ajuste inicial).
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "DROP TABLE InitialDays; PRAGMA user_version = 1;";
            cmd.ExecuteNonQuery();
        }
        using (var s = MultiScalaStore.Open(path))
        {
            Assert.Equal(MultiScalaStore.CurrentSchemaVersion, s.SchemaVersion);
            Assert.Contains("InitialDays", s.TableNames());
            Assert.Equal("Empresa Teste", s.CompanyName);
            Assert.NotNull(s.MigrationBackupPath);
            Assert.True(File.Exists(s.MigrationBackupPath));
            Assert.Contains(s.ListAudit(), a => a.Action == "Banco atualizado");
        }
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(dir, true);
    }

    [Fact]
    public void ReabrirBancoExistenteNaoRecriaNemApagaDados()
    {
        var dir = Path.Combine(Path.GetTempPath(), "multiscala-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "x.db");
        using (var s = MultiScalaStore.Open(path)) s.SetCompanyName("Empresa Teste");
        using (var s = MultiScalaStore.Open(path)) Assert.Equal("Empresa Teste", s.CompanyName);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(dir, true);
    }

    [Fact]
    public void ArquivoQueNaoEDoMultiScalaNaoESobrescrito()
    {
        var dir = Path.Combine(Path.GetTempPath(), "multiscala-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "outro.db");
        File.WriteAllText(path, "conteudo qualquer");
        Assert.ThrowsAny<Exception>(() => MultiScalaStore.Open(path));
        Assert.Equal("conteudo qualquer", File.ReadAllText(path));
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(dir, true);
    }

    [Fact]
    public void BancoAntigoERecusado()
    {
        Assert.Throws<InvalidOperationException>(() => MultiScalaStore.Open(Path.Combine(Path.GetTempPath(), "x", "multiscala.db")));
    }

    [Fact]
    public void CaminhoPadraoFicaEmV2NoLocalAppData()
    {
        Assert.EndsWith(Path.Combine("MultiScala", "v2", "multiscala-v2.db"), DatabasePaths.DefaultDatabase);
    }
}

public class CrudAuditTests
{
    [Fact]
    public void CrudBasicoEAuditoria()
    {
        using var db = new TestDb();
        var seed = db.SeedBasic();
        var sector = db.Store.GetSector(seed.Sector)!;
        Assert.Equal("Açougue", sector.Name);
        db.Store.SaveSector(sector with { SundayHeadcount = 3 });
        Assert.Equal(3, db.Store.GetSector(seed.Sector)!.SundayHeadcount);
        Assert.Equal(2, db.Store.ListShifts(seed.Sector).Count);
        Assert.Equal(2, db.Store.ListEmployees().Count);

        db.Store.SaveAbsence(new AbsenceRow(0, seed.Emp1, new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 11), AbsenceKind.Ferias, null));
        Assert.Single(db.Store.ListAbsences(seed.Emp1));
        db.Store.DeleteEmployee(seed.Emp2);
        Assert.Single(db.Store.ListEmployees());

        var actions = db.Store.ListAudit().Select(a => a.Action).ToList();
        Assert.Contains("Setor criado", actions);
        Assert.Contains("Setor alterado", actions);
        Assert.Contains("Turno criado", actions);
        Assert.Contains("Colaborador criado", actions);
        Assert.Contains("Ausência salva", actions);
        Assert.Contains("Colaborador removido", actions);
        Assert.All(db.Store.ListAudit(), a => Assert.Equal("Administrador", a.User));
    }

    [Fact]
    public void PoliticasSaoGravadasEAuditadas()
    {
        using var db = new TestDb();
        Assert.Equal(new PolicySettings(), db.Store.GetPolicies());
        var p = new PolicySettings(false, false, true, false, 7, 2, 6);
        db.Store.SavePolicies(p);
        Assert.Equal(p, db.Store.GetPolicies());
        db.Store.SavePolicies(p with { MaxConsecutiveWorkDays = null });
        Assert.Null(db.Store.GetPolicies().MaxConsecutiveWorkDays);
        db.Store.SavePolicies(p with { PreferredConsecutiveWorkDays = null });
        Assert.Null(db.Store.GetPolicies().PreferredConsecutiveWorkDays);
        Assert.Contains(db.Store.ListAudit(), a => a.Action == "Políticas alteradas");
    }

    [Fact]
    public void ExcecaoExigeJustificativaENaoAceitaRegraDoSistema()
    {
        using var db = new TestDb();
        var seed = db.SeedBasic();
        Assert.Throws<ArgumentException>(() => db.Store.AddException(2026, 12, RuleCodes.DiasConsecutivos, seed.Emp1, null, null, "  "));
        Assert.Throws<InvalidOperationException>(() => db.Store.AddException(2026, 12, RuleCodes.Semana5x2, seed.Emp1, null, null, "motivo"));
        db.Store.AddException(2026, 12, RuleCodes.DiasConsecutivos, seed.Emp1, new DateOnly(2026, 12, 6), null, "Evento da loja");
        Assert.Single(db.Store.ListExceptions(2026, 12));
        Assert.Contains(db.Store.ListAudit(), a => a.Action == "Exceção autorizada" && a.Details.Contains("Evento da loja"));
    }

    [Fact]
    public void EscalaPublicadaFicaSomenteLeitura()
    {
        using var db = new TestDb();
        var seed = db.SeedBasic();
        var cells = new[] { new ScheduledCell(seed.Emp1.ToString(), new DateOnly(2026, 12, 1), DayKind.Trabalho, seed.ShiftM.ToString()) };
        db.Store.SaveDraft(2026, 12, cells, "Rascunho gerado", "teste");
        db.Store.Publish(2026, 12);
        Assert.Equal(ScheduleStatus.Publicada, db.Store.GetScheduleHeader(2026, 12)!.Status);
        Assert.Throws<InvalidOperationException>(() => db.Store.SaveDraft(2026, 12, cells, "x", "x"));
        db.Store.ReopenAsDraft(2026, 12);
        db.Store.SaveDraft(2026, 12, cells, "Rascunho alterado", "teste");
        var actions = db.Store.ListAudit().Select(a => a.Action).ToList();
        Assert.Contains("Escala publicada", actions);
        Assert.Contains("Escala reaberta para edição", actions);
    }
}

public class BackupTests
{
    [Fact]
    public void BackupVerificadoContemOsDados()
    {
        using var db = new TestDb();
        db.SeedBasic();
        var backup = db.Store.CreateVerifiedBackup(Path.Combine(db.Dir, "bk"));
        Assert.True(File.Exists(backup));
        Assert.NotEqual(db.DbPath, backup);
        using var copy = MultiScalaStore.Open(backup);
        Assert.Equal(2, copy.ListEmployees().Count);
        Assert.Equal("Açougue", copy.ListSectors().Single().Name);
    }
}
