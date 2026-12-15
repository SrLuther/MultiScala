# MULTISCALA — APRIMORAMENTO DO MOTOR DE ESCALAS E REGRAS OPERACIONAIS

## 1. OBJETIVO
Evolua a versão existente do MultiScala, ampliando significativamente a capacidade de configuração, geração automática, organização e validação de escalas de trabalho.

Esta solicitação é complementar ao prompt original de desenvolvimento. Portanto, nenhuma funcionalidade anteriormente implementada deverá ser removida, descaracterizada ou prejudicada.

O objetivo é tornar o MultiScala capaz de atender empresas de diferentes portes, segmentos e estruturas operacionais, sem depender de regras específicas de determinada atividade empresarial.

Não reconstrua o projeto do zero. Analise a implementação existente, identifique o que já está funcional, aproveite os recursos disponíveis e implemente somente as melhorias, complementações e correções necessárias.

## 2. COORDENAÇÃO E SUBAGENTES
O Codex deverá atuar como coordenador principal, utilizando até três subagentes especializados, conforme a necessidade:

- Subagente 1: motor de escalas, regras operacionais, algoritmos e cálculos.
- Subagente 2: interface, configurações administrativas, calendários e experiência do usuário.
- Subagente 3: persistência, integração, segurança, testes direcionados e distribuição.
O Codex principal deverá coordenar, integrar, revisar e validar as alterações.

Evite que diferentes agentes executem o mesmo trabalho ou modifiquem simultaneamente os mesmos arquivos sem coordenação.

Priorize eficiência, execução paralela e aproveitamento da arquitetura existente.

Não utilize todos os subagentes obrigatoriamente quando a complexidade da tarefa não justificar.

## 3. UNIVERSALIZAÇÃO DO SISTEMA
O MultiScala deverá ser independente do segmento empresarial.

Não utilize nomes de setores específicos como parte das regras, configurações obrigatórias ou estruturas permanentes do código.

Todos os setores, grupos, subgrupos, equipes, funções e turnos deverão ser definidos pelo administrador.

As regras deverão ser configuráveis, conforme aplicável, nos seguintes níveis:

- Empresa.
- Setor.
- Grupo.
- Subgrupo.
- Equipe.
- Turno.
- Colaborador.
- Dia da semana.
- Data específica.
- Período determinado.
Permita habilitar, desabilitar e parametrizar regras individualmente.

Uma configuração aplicada a determinado setor não deverá interferir indevidamente nos demais.

Estabeleça uma hierarquia clara de precedência entre configurações gerais e específicas.

## 4. REGIME 5×2 E CONTINUIDADE SEMANAL
Mantenha exclusivamente o regime 5×2 nesta etapa do desenvolvimento.

Regras fundamentais:

- Cinco dias de trabalho por semana.
- Duas folgas ordinárias por semana.
- Folgas consecutivas ou não consecutivas.
- Semana operacional de domingo a sábado.
- Continuidade das semanas entre meses e anos.
O motor deverá considerar a semana completa, mesmo quando parte dela estiver localizada no mês anterior ou posterior.

Não reinicie a contagem de folgas simplesmente porque ocorreu uma mudança de mês ou ano.

Quando existirem férias, licenças, feriados sem expediente ou outras ausências especiais, aplique o tratamento correspondente à categoria, sem obrigar artificialmente o colaborador a trabalhar cinco dias quando isso não for aplicável.

## 5. FOLGAS CONDICIONADAS AO DOMINGO
Implemente corretamente a seguinte lógica:

- Quem trabalha no domingo deverá receber duas folgas ordinárias nos demais dias da semana.
- Quem folga no domingo deverá receber mais uma folga ordinária durante a mesma semana.
Permita configurar quais dias da semana estarão disponíveis para distribuição das folgas restantes.

Exemplos de configurações possíveis:

- Folgas permitidas de terça-feira a sábado.
- Segunda-feira sem folgas.
- Apenas uma folga permitida no sábado.
- Quantidades diferentes de folgas permitidas em cada dia.
- Restrições específicas por grupo ou turno.
Essas configurações não deverão ser obrigatórias para todos os setores.

O administrador deverá conseguir definir livremente os dias elegíveis e seus respectivos limites.

## 6. DIMENSIONAMENTO DIÁRIO
Amplie as configurações de dimensionamento operacional.

Permita estabelecer, por dia da semana ou data específica:

- Quantidade exata de colaboradores trabalhando.
- Quantidade mínima de colaboradores trabalhando.
- Quantidade máxima de colaboradores trabalhando.
- Quantidade máxima de colaboradores de folga.
- Quantidade mínima de colaboradores por turno.
- Quantidade mínima por grupo ou subgrupo.
- Obrigatoriedade de presença de determinadas funções.
Permita também determinar que todos os colaboradores disponíveis deverão trabalhar em determinada data.

O dimensionamento deverá considerar férias, afastamentos, licenças, folgas obrigatórias e demais restrições.

O administrador deverá poder selecionar:

- Todos os colaboradores automaticamente.
- Todos os colaboradores manualmente.
- Parte dos colaboradores manualmente, deixando as vagas restantes para seleção automática.
O motor deverá identificar os colaboradores mais adequados considerando as regras e o histórico existente.

Não utilize simplesmente a ordem de cadastro como critério de seleção.

## 7. RODÍZIO DE DOMINGOS
Implemente ou aprimore o rodízio de domingos.

O administrador deverá poder configurar quantos colaboradores trabalharão aos domingos.

Quando o rodízio estrito estiver habilitado, nenhum colaborador deverá repetir sua participação antes que os demais colaboradores elegíveis tenham participado do ciclo.

O sistema deverá:

- Identificar os participantes do ciclo atual.
- Identificar quem ainda não participou.
- Registrar a ordem das participações.
- Preservar o histórico entre meses e anos.
- Considerar férias e afastamentos.
- Considerar admissões e desligamentos.
- Suportar equipes pares e ímpares.
- Suportar quantidades variáveis de trabalhadores por domingo.
- Tratar corretamente a transição entre ciclos.
- Permitir ajustes manuais autorizados.
Caso um domingo exija mais colaboradores do que os restantes no ciclo atual, complete primeiro o ciclo existente e utilize o próximo ciclo para preencher as vagas restantes, evitando duplicidade de seleção na mesma data.

Não reinicie o rodízio arbitrariamente.

A geração de rascunhos não deverá modificar definitivamente o histórico dos rodízios publicados.

Permita que o administrador consulte visualmente o estado de cada ciclo.

## 8. RODÍZIO DE FOLGAS AOS SÁBADOS E OUTROS DIAS
Implemente um mecanismo de rodízio de folgas aplicável a qualquer dia da semana.

O administrador deverá poder determinar, por exemplo:

- Apenas um colaborador poderá folgar em determinado dia da semana.
- O colaborador que recebeu essa folga não poderá recebê-la novamente antes dos demais participantes elegíveis.
- A quantidade de folgas poderá variar conforme o setor.
- O rodízio poderá ser obrigatório ou preferencial.
O mecanismo deverá permitir rodízios independentes.

Exemplos:

- Rodízio de trabalho aos domingos.
- Rodízio de folgas aos sábados.
- Rodízio de trabalho em feriados.
- Rodízio de folgas em outros dias específicos.
Os ciclos deverão permanecer independentes, preservando seus respectivos históricos.

Permita configurar se uma indisponibilidade temporária suspende a participação do colaborador ou adia sua vez no ciclo.

## 9. RESTRIÇÕES ENTRE COLABORADORES
Implemente regras de relacionamento entre colaboradores.

O administrador deverá poder definir:

- Colaboradores que não podem folgar simultaneamente.
- Colaboradores que não podem ficar ausentes simultaneamente.
- Colaboradores que precisam trabalhar juntos.
- Colaboradores que precisam trabalhar em turnos diferentes.
- Grupos que não podem ficar completamente ausentes.
- Quantidade mínima de integrantes de determinado grupo que precisam trabalhar.
- Presença obrigatória de determinadas funções ou responsáveis.
Permita aplicar essas restrições a dias específicos, períodos ou permanentemente.

Diferencie folga ordinária de indisponibilidade por férias ou afastamento, permitindo configurar quais situações serão consideradas pela restrição.

Caso uma regra seja impossível de cumprir devido a uma ausência obrigatória, apresente o conflito claramente.

Não escale um colaborador indisponível para satisfazer artificialmente uma regra.

## 10. COBERTURA MÍNIMA POR TURNO
O sistema deverá permitir definir cobertura mínima independente para cada turno.

Exemplos genéricos:

- Determinado dia exige três colaboradores na abertura.
- Determinado dia exige três colaboradores no fechamento.
- Outro dia exige apenas dois colaboradores em determinado turno.
Esses valores são exemplos e não deverão ser fixados no código.

O motor deverá considerar simultaneamente:

- Quantidade total de colaboradores.
- Distribuição entre turnos.
- Grupos existentes.
- Folgas.
- Férias.
- Ausências.
- Restrições individuais.
- Horários especiais.
Permita remanejamentos pontuais entre turnos quando necessários e autorizados pelas configurações.

Esses remanejamentos não deverão modificar permanentemente o grupo original do colaborador.

## 11. INVERSÃO PERIÓDICA DE TURNOS
Implemente ou aprimore a alternância automática de turnos.

O administrador deverá poder configurar:

- Grupos participantes.
- Turnos envolvidos.
- Periodicidade.
- Data inicial.
- Ordem de alternância.
- Exceções individuais.
- Suspensões temporárias.
Exemplo:

Em determinado mês, um grupo permanece na abertura e outro no fechamento. No mês seguinte, os grupos invertem seus turnos.

A inversão deverá preservar:

- Composição dos grupos.
- Folgas anteriormente estabelecidas.
- Férias.
- Licenças.
- Restrições.
- Histórico de rodízios.
- Datas bloqueadas.
A inversão de turnos não deverá provocar automaticamente uma redistribuição completa das folgas.

Quando a nova distribuição gerar um conflito operacional, apresente o problema e permita ajustes pontuais.

## 12. EQUIPES PARES, ÍMPARES E DESIGUAIS
O motor deverá suportar equipes com diferentes quantidades de colaboradores.

Não presuma que:

- Todos os grupos possuem o mesmo tamanho.
- Todos os setores possuem quantidade par de colaboradores.
- Todos os colaboradores estão disponíveis durante o mês inteiro.
- A quantidade de colaboradores permanecerá constante.
- Todos os turnos possuem a mesma necessidade operacional.
O sistema deverá adaptar a geração às mudanças de disponibilidade, preservando o máximo possível das regras e decisões existentes.

## 13. FERIADOS E DATAS ESPECIAIS
Permita configurar individualmente o comportamento de feriados e datas especiais.

O administrador deverá poder determinar:

- Funcionamento normal.
- Funcionamento reduzido.
- Ausência de expediente.
- Horários especiais.
- Quantidade específica de trabalhadores.
- Presença obrigatória de todos os colaboradores disponíveis.
- Aplicação de rodízio.
- Restrições de folgas nas datas próximas.
Quando configurado como descanso adicional, um feriado sem expediente não deverá consumir uma das duas folgas ordinárias.

Permita configurar restrições relacionadas a:

- Dia anterior ao feriado.
- Dia posterior ao feriado.
- Vésperas de datas especiais.
- Períodos de maior demanda.
- Datas personalizadas.
Essas regras deverão ser opcionais e parametrizáveis.

O sistema deverá identificar quando a combinação entre feriados, folgas ordinárias e cobertura mínima tornar determinada semana inviável.

## 14. CATEGORIAS PREDEFINIDAS DE AUSÊNCIAS
Implemente um cadastro organizado de ausências, licenças, afastamentos e folgas especiais.

Disponibilize inicialmente as seguintes categorias predefinidas:

- Folga ordinária.
- Folga compensatória.
- Folga especial.
- Férias.
- Licença por casamento — licença gala.
- Licença por falecimento — licença nojo.
- Licença-maternidade.
- Licença-paternidade.
- Licença por adoção.
- Afastamento médico.
- Afastamento previdenciário.
- Afastamento por acidente de trabalho.
- Doação voluntária de sangue.
- Comparecimento judicial.
- Alistamento eleitoral.
- Obrigações relacionadas ao serviço militar.
- Realização de exames preventivos previstos em lei.
- Acompanhamento familiar em situações previstas em lei.
- Licença remunerada.
- Licença não remunerada.
- Ausência justificada.
- Ausência injustificada.
- Descanso adicional.
- Outros — categoria personalizada.
Não trate todas essas categorias como folgas ordinárias.

Não atribua automaticamente os mesmos efeitos trabalhistas a categorias diferentes.

A inclusão de uma categoria no sistema não significa que exista um direito legal irrestrito à sua utilização.

As condições legais, quando aplicáveis, deverão ser verificadas em fontes oficiais atualizadas.

## 15. CATEGORIAS PERSONALIZADAS
O administrador deverá poder criar categorias adicionais de ausência.

Cada categoria deverá permitir configurar:

- Nome.
- Sigla.
- Descrição.
- Cor.
- Período de aplicação.
- Situação ativa ou inativa.
- Impedimento de trabalho.
- Contabilização como folga ordinária.
- Tratamento na jornada prevista.
- Tratamento nos rodízios.
- Tratamento na disponibilidade operacional.
- Visibilidade pública.
- Observação administrativa privada.
- Observação pública.
Permita editar categorias existentes sem modificar indevidamente o histórico das escalas já publicadas.

Não permita que configurações administrativas sobreponham direitos trabalhistas obrigatórios.

Informações pessoais sensíveis deverão permanecer privadas por padrão.

## 16. FÉRIAS E AFASTAMENTOS
Ao cadastrar férias ou afastamentos, o sistema deverá retirar o colaborador da disponibilidade operacional durante todo o período informado.

O motor deverá reorganizar os demais colaboradores considerando:

- Cobertura mínima.
- Dimensionamento diário.
- Rodízios.
- Grupos.
- Turnos.
- Folgas obrigatórias.
- Restrições existentes.
Permita reorganizar somente o período afetado.

Exemplo:

Um colaborador estará de férias durante janeiro. A reorganização de janeiro não deverá alterar desnecessariamente a escala de dezembro.

Após o encerramento do afastamento, o colaborador deverá retornar à disponibilidade conforme suas configurações.

O tratamento de sua participação nos rodízios deverá seguir a política configurada pelo administrador.

## 17. FOLGAS OBRIGATÓRIAS E EXCEÇÕES INDIVIDUAIS
Permita determinar que um colaborador:

- Precisa folgar em determinada data.
- Precisa trabalhar em determinada data.
- Precisa trabalhar em determinado turno.
- Não poderá trabalhar em determinado turno.
- Possui horário excepcional.
- Possui indisponibilidade temporária.
Uma folga obrigatória classificada como ordinária deverá consumir uma das duas folgas semanais.

Uma ausência classificada como especial deverá seguir as regras próprias da categoria.

Permita registrar justificativas administrativas e observações públicas separadamente.

## 18. PRESERVAÇÃO E BLOQUEIO DE ESCALAS
Implemente mecanismos de bloqueio para impedir alterações automáticas indesejadas.

Permita bloquear:

- Uma célula específica.
- Um colaborador em determinada data.
- Uma folga.
- Um turno.
- Uma data completa.
- Uma semana.
- Um mês.
- Um grupo.
- Um setor.
- Um período personalizado.
Ao regenerar uma escala, o motor deverá preservar os elementos bloqueados.

Permita regenerar apenas:

- Datas selecionadas.
- Colaboradores selecionados.
- Grupos selecionados.
- Setores selecionados.
- Períodos autorizados.
Considere as informações dos períodos adjacentes para validar semanas compartilhadas e continuidade dos rodízios.

Caso um bloqueio impeça a obtenção de uma solução válida, informe exatamente qual restrição está causando o problema.

Não desbloqueie informações automaticamente.

Não altere escalas publicadas sem autorização explícita.

## 19. EXCEÇÕES CONTROLADAS
Permita que o administrador autorize exceções pontuais a regras operacionais.

Exemplos:

- Dois integrantes do mesmo grupo poderão folgar juntos excepcionalmente.
- Um colaborador poderá trocar seu domingo de trabalho com outro.
- Um colaborador poderá trabalhar temporariamente em outro turno.
- Uma quantidade mínima operacional poderá ser excepcionalmente ajustada.
Cada exceção deverá possuir:

- Regra afetada.
- Data ou período.
- Colaboradores envolvidos.
- Justificativa.
- Administrador responsável.
- Registro no histórico.
Permita definir condições para seleção automática de datas de exceção.

Exemplos:

- Evitar determinados dias da semana.
- Evitar vésperas de feriados.
- Evitar dias posteriores a feriados.
- Evitar períodos de maior demanda.
- Priorizar datas com maior disponibilidade operacional.
O motor deverá utilizar exceções somente quando autorizadas.

Exceções operacionais não deverão ser utilizadas para ignorar obrigações legais.

## 20. TROCAS ENTRE COLABORADORES
Implemente a possibilidade de trocar:

- Dias de trabalho.
- Folgas.
- Domingos de trabalho.
- Turnos.
- Horários específicos.
A troca deverá preservar as demais informações da escala.

Antes de confirmar, valide:

- Regime 5×2.
- Cobertura operacional.
- Restrições individuais.
- Rodízios.
- Descansos.
- Jornada prevista.
- Disponibilidade.
- Datas bloqueadas.
Apresente os impactos da troca antes da confirmação.

Não regenere automaticamente todo o mês para realizar uma alteração pontual.

## 21. EQUILÍBRIO OPERACIONAL
A geração automática deverá buscar o melhor equilíbrio possível entre as necessidades da empresa e a distribuição de trabalho entre colaboradores.

Considere:

- Distribuição equilibrada das folgas.
- Distribuição equilibrada dos domingos.
- Distribuição equilibrada das folgas em dias disputados.
- Cobertura dos turnos.
- Presença de funções essenciais.
- Redução de concentrações excessivas de ausências.
- Continuidade dos rodízios.
- Preferências individuais.
- Preservação de decisões anteriores.
- Redução de remanejamentos desnecessários.
O administrador deverá poder definir quais critérios possuem maior prioridade.

Não utilize uma distribuição aleatória como solução principal.

## 22. REGRAS OBRIGATÓRIAS E PREFERENCIAIS
Diferencie claramente:

### Regras obrigatórias
Deverão ser respeitadas integralmente, salvo exceções operacionais explicitamente autorizadas e legalmente admissíveis.

### Regras preferenciais
Deverão ser atendidas sempre que possível, mas poderão ser flexibilizadas para alcançar uma solução válida.

### Critérios de otimização
Deverão orientar o motor na escolha da melhor solução entre diferentes escalas válidas.

Permita configurar prioridades.

A interface deverá informar claramente a classificação de cada regra.

Não flexibilize regras obrigatórias silenciosamente.

## 23. IDENTIFICAÇÃO DE CONFLITOS
Quando não for possível gerar uma escala válida, o sistema deverá apresentar um diagnóstico compreensível.

Informe:

- Regra conflitante.
- Data afetada.
- Colaboradores envolvidos.
- Grupos envolvidos.
- Cobertura necessária.
- Cobertura disponível.
- Motivo da incompatibilidade.
- Possíveis alternativas.
Sempre que possível, apresente sugestões de ajustes sem aplicá-las automaticamente.

Exemplos:

- Alterar a quantidade mínima de colaboradores.
- Autorizar uma exceção operacional.
- Remanejar temporariamente um colaborador.
- Alterar uma preferência de folga.
- Revisar determinada restrição.
Não produza uma escala aparentemente válida quando existirem violações obrigatórias.

Diferencie ausência comprovada de solução de interrupção do processamento por limite de tempo.

## 24. CONTAGEM OPERACIONAL E INDICADORES
Apresente automaticamente nas interfaces administrativas:

- Total de colaboradores cadastrados.
- Total de colaboradores disponíveis.
- Total trabalhando por dia.
- Total trabalhando por turno.
- Total de folgas.
- Total de férias.
- Total de afastamentos.
- Cobertura prevista.
- Cobertura mínima exigida.
- Déficit operacional.
- Excedente operacional.
- Horas previstas por colaborador.
- Diferenças em relação à jornada configurada.
Permita visualizar essas informações diretamente nos calendários e nas matrizes de colaboradores.

Os indicadores deverão ser atualizados após alterações manuais ou automáticas.

## 25. JORNADAS E CÁLCULOS
Preserve integralmente os mecanismos de jornada definidos no prompt original.

O sistema deverá continuar permitindo:

- Carga horária semanal configurável.
- Horários por setor, grupo e colaborador.
- Horários específicos por dia.
- Horários independentes aos domingos.
- Intervalos.
- Cálculos em horas e minutos.
- Identificação de divergências.
- Validações trabalhistas.
Não implemente compensação automática de horas.

Não redistribua automaticamente horas entre dias para atingir a jornada semanal.

Não transforme o MultiScala em um sistema de controle de ponto ou banco de horas.

O sistema deverá calcular exclusivamente as jornadas previstas na escala.

## 26. INTERFACE ADMINISTRATIVA
Organize as novas configurações de maneira intuitiva.

Evite concentrar todas as opções em uma única tela extensa e confusa.

Agrupe configurações relacionadas, como:

- Jornada e horários.
- Dimensionamento.
- Folgas.
- Rodízios.
- Restrições.
- Turnos.
- Feriados.
- Ausências.
- Exceções.
- Prioridades.
- Validações.
Utilize descrições claras, exemplos genéricos e informações auxiliares.

Permita que configurações mais avançadas sejam acessadas quando necessário, sem dificultar a utilização básica.

Sempre que possível, apresente um resumo das regras atualmente aplicadas ao setor ou colaborador.

Preserve a identidade visual existente do MultiScala.

## 27. CALENDÁRIOS, CORES E DOCUMENTOS
Preserve e aprimore os formatos de visualização existentes.

As novas categorias e regras deverão ser corretamente representadas:

- No calendário tradicional.
- Na matriz de colaboradores.
- Na pré-visualização.
- Na página pública.
- Nos PDFs mensais.
Mantenha a diferenciação visual de:

- Domingos.
- Feriados.
- Folgas ordinárias.
- Férias.
- Licenças.
- Afastamentos.
- Ocorrências especiais.
Inclua legendas e observações públicas pertinentes abaixo das tabelas.

Não exponha informações administrativas privadas.

Preserve a geração de um arquivo PDF independente para cada mês.

## 28. PRESERVAÇÃO DAS FUNCIONALIDADES EXISTENTES
Nenhuma alteração deverá comprometer os recursos anteriormente implementados, incluindo:

- Aplicativo portátil.
- Banco de dados local.
- Autenticação.
- Permissões Master e administrador.
- Identidade visual.
- Cadastro de colaboradores.
- Cadastro de setores e grupos.
- Calendários.
- Rascunhos.
- Pré-visualizações.
- Publicações.
- Histórico.
- Exportação de PDFs.
- Servidor web local.
- Consulta pública pela rede.
- Configurações de rede.
- Firewall.
- Backups.
- Atualizações pelo GitHub.
- Versionamento.
- Changelog.
Não substitua componentes funcionais sem justificativa técnica.

Não introduza dependências desnecessárias.

Caso sejam necessárias alterações no banco de dados, implemente migrações seguras e preserve os dados existentes.

## 29. POLÍTICA DE TESTES DIRECIONADOS E EFICIÊNCIA
ATENÇÃO: esta diretriz substitui a exigência anterior de execução indiscriminada de testes completos de regressão a cada alteração.

O desenvolvimento anterior apresentou um tempo de validação excessivamente elevado, chegando a aproximadamente 12 horas.

Esse comportamento não deverá se repetir sem uma justificativa técnica excepcional.

O objetivo dos testes é confirmar que as funcionalidades implementadas ou modificadas estão funcionando corretamente, e não executar repetidamente uma auditoria integral de todo o projeto.

Adote uma estratégia de testes proporcionais ao escopo das alterações.

### 29.1. Identificação de impacto
Antes de executar testes, identifique:

- Arquivos modificados.
- Funcionalidades modificadas.
- Componentes diretamente dependentes.
- Regras afetadas.
- Possíveis impactos indiretos relevantes.
Utilize essa análise para determinar quais testes realmente precisam ser executados.

### 29.2. Testes prioritários
Execute prioritariamente:

- Testes unitários das novas regras.
- Testes das funcionalidades modificadas.
- Testes de integração diretamente relacionados.
- Testes de regressão dos componentes efetivamente impactados.
- Verificações essenciais de compilação e empacotamento.
- Verificações de segurança e integridade relacionadas às alterações.
Não execute automaticamente toda a suíte de testes quando apenas uma parte específica do sistema tiver sido modificada.

### 29.3. Reaproveitamento de resultados
Não repita testes anteriormente aprovados quando:

- O componente correspondente não foi modificado.
- Suas dependências relevantes não foram modificadas.
- Não existe evidência de impacto indireto.
- O resultado anterior continua tecnicamente válido.
Não execute novamente testes apenas para produzir relatórios mais extensos.

### 29.4. Paralelização
Utilize até três subagentes para executar atividades independentes em paralelo quando isso efetivamente reduzir o tempo necessário.

Evite:

- Testes duplicados.
- Compilações repetidas sem necessidade.
- Instalações repetidas de dependências.
- Auditorias redundantes.
- Releituras integrais do projeto sem justificativa.
- Ciclos repetitivos de execução.
- Processamentos excessivos do motor de escalas.

### 29.5. Controle de duração
Estabeleça limites de execução adequados para testes individuais e processos potencialmente demorados.

Caso um teste apresente duração anormal:

1. Identifique o gargalo.
2. Verifique se existe repetição desnecessária.
3. Verifique se existe loop ou processamento excessivo.
4. Avalie a possibilidade de utilizar um cenário menor e representativo.
5. Corrija a causa quando possível.
6. Registre a limitação quando não for possível resolvê-la imediatamente.
Não permita que um teste permaneça executando indefinidamente.

Não transforme a etapa de validação em um processo desproporcional ao tempo e à complexidade da implementação.

Não estabeleço um limite global rígido de minutos. Entretanto, espero que o tempo de validação seja tecnicamente justificável e proporcional às mudanças realizadas.

### 29.6. Testes completos de regressão
A execução integral da suíte de regressão não será uma exigência automática para cada atualização.

Ela deverá ocorrer somente quando houver justificativa técnica relevante, como:

- Alteração estrutural ampla.
- Mudança significativa na arquitetura.
- Modificação de componentes centrais com impacto generalizado.
- Evidência concreta de regressões distribuídas.
- Necessidade específica de segurança ou integridade dos dados.
- Solicitação expressa do responsável pelo projeto.
Mesmo nesses casos, avalie estratégias para reduzir o tempo de execução.

### 29.7. Validação prática final
A validação funcional final será realizada pelo responsável pelo projeto, utilizando o aplicativo na prática.

Após concluir a implementação e os testes técnicos direcionados, disponibilize o executável atualizado para avaliação.

O responsável realizará testes como:

- Navegação.
- Cadastro.
- Configuração.
- Geração de escalas.
- Ajustes manuais.
- Combinação de regras.
- Publicação.
- Exportação.
- Utilização cotidiana.
Caso sejam identificados problemas durante essa avaliação, execute correções direcionadas e teste especificamente os componentes afetados.

Não reinicie indiscriminadamente toda a validação do projeto por causa de um problema localizado.

### 29.8. Transparência
Não declare que testes foram executados quando não foram.

Diferencie:

- Testes executados e aprovados.
- Testes executados e reprovados.
- Testes não executados por ausência de impacto.
- Testes pendentes por limitação do ambiente.
- Funcionalidades aguardando validação prática.
Não utilize a política de eficiência como justificativa para entregar código que não compila ou funcionalidades claramente defeituosas.

## 30. CENÁRIOS DIRECIONADOS DE VALIDAÇÃO
Utilize cenários fictícios, genéricos e representativos.

Priorize testes relacionados às regras efetivamente modificadas.

Considere, conforme aplicável:

- Equipes com quantidades pares e ímpares.
- Folgas condicionadas ao domingo.
- Rodízios com transição entre ciclos.
- Limites de folgas por dia.
- Férias durante parte do mês.
- Feriados sem expediente.
- Cobertura mínima por turno.
- Restrições entre colaboradores.
- Inversão mensal de turnos.
- Trocas pontuais.
- Datas bloqueadas.
- Ausências personalizadas.
- Semanas compartilhadas entre meses.
- Semanas compartilhadas entre anos.
- Configurações matematicamente impossíveis.
Não execute combinações exaustivas quando testes representativos forem suficientes para validar o comportamento.

Utilize testes determinísticos e reproduzíveis sempre que possível.

## 31. DESEMPENHO DO MOTOR DE ESCALAS
O próprio motor de geração deverá possuir mecanismos de eficiência.

Implemente ou aprimore:

- Validação prévia das restrições.
- Identificação antecipada de impossibilidades matemáticas.
- Redução do espaço de busca.
- Aproveitamento de escalas existentes.
- Geração parcial.
- Preservação de células bloqueadas.
- Limites configuráveis de processamento.
- Cancelamento de geração.
- Indicadores de processamento.
- Tratamento de cenários sem solução.
Evite algoritmos que permaneçam tentando encontrar uma solução indefinidamente.

Diferencie claramente:

- Solução válida encontrada.
- Solução válida encontrada sem garantia de otimização máxima.
- Impossibilidade comprovada.
- Processamento interrompido.
- Limite de execução atingido.
Não apresente um limite de processamento atingido como prova de inexistência de solução.

## 32. VERSIONAMENTO E CHANGELOG
Preserve o sistema rígido de versionamento estabelecido anteriormente.

Identifique a versão atual antes de iniciar.

Determine a próxima versão conforme a natureza das alterações e o padrão semântico adotado pelo projeto.

Não fixe arbitrariamente um número de versão sem verificar o estado atual.

Atualize:

- Versão do aplicativo.
- Versão exibida na interface.
- Versão exibida na página pública.
- Metadados do executável.
- Changelog.
- Documentação.
- Manifesto de atualização.
- Artefatos de distribuição.
O changelog deverá registrar detalhadamente:

- Novas regras.
- Regras aprimoradas.
- Alterações de interface.
- Alterações no motor de escalas.
- Alterações no banco de dados.
- Migrações.
- Correções.
- Melhorias de desempenho.
- Alterações na estratégia de testes.
- Limitações conhecidas.
Preserve integralmente o histórico anterior.

## 33. DOCUMENTAÇÃO PERMANENTE
Atualize a documentação existente, especialmente os arquivos relacionados a:

- Regras operacionais.
- Motor de escalas.
- Banco de dados.
- Configurações administrativas.
- Versionamento.
- Testes.
- Desenvolvimento.
- Organização dos subagentes.
Registre a nova política de testes direcionados no arquivo `AGENTS.md` e na documentação correspondente.

Essa política deverá ser utilizada também em futuras solicitações de desenvolvimento, evitando que o problema de validações excessivamente demoradas volte a ocorrer.

Documente a hierarquia das regras, os critérios de otimização e o comportamento das exceções.

Não documente funcionalidades inexistentes como se estivessem implementadas.

## 34. ENTREGA DA NOVA VERSÃO
Ao concluir:

- Integre as alterações.
- Execute as verificações técnicas necessárias.
- Corrija os problemas identificados.
- Compile o aplicativo.
- Gere o executável portátil atualizado.
- Preserve a compatibilidade com os dados existentes.
- Atualize o changelog.
- Disponibilize o executável para avaliação prática.
Prepare os artefatos necessários para o GitHub Releases, respeitando o mecanismo de distribuição e atualização já implementado.

Não publique uma release estável automaticamente antes da validação prática do responsável pelo projeto, salvo autorização expressa.

Não altere a visibilidade do repositório.

Não exponha credenciais, bancos de dados ou informações privadas.

## 35. RELATÓRIO FINAL
Apresente um relatório objetivo contendo:

- Versão anterior.
- Nova versão.
- Funcionalidades implementadas.
- Funcionalidades aprimoradas.
- Regras adicionadas.
- Problemas identificados.
- Correções realizadas.
- Arquivos e componentes relevantes modificados.
- Alterações no banco de dados.
- Testes direcionados executados.
- Resultados dos testes.
- Tempo de implementação.
- Tempo de validação.
- Testes não executados e respectivas justificativas.
- Limitações conhecidas.
- Caminho do executável atualizado.
- Situação dos artefatos de distribuição.
O relatório deverá permitir que o responsável compreenda exatamente o que foi alterado e quais funcionalidades deverão receber maior atenção durante a avaliação prática.

Não produza relatórios artificialmente extensos nem repita informações desnecessariamente.

## 36. DIRETRIZ FINAL
Inicie imediatamente a análise e evolução da versão existente do MultiScala.

Não responda apenas com um planejamento.

Não reconstrua funcionalidades que já estão operacionais.

Não remova recursos anteriormente solicitados.

Priorize:

- Universalidade.
- Flexibilidade.
- Inteligência na geração de escalas.
- Segurança.
- Preservação dos dados.
- Eficiência operacional.
- Facilidade de utilização.
- Desempenho.
- Rapidez no desenvolvimento.
- Testes direcionados.
- Entrega funcional.
O MultiScala deverá ser capaz de reproduzir diferentes combinações de regras operacionais, independentemente do segmento empresarial, permitindo que cada administrador configure sua própria realidade.

A implementação deverá ser efetivamente funcional e disponibilizada para validação prática do responsável pelo projeto.

Prossiga com autonomia, utilizando os subagentes quando necessário e evitando processos redundantes ou excessivamente demorados.