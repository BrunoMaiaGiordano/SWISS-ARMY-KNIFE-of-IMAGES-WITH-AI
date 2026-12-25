@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
title SAKI - Build / Compilar
set "ERRORLEVEL="
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "APP=SAKI-1.0-Absolute_Cinema.exe"
set "SRC=%CD%\SOURCE"
set "ART=%CD%\Resources"
set "BIN=%CD%"
set "LOCALE="
set "JOB="
set "MISSING="
set "ASK=1"
set "RESULT=1"

if not exist "%BIN%\MetadataExtractor.dll" if not exist "%BIN%\XmpCore.dll" if exist "..\MetadataExtractor.dll" if exist "..\XmpCore.dll" for %%D in ("..") do set "BIN=%%~fD"
if /i "%~1"=="en" set "LOCALE=English"
if /i "%~1"=="pt" set "LOCALE=Portuguese"
if /i "%~1"=="pt-br" set "LOCALE=Portuguese"
if /i "%~1"=="/noinstall" set "ASK=0"
if not "%~1"=="" if not defined LOCALE if "%ASK%"=="1" goto usage
if not "%~2"=="" if /i not "%~2"=="/noinstall" goto usage
if not "%~3"=="" goto usage
if /i "%~2"=="/noinstall" set "ASK=0"

if not exist "%CSC%" goto nocsc
rem Read the existing folders. Never move the user's sources or images.
set "COVER=%ART%\SAKI_InstallerArt.jpg"
if not exist "%COVER%" set "COVER=%CD%\SAKI_InstallerArt.JPG"
if not exist "%COVER%" if exist "%ART%\SAKI_InstallerArt(1).jpg" set "COVER=%ART%\SAKI_InstallerArt(1).jpg"
if not exist "%COVER%" if exist "%CD%\SAKI_InstallerArt(1).jpg" set "COVER=%CD%\SAKI_InstallerArt(1).jpg"
for %%F in (SAKI.cs AbsoluteCinema.cs SakiRealEsrgan.cs PdfiumViewer.cs) do if not exist "%SRC%\%%F" (
    echo Missing source / Fonte ausente - "%SRC%\%%F"
    set "MISSING=1"
)
for %%F in (SAKI_CinemaLogo.png SAKI_LensPanel.png) do if not exist "%ART%\%%F" (
    echo Missing image / Imagem ausente - "%ART%\%%F"
    set "MISSING=1"
)
if not exist "%COVER%" (
    echo Missing image / Imagem ausente - "%ART%\SAKI_InstallerArt.jpg"
    echo Also checked / Tambem verificado - "%CD%\SAKI_InstallerArt.JPG"
    set "MISSING=1"
)
for %%F in (MetadataExtractor.dll XmpCore.dll) do if not exist "%BIN%\%%F" (
    echo Missing DLL / DLL ausente - "%BIN%\%%F"
    set "MISSING=1"
)
if defined MISSING goto cleanup

rem Build into a new staging folder on the same drive as the final executable.
set "STAGE=%BIN%\SAKI-Build-%RANDOM%-%RANDOM%-%RANDOM%"
mkdir "%STAGE%" 2>nul || goto nowrite
set "JOB=%STAGE%"
if defined LOCALE if "%ASK%"=="0" goto build

rem Only the WinForms code below the end of the batch runs in this helper.
> "%JOB%\Dialog.cs" echo #if false
>>"%JOB%\Dialog.cs" type "%~f0"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 ^
 /out:"%JOB%\Dialog.exe" /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "%JOB%\Dialog.cs"
if errorlevel 1 goto dialogerror
if not exist "%JOB%\Dialog.exe" goto dialogerror
if defined LOCALE goto build
"%JOB%\Dialog.exe"
set "ANSWER=%ERRORLEVEL%"
if "%ANSWER%"=="0" goto done
if "%ANSWER%"=="20" set "LOCALE=English"
if "%ANSWER%"=="10" set "LOCALE=Portuguese"
if not defined LOCALE goto dialogerror

:build
if not exist "%SRC%\%LOCALE%.cs" goto nolanguage
if "%LOCALE%"=="English" echo Building SAKI in English...
if "%LOCALE%"=="Portuguese" echo Compilando o SAKI em portugues do Brasil...
set "ICONARG="
if exist "%ART%\icon.ico" set ICONARG=/win32icon:"%ART%\icon.ico"
if exist "%CD%\icon.ico" set ICONARG=/win32icon:"%CD%\icon.ico"
if exist "%BIN%\icon.ico" set ICONARG=/win32icon:"%BIN%\icon.ico"
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 %ICONARG% ^
 /out:"%JOB%\%APP%" /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
 /r:"%BIN%\MetadataExtractor.dll" /r:"%BIN%\XmpCore.dll" ^
 /resource:"%COVER%",SAKI.InstallerArt ^
 /resource:"%ART%\SAKI_CinemaLogo.png",SAKI.CinemaLogo ^
 /resource:"%ART%\SAKI_LensPanel.png",SAKI.LensPanel ^
 "%SRC%\SAKI.cs" "%SRC%\AbsoluteCinema.cs" "%SRC%\SakiRealEsrgan.cs" "%SRC%\PdfiumViewer.cs" "%SRC%\%LOCALE%.cs"
if errorlevel 1 goto buildfail
if not exist "%JOB%\%APP%" goto buildfail
if exist "%BIN%\%APP%\" goto movefail
move /y "%JOB%\%APP%" "%BIN%\%APP%" >nul
if errorlevel 1 goto movefail
if exist "%JOB%\%APP%" goto movefail
if not exist "%BIN%\%APP%" goto movefail
echo OK - "%BIN%\%APP%"
if "%ASK%"=="0" goto done

rem Only Finish with the checkbox selected returns 30. Closing never runs setup.
"%JOB%\Dialog.exe" "%LOCALE%" "%APP%"
set "ANSWER=%ERRORLEVEL%"
if "%ANSWER%"=="0" goto done
if not "%ANSWER%"=="30" goto dialogerror
ver >nul
start "" /d "%BIN%" "%BIN%\%APP%"
if errorlevel 1 goto starterror
:done
set "RESULT=0"
goto cleanup

:usage
echo Usage / Uso - "%~nx0" [en^|pt] [/noinstall]
goto cleanup
:nocsc
echo Missing .NET Framework x64 compiler / Compilador .NET Framework x64 ausente - "%CSC%"
goto cleanup
:nowrite
echo Cannot create folder / Nao foi possivel criar a pasta - "%STAGE%"
goto cleanup
:dialogerror
echo Dialog unavailable / Janela indisponivel. "%~nx0" en /noinstall
goto cleanup
:nolanguage
echo Missing source / Fonte ausente - "%SRC%\%LOCALE%.cs"
goto cleanup
:buildfail
echo Build failed. / Falha na compilacao.
goto cleanup
:movefail
echo Close SAKI and check write access. / Feche o SAKI e confira a permissao de escrita.
echo "%BIN%\%APP%"
goto cleanup
:starterror
echo Open the installer manually. / Abra o instalador manualmente.
echo "%BIN%\%APP%"
:cleanup
if defined JOB (
    if exist "%JOB%\Dialog.cs" del /q "%JOB%\Dialog.cs" >nul 2>nul
    if exist "%JOB%\Dialog.exe" del /q "%JOB%\Dialog.exe" >nul 2>nul
    if exist "%JOB%\%APP%" del /q "%JOB%\%APP%" >nul 2>nul
    rd "%JOB%" 2>nul
)
popd
if not "%RESULT%"=="0" if "%~1"=="" pause
exit /b %RESULT%
#endif
using System;
using System.Drawing;
using System.Windows.Forms;

internal static class BuildDialog
{
    static readonly Color Accent = Color.FromArgb(183, 0, 88);

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var font = new Font("Segoe UI", 10F))
        using (var title = new Font("Segoe UI", 15F, FontStyle.Bold))
        using (var form = new Form())
        {
            form.Text = "SAKI | Absolute CINEMA!";
            form.StartPosition = FormStartPosition.CenterScreen;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.MaximizeBox = form.MinimizeBox = form.ShowIcon = false;
            form.AutoScaleDimensions = new SizeF(96F, 96F);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Font = font;
            form.ForeColor = Color.FromArgb(42, 36, 40);
            form.BackColor = Color.White;
            form.ClientSize = new Size(468, 212);
            form.KeyPreview = true;
            form.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Escape) form.DialogResult = DialogResult.Cancel;
            };
            if (args.Length == 0)
            {
                Heading(form, title, "Choose a language", "Escolha o idioma do SAKI");
                var en = Action(form, "&English", 22, 94, 204, DialogResult.Yes, true);
                Action(form, "&Portugu\u00eas (Brasil)", 242, 94, 204, DialogResult.No, false);
                form.CancelButton = Action(form, "Cancel / Cancelar", 280, 152, 166, DialogResult.Cancel, false);
                form.AcceptButton = en;
                form.ActiveControl = en;
                return LanguageCode(form.ShowDialog());
            }
            if (args.Length != 2 || (args[0] != "English" && args[0] != "Portuguese")) return 2;
            bool pt = args[0] == "Portuguese";
            Heading(form, title, pt ? "Compila\u00e7\u00e3o conclu\u00edda" : "Build complete", args[1]);
            var run = new CheckBox {
                Text = pt ? "&Abrir o instalador" : "&Open installer",
                Bounds = new Rectangle(25, 91, 415, 36),
                Checked = false, TabIndex = 0, UseVisualStyleBackColor = true
            };
            form.Controls.Add(run);
            var finish = Action(form, pt ? "&Concluir" : "&Finish", 280, 150, 166, DialogResult.OK, true);
            form.AcceptButton = finish;
            form.ActiveControl = run;
            DialogResult result = form.ShowDialog();
            return FinishCode(result, run.Checked);
        }
    }

    internal static int FinishCode(DialogResult result, bool run)
    {
        return result == DialogResult.OK && run ? 30 : 0;
    }

    internal static int LanguageCode(DialogResult result)
    {
        return result == DialogResult.Yes ? 20 : result == DialogResult.No ? 10 : 0;
    }

    static void Heading(Form form, Font title, string caption, string detail)
    {
        form.Controls.Add(new Label { Text = caption, Font = title, ForeColor = Accent,
            Bounds = new Rectangle(19, 15, 430, 35) });
        form.Controls.Add(new Label { Text = detail, UseMnemonic = false,
            Bounds = new Rectangle(22, 53, 425, 29) });
    }

    static Button Action(Form form, string label, int x, int y, int width, DialogResult result, bool primary)
    {
        var button = new Button { Text = label, DialogResult = result, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Accent,
            Bounds = new Rectangle(x, y, width, 40), TabIndex = form.Controls.Count };
        button.FlatAppearance.BorderColor = Accent;
        form.Controls.Add(button);
        return button;
    }
}
