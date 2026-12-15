# MultiScala

Aplicativo desktop local para Windows x64 destinado ao gerenciamento, geração, validação e publicação de escalas de trabalho. A versão centralizada em [`Directory.Build.props`](./Directory.Build.props) é **0.3.0, não lançada (pacote de avaliação local)**. Os requisitos base estão em [`documentos/MultiScala.md`](./documentos/MultiScala.md), com complementos em [`documentos/AprimoramentoMotorEscalas.md`](./documentos/AprimoramentoMotorEscalas.md) e [`documentos/Complemento Operacional e Visual.md`](./documentos/Complemento%20Operacional%20e%20Visual.md); este README descreve o comportamento e as limitações verificáveis atuais.

## O que está implementado

- Interface administrativa nativa WinForms (`MultiScala.exe`) que inicia/gerencia o servidor local `MultiScala.Server.exe`. O navegador é somente para consulta pública; a administração não é servida por HTTP.
- SQLite local com migrações até schema v13, incluindo jornada/contrato e datas de vínculo, snapshots de ocorrências e feriados, configuração individual de folga retroativa e âncoras de edição manual; setup Master, autenticação/sessão, contas administrativas, setores, colaboradores ativos/inativos, grupos/subgrupos, limites e restrições entre colaboradores.
- Geração mensal 5×2 com múltiplos turnos por dia, horários e exceções por turno, alternância mensal base/alternativo por grupo e dimensionamento diário por setor/grupo/subgrupo/turno com mínimo/máximo (valores iguais expressam quantidade exata). A edição pontual pode remanejar uma célula de trabalho sem alterar o grupo; indisponibilidades, folgas obrigatórias/preferenciais, férias, afastamentos, ocorrências e feriados continuam considerados. A tela de colaboradores permite gerir as relações “trabalhar juntos” e “não folgar no mesmo dia”. Restrições inviáveis impedem a geração/publicação de rascunho inválido.
- Regras opcionais limitam folgas por dia da semana e escopo setor/grupo/subgrupo, com enforcement na geração e validação. O cadastro de ausências tem categorias predefinidas e personalizadas, observação privada separada da pública e desativação sem apagar vínculos históricos. Horas contadas por ocorrência, efeito no rodízio e observações explicitamente públicas são congelados na escala; notas administrativas privadas não entram nas projeções. Feriados podem ser globais ou por setor, com exceções de equipe e horário, snapshots históricos e rótulo público seguro. A folga retroativa individual pode ser configurada na administração, persistida desde o schema v9 e aplicada como uma das duas folgas semanais do 5×2; o schema v10 separa a âncora manual do bloqueio administrativo.
- Edição manual em rascunhos cria uma âncora distinta de bloqueio administrativo; a ação **RESOLUÇÃO DE CONFLITOS** valida as regras, cria um rascunho separado apenas quando há erros e apresenta conflitos/diferenças antes de abri-lo. O solver preserva as âncoras manuais e bloqueios explícitos, minimiza mudanças nas demais células e rejeita atomicamente propostas incompatíveis. A origem nunca é alterada nem publicada pela ação. Bloqueios amplos por colaborador/data e outras regras de otimização permanecem pendentes. Relatórios de horas e avisos trabalhistas são consultivos; não certificam conformidade nem cobertura operacional.
- Painel Master com administradores, identidade/logomarca empresarial, auditoria, backups locais, verificação e restauração com desafio de confirmação, cópia pré-restauração e invalidação das sessões.
- Consulta pública isolada de escalas publicadas em matriz mensal e calendário responsivos, com domingos realçados, indicador de feriados e rótulos de ocorrência autorizados; painel de rede com endereços locais e QR offline; painel de Firewall com diagnóstico e mutação limitada/confirmada. Nenhuma regra de Firewall foi alterada durante esta implementação.
- PDF administrativo de calendário/matriz com projeção protegida e prévia marcada. Serviço e smoke tests existem; inspeção visual abrangente de impressão ainda está pendente.
- Cliente de update com manifesto ECDSA/SHA-256, staging seguro, helper transacional, cópia de segurança e rollback. A chave pública confiável embutida ainda é placeholder; por isso o fluxo falha fechado e não há atualização de produção habilitada.

Consulte a [matriz de rastreabilidade](./docs/REQUIREMENTS_TRACEABILITY.md) para o estado critério a critério. Aderência medida nela considera concluído somente o requisito integrado e comprovado por validação relevante; testes de serviço isolado não equivalem a aceitação do produto. Consulte também as matrizes do [complemento do motor](./docs/TRACEABILIDADE_APRIMORAMENTO.md) e do [complemento operacional e visual](./docs/TRACEABILIDADE_COMPLEMENTO_VISUAL.md), que registram itens atendidos, parciais e ausentes.

## Build, testes e pacote

Requer .NET 10 SDK para desenvolvimento. Para build Release e os quatro smoke harnesses:

```powershell
dotnet restore MultiScala.sln
dotnet build MultiScala.sln --configuration Release
dotnet run --project tests/MultiScala.Api.SmokeTests/MultiScala.Api.SmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.Infrastructure.BackupSmokeTests/MultiScala.Infrastructure.BackupSmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.Infrastructure.SmokeTests/MultiScala.Infrastructure.SmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.RetroactiveRest.SmokeTests/MultiScala.RetroactiveRest.SmokeTests.csproj --configuration Release
```

Na validação de 14/12/2026, a solução Release passou com 0 avisos/erros e a formatação passou. Passaram os quatro harnesses de API, backup/PDF, infraestrutura/update e folga retroativa (19 cenários determinísticos + 35 de integração). A API Smoke cobre publicação/revisão, restore de snapshots, proposta após edição manual com 12 folgas semanais para seis pessoas, feriados e isolamento público. A página pública foi carregada no navegador local usando o servidor da pasta de avaliação; o CSS responsivo respondeu HTTP 200, o calendário mostrou a escala fictícia de QA e o layout foi medido em 1366, 390 e 1920 px sem rolagem horizontal na página. Em 390 px, o navegador reportou largura de conteúdo 375 px por causa da barra vertical; a área principal manteve 10 px de margem. Isso não valida a interface desktop inteira nem substitui Windows limpo, outro dispositivo LAN, alteração real do Firewall ou update de produção.

Pacote de avaliação mais recente: [`MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip`](./artifacts/MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.zip), SHA-256 `1C6A75F9F6B91BBE27FE6AA190371B8A305BE1BBC2AA0992D8EEADAAB6E9D5A9` (sidecar: [`MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.sha256`](./artifacts/MultiScala-win-x64-desktop-evaluation-0.3.0-20261214-r2.sha256)); pasta: [`win-x64-desktop-v0.3.0-evaluation-20261214-r2/`](./artifacts/win-x64-desktop-v0.3.0-evaluation-20261214-r2/). O arquivo contém 36 entradas, incluindo desktop, servidor, auxiliar, assets públicos e dependência SQLite. Extraia o ZIP inteiro e execute `MultiScala.exe` da pasta extraída; não execute diretamente de dentro do ZIP nem copie apenas o EXE. É pacote local de avaliação, ainda não certificado em Windows limpo. O executável r2 foi iniciado nesta máquina para verificação; a instância antiga foi encerrada normalmente. O legado [`artifacts/MultiScala-win-x64.zip`](./artifacts/MultiScala-win-x64.zip) é somente navegador e não é o aplicativo desktop.

## Limites e próximos passos

- A validação 5×2 e métricas em minutos não são análise jurídica. Regras aplicáveis dependem de atividade, município, instrumentos CCT/ACT e exceções; veja [`docs/LEGAL_REFERENCES.md`](./docs/LEGAL_REFERENCES.md).
- Ainda faltam cenários de aceite completos do prompt, validação visual abrangente da administração desktop e PDFs, prova de acesso LAN em segundo dispositivo, teste de Firewall real, execução de instalação/rollback de atualização em VM e provisionamento de chave pública de produção. A rastreabilidade mede 22/38 (57,89%) dos critérios-resumo da seção 40; isso não significa que 57,89% de todas as cláusulas de três documentos tenham sido concluídas.
- A consulta read-only ao GitHub encontrou a lista de releases vazia. Nenhuma release foi criada/publicada e nenhum remote/visibilidade do repositório foi alterado.

## Documentação

- Requisitos originais: [`documentos/MultiScala.md`](./documentos/MultiScala.md).
- Complementos do motor e das regras operacionais: [`documentos/AprimoramentoMotorEscalas.md`](./documentos/AprimoramentoMotorEscalas.md).
- Complemento operacional e visual mais recente: [`documentos/Complemento Operacional e Visual.md`](./documentos/Complemento%20Operacional%20e%20Visual.md).
- O conteúdo desses documentos é a especificação desejada, não evidência de implementação concluída; consulte a rastreabilidade e o relatório para o estado validado.

[Build e pacote](./docs/BUILD.md) · [Testes](./docs/TESTING.md) · [Arquitetura](./docs/ARCHITECTURE.md) · [Banco local](./docs/DATABASE.md) · [Segurança](./docs/SECURITY.md) · [Rede](./docs/NETWORK.md) · [PDF](./docs/PDF_EXPORT.md) · [Updates](./docs/UPDATES.md) · [Referências jurídicas](./docs/LEGAL_REFERENCES.md) · [Changelog](./CHANGELOG.md).
