# Copyright (C) 2026 kudryavka
# SPDX-License-Identifier: AGPL-3.0-or-later
# icon.svg から icon.png(512×512、背景は透明)を、FigurePreview から README の見本を作る。Microsoft Edge を画面なしで使う。
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
$work = Join-Path ([IO.Path]::GetTempPath()) "simplelens-render-$PID"
New-Item -ItemType Directory $work | Out-Null

function Render($source, $png, $width, $height) {
    $arguments = '--headless=new', "--user-data-dir=`"$work\profile`"", '--hide-scrollbars', '--force-device-scale-factor=1',
        '--default-background-color=00000000', "--window-size=$width,$height", "--screenshot=`"$png`"", ([Uri]$source).AbsoluteUri
    Start-Process $edge -ArgumentList $arguments -Wait -WindowStyle Hidden
    $bytes = [IO.File]::ReadAllBytes($png)
    $size = { param($at) [BitConverter]::ToUInt32([byte[]]($bytes[$at + 3], $bytes[$at + 2], $bytes[$at + 1], $bytes[$at]), 0) }
    if ((& $size 16) -ne $width -or (& $size 20) -ne $height) { throw "大きさが違います: $png $(& $size 16)×$(& $size 20)" }
    Write-Output "$png ($($bytes.Length) バイト)"
}

try {
    Render (Join-Path $PSScriptRoot 'icon.svg') (Join-Path $PSScriptRoot 'icon.png') 512 512
    dotnet run --project (Join-Path $root 'tools/FigurePreview') -c Release -- sample "$work\sample.html"
    if ($LASTEXITCODE) { throw '見本を作れません' }
    Render "$work\sample.html" (Join-Path $root 'docs/images/sample.png') 840 400
} finally { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
