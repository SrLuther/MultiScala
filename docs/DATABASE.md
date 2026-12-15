# Banco de dados local

## Configuração e esquema

SQLite é a fonte de persistência local. Por padrão, o arquivo fica em `%LOCALAPPDATA%/MultiScala/multiscala.db`; a configuração inicial também pode receber diretório/caminho alternativo. A criação não substitui banco já configurado silenciosamente. As migrações chegam ao schema v13: v6 acrescenta relação de folga não coincidente; v7 adiciona IDs de turno aos grupos e snapshots de turno às marcações; v8 adiciona categorias de ausência e notas privadas; v9 persiste regras individuais de folga retroativa; v10 separa a âncora manual do bloqueio administrativo; v11 acrescenta jornada contratual por colaborador/grupo/setor, datas do vínculo e exceções datadas; v12 congela nas escalas os efeitos e notas públicas de ocorrências; v13 acrescenta escopo/setor, atividade, equipe/horário especial aos feriados e snapshots da política efetiva por data. Backup/verificação/restauração reconhecem o schema corrente e recusam versões futuras. Migrações e preservação de dados são exercitadas em fixtures descartáveis. API Smoke cobre especificamente restaurar uma escala publicada como rascunho com snapshots v12/v13 mesmo após mudança de políticas vivas; isso não substitui verificar visualmente o fluxo administrativo.

## Backups e recuperação

`DatabaseBackupService` faz snapshot consistente via SQLite online backup, lista somente IDs/metadados sem caminho absoluto, verifica `integrity_check` e versão de esquema, e recusa banco de versão futura. O restore cria snapshot prévio, prepara restauração em arquivo temporário e substitui atomicamente. As rotas Master-only exigem desafio de uso único para restore, limpam pools SQLite e invalidam sessões. O smoke da API e o harness de infra cobrem backup, integridade, restore e backup prévio.

O serviço não torna seguro restaurar uma base de origem incompatível, nem substitui cópia externa protegida contra perda do dispositivo. A coordenação é local ao processo/aplicação; corrupção/disco falho e acesso simultâneo externo exigem procedimento operacional adicional.

## Limite de segurança

SQLite é arquivo local: um administrador do Windows pode copiar/inspecionar/alterar o banco e backups. O aplicativo não oferece criptografia at-rest pelo simples uso de SQLite. Restrinja ACLs e proteja cópias. Não armazene banco de produção no diretório de executáveis.
