param([switch]$Check, [switch]$OnlyTests, [string]$OutDir = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (![Environment]::Is64BitProcess) { throw 'Run the build from 64-bit PowerShell.' }
if (!(Test-Path $csc)) { throw '.NET Framework 4.8 is required.' }
$exeName = [string][char]0x6d6e + [char]0x5e27 + '.exe'
$refs = @('System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','System.Xml','System.Xml.Linq','System.Runtime','System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime','System.Collections','System.IO','System.Threading.Tasks','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsFormsIntegration')
$refs = @($refs | ForEach-Object { '/reference:' + $fx + '\' + $_ + '.dll' })
$refs += @('Foundation','Globalization','Graphics','Media','Storage') | ForEach-Object { '/reference:' + $env:WINDIR + '\System32\WinMetadata\Windows.' + $_ + '.winmd' }
$common = @('/nologo','/langversion:5','/codepage:65001','/utf8output','/platform:x64','/unsafe+','/optimize+','/warn:4',"/win32manifest:$PSScriptRoot\src\app.manifest") + $refs
$ico = "$PSScriptRoot\assets\FloatFrame.ico"
if (Test-Path $ico) { $common += "/win32icon:$ico" }
Get-ChildItem "$PSScriptRoot\src\*.xaml" -File | ForEach-Object { $common += ('/resource:' + $_.FullName + ',' + $_.Name) }
$files = @(Get-ChildItem "$PSScriptRoot\src\*.cs" -File | ForEach-Object FullName)
function Compile($target, $main, $path, $inputs, $define) {
    Write-Host "Building $path"
    & $csc @common "/target:$target" "/main:$main" "/out:$path" "/define:$define" @inputs
    if ($LASTEXITCODE) { throw "Compilation failed ($LASTEXITCODE)." }
    Get-FileHash -LiteralPath $path -Algorithm SHA256 | Format-List Hash,Path
}
if (!$OnlyTests) {
    if (!(Test-Path -LiteralPath $OutDir)) { [void](New-Item -ItemType Directory -Path $OutDir) }
    Compile 'winexe' 'FloatFrame.Program' (Join-Path $OutDir $exeName) $files 'RELEASE'
}
if ($Check -or $OnlyTests) {
    $common += @("/reference:$fx\WPF\UIAutomationClient.dll","/reference:$fx\WPF\UIAutomationTypes.dll")
    [void](New-Item -Type Directory -Path "$PSScriptRoot\artifacts\checks" -Force)
    $files += @(Get-ChildItem "$PSScriptRoot\tests\*.cs" -File | ForEach-Object FullName)
    Compile 'exe' 'FloatFrame.Checks' "$PSScriptRoot\artifacts\checks\Checks.exe" $files 'CHECKS'
}
