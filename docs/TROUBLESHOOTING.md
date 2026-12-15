# Solução de problemas

## Aplicativo não inicia

Extraia o pacote completo e não mova somente `MultiScala.exe`: os binários do servidor e do helper, `wwwroot/`, `e_sqlite3.dll` e demais dependências precisam permanecer juntos. Preserve a mensagem/log e confirme se já existe outra instância MultiScala. Para desenvolvimento, use .NET 10 e os comandos de [BUILD.md](./BUILD.md). O pacote foi exercitado neste computador de desenvolvimento; execução em máquina Windows limpa ainda não foi certificada.

## Erro após login ou ao abrir a aba de escalas

Anote a operação, período e mensagem completa. Se ocorrer logo após autenticação, tente novamente com um perfil de teste e informe a falha sem apagar o banco. Rode os harnesses documentados em [TESTING.md](./TESTING.md) com dados descartáveis para reproduzir.

## Banco de dados indisponível

Não crie um banco vazio sobre o caminho já configurado nem selecione outro arquivo sem identificar o original. Confirme permissões e disponibilidade do disco/pasta, mantenha uma cópia do arquivo e procure o Master. O Master pode listar/verificar backups e restaurar com confirmação e backup prévio. Consulte [DATABASE.md](./DATABASE.md); falhas físicas e acesso simultâneo externo não são resolvidos automaticamente.

## Acesso pela rede local falha

Confirme que o MultiScala está em execução e use a URL pública exibida pela janela desktop, não a porta administrativa de loopback. Teste a URL em outro dispositivo autorizado. Firewall, isolamento Wi-Fi, perfil de rede e roteamento podem impedir acesso; a existência de um listener não comprova alcance LAN. Consulte [NETWORK.md](./NETWORK.md). Nenhuma regra real de Firewall foi alterada pelos testes automatizados.

## Backup ou restauração

As operações Master de backup, verificação e restauração estão implementadas. A restauração é destrutiva para o estado corrente: confirme o backup, conclua o desafio de uso único e verifique o backup prévio gerado. Nunca edite o SQLite enquanto o aplicativo o utiliza.

## Atualizações

A consulta manual e o pipeline local de validação/estagiamento existem, mas instalação real em VM Windows ainda não foi validada. A atualização oficial falha de forma fechada enquanto a chave pública de confiança for placeholder; não desative a verificação nem substitua o executável manualmente. Consulte [UPDATES.md](./UPDATES.md). Não há release estável confirmada no estado documentado.
