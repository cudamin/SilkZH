param([string[]]$VerifiedRuns,[string]$Out='release-3.2.0',[string]$Version='3.2.0')
$ErrorActionPreference='Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Specify a semantic release version such as 3.2.0' }
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$root=$PSScriptRoot
$g='C:\GOG Games\Hollow Knight Silksong'
Add-Type -Path "$g\BepInEx\core\Mono.Cecil.dll"
function Get-SilkZhPluginId([string]$Dll, [int]$Players) {
    # Read the negotiated ID without loading Unity or executing plugin code.
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($Dll)
    try {
        $edition=$assembly.MainModule.GetType('SSMP.Game.PartyEdition')
        $key=($edition.Fields | Where-Object Name -eq 'Key').Constant
        $revision=($edition.Fields | Where-Object Name -eq 'Revision').Constant
        if (!$key -or $revision -notmatch "^\d+\.\d+-$Players$") { throw "Invalid $Players-player plugin ID in $Dll" }
        return "$key $revision"
    } finally { $assembly.Dispose() }
}
$out=Join-Path $root $Out
$verified=@{}
if ($VerifiedRuns) {
    # Package the actual DLLs retained by the paired --keep-plugin runs.
    if ($VerifiedRuns.Count -ne 4) {throw 'Supply a probe and a menu evidence directory for each player count'}
    foreach ($run in $VerifiedRuns) {
        if ($run -notmatch '^\d{8}-\d{6}-(probe|menu)-[45]p-[0-9a-f]{6}$') {throw "Invalid run: $run"}
        $folder=Join-Path $root "artifacts\verify\$run"
        $result=[IO.File]::ReadAllText("$folder\result.json") | ConvertFrom-Json
        if (!$result.passed -or !$result.savesUnchanged -or !$result.cleaned -or $result.exit -ne 0 -or
            $result.tests.failed -or $result.tests.notExecuted -or $result.tests.passed -le 0 -or
            (Get-FileHash -LiteralPath "$folder\SSMP.dll").Hash -ne $result.dll -or
            (Get-FileHash -LiteralPath "$g\BepInEx\plugins\BossRule\BossRule.dll").Hash -ne $result.bossRule) {
            throw "Unverified release input: $run"
        }
        $verified["$($result.players)-$($result.mode)"]=@{Folder=$folder;Hash=$result.dll}
    }
    foreach ($n in 5,4) {
        if (!$verified["$n-probe"] -or !$verified["$n-menu"] -or $verified["$n-probe"].Hash -ne $verified["$n-menu"].Hash) {
            throw "No matching pair of verified builds for $n players"
        }
    }
}
if (!(Test-Path -LiteralPath $out)) { [void][IO.Directory]::CreateDirectory($out) }
$src=Join-Path $root 'src'
$sourceZip=Join-Path $out 'Source-ZH.zip'
$built=Get-Date -Format 'yyyy-MM-dd'
$changed=@("2026-12-14 to $built | SilkZH $Version | SSMP 80da5b5")
$sums=@()
if ((Get-Item -LiteralPath $out).Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) {throw 'Unexpected release location'}
foreach ($name in @('Source-ZH.zip',"SilkZH-$Version-4P.zip","SilkZH-$Version-5P.zip")) {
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
    if ($VerifiedRuns) {
        $packaged=@{}
        foreach ($entry in $s.Entries) {
            if ($entry.FullName -eq 'CHANGED.txt') {continue}
            $stream=$entry.Open()
            try {$packaged['src/'+$entry.FullName]=(Get-FileHash -InputStream $stream).Hash} finally {$stream.Dispose()}
        }
        foreach ($proof in $verified.Values) {
            $manifest=[IO.File]::ReadAllText((Join-Path $proof.Folder 'sources.json')) | ConvertFrom-Json
            foreach ($source in $manifest.PSObject.Properties) {
                if ($packaged[$source.Name] -ne $source.Value) {throw "Source differs from tested build: $($source.Name)"}
            }
            if ($packaged.Count -ne @($manifest.PSObject.Properties).Count) {throw 'Source file count differs from tested build'}
        }
    }
    foreach ($item in 'Game/BossRallyWire.cs','Game/BossRally.cs','Game/Client/PartyGuide.cs','Game/Client/PeerOverlap.cs','Game/Client/Entity/RoomPatrol.cs','Game/Client/Skin/DressColors.cs','Game/PartyOutfits.cs','Game/Client/Skin/FacePaint.cs','Game/Client/Skin/MaskDesign.cs') {
        if (!$s.GetEntry("SSMP/SSMP/$item")) {throw "Missing $item"}
    }
    if (!$s.GetEntry('SSMP/SSMP/SSMPPlugin.cs') -or !$s.GetEntry('Refs/Program.cs') -or !$s.GetEntry('SSMP/SSMP/CoopLimit.cs') -or !$s.GetEntry('SSMP/LICENSE') -or ($s.Entries | Where-Object { $_.FullName -match '(/refs/|/obj/|/bin/|\.dll$|\.pem$|\.cer$)' })) { throw 'Source audit did not pass' }
} finally {$s.Dispose()}
$sums+="$( (Get-FileHash -LiteralPath $sourceZip).Hash )  Source-ZH.zip"
$files=@('winhttp.dll','doorstop_config.ini','.doorstop_version','THIRD-PARTY-NOTICES.txt','BepInEx/plugins/SSMP/BouncyCastle.Cryptography.dll','BepInEx/plugins/SSMP/LICENSE.txt','BepInEx/plugins/BossRule/BossRule.dll','BepInEx/plugins/BossRule/bosses.json','BepInEx/plugins/BossRule/cutscenes.json')
foreach($name in '0Harmony','0Harmony20','BepInEx','BepInEx.Harmony','BepInEx.Preloader','HarmonyXInterop','Mono.Cecil','Mono.Cecil.Mdb','Mono.Cecil.Pdb','Mono.Cecil.Rocks','MonoMod.RuntimeDetour','MonoMod.Utils') {$files+="BepInEx/core/$name.dll"}
foreach($n in 5,4) {
    $versionFile=Join-Path $out "VERSION-$n.txt"
    $dll=Join-Path $root "steam-build\$n\SSMP.dll"
    if ($VerifiedRuns) {$dll=Join-Path $verified["$n-probe"].Folder 'SSMP.dll'}
    $pluginId=Get-SilkZhPluginId $dll $n
    [IO.File]::WriteAllText($versionFile,"SilkZH $Version`r`nSilkZH 简中增强版，$n 人版（含房主）`r`nPlugin ID: $pluginId`r`nBase: Silkbound 0.3.40 / SSMP 80da5b5 / Steam build 33404`r`nBuilt $built`r`n",[Text.Encoding]::UTF8)
    $doc=[string]([char]0x4f7f)+[char]0x7528+[char]0x8bf4+[char]0x660e+'.txt'
    $readme=Join-Path $out "README-$n.txt"
    [IO.File]::WriteAllText($readme,[IO.File]::ReadAllText("$root\$doc").Replace('{N}',[string]$n).Replace('{V}',$Version).Replace("`r`n","`n").Replace("`n","`r`n"),[Text.Encoding]::UTF8)
    $file=Join-Path $out "SilkZH-$Version-${n}P.zip"
    $z=[IO.Compression.ZipFile]::Open($file,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($item in $files) {Add-ZhFile $z "$g\$item" $item}
        Add-ZhFile $z $versionFile 'VERSION.txt'
        Add-ZhFile $z $dll 'BepInEx/plugins/SSMP/SSMP.dll'
        Add-ZhFile $z $readme $doc
        Add-ZhFile $z $sourceZip 'Source-ZH.zip'
        Add-ZhFile $z "$root\LICENSE-Silkbound.txt" 'LICENSE-Silkbound.txt'
    }finally{$z.Dispose()}
    $z=[IO.Compression.ZipFile]::OpenRead($file)
    try {
        $stream=$z.GetEntry('BepInEx/plugins/SSMP/SSMP.dll').Open()
        try {$hash=(Get-FileHash -InputStream $stream).Hash} finally {$stream.Dispose()}
        $expected=if ($VerifiedRuns) {$verified["$n-probe"].Hash} else {(Get-FileHash "$root\build\$n\SSMP.dll").Hash}
        if ($hash -ne (Get-FileHash $dll).Hash -or $z.Entries.Count -ne 26 -or $hash -ne $expected) {throw 'DLL package mismatch'}
        $audit=@{'Source-ZH.zip'=$sourceZip;'VERSION.txt'=$versionFile}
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

