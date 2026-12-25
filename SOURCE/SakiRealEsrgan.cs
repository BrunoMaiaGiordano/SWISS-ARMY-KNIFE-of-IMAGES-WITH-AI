// The external Real-ESRGAN engine creates PNG copies and preserves the originals.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

internal sealed class SakiRealEsrgan
{
    readonly int escala;
    readonly bool anime;
    readonly string ferramenta;
    readonly string executavel;
    readonly string modelDir;
    readonly string modelo;
    readonly List<string> failures = new List<string>();
    int completed;

    SakiRealEsrgan(int escala, bool anime)
    {
        this.escala = escala;
        this.anime = anime;
        string baseDir = Application.StartupPath;
        ferramenta = Path.Combine(baseDir, "realesrgan-ncnn-vulkan");
        executavel = Path.Combine(ferramenta, "realesrgan-ncnn-vulkan.exe");
        if (!File.Exists(executavel))
        {
            ferramenta = baseDir;
            executavel = Path.Combine(ferramenta, "realesrgan-ncnn-vulkan.exe");
        }
        modelDir = Path.Combine(ferramenta, "models");
        modelo = anime ? "realesrgan-x4plus-anime" : "realesrgan-x4plus";
    }

    internal static void Executar(List<string> arquivos, int escala, bool anime)
    {
        if (arquivos == null || arquivos.Count == 0) return;
        if (escala != 2 && escala != 4) throw new ArgumentException(SakiText.UnsupportedScale);
        var motor = new SakiRealEsrgan(escala, anime);
        if (motor.Disponivel()) motor.MostrarProgresso(arquivos);
    }

    bool Disponivel()
    {
        if (!File.Exists(executavel) || !File.Exists(Path.Combine(modelDir, modelo + ".param")) ||
            !File.Exists(Path.Combine(modelDir, modelo + ".bin")))
        {
            MessageBox.Show(
                SakiText.ToUseAiResizeInstallReal +
                SakiText.PlaceItsExeAndModelsFolder +
                Path.Combine(Application.StartupPath, "realesrgan-ncnn-vulkan") + "\n\n" +
                SakiText.DownloadOfficialHttpsGithubComXinntao +
                SakiText.MissingEngineOrModel + modelo + "\n\n" +
                SakiText.AVulkanCapableGraphicsDriverIs,
                SakiText.SakiAiResize, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        return true;
    }

    void MostrarProgresso(List<string> arquivos)
    {
        Form progressForm = new SakiWindow {
            Text = "SAKI | AI Resize (Real-ESRGAN)", Width = 475, Height = 190,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
            MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        };
        Label status = new Label {
            Left = 18, Top = 15, Width = 420, Height = 45,
            Text = SakiText.PreparingAiUpscale + escala + "x..."
        };
        ProgressBar bar = new ProgressBar { Left = 18, Top = 64, Width = 420, Height = 23,
            Minimum = 0, Maximum = 100, Value = 0 };
        Button cancel = new Button { Text = SakiText.Cancel, Left = 338, Top = 100, Width = 100, Height = 28 };
        progressForm.Controls.AddRange(new Control[] { status, bar, cancel });

        BackgroundWorker worker = new BackgroundWorker {
            WorkerReportsProgress = true, WorkerSupportsCancellation = true
        };
        cancel.Click += delegate {
            if (worker.IsBusy) {
                worker.CancelAsync();
                cancel.Enabled = false;
                status.Text = SakiText.Cancelling;
            }
        };
        progressForm.FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (worker.IsBusy) {
                worker.CancelAsync();
                cancel.Enabled = false;
                status.Text = SakiText.WaitingForTheRunningUpscaleTo;
                e.Cancel = true;
            }
        };
        worker.DoWork += delegate(object sender, DoWorkEventArgs e) {
            int processed = 0;
            foreach (string original in arquivos) {
                if (worker.CancellationPending || !ProcessarImagem(original, worker)) {
                    e.Cancel = true;
                    return;
                }
                processed++;
                worker.ReportProgress((int)(processed * 100.0 / arquivos.Count),
                    processed + " / " + arquivos.Count + " — " + Path.GetFileName(original));
            }
        };
        worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e) {
            bar.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
            status.Text = e.UserState == null ? SakiText.Processing2 : e.UserState.ToString();
        };
        worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e) {
            progressForm.Close();
            var message = new StringBuilder().Append(completed).Append(SakiText.ImageSSavedAsNewPng);
            if (e.Cancelled) message.Append(SakiText.OperationCancelled);
            if (e.Error != null) message.Append("\n\n").Append(e.Error.Message);
            if (failures.Count > 0) {
                message.Append(SakiText.Failed2).Append(failures.Count);
                for (int i = 0; i < Math.Min(4, failures.Count); i++) message.Append('\n').Append(failures[i]);
            }
            MessageBox.Show(message.ToString(), SakiText.SakiAiResize, MessageBoxButtons.OK,
                failures.Count == 0 && e.Error == null ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };
        progressForm.Shown += delegate { worker.RunWorkerAsync(); };
        try { progressForm.ShowDialog(); }
        finally { worker.Dispose(); progressForm.Dispose(); }
    }

    bool ProcessarImagem(string original, BackgroundWorker worker)
    {
        string temporario = null;
        string stage = null;
        try {
            if (!File.Exists(original)) throw new FileNotFoundException(SakiText.InputNotFound, original);
            string ext = Path.GetExtension(original).ToLowerInvariant();
            string entrada = original;
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".webp") {
                temporario = Path.Combine(Path.GetTempPath(), "SAKI_AI_" + Guid.NewGuid().ToString("N") + ".png");
                using (Image img = SakiImageIO.CarregarImagem(original)) {
                    using (Bitmap bmp = new Bitmap(img)) bmp.Save(temporario, ImageFormat.Png);
                }
                entrada = temporario;
            }
            string baseName = Path.GetFileNameWithoutExtension(original);
            string suffix = anime ? "anime" : "photo";
            string dir = Path.GetDirectoryName(original);
            string name = baseName + "_SR" + escala + "x_" + suffix;
            string destino = Path.Combine(dir, name + ".png");
            // Reserve a private output before starting the external engine.
            string pending = Path.Combine(dir, ".saki-" + Guid.NewGuid().ToString("N") + ".png");
            using (var reservation = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stage = pending;
            string args = "-i \"" + entrada + "\" -o \"" + stage + "\" -n " + modelo +
                          " -s " + escala + " -m \"" + modelDir + "\" -f png";
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = executavel, Arguments = args, WorkingDirectory = ferramenta,
                UseShellExecute = false, CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            if (!IniciarMotor(psi, worker)) return false;
            if (worker.CancellationPending) return false;
            if (!File.Exists(stage) || new FileInfo(stage).Length == 0)
                throw new IOException(SakiText.AiToolDidNotProduceA);
            SakiOutput.MoverConversaoSemSobrescrever(stage, destino);
            stage = null;
            completed++;
        }
        catch (Exception ex) { failures.Add(Path.GetFileName(original) + ": " + ex.Message); }
        finally {
            SakiOutput.LimparTemporario(temporario, failures);
            SakiOutput.LimparTemporario(stage, failures);
        }
        return true;
    }

    bool IniciarMotor(ProcessStartInfo psi, BackgroundWorker worker)
    {
        using (Process p = new Process()) {
            p.StartInfo = psi;
            if (!p.Start()) throw new InvalidOperationException(SakiText.CouldNotLaunchRealEsrgan);
            while (!p.WaitForExit(250)) {
                if (worker.CancellationPending) {
                    try { p.Kill(); }
                    catch (Exception ex) { failures.Add(ex.Message); }
                    try { p.WaitForExit(); }
                    catch (Exception ex) { failures.Add(ex.Message); }
                    return false;
                }
            }
            if (p.ExitCode != 0) throw new InvalidOperationException(SakiText.RealEsrganExitCode + p.ExitCode);
            return true;
        }
    }
}
