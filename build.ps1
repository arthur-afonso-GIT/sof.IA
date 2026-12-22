$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $fx=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
    $speech=Get-ChildItem "$env:windir/Microsoft.NET/assembly/GAC_MSIL/System.Speech" -Filter System.Speech.dll -Recurse | Select-Object -First 1
    New-Item -ItemType Directory -Force dist | Out-Null
    & "$fx/csc.exe" /nologo /target:winexe /out:dist\sof.IA.exe "/r:$fx/WPF/PresentationFramework.dll" "/r:$fx/WPF/PresentationCore.dll" "/r:$fx/WPF/WindowsBase.dll" "/r:$($speech.FullName)" /r:System.Xaml.dll /r:System.Security.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll src\StudyWindow.cs src\WindowContext.cs src\StudyModel.cs
    if($LASTEXITCODE){throw 'Erro ao compilar aplicativo'}
    & "$fx/csc.exe" /nologo /target:winexe /out:dist\sof.IA-Setup.exe /resource:dist\sof.IA.exe,app /r:System.Windows.Forms.dll src\Installer.cs
    if($LASTEXITCODE){throw 'Erro ao compilar instalador'}
} finally {Pop-Location}

