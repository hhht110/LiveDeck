$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path $root 'dist'
$nativeDir = Join-Path $root 'native'
$objDir = Join-Path $root 'build-obj'
$appProj = Join-Path $root 'app\LiveDeck.csproj'
$releaseDir = Join-Path $root 'release'

$vcvars = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat'
$msbuild = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe'

$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path $vswhere) {
    $vsInstall = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath 2>$null
    if ($vsInstall) {
        $candVc = Join-Path $vsInstall 'VC\Auxiliary\Build\vcvars64.bat'
        $candMs = Join-Path $vsInstall 'MSBuild\Current\Bin\MSBuild.exe'
        if (Test-Path $candVc) { $vcvars = $candVc }
        if (Test-Path $candMs) { $msbuild = $candMs }
    }
}
if (-not (Test-Path $vcvars)) { throw "未找到 Visual Studio vcvars64.bat，请确认已安装 VS 2022 或 Build Tools 2022（勾选「使用 C++ 的桌面开发」）。" }
if (-not (Test-Path $msbuild)) { throw "未找到 MSBuild.exe，请确认已安装 Visual Studio 2022 或 Build Tools 2022。" }

$signtool = $null
$kitsBin = 'C:\Program Files (x86)\Windows Kits\10\bin'
if (Test-Path $kitsBin) {
    $signtool = Get-ChildItem $kitsBin -Recurse -Filter 'signtool.exe' -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}

if (-not (Test-Path $dist)) { New-Item -ItemType Directory -Path $dist | Out-Null }
if (-not (Test-Path $objDir)) { New-Item -ItemType Directory -Path $objDir | Out-Null }
if (-not (Test-Path $releaseDir)) { New-Item -ItemType Directory -Path $releaseDir | Out-Null }

# Ensure local code-signing certificate for 外界文化传媒制作
function Get-OrCreateSigningCert {
    $cn = '外界文化传媒制作'
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.Subject -like "*CN=$cn*" -and $_.NotAfter -gt (Get-Date).AddMonths(1) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if (-not $cert) {
        Write-Host "Creating self-signed code-signing certificate: CN=$cn" -ForegroundColor Yellow
        $cert = New-SelfSignedCertificate `
            -Type CodeSigningCert `
            -Subject "CN=$cn, O=外界文化传媒" `
            -KeyAlgorithm RSA `
            -KeyLength 2048 `
            -HashAlgorithm SHA256 `
            -NotAfter (Get-Date).AddYears(10) `
            -CertStoreLocation 'Cert:\CurrentUser\My'
    }

    # Trust certificate in CurrentUser\Root so Windows shows a valid signature on this PC
    $inRoot = Get-ChildItem Cert:\CurrentUser\Root | Where-Object { $_.Thumbprint -eq $cert.Thumbprint } | Select-Object -First 1
    if (-not $inRoot) {
        $cerPath = Join-Path $objDir 'waijie_media_codesign.cer'
        Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
        Import-Certificate -FilePath $cerPath -CertStoreLocation 'Cert:\CurrentUser\Root' | Out-Null
    }
    return $cert
}

function Invoke-SignFile($filePath, $cert, $desc) {
    if ($signtool -and (Test-Path $signtool) -and $cert) {
        & $signtool sign /sha1 $cert.Thumbprint /fd SHA256 /d $desc $filePath | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "signtool failed for $filePath ($LASTEXITCODE)"
        }
    } elseif (-not $signtool) {
        Write-Host "Skip signing (signtool.exe not found): $filePath" -ForegroundColor DarkYellow
    }
}

$signCert = if ($signtool) { Get-OrCreateSigningCert } else { $null }

Write-Host "=== [1/4] Compiling AudioEngine.dll (x64 + Media Foundation + 20-Band EQ) ===" -ForegroundColor Cyan
$cmdDll = "`"$vcvars`" >nul && cl.exe /nologo /O2 /EHsc /MT /utf-8 /LD /std:c++17 /DUNICODE /D_UNICODE /Fo:`"$objDir\\`" /Fe:`"$dist\AudioEngine.dll`" `"$nativeDir\AudioEngine.cpp`" ole32.lib avrt.lib mmdevapi.lib user32.lib psapi.lib advapi32.lib mfplat.lib mfreadwrite.lib mfuuid.lib /link /IMPLIB:`"$objDir\AudioEngine.lib`""
cmd.exe /c $cmdDll
if ($LASTEXITCODE -ne 0) { throw "AudioEngine.dll build failed ($LASTEXITCODE)" }
Invoke-SignFile (Join-Path $dist 'AudioEngine.dll') $signCert 'LiveDeck AudioEngine (外界文化传媒制作)'

Write-Host "=== [2/4] Compiling test_deck.exe (x64) ===" -ForegroundColor Cyan
$cmdTest = "`"$vcvars`" >nul && cl.exe /nologo /O2 /EHsc /MT /utf-8 /std:c++17 /DUNICODE /D_UNICODE /Fo:`"$objDir\\`" /Fe:`"$dist\test_deck.exe`" `"$nativeDir\test_deck.cpp`" `"$objDir\AudioEngine.lib`" ole32.lib"
cmd.exe /c $cmdTest
if ($LASTEXITCODE -ne 0) { throw "test_deck.exe build failed ($LASTEXITCODE)" }

Write-Host "=== [3/4] Compiling LiveDeck.exe (WPF x64 Release, single-file embedded engine) ===" -ForegroundColor Cyan
& $msbuild $appProj /t:Rebuild /p:Configuration=Release /p:Platform=x64 /verbosity:minimal
if ($LASTEXITCODE -ne 0) { throw "LiveDeck.exe build failed ($LASTEXITCODE)" }
Invoke-SignFile (Join-Path $dist 'LiveDeck.exe') $signCert 'LiveDeck 主播快捷调音台 (外界文化传媒制作)'

Write-Host "=== [4/4] Preparing signed standalone single-file release ===" -ForegroundColor Cyan
Get-ChildItem $releaseDir -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $dist 'LiveDeck.exe') (Join-Path $releaseDir 'LiveDeck.exe') -Force

Write-Host "=== Build Complete ===" -ForegroundColor Green
Get-ChildItem $releaseDir | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
Get-AuthenticodeSignature (Join-Path $releaseDir 'LiveDeck.exe') | Select-Object Status, @{N='Subject';E={$_.SignerCertificate.Subject}} | Format-List
