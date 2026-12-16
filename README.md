<p align="center">
  <img src="https://raw.githubusercontent.com/SrLuther/MultiScala/reconstrucao-motor/src/MultiScala.Desktop/Assets/multiscala-logo.png" alt="MultiScala" width="220">
</p>

# MultiScala

Gerador de escalas de folga para Windows. Monta a escala do mês por setor, confere cada escala com um validador independente antes de publicar e exporta o calendário em PDF. Funciona 100% local, sem internet.

**Versão atual: 1.1.0** (dezembro de 2026) · [Histórico de mudanças](https://github.com/SrLuther/MultiScala/blob/reconstrucao-motor/CHANGELOG.md)

## Download

**[⬇ MultiScala-Planner-1.1.0-win-x64.zip](https://github.com/SrLuther/MultiScala/releases/download/v1.1.0/MultiScala-Planner-1.1.0-win-x64.zip)** (≈ 68 MB) · [página do release](https://github.com/SrLuther/MultiScala/releases/tag/v1.1.0)

SHA-256: `DF58CA33349196C4792AEB8C23557B656FE5CD5008AA8E99402A8DFC97F46733`

### Como instalar

1. Baixe o ZIP e extraia em qualquer pasta.
2. Execute `MultiScala.Planner.exe`.

Não há instalador e nada mais para baixar: o executável já traz o .NET, o SQLite, o OR-Tools e as DLLs do Visual C++. Funciona em máquinas **sem acesso à internet**. Requer Windows 10 ou 11 de 64 bits.

O banco de dados fica em `%LOCALAPPDATA%\MultiScala\v2\`, fora da pasta do programa. Ao trocar de versão, basta substituir o executável: os dados continuam lá. Quando uma versão nova muda a estrutura do banco (como a 1.1.0), ele é atualizado sozinho ao abrir, com cópia de segurança antes.

## O que o programa faz

- **Ajuste inicial:** antes da primeira escala, você informa dia a dia como terminou o mês anterior (trabalho, folga, retroativa, férias, licença...). A nova escala começa coerente com a realidade.
- **Escala 5×2 em dias inteiros:** cada pessoa tem duas folgas por semana, uma delas a folga retroativa do domingo trabalhado.
- **Domingos por equipes:** as equipes de domingo se revezam. O rodízio continua de um mês para o outro, e os domingos fechados não contam.
- **Turnos e grupos:** cobertura mínima por turno, e grupos que alternam de turno a cada mês.
- **Feriados e dias especiais:** feriados nacionais já vêm cadastrados. Dá para incluir feriados estaduais e municipais, dias sem expediente e dias de expediente reduzido.
- **Ausências:** férias, licenças e afastamentos.
- **Regras entre pessoas:** por exemplo, duas pessoas que não podem folgar no mesmo dia.
- **Políticas da empresa:**
  - limite de dias seguidos de trabalho, com um valor preferido e um limite rígido;
  - limite de domingos seguidos;
  - feriado como descanso extra;
  - equilíbrio de folgas entre os turnos.
- **Ajustes pontuais:** é só clicar numa célula. O motor recalcula apenas o necessário, sem refazer o mês inteiro. Também é possível simular cenários sem mexer no rascunho.
- **Validação independente:** uma escala com violação de regra obrigatória nunca é publicada. Quando não existe solução, o programa explica qual regra impede a escala.
- **Grade visual e PDF:**
  - um calendário por setor;
  - legenda em cores: verde = trabalho, vermelho-escuro = folga, vermelho-claro = folga retroativa, domingos em laranja;
  - PDF com mês, ano, setor e as logos do MultiScala e da empresa.
- **Ajuda dentro do programa:** áreas "Como funciona" com exemplos práticos nas telas de Políticas e de Turnos e grupos.

> O MultiScala garante o cumprimento das regras configuradas. Ele não conhece a legislação, as CCT/ACT nem as normas municipais, e não certifica conformidade trabalhista. Cabe à empresa configurar as políticas conforme as normas aplicáveis.

## Para desenvolvedores

Requer o .NET 10 SDK.

```powershell
dotnet build MultiScala.sln --configuration Release
dotnet test tests/MultiScala.Engine.Tests
dotnet test tests/MultiScala.Validation.Tests
dotnet test tests/MultiScala.Data.Tests
dotnet test tests/MultiScala.Integration.Tests
```

Para gerar o pacote portátil é preciso também o Visual Studio ou o Build Tools com C++, de onde vêm as DLLs do Visual C++:

```powershell
powershell -ExecutionPolicy Bypass -File tools\empacotar-planner.ps1
```

Saída: `artifacts\MultiScala-Planner-<versão>-win-x64.zip` mais o `.sha256`. O script também roda o autoteste do executável publicado. Detalhes em [docs/BUILD.md](https://github.com/SrLuther/MultiScala/blob/reconstrucao-motor/docs/BUILD.md).

| Projeto | Função |
|---|---|
| `src/MultiScala.Scheduling.Contracts` | Contratos e catálogo de regras compartilhados |
| `src/MultiScala.Engine` | Motor de escalas (Google OR-Tools CP-SAT) |
| `src/MultiScala.Validation` | Validador independente: não lê o código do motor |
| `src/MultiScala.Data` | Banco SQLite e auditoria |
| `src/MultiScala.Planner` | Aplicativo Windows (WinForms) |

As regras formais seguidas pelo motor e pelo validador estão em [docs/motor/REGRAS_FORMAIS.md](https://github.com/SrLuther/MultiScala/blob/reconstrucao-motor/docs/motor/REGRAS_FORMAIS.md).

### Estado dos testes (1.1.0)

- Build Release sem avisos.
- Motor 30/30, validador 96/96, dados 24/24 e integração 3/3.
- Autoteste do executável publicado aprovado em cada versão.
- **Pendente:** teste numa máquina Windows limpa, sem internet e sem Visual C++ instalado.

### Código antigo

`src/MultiScala.Desktop`, `MultiScala.Api`, `MultiScala.Infrastructure` e `MultiScala.UpdateHelper` são da versão anterior: aplicativo com servidor local, consulta pública e atualizador. Eles continuam no repositório, mas não fazem parte da 1.x e não estão integrados ao novo motor. Dois dos seus smoke tests (`Api` e `RetroactiveRest`) já falhavam antes da reconstrução. A documentação antiga em `docs/` descreve esse aplicativo.

## Próximos passos

- Importar escalas já existentes de planilha.
- Integrar o novo motor ao aplicativo completo: login, backup pela interface e atualização.
- Testar o pacote numa máquina limpa e offline.

---

Desenvolvido por **Luciano Santos Costa**.
