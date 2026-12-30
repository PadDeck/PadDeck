# Builds paddeck-voice.exe on Windows: build.ps1 <x64|arm64>  ->  .build\paddeck-voice-<arch>.exe
# TinyASR (GPL-3.0) is taken at exactly the commit named in build.sh, without its models.
param([ValidateSet('x64', 'arm64')][string]$Arch = 'x64')
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
function Run($exe) { & $exe @args; if ($LASTEXITCODE) { throw "$exe failed" } }
$rev = [regex]::Match((Get-Content voice\build.sh -Raw), 'REV=([0-9a-f]{40})').Groups[1].Value
$d = '.build\tinyasr'
if (-not (Test-Path "$d\Cargo.toml")) {
  New-Item -Force -ItemType Directory $d | Out-Null
  Run git init -q $d; Run git -C $d remote add origin https://github.com/dkaraush/tinyasr
  Run git -C $d sparse-checkout set --no-cone /src /include /Cargo.toml /LICENSE /README.md
  Run git -C $d fetch -q --depth 1 --filter=blob:none origin $rev; Run git -C $d checkout -q FETCH_HEAD
}
$target = if ($Arch -eq 'x64') { 'x86_64-pc-windows-msvc' } else { 'aarch64-pc-windows-msvc' }
Run rustup -q target add $target
$env:RUSTFLAGS = '-C target-feature=+crt-static' # no Visual C++ runtime needed on the user's computer
Push-Location $d; try { Run cargo build -q --release --features c-api --target $target } finally { Pop-Location }
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -property installationPath
$vars = if ($Arch -eq 'x64') { 'vcvars64.bat' } else { 'vcvarsamd64_arm64.bat' }
$libs = 'kernel32.lib ntdll.lib userenv.lib ws2_32.lib dbghelp.lib bcrypt.lib advapi32.lib synchronization.lib'
@"
@call "$vs\VC\Auxiliary\Build\$vars" >nul || exit /b 1
cl /nologo /O2 /MT /W3 /D_CRT_SECURE_NO_WARNINGS /I$d\include voice\main.c /Fo.build\main-$Arch.obj /Fe.build\paddeck-voice-$Arch.exe /link /DYNAMICBASE /NXCOMPAT $d\target\$target\release\tinyasr.lib $libs
"@ | Set-Content .build\cl.cmd -Encoding ascii
Run cmd /c .build\cl.cmd
Get-Item ".build\paddeck-voice-$Arch.exe" | Format-Table Name, Length
