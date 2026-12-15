# Rastreabilidade — Aprimoramento do motor e regras operacionais

Complementa [`REQUIREMENTS_TRACEABILITY.md`](./REQUIREMENTS_TRACEABILITY.md), que cobre os critérios do prompt original. O texto fonte está preservado em [`AprimoramentoMotorEscalas.md`](../documentos/AprimoramentoMotorEscalas.md). “Parcial” significa que há suporte real, mas não para todo o requisito composto; não equivale a atendimento completo.

## Situação por seção

| Seção | Tema | Situação comprovada / lacuna principal |
|---:|---|---|
| 1 | Objetivo e evolução incremental | Parcial. A fundação existe e foi ampliada sem reconstrução; o complemento inteiro ainda não foi implementado. |
| 2 | Coordenação | Em andamento. Foram usados até três subagentes especializados nesta revisão; integração e validação cabem ao agente principal. |
| 3 | Universalização e precedência | Parcial. Setores, grupos, subgrupos e turnos são configuráveis; faltam funções/equipes e hierarquia geral para empresa, período e níveis específicos. |
| 4 | Regime 5×2 e continuidade | Parcial. Busca semanal domingo–sábado e continuidade por calendários adjacentes existem; cobertura quando o calendário adjacente não está disponível e semântica das ausências ainda são incompletas. |
| 5 | Folgas condicionadas ao domingo | Parcial. Regra semanal por dia com máximo de folgas (0 proíbe), escopos cumulativos setor/grupo/subgrupo e hard constraints na geração/validação foi implementada e validada. Ainda não existem dias elegíveis por trabalhador nem um número diferente de folgas ordinárias condicionado ao domingo. |
| 6 | Dimensionamento diário | Parcial. Regras de mínimo/máximo por data específica ou dia da semana recorrente, cumulativas e escopadas por setor/grupo/subgrupo/turno, estão implementadas; o smoke API reporta 190 checks aprovados e inclui round-trip HTTP, rejeição de seletores inválidos/duplicados, aplicação combinada na geração/validação e supressão em feriado fechado. Permanecem ausentes máximos de folga como parte do mesmo modelo de dimensionamento, funções obrigatórias, seleção manual/mista e seleção automática orientada por histórico geral. |
| 7 | Rodízio de domingos | Parcial. A configuração estrita (equipe exata), priorização por menor número de domingos publicados no setor, exclusão de ausências/bloqueios e do limite de dias consecutivos, continuidade entre períodos publicados, validação de edições e não avanço por rascunhos estão implementados. O smoke API cobre ciclo não divisível, férias e rascunhos. Faltam painel visual de estado dos ciclos, regras completas de admissão/desligamento e controles/ajustes administrativos por ciclo. |
| 8 | Rodízio de folgas em outros dias | Ausente. Não há ciclos independentes configuráveis de folga aos sábados ou outros dias. |
| 9 | Restrições entre colaboradores | Parcial. Existem trabalho em conjunto e folgas não coincidentes; faltam escopos temporais, turnos diferentes, tipos de ausência e presença por função/cobertura de grupo. |
| 10 | Cobertura mínima por turno | Parcial. Demanda mínima/máxima por turno e escopos de grupo/subgrupo existem; faltam funções obrigatórias e composição completa com critérios administráveis. |
| 11 | Inversão de turnos | Parcial. Grupo pode alternar turnos base/alternativo por paridade mensal com snapshots; faltam periodicidade/data inicial/ordem arbitrárias, exceções e suspensões individuais. |
| 12 | Equipes pares, ímpares e desiguais | Implementado no algoritmo atual sem pressuposto de paridade; cobertura de testes de todos os tamanhos/disponibilidades continua parcial. |
| 13 | Feriados e datas especiais | Parcial. Cadastro/importação e indicação de expediente existem; falta política por feriado para operação reduzida, rodízio, turnos, véspera e dimensionamento. |
| 14 | Categorias predefinidas de ausência | Parcial. Catálogo inicial parametrizável inclui as categorias solicitadas e preserva os seis tipos legados; efeitos legais e de jornada/rodízio não são automáticos e exigem configuração/implementação adicional. |
| 15 | Categorias personalizadas | Parcial. CRUD autenticado, campos de cor/sigla/descrição, efeitos configuráveis, nota privada e desativação histórica existem. Bloqueio de trabalho e folga ordinária são aplicados; efeitos de horas, rodízio e visibilidade pública continuam como metadados. |
| 16 | Férias e afastamentos | Parcial. Registro pode vincular categoria, bloquear trabalho e contar como folga ordinária; falta regeneração apenas do período afetado e efeito configurável sobre o rodízio. |
| 17 | Folgas obrigatórias e exceções | Parcial. Preferência/folga obrigatória e indisponibilidade existem; faltam turno/horário excepcional completo e privacidade de observação administrativa. |
| 18 | Bloqueios e geração parcial | Parcial. Bloqueio por célula é preservado ao criar nova proposta; faltam locks por colaborador/data/semana/grupo/setor e regeneração seletiva. |
| 19 | Remanejamento de turno | Parcial. Remanejamento pontual com snapshot existe; falta registrar exceção auditável com motivo, regra, data e autor. |
| 20 | Troca entre colaboradores | Ausente/parcial. Não há fluxo próprio que simule e valide consequências de uma troca antes de confirmá-la. |
| 21 | Regras obrigatórias e preferenciais | Parcial. Há algumas regras/preferências especializadas; faltam pesos/prioridades configuráveis e otimização geral. |
| 22 | Diagnóstico de conflitos | Parcial. Erros tipados bloqueiam uma escala inválida; não há explicação completa de conjunto mínimo de causas. |
| 23 | Sugestões de correção | Ausente. Validação informa falhas, mas não oferece alternativas calculadas e comparáveis para resolvê-las. |
| 24 | Indicadores operacionais | Parcial. Métricas individuais existem; faltam totais e déficits/excedentes por dia, turno e função diretamente nas matrizes/calendários. |
| 25 | Jornadas e cálculos | Parcial. Minutos inteiros, horários por dia/turno e pausas existem; categorias especiais e validações legais configuráveis permanecem incompletas. |
| 26 | Interface administrativa | Parcial. Abas e configurações existem; não cobrem toda a organização e os controles avançados ainda não estão completos. |
| 27 | Calendários, cores, PDFs | Parcial. Matriz/calendário, domingos, legenda básica e PDFs existem; falta representação/legenda das categorias ainda não modeladas e validação visual/ impressão. |
| 28 | Preservação das funções anteriores | Parcial. Build e harnesses direcionados cobrem fluxos existentes; não houve regressão exaustiva nem validação visual integral. |
| 29 | Estratégia permanente de testes | Implementada em `AGENTS.md` e `docs/TESTING.md`; smoke API direcionado valida persistência, ciclo dominical estrito, publicação sucessiva, férias e rascunhos sem avançar histórico. O helper do ciclo regressivo do complemento visual passou 19/19 checks (execução pelo coordenador). |
| 30 | Cenários representativos | Parcial. Há testes de conflitos, turnos, folgas, feriados, bloqueios e migrações; as novas combinações listadas no prompt ainda não estão cobertas. |
| 31 | Desempenho e estados do solver | Parcial. Busca limitada/cancelável, backtracking e rollback existem; faltam progresso/cancelamento na UI e distinção formal entre ótimo, solução válida, impossibilidade comprovada e limite atingido. |
| 32 | Versionamento e changelog | Implementado para a versão local de avaliação 0.3.0; sem lançamento estável. |
| 33 | Documentação permanente | Parcial. Fonte e rastreabilidade foram preservadas; regras ainda não implementadas devem permanecer identificadas como pendentes. |
| 34 | Entrega local | Pacote win-x64 v0.3.0 integrado foi reconstruído, hashificado e aberto nesta máquina para avaliação; não é release estável nem foi testado em Windows limpo. |
| 35 | Relatório | Relatório intermediário atualizado com evidências e lacunas. O percentual consolidado dos três prompts aguarda decomposição atômica dos subrequisitos compostos. |
| 36 | Diretriz final | Em andamento. A implementação integral requer novas fatias e validação prática do responsável. |

## Fatias validadas nesta integração

- Limites máximos de folga por dia da semana, escopados por setor/grupo/subgrupo, persistidos e aplicados durante geração/validação após edição.
- Dimensionamento recorrente por dia da semana combinado com regras por data específica, com escopos atuais e mínimo/máximo; o smoke API passou com 190 checks, cobrindo persistência HTTP, validação dos seletores, aplicação cumulativa na geração/validação e exceção de feriado fechado.
- Rodízio estrito de domingos configurável, com meta exata, prioridade por participação histórica publicada, inelegibilidade por indisponibilidade/limite consecutivo, histórico não avançado por rascunhos e validação da ordem após edição.
- Feriados sem expediente zeram cobertura regular e contam como descanso 5×2 sem contar como folga ordinária.
- O helper determinístico de dia retroativo passou 19/19 verificações; a integração implementou cadastro individual, persistência atual schema v13 (folga retroativa na v9, âncora manual independente na v10; v11–v13 adicionaram contrato, snapshots e políticas de feriado), vigência inclusiva na UI/API e aplicação/validação no solver. O harness dedicado passou 19 verificações determinísticas e 35 de integração. Regras específicas de coincidência com feriados continuam pendentes.

A validação visual da administração continua pendente. As próximas lacunas de alto impacto incluem dias de folga elegíveis por colaborador, ciclos independentes de sábados/outros dias, painel do ciclo dominical, funções obrigatórias, otimização/sugestões, trocas e recálculo parcial.

## Leitura do percentual

Não se atribui percentual global pela contagem destas 36 seções: cada linha agrega números diferentes de subrequisitos, e “parcial” não pode ser contado como integralmente atendida. Os 190 checks do smoke são casos de validação, não requisitos atendidos, e não são usados como numerador. Para calcular uma cobertura percentual reproduzível, cada cláusula normativa funcional deverá ser decomposta em critério atômico identificável; o numerador contará somente critérios integralmente implementados e verificados por evidência direta, e o denominador contará todos os critérios atômicos enumerados. Até que esse inventário seja concluído, não há percentual atômico consolidado defensável. O relatório deve separar critérios completos, parciais, ausentes e pendentes de ambiente.
