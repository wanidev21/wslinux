# WSL Manager를 게시하고 바탕화면 바로가기를 만든다. 다시 실행하면 업데이트된다.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$target = Join-Path $env:LOCALAPPDATA 'Programs\WslManager'
$exe = Join-Path $target 'WslManager.App.exe'

if (Get-Process WslManager.App -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) {
    throw 'WSL Manager가 실행 중입니다. 닫고 다시 실행하세요.'
}

dotnet publish (Join-Path $root 'src\WslManager.App') -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=none -o $target --nologo
if ($LASTEXITCODE -ne 0) { throw "게시 실패 (종료 코드 $LASTEXITCODE)" }
if (-not (Test-Path $exe)) { throw "exe가 만들어지지 않았습니다: $exe" }

$link = Join-Path ([Environment]::GetFolderPath('Desktop')) 'WSL Manager.lnk'
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.Description = 'WSL 배포판 관리'
$shortcut.Save()

Write-Host "설치 완료: $exe"
Write-Host "바로가기: $link"