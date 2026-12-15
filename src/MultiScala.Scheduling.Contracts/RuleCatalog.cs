namespace MultiScala.Scheduling;

public static class RuleCodes
{
    // Nível 1 — regras do sistema (nunca violáveis, sem exceção)
    public const string Semana5x2 = "SEMANA_5X2";
    public const string FolgaRetroativa = "FOLGA_RETROATIVA";
    public const string DomingoQuantidade = "DOMINGO_QUANTIDADE";
    public const string CoberturaSetor = "COBERTURA_SETOR";
    public const string AusenciaNaoEFolga = "AUSENCIA_NAO_E_FOLGA";
    public const string DiaFechado = "DIA_FECHADO";
    public const string TurnoDoGrupo = "TURNO_DO_GRUPO";

    // Nível 2 — políticas da empresa (obrigatórias; exceção só autorizada e pontual)
    public const string CoberturaTurno = "COBERTURA_TURNO";
    public const string EquilibrioTurnos = "EQUILIBRIO_TURNOS";
    public const string DiasConsecutivos = "DIAS_CONSECUTIVOS";
    public const string DomingosSeguidos = "DOMINGOS_SEGUIDOS";
    public const string RodizioDominical = "RODIZIO_DOMINICAL";
    public const string ParNaoFolgamJuntos = "PAR_NAO_FOLGAM_JUNTOS";
    public const string ParTurnosDiferentes = "PAR_TURNOS_DIFERENTES";
    public const string ParTrabalhamJuntas = "PAR_TRABALHAM_JUNTAS";
    public const string FeriadoEquipeReduzida = "FERIADO_EQUIPE_REDUZIDA";
    public const string FeriasSimultaneas = "FERIAS_SIMULTANEAS";
    public const string AlteracaoAdmin = "ALTERACAO_ADMIN";
    public const string AjusteSimulado = "AJUSTE_SIMULADO";

    // Nível 3 — preferências (o motor procura cumprir; não impedem a escala)
    public const string DiasSeguidosAcimaPreferido = "DIAS_SEGUIDOS_ACIMA_PREFERIDO";

    // Diagnósticos que não são regras
    public const string Configuracao = "CONFIGURACAO";
    public const string TempoEsgotado = "TEMPO_ESGOTADO";
    public const string FalhaInterna = "FALHA_INTERNA";
    public const string ExcecaoFormalDomingo = "EXCECAO_DOMINGO_AUSENCIA";
}

public sealed record RuleInfo(string Code, RuleLevel Level, string Title, string Description, string ConfigTarget);

public static class RuleCatalog
{
    private static readonly Dictionary<string, RuleInfo> Rules = new[]
    {
        new RuleInfo(RuleCodes.Semana5x2, RuleLevel.Sistema, "Regime 5×2", "Cada semana (domingo a sábado) tem cinco dias de trabalho e duas folgas; semanas com feriado, dia fechado ou ausência usam o alvo calculado.", "regras-sistema"),
        new RuleInfo(RuleCodes.FolgaRetroativa, RuleLevel.Sistema, "Folga retroativa", "Ciclo de seis semanas (sábado → segunda). O dia é fixo para cada colaborador.", "colaboradores"),
        new RuleInfo(RuleCodes.DomingoQuantidade, RuleLevel.Sistema, "Quantidade por domingo", "O número de pessoas trabalhando no domingo é exatamente o configurado para o setor.", "setores"),
        new RuleInfo(RuleCodes.CoberturaSetor, RuleLevel.Sistema, "Setor nunca vazio", "Em dia aberto, o setor tem pelo menos uma pessoa trabalhando.", "setores"),
        new RuleInfo(RuleCodes.AusenciaNaoEFolga, RuleLevel.Sistema, "Ausência não é folga", "Férias, licenças e afastamentos nunca são convertidos em folga.", "colaboradores"),
        new RuleInfo(RuleCodes.DiaFechado, RuleLevel.Sistema, "Dia sem expediente", "Em feriado sem expediente ou dia fechado ninguém trabalha.", "politicas"),
        new RuleInfo(RuleCodes.TurnoDoGrupo, RuleLevel.Sistema, "Turno do grupo", "De segunda a sábado a pessoa trabalha no turno do seu grupo no mês; domingo é turno único.", "turnos-grupos"),
        new RuleInfo(RuleCodes.CoberturaTurno, RuleLevel.Politica, "Cobertura mínima do turno", "Cada turno tem pelo menos a quantidade mínima configurada de pessoas trabalhando.", "turnos-grupos"),
        new RuleInfo(RuleCodes.EquilibrioTurnos, RuleLevel.Politica, "Equilíbrio de folgas entre turnos", "Num mesmo dia, as folgas se distribuem entre os turnos proporcionalmente às pessoas disponíveis.", "politicas"),
        new RuleInfo(RuleCodes.DiasConsecutivos, RuleLevel.Politica, "Dias seguidos de trabalho", "Ninguém trabalha mais dias seguidos do que o limite configurado, inclusive na virada de semana.", "politicas"),
        new RuleInfo(RuleCodes.DomingosSeguidos, RuleLevel.Politica, "Domingos seguidos", "Ninguém trabalha mais domingos seguidos do que o limite configurado.", "politicas"),
        new RuleInfo(RuleCodes.RodizioDominical, RuleLevel.Politica, "Rodízio de equipes dominicais", "Uma equipe só volta ao domingo depois que todas as outras trabalharam.", "turnos-grupos"),
        new RuleInfo(RuleCodes.ParNaoFolgamJuntos, RuleLevel.Politica, "Não folgam no mesmo dia", "As duas pessoas nunca folgam no mesmo dia.", "colaboradores"),
        new RuleInfo(RuleCodes.ParTurnosDiferentes, RuleLevel.Politica, "Não trabalham no mesmo turno", "As duas pessoas nunca trabalham no mesmo turno no mesmo dia.", "colaboradores"),
        new RuleInfo(RuleCodes.ParTrabalhamJuntas, RuleLevel.Politica, "Trabalham juntas", "As duas pessoas trabalham e folgam nos mesmos dias, no mesmo turno.", "colaboradores"),
        new RuleInfo(RuleCodes.FeriadoEquipeReduzida, RuleLevel.Politica, "Feriado com equipe reduzida", "No feriado com equipe reduzida, trabalha exatamente a quantidade configurada.", "politicas"),
        new RuleInfo(RuleCodes.FeriasSimultaneas, RuleLevel.Politica, "Férias simultâneas", "O setor não tem mais pessoas de férias ao mesmo tempo do que o limite.", "setores"),
        new RuleInfo(RuleCodes.AlteracaoAdmin, RuleLevel.Politica, "Alteração do administrador", "Uma célula alterada pelo administrador é uma ordem e é mantida.", "gerar"),
        new RuleInfo(RuleCodes.AjusteSimulado, RuleLevel.Politica, "Ajuste simulado", "Quantidade exata pedida na simulação para o setor naquele dia.", "gerar"),
        new RuleInfo(RuleCodes.DiasSeguidosAcimaPreferido, RuleLevel.Preferencia, "Dias seguidos acima do preferido", "O motor evita passar do número preferido de dias seguidos; só passa (até o limite máximo) quando não há outra forma de fechar a escala, e avisa.", "politicas"),
    }.ToDictionary(r => r.Code);

    public static IReadOnlyCollection<RuleInfo> All => Rules.Values;

    public static RuleInfo? Find(string code) => Rules.GetValueOrDefault(code);

    public static RuleLevel LevelOf(string code) => Rules.TryGetValue(code, out var r) ? r.Level : RuleLevel.Politica;

    /// <summary>Só regras de nível 2 do catálogo admitem exceção; códigos de diagnóstico (CONFIGURACAO etc.) não.</summary>
    public static bool IsAuthorizable(string code) => Rules.TryGetValue(code, out var r) && r.Level == RuleLevel.Politica;
}
