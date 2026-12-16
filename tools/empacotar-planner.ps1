<#
.SYNOPSIS
  Gera o pacote portátil do MultiScala Planner (Windows x64) para uso em máquinas SEM internet.

.DESCRIPTION
  1. Publica o executável único, autocontido (inclui o .NET; não precisa instalar nada).
  2. Embute no executável as DLLs do Visual C++ (msvcp140, vcruntime140, vcruntime140_1), exigidas pela
     biblioteca nativa do OR-Tools (motor de cálculo). Elas vêm da pasta oficial de arquivos redistribuíveis
     do Visual Studio instalado (implantação "app-local" permitida pela Microsoft) e são extraídas na mesma
     pasta do OR-Tools. Sem elas, numa máquina sem o "Visual C++ Redistributable", o motor não carrega.
  3. Roda o autoteste do executável publicado.
  4. Monta o ZIP com o guia de avaliação e grava o SHA-256 ao lado.

  Não publica release, não envia nada para a internet.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\empacotar-planner.ps1
#>
param(
    [string]$Saida = "artifacts\planner-preview"
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
Set-Location $raiz

[xml]$props = Get-Content (Join-Path $raiz 'Directory.Build.props') -Encoding UTF8
$pg = $props.Project.PropertyGroup | Where-Object { $_.MultiScalaVersion } | Select-Object -First 1
$versao = if ([string]::IsNullOrWhiteSpace($pg.MultiScalaVersionSuffix)) { "$($pg.MultiScalaVersion)" } else { "$($pg.MultiScalaVersion)-$($pg.MultiScalaVersionSuffix)" }
Write-Host "MultiScala Planner $versao"

# 1. DLLs do Visual C++ (app-local), da instalação do Visual Studio.
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw "vswhere.exe não encontrado: instale o Visual Studio (ou Build Tools) com C++ para obter as DLLs do Visual C++." }
$vs = & $vswhere -latest -products * -property installationPath
$crt = Get-ChildItem (Join-Path $vs 'VC\Redist\MSVC') -Directory | Sort-Object Name -Descending |
    ForEach-Object { Get-ChildItem (Join-Path $_.FullName 'x64') -Directory -Filter 'Microsoft.VC*.CRT' -ErrorAction SilentlyContinue } |
    Select-Object -First 1
if (-not $crt) { throw "Pasta Microsoft.VC*.CRT (x64) não encontrada em $vs." }
Write-Host "DLLs do Visual C++: $($crt.FullName)"

# 2. Publicação autocontida em arquivo único, com o .NET e TODAS as bibliotecas nativas
#    (OR-Tools, SQLite e as DLLs do Visual C++) dentro do executável.
if (Test-Path $Saida) { Remove-Item $Saida -Recurse -Force }
dotnet publish src/MultiScala.Planner -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true "-p:VcCrtDir=$($crt.FullName)" `
    -o $Saida -v q -nologo
if ($LASTEXITCODE -ne 0) { throw "Falha na publicação." }
Get-ChildItem $Saida -Filter *.pdb | Remove-Item -Force
$soltos = Get-ChildItem $Saida -File | Where-Object { $_.Name -ne 'MultiScala.Planner.exe' }
if ($soltos) { throw "Arquivos fora do executável único: $($soltos.Name -join ', ')" }

# 3. Autoteste do executável publicado.
$relatorio = Join-Path $env:TEMP "multiscala-autoteste-$versao.txt"
& (Join-Path $Saida 'MultiScala.Planner.exe') --autoteste $relatorio | Out-Null
$texto = Get-Content $relatorio -Encoding UTF8
$texto | Write-Host
if (-not ($texto -match 'RESULTADO: OK')) { throw "Autoteste falhou." }

# 4. ZIP + SHA-256.
Copy-Item 'docs\motor\AVALIACAO.md' (Join-Path $Saida 'LEIA-ME-AVALIACAO.md') -Force
$zip = "artifacts\MultiScala-Planner-$versao-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $Saida '*') -DestinationPath $zip
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
"$hash  $(Split-Path $zip -Leaf)" | Out-File -Encoding ascii "$zip.sha256"
Write-Host "Pacote: $zip"
Write-Host "SHA-256: $hash"
