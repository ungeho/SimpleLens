# Copyright (C) 2026 kudryavka
# SPDX-License-Identifier: AGPL-3.0-or-later
# Release ビルドの配布物(latest.zip)を確かめる。手元でも GitHub Actions でも同じ検査を使う。
#   pwsh tools/Test-Package.ps1              … ビルド済みの zip を確かめる
#   pwsh tools/Test-Package.ps1 -Tag v0.1.0  … タグとバージョンの一致も確かめる
param([string]$Tag)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path $PSScriptRoot
$zip = Join-Path $root 'src/SimpleLens/bin/Release/SimpleLens/latest.zip'
$problems = [Collections.Generic.List[string]]::new()
function Assert($condition, $message) { if (-not $condition) { $problems.Add($message) } }

$expected = 'SimpleLens.Core.dll', 'SimpleLens.Core.pdb', 'SimpleLens.deps.json', 'SimpleLens.dll', 'SimpleLens.json', 'LICENSE', 'THIRD_PARTY_NOTICES.md'
# DLL に埋め込んでよいデータ。画像や説明文が紛れ込んだら気づけるよう、名前で決める。
$resources = @{
    'SimpleLens.dll' = @()
    'SimpleLens.Core.dll' = @('SimpleLens.Core.Data.action-area-corrections.json', 'SimpleLens.Core.Data.actions.json')
}
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $names = $archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') } | Where-Object { -not $_.EndsWith('/') }
    foreach ($d in Compare-Object $expected @($names)) {
        $problems.Add("zip の中身が違います: $($d.InputObject) ($(if ($d.SideIndicator -eq '=>') { '余分' } else { '不足' }))")
    }
    $manifest = $null
    foreach ($entry in $archive.Entries) {
        $stream = $entry.Open(); $memory = [IO.MemoryStream]::new(); $stream.CopyTo($memory); $stream.Dispose()
        $bytes = $memory.ToArray()
        if ($entry.FullName -eq 'SimpleLens.json') { $manifest = [Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xFEFF) | ConvertFrom-Json }
        if ($resources.ContainsKey($entry.FullName)) {
            $pe = [Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($bytes))
            $metadata = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
            $embedded = @($metadata.ManifestResources | ForEach-Object { $metadata.GetString($metadata.GetManifestResource($_).Name) } | Sort-Object)
            Assert (($embedded -join ',') -ceq ($resources[$entry.FullName] -join ',')) "埋め込みデータが違います: $($entry.FullName): $($embedded -join ', ')"
            $pe.Dispose()
        }
        $latin = [Text.Encoding]::Latin1.GetString($bytes)
        foreach ($mark in "$([char]0x89)PNG", 'DDS |', 'JFIF') { Assert (-not $latin.Contains($mark)) "画像が入っています: $($entry.FullName)" }
        foreach ($text in [Text.Encoding]::Latin1.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes)) {
            if ($text -match '[A-Za-z]:[\\/]+(Users|a)[\\/]') { $problems.Add("ビルドした PC のパスが残っています: $($entry.FullName)") }
        }
    }
} finally { $archive.Dispose() }

[xml]$project = Get-Content (Join-Path $root 'src/SimpleLens/SimpleLens.csproj') -Raw
$api = [int]([regex]::Match($project.Project.Sdk, '/(\d+)\.').Groups[1].Value)
function Normalize([string]$v) { $p = [version]$v; [version]::new($p.Major, $p.Minor, [Math]::Max($p.Build, 0), [Math]::Max($p.Revision, 0)) }
$version = Normalize ($project.Project.PropertyGroup.Version | Where-Object { $_ })
Assert ($manifest.InternalName -ceq 'SimpleLens') "InternalName: $($manifest.InternalName)"
Assert ((Normalize $manifest.AssemblyVersion) -eq $version) "AssemblyVersion $($manifest.AssemblyVersion) が csproj の $version と違います"
Assert ($manifest.DalamudApiLevel -eq $api) "DalamudApiLevel $($manifest.DalamudApiLevel) が SDK の $api と違います"
Assert ($manifest.RepoUrl -ceq 'https://github.com/ungeho/SimpleLens') "RepoUrl: $($manifest.RepoUrl)"
Assert ($manifest.IconUrl -ceq 'https://raw.githubusercontent.com/ungeho/SimpleLens/main/images/icon.png') "IconUrl: $($manifest.IconUrl)"
foreach ($field in 'Name', 'Author', 'Punchline', 'Description') { Assert $manifest.$field "$field がありません" }
$icon = [IO.File]::ReadAllBytes((Join-Path $root 'images/icon.png'))
Assert (($icon[16..23] -join ',') -eq '0,0,2,0,0,0,2,0') 'images/icon.png が 512×512 ではありません'
if ($Tag) { Assert ($Tag -match '^v\d+(\.\d+){1,3}$' -and (Normalize $Tag.Substring(1)) -eq $version) "タグ $Tag とバージョン $version が違います" }

if ($problems.Count) { $problems | Select-Object -Unique | ForEach-Object { Write-Output "NG: $_" }; exit 1 }
Write-Output "OK: SimpleLens $version (API $api)、$($names.Count) ファイル、$((Get-Item $zip).Length) バイト"
