# Creates a portable bundle and a separate source archive without user settings.
param([string]$BinDir=$PSScriptRoot)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$binary=[string][char]0x6d6e+[char]0x5e27+'.exe'
$binPath=Join-Path $BinDir $binary
$guideName=[string][char]0x4f7f+[char]0x7528+[char]0x8bf4+[char]0x660e+'.html'
$utf8=[Text.UTF8Encoding]::new($false)
$guide=[IO.File]::ReadAllText((Join-Path $root 'docs\guide.template.html'),$utf8)
$images=@('home','side-live','preview-live','pin-on-desktop','markup-live','hud-live','hud-paused','startup')
foreach($id in $images) {
    $image=[IO.File]::ReadAllBytes((Join-Path $root "docs\images\$id.png"))
    $guide=$guide.Replace(('{{'+$id+'}}'),('data:image/png;base64,'+[Convert]::ToBase64String($image)))
}
if($guide.Contains('{{')) { throw 'Incomplete guide.' }
[IO.File]::WriteAllText((Join-Path $root $guideName),$guide,$utf8)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Source-Path([string]$item) {
    if ($item -eq $binary) { return $binPath }
    return (Join-Path $root $item)
}
function Make-Zip([string]$name,[string[]]$files) {
    $path=Join-Path $root $name
    if (Test-Path -LiteralPath $path) { throw "Archive already exists: $path" }
    $zip=[IO.Compression.ZipFile]::Open($path,[IO.Compression.ZipArchiveMode]::Create,$utf8)
    try {
        foreach($item in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Source-Path $item),$item.Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
    $verify=[IO.Compression.ZipFile]::Open($path,[IO.Compression.ZipArchiveMode]::Read,$utf8)
    $sha=[Security.Cryptography.SHA256]::Create()
    try {
        if ($files.Count -ne $verify.Entries.Count) { throw "Wrong entry count: $name" }
        foreach ($entry in $verify.Entries) {
            if ($entry.FullName.Contains('..') -or [IO.Path]::IsPathRooted($entry.FullName)) { throw 'Invalid archive member.' }
            $stream=$entry.Open()
            try { $actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
            finally { $stream.Dispose() }
            $expected=(Get-FileHash -LiteralPath (Source-Path $entry.FullName.Replace('/','\'))).Hash
            if ($expected -ne $actual) { throw ('Archive mismatch: '+$entry.FullName) }
        }
        Write-Host ('PASS: '+$name+' '+$files.Count+' files verified by SHA256')
    } finally { $verify.Dispose();$sha.Dispose() }
}
$portable='FloatFrame-1.3-win-x64.zip'
$source='FloatFrame-1.3-source.zip'
$srcFiles=@('build.ps1','package.ps1','README.md','docs\guide.template.html','assets\FloatFrame.ico','assets\MakeIcon.ps1')
foreach ($id in $images) { $srcFiles+=('docs\images\'+$id+'.png') }
$srcFiles+=@('.gitattributes','.gitignore')
foreach ($subdir in @('src','tests')) {
    Get-ChildItem -LiteralPath (Join-Path $root $subdir) -File | Sort-Object Name | ForEach-Object {
        if ($_.Extension -in @('.cs','.py','.manifest','.ps1','.xaml')) { $srcFiles+=($subdir+'\'+$_.Name) }
    }
}
Make-Zip $portable @($binary,$guideName)
Make-Zip $source $srcFiles
$hashes = foreach ($name in @($binary,$guideName,$portable,$source)) {
    $item=Get-Item -LiteralPath (Source-Path $name)
    Write-Host ($name+'  '+$item.Length+' bytes')
    (Get-FileHash -LiteralPath $item.FullName).Hash+'  '+$name
}
[IO.File]::WriteAllLines((Join-Path $root 'SHA256SUMS.txt'),[string[]]$hashes,$utf8)
$hashes
