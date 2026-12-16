namespace MultiScala.Planner;

/// <summary>
/// Explicações mostradas na área "Como funciona" das páginas: o que cada configuração faz, com exemplos práticos.
/// Os textos descrevem o comportamento do motor conforme docs/motor/REGRAS_FORMAIS.md.
/// </summary>
internal static class HelpTexts
{
    // ------------------------------------------------------------------ Políticas da empresa

    public static readonly (string Item, string Text)[] Policies =
    [
        ("Feriado ou dia sem expediente é um descanso a mais",
            "Vale para os dias em que a loja (ou o setor) não abre: feriados marcados como \"sem expediente\" e dias fechados.\n\n" +
            "LIGADO: o dia fechado não conta como folga. A pessoa continua tendo as 2 folgas normais da semana, e o feriado vem a mais.\n" +
            "Exemplo: feriado numa quarta-feira com a loja fechada. Na semana, a pessoa fica sem trabalhar na quarta (feriado) e em mais 2 dias (suas folgas) — trabalha 4 dias.\n" +
            "Exceção: se o feriado cair exatamente no dia da folga retroativa da pessoa, ele vale como a retroativa. Ela fica com mais 1 folga na semana e trabalha 5 dias.\n\n" +
            "DESLIGADO: o dia fechado conta como uma das 2 folgas da semana.\n" +
            "Exemplo: mesmo feriado na quarta. A pessoa fica sem trabalhar na quarta e em só mais 1 dia (que precisa ser a folga retroativa dela) — trabalha 5 dias.\n" +
            "Atenção: desligado, numa semana com feriado todos ficam com uma única folga possível; se o domingo exigir um número exato de pessoas, a escala pode ficar impossível. O programa avisa antes de gerar."),
        ("Semana com férias, licença ou afastamento mantém as duas folgas",
            "Vale para a semana em que a pessoa sai ou volta de férias, licença ou afastamento (ausência só em parte da semana). Ausência nunca é contada como folga.\n\n" +
            "LIGADO: nos dias que sobram, a pessoa continua tendo 2 folgas.\n" +
            "Exemplo: férias de domingo a terça (3 dias). Sobram quarta a sábado (4 dias): 2 folgas e 2 dias de trabalho.\n\n" +
            "DESLIGADO: as folgas ficam proporcionais aos dias disponíveis.\n" +
            "Exemplos: 1 dia de ausência → continua com 2 folgas; de 2 a 5 dias de ausência → 1 folga; 6 dias de ausência → nenhuma folga.\n" +
            "No exemplo das férias de domingo a terça: 1 folga e 3 dias de trabalho."),
        ("Distribuir as folgas de forma equilibrada entre os turnos",
            "Vale de segunda a sábado, nos setores com mais de um turno. Num mesmo dia, as folgas são repartidas entre os turnos na proporção das pessoas disponíveis em cada um, para que um turno não fique esvaziado enquanto o outro está completo.\n\n" +
            "Exemplo: açougue com 3 pessoas na Abertura e 3 no Fechamento. Se 2 pessoas folgam na segunda-feira, sai 1 de cada turno — nunca as 2 da Abertura.\n" +
            "Com 1 folga no dia, ela pode ser de qualquer turno.\n\n" +
            "DESLIGADO: o programa só respeita a cobertura mínima de cada turno; as folgas podem se concentrar num turno."),
        ("Fazer rodízio entre as equipes de domingo",
            "Cada domingo trabalha a equipe da vez, na ordem cadastrada em \"Turnos e grupos\". Uma equipe só volta depois que todas as outras trabalharam. A quantidade de pessoas no domingo é a definida no setor.\n\n" +
            "Exemplo com 2 equipes de 3 pessoas e 3 pessoas por domingo: domingo 03 → Equipe 1; domingo 10 → Equipe 2; domingo 17 → Equipe 1; e assim por diante. Cada pessoa trabalha um domingo sim, um não.\n" +
            "Domingo com a loja fechada não conta: o próximo domingo aberto fica com a mesma equipe que estava na vez.\n" +
            "O rodízio continua de um mês para o outro: se a Equipe 1 fez o último domingo de dezembro, janeiro começa pela Equipe 2.\n" +
            "Se faltar gente na equipe da vez (férias, por exemplo, ou alguém que você tirou do domingo), o programa completa com pessoas de outra equipe e marca o domingo com contorno roxo na escala.\n\n" +
            "DESLIGADO: o programa escolhe quem trabalha em cada domingo, distribuindo os domingos de forma equilibrada entre as pessoas, sem seguir equipes."),
        ("Preferir no máximo N dias seguidos de trabalho",
            "O programa procura nunca deixar alguém trabalhar mais do que N dias seguidos (a contagem atravessa a semana e o mês). Só passa desse número — até o limite rígido abaixo — quando não existe outra forma de fechar a escala, e mostra um aviso com o nome e as datas.\n\n" +
            "Exemplo com preferido 6 e limite 7: a folga retroativa do Bruno cai na segunda 18 e, na semana seguinte, no sábado 30. Ele folga domingo 17 e segunda 18, trabalha de terça 19 a sábado 23 e ainda o domingo 24 (vez da equipe dele). A segunda 25 não pode ser folga porque outra pessoa do mesmo turno está de retroativa e o turno ficaria abaixo do mínimo. Resultado: 7 dias seguidos (19 a 25), com aviso.\n" +
            "Esse caso (a virada da retroativa de segunda para sábado) é o mais comum para passar do preferido."),
        ("Nunca passar de N dias seguidos de trabalho",
            "Limite rígido: nenhuma escala gerada ultrapassa esse número de dias seguidos, nem na virada de semana ou de mês (o programa considera os dias trabalhados no fim do mês anterior).\n\n" +
            "Exemplo: com limite 7, se a única forma de cobrir os turnos exigir 8 dias seguidos de alguém, o programa não gera a escala e mostra o conflito, dizendo o que pode ser ajustado.\n" +
            "O valor preferido precisa ser menor que este limite."),
        ("Limitar domingos seguidos de trabalho",
            "Ninguém trabalha mais do que N domingos seguidos. Domingo de folga, de ausência ou com a loja fechada zera a contagem. A contagem continua do mês anterior.\n\n" +
            "Exemplo com limite 2: quem trabalhou nos domingos 03 e 10 obrigatoriamente folga no domingo 17.\n" +
            "Com o rodízio de 2 equipes ligado, cada pessoa já trabalha um domingo sim, um não, e este limite quase nunca interfere; ele é útil quando o rodízio está desligado ou quando faltam pessoas e alguém cobre outra equipe."),
    ];

    /// <summary>Resumo de uma linha de cada política, para a dica ao passar o mouse.</summary>
    public static readonly string[] PolicyTips =
    [
        "Ligado: feriado/dia fechado vem além das 2 folgas da semana. Desligado: conta como uma das folgas.",
        "Ligado: quem tem ausência em parte da semana mantém 2 folgas nos dias que sobram. Desligado: folgas proporcionais.",
        "No mesmo dia, as folgas se dividem entre os turnos na proporção das pessoas de cada turno.",
        "Cada domingo trabalha a equipe da vez, na ordem cadastrada; uma equipe só volta depois das outras.",
        "O programa evita passar deste número de dias seguidos; só passa quando não há outra forma, e avisa.",
        "Limite que nenhuma escala ultrapassa. Se for impossível respeitar, a escala não é gerada.",
        "Ninguém trabalha mais do que este número de domingos seguidos.",
    ];

    // ------------------------------------------------------------------ Turnos e grupos

    public static readonly (string Item, string Text)[] Shifts =
    [
        ("O que é um turno",
            "É o horário de trabalho do setor de segunda a sábado, por exemplo \"Abertura\" e \"Fechamento\", ou \"Madrugada\", \"Manhã\" e \"Tarde\". O domingo tem turno único: quem trabalha no domingo não é separado por turno."),
        ("Cobertura mínima (pessoas)",
            "Quantas pessoas, no mínimo, precisam estar trabalhando naquele turno em cada dia de segunda a sábado. O programa nunca dá folga a ponto de o turno ficar abaixo desse número.\n\n" +
            "Exemplo: açougue com 3 pessoas na Abertura e cobertura mínima 2 → em cada dia, no máximo 1 pessoa da Abertura pode folgar. Se 2 pessoas da Abertura precisarem folgar no mesmo dia (por exemplo, as duas com folga retroativa nesse dia), a escala fica impossível e o programa avisa.\n" +
            "Com 4 pessoas e mínimo 2, até 2 podem folgar no mesmo dia."),
        ("Subir / Descer",
            "Muda só a ordem em que os turnos aparecem nas listas. Não muda nenhuma regra."),
    ];

    public static readonly (string Item, string Text)[] Groups =
    [
        ("O que é um grupo",
            "É um conjunto fixo de pessoas que trabalham sempre juntas no mesmo turno durante o mês. Cada colaborador pertence a um grupo (escolhido em \"Setores e colaboradores\"), e cada grupo recebe um turno por mês (veja \"Disposição dos grupos no mês\").\n\n" +
            "Exemplo: no açougue, o Grupo A (Ana, Bruno e Carla) fica na Abertura em janeiro, e o Grupo B (Daniel, Elisa e Fábio) no Fechamento.\n" +
            "Por que grupos e não pessoas soltas? Porque assim, quando os turnos trocam de um mês para o outro, o grupo inteiro troca junto, sem precisar reconfigurar pessoa por pessoa."),
        ("Quantos grupos criar",
            "Normalmente, um grupo por turno: 2 turnos → 2 grupos; 3 turnos → 3 grupos. Os grupos não precisam ter o mesmo número de pessoas, mas cada um precisa ter gente suficiente para a cobertura mínima do turno em que vai ficar, contando as folgas."),
    ];

    public static readonly (string Item, string Text)[] Alternation =
    [
        ("Fixa",
            "Cada grupo fica sempre no mesmo turno, mês após mês.\n" +
            "Exemplo: Grupo A sempre na Abertura e Grupo B sempre no Fechamento."),
        ("Rotativa",
            "A cada mês, os grupos passam para o próximo turno da \"ordem do rodízio\".\n" +
            "Exemplo com 2 turnos (Abertura → Fechamento): janeiro A=Abertura e B=Fechamento; fevereiro A=Fechamento e B=Abertura; março volta ao de janeiro.\n" +
            "Exemplo com 3 turnos (Madrugada → Manhã → Tarde): quem estava na Madrugada vai para a Manhã, quem estava na Manhã vai para a Tarde, e quem estava na Tarde volta para a Madrugada."),
        ("Ordem do rodízio entre os turnos",
            "Define para qual turno cada grupo vai no mês seguinte quando a alternância é rotativa. Use \"Subir turno\" e \"Descer turno\" para ajustar e depois \"Salvar alternância\". Na alternância fixa, a ordem não é usada."),
    ];

    public static readonly (string Item, string Text)[] Arrangement =
    [
        ("O que esta tabela mostra",
            "Em qual turno cada grupo trabalha no mês escolhido no topo da página. A escala desse mês usa a disposição salva aqui."),
        ("Sugerir disposição",
            "Calcula a disposição do mês pela alternância (fixa ou rotativa, a partir do mês anterior) e confere se cada turno terá gente suficiente em todos os dias, já descontando férias, ausências e folgas retroativas.\n\n" +
            "Se der certo, a sugestão aparece na tabela para você conferir e salvar.\n" +
            "Se algum turno ficar sem a cobertura mínima em algum dia, o programa mostra o problema e alternativas, como \"manter a disposição do mês anterior\" ou mudar uma pessoa de grupo. Nada é aplicado sozinho.\n\n" +
            "Exemplo: em fevereiro, com rotação, o Grupo A iria para o Fechamento; mas 2 pessoas do grupo estão de férias na mesma semana e o Fechamento precisa de 2. O programa avisa que, naquela semana, o turno ficaria com menos que o mínimo."),
        ("Ajuste manual e salvar",
            "Você pode escolher o turno de cada grupo direto na tabela. Depois clique em \"Salvar disposição do mês\". Mudar a disposição depois de gerar a escala exige gerar o rascunho de novo."),
    ];

    public static readonly (string Item, string Text)[] SundayTeams =
    [
        ("O que é uma equipe dominical",
            "É o grupo de pessoas que trabalha junto no domingo. É diferente do grupo de turno: alguém da Abertura e alguém do Fechamento podem estar na mesma equipe de domingo. Cada colaborador é colocado numa equipe em \"Setores e colaboradores\"."),
        ("Ordem (Subir / Descer)",
            "A ordem desta lista é a ordem do rodízio dos domingos (com a política \"Fazer rodízio entre as equipes de domingo\" ligada).\n\n" +
            "Exemplo com 3 equipes: domingo 03 → Equipe 1; domingo 10 → Equipe 2; domingo 17 → Equipe 3; domingo 24 → Equipe 1 de novo.\n" +
            "Com 2 equipes, cada pessoa trabalha um domingo sim, um não. Com 3 equipes, um domingo a cada três."),
        ("Quantas pessoas trabalham no domingo",
            "É o número definido no setor (\"Pessoas por domingo\", em \"Setores e colaboradores\"), sempre exato. O ideal é que cada equipe tenha pelo menos esse número de pessoas.\n" +
            "Exemplo: domingo com 3 pessoas e equipe de 4 → 3 dos 4 trabalham, e o programa reveza quem fica de fora. Equipe de 2 → as 2 trabalham e 1 pessoa de outra equipe completa, com contorno roxo na escala."),
        ("Domingo fechado e virada do mês",
            "Domingo com a loja fechada (feriado sem expediente) não conta no rodízio: o próximo domingo aberto fica com a equipe que estava na vez. O rodízio continua de um mês para o outro a partir da equipe que trabalhou no último domingo."),
    ];
}
