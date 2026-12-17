[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ExpectedServer,
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ExpectedDatabase,
    [switch]$Apply,
    [switch]$BackupVerified,
    [switch]$ScriptReviewed
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Apply -and (-not $BackupVerified -or -not $ScriptReviewed)) {
    throw 'Apply requires -BackupVerified and -ScriptReviewed; first run without -Apply.'
}
if (-not $env:ConnectionStrings__DefaultConnection) {
    throw 'Set ConnectionStrings__DefaultConnection locally from the same verified API environment. Never pass a connection string as a script argument.'
}
$root = Split-Path $PSScriptRoot -Parent
$target = '20261217100000_AddExamBankFoundation'
$baseline = '20261211160000_AddStudyMediaAndDiscussion'
function Invoke-DotNet {
    param([Parameter(Mandatory=$true)][string[]]$DotNetArgs)
    & dotnet @DotNetArgs
    if ($LASTEXITCODE -ne 0) { throw "dotnet stopped with exit code $LASTEXITCODE." }
}
Push-Location $root
try {
    Invoke-DotNet -DotNetArgs @('tool','restore')
    $release = Join-Path $root 'artifacts/exam-bank-upgrade'
    $null = New-Item -ItemType Directory -Path $release -Force
    $sql = Join-Path $release 'ExamBankFoundation.idempotent.sql'
    $projectArgs = @('--project','src/ReusableAccess.Infrastructure','--startup-project','src/ReusableAccess.Api','--context','ApplicationDbContext','--configuration','Release')
    $probe = @('run','--project','tools/ExamBankUpgrade/ExamBankUpgrade.csproj','--configuration','Release','--',$ExpectedServer,$ExpectedDatabase)
    Invoke-DotNet -DotNetArgs $probe
    if (-not $Apply) {
        Invoke-DotNet -DotNetArgs (@('ef','migrations','script',$baseline,$target,'--idempotent','--output',$sql) + $projectArgs)
        Write-Host "Review $sql before applying. No database write performed."
    } else {
        if (-not (Test-Path -LiteralPath $sql -PathType Leaf)) { throw 'Missing review script. Run the plan step first.' }
        if ((Get-Item -LiteralPath $sql).Length -eq 0) { throw 'Review script is empty.' }
        Invoke-DotNet -DotNetArgs ($probe + 'apply-after-backup')
    }
}
finally { Pop-Location }
