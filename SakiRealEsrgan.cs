using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

// Super-resolucao real via Real-ESRGAN-ncnn-vulkan: sem motor/modelos nao ha upscaling nem fallback bicubico.
internal static class SakiRealEsrgan
{
    internal static void Executar(List<string> arquivos, int escala, bool anime)
    {
        if (arquivos == null || arquivos.Count == 0) return;
        if (escala != 2 && escala != 4) throw new ArgumentException("Escala nao suportada.");

        RealEsrganEngine engine = RealEsrganEngine.Localizar(anime);
        if (!engine.Completo)
        {
            MessageBox.Show(engine.MensagemAusente(), "SAKI | AI Resize", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using (RealEsrganDialog dialog = new RealEsrganDialog(arquivos, engine, escala))
            dialog.ShowDialog();
    }
}

internal sealed class RealEsrganEngine
{
    const string NomeExecutavel = "realesrgan-ncnn-vulkan.exe";

    public string Pasta, Executavel, PastaModelos, Modelo;
    public bool Anime;

    public static RealEsrganEngine Localizar(bool anime)
    {
        string pasta = Path.Combine(Application.StartupPath, "realesrgan-ncnn-vulkan");
        // Tambem aceita os arquivos do motor diretamente ao lado do SAKI.
        if (!File.Exists(Path.Combine(pasta, NomeExecutavel))) pasta = Application.StartupPath;
        return new RealEsrganEngine {
            Pasta = pasta,
            Executavel = Path.Combine(pasta, NomeExecutavel),
            PastaModelos = Path.Combine(pasta, "models"),
            Modelo = anime ? "realesrgan-x4plus-anime" : "realesrgan-x4plus",
            Anime = anime
        };
    }

    public bool Completo
    {
        get
        {
            return File.Exists(Executavel)
                && File.Exists(Path.Combine(PastaModelos, Modelo + ".param"))
                && File.Exists(Path.Combine(PastaModelos, Modelo + ".bin"));
        }
    }

    public string MensagemAusente()
    {
        return "To use AI Resize, install Real-ESRGAN-ncnn-vulkan locally.\n\n" +
            "Place its EXE and 'models' folder in:\n" +
            Path.Combine(Application.StartupPath, "realesrgan-ncnn-vulkan") + "\n\n" +
            "Download (official):\nhttps://github.com/xinntao/Real-ESRGAN-ncnn-vulkan/releases\n\n" +
            "Missing engine or model: " + Modelo + "\n\n" +
            "A Vulkan-capable graphics driver is required. Original images were not changed.";
    }
}

internal sealed class RealEsrganDialog : Form
{
    readonly List<string> arquivos;
    readonly RealEsrganEngine engine;
    readonly int escala;
    readonly Label status;
    readonly ProgressBar bar;
    readonly Button cancel;
    readonly BackgroundWorker worker;
    readonly List<string> failures = new List<string>();
    int completed;

    public RealEsrganDialog(List<string> arquivos, RealEsrganEngine engine, int escala)
    {
        this.arquivos = arquivos;
        this.engine = engine;
        this.escala = escala;

        Text = "SAKI | AI Resize (Real-ESRGAN)";
        Width = 475;
        Height = 190;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9f);

        status = new Label { Left = 18, Top = 15, Width = 420, Height = 45, Text = "Preparing AI upscale " + escala + "x..." };
        bar = new ProgressBar { Left = 18, Top = 64, Width = 420, Height = 23, Minimum = 0, Maximum = 100, Value = 0 };
        cancel = new Button { Text = "Cancel", Left = 338, Top = 100, Width = 100, Height = 28 };
        cancel.Click += delegate { PedirCancelamento("Cancelling..."); };
        Controls.AddRange(new Control[] { status, bar, cancel });

        worker = new BackgroundWorker { WorkerReportsProgress = true, WorkerSupportsCancellation = true };
        worker.DoWork += ProcessarLote;
        worker.ProgressChanged += AtualizarProgresso;
        worker.RunWorkerCompleted += ConcluirLote;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        worker.RunWorkerAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!worker.IsBusy) return;
        PedirCancelamento("Waiting for the running upscale to stop...");
        e.Cancel = true;
    }

    void PedirCancelamento(string mensagem)
    {
        if (!worker.IsBusy) return;
        worker.CancelAsync();
        cancel.Enabled = false;
        status.Text = mensagem;
    }

    void ProcessarLote(object sender, DoWorkEventArgs e)
    {
        int feitos = 0;
        foreach (string original in arquivos)
        {
            if (worker.CancellationPending || !ProcessarArquivo(original))
            {
                e.Cancel = true;
                return;
            }
            feitos++;
            worker.ReportProgress((int)(feitos * 100.0 / arquivos.Count),
                feitos + " / " + arquivos.Count + " — " + Path.GetFileName(original));
        }
    }

    // Retorna false quando o usuario cancelou durante a execucao do motor.
    bool ProcessarArquivo(string original)
    {
        string temporario = null;
        string destino = null;
        bool sucesso = false;
        try
        {
            if (!File.Exists(original)) throw new FileNotFoundException("Input not found", original);
            string entrada = PrepararEntrada(original, out temporario);
            destino = ProximoDestino(original);
            if (!ExecutarMotor(entrada, destino)) return false;
            if (!File.Exists(destino) || new FileInfo(destino).Length == 0)
                throw new IOException("AI tool did not produce a valid output file.");
            completed++;
            sucesso = true;
        }
        catch (Exception ex) { failures.Add(Path.GetFileName(original) + ": " + ex.Message); }
        finally
        {
            if (temporario != null) Program.TentarExcluirArquivo(temporario);
            if (!sucesso && destino != null) Program.TentarExcluirArquivo(destino);
        }
        return true;
    }

    // O motor NCNN aceita JPG/PNG/WEBP; os demais formatos sao convertidos para PNG.
    static string PrepararEntrada(string original, out string temporario)
    {
        temporario = null;
        string ext = Path.GetExtension(original).ToLowerInvariant();
        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".webp") return original;

        temporario = Path.Combine(Path.GetTempPath(), "SAKI_AI_" + Guid.NewGuid().ToString("N") + ".png");
        using (Image img = Program.CarregarImagem(original))
        using (Bitmap bmp = new Bitmap(img))
            bmp.Save(temporario, ImageFormat.Png);
        return temporario;
    }

    string ProximoDestino(string original)
    {
        string dir = Path.GetDirectoryName(original);
        string name = Path.GetFileNameWithoutExtension(original) + "_SR" + escala + "x_" + (engine.Anime ? "anime" : "photo");
        string destino = Path.Combine(dir, name + ".png");
        for (int n = 2; File.Exists(destino); n++)
            destino = Path.Combine(dir, name + "_" + n + ".png");
        return destino;
    }

    // Retorna false quando o processo foi interrompido por cancelamento.
    bool ExecutarMotor(string entrada, string destino)
    {
        string args = "-i \"" + entrada + "\" -o \"" + destino + "\" -n " + engine.Modelo +
                      " -s " + escala + " -m \"" + engine.PastaModelos + "\" -f png";
        ProcessStartInfo psi = new ProcessStartInfo {
            FileName = engine.Executavel, Arguments = args, WorkingDirectory = engine.Pasta,
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        using (Process p = new Process())
        {
            p.StartInfo = psi;
            if (!p.Start()) throw new InvalidOperationException("Could not launch Real-ESRGAN.");
            if (!AguardarProcesso(p)) return false;
            if (p.ExitCode != 0) throw new InvalidOperationException("Real-ESRGAN exit code: " + p.ExitCode);
        }
        return true;
    }

    bool AguardarProcesso(Process p)
    {
        while (!p.WaitForExit(250))
        {
            if (!worker.CancellationPending) continue;
            EncerrarProcesso(p);
            return false;
        }
        return true;
    }

    static bool EncerrarProcesso(Process p)
    {
        try { p.Kill(); p.WaitForExit(); return true; }
        catch (InvalidOperationException) { return false; }
        catch (Win32Exception) { return false; }
    }

    void AtualizarProgresso(object sender, ProgressChangedEventArgs e)
    {
        bar.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
        status.Text = e.UserState == null ? "Processing..." : e.UserState.ToString();
    }

    void ConcluirLote(object sender, RunWorkerCompletedEventArgs e)
    {
        Close();
        string message = completed + " image(s) saved as new PNG files (originals kept).";
        if (e.Cancelled) message += "\n\nOperation cancelled.";
        if (e.Error != null) message += "\n\n" + e.Error.Message;
        if (failures.Count > 0)
        {
            message += "\n\nFailed: " + failures.Count;
            foreach (string failure in failures.GetRange(0, Math.Min(4, failures.Count)))
                message += "\n" + failure;
        }
        MessageBox.Show(message, "SAKI | AI Resize", MessageBoxButtons.OK,
            failures.Count == 0 && e.Error == null ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }
}
