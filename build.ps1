$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet build Symbiote.slnx -c Release -warnaserror
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet run --project tests -c Release --no-build
if ($LASTEXITCODE) { throw 'Test failure' }
dotnet publish src/Symbiote -r win-x64 -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o out/portable
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item README.md out/portable
$app = Join-Path $PWD 'out/portable/Symbiote.exe'
$check = Start-Process $app -ArgumentList '--smoke' -PassThru
if (-not $check.WaitForExit(60000)) { $check.Kill(); throw 'UI timeout' }
Get-Content smoke.log
Copy-Item demo.png out/portable
if ($check.ExitCode) { throw 'Windows UI check failed' }
'{"jsonrpc":"2.0","id":9,"method":"tools/list"}' | Set-Content out/request -Encoding ascii
$check = Start-Process $app -ArgumentList '--mcp' -RedirectStandardInput out/request -RedirectStandardOutput out/reply -PassThru
if (-not $check.WaitForExit(20000)) { $check.Kill(); throw 'MCP timeout' }
$reply = Get-Content out/reply -Raw | ConvertFrom-Json
if ($check.ExitCode -or $reply.result.tools.Count -ne 5) { throw 'MCP handshake failed' }
Get-FileHash $app
