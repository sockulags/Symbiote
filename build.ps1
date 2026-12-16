$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet build Symbiote.slnx -c Release -warnaserror
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet run --project tests -c Release --no-build
if ($LASTEXITCODE) { throw 'Test failure' }
dotnet publish src/Symbiote -r win-x64 -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o out/portable
if ($LASTEXITCODE) { throw 'Publish failed' }
(Get-Content README.md -Raw -Encoding UTF8).Replace('docs/preview.png', 'demo.png').Replace('docs/studio.png','studio.png').Replace('docs/pet.png','pet.png').Replace('docs/evolution.png','evolution.png').Replace('docs/ghost.png','ghost.png') | Set-Content out/portable/README.md -Encoding UTF8
$app = Join-Path $PWD 'out/portable/Symbiote.exe'
$check = Start-Process $app -ArgumentList '--smoke' -PassThru
if (-not $check.WaitForExit(100000)) { $check.Kill(); throw 'UI timeout' }
Get-Content smoke.log
if ($check.ExitCode) { throw 'Windows UI check failed' }
Copy-Item demo.png out/portable
Copy-Item tables.png out/portable
Copy-Item welcome.png,library.png,compact.png,studio.png,pet.png,evolution.png,council.png,ghost.png out/portable
'{"jsonrpc":"2.0","id":9,"method":"tools/list"}' | Set-Content out/request -Encoding ascii
$check = Start-Process $app -ArgumentList '--mcp' -RedirectStandardInput out/request -RedirectStandardOutput out/reply -PassThru
if (-not $check.WaitForExit(20000)) { $check.Kill(); throw 'MCP timeout' }
$reply = Get-Content out/reply -Raw | ConvertFrom-Json
if ($check.ExitCode -or $reply.result.tools.Count -ne 5) { throw 'MCP handshake failed' }
Get-FileHash $app
dotnet list src/Symbiote package --include-transitive --format json --no-restore | Set-Content out/portable/packages.json -Encoding UTF8
if ($LASTEXITCODE) { throw 'Dependency manifest failed' }
"$((Get-FileHash $app -Algorithm SHA256).Hash)  Symbiote.exe" | Set-Content out/portable/SHA256SUMS.txt -Encoding ascii
