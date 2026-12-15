#requires -Version 5.0
[CmdletBinding()]
param([switch]$Graficos)
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT' -or $PSVersionTable.PSEdition -eq 'Core') { throw 'Use Windows PowerShell 5.1 em uma nova sessao.' }
if ('V4IntegrationTests' -as [type]) { throw 'Abra uma nova sessao do PowerShell para recompilar os testes.' }
$root = Split-Path -Parent $PSScriptRoot
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$tests = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'V4*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
Add-Type -Path ($sources + $tests) -ReferencedAssemblies @('System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll') -ErrorAction Stop
if ([V4ServiceTests]::Main() -ne 0) { throw 'Falha nos servicos e audio.' }
if ([V4IntegrationTests]::Main() -ne 0) { throw 'Falha nos testes de campanha.' }
if ([V4QuestTests]::Main() -ne 0) { throw 'Falha no fluxo de quests dos nove capitulos.' }
if ([V4CombatTests]::Main() -ne 0) { throw 'Falha nos padroes e guardas dos chefes.' }
if ($Graficos) {
    if ([System.Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') { throw 'Execute os testes graficos com powershell.exe -STA.' }
    $renders = Join-Path $root 'test-output'
    [System.IO.Directory]::CreateDirectory($renders) | Out-Null
    if ([V4RenderSmoke]::Main([string[]]@($renders)) -ne 0) { throw 'Falha de renderizacao.' }
    if ([V4HostSmoke]::Main([string[]]@((Join-Path $renders 'host.png'))) -ne 0) { throw 'Falha na janela.' }
}
Write-Output 'Testes solicitados aprovados.'
