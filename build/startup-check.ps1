<#
.SYNOPSIS
  켜지는 시간을 잰다: 게시본(Foldy.exe)을 여러 번 켜고 단계마다 가운데 값(ms)을 보인다.

.DESCRIPTION
  사용자 설정을 건드리지 않게 FOLDY_DATA_DIR를 임시 폴더로 준다. 처음 한 번은 버린다(파일이 아직 메모리에 없음).
  여러 판을 견줄 때는 -Exe에 여러 개를 준다. 번갈아 켜서 PC가 잠깐 느려져도 한쪽만 손해 보지 않게 한다.

.EXAMPLE
  ./build/startup-check.ps1 -Exe dist\Foldy-Setup\payload\Foldy.exe -Runs 10
#>
[CmdletBinding()]
param([Parameter(Mandatory)] [string[]] $Exe, [int] $Runs = 10, [string[]] $EnvSets = @(''))

$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) "foldy-startup-$PID"
New-Item -ItemType Directory -Force $work | Out-Null
$env:FOLDY_DATA_DIR = Join-Path $work 'data'
$out = Join-Path $work 'trace.json'
$env:FOLDY_STARTUP_TRACE = $out
function Median($v) { $s = @($v | Sort-Object); $s[[int][math]::Floor(($s.Count - 1) / 2)] }

try {
    $all = @{}
    $cases = foreach ($x in $Exe) { foreach ($e in $EnvSets) { [pscustomobject]@{ Exe = (Resolve-Path $x).Path; Env = $e; Name = "$x $e".Trim() } } }
    for ($i = 0; $i -le $Runs; $i++) {
        foreach ($c in $cases) {
            $pairs = @($c.Env -split ';' | Where-Object { $_ } | ForEach-Object { , ($_ -split '=', 2) })
            foreach ($p in $pairs) { [Environment]::SetEnvironmentVariable($p[0], $p[1]) }
            Remove-Item $out -ErrorAction SilentlyContinue
            $proc = Start-Process $c.Exe -PassThru
            if (-not $proc.WaitForExit(60000)) { $proc.Kill(); Write-Warning "시간 초과: $($c.Name)" }
            foreach ($p in $pairs) { [Environment]::SetEnvironmentVariable($p[0], $null) }
            if (-not (Test-Path $out)) { Write-Warning "결과 없음: $($c.Name)"; continue }
            if ($i -eq 0) { continue }
            if (-not $all[$c.Name]) { $all[$c.Name] = @() }
            $all[$c.Name] += , @(Get-Content $out -Raw | ConvertFrom-Json)
        }
    }

    foreach ($c in $cases) {
        $seen = $all[$c.Name]
        if (-not $seen) { throw "결과가 없습니다: $($c.Name)" }
        Write-Host ''
        Write-Host "$($c.Name) ($($seen.Count)번)"
        $before = 0
        $seen[0] | ForEach-Object {
            $step = $_.Name
            $rows = $seen | ForEach-Object { $_ | Where-Object Name -eq $step | Select-Object -First 1 }
            $ms = Median $rows.Ms
            [pscustomobject]@{ Step = $step; Ms = [math]::Round($ms); Took = [math]::Round($ms - $before); Jitted = (Median $rows.Jitted); JitMs = [math]::Round((Median $rows.JitMs)) }
            $before = $ms
        } | Format-Table -AutoSize | Out-String | Write-Host
    }
}
finally {
    $env:FOLDY_DATA_DIR = $null
    $env:FOLDY_STARTUP_TRACE = $null
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
