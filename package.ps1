$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$root=$PSScriptRoot
$g='C:\GOG Games\Hollow Knight Silksong'
$out=Join-Path $root 'release-v2'
if (!(Test-Path -LiteralPath $out)) { [void][IO.Directory]::CreateDirectory($out) }
$src=Join-Path $root 'src'
$sourceZip=Join-Path $out 'Source-ZH.zip'
$changed=@('2026-12-14 to 2026-12-15 | Silkbound ZH Enhanced v2 | SSMP 80da5b5')
$sums=@()
if ((Get-Item -LiteralPath $out).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {throw 'Unexpected release location'}
foreach ($name in @('Source-ZH.zip','Silkbound-0.3.40-ZH-v2-4P.zip','Silkbound-0.3.40-ZH-v2-5P.zip')) {
    if (Test-Path -LiteralPath (Join-Path $out $name)) { throw 'Keep previous archives. Use a new release directory.' }
}
function Add-ZhFile($archive,$file,$relative) {
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file,$relative)
}
$pack=[IO.Compression.ZipFile]::Open($sourceZip,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($entry in Get-ChildItem -LiteralPath $src -Recurse -File -Force) {
        $relative=$entry.FullName.Substring($src.Length+1).Replace('\','/')
        if ($relative -match '(^|/)(bin|obj|refs/refs|\.git|\.vs|\.idea)/' -or $relative -match '\.(dll|exe|pem|cer|pdb|log|cache|key|pfx|user|p12|crt|dmp)$') {continue}
        $orig=Join-Path "$root\original" $relative
        if (!(Test-Path -LiteralPath $orig) -or (Get-FileHash -LiteralPath $entry.FullName).Hash -ne (Get-FileHash -LiteralPath $orig).Hash) {$changed+=$relative}
        Add-ZhFile $pack $entry.FullName $relative
    }
    [IO.File]::WriteAllLines("$out\CHANGED.txt",$changed,[Text.Encoding]::UTF8)
    Add-ZhFile $pack "$out\CHANGED.txt" 'CHANGED.txt'
} finally { $pack.Dispose() }
$s=[IO.Compression.ZipFile]::OpenRead($sourceZip)
try {
    Write-Output "Source files: $($s.Entries.Count)"
    foreach ($item in 'Game/BossRallyWire.cs','Game/BossRally.cs','Game/Client/PartyGuide.cs','Game/Client/PeerOverlap.cs','Game/Client/Entity/RoomPatrol.cs','Game/Client/Skin/DressColors.cs') {
        if (!$s.GetEntry("SSMP/SSMP/$item")) {throw "Missing $item"}
    }
    if (!$s.GetEntry('SSMP/SSMP/SSMPPlugin.cs') -or !$s.GetEntry('Refs/Program.cs') -or !$s.GetEntry('SSMP/SSMP/CoopLimit.cs') -or !$s.GetEntry('SSMP/LICENSE') -or ($s.Entries | Where-Object { $_.FullName -match '(/refs/|/obj/|/bin/|\.dll$|\.pem$|\.cer$)' })) { throw 'Source audit did not pass' }
} finally {$s.Dispose()}
$sums+="$( (Get-FileHash -LiteralPath $sourceZip).Hash )  Source-ZH.zip"
$files=@('winhttp.dll','doorstop_config.ini','.doorstop_version','THIRD-PARTY-NOTICES.txt','BepInEx/plugins/SSMP/BouncyCastle.Cryptography.dll','BepInEx/plugins/SSMP/LICENSE.txt','BepInEx/plugins/BossRule/BossRule.dll','BepInEx/plugins/BossRule/bosses.json','BepInEx/plugins/BossRule/cutscenes.json')
foreach($name in '0Harmony','0Harmony20','BepInEx','BepInEx.Harmony','BepInEx.Preloader','HarmonyXInterop','Mono.Cecil','Mono.Cecil.Mdb','Mono.Cecil.Pdb','Mono.Cecil.Rocks','MonoMod.RuntimeDetour','MonoMod.Utils') {$files+="BepInEx/core/$name.dll"}
foreach($n in 5,4) {
    $version=Join-Path $out "VERSION-$n.txt"
    $dll=Join-Path $root "steam-build\$n\SSMP.dll"
    [IO.File]::WriteAllText($version,"SilksongCoop 0.3.40`r`nSilkbound Simplified Chinese Enhanced v2, $n players including host`r`nSilkboundZH 2.0, Steam build 33404`r`nBossRule 0.3.40 / SSMP source 80da5b5`r`nBuilt 2026-12-15`r`n",[Text.Encoding]::UTF8)
    $doc=[string]([char]0x4f7f)+[char]0x7528+[char]0x8bf4+[char]0x660e+'.txt'
    $readme=Join-Path $out "README-$n.txt"
    [IO.File]::WriteAllText($readme,[IO.File]::ReadAllText("$root\$doc").Replace('{N}',[string]$n).Replace("`r`n","`n").Replace("`n","`r`n"),[Text.Encoding]::UTF8)
    $file=Join-Path $out "Silkbound-0.3.40-ZH-v2-${n}P.zip"
    $z=[IO.Compression.ZipFile]::Open($file,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in $files) {Add-ZhFile $z "$g\$item" $item}
        Add-ZhFile $z $version 'VERSION.txt'
        Add-ZhFile $z $dll 'BepInEx/plugins/SSMP/SSMP.dll'
        Add-ZhFile $z $readme $doc
        Add-ZhFile $z $sourceZip 'Source-ZH.zip'
        Add-ZhFile $z "$root\LICENSE-Silkbound.txt" 'LICENSE-Silkbound.txt'
    }finally{$z.Dispose()}
    $z=[IO.Compression.ZipFile]::OpenRead($file)
    try {
        $stream=$z.GetEntry('BepInEx/plugins/SSMP/SSMP.dll').Open()
        try {$hash=(Get-FileHash -InputStream $stream).Hash} finally {$stream.Dispose()}
        if ($hash -ne (Get-FileHash $dll).Hash -or $z.Entries.Count -ne 26 -or $hash -ne (Get-FileHash "$root\build\$n\SSMP.dll").Hash) {throw 'DLL package mismatch'}
        $audit=@{'Source-ZH.zip'=$sourceZip;'VERSION.txt'=$version}
        $audit[$doc]=$readme
        foreach($item in $audit.Keys) {
            $stream=$z.GetEntry($item).Open()
            try {if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $audit[$item]).Hash){throw "Mismatch $item"}} finally {$stream.Dispose()}
        }
        if([IO.File]::ReadAllText($readme).Contains('{N}')) { throw 'Unexpanded player count' }
        Write-Output "Verified $n players : $hash"
    } finally {$z.Dispose()}
    $sums+="$( (Get-FileHash -LiteralPath $file).Hash )  $([IO.Path]::GetFileName($file))"
}
[IO.File]::WriteAllLines("$out\SHA256SUMS.txt",[string[]]$sums,[Text.Encoding]::ASCII)
