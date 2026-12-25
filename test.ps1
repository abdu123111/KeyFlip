[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\packaging\Compiler.ps1"

Push-Location -LiteralPath $PSScriptRoot
try {
    [System.IO.Directory]::CreateDirectory("$PSScriptRoot\obj") | Out-Null
    $core = Get-ChildItem -LiteralPath 'src\Core' -Recurse -File -Filter *.cs |
        Sort-Object FullName | ForEach-Object { $_.FullName }
    $tests = @($core) + 'tests\EngineTests.cs'
    Invoke-FrameworkCompiler -Options @('/target:exe', '/out:obj\EngineTests.exe') -Files $tests
    & '.\obj\EngineTests.exe'
    if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }
}
finally { Pop-Location }
