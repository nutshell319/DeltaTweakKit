@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
%CSC% /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32manifest:src\app.manifest ^
  /win32icon:src\app.ico ^
  /resource:src\app.ico,DeltaTweakKit.app.ico ^
  /out:DeltaTweakKit.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.Management.dll /r:System.Runtime.Serialization.dll ^
  src\Program.cs src\MainForm.cs src\ExcludeForm.cs src\Backup.cs src\Detection.cs src\RegistryOps.cs src\MemoryOps.cs src\HealthCheck.cs src\HealthCheckExtra.cs ^
  src\IccOps.cs src\IccBackup.cs ^
  src\Theme.cs src\CardPanel.cs src\UsageBar.cs src\RoundButton.cs
if errorlevel 1 (
  echo Build FAILED
  exit /b 1
)
echo Build OK: DeltaTweakKit.exe
