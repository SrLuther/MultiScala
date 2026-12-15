namespace MultiScala.Desktop;

internal sealed class HelpForm : Form
{
    private static readonly (string Title, string Content)[] Topics =
    [
        ("🏁  Como começar",
"""
FLUXO BÁSICO PARA CRIAR SUA PRIMEIRA ESCALA

1. Cadastre ao menos um Setor (aba "Setores").
2. Cadastre os Colaboradores vinculados a esse setor (aba "Colaboradores").
3. Opcionalmente organize-os em Grupos para controlar lotação mínima/máxima e sincronizar folgas (aba "Grupos").
4. Se necessário configure Regras de escala para dias em que a demanda é diferente — por exemplo domingos com menos trabalhadores (aba "Regras de escala").
5. Acesse a aba "Escalas", selecione o mês e setor e clique em "Gerar rascunho".
6. Revise o rascunho gerado. Dê duplo clique em um dia para alternar manualmente entre trabalho e folga.
7. Clique em "Validar" para checar inconsistências. Resolva os alertas críticos antes de publicar.
8. Clique em "Publicar" para tornar a escala oficial.

DICA: você não precisa preencher tudo para começar. Um setor, alguns colaboradores e um clique em "Gerar" já produzem uma escala funcional 5×2.
"""),

        ("🏢  Setores",
"""
O QUE É UM SETOR
Representa uma divisão da empresa (ex.: Caixa, Recepção, Estoque). Cada colaborador pertence a um setor, e as escalas são geradas por setor.

CAMPOS
• Nome — identificação livre do setor.
• Jornada padrão (horas/semana) — base de cálculo de horas para todos os colaboradores do setor que não tenham jornada própria. Ex.: 44 h/semana = 2 640 min.

COMO USAR
Adicione setores antes de cadastrar colaboradores. Um colaborador sem setor não aparece na geração de escalas.

BOTÕES
• Adicionar — abre formulário de novo setor.
• Editar — altera o setor selecionado na lista.
• Excluir — remove o setor. Só é possível se não houver colaboradores vinculados.
"""),

        ("👥  Grupos",
"""
O QUE É UM GRUPO
Grupos organizam colaboradores de um setor para controle de lotação e, opcionalmente, sincronização de folgas.

CAMPOS
• Nome — ex.: "Turno A", "Caixa 1".
• Setor — a qual setor o grupo pertence.
• Mínimo / Máximo de pessoas — quantas pessoas do grupo devem trabalhar simultaneamente. O gerador respeita esses limites ao distribuir as folgas.
• Jornada semanal — se diferente da padrão do setor, define a jornada específica do grupo.
• Turno principal / alternativo — turno que o grupo cumpre. Com "Alternar turnos a cada mês", o grupo alterna entre o principal (meses ímpares) e o alternativo (meses pares).
• Escala sincronizada ✔ — quando marcado, todos os colaboradores do grupo recebem SEMPRE os mesmos dias de folga. Use quando uma equipe precisa folgar junta (ex.: um supervisor e seus assistentes). Sem essa opção, o gerador distribui as folgas individualmente.

SUBGRUPOS
Dentro de um grupo você pode criar subgrupos para segmentar ainda mais a lotação.

BOTÕES
• Novo grupo / Editar / Excluir — gerenciam grupos.
• Subgrupos — abre o painel de subgrupos do grupo selecionado.
"""),

        ("🧑‍💼  Colaboradores",
"""
O QUE É UM COLABORADOR
Cada pessoa que aparece na escala. Deve estar vinculada a um setor ativo.

CAMPOS PRINCIPAIS
• Nome — nome que aparece na escala.
• Setor — define em qual escala o colaborador aparece.
• Grupo / Subgrupo — opcional; organiza o colaborador dentro de grupos de lotação.
• Início / Fim do vínculo — período em que a pessoa trabalha na empresa. Fora desse intervalo ela não aparece na escala.
• Jornada semanal — se diferente do grupo/setor, define horas individuais.
• Ativo — colaboradores inativos não aparecem em novas escalas, mas o histórico é preservado.

ABA "RESTRIÇÕES"
Permite configurar regras entre dois colaboradores:
• Trabalhar sempre juntos (mesmo folga) — útil quando dois funcionários precisam folgar juntos.
• Nunca folgar no mesmo dia — garante que pelo menos um dos dois sempre trabalhe.

NOTA: a opção "Escala sincronizada" no Grupo é mais prática para grupos inteiros; "Trabalhar sempre juntos" é para pares específicos.

BOTÕES
• Adicionar / Editar / Desativar / Reativar — gerenciam o cadastro.
• Histórico — mostra as escalas publicadas em que o colaborador aparece.
"""),

        ("📅  Escalas",
"""
O QUE É UMA ESCALA
Tabela mensal que define, para cada colaborador, se trabalha ou folga em cada dia do mês.

COMO GERAR
1. Selecione o mês e o setor no topo da aba.
2. Clique em "Gerar rascunho". O sistema calcula automaticamente as folgas respeitando o regime 5×2 (5 dias de trabalho, 2 de folga por semana), lotação dos grupos e restrições.
3. Um rascunho aparece na grade. Dê duplo clique em qualquer célula para alternar manualmente trabalho ↔ folga.

VALIDAR
Clique em "Validar" para checar problemas:
• Vermelhos (críticos) — impedem a publicação (ex.: alguém com 3 folgas numa semana).
• Amarelos (avisos) — não impedem, mas merecem atenção.

PUBLICAR
Clique em "Publicar" para tornar a escala oficial. Uma escala publicada é visível na consulta pública via QR code / link. Só é possível publicar com zero erros críticos.

FECHAR RASCUNHO
Rascunhos abertos bloqueiam a criação de um novo para o mesmo mês e setor. Clique em "Fechar" para arquivá-lo sem publicar.

GRADE
• Células verdes = trabalho.
• Células cinzas = folga.
• Siglas coloridas = ausência (férias, licença etc.) sobreposta ao turno.
"""),

        ("📐  Regras de escala (folgas)",
"""
O QUE SÃO REGRAS DE FOLGA
Definem quantos colaboradores do grupo devem trabalhar (ou folgar) em dias e horários específicos. O gerador usa essas regras ao distribuir as folgas semanais.

ABA "FOLGAS POR DIA"
Cada linha define:
• Grupo — qual grupo é afetado.
• Dia da semana — ex.: Domingo.
• Mínimo de trabalhadores / Máximo de trabalhadores — quantas pessoas do grupo devem estar em serviço nesse dia.
• Horário (início / fim) — se a regra vale só para parte do dia.

EXEMPLO PRÁTICO
"Aos domingos o grupo Caixa deve ter no mínimo 1 e no máximo 2 pessoas trabalhando."
→ O gerador distribui as folgas para que nunca haja mais do que 2 pessoas do Caixa trabalhando aos domingos.

ABA "FOLGA RETROATIVA"
Configura um colaborador para manter o padrão histórico de folga (ex.: quem sempre folga na segunda continua folhando na segunda mesmo depois de trocas). Útil para evitar que o gerador "quebre" um padrão estabelecido.
"""),

        ("🏖️  Férias e ocorrências",
"""
O QUE SÃO OCORRÊNCIAS
Registros de ausências programadas: férias, licenças médicas, afastamentos, etc. Aparecem como siglas coloridas na escala publicada (ex.: "FO" = Folga extra, "LM" = Licença Médica).

CAMPOS
• Colaborador — quem está ausente.
• Categoria — tipo da ocorrência (ex.: Férias coletivas, Licença paternidade). A lista completa fica na aba "Códigos de validação".
• Data inicial / final — período da ausência.
• Visível na consulta pública — se marcado, a sigla aparece para qualquer pessoa que consulte a escala pelo link/QR.

COMO FUNCIONA NA ESCALA
Quando uma ocorrência cobre um dia já publicado, a sigla é sobreposta ao dia normalmente. O status de trabalho/folga original da escala não é alterado; a ocorrência é apenas informativa.
"""),

        ("🗓️  Feriados",
"""
O QUE SÃO FERIADOS
Datas em que o funcionamento é diferente do normal. Podem ou não permitir trabalho, e podem ter horário reduzido.

CAMPOS
• Data — dia do feriado.
• Nome — ex.: "Natal", "Aniversário da cidade".
• Trabalho permitido — se desmarcado, ninguém pode trabalhar nesse dia e o gerador não escalará ninguém.
• Mínimo / Máximo de trabalhadores — quantas pessoas devem trabalhar nesse dia se o trabalho for permitido.
• Horário especial — início, fim e intervalo diferentes do padrão.

IMPACTO NA GERAÇÃO
O gerador respeita automaticamente os feriados cadastrados ao criar o rascunho do mês.
"""),

        ("🕐  Turnos",
"""
O QUE É UM TURNO
Define o horário padrão de trabalho (ex.: 08:00–17:00 com 1 h de intervalo). Associado a um grupo, determina o horário que aparece na escala publicada.

CAMPOS
• Nome — identificação livre (ex.: "Manhã", "Noite").
• Hora início / fim — horário do turno.
• Intervalo (minutos) — tempo de almoço/descanso.

COMO USAR
1. Cadastre turnos na aba Master (somente usuário Master).
2. Associe o turno ao grupo desejado (aba Grupos → campo "Turno principal").
3. Para grupos que alternam horário a cada mês, configure também o "Turno alternativo".
"""),

        ("📡  Consulta pública (QR / link)",
"""
O QUE É A CONSULTA PÚBLICA
Um servidor local embutido no MultiScala permite que qualquer pessoa na mesma rede (Wi-Fi da empresa, por exemplo) consulte a escala do mês pelo navegador, sem precisar instalar nada.

COMO FUNCIONA
1. Na aba "Versão e atualizações" (ou no cabeçalho da janela) você encontra o endereço IP e porta do servidor.
2. Um QR code é exibido para facilitar o acesso por celular.
3. A pessoa acessa a URL no navegador e vê a escala publicada mais recente.

O QUE APARECE PARA O PÚBLICO
• Apenas escalas com status "publicado".
• Nomes dos colaboradores, dias de trabalho e folga, siglas de ocorrências marcadas como públicas.
• Nenhuma informação administrativa (senhas, configurações, dados pessoais além do nome).

CONFIGURAÇÕES DE REDE
Na aba de rede você pode definir a porta, restringir o acesso a IPs específicos e ativar/desativar o servidor.
"""),

        ("❓  Dúvidas frequentes",
"""
POR QUE O GERADOR NÃO RESPEITA O PADRÃO DE FOLGA DO MEU COLABORADOR?
O gerador calcula semana a semana. Se você quiser manter um padrão fixo (ex.: sempre folgar na segunda), use "Folga retroativa" (aba Regras de escala) para o colaborador.

POR QUE DOIS COLABORADORES NÃO FOLGAM JUNTOS MESMO SENDO DO MESMO GRUPO?
O grupo por si só não sincroniza as folgas — ele controla apenas lotação. Para que todos do grupo folgem juntos, marque a opção "Escala sincronizada" no cadastro do grupo.

POSSO TER DOIS RASCUNHOS ABERTOS AO MESMO TEMPO PARA O MESMO MÊS?
Não. Feche ou publique o rascunho atual antes de gerar um novo para o mesmo mês e setor.

COMO CORRIGIR UM DIA ESPECÍFICO APÓS GERAR?
Dê duplo clique no dia na grade do rascunho para alternar manualmente entre trabalho e folga.

A ESCALA FOI GERADA MAS FICOU COM ERROS DE VALIDAÇÃO. E AGORA?
Erros amarelos são avisos — você pode publicar assim mesmo. Erros vermelhos impedem a publicação. Corrija os dias sinalizados (duplo clique) e revalide.

O QR CODE NÃO FUNCIONA NO CELULAR.
Verifique se o celular está na mesma rede Wi-Fi que o computador com o MultiScala. Firewalls do Windows podem bloquear a porta do servidor — verifique nas configurações de rede do sistema.

COMO EXCLUIR UMA ESCALA PUBLICADA?
Escalas publicadas não podem ser excluídas pela interface padrão; isso preserva o histórico. Para corrigi-la, gere uma nova proposta a partir da escala publicada.
"""),
    ];

    internal HelpForm()
    {
        Text = "Ajuda — MultiScala";
        Size = new Size(900, 620);
        MinimumSize = new Size(640, 440);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(245, 247, 250);
        Font = new Font("Segoe UI", 9.5f);

        var list = new ListBox
        {
            Dock = DockStyle.Left,
            Width = 210,
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(235, 238, 243),
            Font = new Font("Segoe UI", 9.5f),
            ItemHeight = 28,
            DrawMode = DrawMode.OwnerDrawFixed,
        };
        list.DrawItem += (_, e) =>
        {
            e.DrawBackground();
            var selected = (e.State & DrawItemState.Selected) != 0;
            using var brush = new SolidBrush(selected ? Color.FromArgb(42, 100, 190) : list.BackColor);
            e.Graphics.FillRectangle(brush, e.Bounds);
            using var textBrush = new SolidBrush(selected ? Color.White : Color.FromArgb(40, 50, 65));
            if (e.Index >= 0 && e.Index < Topics.Length)
                e.Graphics.DrawString(Topics[e.Index].Title, e.Font ?? list.Font, textBrush, e.Bounds.X + 10, e.Bounds.Y + 6);
        };
        foreach (var (title, _) in Topics) list.Items.Add(title);

        var content = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(245, 247, 250),
            Font = new Font("Segoe UI", 10f),
            ScrollBars = RichTextBoxScrollBars.Vertical,
            Padding = new Padding(16),
        };

        var separator = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Color.FromArgb(210, 215, 225) };

        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= Topics.Length) return;
            var (title, body) = Topics[list.SelectedIndex];
            content.Clear();
            content.SelectionFont = new Font("Segoe UI", 13f, FontStyle.Bold);
            content.SelectionColor = Color.FromArgb(30, 60, 110);
            var cleanTitle = string.Concat(title.SkipWhile(c => !char.IsLetter(c))).TrimStart();
            content.AppendText(cleanTitle + "\n\n");
            content.SelectionFont = new Font("Segoe UI", 10f);
            content.SelectionColor = Color.FromArgb(40, 50, 65);
            content.AppendText(body.Trim());
        };

        var closeBtn = new Button
        {
            Text = "Fechar",
            Dock = DockStyle.Bottom,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(42, 100, 190),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
        };
        closeBtn.FlatAppearance.BorderSize = 0;
        closeBtn.Click += (_, _) => Close();

        Controls.Add(content);
        Controls.Add(separator);
        Controls.Add(list);
        Controls.Add(closeBtn);

        list.SelectedIndex = 0;
    }
}
