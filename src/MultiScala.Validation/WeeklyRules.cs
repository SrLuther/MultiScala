using MultiScala.Scheduling;

namespace MultiScala.Validation;

/// <summary>Seções 2 e 4: classificação do dia, alvo semanal de folgas e folga retroativa.</summary>
internal static class WeeklyRules
{
    public static void Check(ValidationContext ctx)
    {
        foreach (var e in ctx.ValidEmployees)
        {
            CheckClassification(ctx, e);
            CheckWeeks(ctx, e);
        }
    }

    private static void CheckClassification(ValidationContext ctx, EmployeeInput e)
    {
        foreach (var d in ctx.Horizon.Days())
        {
            var c = ctx.Cell(e.Id, d);
            if (c is null) continue;
            var absent = ctx.IsAbsent(e.Id, d);
            var closed = ctx.SectorClosed(e.SectorId, d);

            if (absent && c.Kind != DayKind.Ausencia)
                ctx.Add(RuleCodes.AusenciaNaoEFolga, $"{e.Name} está ausente em {ValidationContext.Fmt(d)}, mas a escala marca '{c.Kind}'. Dia de ausência deve ser marcado como ausência, nunca como folga ou trabalho.", e.Id, d, e.SectorId);
            else if (!absent && c.Kind == DayKind.Ausencia)
                ctx.Add(RuleCodes.AusenciaNaoEFolga, $"{e.Name} aparece como ausente em {ValidationContext.Fmt(d)}, mas não há ausência cadastrada nesse dia.", e.Id, d, e.SectorId);
            else if (!absent && closed && c.Kind != DayKind.Fechado)
                ctx.Add(RuleCodes.DiaFechado, $"{ValidationContext.Fmt(d)} é um dia sem expediente, mas a escala marca '{c.Kind}' para {e.Name}.", e.Id, d, e.SectorId);
            else if (!absent && !closed && c.Kind == DayKind.Fechado)
                ctx.Add(RuleCodes.DiaFechado, $"{e.Name} aparece em dia fechado em {ValidationContext.Fmt(d)}, mas o setor está aberto nesse dia.", e.Id, d, e.SectorId);
        }
    }

    private static void CheckWeeks(ValidationContext ctx, EmployeeInput e)
    {
        if (!RetroactiveCalendar.IsValidReference(e.RetroReferenceWeekStart, e.RetroReferenceDay))
        {
            ctx.Add(RuleCodes.Configuracao, $"A referência da folga retroativa de {e.Name} é inválida (a semana de referência deve começar num domingo e o dia deve ser de segunda a sábado); a semana dele não pôde ser conferida.", e.Id, sectorId: e.SectorId);
            return;
        }

        foreach (var w in ctx.Horizon.WeekStarts())
        {
            var days = Enumerable.Range(0, 7).Select(i => w.AddDays(i)).ToList();
            if (days.Any(d => ctx.Cell(e.Id, d) is null)) continue; // estrutura já reportada

            var absent = days.Where(d => ctx.IsAbsent(e.Id, d)).ToList();
            var closed = days.Where(d => !ctx.IsAbsent(e.Id, d) && ctx.SectorClosed(e.SectorId, d)).ToList();
            var open = days.Where(d => !ctx.IsAbsent(e.Id, d) && !ctx.SectorClosed(e.SectorId, d)).ToList();
            var retro = RetroactiveCalendar.RetroDate(w, e.RetroReferenceWeekStart, e.RetroReferenceDay);

            var target = RestsRequired(ctx.Policies, absent.Count, closed.Count, closed.Contains(retro), open.Count);

            var rests = open.Count(d => ValidationContext.IsRest(ctx.Cell(e.Id, d)));
            if (rests != target)
                ctx.Add(RuleCodes.Semana5x2,
                    $"{e.Name} tem {rests} folga(s) na semana de {ValidationContext.FmtPlain(w)} a {ValidationContext.FmtPlain(w.AddDays(6))}, mas o regime 5×2 exige {target} (dias abertos: {open.Count}, fechados: {closed.Count}, ausentes: {absent.Count}).",
                    e.Id, w, e.SectorId);

            CheckHolidayRest(ctx, e, open, retro, target, w);

            if (open.Contains(retro) && target >= 1)
            {
                var kind = ctx.Cell(e.Id, retro)!.Kind;
                if (kind != DayKind.FolgaRetroativa)
                    ctx.Add(RuleCodes.FolgaRetroativa,
                        $"A folga retroativa de {e.Name} nessa semana cai em {ValidationContext.Fmt(retro)}, mas a escala marca '{kind}' nesse dia.",
                        e.Id, retro, e.SectorId);
                foreach (var d in open.Where(d => d != retro && ctx.Cell(e.Id, d)!.Kind == DayKind.FolgaRetroativa))
                    ctx.Add(RuleCodes.FolgaRetroativa,
                        $"{e.Name} tem folga retroativa em {ValidationContext.Fmt(d)}, mas a retroativa da semana é em {ValidationContext.Fmt(retro)}.",
                        e.Id, d, e.SectorId);
            }
            else
            {
                foreach (var d in open.Where(d => ctx.Cell(e.Id, d)!.Kind == DayKind.FolgaRetroativa))
                    ctx.Add(RuleCodes.FolgaRetroativa,
                        $"{e.Name} tem folga retroativa em {ValidationContext.Fmt(d)}, mas nessa semana não há folga retroativa (a data {ValidationContext.Fmt(retro)} não é um dia aberto ou a semana não tem folgas a distribuir).",
                        e.Id, d, e.SectorId);
            }
        }
    }

    /// <summary>Seção 4.1: FolgaFeriado só existe em feriado de equipe reduzida (segunda a sábado) com ClosedDayIsExtraRest ligada,
    /// e quem não trabalha nesses dias (exceto na retroativa exigida) recebe FolgaFeriado, não Folga comum.</summary>
    private static void CheckHolidayRest(ValidationContext ctx, EmployeeInput e, List<DateOnly> open, DateOnly retro, int target, DateOnly week)
    {
        foreach (var d in open)
        {
            var kind = ctx.Cell(e.Id, d)!.Kind;
            var isHoliday = d.DayOfWeek != DayOfWeek.Sunday && ctx.ReducedDay(e.SectorId, d) is not null;
            var extraRest = ctx.Policies.ClosedDayIsExtraRest && isHoliday && (d != retro || target == 0);

            if (kind == DayKind.FolgaFeriado && !extraRest)
                ctx.Add(RuleCodes.Semana5x2,
                    $"{e.Name} tem 'folga de feriado' em {ValidationContext.Fmt(d)}, mas isso só vale em feriado de equipe reduzida de segunda a sábado, com a política de descanso a mais ligada, e fora do dia da folga retroativa.",
                    e.Id, week, e.SectorId);
            else if (kind == DayKind.Folga && extraRest)
                ctx.Add(RuleCodes.Semana5x2,
                    $"{e.Name} não trabalha no feriado de equipe reduzida de {ValidationContext.Fmt(d)}; esse dia deveria ser 'folga de feriado' (descanso a mais), e não uma folga comum que conta entre as duas da semana.",
                    e.Id, week, e.SectorId);
        }
    }

    /// <summary>Seção 4: número exato de folgas exigidas numa semana.</summary>
    internal static int RestsRequired(PolicySettings policy, int absentDays, int closedDays, bool retroIsClosed, int openDays)
    {
        var reduction = policy.ClosedDayIsExtraRest ? (retroIsClosed ? 1 : 0) : closedDays;
        var t = Math.Max(0, 2 - reduction);
        if (absentDays > 0 && !policy.PartialWeekKeepsTwoRests)
            t = (2 * t * (7 - absentDays) + 7) / 14; // arredondamento meio-para-cima de t*(7-A)/7
        return Math.Min(t, openDays);
    }
}
