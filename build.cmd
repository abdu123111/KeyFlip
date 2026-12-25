@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "CSC=%FX%\csc.exe"
if not exist "%CSC%" (
    echo The Windows .NET Framework 4.8 x64 compiler is required.
    goto failed
)
if not exist obj mkdir obj
if not exist dist mkdir dist
set "FLAGS=/nologo /langversion:5 /platform:x64 /optimize+ /codepage:65001"
set "REFS=/r:System.Xaml.dll /r:System.Security.dll /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsFormsIntegration.dll"
set "APPFLAGS=/target:winexe /win32icon:src\App.ico /resource:src\App.ico,App.ico"
"%CSC%" %FLAGS% "/lib:%FX%\WPF" %REFS% /target:exe /out:obj\EngineTests.exe /recurse:src\Core\*.cs tests\EngineTests.cs || goto failed
obj\EngineTests.exe || goto failed
"%CSC%" %FLAGS% "/lib:%FX%\WPF" %REFS% %APPFLAGS% /main:KeyFlip.Program /win32manifest:src\app.manifest /resource:src\Main.xaml,Main.xaml /out:dist\KeyFlip.exe /recurse:src\*.cs || goto failed
"%CSC%" %FLAGS% "/lib:%FX%\WPF" %REFS% %APPFLAGS% /win32manifest:packaging\setup.manifest /resource:packaging\Setup.xaml,Setup.xaml /resource:dist\KeyFlip.exe,Payload /out:dist\KeyFlip-Setup.exe packaging\Setup.cs || goto failed
echo Built dist\KeyFlip.exe and dist\KeyFlip-Setup.exe
popd
exit /b 0
:failed
popd
exit /b 1
