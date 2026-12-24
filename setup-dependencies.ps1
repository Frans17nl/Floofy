# Haalt de twee bibliotheken op, vastgezet op de versies waarmee Floofy bouwt.
$ErrorActionPreference = 'Stop'
$deps = @(
    @{ Name = 'Aftertouch'; Url = 'https://github.com/AdysonLN/Aftertouch.git'; Rev = '0fa4df3fa78632f2b1d2ee7a4928a4cc2cd3bcd9' },
    @{ Name = 'Ape'; Url = 'https://github.com/link-0402/AnatomyPhysicsPosingEngine.git'; Rev = 'e27df2c83f2717342c5028f066ac3b4d53d99946' }
)
foreach ($d in $deps) {
    $path = Join-Path $PSScriptRoot $d.Name
    if (-not (Test-Path $path)) { git clone $d.Url $path; if ($LASTEXITCODE) { throw "Clone mislukt: $($d.Name)" } }
    git -C $path checkout --quiet $d.Rev; if ($LASTEXITCODE) { throw "Versie niet gevonden: $($d.Name)" }
    git -C $path submodule update --init --recursive
}
