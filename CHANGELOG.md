# Registro de alterações

Este arquivo registra mudanças reais; funcionalidades planejadas ou dependentes de ambiente permanecem em pendências. A versão segue SemVer e sua única fonte é [`Directory.Build.props`](./Directory.Build.props).

## [1.1.0] - 2026-12-16

### Adicionado
- **Ajuste inicial** (botão na aba Gerar escala): antes da primeira escala, informe dia a dia como foram os últimos dias do mês anterior — Trabalho, Folga, Retroativa, Férias, Licença, Afastamento ou Ausência especial. Cobre a semana anterior à escala até o último dia do mês (ex.: 20/12 a 31/12 para janeiro/2027).
  - Os dias que aparecem na primeira semana da nova escala (ex.: 27/12 a 31/12) ficam exatamente como informados; férias e afastamentos viram ausências.
  - A semana anterior serve para a continuidade: dias seguidos já trabalhados, domingo trabalhado e equipe que fez o último domingo.
  - Dias deixados em "—" ficam livres para o motor. Atalhos: "Dias vazios = Trabalho", marcar várias células de uma vez e Delete para limpar.
  - Vale só enquanto o mês anterior não tem escala publicada no programa; depois, a escala publicada assume esse papel.
- Ao gerar a primeira escala sem ajuste inicial, o programa pergunta se você quer fazê-lo (Sim / Gerar sem ajuste / Cancelar), e o Painel mostra a pendência.
- Opção técnica `--captura-ajuste <arquivo.png>` para conferência visual da janela.

### Alterado
- Banco de dados no esquema 2 (tabela `InitialDays`). Bancos da 1.0.x são atualizados automaticamente ao abrir, com cópia de segurança verificada antes em `backups\`. Depois de atualizado, o banco não abre mais na 1.0.x.
- `docs/motor/REGRAS_FORMAIS.md` §1: origem dos dias antes do dia 1 e da continuidade.

### Observação
- Os dias informados seguem as mesmas regras dos demais (inclusive cobertura mínima por turno). Se a realidade informada não atingir o mínimo em algum dia, a conferência antes de gerar aponta o dia e a regra.

### Testes
- Dados 24/24 (novos: ajuste inicial vira células fixas, ausências e continuidade; complementa a situação inicial sem somar em dobro; é ignorado com mês anterior publicado; salvar substitui o intervalo e audita; migração do esquema 1 para o 2 com backup e sem perda de dados).
- Integração 3/3 (novo: primeira escala de janeiro gerada e aprovada pelo validador a partir do fim de dezembro informado, com uma pessoa de férias).
- Build Release sem avisos; `dotnet format --verify-no-changes` sem pendências; janela conferida por captura com uma cópia do banco em uso (migração aplicada na cópia). Motor e validador não mudaram.

## [1.0.2] - 2026-12-16

### Adicionado
- Áreas "Como funciona" ao lado das configurações de **Políticas** e de cada seção de **Turnos e grupos** (turnos do setor, grupos operacionais, alternância, disposição dos grupos no mês e equipes dominicais), explicando cada opção em detalhes e com exemplos práticos (nomes fictícios).
- Dicas (tooltips) ao passar o mouse sobre cada campo de Políticas.
- Crédito "Desenvolvido por Luciano Santos Costa" na barra de status.

### Testes
- Build sem avisos; `dotnet format --verify-no-changes` sem pendências; telas de Políticas e Turnos e grupos conferidas por captura; autoteste do executável publicado. Motor, validador e dados não mudaram (resultados da 1.0.0 continuam válidos).

## [1.0.1] - 2026-12-16

### Corrigido
- Janela "Como a empresa funciona neste dia?" (feriados): tinha altura fixa e cortava o campo "Vale para" e os botões Salvar/Cancelar. Agora se ajusta ao conteúdo (quantidade de setores, fonte e escala do Windows) e não deixa mais espaço vazio entre as opções.

### Adicionado
- Opção técnica `--captura-feriado <arquivo.png>` para conferência visual automatizada dessa janela.

### Testes
- Build sem avisos; `dotnet format --verify-no-changes` sem pendências; janela conferida por captura com uma cópia do banco em uso; autoteste do executável publicado aprovado. Motor, validador e dados não mudaram (resultados da 1.0.0 continuam válidos).

## [1.0.0] - 2026-12-16 — MultiScala Planner (novo motor de escalas)

Primeira versão estável do novo núcleo, aprovada pelo proprietário do projeto para uso. Reúne as prévias
0.5.0-dev.1 a dev.8 (detalhes abaixo).

### Incluído
- Motor CP-SAT (`MultiScala.Engine`) com regras formais em `docs/motor/REGRAS_FORMAIS.md`; validador independente (`MultiScala.Validation`) confere toda escala antes de publicar.
- Banco novo e limpo (`MultiScala.Data`, SQLite v1, auditoria), separado do banco do sistema antigo.
- Aplicativo `MultiScala.Planner` (Windows x64): painel de pendências, regras, políticas, setores e colaboradores, turnos e grupos, geração/edição/simulação/validação/publicação e PDF por setor; logos do MultiScala e da empresa; ícone próprio.
- Pacote portátil para máquinas sem internet: executável único com .NET, SQLite, OR-Tools e DLLs do Visual C++ (`tools/empacotar-planner.ps1`).

### Alterado
- Janela e barra de status sem as marcas de "prévia"/"versão de avaliação".
- `Directory.Build.props`: sufixo de pré-lançamento opcional (vazio = versão estável).

### Testes desta versão (executados em 16/12/2026)
- Build da solução (Debug e Release): 0 avisos, 0 erros; `dotnet format --verify-no-changes`: sem pendências (após aplicar o formatador).
- Motor 30/30, validador 96/96, dados 19/19, integração 2/2.
- Autoteste do executável publicado: aprovado (motor ótimo nos 3 setores fictícios, validador independente aprovou, PDF de amostra gerado); executável carrega OR-Tools e as DLLs do Visual C++ de dentro do próprio pacote.
- Sistema antigo: `Infrastructure.SmokeTests` e `Infrastructure.BackupSmokeTests` passam (este último tinha a versão "0.3.0" fixa no teste; passou a comparar com a versão real do produto). `Api.SmokeTests` e `RetroactiveRest.SmokeTests` falham — falhas já existentes, reproduzidas no commit inicial `6ecb7e0` sem nenhuma alteração desta reconstrução (motor antigo).
- Pendente: teste numa máquina Windows limpa, sem Visual C++ e sem internet.

### Limitações conhecidas
- O sistema antigo (`MultiScala.Desktop`/`MultiScala.Api`) continua no repositório e não foi integrado ao novo motor (Etapas 4–5); não há login, atualizador nem backup pela interface no Planner.
- Importador da tabela real dez/jan ainda não existe.
- O executável não tem assinatura digital (o Windows pode exibir o aviso do SmartScreen).

## [0.5.0-dev.8] - 2026-12-16 — Ícone do programa

### Adicionado
- Ícone do MultiScala no executável, na barra de título da janela e na barra de tarefas (`src/MultiScala.Planner/Assets/multiscala-planner.ico`, gerado a partir do ícone existente: logo completo nos tamanhos grandes, símbolo "MS" nos tamanhos de 16 a 32 px para ficar legível).

## [0.5.0-dev.7] - 2026-12-16 — Pacote para máquinas sem internet

### Adicionado
- `tools/empacotar-planner.ps1`: gera o pacote portátil com todas as dependências dentro de um único executável (o .NET, a interface, o SQLite, o OR-Tools e as DLLs do Visual C++ que o OR-Tools exige: `msvcp140`, `vcruntime140`, `vcruntime140_1`, da pasta oficial de redistribuíveis do Visual Studio), roda o autoteste e monta o ZIP com SHA-256.

### Corrigido
- O pacote dependia do "Visual C++ Redistributable" instalado no Windows: sem ele o motor não carregaria. Conferido que o executável passa a carregar as DLLs do Visual C++ de dentro do próprio pacote, mesmo com cópias presentes no Windows.

### Pendente
- Teste numa máquina Windows limpa (sem Visual C++ e sem internet) ainda não executado.

## [0.5.0-dev.6] - 2026-12-16 — Posição dos logos no PDF

### Alterado
- PDF: logo da empresa passa para a esquerda do cabeçalho (ao lado do nome da empresa) e o logo do MultiScala para a direita.

## [0.5.0-dev.5] - 2026-12-16 — Legendas

### Alterado
- Legendas da escala (tela e PDF) começam com letra maiúscula: Trabalho, Folga, Folga retroativa, Domingo, Férias, Licença, Afastamento, Ausência especial etc. Na tela, a legenda de ausências passa a explicar cada sigla.

## [0.5.0-dev.4] - 2026-12-16 — Logos com transparência

### Corrigido
- O logo do MultiScala (PNG sem fundo) aparecia num quadrado branco na faixa do topo: era convertido para JPEG. Agora a tela usa a imagem original com transparência; só o PDF (página branca) recebe a versão achatada em JPEG.
- O logo da empresa passa a ser guardado em PNG, mantendo a transparência na tela; a área do logo segue o fundo da faixa.

### Adicionado
- Opção técnica `--captura <arquivo.png>`: desenha a janela fora da tela num PNG e fecha (conferência visual automatizada, sem capturar a tela do usuário).

## [0.5.0-dev.3] - 2026-12-16 — Visual da escala e marcas

### Alterado
- Novo padrão visual da escala, igual na tela e no PDF: trabalho = bolinha verde, folga retroativa = bolinha vermelha clara, folga comum = bolinha vermelha escura; letras só nos casos específicos (X fechado, FF folga do feriado, FER/LIC/AFA/AUS); domingos sempre em amarelo alaranjado; linhas alternadas por colaborador.
- O turno do colaborador no mês passa para uma coluna "Turno" (antes ia em cada célula, como "T·F").
- Aba "Gerar escala": um calendário por setor, escolhido no novo campo "Setor".
- PDF: cabeçalho com o logo do MultiScala e o logo da empresa, mês, ano e setor em destaque; legenda com as bolinhas; coluna de nomes com cerca de metade da largura anterior.
- Faixa no topo da janela com as duas marcas: logo do MultiScala e a área do logo da empresa (clique para inserir ou trocar). O logo também pode ser escolhido ou removido em "Políticas da empresa"; fica guardado no banco, reduzido.

### Testes
- Autoteste do executável gera também um PDF de amostra (dados fictícios) ao lado do relatório, conferido visualmente; tela conferida por captura com uma cópia do banco de avaliação.

## [0.5.0-dev.2] - 2026-12-15 — Dias seguidos: preferido e máximo

### Alterado
- Política de dias seguidos de trabalho passa a ter dois valores: **preferido** (padrão 6) e **máximo** (padrão 7, limite rígido). O motor só passa do preferido quando não há outra forma de fechar a escala — caso típico: virada da folga retroativa de segunda para sábado — e avisa cada sequência acima do preferido (`DIAS_SEGUIDOS_ACIMA_PREFERIDO`, nível 3, não bloqueia a publicação). Especificação: `docs/motor/REGRAS_FORMAIS.md` §8 e §13.
- Aba "Políticas da empresa": campos "Preferir no máximo N dias seguidos" e "Nunca passar de N dias seguidos".

### Corrigido
- Botões "Ir para a aba" do Painel de pendências com o texto cortado.
- Feriado nacional duplicado (dados de exemplo gravavam o feriado com origem diferente da aba de políticas); o pedido ao motor também descarta dias especiais repetidos.
- Dados de exemplo criavam as duas equipes de domingo com a mesma ordem.

### Testes
- Motor 30/30 (3 novos: virada da retroativa impossível com limite 6, fecha com preferido 6/máximo 7 e avisa; cenário folgado não passa do preferido), validador 96/96, dados 19/19, integração 2/2.

## [0.5.0-dev.1] - 2026-12-15 — Reconstrução do motor (prévia de avaliação)

Versão de desenvolvimento, **não é release**. O sistema antigo (`MultiScala.exe` + `MultiScala.Server.exe`) continua no repositório sem alterações funcionais; a prévia nova é o `MultiScala.Planner.exe`.

### Adicionado
- `docs/motor/REGRAS_FORMAIS.md`: especificação formal das regras (níveis 1, 2 e 3), fonte única para motor e validador.
- `MultiScala.Scheduling.Contracts`: contrato fixo do motor (entrada, saída, diagnósticos estruturados) e catálogo de regras por nível.
- `MultiScala.Engine`: motor único com Google OR-Tools CP-SAT 9.15 (gerar, reotimizar após edição manual, simular), pré-verificação de configuração antes de gerar, diagnósticos que distinguem configuração impossível, tempo esgotado e falha interna, explicação de conflitos indicando qual política, se flexibilizada, permitiria a escala, e sugestão de alternância mensal de grupos com verificação de viabilidade.
- `MultiScala.Validation`: validador independente (escrito só a partir da especificação, sem ler o motor) que reconfere toda escala antes de publicar.
- `MultiScala.Data`: banco novo e limpo (esquema v1, `%LOCALAPPDATA%\MultiScala\v2\multiscala-v2.db`), auditoria administrativa, backup verificado com `integrity_check`, `ScheduleRequestBuilder` com continuidade a partir da escala publicada do mês anterior, dados fictícios de exemplo (açougue, frios, padaria).
- `MultiScala.Planner`: aplicativo de avaliação (WinForms) com painel de pendências, regras do sistema, políticas, setores e colaboradores, turnos e grupos, geração/edição/simulação/validação/publicação e PDF por setor. Opções `--demo`, `--banco <arquivo>` e `--autoteste <relatório>`.
- Testes: `MultiScala.Engine.Tests` (27 cenários da seção 9), `MultiScala.Validation.Tests` (96), `MultiScala.Data.Tests` (19), `MultiScala.Integration.Tests` (2, banco → motor → validador → publicação → mês seguinte).

### Decisões de regra registradas
- Feriado com equipe reduzida: quem não trabalha recebe "folga do feriado" (descanso a mais, fora das duas folgas), como no feriado sem expediente; se cair na retroativa, conta como ela.
- No rodízio dominical, a pessoa que o administrador tirou do domingo deixa de contar como disponível na equipe; o domingo é completado por outra equipe, com marcação de exceção formal.
- Folgas proporcionais em semana parcial (política desligada): fórmula provisória `arredondar(folgas × dias não ausentes / 7)` — pendência 12.1.

### Corrigido
- Acentos corrompidos (dupla codificação) neste arquivo.

### Pendente / não verificado
- Importador da tabela real dez/2026–jan/2027 (formato pendente, 12.2); cenário 9.1 com dados reais.
- Integração ao aplicativo antigo (servidor só em 127.0.0.1, remoção da página pública, QR, Firewall e horários; atualizador, autenticação Master e backup no novo app) — Etapas 4 e 5.
- Interface: os fluxos de clique (gerar, editar, simular, publicar, PDF) foram construídos, mas não exercitados por automação; o autoteste do pacote cobre banco → motor → validador.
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
- Geração de rascunho não lança mais exceção quando turno não possui horário configurado para uma data bloqueada
- Rodízio estrito de domingo usa melhor esforço em vez de abortar a geração
- Encoding corrompido em mensagens de erro de feriado no AppStore.cs

### Melhorado
- Painel de validação: erros e avisos unificados com diferenciação visual
- Métricas por colaborador em formato mais legível

## [Não lançado] — 0.3.0

### Adicionado
- Diálogo de conflito mais informativo quando o motor falha por turno não configurado: exibe a mensagem original de diagnóstico, um parágrafo explicativo e o botão **Ir para Regras de escala** que navega diretamente para a aba correspondente.
- Mensagens de validação traduzidas para português: termos técnicos em inglês como `EMPLOYEE RELATIONSHIP`, `insufficient_staffing`, `sunday_staffing` e `5x2_violation` são substituídos por rótulos legíveis nos painéis de erros e avisos.
- Grade de escalas com linhas alternadas: fundo azul-claro suave (par: `#F5F8FC`, ímpar: `#EDF1F8`) em todas as células de dados, sem alterar os marcadores de conflito e indicadores de domingo.
- Escala sincronizada nos grupos: nova opção "Manter sempre juntos na escala" no cadastro de grupo (schema v16). Quando ativada, todos os colaboradores do grupo compartilham os mesmos dias de folga — o solver os coloca automaticamente no mesmo componente union-find, sem precisar configurar restrições individuais.
- Área de ajuda integrada: botão "? Ajuda" na barra superior do painel abre janela com 11 tópicos — Como começar, Setores, Grupos, Colaboradores, Escalas, Regras de escala, Férias e ocorrências, Feriados, Turnos, Consulta pública e Dúvidas frequentes.

### Corrigido
- Edição manual de célula não bloqueia mais quando o turno (ex: ABE/ABERTURA) não possui horário configurado para o dia da semana da célula (ex: domingo). O duplo clique alterna trabalho/folga usando `TargetWorkMinutesPerShift` como minutagem provisória; o horário do turno pode ser configurado depois. Corrigido tanto em `UpdateEntry` (geração) quanto em `UpdateScheduleEntry` (edição manual pelo usuário).
- Feriados configurados como "sem expediente" não exigem mais cobertura de dimensionamento regular: o solver já forçava `off` para todos os colaboradores nessas datas; o validador também ignora regras de dimensionamento diário, domingo e grupos quando `nonWorkingHolidays.Contains(day)`.
- Dimensionamento insuficiente de domingo (`sunday_staffing_shortage`, `sunday_staffing_excess` e `daily_staffing_shortage`/`shift_staffing_shortage` em domingos) rebaixado de `error` para `warning`, permitindo publicação quando o administrador editou manualmente e aceita a situação. Erros que continuam como `error` e bloqueiam publicação: violações 5×2, colaborador indisponível escalado, restrição obrigatória violada, feriado fechado com colaborador escalado.
- Diálogo de edição de grupo: altura máxima aumentada de 620 para 860 px e linha de botões com altura fixa de 56 px, impedindo que o botão Salvar fique fora da área visível quando há muitos campos.

### Adicionado
- Regras de feriado por setor além do escopo global: ativar/desativar preservando histórico, data/nome/classificação operacional, trabalho permitido, mínimo/máximo de equipe e horário especial; a política efetiva é congelada por escala e projetada com segurança para consulta pública e PDF. Classificações não inferem obrigações legais.
- Horas, efeito no rodízio e observação pública de ocorrências agora são aplicados/registrados em snapshots da escala; somente anotações explicitamente públicas podem aparecer na consulta/PDF.
- Campos de jornada contratual e vigência de vínculo por colaborador, precedência de horas e exceções por data para métricas proporcionais, sem reescrever os turnos congelados.
- Rotas Master de inspeção prévia e troca segura de banco existente, com validação sem escrita, auditoria no banco anterior, invalidação de sessões e rollback de configuração quando a troca falha.
- Consulta pública responsiva com margem de 10 px, layout móvel sem rolagem horizontal global, matriz internamente rolável, coluna compacta do colaborador e indicação visual segura de feriados.
- Correção da allowlist do listener público: `public-enhancements.css` agora é servido no aplicativo empacotado. Testes de política e HTTP cobrem o asset sem liberar rotas administrativas; a página publicada foi conferida no navegador em tamanhos desktop e móvel.
- Verificação de espaço antes de buscar/descompactar updates e histórico local de tentativas sem URLs, caminhos absolutos ou mensagens de exceção.
- Inventário Master inclui os caminhos esperados de configuração de rede e histórico de atualização, mesmo quando ainda não existem, e informa erro em vez de inventar o caminho do banco se a configuração estiver ilegível.
- Migração SQLite v14 acrescenta `occurrence_abbreviation` e `occurrence_color` em `schedule_entries`; a abreviação e a cor da categoria de ausência agora são capturadas na geração/cópia de escala e exibidas como badges coloridos na página de consulta pública (calendário e matriz). Entradas anteriores recebem backfill via join com `absence_categories`.
- Feriados sem expediente (complemento seção 8): o gerador de escalas agora força `status='off'` para todos os colaboradores em dias de feriado sem expediente. Feriados coincidentes com a folga retroativa contam como um dos dois descansos ordinários (seção 8.1); feriados não coincidentes são adicionados como descanso extra além dos dois ordinários (seção 8.2).
- Arquivo `LICENSE` (MIT) adicionado à raiz do projeto.
- Migração SQLite v15: atualiza as 29 categorias de ausência predefinidas para cores distintas por tipo (folga ordinária/compensatória/especial em azul, férias em verde, licenças em rosa/roxo, afastamentos médicos em vermelho, obrigações cívicas em âmbar/esmeralda, outros/legados em cinza/aço). Novos bancos recebem as cores diretamente; bancos existentes são migrados para v15 ao abrir.
- Seção 11 — geração por melhor esforço: três pontos de falha que anteriormente lançavam exceção (impossibilidade do solver semanal, impossibilidade de satisfazer dimensionamento mínimo no loop pós-solver, e validação de regras incompatíveis após a inserção) foram substituídos por comportamento de continuação; o gerador persiste o melhor rascunho disponível, o validador expõe as violações quando o administrador abre o rascunho, e a publicação permanece protegida pela validação completa em `PublishSchedule`.
- A migração SQLite mais recente é v15.
- Botão **RESOLUÇÃO DE CONFLITOS** na tela de escalas: valida primeiro as regras configuradas, informa explicitamente quando não há conflito, e quando há conflitos cria um rascunho independente, exibindo os problemas de origem, a validação candidata e as células alteradas antes de abrir. A ação não altera a origem nem publica; se as regras forem incompatíveis, o solver explica a falha e não persiste proposta parcial.
- Edições manuais passam a ser âncoras distintas de bloqueios administrativos. A próxima proposta preserva a escolha manual e minimiza mudanças no restante; a interface identifica a âncora e oferece liberá-la ou convertê-la em bloqueio explícito. Apenas o bloqueio explícito pode ser exceção pontual à regra de folga retroativa.
- Migração SQLite v10 aditiva acrescenta o estado de âncora manual sem alterar marcações e bloqueios existentes; fixtures v9→v10 confirmam a preservação. A folga retroativa também ganhou atalho direto, rótulos claros para dia inicial/semana-âncora e exemplo de datas.
- A folga retroativa ficou mais fácil de localizar por um atalho direto em Regras de escala; a grade agora diz explicitamente primeira folga e semana-âncora de domingo, com exemplo de data inicial e do recuo na semana seguinte.
- O menu de troca de turno da escala agora identifica corretamente os dias escolhidos na grade semanal, inclusive quando uma regra vale para vários dias; previne a exceção por referência à coluna antiga `day`.
- A grade **Horários por turno e dia** permite selecionar vários dias da semana para o mesmo ID, nome, início, pausa e fim; ao salvar, cada dia é persistido como regra compatível com o formato existente. Horários idênticos já cadastrados aparecem agrupados ao carregar, sem alterar as configurações armazenadas.
- A administração de colaboradores oferece **Remover do quadro** (desativação lógica que preserva escalas e marcações históricas) e **Reativar selecionado** para permitir a participação em novas escalas novamente, com confirmação e retorno visível.
- Regras de folga por dia aceitam mínimo e máximo (mínimo igual ao máximo define quantidade exata), escopo opcional por turno e limite máximo zero; validação e geração aplicam os limites, incluindo edição manual e semanas completas, e deixam explícitos os conflitos impossíveis.
- Painel 5×2 mostra o total de descansos em cada semana completa contra a meta de duas por colaborador (por exemplo, 12 para uma escala com seis pessoas). A guia de regras agora indica as opções de folga diária e retroativa; ações de escala ganharam explicações acessíveis e retorno de processamento/resultado/erro visível também após autenticação. A ação de colaborador passou a se chamar “Remover do quadro” e explica que desativa para novas escalas sem apagar registros históricos.
- Configuração individual (com replicação coletiva na grade administrativa) da Folga Retroativa: dia inicial, semana âncora iniciada no domingo e vigência inclusiva opcional. O solver ancora o dia regressivo na referência sem reiniciar entre meses/anos, mantém essa data como uma das duas folgas semanais e preserva exceções pontuais explicitamente bloqueadas; validação sinaliza divergência manual desbloqueada.
- Migração SQLite v9 aditiva para persistir as referências retroativas individuais, preservando dados e escalas existentes; API administrativa auditada oferece leitura, upsert e remoção. Backup/restore consulta uma constante de versão compartilhada para aceitar o esquema atual e continuar rejeitando esquemas futuros.
- Dimensionamento recorrente por dia da semana, além das regras por data: cada regra aceita exatamente um seletor (data ou dia da semana), escopos existentes, mínimo e máximo; geração, remanejamento e validação consideram regras recorrentes cumulativamente.
- Rodízio estrito de domingos configurável na administração: define a equipe dominical exata, prioriza participantes com menos domingos publicados no setor, respeita ausências e bloqueios, preserva o histórico entre períodos publicados e valida ordem/quantidade; rascunhos não avançam o ciclo.

- Catálogo administrativo pesquisável de validações com códigos estáveis E001–E023 e A001–A005, explicações em português (regra, causas, impacto e sugestões) e mensagens administrativas que não expõem identificadores internos do motor. Códigos ainda não catalogados recebem identificador genérico, sem exibir o nome técnico.
- QR Code local da consulta pública sempre visível no cabeçalho ao lado do endereço, copiar/abrir e estado do servidor; clique para ampliar. A verificação periódica confirma o listener público e remove o endereço/QR quando o servidor fica indisponível, além de atualizar a URL quando a interface de rede muda.

- Requisito complementar do motor preservado integralmente em `documentos/AprimoramentoMotorEscalas.md`; política permanente de testes direcionados documentada em `AGENTS.md` e `docs/TESTING.md`.
- Complemento operacional e visual preservado integralmente em `documentos/Complemento Operacional e Visual.md`, com rastreabilidade explícita das partes implementadas, parciais e pendentes; o escopo integral ainda não está concluído.
- Cadastro de vários turnos por dia, horários e exceções identificados por turno, vínculo de turno base/alternativo em grupos e inversão mensal por paridade. O dimensionamento por data passou a aceitar escopo por setor/grupo/subgrupo/turno, mínimo e máximo (iguais para quantidade exata); célula de trabalho pode receber remanejamento pontual sem alterar a associação permanente do grupo.
- Migração SQLite v8 aditiva para associar turno às marcações existentes; os registros legados recebem o turno padrão e preservam os snapshots anteriores.
- Limites semanais máximos de colaboradores em folga por dia da semana, opcionais e escopados por setor/grupo/subgrupo. O limite zero proíbe folgas no dia; configuração ausente mantém compatibilidade. Geração e validação após edição aplicam a regra como restrição obrigatória; conflitos impossíveis não deixam rascunho parcial.
- Catálogo de ausências com categorias predefinidas e CRUD de categorias adicionais; formulários de Férias e ocorrências permitem vincular categoria, sigla/cor/descrição, bloqueio de trabalho, contagem como folga ordinária, visibilidade e notas separadas. A nota administrativa é protegida e não integra projeções públicas/PDF. Categorias podem ser desativadas sem apagar histórico, e uma ligação já existente continua editável.
- Migração SQLite v8 aditiva: cria catálogo, referências/snapshot de categoria e nota administrativa privada para ocorrências existentes. Categorias customizadas que bloqueiam trabalho são aplicadas à disponibilidade; `countsAsOrdinaryDayOff` é aplicado como folga obrigatória.
- As opções de contabilizar horas, afetar rodízio e exibir observação de ocorrência publicamente são aplicadas na geração/métricas ou projeção conforme configuradas, com snapshots imutáveis por escala; a nota administrativa privada não é projetada.
- Parte do complemento de regras operacionais foi implementada, incluindo o rodízio dominical estrito e a Folga Retroativa individual integrada ao cadastro, interface, persistência e solver. Ciclos independentes por sábado/outros dias, regras de feriados/ausências mais avançadas, consulta visual de previsões e sugestões de conflito continuam incompletos.

- Importação local e autenticada do catálogo de feriados nacionais por ano: inclui somente datas ausentes, preserva qualquer registro existente na data, marca novos itens como não permitindo trabalho (editável) e informa contagens de adicionados/ignorados.

- Painel de validação com quatro áreas de resumo, unificando erros e avisos com contadores separados e cores distintas; a faixa inferior de detalhes e as métricas permanecem visíveis abaixo da grade.
- Logo do projeto convertida em ícone nativo do executável e da janela desktop, incluindo a identidade exibida na barra de tarefas do Windows.
- Células de rascunho podem ser bloqueadas/desbloqueadas pela interface; uma nova proposta pode partir de um rascunho sem alterá-lo, preservando os estados trabalho/folga das células bloqueadas.

- Matrizes pública e administrativa usam símbolos circulares acessíveis para trabalho/folga; domingos recebem destaque amarelo, linhas administrativas alternadas e conflitos de validação são marcados em vermelho por célula/data.
- Colunas de grupo e subgrupo na tabela de colaboradores; salvamento aguarda o carregamento de opções dependentes de setor/grupo. Tabela de grupos lista os subgrupos cadastrados.
- Inicialização limitada dos controles de data compartilhados por feriados e férias/ocorrências para evitar valores fora do intervalo aceito.

- Solução .NET 10 com API local, desktop WinForms nativo, infraestrutura, helper de atualização, utilitário de release e smoke harnesses incluídos na solução.
- Versão de projeto centralizada em `MultiScalaVersion`; endpoints informam versão do assembly e workflow de tag compara com a propriedade central.
- Migração SQLite até schema v8; a migração v6 amplia os tipos de relação entre colaboradores sem perder relações v1–v5 já cadastradas.
- Grupos/subgrupos, configurações de turnos e exceções, snapshots horários, disponibilidade, feriados, demanda por data e restrições entre colaboradores persistidos localmente.
- Geração de escala 5×2 com validação estrutural, métricas de minutos e limites/demandas configurados; conflito impossível evita persistir rascunho inválido.
- Relação explícita para impedir que duas pessoas compartilhem o mesmo dia de folga; busca de combinações semanais com limite de 250.000 nós e diagnóstico quando as regras não admitem solução.
- Rodízio estrito de domingos configurável na administração: define a equipe dominical exata, prioriza participantes com menos domingos publicados no setor, respeita ausências e bloqueios, preserva o histórico entre períodos publicados e valida ordem/quantidade; rascunhos não avançam o ciclo.
- Interface desktop de administração e página web pública isolada, com consultas somente de escalas publicadas.
- Janela de configuração de relações entre colaboradores para listar, incluir e remover regras de trabalho conjunto e de folgas não coincidentes.
- Painel Master de contas administrativas, identidade/logomarca, auditoria, backup/verificação/restauração com confirmação de uso único, backup prévio e invalidação de sessões.
- Exportação administrativa PDF de matriz/calendário com prévia marcada, logo empresarial opcional, nomes longos em linhas seguras e horários completos fora das células compactas.
- Painel de rede/QR offline e diagnóstico/gestão explícita do Firewall com escopo limitado ao executável, TCP, perfil Privado e sub-rede local.
- Cliente de atualização que verifica manifesto assinado ECDSA/SHA-256, hashes, compatibilidade, staging seguro e helper transacional com preservação e rollback.
- CI e empacotamento Windows x64; fluxo separado e manual para preparar um **draft** de release, não uma publicação automática.
- Documentação de limites trabalhistas com fontes oficiais e dependência de atividade, localidade, CCT/ACT e revisão qualificada.

### Corrigido

- Edições manuais de trabalho/folga ou turno em células de rascunho agora ficam bloqueadas como âncoras da próxima proposta. Ao reorganizar, o solver preserva os estados do rascunho de origem sempre que as regras permitirem, minimizando as demais alterações; a proposta continua separada e não altera o rascunho original. A célula pode ser desbloqueada explicitamente antes de uma nova edição ou para permitir sua mudança em propostas futuras.
- Âncora de edição manual (`isManualAnchor`) e bloqueio explícito administrativo (`isLocked`) agora têm estados independentes: a proposta preserva qualquer um dos dois sem confundi-los. Uma edição manual que substitua a folga retroativa continua apontando conflito; somente o bloqueio explícito do administrador registra uma exceção pontual. Migração SQLite v10 adiciona a marca de âncora sem regravar escalas existentes.
- Feriado configurado sem expediente agora exige cobertura igual a zero: a geração e validação ignoram demandas regulares por data, meta dominical, limites de grupo/subgrupo e limite máximo de folgas nesse dia. Fechamentos não violam restrições de folga individual compartilhada; no 5×2 contam como descanso semanal, mas são excluídos da métrica de folgas ordinárias. A métrica compatível `HolidaysWorked` conta apenas trabalho efetivo em datas de feriado. Feriados com trabalho permitido mantêm as regras regulares; trabalho em feriado sem expediente continua inválido.
- Correção de inicialização pós-login: a aba de códigos de validação não indexa a primeira linha enquanto a grade ainda está sem linhas vinculadas; a seleção agora aguarda linhas disponíveis. Build e publish passaram; confirmação após autenticação ainda depende de teste prático.
- Calendário público deixa de anexar a palavra “DOMINGO” ao número do dia; a grade mantém largura alinhada e as tabelas largas rolam dentro do próprio quadro sem alargar a página.
- Operações exclusivas do Master agora retornam HTTP 403 para administradores; antes, a ausência de esquema `Forbid` convertia a negação em HTTP 500.
- Upload de logomarca rejeita tipos não suportados e PNG/JPEG estruturalmente truncados; payloads válidos são lidos sem expor caminho local.
- Geração usa ordem estável por nome/ID em vez de GUID aleatório, removendo variação do fixture de cobertura mínima por grupo/subgrupo.
- Busca semanal de folgas e localização de componentes agora são iterativas, sem profundidade recursiva proporcional ao quadro de colaboradores. A geração verifica o cancelamento da requisição e a transação descarta o rascunho ainda não confirmado; teste isolado com 3.000 colaboradores verifica cancelamento sem persistência parcial.
- Staging de atualização não reutiliza mais um `HttpClient` descartado; a ação cria um cliente próprio e falha fechada quando a trust key não está configurada.
- Aba Master de versão/atualização expõe a versão do assembly e o changelog embutido, com nomes acessíveis e informação explícita do estado da trust key.
- Tela de escalas não abre mais automaticamente a primeira escala: a seleção e o comando **Abrir escala** agora têm estados/mensagens explícitos; cabeçalhos da matriz mostram o dia do mês e a abreviação do dia da semana com maior largura.

### Validações realizadas nesta revisão

- `dotnet build MultiScala.sln --configuration Release`: passou com 0 avisos e 0 erros.
- Smoke da API passou após integrar os testes de feriados e do rodízio estrito, incluindo persistência HTTP da configuração, ausências que não consomem a vez, continuidade por publicações sucessivas e rascunhos sem avanço de histórico.
- Smoke de backup/PDF: 11 verificações passaram, incluindo verificação de integridade, restore com snapshot prévio, schema futuro incompatível, logo PNG, nomes longos e PDFs.
- Smoke de atualização/rede: 27 verificações passaram, incluindo assinatura e rejeição de manifesto adulterado, staging/hash, release inexistente, QR local, confirmação e escopo Firewall por runner falso. Também cobrem rejeição de pacote, rollback pós-swap e inicialização bem-sucedida após atualização/migração com fixtures temporárias; isso não substitui a execução de uma atualização em VM Windows.
- Pacote desktop, servidor e helper foram publicados como win-x64 self-contained/single-file para avaliação local; o ZIP contém 36 entradas e possui SHA-256 em sidecar.
- Execução do pacote local confirmou janela desktop presente/respondendo, processo servidor ativo, `/api/status` 200 na porta administrativa e `/public/` 200 na pública; status e raiz administrativos retornam 404 no listener público. Isso não comprova a qualidade visual ou o fluxo de interação da janela.
- `dotnet format MultiScala.sln --verify-no-changes --no-restore`: passou após corrigir formatação em duas alterações de código.
- `dotnet build MultiScala.sln --configuration Release --no-restore -m:1`: passou após integrar feriados, rodízio dominical estrito e marcas de validação; 0 avisos e 0 erros.
- O relato posterior de fechamento ao gerar escala não foi reproduzido; não há evento fatal associado ao horário informado. O teste de cancelamento/robustez é evidência de resiliência, não prova da causa específica.
- A inspeção visual automatizada da janela ficou pendente porque o canal nativo de controle de janelas não estava disponível; isso não impede o teste de processo/HTTP, mas não comprova layout visual.
- O publish self-contained/single-file com `IncludeNativeLibrariesForSelfExtract` no helper não prova instalação ou rollback em máquina destino.
- Consulta read-only à lista GitHub Releases: vazia. Nenhuma release foi criada ou publicada.

### Limites ainda abertos

- A chave pública de confiança para updates permanece placeholder e falha fechado; a chave privada de produção deve ser provisionada fora do repositório como segredo protegido. Não há release para testar download de produção.
- O helper foi compilado/publicado, mas ciclo real de atualização, inicialização nova e rollback ainda não foi executado em VM Windows descartável.
- Nenhuma regra de Firewall foi alterada; o harness usa runner falso. Comportamento admin/UAC real ainda requer validação em ambiente Windows de QA.
- Acesso LAN a partir de segundo dispositivo, extração e execução em máquina limpa, ciclo visual completo do desktop e inspeção visual/ impressão dos PDFs continuam pendentes.
- Alertas trabalhistas são consultivos e não certificam conformidade. Dependem de atividade, município/estado, instrumentos CCT/ACT e exceções; nenhuma avaliação jurídica profissional foi realizada.
- A matriz de rastreabilidade contém os critérios atômicos do prompt, seus owners, evidências, estado, método e percentual de aderência comprovada; consulte [REQUIREMENTS_TRACEABILITY.md](./docs/REQUIREMENTS_TRACEABILITY.md).
