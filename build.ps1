$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Se necesita el compilador de .NET Framework 4.x.' }
New-Item -ItemType Directory -Force -Path 'bin' | Out-Null
$files=@(Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.cs' | ForEach-Object FullName)
$files+=Join-Path $PSScriptRoot 'Properties\AssemblyInfo.cs'
& $compiler /nologo /target:winexe /unsafe /langversion:5 /optimize+ /out:bin\ControlDesk.exe /win32icon:app.ico /resource:BleProbe.ps1,ControlDesk.BleProbe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll $files
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar.' }
Write-Host 'Compilado: bin\ControlDesk.exe'
