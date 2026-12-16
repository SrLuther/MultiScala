using System.Diagnostics;
using System.Text;
using MultiScala.Data;
using MultiScala.Engine;
using MultiScala.Scheduling;
using MultiScala.Validation;

namespace MultiScala.Planner;

/// <summary>
/// Autoteste do pacote (opção --autoteste &lt;arquivo-relatorio&gt;): usa um banco TEMPORÁRIO com dados fictícios,
/// gera janeiro/2027 com o motor e confere com o validador independente. Não toca no banco do usuário.
/// </summary>
internal static class SelfTest
{
    public static int Run(string reportPath)
    {
        var sb = new StringBuilder();
        var dir = Path.Combine(Path.GetTempPath(), "multiscala-autoteste-" + Guid.NewGuid().ToString("N"));
        var ok = false;
        try
        {
            Directory.CreateDirectory(dir);
            using (var store = MultiScalaStore.Open(Path.Combine(dir, "autoteste.db")))
            {
                DemoData.Seed(store, 2027, 1);
                var request = new ScheduleRequestBuilder(store).Build(2027, 1, new SolveOptions(10));
                var sw = Stopwatch.StartNew();
                var result = new SchedulingEngine().Generate(request);
                sw.Stop();
                sb.AppendLine($"Motor: {result.Status} em {sw.ElapsedMilliseconds} ms ({result.Statistics.SolverStatus}); {result.Cells.Count} células.");
                foreach (var d in result.Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Info)) sb.AppendLine($"  [{d.RuleCode}] {d.Message}");
                if (result.Status == ResultStatus.Solucionado)
                {
                    var report = ScheduleValidator.Validate(request, result.Cells);
                    sb.AppendLine($"Validador independente: {(report.IsValid ? "APROVADA" : "REPROVADA")} ({report.Violations.Count} violação(ões)).");
                    foreach (var v in report.Violations.Take(10)) sb.AppendLine($"  [{v.RuleCode}] {v.Message}");
                    ok = report.IsValid;
                    // PDF de amostra (dados fictícios) ao lado do relatório, para conferência visual.
                    var pdfPath = Path.ChangeExtension(reportPath, ".pdf");
                    File.WriteAllBytes(pdfPath, SchedulePdf.Build(store.CompanyName, 2027, 1, false, store.ListSectors(), store.ListEmployees(), result.Cells,
                        store.ListShifts(), store.ListAbsences(), Logos.Program(), Logos.Program()));
                    sb.AppendLine("PDF de amostra: " + pdfPath);
                }
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
        catch (Exception ex)
        {
            sb.AppendLine("FALHA: " + ex);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        sb.AppendLine(ok ? "RESULTADO: OK" : "RESULTADO: FALHOU");
        File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
        return ok ? 0 : 1;
    }
}
