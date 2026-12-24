@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "SAKI_UNINSTALL_BAT=%~f0"
set "SAKI_UNINSTALL_EXE=%~dp0SAKI-1.0-Absolute_Cinema.exe"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if not exist "%PS%" goto fallback
"%PS%" -NoLogo -NoProfile -STA -WindowStyle Hidden -Command "$ErrorActionPreference='Stop'; $raw=[IO.File]::ReadAllText($env:SAKI_UNINSTALL_BAT,[Text.Encoding]::UTF8); $parts=[regex]::Split($raw,'(?m)^:SAKI_GUI_PAYLOAD\r?$'); if($parts.Count -ne 2){throw 'Invalid uninstaller script.'}; & ([scriptblock]::Create($parts[1]))"
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" (
    echo The graphical uninstaller could not complete. See any error messages above.
    pause
)
exit /b %RC%

:fallback
echo Windows PowerShell is unavailable. No changes were made.
pause
exit /b 1

:SAKI_GUI_PAYLOAD
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()
[System.Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
$exe = $env:SAKI_UNINSTALL_EXE
$title = 'SAKI | Uninstall'
$form = $null
try {
    if (-not [IO.File]::Exists($exe)) {
        throw 'SAKI-1.0-Absolute_Cinema.exe was not found. Place this BAT next to the SAKI executable.'
    }
    $form = New-Object System.Windows.Forms.Form
    $form.Text = $title
    $form.ClientSize = New-Object System.Drawing.Size(520, 365)
    $form.StartPosition = 'CenterScreen'
    $form.FormBorderStyle = 'FixedDialog'
    $form.MaximizeBox = $false
    $form.MinimizeBox = $false
    $form.AutoScaleMode = 'Font'
    $form.BackColor = [System.Drawing.Color]::White
    $form.Font = New-Object System.Drawing.Font('Segoe UI', 10)
    $form.Icon = [System.Drawing.Icon]::ExtractAssociatedIcon($exe)
    $magenta = [System.Drawing.Color]::FromArgb(161,21,72)

    $art = New-Object System.Windows.Forms.Label
    $art.Font = New-Object System.Drawing.Font('Consolas', 15)
    $art.ForeColor = $magenta
    $art.Text = @'
──────▄▀▄─────▄▀▄
─────▄█░░▀▀▀▀▀░░█▄
─▄▄──█░░░░░░░░░░░█──▄▄
█▄▄█─█░░▀░░┬░░▀░░█─█▄▄█
'@
    $art.AutoSize = $true
    $art.Top = 16
    $form.Controls.Add($art)
    $art.Left = [int](($form.ClientSize.Width - $art.PreferredWidth) / 2)

    $meow = New-Object System.Windows.Forms.Label
    $meow.SetBounds(20, 121, 480, 24)
    $meow.Text = 'meow meow'
    $meow.TextAlign = 'MiddleCenter'
    $meow.ForeColor = $magenta
    $form.Controls.Add($meow)

    $heading = New-Object System.Windows.Forms.Label
    $heading.SetBounds(20, 151, 480, 33)
    $heading.Font = New-Object System.Drawing.Font('Segoe UI', 15, [System.Drawing.FontStyle]::Bold)
    $heading.Text = 'SAKI | Absolute CINEMA!'
    $heading.TextAlign = 'MiddleCenter'
    $heading.ForeColor = $magenta
    $form.Controls.Add($heading)

    $question = New-Object System.Windows.Forms.Label
    $question.SetBounds(20, 191, 480, 48)
    $question.Text = 'Do you want to uninstall SAKI for the current Windows user?'
    $question.TextAlign = 'MiddleCenter'
    $form.Controls.Add($question)

    $details = New-Object System.Windows.Forms.Label
    $details.SetBounds(20, 240, 480, 56)
    $details.Text = "SAKI will be removed from the Windows context menu.`r`nAll files, photos and libraries will be kept."
    $details.TextAlign = 'MiddleCenter'
    $form.Controls.Add($details)

    $yes = New-Object System.Windows.Forms.Button
    $yes.SetBounds(130, 309, 120, 38)
    $yes.Text = 'YES'
    $yes.DialogResult = [System.Windows.Forms.DialogResult]::Yes
    $yes.FlatStyle = 'Flat'
    $yes.BackColor = $magenta
    $yes.ForeColor = [System.Drawing.Color]::White
    $yes.UseVisualStyleBackColor = $false
    $yes.FlatAppearance.BorderSize = 0
    $form.Controls.Add($yes)

    $no = New-Object System.Windows.Forms.Button
    $no.SetBounds(270, 309, 120, 38)
    $no.Text = 'NO'
    $no.DialogResult = [System.Windows.Forms.DialogResult]::No
    $form.Controls.Add($no)
    $form.CancelButton = $no
    $form.ActiveControl = $no
    $answer = $form.ShowDialog()
    if ($answer -eq [System.Windows.Forms.DialogResult]::Yes) {
        $process = Start-Process -FilePath $exe -ArgumentList '-uninstall' -WorkingDirectory ([IO.Path]::GetDirectoryName($exe)) -Wait -PassThru -ErrorAction Stop
        try {
            if ($process.ExitCode -ne 0) { throw ('SAKI returned exit code ' + $process.ExitCode + '.') }
        } finally { $process.Dispose() }
    }
    exit 0
} catch {
    [void][System.Windows.Forms.MessageBox]::Show($_.Exception.Message, $title, 'OK', 'Error')
    exit 1
} finally {
    if ($null -ne $form) { $form.Dispose() }
}
