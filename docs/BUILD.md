# Build e empacotamento

## Versão e build de desenvolvimento

Requer o SDK .NET 10. Na raiz do repositório:

```powershell
dotnet restore MultiScala.sln
dotnet build MultiScala.sln --configuration Release --no-restore
```

[`Directory.Build.props`](../Directory.Build.props) é a fonte única da versão ainda não lançada (`MultiScalaVersion`). Versões locais nos projetos não são permitidas; o workflow de rascunho de release compara a tag solicitada com essa propriedade. Build com sucesso não equivale a teste de runtime, LAN ou distribuição.

## Pacote Windows x64

O usuário executa `MultiScala.exe`; ele inicia `MultiScala.Server.exe`. Publique API primeiro e Desktop depois na mesma pasta para preservar `wwwroot/` e `e_sqlite3.dll`. Use um nome de pasta/ZIP exclusivo por build: não publique sobre diretórios de avaliação anteriores e não substitua o legado browser-only `artifacts/win-x64/` nem `artifacts/MultiScala-win-x64.zip`.

Exemplo com sufixo exclusivo:

```powershell
$out = 'artifacts/win-x64-desktop-v0.3.0-evaluation-AAAAMMDD-rN'
$zip = 'artifacts/MultiScala-win-x64-desktop-evaluation-0.3.0-AAAAMMDD-rN.zip'
dotnet publish src/MultiScala.Api/MultiScala.Api.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:UseAppHost=true --output $out
dotnet publish src/MultiScala.Desktop/MultiScala.Desktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:UseAppHost=true --output $out
dotnet publish src/MultiScala.UpdateHelper/MultiScala.UpdateHelper.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:UseAppHost=true -p:IncludeNativeLibrariesForSelfExtract=true --output $out
Compress-Archive -Path "$out/*" -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash
"$hash  $(Split-Path -Leaf $zip)" | Set-Content -Encoding ascii "$zip.sha256"
```

Verifique o caminho exclusivo antes de executar: se pasta ou ZIP já existirem, escolha outro sufixo em vez de sobrescrever. O ZIP contém `MultiScala.exe`, `MultiScala.Server.exe`, helper autocontido, assets do servidor e biblioteca nativa SQLite. Extraia tudo e mantenha os arquivos juntos. O ciclo de runtime, portabilidade em máquina limpa e disponibilidade em LAN precisam de validação separada. Empacotar não altera o Firewall.

## Testes direcionados

```powershell
dotnet run --project tests/MultiScala.Api.SmokeTests/MultiScala.Api.SmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.Infrastructure.BackupSmokeTests/MultiScala.Infrastructure.BackupSmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.Infrastructure.SmokeTests/MultiScala.Infrastructure.SmokeTests.csproj --configuration Release
dotnet run --project tests/MultiScala.RetroactiveRest.SmokeTests/MultiScala.RetroactiveRest.SmokeTests.csproj --configuration Release
```

Os harnesses cobrem API/autorização, SQLite backup/verify/restore, PDF, manifesto assinado em fixture, staging, QR offline e confirmação/escopo de Firewall por runner falso. Não provam mudança real do Firewall, update real, qualidade visual abrangente de PDF, acesso em segundo dispositivo, ciclo do desktop, nem instalação em Windows limpo. Consulte [TESTING.md](./TESTING.md).

## Pacote portátil do MultiScala Planner (novo motor, prévia)

```powershell
powershell -ExecutionPolicy Bypass -File tools\empacotar-planner.ps1
```

Gera `artifacts\MultiScala-Planner-<versão>-win-x64.zip` (com `.sha256`). O executável é único e autocontido:
leva o .NET, a interface, o SQLite, o OR-Tools e as DLLs do Visual C++ exigidas pelo OR-Tools, extraídas em
`%TEMP%\.net\MultiScala.Planner\` na primeira execução. Não precisa de internet nem de instalação; requer
Windows 10 ou 11 de 64 bits. Para montar o pacote é preciso o Visual Studio (ou Build Tools) com C++ instalado,
de onde vêm as DLLs do Visual C++.
