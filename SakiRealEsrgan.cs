using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

// Super-resolucao REAL: usa o executavel externo Real-ESRGAN-ncnn-vulkan.
// Sem engine/modelos nao ocorre upscaling nem substituicao silenciosa por bicubico.
// Processamento em lote: salva PNGs novos, preservando TODOS os arquivos originais.
internal static class SakiRealEsrgan
{
    internal static void Executar(List<string> arquivos, int escala, bool anime)
    {
        if (arquivos == null || arquivos.Count == 0) return;
        if (escala != 2 && escala != 4) throw new ArgumentException("Escala nao suportada.");
        Engine engine = FindEngine(escala, anime);
        if (engine == null) return;
        ShowProgress(arquivos, engine);
    }

    sealed class Engine
    {
        internal string ferramenta, executavel, modelDir, modelo;
        internal int escala;
        internal bool anime;
    }

    static Engine FindEngine(int escala, bool anime)
    {
        string baseDir = Application.StartupPath;
        string ferramenta = Path.Combine(baseDir, "realesrgan-ncnn-vulkan");
        string executavel = Path.Combine(ferramenta, "realesrgan-ncnn-vulkan.exe");
        // Tambem aceita os arquivos do motor diretamente ao lado do SAKI.
        if (!File.Exists(executavel))
        {
            ferramenta = baseDir;
            executavel = Path.Combine(ferramenta, "realesrgan-ncnn-vulkan.exe");
        }
        string modelDir = Path.Combine(ferramenta, "models");
        string modelo = anime ? "realesrgan-x4plus-anime" : "realesrgan-x4plus";

        if (!File.Exists(executavel) || !File.Exists(Path.Combine(modelDir, modelo + ".param")) ||
            !File.Exists(Path.Combine(modelDir, modelo + ".bin")))
        {
            MessageBox.Show(
                "To use AI Resize, install Real-ESRGAN-ncnn-vulkan locally.\n\n" +
                "Place its EXE and 'models' folder in:\n" +
                Path.Combine(baseDir, "realesrgan-ncnn-vulkan") + "\n\n" +
                "Download (official):\nhttps://github.com/xinntao/Real-ESRGAN-ncnn-vulkan/releases\n\n" +
                "Missing engine or model: " + modelo + "\n\n" +
                "A Vulkan-capable graphics driver is required. Original images were not changed.",
                "SAKI | AI Resize", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return null;
        }
        return new Engine { ferramenta = ferramenta, executavel = executavel, modelDir = modelDir, modelo = modelo, escala = escala, anime = anime };
    }

    static void ShowProgress(List<string> arquivos, Engine engine)
    {
        Form progressForm = new Form {
            Text = "SAKI | AI Resize (Real-ESRGAN)", Width = 475, Height = 190,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
            MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        };
        Label status = new Label {
            Left = 18, Top = 15, Width = 420, Height = 45,
            Text = "Preparing AI upscale " + engine.escala + "x..."
        };
        ProgressBar bar = new ProgressBar { Left = 18, Top = 64, Width = 420, Height = 23,
            Minimum = 0, Maximum = 100, Value = 0 };
        Button cancel = new Button { Text = "Cancel", Left = 338, Top = 100, Width = 100, Height = 28 };
        progressForm.Controls.AddRange(new Control[] { status, bar, cancel });

        int completed = 0;
        List<string> failures = new List<string>();
        BackgroundWorker worker = new BackgroundWorker {
            WorkerReportsProgress = true, WorkerSupportsCancellation = true
        };
        cancel.Click += delegate {
            if (worker.IsBusy) {
                worker.CancelAsync();
                cancel.Enabled = false;
                status.Text = "Cancelling...";
            }
        };
        progressForm.FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if (worker.IsBusy) {
                worker.CancelAsync();
                cancel.Enabled = false;
                status.Text = "Waiting for the running upscale to stop...";
                e.Cancel = true;
            }
        };
        worker.DoWork += delegate(object sender, DoWorkEventArgs e) {
            ProcessBatch(arquivos, engine, worker, e, failures, ref completed);
        };
        worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e) {
            bar.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
            status.Text = e.UserState == null ? "Processing..." : e.UserState.ToString();
        };
        worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e) {
            progressForm.Close();
            string message = completed + " image(s) saved as new PNG files (originals kept).";
            if (e.Cancelled) message += "\n\nOperation cancelled.";
            if (e.Error != null) message += "\n\n" + e.Error.Message;
            Program.MostrarRelatorioLote("SAKI | AI Resize", message, failures);
        };
        progressForm.Shown += delegate { worker.RunWorkerAsync(); };
        try { progressForm.ShowDialog(); }
        finally { worker.Dispose(); progressForm.Dispose(); }
    }

    static void ProcessBatch(List<string> arquivos, Engine engine, BackgroundWorker worker, DoWorkEventArgs e, List<string> failures, ref int completed)
    {
        int processed = 0;
        foreach (string arquivo in arquivos)
        {
            string original = arquivo;
            if (worker.CancellationPending) { e.Cancel = true; return; }
            if (ProcessImage(ref original, engine, worker, failures)) completed++;
            if (worker.CancellationPending) { e.Cancel = true; return; }
            processed++;
            worker.ReportProgress((int)(processed * 100.0 / arquivos.Count),
                processed + " / " + arquivos.Count + " — " + Path.GetFileName(original));
        }
    }

    static bool ProcessImage(ref string original, Engine engine, BackgroundWorker worker, List<string> failures)
    {
        string pastaTrabalho = null;
        try {
            original = Path.GetFullPath(original);
            if (!File.Exists(original)) throw new FileNotFoundException("Input not found", original);
            string ext = Path.GetExtension(original).ToLowerInvariant();
            string entrada = original;
            string dir = Path.GetDirectoryName(original);
            string suffix = engine.anime ? "anime" : "photo";
            string name = Path.GetFileNameWithoutExtension(original) + "_SR" + engine.escala + "x_" + suffix;
            string destino = Path.Combine(dir, name + ".png");

            // A saida provisoria fica no mesmo volume que o destino final.
            pastaTrabalho = Path.Combine(dir, ".saki-ai-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pastaTrabalho);
            string saida = Path.Combine(pastaTrabalho, "output.png");
            bool formatoNativo = ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".webp";
            int expectedW, expectedH;
            using (Image img = Program.CarregarImagem(original)) {
                expectedW = checked(img.Width * engine.escala);
                expectedH = checked(img.Height * engine.escala);
                if (!formatoNativo) {
                    entrada = Path.Combine(pastaTrabalho, "input.png");
                    using (Bitmap bmp = new Bitmap(img)) bmp.Save(entrada, ImageFormat.Png);
                }
            }
            if (worker.CancellationPending) return false;

            if (!RunEngine(entrada, saida, engine, worker, original, failures)) return false;
            Program.ValidarImagemConversao(saida, ImageFormat.Png, false, expectedW, expectedH);
            if (worker.CancellationPending) return false;
            Program.MoverConversaoSemSobrescrever(saida, destino);
            return true;
        }
        catch (Exception ex) { failures.Add(original + ": " + ex.Message); return false; }
        finally {
            // Nunca remover o original nem um destino definitivo durante a limpeza.
            if (pastaTrabalho != null && Directory.Exists(pastaTrabalho)) {
                try { Directory.Delete(pastaTrabalho, true); }
                catch (Exception ex) { failures.Add(pastaTrabalho + ": Temporary cleanup failed: " + ex.Message); }
            }
        }
    }

    static bool RunEngine(string entrada, string saida, Engine engine, BackgroundWorker worker, string original, List<string> failures)
    {
        string args = "-i \"" + entrada + "\" -o \"" + saida + "\" -n " + engine.modelo +
                      " -s " + engine.escala + " -m \"" + engine.modelDir + "\" -f png";
        ProcessStartInfo psi = new ProcessStartInfo {
            FileName = engine.executavel, Arguments = args, WorkingDirectory = engine.ferramenta,
            UseShellExecute = false, CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardError = true
        };
        StringBuilder diagnostic = new StringBuilder();
        using (Process p = new Process()) {
            p.StartInfo = psi;
            p.ErrorDataReceived += delegate(object proc, DataReceivedEventArgs line) {
                if (string.IsNullOrEmpty(line.Data)) return;
                diagnostic.AppendLine(line.Data);
                if (diagnostic.Length > 4000) diagnostic.Remove(0, diagnostic.Length - 4000);
            };
            if (!p.Start()) throw new InvalidOperationException("Could not launch Real-ESRGAN.");
            p.BeginErrorReadLine();
            WaitForEngine(p, worker, original, failures);
            // Wait for the asynchronous stderr reader to finish as well.
            p.WaitForExit();
            if (worker.CancellationPending) return false;
            if (p.ExitCode != 0)
                throw new InvalidOperationException("Real-ESRGAN exit code: " + p.ExitCode + "\r\n" + diagnostic.ToString().Trim());
        }
        return true;
    }

    static void WaitForEngine(Process p, BackgroundWorker worker, string original, List<string> failures)
    {
        bool cancellationRequested = false;
        while (!p.WaitForExit(250)) {
            if (worker.CancellationPending && !cancellationRequested) {
                cancellationRequested = true;
                try { p.Kill(); }
                catch (InvalidOperationException ex) {
                    if (!p.HasExited) failures.Add(original + ": Cancellation failed: " + ex.Message);
                }
                catch (Win32Exception ex) {
                    if (!p.HasExited) failures.Add(original + ": Cancellation failed: " + ex.Message);
                }
            }
        }
    }
}
