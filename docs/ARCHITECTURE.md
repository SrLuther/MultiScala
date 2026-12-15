# Arquitetura atual

## Componentes

- `MultiScala.Desktop`: host WinForms nativo. O usuário inicia `MultiScala.exe`; ele inicia e acompanha seu próprio servidor e mostra a administração em janela nativa.
- `MultiScala.Api`: servidor local ASP.NET Core, persistência SQLite e endpoints. A administração usa listener loopback autenticado; o listener público serve somente assets e consulta de escalas publicadas.
- `MultiScala.Infrastructure`: backup SQLite, geração PDF, QR offline, Firewall Windows, verificação de releases e update transacional.
- `MultiScala.UpdateHelper`: processo auxiliar self-contained para aplicar atualização após o aplicativo principal encerrar, com native libraries incluídas para self-extract.

Versão dos assemblies e pacotes é centralizada em [`Directory.Build.props`](../Directory.Build.props). O banco fica por padrão no diretório de dados local do usuário e não deve ser colocado junto aos executáveis.

## Fronteiras de confiança

- Regras administrativas e autorização são verificadas no backend, não apenas escondidas na UI.
- A superfície pública não recebe rotas administrativas nem DTOs de rascunhos; expõe projeção mínima de escala publicada.
- O arquivo SQLite local não constitui fronteira contra administrador do Windows, que pode inspecioná-lo ou alterá-lo.
- Firewall e updates são fluxos explícitos/locais. A implementação de Firewall tem escopo restrito, porém nenhuma regra real foi alterada; o updater recusa confiar na chave placeholder.
- GitHub é opcional; consulta de release não é dependência da operação offline. Não existe release publicada no momento desta revisão.

## Modelo de escalas

O schema evolui por migrações até v13. v11 acrescenta jornadas/contratos e vigência do vínculo; v12 congela efeitos e observações públicas de ocorrências; v13 acrescenta escopo/atividade e regras especiais com snapshots de feriados, além das capacidades anteriores de turnos, grupos/subgrupos, limites, relações de pares, folga retroativa e âncoras de edição manual. O modelo suporta múltiplos turnos diários com IDs estáveis, horários/exceções por turno e snapshots por marcação; vários dias da semana podem compartilhar o mesmo horário. Grupos podem alternar entre turnos base/alternativo por paridade mensal. O dimensionamento por data aceita mínimo/máximo por setor/grupo/subgrupo/turno; mínimo igual ao máximo representa quantidade exata. As regras de folga admitem mínimo/máximo por dia e turno, com validação da edição manual. A busca 5×2 permanece limitada a 250.000 nós; conflitos e limites impedem persistir rascunho inválido. A validação de jornada é consultiva e não certifica conformidade jurídica nem cobertura legal.

## Verificação e limites

Build Release da solution passou com 0 warnings/0 errors; API Smoke, infraestrutura/backup/PDF/update e folga retroativa foram executados nesta revisão. Os cenários cobrem proposta com domingo manual e mudança mínima, 5×2 em quatro semanas completas/12 descansos para seis colaboradores, origem imutável, rollback de conflito impossível e migrações v9→v13 em fixture; o harness retroativo passou 35 verificações de integração. A formatação passou. A página pública do pacote r2 foi carregada em navegador e medida em larguras desktop/móvel; inspeção visual completa da administração desktop, Windows limpo, acesso LAN de segundo dispositivo, alteração real de Firewall, update por release e revisão jurídica qualificada continuam pendentes. Veja [`TESTING.md`](./TESTING.md) e a [matriz de rastreabilidade](./REQUIREMENTS_TRACEABILITY.md).
