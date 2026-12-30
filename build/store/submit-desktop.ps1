<#
  Microsoft Store의 "Foldy Desktop"(MSI 또는 EXE 앱, Store ID XP8M2DSPH17Z14)에 새 버전을 낸다 (.github/workflows/store.yml이 부른다).
  이 제품은 패키지를 올리지 않고, 사이트에 올려 둔 서명된 MSI 주소를 Store에 알려 준다 (docs/store.md "Foldy Desktop").
    https://chadolkr.github.io/Foldy/download/v<버전>/Foldy-<버전>-x64.msi  (pages.yml이 최근 릴리스와 Store에 낸 버전을 올린다: site-msi-tags.sh)
  Microsoft Store submission API for MSI or EXE app: https://learn.microsoft.com/windows/apps/publish/store-submission-api

  -Mode status  : 아무것도 바꾸지 않고 Store에 올린 MSI 주소(버전)와 진행 중인 제출만 찍는다.
  -Mode submit  : -Version의 MSI 주소로 바꾸고 인증에 낸다.
  -Mode catch-up: Store의 MSI 버전이 -Version보다 낮을 때만 submit처럼 낸다 (store.yml이 정해진 시각마다 부른다).
  -LastSubmissionId: 지난번에 낸 제출 번호 (store.yml이 지난 실행 기록에서 찾아 넘긴다). 있으면 그 제출이 공개됐는지·실패했는지 찍고,
                  catch-up은 Store 초안이 최신이어도 그 제출이 실패했으면 오류로 끝난다 (2026-12-20: 초안 주소만 보고 "이미 최신"이라 하던 것).
  -CheckOnly    : 네트워크 없이 "새로운 기능" 글(docs/store-listing/*.md 셋째 칸)만 확인한다 (CI).
  진행 중인 제출이 있으면 아무것도 바꾸지 않고 끝난다. 건드리면 인증이 처음부터 다시 시작한다 (2026-11-29 MSIX 판에서 겪음).

  인증 값은 환경 변수로만 받는다: STORE_TENANT_ID, STORE_SELLER_ID, STORE_CLIENT_ID, STORE_CLIENT_SECRET.
#>
param(
    [ValidateSet('status', 'submit', 'catch-up')] [string] $Mode = 'status',
    [string] $Version,
    [string] $ProductId = '37758fb8-570f-4c1f-921c-b16fa570ef12',   # Partner Center ID (Store ID XP8M2DSPH17Z14)
    [string] $LastSubmissionId,
    [string] $ListingDir = (Join-Path $PSScriptRoot '../../docs/store-listing'),
    [switch] $CheckOnly
)
$ErrorActionPreference = 'Stop'

# Partner Center 언어 → 등록 정보 파일
$languages = [ordered]@{ 'ko-kr' = 'ko.md'; 'en-us' = 'en.md'; 'es-es' = 'es.md'; 'ja-jp' = 'ja.md'; 'zh-cn' = 'zh-cn.md' }

# 파일의 "## " 칸 순서: 1 제품 이름, 2 설명, 3 새로운 기능, ... 여기서는 3만 쓴다 (Store 제한 1,500자)
function Get-WhatsNew([string] $file) {
    $text = (Get-Content -LiteralPath $file -Raw -Encoding UTF8) -replace "`r`n", "`n"
    $sections = [regex]::Split($text, '(?m)^## ')
    if ($sections.Count -lt 4) { throw "등록 정보 파일 모양이 다름: $file" }
    $body = ($sections[3] -split "`n", 2)[1].Trim()
    if (-not $body) { throw "새로운 기능이 비어 있음: $file" }
    if ($body.Length -gt 1500) { throw "새로운 기능이 1,500자를 넘음 ($($body.Length)자): $file" }
    return $body
}
$whatsNew = [ordered]@{}
foreach ($lang in $languages.Keys) { $whatsNew[$lang] = Get-WhatsNew (Join-Path $ListingDir $languages[$lang]) }
Write-Host "새로운 기능 글 확인: $($languages.Count)개 언어"
if ($CheckOnly) { return }

if ($Mode -ne 'status' -and $Version -notmatch '^\d+\.\d+\.\d+$') { throw "-Mode $Mode 에는 -Version (1.2.3 모양)이 필요함: '$Version'" }
foreach ($n in 'STORE_TENANT_ID', 'STORE_SELLER_ID', 'STORE_CLIENT_ID', 'STORE_CLIENT_SECRET') {
    if (-not [Environment]::GetEnvironmentVariable($n)) { throw "$n 이 없음 (GitHub 환경 store의 시크릿)" }
}

$answer = Invoke-WebRequest -Method Post -Uri "https://login.microsoftonline.com/$env:STORE_TENANT_ID/oauth2/v2.0/token" -SkipHttpErrorCheck -Body @{
    grant_type = 'client_credentials'; client_id = $env:STORE_CLIENT_ID; client_secret = $env:STORE_CLIENT_SECRET; scope = 'https://api.store.microsoft.com/.default'
}
if ($answer.StatusCode -ne 200) { throw "로그인 실패: HTTP $($answer.StatusCode) $([regex]::Match([string] $answer.Content, 'AADSTS\d+').Value)" }
$token = ($answer.Content | ConvertFrom-Json).access_token
Write-Host '로그인 확인'

function Invoke-Api([string] $what, [string] $method, [string] $path, $body) {
    $call = @{
        Method = $method; Uri = "https://api.store.microsoft.com/submission/v1/product/$ProductId$path"; SkipHttpErrorCheck = $true
        Headers = @{ Authorization = "Bearer $token"; 'X-Seller-Account-Id' = $env:STORE_SELLER_ID }
    }
    if ($null -ne $body) {
        $call.Body = [Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 10 -Compress))
        $call.ContentType = 'application/json; charset=utf-8'
    }
    for ($try = 1; ; $try++) {
        $r = Invoke-WebRequest @call
        if ($r.StatusCode -eq 429 -and $try -lt 5) { Start-Sleep -Seconds ([int]("$($r.Headers['Retry-After'])" -replace '\D', '') + 5); continue }
        break
    }
    $data = try { [string] $r.Content | ConvertFrom-Json } catch { $null }
    if ($r.StatusCode -ge 300 -or -not $data -or -not $data.isSuccess) {
        $why = @($data.errors | ForEach-Object { "$($_.code) $($_.target): $($_.message)" }) -join '; '
        throw "$what 실패: HTTP $($r.StatusCode) $why (상관 ID $($r.Headers['X-Correlation-ID']))"
    }
    @($data.errors | Where-Object { $_ }) | ForEach-Object { Write-Host "::warning::$what 경고: $($_.code) $($_.target): $($_.message)" }
    return $data.responseData
}

$status = Invoke-Api '제출 상태 읽기' Get '/status'
$packages = @((Invoke-Api '패키지 읽기' Get '/packages').packages)
if ($packages.Count -ne 1) { throw "Store 패키지가 하나가 아님: $($packages.Count)개 (Partner Center에서 확인)" }
$current = $packages[0]
$currentVersion = [regex]::Match([string] $current.packageUrl, '/v(\d+\.\d+\.\d+)/').Groups[1].Value
Write-Host "Store MSI: $($current.packageUrl) (버전 $currentVersion)"
if ($status.ongoingSubmissionId) {
    Write-Host "진행 중인 제출 있음 ($($status.ongoingSubmissionId)): 건드리지 않고 끝냄"
    return
}
Write-Host '진행 중인 제출 없음'

# 지난 제출이 실제로 공개됐는지 (초안의 패키지 주소는 실패한 제출이어도 그 버전으로 남는다)
$last = $null
if ($LastSubmissionId -match '^\d+$') {
    try {
        $last = Invoke-Api '지난 제출 상태 읽기' Get "/submission/$LastSubmissionId/status"
        Write-Host "지난 제출 $LastSubmissionId : $($last.publishingStatus) (hasFailed=$($last.hasFailed))"
    } catch { Write-Host "::warning::$_" }
}
if ($Mode -eq 'status') { return }

if ($Mode -eq 'catch-up' -and $currentVersion -and [version] $currentVersion -ge [version] $Version) {
    if ($last -and ($last.hasFailed -or "$($last.publishingStatus)" -eq 'FAILED')) {
        throw "Store 초안은 $currentVersion 이지만 지난 제출 $LastSubmissionId 이 실패함 ($($last.publishingStatus)). Partner Center에서 실패 이유를 확인해야 함"
    }
    Write-Host "Store가 이미 $currentVersion (최신 $Version): 낼 것 없음"
    return
}

# 사이트에 그 버전 MSI가 올라갔는지 (릴리스 직후에는 pages.yml이 아직 돌고 있을 수 있다: 최대 30분)
$url = "https://chadolkr.github.io/Foldy/download/v$Version/Foldy-$Version-x64.msi"
foreach ($i in 1..60) {
    $head = Invoke-WebRequest -Method Head -Uri $url -SkipHttpErrorCheck -MaximumRedirection 0
    if ($head.StatusCode -eq 200) { break }
    if ($i -eq 60) { throw "사이트에 MSI가 없음: $url (HTTP $($head.StatusCode))" }
    Write-Host "사이트에 MSI가 올라오기를 기다리는 중 ($i, HTTP $($head.StatusCode))"
    Start-Sleep -Seconds 30
}
Write-Host "사이트 MSI 확인: $url"

function Wait-Ready([string] $what) {
    foreach ($i in 1..60) {
        $s = Invoke-Api '제출 상태 읽기' Get '/status'
        if ($s.isReady) { return }
        Start-Sleep -Seconds 10
    }
    throw "$what 뒤 준비가 끝나지 않음 (10분)"
}

# 패키지: 주소만 바꾸고 나머지(언어·설치 인자 등)는 Partner Center에 넣은 그대로 둔다
$package = [ordered]@{
    packageUrl          = $url
    languages           = @($current.languages)
    architectures       = @('X64')
    isSilentInstall     = [bool] $current.isSilentInstall
    installerParameters = [string] $current.installerParameters
    packageType         = 'msi'
}
$null = Invoke-Api '패키지 주소 바꾸기' Patch "/packages/$($current.packageId)" $package
$null = Invoke-Api '패키지 확정' Post '/packages/commit' $null
Wait-Ready '패키지 확정'
Write-Host "패키지 주소를 $Version 으로 바꿈"

# 새로운 기능 글: 안 돼도 패키지는 낸다 (글은 Partner Center에서 고칠 수 있다)
foreach ($lang in $whatsNew.Keys) {
    try {
        $null = Invoke-Api "새로운 기능($lang)" Patch '/metadata' @{ listings = [ordered]@{ language = $lang; whatsNew = $whatsNew[$lang] } }
    } catch { Write-Host "::warning::$_" }
}
Wait-Ready '등록 정보 바꾸기'

$sub = Invoke-Api '인증에 내기' Post '/submit' $null
Write-Host "인증에 냄: 제출 $($sub.submissionId) (Foldy Desktop $Version)"
# 다음 실행이 이 제출이 공개됐는지 보려고 번호를 알림 표시로 남긴다 (store.yml "Last submission")
Write-Host "::notice title=Store submission::$($sub.submissionId) (Foldy Desktop $Version)"
