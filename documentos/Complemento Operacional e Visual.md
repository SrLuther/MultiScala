# MULTISCALA — APRIMORAMENTO OPERACIONAL, MOTOR DE ESCALAS E INTERFACE

## 1. OBJETIVO
Evolua a versão atual do MultiScala considerando os problemas identificados durante a utilização prática do aplicativo e os novos requisitos operacionais descritos neste documento.

Esta solicitação complementa os prompts anteriores, sem substituir ou invalidar funcionalidades já implementadas, exceto quando houver determinação explícita de alteração de comportamento.

Não reconstrua o sistema do zero.

Analise a implementação existente, identifique as causas dos problemas relatados e realize as correções e melhorias necessárias.

Mantenha o MultiScala universal, independente do segmento empresarial, sem utilizar nomes de setores, quantidades de colaboradores ou composições de equipes fixadas no código.

Preserve integralmente a possibilidade de configuração e edição manual pelo administrador.

## 2. FOLGAS RETROATIVAS — RODÍZIO SEMANAL REGRESSIVO
Implemente um novo mecanismo opcional denominado **Folga Retroativa**.

Neste contexto, folga retroativa significa uma folga ordinária cujo dia da semana retrocede progressivamente a cada nova semana operacional. Não se trata de alterar registros de datas passadas.

O administrador deverá poder habilitar ou desabilitar esse mecanismo individualmente por colaborador, além de realizar configurações coletivas quando necessário.

### 2.1. Configuração inicial
Permita definir:

- Colaborador participante.
- Dia inicial de referência.
- Semana ou data de referência.
- Ativação ou desativação do mecanismo.
- Período de vigência.
- Alteração manual do dia de referência.
A definição inicial deverá permitir prever as folgas das semanas seguintes sem depender de sorteios ou escolhas aleatórias.

### 2.2. Ciclo obrigatório
A folga retroativa deverá percorrer exclusivamente os dias de segunda-feira a sábado, na seguinte sequência:

Semana | Folga retroativa

1 | Sábado

2 | Sexta-feira

3 | Quinta-feira

4 | Quarta-feira

5 | Terça-feira

6 | Segunda-feira

7 | Sábado

8 | Sexta-feira
Ao chegar à segunda-feira, a folga da semana seguinte deverá retornar ao sábado.

O domingo não deverá integrar esse ciclo, pois possui seu próprio mecanismo de rodízio.

A sequência deverá permanecer contínua entre meses e anos.

Não reinicie o ciclo ao gerar um novo mês, criar um rascunho ou atualizar o aplicativo.

### 2.3. Previsibilidade
O sistema deverá conseguir calcular antecipadamente as folgas retroativas de qualquer período futuro com base na referência cadastrada.

A geração de uma nova proposta não deverá modificar arbitrariamente essas folgas.

O administrador poderá alterar manualmente uma ocorrência específica ou redefinir a referência do ciclo.

Diferencie claramente:

- Alteração pontual, válida somente para determinada data.
- Alteração permanente da referência, que modifica as folgas futuras.
Uma alteração pontual não deverá modificar automaticamente toda a sequência futura.

## 3. INTEGRAÇÃO COM O REGIME 5×2
A folga retroativa deverá corresponder a uma das duas folgas ordinárias semanais.

Não deverá representar uma terceira folga.

### 3.1. Colaborador que folga no domingo
Quando o colaborador estiver escalado para folgar no domingo, suas duas folgas ordinárias serão:

- Domingo.
- Dia correspondente à folga retroativa.
O sistema não deverá atribuir outra folga ordinária adicional.

### 3.2. Colaborador que trabalha no domingo
Quando o colaborador estiver escalado para trabalhar no domingo, suas duas folgas ordinárias serão:

- Dia correspondente à folga retroativa.
- Outro dia calculado automaticamente entre segunda-feira e sábado.
A segunda folga deverá ser distribuída considerando a disponibilidade dos demais colaboradores, os grupos, a cobertura operacional e todas as regras aplicáveis.

A segunda folga não poderá coincidir com a própria folga retroativa.

### 3.3. Colaboradores sem folga retroativa
Quando o mecanismo estiver desabilitado, mantenha o comportamento normal do motor de escalas.

A implementação dessa funcionalidade não deverá tornar seu uso obrigatório.

## 4. DISTRIBUIÇÃO DE FOLGAS E EQUILÍBRIO OPERACIONAL
O motor deverá distribuir as folgas de maneira inteligente, evitando comprometer o funcionamento das equipes.

Priorize, sempre que possível, apenas um colaborador de folga por dia, quando essa distribuição for compatível com o dimensionamento e as demais regras.

Entretanto, não transforme essa preferência em uma limitação universal.

Quando houver necessidade de duas ou mais pessoas de folga na mesma data, priorize colaboradores pertencentes a grupos diferentes.

Exemplo genérico:

- Colaborador A pertence ao Grupo 1.
- Colaborador B pertence ao Grupo 2.
- Colaborador C pertence ao Grupo 1.
Caso duas pessoas precisem folgar simultaneamente, priorize A e B ou B e C, evitando A e C quando possível.

Considere os limites de folgas simultâneas configurados pelo administrador.

Quando não for possível preservar o equilíbrio ideal:

- Gere a melhor proposta possível.
- Identifique o desequilíbrio.
- Informe os colaboradores envolvidos.
- Informe a data.
- Explique por que o desequilíbrio ocorreu.
- Apresente sugestões de correção com o menor impacto possível.
Não interrompa completamente a geração apenas porque uma distribuição ideal não foi encontrada.

## 5. GRUPOS E SUBGRUPOS
Considere a organização operacional existente no MultiScala.

Os grupos representam a organização dos turnos regulares, normalmente aplicados de segunda-feira a sábado.

Os subgrupos representam organizações especiais de trabalho, podendo ser utilizados em domingos, feriados e outras datas com funcionamento diferenciado.

O motor deverá utilizar corretamente essas informações ao distribuir folgas e horários.

A composição dos grupos e subgrupos deverá continuar configurável pelo administrador.

Não fixe nomes, quantidades ou composições.

Ao verificar folgas simultâneas durante os dias regulares, considere prioritariamente os grupos correspondentes aos turnos efetivamente atribuídos naquela data.

Nos domingos e feriados com funcionamento especial, considere os subgrupos e as regras específicas aplicáveis.

Preserve a inversão periódica de turnos e os remanejamentos pontuais já previstos.

## 6. RODÍZIO DE DOMINGOS
Preserve e aprimore o mecanismo independente de rodízio dominical.

O administrador deverá definir a quantidade de colaboradores que trabalharão aos domingos.

A quantidade poderá variar conforme o setor, a disponibilidade e as configurações operacionais.

Quando o rodízio estrito estiver habilitado, um colaborador que trabalhou em determinado domingo não deverá voltar a trabalhar em outro domingo antes que todos os demais colaboradores elegíveis do mesmo setor tenham participado do ciclo.

Em uma equipe dividida igualmente entre trabalho e descanso aos domingos, a tendência natural será a alternância semanal entre os participantes.

Entretanto, o sistema deverá suportar equipes de qualquer tamanho, inclusive quando a quantidade de trabalhadores aos domingos não representar metade da equipe.

Preserve:

- Histórico dos participantes.
- Continuidade entre meses e anos.
- Previsibilidade dos domingos trabalhados.
- Tratamento de férias e afastamentos.
- Transição entre ciclos.
- Ajustes manuais.
- Exceções autorizadas.
A folga retroativa não deverá interferir diretamente no ciclo dominical.

## 7. TROCAS DE DOMINGOS E AJUSTES MANUAIS
Os colaboradores poderão realizar acordos pessoais para trocar domingos de trabalho.

Esses acordos não deverão obrigar o administrador a modificar a escala cadastrada no MultiScala.

O sistema representa a escala planejada, não o controle efetivo de frequência ou de ponto.

Entretanto, caso o administrador deseje registrar oficialmente uma troca, deverá possuir essa possibilidade.

Permita:

- Trocar domingos entre colaboradores.
- Alterar manualmente uma folga.
- Alterar manualmente um dia trabalhado.
- Alterar turnos.
- Alterar horários.
- Alterar ocorrências especiais.
- Bloquear ou desbloquear células.
- Registrar exceções operacionais.
Após uma alteração manual, execute novamente as validações relacionadas ao período afetado.

Caso a alteração provoque conflitos:

- Identifique as regras afetadas.
- Preserve a alteração manual enquanto estiver em rascunho.
- Apresente os conflitos.
- Sugira correções.
- Permita ao administrador aceitar ou rejeitar as sugestões.
A sugestão deverá causar o menor impacto possível na escala existente.

Priorize, nesta ordem:

1. Preservação das decisões manuais e dos bloqueios.
2. Preservação das datas não relacionadas ao conflito.
3. Preservação das folgas retroativas previstas.
4. Preservação do rodízio dominical.
5. Preservação da cobertura operacional.
6. Redução da quantidade de colaboradores afetados.
7. Redução da quantidade de datas modificadas.
Essa ordem deverá orientar a otimização, sem autorizar violações silenciosas de regras obrigatórias ou direitos legais.

Não regenere todo o mês quando uma alteração localizada puder resolver o problema.

## 8. FERIADOS E FOLGAS RETROATIVAS
A integração entre feriados e folgas ordinárias deverá considerar se a folga retroativa já estava prevista para aquela data.

### 8.1. Feriado coincidente com a folga retroativa
Quando um feriado sem expediente coincidir com a folga retroativa previamente calculada, essa data deverá contabilizar como uma das duas folgas ordinárias da semana, conforme a política operacional configurada e legalmente admissível.

Não conceda automaticamente uma terceira folga apenas por causa dessa coincidência.

Exemplo hipotético:

- Domingo, dia 3: folga dominical.
- Quinta-feira, dia 7: folga retroativa.
- Quinta-feira, dia 7: feriado sem expediente.
Resultado:

O colaborador possui duas folgas ordinárias, sendo domingo e quinta-feira.

O feriado deverá permanecer identificado visualmente, juntamente com a informação de que coincide com a folga retroativa.

### 8.2. Feriado não coincidente com a folga retroativa
Quando um feriado sem expediente ocorrer em uma data diferente da folga retroativa, deverá representar descanso adicional, conforme a política definida.

Exemplo hipotético:

- Domingo, dia 3: folga dominical.
- Quarta-feira, dia 6: folga retroativa.
- Quinta-feira, dia 7: feriado sem expediente.
Resultado:

- Duas folgas ordinárias.
- Um descanso adicional decorrente do feriado.
Não mova artificialmente a folga retroativa para o feriado com o objetivo de reduzir a quantidade de descansos.

### 8.3. Colaborador que trabalha no domingo
Caso o colaborador trabalhe no domingo e sua folga retroativa coincida com um feriado sem expediente, o sistema deverá calcular a segunda folga ordinária em outra data elegível.

Quando o feriado não coincidir com a folga retroativa, preserve as duas folgas ordinárias e o descanso adicional.

Não utilize um feriado adicional como segunda folga calculada automaticamente apenas para reduzir a quantidade de dias de descanso.

### 8.4. Parametrização e conformidade
Documente esse comportamento como uma política operacional configurável.

Não apresente essa política como uma regra trabalhista universal.

Preserve as validações legais existentes e sinalize eventuais incompatibilidades com a legislação ou instrumentos coletivos aplicáveis.

## 9. CORREÇÃO DO CADASTRO DE FERIADOS
Durante os testes práticos, foi constatado que o aplicativo permite importar feriados nacionais, mas não disponibiliza de maneira funcional ou acessível o cadastro manual de feriados.

Investigue a causa e corrija o problema.

A página de feriados deverá possuir um botão claramente identificado:

**Cadastrar feriado**

Permita cadastrar:

- Nome do feriado.
- Data.
- Categoria.
- Abrangência.
- Setores aplicáveis.
- Recorrência anual, quando aplicável.
- Observações.
- Funcionamento normal.
- Funcionamento reduzido.
- Ausência de expediente.
- Horários especiais.
- Dimensionamento específico.
- Regras especiais.
Permita editar, desativar e excluir feriados cadastrados manualmente, preservando o histórico das escalas publicadas.

Feriados importados também deverão permitir configuração de seu comportamento operacional.

Evite duplicidades durante novas importações.

Diferencie feriados nacionais, estaduais, municipais, personalizados e pontos facultativos.

## 10. INTEGRAÇÃO EFETIVA DOS FERIADOS COM O MOTOR
Foi identificado o seguinte problema durante a geração de uma nova proposta:

“Dimensionamento inviável em 01/01/2027. São necessários três colaboradores no escopo indicado, mas a atribuição de turnos, indisponibilidades e estrutura 5×2 impedem essa cobertura.”

A data estava cadastrada como feriado e, na operação pretendida, não haveria expediente.

Investigue por que o motor está exigindo cobertura operacional regular em uma data configurada para não possuir expediente.

Não aplique indiscriminadamente as regras de dimensionamento regular em feriados.

Quando um feriado estiver configurado como sem expediente:

- A quantidade necessária de colaboradores deverá ser zero.
- A cobertura mínima regular não deverá ser exigida.
- As regras de abertura e fechamento regulares não deverão ser aplicadas.
- Os colaboradores deverão ser identificados conforme o tratamento de descanso aplicável.
- O motor deverá considerar corretamente os efeitos sobre as folgas ordinárias.
Quando houver funcionamento reduzido ou especial, utilize o dimensionamento e os horários específicos do feriado.

A simples existência de um feriado não deverá significar automaticamente ausência de expediente. Respeite sua configuração operacional.

Estabeleça uma precedência clara entre regras regulares e configurações específicas por data.

## 11. GERAÇÃO DE RASCUNHOS MESMO COM INCONSISTÊNCIAS
Altere o comportamento atual do motor de geração.

O sistema não deverá impedir a criação de um rascunho simplesmente porque existem conflitos entre regras operacionais.

O administrador precisa visualizar a proposta para compreender os problemas e realizar os ajustes necessários.

Implemente dois resultados possíveis:

### Rascunho válido
Todas as regras obrigatórias aplicáveis foram atendidas.

### Rascunho com inconsistências
Foi encontrada uma proposta, porém existem regras não atendidas, conflitos ou divergências que precisam ser analisados.

Quando não houver solução integralmente válida:

- Gere a melhor proposta possível.
- Preserve os bloqueios existentes.
- Respeite as indisponibilidades reais.
- Minimize a quantidade e a gravidade das violações operacionais.
- Identifique todas as inconsistências detectadas.
- Apresente a proposta ao administrador.
- Permita edição manual.
- Permita solicitar novas sugestões.
Não invente atribuições incompatíveis com férias, afastamentos ou outras indisponibilidades obrigatórias.

Quando nem mesmo uma atribuição parcial puder ser realizada com segurança, apresente as células não resolvidas e explique o motivo.

Não apresente um rascunho inconsistente como uma escala validada.

A geração de rascunhos com inconsistências não deverá eliminar as proteções existentes no processo de publicação.

## 12. BOTÃO NOVA PROPOSTA PRESERVANDO BLOQUEIOS
Corrija e aprimore o funcionamento do botão existente:

**Nova proposta preservando bloqueios**

Ao utilizar essa opção, o sistema deverá:

1. Identificar os elementos bloqueados.
2. Preservar as decisões manuais protegidas.
3. Preservar as folgas retroativas previstas.
4. Considerar os feriados e suas configurações.
5. Recalcular os elementos não bloqueados.
6. Buscar uma distribuição alternativa.
7. Identificar conflitos.
8. Apresentar a nova proposta.
O sistema não deverá simplesmente interromper o processo ao encontrar uma inconsistência operacional.

Caso não consiga encontrar uma proposta melhor, informe isso claramente e preserve a versão anterior.

Não sobrescreva silenciosamente um rascunho existente.

Permita que o administrador compare ou descarte a nova proposta.

## 13. MARCAÇÃO VISUAL DE INCONSISTÊNCIAS
As células da escala que possuírem conflitos deverão apresentar uma identificação visual discreta, porém facilmente perceptível.

Utilize uma linha vermelha dentro da célula afetada.

A marcação deverá:

- Preservar a cor original da célula.
- Preservar o símbolo central.
- Não comprometer a leitura.
- Não alterar significativamente o tamanho da tabela.
- Permanecer visível independentemente da situação representada.
- Permitir identificar os colaboradores e datas afetados.
Quando o conflito envolver vários colaboradores, marque as células correspondentes a todos os envolvidos.

Quando o problema envolver cobertura geral de determinada data, permita também identificar a coluna ou o cabeçalho correspondente.

Ao selecionar ou passar o cursor sobre a marcação, apresente os códigos de validação relacionados.

A identificação deverá ser atualizada após alterações manuais.

Quando o problema for corrigido, remova automaticamente a marcação correspondente.

Essas marcações administrativas não deverão expor detalhes privados na página pública.

## 14. CATÁLOGO DE CÓDIGOS DE VALIDAÇÃO
Crie uma nova página administrativa denominada:

**Códigos de validação**

Essa página deverá centralizar as explicações dos erros e avisos apresentados pelo motor de escalas.

O objetivo é reduzir a poluição visual na tela principal sem prejudicar a compreensão dos problemas.

Utilize códigos estáveis, curtos e facilmente pesquisáveis.

Exemplos ilustrativos:

Código | Descrição

E001 | Folgas simultâneas não permitidas

E002 | Cobertura mínima insuficiente

E003 | Quantidade incorreta de folgas ordinárias

E004 | Restrição de disponibilidade

E005 | Conflito no rodízio dominical

E006 | Conflito na folga retroativa

E007 | Dimensionamento incompatível

E008 | Conflito entre regras de feriado

A001 | Distribuição desigual de folgas

A002 | Preferência individual não atendida

A003 | Divergência na jornada prevista

A004 | Remanejamento excepcional de turno
Os códigos acima são exemplos. O desenvolvedor deverá criar um catálogo completo, coerente e extensível, considerando as validações realmente existentes.

Cada código deverá possuir:

- Identificador.
- Classificação como erro ou aviso.
- Nome em português brasileiro.
- Descrição detalhada.
- Explicação da regra.
- Possíveis causas.
- Impacto operacional.
- Sugestões de correção.
Permita pesquisar por código, nome ou descrição.

Os códigos deverão permanecer estáveis entre versões.

Não reutilize um código existente para representar um problema diferente.

## 15. HUMANIZAÇÃO DAS MENSAGENS
Foi identificada a seguinte mensagem na interface:

“ERRO · EMPLOYEE RELATIONSHIP · 2027-01-01: Uma restrição obrigatória entre colaboradores foi violada.”

Esse formato não é adequado ao usuário final.

Não utilize nomenclaturas internas de programação, identificadores técnicos ou mensagens em inglês nas interfaces administrativas.

Utilize exclusivamente português brasileiro nas mensagens destinadas aos usuários.

Na área de detalhes de validação, apresente informações compactas.

Exemplo:

**E001 — Folgas simultâneas não permitidas**

Colaboradores: Colaborador A e Colaborador B.

Datas: 01/01/2027 e 08/01/2027.

Permita selecionar o código para acessar diretamente sua explicação no catálogo de validações.

Quando possível, agrupe ocorrências do mesmo código envolvendo os mesmos colaboradores em uma única entrada, listando todas as datas afetadas.

Não agrupe ocorrências diferentes de maneira que prejudique a identificação do problema.

Para problemas individuais, apresente apenas o colaborador correspondente.

Para problemas coletivos, apresente o grupo, setor ou conjunto de colaboradores afetados.

Os nomes técnicos internos poderão continuar existindo nos logs de desenvolvimento, mas não deverão aparecer na interface administrativa comum.

## 16. DISPONIBILIZAÇÃO DAS AUSÊNCIAS ESPECIAIS
A implementação anterior já solicitava categorias predefinidas e personalizadas de ausências.

Entretanto, durante a utilização prática, não foi possível localizar uma área funcional para gerenciar essas categorias.

Investigue se a funcionalidade:

- Não foi implementada.
- Foi implementada apenas no backend.
- Está inacessível pela interface.
- Está incompleta.
- Possui problemas de integração.
Corrija a situação.

Crie ou disponibilize uma página claramente identificada para gerenciamento de ausências, licenças e afastamentos.

Disponibilize categorias como:

- Férias.
- Licença por casamento.
- Licença por falecimento.
- Licença-maternidade.
- Licença-paternidade.
- Licença por adoção.
- Afastamento médico.
- Afastamento previdenciário.
- Acidente de trabalho.
- Doação voluntária de sangue.
- Comparecimento judicial.
- Alistamento eleitoral.
- Obrigações relacionadas ao serviço militar.
- Exames preventivos previstos em lei.
- Acompanhamento familiar em situações previstas em lei.
- Licença remunerada.
- Licença não remunerada.
- Ausência justificada.
- Ausência injustificada.
- Folga compensatória.
- Folga especial.
- Descanso adicional.
- Outros.
Permita cadastrar categorias personalizadas.

O administrador deverá conseguir aplicar essas ocorrências diretamente aos colaboradores e às datas correspondentes.

Preserve as regras de privacidade e as validações legais.

Não considere todas as ausências automaticamente como folgas ordinárias.

## 17. NOVO PADRÃO VISUAL DAS ESCALAS
Altere a representação visual dos dias trabalhados e das folgas ordinárias.

Remova a utilização da letra T para identificar trabalho.

Remova a utilização da letra F para identificar folga ordinária.

Utilize símbolos circulares preenchidos e facilmente identificáveis.

### Trabalho

- Bolinha verde.
- Verde vivo e facilmente perceptível.
- Centralizada na célula.

### Folga ordinária

- Bolinha vermelha.
- Vermelho facilmente perceptível.
- Centralizada na célula.

### Ausências especiais
Utilize letras ou siglas específicas, acompanhadas de cores exclusivas.

Exemplos ilustrativos:

- FE — Férias.
- C — Licença por casamento.
- L — Licença por falecimento.
- M — Licença-maternidade.
- P — Licença-paternidade.
- AM — Afastamento médico.
- FC — Folga compensatória.
- O — Outros.
Defina siglas inequívocas, evitando duplicidades.

Cada categoria deverá possuir uma cor própria, sem repetir a cor utilizada por outra categoria de trabalho ou ausência.

Utilize uma paleta consistente, com contraste adequado nos temas claro e escuro.

A identificação não deverá depender exclusivamente da cor. Disponibilize legendas, descrições acessíveis e informações complementares.

## 18. OCORRÊNCIAS PERSONALIZADAS — OUTROS
Quando o administrador utilizar a categoria Outros, permita informar o motivo ou a descrição correspondente.

Na tabela, utilize a letra O com uma cor exclusiva.

Abaixo da escala, apresente a descrição da ocorrência quando sua divulgação estiver autorizada.

Exemplo:

O — Colaborador A — 15/01/2027 — Ausência autorizada.

Caso a descrição seja privada, apresente somente uma identificação genérica na página pública e nos documentos destinados aos colaboradores.

Categorias personalizadas permanentes poderão possuir suas próprias siglas e cores.

## 19. IDENTIFICAÇÃO VISUAL DOS FERIADOS
Todos os feriados cadastrados ou importados deverão ser refletidos visualmente nas escalas.

Utilize uma linha ou marcação colorida discreta nas células ou cabeçalhos das datas correspondentes.

Não altere completamente a coloração das células.

A marcação de feriado deverá utilizar uma cor diferente da marcação vermelha de inconsistências.

Quando uma data possuir simultaneamente feriado e conflito, ambas as marcações deverão permanecer visíveis.

A identificação deverá funcionar independentemente de o colaborador estar:

- Trabalhando.
- De folga ordinária.
- De férias.
- Em afastamento.
- Em outra ocorrência.
Permita consultar o nome do feriado diretamente pela data, quando possível.

Inclua também uma relação dos feriados do período abaixo da tabela ou em uma legenda apropriada.

## 20. DIFERENCIAÇÃO VISUAL DE DOMINGOS E LINHAS
Aplique um padrão visual consistente em todas as tabelas de escalas.

### Domingos
As colunas correspondentes aos domingos deverão possuir uma tonalidade de fundo diferenciada.

Essa identificação deverá facilitar a leitura vertical da tabela.

### Linhas alternadas
Utilize tonalidades alternadas e discretas entre as linhas dos colaboradores.

O objetivo é facilitar o acompanhamento horizontal de cada colaborador ao longo do mês.

A diferenciação das linhas não deverá eliminar a identificação dos domingos.

### Hierarquia visual
Garanta a coexistência dos seguintes elementos:

- Fundo alternado por colaborador.
- Fundo diferenciado de domingo.
- Símbolo de trabalho ou folga.
- Siglas de ausências especiais.
- Marcação de feriado.
- Marcação administrativa de conflito.
Nenhum desses elementos deverá ocultar os demais.

## 21. REORGANIZAÇÃO DO PAINEL DE VALIDAÇÃO
Atualmente, a interface possui áreas separadas para:

- Erros.
- Avisos.
- Estrutura 5×2.
- Cobertura e regras.
- Métricas por colaborador.
- Detalhes de validação.
Reorganize essa estrutura.

### 21.1. Erros e avisos
Unifique os painéis de erros e avisos em um único espaço denominado:

**Erros e avisos**

Mantenha contadores independentes.

Utilize diferenciação visual clara entre erros e avisos.

Permita consultar os códigos correspondentes no catálogo de validações.

### 21.2. Estrutura 5×2
Preserve esse painel.

Mantenha a identificação das semanas e das divergências relacionadas à quantidade de folgas e dias trabalhados.

### 21.3. Cobertura e regras
Preserve esse painel.

Mantenha os indicadores de dimensionamento, cobertura, restrições e demais regras operacionais.

### 21.4. Métricas por colaborador
Amplie o espaço destinado às métricas por colaborador, aproveitando a área liberada pela unificação dos erros e avisos.

### 21.5. Detalhes de validação
Preserve essa área, utilizando o novo sistema de códigos e mensagens compactas.

Não repita desnecessariamente informações já apresentadas nos demais painéis.

## 22. REFORMULAÇÃO DAS MÉTRICAS POR COLABORADOR
A apresentação atual concentra muitas informações em uma única linha, prejudicando a leitura.

Reorganize essa área de maneira profissional, elegante e funcional.

Apresente as informações em colunas, blocos ou agrupamentos claramente identificados.

Cada colaborador deverá possuir informações como:

- Nome.
- Jornada semanal configurada.
- Horas previstas por semana.
- Diferença semanal estimada.
- Total de dias trabalhados.
- Total de folgas ordinárias.
- Total de domingos trabalhados.
- Total de domingos de folga.
- Total de feriados.
- Total de descansos adicionais.
- Total de férias.
- Total de outras ausências.
- Situação da estrutura 5×2.
- Quantidade de erros e avisos relacionados.
Permita visualizar as semanas individualmente.

Não concentre todos os valores em uma única sequência textual.

Diferencie visualmente valores positivos, negativos e situações regulares.

Utilize horas e minutos em vez de valores decimais pouco intuitivos.

Mantenha a natureza de planejamento do sistema, sem transformar essas métricas em banco de horas ou controle de ponto.

## 23. QR CODE PERMANENTE NO CABEÇALHO
Atualmente, o QR Code de acesso à página pública está disponível na área Master, dentro das configurações de rede local.

Amplie essa funcionalidade.

O QR Code deverá permanecer visível no cabeçalho principal do aplicativo, junto aos elementos existentes:

- Endereço de acesso.
- Botão Copiar URL.
- Botão Abrir página.
- Indicador de funcionamento do servidor.
Quando o aplicativo for iniciado:

1. Inicialize o servidor local conforme sua configuração.
2. Identifique o endereço IP utilizado.
3. Determine a URL de acesso.
4. Gere automaticamente o QR Code.
5. Apresente o QR Code no cabeçalho.
Não exija que o administrador acesse a área Master para gerar ou consultar o QR Code.

Permita ampliar o QR Code ao selecioná-lo, facilitando a leitura por celulares.

Quando o endereço IP ou a porta forem alterados, atualize automaticamente a URL e o QR Code.

Caso o servidor esteja indisponível, informe a situação e não apresente um QR Code desatualizado como se estivesse funcional.

As configurações avançadas de rede e firewall deverão permanecer exclusivas do Master.

## 24. REFORMULAÇÃO DA PÁGINA PÚBLICA
Durante a consulta prática da página pública, foi constatado que a tabela de detalhamento por colaborador e dia apresenta pouca ou nenhuma diferenciação visual.

A página pública deverá reproduzir o padrão visual das escalas administrativas, respeitando a natureza exclusivamente consultiva.

Implemente:

- Colunas de domingos com fundo diferenciado.
- Linhas alternadas por colaborador.
- Bolinhas verdes para trabalho.
- Bolinhas vermelhas para folgas ordinárias.
- Siglas coloridas para ausências especiais.
- Identificação de feriados.
- Legendas completas.
- Observações públicas autorizadas.
- Identificação das categorias personalizadas.
- Melhor contraste.
- Responsividade para celulares.
- Rolagem horizontal adequada.
- Cabeçalhos e nomes de colaboradores fixos durante a rolagem, quando tecnicamente apropriado.
A tabela deverá permanecer legível mesmo em meses com 31 dias e setores com muitos colaboradores.

Preserve a identidade visual do MultiScala e da empresa.

A página pública deverá continuar exibindo exclusivamente escalas oficialmente publicadas.

Não exponha rascunhos, erros administrativos, configurações ou informações privadas.

## 25. CONSISTÊNCIA VISUAL ENTRE AS INTERFACES
Evite implementar padrões visuais independentes e divergentes.

Sempre que tecnicamente adequado, utilize uma definição centralizada para:

- Símbolos.
- Siglas.
- Cores.
- Categorias.
- Legendas.
- Feriados.
- Formatação de datas.
- Representação de trabalho e folgas.
Essa definição deverá ser compartilhada entre:

- Aplicativo administrativo.
- Pré-visualização.
- Página pública.
- Exportação em PDF.
Uma alteração de categoria ou cor deverá ser refletida de maneira consistente, respeitando a preservação histórica das escalas publicadas.

As marcações de conflitos deverão permanecer restritas às interfaces administrativas e aos documentos de rascunho, quando aplicável.

## 26. EDIÇÃO MANUAL OBRIGATÓRIA
ATENÇÃO: nenhuma das novas funcionalidades deverá eliminar ou restringir indevidamente a edição manual.

A geração automática deverá atuar como ferramenta de auxílio ao administrador, e não como mecanismo que retira sua autonomia operacional.

O administrador deverá continuar podendo:

- Alterar qualquer atribuição em um rascunho.
- Trocar folgas.
- Trocar dias trabalhados.
- Trocar domingos.
- Alterar turnos.
- Alterar horários.
- Aplicar ausências.
- Corrigir inconsistências.
- Bloquear decisões.
- Desbloquear decisões.
- Autorizar exceções operacionais admissíveis.
- Solicitar recálculos parciais.
- Solicitar novas propostas.
- Aceitar ou rejeitar sugestões.
Sempre que possível, apresente uma interface de edição diretamente na célula correspondente.

Após cada alteração, atualize as métricas, as validações e as marcações visuais.

Não descarte alterações manuais automaticamente.

Não substitua decisões do administrador sem autorização.

Quando uma alteração manual provocar uma inconsistência, informe o problema sem impedir desnecessariamente a edição do rascunho.

Preserve as proteções legais, de integridade dos dados e de publicação.

## 27. PRESERVAÇÃO DAS FUNCIONALIDADES EXISTENTES
Preserve integralmente os recursos implementados anteriormente, incluindo:

- Aplicativo portátil.
- Banco de dados local.
- Autenticação.
- Permissões Master e administrador.
- Identidade visual.
- Cadastro de colaboradores.
- Setores, grupos e subgrupos.
- Configuração de jornadas.
- Rodízios.
- Restrições.
- Férias e afastamentos.
- Rascunhos.
- Bloqueios.
- Publicações.
- Histórico.
- Exportação de PDFs.
- Servidor local.
- Consulta pública.
- Firewall.
- Backups.
- Atualizações pelo GitHub.
- Versionamento.
- Changelog.
Caso sejam necessárias migrações no banco de dados, preserve os registros existentes.

Não introduza alterações destrutivas.

## 28. ORGANIZAÇÃO DO DESENVOLVIMENTO
Utilize até três subagentes, somente quando isso contribuir efetivamente para acelerar a implementação.

Distribuição sugerida:

**Subagente 1 — Motor de escalas**

- Folgas retroativas.
- Rodízios.
- Feriados.
- Geração com inconsistências.
- Recálculos parciais.
- Preservação de bloqueios.
- Otimização das sugestões.
**Subagente 2 — Interface e experiência do usuário**

- Símbolos e cores.
- Painéis de validação.
- Catálogo de códigos.
- Métricas por colaborador.
- Cadastro de feriados.
- Gerenciamento de ausências.
- Edição manual.
**Subagente 3 — Integração e distribuição**

- Página pública.
- QR Code.
- Consistência visual.
- Persistência.
- Migrações.
- Testes direcionados.
- Empacotamento.
O Codex principal deverá coordenar, integrar e revisar o trabalho.

Evite duplicidade de atividades, conflitos entre arquivos e processos redundantes.

## 29. TESTES DIRECIONADOS E EFICIÊNCIA
Preserve a política de testes direcionados definida anteriormente.

Não execute indiscriminadamente toda a suíte de testes do projeto.

Não transforme a validação em uma etapa excessivamente demorada.

Priorize testes relacionados às funcionalidades modificadas e aos componentes diretamente impactados.

Utilize cenários pequenos, determinísticos e representativos.

Valide especialmente:

- Ciclo retroativo completo de seis semanas.
- Retorno da segunda-feira ao sábado.
- Continuidade entre meses e anos.
- Colaborador que folga no domingo.
- Colaborador que trabalha no domingo.
- Feriado coincidente com a folga retroativa.
- Feriado não coincidente com a folga retroativa.
- Feriado sem expediente com cobertura regular desabilitada.
- Cadastro manual de feriados.
- Distribuição de folgas entre grupos diferentes.
- Geração de rascunho com inconsistências.
- Preservação de bloqueios.
- Edição manual.
- Sugestões com impacto mínimo.
- Identificação visual de conflitos.
- Códigos de erros e avisos.
- Cadastro e aplicação de ausências especiais.
- Atualização automática do QR Code.
- Representação visual na página pública.
- Preservação das informações existentes.
Não execute combinações exaustivas quando testes representativos forem suficientes.

Evite repetir testes aprovados de componentes não modificados.

Execute as verificações essenciais de compilação, integração e segurança relacionadas às alterações.

Caso algum teste apresente duração anormal, investigue a causa e interrompa processos redundantes ou improdutivos.

A validação prática final será realizada pelo responsável pelo projeto, utilizando o executável atualizado.

Não declare como aprovado aquilo que não foi efetivamente testado.

## 30. VERSIONAMENTO E DOCUMENTAÇÃO
Identifique a versão atual do MultiScala.

Determine a próxima versão conforme o versionamento semântico adotado.

Atualize:

- Versão do aplicativo.
- Metadados do executável.
- Versão da página pública.
- Changelog.
- Documentação do motor de escalas.
- Documentação das regras operacionais.
- Documentação administrativa.
- Catálogo de códigos de validação.
- Documentação das categorias de ausência.
- Manifesto de atualização.
- AGENTS.md, quando necessário.
Documente detalhadamente o funcionamento da folga retroativa e sua interação com domingos, feriados, bloqueios e alterações manuais.

Preserve o histórico das versões anteriores.

## 31. ENTREGA E RELATÓRIO FINAL
Ao concluir, disponibilize o executável portátil atualizado para avaliação prática.

Apresente um relatório objetivo contendo:

- Versão anterior e nova versão.
- Problemas identificados.
- Causas dos problemas.
- Correções realizadas.
- Funcionalidades adicionadas.
- Melhorias visuais.
- Alterações no motor de escalas.
- Alterações no banco de dados.
- Testes direcionados executados.
- Resultados obtidos.
- Tempo de implementação.
- Tempo de validação.
- Limitações conhecidas.
- Caminho do executável atualizado.
Não publique automaticamente uma release estável antes da autorização do responsável pelo projeto.

## 32. DIRETRIZ FINAL
Inicie imediatamente a implementação.

Não responda apenas com um planejamento.

Priorize a correção dos problemas observados durante a utilização prática.

O MultiScala deverá ser capaz de gerar propostas mesmo diante de inconsistências operacionais, apresentar os problemas de maneira compreensível e permitir que o administrador realize ajustes manuais.

O motor automático deverá auxiliar o administrador, preservando sua autonomia.

A interface deverá ser organizada, intuitiva, visualmente consistente e integralmente compreensível em português brasileiro.

Preserve as funcionalidades existentes, evite processos redundantes e entregue uma versão funcional no menor tempo tecnicamente justificável.