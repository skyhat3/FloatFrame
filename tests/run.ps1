param(
    [switch]$Live,
    [switch]$Release,
    [switch]$Video,
    [switch]$NoBuild
)
$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $root ([string][char]0x6d6e + [char]0x5e27 + '.exe')
$test = Join-Path $root 'artifacts\checks\Checks.exe'
$dir = Join-Path $root 'artifacts'
[void](New-Item -Type Directory -Path $dir -Force)
$log = Join-Path $dir 'validation.txt'
$enc = [Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($log,'',$enc)
function Write-Log([string]$s) {
    [IO.File]::AppendAllText($log,($s+[Environment]::NewLine),$enc)
    Write-Host $s
}
function Test-Step([string]$exe,[string[]]$opts) {
    Write-Log ('> '+$exe+' '+($opts -join ' '))
    $global:LASTEXITCODE=0
    & $exe @opts 2>&1 | ForEach-Object { Write-Log "$_" }
    $code=$LASTEXITCODE
    Write-Log ("exit: "+$code)
    if($code -ne 0) { throw "Failed: $exe" }
}
Push-Location -LiteralPath $root
try {
    Write-Log ('Local start: '+(Get-Date).ToString("o"))
    Write-Log ('Environment: '+[Environment]::OSVersion.VersionString+' '+[Environment]::Is64BitOperatingSystem+' x64')
    if(!$NoBuild) {
        Write-Log '> .\build.ps1 -Check'
        $buildOut=(& .\build.ps1 -Check 6>&1 | Out-String)
        Write-Log $buildOut
        Write-Log ('exit: '+$LASTEXITCODE)
    }
    $digest=(Get-FileHash -LiteralPath $bin).Hash
    Write-Log ('APP SHA256 '+$digest)
    Write-Log ('TEST SHA256 '+(Get-FileHash -LiteralPath $test).Hash)
    Test-Step $test @('core','media','sizes')
    Test-Step $test @('visual','editors','startup')
    if($Live) { Test-Step $test @('live') }
    if($Release) {
        Test-Step $test @('release')
        $isolated=Join-Path (Join-Path $dir 'checks\isolated') (Split-Path -Leaf $bin)
        if((Get-FileHash -LiteralPath $isolated).Hash -ne $digest) { throw 'Isolated copy is not identical.' }
        Write-Log 'PASS: Smoke-tested isolated EXE byte-identical to the delivered build'
    }
    if($Video) {
        $opts=@('tests\verify_video.py')
        if ($Live) { $opts+='--live' }
        Test-Step 'python' $opts
    }
    if((Get-FileHash -LiteralPath $bin).Hash -ne $digest) { throw 'EXE changed during test run.' }
    Write-Log ('Verified final SHA256 '+$digest)
    Write-Log ('Complete: '+(Get-Date).ToString("o"))
} finally { Pop-Location }
