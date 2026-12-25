# Shared by build.ps1 and test.ps1. No SDK, package manager, or network required.
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Install the Windows .NET Framework 4.8 runtime on an x64 PC to build this project.'
}

$references = @(
    'System', 'System.Core', 'System.Data', 'System.Configuration', 'System.Security',
    'System.Drawing', 'System.Windows.Forms', 'System.Xaml', 'System.Runtime.Serialization',
    'System.Xml', 'System.Xml.Linq', 'System.IO.Compression', 'System.IO.Compression.FileSystem',
    'Accessibility', 'Microsoft.CSharp', 'WPF\WindowsBase', 'WPF\PresentationCore',
    'WPF\PresentationFramework', 'WPF\UIAutomationClient', 'WPF\UIAutomationTypes',
    'WPF\WindowsFormsIntegration'
)

function Invoke-FrameworkCompiler {
    param([string[]] $Options, [string[]] $Files)
    $flags = @('/nologo', '/noconfig', '/langversion:5', '/platform:x64', '/optimize+', '/codepage:65001')
    foreach ($reference in $references) {
        $flags += "/reference:$framework\$reference.dll"
    }
    & $compiler @flags @Options @Files
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }
}
