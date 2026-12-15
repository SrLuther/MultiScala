# Registro de alteraÃ§Ãµes

Este arquivo registra mudanÃ§as reais; funcionalidades planejadas ou dependentes de ambiente permanecem em pendÃªncias. A versÃ£o segue SemVer e sua Ãºnica fonte Ã© [`Directory.Build.props`](./Directory.Build.props).

## [Não lançado] - Reconstrução do motor (prévia)

### Adicionado
- `MultiScala.Data`: banco novo (esquema v1, `%LOCALAPPDATA%\MultiScala\v2\multiscala-v2.db`), auditoria administrativa, backup verificado com `integrity_check` e `ScheduleRequestBuilder` (continuidade a partir da escala publicada do mês anterior). Testes em `tests/MultiScala.Data.Tests`.
- `MultiScala.Planner`: aplicativo de avaliação (WinForms) com painel de pendências, regras do sistema, políticas, cadastros, turnos/grupos e geração de escala. Depende do motor e do validador, ainda em construção: fluxos que os chamam não foram validados de ponta a ponta.

## [0.4.0-dev] - 2026-12-15

### Adicionado
- Tabela sunday_groups e coluna employees.sunday_group_id: grupos dominicais completamente independentes dos grupos operacionais (schema v18)
- Endpoints GET/POST/PUT/DELETE /api/sunday-groups para gestão de grupos dominicais
- Aba Grupos reestruturada no Desktop: 3 sub-abas (Atribuições, Grupos operacionais, Grupos dominicais)
- Tabela de Atribuições com colunas independentes Grupo Operacional e Grupo Dominical por colaborador, com commit automático ao selecionar

### Corrigido
- DataGridViewTimeEditingControl: construtor alterado de internal para public, corrigindo MissingMethodException ao editar colunas de horário
- ValidateConfiguredShift() (versão com throw): removida dos caminhos de geração e edição de rascunho; turno sem horário configurado não bloqueia mais a operação

### Preservado
- Todos os endpoints existentes, funcionalidades, escalas publicadas e dados históricos
- Mecanismo existente de subgroups.sync_sunday coexiste com o novo sunday_group_id
## [0.3.0-rc2] - 2026-12-15
### Corrigido
- GeraÃ§Ã£o de rascunho nÃ£o lanÃ§a mais exceÃ§Ã£o quando turno nÃ£o possui horÃ¡rio configurado para uma data bloqueada
- RodÃ­zio estrito de domingo usa melhor esforÃ§o em vez de abortar a geraÃ§Ã£o
- Encoding corrompido em mensagens de erro de feriado no AppStore.cs

### Melhorado
- Painel de validaÃ§Ã£o: erros e avisos unificados com diferenciaÃ§Ã£o visual
- MÃ©tricas por colaborador em formato mais legÃ­vel

## [NÃ£o lanÃ§ado] â€” 0.3.0

### Adicionado
- DiÃ¡logo de conflito mais informativo quando o motor falha por turno nÃ£o configurado: exibe a mensagem original de diagnÃ³stico, um parÃ¡grafo explicativo e o botÃ£o **Ir para Regras de escala** que navega diretamente para a aba correspondente.
- Mensagens de validaÃ§Ã£o traduzidas para portuguÃªs: termos tÃ©cnicos em inglÃªs como `EMPLOYEE RELATIONSHIP`, `insufficient_staffing`, `sunday_staffing` e `5x2_violation` sÃ£o substituÃ­dos por rÃ³tulos legÃ­veis nos painÃ©is de erros e avisos.
- Grade de escalas com linhas alternadas: fundo azul-claro suave (par: `#F5F8FC`, Ã­mpar: `#EDF1F8`) em todas as cÃ©lulas de dados, sem alterar os marcadores de conflito e indicadores de domingo.
- Escala sincronizada nos grupos: nova opÃ§Ã£o "Manter sempre juntos na escala" no cadastro de grupo (schema v16). Quando ativada, todos os colaboradores do grupo compartilham os mesmos dias de folga â€” o solver os coloca automaticamente no mesmo componente union-find, sem precisar configurar restriÃ§Ãµes individuais.
- Ãrea de ajuda integrada: botÃ£o "? Ajuda" na barra superior do painel abre janela com 11 tÃ³picos â€” Como comeÃ§ar, Setores, Grupos, Colaboradores, Escalas, Regras de escala, FÃ©rias e ocorrÃªncias, Feriados, Turnos, Consulta pÃºblica e DÃºvidas frequentes.

### Corrigido
- EdiÃ§Ã£o manual de cÃ©lula nÃ£o bloqueia mais quando o turno (ex: ABE/ABERTURA) nÃ£o possui horÃ¡rio configurado para o dia da semana da cÃ©lula (ex: domingo). O duplo clique alterna trabalho/folga usando `TargetWorkMinutesPerShift` como minutagem provisÃ³ria; o horÃ¡rio do turno pode ser configurado depois. Corrigido tanto em `UpdateEntry` (geraÃ§Ã£o) quanto em `UpdateScheduleEntry` (ediÃ§Ã£o manual pelo usuÃ¡rio).
- Feriados configurados como "sem expediente" nÃ£o exigem mais cobertura de dimensionamento regular: o solver jÃ¡ forÃ§ava `off` para todos os colaboradores nessas datas; o validador tambÃ©m ignora regras de dimensionamento diÃ¡rio, domingo e grupos quando `nonWorkingHolidays.Contains(day)`.
- Dimensionamento insuficiente de domingo (`sunday_staffing_shortage`, `sunday_staffing_excess` e `daily_staffing_shortage`/`shift_staffing_shortage` em domingos) rebaixado de `error` para `warning`, permitindo publicaÃ§Ã£o quando o administrador editou manualmente e aceita a situaÃ§Ã£o. Erros que continuam como `error` e bloqueiam publicaÃ§Ã£o: violaÃ§Ãµes 5Ã—2, colaborador indisponÃ­vel escalado, restriÃ§Ã£o obrigatÃ³ria violada, feriado fechado com colaborador escalado.
- DiÃ¡logo de ediÃ§Ã£o de grupo: altura mÃ¡xima aumentada de 620 para 860 px e linha de botÃµes com altura fixa de 56 px, impedindo que o botÃ£o Salvar fique fora da Ã¡rea visÃ­vel quando hÃ¡ muitos campos.

### Adicionado
- Regras de feriado por setor alÃ©m do escopo global: ativar/desativar preservando histÃ³rico, data/nome/classificaÃ§Ã£o operacional, trabalho permitido, mÃ­nimo/mÃ¡ximo de equipe e horÃ¡rio especial; a polÃ­tica efetiva Ã© congelada por escala e projetada com seguranÃ§a para consulta pÃºblica e PDF. ClassificaÃ§Ãµes nÃ£o inferem obrigaÃ§Ãµes legais.
- Horas, efeito no rodÃ­zio e observaÃ§Ã£o pÃºblica de ocorrÃªncias agora sÃ£o aplicados/registrados em snapshots da escala; somente anotaÃ§Ãµes explicitamente pÃºblicas podem aparecer na consulta/PDF.
- Campos de jornada contratual e vigÃªncia de vÃ­nculo por colaborador, precedÃªncia de horas e exceÃ§Ãµes por data para mÃ©tricas proporcionais, sem reescrever os turnos congelados.
- Rotas Master de inspeÃ§Ã£o prÃ©via e troca segura de banco existente, com validaÃ§Ã£o sem escrita, auditoria no banco anterior, invalidaÃ§Ã£o de sessÃµes e rollback de configuraÃ§Ã£o quando a troca falha.
- Consulta pÃºblica responsiva com margem de 10 px, layout mÃ³vel sem rolagem horizontal global, matriz internamente rolÃ¡vel, coluna compacta do colaborador e indicaÃ§Ã£o visual segura de feriados.
- CorreÃ§Ã£o da allowlist do listener pÃºblico: `public-enhancements.css` agora Ã© servido no aplicativo empacotado. Testes de polÃ­tica e HTTP cobrem o asset sem liberar rotas administrativas; a pÃ¡gina publicada foi conferida no navegador em tamanhos desktop e mÃ³vel.
- VerificaÃ§Ã£o de espaÃ§o antes de buscar/descompactar updates e histÃ³rico local de tentativas sem URLs, caminhos absolutos ou mensagens de exceÃ§Ã£o.
- InventÃ¡rio Master inclui os caminhos esperados de configuraÃ§Ã£o de rede e histÃ³rico de atualizaÃ§Ã£o, mesmo quando ainda nÃ£o existem, e informa erro em vez de inventar o caminho do banco se a configuraÃ§Ã£o estiver ilegÃ­vel.
- MigraÃ§Ã£o SQLite v14 acrescenta `occurrence_abbreviation` e `occurrence_color` em `schedule_entries`; a abreviaÃ§Ã£o e a cor da categoria de ausÃªncia agora sÃ£o capturadas na geraÃ§Ã£o/cÃ³pia de escala e exibidas como badges coloridos na pÃ¡gina de consulta pÃºblica (calendÃ¡rio e matriz). Entradas anteriores recebem backfill via join com `absence_categories`.
- Feriados sem expediente (complemento seÃ§Ã£o 8): o gerador de escalas agora forÃ§a `status='off'` para todos os colaboradores em dias de feriado sem expediente. Feriados coincidentes com a folga retroativa contam como um dos dois descansos ordinÃ¡rios (seÃ§Ã£o 8.1); feriados nÃ£o coincidentes sÃ£o adicionados como descanso extra alÃ©m dos dois ordinÃ¡rios (seÃ§Ã£o 8.2).
- Arquivo `LICENSE` (MIT) adicionado Ã  raiz do projeto.
- MigraÃ§Ã£o SQLite v15: atualiza as 29 categorias de ausÃªncia predefinidas para cores distintas por tipo (folga ordinÃ¡ria/compensatÃ³ria/especial em azul, fÃ©rias em verde, licenÃ§as em rosa/roxo, afastamentos mÃ©dicos em vermelho, obrigaÃ§Ãµes cÃ­vicas em Ã¢mbar/esmeralda, outros/legados em cinza/aÃ§o). Novos bancos recebem as cores diretamente; bancos existentes sÃ£o migrados para v15 ao abrir.
- SeÃ§Ã£o 11 â€” geraÃ§Ã£o por melhor esforÃ§o: trÃªs pontos de falha que anteriormente lanÃ§avam exceÃ§Ã£o (impossibilidade do solver semanal, impossibilidade de satisfazer dimensionamento mÃ­nimo no loop pÃ³s-solver, e validaÃ§Ã£o de regras incompatÃ­veis apÃ³s a inserÃ§Ã£o) foram substituÃ­dos por comportamento de continuaÃ§Ã£o; o gerador persiste o melhor rascunho disponÃ­vel, o validador expÃµe as violaÃ§Ãµes quando o administrador abre o rascunho, e a publicaÃ§Ã£o permanece protegida pela validaÃ§Ã£o completa em `PublishSchedule`.
- A migraÃ§Ã£o SQLite mais recente Ã© v15.
- BotÃ£o **RESOLUÃ‡ÃƒO DE CONFLITOS** na tela de escalas: valida primeiro as regras configuradas, informa explicitamente quando nÃ£o hÃ¡ conflito, e quando hÃ¡ conflitos cria um rascunho independente, exibindo os problemas de origem, a validaÃ§Ã£o candidata e as cÃ©lulas alteradas antes de abrir. A aÃ§Ã£o nÃ£o altera a origem nem publica; se as regras forem incompatÃ­veis, o solver explica a falha e nÃ£o persiste proposta parcial.
- EdiÃ§Ãµes manuais passam a ser Ã¢ncoras distintas de bloqueios administrativos. A prÃ³xima proposta preserva a escolha manual e minimiza mudanÃ§as no restante; a interface identifica a Ã¢ncora e oferece liberÃ¡-la ou convertÃª-la em bloqueio explÃ­cito. Apenas o bloqueio explÃ­cito pode ser exceÃ§Ã£o pontual Ã  regra de folga retroativa.
- MigraÃ§Ã£o SQLite v10 aditiva acrescenta o estado de Ã¢ncora manual sem alterar marcaÃ§Ãµes e bloqueios existentes; fixtures v9â†’v10 confirmam a preservaÃ§Ã£o. A folga retroativa tambÃ©m ganhou atalho direto, rÃ³tulos claros para dia inicial/semana-Ã¢ncora e exemplo de datas.
- A folga retroativa ficou mais fÃ¡cil de localizar por um atalho direto em Regras de escala; a grade agora diz explicitamente primeira folga e semana-Ã¢ncora de domingo, com exemplo de data inicial e do recuo na semana seguinte.
- O menu de troca de turno da escala agora identifica corretamente os dias escolhidos na grade semanal, inclusive quando uma regra vale para vÃ¡rios dias; previne a exceÃ§Ã£o por referÃªncia Ã  coluna antiga `day`.
- A grade **HorÃ¡rios por turno e dia** permite selecionar vÃ¡rios dias da semana para o mesmo ID, nome, inÃ­cio, pausa e fim; ao salvar, cada dia Ã© persistido como regra compatÃ­vel com o formato existente. HorÃ¡rios idÃªnticos jÃ¡ cadastrados aparecem agrupados ao carregar, sem alterar as configuraÃ§Ãµes armazenadas.
- A administraÃ§Ã£o de colaboradores oferece **Remover do quadro** (desativaÃ§Ã£o lÃ³gica que preserva escalas e marcaÃ§Ãµes histÃ³ricas) e **Reativar selecionado** para permitir a participaÃ§Ã£o em novas escalas novamente, com confirmaÃ§Ã£o e retorno visÃ­vel.
- Regras de folga por dia aceitam mÃ­nimo e mÃ¡ximo (mÃ­nimo igual ao mÃ¡ximo define quantidade exata), escopo opcional por turno e limite mÃ¡ximo zero; validaÃ§Ã£o e geraÃ§Ã£o aplicam os limites, incluindo ediÃ§Ã£o manual e semanas completas, e deixam explÃ­citos os conflitos impossÃ­veis.
- Painel 5Ã—2 mostra o total de descansos em cada semana completa contra a meta de duas por colaborador (por exemplo, 12 para uma escala com seis pessoas). A guia de regras agora indica as opÃ§Ãµes de folga diÃ¡ria e retroativa; aÃ§Ãµes de escala ganharam explicaÃ§Ãµes acessÃ­veis e retorno de processamento/resultado/erro visÃ­vel tambÃ©m apÃ³s autenticaÃ§Ã£o. A aÃ§Ã£o de colaborador passou a se chamar â€œRemover do quadroâ€ e explica que desativa para novas escalas sem apagar registros histÃ³ricos.
- ConfiguraÃ§Ã£o individual (com replicaÃ§Ã£o coletiva na grade administrativa) da Folga Retroativa: dia inicial, semana Ã¢ncora iniciada no domingo e vigÃªncia inclusiva opcional. O solver ancora o dia regressivo na referÃªncia sem reiniciar entre meses/anos, mantÃ©m essa data como uma das duas folgas semanais e preserva exceÃ§Ãµes pontuais explicitamente bloqueadas; validaÃ§Ã£o sinaliza divergÃªncia manual desbloqueada.
- MigraÃ§Ã£o SQLite v9 aditiva para persistir as referÃªncias retroativas individuais, preservando dados e escalas existentes; API administrativa auditada oferece leitura, upsert e remoÃ§Ã£o. Backup/restore consulta uma constante de versÃ£o compartilhada para aceitar o esquema atual e continuar rejeitando esquemas futuros.
- Dimensionamento recorrente por dia da semana, alÃ©m das regras por data: cada regra aceita exatamente um seletor (data ou dia da semana), escopos existentes, mÃ­nimo e mÃ¡ximo; geraÃ§Ã£o, remanejamento e validaÃ§Ã£o consideram regras recorrentes cumulativamente.
- RodÃ­zio estrito de domingos configurÃ¡vel na administraÃ§Ã£o: define a equipe dominical exata, prioriza participantes com menos domingos publicados no setor, respeita ausÃªncias e bloqueios, preserva o histÃ³rico entre perÃ­odos publicados e valida ordem/quantidade; rascunhos nÃ£o avanÃ§am o ciclo.

- CatÃ¡logo administrativo pesquisÃ¡vel de validaÃ§Ãµes com cÃ³digos estÃ¡veis E001â€“E023 e A001â€“A005, explicaÃ§Ãµes em portuguÃªs (regra, causas, impacto e sugestÃµes) e mensagens administrativas que nÃ£o expÃµem identificadores internos do motor. CÃ³digos ainda nÃ£o catalogados recebem identificador genÃ©rico, sem exibir o nome tÃ©cnico.
- QR Code local da consulta pÃºblica sempre visÃ­vel no cabeÃ§alho ao lado do endereÃ§o, copiar/abrir e estado do servidor; clique para ampliar. A verificaÃ§Ã£o periÃ³dica confirma o listener pÃºblico e remove o endereÃ§o/QR quando o servidor fica indisponÃ­vel, alÃ©m de atualizar a URL quando a interface de rede muda.

- Requisito complementar do motor preservado integralmente em `documentos/AprimoramentoMotorEscalas.md`; polÃ­tica permanente de testes direcionados documentada em `AGENTS.md` e `docs/TESTING.md`.
- Complemento operacional e visual preservado integralmente em `documentos/Complemento Operacional e Visual.md`, com rastreabilidade explÃ­cita das partes implementadas, parciais e pendentes; o escopo integral ainda nÃ£o estÃ¡ concluÃ­do.
- Cadastro de vÃ¡rios turnos por dia, horÃ¡rios e exceÃ§Ãµes identificados por turno, vÃ­nculo de turno base/alternativo em grupos e inversÃ£o mensal por paridade. O dimensionamento por data passou a aceitar escopo por setor/grupo/subgrupo/turno, mÃ­nimo e mÃ¡ximo (iguais para quantidade exata); cÃ©lula de trabalho pode receber remanejamento pontual sem alterar a associaÃ§Ã£o permanente do grupo.
- MigraÃ§Ã£o SQLite v8 aditiva para associar turno Ã s marcaÃ§Ãµes existentes; os registros legados recebem o turno padrÃ£o e preservam os snapshots anteriores.
- Limites semanais mÃ¡ximos de colaboradores em folga por dia da semana, opcionais e escopados por setor/grupo/subgrupo. O limite zero proÃ­be folgas no dia; configuraÃ§Ã£o ausente mantÃ©m compatibilidade. GeraÃ§Ã£o e validaÃ§Ã£o apÃ³s ediÃ§Ã£o aplicam a regra como restriÃ§Ã£o obrigatÃ³ria; conflitos impossÃ­veis nÃ£o deixam rascunho parcial.
- CatÃ¡logo de ausÃªncias com categorias predefinidas e CRUD de categorias adicionais; formulÃ¡rios de FÃ©rias e ocorrÃªncias permitem vincular categoria, sigla/cor/descriÃ§Ã£o, bloqueio de trabalho, contagem como folga ordinÃ¡ria, visibilidade e notas separadas. A nota administrativa Ã© protegida e nÃ£o integra projeÃ§Ãµes pÃºblicas/PDF. Categorias podem ser desativadas sem apagar histÃ³rico, e uma ligaÃ§Ã£o jÃ¡ existente continua editÃ¡vel.
- MigraÃ§Ã£o SQLite v8 aditiva: cria catÃ¡logo, referÃªncias/snapshot de categoria e nota administrativa privada para ocorrÃªncias existentes. Categorias customizadas que bloqueiam trabalho sÃ£o aplicadas Ã  disponibilidade; `countsAsOrdinaryDayOff` Ã© aplicado como folga obrigatÃ³ria.
- As opÃ§Ãµes de contabilizar horas, afetar rodÃ­zio e exibir observaÃ§Ã£o de ocorrÃªncia publicamente sÃ£o aplicadas na geraÃ§Ã£o/mÃ©tricas ou projeÃ§Ã£o conforme configuradas, com snapshots imutÃ¡veis por escala; a nota administrativa privada nÃ£o Ã© projetada.
- Parte do complemento de regras operacionais foi implementada, incluindo o rodÃ­zio dominical estrito e a Folga Retroativa individual integrada ao cadastro, interface, persistÃªncia e solver. Ciclos independentes por sÃ¡bado/outros dias, regras de feriados/ausÃªncias mais avanÃ§adas, consulta visual de previsÃµes e sugestÃµes de conflito continuam incompletos.

- ImportaÃ§Ã£o local e autenticada do catÃ¡logo de feriados nacionais por ano: inclui somente datas ausentes, preserva qualquer registro existente na data, marca novos itens como nÃ£o permitindo trabalho (editÃ¡vel) e informa contagens de adicionados/ignorados.

- Painel de validaÃ§Ã£o com quatro Ã¡reas de resumo, unificando erros e avisos com contadores separados e cores distintas; a faixa inferior de detalhes e as mÃ©tricas permanecem visÃ­veis abaixo da grade.
- Logo do projeto convertida em Ã­cone nativo do executÃ¡vel e da janela desktop, incluindo a identidade exibida na barra de tarefas do Windows.
- CÃ©lulas de rascunho podem ser bloqueadas/desbloqueadas pela interface; uma nova proposta pode partir de um rascunho sem alterÃ¡-lo, preservando os estados trabalho/folga das cÃ©lulas bloqueadas.

- Matrizes pÃºblica e administrativa usam sÃ­mbolos circulares acessÃ­veis para trabalho/folga; domingos recebem destaque amarelo, linhas administrativas alternadas e conflitos de validaÃ§Ã£o sÃ£o marcados em vermelho por cÃ©lula/data.
- Colunas de grupo e subgrupo na tabela de colaboradores; salvamento aguarda o carregamento de opÃ§Ãµes dependentes de setor/grupo. Tabela de grupos lista os subgrupos cadastrados.
- InicializaÃ§Ã£o limitada dos controles de data compartilhados por feriados e fÃ©rias/ocorrÃªncias para evitar valores fora do intervalo aceito.

- SoluÃ§Ã£o .NET 10 com API local, desktop WinForms nativo, infraestrutura, helper de atualizaÃ§Ã£o, utilitÃ¡rio de release e smoke harnesses incluÃ­dos na soluÃ§Ã£o.
- VersÃ£o de projeto centralizada em `MultiScalaVersion`; endpoints informam versÃ£o do assembly e workflow de tag compara com a propriedade central.
- MigraÃ§Ã£o SQLite atÃ© schema v8; a migraÃ§Ã£o v6 amplia os tipos de relaÃ§Ã£o entre colaboradores sem perder relaÃ§Ãµes v1â€“v5 jÃ¡ cadastradas.
- Grupos/subgrupos, configuraÃ§Ãµes de turnos e exceÃ§Ãµes, snapshots horÃ¡rios, disponibilidade, feriados, demanda por data e restriÃ§Ãµes entre colaboradores persistidos localmente.
- GeraÃ§Ã£o de escala 5Ã—2 com validaÃ§Ã£o estrutural, mÃ©tricas de minutos e limites/demandas configurados; conflito impossÃ­vel evita persistir rascunho invÃ¡lido.
- RelaÃ§Ã£o explÃ­cita para impedir que duas pessoas compartilhem o mesmo dia de folga; busca de combinaÃ§Ãµes semanais com limite de 250.000 nÃ³s e diagnÃ³stico quando as regras nÃ£o admitem soluÃ§Ã£o.
- RodÃ­zio estrito de domingos configurÃ¡vel na administraÃ§Ã£o: define a equipe dominical exata, prioriza participantes com menos domingos publicados no setor, respeita ausÃªncias e bloqueios, preserva o histÃ³rico entre perÃ­odos publicados e valida ordem/quantidade; rascunhos nÃ£o avanÃ§am o ciclo.
- Interface desktop de administraÃ§Ã£o e pÃ¡gina web pÃºblica isolada, com consultas somente de escalas publicadas.
- Janela de configuraÃ§Ã£o de relaÃ§Ãµes entre colaboradores para listar, incluir e remover regras de trabalho conjunto e de folgas nÃ£o coincidentes.
- Painel Master de contas administrativas, identidade/logomarca, auditoria, backup/verificaÃ§Ã£o/restauraÃ§Ã£o com confirmaÃ§Ã£o de uso Ãºnico, backup prÃ©vio e invalidaÃ§Ã£o de sessÃµes.
- ExportaÃ§Ã£o administrativa PDF de matriz/calendÃ¡rio com prÃ©via marcada, logo empresarial opcional, nomes longos em linhas seguras e horÃ¡rios completos fora das cÃ©lulas compactas.
- Painel de rede/QR offline e diagnÃ³stico/gestÃ£o explÃ­cita do Firewall com escopo limitado ao executÃ¡vel, TCP, perfil Privado e sub-rede local.
- Cliente de atualizaÃ§Ã£o que verifica manifesto assinado ECDSA/SHA-256, hashes, compatibilidade, staging seguro e helper transacional com preservaÃ§Ã£o e rollback.
- CI e empacotamento Windows x64; fluxo separado e manual para preparar um **draft** de release, nÃ£o uma publicaÃ§Ã£o automÃ¡tica.
- DocumentaÃ§Ã£o de limites trabalhistas com fontes oficiais e dependÃªncia de atividade, localidade, CCT/ACT e revisÃ£o qualificada.

### Corrigido

- EdiÃ§Ãµes manuais de trabalho/folga ou turno em cÃ©lulas de rascunho agora ficam bloqueadas como Ã¢ncoras da prÃ³xima proposta. Ao reorganizar, o solver preserva os estados do rascunho de origem sempre que as regras permitirem, minimizando as demais alteraÃ§Ãµes; a proposta continua separada e nÃ£o altera o rascunho original. A cÃ©lula pode ser desbloqueada explicitamente antes de uma nova ediÃ§Ã£o ou para permitir sua mudanÃ§a em propostas futuras.
- Ã‚ncora de ediÃ§Ã£o manual (`isManualAnchor`) e bloqueio explÃ­cito administrativo (`isLocked`) agora tÃªm estados independentes: a proposta preserva qualquer um dos dois sem confundi-los. Uma ediÃ§Ã£o manual que substitua a folga retroativa continua apontando conflito; somente o bloqueio explÃ­cito do administrador registra uma exceÃ§Ã£o pontual. MigraÃ§Ã£o SQLite v10 adiciona a marca de Ã¢ncora sem regravar escalas existentes.
- Feriado configurado sem expediente agora exige cobertura igual a zero: a geraÃ§Ã£o e validaÃ§Ã£o ignoram demandas regulares por data, meta dominical, limites de grupo/subgrupo e limite mÃ¡ximo de folgas nesse dia. Fechamentos nÃ£o violam restriÃ§Ãµes de folga individual compartilhada; no 5Ã—2 contam como descanso semanal, mas sÃ£o excluÃ­dos da mÃ©trica de folgas ordinÃ¡rias. A mÃ©trica compatÃ­vel `HolidaysWorked` conta apenas trabalho efetivo em datas de feriado. Feriados com trabalho permitido mantÃªm as regras regulares; trabalho em feriado sem expediente continua invÃ¡lido.
- CorreÃ§Ã£o de inicializaÃ§Ã£o pÃ³s-login: a aba de cÃ³digos de validaÃ§Ã£o nÃ£o indexa a primeira linha enquanto a grade ainda estÃ¡ sem linhas vinculadas; a seleÃ§Ã£o agora aguarda linhas disponÃ­veis. Build e publish passaram; confirmaÃ§Ã£o apÃ³s autenticaÃ§Ã£o ainda depende de teste prÃ¡tico.
- CalendÃ¡rio pÃºblico deixa de anexar a palavra â€œDOMINGOâ€ ao nÃºmero do dia; a grade mantÃ©m largura alinhada e as tabelas largas rolam dentro do prÃ³prio quadro sem alargar a pÃ¡gina.
- OperaÃ§Ãµes exclusivas do Master agora retornam HTTP 403 para administradores; antes, a ausÃªncia de esquema `Forbid` convertia a negaÃ§Ã£o em HTTP 500.
- Upload de logomarca rejeita tipos nÃ£o suportados e PNG/JPEG estruturalmente truncados; payloads vÃ¡lidos sÃ£o lidos sem expor caminho local.
- GeraÃ§Ã£o usa ordem estÃ¡vel por nome/ID em vez de GUID aleatÃ³rio, removendo variaÃ§Ã£o do fixture de cobertura mÃ­nima por grupo/subgrupo.
- Busca semanal de folgas e localizaÃ§Ã£o de componentes agora sÃ£o iterativas, sem profundidade recursiva proporcional ao quadro de colaboradores. A geraÃ§Ã£o verifica o cancelamento da requisiÃ§Ã£o e a transaÃ§Ã£o descarta o rascunho ainda nÃ£o confirmado; teste isolado com 3.000 colaboradores verifica cancelamento sem persistÃªncia parcial.
- Staging de atualizaÃ§Ã£o nÃ£o reutiliza mais um `HttpClient` descartado; a aÃ§Ã£o cria um cliente prÃ³prio e falha fechada quando a trust key nÃ£o estÃ¡ configurada.
- Aba Master de versÃ£o/atualizaÃ§Ã£o expÃµe a versÃ£o do assembly e o changelog embutido, com nomes acessÃ­veis e informaÃ§Ã£o explÃ­cita do estado da trust key.
- Tela de escalas nÃ£o abre mais automaticamente a primeira escala: a seleÃ§Ã£o e o comando **Abrir escala** agora tÃªm estados/mensagens explÃ­citos; cabeÃ§alhos da matriz mostram o dia do mÃªs e a abreviaÃ§Ã£o do dia da semana com maior largura.

### ValidaÃ§Ãµes realizadas nesta revisÃ£o

- `dotnet build MultiScala.sln --configuration Release`: passou com 0 avisos e 0 erros.
- Smoke da API passou apÃ³s integrar os testes de feriados e do rodÃ­zio estrito, incluindo persistÃªncia HTTP da configuraÃ§Ã£o, ausÃªncias que nÃ£o consomem a vez, continuidade por publicaÃ§Ãµes sucessivas e rascunhos sem avanÃ§o de histÃ³rico.
- Smoke de backup/PDF: 11 verificaÃ§Ãµes passaram, incluindo verificaÃ§Ã£o de integridade, restore com snapshot prÃ©vio, schema futuro incompatÃ­vel, logo PNG, nomes longos e PDFs.
- Smoke de atualizaÃ§Ã£o/rede: 27 verificaÃ§Ãµes passaram, incluindo assinatura e rejeiÃ§Ã£o de manifesto adulterado, staging/hash, release inexistente, QR local, confirmaÃ§Ã£o e escopo Firewall por runner falso. TambÃ©m cobrem rejeiÃ§Ã£o de pacote, rollback pÃ³s-swap e inicializaÃ§Ã£o bem-sucedida apÃ³s atualizaÃ§Ã£o/migraÃ§Ã£o com fixtures temporÃ¡rias; isso nÃ£o substitui a execuÃ§Ã£o de uma atualizaÃ§Ã£o em VM Windows.
- Pacote desktop, servidor e helper foram publicados como win-x64 self-contained/single-file para avaliaÃ§Ã£o local; o ZIP contÃ©m 36 entradas e possui SHA-256 em sidecar.
- ExecuÃ§Ã£o do pacote local confirmou janela desktop presente/respondendo, processo servidor ativo, `/api/status` 200 na porta administrativa e `/public/` 200 na pÃºblica; status e raiz administrativos retornam 404 no listener pÃºblico. Isso nÃ£o comprova a qualidade visual ou o fluxo de interaÃ§Ã£o da janela.
- `dotnet format MultiScala.sln --verify-no-changes --no-restore`: passou apÃ³s corrigir formataÃ§Ã£o em duas alteraÃ§Ãµes de cÃ³digo.
- `dotnet build MultiScala.sln --configuration Release --no-restore -m:1`: passou apÃ³s integrar feriados, rodÃ­zio dominical estrito e marcas de validaÃ§Ã£o; 0 avisos e 0 erros.
- O relato posterior de fechamento ao gerar escala nÃ£o foi reproduzido; nÃ£o hÃ¡ evento fatal associado ao horÃ¡rio informado. O teste de cancelamento/robustez Ã© evidÃªncia de resiliÃªncia, nÃ£o prova da causa especÃ­fica.
- A inspeÃ§Ã£o visual automatizada da janela ficou pendente porque o canal nativo de controle de janelas nÃ£o estava disponÃ­vel; isso nÃ£o impede o teste de processo/HTTP, mas nÃ£o comprova layout visual.
- O publish self-contained/single-file com `IncludeNativeLibrariesForSelfExtract` no helper nÃ£o prova instalaÃ§Ã£o ou rollback em mÃ¡quina destino.
- Consulta read-only Ã  lista GitHub Releases: vazia. Nenhuma release foi criada ou publicada.

### Limites ainda abertos

- A chave pÃºblica de confianÃ§a para updates permanece placeholder e falha fechado; a chave privada de produÃ§Ã£o deve ser provisionada fora do repositÃ³rio como segredo protegido. NÃ£o hÃ¡ release para testar download de produÃ§Ã£o.
- O helper foi compilado/publicado, mas ciclo real de atualizaÃ§Ã£o, inicializaÃ§Ã£o nova e rollback ainda nÃ£o foi executado em VM Windows descartÃ¡vel.
- Nenhuma regra de Firewall foi alterada; o harness usa runner falso. Comportamento admin/UAC real ainda requer validaÃ§Ã£o em ambiente Windows de QA.
- Acesso LAN a partir de segundo dispositivo, extraÃ§Ã£o e execuÃ§Ã£o em mÃ¡quina limpa, ciclo visual completo do desktop e inspeÃ§Ã£o visual/ impressÃ£o dos PDFs continuam pendentes.
- Alertas trabalhistas sÃ£o consultivos e nÃ£o certificam conformidade. Dependem de atividade, municÃ­pio/estado, instrumentos CCT/ACT e exceÃ§Ãµes; nenhuma avaliaÃ§Ã£o jurÃ­dica profissional foi realizada.
- A matriz de rastreabilidade contÃ©m os critÃ©rios atÃ´micos do prompt, seus owners, evidÃªncias, estado, mÃ©todo e percentual de aderÃªncia comprovada; consulte [REQUIREMENTS_TRACEABILITY.md](./docs/REQUIREMENTS_TRACEABILITY.md).

