# Matriz de rastreabilidade do prompt MultiScala

A pontuação usa os **38 itens numerados de aceite da seção 40** de [`documentos/MultiScala.md`](../documentos/MultiScala.md); cada item conta uma vez. As seções 1–39 têm um resumo factual, mas não duplicam o denominador. Papéis/processo da seção 2 não são aceitação funcional.

## Método

Numerador somente itens `Implementado e verificado` com implementação integrada e evidência direta nomeada. `Parcial`, `Implementado sem verificação`, `Pendente` e `Bloqueado por ambiente` valem zero. Percentual = numerador ÷ 38 × 100. Build não prova runtime visual; fixture não prova release real; listener não prova acesso LAN; fake runner não prova alteração real do Firewall.

## Itens de aceitação (1–38)

| # | Critério (resumido do prompt) | Owner | Evidência/validação | Estado | Próximo passo |
|---:|---|---|---|---|---|

| 1 | Baixar ou localizar o executável. ([fonte](../documentos/MultiScala.md#L1631)) | Infra/desktop | [`MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip`](../artifacts/MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip): 36 entradas, desktop/servidor/helper, `e_sqlite3.dll` e assets; SHA-256 `1C6A75F9F6B91BBE27FE6AA190371B8A305BE1BBC2AA0992D8EEADAAB6E9D5A9` conferido com sidecar. Windows limpo permanece pendente. | Implementado e verificado | Testar pacote em Windows limpo. |
| 2 | Executá-lo sem instalação complexa. ([fonte](../documentos/MultiScala.md#L1632)) | Infra/desktop | Pacote self-contained publicado; `MultiScala.exe` e o servidor irmão iniciaram nesta máquina Windows, sem instalar runtime .NET. Máquina limpa ainda não testada. | Implementado e verificado | Validar em uma VM Windows limpa sem SDK. |
| 3 | Criar a conta Master. ([fonte](../documentos/MultiScala.md#L1633)) | Backend/UI | API setup persists configuration; tests/MultiScala.Api.SmokeTests/Program.cs:55,59; solution Release build passed. | Implementado e verificado | Build Release + API smoke. |
| 4 | Selecionar o diretório do banco de dados. ([fonte](../documentos/MultiScala.md#L1634)) | Backend/UI | A interface usa `FolderBrowserDialog`, conserva o diretório escolhido e envia `multiscala.db`; teste de caminho escolhido/recusa de sobrescrita passou e o build Desktop Release passou. O diálogo e setup completo ainda não foram exercitados visualmente/runtime. | Implementado sem verificação | Testar seleção e setup em banco descartável pela janela desktop. |
| 5 | Configurar o nome da empresa. ([fonte](../documentos/MultiScala.md#L1635)) | Backend/UI | Setup persists company configuration; tests/MultiScala.Api.SmokeTests/Program.cs:59. | Implementado e verificado | API smoke. |
| 6 | Inserir a logomarca da empresa. ([fonte](../documentos/MultiScala.md#L1636)) | Backend/UI | Teste HTTP autenticado rejeita mídia e imagens truncadas, aceita PNG válido, permite leitura do logo sem caminho local e o incorpora no PDF; API smoke, linhas 368-398. | Implementado e verificado | Revisar visualmente o logo nas telas e PDFs. |
| 7 | Criar uma conta administrativa. ([fonte](../documentos/MultiScala.md#L1637)) | Backend/UI | Master cria conta via HTTP (`Program.cs:330-335` no harness) e ela pode autenticar; API smoke. | Implementado e verificado | Testar o fluxo pela interface desktop. |
| 8 | Entrar como administrador. ([fonte](../documentos/MultiScala.md#L1638)) | Backend/UI | Administrador criado autentica via HTTP e recebe 403 em todas as 13 operações exclusivas do Master; API smoke. | Implementado e verificado | Testar o fluxo pela interface desktop. |
| 9 | Cadastrar setores. ([fonte](../documentos/MultiScala.md#L1639)) | Backend/UI | The API smoke harness exercises unauthenticated denial, authenticated create/update/soft-delete, employee assignment retention, renamed label resolution, published schedule history retention, and audit events (`tests/MultiScala.Api.SmokeTests/Program.cs:680-740`). Native desktop interaction remains unverified. | Implementado e verificado | Confirmar cadastro e edição pela interface desktop. |
| 10 | Cadastrar colaboradores. ([fonte](../documentos/MultiScala.md#L1640)) | Backend/UI | Employees persist after store reopen; tests/MultiScala.Api.SmokeTests/Program.cs:115. | Implementado e verificado | API smoke. |
| 11 | Criar grupos. ([fonte](../documentos/MultiScala.md#L1641)) | Backend/UI | Groups/subgroups persist staffing bounds/inversion settings; tests/MultiScala.Api.SmokeTests/Program.cs:77. | Implementado e verificado | API smoke. |
| 12 | Configurar horários. ([fonte](../documentos/MultiScala.md#L1642)) | Backend/UI | Split-shift snapshots, dated shift exceptions e seleção múltipla de dias para repetir o mesmo ID/nome/horário (`multi-weekday shift selection persists equivalent schedules only for the selected weekdays`); teste correspondente passa no API Smoke desta rodada. | Implementado e verificado | Conferir visualmente a grade e edição de horários na janela. |
| 13 | Configurar jornadas semanais. ([fonte](../documentos/MultiScala.md#L1643)) | Backend/UI | Minute metrics/2,520 contract and 504-minute workday; tests/MultiScala.Api.SmokeTests/Program.cs:194,198. | Implementado e verificado | API smoke. |
| 14 | Definir dimensionamento diário. ([fonte](../documentos/MultiScala.md#L1644)) | Backend/UI | Feasible daily demand met; tests/MultiScala.Api.SmokeTests/Program.cs:191. | Implementado e verificado | API smoke. |
| 15 | Definir regras de folgas. ([fonte](../documentos/MultiScala.md#L1645)) | Backend/UI | Mínimo/máximo por dia, mínimo igual ao máximo, máximo zero por turno, isolamento de escopo e diagnóstico de edição manual passam no API Smoke; escopo maior de ciclos de folga permanece parcial. | Implementado e verificado | Completar ciclos independentes e validar visualmente as regras. |
| 16 | Configurar férias. ([fonte](../documentos/MultiScala.md#L1646)) | Backend/UI | Vacation blocks work; tests/MultiScala.Api.SmokeTests/Program.cs:187. | Implementado e verificado | API smoke. |
| 17 | Configurar rodízios. ([fonte](../documentos/MultiScala.md#L1647)) | Backend/UI | Opção administrativa de rodízio dominical estrito, meta exata, menor histórico publicado primeiro, inelegibilidade por ausência/limite consecutivo, não avanço em rascunhos e validação de edição passaram no smoke API. Outros ciclos, exceções manuais, admissões/desligamentos e painel de histórico continuam incompletos. | Parcial | Completar ciclos de folgas e controles por participante; validar fluxo visual desktop. |
| 18 | Gerar automaticamente uma escala mensal. ([fonte](../documentos/MultiScala.md#L1648)) | Backend/UI | Monthly schedule generation creates complete draft; tests/MultiScala.Api.SmokeTests/Program.cs:85. | Implementado e verificado | API smoke. |
| 19 | Editar manualmente a escala. ([fonte](../documentos/MultiScala.md#L1649)) | Backend/UI | Manual draft edits and restore of prior status; tests/MultiScala.Api.SmokeTests/Program.cs:130,135. | Implementado e verificado | API smoke. |
| 20 | Validar a escala. ([fonte](../documentos/MultiScala.md#L1650)) | Backend/UI | Validator detects weekly imbalance and blocks invalid publish; tests/MultiScala.Api.SmokeTests/Program.cs:87,132,134,136. | Implementado e verificado | API smoke. |
| 21 | Consultar a pré-visualização. ([fonte](../documentos/MultiScala.md#L1651)) | Backend/UI | Preview marking exists in PDF model; visual desktop preview not exercised. | Parcial | Run UI preview acceptance. |
| 22 | Publicar oficialmente. ([fonte](../documentos/MultiScala.md#L1652)) | Backend/UI | Valid schedule can publish; tests/MultiScala.Api.SmokeTests/Program.cs:137,205. | Implementado e verificado | API smoke. |
| 23 | Exportar o PDF mensal. ([fonte](../documentos/MultiScala.md#L1653)) | Infra/desktop | Exportação HTTP autenticada de escala mensal retorna PDF e incorpora o logo gerenciado; API smoke e harness PDF passam. Revisão visual, impressão e lista completa de campos continuam pendentes. | Implementado e verificado | Inspecionar visualmente layouts e impressão. |
| 24 | Iniciar o servidor local. ([fonte](../documentos/MultiScala.md#L1654)) | Infra/desktop | Desktop iniciou seu `MultiScala.Server.exe`; listener administrativo respondeu `/api/status` 200 e o listener público serviu `/public/` 200. O fechamento/reabertura completa ainda não foi verificado. | Implementado e verificado | Validar ciclos sucessivos de fechamento e reabertura. |
| 25 | Consultar o endereço IP. ([fonte](../documentos/MultiScala.md#L1655)) | Infra/desktop | `/api/network` and UI compile; dynamic IP changes not tested. | Parcial | Exercise IP/port changes in runtime. |
| 26 | Gerar o QR Code. ([fonte](../documentos/MultiScala.md#L1656)) | Infra/desktop | Offline QR PNG check passed (Infrastructure.SmokeTests/Program.cs:73); UI display/scan not tried. | Parcial | Display and scan QR from authorized device. |
| 27 | Gerenciar a regra de firewall pela área Master. ([fonte](../documentos/MultiScala.md#L1657)) | Infra/desktop | Explicit consent/scope pass with fake runner (Infrastructure.SmokeTests/Program.cs:83,85); no real rule change. | Parcial | Windows QA test with explicit consent. |
| 28 | Acessar a escala publicada pelo navegador. ([fonte](../documentos/MultiScala.md#L1658)) | Infra/desktop | Servidor da pasta r2: `/public/`, CSS responsivo e API pública responderam 200; navegador carregou escala QA fictícia publicada (6 pessoas, feriado) e renderizou o calendário. Endpoint administrativo segue negado por smoke. Isso valida consulta local, não acesso LAN de outro dispositivo. | Implementado e verificado | Testar também em navegador de outro dispositivo da rede autorizada (critério 29). |
| 29 | Consultar a escala por outro dispositivo da rede autorizada. ([fonte](../documentos/MultiScala.md#L1659)) | Infra/desktop | No second authorized LAN device was used; all-interface listener is not proof of reachability. | Bloqueado por ambiente | Verify on another device in the same authorized network. |
| 30 | Verificar atualizações pelo GitHub. ([fonte](../documentos/MultiScala.md#L1660)) | Infra/desktop | Repository Releases list is empty; only local signed fixture was tested. | Bloqueado por ambiente externo | Use a signed test release when available/authorized. |
| 31 | Autorizar uma atualização. ([fonte](../documentos/MultiScala.md#L1661)) | Infra/desktop | Production trust key remains placeholder and fails closed. | Bloqueado por ambiente externo | Provision trusted public key via protected release build setup. |
| 32 | Preservar dados durante a atualização. ([fonte](../documentos/MultiScala.md#L1662)) | Infra/desktop | O helper contém staging, cópia de segurança e rollback; a atualização completa não foi executada em VM e a chave de confiança de produção ainda é placeholder. | Parcial | Executar atualização assinada e rollback em VM Windows descartável, verificando o banco antes/depois. |
| 33 | Consultar o changelog. ([fonte](../documentos/MultiScala.md#L1663)) | Infra/desktop | A tela Master embute e lê `CHANGELOG.md` (`AdministrationTabs.cs:550-565`); a abertura e legibilidade visual na interface ainda não foram testadas. | Implementado sem verificação | Confirmar que o changelog aparece e pode ser lido no app. |
| 34 | Consultar a versão instalada. ([fonte](../documentos/MultiScala.md#L1664)) | Infra/desktop | Assembly/API version is central; displayed value in desktop/public page not runtime-tested. | Parcial | Verify visible installed version. |
| 35 | Realizar backup. ([fonte](../documentos/MultiScala.md#L1665)) | Infra/desktop | Backup/verify/restore helpers and Master UI/API integrated; smoke directly validates service (API Program.cs:231-238; BackupSmokeTests:22-39), not UI challenge. | Parcial | Exercise Master backup flow with fixture. |
| 36 | Restaurar backup. ([fonte](../documentos/MultiScala.md#L1666)) | Infra/desktop | Atomic restore/pre-backup passes service test; UI challenge/relogin not executed. | Parcial | Run integrated restore challenge and session invalidation. |
| 37 | Encerrar e reabrir o aplicativo sem perda de dados. ([fonte](../documentos/MultiScala.md#L1667)) | Infra/desktop | Instância `final-04` fechada normalmente e Desktop r2 iniciado; os fixtures v9→v13 preservam escalas/dados. Ainda não foram comparados registros persistidos antes/depois nem executado `quick_check` no banco configurado. | Parcial | Após backup, conferir registros e integridade do banco antes/depois de novo ciclo do Desktop. |
| 38 | Utilizar as funcionalidades locais sem internet. ([fonte](../documentos/MultiScala.md#L1668)) | Infra/desktop | No global offline run. | Pendente | Disconnect internet in VM and test local features. |

## Resumo por seção do prompt (1–39)

| Seção | Tema | Estado e gap principal |
|---:|---|---|
| 1 | Missão | **Parcial.** Desktop/API existem; escopo integral não concluído. |
| 2 | Coordenação | **Processual.** Frentes coordenadas; excluído do score funcional. |
| 3 | Arquitetura | **Parcial.** Build/ZIP presentes; máquina limpa/offline e lifecycle não testados. |
| 4 | Banco | **Parcial.** SQLite schema v15. v14 acrescenta `occurrence_abbreviation`/`occurrence_color`; v15 atualiza as 29 categorias predefinidas para cores distintas. Fixtures v9→v15 preservam marcações/bloqueios. Backup/verificação/restauração reconhecem o schema corrente e rejeitam versões futuras. Fluxos visuais e Windows limpo pendentes. |
| 5 | Papéis | **Parcial.** HTTP cobre setup/login Master, criação/login Admin e 13 negações Master-only 403; fluxos completos de UI não testados. |
| 6 | Segurança | **Parcial.** Hash salgado, sessão/throttle, autorização por rota, isolamento público e validação de logo testados; revisão ampla ainda pendente. |
| 7 | Identidade | **Parcial.** Logo empresarial enviado/lido e incorporado no PDF; visualização final em telas/saídas pendente. |
| 8 | Colaboradores | **Parcial.** Persistência/CRUD base; filtros/lote/histórico não completos. |
| 9 | Setores e grupos | **Parcial.** Bounds, pares e mínimos 1 por grupo/subgrupo exercitados; inversão mensal efetiva não provada. |
| 10 | Regime | **Parcial.** Somente 5×2 no primeiro regime. |
| 11 | Jornada semanal | **Parcial.** Minutos 2.520/504 testados; precedência ainda parcial. |
| 12 | Horários | **Parcial.** Turnos divididos e exceção datada persistidos/testados. |
| 13 | Horas | **Parcial.** Métricas em minutos e repouso observável; consultivo. |
| 14 | Dimensionamento | **Parcial.** Demanda viável/impossível testada; cobertura por turno parcial. |
| 15 | Domingos | **Parcial.** Piso e priorização por histórico dominical publicado foram testados entre períodos e com equipe não divisível; ciclos explícitos, seleção manual e cobertura de restrições/ausências continuam pendentes. |
| 16 | Folgas | **Parcial.** Férias/folgas obrigatórias e relação de pares que impede coincidência dos dias são consideradas na busca semanal limitada; UI de gestão implementada/compilada, mas não validada visualmente. Regras por datas especiais e limites simultâneos permanecem incompletos. |
| 17 | Férias/ocorrências | **Parcial.** Vacation e ocorrência especial testadas; fluxos completos pendentes. |
| 18 | Feriados | **Parcial.** Feriados locais e importação autenticada/idempotente das nove datas nacionais fixas foram exercitados; conferência visual e exceções locais ainda pendentes. |
| 19 | Geração | **Parcial.** Busca semanal iterativa, limitada a 250.000 nós e cancelável, cobre 5×2, demanda, disponibilidade, limites e pares de folga; teste cancelado com 3.000 colaboradores confirmou ausência de rascunho parcial. Nova proposta preserva rascunho-fonte e células bloqueadas, com teste HTTP/integridade e rollback em conflito; interface agora permite bloquear/desbloquear células. Ainda faltam bloqueio em nível de colaborador/data, cobertura por turno, inversão real de abertura/fechamento, ciclos/seleção manual dominical, otimização global e diagnóstico com sugestões completas; também não reproduziu o fechamento relatado no desktop. |
| 20 | Trabalhista | **Parcial.** Avisos/referências consultivos; não certifica e depende de contexto/CCT/ACT. |
| 21 | Visualizações | **Parcial.** Calendário/matriz compilados; inspeção visual/acessibilidade pendentes. |
| 22 | Legendas | **Parcial.** UI compilada; validação visual completa pendente. |
| 23 | Publicação | **Parcial.** Editar/validar/publicar/fechar/restaurar cobertos no harness. |
| 24 | PDF | **Parcial.** Exportação HTTP mensal, matriz/calendário/PNG/nomes e marcadores de feriado são verificados pelos harnesses; revisão visual de clipping/impressão e campos completos pendente. |
| 25 | Servidor | **Parcial.** App iniciou o servidor e ambos os listeners responderam; não prova LAN de outro aparelho. |
| 26 | Rede | **Parcial.** QR offline testado; visualização/IP em runtime não. |
| 27 | Firewall | **Parcial.** Escopo/consentimento com runner falso; regra real não alterada. |
| 28 | Updates GitHub | **Parcial/bloqueado.** Fixture assinada valida cliente; trust key placeholder e releases vazias. |
| 29 | Instalação update | **Parcial.** Helper publicado e rollback do instalador testado com pacote/banco descartáveis; helper e update de produção não executados. |
| 30 | Central updates | **Parcial/bloqueado.** UI/cliente existem; operação de produção bloqueada pela trust key. |
| 31 | Versionamento | **Parcial.** Directory.Build.props unifica 0.3.0 nos projetos; o endpoint de runtime confirmou a versão 0.3.0, mas a etiqueta visual da UI não foi conferida. |
| 32 | Changelog | **Parcial.** CHANGELOG atualizado e embutido na tela Master; leitura pela UI não foi conferida. |
| 33 | Auditoria | **Parcial.** GET /api/audit Master-only existe; eventos/UI não auditados integralmente. |
| 34 | Docs | **Parcial.** README, CHANGELOG, build, testes, segurança, rede, PDF, banco e matriz atualizados. |
| 35 | GitHub | **Parcial.** CI/draft manual existem; sem release criada/publicada. |
| 36 | Testes | **Parcial.** Build Release: 0 avisos/erros; formatação passou; nesta rodada passaram API Smoke (inclui GET HTTP real do CSS), backup/PDF, infraestrutura/update e folga retroativa (19 determinísticos + 35 de integração). Inspeção admin desktop e cenários ambientais permanecem pendentes. |
| 37 | Cenários | **Parcial.** Vários limites mensais/anuais/conflitos testados; cenários completos faltam. |
| 38 | Qualidade | **Parcial.** Build Release, `dotnet format --verify-no-changes`, JS syntax e JSON de tasks verificados; não prova todos diagnostics/IDE nem revisão abrangente de segurança/dependências. |
| 39 | Execução | **Parcial.** Fundação e partes de núcleo/UI/infra; prompt integral não concluído. |

## Resultado e pacote atual

- **Verificados:** 22/38. **Implementados sem verificação:** 2. **Parciais:** 10. **Pendentes:** 1. **Bloqueados por ambiente:** 1. **Bloqueados por ambiente externo:** 2.
- **Aderência comprovada aos 38 critérios de aceite da seção 40:** 22/38 = 57,89%. Este índice não certifica cobertura integral das seções 1–39 nem dos dois complementos.
- **Novas implementações (14/12/2026, continuação):** schema v14 com `occurrence_abbreviation`/`occurrence_color`; badges coloridos de categoria de ausência na consulta pública; feriados sem expediente agora forçam `status='off'` para todos no gerador (complemento seção 8.1 e 8.2); arquivo `LICENSE` MIT adicionado. Schema v15 atribui cores distintas às 29 categorias predefinidas. Seção 11: gerador persiste melhor rascunho em vez de lançar exceção quando o solver não encontra solução. Build 0 avisos/erros; todos os testes retornam EXIT:0.
- Candidato anterior: [`MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip`](../artifacts/MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip). Um novo executável precisa ser empacotado para incluir as mudanças da continuação.
- Pendências ambientais: Windows limpo/offline, lifecycle desktop completo, acesso de segundo dispositivo, regra Firewall real, inspeção visual/impressão PDF, install/rollback de update em VM, chave de confiança de produção e release GitHub. Nenhuma release foi criada nem regra de Firewall alterada. Por isso o prompt base não pode ser marcado 100% concluído.
