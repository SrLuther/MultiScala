# Como avaliar a prévia do novo motor (0.5.0-dev.1)

Versão de desenvolvimento para teste. **Não é release** e não substitui o aplicativo antigo, que continua intacto.

## Abrir

- Executável portátil: `artifacts\planner-preview\MultiScala.Planner.exe` (não precisa instalar nem ter .NET).
- Para testar com dados fictícios sem misturar com nada:
  `MultiScala.Planner.exe --banco C:\Temp\teste.db --demo`
  Isso cria um banco de teste com três setores de exemplo (Açougue, Frios e Padaria) e os feriados de Natal e Ano-Novo como "sem expediente".
- Sem `--banco`, o app usa o banco novo em `%LOCALAPPDATA%\MultiScala\v2\multiscala-v2.db` (começa vazio). O banco antigo **não** é lido nem alterado.
- Autoteste do pacote (gera janeiro/2027 com dados fictícios num banco temporário e confere com o validador):
  `MultiScala.Planner.exe --autoteste C:\Temp\autoteste.txt`

## Roteiro sugerido

1. **Painel**: veja as pendências e use os atalhos.
2. **Gerar escala** → escolha dezembro/2026 → *Gerar rascunho*. A grade mostra as semanas completas; dias de outros meses aparecem em cinza.
3. **Validar**: a conferência independente deve dizer APROVADA.
4. **Edição manual (caso principal)**: clique num colaborador que trabalha num domingo → *Folgar*. O app mostra o que muda (deve ficar na mesma semana) e pede confirmação.
5. **Domingo acima do limite**: tente colocar uma 4ª pessoa num domingo do Açougue → a alteração é recusada com explicação.
6. **Simular ajuste**: setor, data e "exatamente N pessoas". Mostra as diferenças; só aplica se você confirmar.
7. **Publicar** dezembro → mude para janeiro/2027 → confirme a última semana de dezembro → *Sugerir disposição* em Turnos e grupos → *Gerar rascunho*. Os dias 27–31/12 devem ser idênticos aos publicados.
8. **Férias**: cadastre férias de alguém da equipe dominical e gere de novo — o domingo é completado por outra equipe (contorno roxo).
9. **Feriado com equipe reduzida**: em Políticas, cadastre um feriado municipal com 2 pessoas no Açougue; quem não trabalha recebe "FF" (folga do feriado, descanso a mais).
10. **Configuração impossível**: ponha 7 pessoas por domingo num setor de 6 → o app avisa antes de gerar, dizendo o que mudar.
11. **PDF**: um setor por página, só o mês escolhido.

## O que observar e relatar

- Mensagens que não estejam claras ou usem termos técnicos.
- Qualquer escala que você precise corrigir à mão para respeitar as próprias regras (é o critério de sucesso).
- Tempo de geração no seu computador (meta proposta: até 10 s por setor).

## Limites conhecidos desta prévia

- Ainda sem login/usuário Master, atualizador e backup pela interface (vêm da integração com o app antigo).
- Importador da tabela real dez/jan aguardando o formato do arquivo.
- O MultiScala garante o cumprimento das regras configuradas; não certifica conformidade trabalhista.
