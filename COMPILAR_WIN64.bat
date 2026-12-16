@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo ERRO: compiller C# do .NET Framework 4.x not found.
 pause
 exit /b 1
)

"%CSC%" /win32icon:"icon.ico" /target:winexe /platform:x64 /optimize+ ^
 /out:"SAKI-1.0-Absolute_Cinema.exe" ^
 /resource:"SAKI_InstallerArt.jpg",SAKI.InstallerArt ^
 /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
 /r:MetadataExtractor.dll ^
 /r:XmpCore.dll ^
 "SAKI-PDF-1.0-NO-2x.cs" "PdfiumViewer.cs" "SakiRealEsrgan.cs"
if errorlevel 1 (
 echo.
 echo Compillation mistakes. Review messages above.
 pause
 exit /b 1
)
echo.
echo SAKI-1.0-Absolute_Cinema.exe generated.
echo For PDF: PUT pdfium.dll x64 from side EXE.
echo For AI: look README.txt (motor and models from Real-ESRGAN).
pause

