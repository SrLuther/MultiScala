# Guia do Master

O perfil **Master** reúne as operações técnicas e de propriedade do MultiScala. A interface administrativa é local ao aplicativo desktop; a porta pública não deve ser usada para administrar.

## Recursos disponíveis

- Configuração inicial com conta Master, empresa e caminho opcional do banco.
- Gestão de contas administrativas, ativação e redefinição de senha.
- Alteração de identidade da empresa e envio/remoção de logomarca.
- Consulta de auditoria e inventário dos arquivos utilizados pelo sistema.
- Criação, verificação e restauração de backup SQLite. A restauração exige desafio de uso único, verifica o arquivo e cria backup prévio.
- Consulta do estado de rede, URLs locais, geração offline de QR e diagnóstico/gestão de regra de Firewall com confirmação explícita.
- Consulta manual de release/atualização e estado da chave de confiança.

## Limites e cuidados

- Atualização assinada permanece desabilitada até provisionar uma chave pública de confiança válida; a chave privada de assinatura não pode ser armazenada no repositório nem no pacote. O fluxo de release é manual e cria rascunho para revisão.
- Os controles de rede atualmente exibem endereço/QR e oferecem diagnóstico/Firewall; ainda não equivalem a um painel completo para escolher interface/porta nem controlar o ciclo de vida do servidor.
- A auditoria registra operações administrativas selecionadas, mas nem toda alteração contém diff detalhado ou resultado de falhas. O arquivo SQLite local pode ser alterado por um administrador do Windows; consulte [SECURITY.md](./SECURITY.md).
- Não altere manualmente o banco enquanto o aplicativo estiver aberto. Antes de restaurar, confirme a empresa e o arquivo selecionado; a operação substitui o estado atual após criar o backup prévio.
- Firewall real, acesso de outro dispositivo e instalação/rollback de atualização precisam de validação em ambiente de QA. O teste automatizado do Firewall usa runner falso.

Consulte [DATABASE.md](./DATABASE.md), [NETWORK.md](./NETWORK.md), [UPDATES.md](./UPDATES.md), [SECURITY.md](./SECURITY.md) e [TROUBLESHOOTING.md](./TROUBLESHOOTING.md) antes de uma operação técnica.
