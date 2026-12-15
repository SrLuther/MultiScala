using System.Globalization;

namespace MultiScala.Desktop;

internal sealed partial class MainForm
{
    private Dictionary<(string EmployeeId, string Date), string[]> _validationCellCodes = new();
    private Dictionary<string, string[]> _validationDateCodes = new(StringComparer.Ordinal);

    private void SetScheduleValidationMarkers(IEnumerable<ScheduleValidationIssue> issues)
    {
        var errors = issues.Where(issue => issue.Severity == "error").ToArray();
        _validationCellCodes = errors
            .Where(issue => !string.IsNullOrWhiteSpace(issue.EmployeeId) && !string.IsNullOrWhiteSpace(issue.Date))
            .GroupBy(issue => (issue.EmployeeId!, issue.Date!), EqualityComparer<(string, string)>.Default)
            .ToDictionary(group => group.Key, group => ToStableCodes(group));
        _validationDateCodes = errors
            .Where(issue => string.IsNullOrWhiteSpace(issue.EmployeeId) && !string.IsNullOrWhiteSpace(issue.Date))
            .GroupBy(issue => issue.Date!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => ToStableCodes(group), StringComparer.Ordinal);

        foreach (DataGridViewColumn column in _scheduleGrid.Columns)
        {
            if (column.Tag is not DateOnly date) continue;
            var key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            column.HeaderCell.ToolTipText = _validationDateCodes.TryGetValue(key, out var codes)
                ? $"CONFLITO DE VALIDAÇÃO · {string.Join(", ", codes)}"
                : date.ToString("dddd, dd/MM/yyyy", CultureInfo.GetCultureInfo("pt-BR"));
        }

        foreach (DataGridViewRow row in _scheduleGrid.Rows)
        {
            if (row.Tag is not string employeeId) continue;
            foreach (DataGridViewColumn column in _scheduleGrid.Columns)
            {
                if (column.Index < 1 || column.Tag is not DateOnly date) continue;
                var key = (employeeId, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                var cell = row.Cells[column.Index];
                var marker = $"{Environment.NewLine}ERRO · ";
                var tooltip = cell.ToolTipText ?? string.Empty;
                var priorMarker = tooltip.IndexOf(marker, StringComparison.Ordinal);
                if (priorMarker >= 0) tooltip = tooltip[..priorMarker];
                cell.ToolTipText = tooltip;
                if (_validationCellCodes.TryGetValue(key, out var codes))
                    cell.ToolTipText = $"{cell.ToolTipText}{marker}{string.Join(", ", codes)}";
            }
        }

        _scheduleGrid.Invalidate();
    }

    private bool HasScheduleValidationMarker(string employeeId, DateOnly date, out string[] codes) =>
        _validationCellCodes.TryGetValue((employeeId, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), out codes!);

    private bool HasScheduleDateValidationMarker(DateOnly date, out string[] codes) =>
        _validationDateCodes.TryGetValue(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), out codes!);

    private static string[] ToStableCodes(IEnumerable<ScheduleValidationIssue> issues) =>
        issues.Select(issue => ValidationCodeCatalog.Find(issue.Code, issue.Severity).Code)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
}
