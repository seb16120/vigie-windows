param([switch]$Verification)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build = Join-Path $PSScriptRoot 'build'
if (!(Test-Path -LiteralPath $build)) {
    New-Item -ItemType Directory -Path $build | Out-Null
}
$program = Join-Path $build 'VeilleExplorateur.exe'
$files = foreach ($file in 'VeilleExplorateur.cs','Interface.cs','Conseils.cs','Export.cs','Lecteurs.cs','Logiciels.cs','Navigateurs.cs','Jeux.cs','Superpositions.cs','GameBar.cs','FiltreWinG.cs','Bibliotheques.cs','Volumes.cs') { Join-Path $PSScriptRoot $file }
$flags = @('/nologo','/codepage:65001','/platform:x64','/optimize+','/r:System.Management.dll',
           '/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.Linq.dll','/r:System.Web.Extensions.dll')
& $compiler @flags /target:winexe "/out:$program" @files
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Guide.txt') -Destination $build -Force
& $program --test | Out-String
if ($LASTEXITCODE -ne 0) { throw 'Self-test failed' }
if ($Verification) {
    $test = Join-Path $build 'Verification.exe'
    & $compiler @flags /target:exe /main:VeilleExplorateur.Verification "/out:$test" @files (Join-Path $PSScriptRoot 'Verification.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Compilation of tests failed' }
    & $test | Out-String
    if ($LASTEXITCODE -ne 0) { throw 'Integration tests failed' }
}
