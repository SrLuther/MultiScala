# Testes e validação

## Estratégia

Antes de validar uma mudança, identifique arquivos e comportamentos alterados, dependências diretas e riscos indiretos relevantes. Priorize testes direcionados, build/format e verificações de segurança/dados aplicáveis. A suíte completa fica para mudanças arquiteturais amplas, componentes centrais, regressões comprovadas, segurança/integridade ou solicitação expressa. Registre o que passou, falhou, foi ignorado por falta de impacto e permanece pendente por ambiente.

Não confunda smoke de serviço com aceite visual do produto, teste em fixture com dados reais, listener local com acesso LAN, assinatura de fixture com release real, ou runner falso com alteração real do Firewall. Após validação técnica, disponibilize o pacote de avaliação sem publicar automaticamente uma release estável.

## Rodada de 14/12/2026

Arquivos/comportamentos de foco: `ServerListenerOptions.cs` e smoke API (allowlist de `public-enhancements.css`); assets públicos e renderização responsiva; publicação Windows x64; documentação de versão, pacote e critérios pendentes. Risco indireto: expor assets públicos sem abrir rotas administrativas — verificado pelo teste HTTP e pelos testes de negação do listener.

Build e harnesses executados:

```powershell
dotnet build MultiScala.sln --configuration Release --no-restore --no-incremental -m:1
dotnet run --project tests/MultiScala.Api.SmokeTests/MultiScala.Api.SmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.Infrastructure.BackupSmokeTests/MultiScala.Infrastructure.BackupSmokeTests.csproj --configuration Release --no-build
dotnet run --project tests/MultiScala.Infrastructure.SmokeTests/MultiScala.Infrastructure.SmokeTests.csproj --configuration Release --no-build
dotnet run --project tests/MultiScala.RetroactiveRest.SmokeTests/MultiScala.RetroactiveRest.SmokeTests.csproj --configuration Release --no-build
```

Resultados observados: build Release passou com 0 avisos/erros; quatro harnesses passaram; folga retroativa passou 19 testes determinísticos e 35 de integração. A API Smoke passou com o GET HTTP real da folha CSS responsiva, restore de escala publicada preservando snapshots v12/v13, projeção pública de feriados, isolamento de rotas administrativas e testes de reproposta 5×2. Backup/PDF cobriu integridade e restore SQLite, PDF matriz/calendário e textos de feriado. Infraestrutura/update cobriu assinatura de fixture, pré-checagem de espaço, QR e rollback simulado; não alterou Firewall real nem atualizou uma instalação real.

O navegador carregou a pasta publicada r2 em `127.0.0.1`, respondeu 200 para `/public/`, `/public/public-enhancements.css` e a consulta de janeiro/2027, e exibiu calendário com seis colaboradores fictícios e feriado. Medições em viewports de 1366×768, 390×844 e 1920×1080 retornaram largura do documento igual ou menor que a área cliente e conteúdo principal de 10 px das bordas em janela comum ou centralizado em janela larga. Em mobile, a barra vertical reduziu a área cliente observada para 375 px. Não é uma validação de aparelho físico.

Após adicionar a asserção HTTP do CSS, `dotnet format MultiScala.sln --verify-no-changes --no-restore` passou e o build completo Release foi repetido com 0 avisos/erros. Documentos Markdown não exigem build.

## Não executado / ainda pendente

- Desktop r2 foi iniciado após fechamento normal da instância `final-04`. A janela respondeu; `/api/status` administrativo deu 200; `/public/` e CSS deram 200; `/api/status` no listener público deu 404. Não foram executados os fluxos administrativos após login nem o ciclo de persistência/reabertura.
- Windows limpo sem SDK, execução offline completa e ciclo completo de persistência no desktop.
- Segundo dispositivo na LAN e leitura de QR por telefone/dispositivo externo.
- Alteração real de Firewall; todas as verificações automatizadas usaram runner falso.
- Release GitHub assinada, chave pública de produção e instalação/rollback de update em VM.
- Revisão visual abrangente da interface administrativa e impressão/clipping do PDF.
- Auditoria trabalhista/jurídica qualificada.

A seção 40 do prompt base está em 22/38 critérios verificados (57,89%), conforme [rastreabilidade](./REQUIREMENTS_TRACEABILITY.md). Este número não mede todas as cláusulas detalhadas do prompt nem dos complementos.
