using System.Globalization;
using MultiScala.Data;
using MultiScala.Engine;
using MultiScala.Scheduling;

namespace MultiScala.Planner;

/// <summary>Estado compartilhado entre as abas: banco, motor, mês escolhido e navegação.</summary>
internal sealed class AppState
{
    public AppState(MultiScalaStore store)
    {
        Store = store;
        Builder = new ScheduleRequestBuilder(store);
        var next = DateTime.Today.AddMonths(1);
        Year = next.Year;
        Month = next.Month;
    }

    public MultiScalaStore Store { get; }
    public ScheduleRequestBuilder Builder { get; }
    public SchedulingEngine Engine { get; } = new();
    public int Year { get; private set; }
    public int Month { get; private set; }

    public event Action? MonthChanged;
    public event Action<string>? NavigateRequested;
    public event Action? DataChanged;

    public void SetMonth(int year, int month)
    {
        if (year == Year && month == Month) return;
        Year = year;
        Month = month;
        MonthChanged?.Invoke();
    }

    public void GoTo(string configTarget) => NavigateRequested?.Invoke(configTarget);
    public void NotifyDataChanged() => DataChanged?.Invoke();

    /// <summary>Nome ou logo da empresa mudou (atualiza a faixa de marcas no topo da janela).</summary>
    public event Action? BrandingChanged;
    public void NotifyBrandingChanged() => BrandingChanged?.Invoke();

    public static string MonthName(int month) => CultureInfo.GetCultureInfo("pt-BR").DateTimeFormat.GetMonthName(month);
    public string MonthLabel => $"{MonthName(Month)}/{Year}";
    public static string MonthLabelOf(int year, int month) => $"{MonthName(month)}/{year}";

    public static string Version
    {
        get
        {
            var v = typeof(AppState).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "0";
            var plus = v.IndexOf('+');
            return plus > 0 ? v[..plus] : v;
        }
    }

    public static string DayName(DayOfWeek d) => d switch
    {
        DayOfWeek.Sunday => "domingo",
        DayOfWeek.Monday => "segunda",
        DayOfWeek.Tuesday => "terça",
        DayOfWeek.Wednesday => "quarta",
        DayOfWeek.Thursday => "quinta",
        DayOfWeek.Friday => "sexta",
        _ => "sábado"
    };

    public static string DayAbbr(DayOfWeek d) => d switch
    {
        DayOfWeek.Sunday => "Dom",
        DayOfWeek.Monday => "Seg",
        DayOfWeek.Tuesday => "Ter",
        DayOfWeek.Wednesday => "Qua",
        DayOfWeek.Thursday => "Qui",
        DayOfWeek.Friday => "Sex",
        _ => "Sáb"
    };

    /// <summary>"Na semana de 29/11 a retroativa é TERÇA".</summary>
    public static string RetroText(EmployeeRow e) =>
        $"Na semana de {e.RetroWeekStart:dd/MM} a retroativa é {DayName(e.RetroDay).ToUpperInvariant()}";

    public static string AbsenceLabel(AbsenceRow a) => a.Kind switch
    {
        AbsenceKind.Ferias => "Férias",
        AbsenceKind.Licenca => "Licença",
        AbsenceKind.Afastamento => "Afastamento",
        _ => string.IsNullOrWhiteSpace(a.Label) ? "Ausência especial" : a.Label!
    };

    public static string HolidayModeText(HolidayMode m) => m switch
    {
        HolidayMode.ExpedienteNormal => "Expediente normal",
        HolidayMode.EquipeReduzida => "Equipe reduzida",
        _ => "Sem expediente"
    };
}
