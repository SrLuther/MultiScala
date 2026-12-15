# Relatório de progresso e validação — MultiScala 0.3.0

**Atualizado em 14/12/2026.** Este relatório consolida o estado verificável do prompt base e dos complementos integrados nesta rodada. Não marca os prompts como 100%: vários critérios ainda são parciais ou dependem de condições externas/ambiente.

## Percentual demonstrável

- **Prompt base, apenas os 38 critérios-resumo da seção 40:** **22/38 = 57,89% verificados** (22 itens com implementação integrada e evidência compatível; 16 não entram no numerador). A conta não mede todos os detalhes normativos das seções 1–39 e não deve ser extrapolada aos outros dois documentos.
- A matriz detalhada por critério está em [REQUIREMENTS_TRACEABILITY.md](./REQUIREMENTS_TRACEABILITY.md). Os complementos são acompanhados em [TRACEABILIDADE_APRIMORAMENTO.md](./TRACEABILIDADE_APRIMORAMENTO.md) e [TRACEABILIDADE_COMPLEMENTO_VISUAL.md](./TRACEABILIDADE_COMPLEMENTO_VISUAL.md).
- Não existe percentual consolidado honesto para os três prompts: seus requisitos ainda não estão decompostos em unidades atômicas equivalentes. **Não é correto registrar 100% concluído.**

## Trabalho integrado relevante

- **Escalas e conflitos:** reproposta em novo rascunho preserva a origem e as escolhas manuais/bloqueios compatíveis, minimiza alterações desbloqueadas e não persiste resultado parcial quando as regras são incompatíveis. Testes cobrem edição de domingo, 5×2 e 12 folgas por semana para seis pessoas, limites diários e falhas atômicas.
- **Folga retroativa:** configuração individual persistida, ancoragem contínua, janela de vigência e integração ao 5×2; regra explícita pode ser auditada, sem redefinir o ciclo.
- **Feriados e ocorrências:** schema v13 contém escopo/setor, atividade, equipe/horário especial e snapshots; restore de escala publicada como rascunho mantém snapshots v12/v13 após mudança da política viva. A consulta pública apresenta nome/classificação do feriado no calendário/lista móvel e indicador/legenda na matriz.
- **Administração:** gestão de colaborador ativo/inativo e subgrupos; seleção de múltiplos dias na configuração de turnos; regras de mínimos/máximos; gestão de feriados. A interface nativa completa não foi submetida a uma nova rodada de inspeção visual manual.
- **Consulta pública:** a correção da allowlist agora libera `public-enhancements.css`; há teste de política e teste HTTP real. No navegador, a escala fictícia publicada foi exibida com feriado. Medições em 1366, 390 e 1920 px não mostraram overflow horizontal da página; o conteúdo respeita 10 px de margem em tela padrão e fica centralizado em tela larga.
- **Distribuição de avaliação:** ZIP Windows x64 autocontido r2 com desktop, servidor, auxiliar, SQLite nativo e assets públicos. Não é release assinada nem certificada em Windows limpo.

## Verificações executadas

- Build Release da solução: sucesso, **0 avisos e 0 erros**.
- API Smoke: passou, incluindo listener/CSS público HTTP, isolamento administrativo, migrações v9→v13, geração/reproposta, publicação e snapshots de restore.
- Backup/PDF Smoke: passou, incluindo PDF de matriz/calendário, projeção pública, feriado, paginação e restauração transacional.
- Infraestrutura/update Smoke: passou, incluindo QR offline, verificação de assinatura em fixture, staging, rollback e schema v13; não altera Firewall real nem instala release.
- Folga retroativa: 19 verificações determinísticas + 35 de integração passaram.
- Após adicionar o teste HTTP do CSS e atualizar a documentação, `dotnet format MultiScala.sln --verify-no-changes --no-restore` passou e o build completo Release foi repetido: 0 avisos e 0 erros.
- Assets JavaScript públicos passaram em `node --check` na validação anterior; fixture visual tinha 13 asserts. O navegador desta rodada abriu a aplicação empacotada localmente, filtrou janeiro/2027 e exibiu a marcação de QA.

## Distribuição para avaliação prática

- ZIP: [MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip](../artifacts/MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip).
- SHA-256: `1C6A75F9F6B91BBE27FE6AA190371B8A305BE1BBC2AA0992D8EEADAAB6E9D5A9` (conferido contra o sidecar).
- 36 entradas; contém `MultiScala.exe`, `MultiScala.Server.exe`, `MultiScala.UpdateHelper.exe`, `e_sqlite3.dll` e `wwwroot/` incluindo a folha responsiva corrigida.
- Para avaliação, extraia o ZIP completo e execute `MultiScala.exe` na pasta extraída. A instância antiga `final-04` foi encerrada normalmente a pedido do usuário; o Desktop r2 está aberto. A janela responde; API administrativa local retorna 200; `/public/` e CSS retornam 200; `/api/status` no listener público retorna 404.

## O que falta para 100%

1. Validar o Desktop r2 em máquina Windows limpa, sem SDK, com extração e ciclo de fechar/reabrir/persistir dados; executar e revisar visualmente login, escala, resolução de conflitos, cadastros, auditoria, backup/restore e PDF.
2. Confirmar acesso público de outro dispositivo autorizado na LAN. O teste local em `127.0.0.1` não comprova conectividade de rede.
3. Validar offline completo em máquina de avaliação; não desconectar a rede compartilhada para simular isso.
4. Testar diagnóstico e mudança real de regra do Windows Firewall em ambiente autorizado e descartável. Nenhuma regra foi modificada nesta tarefa.
5. Provisionar a chave pública de confiança de produção, publicar release assinada quando autorizada e executar instalação/rollback de update em VM descartável. A chave embutida ainda é placeholder e o cliente falha fechado.
6. Fazer revisão visual/print abrangente do PDF e inspeção completa de acessibilidade/usabilidade do desktop.
7. Fechar lacunas funcionais apontadas nas matrizes: regras avançadas/ciclos de folga, sugestões comparativas de conflitos, métricas e políticas completas de ocorrência/feriado, entre outras.

Nenhuma release foi publicada nem chave/credencial real introduzida. Não fiz edição manual de registros do usuário. O Desktop r2 foi aberto usando a configuração local já existente; uma auditoria independente de versão/migração e integridade do banco não foi executada nesta etapa.
