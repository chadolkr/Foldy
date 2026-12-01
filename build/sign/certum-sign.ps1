<#
  Certum 오픈소스 코드 서명 인증서(SimplySign 클라우드)로 Authenticode 서명한다 (docs/code-signing.md).
  SimplySign Desktop에 로그인돼 있어야 한다: CI는 release.yml의 "Certum SimplySign login" 단계, 노트북은 트레이 아이콘에서 로그인.
  - 이미 유효한 서명이 있는 파일은 건너뛴다 (.NET 런타임처럼 Microsoft가 서명한 파일).
  - SHA-256, Certum 타임스탬프(RFC 3161). 서명 뒤 하나씩 검사해 하나라도 유효하지 않으면 실패한다.

  예) ./build/sign/certum-sign.ps1 -Thumbprint <인증서 SHA1 지문> -Path dist\Foldy-Setup\payload\Foldy.exe
#>
param(
    [Parameter(Mandatory)] [string] $Thumbprint,
    [Parameter(Mandatory)] [string[]] $Path,
    [string] $TimestampUrl = 'http://time.certum.pl'
)
$ErrorActionPreference = 'Stop'
$Thumbprint = ($Thumbprint -replace '[^0-9A-Fa-f]', '').ToUpperInvariant()
if ($Thumbprint.Length -ne 40) { throw '인증서 지문(SHA1, 16진수 40자)이 올바르지 않습니다' }

$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [version]($_.Directory.Parent.Name) } -Descending | Select-Object -First 1
if (-not $signtool) { throw 'signtool.exe를 찾지 못했습니다 (Windows SDK 필요)' }

$todo = @($Path | Where-Object { (Get-AuthenticodeSignature $_).Status -ne 'Valid' })
Write-Host "서명할 파일 $($todo.Count)개 (이미 서명됨 $($Path.Count - $todo.Count)개 건너뜀)"
if ($todo.Count -eq 0) { return }

# 한 번에 여러 파일: 클라우드 키를 한 세션으로 쓴다. 타임스탬프 서버가 잠깐 실패하면 다시 시도한다.
for ($try = 1; $try -le 3; $try++) {
    & $signtool.FullName sign /sha1 $Thumbprint /fd sha256 /tr $TimestampUrl /td sha256 /d Foldy /du 'https://github.com/chadolkr/Foldy' $todo
    if ($LASTEXITCODE -eq 0) { break }
    if ($try -eq 3) { throw "signtool 실패 (종료 코드 $LASTEXITCODE)" }
    Write-Warning "signtool 실패, 20초 뒤 다시 시도 ($try/3)"
    Start-Sleep -Seconds 20
    $todo = @($todo | Where-Object { (Get-AuthenticodeSignature $_).Status -ne 'Valid' })
}

foreach ($f in $todo) {
    $sig = Get-AuthenticodeSignature $f
    if ($sig.Status -ne 'Valid') { throw "$f 서명 상태: $($sig.Status)" }
    if ($sig.SignerCertificate.Thumbprint -ne $Thumbprint) { throw "$f 가 다른 인증서로 서명됨: $($sig.SignerCertificate.Subject)" }
}
Write-Host "서명 완료: $($todo.Count)개 ($($sig.SignerCertificate.Subject))"
