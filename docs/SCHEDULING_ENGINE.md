# Motor de escalas (estado implementado)

Este documento descreve o comportamento do motor no build de avaliação `0.3.0`; não transforma funcionalidades futuras em garantias. Para o contrato HTTP detalhado, consulte [API_CONTRACT.md](../src/MultiScala.Api/API_CONTRACT.md). Regras de produto estão em [BUSINESS_RULES.md](./BUSINESS_RULES.md).

## Modelo temporal

- O regime suportado é 5×2: cada semana operacional completa, de domingo a sábado, tem cinco dias de trabalho e dois dias ordinários de folga por colaborador. Semanas podem cruzar meses/anos; escalas adjacentes existentes fornecem contexto de borda.
- Durações e jornadas são armazenadas/calculadas em minutos inteiros. Horário habitual pode ser definido por dia da semana e ID de turno; exceção datada tem precedência para a marcação correspondente. O registro da escala mantém snapshot de turno/horário para preservar o histórico.
- A estrutura de demanda pode ser recorrente por dia da semana ou específica por data, agregada ou delimitada por setor/grupo/subgrupo/turno, com mínimo e máximo. Regras sobrepostas acumulam.

## Geração de rascunho

`POST /api/schedules/generate` seleciona colaboradores ativos do setor e cria um rascunho determinístico para mês/setor. A implementação atual aplica indisponibilidades, férias/licenças que bloqueiam trabalho, feriados sem expediente, folgas requeridas, turnos/exceções, demandas diárias/dominicais, limites de grupo/subgrupo, limite de dias consecutivos, regras de folga por escopo, relações entre colaboradores, âncoras/bloqueios já existentes e folga retroativa configurada.

O algoritmo usa busca limitada/heurística, não é um solucionador completo nem demonstra que qualquer escala viável foi encontrada. Ele tenta ajustes de cobertura que mantenham 5×2 e as restrições duras; se não encontrar uma atribuição dentro dos limites, retorna conflito e não persiste um rascunho inválido. Cancelamento de requisição também descarta a transação incompleta. Geração normal não sobrescreve rascunho existente.

## Ajustes manuais e propostas

Uma edição manual em rascunho registra uma âncora independente do bloqueio administrativo explícito. A ação de proposta cria outro rascunho para o mesmo período, preservando a origem. O solver mantém estados de trabalho/folga como preferências para minimizar mudanças e trata células manualmente ancoradas ou explicitamente bloqueadas como fixas. A âncora manual não é autorização para violar folga retroativa; somente bloqueio explícito é exceção pontual. Se não houver solução, a proposta falha integralmente e o rascunho de origem permanece intacto.

Bloqueio de empregado ou de data inteira ainda não está disponível. A proposta não corrige a origem em lugar do administrador; é necessário revisar diferenças, validar a nova escala e publicar explicitamente.

## Rodízio dominical e folga retroativa

O rodízio dominical estrito é opcional. Quando ativado, exige meta dominical exata e prioriza, por setor, quem tem menos domingos em escalas publicadas. Rascunhos não avançam histórico. Ausência e folga bloqueada podem pular elegíveis sem consumir sua vez. Existem alertas de ordem/meta na validação; a cobertura justa para qualquer quadro e todos os casos de entrada/saída ainda requer avaliação ampla.

A folga retroativa é opcional por colaborador. Sua configuração identifica dia de referência (segunda a sábado), domingo da semana de referência e vigência inclusiva. Enquanto vigente, o dia calculado deve ser um dos dois dias de folga semanal; o motor o fixa e redistribui a outra folga quando possível. Não há inferência automática da referência para colaboradores existentes.

## Validação e publicação

A validação verifica calendário, semanas 5×2 completas, demandas configuradas, férias/ocorrências bloqueantes, feriados, limites consecutivos, relações entre colaboradores e regras de domingo/folga retroativa. Quando dados vizinhos do mês faltam, a validação informa que semanas de borda não foram avaliadas integralmente. Métricas de horas e intervalos são consultivas, não certificação trabalhista.

Erros impedem publicação. Avisos podem descrever diferença contratual ou recomendação consultiva. Uma publicação é imutável; restauração cria novo rascunho. A consulta pública lê somente escalas publicadas, com projeção reduzida.

## Limitações conhecidas

- Não há prova de completude/otimalidade da busca; uma falha pode significar conflito real ou limite da busca.
- O conjunto integral de legislação, convenções coletivas, regras municipais, vários regimes de descanso e política especial de feriados não está modelado.
- A rotação dominical e fairness com equipes desiguais precisam de cobertura adicional de cenários e revisão de domínio.
- Bloqueios por pessoa/data inteira, histórico interativo de rotação e certos objetivos avançados de otimização não estão disponíveis.
- Testes automatizados não substituem avaliação visual do desktop, do PDF impresso nem validação com dados reais anonimizados.
