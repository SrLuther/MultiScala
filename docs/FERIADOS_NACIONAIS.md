# Catálogo legal de feriados nacionais

O catálogo local de referência está implementado em `src/MultiScala.Api/NationalHolidayCatalog.cs`. Ele calcula, sem chamada externa nem escrita no banco, os nove feriados nacionais de data fixa declarados pelas leis federais atualmente referenciadas:

- 1º de janeiro — Confraternização Universal
- 21 de abril — Tiradentes
- 1º de maio — Dia Mundial do Trabalho
- 7 de setembro — Independência do Brasil
- 12 de outubro — Nossa Senhora Aparecida
- 2 de novembro — Finados
- 15 de novembro — Proclamação da República
- 20 de novembro — Dia Nacional de Zumbi e da Consciência Negra
- 25 de dezembro — Natal

As datas de 1º de janeiro, 21 de abril, 1º de maio, 7 de setembro, 2 de novembro, 15 de novembro e 25 de dezembro constam no art. 1º da [Lei nº 662/1949, com redação da Lei nº 10.607/2002](https://www.planalto.gov.br/ccivil_03/leis/l0662.htm). O dia 12 de outubro foi declarado feriado nacional pela [Lei nº 6.802/1980](https://www.planalto.gov.br/ccivil_03/leis/l6802.htm), e o dia 20 de novembro pela [Lei nº 14.759/2023](https://www.planalto.gov.br/ccivil_03/_ato2023-2026/2023/lei/l14759.htm).

O catálogo não infere Carnaval, Corpus Christi ou Sexta-Feira da Paixão como feriados nacionais: a [Lei nº 9.093/1995](https://www.planalto.gov.br/ccivil_03/leis/l9093.htm) trata feriados religiosos locais como dependentes de declaração em lei municipal e distingue os feriados civis/federais. Pontos facultativos não são adicionados ao catálogo nacional.

## Importação local no MultiScala

Na aba **Feriados**, o administrador seleciona um ano e confirma **Importar feriados nacionais**. A ação funciona localmente/offline e copia ao banco somente datas em que ainda não exista qualquer registro de feriado. Registros existentes na mesma data são preservados integralmente; o resultado informa quantos foram adicionados e ignorados. A importação é autenticada e idempotente.

Os itens recém-importados começam com `Trabalho permitido = não`, mas permanecem editáveis na tabela. Essa é somente uma configuração inicial: o administrador deve ajustar o funcionamento conforme a empresa. A presença de um feriado nacional, por si só, não determina se uma empresa específica pode ou deve operar; atividade, legislação aplicável, acordos e demais regras precisam ser configurados/revisados separadamente.
