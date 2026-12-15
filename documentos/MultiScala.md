# PROJETO MULTISCALA — DESENVOLVIMENTO INTEGRAL DO SISTEMA

## 1. MISSÃO PRINCIPAL
Desenvolva, literalmente do zero, um sistema completo denominado **MultiScala**, destinado à criação, organização, geração, validação, gerenciamento e publicação de escalas de trabalho.

A grafia official do projeto é **MultiScala**, com as letras M e S maiúsculas. Essa nomenclatura deverá ser respeitada em toda a aplicação, documentação, interface, arquivos de distribuição e publicações.

O ambiente de desenvolvimento é o Visual Studio Code, já vinculado ao diretório do projeto e ao respectivo repositório GitHub.

Não quero apenas uma proposta, demonstração visual, protótipo incompleto ou planejamento teórico. Quero a implementação efetiva, functional, testada e executável da primeira versão do sistema.

Trabalhe com autonomia nas decisões técnicas, respeitando integralmente os requisitos deste documento.

## 2. ORGANIZAÇÃO DO TRABALHO E SUBAGENTES
O Codex deverá atuar como coordenador principal do desenvolvimento, designando até três subagentes especializados, conforme os recursos disponíveis no ambiente.

### Subagente 1 — Backend, banco de dados e inteligência de escalas
Responsável por:

- Arquitetura do backend.
- Banco de dados local.
- Modelagem de dados.
- Autenticação e autorização.
- Gerenciamento de colaboradores, setores e grupos.
- Motor de geração automática de escalas.
- Regras de distribuição de folgas.
- Rodízios.
- Cálculos de jornada.
- Validações e identificação de conflitos.
- Histórico e integridade dos dados.

### Subagente 2 — Interface e experiência do usuário
Responsável por:

- Interface do aplicativo desktop.
- Painel Master.
- Painel administrativo.
- Calendários.
- Formulários.
- Pré-visualização das escalas.
- Página pública de consulta pela rede local.
- Responsividade.
- Identidade visual.
- Exportação de documentos PDF.
- Acessibilidade e usabilidade.

### Subagente 3 — Infraestrutura, segurança e distribuição
Responsável por:

- Empacotamento portátil para Windows.
- Geração do executável.
- Servidor web local.
- Configurações de rede.
- Integração com o firewall do Windows.
- Integração com GitHub Releases.
- Sistema de atualizações.
- Backups e recuperação.
- Automação de builds.
- Testes de distribuição.
- Segurança operacional.

### Responsabilidades do Codex principal
O Codex deverá:

- Coordenar os subagentes.
- Definir contratos de comunicação entre os componentes.
- Evitar alterações concorrentes conflitantes.
- Revisar integralmente o trabalho produzido.
- Identificar e corrigir erros dos subagentes e seus próprios erros.
- Integrar todos os componentes.
- Executar testes reais.
- Validar os resultados.
- Garantir a consistência estrutural do projeto.
- Documentar decisões técnicas.
- Gerar e validar o executável final.
- Preparar a primeira versão para distribuição.
Não delegue aos subagentes a responsabilidade pela aprovação final. Essa responsabilidade pertence ao Codex principal.

Caso o ambiente não disponibilize subagentes nativos, organize o trabalho nessas três frentes, executando-as diretamente e documentando essa limitação.

Documente esse modelo de organização permanentemente no projeto, preferencialmente no arquivo `AGENTS.md`, para que seja reutilizado em futuras solicitações.

## 3. ARQUITETURA E PREMISSAS FUNDAMENTAIS
O MultiScala deverá ser um aplicativo desktop portátil para Windows.

Requisitos fundamentais:

- Não depender de hospedagem externa.
- Não depender de serviços pagos.
- Não exigir instalação complexa.
- Não exigir instalação manual de banco de dados.
- Não exigir instalação manual de linguagens de programação ou runtimes pelo usuário final.
- Funcionar normalmente sem conexão com a internet.
- Possuir baixo consumo de recursos.
- Possuir inicialização rápida.
- Possuir armazenamento persistente.
- Permitir manutenção e evolução futura.
- Possuir servidor web local integrado.
- Possuir mecanismo próprio de atualização pelo GitHub.
A distribuição deverá priorizar um único executável:

`MultiScala.exe`

Caso sejam tecnicamente necessários arquivos auxiliares, eles deverão ser gerados automaticamente ou distribuídos de maneira portátil, sem comprometer a facilidade de utilização.

O objetivo é que o usuário possa baixar o executável, colocá-lo em uma pasta ou dispositivo de armazenamento portátil e executá-lo diretamente.

Avalie tecnologias adequadas para esse cenário, priorizando leveza, segurança, manutenção, estabilidade e compatibilidade com Windows 10 e Windows 11 de 64 bits.

Evite frameworks excessivamente pesados quando existirem alternativas adequadas.

A escolha da tecnologia deverá ser documentada, incluindo justificativas, limitações e alternativas consideradas.

## 4. BANCO DE DADOS LOCAL
Utilize preferencialmente SQLite, considerando sua leveza, estabilidade e independência de servidores externos.

Na primeira execução, o aplicativo deverá apresentar um assistente de configuração inicial.

O Master deverá poder:

- Selecionar o diretório onde o banco de dados será criado.
- Criar um novo banco de dados.
- Selecionar um banco de dados MultiScala existente.
- Definir as credenciais iniciais do Master.
- Configurar a identidade da empresa.
- Configurar inicialmente o servidor local.
O banco de dados deverá ser criado automaticamente.

O aplicativo deverá memorizar o caminho selecionado e reutilizá-lo nas próximas execuções.

Implemente mecanismos para:

- Alteração segura do diretório do banco.
- Backup manual.
- Backup automático.
- Restauração de backups.
- Validação de integridade.
- Migrações versionadas.
- Recuperação em caso de falha.
- Prevenção de corrupção.
- Proteção contra acessos simultâneos incompatíveis.
- Tratamento de indisponibilidade do diretório.
- Preservação dos dados durante atualizações.
Nunca substitua silenciosamente um banco existente por um banco vazio.

Caso o banco configurado esteja indisponível, informe claramente o problema e ofereça opções seguras de recuperação.

O banco não deverá ficar obrigatoriamente no mesmo diretório do executável.

Não permita que atualizações do aplicativo apaguem ou sobrescrevam os dados da empresa.

## 5. NÍVEIS DE ACESSO
O sistema deverá possuir três níveis de acesso.

### 5.1. Master
O Master será o proprietário e responsável técnico pelo MultiScala.

Possuirá acesso integral ao sistema, incluindo todas as funcionalidades administrativas.

Serão exclusivas do Master:

- Configuração do nome da empresa.
- Inserção e substituição da logomarca da empresa.
- Criação de contas administrativas.
- Alteração de contas administrativas.
- Redefinição de senhas administrativas.
- Ativação e desativação de administradores.
- Configurações avançadas do sistema.
- Gerenciamento do banco de dados.
- Gerenciamento de backups.
- Restauração de dados.
- Configurações de rede.
- Configurações do firewall.
- Configurações avançadas de atualização.
- Recuperação de versões anteriores.
- Consulta de registros técnicos e auditorias.
- Gerenciamento de futuras configurações exclusivas do Master.
A arquitetura do painel Master deverá permitir expansão futura.

### 5.2. Administrador
O administrador será o responsável pela operação cotidiana do sistema dentro da empresa.

Poderá:

- Cadastrar colaboradores.
- Editar colaboradores.
- Ativar e desativar colaboradores.
- Cadastrar setores.
- Gerenciar setores.
- Criar grupos e subgrupos.
- Configurar horários.
- Configurar jornadas.
- Definir regras de escalas.
- Cadastrar férias.
- Cadastrar folgas específicas.
- Cadastrar ocorrências especiais.
- Cadastrar feriados.
- Gerar escalas automaticamente.
- Editar escalas manualmente.
- Criar rascunhos.
- Consultar pré-visualizações.
- Publicar escalas.
- Consultar históricos de escalas.
- Exportar PDFs.
- Consultar atualizações disponíveis.
- Autorizar a instalação de atualizações oficiais.
Não poderá:

- Alterar o nome da empresa.
- Alterar a logomarca da empresa.
- Alterar a identidade visual oficial do MultiScala.
- Criar outros administradores.
- Alterar credenciais de terceiros.
- Acessar configurações exclusivas do Master.
- Modificar configurações avançadas de rede.
- Alterar diretamente o banco de dados pelo aplicativo.
- Executar operações de recuperação técnica exclusivas do Master.

### 5.3. Visitante
O visitante será qualquer pessoa que acesse a página pública de consulta pela rede local.

Não será necessário login.

O visitante poderá exclusivamente:

- Consultar escalas oficialmente publicadas.
- Pesquisar colaboradores.
- Pesquisar setores.
- Consultar datas.
- Consultar horários.
- Alternar formatos de visualização.
- Consultar legendas.
- Consultar observações autorizadas para publicação.
Não poderá acessar rascunhos, configurações, credenciais, dados administrativos ou funcionalidades de edição.

## 6. AUTENTICAÇÃO E SEGURANÇA
Toda administração deverá ocorrer exclusivamente pelo aplicativo desktop.

A interface pública disponibilizada pela rede local não deverá oferecer rotas administrativas.

Implemente:

- Autenticação segura.
- Armazenamento de senhas com algoritmos de hash apropriados, preferencialmente Argon2id ou alternativa tecnicamente equivalente.
- Controle de permissões no backend.
- Proteção contra tentativas repetidas de autenticação.
- Sessões seguras.
- Encerramento de sessão.
- Bloqueio de contas desativadas.
- Registro de operações administrativas relevantes.
- Validação de entradas.
- Proteção contra injeção SQL.
- Proteção contra XSS.
- Proteção contra acesso indevido a arquivos.
- Tratamento seguro de imagens enviadas.
- Proteção contra exposição de informações privadas.
Não utilize senhas fixas no código-fonte.

Não publique credenciais, bancos de dados reais, tokens ou informações pessoais no GitHub.

A primeira execução deverá permitir a criação segura da conta Master.

As contas administrativas deverão ser criadas pelo Master, preferencialmente com credenciais temporárias e possibilidade de alteração da própria senha.

As permissões deverão ser verificadas na lógica do sistema, e não apenas pela ocultação de botões na interface.

Considere os princípios da LGPD, especialmente a minimização dos dados pessoais disponibilizados na página pública.

Documente também os limites da proteção de um banco SQLite local diante de usuários com acesso administrativo ao próprio Windows.

## 7. IDENTIDADE VISUAL
O sistema deverá possuir duas identidades visuais independentes.

### Identidade do MultiScala

- Logomarca oficial do projeto.
- Nome MultiScala.
- Identidade visual própria.
- Ícone do executável.
- Identidade permanente na interface.
- Presença discreta nos documentos exportados.
A logomarca definitiva será fornecida posteriormente.

Enquanto ela não estiver disponível, utilize uma identidade provisória claramente identificada e facilmente substituível.

### Identidade da empresa
Configurável exclusivamente pelo Master:

- Nome da empresa.
- Logomarca da empresa.
A identidade da empresa não deverá substituir a identidade do MultiScala.

As duas deverão coexistir harmoniosamente:

- No aplicativo.
- Na página pública.
- Nos calendários.
- Nos PDFs.
- Nos cabeçalhos pertinentes.
A interface deverá ser moderna, limpa, profissional, organizada e intuitiva.

Priorize facilidade de utilização por pessoas sem conhecimento técnico.

Implemente temas claro e escuro, quando viável, mantendo a consistência das cores utilizadas nas escalas.

## 8. CADASTRO DE COLABORADORES
O administrador deverá poder cadastrar, editar, ativar e desativar colaboradores.

Cada colaborador deverá possuir, no mínimo:

- Identificador interno único.
- Nome.
- Nome de exibição, quando necessário.
- Setor.
- Grupo.
- Subgrupo opcional.
- Data de início de atividade.
- Data de encerramento de atividade, quando aplicável.
- Situação ativa ou inativa.
- Jornada semanal.
- Horários de trabalho.
- Horários específicos de domingo.
- Restrições individuais.
- Preferências de folga.
- Férias.
- Ocorrências especiais.
- Histórico de escalas.
A desativação de um colaborador não deverá apagar seu histórico.

Permita pesquisas, filtros e ordenação.

Sempre que possível, permita operações em lote para facilitar o cadastro e a manutenção de equipes maiores.

## 9. SETORES, GRUPOS E SUBGRUPOS
O administrador deverá poder criar setores independentes.

Exemplos:

- Açougue.
- Frios.
- Padaria.
- Reposição.
- Caixa.
- Administração.
Não limite o sistema a esses exemplos.

Cada setor poderá possuir:

- Colaboradores próprios.
- Grupos próprios.
- Subgrupos próprios.
- Horários próprios.
- Regras próprias.
- Dimensionamento próprio.
- Jornada semanal própria.
- Rodízios próprios.
- Calendários próprios.
Permita organizar colaboradores em grupos de trabalho, como:

- Equipe de abertura.
- Equipe de fechamento.
- Equipe intermediária.
- Outros grupos personalizados.
Permita configurar:

- Quantidade mínima de colaboradores por grupo.
- Quantidade mínima por turno.
- Quantidade máxima, quando necessária.
- Horários específicos.
- Dias de funcionamento.
- Restrições de folgas simultâneas.
- Colaboradores essenciais.
- Colaboradores que não podem folgar juntos.
- Substituições temporárias.
- Exceções por data.
O sistema deverá permitir que grupos invertam automaticamente seus turnos mensalmente.

Exemplo:

Dezembro:

- Grupo A: abertura.
- Grupo B: fechamento.
Janeiro:

- Grupo A: fechamento.
- Grupo B: abertura.
Fevereiro:

- Grupo A: abertura.
- Grupo B: fechamento.
A inversão deverá preservar a composição dos grupos, salvo alterações explícitas do administrador.

Permita ajustes pontuais de turno sem modificar permanentemente a configuração original.

## 10. REGIME DE TRABALHO
A primeira versão do MultiScala deverá trabalhar exclusivamente com o regime 5×2.

Regra fundamental:

- Cinco dias de trabalho por semana.
- Dois dias de folga por semana.
As folgas não precisam ser consecutivas.

Não implemente outros regimes nesta primeira versão.

Entretanto, organize a arquitetura para permitir a implementação futura de regimes adicionais sem reconstruir integralmente o motor de escalas.

Considere inicialmente a semana operacional de domingo a sábado, com possibilidade de configuração futura ou administrativa quando tecnicamente apropriado.

O motor deverá considerar semanas completas, inclusive quando uma semana começar em um mês e terminar no mês seguinte.

Não reinicie indevidamente a contagem de folgas na mudança de mês.

Férias, afastamentos e ocorrências especiais deverão possuir tratamento próprio, sem serem automaticamente confundidos com folgas ordinárias.

## 11. JORNADA SEMANAL CONFIGURÁVEL
O administrador deverá poder configurar a jornada semanal contratual.

Exemplos:

- 44 horas.
- 42 horas.
- 40 horas.
- 36 horas.
- Outros valores personalizados.
A configuração poderá ser aplicada:

- Ao setor.
- Ao grupo.
- Ao colaborador individualmente.
A configuração mais específica deverá prevalecer.

Ordem geral de precedência:

1. Exceção individual por data.
2. Configuração individual.
3. Configuração do grupo.
4. Configuração do setor.
5. Configuração geral aplicável.
A precedência deverá ser documentada e exibida claramente quando necessário.

Todos os cálculos deverão utilizar minutos inteiros internamente, evitando erros de arredondamento decorrentes de horas decimais.

Exemplo:

42 horas semanais equivalem a 2.520 minutos.

Divididas em cinco jornadas iguais, correspondem a 504 minutos diários, ou 8 horas e 24 minutos.

## 12. CONFIGURAÇÃO DE HORÁRIOS

### 12.1. Segunda-feira a sábado
O sistema deverá permitir configurar quatro horários:

- Entrada.
- Saída para intervalo.
- Retorno do intervalo.
- Encerramento da jornada.
Exemplo:

- Entrada: 09:00.
- Saída para intervalo: 13:00.
- Retorno: 15:00.
- Encerramento: 19:24.
Resultado:

- Primeiro período: 4 horas.
- Segundo período: 4 horas e 24 minutos.
- Intervalo: 2 horas.
- Jornada prevista: 8 horas e 24 minutos.
Permita configurações diferentes para cada dia da semana.

### 12.2. Domingos
Os domingos deverão possuir configuração independente.

Campos:

- Horário de entrada.
- Horário de saída.
- Duração prevista do intervalo.
Não será obrigatório definir o momento exato em que o intervalo ocorrerá.

O cálculo deverá descontar a duração prevista do intervalo.

A jornada de domingo poderá ser igual ou diferente da jornada dos demais dias.

Não presuma automaticamente que domingo corresponde a uma jornada reduzida.

### 12.3. Exceções por data
Permita que o administrador configure horários específicos para determinadas datas, independentemente dos horários habituais.

Exemplos:

- Vésperas de feriados.
- Feriados.
- Funcionamento reduzido.
- Funcionamento especial.
- Inventários.
- Eventos.
- Necessidades operacionais.
Essas alterações não deverão modificar permanentemente os horários habituais.

## 13. CÁLCULO DE HORAS
O sistema deverá calcular:

- Horas previstas por dia.
- Horas previstas por semana.
- Horas previstas por mês.
- Jornada semanal configurada.
- Diferença entre jornada prevista e jornada configurada.
- Quantidade de dias trabalhados.
- Quantidade de folgas.
- Quantidade de domingos trabalhados.
- Quantidade de feriados trabalhados.
- Quantidade de dias de férias.
- Quantidade de ocorrências especiais.
Apresente os resultados em horas e minutos.

O MultiScala é um sistema de planejamento de escalas.

Não implemente nesta primeira versão:

- Registro eletrônico de ponto.
- Controle de frequência real.
- Apuração de atrasos reais.
- Banco de horas.
- Folha de pagamento.
- Compensação automática de horas.
- Redistribuição automática de horas entre dias.
Caso um colaborador possua uma jornada prevista inferior à jornada semanal configurada, apresente a diferença.

Não modifique automaticamente os horários dos demais dias para compensá-la.

## 14. DIMENSIONAMENTO DAS EQUIPES
O administrador deverá poder configurar quantos colaboradores precisam trabalhar em cada dia da semana.

Permita definir:

- Quantidade exata.
- Quantidade mínima.
- Quantidade máxima, quando aplicável.
- Quantidade por setor.
- Quantidade por grupo.
- Quantidade por turno.
- Quantidade por data específica.
Exemplo:

Um setor possui sete colaboradores.

Para o dia 26/12/2026, o administrador determina que apenas três deverão trabalhar.

O sistema deverá permitir:

- Selecionar automaticamente os três colaboradores.
- Selecionar manualmente os três colaboradores.
- Fixar um ou mais colaboradores e selecionar automaticamente os restantes.
A seleção automática deverá considerar:

- Disponibilidade.
- Férias.
- Folgas obrigatórias.
- Restrições.
- Histórico.
- Equilíbrio das equipes.
- Cobertura dos turnos.
- Regras do regime 5×2.
- Rodízios aplicáveis.
O sistema não deverá simplesmente selecionar os primeiros nomes cadastrados.

Caso o dimensionamento solicitado seja incompatível com as demais regras, apresente um diagnóstico claro.

## 15. RODÍZIO DE DOMINGOS
O rodízio de domingos deverá ser uma funcionalidade central.

Cada setor deverá possuir seu próprio histórico de rodízio.

O administrador poderá definir quantos colaboradores trabalharão aos domingos.

Exemplo:

- Setor com seis colaboradores.
- Três colaboradores trabalham por domingo.
O sistema deverá distribuir os domingos de maneira equilibrada.

Regra obrigatória:

Um colaborador não deverá voltar a trabalhar em um domingo antes que os demais colaboradores elegíveis do mesmo setor tenham participado do ciclo de rodízio.

O sistema deverá:

- Registrar os domingos trabalhados.
- Identificar o ciclo atual.
- Identificar os colaboradores que ainda precisam participar.
- Priorizar quem ainda não trabalhou no ciclo.
- Preservar o histórico entre meses.
- Preservar o histórico entre anos.
- Considerar férias e indisponibilidades.
- Considerar admissões e desligamentos.
- Permitir seleção manual.
- Informar quando uma seleção manual rompe o rodízio.
- Registrar exceções autorizadas.
Quando a quantidade de colaboradores não for divisível pela quantidade necessária aos domingos, trate corretamente a transição entre ciclos.

Não reinicie arbitrariamente o rodízio no início de cada mês.

O histórico definitivo deverá considerar as escalas publicadas. Rascunhos não deverão alterar permanentemente o estado do rodízio.

## 16. FOLGAS E RESTRIÇÕES
O administrador deverá poder configurar:

- Folgas fixas.
- Folgas obrigatórias por data.
- Preferências de folga.
- Dias em que determinado colaborador não pode folgar.
- Dias em que determinado colaborador precisa trabalhar.
- Limites de folgas simultâneas.
- Limites por setor.
- Limites por grupo.
- Limites por subgrupo.
- Restrições entre colaboradores.
- Restrições por dia da semana.
- Restrições por datas especiais.
Exemplo:

Se João precisa folgar no dia 15, o sistema deverá utilizar essa data como uma das duas folgas semanais, quando a ocorrência estiver classificada como folga ordinária.

Exemplo:

Se João e Maria não podem folgar juntos, o gerador deverá respeitar essa restrição.

Permita diferenciar regras obrigatórias de preferências flexíveis.

As preferências poderão ser flexibilizadas quando necessário, desde que o sistema informe o ocorrido.

Regras obrigatórias não poderão ser ignoradas silenciosamente.

## 17. FÉRIAS E OCORRÊNCIAS ESPECIAIS
O administrador deverá poder cadastrar férias informando:

- Colaborador.
- Data inicial.
- Data final.
- Observação opcional.
Durante o período de férias, o colaborador não deverá ser selecionado para trabalhar.

Permita cadastrar ocorrências especiais, como:

- Afastamento.
- Ausência autorizada.
- Licença.
- Folga especial.
- Compromisso particular.
- Outros motivos personalizados.
Cada ocorrência deverá permitir configurar:

- Colaborador.
- Data ou período.
- Categoria.
- Descrição.
- Cor de identificação.
- Se impede o trabalho.
- Se contabiliza como folga ordinária.
- Se a descrição pode ser exibida publicamente.
Separe observações privadas de observações públicas.

Informações médicas, diagnósticos e outros dados pessoais sensíveis não deverão ser disponibilizados automaticamente na página pública ou nos PDFs.

## 18. FERIADOS
O sistema deverá possuir cadastro de feriados.

Implemente:

- Feriados nacionais brasileiros.
- Feriados estaduais.
- Feriados municipais.
- Feriados personalizados.
- Datas especiais.
- Pontos facultativos, devidamente diferenciados de feriados legais.
Os feriados nacionais deverão ser disponibilizados automaticamente, com base em regras e fontes oficiais verificáveis.

Não classifique indiscriminadamente pontos facultativos como feriados nacionais.

Permita:

- Inclusão manual.
- Edição.
- Desativação.
- Aplicação por setor.
- Configuração de funcionamento.
- Configuração de quantidade de colaboradores.
- Configuração de horários especiais.
A manutenção dos feriados deverá funcionar localmente, sem dependência obrigatória de serviços externos.

## 19. MOTOR DE GERAÇÃO AUTOMÁTICA
Desenvolva um motor real de geração de escalas baseado em restrições e critérios de otimização.

Não implemente uma simples distribuição aleatória de folgas.

Avalie algoritmos de satisfação de restrições, programação inteira, backtracking otimizado ou alternativas adequadas à arquitetura selecionada.

O motor deverá gerar escalas mensais considerando simultaneamente:

- Regime 5×2.
- Semanas completas.
- Continuidade entre meses.
- Setores.
- Grupos.
- Subgrupos.
- Horários.
- Cobertura mínima.
- Dimensionamento diário.
- Dimensionamento por turno.
- Férias.
- Folgas obrigatórias.
- Restrições individuais.
- Restrições coletivas.
- Rodízio de domingos.
- Inversão mensal de turnos.
- Feriados.
- Ocorrências especiais.
- Histórico anterior.
- Preferências flexíveis.
- Equilíbrio operacional.
O motor deverá distinguir:

### Restrições obrigatórias
Não podem ser violadas silenciosamente.

### Critérios de otimização
Deverão ser atendidos da melhor maneira possível, respeitando as restrições obrigatórias.

Priorize:

- Equilíbrio na distribuição de folgas.
- Equilíbrio na cobertura dos turnos.
- Equilíbrio entre colaboradores.
- Redução de alterações desnecessárias.
- Preservação dos ajustes manuais.
- Continuidade dos rodízios.
Permita gerar:

- Um mês completo.
- Um setor específico.
- Todos os setores.
- Uma nova proposta.
- Uma nova proposta preservando ajustes bloqueados manualmente.
O administrador deverá poder bloquear determinadas células, colaboradores ou datas para impedir que uma nova geração sobrescreva decisões manuais.

A geração deverá possuir limite de processamento, possibilidade de cancelamento e tratamento adequado de cenários sem solução.

Quando não existir solução válida, apresente:

- Regras conflitantes.
- Datas afetadas.
- Colaboradores afetados.
- Setores afetados.
- Motivo da impossibilidade.
- Possíveis ajustes.
Não invente uma escala aparentemente válida quando as restrições forem matematicamente incompatíveis.

## 20. VALIDAÇÃO TRABALHISTA
Implemente um módulo de validação relacionado à legislação trabalhista brasileira.

Consulte fontes oficiais e atualizadas, incluindo legislação vigente, antes de implementar regras legais.

Considere, quando aplicável:

- Constituição Federal.
- CLT.
- Limites de jornada.
- Intervalos intrajornada.
- Descanso entre jornadas.
- Descanso semanal remunerado.
- Trabalho aos domingos.
- Trabalho em feriados.
- Regras de compensação.
- Particularidades do comércio.
- Convenções e acordos coletivos aplicáveis.
Não presuma que todas as empresas possuem as mesmas condições legais.

Permita parametrização das regras que dependem de instrumentos coletivos ou características da atividade.

Diferencie claramente:

- Violação de regra operacional.
- Possível irregularidade trabalhista.
- Divergência de jornada.
- Advertência.
- Preferência não atendida.
A aplicação deverá informar a origem e a justificativa das validações legais relevantes.

Documente as referências utilizadas e a data de verificação.

Não apresente o sistema como substituto de orientação jurídica especializada.

O objetivo é identificar possíveis irregularidades no planejamento, e não emitir certificação jurídica de conformidade.

## 21. VISUALIZAÇÃO DAS ESCALAS
Implemente, no mínimo, dois formatos principais.

### Formato 1 — Calendário tradicional

- Sete colunas.
- Domingo.
- Segunda-feira.
- Terça-feira.
- Quarta-feira.
- Quinta-feira.
- Sexta-feira.
- Sábado.
As linhas deverão representar as semanas do mês.

Cada data deverá permitir visualizar os colaboradores, horários, folgas e ocorrências pertinentes.

### Formato 2 — Matriz de colaboradores

- Uma linha por colaborador.
- Uma coluna por dia do mês.
- Identificação clara do dia da semana.
- Identificação dos horários.
- Identificação das folgas.
- Identificação das férias.
- Identificação das ocorrências especiais.
Permita alternar entre os formatos sem modificar os dados da escala.

Implemente filtros por:

- Mês.
- Ano.
- Setor.
- Grupo.
- Colaborador.
- Data.
- Horário.
- Turno.
- Situação.
A visualização deverá permanecer legível em computadores e dispositivos móveis.

Na matriz, utilize cabeçalhos e identificação de colaboradores fixos durante a rolagem, quando tecnicamente adequado.

## 22. CORES, LEGENDAS E OBSERVAÇÕES
Utilize cores distintas para identificar:

- Domingos.
- Feriados.
- Dias trabalhados.
- Folgas ordinárias.
- Folgas especiais.
- Férias.
- Afastamentos.
- Ocorrências personalizadas.
As cores deverão ser consistentes em todas as visualizações e nos PDFs.

Permita personalização administrativa quando apropriado.

Não utilize exclusivamente cores para transmitir informações. Utilize também siglas, textos ou símbolos acessíveis.

Quando uma data for simultaneamente domingo e feriado, preserve a identificação das duas condições.

Abaixo das tabelas, disponibilize automaticamente:

- Legenda das cores.
- Legenda das siglas.
- Observações públicas.
- Descrição de ocorrências especiais autorizadas.
Exemplo:

João — 15/12/2026 — Ausência autorizada.

As descrições privadas não deverão aparecer publicamente.

## 23. RASCUNHOS E PUBLICAÇÃO
Implemente um fluxo formal de publicação.

Estados mínimos:

- Rascunho.
- Publicado.
- Arquivado.
O administrador deverá poder:

- Criar um rascunho.
- Gerar uma escala.
- Editar manualmente.
- Executar validações.
- Visualizar a prévia.
- Corrigir conflitos.
- Salvar alterações.
- Publicar oficialmente.
A pré-visualização deverá reproduzir fielmente a aparência da publicação final.

Entretanto, deverá possuir identificação clara:

**PRÉ-VISUALIZAÇÃO — ESCALA NÃO PUBLICADA**

Enquanto um rascunho estiver sendo editado, a escala anteriormente publicada deverá continuar disponível.

Somente após a confirmação explícita de publicação a nova versão deverá substituir a anterior na página pública.

A publicação deverá ocorrer de maneira transacional, evitando estados parcialmente publicados.

Não permita que rascunhos sejam acessados pela rede local.

Implemente histórico de publicações contendo:

- Identificador da versão da escala.
- Data.
- Horário.
- Administrador responsável.
- Setor.
- Período.
- Alterações realizadas.
- Motivo da alteração, quando informado.
Permita restaurar versões anteriores como novos rascunhos, preservando o histórico original.

## 24. EXPORTAÇÃO EM PDF
O administrador deverá poder gerar documentos PDF das escalas.

Cada mês deverá possuir seu próprio arquivo PDF.

Caso vários meses sejam selecionados, gere arquivos independentes.

Os PDFs deverão conter:

- Logomarca do MultiScala.
- Logomarca da empresa.
- Nome da empresa.
- Setor.
- Mês.
- Ano.
- Tabela da escala.
- Horários.
- Folgas.
- Férias.
- Ocorrências especiais autorizadas.
- Legendas.
- Observações públicas.
- Data de geração.
- Identificação da revisão da escala.
- Versão do MultiScala, discretamente.
Permita exportar nos formatos de calendário tradicional e matriz de colaboradores.

Priorize:

- Papel A4.
- Orientação retrato ou paisagem, conforme o conteúdo.
- Legibilidade.
- Aproveitamento adequado do espaço.
- Cabeçalhos repetidos quando necessário.
- Ausência de textos cortados.
- Ausência de sobreposição.
- Qualidade de impressão.
Sempre que possível, organize um mês em uma única página, sem comprometer a legibilidade.

Quando necessário, utilize múltiplas páginas dentro do PDF daquele mês.

PDFs gerados a partir de rascunhos deverão possuir marcação explícita de pré-visualização.

## 25. SERVIDOR WEB LOCAL
O aplicativo deverá possuir um servidor web local integrado.

Quando o MultiScala estiver em execução, o servidor deverá disponibilizar a página pública de consulta das escalas oficialmente publicadas.

Exemplo:

`http://192.168.1.100:8080`

O endereço acima é apenas ilustrativo.

O endereço real deverá ser detectado automaticamente.

A página deverá ser acessível por:

- Computadores.
- Notebooks.
- Smartphones.
- Tablets.
- Outros dispositivos com navegador compatível.
Os dispositivos deverão estar conectados à rede local autorizada da empresa.

Não será necessário instalar aplicativos adicionais.

Não será necessário login para consultar as escalas publicadas.

A página pública deverá possuir:

- Logomarca do MultiScala.
- Logomarca da empresa.
- Nome da empresa.
- Calendários.
- Filtros.
- Pesquisa por colaborador.
- Pesquisa por setor.
- Pesquisa por horário.
- Pesquisa por data.
- Alternância de visualização.
- Legendas.
- Observações públicas.
- Versão do aplicativo discretamente no rodapé.
Toda a administração permanecerá exclusivamente no aplicativo desktop.

Não disponibilize interfaces administrativas pela rede.

O servidor público deverá utilizar uma camada de acesso estritamente limitada aos dados autorizados para publicação.

Não exponha diretamente o banco de dados.

Não exponha arquivos internos, configurações, credenciais ou logs.

Não configure encaminhamento automático de portas no roteador, UPnP, túneis públicos ou exposição à internet.

## 26. GERENCIAMENTO DE REDE
Crie uma área exclusiva do Master denominada Gerenciamento de Rede.

Essa área deverá permitir:

- Consultar o estado do servidor.
- Identificar interfaces de rede.
- Identificar endereços IPv4 locais.
- Selecionar a interface autorizada.
- Configurar a porta.
- Verificar disponibilidade da porta.
- Identificar conflitos.
- Iniciar o servidor.
- Interromper o servidor.
- Reiniciar o servidor.
- Copiar o endereço de acesso.
- Gerar QR Code.
- Executar diagnósticos.
- Consultar registros de falhas.
O servidor deverá iniciar automaticamente junto ao aplicativo quando essa opção estiver habilitada.

Na interface administrativa comum, disponibilize uma área de consulta contendo:

- Estado do servidor.
- Endereço IP.
- Porta.
- Link completo.
- QR Code.
- Botão para copiar o endereço.
A alteração das configurações avançadas continuará exclusiva do Master.

Trate mudanças de IP, desconexões e indisponibilidade de rede.

Documente claramente que a página pública somente permanecerá acessível enquanto o computador hospedeiro estiver ligado, conectado e com o servidor do MultiScala em execução.

## 27. INTEGRAÇÃO COM O FIREWALL DO WINDOWS
O Master deverá poder gerenciar a liberação da porta utilizada pelo MultiScala diretamente pelo aplicativo.

Implemente:

- Verificação da existência da regra.
- Criação da regra necessária.
- Atualização da regra.
- Remoção da regra.
- Diagnóstico de bloqueios.
- Verificação do perfil de rede.
- Identificação de falhas de autorização.
Não desative o firewall do Windows.

Não crie regras excessivamente permissivas.

Restrinja a comunicação à porta, protocolo, aplicativo e rede local autorizada, conforme tecnicamente aplicável.

Utilize perfis de rede adequados, evitando exposição desnecessária em redes públicas.

Caso sejam necessários privilégios elevados, solicite autorização do Windows exclusivamente para a operação correspondente.

O aplicativo não deverá exigir execução permanente como administrador do Windows.

A implementação deverá tratar corretamente alterações no caminho do executável, mudanças de porta e atualizações.

Não informe que uma porta está acessível por outros dispositivos sem realizar verificações adequadas.

Quando não for possível validar a conectividade externamente, informe essa limitação.

## 28. SISTEMA DE ATUALIZAÇÕES PELO GITHUB
Implemente um mecanismo próprio de atualização integrado ao GitHub Releases do repositório oficial.

O endereço do repositório deverá ser identificado a partir da configuração Git existente e armazenado de maneira apropriada.

Sempre que o aplicativo for iniciado:

1. Identificar a versão instalada.
2. Consultar o GitHub Releases.
3. Identificar a versão estável mais recente compatível.
4. Comparar as versões semanticamente.
5. Verificar a existência de um pacote válido.
6. Notificar o administrador quando houver atualização.
A verificação deverá ocorrer em segundo plano, sem impedir a utilização do aplicativo.

A notificação deverá apresentar:

- Versão instalada.
- Versão disponível.
- Data da publicação.
- Changelog.
- Informações relevantes.
- Botão Atualizar agora.
- Opção de atualizar posteriormente.
A atualização nunca deverá ser instalada automaticamente sem autorização do Master ou de um administrador autorizado.

Caso não exista conexão com a internet, o aplicativo deverá continuar funcionando normalmente.

Disponibilize também um botão de verificação manual.

Não utilize simplesmente a branch principal como fonte de atualização.

As atualizações deverão ser provenientes de releases oficiais e versionadas.

Versões experimentais ou pré-releases não deverão ser instaladas automaticamente pelo canal estável.

## 29. PROCESSO SEGURO DE ATUALIZAÇÃO
Ao autorizar uma atualização, o aplicativo deverá:

1. Verificar a compatibilidade do pacote.
2. Verificar espaço disponível.
3. Baixar o pacote para um diretório temporário seguro.
4. Validar a integridade do arquivo.
5. Validar sua autenticidade.
6. Criar um backup consistente do banco de dados.
7. Preservar configurações.
8. Preservar a versão anterior do aplicativo.
9. Encerrar corretamente os componentes necessários.
10. Aplicar a atualização.
11. Executar migrações necessárias.
12. Reiniciar o aplicativo.
13. Validar a inicialização.
14. Registrar o resultado.
Considere que um executável em execução no Windows normalmente não pode substituir a si próprio diretamente.

Implemente um mecanismo auxiliar de atualização seguro, capaz de realizar a substituição após o encerramento do processo principal.

O mecanismo auxiliar poderá ser extraído temporariamente pelo próprio aplicativo, preservando a proposta de distribuição portátil.

Utilize hashes SHA-256 e um mecanismo apropriado de verificação criptográfica da autenticidade dos pacotes.

Um hash isolado não deverá ser tratado como prova suficiente de autenticidade.

Proteja as chaves de assinatura e não inclua chaves privadas no aplicativo ou no repositório.

Implemente tratamento para:

- Download interrompido.
- Arquivo corrompido.
- Assinatura inválida.
- Falha de conexão.
- Falha de permissão.
- Falha de substituição.
- Falha de migração.
- Falha de inicialização.
- Interrupção inesperada.
Implemente recuperação segura da versão anterior quando tecnicamente possível.

A recuperação deverá considerar a compatibilidade entre a versão do aplicativo e o esquema do banco de dados.

Nunca execute um downgrade incompatível sobre um banco migrado sem uma estratégia segura de recuperação.

## 30. CENTRAL DE ATUALIZAÇÕES DO MASTER
Crie uma área exclusiva do Master para gerenciamento avançado das atualizações.

Deverá apresentar:

- Versão instalada.
- Última versão disponível.
- Histórico de versões instaladas.
- Data de instalação.
- Changelog.
- Resultado das atualizações.
- Registros de falhas.
- Backups associados.
- Informações de compatibilidade.
- Opções seguras de recuperação.
- Diagnósticos.
O administrador comum poderá consultar atualizações e autorizar a instalação de releases oficiais.

As operações avançadas de recuperação e configuração permanecerão exclusivas do Master.

## 31. VERSIONAMENTO OBRIGATÓRIO
O MultiScala deverá utilizar versionamento semântico:

`MAJOR.MINOR.PATCH`

Exemplos:

- `0.1.0` — Primeira versão funcional.
- `0.1.1` — Correções compatíveis.
- `0.2.0` — Novas funcionalidades durante o desenvolvimento inicial.
- `1.0.0` — Primeira versão considerada estável, quando apropriado.
Inicie o desenvolvimento com a versão `0.1.0`, utilizando identificadores de pré-release durante a construção, quando necessário.

A versão deverá possuir uma fonte central de verdade.

Não permita divergências entre:

- Versão do código.
- Versão do executável.
- Versão exibida na interface.
- Versão exibida na página pública.
- Versão do pacote.
- Tag Git.
- GitHub Release.
- Changelog.
A versão deverá ser exibida discretamente no rodapé do aplicativo e da página pública.

## 32. CHANGELOG RÍGIDO E PERMANENTE
Crie o arquivo `CHANGELOG.md` desde o início do desenvolvimento.

O changelog deverá registrar detalhadamente a evolução do projeto.

Cada versão deverá conter:

- Número da versão.
- Data.
- Resumo.
- Funcionalidades adicionadas.
- Funcionalidades alteradas.
- Correções realizadas.
- Funcionalidades removidas.
- Alterações de segurança.
- Alterações no banco de dados.
- Migrações.
- Alterações de infraestrutura.
- Alterações de interface.
- Impactos operacionais.
- Compatibilidade.
- Problemas conhecidos.
- Testes e validações realizados.
Utilize uma seção de alterações ainda não publicadas.

Toda alteração relevante deverá atualizar essa seção.

Antes de publicar uma release, consolide as alterações na versão correspondente.

Não publique versões sem changelog.

Não permita que o changelog seja tratado como uma tarefa opcional.

O histórico deverá ser preservado integralmente.

O changelog deverá estar disponível também dentro do aplicativo.

## 33. AUDITORIA ADMINISTRATIVA
Implemente um histórico de operações administrativas separado do changelog técnico.

Registre, quando aplicável:

- Usuário responsável.
- Data.
- Horário.
- Tipo de operação.
- Entidade afetada.
- Alterações realizadas.
- Resultado da operação.
Inclua operações como:

- Criação de colaboradores.
- Alteração de colaboradores.
- Alteração de horários.
- Alteração de regras.
- Criação de escalas.
- Publicação de escalas.
- Restauração de escalas.
- Alteração de configurações.
- Criação de contas administrativas.
- Alterações de permissões.
- Backups.
- Restaurações.
- Atualizações.
Não registre senhas, tokens ou outros segredos.

Proteja os registros contra alterações realizadas pela interface administrativa comum.

Documente as limitações de auditoria inerentes ao armazenamento local.

## 34. DOCUMENTAÇÃO PERMANENTE
Mantenha documentação atualizada desde o início.

Crie, no mínimo:

- `README.md`
- `AGENTS.md`
- `CHANGELOG.md`
- `LICENSE`, após definição apropriada da licença.
- `docs/ARCHITECTURE.md`
- `docs/DATABASE.md`
- `docs/SCHEDULING_ENGINE.md`
- `docs/BUSINESS_RULES.md`
- `docs/SECURITY.md`
- `docs/NETWORK.md`
- `docs/UPDATES.md`
- `docs/BUILD.md`
- `docs/TESTING.md`
- `docs/DEPLOYMENT.md`
- `docs/MASTER_GUIDE.md`
- `docs/ADMIN_GUIDE.md`
- `docs/USER_GUIDE.md`
- `docs/TROUBLESHOOTING.md`
- `docs/LEGAL_REFERENCES.md`
A documentação deverá explicar o funcionamento real do sistema.

Não crie documentação fictícia sobre funcionalidades ainda não implementadas.

Documente decisões arquiteturais importantes, incluindo motivos, alternativas e consequências.

## 35. INTEGRAÇÃO COM GITHUB
Utilize o repositório GitHub já vinculado ao projeto.

Antes de iniciar:

- Verifique o estado do Git.
- Identifique a branch atual.
- Identifique o remote.
- Identifique arquivos existentes.
- Preserve arquivos e alterações legítimas.
- Não execute operações destrutivas sem necessidade.
Organize commits coerentes e descritivos.

Implemente automações com GitHub Actions para:

- Instalação de dependências.
- Verificação estática.
- Compilação.
- Testes.
- Build para Windows.
- Empacotamento.
- Geração de hashes.
- Validação de artefatos.
- Preparação de releases.
Configure a publicação de releases de maneira controlada.

A release deverá disponibilizar, quando aplicável:

- Executável portátil.
- Manifesto de atualização.
- Hashes.
- Assinaturas.
- Changelog.
- Instruções de utilização.
Não publique segredos ou dados reais.

Não altere a visibilidade do repositório sem autorização.

Caso o repositório seja privado, avalie uma estratégia segura de distribuição das atualizações sem incorporar tokens privilegiados ao executável.

Não declare que uma release foi publicada sem confirmar sua existência no GitHub.

## 36. TESTES OBRIGATÓRIOS
Não considere uma funcionalidade concluída apenas porque seu código foi escrito.

Implemente e execute testes reais.

### Testes do motor de escalas
Valide:

- Regime 5×2.
- Folgas consecutivas e alternadas.
- Semanas entre meses.
- Semanas entre anos.
- Folgas obrigatórias.
- Férias.
- Afastamentos.
- Rodízio de domingos.
- Rodízio com equipes de tamanho ímpar.
- Inversão mensal de turnos.
- Restrições entre colaboradores.
- Dimensionamento diário.
- Cobertura por turno.
- Seleção manual.
- Seleção automática.
- Preservação de ajustes bloqueados.
- Cenários matematicamente impossíveis.

### Testes de jornada
Valide:

- Cálculos em minutos.
- Intervalos.
- Jornada de domingo.
- Jornada semanal.
- Jornada mensal.
- Divergências.
- Exceções por data.
- Precedência de configurações.
Utilize como caso obrigatório:

09:00–13:00 e 15:00–19:24.

Resultado esperado:

8 horas e 24 minutos diários e 42 horas em cinco dias equivalentes.

### Testes de segurança
Valide:

- Autenticação.
- Permissões.
- Separação entre Master e administrador.
- Impossibilidade de acesso administrativo pela página pública.
- Impossibilidade de consultar rascunhos publicamente.
- Proteção contra entradas maliciosas.
- Proteção de informações privadas.
- Ausência de credenciais no código.

### Testes de publicação
Valide:

- Criação de rascunho.
- Pré-visualização.
- Publicação.
- Preservação da publicação anterior.
- Histórico.
- Restauração como novo rascunho.
- Atualização da página pública.

### Testes de infraestrutura
Valide:

- Inicialização do executável.
- Primeira configuração.
- Criação do banco.
- Seleção de diretório.
- Persistência.
- Funcionamento offline.
- Servidor local.
- Detecção de IP.
- Configuração de porta.
- Porta ocupada.
- Firewall.
- QR Code.
- Backup.
- Restauração.
- Atualização.
- Recuperação após falha.

### Testes de PDF
Valide:

- Calendário tradicional.
- Matriz de colaboradores.
- Logomarcas.
- Legendas.
- Observações.
- Paginação.
- Impressão.
- Meses com diferentes quantidades de dias.
- Setores com diferentes quantidades de colaboradores.
- Ausência de sobreposição ou cortes.

## 37. CENÁRIOS PRÁTICOS DE VALIDAÇÃO
Crie dados fictícios exclusivamente para testes.

### Cenário A
Setor com seis colaboradores, divididos em dois grupos de três.

- Jornada semanal de 42 horas.
- Regime 5×2.
- Três colaboradores trabalhando aos domingos.
- Inversão mensal dos grupos de abertura e fechamento.
- Restrições entre colaboradores essenciais.
- Folgas obrigatórias.
- Férias durante parte do mês.

### Cenário B
Setor com sete colaboradores.

- Apenas três deverão trabalhar em uma data específica.
- Seleção automática.
- Seleção manual.
- Rodízio de domingos.
- Transição entre ciclos com quantidade ímpar de colaboradores.

### Cenário C
Geração de escalas de dezembro de 2026 e janeiro de 2027.

Valide:

- Continuidade entre meses.
- Continuidade entre anos.
- Feriados.
- Rodízios.
- Inversão de turnos.
- Férias.
- Semanas compartilhadas entre meses.

### Cenário D
Configuração intencionalmente impossível.

O sistema deverá identificar a impossibilidade, explicar os conflitos e sugerir ajustes, sem produzir uma escala falsamente válida.

### Cenário E
Atualização simulada entre duas versões do aplicativo.

Valide:

- Detecção da versão.
- Notificação.
- Autorização.
- Download.
- Integridade.
- Autenticidade.
- Backup.
- Substituição.
- Migração.
- Reinicialização.
- Preservação dos dados.
- Recuperação diante de falha.

## 38. QUALIDADE DO CÓDIGO E VERIFICAÇÕES DO VS CODE
Esta etapa é obrigatória.

O Codex deverá realizar uma auditoria integral do projeto antes de considerar a tarefa concluída.

Verifique:

- Erros de compilação.
- Erros de tipagem.
- Imports inválidos.
- Dependências ausentes.
- Referências quebradas.
- Problemas estruturais.
- Incompatibilidades entre arquivos.
- Erros de comunicação entre componentes.
- Código duplicado.
- Código morto.
- Vulnerabilidades.
- Problemas de concorrência.
- Problemas de persistência.
- Vazamentos de recursos.
- Tratamento inadequado de exceções.
- Falhas de autorização.
- Inconsistências de configuração.
Execute as ferramentas de análise estática, lint, verificação de tipos e testes adequadas à tecnologia escolhida.

Verifique os problemas apontados pelo VS Code sempre que o ambiente disponibilizar acesso a esses diagnósticos.

Caso não seja possível acessar diretamente o painel de problemas do VS Code, execute as ferramentas equivalentes responsáveis pela geração dos diagnósticos.

Não esconda erros por meio de:

- Supressões injustificadas.
- Desativação de regras.
- Exclusão artificial de arquivos.
- Remoção de testes.
- Conversões inseguras.
- Tratamento genérico que apenas silencie exceções.
Corrija as causas dos problemas.

Não declare que testes passaram quando não foram executados.

Não declare que o executável funciona sem efetivamente executá-lo em um ambiente Windows compatível.

Caso alguma validação dependa de um ambiente indisponível, registre-a como pendente e explique exatamente o motivo.

## 39. ESTRATÉGIA DE EXECUÇÃO
Organize o desenvolvimento em etapas.

### Etapa 1 — Fundação

- Inspeção do ambiente.
- Escolha da arquitetura.
- Organização do projeto.
- Documentação inicial.
- Definição dos subagentes.
- Versionamento inicial.
- Banco de dados.
- Autenticação.

### Etapa 2 — Núcleo funcional

- Colaboradores.
- Setores.
- Grupos.
- Horários.
- Jornadas.
- Regras.
- Férias.
- Feriados.
- Motor de escalas.

### Etapa 3 — Interfaces

- Painel Master.
- Painel administrativo.
- Calendários.
- Edição manual.
- Rascunhos.
- Pré-visualização.
- Publicação.
- PDFs.

### Etapa 4 — Infraestrutura

- Servidor local.
- Página pública.
- Rede.
- Firewall.
- Backups.
- Atualizações.
- GitHub Actions.
- Empacotamento.

### Etapa 5 — Auditoria

- Revisão integral.
- Testes automatizados.
- Testes de integração.
- Testes de segurança.
- Testes de execução.
- Correção de problemas.
- Validação final.

### Etapa 6 — Entrega

- Executável portátil.
- Documentação.
- Changelog.
- Relatório técnico.
- Artefatos de distribuição.
- Release oficial, quando houver permissões e condições seguras.
Trabalhe em paralelo sempre que possível.

Não interrompa o desenvolvimento para solicitar decisões técnicas que possam ser tomadas com segurança e justificadas documentalmente.

Solicite intervenção apenas quando houver bloqueio real, necessidade de credenciais, autorização externa ou decisão que possa comprometer dados, segurança ou requisitos fundamentais.

## 40. CRITÉRIOS DE ACEITAÇÃO DA PRIMEIRA VERSÃO
A primeira versão somente poderá ser considerada funcional quando for possível:

1. Baixar ou localizar o executável.
2. Executá-lo sem instalação complexa.
3. Criar a conta Master.
4. Selecionar o diretório do banco de dados.
5. Configurar o nome da empresa.
6. Inserir a logomarca da empresa.
7. Criar uma conta administrativa.
8. Entrar como administrador.
9. Cadastrar setores.
10. Cadastrar colaboradores.
11. Criar grupos.
12. Configurar horários.
13. Configurar jornadas semanais.
14. Definir dimensionamento diário.
15. Definir regras de folgas.
16. Configurar férias.
17. Configurar rodízios.
18. Gerar automaticamente uma escala mensal.
19. Editar manualmente a escala.
20. Validar a escala.
21. Consultar a pré-visualização.
22. Publicar oficialmente.
23. Exportar o PDF mensal.
24. Iniciar o servidor local.
25. Consultar o endereço IP.
26. Gerar o QR Code.
27. Gerenciar a regra de firewall pela área Master.
28. Acessar a escala publicada pelo navegador.
29. Consultar a escala por outro dispositivo da rede autorizada.
30. Verificar atualizações pelo GitHub.
31. Autorizar uma atualização.
32. Preservar dados durante a atualização.
33. Consultar o changelog.
34. Consultar a versão instalada.
35. Realizar backup.
36. Restaurar backup.
37. Encerrar e reabrir o aplicativo sem perda de dados.
38. Utilizar as funcionalidades locais sem internet.
Qualquer item não validado deverá ser identificado explicitamente como pendente.

## 41. RELATÓRIO FINAL OBRIGATÓRIO
Ao finalizar, apresente um relatório completo contendo:

### Identificação

- Nome do projeto.
- Versão.
- Data.
- Estado geral.

### Arquitetura

- Tecnologias utilizadas.
- Justificativas.
- Estrutura dos componentes.
- Banco de dados.
- Servidor local.
- Sistema de atualização.

### Trabalho dos subagentes

- Responsabilidades.
- Atividades realizadas.
- Resultados.
- Problemas encontrados.
- Correções realizadas.

### Funcionalidades

- Implementadas.
- Validadas.
- Parcialmente implementadas.
- Pendentes.
- Limitações.

### Auditoria
Para cada problema relevante identificado, informe:

- Problema.
- Localização.
- Causa.
- Impacto.
- Correção aplicada.
- Validação realizada.

### Testes

- Comandos executados.
- Resultados.
- Quantidade de testes.
- Falhas encontradas.
- Correções.
- Testes pendentes.
- Motivos de eventuais impedimentos.

### Distribuição

- Caminho exato do executável.
- Tamanho do executável.
- Versão.
- Hash SHA-256.
- Instruções de execução.
- Link da release, caso publicada.
- Requisitos do Windows.
- Dependências externas, caso inevitáveis.

### Considerações finais

- Problemas conhecidos.
- Limitações reais.
- Recomendações de manutenção.
- Próximas etapas.
- Sugestões de evolução futura.
Não apresente resultados fictícios.

## 42. DIRETRIZ FINAL DE EXECUÇÃO
Inicie imediatamente a construção do MultiScala.

Não se limite a responder com um planejamento.

Utilize o planejamento como instrumento interno de execução e avance efetivamente para a implementação.

Priorize uma primeira versão funcional, segura, leve, portátil e extensível.

Mantenha a documentação e o changelog atualizados durante todo o processo, e não apenas ao final.

O Codex principal deverá acompanhar, revisar e validar continuamente o trabalho dos subagentes.

O objetivo final é disponibilizar um aplicativo real que possa ser executado no computador da empresa, gerenciar escalas de trabalho, publicar essas escalas para consulta pela rede local e receber futuras atualizações por meio do GitHub Releases.

Não considere a tarefa concluída enquanto existirem erros críticos, funcionalidades fundamentais não implementadas ou problemas de compilação não resolvidos.

Entregue a primeira versão funcional do **MultiScala**.