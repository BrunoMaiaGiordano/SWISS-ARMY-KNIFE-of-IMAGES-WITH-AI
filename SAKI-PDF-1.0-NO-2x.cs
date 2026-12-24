using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;

// Reuse the executable icon for every SAKI-owned Windows Forms window.
// Keep the shared icon alive for the lifetime of the process.
class SakiWindow : Form
{
    static readonly Icon ApplicationIcon = LoadApplicationIcon();

    internal SakiWindow()
    {
        if (ApplicationIcon != null) Icon = ApplicationIcon;
    }

    static Icon LoadApplicationIcon()
    {
        try { return System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning("SAKI window icon: " + ex.Message);
            return null;
        }
    }
}

class Program
{
    static string[] extensoes = { "jpg", "jpeg", "jfif", "png", "gif", "bmp", "webp", "heic", "heif", "avif" };
    static string baseMenuPath = @"Software\Classes\SystemFileAssociations\.{0}\Shell\CaniveteImagens";
    static string registryUninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CaniveteSuicoImagens";

    [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern UIntPtr WebPEncodeBGRA(IntPtr bgra, int width, int height, int stride, float quality_factor, out IntPtr output);

    [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr WebPDecodeBGRA(IntPtr data, UIntPtr data_size, out int width, out int height);

    [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void WebPFree(IntPtr ptr);

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Length > 0)
        {
            ProcessarComando(args);
            return;
        }

        ExecutarInstalador();
    }

    static void ExecutarInstalador()
    {
        string exePath = Application.ExecutablePath;

        List<string> avisosInstalacao = new List<string>();
        // Imagem embutida como recurso no EXE: nao necessita de arquivo separado na instalacao.
        Form installForm = new Form {
            Text = "SAKI | Local Installer",
            ClientSize = new Size(692, 366),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White,
            Font = new Font("Segoe UI", 9f),
            AutoScaleMode = AutoScaleMode.Font
        };
        try { installForm.Icon = Icon.ExtractAssociatedIcon(exePath); }
        catch (Exception ex) { avisosInstalacao.Add("Installer icon: " + ex.Message); }

        PictureBox artwork = new PictureBox {
            Left = 16, Top = 16, Width = 224, Height = 332,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Black,
            BorderStyle = BorderStyle.None
        };
        try {
            using (Stream asset = Assembly.GetExecutingAssembly().GetManifestResourceStream("SAKI.InstallerArt")) {
                if (asset != null) {
                    using (Image source = Image.FromStream(asset)) artwork.Image = new Bitmap(source);
                }
            }
        } catch (Exception ex) { avisosInstalacao.Add("Installer artwork: " + ex.Message); }

        ConfigurarControlesInstalador(installForm, artwork);

        DialogResult result;
        try { result = installForm.ShowDialog(); }
        finally {
            if (artwork.Image != null) artwork.Image.Dispose();
            installForm.Dispose();
        }
        FinalizarInstalacao(result, avisosInstalacao);
    }

    static void ConfigurarControlesInstalador(Form installForm, PictureBox artwork)
    {
        Label heading = new Label {
            Text = "SAKI-1.0 | Absolute CINEMA!", Left = 266, Top = 28, Width = 410, Height = 49,
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            ForeColor = Color.FromArgb(161, 21, 72)
        };
        Label subtitle = new Label {
            Text = "Swiss Army Knife of Images", Left = 269, Top = 86,
            Width = 388, Height = 28,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(85, 26, 47)
        };
        Label tagline = new Label {
            Text = "Batch-edit photos, including RAW: do with us what you already do with others.", Left = 269, Top = 111,
            Width = 390, Height = 40,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Color.FromArgb(92, 78, 90)
        };
        Label prompt = new Label {
            Text = "Install SAKI for the current Windows user?", Left = 268, Top = 150,
            Width = 392, Height = 40,
            Font = new Font("Segoe UI", 10f), ForeColor = Color.FromArgb(40, 35, 40)
        };
        Label scope = new Label {
            Text = "Local setup  |  No administrator privileges required\nAdds tools to the Windows Explorer context menu.",
            Left = 269, Top = 198, Width = 390, Height = 52,
            ForeColor = Color.FromArgb(100, 91, 100)
        };
        Label author = new Label {
            Text = "Created by Bruno Maia Giordano", Left = 269, Top = 324,
            Width = 375, Height = 22, ForeColor = Color.FromArgb(110, 104, 110),
            Font = new Font("Segoe UI", 8f)
        };
        Button btnInstall = new Button {
            Text = "Install", Left = 382, Top = 264, Width = 129, Height = 39,
            BackColor = Color.FromArgb(192, 30, 83), ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Yes
        };
        btnInstall.FlatAppearance.BorderSize = 0;
        Button btnCancel = new Button {
            Text = "Cancel", Left = 525, Top = 264, Width = 129, Height = 39,
            DialogResult = DialogResult.No
        };
        installForm.Controls.AddRange(new Control[] {
            artwork, heading, subtitle, prompt, scope, author, btnInstall, btnCancel
        });
        installForm.AcceptButton = btnInstall;
        installForm.CancelButton = btnCancel;
    }

    static void FinalizarInstalacao(DialogResult result, List<string> avisosInstalacao)
    {
        if (result == DialogResult.Yes)
        {
            try
            {
                InstalarCaniveteLocal(avisosInstalacao);
                MostrarRelatorioLote("SAKI | Installation", avisosInstalacao.Count == 0
                    ? "Swiss Army Knife successfully installed!"
                    : "Installation completed with warnings. Review the details below.", avisosInstalacao);
            }
            catch (Exception ex)
            {
                avisosInstalacao.Add("Installation error: " + ex.Message);
                MostrarRelatorioLote("SAKI | Installation", "Installation failed and may be incomplete.", avisosInstalacao);
            }
        }
    }

    static void InstalarCaniveteLocal(List<string> avisos)
    {
        string exePath = Application.ExecutablePath;

        try 
        {
            using (RegistryKey expKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer")) 
            {
                expKey.SetValue("MultipleInvokePromptMinimum", 500, RegistryValueKind.DWord);
            }
        } 
        catch (Exception ex) { avisos.Add("Explorer multiple-selection setting: " + ex.Message); }

        foreach (string ext in extensoes)
        {
            string path = string.Format(baseMenuPath, ext);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(path))
            {
                key.SetValue("MUIVerb", "Swiss Army Knife of Images");
                key.SetValue("SubCommands", "");
                key.SetValue("Icon", exePath);

                using (RegistryKey shellKey = key.CreateSubKey("shell"))
                {
                    // Remove only the known legacy SAKI entries, not unrelated shell verbs.
                    foreach (string legacy in new string[] { "0_View", "1_Converter", "2_Redimensionar", "2a_ResizeAI", "2b_ASCIIArt", "2c_PixelArt", "2d_Collage", "2e_PhotoEditor", "3_Rotacionar", "4_Renomear", "5_Sobre", "09a_Colorize", "09b_Metadata" })
                    {
                        try { shellKey.DeleteSubKeyTree(legacy, false); }
                        catch (Exception ex) { avisos.Add("Legacy menu: " + legacy + ": " + ex.Message); }
                    }
                    ConfigurarItemMenu(shellKey, "00_PhotoEditor", "🙌 Absolute CINEMA!", "", string.Format("\"{0}\" -photoedit \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "01_View", "👁 View/Slideshow", "", string.Format("\"{0}\" -view \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "02_Converter", "🔀 Convert image(s)", "", string.Format("\"{0}\" -convert \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "03_RestoreAI", "(<o>) Restore with AI", "", string.Format("\"{0}\" -resizeai \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "04_Rename", "🆔 Batch Rename", "", string.Format("\"{0}\" -rename \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "05_Collage", "▦ Create Collage", "", string.Format("\"{0}\" -collage \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "06_PixelArt", "🫀 Pixel Art", "", string.Format("\"{0}\" -pixelart \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "07_Resize", "📐 Resize for Web", "", string.Format("\"{0}\" -resize \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "08_Rotate", "🌀 Rotate", "", string.Format("\"{0}\" -rotate \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "09_ASCII", "₪ Create ASCII Art", "", string.Format("\"{0}\" -asciiart \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "10_About", "ℹ About", "", string.Format("\"{0}\" -about \"%1\"", exePath), avisos);
                }
            }
        }

        InstalarMenuRaw(exePath, avisos);
        using (RegistryKey pdfKey = Registry.CurrentUser.CreateSubKey(string.Format(baseMenuPath, "pdf")))
        {
            pdfKey.SetValue("MUIVerb", "Swiss Army Knife of Images");
            pdfKey.SetValue("SubCommands", "");
            pdfKey.SetValue("Icon", exePath);
            using (RegistryKey pdfShell = pdfKey.CreateSubKey("shell"))
            {
                ConfigurarItemMenu(pdfShell, "0_PdfView", "PDF View", "",
                    string.Format("\"{0}\" -pdfview \"%1\"", exePath), avisos);
            }
        }

        using (RegistryKey uninstallKey = Registry.CurrentUser.CreateSubKey(registryUninstallPath))
        {
            uninstallKey.SetValue("DisplayName", "Swiss Army Knife of Images");
            uninstallKey.SetValue("UninstallString", string.Format("\"{0}\" -uninstall", exePath));
            uninstallKey.SetValue("DisplayIcon", exePath);
        }
    }

    static void InstalarMenuRaw(string exePath,List<string> avisos)
    {
        foreach(string ext in SakiRaw.Extensions){
            using(RegistryKey key=Registry.CurrentUser.CreateSubKey(string.Format(baseMenuPath,ext))){
                key.SetValue("MUIVerb","Swiss Army Knife of Images");key.SetValue("SubCommands","");key.SetValue("Icon",exePath);
                using(RegistryKey shell=key.CreateSubKey("shell")){
                    try { shell.DeleteSubKeyTree("09b_Metadata", false); }
                    catch (Exception ex) { avisos.Add("Legacy RAW metadata menu: " + ex.Message); }
                    ConfigurarItemMenu(shell,"00_PhotoEditor","🙌 Absolute CINEMA! (RAW)","",string.Format("\"{0}\" -photoedit \"%1\"",exePath),avisos);
                    ConfigurarItemMenu(shell,"01_View","👁 View/Slideshow","",string.Format("\"{0}\" -view \"%1\"",exePath),avisos);
                    ConfigurarItemMenu(shell,"02_Converter","🔀 Convert image(s)","",string.Format("\"{0}\" -convert \"%1\"",exePath),avisos);
                    ConfigurarItemMenu(shell,"10_About","ℹ About","",string.Format("\"{0}\" -about \"%1\"",exePath),avisos);
                }
            }
        }
    }

    static void ConfigurarItemMenu(RegistryKey shellKey, string id, string texto, string icone, string comando, List<string> avisos)
    {
        using (RegistryKey itemKey = shellKey.CreateSubKey(id))
        {
            itemKey.SetValue("MUIVerb", texto);
            if (!string.IsNullOrEmpty(icone)) itemKey.SetValue("Icon", icone);
            else
            {
                try { itemKey.DeleteValue("Icon", false); }
                catch (Exception ex) { avisos.Add(itemKey.Name + " | Icon: " + ex.Message); }
            }
            using (RegistryKey cmdKey = itemKey.CreateSubKey("command"))
                cmdKey.SetValue("", comando);
        }
    }

    public static Image CarregarImagem(string caminho)
    {
        if(SakiRaw.IsRaw(caminho))return SakiRaw.Decode(caminho).Bitmap8();
        try
        {
            byte[] bytes = File.ReadAllBytes(caminho);
            if (string.Equals(Path.GetExtension(caminho), ".webp", StringComparison.OrdinalIgnoreCase))
                return DecodificarWebP(bytes);
            else
            {
                MemoryStream ms = new MemoryStream(bytes);
                try { return Image.FromStream(ms); }
                catch { ms.Dispose(); throw; }
            }
        }
        catch (DllNotFoundException)
        {
            MessageBox.Show("The 'libwebp.dll' library was not found in the executable's folder. Copy it there to use WebP..", "Dependency Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw;
        }
        catch (BadImageFormatException)
        {
            MessageBox.Show("The 'libwebp.dll' found has an incompatible architecture. Download and use the x64 version of the DLL.", "Architectural Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw;
        }
    }

    static void ProcessarComando(string[] args)
    {
        string acao = args[0];
        if (acao == "-uninstall") { DesinstalarCaniveteLocal(); return; }
        if (acao == "-about") { MostrarSobre(); return; }
        if (acao == "-metadata") { if (args.Length >= 2 && File.Exists(args[1])) SakiMetadata.Show(args[1]); return; }
        if (acao == "-rawcheck") { DiagnosticarRaw(args); return; }

        if (acao == "-pdfview")
        {
            if (args.Length >= 2 && File.Exists(args[1]) &&
                string.Equals(Path.GetExtension(args[1]), ".pdf", StringComparison.OrdinalIgnoreCase))
            {
                try { Application.Run(new PdfViewerForm(args[1])); }
                catch (DllNotFoundException)
                {
                    MessageBox.Show("pdfium.dll nao encontrada. Coloque a versao x64 ao lado do SAKI-0.1.exe.",
                        "PDFium", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (BadImageFormatException)
                {
                    MessageBox.Show("pdfium.dll incompativel. O executavel e a DLL devem ser da mesma arquitetura (x64).",
                        "PDFium", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Nao foi possivel abrir o PDF: " + ex.Message,
                        "PDF View", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            return;
        }

        switch (acao)
        {
            case "-view": case "-convert": case "-resize": case "-resizeai":
            case "-asciiart": case "-pixelart": case "-collage": case "-photoedit": case "-rotate": case "-rename": case "-colorize":
                ExecutarFilaLote(acao, args);
                break;
        }
    }

    static void DiagnosticarRaw(string[] args)
    {
        if(args.Length<2){MessageBox.Show("Usage: SAKI.exe -rawcheck \"photo.dng\"","SAKI | RAW check");return;}
        try{
            SakiRawFrame frame=SakiRaw.Decode(args[1]);var values=new HashSet<ushort>();
            int step=Math.Max(1,frame.Pixels.Length/1000000);
            for(int i=0;i<frame.Pixels.Length;i+=step)values.Add(SakiRawFrame.Word(frame.Pixels[i]));
            MessageBox.Show("LibRaw RGB16 decoded successfully.\r\n"+frame.Width+" x "+frame.Height+"\r\nFloat32 working buffer (RGB).\r\nDistinct RGB16 sample values: "+values.Count+"\r\nNo files written.","SAKI | RAW check");
        }catch(Exception ex){MessageBox.Show(ex.GetType().Name+": "+ex.Message,"SAKI | RAW check",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }

    static void ExecutarLote(string acao, List<string> arquivos)
    {
        if(acao!="-view"&&acao!="-convert"&&acao!="-photoedit"&&acao!="-colorize"&&arquivos.Exists(SakiRaw.IsRaw)){
            MessageBox.Show("RAW originals are protected. Use Absolute CINEMA!, View or Convert first.","SAKI | RAW",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
        }
        switch (acao)
        {
            case "-view": ExecutarVisualizador(arquivos); break;
            case "-convert": ExecutarJanelaConversao(arquivos); break;
            case "-resize": AbrirJanelaRedimensionar(arquivos); break;
            case "-resizeai": AbrirJanelaRedimensionarIA(arquivos); break;
            case "-asciiart": AbrirJanelaASCIIArt(arquivos); break;
            case "-pixelart": AbrirJanelaPixelArt(arquivos); break;
            case "-collage": using (SakiCollageForm collage = new SakiCollageForm(arquivos)) { collage.ShowDialog(); } break;
            case "-photoedit": case "-colorize": AbrirJanelaEdicaoFotos(arquivos); break; // Legacy command opens the editor.
            case "-rotate": ProcessarRotacao(arquivos); break;
            case "-rename": AbrirJanelaRenomear(arquivos); break;
        }
    }

    static void ExecutarVisualizador(List<string> arquivos)
    {
        string arquivoInicial = arquivos[0];
        string pasta = Path.GetDirectoryName(arquivoInicial);
        List<string> imagensDaPasta = new List<string>();

        try
        {
            HashSet<string> formatos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string ext in extensoes) formatos.Add("." + ext);
            foreach (string ext in SakiRaw.Extensions) formatos.Add("." + ext);
            foreach (string caminho in Directory.EnumerateFiles(pasta))
                if (formatos.Contains(Path.GetExtension(caminho))) imagensDaPasta.Add(caminho);
            imagensDaPasta.Sort((a, b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            imagensDaPasta = new List<string>(arquivos);
        }

        int indexInicial = imagensDaPasta.FindIndex(f => f.Equals(arquivoInicial, StringComparison.OrdinalIgnoreCase));
        if (indexInicial == -1)
        {
            imagensDaPasta.Insert(0, arquivoInicial);
            indexInicial = 0;
        }

        using (VisualizadorForm viewer = new VisualizadorForm(imagensDaPasta, indexInicial))
            Application.Run(viewer);
    }

    static void MostrarSobre()
    {
        MessageBox.Show(
            "Created and developed by Bruno Maia de Andrade\n\n" +
            "Licence | Free software under GPL 3\n" +
            "https://BrunoMaiaGiordano/simpleandstupidprojects", 
            "About the SAKI | Swiss Army Knife of Images", 
            MessageBoxButtons.OK, 
            MessageBoxIcon.Information
        );
    }

    static bool AguardarMutexLote(Mutex mutex, int timeout)
    {
        try { return mutex.WaitOne(timeout); }
        catch (AbandonedMutexException) { return true; }
    }

    static void ExecutarFilaLote(string acao, string[] args)
    {
        if (args.Length < 2) return;
        bool visualizacao = acao == "-view";
        int esperaSilencio = visualizacao ? 200 : 2000;
        int esperaMaxima = visualizacao ? 1000 : 15000;
        int intervalo = visualizacao ? 50 : 150;
        string fila = Path.Combine(Path.GetTempPath(), "SAKI-Batch-08-" + acao.TrimStart('-') + "-" +
            System.Diagnostics.Process.GetCurrentProcess().SessionId);
        using (Mutex entrada = new Mutex(false, @"Local\SAKI_08_Batch_Queue_" + acao))
        using (Mutex executor = new Mutex(false, @"Local\SAKI_08_Batch_Worker_" + acao))
        {
            bool executando = false;
            try
            {
                AguardarMutexLote(entrada, Timeout.Infinite);
                try
                {
                    Directory.CreateDirectory(fila);
                    string pedido = Path.Combine(fila, Guid.NewGuid().ToString("N"));
                    string[] caminhos = new string[args.Length - 1];
                    Array.Copy(args, 1, caminhos, 0, caminhos.Length);
                    File.WriteAllLines(pedido + ".tmp", caminhos, Encoding.UTF8);
                    File.Move(pedido + ".tmp", pedido + ".req");
                    executando = AguardarMutexLote(executor, 0);
                }
                finally { entrada.ReleaseMutex(); }
                if (!executando) return;

                while (true)
                {
                    List<string> lote = new List<string>();
                    HashSet<string> vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    System.Diagnostics.Stopwatch total = System.Diagnostics.Stopwatch.StartNew();
                    System.Diagnostics.Stopwatch silencio = System.Diagnostics.Stopwatch.StartNew();
                    while (true)
                    {
                        AguardarMutexLote(entrada, Timeout.Infinite);
                        try
                        {
                            string[] pedidos = Directory.GetFiles(fila, "*.req");
                            Array.Sort(pedidos, delegate(string a, string b) {
                                int cmp = File.GetCreationTimeUtc(a).CompareTo(File.GetCreationTimeUtc(b));
                                return cmp != 0 ? cmp : string.CompareOrdinal(a, b);
                            });
                            foreach (string pedido in pedidos)
                            {
                                foreach (string caminho in File.ReadAllLines(pedido, Encoding.UTF8))
                                {
                                    if (string.IsNullOrWhiteSpace(caminho)) continue;
                                    if (vistos.Add(caminho)) lote.Add(caminho);
                                }
                                File.Delete(pedido);
                            }
                            if (pedidos.Length > 0) silencio.Restart();
                            if (lote.Count == 0 && pedidos.Length == 0)
                            {
                                // Release under the queue lock so a new request cannot be stranded.
                                executor.ReleaseMutex();
                                executando = false;
                                return;
                            }
                        }
                        finally { entrada.ReleaseMutex(); }
                        if (silencio.ElapsedMilliseconds >= esperaSilencio || total.ElapsedMilliseconds >= esperaMaxima) break;
                        Thread.Sleep(intervalo);
                    }
                    if (lote.Count > 0)
                    {
                        try { ExecutarLote(acao, lote); }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Batch operation failed: " + ex.Message, "SAKI | " + acao,
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Batch queue error: " + ex.Message,
                    "SAKI | " + acao, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { if (executando) executor.ReleaseMutex(); }
        }
    }

    internal static void ExecutarComProgresso(string titulo, int total, Action<Action<int, string>> executar)
    {
        using (Form form = new SakiWindow {
            Text = titulo, ClientSize = new Size(475, 145),
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
            MinimizeBox = false, ControlBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        })
        using (System.ComponentModel.BackgroundWorker worker = new System.ComponentModel.BackgroundWorker())
        {
            Label status = new Label { Left = 18, Top = 15, Width = 439, Height = 26,
                AutoEllipsis = true, Text = "Preparing batch..." };
            ProgressBar bar = new ProgressBar { Left = 18, Top = 51, Width = 439, Height = 23,
                Minimum = 0, Maximum = Math.Max(1, total), Value = 0 };
            Label count = new Label { Left = 18, Top = 87, Width = 439, Height = 23,
                Text = "0 / " + total + " (0%)", TextAlign = ContentAlignment.MiddleCenter };
            form.Controls.AddRange(new Control[] { status, bar, count });
            worker.WorkerReportsProgress = true;
            Exception erro = null;
            bool finished = false;
            form.FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (!finished) e.Cancel = true;
            };
            worker.DoWork += delegate {
                executar(delegate(int done, string message) {
                    int percent = total == 0 ? 100 : (int)(100L * done / total);
                    worker.ReportProgress(percent, new KeyValuePair<int, string>(done, message));
                });
            };
            worker.ProgressChanged += delegate(object sender, System.ComponentModel.ProgressChangedEventArgs e) {
                KeyValuePair<int, string> state = (KeyValuePair<int, string>)e.UserState;
                int done = Math.Max(0, Math.Min(total, state.Key));
                bar.Value = done;
                int percent = total == 0 ? 100 : (int)(100L * done / total);
                count.Text = done + " / " + total + " (" + percent + "%)";
                status.Text = state.Value;
            };
            worker.RunWorkerCompleted += delegate(object sender, System.ComponentModel.RunWorkerCompletedEventArgs e) {
                erro = e.Error;
                finished = true;
                form.Close();
            };
            form.Shown += delegate { worker.RunWorkerAsync(); };
            form.ShowDialog();
            if (erro != null) throw new InvalidOperationException("Batch processing failed: " + erro.Message, erro);
        }
    }

    static void ExecutarJanelaConversao(List<string> arquivos)
    {
        using (Form form = new SakiWindow { Text = "Convert " + arquivos.Count + " Files", ClientSize = new Size(350, 165), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen })
        {
            Label lbl = new Label { Text = "Choose the output format:", Left = 20, Top = 15, Width = 310 };
            ComboBox combo = new ComboBox { Left = 20, Top = 40, Width = 310, DropDownStyle = ComboBoxStyle.DropDownList };
            combo.Items.AddRange(new string[] { "JPEG (.jpg)", "PNG (.png)", "GIF (.gif)", "BMP (.bmp)", "WebP (.webp)", "JFIF (.jfif)" });
            bool rawOnly=arquivos.Count>0&&arquivos.TrueForAll(SakiRaw.IsRaw);
            if(rawOnly)combo.Items.AddRange(new object[]{"TIFF RGB16 (.tif)","PNG RGB16 (.png)"});
            combo.SelectedIndex = rawOnly?6:0;
            Label info = new Label { Text = rawOnly?"RAW originals are preserved. RGB16 options retain high precision; other outputs use 8-bit pixels.":"Originals are moved to BACKUP after verification. RAW originals stay in place. No overwrites.", Left = 20, Top = 75, Width = 310, Height = 43 };
            Button btn = new Button { Text = "Convert", Left = 230, Top = 125, Width = 100, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = "Cancel", Left = 120, Top = 125, Width = 100, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lbl, combo, info, btn, cancel });
            form.AcceptButton = btn;
            form.CancelButton = cancel;
            if (form.ShowDialog() != DialogResult.OK) return;

            if(rawOnly&&combo.SelectedIndex>=6){ExecutarConversaoRaw16(arquivos,combo.SelectedIndex==6?".tif":".png");return;}
            ImageFormat formatoAlvo = ImageFormat.Jpeg;
            string extAlvo = ".jpg";
            bool converterParaWebP = false;
            switch (combo.SelectedIndex)
            {
                case 1: formatoAlvo = ImageFormat.Png; extAlvo = ".png"; break;
                case 2: formatoAlvo = ImageFormat.Gif; extAlvo = ".gif"; break;
                case 3: formatoAlvo = ImageFormat.Bmp; extAlvo = ".bmp"; break;
                case 4: converterParaWebP = true; extAlvo = ".webp"; break;
                case 5: formatoAlvo = ImageFormat.Jpeg; extAlvo = ".jfif"; break;
            }

            ExecutarConversao(arquivos, formatoAlvo, extAlvo, converterParaWebP);
        }
    }

    static void ExecutarConversaoRaw16(List<string> arquivos,string extension)
    {
        int saved=0;var errors=new List<string>();
        ExecutarComProgresso("SAKI | Convert RAW RGB16",arquivos.Count,delegate(Action<int,string> report){
            int done=0;
            foreach(string file in arquivos){
                string temp=null;
                try{
                    report(done,"Developing: "+Path.GetFileName(file));
                    string path=Path.GetFullPath(file);
                    SakiRawFrame frame=SakiRaw.Decode(path);
                    SakiRawOutput.Save(frame,Path.GetDirectoryName(path),extension,ref temp);
                    MoverConversaoSemSobrescrever(temp,Path.ChangeExtension(path,extension));temp=null;saved++;
                }catch(Exception ex){errors.Add(file+" | "+ex.Message);}
                finally{LimparTemporario(temp,errors);report(++done,"Processed: "+Path.GetFileName(file));}
            }
        });
        MostrarRelatorioLote("SAKI | Convert RAW RGB16","Converted: "+saved+" / "+arquivos.Count+"\r\nRAW originals kept unchanged.",errors);
    }

    static void ExecutarConversao(List<string> arquivos, ImageFormat formatoAlvo, string extAlvo, bool converterParaWebP)
    {
        int convertidos = 0, backups = 0, ignorados = 0, falhas = 0;
        List<string> avisos = new List<string>();
        ExecutarComProgresso("SAKI | Convert", arquivos.Count, delegate(Action<int, string> report)
        {
            int processados = 0;
            foreach (string arquivo in arquivos)
            {
                report(processados, "Processing: " + Path.GetFileName(arquivo));
                string temporario = null;
                try
                {
                    string arq = Path.GetFullPath(arquivo);
                    if (!File.Exists(arq)) throw new FileNotFoundException("Source file not found.", arq);
                    if (string.Equals(Path.GetExtension(arq), extAlvo, StringComparison.OrdinalIgnoreCase))
                    {
                        ignorados++;
                        continue;
                    }

                    string pasta = Path.GetDirectoryName(arq);
                    int largura, altura;
                    using (FileStream origem = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (Image img = LerImagemConversao(origem))
                    {
                        foreach (Guid dimensao in img.FrameDimensionsList)
                            if (img.GetFrameCount(new FrameDimension(dimensao)) > 1)
                                throw new NotSupportedException("Animated or multi-frame source: kept unchanged to avoid losing frames.");
                        largura = img.Width;
                        altura = img.Height;
                        string candidato = Path.Combine(pasta, ".saki-" + Guid.NewGuid().ToString("N") + ".tmp");
                        using (FileStream saida = new FileStream(candidato, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            temporario = candidato;
                            if (converterParaWebP) GravarWebPConversao(img, saida, 80f);
                            else img.Save(saida, formatoAlvo);
                            saida.Flush(true);
                        }
                    }

                    ValidarImagemConversao(temporario, formatoAlvo, converterParaWebP, largura, altura);
                    string destino = MoverConversaoSemSobrescrever(temporario, Path.ChangeExtension(arq, extAlvo));
                    temporario = null;
                    convertidos++;
                    if(SakiRaw.IsRaw(arq))continue;
                    try
                    {
                        string pastaBackup=Path.Combine(pasta,"BACKUP");Directory.CreateDirectory(pastaBackup);
                        MoverConversaoSemSobrescrever(arq, Path.Combine(pastaBackup, Path.GetFileName(arq)));
                        backups++;
                    }
                    catch (Exception ex)
                    {
                        avisos.Add(arq + "\r\nConverted to: " + destino + "\r\nBackup move failed; source was not deleted: " + ex.Message);
                    }
                }
                catch (Exception ex)
                {
                    falhas++;
                    avisos.Add(arquivo + "\r\n" + ex.GetType().Name + ": " + ex.Message);
                }
                finally
                {
                    if (temporario != null)
                    {
                        try { File.Delete(temporario); }
                        catch (Exception ex) { avisos.Add(temporario + "\r\nTemporary file cleanup failed: " + ex.Message); }
                    }
                    report(++processados, "Processed: " + Path.GetFileName(arquivo));
                }
            }
        });

        string resumo = "Converted: " + convertidos + "\r\nOriginals moved to BACKUP: " + backups +
            "\r\nSkipped (already target extension): " + ignorados + "\r\nFailed: " + falhas;
        MostrarRelatorioLote("SAKI | Convert", resumo, avisos);
    }

    internal static string MoverConversaoSemSobrescrever(string origem, string destino)
    {
        string pasta = Path.GetDirectoryName(destino);
        string nome = Path.GetFileNameWithoutExtension(destino);
        string extensao = Path.GetExtension(destino);
        for (int n = 1; ; n++)
        {
            string candidato = n == 1 ? destino : Path.Combine(pasta, nome + "_" + n + extensao);
            if (File.Exists(candidato) || Directory.Exists(candidato)) continue;
            try { File.Move(origem, candidato); return candidato; }
            catch (IOException)
            {
                if (!File.Exists(origem) || (!File.Exists(candidato) && !Directory.Exists(candidato))) throw;
            }
        }
    }

    static bool EhWebPConversao(Stream stream)
    {
        byte[] header = new byte[12];
        int lidos = 0;
        while (lidos < header.Length)
        {
            int n = stream.Read(header, lidos, header.Length - lidos);
            if (n == 0) break;
            lidos += n;
        }
        stream.Position = 0;
        return lidos == 12 && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F' &&
            header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';
    }

    static Image LerImagemConversao(Stream stream)
    {
        FileStream file=stream as FileStream;
        if(file!=null&&SakiRaw.IsRaw(file.Name))return SakiRaw.Decode(file.Name).Bitmap8();
        if (!EhWebPConversao(stream)) return Image.FromStream(stream, false, true);
        byte[] bytes = new byte[checked((int)stream.Length)];
        int lidos = 0;
        while (lidos < bytes.Length)
        {
            int n = stream.Read(bytes, lidos, bytes.Length - lidos);
            if (n == 0) throw new EndOfStreamException("Incomplete WebP file.");
            lidos += n;
        }
        return DecodificarWebP(bytes);
    }

    static Bitmap DecodificarWebP(byte[] bytes)
    {
        if (bytes.Length < 12 || bytes[0] != 'R' || bytes[1] != 'I' ||
            bytes[2] != 'F' || bytes[3] != 'F' || bytes[8] != 'W' ||
            bytes[9] != 'E' || bytes[10] != 'B' || bytes[11] != 'P')
            throw new InvalidDataException("Invalid WebP header.");
        if (bytes.Length >= 21 && bytes[12] == 'V' && bytes[13] == 'P' &&
            bytes[14] == '8' && bytes[15] == 'X' && (bytes[20] & 2) != 0)
            throw new NotSupportedException("Animated WebP is not supported; original kept unchanged.");

        GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        IntPtr pixels = IntPtr.Zero;
        try
        {
            int w, h;
            pixels = WebPDecodeBGRA(pin.AddrOfPinnedObject(), (UIntPtr)bytes.Length, out w, out h);
            if (pixels == IntPtr.Zero || w <= 0 || h <= 0)
                throw new InvalidDataException("WebP decoding failed: corrupt or unsupported image.");
            return CopiarPixelsWebP(pixels, w, h);
        }
        catch (EntryPointNotFoundException ex)
        {
            throw new InvalidOperationException("libwebp.dll does not export the required WebP decoding function.", ex);
        }
        finally
        {
            try { if (pixels != IntPtr.Zero) WebPFree(pixels); }
            finally { pin.Free(); }
        }
    }

    static Bitmap CopiarPixelsWebP(IntPtr pixels, int w, int h)
    {
        // Own the pixel buffer independently of libwebp.
        int rowBytes = checked(w * 4);
        Bitmap bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        try
        {
            byte[] row = new byte[rowBytes];
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                if (Math.Abs((long)data.Stride) < rowBytes)
                    throw new InvalidDataException("Invalid WebP bitmap stride.");
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(IntPtr.Add(pixels, checked(y * rowBytes)), row, 0, rowBytes);
                    Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, checked(y * data.Stride)), rowBytes);
                }
            }
            finally { bitmap.UnlockBits(data); }
            return bitmap;
        }
        catch { bitmap.Dispose(); throw; }
    }

    static void GravarWebPConversao(Image img, Stream saida, float qualidade)
    {
        using (Bitmap bmp = new Bitmap(img))
        {
            BitmapData dados = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            IntPtr pixels = IntPtr.Zero;
            try
            {
                UIntPtr tamanho = WebPEncodeBGRA(dados.Scan0, bmp.Width, bmp.Height, dados.Stride, qualidade, out pixels);
                if (tamanho.ToUInt64() == 0 || pixels == IntPtr.Zero) throw new InvalidDataException("WebP encoding failed.");
                byte[] buffer = new byte[checked((int)tamanho.ToUInt64())];
                Marshal.Copy(pixels, buffer, 0, buffer.Length);
                saida.Write(buffer, 0, buffer.Length);
            }
            finally
            {
                try { bmp.UnlockBits(dados); }
                finally { if (pixels != IntPtr.Zero) WebPFree(pixels); }
            }
        }
    }

    internal static void ValidarImagemConversao(string caminho, ImageFormat formato, bool webp, int w, int h)
    {
        using (FileStream stream = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            if (stream.Length == 0 || EhWebPConversao(stream) != webp)
                throw new InvalidDataException("Unexpected output format or empty file.");
            using (Image img = LerImagemConversao(stream))
            {
                if ((!webp && img.RawFormat.Guid != formato.Guid) || img.Width != w || img.Height != h)
                    throw new InvalidDataException("Output format or dimensions do not match.");
                if (!webp)
                {
                    using (Bitmap decoded = new Bitmap(img))
                        if (decoded.Width != w || decoded.Height != h)
                            throw new InvalidDataException("Output decoding failed.");
                }
            }
        }
    }

    internal static void MostrarRelatorioLote(string titulo, string resumo, List<string> falhas)
    {
        if (falhas.Count == 0)
        {
            MessageBox.Show(resumo, titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using (Form form = new SakiWindow { Text = titulo, ClientSize = new Size(640, 420), StartPosition = FormStartPosition.CenterScreen })
        {
            TextBox texto = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Dock = DockStyle.Fill, Text = resumo + "\r\n\r\n" + string.Join("\r\n\r\n", falhas.ToArray()) };
            Button fechar = new Button { Text = "Close", Dock = DockStyle.Bottom, Height = 32, DialogResult = DialogResult.OK };
            form.Controls.Add(texto);
            form.Controls.Add(fechar);
            form.AcceptButton = fechar;
            form.ShowDialog();
        }
    }

    static ImageFormat FormatoDeArquivo(string caminho)
    {
        switch (Path.GetExtension(caminho).ToLowerInvariant())
        {
            case ".jpg": case ".jpeg": case ".jfif": return ImageFormat.Jpeg;
            case ".png": return ImageFormat.Png;
            case ".gif": return ImageFormat.Gif;
            case ".bmp": return ImageFormat.Bmp;
            case ".webp": return null;
            default: throw new NotSupportedException("No encoder available for this extension.");
        }
    }

    static void VerificarImagemEstatica(Image img)
    {
        foreach (Guid dimensao in img.FrameDimensionsList)
            if (img.GetFrameCount(new FrameDimension(dimensao)) > 1)
                throw new NotSupportedException("Animated or multi-frame source: original kept unchanged.");
    }

    static void GravarImagemVerificada(Image img, string pasta, ImageFormat formato, ref string temporario)
    {
        string candidato = Path.Combine(pasta, ".saki-" + Guid.NewGuid().ToString("N") + ".tmp");
        using (FileStream output = new FileStream(candidato, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            temporario = candidato;
            if (formato == null) GravarWebPConversao(img, output, 80f);
            else img.Save(output, formato);
            output.Flush(true);
        }
        ValidarImagemConversao(temporario, formato, formato == null, img.Width, img.Height);
    }

    static string PastaBackup(string caminho)
    {
        string pasta = Path.Combine(Path.GetDirectoryName(caminho), "BACKUP");
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    static string CopiarBackup(string origem)
    {
        string pasta = PastaBackup(origem);
        string nome = Path.GetFileNameWithoutExtension(origem), ext = Path.GetExtension(origem);
        for (int n = 1; ; n++)
        {
            string destino = Path.Combine(pasta, nome + (n == 1 ? "" : "_" + n) + ext);
            if (File.Exists(destino) || Directory.Exists(destino)) continue;
            bool criado = false;
            try
            {
                using (FileStream entrada = new FileStream(origem, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (FileStream saida = new FileStream(destino, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    criado = true;
                    entrada.CopyTo(saida);
                    saida.Flush(true);
                }
                return destino;
            }
            catch (IOException)
            {
                if (criado) { File.Delete(destino); throw; }
                if (!File.Exists(destino) && !Directory.Exists(destino)) throw;
            }
            catch
            {
                if (criado) File.Delete(destino);
                throw;
            }
        }
    }

    static void LimparTemporario(string caminho, List<string> falhas)
    {
        if (caminho == null) return;
        try { File.Delete(caminho); }
        catch (Exception ex) { falhas.Add(caminho + ": " + ex.Message); }
    }

    // Batch Photo Editor: the source files are never moved, overwritten or deleted.
    static void AbrirJanelaEdicaoFotos(List<string> arquivos)
    {
        SakiPhotoSettings settings;
        using (SakiPhotoEditorForm form = new SakiPhotoEditorForm(arquivos))
        {
            if (form.ShowDialog() != DialogResult.OK) return;
            settings = form.Settings;
        }
        if(arquivos.Exists(SakiRaw.IsRaw)&&!EscolherSaidaRaw(settings))return;
        ExecutarEdicaoFotos(arquivos, settings);
    }

    static bool EscolherSaidaRaw(SakiPhotoSettings settings)
    {
        using(Form form=new SakiWindow{Text="SAKI | RAW export",ClientSize=new Size(410,155),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterScreen}){
            Label label=new Label{Text="RAW output format (originals are kept unchanged):",Left=15,Top=14,Width=380,Height=24};
            ComboBox format=new ComboBox{Left=15,Top=43,Width=380,DropDownStyle=ComboBoxStyle.DropDownList};
            format.Items.AddRange(new object[]{"TIFF - 16 bits/channel (RGB)","PNG - 16 bits/channel (RGB)","JPEG - 8 bits/channel (quality 95)"});format.SelectedIndex=0;
            Label info=new Label{Text="Non-RAW photos keep their usual output format.",Left=15,Top=78,Width=380,Height=23};
            Button ok=new Button{Text="Export",Left=215,Top=112,Width=85,DialogResult=DialogResult.OK};
            Button cancel=new Button{Text="Cancel",Left=310,Top=112,Width=85,DialogResult=DialogResult.Cancel};
            form.Controls.AddRange(new Control[]{label,format,info,ok,cancel});form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()!=DialogResult.OK)return false;
            settings.RawExtension=format.SelectedIndex==0?".tif":format.SelectedIndex==1?".png":".jpg";return true;
        }
    }

    static void OrientarFotoEdicao(Image img)
    {
        const int Orientation = 0x0112;
        if (Array.IndexOf(img.PropertyIdList, Orientation) < 0) return;
        byte[] value = img.GetPropertyItem(Orientation).Value;
        if (value == null || value.Length < 2) return;
        int orientation = value[0] | (value[1] << 8);
        if (orientation > 8) orientation = (value[0] << 8) | value[1];
        switch (orientation)
        {
            case 2: img.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
            case 3: img.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
            case 4: img.RotateFlip(RotateFlipType.Rotate180FlipX); break;
            case 5: img.RotateFlip(RotateFlipType.Rotate90FlipX); break;
            case 6: img.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
            case 7: img.RotateFlip(RotateFlipType.Rotate270FlipX); break;
            case 8: img.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
        }
    }

    internal static Bitmap SakiPhotoThumbnail(string path, int maxSide)
    {
        if(SakiRaw.IsRaw(path))return SakiRaw.Decode(path,maxSide).Bitmap8();
        using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (Image source = LerImagemConversao(stream))
        {
            VerificarImagemEstatica(source);
            OrientarFotoEdicao(source);
            double scale = Math.Min(1.0, (double)maxSide / Math.Max(source.Width, source.Height));
            Bitmap thumb = new Bitmap(Math.Max(1, (int)Math.Round(source.Width * scale)),
                Math.Max(1, (int)Math.Round(source.Height * scale)), PixelFormat.Format32bppArgb);
            try {
                using (Graphics g = Graphics.FromImage(thumb))
                using (ImageAttributes wrap = new ImageAttributes()) {
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    wrap.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                    g.DrawImage(source, new Rectangle(0, 0, thumb.Width, thumb.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, wrap);
                }
                return thumb;
            } catch { thumb.Dispose(); throw; }
        }
    }

    static void GravarFotoEditada(Bitmap img, string pasta, ImageFormat format, ref string temp)
    {
        string candidate = Path.Combine(pasta, ".saki-photo-" + Guid.NewGuid().ToString("N") + ".tmp");
        using (FileStream output = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            temp = candidate;
            if (format == null) GravarWebPConversao(img, output, 95f);
            else if (format.Guid == ImageFormat.Jpeg.Guid)
            {
                ImageCodecInfo jpeg = null;
                foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
                    if (codec.FormatID == ImageFormat.Jpeg.Guid) { jpeg = codec; break; }
                if (jpeg == null) throw new NotSupportedException("JPEG encoder unavailable.");
                using (EncoderParameters parameters = new EncoderParameters(1))
                {
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
                    img.Save(output, jpeg, parameters);
                }
            }
            else img.Save(output, format);
            output.Flush(true);
        }
        ValidarImagemConversao(temp, format, format == null, img.Width, img.Height);
    }

    static void ExecutarEdicaoFotos(List<string> arquivos, SakiPhotoSettings settings)
    {
        int saved = 0, gpuSaved = 0;
        string backendDetail = "";
        List<string> errors = new List<string>();
        SakiPhotoEngine engine = new SakiPhotoEngine(settings);
        SakiRawEngine rawEngine = arquivos.Exists(SakiRaw.IsRaw)?new SakiRawEngine(settings):null;
        ExecutarComProgresso("SAKI | Absolute CINEMA!", arquivos.Count, delegate(Action<int, string> report) {
            int done = 0;
            foreach (string file in arquivos)
            {
                string temp = null;
                try {
                    report(done, "Editing: " + Path.GetFileName(file));
                    string path = Path.GetFullPath(file), folder = Path.GetDirectoryName(path);
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    if(SakiRaw.IsRaw(path)){
                        extension=settings.RawExtension;
                        SakiRawFrame frame=SakiRaw.Decode(path);rawEngine.Render(frame,path);
                        frame=SakiGeometry.ApplyRaw(frame,settings.GeometryFor(file));
                        if(extension==".jpg")using(Bitmap edited=frame.Bitmap8())GravarFotoEditada(edited,folder,ImageFormat.Jpeg,ref temp);
                        else SakiRawOutput.Save(frame,folder,extension,ref temp);
                        if(settings.PreserveMetadata)SakiExifToolEditor.PreserveExport(path,ref temp,extension,errors);
                        MoverConversaoSemSobrescrever(temp,Path.Combine(folder,Path.GetFileNameWithoutExtension(path)+"_edited"+extension));
                        temp=null;saved++;backendDetail="RAW Float32 / CPU multicore";continue;
                    }
                    ImageFormat format;
                    switch (extension) {
                        case ".jpg": case ".jpeg": case ".jfif": format = ImageFormat.Jpeg; break;
                        case ".webp": format = null; break;
                        case ".bmp": format = ImageFormat.Bmp; break;
                        default: format = ImageFormat.Png; extension = ".png"; break;
                    }
                    string destination = Path.Combine(folder, Path.GetFileNameWithoutExtension(path) + "_edited" + extension);
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (Image source = LerImagemConversao(stream)) {
                        VerificarImagemEstatica(source);
                        OrientarFotoEdicao(source);
                        using (Bitmap edited = SakiGeometry.ApplyOwned(engine.Render(source,file),settings.GeometryFor(file)))
                            GravarFotoEditada(edited, folder, format, ref temp);
                    }
                    if(settings.PreserveMetadata)SakiExifToolEditor.PreserveExport(path,ref temp,extension,errors);
                    MoverConversaoSemSobrescrever(temp, destination);
                    temp = null;
                    saved++;
                    if(engine.Backend=="GPU")gpuSaved++;
                    backendDetail=engine.BackendDetail??"";
                } catch (Exception ex) { errors.Add(file + "\r\n" + ex.GetType().Name + ": " + ex.Message); }
                finally { LimparTemporario(temp, errors); report(++done, "Processed: " + Path.GetFileName(file) + " [" + (SakiRaw.IsRaw(file)?"RAW Float32 CPU":engine.Backend??"CPU") + "]"); }
            }
        });
        MostrarRelatorioLote("SAKI | Absolute CINEMA!", "Edited: " + saved + " / " + arquivos.Count +
            "\r\nGPU-assisted: " + gpuSaved + " | CPU only: " + (saved-gpuSaved) + "\r\nLast successful render: " + backendDetail +
            "\r\nNot processed: " + (arquivos.Count - saved) + "\r\nOriginals kept unchanged. New files use the _edited suffix.\r\nMetadata copy: " + (settings.PreserveMetadata?"requested (see warnings)":"disabled") , errors);
    }


    static void AbrirJanelaRedimensionarIA(List<string> arquivos)
    {
        using (Form form = new SakiWindow {
            Text = "SAKI | Restore with AI - " + arquivos.Count + " image(s)",
            ClientSize = new Size(374, 182), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        })
        {
            Label lblModo = new Label { Text = "AI model:", Left = 18, Top = 21, Width = 76 };
            ComboBox comboModo = new ComboBox {
                Left = 96, Top = 17, Width = 256, DropDownStyle = ComboBoxStyle.DropDownList
            };
            comboModo.Items.AddRange(new string[] {
                "Real-ESRGAN 4x (Photo)", "Real-ESRGAN 4x (Anime)"
            });
            comboModo.SelectedIndex = 0;
            Label lblInfo = new Label {
                Text = "Requires Real-ESRGAN and its models (Vulkan).\nAI outputs are new PNG files. Originals are kept.",
                Left = 18, Top = 63, Width = 338, Height = 43,
                ForeColor = Color.FromArgb(116, 38, 69)
            };
            Button btnOk = new Button {
                Text = "Execute", Left = 245, Top = 128, Width = 107, Height = 32,
                DialogResult = DialogResult.OK
            };
            Button btnCancel = new Button {
                Text = "Cancel", Left = 131, Top = 128, Width = 104, Height = 32,
                DialogResult = DialogResult.Cancel
            };
            form.Controls.AddRange(new Control[] { lblModo, comboModo, lblInfo, btnOk, btnCancel });
            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;

            if (form.ShowDialog() == DialogResult.OK)
            {
                int opcao = comboModo.SelectedIndex;
                int escala = 4;
                bool anime = opcao == 1;
                form.Hide();
                SakiRealEsrgan.Executar(arquivos, escala, anime);
            }
        }
    }

    static void AbrirJanelaRedimensionar(List<string> arquivos)
    {
        Form form = new SakiWindow { Text = "Resize " + arquivos.Count + " image(s)", Width = 320, Height = 220, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };

        Label lblModo = new Label { Text = "Mode:", Left = 20, Top = 20, Width = 60 };
        ComboBox comboModo = new ComboBox { Left = 90, Top = 18, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
        comboModo.Items.AddRange(new string[] { "Percentage (%)", "Fixed width (px)", "Fixed height (px)" });
        comboModo.SelectedIndex = 0;

        Label lblValor = new Label { Text = "Value:", Left = 20, Top = 55, Width = 60 };
        TextBox txtValor = new TextBox { Left = 90, Top = 52, Width = 180, Text = "100" };
        Button btnOk = new Button { Text = "Execute", Left = 90, Top = 95, Width = 180, DialogResult = DialogResult.OK };
        Label info = new Label { Text = "Originals are moved to BACKUP after verification.", Left = 20, Top = 135, Width = 270, Height = 36 };
        form.Controls.AddRange(new Control[] { lblModo, comboModo, lblValor, txtValor, btnOk, info });
        form.AcceptButton = btnOk;

        if (form.ShowDialog() == DialogResult.OK)
        {
            double valor;
            if (double.TryParse(txtValor.Text.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out valor) && valor > 0 && !double.IsInfinity(valor))
            {
                int modo = comboModo.SelectedIndex;
                ExecutarRedimensionamento(arquivos, modo, valor);
            }
            else MessageBox.Show("Enter a finite positive size.", "SAKI | Resize", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        form.Dispose();
    }

    static void ExecutarRedimensionamento(List<string> arquivos, int modo, double valor)
    {
        int processados = 0;
        int backups = 0;
        List<string> falhas = new List<string>();

        foreach (string arq in arquivos)
        {
            string temporario = null;
            try
            {
                string novoNome;
                ImageFormat format = FormatoDeArquivo(arq);
                using (FileStream origem = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (Image img = LerImagemConversao(origem))
                {
                    VerificarImagemEstatica(img);
                    Size dimensoes = CalcularDimensoesResize(img, modo, valor);
                    int finalW = dimensoes.Width, finalH = dimensoes.Height;

                    using (Bitmap bmp = new Bitmap(finalW, finalH))
                    {
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                            g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;

                            using (var wrapMode = new ImageAttributes())
                            {
                                wrapMode.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                                g.DrawImage(img, new Rectangle(0, 0, finalW, finalH), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, wrapMode);
                            }

                        }
                        string ext = Path.GetExtension(arq);
                        string pasta = Path.GetDirectoryName(arq);
                        string nomeSemExt = Path.GetFileNameWithoutExtension(arq);
                        novoNome = Path.Combine(pasta, string.Format("{0}_{1}x{2}{3}", nomeSemExt, finalW, finalH, ext));
                        GravarImagemVerificada(bmp, pasta, format, ref temporario);
                    }
                }
                string pastaBackup = PastaBackup(arq);
                string destino = MoverConversaoSemSobrescrever(temporario, novoNome);
                temporario = null;
                processados++;
                try
                {
                    MoverConversaoSemSobrescrever(arq, Path.Combine(pastaBackup, Path.GetFileName(arq)));
                    backups++;
                }
                catch (Exception ex) { falhas.Add(arq + "\r\nSaved: " + destino + "\r\nBackup move failed: " + ex.Message); }
            }
            catch (Exception ex) { falhas.Add(arq + ": " + ex.Message); }
            finally { LimparTemporario(temporario, falhas); }
        }
        MostrarRelatorioLote("SAKI | Resize", "Resized: " + processados + " / " + arquivos.Count + "\r\nOriginals moved to BACKUP: " + backups, falhas);
    }

    static Size CalcularDimensoesResize(Image img, int modo, double valor)
    {
        int finalW = img.Width;
        int finalH = img.Height;

        if (modo == 0)
        {
            double pct = valor / 100.0;
            finalW = checked((int)(img.Width * pct));
            finalH = checked((int)(img.Height * pct));
        }
        else if (modo == 1)
        {
            int targetW = checked((int)valor);
            double ratio = (double)targetW / img.Width;
            finalW = targetW;
            finalH = checked((int)(img.Height * ratio));
        }
        else if (modo == 2)
        {
            int targetH = checked((int)valor);
            double ratio = (double)targetH / img.Height;
            finalW = checked((int)(img.Width * ratio));
            finalH = targetH;
        }

        if (finalW < 1) finalW = 1;
        if (finalH < 1) finalH = 1;

        return new Size(finalW, finalH);
    }

    static void AbrirJanelaPixelArt(List<string> arquivos)
    {
        using (Form form = new SakiWindow {
            Text = "SAKI | Pixel Art - " + arquivos.Count + " image(s)",
            ClientSize = new Size(590, 531), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Segoe UI", 9f), AutoScaleMode = AutoScaleMode.Font
        })
        {
            PixelArtDialogControls controls = new PixelArtDialogControls(form);
            Image source = null;
            // A failed first preview does not prevent processing the rest of the batch.
            try { source = CarregarImagem(arquivos[0]); controls.before.Image = PixelArtPreview(source, 268, 148, false); }
            catch (Exception ex) { controls.lblBefore.Text = "Preview unavailable"; controls.info.Text = ex.Message; }
            Action update = controls.WirePreview(source, arquivos.Count);
            bool accepted;
            try { update(); accepted = form.ShowDialog() == DialogResult.OK; }
            finally {
                if (controls.before.Image != null) { controls.before.Image.Dispose(); controls.before.Image = null; }
                if (controls.after.Image != null) { controls.after.Image.Dispose(); controls.after.Image = null; }
                if (source != null) source.Dispose();
            }
            if (!accepted) return;
            bool convertMode = controls.mode.SelectedIndex == 0;
            bool rotateMode = controls.mode.SelectedIndex == 2;
            int rotationAngle = (int)controls.angle.Value;
            bool useRotSprite = controls.algorithm.SelectedIndex == 0;
            int longest = (int)controls.size.Value;
            int conversionStyle = controls.style.SelectedIndex;
            int factor = controls.factors[controls.scale.SelectedIndex];
            int maxColors = convertMode ? controls.colorLimits[controls.palette.SelectedIndex] : 0;
            bool useDither = maxColors > 0 && controls.dither.SelectedIndex == 1;
            form.Hide();
            ExecutarPixelArt(arquivos, new PixelArtBatchSettings {
                convertMode = convertMode,
                rotateMode = rotateMode,
                rotationAngle = rotationAngle,
                useRotSprite = useRotSprite,
                longest = longest,
                conversionStyle = conversionStyle,
                factor = factor,
                maxColors = maxColors,
                useDither = useDither,
            });
        }
    }

    sealed class PixelArtDialogControls
    {
        internal readonly Label lblMode;
        internal readonly ComboBox mode;
        internal readonly Label lblPreset;
        internal readonly ComboBox preset;
        internal readonly int[,] presets;
        internal readonly Label lblSize;
        internal readonly NumericUpDown size;
        internal readonly Label lblScale;
        internal readonly ComboBox scale;
        internal readonly Label lblPalette;
        internal readonly ComboBox palette;
        internal readonly int[] colorLimits;
        internal readonly Label lblDither;
        internal readonly ComboBox dither;
        internal readonly Label lblAngle;
        internal readonly NumericUpDown angle;
        internal readonly Label lblAlgorithm;
        internal readonly ComboBox algorithm;
        internal readonly Label lblStyle;
        internal readonly ComboBox style;
        internal readonly Label lblBefore;
        internal readonly Label lblAfter;
        internal readonly PictureBox before;
        internal readonly PictureBox after;
        internal readonly Label info;
        internal readonly Button ok;
        internal readonly Button cancel;
        internal readonly int[] factors;

        internal PixelArtDialogControls(Form form)
        {
            lblMode = new Label { Text = "Mode:", Left = 16, Top = 20, Width = 110 };
            mode = new ComboBox { Left = 130, Top = 16, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            mode.Items.AddRange(new string[] { "Convert to Pixel Art", "Upscale existing Pixel Art (Nearest Neighbor)", "Rotate Pixel Art" });
            mode.SelectedIndex = 0;
            lblPreset = new Label { Text = "Template:", Left = 16, Top = 57, Width = 110 };
            preset = new ComboBox { Left = 130, Top = 53, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            preset.Items.AddRange(new string[] {
                "Custom", "Character Small (32 px)", "Character Medium (64 px)",
                "Character Portrait (96 px)", "Scene Retro (160 px)",
                "Scene Standard (320 px)", "Scene Detailed (480 px)", "Scene HD (640 px)",
                "Vegetation Standard (320 px)", "Vegetation Detailed (384 px)",
                "Urban Standard (384 px)", "Tile 16 px", "Tile 32 px",
                "Lineless Geometry V3 (384 px)"
            });
            preset.SelectedIndex = 0;
            // Longest side, palette size, integer scale, conversion index.
            presets = new int[,] {
                { 32,  16, 8, 0 }, { 64,  32, 6, 0 }, { 96,  64, 6, 0 },
                { 160, 32, 8, 3 }, { 320,128, 6, 3 }, { 480,256, 4, 3 }, { 640,256, 3, 3 },
                { 320,128, 6, 3 }, { 384,128, 5, 3 }, { 384,128, 5, 3 },
                { 16,  16,16, 1 }, { 32,  32, 8, 1 },
                { 384,128, 3, 5 }
            };
            lblSize = new Label { Text = "Longest side (px):", Left = 16, Top = 94, Width = 112 };
            size = new NumericUpDown { Left = 130, Top = 90, Width = 105, Minimum = 8, Maximum = 640, Value = 96 };
            lblScale = new Label { Text = "Output scale:", Left = 267, Top = 94, Width = 110 };
            scale = new ComboBox { Left = 380, Top = 90, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            scale.Items.AddRange(new string[] { "1x (native size)", "2x", "3x", "4x", "5x", "6x", "8x", "16x" });
            scale.SelectedIndex = 3;
            lblPalette = new Label { Text = "Color palette:", Left = 16, Top = 131, Width = 110 };
            palette = new ComboBox { Left = 130, Top = 127, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
            palette.Items.AddRange(new string[] { "Original colors", "4 colors", "8 colors", "16 colors", "32 colors", "64 colors", "128 colors", "256 colors" });
            palette.SelectedIndex = 5;
            colorLimits = new int[] { 0, 4, 8, 16, 32, 64, 128, 256 };
            lblDither = new Label { Text = "Dithering:", Left = 267, Top = 131, Width = 110 };
            dither = new ComboBox { Left = 380, Top = 127, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            dither.Items.AddRange(new string[] { "None", "Floyd-Steinberg" });
            dither.SelectedIndex = 0;
            lblAngle = new Label { Text = "Angle (degrees):", Left = 16, Top = 168, Width = 110 };
            angle = new NumericUpDown { Left = 130, Top = 164, Width = 130, Minimum = -180, Maximum = 180, Value = 45 };
            lblAlgorithm = new Label { Text = "Rotation:", Left = 267, Top = 168, Width = 110 };
            algorithm = new ComboBox { Left = 380, Top = 164, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            algorithm.Items.AddRange(new string[] { "RotSprite (8x Scale2x)", "Nearest Neighbor" });
            algorithm.SelectedIndex = 0;
            lblStyle = new Label { Text = "Conversion:", Left = 16, Top = 203, Width = 110 };
            style = new ComboBox { Left = 130, Top = 199, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            style.Items.AddRange(new string[] { "Crisp sprites (preserve dark outlines)", "Crisp colors (dominant color)", "Classic (bicubic)", "Scenic Pixel Art (adaptive palette)", "Lineless Pixel Art (color regions)", "Lineless Geometry V3 (square corners)" });
            style.SelectedIndex = 0;
            lblBefore = new Label { Text = "Original (first selected image)", Left = 16, Top = 255, Width = 270 };
            lblAfter = new Label { Text = "Pixel Art preview", Left = 304, Top = 255, Width = 266 };
            before = new PictureBox { Left = 16, Top = 276, Width = 270, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            after = new PictureBox { Left = 304, Top = 276, Width = 266, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            info = new Label { Text = "New PNG files. Originals are kept.", Left = 16, Top = 434, Width = 558, Height = 52 };
            ok = new Button { Text = "Execute", Left = 462, Top = 491, Width = 108, Height = 29, DialogResult = DialogResult.OK };
            cancel = new Button { Text = "Cancel", Left = 346, Top = 491, Width = 108, Height = 29, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lblMode, mode, lblPreset, preset, lblSize, size, lblScale, scale, lblPalette, palette, lblDither, dither, lblAngle, angle, lblAlgorithm, algorithm, lblStyle, style, lblBefore, lblAfter, before, after, info, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            factors = new int[] { 1, 2, 3, 4, 5, 6, 8, 16 };
        }
        internal Action WirePreview(Image source, int batchCount)
        {
            bool applyingPreset = false;
            Action update = delegate { if (!applyingPreset) UpdatePreview(source, batchCount); };
            // Rotation starts at native size; restore the previous resize scale on exit.
            int previousMode = mode.SelectedIndex, previousScale = scale.SelectedIndex;
            mode.SelectedIndexChanged += delegate {
                int nextMode = mode.SelectedIndex;
                if (nextMode != 0) preset.SelectedIndex = 0;
                if (nextMode == 2 && previousMode != 2)
                {
                    previousScale = scale.SelectedIndex;
                    previousMode = nextMode;
                    if (scale.SelectedIndex != 0) scale.SelectedIndex = 0;
                    else update();
                }
                else if (previousMode == 2 && nextMode != 2)
                {
                    previousMode = nextMode;
                    if (scale.SelectedIndex != previousScale) scale.SelectedIndex = previousScale;
                    else update();
                }
                else { previousMode = nextMode; update(); }
            };
            Action manualUpdate = delegate {
                if (applyingPreset) return;
                if (preset.SelectedIndex > 0) preset.SelectedIndex = 0;
                update();
            };
            preset.SelectedIndexChanged += delegate {
                int index = preset.SelectedIndex - 1;
                if (index < 0 || mode.SelectedIndex != 0) return;
                applyingPreset = true;
                try
                {
                    size.Value = presets[index, 0];
                    palette.SelectedIndex = Array.IndexOf(colorLimits, presets[index, 1]);
                    scale.SelectedIndex = Array.IndexOf(factors, presets[index, 2]);
                    style.SelectedIndex = presets[index, 3];
                    dither.SelectedIndex = 0;
                }
                finally { applyingPreset = false; }
                update();
            };
            scale.SelectedIndexChanged += delegate { manualUpdate(); };
            size.ValueChanged += delegate { manualUpdate(); };
            palette.SelectedIndexChanged += delegate { manualUpdate(); };
            bool changingDither = false;
            style.SelectedIndexChanged += delegate {
                changingDither = true;
                try
                {
                    int selectedDither = dither.SelectedIndex;
                    dither.Items[1] = (style.SelectedIndex == 3 || style.SelectedIndex == 4 || style.SelectedIndex == 5) ? "Bayer 4x4" : "Floyd-Steinberg";
                    dither.SelectedIndex = Math.Max(0, selectedDither);
                }
                finally { changingDither = false; }
                manualUpdate();
            };
            dither.SelectedIndexChanged += delegate { if (!changingDither) manualUpdate(); };
            angle.ValueChanged += delegate { update(); };
            algorithm.SelectedIndexChanged += delegate { update(); };
            return update;
        }

        void UpdatePreview(Image source, int batchCount)
        {
            bool convert = mode.SelectedIndex == 0;
            bool rotate = mode.SelectedIndex == 2;
            angle.Enabled = lblAngle.Enabled = algorithm.Enabled = lblAlgorithm.Enabled = rotate;
            preset.Enabled = lblPreset.Enabled = convert;
            size.Enabled = lblSize.Enabled = convert;
            style.Enabled = lblStyle.Enabled = convert;
            palette.Enabled = lblPalette.Enabled = convert;
            dither.Enabled = lblDither.Enabled = convert && colorLimits[palette.SelectedIndex] > 0;
            if (source == null) return;
            Image old = after.Image;
            after.Image = null;
            if (old != null) old.Dispose();
            try {
                int w, h;
                if (rotate)
                    PixelArtRotationDimensions(new Size(source.Width, source.Height), (int)angle.Value, algorithm.SelectedIndex == 0, factors[scale.SelectedIndex], out w, out h);
                else
                    PixelArtDimensions(source, convert, (int)size.Value, factors[scale.SelectedIndex], out w, out h);
                using (Bitmap grid = PixelArtBuildGrid(source, convert, (int)size.Value,
                    style.SelectedIndex, colorLimits[palette.SelectedIndex], dither.SelectedIndex == 1))
                {
                    if (rotate)
                    {
                        using (Bitmap rotated = PixelArtRotate(grid, (int)angle.Value, algorithm.SelectedIndex == 0))
                            after.Image = PixelArtPreview(rotated, 264, 148, true);
                    }
                    else after.Image = PixelArtPreview(grid, 264, 148, true);
                }
                lblAfter.Text = "Pixel Art preview - " + w + " x " + h + " px";
                info.Text = rotate
                    ? "Positive angles rotate clockwise. Transparent canvas; originals are kept."
                    : (convert && style.SelectedIndex == 3
                        ? "Scenic: try 240-320 px, 64-128 colors. Bayer dithering is optional. Originals are kept."
                        : (convert && style.SelectedIndex == 5
                            ? "Lineless Geometry V3: strict geometry. Recommended: 384 px, 128 colors, 3x, no dithering. Originals are kept."
                            : convert && style.SelectedIndex == 4
                            ? "Lineless: reduces dark strokes, adds no outlines. Try 384-512 px, 128-256 colors. Originals are kept."
                            : (convert && style.SelectedIndex != 2
                                ? "Hard pixel edges, binary transparency. Try 64-128 px, 32-64 colors, no dithering. Originals are kept."
                                : "New PNG files. Originals are kept.")));
                if (convert)
                {
                    int nativeW, nativeH;
                    PixelArtBaseSize(source, true, (int)size.Value, out nativeW, out nativeH);
                    info.Text = "Native: " + nativeW + " x " + nativeH + " px. " + info.Text;
                }
                ok.Enabled = true;
            } catch (Exception ex) { lblAfter.Text = "Preview unavailable"; info.Text = ex.Message; ok.Enabled = batchCount > 1; }
        }
    }

    sealed class PixelArtBatchSettings
    {
        internal bool convertMode;
        internal bool rotateMode;
        internal int rotationAngle;
        internal bool useRotSprite;
        internal int longest;
        internal int conversionStyle;
        internal int factor;
        internal int maxColors;
        internal bool useDither;
    }

    static void ExecutarPixelArt(List<string> arquivos, PixelArtBatchSettings settings)
    {
        int count = 0;
        List<string> errors = new List<string>();
        foreach (string arq in arquivos)
        {
            string temporario = null;
            try {
                using (Image img = CarregarImagem(arq))
                {
                    int w, h;
                    if (settings.rotateMode)
                        PixelArtRotationDimensions(new Size(img.Width, img.Height), settings.rotationAngle, settings.useRotSprite, settings.factor, out w, out h);
                    else
                        PixelArtDimensions(img, settings.convertMode, settings.longest, settings.factor, out w, out h);
                    using (Bitmap grid = PixelArtBuildGrid(img, settings.convertMode, settings.longest, settings.conversionStyle, settings.maxColors, settings.useDither))
                    {
                        using (Bitmap rotated = settings.rotateMode ? PixelArtRotate(grid, settings.rotationAngle, settings.useRotSprite) : null)
                        using (Bitmap result = PixelArtExactScale(rotated ?? grid, w, h))
                        {
                            string operation = settings.rotateMode
                                ? (settings.useRotSprite ? "_RotSprite_" : "_RotateNN_") + settings.rotationAngle + "deg_"
                                : "_PixelArt_";
                            string stem = Path.Combine(Path.GetDirectoryName(arq), Path.GetFileNameWithoutExtension(arq) + operation + w + "x" + h);
                            GravarImagemVerificada(result, Path.GetDirectoryName(arq), ImageFormat.Png, ref temporario);
                            MoverConversaoSemSobrescrever(temporario, stem + ".png");
                            temporario = null;
                        }
                    }
                    count++;
                }
            } catch (Exception ex) { errors.Add(arq + ": " + ex.Message); }
            finally { LimparTemporario(temporario, errors); }
        }
        MostrarRelatorioLote("SAKI | Pixel Art", count + " / " + arquivos.Count + " Pixel Art PNG file(s) created. Originals kept.", errors);
    }

    static void PixelArtBaseSize(Image img, bool convert, int longest, out int w, out int h)
    {
        double ratio = convert ? Math.Min(1.0, (double)longest / Math.Max(img.Width, img.Height)) : 1.0;
        w = Math.Max(1, (int)Math.Round(img.Width * ratio));
        h = Math.Max(1, (int)Math.Round(img.Height * ratio));
    }

    static void PixelArtDimensions(Image img, bool convert, int longest, int factor, out int w, out int h)
    {
        PixelArtBaseSize(img, convert, longest, out w, out h);
        long finalW = (long)w * factor, finalH = (long)h * factor;
        if (finalW > 16384 || finalH > 16384 || finalW * finalH > 40000000L)
            throw new InvalidOperationException("Output too large. Choose a smaller scale (max. 40 megapixels).");
        w = (int)finalW; h = (int)finalH;
    }

    static Bitmap PixelArtGrid(Image img, bool convert, int longest)
    {
        int w, h;
        PixelArtBaseSize(img, convert, longest, out w, out h);
        return PixelArtResize(img, w, h, !convert || (w == img.Width && h == img.Height));
    }

    static Bitmap PixelArtBuildGrid(Image img, bool convert, int longest, int style, int colors, bool dither)
    {
        int w, h;
        PixelArtBaseSize(img, convert, longest, out w, out h);
        if (convert && style == 3)
            return PixelArtScenicDitherGrid(img, w, h, colors, dither);
        if (convert && (style == 4 || style == 5))
            return PixelArtLinelessGrid(img, w, h, colors, dither, style == 5);
        bool crisp = convert && style != 2;
        Bitmap grid = crisp ? PixelArtCrispGrid(img, w, h, style == 0)
                            : PixelArtGrid(img, convert, longest);
        try
        {
            if (convert && colors > 0) PixelArtReducePalette(grid, colors, dither, crisp);
            return grid;
        }
        catch { grid.Dispose(); throw; }
    }

    // Choose a representative SOURCE color per low-resolution cell, rather than
    // averaging unlike colors across an edge. Stratified samples are clustered
    // in RGB; the dominant cluster normally wins. Dark line art is optional.
    // Crisp mode intentionally converts partial alpha to binary coverage.
    static Bitmap PixelArtCrispGrid(Image img, int w, int h, bool preserveInk)
    {
        int sw = img.Width, sh = img.Height;
        if ((long)sw * sh > 40000000L || sw > 32768 || sh > 32768)
            throw new InvalidOperationException("Crisp conversion: source exceeds 40 megapixels or 32768 px per side. Resize the source first, or use Classic.");
        // 1:1 conversion to straight ARGB; no spatial filtering of the source.
        using (Bitmap source = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(source))
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImageUnscaled(img, 0, 0);
            }
            int sx = Math.Min(8, Math.Max(1, (int)Math.Ceiling((double)sw / w)));
            int sy = Math.Min(8, Math.Max(1, (int)Math.Ceiling((double)sh / h)));
            int[][] rows = new int[sy][];
            for (int j = 0; j < sy; j++) rows[j] = new int[sw];
            int[] xs = new int[w * sx];
            for (int x = 0; x < w; x++)
                for (int k = 0; k < sx; k++)
                    xs[x * sx + k] = Math.Min(sw - 1, (int)(((long)(2 * (x * sx + k) + 1) * sw) / (2L * w * sx)));
            int[] output = new int[checked(w * h)];
            CrispSampler sampler = new CrispSampler(sx, sy, rows, xs, preserveInk);
            BitmapData data = source.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < h; y++)
                {
                    for (int j = 0; j < sy; j++)
                    {
                        int yy = Math.Min(sh - 1, (int)(((long)(2 * (y * sy + j) + 1) * sh) / (2L * h * sy)));
                        Marshal.Copy(IntPtr.Add(data.Scan0, yy * data.Stride), rows[j], 0, sw);
                    }
                    for (int x = 0; x < w; x++)
                        output[y * w + x] = sampler.Sample(x);
                }
            }
            finally { source.UnlockBits(data); }
            return PixelArtWriteArgb(output, w, h);
        }
    }

    sealed class CrispSampler
    {
        readonly int sx, sy, samples;
        readonly int[][] rows;
        readonly int[] xs, counts, rs, gs, bs, sampleColors, sampleClusters;
        readonly bool preserveInk;

        internal CrispSampler(int sx, int sy, int[][] rows, int[] xs, bool preserveInk)
        {
            this.sx = sx; this.sy = sy; this.rows = rows; this.xs = xs; this.preserveInk = preserveInk;
            samples = sx * sy;
            counts = new int[samples]; rs = new int[samples]; gs = new int[samples]; bs = new int[samples];
            sampleColors = new int[samples]; sampleClusters = new int[samples];
        }

        internal int Sample(int x)
        {
            int visible = 0, clusters = 0;
            for (int j = 0; j < sy; j++)
            for (int k = 0; k < sx; k++)
            {
                int p = rows[j][xs[x * sx + k]];
                if (((uint)p >> 24) < 128) continue;
                int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                int best = -1, nearest = 32 * 32 * 10 + 1;
                for (int c = 0; c < clusters; c++)
                {
                    int dr = r - rs[c] / counts[c], dg = g - gs[c] / counts[c], db = b - bs[c] / counts[c];
                    int dist = 3 * dr * dr + 6 * dg * dg + db * db;
                    if (dist < nearest) { nearest = dist; best = c; }
                }
                if (best < 0)
                {
                    best = clusters++;
                    counts[best] = rs[best] = gs[best] = bs[best] = 0;
                }
                counts[best]++; rs[best] += r; gs[best] += g; bs[best] += b;
                sampleColors[visible] = p; sampleClusters[visible] = best; visible++;
            }
            if (visible * 2 < samples || visible == 0) return 0;
            int chosen = 0;
            for (int c = 1; c < clusters; c++)
                if (counts[c] > counts[chosen]) chosen = c;
            if (preserveInk)
            {
                int dominantLuma = PixelArtClusterLuma(rs[chosen], gs[chosen], bs[chosen], counts[chosen]);
                int ink = -1, inkLuma = 256;
                for (int c = 0; c < clusters; c++)
                {
                    int luma = PixelArtClusterLuma(rs[c], gs[c], bs[c], counts[c]);
                    // Keep a sufficiently supported dark line against a contrasting region.
                    // Requiring 22% coverage reduces isolated dark speckles.
                    if (counts[c] * 100 >= visible * 22 && luma <= 100 && dominantLuma - luma >= 55 && luma < inkLuma)
                    { ink = c; inkLuma = luma; }
                }
                if (ink >= 0) chosen = ink;
            }
            int cr = rs[chosen] / counts[chosen], cg = gs[chosen] / counts[chosen], cb = bs[chosen] / counts[chosen];
            int bestPixel = 0, bestDistance = int.MaxValue;
            for (int i = 0; i < visible; i++)
            {
                if (sampleClusters[i] != chosen) continue;
                int p = sampleColors[i];
                int dr = ((p >> 16) & 255) - cr, dg = ((p >> 8) & 255) - cg, db = (p & 255) - cb;
                int dist = 3 * dr * dr + 6 * dg * dg + db * db;
                if (dist < bestDistance) { bestDistance = dist; bestPixel = p; }
            }
            return bestPixel | unchecked((int)0xFF000000);
        }
    }

    // Remove narrow dark ridges before reducing the image to its final pixel grid.
    // A ridge must have lighter pixels on both sides; ordinary one-sided edges are kept.
    static Bitmap PixelArtLinelessGrid(Image img, int w, int h, int colors, bool dither, bool squareCorners)
    {
        int sw = Math.Min(img.Width, w * 4), sh = Math.Min(img.Height, h * 4);
        int[] source;
        using (Bitmap work = PixelArtResize(img, sw, sh, false))
            source = PixelArtReadArgb(work);

        int[] clean = PixelArtSuppressDarkRidges(source, sw, sh,
            Math.Max(1, Math.Min(3, Math.Min(sw / w, sh / h) - 1)));
        using (Bitmap work = PixelArtWriteArgb(clean, sw, sh))
        using (Bitmap grid = PixelArtCrispGrid(work, w, h, false))
        {
            int[] pixels = PixelArtReadArgb(grid);
            if (colors > 0) PixelArtScenicQuantize(pixels, w, h, colors, dither);
            if (squareCorners)
            {
                pixels = PixelArtSquareCorners(pixels, w, h);
                int[] reference;
                using (Bitmap original = PixelArtResize(img, w, h, false))
                    reference = PixelArtReadArgb(original);
                pixels = PixelArtRepairGaps(pixels, reference, w, h, 1);
                pixels = PixelArtRepairGaps(pixels, reference, w, h, 2);
                pixels = PixelArtRestoreCorners(pixels, reference, w, h);
                pixels = PixelArtRegularizeOrtho(pixels, reference, w, h, 2);
                pixels = PixelArtRepairGaps(pixels, reference, w, h, 1);
                pixels = PixelArtRepairGaps(pixels, reference, w, h, 2);
                pixels = PixelArtRestoreCorners(pixels, reference, w, h);
                pixels = PixelArtRegularizeOrtho(pixels, reference, w, h, 1);
                pixels = PixelArtSquareCorners(pixels, w, h);
                pixels = PixelArtRestoreCorners(pixels, reference, w, h);
            }
            return PixelArtWriteArgb(pixels, w, h);
        }
    }

    // Require a coherent interior, exterior and support in both axial directions.
    static int[] PixelArtSquareCorners(int[] pixels, int w, int h)
    {
        int[] output = (int[])pixels.Clone();
        const int similar = 10 * 24 * 24;
        const int distinct = 10 * 28 * 28;
        for (int y = 2; y < h - 2; y++)
        for (int x = 2; x < w - 2; x++)
        {
            int i = y * w + x, c = pixels[i], best = 0;
            if (((uint)c >> 24) < 128) continue;
            for (int dy = -1; dy <= 1; dy += 2)
            for (int dx = -1; dx <= 1; dx += 2)
            {
                int v = dy * w;
                int a = pixels[i + dx], b = pixels[i + v], d = pixels[i + dx + v];
                if (((uint)a >> 24) < 128 || ((uint)b >> 24) < 128 || ((uint)d >> 24) < 128) continue;
                int luma = PixelArtGeometryLuma(c);
                if (luma - PixelArtGeometryLuma(a) < 22000 ||
                    luma - PixelArtGeometryLuma(b) < 22000 ||
                    luma - PixelArtGeometryLuma(d) < 22000) continue;
                int spread = Math.Max(PixelArtGeometryDistance(a, b),
                    Math.Max(PixelArtGeometryDistance(a, d), PixelArtGeometryDistance(b, d)));
                if (spread > similar) continue;
                int contrast = Math.Min(PixelArtGeometryDistance(c, a),
                    Math.Min(PixelArtGeometryDistance(c, b), PixelArtGeometryDistance(c, d)));
                if (contrast < distinct) continue;
                if (PixelArtGeometryDistance(c, pixels[i - dx]) > similar ||
                    PixelArtGeometryDistance(c, pixels[i - v]) > similar) continue;
                bool horizontal = PixelArtGeometryDistance(a, pixels[i + 2 * dx]) <= similar ||
                    PixelArtGeometryDistance(d, pixels[i + 2 * dx + v]) <= similar;
                bool vertical = PixelArtGeometryDistance(b, pixels[i + 2 * v]) <= similar ||
                    PixelArtGeometryDistance(d, pixels[i + dx + 2 * v]) <= similar;
                int score = contrast - spread;
                if (!horizontal || !vertical || score <= best) continue;
                best = score;
                output[i] = d;
            }
        }
        return output;
    }

    // Copy palette colors only; never draw a new outline.
    static int[] PixelArtRepairGaps(int[] pixels, int[] reference, int w, int h, int gap)
    {
        int[] output = (int[])pixels.Clone();
        Point[] directions = { new Point(1, 0), new Point(0, 1), new Point(1, 1), new Point(1, -1) };
        const int similar = 3240;
        for (int y = 4; y < h - 4; y++)
        for (int x = 4; x < w - 4; x++)
        {
            int i = y * w + x, c = pixels[i], source = reference[i];
            if (((uint)c >> 24) < 128 || ((uint)source >> 24) < 128) continue;
            int current = PixelArtGeometryDistance(source, c), best = 0;
            foreach (Point direction in directions)
            {
                int step = direction.X + direction.Y * w;
                bool diagonal = direction.X != 0 && direction.Y != 0;
                for (int t = 1; t <= gap; t++)
                {
                    int li = i - t * step, ri = i + (gap + 1 - t) * step;
                    int a = pixels[li], b = pixels[ri];
                    if (((uint)a >> 24) < 128 || ((uint)b >> 24) < 128) continue;
                    int spread = PixelArtGeometryDistance(a, b);
                    if (spread > similar ||
                        PixelArtGeometryDistance(a, pixels[li - step]) > similar ||
                        PixelArtGeometryDistance(b, pixels[ri + step]) > similar) continue;
                    int contrast = Math.Min(PixelArtGeometryDistance(c, a), PixelArtGeometryDistance(c, b));
                    if (contrast < similar) continue;
                    if (gap == 2)
                    {
                        int other = pixels[i + (t == 1 ? step : -step)];
                        if (((uint)other >> 24) < 128 || PixelArtGeometryDistance(other, a) < similar ||
                            PixelArtGeometryDistance(other, b) < similar) continue;
                    }
                    int da = PixelArtGeometryDistance(source, a), db = PixelArtGeometryDistance(source, b);
                    int error = Math.Min(da, db);
                    if (error > 9000 || error > current + 1440) continue;
                    if (diagonal && (error + 1000 >= current || spread > 1440)) continue;
                    if (PixelArtGeometryDistance(reference[li], reference[ri]) > 16000) continue;
                    int score = contrast - spread + Math.Max(0, current - error);
                    if (score <= best) continue;
                    best = score;
                    output[i] = da <= db ? a : b;
                }
            }
        }
        return output;
    }

    static int[] PixelArtRestoreCorners(int[] pixels, int[] reference, int w, int h)
    {
        int[] output = (int[])pixels.Clone();
        const int similar = 5760;
        for (int y = 2; y < h - 2; y++)
        for (int x = 2; x < w - 2; x++)
        {
            int i = y * w + x, c = pixels[i], source = reference[i], best = 0;
            if (((uint)c >> 24) < 128 || ((uint)source >> 24) < 128) continue;
            int current = PixelArtGeometryDistance(source, c);
            for (int dx = -1; dx <= 1; dx += 2)
            for (int dy = -1; dy <= 1; dy += 2)
            {
                int v = dy * w;
                int a = pixels[i + dx], b = pixels[i + v], d = pixels[i + dx + v];
                int spread = Math.Max(PixelArtGeometryDistance(a, b),
                    Math.Max(PixelArtGeometryDistance(a, d), PixelArtGeometryDistance(b, d)));
                if (spread > 4000) continue;
                int contrast = Math.Min(PixelArtGeometryDistance(c, a),
                    Math.Min(PixelArtGeometryDistance(c, b), PixelArtGeometryDistance(c, d)));
                if (contrast < 4000) continue;
                if (PixelArtGeometryDistance(c, pixels[i - dx]) > similar ||
                    PixelArtGeometryDistance(c, pixels[i - v]) > similar) continue;
                bool horizontal = PixelArtGeometryDistance(a, pixels[i + 2 * dx]) <= similar ||
                    PixelArtGeometryDistance(d, pixels[i + 2 * dx + v]) <= similar;
                bool vertical = PixelArtGeometryDistance(b, pixels[i + 2 * v]) <= similar ||
                    PixelArtGeometryDistance(d, pixels[i + dx + 2 * v]) <= similar;
                int error = PixelArtGeometryDistance(source, d);
                if (!horizontal || !vertical || error + 1200 >= current) continue;
                int score = contrast - spread + Math.Max(0, current - error);
                if (score <= best) continue;
                best = score;
                output[i] = d;
            }
        }
        return output;
    }

    // Prefer small information loss over broken rectangles and interrupted rows of windows.
    static int[] PixelArtRegularizeOrtho(int[] pixels, int[] reference, int w, int h, int passes)
    {
        int[] work = (int[])pixels.Clone();
        const int similar = 3600;
        const int contrastMin = 3600;
        for (int pass = 0; pass < passes; pass++)
        {
            int[] output = (int[])work.Clone();
            for (int y = 3; y < h - 3; y++)
            for (int x = 3; x < w - 3; x++)
            {
                int i = y * w + x;
                int c = work[i], src = reference[i];
                if (((uint)c >> 24) < 128 || ((uint)src >> 24) < 128) continue;
                int current = PixelArtGeometryDistance(src, c);
                int bestColor = c, bestScore = 0;

                int l = work[i - 1], r = work[i + 1];
                if (((uint)l >> 24) >= 128 && ((uint)r >> 24) >= 128 && PixelArtGeometryDistance(l, r) <= similar)
                {
                    int runL = PixelArtAxisRunLength(work, new Size(w, h), new Point(x, y), new Point(-1, 0), l, similar);
                    int runR = PixelArtAxisRunLength(work, new Size(w, h), new Point(x, y), new Point(1, 0), r, similar);
                    int contrast = Math.Min(PixelArtGeometryDistance(c, l), PixelArtGeometryDistance(c, r));
                    int upper = work[i - w], lower = work[i + w];
                    int support = 0;
                    if (((uint)upper >> 24) >= 128 && PixelArtGeometryDistance(upper, l) > similar) support++;
                    if (((uint)lower >> 24) >= 128 && PixelArtGeometryDistance(lower, l) > similar) support++;
                    int errorL = PixelArtGeometryDistance(src, l), errorR = PixelArtGeometryDistance(src, r);
                    int error = Math.Min(errorL, errorR);
                    if (runL + runR >= 3 && contrast >= contrastMin && support >= 1 && error <= current + 2200)
                    {
                        int score = contrast + (runL + runR) * 900 + Math.Max(0, current - error);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestColor = errorL <= errorR ? l : r;
                        }
                    }
                }

                int u = work[i - w], d = work[i + w];
                if (((uint)u >> 24) >= 128 && ((uint)d >> 24) >= 128 && PixelArtGeometryDistance(u, d) <= similar)
                {
                    int runU = PixelArtAxisRunLength(work, new Size(w, h), new Point(x, y), new Point(0, -1), u, similar);
                    int runD = PixelArtAxisRunLength(work, new Size(w, h), new Point(x, y), new Point(0, 1), d, similar);
                    int contrast = Math.Min(PixelArtGeometryDistance(c, u), PixelArtGeometryDistance(c, d));
                    int left = work[i - 1], right = work[i + 1];
                    int support = 0;
                    if (((uint)left >> 24) >= 128 && PixelArtGeometryDistance(left, u) > similar) support++;
                    if (((uint)right >> 24) >= 128 && PixelArtGeometryDistance(right, u) > similar) support++;
                    int errorU = PixelArtGeometryDistance(src, u), errorD = PixelArtGeometryDistance(src, d);
                    int error = Math.Min(errorU, errorD);
                    if (runU + runD >= 3 && contrast >= contrastMin && support >= 1 && error <= current + 2200)
                    {
                        int score = contrast + (runU + runD) * 900 + Math.Max(0, current - error);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestColor = errorU <= errorD ? u : d;
                        }
                    }
                }

                if (bestScore > 0) output[i] = bestColor;
            }
            work = output;
        }
        return work;
    }

    static int PixelArtAxisRunLength(int[] pixels, Size size, Point origin, Point direction, int color, int similar)
    {
        const int maxLen = 3;
        int w = size.Width, h = size.Height;
        int x = origin.X, y = origin.Y, dx = direction.X, dy = direction.Y;
        int length = 0;
        for (int step = 1; step <= maxLen; step++)
        {
            int nx = x + dx * step, ny = y + dy * step;
            if (nx < 0 || nx >= w || ny < 0 || ny >= h) break;
            int p = pixels[ny * w + nx];
            if (((uint)p >> 24) < 128 || PixelArtGeometryDistance(p, color) > similar) break;
            length++;
        }
        return length;
    }

    static int PixelArtGeometryDistance(int a, int b)
    {
        if (((uint)a >> 24) < 128 || ((uint)b >> 24) < 128) return int.MaxValue;
        int r = ((a >> 16) & 255) - ((b >> 16) & 255);
        int g = ((a >> 8) & 255) - ((b >> 8) & 255);
        int bl = (a & 255) - (b & 255);
        return 3 * r * r + 6 * g * g + bl * bl;
    }

    static int PixelArtGeometryLuma(int p)
    {
        return 299 * ((p >> 16) & 255) + 587 * ((p >> 8) & 255) + 114 * (p & 255);
    }

    static int[] PixelArtSuppressDarkRidges(int[] pixels, int w, int h, int radius)
    {
        int[] output = (int[])pixels.Clone();
        int[] luma = Array.ConvertAll(pixels, delegate(int p) {
            return (299 * ((p >> 16) & 255) + 587 * ((p >> 8) & 255) + 114 * (p & 255)) / 1000;
        });
        Point[] directions = { new Point(1, 0), new Point(0, 1), new Point(1, 1), new Point(1, -1) };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            if (((uint)pixels[i] >> 24) < 128 || luma[i] >= 150) continue;
            int best = 0;
            for (int r = 1; r <= radius; r++)
            foreach (Point direction in directions)
            {
                int ax = x + r * direction.X, ay = y + r * direction.Y;
                int bx = x - r * direction.X, by = y - r * direction.Y;
                if (ax < 0 || ax >= w || ay < 0 || ay >= h ||
                    bx < 0 || bx >= w || by < 0 || by >= h) continue;
                int a = ay * w + ax, b = by * w + bx;
                if (((uint)pixels[a] >> 24) < 128 || ((uint)pixels[b] >> 24) < 128) continue;
                int lift = Math.Min(luma[a], luma[b]) - luma[i];
                int score = lift - 4 * (r - 1);
                if (lift < 22 || score <= best) continue;
                best = score;
                // Copy the darker neighboring color instead of creating a bright halo.
                int replacement = luma[a] <= luma[b] ? pixels[a] : pixels[b];
                output[i] = (pixels[i] & unchecked((int)0xFF000000)) | (replacement & 0xFFFFFF);
            }
        }
        return output;
    }

    static int PixelArtClusterLuma(int r, int g, int b, int count)
    {
        return (int)((299L * r + 587L * g + 114L * b) / (1000L * count));
    }

    // Exact nearest-neighbor on straight ARGB, including alpha. Integer scales
    // replicate each pixel into an identical N x N block. No GDI+ resampling.
    // Stream rows to keep the extra memory independent of output height.
    static Bitmap PixelArtExactScale(Bitmap source, int w, int h)
    {
        int sw = source.Width, sh = source.Height;
        Bitmap result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        try
        {
            BitmapData src = source.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                BitmapData dst = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int[] input = new int[sw], output = new int[w], xs = new int[w];
                    for (int x = 0; x < w; x++) xs[x] = (int)(((2L * x + 1) * sw) / (2L * w));
                    int last = -1;
                    for (int y = 0; y < h; y++)
                    {
                        int yy = (int)(((2L * y + 1) * sh) / (2L * h));
                        if (yy != last)
                        {
                            Marshal.Copy(IntPtr.Add(src.Scan0, yy * src.Stride), input, 0, sw);
                            for (int x = 0; x < w; x++) output[x] = input[xs[x]];
                            last = yy;
                        }
                        Marshal.Copy(output, 0, IntPtr.Add(dst.Scan0, y * dst.Stride), w);
                    }
                }
                finally { result.UnlockBits(dst); }
            }
            finally { source.UnlockBits(src); }
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    static Bitmap PixelArtPreview(Image img, int maxW, int maxH, bool nearest)
    {
        double ratio = Math.Min((double)maxW / img.Width, (double)maxH / img.Height);
        if (nearest && ratio >= 1.0) ratio = Math.Floor(ratio);
        int w = Math.Max(1, (int)Math.Floor(img.Width * ratio));
        int h = Math.Max(1, (int)Math.Floor(img.Height * ratio));
        if (nearest && img is Bitmap && ((Bitmap)img).PixelFormat == PixelFormat.Format32bppArgb)
            return PixelArtExactScale((Bitmap)img, w, h);
        return PixelArtResize(img, w, h, nearest);
    }

    static Bitmap PixelArtResize(Image source, int w, int h, bool nearest)
    {
        Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        try {
            using (Graphics g = Graphics.FromImage(bmp))
            using (ImageAttributes attrs = new ImageAttributes())
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.InterpolationMode = nearest ? System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor : System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = nearest ? System.Drawing.Drawing2D.PixelOffsetMode.Half : System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                attrs.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attrs);
            }
            return bmp;
        } catch { bmp.Dispose(); throw; }
    }

    // Independent RotSprite-style rotation; no optional subpixel offset search.
    static void PixelArtRotationGeometry(Size size, int angle,
        out int w, out int h, out double cos, out double sin)
    {
        int width = size.Width, height = size.Height;
        int normalized = ((angle % 360) + 360) % 360;
        // Exact values avoid accidental extra rows/columns for right angles.
        switch (normalized)
        {
            case 0: cos = 1; sin = 0; break;
            case 90: cos = 0; sin = 1; break;
            case 180: cos = -1; sin = 0; break;
            case 270: cos = 0; sin = -1; break;
            default:
                double rad = normalized * Math.PI / 180.0;
                cos = Math.Cos(rad); sin = Math.Sin(rad); break;
        }
        w = Math.Max(1, (int)Math.Ceiling(width * Math.Abs(cos) + height * Math.Abs(sin) - 1e-9));
        h = Math.Max(1, (int)Math.Ceiling(width * Math.Abs(sin) + height * Math.Abs(cos) - 1e-9));
    }

    static void PixelArtRotationDimensions(Size size, int angle,
        bool rotSprite, int factor, out int w, out int h)
    {
        double cos, sin;
        int width = size.Width, height = size.Height;
        PixelArtRotationGeometry(size, angle, out w, out h, out cos, out sin);
        // Three Scale2x passes require 64 times the native pixel count.
        // Cap the largest working array at 64 MiB; no silent quality fallback.
        if (rotSprite && angle % 90 != 0 && (long)width * height > 262144L)
            throw new InvalidOperationException("RotSprite: maximum 262,144 source pixels for non-right-angle rotation. Use a smaller sprite or Nearest Neighbor.");
        long finalW = (long)w * factor, finalH = (long)h * factor;
        if (finalW > 16384 || finalH > 16384 || finalW * finalH > 40000000L)
            throw new InvalidOperationException("Output too large. Choose a smaller scale (max. 40 megapixels).");
        w = (int)finalW; h = (int)finalH;
    }

    static int[] PixelArtReadArgb(Bitmap bitmap, bool normalizeTransparent = false)
    {
        int w = bitmap.Width, h = bitmap.Height;
        int[] pixels = new int[checked(w * h)];
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try {
            for (int y = 0; y < h; y++)
            {
                int start = y * w;
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, start, w);
                // Normalize only for callers that match sprite edges.
                if (normalizeTransparent)
                    for (int x = 0; x < w; x++)
                        if ((pixels[start + x] & unchecked((int)0xFF000000)) == 0) pixels[start + x] = 0;
            }
        } finally { bitmap.UnlockBits(data); }
        return pixels;
    }

    static Bitmap PixelArtWriteArgb(int[] pixels, int w, int h)
    {
        Bitmap bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        try {
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try {
                for (int y = 0; y < h; y++)
                    Marshal.Copy(pixels, y * w, IntPtr.Add(data.Scan0, y * data.Stride), w);
            } finally { bitmap.UnlockBits(data); }
            return bitmap;
        } catch { bitmap.Dispose(); throw; }
    }

    // Standard Scale2x/EPX: choose existing colors from the cross-shaped neighborhood.
    // Edges are clamped; fully transparent pixels are normalized before this pass.
    static int[] PixelArtScale2x(int[] input, int w, int h)
    {
        int stride = checked(w * 2);
        int[] output = new int[checked(stride * h * 2)];
        for (int y = 0; y < h; y++)
        {
            int row = y * w, up = Math.Max(0, y - 1) * w, down = Math.Min(h - 1, y + 1) * w;
            int target = y * 2 * stride;
            for (int x = 0; x < w; x++)
            {
                int e = input[row + x], b = input[up + x], d = input[row + Math.Max(0, x - 1)];
                int f = input[row + Math.Min(w - 1, x + 1)], hh = input[down + x];
                int a0 = e, a1 = e, a2 = e, a3 = e;
                if (b != hh && d != f)
                {
                    if (d == b) a0 = d;
                    if (b == f) a1 = f;
                    if (d == hh) a2 = d;
                    if (hh == f) a3 = f;
                }
                int i = target + x * 2;
                output[i] = a0; output[i + 1] = a1;
                output[i + stride] = a2; output[i + stride + 1] = a3;
            }
        }
        return output;
    }

    static Bitmap PixelArtRotate(Bitmap source, int angle, bool rotSprite)
    {
        int w, h;
        PixelArtRotationDimensions(new Size(source.Width, source.Height), angle, rotSprite, 1, out w, out h);
        double cos, sin;
        PixelArtRotationGeometry(new Size(source.Width, source.Height), angle, out w, out h, out cos, out sin);
        int sw = source.Width, sh = source.Height;
        // RGB under zero alpha is irrelevant for edge matching; keep partial alpha intact.
        int[] pixels = PixelArtReadArgb(source, true);
        int magnification = 1;
        if (rotSprite && angle % 90 != 0)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                pixels = PixelArtScale2x(pixels, sw, sh);
                sw *= 2; sh *= 2; magnification *= 2;
            }
        }
        // Inverse map output pixel centers into the magnified sprite. Positive angles
        // rotate clockwise (screen coordinates). Uncovered areas are transparent.
        // The combined rotate/downsample avoids allocating an 8x rotated canvas.
        int[] rotated = new int[checked(w * h)];
        double stepX = cos * magnification, stepY = -sin * magnification;
        for (int y = 0; y < h; y++)
        {
            double dy = y + 0.5 - h / 2.0, dx = 0.5 - w / 2.0;
            double sx0 = sw / 2.0 + (cos * dx + sin * dy) * magnification;
            double sy0 = sh / 2.0 + (-sin * dx + cos * dy) * magnification;
            for (int x = 0; x < w; x++)
            {
                int sx = (int)Math.Floor(sx0 + x * stepX), sy = (int)Math.Floor(sy0 + x * stepY);
                if (sx >= 0 && sx < sw && sy >= 0 && sy < sh)
                    rotated[y * w + x] = pixels[sy * sw + sx];
            }
        }
        return PixelArtWriteArgb(rotated, w, h);
    }

    // Median Cut: adaptive RGB palette, weighted by the frequency of visible colors.
    // Alpha is preserved separately; fully transparent pixels do not affect the palette.
    sealed class PixelArtColorCount
    {
        public int R, G, B, Count;
        public PixelArtColorCount(int rgb, int count)
        {
            R = (rgb >> 16) & 255; G = (rgb >> 8) & 255; B = rgb & 255; Count = count;
        }
        public int Channel(int axis) { return axis == 0 ? R : (axis == 1 ? G : B); }
    }

    sealed class PixelArtColorBox
    {
        public List<PixelArtColorCount> Colors;
        public int Axis, Range, Weight;
        public PixelArtColorBox(List<PixelArtColorCount> colors)
        {
            Colors = colors;
            int[] min = { 255, 255, 255 }, max = { 0, 0, 0 };
            foreach (PixelArtColorCount c in colors)
            {
                Weight += c.Count;
                for (int a = 0; a < 3; a++)
                {
                    int v = c.Channel(a);
                    min[a] = Math.Min(min[a], v); max[a] = Math.Max(max[a], v);
                }
            }
            for (int a = 0; a < 3; a++)
                if (max[a] - min[a] > Range) { Axis = a; Range = max[a] - min[a]; }
        }
        public Color Average()
        {
            long r = 0, g = 0, b = 0;
            foreach (PixelArtColorCount c in Colors)
            { r += (long)c.R * c.Count; g += (long)c.G * c.Count; b += (long)c.B * c.Count; }
            return Color.FromArgb((int)((r + Weight / 2) / Weight),
                (int)((g + Weight / 2) / Weight), (int)((b + Weight / 2) / Weight));
        }
    }

    static List<Color> PixelArtMakePalette(Dictionary<int, int> histogram, int limit, bool crisp)
    {
        List<Color> palette = new List<Color>();
        if (histogram.Count == 0) return palette;
        List<PixelArtColorCount> colors = new List<PixelArtColorCount>();
        foreach (KeyValuePair<int, int> entry in histogram)
            colors.Add(new PixelArtColorCount(entry.Key, entry.Value));
        List<PixelArtColorBox> boxes = new List<PixelArtColorBox>();
        boxes.Add(new PixelArtColorBox(colors));
        while (boxes.Count < limit)
        {
            int best = -1;
            long score = -1;
            for (int i = 0; i < boxes.Count; i++)
            {
                PixelArtColorBox candidate = boxes[i];
                if (candidate.Colors.Count < 2 || candidate.Range == 0) continue;
                long current = (long)candidate.Range * candidate.Weight;
                if (current > score) { score = current; best = i; }
            }
            if (best < 0) break;
            PixelArtColorBox box = boxes[best];
            int axis = box.Axis;
            box.Colors.Sort(delegate(PixelArtColorCount a, PixelArtColorCount b) {
                int cmp = a.Channel(axis).CompareTo(b.Channel(axis));
                if (cmp != 0) return cmp;
                int rgbA = (a.R << 16) | (a.G << 8) | a.B;
                int rgbB = (b.R << 16) | (b.G << 8) | b.B;
                return rgbA.CompareTo(rgbB);
            });
            int sum = 0, split = 0;
            while (split < box.Colors.Count - 1)
            {
                sum += box.Colors[split++].Count;
                if ((long)sum * 2 >= box.Weight) break;
            }
            boxes[best] = new PixelArtColorBox(box.Colors.GetRange(0, split));
            boxes.Add(new PixelArtColorBox(box.Colors.GetRange(split, box.Colors.Count - split)));
        }
        foreach (PixelArtColorBox box in boxes)
        {
            Color mean = box.Average();
            if (!crisp) { palette.Add(mean); continue; }
            PixelArtColorCount best = null;
            int bestDistance = int.MaxValue;
            foreach (PixelArtColorCount c in box.Colors)
            {
                int dr = c.R - mean.R, dg = c.G - mean.G, db = c.B - mean.B;
                int distance = 3 * dr * dr + 6 * dg * dg + db * db;
                if (best == null || distance < bestDistance || (distance == bestDistance && c.Count > best.Count))
                { best = c; bestDistance = distance; }
            }
            palette.Add(Color.FromArgb(best.R, best.G, best.B));
        }
        return palette;
    }

    static Color PixelArtNearestColor(List<Color> palette, double r, double g, double b)
    {
        double bestDistance = double.MaxValue;
        Color best = palette[0];
        foreach (Color c in palette)
        {
            double dr = r - c.R, dg = g - c.G, db = b - c.B;
            double distance = dr * dr + dg * dg + db * db;
            if (distance < bestDistance) { bestDistance = distance; best = c; }
        }
        return best;
    }

    static double PixelArtClamp(double v) { return Math.Max(0.0, Math.Min(255.0, v)); }

    // Floyd-Steinberg error diffusion, on the small pixel grid BEFORE enlargement.
    // Do not propagate error to fully transparent pixels.
    struct PixelArtDiffusion
    {
        readonly Color[] pixels;
        readonly int width, height;
        readonly double[] er, eg, eb;

        internal PixelArtDiffusion(Color[] pixels, Size size, double[] er, double[] eg, double[] eb)
        {
            this.pixels = pixels;
            width = size.Width; height = size.Height;
            this.er = er; this.eg = eg; this.eb = eb;
        }

        internal void Add(int x, int y, double r, double g, double b, double weight)
        {
            if (x < 0 || x >= width || y < 0 || y >= height) return;
            int i = y * width + x;
            if (pixels[i].A == 0) return;
            er[i] += r * weight; eg[i] += g * weight; eb[i] += b * weight;
        }
    }

    static void PixelArtReducePalette(Bitmap grid, int limit, bool dither, bool crisp)
    {
        int width = grid.Width, height = grid.Height;
        int length = checked(width * height);
        Color[] pixels = new Color[length];
        Dictionary<int, int> histogram = new Dictionary<int, int>();
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Color c = grid.GetPixel(x, y);
            pixels[y * width + x] = c;
            if (c.A == 0) continue;
            int rgb = c.ToArgb() & 0xFFFFFF, count;
            histogram.TryGetValue(rgb, out count);
            histogram[rgb] = count + 1;
        }
        if (histogram.Count <= limit) return;
        List<Color> palette = PixelArtMakePalette(histogram, limit, crisp);
        double[] er = dither ? new double[length] : null;
        double[] eg = dither ? new double[length] : null;
        double[] eb = dither ? new double[length] : null;
        PixelArtDiffusion diffusion = new PixelArtDiffusion(pixels, new Size(width, height), er, eg, eb);
        Dictionary<int, Color> cache = new Dictionary<int, Color>();
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            Color c = pixels[i];
            if (c.A == 0) continue;
            double r = c.R, g = c.G, b = c.B;
            Color q;
            if (dither)
            {
                r = PixelArtClamp(r + er[i]); g = PixelArtClamp(g + eg[i]); b = PixelArtClamp(b + eb[i]);
                q = PixelArtNearestColor(palette, r, g, b);
                double dr = r - q.R, dg = g - q.G, db = b - q.B;
                diffusion.Add(x + 1, y, dr, dg, db, 7.0 / 16.0);
                diffusion.Add(x - 1, y + 1, dr, dg, db, 3.0 / 16.0);
                diffusion.Add(x, y + 1, dr, dg, db, 5.0 / 16.0);
                diffusion.Add(x + 1, y + 1, dr, dg, db, 1.0 / 16.0);
            }
            else
            {
                int rgb = c.ToArgb() & 0xFFFFFF;
                if (!cache.TryGetValue(rgb, out q))
                { q = PixelArtNearestColor(palette, r, g, b); cache[rgb] = q; }
            }
            grid.SetPixel(x, y, Color.FromArgb(c.A, q.R, q.G, q.B));
        }
    }

    static readonly int[,] PixelArtBayer4 = new int[,]
    {
        { 0, 8, 2, 10 },
        { 12, 4, 14, 6 },
        { 3, 11, 1, 9 },
        { 15, 7, 13, 5 }
    };

    static Bitmap PixelArtScenicDitherGrid(Image img, int w, int h, int colors, bool dither)
    {
        int[] pixels;
        using (Bitmap grid = PixelArtResize(img, w, h, false))
            pixels = PixelArtReadArgb(grid);

        // Smooth similar colors only. Do not average across strong edges.
        int[] region = new int[pixels.Length];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x, p = pixels[i];
            if (((uint)p >> 24) < 128) continue;
            int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
            int sr = r * 4, sg = g * 4, sb = b * 4, weight = 4;
            for (int yy = Math.Max(0, y - 1); yy <= Math.Min(h - 1, y + 1); yy++)
            for (int xx = Math.Max(0, x - 1); xx <= Math.Min(w - 1, x + 1); xx++)
            {
                if (xx == x && yy == y) continue;
                int q = pixels[yy * w + xx];
                if (((uint)q >> 24) < 128) continue;
                int qr = (q >> 16) & 255, qg = (q >> 8) & 255, qb = q & 255;
                int dr = r - qr, dg = g - qg, db = b - qb;
                if (3 * dr * dr + 6 * dg * dg + db * db > 10 * 32 * 32) continue;
                sr += qr; sg += qg; sb += qb; weight++;
            }
            region[i] = unchecked((int)0xFF000000) | (((sr + weight / 2) / weight) << 16)
                | (((sg + weight / 2) / weight) << 8) | ((sb + weight / 2) / weight);
        }
        if (colors > 0) PixelArtScenicQuantize(region, w, h, colors, dither);
        return PixelArtWriteArgb(region, w, h);
    }

    struct ScenicLab
    {
        internal double L, A, B;
        internal ScenicLab(double l, double a, double b) { L = l; A = a; B = b; }
    }

    static double ScenicLinear(int c)
    {
        double v = c / 255.0;
        return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    static ScenicLab ScenicToLab(int rgb)
    {
        double r = ScenicLinear((rgb >> 16) & 255), g = ScenicLinear((rgb >> 8) & 255), b = ScenicLinear(rgb & 255);
        double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1.0 / 3.0);
        double m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1.0 / 3.0);
        double s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1.0 / 3.0);
        return new ScenicLab(0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    static double ScenicDistance(ScenicLab a, ScenicLab b)
    {
        double dl = a.L - b.L, da = a.A - b.A, db = a.B - b.B;
        return dl * dl + da * da + db * db;
    }

    static void PixelArtScenicQuantize(int[] pixels, int w, int h, int limit, bool dither)
    {
        Dictionary<int, int> histogram = new Dictionary<int, int>();
        foreach (int p in pixels)
        {
            if (((uint)p >> 24) == 0) continue;
            int rgb = p & 0xFFFFFF, count;
            histogram.TryGetValue(rgb, out count);
            histogram[rgb] = count + 1;
        }
        if (histogram.Count <= limit) return;
        List<Color> palette = PixelArtMakePalette(histogram, limit, false);
        ScenicLab[] centers = new ScenicLab[palette.Count];
        int centerIndex = 0;
        foreach (Color color in palette) centers[centerIndex++] = ScenicToLab(color.ToArgb());
        Dictionary<int, ScenicLab> labs = new Dictionary<int, ScenicLab>();
        int[] original = dither ? (int[])pixels.Clone() : pixels;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x, p = original[i];
            if (((uint)p >> 24) == 0) continue;
            int rgb = p & 0xFFFFFF;
            ScenicLab value;
            if (!labs.TryGetValue(rgb, out value))
            {
                value = ScenicToLab(rgb);
                labs.Add(rgb, value);
            }
            int best = 0, second = -1;
            double firstDistance = double.MaxValue, secondDistance = double.MaxValue;
            for (int k = 0; k < centers.Length; k++)
            {
                double distance = ScenicDistance(value, centers[k]);
                if (distance < firstDistance)
                {
                    second = best; secondDistance = firstDistance;
                    best = k; firstDistance = distance;
                }
                else if (distance < secondDistance)
                { second = k; secondDistance = distance; }
            }
            // Ordered dithering between nearby palette colors, not separate RGB levels.
            if (dither && second >= 0 && second != best && firstDistance > 0.000025)
            {
                ScenicLab a = centers[best], b = centers[second];
                double dl = b.L - a.L, da = b.A - a.A, db = b.B - a.B;
                double length = dl * dl + da * da + db * db;
                if (length > 0.000001 && length <= 0.01)
                {
                    double t = ((value.L - a.L) * dl + (value.A - a.A) * da + (value.B - a.B) * db) / length;
                    // Reduce the pattern on strong edges; leave exact colors unchanged.
                    if (t > 0.0 && t <= 0.5 && PixelArtScenicFlat(original, w, h, x, y))
                    {
                        double threshold = (PixelArtBayer4[y & 3, x & 3] + 0.5) / 16.0;
                        if (threshold < t * 0.85) best = second;
                    }
                }
            }
            pixels[i] = palette[best].ToArgb();
        }
    }

    static bool PixelArtScenicFlat(int[] pixels, int w, int h, int x, int y)
    {
        int p = pixels[y * w + x];
        int r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
        for (int yy = Math.Max(0, y - 1); yy <= Math.Min(h - 1, y + 1); yy++)
        for (int xx = Math.Max(0, x - 1); xx <= Math.Min(w - 1, x + 1); xx++)
        {
            int q = pixels[yy * w + xx];
            if (((uint)q >> 24) == 0) return false;
            int dr = r - ((q >> 16) & 255), dg = g - ((q >> 8) & 255), db = b - (q & 255);
            if (3 * dr * dr + 6 * dg * dg + db * db > 10 * 28 * 28) return false;
        }
        return true;
    }

    static void AbrirJanelaASCIIArt(List<string> arquivos)
    {
        using (Form form = new SakiWindow {
            Text = "SAKI | Create ASCII Art - " + arquivos.Count + " image(s)",
            ClientSize = new Size(390, 243),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        })
        {
            Label lblLargura = new Label {
                Text = "Width (characters):", Left = 18, Top = 22, Width = 152
            };
            NumericUpDown largura = new NumericUpDown {
                Left = 176, Top = 18, Width = 184,
                Minimum = 10, Maximum = 300, Value = 100
            };
            CheckBox chkInverter = new CheckBox {
                Text = "Invert brightness (for dark backgrounds)",
                Left = 18, Top = 62, Width = 344, Height = 24
            };
            ComboBox colorMode = new ComboBox { Left=18,Top=96,Width=344,DropDownStyle=ComboBoxStyle.DropDownList };
            colorMode.Items.AddRange(new object[]{"Black & White (text)","Color (HTML)"}); colorMode.SelectedIndex=0;
            Label lblInfo = new Label {
                Text = "B&W: .txt | Color: .html (open in browser). Originals kept.\n" +
                       "Use a monospaced font (e.g. Consolas) to view the art.",
                Left = 18, Top = 137, Width = 350, Height = 42,
                ForeColor = Color.FromArgb(116, 38, 69)
            };
            Button btnOk = new Button {
                Text = "Execute", Left = 254, Top = 196, Width = 107,
                Height = 32, DialogResult = DialogResult.OK
            };
            Button btnCancel = new Button {
                Text = "Cancel", Left = 139, Top = 196, Width = 105,
                Height = 32, DialogResult = DialogResult.Cancel
            };
            form.Controls.AddRange(new Control[] {
                lblLargura, largura, chkInverter, colorMode, lblInfo, btnOk, btnCancel
            });
            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;

            if (form.ShowDialog() != DialogResult.OK) return;
            int colunas = (int)largura.Value;
            bool inverter = chkInverter.Checked;
            bool color = colorMode.SelectedIndex==1;
            form.Hide();

            int processados = 0;
            List<string> falhas = new List<string>();
            foreach (string arq in arquivos)
            {
                string temporario = null;
                try
                {
                    using (Image img = CarregarImagem(arq))
                    {
                        string arte = ConverterImagemParaASCII(img, colunas, inverter, color);
                        string pasta = Path.GetDirectoryName(arq);
                        string nome = Path.GetFileNameWithoutExtension(arq);
                        string destinoBase = Path.Combine(pasta, nome + "_ASCII");
                        string candidato = Path.Combine(pasta, ".saki-" + Guid.NewGuid().ToString("N") + ".tmp");
                        using (FileStream output = new FileStream(candidato, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            temporario = candidato;
                            using (StreamWriter writer = new StreamWriter(output, new UTF8Encoding(false))) writer.Write(arte);
                        }
                        MoverConversaoSemSobrescrever(temporario, destinoBase + (color ? ".html" : ".txt"));
                        temporario = null;
                        processados++;
                    }
                }
                catch (Exception ex)
                {
                    falhas.Add(arq + ": " + ex.Message);
                }
                finally { LimparTemporario(temporario, falhas); }
            }
            MostrarRelatorioLote("SAKI | ASCII Art", processados + " / " + arquivos.Count + " ASCII Art file(s) created. Originals kept.", falhas);
        }
    }

    static string ConverterImagemParaASCII(Image img, int colunas, bool inverter, bool color)
    {
        // 0.5 compensa a proporcao vertical habitual de caracteres monoespacados.
        int linhas = Math.Max(1, (int)Math.Min(2000, Math.Round(
            (double)img.Height / img.Width * colunas * 0.5)));
        const string escala = "@%#*+=-:. "; // preto -> branco
        StringBuilder texto = new StringBuilder((colunas + Environment.NewLine.Length) * linhas);

        if(color) texto.Append("<!doctype html><meta charset=\"utf-8\"><title>SAKI ASCII Art</title><pre style=\"font:12px/1 Consolas,monospace;white-space:pre;background:").Append(inverter?"#000":"#fff").Append(";margin:0\">");
        using (Bitmap miniatura = new Bitmap(colunas, linhas, PixelFormat.Format24bppRgb))
        {
            using (Graphics g = Graphics.FromImage(miniatura))
            {
                g.Clear(Color.White);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(img, new Rectangle(0, 0, colunas, linhas));
            }
            for (int y = 0; y < linhas; y++)
            {
                for (int x = 0; x < colunas; x++)
                {
                    Color c = miniatura.GetPixel(x, y);
                    double brilho = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
                    int indice = (int)Math.Round(brilho * (escala.Length - 1));
                    if (inverter) indice = escala.Length - 1 - indice;
                    if(color) texto.Append("<span style=\"color:#").Append(c.R.ToString("X2")).Append(c.G.ToString("X2")).Append(c.B.ToString("X2")).Append("\">").Append(escala[indice]).Append("</span>");
                    else texto.Append(escala[indice]);
                }
                texto.AppendLine();
            }
        }
        if(color) texto.Append("</pre>");
        return texto.ToString();
    }

    static void ProcessarRotacao(List<string> arquivos)
    {
        RotateFlipType transform;
        using (Form form = new SakiWindow { Text="SAKI | Rotate", ClientSize=new Size(340,142), StartPosition=FormStartPosition.CenterScreen, FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false, MinimizeBox=false, BackColor=Color.White })
        {
            Label label=new Label { Text="Choose transformation:", Left=16,Top=14,Width=308 };
            ComboBox choice=new ComboBox { Left=16,Top=39,Width=308,DropDownStyle=ComboBoxStyle.DropDownList };
            choice.Items.AddRange(new object[]{"Mirror horizontal (left / right)","Mirror vertical (top / bottom)","90° clockwise","180°","270° clockwise"}); choice.SelectedIndex=2;
            Button ok=new Button {Text="Apply",Left=224,Top=97,Width=100,DialogResult=DialogResult.OK};
            Button cancel=new Button {Text="Cancel",Left=116,Top=97,Width=100,DialogResult=DialogResult.Cancel};
            form.Controls.AddRange(new Control[]{label,choice,ok,cancel});form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()!=DialogResult.OK)return;
            transform=new[]{RotateFlipType.RotateNoneFlipX,RotateFlipType.RotateNoneFlipY,RotateFlipType.Rotate90FlipNone,RotateFlipType.Rotate180FlipNone,RotateFlipType.Rotate270FlipNone}[choice.SelectedIndex];
        }
        int processados = 0;
        List<string> falhas = new List<string>();
        foreach (string arq in arquivos)
        {
            string temporario = null;
            try
            {
                ImageFormat formato = FormatoDeArquivo(arq);
                using (FileStream origem = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (Image img = LerImagemConversao(origem))
                {
                    VerificarImagemEstatica(img);
                    img.RotateFlip(transform);
                    GravarImagemVerificada(img, Path.GetDirectoryName(arq), formato, ref temporario);
                }
                CopiarBackup(arq);
                File.Replace(temporario, arq, null);
                temporario = null;
                processados++;
            }
            catch (Exception ex) { falhas.Add(arq + ": " + ex.Message); }
            finally { LimparTemporario(temporario, falhas); }
        }
        MostrarRelatorioLote("SAKI | Rotate", "Rotated: " + processados + " / " + arquivos.Count + "\r\nOriginal copies kept in BACKUP.", falhas);
    }

    static void AbrirJanelaRenomear(List<string> arquivos)
    {
        Form form = new SakiWindow { Text = "Rename " + arquivos.Count + " files", Width = 350, Height = 140, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };
        Label lblPattern = new Label { Text = "New Base Name:", Left = 20, Top = 20, Width = 180 };
        TextBox txtBase = new TextBox { Left = 20, Top = 45, Width = 290, Text = "Photo" };
        Button btnOk = new Button { Text = "Rename All", Left = 170, Top = 80, Width = 140, DialogResult = DialogResult.OK };

        form.Controls.AddRange(new Control[] { lblPattern, txtBase, btnOk });
        form.AcceptButton = btnOk;

        if (form.ShowDialog() == DialogResult.OK)
        {
            string baseName = txtBase.Text.Trim();
            if (string.IsNullOrEmpty(baseName)) baseName = "Imagem";

            if (baseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || baseName.EndsWith("."))
            {
                MessageBox.Show("Invalid base name.", "SAKI | Rename", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            List<string> falhas = new List<string>();
            int num = 1, processados = 0, unchanged = 0;
            ExecutarComProgresso("SAKI | Rename", arquivos.Count, delegate(Action<int, string> report)
            {
                int concluidos = 0;
                foreach (string arq in arquivos)
                {
                    report(concluidos, "Processing: " + Path.GetFileName(arq));
                    try
                    {
                        string dir = Path.GetDirectoryName(arq), ext = Path.GetExtension(arq);
                        if (!File.Exists(arq)) throw new FileNotFoundException("Source file not found.", arq);
                        while (true)
                        {
                            string target = Path.Combine(dir, string.Format("{0} {1:D2}{2}", baseName, num++, ext));
                            if (string.Equals(arq, target, StringComparison.OrdinalIgnoreCase))
                            {
                                unchanged++;
                                break;
                            }
                            if (File.Exists(target) || Directory.Exists(target)) continue;
                            try { File.Move(arq, target); processados++; break; }
                            catch (IOException)
                            {
                                if (!File.Exists(arq) || (!File.Exists(target) && !Directory.Exists(target))) throw;
                            }
                        }
                    }
                    catch (Exception ex) { falhas.Add(arq + ": " + ex.Message); }
                    finally { report(++concluidos, "Processed: " + Path.GetFileName(arq)); }
                }
            });
            MostrarRelatorioLote("SAKI | Rename", "Renamed: " + processados + "\r\nAlready named: " + unchanged + "\r\nFailed: " + falhas.Count, falhas);
        }
    }

    static void DesinstalarCaniveteLocal()
    {
        List<string> falhas = new List<string>();
        foreach (string ext in extensoes)
            RemoverChaveRegistro(string.Format(baseMenuPath, ext), falhas);
        foreach(string ext in SakiRaw.Extensions)RemoverChaveRegistro(string.Format(baseMenuPath,ext),falhas);

        try
        {
            using (RegistryKey expKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer"))
            {
                expKey.DeleteValue("MultipleInvokePromptMinimum", false);
            }
        }
        catch (Exception ex) { falhas.Add("Explorer multiple-selection setting: " + ex.Message); }

        RemoverChaveRegistro(string.Format(baseMenuPath, "pdf"), falhas);
        RemoverChaveRegistro(registryUninstallPath, falhas);
        MostrarRelatorioLote("SAKI | Uninstall", falhas.Count == 0
            ? "The Swiss Army Knife has been completely removed from its user."
            : "Uninstallation incomplete. Review the details below.", falhas);
    }

    static void RemoverChaveRegistro(string caminho, List<string> falhas)
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(caminho, false); }
        catch (Exception ex) { falhas.Add(caminho + ": " + ex.Message); }
    }
}

class VisualizadorForm : SakiWindow
{
    private List<string> imagens;
    private int index;
    private PictureBox pb;
    private readonly SakiMetadataPanel metadata = new SakiMetadataPanel { Dock = DockStyle.Right, Width = 340, Visible = false };
    private bool isFullscreen = false;
    private bool viewerClosed, viewerLoading;
    private int viewerRevision;
    private sealed class ViewerRequest
    {
        internal string Path;
        internal int Revision, MaxSide;
        internal Image Image;
        internal Exception Error;
    }
    private FormBorderStyle originalStyle;
    private FormWindowState originalState;

    public VisualizadorForm(List<string> todasImagens, int indexInicial)
    {
        this.imagens = todasImagens;
        this.index = indexInicial;
        
        this.Text = "Viewer | Swiss Army Knife for Images";
        this.BackColor = Color.Black;
        this.Size = new Size(900, 650);
        this.StartPosition = FormStartPosition.CenterScreen;
        this.KeyPreview = true;

        pb = new PictureBox();
        pb.Dock = DockStyle.Fill;
        pb.SizeMode = PictureBoxSizeMode.Zoom;
        this.Controls.Add(pb);
        this.Controls.Add(metadata);

        Shown += delegate { BeginInvoke(new MethodInvoker(AtualizarImagem)); };
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        viewerClosed=true;
        Image antiga = pb.Image;
        pb.Image = null;
        if (antiga != null) antiga.Dispose();
        base.OnFormClosed(e);
    }

    private void AtualizarImagem()
    {
        if (imagens.Count == 0 || viewerClosed) return;
        viewerRevision++;
        Image old=pb.Image;pb.Image=null;if(old!=null)old.Dispose();
        Text="Loading | "+Path.GetFileName(imagens[index]);
        if(metadata.Visible)metadata.SetPath(imagens[index]);
        if(!viewerLoading)StartViewerRead();
    }
    private void StartViewerRead()
    {
        Rectangle screen=Screen.FromControl(this).Bounds;
        var request=new ViewerRequest {Path=imagens[index],Revision=viewerRevision,MaxSide=Math.Max(1920,Math.Max(screen.Width,screen.Height))};
        var worker=new System.ComponentModel.BackgroundWorker();
        viewerLoading=true;
        worker.DoWork+=delegate {
            try {request.Image=SakiRaw.IsRaw(request.Path)?SakiRaw.Decode(request.Path,request.MaxSide).Bitmap8():Program.CarregarImagem(request.Path);}
            catch(Exception ex){request.Error=ex;}
        };
        worker.RunWorkerCompleted+=delegate {
            worker.Dispose();viewerLoading=false;
            if(viewerClosed||IsDisposed){if(request.Image!=null)request.Image.Dispose();return;}
            if(request.Revision!=viewerRevision){if(request.Image!=null)request.Image.Dispose();StartViewerRead();return;}
            if(request.Error!=null){Text="Error loading "+Path.GetFileName(request.Path)+": "+request.Error.Message;return;}
            pb.Image=request.Image;
            Text=String.Format("View - [{0}/{1}] - {2} | I: Info",index+1,imagens.Count,Path.GetFileName(request.Path));
        };
        worker.RunWorkerAsync();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.I)
        {
            metadata.Visible = !metadata.Visible;
            if (metadata.Visible && imagens.Count > 0) metadata.SetPath(imagens[index]);
            return true;
        }
        if (keyData == Keys.Right)
        {
            if (imagens.Count > 0)
            {
                index = (index + 1) % imagens.Count;
                AtualizarImagem();
            }
            return true;
        }
        if (keyData == Keys.Left)
        {
            if (imagens.Count > 0)
            {
                index = (index - 1 + imagens.Count) % imagens.Count;
                AtualizarImagem();
            }
            return true;
        }
        if (keyData == Keys.F)
        {
            AlternarTelaCheia();
            return true;
        }
        if (keyData == Keys.Escape)
        {
            if (isFullscreen)
            {
                AlternarTelaCheia();
            }
            else
            {
                this.Close();
            }
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void AlternarTelaCheia()
    {
        if (!isFullscreen)
        {
            originalStyle = this.FormBorderStyle;
            originalState = this.WindowState;
            this.FormBorderStyle = FormBorderStyle.None;
            this.WindowState = FormWindowState.Maximized;
            isFullscreen = true;
        }
        else
        {
            this.FormBorderStyle = originalStyle;
            this.WindowState = originalState;
            isFullscreen = false;
        }
    }
}

sealed class SakiCollageForm : SakiWindow
{
    const int MaxImages = 100;
    const long MaxPixels = 40000000L;
    sealed class Entry : IDisposable
    {
        public string Path;
        public Bitmap Thumbnail;
        public string Error;
        public override string ToString() { return (Error == null ? "" : "[!] ") + System.IO.Path.GetFileName(Path); }
        public void Dispose() { if (Thumbnail != null) Thumbnail.Dispose(); }
    }

    readonly List<Entry> entries = new List<Entry>();
    readonly ListBox files = new ListBox { IntegralHeight = false, HorizontalScrollbar = true };
    readonly PictureBox preview = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(225, 225, 225), BorderStyle = BorderStyle.FixedSingle };
    readonly ComboBox layout = Choice("Automatic grid", "Custom grid", "Horizontal strip", "Vertical strip");
    readonly ComboBox fit = Choice("Fit - keep whole image", "Fill - center crop");
    readonly ComboBox background = Choice("White", "Black", "Transparent", "Custom color");
    readonly ComboBox format = Choice("PNG", "JPEG");
    readonly NumericUpDown columns = Number(1, MaxImages, 2);
    readonly NumericUpDown canvasW = Number(64, 16384, 1920);
    readonly NumericUpDown canvasH = Number(64, 16384, 1080);
    readonly NumericUpDown gap = Number(0, 512, 12);
    readonly NumericUpDown margin = Number(0, 512, 12);
    readonly Label status = new Label { ForeColor = Color.FromArgb(116, 38, 69) };
    readonly Button save = new Button { Text = "Save collage" };
    readonly Button colorButton = new Button { Text = "Choose..." };
    Color customColor = Color.FromArgb(192, 30, 83);
    bool ready;

    public SakiCollageForm(List<string> paths)
    {
        Text = "SAKI | Create Collage";
        ClientSize = new Size(870, 570);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.White;

        Place(new Label { Text = "Images (in collage order)" }, 16, 15, 262, 22);
        Place(files, 16, 40, 262, 152);
        Place(ButtonFor("Add...", delegate { AddFiles(); }), 16, 198, 124, 30);
        Place(ButtonFor("Remove", delegate { RemoveSelected(); }), 146, 198, 132, 30);
        Place(ButtonFor("Move up", delegate { MoveSelected(-1); }), 16, 233, 124, 30);
        Place(ButtonFor("Move down", delegate { MoveSelected(1); }), 146, 233, 132, 30);
        Row("Layout:", layout, 276);
        Row("Columns:", columns, 307);
        Row("Image fit:", fit, 338);
        Row("Width (px):", canvasW, 369);
        Row("Height (px):", canvasH, 400);
        Row("Gap (px):", gap, 431);
        Row("Margin (px):", margin, 462);
        Row("Background:", background, 493);
        Row("Format:", format, 524);

        Place(new Label { Text = "Collage preview" }, 294, 15, 558, 22);
        Place(preview, 294, 40, 558, 405);
        Place(colorButton, 294, 453, 110, 29);
        Place(status, 294, 487, 558, 40);
        Place(save, 724, 532, 128, 30);
        Button close = new Button { Text = "Close", DialogResult = DialogResult.Cancel };
        Place(close, 610, 532, 105, 30);
        CancelButton = close;
        save.Click += delegate { SaveCollage(); };
        colorButton.Click += delegate {
            using (ColorDialog dialog = new ColorDialog { Color = customColor, FullOpen = true })
                if (dialog.ShowDialog(this) == DialogResult.OK) { customColor = dialog.Color; RefreshPreview(); }
        };
        foreach (ComboBox box in new[] { layout, fit, background, format })
            box.SelectedIndexChanged += delegate { RefreshPreview(); };
        foreach (NumericUpDown number in new[] { columns, canvasW, canvasH, gap, margin })
            number.ValueChanged += delegate { RefreshPreview(); };
        // Explorer may invoke the verb separately for each selected image. Sort the
        // collected selection for a reproducible initial order; allow manual changes.
        List<string> sorted = new List<string>(paths);
        sorted.Sort(StringComparer.OrdinalIgnoreCase);
        AddPaths(sorted);
        ready = true;
        RefreshPreview();
    }

    static ComboBox Choice(params string[] items)
    {
        ComboBox box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        box.Items.AddRange(items);
        box.SelectedIndex = 0;
        return box;
    }
    static NumericUpDown Number(int min, int max, int value)
    { return new NumericUpDown { Minimum = min, Maximum = max, Value = value }; }
    static Button ButtonFor(string text, EventHandler action)
    { Button button = new Button { Text = text }; button.Click += action; return button; }
    void Place(Control control, int x, int y, int w, int h)
    { control.SetBounds(x, y, w, h); Controls.Add(control); }
    void Row(string name, Control control, int y)
    {
        Place(new Label { Text = name, TextAlign = ContentAlignment.MiddleLeft }, 16, y, 88, 25);
        Place(control, 107, y, 171, 25);
    }

    void AddFiles()
    {
        using (OpenFileDialog dialog = new OpenFileDialog {
            Multiselect = true, CheckFileExists = true,
            Filter = "Images|*.jpg;*.jpeg;*.jfif;*.png;*.gif;*.bmp;*.webp;*.heic;*.heif;*.avif|All files|*.*"
        })
            if (dialog.ShowDialog(this) == DialogResult.OK) AddPaths(dialog.FileNames);
    }

    void AddPaths(IEnumerable<string> paths)
    {
        bool limitReached = false;
        foreach (string path in paths)
        {
            if (entries.Exists(delegate(Entry e) { return string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase); })) continue;
            if (entries.Count >= MaxImages) { limitReached = true; break; }
            Entry entry = new Entry { Path = path };
            try {
                WithImage(path, delegate(Image image) {
                    double scale = Math.Min(1.0, 384.0 / Math.Max(image.Width, image.Height));
                    int w = Math.Max(1, (int)Math.Round(image.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(image.Height * scale));
                    Bitmap thumb = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                    try {
                        using (Graphics g = Graphics.FromImage(thumb)) {
                            ConfigureGraphics(g);
                            DrawImage(g, image, new RectangleF(0, 0, w, h), false);
                        }
                        entry.Thumbnail = thumb;
                    } catch { thumb.Dispose(); throw; }
                });
            } catch (Exception ex) { entry.Error = ex.Message; }
            entries.Add(entry);
            files.Items.Add(entry);
        }
        RefreshPreview();
        if (limitReached) MessageBox.Show(this, "A collage can contain up to 100 images. Additional images were not added.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    void RemoveSelected()
    {
        int i = files.SelectedIndex;
        if (i < 0) return;
        Entry item = entries[i];
        entries.RemoveAt(i); files.Items.RemoveAt(i); item.Dispose();
        if (entries.Count > 0) files.SelectedIndex = Math.Min(i, entries.Count - 1);
        RefreshPreview();
    }
    void MoveSelected(int delta)
    {
        int i = files.SelectedIndex, j = i + delta;
        if (i < 0 || j < 0 || j >= entries.Count) return;
        Entry item = entries[i]; entries.RemoveAt(i); entries.Insert(j, item);
        files.Items.RemoveAt(i); files.Items.Insert(j, item); files.SelectedIndex = j;
        RefreshPreview();
    }

    // Keep the input stream alive while GDI+ uses it. Reuse SAKI's WebP decoder.
    static void WithImage(string path, Action<Image> action)
    {
        if (string.Equals(System.IO.Path.GetExtension(path), ".webp", StringComparison.OrdinalIgnoreCase))
        {
            using (Image img = Program.CarregarImagem(path)) { action(img); }
        }
        else
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (Image img = Image.FromStream(stream, true, true))
            {
                ApplyExifOrientation(img);
                action(img);
            }
        }
    }
    static void ApplyExifOrientation(Image image)
    {
        const int Orientation = 0x0112;
        if (Array.IndexOf(image.PropertyIdList, Orientation) < 0) return;
        PropertyItem item = image.GetPropertyItem(Orientation);
        if (item.Value == null || item.Value.Length < 2) return;
        int orientation = item.Value[0] + (item.Value[1] << 8);
        if (orientation > 8) orientation = item.Value[1] + (item.Value[0] << 8);
        switch (orientation)
        {
            case 2: image.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
            case 3: image.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
            case 4: image.RotateFlip(RotateFlipType.Rotate180FlipX); break;
            case 5: image.RotateFlip(RotateFlipType.Rotate90FlipX); break;
            case 6: image.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
            case 7: image.RotateFlip(RotateFlipType.Rotate270FlipX); break;
            case 8: image.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
        }
    }

    // Each cell is calculated in final-output coordinates. Integer boundary
    // division distributes remainder pixels without stretching the whole grid.
    Rectangle[] Cells(int w, int h)
    {
        int n = entries.Count, cols;
        if (n < 2) throw new InvalidOperationException("Add at least two images.");
        if ((long)w * h > MaxPixels) throw new InvalidOperationException("Maximum output: 40 megapixels.");
        switch (layout.SelectedIndex)
        {
            case 1: cols = Math.Min(n, (int)columns.Value); break;
            case 2: cols = n; break;
            case 3: cols = 1; break;
            default:
                cols = 1;
                double best = double.MaxValue;
                for (int candidate = 1; candidate <= n; candidate++)
                {
                    int candidateRows = (n + candidate - 1) / candidate;
                    double aspect = (double)w * candidateRows / ((double)h * candidate);
                    double unused = (double)(candidate * candidateRows - n) / n;
                    double score = Math.Abs(Math.Log(aspect)) + 1.5 * unused;
                    if (score < best) { best = score; cols = candidate; }
                }
                break;
        }
        int rows = (n + cols - 1) / cols;
        int g = (int)gap.Value, m = (int)margin.Value;
        int innerW = w - 2 * m - (cols - 1) * g;
        int innerH = h - 2 * m - (rows - 1) * g;
        if (innerW < cols || innerH < rows) throw new InvalidOperationException("Reduce spacing or increase the canvas size.");
        Rectangle[] cells = new Rectangle[n];
        for (int i = 0; i < n; i++)
        {
            int row = i / cols, col = i % cols;
            int inRow = Math.Min(cols, n - row * cols);
            int rowOffset = (cols - inRow) * (innerW + g * cols) / (2 * cols);
            int x0 = m + rowOffset + col * g + col * innerW / cols;
            int x1 = m + rowOffset + col * g + (col + 1) * innerW / cols;
            int y0 = m + row * g + row * innerH / rows;
            int y1 = m + row * g + (row + 1) * innerH / rows;
            cells[i] = Rectangle.FromLTRB(x0, y0, x1, y1);
        }
        return cells;
    }
    Color CanvasColor()
    {
        switch (background.SelectedIndex)
        {
            case 1: return Color.Black;
            case 2: return format.SelectedIndex == 0 ? Color.Transparent : Color.White;
            case 3: return customColor;
            default: return Color.White;
        }
    }
    static void ConfigureGraphics(Graphics g)
    {
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
    }
    static void DrawImage(Graphics g, Image image, RectangleF cell, bool crop)
    {
        double rx = cell.Width / image.Width, ry = cell.Height / image.Height;
        RectangleF dst = cell;
        RectangleF src = new RectangleF(0, 0, image.Width, image.Height);
        if (crop)
        {
            double scale = Math.Max(rx, ry);
            float w = (float)(cell.Width / scale), h = (float)(cell.Height / scale);
            src = new RectangleF((image.Width - w) / 2, (image.Height - h) / 2, w, h);
        }
        else
        {
            double scale = Math.Min(rx, ry);
            float w = (float)(image.Width * scale), h = (float)(image.Height * scale);
            dst = new RectangleF(cell.X + (cell.Width - w) / 2, cell.Y + (cell.Height - h) / 2, w, h);
        }
        // The RectangleF + source RectangleF overload avoids rounding very small preview tiles.
        using (ImageAttributes attrs = new ImageAttributes())
        {
            attrs.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
            PointF[] points = { new PointF(dst.Left, dst.Top), new PointF(dst.Right, dst.Top), new PointF(dst.Left, dst.Bottom) };
            g.DrawImage(image, points, src, GraphicsUnit.Pixel, attrs);
        }
    }

    Bitmap Render(bool isPreview)
    {
        int w = (int)canvasW.Value, h = (int)canvasH.Value;
        Rectangle[] cells = Cells(w, h);
        double scale = isPreview ? Math.Min(1.0, Math.Min(550.0 / w, 400.0 / h)) : 1.0;
        int rw = Math.Max(1, (int)Math.Round(w * scale)), rh = Math.Max(1, (int)Math.Round(h * scale));
        Bitmap result = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
        try {
            using (Graphics g = Graphics.FromImage(result))
            {
                g.Clear(CanvasColor()); ConfigureGraphics(g);
                g.ScaleTransform((float)rw / w, (float)rh / h);
                bool crop = fit.SelectedIndex == 1;
                int cellIndex = 0;
                foreach (Entry entry in entries)
                {
                    Rectangle cell = cells[cellIndex++];
                    if (isPreview)
                    {
                        if (entry.Thumbnail != null) DrawImage(g, entry.Thumbnail, cell, crop);
                        else g.FillRectangle(Brushes.LightCoral, cell);
                    }
                    else
                    {
                        try { WithImage(entry.Path, delegate(Image img) { DrawImage(g, img, cell, crop); }); }
                        catch (Exception ex) { throw new InvalidOperationException(System.IO.Path.GetFileName(entry.Path) + ": " + ex.Message, ex); }
                    }
                }
            }
            return result;
        } catch { result.Dispose(); throw; }
    }

    void RefreshPreview()
    {
        if (!ready) return;
        columns.Enabled = layout.SelectedIndex == 1;
        colorButton.Enabled = background.SelectedIndex == 3;
        Image old = preview.Image; preview.Image = null; if (old != null) old.Dispose();
        save.Enabled = false;
        try
        {
            preview.Image = Render(true);
            Entry failed = entries.Find(delegate(Entry e) { return e.Error != null; });
            if (failed != null) { status.Text = "Cannot read " + failed + ". Remove or replace it. " + failed.Error; return; }
            status.Text = entries.Count + " images | " + canvasW.Value + " x " + canvasH.Value + " px. Originals kept.";
            if (background.SelectedIndex == 2 && format.SelectedIndex == 1) status.Text += " JPEG uses white instead of transparency.";
            save.Enabled = true;
        }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    void SaveCollage()
    {
        bool jpeg = format.SelectedIndex == 1;
        string extension = jpeg ? "jpg" : "png";
        using (SaveFileDialog dialog = new SaveFileDialog {
            Filter = jpeg ? "JPEG image|*.jpg;*.jpeg" : "PNG image|*.png",
            DefaultExt = extension, AddExtension = true, OverwritePrompt = false,
            FileName = "SAKI_Collage." + extension, InitialDirectory = System.IO.Path.GetDirectoryName(entries[0].Path)
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string dest = System.IO.Path.GetFullPath(dialog.FileName);
            string ext = System.IO.Path.GetExtension(dest).ToLowerInvariant();
            if ((jpeg && ext != ".jpg" && ext != ".jpeg") || (!jpeg && ext != ".png"))
            { MessageBox.Show(this, "Choose a filename matching the selected output format.", Text); return; }
            if (File.Exists(dest)) { MessageBox.Show(this, "This file already exists. Choose a new name.", Text); return; }
            string temp = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dest), ".saki-collage-" + Guid.NewGuid().ToString("N") + ".tmp");
            bool created = false;
            try
            {
                UseWaitCursor = true;
                using (Bitmap result = Render(false))
                using (FileStream output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    if (jpeg)
                    {
                        ImageCodecInfo codec = Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.FormatID == ImageFormat.Jpeg.Guid; });
                        if (codec == null) throw new InvalidOperationException("JPEG encoder not available.");
                        using (EncoderParameters parameters = new EncoderParameters(1))
                        {
                            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                            result.Save(output, codec, parameters);
                        }
                    }
                    else result.Save(output, ImageFormat.Png);
                }
                // File.Move on .NET Framework refuses to replace an existing destination.
                File.Move(temp, dest); created = false;
                MessageBox.Show(this, "Collage saved. Original images were not modified.\n\n" + dest, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, "Could not save collage: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally
            {
                UseWaitCursor = false;
                if (created)
                {
                    try { File.Delete(temp); }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "Temporary collage file could not be removed:\n" + temp + "\n\n" + ex.Message,
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Image old = preview.Image; preview.Image = null; if (old != null) old.Dispose();
            foreach (Entry entry in entries) entry.Dispose();
            entries.Clear();
        }
        base.Dispose(disposing);
    }
}


// SAKI Absolute CINEMA! | local, non-destructive batch color processing.
struct SakiPhotoTone
{
    internal readonly double Exposure, Contrast, Fade, Curve;
    internal SakiPhotoTone(double exposure, double contrast, double fade, double curve)
    { Exposure=exposure; Contrast=contrast; Fade=fade; Curve=curve; }
}

struct SakiPhotoColor
{
    internal readonly double Saturation, Warmth, Tint, Split;
    internal SakiPhotoColor(double saturation, double warmth, double tint, double split)
    { Saturation=saturation; Warmth=warmth; Tint=tint; Split=split; }
}

struct SakiPhotoTexture
{
    internal readonly double Grain, Vignette;
    internal SakiPhotoTexture(double grain, double vignette=0)
    { Grain=grain; Vignette=vignette; }
}

sealed class SakiPhotoPreset
{
    internal readonly string Name;
    internal readonly double Exposure, Contrast, Saturation, Fade, Warmth, Tint, Split, Curve, Grain, Vignette;
    internal SakiPhotoPreset(string name, SakiPhotoTone tone, SakiPhotoColor color,
        SakiPhotoTexture texture=default(SakiPhotoTexture))
    {
        Name=name; Exposure=tone.Exposure; Contrast=tone.Contrast; Fade=tone.Fade; Curve=tone.Curve;
        Saturation=color.Saturation; Warmth=color.Warmth; Tint=color.Tint; Split=color.Split;
        Grain=texture.Grain; Vignette=texture.Vignette;
    }
    public override string ToString() { return Name; }
}

static class SakiPhotoPresets
{
    // Original recipes; film titles identify artistic inspiration, not official production LUTs.
    internal static readonly SakiPhotoPreset[] Instagram = {
        new SakiPhotoPreset("Cristallo", new SakiPhotoTone(.1, .12, 0, .12), new SakiPhotoColor(.22, -.035, 0, .025)),
        new SakiPhotoPreset("Nostalgia", new SakiPhotoTone(.12, -.12, .075, -.08), new SakiPhotoColor(-.22, .018, .015, 0)),
        new SakiPhotoPreset("Luna", new SakiPhotoTone(.13, -.1, .03, .04), new SakiPhotoColor(-1, 0, 0, 0)),
        new SakiPhotoPreset("Primavera", new SakiPhotoTone(.27, -.05, .018, -.04), new SakiPhotoColor(.07, -.03, -.025, .015)),
        new SakiPhotoPreset("Memoria", new SakiPhotoTone(.23, -.15, .1, -.1), new SakiPhotoColor(-.26, .048, .012, 0)),
        new SakiPhotoPreset("Velluto", new SakiPhotoTone(.06, .08, 0, .09), new SakiPhotoColor(.3, .065, -.01, .015)),
        new SakiPhotoPreset("Sogno", new SakiPhotoTone(.08, -.16, .07, -.07), new SakiPhotoColor(-.38, .055, -.015, 0)),
        new SakiPhotoPreset("Avorio", new SakiPhotoTone(.17, -.09, .055, -.02), new SakiPhotoColor(-.19, .045, .02, 0)),
        new SakiPhotoPreset("Carminio", new SakiPhotoTone(.03, .12, .018, .09), new SakiPhotoColor(-.15, .045, .005, .01)),
        new SakiPhotoPreset("Acquerello", new SakiPhotoTone(.15, -.13, .09, -.08), new SakiPhotoColor(-.3, .01, .045, -.01)),
        new SakiPhotoPreset("Smeraldo", new SakiPhotoTone(.05, .04, .025, .04), new SakiPhotoColor(-.08, -.048, -.045, .025)),
        new SakiPhotoPreset("Aurora", new SakiPhotoTone(.3, .08, .012, .02), new SakiPhotoColor(.08, -.02, .035, .03), new SakiPhotoTexture(0, .11)),
        new SakiPhotoPreset("Carezza", new SakiPhotoTone(.13, .04, .025, .06), new SakiPhotoColor(.12, .035, .025, 0), new SakiPhotoTexture(0, .13)),
        new SakiPhotoPreset("Alba", new SakiPhotoTone(.18, -.08, .07, -.04), new SakiPhotoColor(-.05, .08, .015, 0)),
        new SakiPhotoPreset("Ghiaccio", new SakiPhotoTone(.09, .1, .025, .07), new SakiPhotoColor(.06, -.085, .015, .02)),
        new SakiPhotoPreset("Ambra", new SakiPhotoTone(.18, -.02, .07, -.04), new SakiPhotoColor(-.13, .075, .012, 0)),
        new SakiPhotoPreset("Drammatico", new SakiPhotoTone(-.05, .27, 0, .15), new SakiPhotoColor(.25, .09, -.01, .09), new SakiPhotoTexture(0, .22)),
        new SakiPhotoPreset("Nebbia", new SakiPhotoTone(.16, -.18, .085, -.09), new SakiPhotoColor(-.21, .02, .025, 0), new SakiPhotoTexture(0, .1)),
        new SakiPhotoPreset("Argento", new SakiPhotoTone(.05, -.05, .07, .01), new SakiPhotoColor(-1, 0, 0, 0)),
        new SakiPhotoPreset("Vivace", new SakiPhotoTone(.02, .25, 0, .17), new SakiPhotoColor(.35, .015, 0, 0)),
        new SakiPhotoPreset("Inchiostro", new SakiPhotoTone(.03, .22, .015, .15), new SakiPhotoColor(-1, 0, 0, 0)),
        new SakiPhotoPreset("Vulcano", new SakiPhotoTone(-.02, .24, .01, .1), new SakiPhotoColor(.28, .11, .015, .035), new SakiPhotoTexture(0, .14)),
        new SakiPhotoPreset("Cartolina", new SakiPhotoTone(.17, .02, .07, .03), new SakiPhotoColor(-.05, .075, .045, .035)),
        new SakiPhotoPreset("Antico", new SakiPhotoTone(.05, -.13, .11, -.07), new SakiPhotoColor(-.38, .1, .025, 0), new SakiPhotoTexture(0, .13))
    };
    internal static readonly SakiPhotoPreset[] Cinema = {
        new SakiPhotoPreset("The Godfather", new SakiPhotoTone(-.22, .16, .015, .12), new SakiPhotoColor(-.24, .13, -.015, .035), new SakiPhotoTexture(.025, .14)),
        new SakiPhotoPreset("Blade Runner", new SakiPhotoTone(-.26, .22, .01, .13), new SakiPhotoColor(.15, -.09, .08, .17), new SakiPhotoTexture(.02, .13)),
        new SakiPhotoPreset("Blade Runner 2049", new SakiPhotoTone(-.04, .18, .025, .12), new SakiPhotoColor(.04, .16, -.02, .2), new SakiPhotoTexture(.01, .09)),
        new SakiPhotoPreset("The Matrix", new SakiPhotoTone(-.16, .24, .01, .17), new SakiPhotoColor(-.28, -.025, -.12, .07)),
        new SakiPhotoPreset("Amélie", new SakiPhotoTone(.06, .15, .02, .1), new SakiPhotoColor(.32, .1, -.07, .08)),
        new SakiPhotoPreset("The Grand Budapest Hotel", new SakiPhotoTone(.24, -.07, .07, -.03), new SakiPhotoColor(.12, .04, .12, .01)),
        new SakiPhotoPreset("Moonrise Kingdom", new SakiPhotoTone(.1, -.04, .06, .01), new SakiPhotoColor(-.09, .12, -.055, .015), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("Taxi Driver", new SakiPhotoTone(-.2, .18, .03, .1), new SakiPhotoColor(-.06, .12, .04, .08), new SakiPhotoTexture(.04, .17)),
        new SakiPhotoPreset("Goodfellas", new SakiPhotoTone(-.06, .18, .02, .13), new SakiPhotoColor(.07, .09, .035, .045), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("Raging Bull", new SakiPhotoTone(-.08, .36, 0, .2), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.055, .1)),
        new SakiPhotoPreset("The Irishman", new SakiPhotoTone(-.05, -.04, .045, .02), new SakiPhotoColor(-.28, .05, .025, .06), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("Casino", new SakiPhotoTone(.03, .25, .01, .14), new SakiPhotoColor(.19, .1, .06, .08)),
        new SakiPhotoPreset("The Aviator", new SakiPhotoTone(.12, .1, .035, .06), new SakiPhotoColor(.12, -.07, -.045, .08)),
        new SakiPhotoPreset("Hugo", new SakiPhotoTone(-.02, .12, .03, .08), new SakiPhotoColor(.18, .04, .015, .16)),
        new SakiPhotoPreset("Shutter Island", new SakiPhotoTone(-.22, .19, .02, .12), new SakiPhotoColor(-.37, -.07, -.015, .09), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("The Departed", new SakiPhotoTone(-.02, .17, .015, .12), new SakiPhotoColor(-.1, -.02, .025, .08)),
        new SakiPhotoPreset("Apocalypse Now", new SakiPhotoTone(-.18, .21, .02, .12), new SakiPhotoColor(.04, .17, -.03, .1), new SakiPhotoTexture(.04)),
        new SakiPhotoPreset("Paris, Texas", new SakiPhotoTone(.1, .08, .025, .05), new SakiPhotoColor(.2, .055, -.045, .15)),
        new SakiPhotoPreset("In the Mood for Love", new SakiPhotoTone(-.13, .15, .025, .09), new SakiPhotoColor(.22, .13, .045, .12), new SakiPhotoTexture(.03, .17)),
        new SakiPhotoPreset("Chungking Express", new SakiPhotoTone(.06, .17, .02, .1), new SakiPhotoColor(.28, -.035, -.07, .15), new SakiPhotoTexture(.035)),
        new SakiPhotoPreset("Her", new SakiPhotoTone(.15, -.08, .07, -.04), new SakiPhotoColor(.1, .13, .06, .015)),
        new SakiPhotoPreset("Lost in Translation", new SakiPhotoTone(.08, -.1, .06, -.04), new SakiPhotoColor(-.14, -.04, .055, .045)),
        new SakiPhotoPreset("Drive", new SakiPhotoTone(-.18, .16, .03, .1), new SakiPhotoColor(.13, -.07, .12, .13)),
        new SakiPhotoPreset("Mad Max: Fury Road", new SakiPhotoTone(.04, .28, .005, .17), new SakiPhotoColor(.27, .18, -.025, .21)),
        new SakiPhotoPreset("Dune", new SakiPhotoTone(.05, .08, .045, .06), new SakiPhotoColor(-.34, .16, -.035, .07)),
        new SakiPhotoPreset("Oppenheimer", new SakiPhotoTone(-.02, .21, .01, .15), new SakiPhotoColor(-.22, .07, .025, .035), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("Interstellar", new SakiPhotoTone(-.04, .12, .02, .1), new SakiPhotoColor(-.22, -.06, .015, .08)),
        new SakiPhotoPreset("The Revenant", new SakiPhotoTone(-.1, .07, .045, .06), new SakiPhotoColor(-.4, -.1, -.015, .05)),
        new SakiPhotoPreset("The Assassination of Jesse James", new SakiPhotoTone(.07, -.12, .09, -.07), new SakiPhotoColor(-.32, .11, .015, .045), new SakiPhotoTexture(.03, .22)),
        new SakiPhotoPreset("Days of Heaven", new SakiPhotoTone(.2, -.08, .045, -.03), new SakiPhotoColor(.07, .16, .02, .025), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("The Tree of Life", new SakiPhotoTone(.22, -.06, .055, -.02), new SakiPhotoColor(-.07, .06, -.02, .02)),
        new SakiPhotoPreset("Eternal Sunshine of the Spotless Mind", new SakiPhotoTone(.03, -.02, .065, .04), new SakiPhotoColor(-.16, -.045, .03, .075), new SakiPhotoTexture(.03)),
        new SakiPhotoPreset("The Truman Show", new SakiPhotoTone(.23, .1, .015, .07), new SakiPhotoColor(.24, .025, -.025, .035)),
        new SakiPhotoPreset("La La Land", new SakiPhotoTone(.1, .11, .025, .09), new SakiPhotoColor(.32, .025, .095, .13)),
        new SakiPhotoPreset("The French Dispatch", new SakiPhotoTone(.1, .06, .07, .07), new SakiPhotoColor(-.1, .04, .02, .05), new SakiPhotoTexture(.03)),
        new SakiPhotoPreset("Schindler's List", new SakiPhotoTone(-.06, .26, .012, .16), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.045)),
        new SakiPhotoPreset("Casablanca", new SakiPhotoTone(.05, .17, .045, .12), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.025, .1)),
        new SakiPhotoPreset("Sin City", new SakiPhotoTone(-.1, .48, 0, .23), new SakiPhotoColor(-1, 0, 0, 0)),
        new SakiPhotoPreset("The Lighthouse", new SakiPhotoTone(-.12, .3, .025, .18), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.065, .17)),
        new SakiPhotoPreset("Barry Lyndon", new SakiPhotoTone(-.12, -.05, .06, -.02), new SakiPhotoColor(-.17, .15, .025, .035), new SakiPhotoTexture(.025, .11))
    };
    internal static readonly SakiPhotoPreset[] Analog = {
        new SakiPhotoPreset("Warm 200", new SakiPhotoTone(.05, .1, .02, .1), new SakiPhotoColor(.1, .07, .01, .03), new SakiPhotoTexture(.022)),
        new SakiPhotoPreset("Cool 400", new SakiPhotoTone(.03, .04, .025, .06), new SakiPhotoColor(.05, -.045, -.025, .025), new SakiPhotoTexture(.028)),
        new SakiPhotoPreset("Portrait 160", new SakiPhotoTone(.1, -.05, .03, -.01), new SakiPhotoColor(-.1, .035, .01, 0), new SakiPhotoTexture(.012)),
        new SakiPhotoPreset("Portrait 400", new SakiPhotoTone(.03, .02, .04, .03), new SakiPhotoColor(-.08, .055, .02, .025), new SakiPhotoTexture(.027)),
        new SakiPhotoPreset("Slide Punch", new SakiPhotoTone(.01, .26, 0, .17), new SakiPhotoColor(.33, .015, -.015, .045), new SakiPhotoTexture(.012)),
        new SakiPhotoPreset("Chrome 64", new SakiPhotoTone(-.03, .17, .01, .12), new SakiPhotoColor(.22, .055, -.025, .03), new SakiPhotoTexture(.016)),
        new SakiPhotoPreset("Chrome 100", new SakiPhotoTone(.02, .2, .01, .13), new SakiPhotoColor(.14, -.035, .01, .055), new SakiPhotoTexture(.018)),
        new SakiPhotoPreset("Pastel Negative", new SakiPhotoTone(.2, -.15, .095, -.08), new SakiPhotoColor(-.25, .02, .03, 0), new SakiPhotoTexture(.018)),
        new SakiPhotoPreset("Soft Negative", new SakiPhotoTone(.06, -.09, .045, -.04), new SakiPhotoColor(-.12, .02, 0, .015), new SakiPhotoTexture(.023)),
        new SakiPhotoPreset("Color 800", new SakiPhotoTone(-.06, .1, .03, .06), new SakiPhotoColor(-.03, .045, .045, .07), new SakiPhotoTexture(.055)),
        new SakiPhotoPreset("Tungsten 800", new SakiPhotoTone(-.14, .13, .025, .08), new SakiPhotoColor(.08, -.09, .04, .13), new SakiPhotoTexture(.052)),
        new SakiPhotoPreset("Night Negative", new SakiPhotoTone(-.2, .16, .025, .08), new SakiPhotoColor(-.13, -.05, .03, .08), new SakiPhotoTexture(.06, .15)),
        new SakiPhotoPreset("Expired Film", new SakiPhotoTone(.08, -.11, .105, -.06), new SakiPhotoColor(-.25, .095, .08, .06), new SakiPhotoTexture(.05, .14)),
        new SakiPhotoPreset("Cross Process", new SakiPhotoTone(-.03, .22, .02, .1), new SakiPhotoColor(.25, -.06, -.12, .18), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("Bleach Bypass", new SakiPhotoTone(-.06, .3, .005, .15), new SakiPhotoColor(-.55, -.01, 0, .025), new SakiPhotoTexture(.028)),
        new SakiPhotoPreset("Instant 70s", new SakiPhotoTone(.13, -.12, .09, -.06), new SakiPhotoColor(-.19, .11, .035, .04), new SakiPhotoTexture(.03, .13)),
        new SakiPhotoPreset("Instant 80s", new SakiPhotoTone(.09, -.03, .065, .01), new SakiPhotoColor(.05, .01, .07, .06), new SakiPhotoTexture(.028, .14)),
        new SakiPhotoPreset("Instant 90s", new SakiPhotoTone(.04, .08, .04, .05), new SakiPhotoColor(.09, -.04, .035, .05), new SakiPhotoTexture(.025, .12)),
        new SakiPhotoPreset("Faded Print", new SakiPhotoTone(.2, -.2, .13, -.1), new SakiPhotoColor(-.37, .04, .015, .01), new SakiPhotoTexture(.02)),
        new SakiPhotoPreset("Sepia Postcard", new SakiPhotoTone(.06, -.05, .095, -.04), new SakiPhotoColor(-.85, .14, .025, 0), new SakiPhotoTexture(.025, .17)),
        new SakiPhotoPreset("Dusty Album", new SakiPhotoTone(.04, -.14, .12, -.08), new SakiPhotoColor(-.42, .08, .03, .03), new SakiPhotoTexture(.055, .19)),
        new SakiPhotoPreset("Warm Retro", new SakiPhotoTone(.03, .04, .07, .04), new SakiPhotoColor(-.15, .13, .035, .015), new SakiPhotoTexture(.035, .12)),
        new SakiPhotoPreset("Cold Retro", new SakiPhotoTone(.03, -.04, .07, .01), new SakiPhotoColor(-.25, -.09, .04, .04), new SakiPhotoTexture(.035, .12)),
        new SakiPhotoPreset("Lomo Color", new SakiPhotoTone(-.04, .3, .01, .15), new SakiPhotoColor(.3, .075, -.04, .09), new SakiPhotoTexture(.035, .36)),
        new SakiPhotoPreset("Silver Fine", new SakiPhotoTone(.04, .06, .02, .06), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.012)),
        new SakiPhotoPreset("Silver 400", new SakiPhotoTone(.02, .14, .015, .1), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.035)),
        new SakiPhotoPreset("Silver 3200", new SakiPhotoTone(-.08, .24, .02, .14), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.09)),
        new SakiPhotoPreset("Soft Matte B&W", new SakiPhotoTone(.1, -.17, .12, -.07), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.025)),
        new SakiPhotoPreset("High Contrast B&W", new SakiPhotoTone(-.06, .38, 0, .21), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.025, .1)),
        new SakiPhotoPreset("Deep Shadows B&W", new SakiPhotoTone(-.22, .26, .005, .17), new SakiPhotoColor(-1, 0, 0, 0), new SakiPhotoTexture(.04, .18))
    };
}

sealed class SakiPhotoSettings
{
    internal SakiPhotoPreset Preset;
    internal SakiCube Lut;
    internal bool UseGpu = true;
    internal int[] Hue = new int[7], HueSat = new int[7], HueLight = new int[7];
    internal int HueOverlap;
    internal double Strength = 1, Gamma = 1;
    internal int Black = 0, White = 255, Brightness, Contrast, Saturation;
    internal double Exposure;
    internal int SmartPhotometry;
    internal int Temperature, Highlights, Shadows, Vibrance, Hdr, Sharpness, Clarity, Dehaze, NatureDetails, NoiseReduction, Grain, Vignette, Bloom;
    internal int GrainSize=35, GrainRoughness=50, FilmIso=400;
    internal Dictionary<string,SakiColorRecipe> Colorizations;
    internal SakiPhotoSettings Copy() { return (SakiPhotoSettings)MemberwiseClone(); }
    internal byte[][] Curves;
    internal float[][] FloatCurves;
    internal string RawExtension=".tif";
    internal bool StandardRaw=true; // neutral for legacy XMP recipes
    internal bool PreserveMetadata=true;
    internal Dictionary<string,SakiRetouchRecipe> Retouch;
    internal SakiRetouchRecipe RetouchFor(string path)
    {SakiRetouchRecipe value;return path!=null&&Retouch!=null&&Retouch.TryGetValue(Path.GetFullPath(path),out value)?value:null;}
    internal Dictionary<string,SakiGeometry> Geometry;
    internal SakiGeometry GeometryFor(string path)
    { SakiGeometry value; return path!=null&&Geometry!=null&&Geometry.TryGetValue(path,out value)?value:null; }
}

// A monotone cubic (shape-preserving) curve per channel. Fixed x endpoints, movable y endpoints.
sealed class SakiPhotoCurve : Control
{
    readonly List<PointF>[] points = new List<PointF>[4];
    int channel, dragging = -1;
    internal event EventHandler CurveChanged;
    internal SakiPhotoCurve()
    {
        DoubleBuffered = true; BackColor = Color.White; MinimumSize = new Size(180, 92);
        for (int i = 0; i < 4; i++) points[i] = Identity();
    }
    static List<PointF> Identity() { return new List<PointF> { new PointF(0, 0), new PointF(1, 1) }; }
    internal int Channel { get { return channel; } set { channel = Math.Max(0, Math.Min(3, value)); dragging = -1; Invalidate(); } }
    internal void ResetChannel() { points[channel] = Identity(); Changed(); }
    internal void ResetAll() { for (int i = 0; i < 4; i++) points[i] = Identity(); Changed(); }
    void Changed() { Invalidate(); if (CurveChanged != null) CurveChanged(this, EventArgs.Empty); }
    RectangleF Plot { get { return new RectangleF(12, 8, Math.Max(1, Width - 24), Math.Max(1, Height - 20)); } }
    PointF ScreenPoint(PointF p) { RectangleF r = Plot; return new PointF(r.Left + p.X * r.Width, r.Bottom - p.Y * r.Height); }
    PointF ValuePoint(Point p) { RectangleF r = Plot; return new PointF(Clamp((p.X-r.Left)/r.Width), Clamp((r.Bottom-p.Y)/r.Height)); }
    static float Clamp(float n) { return Math.Max(0f, Math.Min(1f, n)); }
    internal PointF[][] CapturePoints()
    {var result=new PointF[4][];for(int c=0;c<4;c++)result[c]=points[c].ToArray();return result;}
    internal void RestorePoints(PointF[][] state)
    {for(int c=0;c<4;c++)points[c]=new List<PointF>(state[c]);dragging=-1;Changed();}
    internal byte[][] Snapshot()
    {
        byte[][] tables = new byte[4][];
        for (int c = 0; c < 4; c++) tables[c] = BuildTable(points[c]);
        return tables;
    }
    internal float[][] SnapshotFloat()
    {
        float[][] tables=new float[4][];for(int c=0;c<4;c++)tables[c]=BuildFloatTable(points[c],4097);return tables;
    }
    static byte[] BuildTable(List<PointF> p)
    {
        double[] values=BuildCurve(p,256);byte[] result=new byte[256];
        for(int i=0;i<256;i++)result[i]=(byte)Math.Max(0,Math.Min(255,(int)Math.Round(values[i]*255)));return result;
    }
    static float[] BuildFloatTable(List<PointF> p,int count)
    {double[] values=BuildCurve(p,count);float[] table=new float[count];for(int i=0;i<count;i++)table[i]=SakiRawFrame.Clip(values[i]);return table;}
    static double[] BuildCurve(List<PointF> p,int count)
    {
        int n = p.Count; double[] slopes = new double[n - 1], tangent = new double[n];
        for (int i = 0; i < n - 1; i++) slopes[i] = (p[i+1].Y-p[i].Y)/(p[i+1].X-p[i].X);
        tangent[0] = slopes[0]; tangent[n-1] = slopes[n-2];
        for (int i = 1; i < n - 1; i++) {
            double a = slopes[i-1], b = slopes[i];
            if (a*b <= 0) tangent[i] = 0;
            else {
                double h0 = p[i].X-p[i-1].X, h1 = p[i+1].X-p[i].X;
                double w1 = 2*h1+h0, w2 = h1+2*h0;
                tangent[i] = (w1+w2)/(w1/a+w2/b);
            }
        }
        for (int i = 0; i < n - 1; i++) {
            double d = slopes[i];
            if (d == 0) { tangent[i] = tangent[i+1] = 0; continue; }
            double a = tangent[i]/d, b = tangent[i+1]/d, len = a*a+b*b;
            if (len > 9) { double scale = 3/Math.Sqrt(len); tangent[i] = scale*a*d; tangent[i+1] = scale*b*d; }
        }
        double[] result = new double[count]; int j = 0;
        for (int i = 0; i < count; i++) {
            double x = i/(double)(count-1);
            while (j < n-2 && x > p[j+1].X) j++;
            double h = p[j+1].X-p[j].X, t = (x-p[j].X)/h, t2 = t*t, t3 = t2*t;
            double y = (2*t3-3*t2+1)*p[j].Y+(t3-2*t2+t)*h*tangent[j]+
                (-2*t3+3*t2)*p[j+1].Y+(t3-t2)*h*tangent[j+1];
            result[i] = y;
        }
        return result;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); RectangleF r = Plot;
        using (Pen grid = new Pen(Color.FromArgb(224,224,224))) {
            for (int i = 0; i <= 4; i++) {
                float x = r.Left+r.Width*i/4, y = r.Top+r.Height*i/4;
                e.Graphics.DrawLine(grid,x,r.Top,x,r.Bottom); e.Graphics.DrawLine(grid,r.Left,y,r.Right,y);
            }
        }
        using (Pen identity = new Pen(Color.Silver)) { identity.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash; e.Graphics.DrawLine(identity,r.Left,r.Bottom,r.Right,r.Top); }
        Color[] colors = { Color.FromArgb(45,45,45), Color.Firebrick, Color.ForestGreen, Color.RoyalBlue };
        byte[] lut = BuildTable(points[channel]); PointF[] line = new PointF[256];
        for (int i = 0; i < line.Length; i++) line[i] = ScreenPoint(new PointF(i/255f,lut[i]/255f));
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (Pen pen = new Pen(colors[channel], 2)) e.Graphics.DrawLines(pen,line);
        foreach (PointF p in points[channel]) { PointF s = ScreenPoint(p); e.Graphics.FillRectangle(Brushes.White,s.X-4,s.Y-4,8,8); using (Pen pen = new Pen(colors[channel],1.5f)) e.Graphics.DrawRectangle(pen,s.X-4,s.Y-4,8,8); }
    }
    int Hit(Point p)
    {
        for (int i = 0; i < points[channel].Count; i++) { PointF s = ScreenPoint(points[channel][i]); if (Math.Abs(p.X-s.X)<=8 && Math.Abs(p.Y-s.Y)<=8) return i; }
        return -1;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); List<PointF> p = points[channel]; int i = Hit(e.Location);
        if (e.Button == MouseButtons.Right) { if (i > 0 && i < p.Count-1) { p.RemoveAt(i); Changed(); } return; }
        if (e.Button != MouseButtons.Left) return;
        if (i < 0 && Plot.Contains(e.Location) && p.Count < 12) {
            PointF v = ValuePoint(e.Location); int j = 1;
            while (j < p.Count-1 && p[j].X < v.X) j++;
            if (v.X > p[j-1].X+.012f && v.X < p[j].X-.012f) { p.Insert(j,v); i = j; Changed(); }
        }
        if (i >= 0) { dragging = i; Capture = true; }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e); if (dragging < 0 || !Capture) return;
        List<PointF> p = points[channel]; int i = dragging; PointF v = ValuePoint(e.Location);
        v.X = i == 0 ? 0 : i == p.Count-1 ? 1 : Math.Max(p[i-1].X+.012f,Math.Min(p[i+1].X-.012f,v.X));
        p[i] = v; Changed();
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = -1; Capture = false; }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) dragging = -1; }
}

// Compiled lookup tables: no GetPixel/SetPixel or dependencies beyond existing SAKI codecs.
sealed class SakiPhotoEngine
{
    readonly byte[][] presetLut = new byte[3][], manualLut = new byte[3][];
    readonly int presetSat, manualSat, strength;
    readonly SakiCube cube;
    readonly SakiHue hue;
    readonly double grain, vignette;
    readonly bool useGpu;
    readonly int vibrance;
    readonly SakiPhotoSettings detailSettings;
    readonly int[] toneDelta = new int[256];
    readonly bool advancedColor;
    internal string Backend {get;private set;}
    internal string BackendDetail {get;private set;}
    internal SakiPhotoEngine(SakiPhotoSettings s)
    {
        SakiPhotoPreset p = s.Preset;
        useGpu=s.UseGpu;
        vibrance=s.Vibrance; detailSettings=s.Copy();
        advancedColor=s.Highlights!=0 || s.Shadows!=0 || vibrance!=0;
        for(int i=0;i<256;i++) {
            double x=i/255.0;
            // Soft tonal masks: zero at the endpoints; strongest in their own ranges.
            double shadow=6.75*x*(1-x)*(1-x)*(1-x);
            double highlight=6.75*x*x*x*(1-x);
            toneDelta[i]=(int)Math.Round(.32*(s.Shadows*shadow+s.Highlights*highlight)*255/100.0);
        }
        cube=s.Lut; hue=new SakiHue(s);
        grain=p==null?0:p.Grain; vignette=p==null?0:p.Vignette;
        presetSat = p == null ? 1024 : (int)Math.Round((1+p.Saturation)*1024);
        manualSat = (int)Math.Round((1+s.Saturation/100.0)*1024);
        strength = p == null && cube==null ? 0 : (int)Math.Round(s.Strength*1024);
        double exposure = Math.Pow(2,s.Exposure), pe = p == null ? 1 : Math.Pow(2,p.Exposure);
        for (int c = 0; c < 3; c++) {
            presetLut[c] = new byte[256]; manualLut[c] = new byte[256];
            for (int i = 0; i < 256; i++) {
                double x = i/255.0, y = x;
                if (p != null) {
                    y = Expose(x, pe); y = Limit((y-.5)*(1+p.Contrast)+.5);
                    y = Limit(y+p.Curve*(2*y-1)*4*y*(1-y));
                    y = p.Fade+(1-p.Fade)*y;
                    double mid = 4*y*(1-y), split = p.Split*(2*y-1)*mid;
                    y += (c==0 ? p.Warmth*mid+split+p.Tint*mid*.45 : c==1 ? -p.Tint*mid-split*.35 : -p.Warmth*mid-split+p.Tint*mid*.45);
                }
                presetLut[c][i] = ToByte(y);
                if(s.Temperature!=0) {
                    double amount=s.Temperature/100.0*.19;
                    y=Limit(x+amount*(c == 0 ? 1 : c == 1 ? 0.12 : -1)*4*x*(1-x));
                } else y=x;
                y = Expose(y,exposure); y = Limit(y+s.Brightness/100.0*.5);
                y = Limit((y-.5)*Math.Pow(2,s.Contrast/50.0)+.5);
                y = Limit((y*255-s.Black)/(s.White-s.Black)); y = Math.Pow(y,1/s.Gamma);
                int level = ToByte(y);
                manualLut[c][i] = s.Curves == null ? (byte)level : s.Curves[c+1][s.Curves[0][level]];
            }
        }
    }
    static double Limit(double x) { return Math.Max(0,Math.Min(1,x)); }
    static byte ToByte(double x) { return (byte)Math.Round(Limit(x)*255); }
    static double Expose(double x,double factor)
    {
        if (factor == 1) return x;
        double linear = x <= .04045 ? x/12.92 : Math.Pow((x+.055)/1.055,2.4);
        linear = Limit(linear*factor);
        return linear <= .0031308 ? 12.92*linear : 1.055*Math.Pow(linear,1/2.4)-.055;
    }
    static int Clip(int x) { return x < 0 ? 0 : x > 255 ? 255 : x; }
    static void Sat(ref int r,ref int g,ref int b,int scale)
    {
        if (scale == 1024) return;
        int l = (54*r+183*g+19*b+128)>>8;
        r = Clip(l+((r-l)*scale+512>>10)); g = Clip(l+((g-l)*scale+512>>10)); b = Clip(l+((b-l)*scale+512>>10));
    }
    void FilmTexture(int x,int y,Size frame,ref int r,ref int g,ref int b)
    {
        double dx=2.0*x/Math.Max(1,frame.Width-1)-1,dy=2.0*y/Math.Max(1,frame.Height-1)-1;
        double shade=1-vignette*Math.Min(1,(dx*dx+dy*dy)*.5);
        uint seed=unchecked((uint)x*374761393u+(uint)y*668265263u+1274126177u);
        seed=unchecked((seed^(seed>>13))*1274126177u); seed^=seed>>16;
        double n=((seed&65535)/65535.0-.5)*2*grain*255;
        r=Clip((int)Math.Round(r*shade+n));g=Clip((int)Math.Round(g*shade+n));b=Clip((int)Math.Round(b*shade+n));
    }
    internal Bitmap Render(Image source,string path=null)
    {
        Bitmap output = new Bitmap(source.Width,source.Height,PixelFormat.Format32bppArgb);
        try {
            using (Graphics g = Graphics.FromImage(output)) {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImage(source,new Rectangle(0,0,output.Width,output.Height),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
            }
            SakiRetouchRecipe edit=detailSettings.RetouchFor(path);
            SakiRetouchEngine.ApplyBitmap(output,edit,true);
            bool colorized=ApplyColorization(output,path);
            BitmapData data = output.LockBits(new Rectangle(0,0,output.Width,output.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try {
                Backend="CPU";BackendDetail="CPU multicore";
                Size frame=output.Size;
                if(detailSettings.SmartPhotometry>0)SakiSmartPhotometry.ApplyBitmap(data,frame,detailSettings.SmartPhotometry);
                if(!TryGpu(data,frame))RenderRows(data,frame);
                if(detailSettings.SmartPhotometry>0)BackendDetail += " + CPU multicore (Smart Photometry)";
                if(colorized)BackendDetail += " + CPU multicore (colorization)";
                if(SakiPhotoDetail.Apply(data,frame,detailSettings))
                    BackendDetail += " + CPU multicore (detail / film effects)";
            } finally { output.UnlockBits(data); }
            SakiRetouchEngine.ApplyBitmap(output,edit,false);
            return output;
        } catch { output.Dispose(); throw; }
    }
    internal SakiGeometry GeometryFor(string path){return detailSettings.GeometryFor(path);}
    internal Bitmap RenderRawPreview(SakiRawFrame source,string path)
    {var copy=source.Copy();new SakiRawEngine(detailSettings).Render(copy,path);return copy.Bitmap8();}
    bool ApplyColorization(Bitmap output,string path)
    {
        SakiColorRecipe recipe;
        if(path==null||detailSettings.Colorizations==null||!detailSettings.Colorizations.TryGetValue(path,out recipe))return false;
        recipe.Apply(output);return true;
    }
    // Each worker owns its row buffer; the locked bitmap is never used via GDI+ on worker threads.
    void RenderRows(BitmapData data,Size frame)
    {
        int stride=data.Stride, rowBytes=checked(frame.Width*4);
        IntPtr scan=data.Scan0;
        int workers=Math.Max(1,Math.Min(8,Environment.ProcessorCount-1));
        if(workers==1 || (long)frame.Width*frame.Height<65536 || frame.Height<16)
        {
            byte[] row=new byte[rowBytes];
            for(int y=0;y<frame.Height;y++) RenderRow(scan,stride,frame,y,row);
            return;
        }
        var options=new System.Threading.Tasks.ParallelOptions {MaxDegreeOfParallelism=workers};
        System.Threading.Tasks.Parallel.For<byte[]>(0,frame.Height,options,
            delegate {return new byte[rowBytes];},
            delegate(int y,System.Threading.Tasks.ParallelLoopState state,byte[] row) {
                RenderRow(scan,stride,frame,y,row);return row;
            },delegate(byte[] row) { });
    }
    void TransformPixel(int x,int y,Size frame,ref int r,ref int g,ref int b)
    {
        if (strength != 0) {
            int pr=presetLut[0][r],pg=presetLut[1][g],pb=presetLut[2][b]; Sat(ref pr,ref pg,ref pb,presetSat);
            if(cube!=null) cube.Apply(ref pr,ref pg,ref pb);
            if(grain>0 || vignette>0) FilmTexture(x,y,frame,ref pr,ref pg,ref pb);
            r += ((pr-r)*strength+512)>>10; g += ((pg-g)*strength+512)>>10; b += ((pb-b)*strength+512)>>10;
        }
        r=manualLut[0][r]; g=manualLut[1][g]; b=manualLut[2][b]; Sat(ref r,ref g,ref b,manualSat); hue.Apply(ref r,ref g,ref b);
        if(advancedColor) ApplyAdvancedColor(ref r,ref g,ref b);
    }
    void ApplyAdvancedColor(ref int r,ref int g,ref int b)
    {
        int delta=toneDelta[(54*r+183*g+19*b+128)>>8];
        r=Clip(r+delta);g=Clip(g+delta);b=Clip(b+delta);
        if(vibrance==0)return;
        int hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b));
        int amount=vibrance>0? (vibrance* (255-hi+lo)*768)/(255*100) : vibrance*768/100;
        Sat(ref r,ref g,ref b,1024+amount);
    }
    void RenderRow(IntPtr scan,int stride,Size frame,int y,byte[] row)
    {
        IntPtr ptr=IntPtr.Add(scan,checked(y*stride));
        Marshal.Copy(ptr,row,0,row.Length);
        for (int x = 0; x < row.Length; x += 4) {
            int b=row[x],g=row[x+1],r=row[x+2];
            TransformPixel(x/4,y,frame,ref r,ref g,ref b);
            row[x]=(byte)b; row[x+1]=(byte)g; row[x+2]=(byte)r; // alpha untouched
        }
        Marshal.Copy(row,0,ptr,row.Length);
    }
    bool TryGpu(BitmapData data,Size frame)
    {
        long count=(long)frame.Width*frame.Height;
        if(!useGpu){BackendDetail="GPU disabled by user";return false;}
        if(count<65536||count>33554432){BackendDetail="CPU: image outside GPU size policy";return false;}
        // The CPU uses doubles. Hard hue-range boundaries can differ with GPU float math.
        if(hue.RequiresExactRange){BackendDetail="CPU: hard hue-range boundaries";return false;}
        if(SakiOpenCl.Disabled){BackendDetail="CPU fallback: "+SakiOpenCl.UnavailableReason;return false;}
        try {
            int[] p=new int[2592];float[] f=new float[770];
            for(int c=0;c<3;c++)for(int i=0;i<256;i++){
                p[c*256+i]=presetLut[c][i];p[768+c*256+i]=manualLut[c][i];
            }
            p[2325]=frame.Width;p[2326]=frame.Height;p[2327]=strength;p[2328]=presetSat;p[2329]=manualSat;
            f[0]=(float)grain;f[1]=(float)vignette;
            float[] cubeData=cube==null?null:cube.ExportGpu(p,f);
            hue.ExportGpu(p);
            p[2334]=advancedColor?1:0;p[2335]=vibrance;
            Array.Copy(toneDelta,0,p,2336,256);
            return GpuPixels(data,frame,p,f,cubeData);
        } catch(Exception ex){BackendDetail="CPU fallback: "+ex.Message;return false;}
    }
    bool GpuPixels(BitmapData data,Size frame,int[] p,float[] f,float[] cubeData)
    {
        int rowBytes=checked(frame.Width*4);
        byte[] pixels=new byte[checked(rowBytes*frame.Height)];
        for(int y=0;y<frame.Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,checked(y*data.Stride)),pixels,y*rowBytes,rowBytes);
        string detail;
        if(!SakiOpenCl.TryRender(pixels,p,f,cubeData,out detail)){BackendDetail="CPU fallback: "+detail;return false;}
        if(!CheckGpuSample(data,frame,pixels)){BackendDetail="CPU fallback: GPU color check exceeded tolerance";return false;}
        for(int y=0;y<frame.Height;y++)Marshal.Copy(pixels,y*rowBytes,IntPtr.Add(data.Scan0,checked(y*data.Stride)),rowBytes);
        Backend="GPU";BackendDetail="OpenCL: "+detail;return true;
    }
    // Compare a distributed sample against the original CPU formulas before committing GPU output.
    bool CheckGpuSample(BitmapData data,Size frame,byte[] pixels)
    {
        int count=pixels.Length/4, samples=Math.Min(256,count);
        for(int i=0;i<samples;i++){
            int k=(int)((long)i*(count-1)/Math.Max(1,samples-1));
            int y=k/frame.Width,x=k%frame.Width;
            IntPtr ptr=IntPtr.Add(data.Scan0,checked(y*data.Stride+x*4));
            int b=Marshal.ReadByte(ptr),g=Marshal.ReadByte(ptr,1),r=Marshal.ReadByte(ptr,2),alpha=Marshal.ReadByte(ptr,3);
            TransformPixel(x,y,frame,ref r,ref g,ref b);
            int offset=k*4;
            if(Math.Abs(b-pixels[offset])>1||Math.Abs(g-pixels[offset+1])>1||Math.Abs(r-pixels[offset+2])>1||alpha!=pixels[offset+3])return false;
        }
        return true;
    }

}

// Spatial effects use a separate immutable input so parallel rows never read edited neighbours.
static class SakiPhotoDetail
{
    sealed class Frame
    {
        internal readonly int Width,Height,RowBytes;
        internal readonly byte[] Pixels;
        internal Frame(BitmapData data,Size size)
        {
            Width=size.Width;Height=size.Height;RowBytes=checked(Width*4);
            Pixels=new byte[checked(RowBytes*Height)];
            for(int y=0;y<Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,checked(y*data.Stride)),Pixels,y*RowBytes,RowBytes);
        }
        internal int Index(int x,int y){return y*RowBytes+x*4;}
        internal int Luma(int i){return (54*Pixels[i+2]+183*Pixels[i+1]+19*Pixels[i]+128)>>8;}
        internal int Neighbour(int x,int y,int center)
        {
            int i=Index(Math.Max(0,Math.Min(Width-1,x)),Math.Max(0,Math.Min(Height-1,y)));
            int alpha=Pixels[i+3];return (Luma(i)*alpha+center*(255-alpha)+127)/255;
        }
    }
    sealed class LocalTone
    {
        readonly int width,height;
        readonly float[] values;
        internal LocalTone(Frame frame,bool highlights)
        {
            double scale=Math.Min(1.0,384.0/Math.Max(frame.Width,frame.Height));
            width=Math.Max(1,(int)Math.Round(frame.Width*scale));height=Math.Max(1,(int)Math.Round(frame.Height*scale));
            values=BuildGrid(frame,width,height,highlights);
            int radius=Math.Max(1,(int)Math.Round(Math.Min(width,height)*(highlights ? .025 : .045)));
            Blur(values,width,height,radius);
        }
        static float[] BuildGrid(Frame frame,int w,int h,bool highlights)
        {
            float[] grid=new float[w*h];
            System.Threading.Tasks.Parallel.For(0,h,Options(),delegate(int gy) {
                int y0=gy*frame.Height/h,y1=(gy+1)*frame.Height/h;
                for(int gx=0;gx<w;gx++) {
                    int x0=gx*frame.Width/w,x1=(gx+1)*frame.Width/w;
                    long sum=0,weight=0;
                    for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++) {
                        int i=frame.Index(x,y),a=frame.Pixels[i+3];int lum=frame.Luma(i);sum+=(long)(highlights?Math.Max(0,lum-170):lum)*a;weight+=a;
                    }
                    grid[gy*w+gx]=weight==0?(highlights?0f:128f):(float)sum/weight;
                }
            });
            return grid;
        }
        static void Blur(float[] grid,int w,int h,int radius)
        {
            float[] temp=new float[grid.Length];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++) {
                float sum=0;int lo=Math.Max(0,x-radius),hi=Math.Min(w-1,x+radius);
                for(int k=lo;k<=hi;k++)sum+=grid[y*w+k];temp[y*w+x]=sum/(hi-lo+1);
            }
            for(int y=0;y<h;y++)for(int x=0;x<w;x++) {
                float sum=0;int lo=Math.Max(0,y-radius),hi=Math.Min(h-1,y+radius);
                for(int k=lo;k<=hi;k++)sum+=temp[k*w+x];grid[y*w+x]=sum/(hi-lo+1);
            }
        }
        internal double At(int x,int y,Frame frame)
        {
            double gx=Math.Max(0,Math.Min(width-1,(x+.5)*width/frame.Width-.5));
            double gy=Math.Max(0,Math.Min(height-1,(y+.5)*height/frame.Height-.5));
            int a=(int)gx,b=(int)gy,c=Math.Min(width-1,a+1),d=Math.Min(height-1,b+1);
            double tx=gx-a,ty=gy-b;
            double top=values[b*width+a]*(1-tx)+values[b*width+c]*tx;
            double bottom=values[d*width+a]*(1-tx)+values[d*width+c]*tx;
            return top*(1-ty)+bottom*ty;
        }
    }
    static System.Threading.Tasks.ParallelOptions Options()
    { return new System.Threading.Tasks.ParallelOptions {MaxDegreeOfParallelism=Math.Max(1,Math.Min(8,Environment.ProcessorCount-1))}; }
    static int Clip(double value) { return (int)Math.Round(Math.Max(0,Math.Min(255,value))); }
    internal static bool Apply(BitmapData data,Size size,SakiPhotoSettings settings)
    {
        bool denoise=settings.NoiseReduction!=0;
        bool detail=settings.Hdr!=0||settings.Sharpness!=0||settings.Clarity!=0||settings.Dehaze!=0;
        bool film=settings.Grain!=0||settings.Vignette!=0||settings.Bloom!=0;
        bool nature=settings.NatureDetails!=0;
        if(!denoise&&!detail&&!film&&!nature)return false;
        if(denoise) {
            Frame source=new Frame(data,size);
            DenoisePass pass=new DenoisePass(source,settings.NoiseReduction);
            ApplyRows(data,source,pass.RenderRow);
        }
        if(detail) {
            Frame source=new Frame(data,size);
            DetailPass pass=new DetailPass(source,settings);
            ApplyRows(data,source,pass.RenderRow);
        }
        if(nature)SakiNatureDetails.ApplyBitmap(data,size,settings.NatureDetails);
        if(film) {
            Frame source=new Frame(data,size);
            FilmPass pass=new FilmPass(source,settings);
            ApplyRows(data,source,pass.RenderRow);
        }
        return true;
    }
    static void ApplyRows(BitmapData data,Frame frame,Action<int,byte[]> render)
    {
        int stride=data.Stride;IntPtr scan=data.Scan0;
        System.Threading.Tasks.Parallel.For<byte[]>(0,frame.Height,Options(),
            delegate {return new byte[frame.RowBytes];},
            delegate(int y,System.Threading.Tasks.ParallelLoopState state,byte[] row) {
                Buffer.BlockCopy(frame.Pixels,y*frame.RowBytes,row,0,row.Length);
                render(y,row);Marshal.Copy(row,0,IntPtr.Add(scan,checked(y*stride)),row.Length);return row;
            },delegate(byte[] row){});
    }
    sealed class DetailPass
    {
        readonly Frame frame;readonly LocalTone local;readonly double hdr,sharpness,clarity,dehaze;
        internal DetailPass(Frame source,SakiPhotoSettings s)
        {
            frame=source;hdr=s.Hdr/100.0;sharpness=s.Sharpness/100.0;clarity=s.Clarity/100.0;dehaze=s.Dehaze/100.0;
            if(hdr!=0||clarity!=0||dehaze!=0)local=new LocalTone(frame,false);
        }
        internal void RenderRow(int y,byte[] row)
        {
            for(int x=0;x<frame.Width;x++) {
                int i=frame.Index(x,y),j=x*4;
                if(frame.Pixels[i+3]==0)continue;
                int lum=frame.Luma(i);double shift=0;
                if(local!=null) {
                    double tone=local.At(x,y,frame),v=lum/255.0;
                    shift+=hdr*((128-tone)*.36+(lum-tone)*.50)*4*v*(1-v);
                    shift+=clarity*(lum-tone)*.90;
                    // Approximate haze removal: reduce the veiling pedestal and boost local separation.
                    shift+=dehaze*(-Math.Min(42,tone*.18)*(1-v)+(lum-tone)*.65);
                }
                if(sharpness>0)shift+=sharpness*1.3*(lum-Blur3(x,y,lum));
                int delta=(int)Math.Round(Math.Max(-64,Math.Min(64,shift)));
                for(int c=0;c<3;c++)row[j+c]=(byte)Clip(frame.Pixels[i+c]+delta);
            }
        }
        double Blur3(int x,int y,int lum)
        {
            int axial=frame.Neighbour(x-1,y,lum)+frame.Neighbour(x+1,y,lum)+frame.Neighbour(x,y-1,lum)+frame.Neighbour(x,y+1,lum);
            int corner=frame.Neighbour(x-1,y-1,lum)+frame.Neighbour(x+1,y-1,lum)+frame.Neighbour(x-1,y+1,lum)+frame.Neighbour(x+1,y+1,lum);
            return (4*lum+2*axial+corner)/16.0;
        }
    }
    sealed class DenoisePass
    {
        readonly Frame frame;readonly double amount;readonly int[] weights=new int[766];
        internal DenoisePass(Frame source,int value)
        {
            frame=source;amount=value/100.0;double sigma=12+42*amount;
            for(int i=0;i<weights.Length;i++)weights[i]=(int)Math.Round(256*Math.Exp(-.5*i*i/(sigma*sigma)));
        }
        internal void RenderRow(int y,byte[] row)
        {
            for(int x=0;x<frame.Width;x++) {
                int i=frame.Index(x,y),j=x*4;
                if(frame.Pixels[i+3]==0)continue;
                SmoothPixel(x,y,i,row,j);
            }
        }
        void SmoothPixel(int x,int y,int i,byte[] row,int j)
        {
            byte[] p=frame.Pixels;int b=p[i],g=p[i+1],r=p[i+2];
            int total=4*256*255,bs=b*total,gs=g*total,rs=r*total;
            for(int oy=-1;oy<=1;oy++)for(int ox=-1;ox<=1;ox++) {
                if(ox==0&&oy==0)continue;
                int k=frame.Index(Math.Max(0,Math.Min(frame.Width-1,x+ox)),Math.Max(0,Math.Min(frame.Height-1,y+oy)));
                int diff=Math.Abs(b-p[k])+Math.Abs(g-p[k+1])+Math.Abs(r-p[k+2]);
                int w=weights[diff]*p[k+3]*(Math.Abs(ox)+Math.Abs(oy)==1?2:1);
                total+=w;bs+=p[k]*w;gs+=p[k+1]*w;rs+=p[k+2]*w;
            }
            row[j]=(byte)Clip(b+(bs/(double)total-b)*amount);
            row[j+1]=(byte)Clip(g+(gs/(double)total-g)*amount);
            row[j+2]=(byte)Clip(r+(rs/(double)total-r)*amount);
        }
    }
    sealed class FilmPass
    {
        readonly Frame frame;readonly LocalTone glow;readonly double grain,vignette,bloom,roughness,frequency;
        internal FilmPass(Frame source,SakiPhotoSettings s)
        {
            frame=source;vignette=s.Vignette/100.0*.75;bloom=s.Bloom/100.0;
            roughness=s.GrainRoughness/100.0;
            double iso=Math.Sqrt(Math.Max(100,s.FilmIso)/400.0);
            grain=s.Grain/100.0*18*Math.Min(2.8,iso);
            frequency=1500.0/(Math.Max(frame.Width,frame.Height)*(1+s.GrainSize/100.0*5)*Math.Sqrt(iso));
            if(bloom>0)glow=new LocalTone(frame,true);
        }
        internal void RenderRow(int y,byte[] row)
        {
            double dy=2.0*(y+.5)/frame.Height-1;
            for(int x=0;x<frame.Width;x++) {
                int i=frame.Index(x,y),j=x*4;
                if(frame.Pixels[i+3]==0)continue;
                double dx=2.0*(x+.5)/frame.Width-1;
                double edge=Math.Min(1,(dx*dx+dy*dy)*.5);
                double shade=1-vignette*edge*edge;
                double light=glow==null?0:glow.At(x,y,frame)/85.0*bloom*.65;
                double noise=grain==0?0:GrainAt(x,y,frame.Luma(i));
                for(int c=0;c<3;c++) {
                    double v=frame.Pixels[i+c];v+=(255-v)*light;
                    row[j+c]=(byte)Clip(v*shade+noise);
                }
            }
        }
        double GrainAt(int x,int y,int lum)
        {
            double gx=x*frequency,gy=y*frequency;
            int a=(int)gx,b=(int)gy;double tx=gx-a,ty=gy-b;
            double top=Hash(a,b)*(1-tx)+Hash(a+1,b)*tx;
            double bottom=Hash(a,b+1)*(1-tx)+Hash(a+1,b+1)*tx;
            double soft=top*(1-ty)+bottom*ty;
            double fine=Hash((int)(gx*2),(int)(gy*2));
            double l=lum/255.0,mask=.25+.75*4*l*(1-l);
            return grain*mask*(soft*(1-roughness)+fine*roughness);
        }
        static double Hash(int x,int y)
        {
            uint seed=unchecked((uint)x*374761393u+(uint)y*668265263u+1274126177u);
            seed=unchecked((seed^(seed>>13))*1274126177u);seed^=seed>>16;
            return (seed&65535)/32767.5-1;
        }
    }
}

// OpenCL 1.2 is optional. No managed wrapper or SDK is required to build SAKI.
// The driver is loaded lazily; the CPU remains the authoritative fallback.
static class SakiOpenCl
{
    const string Library = "OpenCL.dll";
    const ulong DeviceGpu = 4, MemReadWrite = 1, MemReadOnly = 4, MemCopyHost = 32;
    const uint DeviceName = 0x102B, BuildLog = 0x1183;
    const int ChunkPixels = 1048576;
    static readonly object gate = new object();
    static IntPtr context, queue, program, kernel;
    static bool attempted;
    static volatile bool disabled;
    static string deviceName, unavailable;
    internal static bool Disabled {get{return disabled;}}
    internal static string UnavailableReason {get{return unavailable;}}
    static readonly float[] emptyCube = {0f};

    [DllImport(Library, ExactSpelling=true)] static extern int clGetPlatformIDs(uint count, [Out] IntPtr[] platforms, out uint found);
    [DllImport(Library, ExactSpelling=true)] static extern int clGetDeviceIDs(IntPtr platform, ulong type, uint count, [Out] IntPtr[] devices, out uint found);
    [DllImport(Library, ExactSpelling=true)] static extern int clGetDeviceInfo(IntPtr device,uint param,UIntPtr size,[Out] byte[] value,out UIntPtr actual);
    [DllImport(Library, ExactSpelling=true)] static extern IntPtr clCreateContext(IntPtr properties,uint count,IntPtr[] devices,IntPtr notify,IntPtr user,out int error);
    [DllImport(Library, ExactSpelling=true)] static extern IntPtr clCreateCommandQueue(IntPtr context,IntPtr device,ulong props,out int error);
    [DllImport(Library, ExactSpelling=true)] static extern IntPtr clCreateProgramWithSource(IntPtr context,uint count,IntPtr[] sources,UIntPtr[] lengths,out int error);
    [DllImport(Library, ExactSpelling=true,CharSet=CharSet.Ansi)] static extern int clBuildProgram(IntPtr program,uint count,IntPtr[] devices,string options,IntPtr notify,IntPtr user);
    [DllImport(Library, ExactSpelling=true)] static extern int clGetProgramBuildInfo(IntPtr program,IntPtr device,uint param,UIntPtr size,[Out] byte[] value,out UIntPtr actual);
    [DllImport(Library, ExactSpelling=true,CharSet=CharSet.Ansi)] static extern IntPtr clCreateKernel(IntPtr program,string name,out int error);
    [DllImport(Library, ExactSpelling=true)] static extern IntPtr clCreateBuffer(IntPtr context,ulong flags,UIntPtr size,IntPtr host,out int error);
    [DllImport(Library, ExactSpelling=true,EntryPoint="clSetKernelArg")] static extern int SetMemArg(IntPtr kernel,uint index,UIntPtr size,ref IntPtr value);
    [DllImport(Library, ExactSpelling=true,EntryPoint="clSetKernelArg")] static extern int SetIntArg(IntPtr kernel,uint index,UIntPtr size,ref int value);
    [DllImport(Library, ExactSpelling=true)] static extern int clEnqueueNDRangeKernel(IntPtr queue,IntPtr kernel,uint dimensions,IntPtr offset,UIntPtr[] global,IntPtr local,uint waitCount,IntPtr waitList,IntPtr evt);
    [DllImport(Library, ExactSpelling=true)] static extern int clEnqueueReadBuffer(IntPtr queue,IntPtr buffer,uint blocking,UIntPtr offset,UIntPtr size,IntPtr destination,uint waitCount,IntPtr waitList,IntPtr evt);
    [DllImport(Library, ExactSpelling=true)] static extern int clReleaseMemObject(IntPtr value);
    [DllImport(Library, ExactSpelling=true)] static extern int clReleaseKernel(IntPtr value);
    [DllImport(Library, ExactSpelling=true)] static extern int clReleaseProgram(IntPtr value);
    [DllImport(Library, ExactSpelling=true)] static extern int clReleaseCommandQueue(IntPtr value);
    [DllImport(Library, ExactSpelling=true)] static extern int clReleaseContext(IntPtr value);
    [DllImport(Library, ExactSpelling=true)] static extern int clFinish(IntPtr value);

    static SakiOpenCl()
    {
        AppDomain.CurrentDomain.ProcessExit += delegate {lock(gate) Release();};
    }
    static void Check(int code,string operation)
    { if(code!=0)throw new InvalidOperationException(operation+" (OpenCL "+code+")"); }
    static void CheckHandle(IntPtr handle,int code,string operation)
    { Check(code,operation);if(handle==IntPtr.Zero)throw new InvalidOperationException(operation+": null handle"); }
    static string Decode(byte[] bytes)
    { return Encoding.UTF8.GetString(bytes).TrimEnd('\0').Trim(); }
    static string Name(IntPtr device)
    {
        UIntPtr length;
        Check(clGetDeviceInfo(device,DeviceName,UIntPtr.Zero,null,out length),"GPU name size");
        byte[] name=new byte[checked((int)length.ToUInt64())];
        Check(clGetDeviceInfo(device,DeviceName,length,name,out length),"GPU name");
        return Decode(name);
    }
    static string CompilerLog(IntPtr device)
    {
        UIntPtr length;
        if(clGetProgramBuildInfo(program,device,BuildLog,UIntPtr.Zero,null,out length)!=0||length.ToUInt64()>1048576)return "";
        byte[] log=new byte[(int)length.ToUInt64()];
        return clGetProgramBuildInfo(program,device,BuildLog,length,log,out length)==0?Decode(log):"";
    }
    static void Release()
    {
        if(queue!=IntPtr.Zero)clFinish(queue);
        if(kernel!=IntPtr.Zero){clReleaseKernel(kernel);kernel=IntPtr.Zero;}
        if(program!=IntPtr.Zero){clReleaseProgram(program);program=IntPtr.Zero;}
        if(queue!=IntPtr.Zero){clReleaseCommandQueue(queue);queue=IntPtr.Zero;}
        if(context!=IntPtr.Zero){clReleaseContext(context);context=IntPtr.Zero;}
    }
    static void Create(IntPtr device)
    {
        int error;IntPtr[] devices={device};
        context=clCreateContext(IntPtr.Zero,1,devices,IntPtr.Zero,IntPtr.Zero,out error);CheckHandle(context,error,"Create context");
        queue=clCreateCommandQueue(context,device,0,out error);CheckHandle(queue,error,"Create queue");
        byte[] source=Encoding.ASCII.GetBytes(KernelSource);
        GCHandle pin=GCHandle.Alloc(source,GCHandleType.Pinned);
        try {program=clCreateProgramWithSource(context,1,new[]{pin.AddrOfPinnedObject()},new[]{(UIntPtr)source.Length},out error);CheckHandle(program,error,"Create program");}
        finally {pin.Free();}
        error=clBuildProgram(program,1,devices,"-cl-std=CL1.2",IntPtr.Zero,IntPtr.Zero);
        if(error!=0)throw new InvalidOperationException("OpenCL build "+error+": "+CompilerLog(device));
        kernel=clCreateKernel(program,"photo",out error);CheckHandle(kernel,error,"Create kernel");
        deviceName=Name(device);
    }
    static bool Initialize()
    {
        if(attempted)return kernel!=IntPtr.Zero;
        attempted=true;
        try {
            uint count;
            Check(clGetPlatformIDs(0,null,out count),"Find OpenCL platforms");
            IntPtr[] platforms=new IntPtr[checked((int)count)];
            Check(clGetPlatformIDs(count,platforms,out count),"Read OpenCL platforms");
            foreach(IntPtr platform in platforms) {
                uint found;
                if(clGetDeviceIDs(platform,DeviceGpu,0,null,out found)!=0||found==0)continue;
                IntPtr[] devices=new IntPtr[checked((int)found)];
                if(clGetDeviceIDs(platform,DeviceGpu,found,devices,out found)!=0)continue;
                foreach(IntPtr device in devices) {
                    try {Create(device);return true;}
                    catch(Exception ex){unavailable=ex.Message;Release();}
                }
            }
            if(unavailable==null)unavailable="No compatible OpenCL GPU";
        } catch(Exception ex){unavailable=ex.Message;Release();}
        return false;
    }
    static IntPtr Buffer(Array data,int byteCount)
    {
        GCHandle pin=GCHandle.Alloc(data,GCHandleType.Pinned);
        try {return Buffer(pin.AddrOfPinnedObject(),byteCount,MemReadOnly);}
        finally {pin.Free();}
    }
    static IntPtr Buffer(IntPtr data,int byteCount,ulong access)
    {
        int error;IntPtr buffer=clCreateBuffer(context,access|MemCopyHost,(UIntPtr)byteCount,data,out error);
        if(error!=0||buffer==IntPtr.Zero){if(buffer!=IntPtr.Zero)clReleaseMemObject(buffer);CheckHandle(buffer,error,"Create GPU buffer");}
        return buffer;
    }
    static void Bind(uint index,IntPtr buffer)
    { Check(SetMemArg(kernel,index,(UIntPtr)IntPtr.Size,ref buffer),"Bind GPU buffer"); }
    static void Free(IntPtr buffer) {if(buffer!=IntPtr.Zero)clReleaseMemObject(buffer);}
    static void RunChunk(IntPtr host,int offset,int count)
    {
        IntPtr pixels=IntPtr.Zero;
        try {
            int length=checked(count*4);IntPtr destination=IntPtr.Add(host,checked(offset*4));
            pixels=Buffer(destination,length,MemReadWrite);Bind(0,pixels);
            Check(SetIntArg(kernel,4,(UIntPtr)4,ref offset),"Set GPU offset");
            Check(clEnqueueNDRangeKernel(queue,kernel,1,IntPtr.Zero,new[]{(UIntPtr)count},IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero),"Run GPU kernel");
            Check(clEnqueueReadBuffer(queue,pixels,1,UIntPtr.Zero,(UIntPtr)length,destination,0,IntPtr.Zero,IntPtr.Zero),"Read GPU result");
        } finally {Free(pixels);}
    }
    static void Run(byte[] pixels,int[] ints,float[] floats,float[] cube)
    {
        IntPtr p=IntPtr.Zero,f=IntPtr.Zero,c=IntPtr.Zero;
        GCHandle pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
        try {
            p=Buffer(ints,checked(ints.Length*4));f=Buffer(floats,checked(floats.Length*4));
            float[] lut=cube??emptyCube;c=Buffer(lut,checked(lut.Length*4));
            Bind(1,p);Bind(2,f);Bind(3,c);
            int total=pixels.Length/4;
            for(int offset=0;offset<total;) {
                int count=Math.Min(ChunkPixels,total-offset);RunChunk(pin.AddrOfPinnedObject(),offset,count);offset+=count;
            }
        } finally {Free(c);Free(f);Free(p);pin.Free();}
    }
    internal static bool TryRender(byte[] pixels,int[] ints,float[] floats,float[] cube,out string detail)
    {
        lock(gate) {
            if(!Initialize()){detail=unavailable;disabled=true;return false;}
            try {Run(pixels,ints,floats,cube);detail=deviceName;return true;}
            catch(Exception ex){unavailable=ex.Message;Release();detail=unavailable;disabled=true;return false;}
        }
    }
    const string KernelSource = @"
#pragma OPENCL FP_CONTRACT OFF
#define PL 0
#define ML 768
#define LOW 1536
#define HUE 2304
#define SAT 2311
#define LIGHT 2318
#define WIDTH 2325
#define HEIGHT 2326
#define STRENGTH 2327
#define PSAT 2328
#define MSAT 2329
#define CUBE_MODE 2330
#define CUBE_SIZE 2331
#define HUE_ACTIVE 2332
#define OVERLAP 2333
inline int clip8(int v) { return clamp(v,0,255); }
inline int3 saturation8(int3 v,int scale) {
    if(scale==1024) return v;
    int l=(54*v.x+183*v.y+19*v.z+128)>>8;
    return clamp((int3)(l)+(((v-l)*scale+512)>>10),0,255);
}
inline float interp(float a,float b,float t) {return a+(b-a)*t;}
inline int lutbyte(float v) {return v<=0.0f?0:v>=1.0f?255:(int)(v*255.0f+0.5f);}
inline float cube_channel(__global const float *d,int i,int sg,int sb,float3 t) {
    float lo=interp(interp(d[i],d[i+3],t.x),interp(d[i+sg],d[i+sg+3],t.x),t.y);
    int j=i+sb;
    float hi=interp(interp(d[j],d[j+3],t.x),interp(d[j+sg],d[j+sg+3],t.x),t.y);
    return interp(lo,hi,t.z);
}
inline int3 apply_cube(int3 v,__global const int *p,__global const float *f,__global const float *d) {
    int3 k=(int3)(p[LOW+v.x],p[LOW+256+v.y],p[LOW+512+v.z]);
    float3 t=(float3)(f[2+v.x],f[258+v.y],f[514+v.z]);
    if(p[CUBE_MODE]==1) return (int3)(lutbyte(interp(d[k.x*3],d[(k.x+1)*3],t.x)),lutbyte(interp(d[k.y*3+1],d[(k.y+1)*3+1],t.y)),lutbyte(interp(d[k.z*3+2],d[(k.z+1)*3+2],t.z)));
    int sg=p[CUBE_SIZE]*3,sb=p[CUBE_SIZE]*sg,i=k.z*sb+k.y*sg+k.x*3;
    return (int3)(lutbyte(cube_channel(d,i,sg,sb,t)),lutbyte(cube_channel(d,i+1,sg,sb,t)),lutbyte(cube_channel(d,i+2,sg,sb,t)));
}
inline int3 film(int3 v,int x,int y,__global const int *p,__global const float *f) {
    float dx=2.0f*x/max(1,p[WIDTH]-1)-1.0f,dy=2.0f*y/max(1,p[HEIGHT]-1)-1.0f;
    float shade=1.0f-f[1]*min(1.0f,(dx*dx+dy*dy)*0.5f);
    uint seed=(uint)x*374761393u+(uint)y*668265263u+1274126177u;
    seed=(seed^(seed>>13))*1274126177u;seed^=seed>>16;
    float n=((seed&65535u)/65535.0f-0.5f)*2.0f*f[0]*255.0f;
    return clamp(convert_int3_rte(convert_float3(v)*shade+n),0,255);
}
inline float wrap_h(float v){return v-floor(v);}
inline float adjust_h(float v,float a){return clamp(a<0.0f?v*(1.0f+a):v+(1.0f-v)*a,0.0f,1.0f);}
inline float blend_h(__global const int *p,int base,int i,int j,float t){return p[base]+p[base+i]*(1.0f-t)+p[base+j]*t;}
inline float hchannel(float p,float q,float t){
    t=wrap_h(t);if(t<1.0f/6.0f)return p+(q-p)*6.0f*t;
    if(t<0.5f)return q;if(t<2.0f/3.0f)return p+(q-p)*(2.0f/3.0f-t)*6.0f;return p;
}
inline int3 apply_hue(int3 v,__global const int *p) {
    float3 c=convert_float3(v)/255.0f;
    float hi=max(c.x,max(c.y,c.z)),lo=min(c.x,min(c.y,c.z)),d=hi-lo,l=(hi+lo)*0.5f,h=0.0f,s=0.0f;
    if(d>0.0f){
        s=d/(1.0f-fabs(2.0f*l-1.0f));
        h=wrap_h((hi==c.x?(c.y-c.z)/d:hi==c.y?(c.z-c.x)/d+2.0f:(c.x-c.y)/d+4.0f)/6.0f);
        float pos=h*6.0f;int a=min(5,(int)floor(pos)),i=a+1,j=(a+1)%6+1;
        float frac=pos-a,w=p[OVERLAP]/100.0f,t=w==0.0f?(frac<0.5f?0.0f:1.0f):clamp((frac-(0.5f-w*0.5f))/w,0.0f,1.0f);
        h=wrap_h(h+blend_h(p,HUE,i,j,t)/360.0f);
        s=adjust_h(s,clamp(blend_h(p,SAT,i,j,t)/100.0f,-1.0f,1.0f));
        l=adjust_h(l,clamp(blend_h(p,LIGHT,i,j,t)/100.0f,-1.0f,1.0f));
    } else l=adjust_h(l,p[LIGHT]/100.0f);
    float q=l<0.5f?l*(1.0f+s):l+s-l*s,a=2.0f*l-q;
    return convert_int3_rte(clamp((float3)(hchannel(a,q,h+1.0f/3.0f),hchannel(a,q,h),hchannel(a,q,h-1.0f/3.0f)),0.0f,1.0f)*255.0f);
}
__kernel void photo(__global uchar4 *pixels,__global const int *p,__global const float *f,__global const float *cube,int offset) {
    size_t k=get_global_id(0);uchar4 bgra=pixels[k];int3 v=(int3)(bgra.z,bgra.y,bgra.x);
    if(p[STRENGTH]!=0){
        int3 a=(int3)(p[PL+v.x],p[PL+256+v.y],p[PL+512+v.z]);a=saturation8(a,p[PSAT]);
        if(p[CUBE_MODE]!=0)a=apply_cube(a,p,f,cube);
        if(f[0]>0.0f||f[1]>0.0f){int pixel=offset+(int)k;a=film(a,pixel%p[WIDTH],pixel/p[WIDTH],p,f);}
        v+=((a-v)*p[STRENGTH]+512)>>10;
    }
    v=(int3)(p[ML+v.x],p[ML+256+v.y],p[ML+512+v.z]);v=saturation8(v,p[MSAT]);
    if(p[HUE_ACTIVE]!=0)v=apply_hue(v,p);
    if(p[2334]!=0){
        int delta=p[2336+((54*v.x+183*v.y+19*v.z+128)>>8)];
        v=clamp(v+delta,0,255);
        int a=p[2335];
        if(a!=0){
            int hi=max(v.x,max(v.y,v.z)),lo=min(v.x,min(v.y,v.z));
            int amount=a>0?a*(255-hi+lo)*768/(255*100):a*768/100;
            v=saturation8(v,1024+amount);
        }
    }
    pixels[k]=(uchar4)(v.z,v.y,v.x,bgra.w);
}
";
}

sealed class SakiPhotoSlider : UserControl
{
    readonly TrackBar bar; readonly NumericUpDown number; bool syncing;
    internal event EventHandler ValueChanged;
    internal SakiPhotoSlider(string title,int min,int max,int initial,int divisor)
    {
        Height=26; Dock=DockStyle.Top; Margin=Padding.Empty;
        TableLayoutPanel line=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));
        line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,60));
        line.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Label label=new Label {Text=title,AutoEllipsis=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty};
        number=new NumericUpDown { Minimum=(decimal)min/divisor,Maximum=(decimal)max/divisor,Value=(decimal)initial/divisor,
            DecimalPlaces=divisor==1?0:1,Increment=1m/divisor,Dock=DockStyle.Fill,TextAlign=HorizontalAlignment.Right,Margin=new Padding(1,2,0,0) };
        bar=new TrackBar { Minimum=min,Maximum=max,Value=initial,TickStyle=TickStyle.None,AutoSize=false,Dock=DockStyle.Fill,SmallChange=1,LargeChange=divisor==1?10:5,Margin=Padding.Empty };
        line.Controls.Add(label,0,0);line.Controls.Add(bar,1,0);line.Controls.Add(number,2,0);Controls.Add(line);
        bar.ValueChanged += delegate { if(syncing)return; syncing=true; number.Value=(decimal)bar.Value/divisor; syncing=false; RaiseChanged(); };
        number.ValueChanged += delegate { if(syncing)return; syncing=true; bar.Value=(int)Math.Round(number.Value*divisor); syncing=false; RaiseChanged(); };
    }
    void RaiseChanged() { if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty); }
    internal int Value { get { return bar.Value; } set { bar.Value=value; } }
}

// Fixed-height control rows. The unused space is outside the controls, never inside a slider.
sealed class SakiPhotoControlStack : Panel
{
    readonly List<KeyValuePair<Control,int>> rows=new List<KeyValuePair<Control,int>>();
    internal SakiPhotoControlStack(){AutoScroll=false;Margin=Padding.Empty;BackColor=Color.White;}
    internal void AddRow(Control control,int height)
    {
        control.Dock=DockStyle.None;control.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        control.Margin=Padding.Empty;rows.Add(new KeyValuePair<Control,int>(control,height));Controls.Add(control);
    }
    static int Scaled(int value,float scale){return Math.Max(1,(int)Math.Round(value*scale));}
    internal int RequiredHeight(float scale)
    {
        int height=0;foreach(var row in rows)height+=Scaled(row.Value,scale);return height;
    }
    internal void ArrangeRows(float scale)
    {
        int y=0,pad=Scaled(3,scale),width=Math.Max(1,ClientSize.Width-2*pad);
        SuspendLayout();
        try {
            foreach(var row in rows){int height=Scaled(row.Value,scale);row.Key.SetBounds(pad,y,width,height);y+=height;}
        } finally {ResumeLayout(false);}
    }
}

// Compact toolbar glyphs, drawn locally with GDI+ (no fonts, icon files or DLLs).
static class SakiToolbarIcons
{
    internal enum Glyph { Undo, Redo, Split, Info, Crop, Straighten, WhiteBalance, Aberration, Spot, Local, Histogram }
    static readonly Color Accent=Color.FromArgb(192,0,93);
    static readonly Color ActiveBackground=Color.FromArgb(250,232,241);
    internal static Action Bind(ButtonBase button,Glyph glyph,string accessibleName,Func<bool> active)
    {
        button.Text="";button.AccessibleName=accessibleName;button.AccessibleDescription=accessibleName;
        button.AutoSize=false;button.Size=new Size(30,30);button.Margin=new Padding(0,3,5,3);
        button.FlatStyle=FlatStyle.Flat;button.UseVisualStyleBackColor=false;
        button.FlatAppearance.BorderSize=0;button.FlatAppearance.MouseOverBackColor=Color.FromArgb(238,238,238);
        button.FlatAppearance.MouseDownBackColor=ActiveBackground;button.FlatAppearance.CheckedBackColor=ActiveBackground;
        button.ImageAlign=ContentAlignment.MiddleCenter;button.TextImageRelation=TextImageRelation.Overlay;
        Bitmap owned=null;int lastSize=0;bool lastEnabled=false,lastActive=false;
        Action refresh=delegate {
            if(button.IsDisposed||button.Disposing)return;
            bool enabled=button.Enabled,on=active!=null&&active();
            int size=Math.Max(12,Math.Min(48,Math.Min(button.Width,button.Height)*3/4));
            button.BackColor=on?ActiveBackground:Color.White;
            if(owned!=null&&lastSize==size&&lastEnabled==enabled&&lastActive==on)return;
            Bitmap next=Draw(glyph,size,enabled,on);Bitmap old=owned;
            owned=next;button.Image=next;lastSize=size;lastEnabled=enabled;lastActive=on;
            if(old!=null)old.Dispose();
        };
        button.EnabledChanged+=delegate{refresh();};button.SizeChanged+=delegate{refresh();};
        CheckBox toggle=button as CheckBox;
        if(toggle!=null)toggle.CheckedChanged+=delegate{refresh();};
        button.Disposed+=delegate{if(owned!=null){owned.Dispose();owned=null;}};
        refresh();return refresh;
    }
    static Bitmap Draw(Glyph glyph,int size,bool enabled,bool active)
    {
        Bitmap bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        try {
            using(Graphics g=Graphics.FromImage(bitmap))
            using(Pen p=new Pen(!enabled?Color.FromArgb(150,150,150):active?Accent:Color.FromArgb(40,40,40),2.1f))
            using(SolidBrush ink=new SolidBrush(p.Color)){
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.ScaleTransform(size/24f,size/24f);
                p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                p.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                switch(glyph){
                    case Glyph.Undo:case Glyph.Redo:DrawHistory(g,p,glyph==Glyph.Redo);break;
                    case Glyph.Split:
                        // Outline only: both panels remain hollow, including in the active state.
                        g.DrawRectangle(p,3.5f,3.5f,17,17);g.DrawLine(p,12,3.5f,12,20.5f);break;
                    case Glyph.Info:
                        g.DrawEllipse(p,3,3,18,18);g.FillEllipse(ink,10.8f,6.3f,2.4f,2.4f);
                        g.DrawLine(p,12,11,12,17);g.DrawLine(p,10,11,12,11);g.DrawLine(p,10,17,14,17);break;
                    case Glyph.Crop:
                        g.DrawLines(p,new[]{new Point(6,2),new Point(6,18),new Point(22,18)});
                        g.DrawLines(p,new[]{new Point(2,6),new Point(18,6),new Point(18,22)});break;
                    case Glyph.Straighten:
                        g.DrawPolygon(p,new[]{new Point(3,8),new Point(19,4),new Point(22,16),new Point(6,20)});
                        p.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;g.DrawLine(p,1,12,23,12);break;
                    case Glyph.WhiteBalance:DrawEyedropper(g,p);break;
                    case Glyph.Aberration:DrawRgb(g,p,enabled);break;
                    case Glyph.Spot:DrawSpot(g,p);break;
                    case Glyph.Local:DrawLocal(g,p);break;
                    case Glyph.Histogram:
                        g.DrawLine(p,4,20,4,13);g.DrawLine(p,9,20,9,9);
                        g.DrawLine(p,14,20,14,3);g.DrawLine(p,19,20,19,8);break;
                }
            }
            return bitmap;
        }catch{bitmap.Dispose();throw;}
    }
    static void DrawHistory(Graphics g,Pen p,bool redo)
    {
        if(redo){g.TranslateTransform(24,0);g.ScaleTransform(-1,1);}
        // Undo and Redo share exactly the same path; Redo mirrors it.
        g.DrawLines(p,new[]{new PointF(8,3.5f),new PointF(3,8.5f),new PointF(8,13.5f)});
        g.DrawLine(p,3,8.5f,13,8.5f);
        g.DrawBezier(p,13,8.5f,23,8.5f,23,20,13,20);
        g.DrawLine(p,13,20,10,20);
    }
    static void DrawEyedropper(Graphics g,Pen p)
    {
        g.DrawPolygon(p,new[]{new Point(3,21),new Point(4,16),new Point(13,7),new Point(17,11),new Point(8,20)});
        using(SolidBrush ink=new SolidBrush(p.Color)){
            g.FillPolygon(ink,new[]{new Point(11,6),new Point(16,1),new Point(20,1),new Point(23,4),new Point(23,7),new Point(18,12)});
        }
        g.DrawLine(p,11,5,19,13);
    }
    static void DrawRgb(Graphics g,Pen p,bool enabled)
    {
        if(!enabled){g.DrawEllipse(p,6,2,12,12);g.DrawEllipse(p,2,10,12,12);g.DrawEllipse(p,10,10,12,12);return;}
        using(SolidBrush red=new SolidBrush(Color.FromArgb(180,239,41,64)))
        using(SolidBrush green=new SolidBrush(Color.FromArgb(180,20,190,87)))
        using(SolidBrush blue=new SolidBrush(Color.FromArgb(180,54,88,232))){
            g.FillEllipse(red,6,2,12,12);g.FillEllipse(green,2,10,12,12);g.FillEllipse(blue,10,10,12,12);
        }
    }
    static void DrawSpot(Graphics g,Pen p)
    {
        g.TranslateTransform(12,12);g.RotateTransform(-45);
        using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
            path.AddArc(-11,-4,8,8,90,180);path.AddArc(3,-4,8,8,270,180);path.CloseFigure();g.DrawPath(p,path);
        }
        g.DrawLine(p,-4,-4,-4,4);g.DrawLine(p,4,-4,4,4);
        using(var dot=new SolidBrush(p.Color)){
            foreach(int x in new[]{-8,-6,6,8}){g.FillEllipse(dot,x-.6f,-2,.9f,.9f);g.FillEllipse(dot,x-.6f,1,.9f,.9f);}
        }
    }
    static void DrawLocal(Graphics g,Pen p)
    {
        g.DrawEllipse(p,6,6,12,12);p.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;g.DrawEllipse(p,2,2,20,20);
        using(var brush=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(7,7,10,10),Color.FromArgb(50,p.Color),p.Color,45f))g.FillEllipse(brush,7,7,10,10);
    }
}

sealed class SakiPhotoEditorForm : SakiWindow
{
    readonly List<string> paths;
    readonly Bitmap[] originals = new Bitmap[9];
    readonly Bitmap[] alignedOriginals = new Bitmap[9];
    readonly Dictionary<string,SakiGeometry> geometry=new Dictionary<string,SakiGeometry>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,SakiRetouchRecipe> retouch=new Dictionary<string,SakiRetouchRecipe>(StringComparer.OrdinalIgnoreCase);
    readonly List<SakiHistoryState> history=new List<SakiHistoryState>();
    int historyIndex=-1;bool historyPaused;
    readonly Button undoButton=new Button{Text="Undo",Width=55,Height=30,Enabled=false};
    readonly Button redoButton=new Button{Text="Redo",Width=55,Height=30,Enabled=false};
    readonly Button wbButton=new Button{Text="WB",Width=52,Height=30,Enabled=false};
    readonly Button caButton=new Button{Text="CA",Width=52,Height=30,Enabled=false};
    readonly Button spotButton=new Button{Text="Spot",Width=56,Height=30,Enabled=false};
    readonly Button localButton=new Button{Text="Local",Width=60,Height=30,Enabled=false};
    readonly CheckBox histogramButton=new CheckBox{Text="Histogram",Appearance=Appearance.Button,TextAlign=ContentAlignment.MiddleCenter,Width=82,Height=30};
    readonly SakiRgbHistogram histogram=new SakiRgbHistogram{Dock=DockStyle.Fill,Visible=false};
    readonly SakiRawFrame[] rawOriginals=new SakiRawFrame[9];
    readonly bool[] originalStandard=new bool[9];
    readonly ComboBox rawMode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=124,Margin=new Padding(6,5,2,0)};
    readonly Button cameraPreview=new Button{Text="Camera Preview",Width=112,Height=28,Margin=new Padding(2,3,2,3),Enabled=false};
    readonly SakiRawPreviewCache rawCache=new SakiRawPreviewCache(48L*1024*1024);
    bool pageLoading;
    int pageRevision;
    System.ComponentModel.BackgroundWorker pageWorker;
    sealed class PageTile
    {
        internal string Path, Key;
        internal Bitmap Image;
        internal SakiRawFrame Raw;
        internal Exception Error;
        internal bool Cached;
    }
    readonly SakiComparePictureBox[] views = new SakiComparePictureBox[9];
    readonly Label[] captions = new Label[9];
    readonly ToolTip tips = new ToolTip();
    Image cinemaLogo;
    SakiPhotoPreset selectedPreset;
    SakiCube selectedLut;
    readonly List<SakiCube> importedLuts=new List<SakiCube>();
    readonly Label presetName=new Label {Text="None / Original",AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
    readonly SakiPreviewCache thumbCache=new SakiPreviewCache(45,48L*1024*1024);
    readonly SakiPreviewCache largeCache=new SakiPreviewCache(5,72L*1024*1024);
    readonly int[] hueValues=new int[7],hueSatValues=new int[7],hueLightValues=new int[7];
    int hueRangeIndex;
    readonly SakiPhotoSlider hueShift=new SakiPhotoSlider("Hue (degrees)",-180,180,0,1);
    readonly SakiPhotoSlider hueSat=new SakiPhotoSlider("Range sat.",-100,100,0,1);
    readonly SakiPhotoSlider hueLight=new SakiPhotoSlider("Lightness",-100,100,0,1);
    readonly SakiPhotoSlider hueOverlap=new SakiPhotoSlider("Overlap (%)",0,100,0,1);
    readonly ComboBox hueRange=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
    readonly SakiPhotoSlider strength = new SakiPhotoSlider("Strength (%)",0,100,100,1);
    readonly SakiPhotoCurve curve = new SakiPhotoCurve { Dock=DockStyle.Fill };
    readonly SakiPhotoSlider black = new SakiPhotoSlider("Black point",0,254,0,1);
    readonly SakiPhotoSlider white = new SakiPhotoSlider("White point",1,255,255,1);
    readonly SakiPhotoSlider gamma = new SakiPhotoSlider("Gamma",2,30,10,10);
    readonly SakiPhotoSlider brightness = new SakiPhotoSlider("Brightness",-100,100,0,1);
    readonly SakiPhotoSlider contrast = new SakiPhotoSlider("Contrast",-100,100,0,1);
    readonly SakiPhotoSlider saturation = new SakiPhotoSlider("Saturation",-100,100,0,1);
    readonly SakiPhotoSlider exposure = new SakiPhotoSlider("Exposure (EV)",-40,40,0,10);
    readonly SakiPhotoSlider smartPhotometry=new SakiPhotoSlider("Smart Photometry",0,100,0,1);
    readonly SakiPhotoSlider temperature=new SakiPhotoSlider("Temperature",-100,100,0,1);
    readonly SakiPhotoSlider highlights=new SakiPhotoSlider("Highlights",-100,100,0,1);
    readonly SakiPhotoSlider shadows=new SakiPhotoSlider("Shadows",-100,100,0,1);
    readonly SakiPhotoSlider vibrance=new SakiPhotoSlider("Vibrance",-100,100,0,1);
    readonly SakiPhotoSlider hdr=new SakiPhotoSlider("HDR Effect",0,100,0,1);
    readonly SakiPhotoSlider sharpness=new SakiPhotoSlider("Sharpness",0,100,0,1);
    readonly SakiPhotoSlider clarity=new SakiPhotoSlider("Clarity",-100,100,0,1);
    readonly SakiPhotoSlider dehaze=new SakiPhotoSlider("Dehaze",0,100,0,1);
    readonly SakiPhotoSlider natureDetails=new SakiPhotoSlider("Nature Details",0,100,0,1);
    readonly SakiPhotoSlider noiseReduction=new SakiPhotoSlider("Noise reduction",0,100,0,1);
    readonly CheckBox before = new CheckBox { Text="Show originals", AutoSize=true, Margin=new Padding(12,8,5,0) };
    readonly CheckBox compare = new CheckBox { Text="Split (B)", Appearance=Appearance.Button, TextAlign=ContentAlignment.MiddleCenter, Width=76,Height=30,Margin=new Padding(4,3,4,3) };
    readonly CheckBox gpu = new CheckBox { Text="GPU (Auto)",Checked=true,AutoSize=true,Margin=new Padding(6,8,0,0) };
    readonly Label pageLabel = new Label { AutoSize=true, Margin=new Padding(12,9,12,0) };
    readonly Button previous = new Button { Text="<",Width=36,Height=30 };
    readonly Button next = new Button { Text=">",Width=36,Height=30 };
    readonly SakiMetadataPanel metadata = new SakiMetadataPanel(true) { Dock=DockStyle.Fill, Visible=false };
    readonly Button metadataButton = new Button { Text="Info (I)", Width=85, Height=30 };
    readonly Button cropButton = new Button { Text="Crop (C)", Width=84, Height=30, Enabled=false };
    readonly Button straightenButton = new Button { Text="Straighten (H)", Width=112, Height=30, Enabled=false };
    readonly CheckBox saveOnExport=new CheckBox{Text="Save XMP on export",AutoSize=true,Margin=new Padding(8,7,0,0)};
    readonly Button saveXmp=new Button{Text="Save XMP",Width=85,Height=26};
    readonly Button loadXmp=new Button{Text="Load XMP",Width=85,Height=26,Enabled=false};
    bool lutLibraryLoaded,initialXmpChecked;
    readonly CheckBox preserveMetadata=new CheckBox {Text="Keep metadata (incl. GPS)",Checked=true,Dock=DockStyle.Fill};
    TableLayoutPanel previewLayout;
    readonly Label selectionLabel = new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, AutoEllipsis=true };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval=90 };
    int page, activeTile; bool updating, closed;
    int previewRevision;
    int photogramGrain, photogramVignette, photogramBloom;
    int filmIso=400,grainSize=35,grainRoughness=50;
    TableLayoutPanel body;
    Panel previewGrid,controlHost;
    readonly Panel[] previewTiles=new Panel[9];
    SakiPhotoControlStack primaryControls,secondaryControls;
    bool arrangingControls;
    SakiPhotoLargePreview largePreview;
    readonly Dictionary<string,SakiColorRecipe> colorizations=new Dictionary<string,SakiColorRecipe>(StringComparer.OrdinalIgnoreCase);
    readonly Button colorize=new Button {Text="Smart Colorization",Enabled=false,Dock=DockStyle.Fill,Margin=new Padding(4,8,4,4)};
    internal SakiPhotoSettings Settings { get; private set; }

    internal SakiPhotoEditorForm(List<string> files)
    {
        paths = new List<string>(files);
        Text="SAKI | Absolute CINEMA! - "+paths.Count+" images"+(paths.Exists(SakiRaw.IsRaw)?" | RAW Float32 (CPU)":"");
        StartPosition=FormStartPosition.CenterScreen; BackColor=Color.White;
        Font=new Font("Segoe UI",9f); AutoScaleMode=AutoScaleMode.Font;
        Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(1200,Math.Max(680,work.Width-70)),Math.Min(960,Math.Max(480,work.Height-70)));
        MinimumSize=new Size(990,660);
        BuildLayout(); WireEvents(); CommitHistory();
        Shown += delegate { ArrangeControls(); LoadPage(); };
    }
    static Label Heading(string text)
    { return new Label { Text=text, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, Font=new Font("Segoe UI",10f,FontStyle.Bold), ForeColor=Color.FromArgb(80,30,49) }; }
    static void AddRow(SakiPhotoControlStack stack,Control control,int height)
    {stack.AddRow(control,height);}
    void BuildLayout()
    {
        TableLayoutPanel root=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, Padding=new Padding(12), BackColor=Color.White };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        body=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,340)); body.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        body.Controls.Add(BuildPreview(),0,0); body.Controls.Add(BuildControls(),1,0);
        root.Controls.Add(body,0,0);
        TableLayoutPanel footer=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=5,RowCount=1 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,168)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
        tips.SetToolTip(preserveMetadata,"Copy supported descriptive and capture metadata, including GPS, to new exports using ExifTool. Uncheck to skip copying. Originals are kept.");
        Button cancel=new Button { Text="Cancel",Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel,Margin=new Padding(4,8,4,4) };
        Button reset=new Button { Text="Reset all adjustments",Dock=DockStyle.Fill,Margin=new Padding(4,8,4,4),DialogResult=DialogResult.None };
        reset.Click += delegate { ResetAll(); };
        colorize.Click += delegate { OpenColorizer(); };
        tips.SetToolTip(colorize,"Colorize the selected photograph. Other photographs keep their own settings.");
        Button apply=new Button { Text="OK - Apply to all ("+paths.Count+")",Dock=DockStyle.Fill,BackColor=Color.FromArgb(192,30,83),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(4,8,4,4) };
        apply.FlatAppearance.BorderSize=0;
        apply.Click += delegate { if(saveOnExport.Checked&&!SaveAdjustments(false))return; Settings=Snapshot(); Settings.PreserveMetadata=preserveMetadata.Checked; DialogResult=DialogResult.OK; Close(); };
        footer.Controls.Add(preserveMetadata,0,0); footer.Controls.Add(cancel,1,0); footer.Controls.Add(colorize,2,0); footer.Controls.Add(reset,3,0); footer.Controls.Add(apply,4,0); root.Controls.Add(footer,0,1);
        Controls.Add(root); CancelButton=cancel;
        body.SizeChanged += delegate { ArrangeControls(); };
    }
    Control BuildPreview()
    {
        TableLayoutPanel panel=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Margin=new Padding(0,0,12,0) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute,38)); panel.RowStyles.Add(new RowStyle(SizeType.Percent,100)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        previewLayout=panel;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,0));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,0));
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Heading("Batch preview"),0,0);
        var xmpBar=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Dock=DockStyle.Fill,Margin=Padding.Empty};
        saveXmp.Margin=loadXmp.Margin=new Padding(2,1,2,1);
        xmpBar.Controls.AddRange(new Control[]{saveXmp,loadXmp,saveOnExport});header.Controls.Add(xmpBar,1,0);panel.Controls.Add(header,0,0);
        tips.SetToolTip(saveXmp,"Save adjustments for all photos in this batch to individual .saki.xmp files (Ctrl+S).");
        tips.SetToolTip(loadXmp,"Restore the selected photo's XMP. Global adjustments apply to the whole batch (Ctrl+O).");
        tips.SetToolTip(saveOnExport,"Also save editable XMP recipes before export. Original photographs are not changed.");
        saveXmp.Click+=delegate{SaveAdjustments(true);};loadXmp.Click+=delegate{LoadAdjustments(false);};
        FlowLayoutPanel nav=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false,Margin=Padding.Empty };
        ConfigureToolbarIcons();
        nav.Controls.AddRange(new Control[]{previous,pageLabel,next,before,undoButton,redoButton,compare,metadataButton,cropButton,straightenButton,wbButton,caButton,spotButton,localButton,histogramButton});
        ConfigureRawControls(nav);panel.Controls.Add(nav,0,1);
        nav.SizeChanged += delegate {
            if(nav.ClientSize.Width<1)return;
            int rows=1,used=0;
            foreach(Control item in nav.Controls){int w=item.Width+item.Margin.Horizontal;if(used>0&&used+w>nav.ClientSize.Width){rows++;used=0;}used+=w;}
            float height=38*rows;if(panel.RowStyles[1].Height!=height)panel.RowStyles[1].Height=height;
        };
        undoButton.Click+=delegate{MoveHistory(-1);};redoButton.Click+=delegate{MoveHistory(1);};
        wbButton.Click+=delegate{OpenRetouch(SakiRetouchMode.WhiteBalance);};
        caButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Aberration);};
        spotButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Spot);};
        localButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Local);};
        histogramButton.CheckedChanged+=delegate{previewLayout.RowStyles[5].Height=histogramButton.Checked?115:0;histogram.Visible=histogramButton.Checked;RefreshHistogram();};
        tips.SetToolTip(wbButton,"White balance eyedropper (selected photo)");tips.SetToolTip(caButton,"Lateral chromatic aberration correction (selected photo)");
        tips.SetToolTip(spotButton,"Spot removal - feathered cloning (selected photo)");tips.SetToolTip(localButton,"Radial and graduated local adjustments (selected photo)");
        tips.SetToolTip(undoButton,"Undo last editing step (Ctrl+Z)");tips.SetToolTip(redoButton,"Redo editing step (Ctrl+Y)");
        cropButton.Click += delegate { OpenGeometry(false); };
        straightenButton.Click += delegate { OpenGeometry(true); };
        tips.SetToolTip(cropButton,"Crop the selected photograph (C).");
        tips.SetToolTip(straightenButton,"Correct the selected photograph's horizon (H).");
        tips.SetToolTip(compare,"Compare the original and edited preview. Drag the vertical line. B toggles comparison.");
        previewGrid=new Panel {Dock=DockStyle.Fill,BackColor=Color.White,Margin=Padding.Empty,AutoScroll=false};
        for(int i=0;i<9;i++) {
            int index=i;
            Panel tile=new Panel {BackColor=Color.White,Visible=false};previewTiles[i]=tile;
            views[i]=new SakiComparePictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White,Margin=Padding.Empty,Cursor=Cursors.Hand};
            captions[i]=new Label {Dock=DockStyle.Bottom,Height=20,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty,ForeColor=Color.DimGray};
            views[i].Click += delegate {SelectTile(index);};
            views[i].DoubleClick += delegate {if(SelectTile(index))OpenLargePreview();};
            captions[i].Click += delegate {SelectTile(index);};
            tile.Controls.Add(views[i]);tile.Controls.Add(captions[i]);previewGrid.Controls.Add(tile);
        }
        previewGrid.SizeChanged += delegate {LayoutPreviewTiles();};
        panel.Controls.Add(previewGrid,0,2);panel.Controls.Add(selectionLabel,0,3);panel.Controls.Add(metadata,0,4);panel.Controls.Add(histogram,0,5);
        metadataButton.Click += delegate { ToggleMetadata(); };
        return panel;
    }
    void ConfigureRawControls(FlowLayoutPanel nav)
    {
        if(!paths.Exists(SakiRaw.IsRaw))return;
        rawMode.Items.AddRange(new object[]{"Standard RAW","Neutral RAW"});rawMode.SelectedIndex=0;
        nav.Controls.Add(rawMode);nav.Controls.Add(cameraPreview);
        tips.SetToolTip(rawMode,"RAW base development for this batch. Neutral preserves the previous SAKI rendering.");
        tips.SetToolTip(cameraPreview,"Show the camera's embedded JPEG for reference only. Never used for editing or export.");
        rawMode.SelectedIndexChanged+=delegate{if(!updating&&!closed){InvalidateLargePreview();timer.Stop();CommitHistory();RenderPreviews();}};
        cameraPreview.Click+=delegate{ShowCameraPreview();};
    }
    void ShowCameraPreview()
    {
        if(pageLoading||activeTile<0||rawOriginals[activeTile]==null)return;
        string path=paths[page*9+activeTile];
        try{using(Bitmap image=SakiRaw.CameraJpeg(path))
            using(var form=new SakiWindow{Text="Camera Preview (embedded JPEG) | "+Path.GetFileName(path),StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(900,620),BackColor=Color.Black}){
                var picture=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=image};
                form.Controls.Add(picture);form.ShowDialog(this);picture.Image=null;
            }
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"SAKI | Camera Preview",MessageBoxButtons.OK,MessageBoxIcon.Information);}
    }
    void ConfigureToolbarIcons()
    {
        SakiToolbarIcons.Bind(undoButton,SakiToolbarIcons.Glyph.Undo,"Undo (Ctrl+Z)",null);
        SakiToolbarIcons.Bind(redoButton,SakiToolbarIcons.Glyph.Redo,"Redo (Ctrl+Y)",null);
        SakiToolbarIcons.Bind(compare,SakiToolbarIcons.Glyph.Split,"Split view (B)",delegate{return compare.Checked;});
        Action updateInfo=SakiToolbarIcons.Bind(metadataButton,SakiToolbarIcons.Glyph.Info,"Metadata (I)",delegate{return metadata.Visible;});
        metadata.VisibleChanged+=delegate{updateInfo();};
        SakiToolbarIcons.Bind(cropButton,SakiToolbarIcons.Glyph.Crop,"Crop (C)",null);
        SakiToolbarIcons.Bind(straightenButton,SakiToolbarIcons.Glyph.Straighten,"Straighten (H)",null);
        SakiToolbarIcons.Bind(wbButton,SakiToolbarIcons.Glyph.WhiteBalance,"White balance eyedropper",null);
        SakiToolbarIcons.Bind(caButton,SakiToolbarIcons.Glyph.Aberration,"Chromatic aberration",null);
        SakiToolbarIcons.Bind(spotButton,SakiToolbarIcons.Glyph.Spot,"Spot removal",null);
        SakiToolbarIcons.Bind(localButton,SakiToolbarIcons.Glyph.Local,"Local adjustments",null);
        SakiToolbarIcons.Bind(histogramButton,SakiToolbarIcons.Glyph.Histogram,"RGB histogram",delegate{return histogramButton.Checked;});
        // Approved order: Show originals first, then the icon strip starting with Undo / Redo.
        undoButton.Margin=new Padding(0,3,5,3);redoButton.Margin=new Padding(0,3,7,3);
        before.Margin=new Padding(4,8,10,0);
        tips.SetToolTip(metadataButton,"Image metadata (I)");tips.SetToolTip(histogramButton,"RGB histogram");
    }
    void ToggleMetadata()
    {
        bool show=!metadata.Visible;
        previewLayout.RowStyles[4].Height=show?Math.Min(220,Math.Max(100,previewLayout.Height/3)):0;
        metadata.Visible=show;
        if(show) RefreshMetadata();
    }
    void RefreshMetadata()
    {
        int selected=page*9+activeTile;
        if(metadata.Visible) metadata.SetPath(activeTile>=0&&selected<paths.Count?paths[selected]:null);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==(Keys.Control|Keys.S)){SaveAdjustments(true);return true;}
        if(keyData==(Keys.Control|Keys.O)){LoadAdjustments(false);return true;}
        if(keyData==(Keys.Control|Keys.Z)){MoveHistory(-1);return true;}
        if(keyData==(Keys.Control|Keys.Y)||keyData==(Keys.Control|Keys.Shift|Keys.Z)){MoveHistory(1);return true;}
        if(keyData==Keys.I){ToggleMetadata();return true;}
        if(keyData==Keys.B){ToggleComparison();return true;}
        if(keyData==Keys.C){OpenGeometry(false);return true;}
        if(keyData==Keys.H){OpenGeometry(true);return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    int PagePhotoCount(){return Math.Max(0,Math.Min(9,paths.Count-page*9));}
    static int[] PreviewRows(int count)
    {
        switch(count){
            case 1:return new[]{1};case 2:return new[]{2};case 3:return new[]{3};
            case 4:return new[]{2,2};case 5:return new[]{3,2};case 6:return new[]{3,3};
            case 7:return new[]{3,2,2};case 8:return new[]{3,3,2};case 9:return new[]{3,3,3};
            default:return new int[0];
        }
    }
    void LayoutPreviewTiles()
    {
        if(previewGrid==null||previewTiles[8]==null||closed)return;
        int[] rows=PreviewRows(PagePhotoCount());int index=0;
        int width=previewGrid.ClientSize.Width,height=previewGrid.ClientSize.Height;
        previewGrid.SuspendLayout();
        try {
            for(int y=0;y<rows.Length;y++) {
                int top=y*height/rows.Length,bottom=(y+1)*height/rows.Length;
                for(int x=0;x<rows[y];x++) {
                    int left=x*width/rows[y],right=(x+1)*width/rows[y];
                    Panel tile=previewTiles[index++];
                    tile.SetBounds(left+1,top+1,Math.Max(1,right-left-2),Math.Max(1,bottom-top-2));tile.Visible=true;
                }
            }
            for(;index<9;index++)previewTiles[index].Visible=false;
        } finally {previewGrid.ResumeLayout(true);}
    }
    Control BuildControls()
    {
        controlHost=new Panel {Dock=DockStyle.Fill,BackColor=Color.White,Margin=Padding.Empty,AutoScroll=false};
        primaryControls=new SakiPhotoControlStack();secondaryControls=new SakiPhotoControlStack();
        BuildPrimaryControls(primaryControls);BuildSecondaryControls(secondaryControls);
        controlHost.Controls.Add(primaryControls);controlHost.Controls.Add(secondaryControls);
        controlHost.SizeChanged += delegate {ArrangeControls();};
        return controlHost;
    }
    void BuildPrimaryControls(SakiPhotoControlStack stack)
    {
        PictureBox logo=new PictureBox {Image=cinemaLogo=SakiCinemaLogo.Create(),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};
        AddRow(stack,logo,79); // Reserve one 23px row for Smart Photometry.
        AddRow(stack,Heading("Presets"),18);
        Button browse=new Button {Text="🎞 PhotoGRAM/Absolute CINEMA!",BackColor=Color.FromArgb(192,0,108),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        browse.FlatAppearance.BorderSize=0;browse.Click += delegate { BrowsePresets(); };AddRow(stack,browse,28);
        AddRow(stack,presetName,18);AddRow(stack,strength,23);
        TableLayoutPanel engineHeader=new TableLayoutPanel {ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        engineHeader.RowStyles.Add(new RowStyle(SizeType.Percent,100));engineHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));engineHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));
        gpu.Margin=Padding.Empty;gpu.Dock=DockStyle.Fill;
        engineHeader.Controls.Add(Heading("Controls"),0,0);engineHeader.Controls.Add(gpu,1,0);AddRow(stack,engineHeader,20);
        tips.SetToolTip(gpu,"Use OpenCL GPU when available; uncheck for CPU multicore only.");
        TableLayoutPanel curveHeader=new TableLayoutPanel {ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        curveHeader.RowStyles.Add(new RowStyle(SizeType.Percent,100));curveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));curveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));curveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,58));
        Label curveLabel=new Label {Text="Curves",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        ComboBox channel=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,Margin=Padding.Empty};
        channel.Items.AddRange(new object[]{"RGB (master)","Red","Green","Blue"});channel.SelectedIndex=0;
        channel.SelectedIndexChanged += delegate {curve.Channel=channel.SelectedIndex;};
        Button resetCurve=new Button {Text="Reset",Dock=DockStyle.Fill,Margin=new Padding(2,0,0,0)};resetCurve.Click += delegate {curve.ResetChannel();};
        curveHeader.Controls.Add(curveLabel,0,0);curveHeader.Controls.Add(channel,1,0);curveHeader.Controls.Add(resetCurve,2,0);AddRow(stack,curveHeader,25);
        curve.MinimumSize=new Size(180,76);AddRow(stack,curve,82);tips.SetToolTip(curve,"Click / drag points. Right-click to remove.");
        AddRow(stack,Heading("Levels"),18);AddRow(stack,black,23);AddRow(stack,white,23);AddRow(stack,gamma,23);
    }
    void BuildSecondaryControls(SakiPhotoControlStack stack)
    {
        AddRow(stack,brightness,23);AddRow(stack,contrast,23);AddRow(stack,saturation,23);AddRow(stack,exposure,23);
        AddRow(stack,smartPhotometry,23);tips.SetToolTip(smartPhotometry,"Adaptive local exposure correction. Protects deep blacks and bright regions; no detail synthesis.");
        AddRow(stack,Heading("Hue / Saturation"),18);
        hueRange.Items.AddRange(new object[]{"Master","Red","Yellow","Green","Cyan","Blue","Magenta"});hueRange.SelectedIndex=0;AddRow(stack,hueRange,25);
        AddRow(stack,hueShift,23);AddRow(stack,hueSat,23);AddRow(stack,hueLight,23);AddRow(stack,hueOverlap,23);
        AddRow(stack,Heading("Advanced adjustments"),18);
        foreach(SakiPhotoSlider slider in new[]{temperature,highlights,shadows,vibrance,hdr,sharpness,clarity,dehaze,natureDetails,noiseReduction}) AddRow(stack,slider,23);
        tips.SetToolTip(hdr,"Single-image HDR look: tonal compression and local detail. Not true HDR capture.");
        tips.SetToolTip(natureDetails,"Adaptive multiscale luminance detail: water, foliage, clouds and night skies. Does not synthesize missing detail.");
        tips.SetToolTip(sharpness,"Luminance sharpening; preserves alpha. Full-resolution output uses the native pixel grid.");
    }
    void ArrangeControls()
    {
        if(arrangingControls||body==null||controlHost==null||primaryControls==null||secondaryControls==null||closed)return;
        if(body.ClientSize.Width<=0||body.ClientSize.Height<=0)return;
        arrangingControls=true;
        try {
            float normalScale=Math.Max(1f,Font.Height/15f);
            float scale=normalScale;
            // Slightly tighten rows before switching to the wider two-column layout.
            // At normal DPI the 23px slider rows never shrink below 21px.
            float minimumScale=Math.Min(normalScale,Math.Max(.94f,(Font.Height+5)/23f));
            int gap=Math.Max(2,(int)Math.Round(4*normalScale));
            int first=primaryControls.RequiredHeight(scale),second=secondaryControls.RequiredHeight(scale);
            while(first+second+gap>body.ClientSize.Height && scale>minimumScale+.001f) {
                scale=Math.Max(minimumScale,scale-.02f);
                first=primaryControls.RequiredHeight(scale);second=secondaryControls.RequiredHeight(scale);
            }
            bool single=body.ClientSize.Height>=first+second+gap;
            if(!single){scale=normalScale;first=primaryControls.RequiredHeight(scale);second=secondaryControls.RequiredHeight(scale);}
            int desired=(int)Math.Round((single?350:580)*normalScale);
            int previewMinimum=(int)Math.Round(280*normalScale);
            int width=Math.Min(desired,Math.Max(1,body.ClientSize.Width-previewMinimum));
            if(Math.Abs(body.ColumnStyles[1].Width-width)>0.5f){body.ColumnStyles[1].Width=width;body.PerformLayout();}
            int available=controlHost.ClientSize.Width;
            if(single){
                primaryControls.SetBounds(0,0,available,first);
                secondaryControls.SetBounds(0,first+gap,available,second);
            } else {
                int left=Math.Max(1,(available-gap)/2);
                primaryControls.SetBounds(0,0,left,first);
                secondaryControls.SetBounds(left+gap,0,Math.Max(1,available-left-gap),second);
            }
            primaryControls.ArrangeRows(scale);secondaryControls.ArrangeRows(scale);
        } finally {arrangingControls=false;}
    }
    void WireEvents()
    {
        timer.Tick += delegate { timer.Stop(); CommitHistory(); RenderPreviews(); };
        gpu.CheckedChanged += delegate { QueueRender(); };
        hueRange.SelectedIndexChanged += delegate { SwitchHueRange(); };
        hueShift.ValueChanged += delegate { StoreHue(); }; hueSat.ValueChanged += delegate { StoreHue(); };hueLight.ValueChanged += delegate { StoreHue(); };
        hueOverlap.ValueChanged += delegate { QueueRender(); };
        strength.Enabled=false;
        foreach(SakiPhotoSlider s in new[]{strength,gamma,brightness,contrast,saturation,exposure,smartPhotometry,temperature,highlights,shadows,vibrance,hdr,sharpness,clarity,dehaze,natureDetails,noiseReduction}) s.ValueChanged += delegate { QueueRender(); };
        black.ValueChanged += delegate { if(!updating&&black.Value>=white.Value)white.Value=black.Value+1;QueueRender(); };
        white.ValueChanged += delegate { if(!updating&&white.Value<=black.Value)black.Value=white.Value-1;QueueRender(); };
        curve.CurveChanged += delegate { QueueRender(); };
        before.CheckedChanged += delegate {
            if(closed)return;
            if(before.Checked&&compare.Checked)compare.Checked=false;
            if(updating)return;
            CommitHistory();InvalidateLargePreview();timer.Stop();RenderPreviews();
        };
        compare.CheckedChanged += delegate {
            if(closed)return;
            if(compare.Checked&&before.Checked)before.Checked=false;
            UpdateComparison();
        };
        previous.Click += delegate { if(page>0){page--;LoadPage();} };
        next.Click += delegate { if((page+1)*9<paths.Count){page++;LoadPage();} };
    }
    void SwitchHueRange()
    {
        if(updating)return;updating=true;
        try {hueRangeIndex=hueRange.SelectedIndex;hueShift.Value=hueValues[hueRangeIndex];hueSat.Value=hueSatValues[hueRangeIndex];hueLight.Value=hueLightValues[hueRangeIndex];}
        finally {updating=false;}
    }
    void StoreHue()
    {
        if(updating)return;hueValues[hueRangeIndex]=hueShift.Value;hueSatValues[hueRangeIndex]=hueSat.Value;hueLightValues[hueRangeIndex]=hueLight.Value;QueueRender();
    }
    SakiPhotoSettings Snapshot(bool buildCurves=true)
    {
        return new SakiPhotoSettings { Retouch=new Dictionary<string,SakiRetouchRecipe>(retouch,StringComparer.OrdinalIgnoreCase),Geometry=new Dictionary<string,SakiGeometry>(geometry,StringComparer.OrdinalIgnoreCase),Colorizations=new Dictionary<string,SakiColorRecipe>(colorizations,StringComparer.OrdinalIgnoreCase),Preset=selectedPreset,Lut=selectedLut,UseGpu=gpu.Checked,StandardRaw=rawMode.SelectedIndex!=1,Strength=strength.Value/100.0,Black=black.Value,White=white.Value,Gamma=gamma.Value/10.0,
            Brightness=brightness.Value,Contrast=contrast.Value,Saturation=saturation.Value,Exposure=exposure.Value/10.0,SmartPhotometry=smartPhotometry.Value,Curves=buildCurves?curve.Snapshot():null,FloatCurves=buildCurves&&paths.Exists(SakiRaw.IsRaw)?curve.SnapshotFloat():null,
            Temperature=temperature.Value,Highlights=highlights.Value,Shadows=shadows.Value,Vibrance=vibrance.Value,Hdr=hdr.Value,Sharpness=sharpness.Value,Clarity=clarity.Value,Dehaze=dehaze.Value,NatureDetails=natureDetails.Value,NoiseReduction=noiseReduction.Value,
            Grain=photogramGrain,Vignette=photogramVignette,Bloom=photogramBloom,FilmIso=filmIso,GrainSize=grainSize,GrainRoughness=grainRoughness,Hue=(int[])hueValues.Clone(),HueSat=(int[])hueSatValues.Clone(),HueLight=(int[])hueLightValues.Clone(),HueOverlap=hueOverlap.Value };
    }
    void SetPreset(SakiPhotoPreset p,SakiCube lut)
    {
        selectedPreset=p;selectedLut=lut;strength.Enabled=p!=null||lut!=null;
        presetName.Text=p!=null?p.Name:lut!=null?lut.Name:"None / Original";
    }
    void ResetAll()
    {
        CommitHistory();updating=true;
        try { SetPreset(null,null);strength.Value=100;black.Value=0;white.Value=255;gamma.Value=10;brightness.Value=contrast.Value=saturation.Value=exposure.Value=smartPhotometry.Value=0;curve.ResetAll();
            temperature.Value=highlights.Value=shadows.Value=vibrance.Value=hdr.Value=sharpness.Value=clarity.Value=dehaze.Value=natureDetails.Value=noiseReduction.Value=0;
            photogramGrain=photogramVignette=photogramBloom=0;filmIso=400;grainSize=35;grainRoughness=50;
            Array.Clear(hueValues,0,7);Array.Clear(hueSatValues,0,7);Array.Clear(hueLightValues,0,7);hueRange.SelectedIndex=0;hueRangeIndex=0;hueShift.Value=hueSat.Value=hueLight.Value=hueOverlap.Value=0; }
        finally { updating=false; }
        colorizations.Clear();geometry.Clear();retouch.Clear();CommitHistory();UpdateSelection();QueueRender();
    }
    void InvalidateLargePreview() { previewRevision++;largeCache.Clear(); }
    void QueueRender() { if(updating||closed)return;InvalidateLargePreview();timer.Stop();timer.Start(); }
    string ImageKey(string path){return path+"|"+File.GetLastWriteTimeUtc(path).Ticks;}
    void ToggleComparison() { if(!closed)compare.Checked=!compare.Checked; }
    void UpdateComparison()
    {
        for(int i=0;i<9;i++) {
            bool show=compare.Checked&&!before.Checked&&i==activeTile;
            views[i].SetComparison(show?(alignedOriginals[i]??originals[i]):null,show);
        }
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.SetComparison(compare.Checked&&!before.Checked);
    }
    void ClearTile(int i)
    {
        views[i].SetComparison(null,false);
        Image old=views[i].Image; views[i].Image=null; if(old!=null)old.Dispose();
        if(originals[i]!=null){originals[i].Dispose();originals[i]=null;}
        if(alignedOriginals[i]!=null){alignedOriginals[i].Dispose();alignedOriginals[i]=null;}rawOriginals[i]=null;originalStandard[i]=false;
    }
    void LoadPage(int preferredTile=-1)
    {
        if(closed)return;
        CommitHistory();int revision=++pageRevision;
        timer.Stop();UseWaitCursor=true;activeTile=-1;pageLoading=true;
        InvalidateLargePreview();
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.SuspendForPage(page*9+Math.Max(0,preferredTile));
        int count=PagePhotoCount(),maxSide=count==1?1280:count<=4?800:420;
        var tiles=new List<PageTile>();
        LayoutPreviewTiles();previous.Enabled=false;next.Enabled=false;
        for(int i=0;i<9;i++){
            ClearTile(i);captions[i].Text="";tips.SetToolTip(views[i],"");tips.SetToolTip(captions[i],"");
            if(i>=count)continue;
            string path=paths[page*9+i];
            var tile=new PageTile {Path=path,Key=ImageKey(path)+"|"+maxSide};
            if(SakiRaw.IsRaw(path)){tile.Raw=rawCache.Get(tile.Key);tile.Cached=tile.Raw!=null;}
            else {tile.Image=thumbCache.TryGet(tile.Key);tile.Cached=tile.Image!=null;}
            tiles.Add(tile);captions[i].Text=Path.GetFileName(path);
        }
        selectionLabel.Text="Loading previews...";saveXmp.Enabled=loadXmp.Enabled=false;cameraPreview.Enabled=false;
        colorize.Enabled=false;cropButton.Enabled=false;straightenButton.Enabled=false;wbButton.Enabled=caButton.Enabled=spotButton.Enabled=localButton.Enabled=false;metadata.SetPath(null);RefreshHistogram();
        var worker=new System.ComponentModel.BackgroundWorker {WorkerSupportsCancellation=true};
        pageWorker=worker;
        worker.DoWork+=delegate {
            foreach(PageTile tile in tiles){
                if(worker.CancellationPending)break;
                try {
                    if(SakiRaw.IsRaw(tile.Path)){
                        if(tile.Raw==null)tile.Raw=SakiRaw.Decode(tile.Path,maxSide);
                        tile.Image=tile.Raw.Bitmap8();
                    } else if(tile.Image==null)tile.Image=Program.SakiPhotoThumbnail(tile.Path,maxSide);
                } catch(Exception ex){tile.Error=ex;}
            }
        };
        worker.RunWorkerCompleted+=delegate {
            if(pageWorker==worker)pageWorker=null;
            worker.Dispose();
            if(closed||revision!=pageRevision){foreach(PageTile tile in tiles)if(tile.Image!=null)tile.Image.Dispose();return;}
            pageLoading=false;UseWaitCursor=false;
            int i=0;
            foreach(PageTile tile in tiles){
                if(tile.Error!=null){captions[i].Text="[!] "+Path.GetFileName(tile.Path);tips.SetToolTip(views[i],tile.Error.Message);tips.SetToolTip(captions[i],tile.Error.Message);if(tile.Image!=null)tile.Image.Dispose();}
                else if(tile.Image!=null){
                    originals[i]=tile.Image;rawOriginals[i]=tile.Raw;
                    if(!tile.Cached){if(tile.Raw!=null)rawCache.Store(tile.Key,tile.Raw);else thumbCache.Store(tile.Key,new Bitmap(tile.Image));}
                    tips.SetToolTip(views[i],tile.Path);tips.SetToolTip(captions[i],tile.Path);
                    if(activeTile<0)activeTile=i;
                }
                i++;
            }
            if(preferredTile>=0&&preferredTile<count&&originals[preferredTile]!=null)activeTile=preferredTile;
            int last=Math.Min(paths.Count,(page+1)*9);
            pageLabel.Text=(page*9+1)+"-"+last+" / "+paths.Count;previous.Enabled=page>0;next.Enabled=last<paths.Count;
            UpdateSelection();
            if(!initialXmpChecked){initialXmpChecked=true;if(paths.Count==1&&activeTile>=0&&File.Exists(SakiEditXmp.Sidecar(paths[0])))LoadAdjustments(true);}
            RenderPreviews();
        };
        worker.RunWorkerAsync();
    }
    bool SelectTile(int index)
    {
        if(originals[index]==null)return false;
        activeTile=index;UpdateSelection();RefreshLargePreview();return true;
    }
    void UpdateSelection()
    {
        for(int i=0;i<9;i++) {captions[i].BackColor=i==activeTile?Color.FromArgb(244,222,231):Color.White;captions[i].ForeColor=i==activeTile?Color.FromArgb(112,26,58):Color.DimGray;}
        colorize.Enabled=activeTile>=0&&originals[activeTile]!=null;
        cameraPreview.Enabled=activeTile>=0&&rawOriginals[activeTile]!=null&&!pageLoading;
        cropButton.Enabled=straightenButton.Enabled=wbButton.Enabled=caButton.Enabled=spotButton.Enabled=localButton.Enabled=colorize.Enabled;
        if(activeTile>=0&&rawOriginals[activeTile]!=null){gpu.Text="RAW: CPU";tips.SetToolTip(gpu,"RAW uses Float32 CPU multicore; OpenCL is available for conventional images.");}
        else {gpu.Text=gpu.Checked?"GPU (Auto)":"CPU only";tips.SetToolTip(gpu,"Use OpenCL GPU when available; uncheck for CPU multicore only.");}
        saveXmp.Enabled=!pageLoading;
        loadXmp.Enabled=colorize.Enabled&&File.Exists(SakiEditXmp.Sidecar(paths[page*9+activeTile]));
        colorize.Text=colorize.Enabled&&colorizations.ContainsKey(paths[page*9+activeTile])?"Edit Colorization":"Smart Colorization";
        RefreshMetadata();UpdateComparison();RefreshHistogram();
        selectionLabel.Text=activeTile<0?"No preview available on this page.":originals[activeTile]==null?"Selected photo could not be decoded.":"Preset sample: "+Path.GetFileName(paths[page*9+activeTile])+"  |  Click to select; double-click photo to enlarge.";
    }
    void UpdateRawOriginals()
    {
        bool standard=rawMode.SelectedIndex!=1;
        for(int i=0;i<9;i++){
            if(rawOriginals[i]==null||originalStandard[i]==standard)continue;
            Bitmap replacement=rawOriginals[i].BaseBitmap(standard);
            views[i].SetComparison(null,false);
            Bitmap old=originals[i];originals[i]=replacement;originalStandard[i]=standard;
            if(old!=null)old.Dispose();
            if(alignedOriginals[i]!=null){alignedOriginals[i].Dispose();alignedOriginals[i]=null;}
        }
    }
    void RenderPreviews()
    {
        if(closed||pageLoading)return;
        try{UpdateRawOriginals();}catch(Exception ex){selectionLabel.Text="RAW base preview: "+ex.Message;return;}
        SakiPhotoSettings settings=before.Checked?null:Snapshot();
        SakiPhotoEngine engine=settings==null?null:new SakiPhotoEngine(settings);
        SakiRawEngine rawEngine=settings!=null&&paths.Exists(SakiRaw.IsRaw)?new SakiRawEngine(settings):null;
        for(int i=0;i<9;i++) {
            if(originals[i]==null)continue;
            try {
                Bitmap result;
                if(rawEngine!=null&&rawOriginals[i]!=null){SakiRawFrame frame=rawOriginals[i].Copy();rawEngine.Render(frame,paths[page*9+i]);result=frame.Bitmap8();}
                else result=engine==null?new Bitmap(originals[i]):engine.Render(originals[i],paths[page*9+i]);
                SakiGeometry edit=settings==null?null:settings.GeometryFor(paths[page*9+i]);
                result=SakiGeometry.ApplyOwned(result,edit);
                Bitmap aligned=null;
                try { if(edit!=null)aligned=SakiGeometry.ApplyBitmap(originals[i],edit); }
                catch {result.Dispose();throw;}
                views[i].SetComparison(null,false);
                Image old=views[i].Image;views[i].Image=result;if(old!=null)old.Dispose();
                if(alignedOriginals[i]!=null)alignedOriginals[i].Dispose();alignedOriginals[i]=aligned;
            }
            catch(Exception ex) { tips.SetToolTip(views[i],ex.Message);selectionLabel.Text="Preview error: "+ex.Message; }
        }
        if(engine!=null&&engine.Backend!=null){
            gpu.Text=gpu.Checked?(engine.Backend=="GPU"?"GPU active":"GPU (Auto)"):"CPU only";
            tips.SetToolTip(gpu,engine.BackendDetail+". Small previews may use CPU; uncheck to disable GPU.");
        } else {gpu.Text=gpu.Checked?"GPU (Auto)":"CPU only";}
        if(activeTile>=0&&rawOriginals[activeTile]!=null){gpu.Text="RAW: CPU";tips.SetToolTip(gpu,"RAW uses Float32 CPU multicore; OpenCL remains available for conventional images.");}
        UpdateComparison();RefreshHistogram();RefreshLargePreview();
    }
    void RefreshHistogram()
    {
        if(!histogramButton.Checked||closed)return;
        try{histogram.SetImage(activeTile>=0?views[activeTile].Image as Bitmap:null);}
        catch(Exception ex){selectionLabel.Text="Histogram error: "+ex.Message;}
    }
    void OpenRetouch(SakiRetouchMode mode)
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=Path.GetFullPath(paths[page*9+activeTile]);SakiRetouchRecipe old;retouch.TryGetValue(path,out old);
        try{
            using(var dialog=new SakiRetouchDialog(originals[activeTile],rawOriginals[activeTile],old,mode,Snapshot(),paths[page*9+activeTile])){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(dialog.Recipe.Empty)retouch.Remove(path);else if(old==null||!old.Equivalent(dialog.Recipe))retouch[path]=dialog.Recipe.Copy();
            }
            before.Checked=false;CommitHistory();QueueRender();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void CommitHistory()
    {
        if(historyPaused||updating||closed)return;
        var state=new SakiHistoryState(Snapshot(false),curve.CapturePoints());
        if(historyIndex>=0&&state.Same(history[historyIndex]))return;
        if(historyIndex+1<history.Count)history.RemoveRange(historyIndex+1,history.Count-historyIndex-1);
        history.Add(state);if(history.Count>40)history.RemoveAt(0);historyIndex=history.Count-1;UpdateHistoryButtons();
    }
    void UpdateHistoryButtons(){undoButton.Enabled=historyIndex>0;redoButton.Enabled=historyIndex>=0&&historyIndex+1<history.Count;}
    void MoveHistory(int direction)
    {
        if(closed||historyPaused||pageLoading)return;
        CommitHistory();int target=historyIndex+direction;if(target<0||target>=history.Count)return;
        historyIndex=target;RestoreHistory(history[target]);UpdateHistoryButtons();QueueRender();
    }
    void RestoreHistory(SakiHistoryState state)
    {
        SakiPhotoSettings h=state.Settings;updating=true;
        try{
            SetPreset(h.Preset,h.Lut);CopyFilmSettings(h);strength.Value=(int)Math.Round(h.Strength*100);
            black.Value=h.Black;white.Value=h.White;gamma.Value=(int)Math.Round(h.Gamma*10);
            brightness.Value=h.Brightness;contrast.Value=h.Contrast;saturation.Value=h.Saturation;exposure.Value=(int)Math.Round(h.Exposure*10);smartPhotometry.Value=h.SmartPhotometry;
            temperature.Value=h.Temperature;highlights.Value=h.Highlights;shadows.Value=h.Shadows;vibrance.Value=h.Vibrance;hdr.Value=h.Hdr;
            sharpness.Value=h.Sharpness;clarity.Value=h.Clarity;dehaze.Value=h.Dehaze;natureDetails.Value=h.NatureDetails;noiseReduction.Value=h.NoiseReduction;
            Array.Copy(h.Hue,hueValues,7);Array.Copy(h.HueSat,hueSatValues,7);Array.Copy(h.HueLight,hueLightValues,7);
            hueShift.Value=hueValues[hueRangeIndex];hueSat.Value=hueSatValues[hueRangeIndex];hueLight.Value=hueLightValues[hueRangeIndex];hueOverlap.Value=h.HueOverlap;
            curve.RestorePoints(state.Points);gpu.Checked=h.UseGpu;if(rawMode.Items.Count>0)rawMode.SelectedIndex=h.StandardRaw?0:1;
            geometry.Clear();foreach(var pair in h.Geometry)geometry.Add(pair.Key,pair.Value);
            colorizations.Clear();foreach(var pair in h.Colorizations)colorizations.Add(pair.Key,pair.Value);
            retouch.Clear();foreach(var pair in h.Retouch)retouch.Add(pair.Key,pair.Value);
            before.Checked=false;
        }finally{updating=false;}
        UpdateSelection();
    }
    void OpenGeometry(bool straighten)
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=paths[page*9+activeTile];SakiGeometry old;
        geometry.TryGetValue(path,out old);
        try {
            using(var dialog=new SakiGeometryDialog(originals[activeTile],old,straighten)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(dialog.Edit.IsIdentity)geometry.Remove(path);else geometry[path]=dialog.Edit;
            }
            before.Checked=false;CommitHistory();QueueRender();
        } catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void OpenColorizer()
    {
        if(activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=paths[page*9+activeTile];SakiColorRecipe previous;
        colorizations.TryGetValue(path,out previous);
        try {
            using(SakiColorizeForm form=new SakiColorizeForm(path,previous)) {
                if(form.ShowDialog(this)!=DialogResult.OK)return;
                if(form.AcceptedRecipe==null)colorizations.Remove(path);
                else colorizations[path]=form.AcceptedRecipe;
            }
            before.Checked=false;CommitHistory();UpdateSelection();QueueRender();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    Bitmap PresetSample()
    {
        Bitmap sample=new Bitmap(originals[activeTile]);
        try {
            SakiColorRecipe recipe;
            if(colorizations.TryGetValue(paths[page*9+activeTile],out recipe))recipe.Apply(sample);
            return sample;
        }catch{sample.Dispose();throw;}
    }
    void BrowsePresets()
    {
        if(activeTile<0||originals[activeTile]==null){MessageBox.Show(this,"Select a readable preview image first.",Text,MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        if(!lutLibraryLoaded){
            try{SakiLutLibrary.RefreshWithProgress(importedLuts);lutLibraryLoaded=true;}
            catch(Exception ex){MessageBox.Show(this,"LUT library: "+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
        CommitHistory();historyPaused=true;SakiPhotoSettings original=Snapshot();bool originalBefore=before.Checked;
        try {
            using(Bitmap sample=PresetSample())
            using(SakiPhotoPresetForm gallery=new SakiPhotoPresetForm(sample,original,importedLuts)) {
                gallery.LookChanged += PreviewLook;
                if(gallery.ShowDialog(this)==DialogResult.OK)PreviewLook(gallery.ResultSettings);
                else RestoreLook(original,originalBefore);
            }
        }catch(Exception ex){RestoreLook(original,originalBefore);MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
        finally{historyPaused=false;CommitHistory();}
    }
    bool SaveAdjustments(bool confirm)
    {
        if(closed||pageLoading)return false;
        if(confirm&&paths.Count>1&&MessageBox.Show(this,"Save the current adjustments for all "+paths.Count+" photos? Existing SAKI recipes will be replaced.","SAKI | Save XMP",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return false;
        var state=new SakiHistoryState(Snapshot(false),curve.CapturePoints());var failures=new List<string>();int saved=0;
        Program.ExecutarComProgresso("SAKI | Save XMP",paths.Count,delegate(Action<int,string> report){
            int done=0;
            foreach(string path in paths){
                report(done,"Saving: "+Path.GetFileName(path));
                try{SakiEditXmp.Save(path,state);saved++;}catch(Exception ex){failures.Add(path+": "+ex.Message);}
                report(++done,"Processed: "+Path.GetFileName(path));
            }
        });
        if(confirm||failures.Count>0)Program.MostrarRelatorioLote("SAKI | Save XMP","Saved adjustment recipes: "+saved+" / "+paths.Count+". Original photos were not modified.",failures);
        UpdateSelection();return failures.Count==0;
    }
    void LoadAdjustments(bool initial)
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        string path=paths[page*9+activeTile];if(!File.Exists(SakiEditXmp.Sidecar(path)))return;
        string prompt=initial?"Restore the saved XMP adjustments?":"Restore the selected photo's XMP adjustments?";
        if(paths.Count>1)prompt+=" Global adjustments will affect the entire batch. Local edits of other photos are retained.";
        if(MessageBox.Show(this,prompt,"SAKI | Load XMP",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        CommitHistory();var previousState=new SakiHistoryState(Snapshot(false),curve.CapturePoints());
        try{
            var loaded=SakiEditXmp.Load(path,previousState,importedLuts);
            RestoreHistory(loaded);CommitHistory();QueueRender();
        }catch(Exception ex){RestoreHistory(previousState);QueueRender();MessageBox.Show(this,ex.Message,"SAKI | Load XMP",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void CopyFilmSettings(SakiPhotoSettings look)
    {
        photogramGrain=look.Grain;photogramVignette=look.Vignette;photogramBloom=look.Bloom;
        filmIso=look.FilmIso;grainSize=look.GrainSize;grainRoughness=look.GrainRoughness;
    }
    void PreviewLook(SakiPhotoSettings look)
    {
        updating=true;
        try {SetPreset(look.Preset,look.Lut);CopyFilmSettings(look);strength.Value=(int)Math.Round(look.Strength*100);before.Checked=false;}
        finally {updating=false;}
        QueueRender();
    }
    void RestoreLook(SakiPhotoSettings look,bool showOriginals)
    {
        updating=true;
        try {SetPreset(look.Preset,look.Lut);CopyFilmSettings(look);strength.Value=(int)Math.Round(look.Strength*100);before.Checked=showOriginals;}
        finally {updating=false;}
        QueueRender();
    }
    void OpenLargePreview()
    {
        if(timer.Enabled){timer.Stop();RenderPreviews();}
        if(largePreview==null||largePreview.IsDisposed)
        {
            Rectangle work=Screen.FromControl(this).WorkingArea;
            Rectangle bounds=Rectangle.Intersect(previewGrid.RectangleToScreen(previewGrid.ClientRectangle),work);
            bounds.Inflate(-5,-5);
            largePreview=new SakiPhotoLargePreview(paths,largeCache,Math.Max(work.Width,work.Height),SelectLargePreviewIndex,ToggleComparison);
            largePreview.SetComparison(compare.Checked&&!before.Checked);
            largePreview.Bounds=bounds;
            largePreview.FormClosed += delegate { largePreview=null; };
            largePreview.Show(this); // Owned, modeless: the editor controls stay enabled.
        }
        RefreshLargePreview();
        largePreview.Activate();
    }
    void RefreshLargePreview()
    {
        if(closed||timer.Enabled||largePreview==null||largePreview.IsDisposed)return;
        if(activeTile<0){largePreview.Close();return;}
        int index=page*9+activeTile;
        if(!largePreview.NeedsPreview(index,previewRevision))return;
        SakiPhotoEngine engine=before.Checked?null:new SakiPhotoEngine(Snapshot());
        Bitmap quick=views[activeTile].Image==null?null:new Bitmap(views[activeTile].Image);
        Bitmap comparisonSource=alignedOriginals[activeTile]??originals[activeTile];
        Bitmap quickOriginal=comparisonSource==null?null:new Bitmap(comparisonSource);
        largePreview.SetRawMode(rawMode.SelectedIndex!=1);
        largePreview.SetPreview(index,previewRevision,engine,quick,quickOriginal);
    }
    void SelectLargePreviewIndex(int index)
    {
        if(closed||pageLoading||index<0||index>=paths.Count)return;
        if(index/9!=page){page=index/9;LoadPage(index%9);return;}
        activeTile=index%9;UpdateSelection();
        if(timer.Enabled){timer.Stop();RenderPreviews();}
        else RefreshLargePreview();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&!closed){closed=true;if(pageWorker!=null&&pageWorker.IsBusy)pageWorker.CancelAsync();if(largePreview!=null&&!largePreview.IsDisposed)largePreview.Close();timer.Stop();timer.Dispose();for(int i=0;i<9;i++)if(views[i]!=null)ClearTile(i);thumbCache.Dispose();largeCache.Dispose();rawCache.Clear();if(cinemaLogo!=null)cinemaLogo.Dispose();tips.Dispose();}
        base.Dispose(disposing);
    }
}

sealed class SakiHistoryState
{
    internal readonly SakiPhotoSettings Settings;internal readonly PointF[][] Points;
    internal SakiHistoryState(SakiPhotoSettings settings,PointF[][] points){Settings=settings;Points=points;}
    static int[] Values(SakiPhotoSettings s){return new[]{s.UseGpu?1:0,s.StandardRaw?1:0,(int)Math.Round(s.Strength*100),(int)Math.Round(s.Gamma*10),s.Black,s.White,s.Brightness,s.Contrast,s.Saturation,(int)Math.Round(s.Exposure*10),s.SmartPhotometry,s.Temperature,s.Highlights,s.Shadows,s.Vibrance,s.Hdr,s.Sharpness,s.Clarity,s.Dehaze,s.NatureDetails,s.NoiseReduction,s.Grain,s.Vignette,s.Bloom,s.GrainSize,s.GrainRoughness,s.FilmIso,s.HueOverlap};}
    static bool Equal<T>(T[] a,T[] b)
    {
        if(a.Length!=b.Length)return false;
        var eq=EqualityComparer<T>.Default;
        int index=0;
        foreach(T value in a)
            if(!eq.Equals(value,b[index++]))return false;
        return true;
    }
    static bool SameMap<T>(Dictionary<string,T> a,Dictionary<string,T> b) where T:class
    {if(a.Count!=b.Count)return false;foreach(var pair in a){T value;if(!b.TryGetValue(pair.Key,out value)||!Object.ReferenceEquals(pair.Value,value))return false;}return true;}
    internal bool Same(SakiHistoryState other)
    {
        SakiPhotoSettings a=Settings,b=other.Settings;
        if(a.Preset!=b.Preset||a.Lut!=b.Lut||!Equal(Values(a),Values(b))||!Equal(a.Hue,b.Hue)||!Equal(a.HueSat,b.HueSat)||!Equal(a.HueLight,b.HueLight))return false;
        for(int i=0;i<4;i++)if(!Equal(Points[i],other.Points[i]))return false;
        return SameMap(a.Geometry,b.Geometry)&&SameMap(a.Colorizations,b.Colorizations)&&SameMap(a.Retouch,b.Retouch);
    }
}

// Per-photo, non-destructive geometry. Crop coordinates refer to the safe, straightened canvas.
sealed class SakiGeometry
{
    internal readonly double Angle;
    internal readonly RectangleF Crop;
    internal static readonly RectangleF Full=new RectangleF(0,0,1,1);
    internal SakiGeometry(double angle,RectangleF crop){Angle=angle;Crop=crop;}
    internal bool IsIdentity {get{return Math.Abs(Angle)<0.00001&&Crop==Full;}}
    sealed class Mapping
    {
        internal readonly double C,S,X,Y;
        internal readonly int Width,Height;
        internal Mapping(int w,int h,SakiGeometry edit)
        {
            double a=edit.Angle*Math.PI/180;
            C=Math.Cos(a);S=Math.Sin(a);
            double c=Math.Abs(C),s=Math.Abs(S);
            // Inscribed rectangle with source aspect ratio; no blank corners.
            double scale=Math.Min(w/(c*w+s*h),h/(s*w+c*h));
            int bw=Math.Max(1,(int)Math.Floor(w*scale+1e-8)),bh=Math.Max(1,(int)Math.Floor(h*scale+1e-8));
            int left=Math.Min(bw-1,Math.Max(0,(int)Math.Round(edit.Crop.Left*bw)));
            int top=Math.Min(bh-1,Math.Max(0,(int)Math.Round(edit.Crop.Top*bh)));
            int right=Math.Min(bw,Math.Max(left+1,(int)Math.Round(edit.Crop.Right*bw)));
            int bottom=Math.Min(bh,Math.Max(top+1,(int)Math.Round(edit.Crop.Bottom*bh)));
            X=left-bw/2.0;Y=top-bh/2.0;Width=right-left;Height=bottom-top;
        }
        internal PointF Destination(double x,double y,int w,int h)
        {
            x-=w/2.0;y-=h/2.0;
            return new PointF((float)(C*x-S*y-X),(float)(S*x+C*y-Y));
        }
    }
    internal static Bitmap ApplyOwned(Bitmap source,SakiGeometry edit)
    {
        if(edit==null||edit.IsIdentity)return source;
        try{return ApplyBitmap(source,edit);}finally{source.Dispose();}
    }
    internal static Bitmap ApplyBitmap(Bitmap source,SakiGeometry edit)
    {
        if(edit==null||edit.IsIdentity)return new Bitmap(source);
        Mapping map=new Mapping(source.Width,source.Height,edit);
        Bitmap result=new Bitmap(map.Width,map.Height,PixelFormat.Format32bppArgb);
        try {
            using(Graphics g=Graphics.FromImage(result))
            using(ImageAttributes wrap=new ImageAttributes()){
                g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                wrap.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                PointF[] points={map.Destination(0,0,source.Width,source.Height),map.Destination(source.Width,0,source.Width,source.Height),map.Destination(0,source.Height,source.Width,source.Height)};
                g.DrawImage(source,points,new RectangleF(0,0,source.Width,source.Height),GraphicsUnit.Pixel,wrap);
            }
            return result;
        }catch{result.Dispose();throw;}
    }
    internal static SakiRawFrame ApplyRaw(SakiRawFrame source,SakiGeometry edit)
    {
        if(edit==null||edit.IsIdentity)return source;
        Mapping map=new Mapping(source.Width,source.Height,edit);
        var result=new SakiRawFrame(map.Width,map.Height);
        System.Threading.Tasks.Parallel.For(0,map.Height,SakiRawEngine.Options(),delegate(int y){
            double v=map.Y+y+.5;
            for(int x=0;x<map.Width;x++){
                double u=map.X+x+.5;
                double sx=Math.Max(0,Math.Min(source.Width-1,map.C*u+map.S*v+(source.Width-1)/2.0));
                double sy=Math.Max(0,Math.Min(source.Height-1,-map.S*u+map.C*v+(source.Height-1)/2.0));
                int x0=(int)sx,y0=(int)sy,x1=Math.Min(source.Width-1,x0+1),y1=Math.Min(source.Height-1,y0+1);
                int p00=(y0*source.Width+x0)*3,p10=(y0*source.Width+x1)*3,p01=(y1*source.Width+x0)*3,p11=(y1*source.Width+x1)*3;
                double fx=sx-x0,fy=sy-y0;int d=(y*map.Width+x)*3;
                for(int c=0;c<3;c++){
                    double top=source.Pixels[p00+c]+(source.Pixels[p10+c]-source.Pixels[p00+c])*fx;
                    double bottom=source.Pixels[p01+c]+(source.Pixels[p11+c]-source.Pixels[p01+c])*fx;
                    result.Pixels[d+c]=(float)(top+(bottom-top)*fy);
                }
            }
        });
        return result;
    }
}

sealed class SakiGeometryDialog : SakiWindow
{
    readonly Bitmap source;
    readonly SakiCropSurface surface=new SakiCropSurface {Dock=DockStyle.Fill,BackColor=Color.FromArgb(28,28,28)};
    readonly TrackBar angle=new TrackBar {Minimum=-450,Maximum=450,TickFrequency=100,Width=210,Height=32};
    readonly NumericUpDown degrees=new NumericUpDown {Minimum=-45,Maximum=45,DecimalPlaces=1,Increment=.1m,Width=68};
    readonly ComboBox ratio=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=105};
    bool syncing;
    internal SakiGeometry Edit {get;private set;}
    internal SakiGeometryDialog(Bitmap original,SakiGeometry previous,bool straighten)
    {
        source=original;Edit=previous??new SakiGeometry(0,SakiGeometry.Full);
        Text="Absolute CINEMA! | "+(straighten?"Straighten":"Crop");
        StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(820,570);MinimumSize=new Size(640,420);
        Font=new Font("Segoe UI",9f);BackColor=Color.White;
        var bar=new FlowLayoutPanel {Dock=DockStyle.Top,Height=76,WrapContents=true,Padding=new Padding(6)};
        ratio.Items.AddRange(new object[]{"Free","Original","1:1","4:3","3:2","4:5","16:9","9:16"});ratio.SelectedIndex=0;
        var reset=new Button {Text="Reset",AutoSize=true};
        var ok=new Button {Text="Apply",DialogResult=DialogResult.OK,Width=90,BackColor=Color.FromArgb(192,30,83),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        var cancel=new Button {Text="Cancel",DialogResult=DialogResult.Cancel,Width=90};
        var footer=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=40,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(5)};
        footer.Controls.Add(ok);footer.Controls.Add(cancel);
        bar.Controls.Add(new Label {Text="Angle",AutoSize=true,Margin=new Padding(4,9,4,0)});bar.Controls.Add(angle);bar.Controls.Add(degrees);
        bar.Controls.Add(new Label {Text="Ratio",AutoSize=true,Margin=new Padding(10,9,4,0)});bar.Controls.Add(ratio);bar.Controls.Add(reset);
        bar.Controls.Add(new Label {Text="Drag handles to resize; drag inside to move. Shift+drag starts a new crop.",AutoSize=true,MaximumSize=new Size(585,0),Margin=new Padding(4,6,4,0)});
        Controls.Add(surface);Controls.Add(footer);Controls.Add(bar);
        AcceptButton=ok;CancelButton=cancel;
        degrees.Value=(decimal)Edit.Angle;angle.Value=(int)Math.Round(Edit.Angle*10);surface.Crop=Edit.Crop;
        angle.ValueChanged+=delegate {if(syncing)return;syncing=true;try{degrees.Value=angle.Value/10m;}finally{syncing=false;}RefreshCanvas();};
        degrees.ValueChanged+=delegate {if(syncing)return;syncing=true;try{angle.Value=(int)Math.Round(degrees.Value*10);}finally{syncing=false;}RefreshCanvas();};
        ratio.SelectedIndexChanged+=delegate {SetRatio();};
        reset.Click+=delegate {syncing=true;try{degrees.Value=0;angle.Value=0;ratio.SelectedIndex=0;surface.Crop=SakiGeometry.Full;}finally{syncing=false;}RefreshCanvas();};
        ok.Click+=delegate {Edit=new SakiGeometry((double)degrees.Value,surface.Crop);};
        RefreshCanvas();Shown+=delegate {if(straighten)degrees.Focus();else surface.Focus();};
    }
    void RefreshCanvas()
    {
        Bitmap next=SakiGeometry.ApplyBitmap(source,new SakiGeometry((double)degrees.Value,SakiGeometry.Full));
        surface.SetImage(next);SetRatio();
    }
    void SetRatio()
    {
        if(syncing)return;
        double[] values={0,source.Width/(double)source.Height,1,4.0/3,3.0/2,4.0/5,16.0/9,9.0/16};
        surface.Aspect=values[Math.Max(0,ratio.SelectedIndex)];surface.EnforceAspect();
    }
}

sealed class SakiCropSurface : Control
{
    Bitmap image;
    RectangleF crop=SakiGeometry.Full, startCrop, dragBounds;
    PointF anchor;
    // 0=idle, 1=move, 2=new selection, 3=resize.
    int dragMode, edgeX, edgeY;
    internal double Aspect;
    internal RectangleF Crop {get{return crop;}set{crop=BoundCrop(value);Invalidate();}}
    internal SakiCropSurface(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Cross;TabStop=true;}
    static float Clamp(float v,float lo,float hi){return Math.Max(lo,Math.Min(hi,v));}
    static RectangleF BoundCrop(RectangleF r)
    {
        float l=Clamp(r.Left,0,1),t=Clamp(r.Top,0,1),rr=Clamp(r.Right,0,1),b=Clamp(r.Bottom,0,1);
        return rr>l&&b>t?RectangleF.FromLTRB(l,t,rr,b):SakiGeometry.Full;
    }
    internal void SetImage(Bitmap next){EndDrag();Bitmap old=image;image=next;if(old!=null)old.Dispose();Invalidate();}
    RectangleF BoundsForImage()
    {
        // Leave space for handles even when the crop touches an image edge.
        if(image==null||ClientSize.Width<=24||ClientSize.Height<=24)return RectangleF.Empty;
        float scale=Math.Min((ClientSize.Width-24)/(float)image.Width,(ClientSize.Height-24)/(float)image.Height);
        float w=image.Width*scale,h=image.Height*scale;
        return new RectangleF((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
    }
    static PointF Normalize(Point p,RectangleF r){return new PointF(Clamp((p.X-r.X)/r.Width,0,1),Clamp((p.Y-r.Y)/r.Height,0,1));}
    static RectangleF Project(RectangleF c,RectangleF r){return new RectangleF(r.X+c.X*r.Width,r.Y+c.Y*r.Height,c.Width*r.Width,c.Height*r.Height);}
    static PointF CropHandlePosition(RectangleF c,int x,int y){return new PointF(x<0?c.Left:x>0?c.Right:c.Left+c.Width/2,y<0?c.Top:y>0?c.Bottom:c.Top+c.Height/2);}
    bool HitHandle(Point p,RectangleF c,out int hx,out int hy)
    {
        hx=hy=0;float best=121;
        for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
            if(x==0&&y==0)continue;
            // With locked ratio, corner handles are sufficient and unambiguous.
            if(Aspect>0&&(x==0||y==0))continue;
            PointF h=CropHandlePosition(c,x,y);float dx=p.X-h.X,dy=p.Y-h.Y,d=dx*dx+dy*dy;
            if(d<=best){best=d;hx=x;hy=y;}
        }
        return hx!=0||hy!=0;
    }
    void UpdateCursor(Point p)
    {
        RectangleF r=BoundsForImage();int x,y;
        if(!r.IsEmpty&&HitHandle(p,Project(crop,r),out x,out y))Cursor=x==0?Cursors.SizeNS:y==0?Cursors.SizeWE:x==y?Cursors.SizeNWSE:Cursors.SizeNESW;
        else Cursor=!r.IsEmpty&&Project(crop,r).Contains(p)?Cursors.SizeAll:Cursors.Cross;
    }
    internal void EnforceAspect()
    {
        EndDrag();if(Aspect<=0||image==null){Invalidate();return;}
        double a=Aspect*image.Height/image.Width;float w=crop.Width,h=crop.Height;
        if(w/h>a)w=(float)(h*a);else h=(float)(w/a);
        Crop=new RectangleF(crop.X+(crop.Width-w)/2,crop.Y+(crop.Height-h)/2,w,h);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);RectangleF r=BoundsForImage();if(e.Button!=MouseButtons.Left||r.IsEmpty)return;
        RectangleF c=Project(crop,r);int x,y;
        if(HitHandle(e.Location,c,out x,out y)){dragMode=3;edgeX=x;edgeY=y;}
        else if(c.Contains(e.Location)&&(ModifierKeys&Keys.Shift)==0)dragMode=1;
        else if(r.Contains(e.Location))dragMode=2;
        else return;
        Focus();startCrop=crop;dragBounds=r;anchor=Normalize(e.Location,r);Capture=true;
    }
    RectangleF ResizeCorner(PointF fixedPoint,PointF pointer,int sx,int sy,float minW,float minH)
    {
        float maxW=sx<0?fixedPoint.X:1-fixedPoint.X,maxH=sy<0?fixedPoint.Y:1-fixedPoint.Y;
        if(maxW<=0||maxH<=0)return crop;
        float w=Clamp(sx*(pointer.X-fixedPoint.X),Math.Min(minW,maxW),maxW);
        float h=Clamp(sy*(pointer.Y-fixedPoint.Y),Math.Min(minH,maxH),maxH);
        if(Aspect>0){
            double a=Aspect*image.Height/image.Width;
            float limit=(float)Math.Min(maxW,maxH*a);
            float minimum=(float)Math.Min(limit,Math.Max(minW,minH*a));
            w=Clamp((float)Math.Min(w,h*a),minimum,limit);h=(float)(w/a);
        }
        return new RectangleF(sx<0?fixedPoint.X-w:fixedPoint.X,sy<0?fixedPoint.Y-h:fixedPoint.Y,w,h);
    }
    void UpdateDrag(Point location)
    {
        if(dragMode==0||dragBounds.IsEmpty)return;
        PointF p=Normalize(location,dragBounds);float dx=p.X-anchor.X,dy=p.Y-anchor.Y;
        if(Math.Abs(dx)<1e-7f&&Math.Abs(dy)<1e-7f){if(dragMode!=2)Crop=startCrop;return;}
        float mw=Math.Min(.5f,18/dragBounds.Width),mh=Math.Min(.5f,18/dragBounds.Height);
        if(dragMode==3){mw=Math.Min(mw,startCrop.Width);mh=Math.Min(mh,startCrop.Height);}
        if(dragMode==1){Crop=new RectangleF(Clamp(startCrop.X+dx,0,1-startCrop.Width),Clamp(startCrop.Y+dy,0,1-startCrop.Height),startCrop.Width,startCrop.Height);return;}
        if(dragMode==2){
            if(Math.Abs(dx)*dragBounds.Width<4||Math.Abs(dy)*dragBounds.Height<4)return;
            Crop=ResizeCorner(anchor,p,dx<0?-1:1,dy<0?-1:1,mw,mh);return;
        }
        float l=startCrop.Left,t=startCrop.Top,r=startCrop.Right,b=startCrop.Bottom;
        // Use mouse delta, not absolute pointer position, to avoid jumping on grab.
        if(edgeX!=0&&edgeY!=0){
            PointF opposite=new PointF(edgeX<0?r:l,edgeY<0?b:t);
            PointF target=new PointF((edgeX<0?l:r)+dx,(edgeY<0?t:b)+dy);
            Crop=ResizeCorner(opposite,target,edgeX,edgeY,mw,mh);return;
        }
        if(edgeX<0)l=Clamp(l+dx,0,r-Math.Min(mw,startCrop.Width));
        if(edgeX>0)r=Clamp(r+dx,l+Math.Min(mw,startCrop.Width),1);
        if(edgeY<0)t=Clamp(t+dy,0,b-Math.Min(mh,startCrop.Height));
        if(edgeY>0)b=Clamp(b+dy,t+Math.Min(mh,startCrop.Height),1);
        Crop=RectangleF.FromLTRB(l,t,r,b);
    }
    void EndDrag(){dragMode=0;if(Capture)Capture=false;}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragMode!=0&&Capture)UpdateDrag(e.Location);else UpdateCursor(e.Location);}
    protected override void OnMouseUp(MouseEventArgs e){if(e.Button==MouseButtons.Left&&dragMode!=0){UpdateDrag(e.Location);EndDrag();UpdateCursor(e.Location);}base.OnMouseUp(e);}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)dragMode=0;base.OnMouseCaptureChanged(e);}
    protected override void OnResize(EventArgs e){EndDrag();base.OnResize(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);RectangleF r=BoundsForImage();if(r.IsEmpty)return;Graphics g=e.Graphics;
        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.DrawImage(image,r);
        RectangleF c=Project(crop,r);
        using(var region=new Region(r))using(var shade=new SolidBrush(Color.FromArgb(145,0,0,0))){region.Exclude(c);g.FillRegion(shade,region);}
        using(var grid=new Pen(Color.FromArgb(170,255,255,255))){
            for(int i=1;i<=2;i++){float x=c.Left+c.Width*i/3,y=c.Top+c.Height*i/3;g.DrawLine(grid,x,c.Top,x,c.Bottom);g.DrawLine(grid,c.Left,y,c.Right,y);}
        }
        using(Pen outline=new Pen(Color.Black,3))g.DrawRectangle(outline,c.X,c.Y,c.Width,c.Height);
        g.DrawRectangle(Pens.White,c.X,c.Y,c.Width,c.Height);
        for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
            if((x==0&&y==0)||(Aspect>0&&(x==0||y==0)))continue;
            PointF h=CropHandlePosition(c,x,y);RectangleF grip=new RectangleF(h.X-5,h.Y-5,10,10);
            g.FillRectangle(Brushes.White,grip);g.DrawRectangle(Pens.Black,grip.X,grip.Y,grip.Width,grip.Height);
        }
    }
    protected override void Dispose(bool disposing){if(disposing&&image!=null){image.Dispose();image=null;}base.Dispose(disposing);}
}

// The comparison surface borrows both bitmaps from its owner. Dragging only repaints.
sealed class SakiComparePictureBox : PictureBox
{
    Image original;
    bool comparison,dragging,suppressClick;
    float split=.5f;
    int grabOffset;
    internal SakiComparePictureBox(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;}
    internal void SetComparison(Image source,bool enabled)
    {
        original=source;comparison=enabled;
        if(!CanCompare){dragging=false;if(Capture)Capture=false;Cursor=Cursors.Hand;}
        Invalidate();
    }
    bool CanCompare {get{return comparison&&original!=null&&Image!=null&&original.Size==Image.Size;}}
    Rectangle ImageBounds()
    {
        Rectangle area=ClientRectangle;
        if(Image==null||area.Width<1||area.Height<1)return Rectangle.Empty;
        float scale=Math.Min(area.Width/(float)Image.Width,area.Height/(float)Image.Height);
        int w=Math.Max(1,(int)(Image.Width*scale)),h=Math.Max(1,(int)(Image.Height*scale));
        return new Rectangle(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
    }
    int DividerX(Rectangle r){return r.Left+(int)Math.Round(split*r.Width);}
    Rectangle Grip(Rectangle r)
    {
        int w=Math.Min(30,r.Width),h=Math.Min(26,r.Height);
        int x=Math.Max(r.Left,Math.Min(r.Right-w,DividerX(r)-w/2));
        return new Rectangle(x,r.Top+(r.Height-h)/2,w,h);
    }
    bool HitDivider(Point p)
    {
        if(!CanCompare)return false;
        Rectangle r=ImageBounds();
        return r.Contains(p)&&(Math.Abs(p.X-DividerX(r))<=9||Grip(r).Contains(p));
    }
    void MoveDivider(int x)
    {
        Rectangle r=ImageBounds();if(r.Width<1)return;
        float value=Math.Max(0f,Math.Min(1f,(x-r.Left)/(float)r.Width));
        if(value!=split){split=value;Invalidate();}
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(!CanCompare){base.OnPaint(e);return;}
        Rectangle r=ImageBounds();if(r.IsEmpty)return;
        Graphics g=e.Graphics;
        int x=DividerX(r);
        var state=g.Save();
        try {
            g.SetClip(r,System.Drawing.Drawing2D.CombineMode.Intersect);
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            DrawHalf(g,original,r,Rectangle.FromLTRB(r.Left,r.Top,x,r.Bottom));
            DrawHalf(g,Image,r,Rectangle.FromLTRB(x,r.Top,r.Right,r.Bottom));
            using(Pen edge=new Pen(Color.FromArgb(170,0,0,0),3f))g.DrawLine(edge,x,r.Top,x,r.Bottom);
            g.DrawLine(Pens.White,x,r.Top,x,r.Bottom);
            Rectangle grip=Grip(r);
            using(Brush fill=new SolidBrush(Color.FromArgb(225,35,35,35)))g.FillRectangle(fill,grip);
            g.DrawRectangle(Pens.White,grip.X,grip.Y,Math.Max(0,grip.Width-1),Math.Max(0,grip.Height-1));
            if(grip.Width>=24&&grip.Height>=18){
                int cx=grip.Left+grip.Width/2,cy=grip.Top+grip.Height/2;
                g.DrawLines(Pens.White,new[]{new Point(cx-4,cy-5),new Point(cx-9,cy),new Point(cx-4,cy+5)});
                g.DrawLines(Pens.White,new[]{new Point(cx+4,cy-5),new Point(cx+9,cy),new Point(cx+4,cy+5)});
            }
        } finally {g.Restore(state);}
    }
    static void DrawHalf(Graphics g,Image source,Rectangle image,Rectangle clip)
    {
        if(clip.Width<=0||clip.Height<=0)return;
        var state=g.Save();
        try {g.SetClip(clip,System.Drawing.Drawing2D.CombineMode.Intersect);g.DrawImage(source,image,0,0,source.Width,source.Height,GraphicsUnit.Pixel);}
        finally {g.Restore(state);}
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        suppressClick=false;
        if(e.Button==MouseButtons.Left&&HitDivider(e.Location)){
            grabOffset=e.X-DividerX(ImageBounds());dragging=true;suppressClick=true;Capture=true;Cursor=Cursors.SizeWE;return;
        }
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(dragging&&Capture){MoveDivider(e.X-grabOffset);return;}
        Cursor=HitDivider(e.Location)?Cursors.SizeWE:Cursors.Hand;base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(dragging&&e.Button==MouseButtons.Left){MoveDivider(e.X-grabOffset);dragging=false;Capture=false;return;}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {if(!Capture)dragging=false;base.OnMouseCaptureChanged(e);}
    protected override void OnMouseLeave(EventArgs e)
    {if(!dragging)Cursor=Cursors.Hand;base.OnMouseLeave(e);}
    protected override void OnClick(EventArgs e){if(!suppressClick)base.OnClick(e);}
    protected override void OnDoubleClick(EventArgs e){if(!suppressClick)base.OnDoubleClick(e);}
}

// A single owned, modeless photo window. Only the UI thread touches the cache.
sealed class SakiPhotoLargePreview : SakiWindow
{
    readonly List<string> paths;
    readonly SakiPreviewCache cache;
    readonly int maxSide;
    readonly Action<int> selectIndex;
    readonly Action toggleComparison;
    Bitmap original;
    bool comparing;
    readonly SakiComparePictureBox photo=new SakiComparePictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Black};
    readonly Label label=new Label {Dock=DockStyle.Fill,ForeColor=Color.White,BackColor=Color.FromArgb(25,25,25),TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
    readonly Button previous=new Button {Text="<",Dock=DockStyle.Left,Width=38};
    readonly Button next=new Button {Text=">",Dock=DockStyle.Right,Width=38};
    readonly System.ComponentModel.BackgroundWorker worker=new System.ComponentModel.BackgroundWorker();
    int index=-1,revision=-1,direction=1;
    bool finished;
    SakiPhotoEngine engine;
    bool standardRaw=true;
    PreviewRequest loading;

    sealed class PreviewRequest
    {
        internal int Index,Revision;
        internal string Key,Path;
        internal SakiPhotoEngine Engine;
        internal bool StandardRaw;
        internal Bitmap Rendered,Original;
    }
    internal SakiPhotoLargePreview(List<string> files,SakiPreviewCache images,int resolution,Action<int> navigate,Action toggle)
    {
        paths=files;cache=images;maxSide=resolution;selectIndex=navigate;toggleComparison=toggle;
        Text="Absolute CINEMA! | Photo preview";
        FormBorderStyle=FormBorderStyle.SizableToolWindow;
        StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
        MaximizeBox=false;MinimizeBox=false;KeyPreview=true;
        MinimumSize=new Size(180,160);BackColor=Color.Black;
        Panel footer=new Panel {Dock=DockStyle.Bottom,Height=30,BackColor=Color.FromArgb(25,25,25)};
        footer.Controls.Add(label);footer.Controls.Add(previous);footer.Controls.Add(next);
        Controls.Add(photo);Controls.Add(footer);
        previous.Click += delegate { Navigate(-1); };
        next.Click += delegate { Navigate(1); };
        photo.Click += delegate { Close(); };
        worker.DoWork += RenderImage;
        worker.RunWorkerCompleted += ImageReady;
    }
    bool suspendedForPage;
    internal void SuspendForPage(int selected)
    {
        suspendedForPage=true;index=selected;revision=-1;ShowImages(null,null);Caption("Loading previews...");previous.Enabled=false;next.Enabled=false;
    }
    internal bool NeedsPreview(int selected,int version)
    { return !finished&&(suspendedForPage||selected!=index||version!=revision); }
    internal void SetComparison(bool enabled){comparing=enabled;photo.SetComparison(original,enabled);}
    internal void SetRawMode(bool standard){standardRaw=standard;}
    internal void SetPreview(int selected,int version,SakiPhotoEngine snapshot,Bitmap quick,Bitmap quickOriginal)
    {
        if(finished){if(quick!=null)quick.Dispose();if(quickOriginal!=null)quickOriginal.Dispose();return;}
        suspendedForPage=false;
        if(index>=0&&selected!=index)direction=selected>index?1:-1;
        index=selected;revision=version;engine=snapshot;
        previous.Enabled=index>0;next.Enabled=index+1<paths.Count;
        if(TryShowCached()){
            if(quick!=null)quick.Dispose();if(quickOriginal!=null)quickOriginal.Dispose();Prefetch();return;
        }
        ShowImages(quick,quickOriginal);Caption("Loading preview...");Request(index);
    }
    string Key(int k)
    { return paths[k]+"|"+File.GetLastWriteTimeUtc(paths[k]).Ticks+"|"+maxSide+"|"+revision; }
    void Caption(string extra)
    {
        Text="Absolute CINEMA! | "+Path.GetFileName(paths[index]);
        label.Text=(index+1)+" / "+paths.Count+(extra.Length==0?"  |  Esc / Click: close":"  |  "+extra);
    }
    bool TryShowCached()
    {
        string key=Key(index);
        Bitmap edited=cache.TryGet(key),source=cache.TryGet(key+"|original");
        if(edited!=null&&source!=null){ShowImages(edited,source);Caption("");return true;}
        if(edited!=null)edited.Dispose();if(source!=null)source.Dispose();return false;
    }
    void ShowImages(Bitmap edited,Bitmap source)
    {
        Image old=photo.Image;Bitmap oldOriginal=original;
        original=source;photo.Image=edited;photo.SetComparison(original,comparing);
        if(old!=null)old.Dispose();if(oldOriginal!=null)oldOriginal.Dispose();
    }
    void Navigate(int delta)
    { if(suspendedForPage)return;int target=index+delta;if(target>=0&&target<paths.Count)selectIndex(target); }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==Keys.Escape){Close();return true;}
        if(keyData==Keys.B){toggleComparison();return true;}
        if(keyData==Keys.Left){Navigate(-1);return true;}
        if(keyData==Keys.Right){Navigate(1);return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    void Request(int k)
    {
        if(finished||worker.IsBusy||k<0||k>=paths.Count)return;
        loading=new PreviewRequest {Index=k,Revision=revision,Key=Key(k),Path=paths[k],Engine=engine,StandardRaw=standardRaw};
        worker.RunWorkerAsync(loading);
    }
    void Prefetch()
    {
        int k=index+direction;
        if(finished||worker.IsBusy||k<0||k>=paths.Count)return;
        string key=Key(k);
        using(Bitmap cached=cache.TryGet(key))
        using(Bitmap source=cache.TryGet(key+"|original"))
            if(cached==null||source==null)Request(k);
    }
    string rawPreviewKey;
    SakiRawFrame rawPreviewFrame;
    void RenderImage(object sender,System.ComponentModel.DoWorkEventArgs e)
    {
        PreviewRequest request=(PreviewRequest)e.Argument;
        if(SakiRaw.IsRaw(request.Path)){
            string key=request.Path+"|"+File.GetLastWriteTimeUtc(request.Path).Ticks+"|"+maxSide;
            if(rawPreviewFrame==null||key!=rawPreviewKey){rawPreviewFrame=null;rawPreviewKey=null;rawPreviewFrame=SakiRaw.Decode(request.Path,maxSide);rawPreviewKey=key;}
            request.Original=rawPreviewFrame.BaseBitmap(request.StandardRaw);
            request.Rendered=request.Engine==null?new Bitmap(request.Original):request.Engine.RenderRawPreview(rawPreviewFrame,request.Path);
            ApplyPreviewGeometry(request);return;
        }
        rawPreviewFrame=null;rawPreviewKey=null;
        request.Original=Program.SakiPhotoThumbnail(request.Path,maxSide);
        request.Rendered=request.Engine==null?new Bitmap(request.Original):request.Engine.Render(request.Original,request.Path);
        ApplyPreviewGeometry(request);
    }
    static void ApplyPreviewGeometry(PreviewRequest request)
    {
        SakiGeometry edit=request.Engine==null?null:request.Engine.GeometryFor(request.Path);
        if(edit==null)return;
        Bitmap rendered=SakiGeometry.ApplyBitmap(request.Rendered,edit);
        Bitmap source=null;
        try{source=SakiGeometry.ApplyBitmap(request.Original,edit);}catch{rendered.Dispose();throw;}
        request.Rendered.Dispose();request.Original.Dispose();request.Rendered=rendered;request.Original=source;
    }
    void ImageReady(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e)
    {
        PreviewRequest done=loading;loading=null;
        Bitmap result=done.Rendered,source=done.Original;done.Rendered=null;done.Original=null;
        if(finished||suspendedForPage){
            if(result!=null)result.Dispose();if(source!=null)source.Dispose();
            if(finished)worker.Dispose();return;
        }
        if(done.Revision==revision&&result!=null&&source!=null&&e.Error==null)
        {
            cache.Store(done.Key+"|original",new Bitmap(source));
            cache.Store(done.Key,new Bitmap(result));
            if(done.Index==index){ShowImages(result,source);Caption("");Prefetch();return;}
        }
        if(result!=null)result.Dispose();if(source!=null)source.Dispose();
        if(done.Revision!=revision||done.Index!=index)
        {
            if(!TryShowCached())Request(index);
        }
        else if(e.Error!=null)Caption(e.Error.Message);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&!finished){finished=true;ShowImages(null,null);if(!worker.IsBusy)worker.Dispose();}
        base.Dispose(disposing);
    }
}

sealed class SakiPhotoPresetForm : SakiWindow
{
    sealed class GalleryTile
    {
        internal readonly SakiPhotoPreset Preset;
        internal readonly SakiCube Lut;
        internal readonly PictureBox Photo;
        internal GalleryTile(SakiPhotoPreset preset,SakiCube lut,PictureBox photo)
        {Preset=preset;Lut=lut;Photo=photo;}
    }
    readonly List<GalleryTile> tiles=new List<GalleryTile>();
    readonly Queue<GalleryTile> pending=new Queue<GalleryTile>();
    readonly ToolTip galleryTips=new ToolTip();
    readonly Bitmap sample;
    readonly SakiPhotoSettings settings;
    readonly List<SakiCube> luts;
    readonly TabControl tabs=new TabControl {Dock=DockStyle.Top};
    readonly FlowLayoutPanel grid=new FlowLayoutPanel {Dock=DockStyle.Fill,Margin=Padding.Empty,
        Padding=new Padding(4),AutoScroll=true,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,BackColor=Color.White};
    readonly Label selectedLook=new Label {Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
    readonly Label galleryInfo=new Label {Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    readonly Button import=new Button {Text="Import .cube...",Dock=DockStyle.Fill};
    readonly Button refreshLuts=new Button {Text="Refresh LUTs",Dock=DockStyle.Fill};
    readonly LinkLabel moreLuts=new LinkLabel {Text="Get more LUTs",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter};
    readonly LinkLabel lutCredits=new LinkLabel {Text="Credits",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty};
    readonly ComboBox lutCategory=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
    bool updatingCategories;
    readonly SakiPhotoSlider gramVignette=new SakiPhotoSlider("Vignette",0,100,0,1);
    readonly SakiPhotoSlider gramGrain=new SakiPhotoSlider("Film grain",0,100,0,1);
    readonly SakiPhotoSlider gramBloom=new SakiPhotoSlider("Bloom",0,100,0,1);
    readonly SakiPhotoSlider gramSize=new SakiPhotoSlider("Grain size",0,100,35,1);
    readonly SakiPhotoSlider gramRoughness=new SakiPhotoSlider("Roughness",0,100,50,1);
    readonly ComboBox iso=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer {Interval=160};
    readonly TableLayoutPanel root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(8),AutoScroll=false};
    readonly PictureBox selectedPreview=new PictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(240,240,240)};
    readonly System.Windows.Forms.Timer thumbnailTimer=new System.Windows.Forms.Timer {Interval=15};
    bool ready,disposed;
    internal event Action<SakiPhotoSettings> LookChanged;
    internal SakiPhotoSettings ResultSettings {get{return settings.Copy();}}
    internal SakiPhotoPresetForm(Bitmap original,SakiPhotoSettings current,List<SakiCube> imported)
    {
        settings=current.Copy();luts=imported;
        double scale=Math.Min(1,240.0/Math.Max(original.Width,original.Height));
        sample=new Bitmap(original,new Size(Math.Max(1,(int)(original.Width*scale)),Math.Max(1,(int)(original.Height*scale))));
        Text="SAKI | PhotoGRAM/Absolute CINEMA!";StartPosition=FormStartPosition.CenterParent;BackColor=Color.White;Font=new Font("Segoe UI",9f);AutoScaleMode=AutoScaleMode.Font;
        Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(1040,work.Width-60),Math.Min(720,work.Height-70));MinimumSize=new Size(720,480);
        BuildLayout();WireEvents();
        tabs.SelectedIndex=current.Lut!=null?3:Array.IndexOf(SakiPhotoPresets.Analog,current.Preset)>=0?2:Array.IndexOf(SakiPhotoPresets.Cinema,current.Preset)>=0?1:0;
        Shown += delegate {ready=true;ChangeTab();};
    }
    void BuildLayout()
    {
        foreach(string name in new[]{"PhotoGRAM (24)","Absolute CINEMA Lab (40)","Analog / Vintage (30)","LUTs (.cube)"})tabs.TabPages.Add(new TabPage(name));
        // Tabs are the existing category selector, not new adjustment tabs.
        tabs.Dock=DockStyle.Fill;tabs.Appearance=TabAppearance.Buttons;
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute,32));root.RowStyles.Add(new RowStyle(SizeType.Absolute,110));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,33));root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        root.Controls.Add(tabs,0,0);root.Controls.Add(BuildFilmControls(),0,1);
        root.Controls.Add(grid,0,2);root.Controls.Add(BuildGalleryBar(),0,3);root.Controls.Add(BuildFooter(),0,4);Controls.Add(root);
    }
    Control BuildFilmControls()
    {
        TableLayoutPanel panel=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=3,Margin=new Padding(0,3,0,3)};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));
        for(int i=0;i<3;i++)panel.RowStyles.Add(new RowStyle(SizeType.Percent,100f/3));
        gramVignette.Value=settings.Vignette;gramGrain.Value=settings.Grain;gramBloom.Value=settings.Bloom;gramSize.Value=settings.GrainSize;gramRoughness.Value=settings.GrainRoughness;
        panel.Controls.Add(gramVignette,0,0);panel.Controls.Add(gramBloom,0,1);panel.Controls.Add(gramGrain,0,2);
        panel.Controls.Add(gramSize,1,0);panel.Controls.Add(gramRoughness,1,1);
        TableLayoutPanel isoLine=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        isoLine.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,112));isoLine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        isoLine.Controls.Add(new Label {Text="Film ISO (sim.)",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        iso.Items.AddRange(new object[]{100,200,400,800,1600,3200});iso.SelectedItem=settings.FilmIso;if(iso.SelectedIndex<0)iso.SelectedIndex=2;
        isoLine.Controls.Add(iso,1,0);panel.Controls.Add(isoLine,1,2);
        panel.Controls.Add(selectedPreview,2,0);panel.SetRowSpan(selectedPreview,3);
        galleryTips.SetToolTip(iso,"Film grain profile, not camera sensitivity. Set Film grain above zero to see the effect.");
        return panel;
    }
    Control BuildGalleryBar()
    {
        TableLayoutPanel bar=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=5,RowCount=2,Margin=Padding.Empty};
        bar.RowStyles.Add(new RowStyle(SizeType.Absolute,0));
        bar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int width in new[]{155,120,110,120})bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,width));
        bar.Controls.Add(lutCredits,4,0);
        bar.Controls.Add(galleryInfo,0,1);bar.Controls.Add(lutCategory,1,1);bar.Controls.Add(import,2,1);
        bar.Controls.Add(refreshLuts,3,1);bar.Controls.Add(moreLuts,4,1);return bar;
    }
    Control BuildFooter()
    {
        TableLayoutPanel bar=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=Padding.Empty};
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));
        Button none=new Button {Text="None / Original",Dock=DockStyle.Fill};none.Click += delegate {Choose(null,null);};
        Button cancel=new Button {Text="Cancel",Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel};CancelButton=cancel;
        Button ok=new Button {Text="OK",Dock=DockStyle.Fill,DialogResult=DialogResult.OK,BackColor=Color.FromArgb(192,0,108),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        ok.FlatAppearance.BorderSize=0;AcceptButton=ok;
        bar.Controls.Add(none,0,0);bar.Controls.Add(selectedLook,1,0);bar.Controls.Add(cancel,2,0);bar.Controls.Add(ok,3,0);return bar;
    }
    void WireEvents()
    {
        tabs.SelectedIndexChanged += delegate {if(ready)ChangeTab();};
        import.Click += delegate {ImportLuts();};
        refreshLuts.Click += delegate {RefreshLibrary();};
        moreLuts.LinkClicked += delegate {OpenLutWebsite();};
        lutCredits.LinkClicked += delegate {OpenLutCredits();};
        lutCategory.SelectedIndexChanged += delegate {if(ready&&!updatingCategories&&tabs.SelectedIndex==3)RebuildGallery();};
        foreach(SakiPhotoSlider slider in new[]{gramVignette,gramGrain,gramBloom,gramSize,gramRoughness})slider.ValueChanged += delegate {FilmChanged();};
        iso.SelectedIndexChanged += delegate {FilmChanged();};
        refresh.Tick += delegate {refresh.Stop();RefreshThumbnails();};
        thumbnailTimer.Tick += delegate {RenderNextThumbnail();};
    }
    SakiPhotoPreset[] Presets {get{return tabs.SelectedIndex==0?SakiPhotoPresets.Instagram:tabs.SelectedIndex==1?SakiPhotoPresets.Cinema:SakiPhotoPresets.Analog;}}
    void ChangeTab()
    {
        refresh.Stop();bool photo=tabs.SelectedIndex==0;
        root.GetControlFromPosition(0,1).Visible=photo;root.RowStyles[1].Height=photo?110:0;
        bool cube=tabs.SelectedIndex==3;
        import.Visible=refreshLuts.Visible=moreLuts.Visible=lutCredits.Visible=lutCategory.Visible=cube;
        TableLayoutPanel bar=(TableLayoutPanel)galleryInfo.Parent;
        root.RowStyles[3].Height=cube?55:33;
        bar.RowStyles[0].Height=cube?22:0;
        int column=1;
        foreach(int width in new[]{155,120,110,120})bar.ColumnStyles[column++].Width=cube?width:0;
        if(cube)UpdateLutCategories();RebuildGallery();
    }
    void FilmChanged()
    {
        if(!ready)return;
        settings.Vignette=gramVignette.Value;settings.Grain=gramGrain.Value;settings.Bloom=gramBloom.Value;
        settings.GrainSize=gramSize.Value;settings.GrainRoughness=gramRoughness.Value;settings.FilmIso=(int)iso.SelectedItem;
        NotifyLook();thumbnailTimer.Stop();refresh.Stop();refresh.Start();
    }
    void ClearTiles()
    {
        thumbnailTimer.Stop();pending.Clear();
        foreach(GalleryTile tile in tiles){Image old=tile.Photo.Image;tile.Photo.Image=null;if(old!=null)old.Dispose();}
        tiles.Clear();while(grid.Controls.Count>0){Control c=grid.Controls[0];grid.Controls.Remove(c);c.Dispose();}
    }
    void RebuildGallery()
    {
        refresh.Stop();ClearTiles();grid.SuspendLayout();
        try {
            if(tabs.SelectedIndex==3) {
                string category=lutCategory.SelectedItem as string;
                foreach(SakiCube lut in luts)
                    if(lutCategory.SelectedIndex<=0||String.Equals(category,lut.Category,StringComparison.OrdinalIgnoreCase))AddTile(null,lut);
            } else {
                foreach(SakiPhotoPreset preset in Presets)AddTile(preset,null);
            }
            grid.AutoScrollPosition=Point.Empty;
        } finally {grid.ResumeLayout(true);}
        RefreshThumbnails();
    }
    void RefreshThumbnails()
    {
        thumbnailTimer.Stop();pending.Clear();
        foreach(GalleryTile tile in tiles)pending.Enqueue(tile);
        UpdateSelectedLook();UpdateGalleryInfo();
        if(pending.Count>0)thumbnailTimer.Start();
    }
    void RenderNextThumbnail()
    {
        if(pending.Count==0){thumbnailTimer.Stop();return;}
        GalleryTile tile=pending.Dequeue();
        try {
            Bitmap image=new SakiPhotoEngine(Recipe(tile.Preset,tile.Lut)).Render(sample);
            Image old=tile.Photo.Image;tile.Photo.Image=image;if(old!=null)old.Dispose();
        } catch(Exception ex){galleryTips.SetToolTip(tile.Photo,ex.Message);}
        UpdateGalleryInfo();if(pending.Count==0)thumbnailTimer.Stop();
    }
    void UpdateGalleryInfo()
    {
        string count=tabs.SelectedIndex==3?" LUTs":" filters";
        galleryInfo.Text=tiles.Count==0?"No LUTs found":tiles.Count+count+(pending.Count>0?" | Loading previews: "+(tiles.Count-pending.Count)+" / "+tiles.Count:"");
    }
    SakiPhotoSettings Recipe(SakiPhotoPreset p,SakiCube lut)
    {
        SakiPhotoSettings recipe=settings.Copy();recipe.Preset=p;recipe.Lut=lut;
        if((p!=null||lut!=null)&&recipe.Strength==0)recipe.Strength=1;
        return recipe;
    }
    void AddTile(SakiPhotoPreset p,SakiCube lut)
    {
        string name=p!=null?p.Name:lut.Name;
        Panel tile=new Panel {Width=166,Height=165,Margin=new Padding(4),BorderStyle=BorderStyle.FixedSingle,Cursor=Cursors.Hand};
        PictureBox photo=new PictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(240,240,240),Cursor=Cursors.Hand};
        tiles.Add(new GalleryTile(p,lut,photo));
        Button label=new Button {Text=name,Dock=DockStyle.Bottom,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.White};label.FlatAppearance.BorderSize=0;
        galleryTips.SetToolTip(label,name);photo.Click += delegate {Choose(p,lut);};label.Click += delegate {Choose(p,lut);};tile.Click += delegate {Choose(p,lut);};
        tile.Controls.Add(photo);tile.Controls.Add(label);grid.Controls.Add(tile);
    }
    void UpdateSelectedLook()
    {
        string name=settings.Preset!=null?settings.Preset.Name:settings.Lut!=null?settings.Lut.Name:"None / Original";
        selectedLook.Text="Selected: "+name+" | OK to confirm";
        if(tabs.SelectedIndex!=0)return;
        try {Bitmap image=new SakiPhotoEngine(settings).Render(sample);Image old=selectedPreview.Image;selectedPreview.Image=image;if(old!=null)old.Dispose();}
        catch(Exception ex){selectedLook.Text="Preview error: "+ex.Message;}
    }
    void NotifyLook()
    {
        Action<SakiPhotoSettings> handler=LookChanged;if(handler!=null)handler(settings.Copy());
    }
    void Choose(SakiPhotoPreset p,SakiCube lut)
    {
        settings.Preset=p;settings.Lut=lut;if((p!=null||lut!=null)&&settings.Strength==0)settings.Strength=1;
        UpdateSelectedLook();NotifyLook();
    }
    void UpdateLutCategories()
    {
        string previous=lutCategory.SelectedItem as string;
        var categories=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(SakiCube lut in luts)categories.Add(lut.Category);
        updatingCategories=true;
        try {
            lutCategory.Items.Clear();lutCategory.Items.Add("All categories");
            foreach(string category in categories)lutCategory.Items.Add(category);
            int selected=previous==null?-1:lutCategory.Items.IndexOf(previous);
            lutCategory.SelectedIndex=Math.Max(0,selected);
        }finally{updatingCategories=false;}
    }
    void OpenLutCredits()
    {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SAKI_LUTS","luts_credits.txt");
        try {
            if(!File.Exists(path))throw new FileNotFoundException("Place luts_credits.txt in the SAKI_LUTS folder.",path);
            using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true})){}
        }catch(Exception ex){MessageBox.Show(this,"Could not open LUT credits: "+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void OpenLutWebsite()
    {
        try{using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://cubelut.com/"){UseShellExecute=true})){} }
        catch(Exception ex){MessageBox.Show(this,"Could not open CubeLUT: "+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void RefreshLibrary()
    {
        refresh.Stop();thumbnailTimer.Stop();
        try{SakiLutLibrary.RefreshWithProgress(luts);}
        catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
        finally{UpdateLutCategories();RebuildGallery();}
    }
    void ImportLuts()
    {
        using(OpenFileDialog dlg=new OpenFileDialog {Filter="Cube LUT (*.cube)|*.cube",Multiselect=true,CheckFileExists=true,Title="Import color lookup tables"}) {
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            refresh.Stop();thumbnailTimer.Stop();
            var errors=new List<string>();string[] files=dlg.FileNames;
            try{
                Program.ExecutarComProgresso("SAKI | Import LUTs",files.Length,delegate(Action<int,string> report){
                    int done=0;
                    foreach(string path in files){
                        report(done,"Importing: "+Path.GetFileName(path));
                        try{SakiLutLibrary.Import(path,luts);}catch(Exception ex){errors.Add(Path.GetFileName(path)+": "+ex.Message);}
                        report(++done,"Processed: "+Path.GetFileName(path));
                    }
                });
            }catch(Exception ex){errors.Add(ex.Message);}
            finally{UpdateLutCategories();RebuildGallery();}
            if(errors.Count>0)Program.MostrarRelatorioLote("SAKI | LUT import","Some LUTs could not be loaded.",errors);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&!disposed){disposed=true;ready=false;refresh.Stop();refresh.Dispose();ClearTiles();thumbnailTimer.Dispose();Image old=selectedPreview.Image;selectedPreview.Image=null;if(old!=null)old.Dispose();sample.Dispose();galleryTips.Dispose();}
        base.Dispose(disposing);
    }
}

// Standalone .cube reader: red varies fastest, followed by green and blue.
sealed class SakiCube
{
    internal readonly string Name;
    internal string LibraryId;
    internal string Category="Uncategorized";
    internal long MemoryBytes {get{return (long)data.Length*4;}}
    readonly int size; readonly bool is3D; readonly float[] data;
    readonly double[] domainMin,domainMax;
    readonly int[][] low = new int[3][]; readonly float[][] fraction = new float[3][];
    SakiCube(string name,int n,bool three,float[] values,double[] min,double[] max)
    {
        Name=name;size=n;is3D=three;data=values;domainMin=(double[])min.Clone();domainMax=(double[])max.Clone();
        for(int c=0;c<3;c++) {
            low[c]=new int[256];fraction[c]=new float[256];
            for(int i=0;i<256;i++) {
                double x=Math.Max(0,Math.Min(1,(i/255.0-min[c])/(max[c]-min[c])))*(size-1);
                int k=Math.Min(size-2,(int)x);low[c][i]=k;fraction[c][i]=(float)(x-k);
            }
        }
    }
    // The GPU receives the same quantized domain indices/fractions as the CPU.
    internal float[] ExportGpu(int[] p,float[] f)
    {
        p[2330]=is3D?3:1;p[2331]=size;
        for(int c=0;c<3;c++){
            Array.Copy(low[c],0,p,1536+c*256,256);
            Array.Copy(fraction[c],0,f,2+c*256,256);
        }
        return data;
    }
    static double Parse(string value)
    {
        double v; if(!double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v)||double.IsNaN(v)||double.IsInfinity(v)||Math.Abs(v)>1000000)
            throw new InvalidDataException("Invalid LUT number: "+value);
        return v;
    }
    internal static SakiCube Load(string path,string displayName=null)
    {
        if(new FileInfo(path).Length>128L*1024*1024)throw new InvalidDataException("LUT exceeds 128 MB.");
        string name=displayName??SakiLutLibrary.DisplayName(path);int n=0,count=0;bool three=false;
        double[] min={0,0,0},max={1,1,1};float[] values=null;
        foreach(string raw in File.ReadLines(path)) {
            string line=raw.Trim();if(line.Length==0||line[0]=='#')continue;
            if(line.StartsWith("TITLE ",StringComparison.OrdinalIgnoreCase)||line.StartsWith("TITLE\t",StringComparison.OrdinalIgnoreCase)) {
                string title=line.Substring(5).Trim().Trim('"'); if(title.Length>0)name=title;continue;
            }
            int hash=line.IndexOf('#');if(hash>=0)line=line.Substring(0,hash).Trim();if(line.Length==0)continue;
            string[] parts=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);string key=parts[0].ToUpperInvariant();
            if(key=="LUT_3D_SIZE"||key=="LUT_1D_SIZE") {
                if(n!=0||parts.Length!=2)throw new InvalidDataException("Combined or duplicate LUT sizes are not supported.");
                three=key=="LUT_3D_SIZE";
                if(!int.TryParse(parts[1],out n)||n<2||n>(three?128:65536))throw new InvalidDataException("Unsupported LUT size.");
                values=new float[checked(3*(three?n*n*n:n))];continue;
            }
            if(key=="DOMAIN_MIN"||key=="DOMAIN_MAX") {
                if(count!=0||parts.Length!=4)throw new InvalidDataException("Invalid LUT domain.");
                double[] dst=key=="DOMAIN_MIN"?min:max;for(int c=0;c<3;c++)dst[c]=Parse(parts[c+1]);continue;
            }
            if(key=="LUT_3D_INPUT_RANGE"||key=="LUT_1D_INPUT_RANGE") {
                if(count!=0||parts.Length!=3)throw new InvalidDataException("Invalid LUT input range.");
                for(int c=0;c<3;c++){min[c]=Parse(parts[1]);max[c]=Parse(parts[2]);}continue;
            }
            if(values==null||parts.Length!=3||count>values.Length-3)throw new InvalidDataException("Unexpected LUT data: "+line);
            for(int c=0;c<3;c++)values[count++]=(float)Parse(parts[c]);
        }
        if(values==null||count!=values.Length)throw new InvalidDataException("Incomplete LUT table.");
        for(int c=0;c<3;c++)if(max[c]<=min[c])throw new InvalidDataException("LUT domain maximum must exceed minimum.");
        return new SakiCube(name,n,three,values,min,max);
    }
    static float Mix(float a,float b,float t){return a+(b-a)*t;}
    static int Byte(float v){return v<=0?0:v>=1?255:(int)(v*255+.5f);}
    internal void Apply(ref int r,ref int g,ref int b)
    {
        int ir=low[0][r],ig=low[1][g],ib=low[2][b];float tr=fraction[0][r],tg=fraction[1][g],tb=fraction[2][b];
        if(!is3D) {r=Byte(Mix(data[ir*3],data[(ir+1)*3],tr));g=Byte(Mix(data[ig*3+1],data[(ig+1)*3+1],tg));b=Byte(Mix(data[ib*3+2],data[(ib+1)*3+2],tb));return;}
        int strideG=size*3,strideB=size*strideG,at=ib*strideB+ig*strideG+ir*3;
        r=Channel(at,strideG,strideB,tr,tg,tb);g=Channel(at+1,strideG,strideB,tr,tg,tb);b=Channel(at+2,strideG,strideB,tr,tg,tb);
    }
    float Position(int c,float value)
    {return (float)(Math.Max(0,Math.Min(1,(value-domainMin[c])/(domainMax[c]-domainMin[c])))*(size-1));}
    internal void ApplyFloat(ref float r,ref float g,ref float b)
    {
        float x=Position(0,r),y=Position(1,g),z=Position(2,b);int ir=Math.Min(size-2,(int)x),ig=Math.Min(size-2,(int)y),ib=Math.Min(size-2,(int)z);
        float tr=x-ir,tg=y-ig,tb=z-ib;
        if(!is3D){r=SakiRawFrame.Clip(Mix(data[ir*3],data[(ir+1)*3],tr));g=SakiRawFrame.Clip(Mix(data[ig*3+1],data[(ig+1)*3+1],tg));b=SakiRawFrame.Clip(Mix(data[ib*3+2],data[(ib+1)*3+2],tb));return;}
        int sg=size*3,sb=sg*size,i=ib*sb+ig*sg+ir*3;
        r=SakiRawFrame.Clip(ChannelFloat(i,sg,sb,tr,tg,tb));g=SakiRawFrame.Clip(ChannelFloat(i+1,sg,sb,tr,tg,tb));b=SakiRawFrame.Clip(ChannelFloat(i+2,sg,sb,tr,tg,tb));
    }
    int Channel(int i,int sg,int sb,float r,float g,float b){return Byte(ChannelFloat(i,sg,sb,r,g,b));}
    float ChannelFloat(int i,int sg,int sb,float r,float g,float b)
    {
        float lo=Mix(Mix(data[i],data[i+3],r),Mix(data[i+sg],data[i+sg+3],r),g);
        int j=i+sb;float hi=Mix(Mix(data[j],data[j+3],r),Mix(data[j+sg],data[j+sg+3],r),g);
        return Mix(lo,hi,b);
    }
    public override string ToString(){return Name;}
}

// HSL master and six independent hue ranges, with adjustable blend at the boundaries.
sealed class SakiHue
{
    readonly int[] hue,sat,light;readonly int overlap;readonly bool active;
    internal SakiHue(SakiPhotoSettings s)
    {
        hue=(int[])s.Hue.Clone();sat=(int[])s.HueSat.Clone();light=(int[])s.HueLight.Clone();overlap=s.HueOverlap;
        for(int i=0;i<7;i++)if(hue[i]!=0||sat[i]!=0||light[i]!=0)active=true;
    }
    internal bool RequiresExactRange
    {
        get {if(overlap!=0)return false;for(int i=1;i<7;i++)if(hue[i]!=0||sat[i]!=0||light[i]!=0)return true;return false;}
    }
    internal void ExportGpu(int[] p)
    {
        Array.Copy(hue,0,p,2304,7);Array.Copy(sat,0,p,2311,7);Array.Copy(light,0,p,2318,7);
        p[2332]=active?1:0;p[2333]=overlap;
    }
    static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
    static double Wrap(double x){return x-Math.Floor(x);}
    static double Adjust(double v,double amount){return Clamp(amount<0?v*(1+amount):v+(1-v)*amount);}
    static double Blend(int[] a,int i,int j,double t){return a[0]+a[i]*(1-t)+a[j]*t;}
    static double Channel(double p,double q,double t){t=Wrap(t);if(t<1.0/6)return p+(q-p)*6*t;if(t<.5)return q;if(t<2.0/3)return p+(q-p)*(2.0/3-t)*6;return p;}
    internal void Apply(ref int r,ref int g,ref int b)
    {
        if(!active)return;
        double rr=r/255.0,gg=g/255.0,bb=b/255.0,max=Math.Max(rr,Math.Max(gg,bb)),min=Math.Min(rr,Math.Min(gg,bb)),d=max-min,l=(max+min)*.5;
        double h=0,s=0;
        if(d>0) {s=d/(1-Math.Abs(2*l-1));h=Wrap((max==rr?(gg-bb)/d:max==gg?(bb-rr)/d+2:(rr-gg)/d+4)/6);}
        int i=1,j=1;double t=0;
        if(d>0) {
            double pos=h*6;int a=Math.Min(5,(int)Math.Floor(pos));double f=pos-a;
            i=a+1;j=(a+1)%6+1;double width=overlap/100.0;
            t=width==0?(f<.5?0:1):Clamp((f-(.5-width*.5))/width);
            h=Wrap(h+Blend(hue,i,j,t)/360.0);s=Adjust(s,Math.Max(-1,Math.Min(1,Blend(sat,i,j,t)/100.0)));l=Adjust(l,Math.Max(-1,Math.Min(1,Blend(light,i,j,t)/100.0)));
        } else {l=Adjust(l,light[0]/100.0);}
        double q=l<.5?l*(1+s):l+s-l*s,p=2*l-q;
        r=(int)Math.Round(Clamp(Channel(p,q,h+1.0/3))*255);g=(int)Math.Round(Clamp(Channel(p,q,h))*255);b=(int)Math.Round(Clamp(Channel(p,q,h-1.0/3))*255);
    }
    internal void ApplyFloat(ref float r,ref float g,ref float b)
    {
        if(!active)return;
        double rr=r,gg=g,bb=b,max=Math.Max(rr,Math.Max(gg,bb)),min=Math.Min(rr,Math.Min(gg,bb)),d=max-min,l=(max+min)*.5;
        double h=0,s=0;
        if(d>0) {s=d/(1-Math.Abs(2*l-1));h=Wrap((max==rr?(gg-bb)/d:max==gg?(bb-rr)/d+2:(rr-gg)/d+4)/6);}
        int i=1,j=1;double t=0;
        if(d>0) {
            double pos=h*6;int a=Math.Min(5,(int)Math.Floor(pos));double f=pos-a;
            i=a+1;j=(a+1)%6+1;double width=overlap/100.0;
            t=width==0?(f<.5?0:1):Clamp((f-(.5-width*.5))/width);
            h=Wrap(h+Blend(hue,i,j,t)/360.0);s=Adjust(s,Math.Max(-1,Math.Min(1,Blend(sat,i,j,t)/100.0)));l=Adjust(l,Math.Max(-1,Math.Min(1,Blend(light,i,j,t)/100.0)));
        } else {l=Adjust(l,light[0]/100.0);}
        double q=l<.5?l*(1+s):l+s-l*s,p=2*l-q;
        r=(float)Clamp(Channel(p,q,h+1.0/3));g=(float)Clamp(Channel(p,q,h));b=(float)Clamp(Channel(p,q,h-1.0/3));
    }
}

// Bounded LRU: ownership never escapes; callers receive an independent copy.
sealed class SakiRawPreviewCache
{
    readonly long limit;
    long bytes;
    readonly Dictionary<string,SakiRawFrame> frames=new Dictionary<string,SakiRawFrame>(StringComparer.OrdinalIgnoreCase);
    readonly LinkedList<string> order=new LinkedList<string>();
    internal SakiRawPreviewCache(long maxBytes){limit=maxBytes;}
    static long Cost(SakiRawFrame frame){return frame.Pixels.LongLength*4;}
    internal SakiRawFrame Get(string key){SakiRawFrame frame;if(!frames.TryGetValue(key,out frame))return null;order.Remove(key);order.AddLast(key);return frame;}
    internal void Store(string key,SakiRawFrame frame){
        long cost=Cost(frame);if(cost>limit)return;
        SakiRawFrame prior;if(frames.TryGetValue(key,out prior)){bytes-=Cost(prior);frames.Remove(key);order.Remove(key);}
        while(order.Count>0&&bytes+cost>limit){string first=order.First.Value;bytes-=Cost(frames[first]);frames.Remove(first);order.RemoveFirst();}
        frames.Add(key,frame);order.AddLast(key);bytes+=cost;
    }
    internal void Clear(){frames.Clear();order.Clear();bytes=0;}
}

sealed class SakiPreviewCache : IDisposable
{
    readonly int capacity;readonly long maxBytes;long bytes;
    readonly Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
    readonly LinkedList<string> order=new LinkedList<string>();
    internal SakiPreviewCache(int count,long memory){capacity=count;maxBytes=memory;}
    static long Cost(Bitmap b){return (long)b.Width*b.Height*4;}
    internal Bitmap TryGet(string key)
    {
        Bitmap b;if(!images.TryGetValue(key,out b))return null;
        order.Remove(key);order.AddLast(key);return new Bitmap(b);
    }
    internal void Store(string key,Bitmap b)
    {
        long cost=Cost(b);if(cost>maxBytes){b.Dispose();return;}
        Bitmap prior;if(images.TryGetValue(key,out prior)){images.Remove(key);order.Remove(key);bytes-=Cost(prior);prior.Dispose();}
        while(order.Count>0&&(order.Count>=capacity||bytes+cost>maxBytes)) {string first=order.First.Value;order.RemoveFirst();Bitmap old=images[first];images.Remove(first);bytes-=Cost(old);old.Dispose();}
        images.Add(key,b);order.AddLast(key);bytes+=cost;
    }
    internal Bitmap Get(string key,Func<Bitmap> factory)
    {
        Bitmap b=TryGet(key);if(b!=null)return b;
        b=factory();if(Cost(b)<=maxBytes)Store(key,new Bitmap(b));return b;
    }
    internal void Clear(){foreach(Bitmap b in images.Values)b.Dispose();images.Clear();order.Clear();bytes=0;}
    public void Dispose(){Clear();}
}

static class SakiCinemaLogo
{
    private const string encoded =
            "iVBORw0KGgoAAAANSUhEUgAAAlgAAAE/CAYAAACaf72jAAABCGlDQ1BJQ0MgUHJvZmlsZQAAeJxjYGA8wQAELAYMDLl5JUVB7k4KEZFRCuwPGBiBEAwSk4sL" +
            "GHADoKpv1yBqL+viUYcLcKakFicD6Q9ArFIEtBxopAiQLZIOYWuA2EkQtg2IXV5SUAJkB4DYRSFBzkB2CpCtkY7ETkJiJxcUgdT3ANk2uTmlyQh3M/Ck5oUG" +
            "A2kOIJZhKGYIYnBncAL5H6IkfxEDg8VXBgbmCQixpJkMDNtbGRgkbiHEVBYwMPC3MDBsO48QQ4RJQWJRIliIBYiZ0tIYGD4tZ2DgjWRgEL7AwMAVDQsIHG5T" +
            "ALvNnSEfCNMZchhSgSKeDHkMyQx6QJYRgwGDIYMZAKbWPz9HbOBQAAEAAElEQVR42ux9d3gc1dX+e+7M7qrLqlskW8YFg+mYEjoJvYQSSEgnjSRfki8J6Z3k" +
            "l96/VFJJgYQUQgkphCR0CAFMIIDBYIyLqmXJltV3Z+79/XHPeEej2b5q1rzPs492V7uzM3fuzHnvKe8B9l2cAOBmAKMAdgL4NAADAQIECBAgQIAAAYrCawEM" +
            "AFAAJP+1AVwWDE2AAAECBAgQIMB0EIBXAbgWwNUAzvD8fx2AISZVfwRwHoBf8uubAIhgCAMECBAgQIAAAabibUyWnIcN4HMu4vQLfv8WABX83iv4vacAVAVD" +
            "GCBAgAABAgQIkEYlgCeZLH0dwBcBjPHr1wGoAdADIAWdg+XgLP5MJ4C6YBgDBAgQIECAAAHSaINOWh8B0Mrv/Q+Tp38DOBmABeAFJlsOzuPPbM9CsNoAHA9g" +
            "eTDMAQIECBAgQIBSsNDykVLQIUHhIlDXQXum9gewFrpScDuASdf3lvDfPUzA3FgG4HsAHgVwJ4BHAHwUOtcrQIAAAQIECBBgnydYYwAGAUQAtPN7EkAS2kPl" +
            "JmLu1zH+u5P/56AJwG8BvAPaIxbm9z6H6cnzAQIECBAgQIAA+wTBMqA9VU5i+jiATbzfB/B7JoBaaI/VkOs9twdqGf/t8hCsTwB4ET/fAuA2pD1klwbTI0CA" +
            "AAECBAiwLxGsOgBXAvgrdOjuYQBvYvLzFH/mCP5LTMRspD1UTUyynGNczc83u37jEABv4edbAZwN4K1M4sDfMYMpEmCe4iBeBBwaDEWAAAECBMgHjQBux1Qp" +
            "BsXE5yQAL+fXT0CH9GoB9PHjYOg8q528HQCohvZ6KQBvdP3OD/g9i7cJAAmkNbT+DR2KDJDGKuiigrcCOAZAPYJctXIjwnM2G17tmqcWgG9DV9gGCBAgQIAA" +
            "GfExF6kagvZgOTlV90N7rkagQ4JrAYQAPAdgmAnA0/z5w3h7K6ArD20maIDOyerlbf4FaU/VgfxZBZ3wHgpOx168G1oCwzk3EwC2QYu5fhbam7KGSVcVk4Rl" +
            "AC6G1i67FMDSYBgzoh7AVQD+BWADgGsA7OfzOWfB8DwvGG7k8/HOYAgDBAgQIEAmhADczQZjFFp2oRLAz5Bue/NGNkIK6RDfg9CJ7odAq7UrAC/j/53H39sN" +
            "IM7vvca1PXeu1XlMxBS0UnwALdb6bUz3KPo9RqDz3J5kojvo+X8fgC8g0CLzwgTwc5/xvAdT5UbAiwhHBw7QFbL9AP7Er1cC+AyA/4dAciRAgAABAjAqATzG" +
            "BqQb6eT2A5AOiVyPdHjvGv7/n/j10QC+xM8/xP/7IL9eDx1SBLS0g4L2wDS6ft/tPftUcDoQAfCTPMlVIY9bkZbOCKBD08M8Nr8H8F3XWH3I89lD+f1P82sB" +
            "4C4Az0DruD3v+u6/oEPoAQIECBBgljHfktyTAHbw8wbokBMAbGQjAujcnxf4+fFMmrr5dQzA4/z8YP57IP99mrcfBXAav3c7tJcF0InyL+HnkgnZYkYFG/o3" +
            "z8C2z2ciHPSFTM/7EX5+D4B3AfgHv343tAiuAyfnTbnm6lPQ3qrv8DVwMROwFyEdFg8QIECAAIuYYNkAHnAZ+Je7jMk9/DwOncg+DJ1ftR+v2sHPn3ORrUoX" +
            "SXuW/57O/5MAbnb99uFM2AAdynpoEc+LKLR38C0+/3MM+u4Sf+PNfC4C6HB4Pz93yNRXoBPY2wC81vVZxwvrFsx9BtrbeCR0aPtmXjwA6VzEAAECBAiwiAkW" +
            "oJOmJ1xG2JFYeJqNeyV0rtZW/nsIdNIvmHCZLrJWB52zAhfxcnKuNrlIGwC8CulKrD+7DN5iQBOAiwC8B9rz8Q8eDy9S0CGrY5iQvgLaE/V36KKBcT5HbjI2" +
            "5CLAbpjQ4dtACkOTpSHXAgLQRRb/4udvhE6CdxYRgO5WANfiwRn3F1zzezggWAECBAgQwE36foN0HslN0OG7ldBhFAVdtfYHfv4JJlmSidFl/P7PmQRMQodg" +
            "Dmey5Wzj867fbEBaysFCOlS4GHAZdAg2V97UOLQ8QybUsjE/F8Arob0u5zHpXQKdO+fdZgrAicGUB1zjcx/S1atvcI3Vm/i9K/n1Ka7vrkQ6h+tmvoYMAPfy" +
            "vA4kHAIECBAgAMCEqd9FeJxcq8383g+QTr6+mg34IBsTp+LtQ9DtbhR0OKsBwJeRrnY7yPV7b3YZsseRTq7f13E5E9Bc5GoQWnvJQQWfo9cA+F/onKHlOX5r" +
            "leucuh/fDKY7AB0SdIo7lvB79dDhPwUttmtCV2EqpDsZALrS0Elu3wkd4gV0Dp0Nf7mHAAECBAiwSPEllxH+Fr93B7/+A4Cv8fM/s8F/kI3JAP89CjrZ1yEI" +
            "L4VOoFcAfo10snAN0pWLCjpstRhwMBvjXOTqvwCO4+8cCF1d+TB0X0j35zZ5SKsffuSz/U0ATgDQAq3xZCzS+f4upOVJ9ne9/37XWL0VujH5BIBm12dM6JCi" +
            "o0+2jt9/H6Z7uyqgKxE7gltMgAABAixOHMXGQkHnX7klAx4B8H/8/F42yt93GaI/QodJ1kAnxNsAdvH/hl0GCGy0nO91QpfMLwZck4FQ2TzuGwF8lInPYQB+" +
            "Ae0JdH9Wus6RE57KRpDOQVpnzP2YYGK8AcDf2PPyJujQ12LBmTw2ElO9hU08Lgpa6PUxXih4tcSu5c8kAbyY33sLv3cuvz6MFyLOouPy4DYTIECAAIsPldDt" +
            "cBwDfIBrlT+JtDfql/z55dDii19BOlEYLiLm56GqdxkvBa2kvRiwxkU4nUc/k5ozofPVqvnvL5BWt3dI1XroPLhzmQjf4DovR2X53SXQxQn56mUNQId8WxfB" +
            "OamHTlb3eljB4zzuGZdmz/c/4SLI5/B7r+P3LuIFx/3Q4fGv8rzv9dlOgAABAgRYBPiVy6i8Ajq3ZLvH85ErIb0WWtX6ZmhvldtwvRNTvVdti2RcP+VDZpxW" +
            "KyuhQ0rfQ7ogwPGM3AiduO5Nmj6O/6+gc4Sy4esoXJj030hLaOzLcPKwepHOo3LwPia3DpE9zvP/05H2DjqVsucj3YOzBrqowFmQfJ7/tza4zQQIECDA4sM3" +
            "XEb23fzeqQD+CV1t9eoCtuVtStyAdAKxYhK2GFAD3crGTWCeBvB66DyeUUwN4yWhc95OybLNMNKhp/9A5/lkQguA37nIQr6PYWjv477cXNohqhLa6+SGQLoD" +
            "gYKuMHSjETpBXkEXHgA6JOhU3RrQnQv+xv/7Gp/nFcFtJkCAAAEWH77lMijvdb1vIi24WCzclYM90I2JFwNe4SE3Ero605u0bkOLVb44z+1+GmnvyjF5fP5c" +
            "AD+Frtoc4N+38iBan9mHz00Y2lvnLuxwYynSkhpOCx0D2qPYAC3S614shHhu3wId8t0C3dwc0N4yibROXIAAAQIEKCPms8gjYWrC+W7Xc6sMx+32fl3Pq/t9" +
            "HQdB5+qQZ5ydMv4haP2w/7Jh/nsBY307dC/HMHQY0U8Jvwo6JNUC3RT6PdBh3no+1zEmEUdA54P5yWV8AtpT88N98PwkmQwdw8S2AmnRXUCHx18D4APQMhnf" +
            "gs5NbIX2TDoh7suhQ71PQVeKHgWda7UE6dZQu/ncNyEt1BsgQIAAARYBql2r9RSyh6gKxRqkhRknARy7CMbzcugWQJk8Q89ByyUUiwro5HcFHYJc4vpfBMDL" +
            "mHRNIF19uAnaI+WXxH4RdFK2377uRvZk+oUMZ24mmWh60QDgi0irt+fy+Em+fq7nv5/m7byR/39hcKsJECBAgMWFI5GWAOhD9kqyJgBXQFcMnpUn2XALi1bs" +
            "42N5IaZWoXkf3WUiLB9ybfNu6KrMLyMdusr02AAtCutH2j4MfzHUu/bR80ZIdzK4MsNnTOjijdXQOYmvhfYe/gRao2w4y1jfDuBk6EpDBV2ZGyBAgAABFhHe" +
            "7jIKf0dmfaVzoUMhzmc/nMe2P+/6/C/28XFsQbr83+9hobBigVy/9UiW39oBLSD7SuiquH9hqlfqlRm2eyX8vTWv3UfP2fF8Xm5E4f1CK6CFSt8JXbTgl9c2" +
            "Ce1NlNAyGAECBAgQYBHBXUGYqZ3KBzDVM/Nj5Nfm5geu73xtHx/H//UY1zEAtyHtFSrGiGdDO3QC9bPQOV27ATwKHdY60PPZKmgxU+cc7oHO3/JCQOeGeYnC" +
            "w9h3vY/fgK7uLKWPYAjao3tnFtL7ANK9DwMECBAgwCLAT1xG4BM+//+0x1D8vABjezUWRy88d16U8/gSj62Tm3PSDP12DZOtWB7n5fVIVzF2Q4eHvVgKXYjg" +
            "9b6duY+euzCAl0OHAsuxrdfC37toIy2BEiBAgAABFgHcJOhznv+9B1NDRvl6rhy4Q4Q3+fy/CjrctRa6b9sq6ORiscDG8EVIC4A6uU6XIO0x+hPmTyXpe1z7" +
            "+Sx0srcXH/UhCN9d4PPchG7d9FomVN4egd9AWji0VNRC51x1esawD0FvwgABAgRYNPgcpnqnHJyIqQrjP4euUisEr8bUtiMnADgaOuT4G+gquEFo0c0x6KTh" +
            "biYkb2OytRDwMY8h/TAfo6OCP5+qJwnpBt5O3p03PLYUuqWP+5hyCZvOZ1wI3cDcHebeinTvQIIW1d2N8vbIPBTT8/LeHtxyAgQIEGBx4C2um/+DvNKPQDd3" +
            "dleq1eWxrRCA70D3ZgN06MotWTCOqU2Lcz0eB3DaPB8/Aa2p5D7G1QA+zq9HMP9UvE0AP3Pt85t9PnMDpiu8L19gc7sO2kObSWahD7oPJJDuMXhJmffh/Z7f" +
            "/HpwywkQIECAxYETkA5vDUJLMZyBdBuXYWivUy4YSHvD/g9pkc0P50GkJpmYpOCvxXTBPDfi7sbKjvDnRa73/nce7nfCtd+PYLp36uM+5+hFC2he13uIr4Iu" +
            "BvgNtMq6896dvKA4HjPTyunNnn34ZnDLCRAgQIDFgRbosn4nmfkkaFFKxyDckMc2TgTwZ/78XzHV22VCh9C62EiPAXgewLXQPe8uZpJ3FHQj3XdDay+5jdL2" +
            "eew9OQRT2998hd9vgm6N4wiC1s3Dff9/SAvMnuz539cwvSry0AUypwWm5hYq6BCgIyhaAd2M2fnfB6G9rRLA78u8L+/x7Meng1tOgAABAiwOhKAbOjsG4J3Q" +
            "Cc3O689n+e4pSIeSktCJwo0ZPhtjInVEHmSDAHwEUxPH56sW06VIh6BsTFXsdnuBrpiH+74O6ZDtpzxz4l4PMXgSWvV/IeAMz9y5Adqj5Uata1GwG8BL+Bh/" +
            "WuZ98XoC3xfccgIECBCgfJjPvQhT0B4lp31LG4BdHhJVCR3Cc9AAHQ58B5OKX0ILKa7P8ju9/PAiCp1svIaNnhNabORth+b5GK507fNuaM0oBz+FznFbDl1V" +
            "9mvohP75gqcBvADdZ28dtOdH8jk5yPPZe+bZvmfDK1zz5gkAb4UOD7oxDN3G5lfQntPPAfgsj0k5UeN5vTu4HQYIECDA4oE7HPQDNjg2puaNONIJda6V/w3w" +
            "7+OWL16KdB/EbI9RAAfP07Fzi6n+w4cIOh4MifLJAJQLBOB3vH/PIC3BcYHn/EsmLQsBXu/bddDtn+qZwFdiahPuRmiP7W5k9jJWQldWnsALjlWebWTDtz3j" +
            "+NLgdhMgQIAAiwduNfdr2UjdiKkiiU6bFyeR/XMoXq/KhK7ayqeicBjzO6zyU0zVCfOiA2nJg1uRuRXR3DAsoq8QkYL2Wkb57c94zkE/tGdzIcDA1CT2JJOn" +
            "LuicuP8AuBm6us8tydCMqaFrg4nmz6G9YO48uxQvLjoKnB+LpeF5gAABAgRg/NplBJyeae1sWJz3n4JOcu6Hztkqtu1HA3RfQm+F2l/YmF0LHba5BrqJ8dHz" +
            "fOyuxNTGyH6hzB8jXcW2fD7tvBDifUywxqAT9oF0E2Tn8WcsLPHXV2GqBy7T4zkA52fYRgV0wcJuJvlPQ1clXs1E2Wl/05hjX37vWSysCG43AQIECLA4EILW" +
            "uXKMwEdc/zsdaS9Tig2KZANWDPaDruZyG7nN7CkQC3T8DmbD6SRL+xnQy3jcJKYmwc841q1bF2psbKxrbGysW7duXciHYL2GCZYNnegtoPPI3OfoqgV4Xt7K" +
            "BCqZg2QNAXhxjgVBE6Z2MCCkqwO/muW7Jqb2J+zE9GT7AAECBAhQAsx5vn/K9dxyPb+DH+fwMRwHnQ/1cBG/cTy0J2et672/QWtEPbeAz+0G6Nyri9h4XgCt" +
            "A+bGFiaoYehqyr38JhaLLVVKrQBQo5QaJ6LnKyoqerZu3TpRyk7FYrFTAFzU09OzLhKJLAeA3t7eLW1tbXcS0bWdnZ2bAICIJpVSDmkweR+XuTYlocNqCw0/" +
            "gvYeHcakdwl0LlUjz0VH06sOum/kqZhayOFgV4br5fvQla1vg87h2urzuTDSYVdnHowHt8MAAQIEWBwEy/IYkXaPcb2HCZZjWCL8mU0F/MabeKXvDqd8CzoB" +
            "fHSBn1sJrV5/HrQ38LXQie9ugmS7SCwBQHNz87pQKPT/iOhEAFVSSoOIJIDxiYmJZ+Px+K2RSOT6LVu2bCxkZ9rb21fZtv1ZIrqEiLweq6VSypOUUm9ubm6+" +
            "YufOnX+1bdt0HUcKuurNLTo6UeC5nk/YBR22vcvzfhXPx3fw66Og9d9uL2DbKV4gHAXdbeAan89UQuvMOdgI7VELECBAgABlwnwOfylomQYHx/PK28Gk63k/" +
            "H8u78jymRugKxJ+4yNUeNmzv3QfIlYO7APyBnx8B4EzP/+NI56z1trS0rDQM42YhxLnQlW2GEIKIKElEhmEYRxLRValU6r5EIvGpeDyeV4PtWCx2oG3bfxJC" +
            "vBJASDF8PtpGRD9IJBJNnvdtPvfkIRL9+9j1OAYtydDnuj5PLeI6da6bNRn+vxRTZRqeCG6FAQIECLB4CBagvVTKRRDO4+cVSHuvAOBfTJYugVZczwSC1rb6" +
            "GxMpx2BvgA6hXb2PnV8JXXm3k8/1Gzzn/Ah+PQFgk2maHzNNs93LfYgoQkQRJp5DSqkGIvoMEf2+o6Mjlscce4UQYg1vN6WUSiml9nrPlFJQSoGIYJrmMinl" +
            "qQBsInKIdpLJoLup9y7sm2GtHTwfHfwPdPL6+5A7cd2Bo+tWmeH/a1xjaaG40HqAAAECBFjABOtO1+rahPY6fQC6muwM1+f+CuBD0E2hv5mBZB0FLfFwKz93" +
            "cC2As6AT6vdFPIN0m5wzoMU7Ae25Opufb2xsbNxFRGe7yBXxw1JKTQKYUEqZSimLCRKI6NxUKvXLZcuWNWQjeUT0VQDnKaX+IaUkIgoTkVBKJZVSKQBSCAEm" +
            "VCAiG2nZCIdgnYipHsx/Q3t89jU44W8HS3hR8HUAN2FqaC8TnmJS/WCG/x/vWlxsReDBChAgQIBFR7CGATzuet0BnaPirnhbD+C30FVXr+TV+LegNbScMMiF" +
            "TMIuch3zU/z510NXUe3L+D50s+caJpOArsR0pCZubWxsTCql6plgSaXUBLS3aow9WFVEBPZkpVkY0RmWZX31lFNOyZjP19PTM9bV1fWXnp6eM5RSJ1iWdQ2A" +
            "ASFEhIhCTriQiKCU+k91dfUdACr5bZs9Med6NvsnJiP7Ir7Hx2d73j8ZwOV5fL8LukL0Rp//dWCqOOvfoMPjAQIECBCgjJjvVYQV0BpXI9AJwF5C+DgbnN2u" +
            "1fiFTCiuZC/INdDhw2b+zAZokcVfABhYJOd5FDq351b2XnwXupzfZGL6q7a2tl0bN258loiOsG07xblX9QBSqVRqIJVK7Z6cnOwior/V1tbeaZpmm5TylQAu" +
            "JKJwV1eXgamVnnsRjUar+/v7zwewfGBgQADYYJrmppqamuWmaR5IRPtLKZNKqTts2/78pk2b9iAdwkpB62Ad59rkJibM+yr6ocPdp0B7W1+NdMeAI/P4vg1d" +
            "ZeuH05CuGO3kxUiAAAECBFhkWMkG9gcAXgbgj9CNb/8JHSpszvC9Suhm0BdhqvL7N5F/Hsu+BgNatuEB6NyrER6THzofaG1tPa21tXVjLBYbi8fj3dFo9J7a" +
            "2tqnDMPYBR2OSxHRCHtX2gFQS0vLCe3t7ZVZfjdMRNcTkXI/+Lx2EtHPKysrj1q3bp03Yf6dvH+7+PfcGlG/XGTn7oOuY38EU3PRCsVXXdv6UHCLCRAgQIDF" +
            "iUvYELyJXxO0Jytfz9sxSAs6/gbzrB3MHOBlPA5v5jGxkC4cAADU1dU1Ll269KCKiopXCSEed4wxEyMJnVOliOgLef7mGvi3HhoEMMzbegFptXYH70ZaSHa3" +
            "57u7MDWPbl/HWUhLauyCrgIsFj9Euo/mAcEtJkCAAAFmBvM9B2s5/3X0jpzWKVae378QOpl7N7Tqt71Iz/NSAF+ArpxcibTi/Sim5rhhz549g9u3b2+bnJz8" +
            "tpTyUM9YO4nvIKJ8w6uTTJK8uA/AMUR0FZO2D3rmo+n661YZt6ATv1+yiM7fY0iHs+tKJJdOvlUf9v3cwwABAgQIkAHfgE5kXl3Ed0NsxBWA6xbxGHawgfZr" +
            "x7IFWu9qL8Lh8Boi2oW0LthVSHuwnMdW5N+7TkAnbXt/+4Ouz9RD5xbt9UwKIT7IoURvg+0hfv6pRbYQusk1DteUsK238zYeQmmhxgABAgQIsICNyh0AXgBQ" +
            "XcT3W6CThRWAixfxOH4F6d52n4KWZnD0xZ71jq0Q4sNE9FukvSRVAK4ioseIaAsR3WyaZqGNriuZUN0D4F5oTaesxl0I8REPwZLQ/SGdkO/rFtl5fLVrLHaj" +
            "+Gbjh0F7cm/Hwu2zGSDAQkMokUgcF4/H1wFAIpE4PBaLHRgMS4C5Qg10ufkmeLwseeIY6HBSH4DWRTqGBOAWNso3uN7/LtJNfut8xj0TSarFVDX1XDChiwoc" +
            "Qx7CVC2rbATrYx6CNQKgh5/3obQ8pIWIagCPusZjE5PnlxZ4TgDgNujK2gABAswSWlpaapzuF42NjXUrVqyoX7NmTW0wMvsu5qtMw37QjW7j0MrWbdCCmbnI" +
            "hFuCPAqd1P4Q9r2WKvlCIa3qXc/n24L2ZoEJUx2m6iCNZNhWMarpVwL4KLQn8nUFbsNbkNDtIlU3Adi+yM7lKICPQLc+qoHOpfsggPdDh3J/mOW79dCVowcw" +
            "UdsGLWlSiaDJc4AAZV/Y1tbWrhJC1AghLACwLGtSSknJZJJaW1uXCCH2jI6O1gohPpZIJN5l2/YgLyz32jApJbn/Ov/v6+uzob3QqWCoA4JVCOqg27m8B+kc" +
            "n+/Dv6lvA7Q20jH82XomB89Bl/U76uL/8hCvxYZhlwfE0apyyEkldCHBTCU7j/J5uARaMf+WfL8opRQukngtdEhxNe//7xfpubwdwGugJUhW8vkT0FpwD/MY" +
            "1fCYN0NLaaxictWBdN9JQBeLXArg/6A14QIECFCmhW1NTU1XMpk0HMJUUVEhXURpMBQKmclkcsyyrE+FQqGqUChUb1mWTKVSqcnJSQAQoVDImJycJADCNE3D" +
            "qeRuaGhQUsrRoaGhLYvctgUoEJ9FOgTyEBvTj3g+sw5aHHEz0qXr3scItMdrDFMFKhcjnHDg7Uh7hU7jsXVLYBSCIwH8iB9nQgvC+qGZyZsC8F9o3aWOPH/j" +
            "/yEtS7AMwN+R9sg1LvJzmoBug+PMd5vn+oTrvBby+DoCCZMAARYSKBiC+Y/55ME6BDqkNMn7tY4nkRPiOhZaZuCiLAYdLm/NGqSrzhYznCT2XUjLVGyDDg3V" +
            "IK0Qni8uhfYqOj3x3ggdnnqXz2d3Mgn7DJ/fL/M5/h6T5OEsv+PuRWi4SNUuJhKLGRdDe24dCGRu7OxgN3R7qB3QSu6Hu77zPuhiku8Gt8R9HkY8Hm9QSh0E" +
            "4CAhxGoArUqpCN8fxqElQfqFEN22bW8hoi1SyoG+vr6xwGMybxCch4BgFYS1TAauhu6P9kvoCrYkr7CvZMI1AeBpNhYboRPhh6HDi4cCuAA6dwvQOUbvAfC2" +
            "RXyOk/w37DrnV7mI16FI52blwvnQEgG1njmUrZfdF/m3roQOUTVAeyrPBvBW6NZFuQhWEuncsBpMDXUtRpzgWsEm+ZqQ0DkZo0ymBnhxsokfDzKxTvJcOJyJ" +
            "8jrezuf5mrozuC3uW2hvb29MJpPriOgEAMcqpQ4H0EREIVeD9ekWXPcCTXFf0u54PL4RwEYhxIO2bd/b29vbH4xugLnEunXrQj09PWd7F5hSSpVKpe4fGBjo" +
            "DgiWRpVrpX0LdDLvG9kz0gnd4uMJ6ObO29iQ+OFrTAJO4tcHFEAg9kVsdBllRzj0El6tmgAOgs5fyyUceiiAH2N6RecO6N6ODTzJ+5FOvmxkY/5haNmHl0Dn" +
            "Tz0OLXz6F+jGww9lIVjgVbVD4pbw/i5Wz6SJdC9Bhxj9DNrzm+TzavE5sLKQ7oegCw/+AR1yrEM65PtCcOsuzCvU2Ni4JhQKbe3r6xudLzvV2tp6KIC3p1Kp" +
            "lwoh4kRkuIgTlFJ7n2eCECLEC5o1RLTG+R4RdScSibtTqdRfAfy9v7+/dw6IY6VSqsm27ZW2bS8zDCPK96Fa27bDTCBtIkoqpSaUUrtM0xwgou22bW9OpVKd" +
            "AwMDw8H0LRiCH7m8aBSNRiOhUEh2dnbOSDFNT09PnZTyBCJ6wrUwIO46EniwXGjjv86Fei8TrIegQ4P5YhOA37oIluPxWKwE6w88fkt5XH7FY/EEk54mAPtD" +
            "FwNkQj20ZzHm87890JWCZzP5eoxJ7oHQ1W210E2mnfPbw/9/DtpL+XvoVjDP+FzEYKJwKNIhsQEs7rBviEmmg6dQfEXl0wD+B8D1vMBZBR26fTkTtgD5raJF" +
            "T0/Pi4UQf4N/Qc7s3kjb2g6zbfudAC6DS4YlF5nKBff3iShBRK8KhUKvUkr1xOPx24QQ13Z1dd2FmQtfGYlEYpVlWScLIV5k2/aRRLSfEKLKMIyQs4+GYcA0" +
            "TbjIoEMWYds2pJRSCDEeDof74vH4egCPWJZ1v2ma/+np6RmbyXOzbNmyhlQqdapSqtowjG4p5aaenp7txY5ZIpF4JREdLaXsBzBARHaW82cSUasQohnAjZ2d" +
            "nfcU+nvRaPQYwzCuUkqFWUYnK79QSrVJKScSicQ3u7u7f17u8dSnUjzQ3d39x/m6Gp5vBMupaNvCf2NFbKsTOmQioPO1FnNC4FboRPZfQnvzXs/eoW7osFst" +
            "dB5WNoL1MQDHu14/ynPnUDbKq1z/O5kfblzOfy0Af+Xnt/D7v2PPybmYKhHheMEqAHwOaS2zXyLIqytnQvofoQsKvsSvX8qerUAnq7AbfVgpNaf301gs1gHg" +
            "47Ztv5KIakslVPkSLiKKE9EblVKvSyQSNyul3t/T07OtjKQknkwmLwBwiZTyOCFEDRFBCDGFQDn75PXQeV8TkQBQLYRYAV2B/nLTNJNKqWei0egfAfymr6/v" +
            "qZkYM9u2P0ZEH+B9tohoOB6PX9XT0/OdQrfV0tJyglLq50QUEULkJNHOZ3g/DuGFrVXgPH+TaZrn+oWUs/2ubdtX8OLeV1qiqamptqqqao1Saor4MRFJKWUt" +
            "EZ1sWVYfEQ0JIfqYyEvep3yvu1AsFnspgKOEEFVKqR7DMDp5sT9m27YF4ADLsnaEQqFKKWWPaZpJ27a72Vs2zpxC5kuI55pgRQG8mI3oIdDhja4yGJNu6DBI" +
            "hXMSFjn+wUb0aujyfhs6B8cZ2zVZvvsSAP/ren0rgCugKwS/Bi0BAOgqv/8wmTsAOi/uJ+wluZi9Ltdhao7Pzbxfn4UOBX/J9T/L5T07gZ+vh5YVWMywoMPo" +
            "DlYx0V0GXVTQxf+fQP46Od8EcCq0FxIAPgDtWRwKLp38kMdqfkbR3t5+jGVZ1xDRQfmE/maIbJlKqUuFEL+FTuMoCfX19SsikcgVqVTqNUS01E0gMh2jQ7py" +
            "eeB8PHJhIjoUwKG2bb87Go3eZNv2t3fu3Ploucaovr5+iW3bl7m8ayYRNUB3VygYQojDiSiS77n2fM4t21MIGjKNZ7bfJSL3vcirWYlIJPI+27Y/opTyMjdF" +
            "RIZSKmQYhnPeH29vbz+u0LBja2vrBwF8XggBIgIRQUo5BOAhpdSRAAaJ6KFwOLxWSjkshBiwLAtCiE6l1J5YLHafYRi1lmVV27b93507dz6OHP2N55JgvQnA" +
            "J6BFRYF0mbmTONnOf/uK2PZONi4V0Llai7XJsxu/YcO5EjoMu8zl2VvuN+n5YvoG0gmEP4UON47weTkfaeV3xxj/gg2+szIAgJ/zXEv67Nc3oCtDP8AEzPFg" +
            "+lXFXQtgcJGfxxS05IXjJfw4gE/yeKWgQ3u7oT2Xj0N7gh8G8CR0LpvfTSkJLaHxIibCawCcw3MmwDxHLBZ7mZTye0KIGJOFOdkPpRSklINKqYdL2U5jY2Nd" +
            "KBR6JxH9rxAi7jLS2ZLxywbDMOoAXC6EeFlLS8uPlVJf27lzZ0+p262oqDiSiBJuksjHs6XI/VREVOzxq1WrVmHTpsIi2kKIrhJ+EwBQW1vbODw8vMe9AFRK" +
            "xYUQFXkQNSil/tLZ2VlQJXk0Gl0O4H3O/HHtfz0RneE40pRSywDs9Qg6pA7A3UR0gVJqhRBCCiF6EonEFsuyei3L6uUcsB72im3r7+8fmUuC9R42rIIH+bMA" +
            "XgsdBtrFnzmW/z5exPZHXKSqB0E+Cdjo3sREJsnep7dDhwiXQSeje8fpU67V1VfYmLtXPLaPl2MA0yvRZAZy5RDrr0Dnh70ZWtIBSMsy7GHyEIJOxg6gXe1v" +
            "YHLrLjqI8KOOz+lJLlI2xOR1Pd/Q+wA8wp4Giz1fj0J7LAFdVHI8X6dbgiGft+Tq9UKIHyC3TMdsePEgpby3v7+/aO9VPB4/ke9Nx7rJ1ByRxtpQKPQ+27bP" +
            "SSQSH+ru7v5Tids7RghheMmJlHLBdKUgonEnl61YLFmyJLJ06VLasGFKAXkhG6xCgTlrpmkeZNt2JJdnj4gifqRdCHGKhxTXEtH+pmnCMAxIKbcBeIqIliil" +
            "lsTj8R8mEonvz0Wz1xdBVz4JlxH/KnSy9W5eYddD54KMQLdZKRTuGOkggqa2Dm5kY9sBHc67jt9f6nODPhs6Sd1m78aHUb5CgTUA3u0iUbcxwXIMuYG0Z3O7" +
            "y+sShHs1upiY5osQdEj3cCaxn4XOe3sAuuH309BFBie6vtMOHRq+EWnZkwWHdevWhVatWhWZhZ+Ssx0mjMfj64jom/OBXDkkyDTNv6C4hG1aunTplUT0ZyHE" +
            "sXPlhfMeD3sxDgTwh3g8/rkS59LBPsbdEkJ0LpTrSQhhWpZVkger1OtEKXX02rVrw4V8x7bt/Q3DqCp2XvmFpF05iDBNc5lpmucYhnGcYRgHEtHXu7q6XjXb" +
            "xENA6yE5Gkx3Q2tcVfFNYhQ6TPhKXoH/FVqxvVBUIK2V9Gro0FJ1YJfxCIB7oMOBVyAdfq3zGNFWPi8h6H53Xy3mOsryv49CV6u9zeWlehXSLVvqoSsbAS1o" +
            "WsXk7vbgFALQBQHeBuZj7KXayaR0K7Q3cTLHddLI574F/o24j4CuKlyQ6OnpuWTPnj0/Qn7e+lL01WaVXC1btqyBiL4vhJg3XQ2klMOhUOjvhX6vvb29srW1" +
            "9TtKqW8AqJvt/LE8ERZCfHxsbOzX0Wi0tdAvd3R0VDj5cR5MYgH1VZVS7pkh8kv5bpeIluzatcsscONKSjk+U3PLW1DBToKLZjtE2Aqd1O7gt+xRiSAtItrO" +
            "JCyFdJuXQrAEOrer2mVEXg2d4H3fIjfMKejw3WnQ1TO/Zq9QBROap3lifBFa+PWT0AnQmVDH3qiDoL1iUR5/J6SX5McufvRBFyA4ifHrMhiow10Ewvn7TSbk" +
            "AfTiw40boEOr/XzDdjy4lXyeD+DrKsJ/V0Ln3S3h82R6CMijfC6dyt5DF+pAjY2NrTZNc2m2+0hLS0uNZVkfMAzjFDZ2zxDRbiHEViHEnlAotGnbtm09OVb2" +
            "wrZto7GxsY6IVGVlpdXZ2Wkh3bqorJiYmPhwKBQ6Zl7dXFKpv/X09Gwt5DvRaLQ6lUr90DTN10g5vx3UHB56mWEYrbFY7LW9vb1bCzhfdUS0zMcDMhwOh3cs" +
            "lOtppvSliCglpZxWFVpGnGgYRvVszjEhxNLZJlhLkdZlsZHWjLHYKJjQvQfXQOeZFKrTcQSA7yBddeZgHEFFlNez5PSwG2cyeiS0dILBZOvfmFrV52bmZ7DH" +
            "6SVIFyMUg0zihGfw76Sgw5h3QGs1BSFCXk17Xv8bOondi2FoIdgHfTw1ldBh+RbonBcnX+uv7LH6KHTOnUNyCQuzPUe7EOIhZMnxME3zjFAodJVt2zAMA65E" +
            "WGlZlg1gT1tb2z+TyeTH+vv7n/d+f/369UgkEkkhxMGRSORWIhK2be9OJBJDAHYrpYaIaMj1dxcR9RPRDgCdRDRQSEVUe3v70VLKd9q2nTHxew6wg4g+Usg1" +
            "umrVqsjo6Oj3hRCvmadeq0wk60QhxC/b29sv7uzszKvoxjCMNtu2qzykArZtdyJo/QUAG/Odx0qpnp6enrzzqlntvWUuKmtnm2ClPIb6FGhB0RR0vtUB7A3p" +
            "hG7nQky6DH7uqMdKz6RcAl2V+BGke+R5DfmWYA4DAO5iL8dyaBkFJ0x8GrTeVBJan8oJy7nP19HQOXMvZiPdwx6xTvZO7YDOo3MqQg2XMa+GrkpcCl3QYEBr" +
            "WnlRC+Blju2CzhkK+m5NXzBkuq7yvQ5T0KHZTuj8LOf9L0OH6tfzuBOfQ4HZrcaN8Fws5dwLwzAaDcO4LceN8CCvjhATF2GaplBKNRHRK4jov9D5o9MgpVRK" +
            "qSohRAJAhVtzKEM7GiWldNocbU0kEk/atv0AEd3Z29u7IZuttizrk0KIGpfBL5tBcP91jUMu7wOklA/6kc9sGBkZ+YxhGK9fKOTKQ7JOVkp9b+3atZdv2LAh" +
            "mcd3OpwEas+86Ny6deuiK8KqrKz0nvRlLp2yXF+fcO5Htm2Ph0KhrPe/vr4+Uym1ZDYXIvxb22abYL3ARnk5v/4gdDL1DjbAzgQcAfBpJk41rv85iuyT0KXq" +
            "m9g4nMXELBOeRubWOosN9zEZfSfS7YkOh1ZKP4EJmF/eWxV0aOn3bIS3Qef7jKOw5PdK6FY9m/gcenExgNX8/HcBufLFoM8Np1jUIy3mu4G9YeA5MAkdPh7H" +
            "7HsPk2U49xWmaVZHIpFsWkYhAOdkkwFwvRfLckO1hBAHOPewPEgDscGNENGhSqlDTdN8tVJqmFXRP97V1fWc90stLS3HATjbCXW4iVyRRgBSynEAO5VSdiqV" +
            "grNtIjJM06w2DKNWCBHK4TF7tpDfTiQSb1BKvV9KWTaC6DqeaYS2VGkBP5IlhHjl0NDQE9Btv7JCSrlMCEE++7y9hHm+IO+NRKSGhoYqE4nEWw3DuG1sbGwH" +
            "gMPzmQd8nZ4dj8e/BJ3icqJSqjkej6+YnJz82eDg4LS+uOFwODw5OVkxW0Se91FJKTtnm2ANQfez+xyvjMOYmofj4AB+ZMNRWf7Xj3R+CdiYB+GlNH4Nnbcj" +
            "oFva3McE6uPQiu5+K6ph6LBtqUhBi4r+x4cY1CLd1LuLCVaA6egqI8EykPZiPuraVief8wpo7+Rs38xL/r1oNFpj2/aAaZoZ++S1trYeCM4JdJOVDBVDMWQO" +
            "lSq+nxXMFjyeo1ohxMullEsTicQXvS1AhBCXGoYRKtZYuAiNAvCAlPJGIcQdVVVVm3ft2qXc48A93SqklGullOcT0enQRRFNRFTl7LNSaicR3ZjvPrS0tJyo" +
            "lPomyiwT5ArtOv04TcMwjJnKu+Htfjwejz/c09OTK7l/qd/3lVKdJfx+lWEYC+7mNTExIScnJyNCiE/atv2JSCQyqZQqpFLZIKL3KqXeQUSTSql7DcM4PxQK" +
            "DUFrLk6BZVltUsqlBRB5C1o0NwlACSEifterm8x756Ft27uklP+cCx2s30KH8mpnaPt/gG5++2sXwQqa1/p7CMBE51roir7ToOUxbpjB37WQlofw4r3sTQOA" +
            "H/oQiQDpBUMS6VysUhqpTiItjbLF9f4YdGi9BcVV8s45QqFQlIge3bRpU8YQjGmaZxFRZS7CwqvS2Lp168z169d7QxKKS89by7Hf/FsvAnB9S0vLCf39/Y8B" +
            "uhItmUyeWCoJUUo9A+DjPT09f0JmfToHe6AjDHe1t7dXVlRUhIaHh5cZhnEWdB/LZinl5UKIAxOJREd3d3dWcdpVq1a1jI6Ofo/1gsrivWKDthPA36WU9xLR" +
            "JsMwhmzbrrdt+0BoLb92pdRhAKKO2nupv899D6ts2/5GIpE4tbu7eyDzLlKH3/dLIVgAKsvpAZxtLxYv5jrc5LgACCKqADBMRCn2KO7y+6Bt2zHkWSHM18eD" +
            "SqlriehJIpK2bb+UiE4FsIuIlgCIK6Uaob3PYV6IeFv8PENEc0Kw1kKH/AagwxEreWUYcq2mnTwrCZ33YSOdlG1Bh5nqXKvFMehE3h8wwToaaW0YFRjqnPgy" +
            "dN5TC3Ry8z+RFnydLZwKHTIGdCPq7wenJSOeh67GXM6v+0tZUPL1EcPUooNJaKmHQ+CfQD/vwQ1178jhvTu7gE3Gtm3bFoF/zptiolW2UBQRVZmm+V7oPETb" +
            "MIwI39yL3qYQ4oVQKHTRli1bNhb6XU7EH+f58OSyZctuSqVSid7e3vsSicR1AC6Nx+PP9vT0ZAzJjo6OfloIcWg5yBXnfg0C+KGU8ie9vb1+CwHHs2S0t7fH" +
            "pJRn2bb9RrDmWyn7wL8P0zQPllJ+FFrE2Q9hTK/8BRGlDMMoWqLBsiwZDocX8n2sXMyQ+JrYmcHTFyUis4D7xt09PT0/cr314Nq1a8MbNmyw1q5da/b19UWE" +
            "ENXhcDhq23YcgFBKrSWikJQSQgg7lUrdvHPnztG5IFjLkW7C/GnovI8a6FyqGp6MtmtlPcIEyiFZCjpZ+jD+zh4AT0HnADi5QC1Iu58tXoEFyIwXmJx+Erqa" +
            "8EcA3oLZq7xcDZ1wX8sG/4NMwANk9ip8FTrh+j4AD5VIsJ6GDtW721JJ6By5FzHhbeBrMbVQBml0dDTE3hr/G9Hy5auSyeQxBRAW5x414kOuIrx4zMs2KqVs" +
            "b9JzBhwXj8cjPT09Y6WOB5O/64shV37Ytm3bZqS9mxNCiIht22+F7hAxDW1tbS9WSr25HASUj+XvlmV9sL+/P59uH3ZnZ2cXgGsAXNfY2HhBOBz+GBEdUaJo" +
            "puOJelsikfhVd3f3f7yfWbFiRcXo6KhfiGpCSlmsByskhBhfiDcvpRSFQiHbsqyRMi5IlBDCzrCoiPLv5rNvCkBbU1NT7cDAwLDzvlPIwH+T0OkTvUh3mvmL" +
            "3/bmgmA5ocFqAK+HVoseRWE9B4eQvSqwwsWOLQQSDfngq9DJ52sBXAqda/GeWfBerIIO5650vXcRtChqQLKmowE6X+4XvDrvxPQQoaNrZfDfKmiPbx1ffyZf" +
            "H+PsCdvAz73Va/8AcAF0CPkwAI9Bh5KfWwgDZVnWMyMjIxmLWyYnJ88UQtTke4MnoggRtSKDvIhSSuSxDSilfiql/JlhGD8nogNyNCduNgwjgbSkTSnelq5Q" +
            "KPTTGTScAHCm1zgBQGtr66uUUh8upDlxjmP5nZTyTf39/cUULyUHBwdviMfjd0kpv05Ery/1uImoRin1AegK6SkHODExEQMwJSQqpUQymdxdwj2OAMgZ1I2a" +
            "UUgpHVWAcsFGhu4WSqlYgflXdeXaqbkgWO4jvYwN+7Yy/4bpWYkvSKY/y4jz6vwJ6LDQS9iAO21VrDL/XjMTuQ8h3RbHZnL8dugQ5ceC0zIFR0LrgTnhvBd4" +
            "8eB4lQTSvQjrXY8KD+Ei17UxySuySegq0s1sIC6Fbo/kbu/xYmj5lNdhAVQwjYyMZAydXnXVVeJHP/rROYUYe863iGN69atSSlUQ0X55GuRH+/r6/h2Pxz8G" +
            "XZWbMVNZCNFo2/Yl0GH8UrGjpqZmxtqyMPFJENFq6IIJAMDatWvDu3fvfr9S6rBSCQH/xj9CodDbt23bVlJleE9Pz04AVyQSiRQRvbkMxO/Ctra2Q7u6uh73" +
            "kIkVnC/kJRmdu3fvLqZARfDvWQvxJkZEyrZtQURVZazsMy3LqigDwUoBeD4cDpdFkmYuCJZ7x1v4Rv6NchNk9/jOADnY19DKRDcK3aboLdBSDjEA3wNwPnT4" +
            "8NEiDWuIjf5qpCUhTsPUvIR/QleOOurhH+TvfIG9LAGA1yDdQqjO9bxYODplDn4G7cUEn3M/nMXzpHchD+TPfvazDgDHeQ2+Kwm8GWl9sL3jZRhGLIPRMHiB" +
            "ko+3Yzcb2GeFEEkiqsxhkFYCwO7du1UkUnwrPCKq4RYjyZkYU076jiil1rgJlnPfL4e3xbbt5wG8Zdu2beXKEU3W1tZeOTw8vJq1rUoZ32op5auRDhs52M/r" +
            "rSEiCCG2F3kuxNq1a9HX1ydLmQ9zCU4MD0MnqdcWM+58rVYACEspN0kpN2Qgo9ECNltJRIfxvfWxhUiwvHWNr2QjXk6xNUdDh1yGZC5wKLRCdjuTvE3Q6vTz" +
            "paoxAuBCAO9jT0WIH2+GbgT8KSZB57B3407e/3uhmwMPZ9l2A3vBToQugz+A3/NmZT7Pq/MQgG975uY7AZzJJOtXWED5PzMAUQKhSvH8czTkJvh5BXT4sNp1" +
            "jZzvOi+PQ+d3nQbgdL6eGqDDyAuaYKVSqdOgpVz8bv4/B3CxEKLZK7oppcykhaXyXHzYSqkh9k4tYWKWCyV74Pk4llmWdSRmqGWYSyahzf3+4ODgSiHEgaVo" +
            "djG5sqSUH+rv799azv3euHHjcCwWez8R3QGgtpSGwER0XjQa/X99fX2jrvf3cyoXPSjKmxiPx8MbNmyYTCQSVG59r9lAVVUVjYyMjBHRjUKIfymlLoWuXhf5" +
            "zjMpZY9S6kdCiFrbtuNKqR/19/d7cyPR0dERTiaThRAsUkq1A/hkLBa7j4gahRAPEtHw2NjYY+FwuME0Tauzs7MHackWOZ8IlpexHwHgWBTeFicbRthTZiKd" +
            "UD+bOBA6lPJSpMU8HewEcCuAh5mkPAcdDpstIdQQtCbLedA9Go+Cbi+0gg3tIXwufgotOvoJ6Fy5OiZjF7KR7mKG/yx0/7YhHutGaNHXF0PnV027T0LnHTwI" +
            "4M8AboKugvudhwjvhG7lspo9K69lIvYPLE7x0UpMzVO7HVptvRnp0F8S6bZQu5HuAek8dkMnyDsFIwI6J+tg6HD96/k9C1qP7Fb+rQM8i5X4Ah9LAeBCP6Nn" +
            "WVZ/OBy+wbKsMzIQiFiWbea0zKzRNMIerCWGYZh5fGc3ACxZsoTGx4vnWkQUMU3zq4lE4hXd3d1lbzDsjKUQIub53TNRoiwPj/2t/f39N8/EhOjt7X0kFotd" +
            "YxjGewohLF4CrpRaTURr+f4OAGQYxn5eIsTPiyJYoVAoAmAsA2mb97BtWyxbtmxy/fr17wSAVatW/X50dPRmIcTZ+RwPV46+oqen576Ghob6SCRyel9f301+" +
            "n+XK21iBc20tn8OXcQGDJaUcqaio6AXQJqUcjcfjjwKQyWSyRymlhBC3KKXu9eYezgXBepYZn3Dtw7llJli72Eg4yb51Zdw2YWoOixcnQ4udZcrHaAbwRn5Y" +
            "0Il53dCVXM+4Hpv5RjyR5z45ZNJAOvRTzb/XzqRqFXS12GHQuTk2dCL7U9DFBgBwHHsUHS/GG6HzRC6Bbm20jD1fK/iRC7uhc+zWs0fkCejE+X4XUVoJ3X/Q" +
            "jU9Ah6Mu5tenQUs5/AU6J+yfWFy5dRFM1Vm6Djr5vFQM8Y3+Np7Pb+K5dBQTLBNpOQgHC7o2PJFIvEgpdUaGm/nt27dv3xyLxfZkuPn63aylUqrWq4WTyb5Y" +
            "ljUKAKZptkGXeOe64Q95iFzRBEgI8SKl1F+XLVt2VU1Nza35tHkpggzVee5Nx5fiaWEjlyKi/8MMCkYLIa6WUl7OWkfFEsywYRhHOgSro6MjkkwmV/h5xQzD" +
            "6CxueEkx0ViQCe4AMD4+vnfHN23aNBmPx5/P8+ChlLqvp6fnPgA49NBDR1944YU7Ms2L0dHRBsMwagqde57Pm0S0xNFugxYDPhcAXDIZb5FS/oDtqJxLgvU4" +
            "r6Ldk/gsaMmGcjW97IMOi1Qw0WgqYVtroUNdB0HHcit53Gz2Oo0ySRrn33w10nlEueCQvzpMVa6fhA6/bWXi9TR7urbz7y5jctMMncfWxNuoZo9ZLT93Qn4V" +
            "Pqvrx6DznP4BLRjozIXT2UPR4/rsX/hRxx7H4/nvIQASbPyNDPPpx+zNy0aGXuGZD4PQjadvYo/YKS7vyUuhw1j/YQLwN+ik43J6AOdjY+MGpFtJKcxMZez9" +
            "TLDg8lJ55yaw8NtOvVII4VfNpgD8Sd9f1aifAWOCZWJ6Xmc18tT1MQwj1NTUVCulPD6fsJmUcgcbC0sIsYeIYqWQFSI6yLKsG3bt2vWvRCJxI4B/KKWeLYcU" +
            "BI/RXm9VR0dHxLKs/Uv1tNi2/Whzc/ODvb0zF5nu7u5+Nh6P/4uIzillfIUQexckExMTdUKIZT7bS0YikS1F/IRRxnvcfALlO74AjorH48t6enq23X333Ray" +
            "azZGlVKRchBRHw+k+/4gDMN4Uzwev72np+eWuSRY/QA2QocFHRzIRObRMv3GHjZAtXziGovYxn4A/h90jphzQ93FZCrFLLUuD/fjAIDfsJfgAPbUNLIXQGTx" +
            "VkSYQK3zEC+F4kOeKR7jn/M+7eb33aG8KBOeb2UY17v54RiVRh6DaugS/ld6vvMa6CKGTASrHrq5tBv3QWuXSQAv5315lediPJIfH2Fv37+h84UeZC9pLhJQ" +
            "yyR1LXtoEnwsDoEeY5K7k4nuE+yFcxYBMSaYFTwvtkDnJc1UQUWt6+a6N8xUZrgrBh0pBkdvDq7f3r1QmVVTU1OtUuocvxuuUqpfSnmXw2sybCIejUYjfX19" +
            "VjEGgogqieiWSCQyoZRqz2TIXeX8v1dK3QQAfX19o/F4/B8osbjBFco7DsBxUspxInohkUj8Syn1bwD39vT0bCp2Lrv1vZRSDUqpjhI9S7Bt+66Z8LZ5h0ZK" +
            "+bAQ4pxSxpaVwx0yvRKe8Cj3c9w4OTn5dLZtrVu3LrR169ZDdu7c+Thfd1i7dq1IJpMle/GIyEilUlTK/JlDSKXUeJ5zJ0ZEodnYKa4UfR+Av4JToeYqB2uD" +
            "h2BFoHN2Hi3jb/RBh8ZQhAfrAAA3A1gD3drnN9C6THv4ppNij9ZHoBXQM53AbiYID7jea2EPVCs/d/91P1/C2yWkVekjRYzDHvbw3M/eqn9jakGBwNTcHkD3" +
            "CvwNcmuTOR48J59jB4/d4Z7jXYrMSdGX8Di78UeXgeuHzr+6F1plfqkPGT2QH29gIrcVOiH/WujeinCRotPYY3oCk6qKAsbyEWjZiiOhE/CjPH4pJmT/Yc9b" +
            "PmNXKEIuQi5R/kqwkIvMJ6Hz7wAdKjQ9JH87FiiI6HAiWu41Ehx6uLu/v79Xv6S6DN6fFiFEZYlevLhn9evn5YKUMgXgy+6EaQC32Lb9NiFEyZ4M1yq8knNO" +
            "1rJcwUg8Hn8IwN+I6Pbu7u4nMLX6O9d2HSkQlUqlVhJRTYn7qUzT/M+sWG4p/8tik0WRDyEEiKiZr1UJ4ECW9/B+9AG/pGw3+vr6WoUQr4Srmm10dLSqubl5" +
            "tAzn3ijyeybPzbm8hlOGYdh5no8Y0krvs4Gajo4OsXXr1jnzYAH+nddPAvBNlCfGnvQYuPYCvlsNrSq+Alrvx69v3uuhG1a7jb33olRsjB/w8eBl0ucR7Nly" +
            "8qeWMNl5R44LPsk3/C7ovKnn2Uu4gT0RA1lWoxUuD9YI/+4qJjPvLXDcw+zJOdxjuP+HjbKXZFUxUXGjE+nkargIxdW8Mvgf6DBspnNaiXSz8MuhKxBvg9bW" +
            "uhTTK8csl/EQmKoT5T2245HOS/L+L8yLhBfzMX0aWkC1XPDeEMt9x6hyEe1e6DxA+JDfPZgaPl5QCIVCJxGR6b3hSikhpbzH5Y3KtGiqUEq1wtOWI89qwHz5" +
            "xFAymbxfSvmrHTt2TFl0Wpb1gGEYm3zOS1nIlmMkhBAvAfASKeWnE4nEPUT0aynlX1g7KpcB3EuweD9DJe7bhFLqidmYH0qpF6SUk4ZhVBQrHQCgae3atSZ7" +
            "3DKdp5wEbmJiosowjKTXJq5fv77ka5+IKicmJgqes44w71wKnBJRqrq6Oq+Kctu2W2a5IfZwKpU6wCHFc0WwNvkQknXQ4aJy6JtI6JDOufz6GDaA+az6L2fv" +
            "xsd9yFUVgC8CeLfn/UfZO5JwvbcDwI1F7PcEP4bZqJ7vczGOQOeyPQydn7WBx3QPe3AKuQCbXETx79DSEiuZyPyLPXj54H8BfAY6V8iLN0LnbF3BXiAHr2Jv" +
            "kBt/QObWRlugxS//D1ph/KVMepZkuGFVMRF+A3Re153QCffbmeQ61XbjLrK5hD1Ty/nmeBSTOecqzeeaWc3es/2g29mUA0nXeXWIeDnR6iKfzzBhNzA9HLUN" +
            "C7e4QCiljs1w054UQjiLIamUGsoQRowIIeLwqN4rperKVNVlKaXe09vbez18ZEn6+/tH2trafg/gEzO5Kvd4t86C9vq+EI/Hfwngmp6enmzi0OQyyPuXmoxN" +
            "RP3JZHJWvKZCiC4hxATrKxU7dkv27Nlj8PO1fscupcy5/Z07dz4fjUa/6LPIsspwbutSqZRRxHdj7KWbK3IFpVRyz549+XqwJmZ5F7ebprmXZ8wVwerkm4fb" +
            "SEShw27l0mi5H+lqxdVM3nI1xa1kb9FmpCvp9q7qoBO2vTlGf2Iy9k/P+y+g9FyVd4K7jbvwALRO1WaUJ0x0MNICiY+wt+eHfG6+w57Au7J8vx7Al+Dff2wj" +
            "G+oj2av1JyZuN/H3rvR8fhRakiEXengffwwdbjmKH0fw8cQwNZz6N/6tYnS06qCrF3+KdC6Scnl4DszijfwMdLjyujKcpwnXSlawp7GcaHTdDzr5t+oxXWpj" +
            "C2ZIqHKm0dDQUAvAt/ecUmpbQ0PDsz09e51zqQw3eEMpFfMhFPUFraQ4xOKT5B4SQvxfPB6/TEr5rr6+vmmaealU6meGYbyV2/bMhlfHOfb9iOgqKeWbE4nE" +
            "T4QQ3+ns7BzM4UFoKFW5XSm1o6amJjUwMPOds1Kp1ITbQBa7wK+rq7OXLVvWkEqlfOcbEeWTrS894eFyspqaqqqq2sHBwT0FfCecrbXTLMIo4DqTM+3Bcie8" +
            "K6XWb9u2bYPbCMwFujBdWDQEnVBbTi/ZhMuT0ZLHd9YxybseU6u0Ktige8nVb6DDVTsxPZenssQLogY6pOU1sh9k414uI3ekax7sgG6Geie/boEW+Dwiw3cP" +
            "YLL0dh9vy1+gKxI/6DrXUSZQJzJJPMjzvVswvQ1JLo9fF3/vk+zVOtZFfhw8juJFSvdA54T9zHOjc+RFXsn/n8hwI/gsClMSzoQh18pVZPAUloIq141rwOXV" +
            "qvNZHC1IHbJQKHQMe5/8jPhTGzZsGHG992QWg+8lWEa+pf1MNnLNxQYhxLlEdF1dXd20Ap0dO3ZsBvCFuTB0HBpqJ6JPSylvi8ViR+XwIJTcGgeAFQqF1Cwe" +
            "o12ih6Z/w4YNyWQyeaifrAdv/4E8t7XXCdLS0lLhuc+UMiYRy7IK0rNrbW1tBzCnBIvDkzHDMPK5/4WUUnmr8yulUgD28N9hABYXJEx7ZNivLinlHu8qey7g" +
            "hLK8WF3G3xhwkRAD+QndOXIAt3ve/wwTKTd+yyRhmG+YXsK4CqXlSRyE6fpDD0InqZcLAjr3DdB5SC+wEX8Xe14AHfb0a4Z6LnRO1IsznN9O6KrCiz1ksJ4J" +
            "7Ec935lkr2EpV6/k/TrEM2bXl2Gs7sTURN+VSBdBXMTj8Fef7y2HLnQoFcOYWjnYXOZr0n0vGHOde28osh8LE4YQ4l2cH+TnaRmNx+NVSGvn2VmM/hSjecop" +
            "p+TtXZBSXiOlPF0pdTsrUmc0JEKI4ysrKz/q9/9EIvF9pdSv5tLQEdHRQohb4/H4WUqpZIaxssoQTqodHR2dlUQaIUS1UqqqlCRupVQvABiGUZNhXkwS0TO5" +
            "ttPc3HxES0vLa/euWpNJc+vWrZZrbIvul0dEYe4ZWcjYnOlX/FHwTVpKkUwmqYR9N6WUOQsnotFomIiOzJfIE9EmAB8WQpwtpTwEwDlSyg8rpd4F4AdSyv9I" +
            "KZ+TUj7H98gRvg6kYRjjtm3/bGJi4g5fdjzLsNlgeF3cK5GuvigVlsdY5zLcBB1m2gUthOngEkwPZd0C4K0uQ7SHPWbuasVq6GbFr0VxMfNDMT05dD0KqObJ" +
            "A/sBeBE/3+067g1MHD7Er9s843Qle2a8KvX/ghYtPR067yrE++sln34J6jdiasVfMYizJ0u4SNsnUB5Jg+d4UVDjIiTnQocfFRO5S6AlMF7h+e572ctVSlPz" +
            "FJMbJ88vVuZrctJ1jUjXeHrn4E4sQCQSiVOllOdkCA/CNM2XE9Hh8Xi8l4hIKXVYJmLgJVgjIyOU771UKfVUb2/vPW1tbbtt2z5BCFGdw6hd3tbW9q2urq4p" +
            "opTr169PrVix4p0TExPVRHTRXHmzeB7+ioj6fO6nkFL2l9Iihw1YVEpZ7brfzhgqKiqW2bZdWeK49PJfIwPBqgTwydbW1k+xNzIT3u26Z4glS5ZgaGjIbRsn" +
            "SthHgo5M5LX4XLVqVWRsbOwNJQzL3nFIpVLhEp07E5Zl7c71e6ZprlRK1RcwJt09PT0/cL21FbryXhut9vbKyclJA7oIpEkIYadSqeOFEAOhUOiFvr6+DV5b" +
            "P1cEK1P/nijf0MvRl9Ad8nBEQcEG8kJ+729IJ9VXQGsiPcmECdAhsi96jMwj0M2Q93iM052YKj0B6BDfjwDcUcT+xzJ45cqJS5HOHXnUYzwrfeZJPYCv8fF7" +
            "8TMmZDvZW9jA20jy93+YwdsFPjdfRemhpysxVUH/l5ieG1cs+nj83Sun03meOTf+cSZ452Cqx3QltJbXZSg+tOvIIzhh9A6UVxB1lK+JkOt8N/tctwNYeCDb" +
            "tt8ohAjlWNEfREQH5XEjjvG9xQaAoaEhgTwkVLjBbwt7N7ZbljWJHLl0rB69DD5tVTZv3jzU1NT0+kgk8nUiusJFemZ3cImaADT5VZb5EK9iUE9EB2AWvKeW" +
            "Za0Lh8NhKWXRY0lEm5lcWkKIaZIP3Oj4NUKI06PR6K1EtJElOf5dUVGxkYjGR0ZGQkKIs4jISXKXhmFMsZtCiCHbtouWlDAM48yOjo5Pbd26NSdRGx0dfa0Q" +
            "4pgS5teuMjlOoJQyhBBZiwTa29srbNs+O9/qXj4uam9vb8yUV9jZ2elE3UaQrojP6omcqxBhpv6AjSixpNdD1sIu49TJhu4v0EnH10Mnbx/r8jgthU4ed1jo" +
            "GzE1bLkDuhLObxX/K0xPajcwPbSYL/xuvOV0k1ewwXfwF493rNlj3FdAV/j5katnocOKzrgM88prI3TY8Tn25mXSb7kaWkOqFBwKHZLcez2gfBV8DnnytnPY" +
            "34c0PgudfO/FRdDFEMVCejxg+5XxWnE8UynP3Kv32Yfhhcau6uvr65EOhWe9yTqPHAY01t7evjd0Ojw8bDo5WNlyNTjs9wQb3ybDMMJ57JO0bTuj13pgYGC4" +
            "u7v7bUqpdymldvC29z7mGkqpLqVUSTvCQpHHzxJZPMFHpbuQ45VKqef4+U4mTtOINj+iQoi3ENFXDcP4PyHEXZOTk0+Pj4/fZ5rm75iMvzgWi722tbX1tOHh" +
            "4UqPd7MPReaW8rEdkkqlcnqlYrHYWmjR7VJivWMoX5sjFQ6Hsy5UU6mUANCaS+/LIdJCCEgpn+3s7CyrgPNcebDq4V91Y6B8lRKrXavKzewR+g2majQdCl0d" +
            "dhx7HCpcq6QQpubOWNDaRo9l+L0noXv2XeF5/wz25hQqP+F3Uy1n3s1qpCvgJjyeHvJ4ag6BrgA80MfrUQ0dFszlvn+QvTgf9ZzjJ6GbOJdK2D+BqQnZX0Q6" +
            "j6wsi1to6Y+XeK6ftzA5jbCHZ5K9WEsxPffqozwXf1HkPrgJ3gpoWYUdZTq+IaS7HzjXZp3PGIxggaG6uvooKWVbObR72Pi2chPZcd6+OTExsSSPbSsnCday" +
            "rCVEZOb6Ducw5ar0Ut3d3d9rbW29h4g+LYS4CHn0OJyVlbQQL0gpk6xyXQrOhvae2zO1ry0tLTEhxEtKHLcRpdQzAGCaZrdSagI+3k1nLkop91aSCiEiUsoo" +
            "gKgj+SGlvBjAxYZhpJRSX+OFqkPst1dUVIyhSMkWpZQgoq+2tbUdA6BLKTUJYIyIRgGM27Y9KqW0DMP4JBElSsxLexZl8Lbz9bJh27ZtWe97fX19Y/F4/Ol8" +
            "5h0vqmzex7JWSM+VB+tgTM/fAdItaMqBI1yG/AUAX/eQK4f5HwSdhyT58zZfEHFM1QAaRG5dq9t99r8NxVVH+nkK9isjAT3e5UXsgy6/nzLvXM8P8iFXNyFd" +
            "bbjJ879K6CbSV/PKx0n2/6NnxbUVOpet1LyeM9lD5OBu6GrIcuMen/N7Ms8VG9ob2sRk8+1wxe9dpP170LpcxeAZ1+/Xo7xFIeOuOdDq8WS5PVhjWHh4caZQ" +
            "Qb5VQh5UjY+P763uSyaTNVLKnMKUSinLIVhCiCWZEu69pDYUCuXVd3LHjh1P9PX1XSqlvEBKeb2UcvscCUJOOvPUMIztKFGuho/hRbFY7MiZ3GnTNF+qlIqW" +
            "EBoEgGf6+vq6AaCrq6vXtu37XUbcj4BO8ZY588/9Wf5fyEtwBgcHd0opN5d42DVE9EYi+oQQ4rNCiK8T0Q8A/MIwjBsMw7gJwLpSSCd7MO93v8XhzmK5yHhL" +
            "S0tlju8rIspbIkQp1c9N1ctaTDEXHiyCzv3x++3eMjHIiMvToKCT15e6Xn8VOg/LMfy17GEahU5QPouJgHuwW9gwZvO2PM6GqtrjlTsU2bWkfO+XPu+tZWI6" +
            "WoZzcLLr9UaP4VTsaUEGEvwlHsO/u7wfbhwDLQbq5Af8DxMOpwfj1UzK/uhDzoo51x9HOlw2zt6smRCYe5zHye3dW8Ln9zYmQG+EDj93QRc4/AZaRwsu0vIj" +
            "aImLbxTogXqaz30tH+8hnhtXKUixh+xE6PC64bMylihPfuRsIgTglEwGQil1j1LqJta3WktEcaVUjIj2R+b8qLBpmjHnGrEsq57bw+S8jwshLACQUtYLIfL5" +
            "zvjIyEgh17vq6+v7M4A/19bWNlVXV58ipXwVgPO4xY/bEzcjUEoNOgu0bdu2DbMnIVbKbxJRhRDi42w7yt7vs729vdKyrLeXgYw+6LJhlm3b77Vt+yHbtjuI" +
            "aHk4HF4uhGgGUOH0yHOEWDMppDvvGYbxsJfISin/LYQ4ssTzlW3cS24zo5TaWllZ+dDeiyccTvrIbgwUsK+nh0Khu9va2u5USllsEyvi8fg7169fn3Lte6yA" +
            "+VVpmua95faQzgXBaoFWJ/fDsyher8jrnTnMRSaWu/73C+iQjqPGPsoenE/yDXU/ADcA+AEb0u9CV70RtPL4t7IY7x1MNrw35qVFHMNWvpGYHm/Yfpha5VgM" +
            "GjwE6zGfifUrAG/C1DDRVuhE9t/xpG51eVPcmOCxuIE/+1topfdH+Mb7tSwErlC8HFp538E1KJ9YrZ9X0fJZOa1wnf9/QIcnr2LP6auhVd1P8xj9DzPJvx46" +
            "t+1p5Pbe9vC4OXP7iDIfn3NOokxcQz4Ea0GJjDY3N+8npTw8QyWblFJ+sbe39zb3+Wxvb4/Ytn2glPI2wzD89PNC3C7H8UIscQhWDmNl8HUDwzCa8/g8pJRD" +
            "4XC4KEIxPDw8MDw8fCOAGxOJxHFSynMB7M8J4yvYe1F2skVEjUhXg1tE9BgyF7gUYvwvaG5uftPOnTt/VO55YlnW5YZhHOn8XjFjopSSQogpUi07d+58Dlrm" +
            "BwDMpqamylAo1GiaZodSarlt2x0Altm2vdwwjP2UUkt5YSP11BIO+VJKqWneY9u2bzMM4+1UIDOcjfAxF3VgcnLyhs2bNw+53lfhcNi7A4UUQwiWXzjS1RR9" +
            "oq+v7yvuBbuUMpqrgtX5v1KqSim1Aukm9wuWYB0Bf9FPBR3aKRUCOjzllwC8DTqP6ptIh8eeBvB+aL2mHdBK7n/weCh+xgRrFZOtTF4XO4N3qZjcqefZG+Ou" +
            "RquEFkMtlWAdi3S5v8LU9jUOHuHV4luZQD0ALUGwxfW9PS5Ca7rIx3+gK/hOdhGHCR5zu4yrhHomKs7NpYs9azMFAf8QbdRDVm+GLqR4G5+rlzOpfJPnewfw" +
            "zfeD7OG8FlpLK1Mi+QSPrUOwjmIiVC6v0rMuAr4EPm53zGAOzAzd5M8iouoM5KVbCOH1CkiuFno0Go2uJ6KzfRpDExFFXTfyJXl6oyaUUp1tbW2rlVLvzMcm" +
            "EtHu2tpaq6+vtGK87u7uf4FlUNrb2yullEuJ6Fgp5WkAziCiRJm8VwDwong83uj0LVRK3QMtVVKqe4gMw/hCLBZ7tLe395FyzZFEIrG/UuqTpZIJpdSzk5OT" +
            "2RZ31sDAwDBf31uhUw722uJDDz00MjAwcLCUciWAnUR0iVLqEAAPK6We7Onp+bsPQbhDKfUEER3qzKf5kHvn7Idt23uI6Jd5jN+9nK9WUcA8mzIUUspWl202" +
            "3NdoHggR0Tej0ejviehftm0/p513ivr7+7cW6zWdC4J1EPzjrXuQzukpBW/O4iH7PHT46kLXeyvYUA1DN3f2iow6Ug6NbMw6kD2s5Te7ixFn2wFdCefNfVqH" +
            "4pOkHZzlOgfDGQgWoEOAf4erJN1j7B9jY38MdF/Am/h/Seiw4zug2+0kmbTuj/K2e7gcOp/PwTdR3sR2LzIVYXhd0TdC50f9iT1YTnujO9kDeIjn8zU8Z8+H" +
            "VrK/jr1+frpZDyOdw3UAezSfKdPxPcVkrYK9pd5zPjcNyEo7Xxdl0bO6p7u7eyDLTT/jdW7bdqvrc/XIL4ekioiuVUo1AdgvH0OolBrctGlTqpyDwgTyWX5c" +
            "29LSEjNN8xUA3imE2L8MBrqJ71v38uv7AGwnomWlbts0zSYp5U8TicT53d3dJfcnXLZsWYNlWT8WQiRK2TeuQvtdf3//SLZS/2zkq6enp0IIMdLX1/fr1tbW" +
            "FaZpVgshruzq6sooLt3f3z/S2tr6FQDXGoZB84VcucbkF319fTkdAt3d3U8mEol/E9EpxR6DUmrvNdje3h52X6N54kAi+hSA3YZhDCilmoUQIh6P/1sp9Vel" +
            "1LNCCEMpZRiG8TwRPWsYhsomczEXSe7LMrz/AkrTOYlAV3R9Hf6Jag8CeIg9HO7jdpJVr/IhV2BytdVFSBtyeDjK1SNunL0/XhyJ0srza5hgOXgcWl8pG+wM" +
            "RHKjw/7ZC+jer58AOJqJ1wn8uo/PTUcZxqcZOuzoPo4fz/DctTIQ6KU+19JXocOFtyLddPw66G4Bb4QWq93hM7aHAvgKz9ev+xDsf7k8VlVIC8WWA1v5Ggxn" +
            "IFgLimQ1NDS0IXPvQSCHRhoRdWX5X9T1fEmeERoioqMwVasNeezDjOot9Pf39/b09HxbCHGalLLkvplcHXmo85o9WTeXyysihDhUSvnbaDS6XynbisfjzbZt" +
            "/5yITi6VmKRSqUEiurYU21pfX59SSu1kcmLbtv3JbORq70p8x47fGIbxvVK0u8oNIoJt2w8lk8kv5ntvlVJeX67fr6iokABGi8ypW0JEK3nhVKuUOl0I8XXD" +
            "MG5RSt0E4A+WZf3LsqwHJicnH4jFYtdEo9HPt7S0XOrlHnNBsDL1P9qC4vI7jodOPL+LDaxfS5wUdC7VVRmM+z0Avp/FqO70rIqzkRc/Cf9ibpBuAuPGAZiq" +
            "GF8ojsXU6rO7UJz7sxppxXLFnhevQd7AXhwn9+oplxeuVLwR6UbEiufAnhmeu8kMpGMZppdiS+hQ9b+hc9Fe6yLsP4cOSR8C4Dxoz+o9nv2PA3gfe79+jHRY" +
            "8ClMzV87tYzHN8rnzPHKWVjACIVCZ5qm6VtJJKUcGh0dvSuHMe/JZLCEEG4PVt4e6kIMoFIKqVTqv7M1Xl1dXZ09PT1vVkr9vgzJ3m0eg/tTpVRZJD6UUjAM" +
            "4zjDMP7c3Nx8bjF2LJFIHE5ENwO4oBRS4pAaIrqms7NzE3sIB4u552/atGlyx44dfQDQ29u71a/Rd6YFMBE5ubEl6aB5qxmLJVeWZT06NjZ22c6dO3vy/Z5p" +
            "mr+3bfvxclS9plIpymCLc3rdnLw357kz51jWgoQQMAyjUghxuBDiCMMw3mia5seI6H/m2oMlkDlc1o/CdDJibHjugA67uFfyzwDodr2+Ezr36yKX8Rt2EajP" +
            "I3Mei5M/5CBbvks7/GPIxRr+5/0WOkyyisWFmKpwf1cJnrCVrjG8M4+byiPQJdunljj3otDhRwf3IbeERjlgw7+HZgL+um6jTASfgs6v+ojLA6TYg/U36KrH" +
            "06FlRF4PnfP3PBO6JdCe2fuhqy8TmOppPTXDbxd7fBtcHsJkhmt4IcAAcIFfvz82Ho8MDQ3lCifv8M5ppdQ4hwvq2dMHpVSo3DvPRmZ3OBy+bZbHLWkYxv/z" +
            "S6gukbz9Vyn1y3JJRjCpOTAcDv+xra3tlng8fkU8Hs+Z6xqPx5vj8fhHAPzNLSpaynlSSm0OhULfcM899q4VmoJT9OB0dnaOV1dXXyGlvLFQIu8a0x1KqS8r" +
            "pV5j2/b7pZR3FTMeUsoHAFw6NDS0pcBjGARwoZTyq4XOEyIKK6WWO68nJiZWEtHKcnj0HMKVrdEzE8RIR0fHFAfPbOdgCWQWRSvkgj4AusrNW546AJ2ftB3A" +
            "F1xGrh9aKsDBY9BhnVomBrla2SiXAcqmZL08w/ENFjlez2N6JaEJLS9RDDFqwNT8tE3QOT3FYBA65HoadGjwh+xZ+0GW7+xkT81J/NliQ8KvR7oy1IKWjZgN" +
            "+YAkH0Ob5/1aPie9Pt/pg64+/RN0dWEHtODobu+iCzpM/gKTsVrocOGpPF5HQUtdXAgdOnYkMJby4uJvZTrGDa65smA9WLFYrFEpdZTLCE5ZnQsh/oncCfs7" +
            "lVJ7RTL5+zfw40stLS3h/v7+pG3bpmmW51bqlOrzyvlrXV1dz83B8D0PHS4+sBTPjs+xfUUpdTFLYZRlrJhIny+EON+27ffH4/E7hBDP2ra9UUrZGQqFSEoZ" +
            "4+vzcAAnCyFW5aPYn+c+2FLKT2zbts3tqbFTqVRFU1NTJSe154OqhoaGI3bt2vXvYq+7TZs27WlqanpDOBzeTURvKtTpYxjG5Z2dnXsJfXt7+9UTExNfC4fD" +
            "7yhg7l4npXx/X19fUQLIvb29WwF8NBaLLVdKnWcYRlWuecbX97gQwu3IaEUe7avKBT72dbZt7892cU4IVtaxyvNzy/kG5+4ZdjO/dz8btPuQ7qW3C1oF2DlR" +
            "j7KBOpJ/8+ocE9rdZyyJ7LpFqzOsQootAdrK3rMaH09ZMTgZUyUr/obiW5+koFWFb2FvYgN0mLWZPYIqA1F9BMAFTDSKIViN0JWNDv4B/9y5mSJYWzFdONaE" +
            "zjfLVAW7CbqS8CYmSQdDh/+ykdthns/3sxFp5t89mM//kUhX+p0/QwRrQTZ25hv1YEtLyysAnBUKhQ6RUi7lY4JlWZts2/5drm1EIpH+ZDLpncdroPMN20Kh" +
            "UATACBG9oJTao5QKs3io6SJk2chBFrshv9/b2/vVuRg7wzCUbdtjpXib/Nrj9Pb2bk8kEn9USl3B4ZayGTfe7zV8fiCEkEKICSklcZ9Jw01gy+hl/NmOHTt+" +
            "6zN3ttq2fTq01l8+mDBN8/FSFzUDAwPDV1111RU/+clPniSijyqlWvI83iHDMB70esXi8fgHARxLROuyaMkBwFbbtr+wY8eOn6D0nEG7t7f3NS0tLWuFED9g" +
            "T5TtM/7jyWRyJ4DHiej6gYGBO1xep4OIyJzNnDQppeL+onPmwcrmAcqnPLOSCZFDrkb4Zvdjl0H/iMezFUc6JNYPLe7oJN6thy6Lz3q/QTqvayyDl8LB/hne" +
            "7ypyvHZnIFitRW7vFBcBlNDimKXgIQCXQOcUOeTyKn7/9izHBBRXWQn2Bq1yea++OYueFgkdfr7A538n8tzKdHN5Ajrv6jf82X9AS1ncyKRmjElrysezYjNJ" +
            "v901rjEeC0An0X8C0wVfi1oIQ4dBa+DveZ37Bnd53mv6+/vv48UWdXR0REZGRkJshMbzmTPJZHKHYRj/BXCsqz/dMWxUlG3bcQADvb2910aj0XsMw1hi2/YS" +
            "IUQ9EdVLKZcopeoNw6iXUi4Btwgjonql1BL+TIVSKkVEz/Ec6VRKrWex0DlBKBRSExMT5IRGCvVccShlt+9qVYjPSikniOg97jYx5SRaroVx1UxJFxiGASnl" +
            "Q6Zpftjvmujp6RmPxWKPNzQ0HLRr166n8hm6/v7+kerq6oPr6uraTNPctH379i5e1BV0zX3mM5+RAL7Z3t7+dwBvVUqdDWCZECKShSQN2rY96XMcY/F4/L9E" +
            "tM5DLJ08r40AfiOEuGbHjh3byjjEqf7+/sc7OjpeDKDCR/kdQ0NDcnBwMAV/Xcq5KMaZHBsb651LgqWyGIEleXz/9eyNAnRI6G0Afu36/zpoXSQvQXKM8Xug" +
            "w4uO8OdPkFvx2105uC0LQQzDPzcqBS23UCwhtYoko377d6Lr9Q4UHx504wHoSsE/MsE0+XcyEazJEo6hhj1ADv6J3OHdcuPpDO+fCJ0fle1cP8Heph9C96h8" +
            "F3Toeg9fF4N8XrZDC949AR3O7vchXX8E8EqkhXRPBFAOozwEXXASwfRiitEykbjZhlNKXZC6f09Pz9h+++134eTk5MVKqRMAxIjI0jaGNhORcy+QBSQkmx0d" +
            "HebY2JhZVVVlDg8PV5umadXW1u7etGnTvFDJHxoaChmG0Vhsmx32EvlVJsvOzs6uaDT6cSHEfkR0wUL1kKZSqU7TNN+cRY5B9fb2dkaj0ZPj8fgLPT09+aTA" +
            "VITD4asBHGHb9o8AfAAl9O/r7Ox8EsC7W1paasLh8MFSyncS0YlKqSiASg+5TQghYtApCnuxYsWK+omJCXdXlDFuz/OwUuq2VCr1t8HBwRkrLirmumUCfKNt" +
            "2x8SQrR75uVMto4arKqqGh0dHZ0zggVklgSIY6pYpRfVAN7pev1tD7lqgc7/yUTUvgZd0fVtfr0ZOqyYC27F8qeROdenHmlFbzcm4K9nlA8q4B9HLuai2w+6" +
            "1Y6DR1B8bpgXz7KHZX+XpzAbyS52hXEB0rpXs+29cvAg0k2u3WiC7omYqwfiC9DFFu+CTtTvYALfgKnhW4dgD0J7Wu9gr9fjvKK9A1rZPcGr9QvKRLAmoXNw" +
            "JNISJg56MTMtiOYtXnjhhT6+r/yA70/ufMxiYG3dutU9Z3cDwI4dO+bNMZumeYaUsr1YQ8SFABsy/b+vr280Ho+/WSn1eyHEqfNJuynP49slpXwDE5isC+S+" +
            "vr57C/BATRiG8Sal1JK6urpnUCZvcX9//wjftx5sbGysq6ysXG7b9iql1Eql1HIiagPQlkwm31pfX//lpqYmNT4+Xm/btjk2NtZERH9ie7kJ2oPfmSdhnDN0" +
            "dnZ2xePxN9m2fR6AFax0b0gpD5I6blxHRBWGYVQQkXA8c+62RUXMi87+/v7kXHqwgOlNhfeSZSYzmdjwwS4PUSem9gRMsGE7KsN3/wwdQvkJ0qrqP8mTYESR" +
            "zud6Igu5WQn/sNfOEojMfvBvir2riG2d4CEFD6B84Z5mpPs6SmQXYhVFGqgQgCtcr++fA++VQ8yfzjDXLoMussh1bGPQWle/gG4hchTP//2gJR+cXoMGLxzO" +
            "5sc4dGudtyPdluf1vM3zeK72lXh8iklgE6Yn85erV+hCxXxL+qdoNPpBFvB8hBdNL/T19RXdq7Stre1UKeXX82xEPX2HtHHaQkSbc3gHdzY1Nb1GSnmdaZov" +
            "XkBzYEQpdcWOHTv+ORNzhlvroLe3d2ZcLNrb9F9+7D1tHR0dEaVUpVIqPDExsVII0S6l3NDb2/sYyhPpcM+RWWHUrHz/d9dinhKJREMqlUqFw+EIgBbbtvcT" +
            "QhxNRG1KqQGlVKuUcjmAw4UQVdAeewntvfYSqikeMaXUX733x7kgWE9Dh828pc2tbGAez/C9hOs7A7zyX8rG6d2Yro7tYBO0ivZlSGsRbYEuhc8HCfYkyRwT" +
            "bRX8Kwi3lbDqPzKDB2tLEds63nPRP1DGc3qwy9vh1lLKRJSKMVYnYGrPwR+iPH0rC0WSL9qjMuzjKvjrl/ku5qFzsn7DryuZpK/hc38sb9PphVnJc/jrPMZ/" +
            "4NeCydAFKI/Y6iboULj3murBwsnB2ufR0tLyASL6smEYTluSMdu2tzc1NT1uGMZTSqmnDMPYMDk52R2Px8c3bNjgJcfU0dERmZiYqLNt+yghxCUAXmkYRlUx" +
            "GkoubO3r6xvP9aGBgYHuWCx2mVLqp0KIly4AT9awUuptvb29f9jHppI3hD6j7tTq6urBDRs2zOZixZlYytO5oZ/vo17PvxmNRpfatt0qhHjeMIwVUsqjlVJV" +
            "ABJKqQQAUym1koj2s21bAHjOtu1rvT88VwSrH+leeA4q2Gg9nsVzMMmE41CkG/pWegZyBOmk9EnoHJel0BVuzvF+EdmT1d1YzgasG7oPXCZkquzrLIEIrMiw" +
            "InqiwO1EMDXxv8+zgikVx7rGdmOOsXU+V+iYvNFFzp6Elj2YK9wMXQXoJb/VTGQ3FrndcX70Id2nrJFJ1pehy+ZD0EUeG6Bz0DYgHTZ9NS8crDJdo2/xIVgB" +
            "5ge5qgmHw+9wV8UZhlHlVNK5whyjFRUVQ7t27dqSSCR6lVJDRGQppSJEVJ9KpRKGYSw3DKPJCZWUgehM5EvEe3t7+1taWl5tmuaXiOidzu8LIeaVKrmUciMR" +
            "vaunp+cfwewrDT5Ef77B4pxKJx9tJ1zSCw6i0Wi1aZpxXhQ/Mzg4ODYbBMtEOrFc8c3efbENQrf7uMTnuy8G8NMM230SOgz4P67VvBs7oXNyXo90uOpn0GGU" +
            "a5EWY/wddNVbvnAq1u5G9tBcW6Z7SAljGcvgQSnU0MWRFgUFk6tyJisf53r+ELJrUjlzrpAQ4X6Yqt/1SxQvL1EOPM7E5ogMZPNnZfytQeh2O+cwwSL2LP0e" +
            "2lv4OxfBOp4XKQ+W+Jv/5fnirV7tDszD/AARrVBKxTIu2dPkpFoIUe0saN1aYN7PerXCiiFbhmHAtu2CUiI4R+hd8Xh8ExF9hojq5gO54nYvIKLrAHy8u7t7" +
            "WzDzAuz1UuhQ/KZcZKgUNPDN/TDoMv02XnFXsdcnxYbcaVz8AnRV1MNZCFamPBKbvQYb+bsdTOD6oJuK/oy9Vx9zeQO+Cq1P5DR3HobOxcqXQRPSbWVuReb8" +
            "K5oBgiUwPcnY8fwUmoN1mMdYPo7yhXoOgBbCdJDLuEvXmOWLy1xjsQv5FSfMJCb5OP0I1qHQoeJyr9I2e64TpyDkd9DVRnX8u68vA8Hq4+OIeM5bYGDmD17k" +
            "CKDmIiOzTVaI6LFivtfT0/N/sVjsUSHEtwEcVmyycalwflNK+UwqlfrcwMDAr/Lll01NTSdXVFSM2ba9ORKJDGdrBBxg30cxBKsZusT8XGhdpRgKaz48Cl05" +
            "IzG97UYCuuT/Jxm+OwHgW9DhvkomPEmXx+QwpL1n42wAv4B0yPB2+LefyYRKJpCdyC5mGZ4BgmXCv6/iKApTvQe0grHweCjKhQuQlrHYjqmJ58uhpTNS0Am4" +
            "3S7iEc5z+1XQcgQO/gJPKfEcIVO4eDWPR1+Zf+9BpFX9j4VurXMbdAXnbUj3hXw5LyxKHaN2TO27OTlPxj2AJjFnzgR5KnF70rKsx8LhcNE5Sr29vfe0trae" +
            "ZRjGG6BD3ofOJNFy55q5vHd9tm3/WEr5vYGBgULu34KIPqWUOg7AyPj4+JaWlpbnTNN8PpVKbbYs6zki2lpRUTEmpRznPDUJwFy1apWRSqUomUwK3i8CACGE" +
            "CofDcuvWrZKdDBIlSDcEmL8E60AAb+AbeL5dzMfY47QeWtenEzrkMQzggy7Pkhtvgg7pZQszOYKMXvQzCauAlmv4jesYBwB8tkDPTQuThE/x9zMhkoFg2SUQ" +
            "LMpAQsYKPAYnpAQX8Xy8jHNomev5XUiLqrZCq7wfyq8fY8+LM44NeW7/RKRDYBJTpTnmEhvgX6xRx3OmFIJV5UOiH2FifCT/5ieh87TGeEHyMp7rzQBeB+D/" +
            "lXh8qz2vdyKzxEqAWUR7e/vJlmWd7ZSUzxPCB6XUR5LJ5A97e3tL0kXihsdfjkaj3yWis4QQrwNwGhHVzgSpdBG4zUKI65PJ5M/7+/s3FbEpG7rxcsQwjIgQ" +
            "ognAOiKCaZoQQqSIaII/s6O1tfU5AM8T0fMjIyOboCM9Y1LKCSGELaU0hBBGMpk0GhsbKRwOAwAZhrGnq6urM7gS9g2CtRJaoPO1eRrFFHSO1Y3Q+U+b4d8g" +
            "NwxdWu7dhxcxibuuiOPpYyN/EXtsHK/NLugS/0KJxYHQvQq/l+NzTfBvuJsskWCZGS7iQu4wlZiqf9UN3e6lXHDnQjXzmEto7+Gh0HlxQwA+DR3qe8LlIckH" +
            "L3d5Up6HDgfPBzwL7Ylt8bwfYoL17wK3txzAWdDtjP4K3WvTfZ4noLsYOFWCx0OHzD/Hc/R+aI8yAFzOc3agyGMTmF5BuAFzm/cWIO11OUsIUT1fCBYTlNur" +
            "qqq+3d3dXTaxVM5xuRHATYlEYn/bts8VQrwUunVLVSleN95nC0CPlPJeIcRfiOi2rq6ugRJ2WRHRH5RSKV6gtHLlmWEYBgzDCAEIcWHCEsMw9uf9mGQbuQ3A" +
            "/YZhjAshnjUM41kAz+2///69d999twQgVq1aZYTDYdXV1RVcCAucYFVDCyFeCZ0knQtJvhh+AC0BkKtK7F7o/mnn+RCLz7IH5C9syPL12NjQrXKibOBtJntX" +
            "oThZgmfZWOUyLG3wl1MYR/Elr+UiWFEPmXk6A+EtFo8h3Xj4RezR2oJ0JdtRSFd8tkHnT1nIr5Fs1DM//jqPjPxuaK9si895W1bAdo6E1rV6GRP1X0H3LPQ7" +
            "x7+GzrFyct4+DF18cS+TrxOZjK7gRcZPizy2JZjeSP0RBBIN8wKWZbUZhjFvPFcA/mma5htmUIledXd3b4SOhnwnGo2uMU3zRKXUUUoppzdnNXSIzrkGCYBQ" +
            "SjkLbYOIBJOfMQBdSqmbTNP8vyxq7AXvZ39//9UAftTS0lIphGiRUq6GLpRaCWCVEGK1YRhtvPAN8f5GiCiilFoCYDkR1TFxtACMPfvss5dDVy7LTZs2WcEV" +
            "sPAJ1jJoEcRT89zOHdAhibsLuU9A50e9BNMrApdDa/18BjoMcjOTsXySbDcCOI29NmNsBIudlJvz/Fw7/PPQBqBzpoq+YDN4FwrBAZgqMPp0mQ3l3Uwio9Ae" +
            "zjMB/IjP2yegNcpOYgP9M2hv4lPsqalAdo2wl7jIvY25lWbwIsUE/Hif/7Xk8f1DoD3Dr3Sdn6/xmGUyVGMAPgStw1XDj18x8az12X6xOB5TK1gle8kCzDE6" +
            "OjqWTE5OnjBfquyUUrdIKa/o6urqn6Wftfr6+p7ie8gPV61aFRkcHIzU1NQYExMT4YqKCpFKpUIcXosQUSURRSzLqmTl7sFUKrXFMIzhnp6eJGZGPNbmysgR" +
            "6LxFJ3+XotFoFRE1MOFanUqlVhDRcvZm7aeUqnaqOblZcR0RNQYzf98hWMQ3+XzI1SCAz0OHI4pZvTzAHq8rM/y/BjqZ/lwmK3fx6v52ZG/HMg6d9zVbyJbg" +
            "Xmw1mQ3/ZPYKTE0+zoU1HlL2TJmO2QkFOlWcl/L7L2aCleK58Qu+mfwHaZX+vwD4KHQC/P1ZfsMtzbAdPlokc4wtGd7PRrBWQbfJuRzptk4boHOqbszjNx+E" +
            "Drt+kl8vBfBWn8+VUshwsWfOPA+dg3UFtAZXPRumnbwIeYwN3rxonxGPx89SSi0XQqQA2OwJUEKIJAAlpbSIyLZt23kPSqkkEUkA0jCMlH5LJQEoy7JsIhoR" +
            "Qkjbtk3TNFOpVCpVUVGRBIBUKjU5W61DJiYmrhBCrJonGlFX27b9wVKU40sFe80mBwcHsQCgeKxGofOR73YR5woAS1Kp1H5EtFpKuZKIViql1ti2PY4A+wzB" +
            "qoHW3MmF/0I3Wy61JPxz7M1Yl+NzTdDyDJdA5xDdyp6tezH37TsyEayeElZIdgbvV0WBXqxVPl6XbDD4N0zX70SYDCzj7VnQlWvb2Mt2l4tgnc6fcZJEOzG9" +
            "AfKtTLBemoVgRdmD5eAezL9Gw1uzECyHgLqJ7tugcxkdAtbPZPTbKCyU/FXovo+XZfj/dQB+W+QxrYYOL7pRxaQ4kcnuM9H6M//u+jk+L+8yTfN8p0LMq+nE" +
            "rToUh9kUvyf5/8q2bYe9SAAwDEMppQYA9BmGsUYppQzDUKlUSjIRuxFT2zjNGIQQxxarUVVGr9VupdSnuru7v1PMJhBUwU2/kWg5h15+/MtNvLiCMMA+QrAa" +
            "kblhsoOboBsvl0PZeRC6OvF3yC8vB9AaWO+Czl15GDqv5xYUJsFQTmRK2O4u4WYioV3MXkTgn++ViSy5CdZoljE6ELrU/3ge31qkQ7cGG9kh6MrMHyJdLQg2" +
            "rJ+CzptrZiLxwRzkfDuTai8RcXAqkywHd83D62cL0tIJbrS6nh/G8/QypItERpgEfQvFeRSHmaj9Adq76yj+b2YidCOKb0b8IUzVX5NZFhBu0r+WH+/ihc9X" +
            "2LM16xwAgMxBPpwcnSnXSo6EcUMpNeZUsrkFOaWU9bPmAlHqpwDCSqlTuGGtr1DoTBAr/o17iOhD3d3deRdxNDY21lVUVMR5n5/v7u7+JwIUQrwC7EMEqzaH" +
            "h+R30G1LMrnEK3mF3sZ/q6HzkyR7UMbZwIyxwZ+Azst5HbSm0gnQuk01eRAJE1pF/DjosObtvH+3ZyAnM4FwlpV9KQRUwb8KLMwEOB+PRyWmKrhvg07O9hLq" +
            "K6ELGrLF+v8A7W18LAPRuA66qg1IV7FtybCtFI9NE88Nv/Dyi11GcATzp3rQjU6ez7U+Hp9DXR4rR+R1DFqB/Ttl8PJYvK3fI53/V2pvxpch3TzawbXQLXm+" +
            "gPwqPysBvAraC/4dJlojs3hOFAoTsc2XYESUUpmKFyZn6+B6e3v/CuC2RCKxWkp5nmVZFwI42jCMKodklcuz5STSK6WSUsrHDcP4gWmavy7U6IfD4ROVUtcT" +
            "UZ2U8hWB2Q2wmAlWDbJXF673IVcGdGL5RdCVZCt5VRvyudkpXl07D0c4zREMHYZOTG90EYAqfmRDA3sJLoNuq/N79mxtmOExjEDnwWTyYJWC/gznLF8NqWaP" +
            "F2gTpiaVnwadWH14lm1sh1bHzyWb8QNoT2QjE+u3MOn1g+DzOZzB01IFHTZ28CzmpwbTCPy9b0uhJUqa+PVuaA/r1ShcviEflKPp9Ym8f27ttQHocORT0J7i" +
            "j0F7OfPxoC6BzhM7Hrq91XMzeSJOOeUUc8OGDQebplkNIKaUklwxphzFcyYLKT5nkoiG4fI2KqWGAOwkokmu6CIiIieHC1rjrNLtJXKqwNatWxdav379bDUf" +
            "V93d3c/ydfHdaDS6v5TyZCI6Rkp5CID92NMWKtSjxR45AEgppR4C8Gul1OPhcHh9sd4UIqpXStUx+QvyifY9GAgEUAvyYGVLoq72vD4MwJeg1d3zSb525Afy" +
            "0eAa48cm9nYtgc4Dqs7xvYP58X72Zv0CugpqJpIxW5C5pU2pYnB+XqqQy3DnwgpMrdB8li+CVugQ3ruYCGfCDUyS8mle/Bx0Rdv/8uvXQYfA/EhiGLo68Fn4" +
            "56gdgqmet0dm00tQAJIZCFYdk8d7oSv8bkTxDaBnAxcwQW71vH8VkytAhzJfzyTs3eztykeN/zTo6s9XYwZzs7q6ugzTNA/i83EtEd0EoEZK2QEdJreJqJ8T" +
            "2XcqDZOIdiildhNRBDpdweRFps0EOgRdnNEhhFBKqRopZT0RpQAcqJQyiCjZ3d19LNJyJLOJlKuq7uqOjo6KsbGxJaZprmai30pErbZtNwKoYE9cmCvUUkRk" +
            "89+kUmoXEe3m8XlaKfVQOZL3lVKOXZBEFMgM7LsEK0AeBGtJDqLkXhKdyp6NthnaP8dz1cwG6yHoEGAIwNlsiLO16amDTr6+hG9Av+VHOVfTHRlIyiRK793m" +
            "5HCRx/vTmuf393OdYwVd9fVmJk3LM3xnlL0V32eCVciq5MfQSvzVTITPhg4x+ZHShixeqRM8xvuReXr9JNkoez2K/ewReqFM3qWZQhS6j6Ef0f4+ky4v/sWP" +
            "k6E15/IpiNkfOsR8EWYoL2vTpk3JVatW3ZBKpWhkZCRkmqZUSkWFELYQIiylbLVtOwUAQojjmCBtVErtAvBMd3f3+Lp168ze3t4jLcsaNQxjiIgqJicnEYlE" +
            "2qBVvrcqpboty2qFToZfYprmru7u7i7MQFiyGHiSpXMtdGfF48BEFtAVnPP5eghQ/H0wQJ4EK1f4yWGqywFcM4Pkys+zdhqAY/h3L2PidSl0ou/+WYghubxa" +
            "74OugPsVdOJ0qV6tjgzjOIjsUhJ53S958npDMrECPFju83Ypb+9BNnjDTAST/HwntE7W80USg6egNZou4tdnMgH33shbmShmGp+jPET1sXl6/UxCeylXet4P" +
            "QxcEzFdjEuO58A74F5b8jIlXtkT5e6ArQN8KrdLfmsd18ku+Vsve5mPVqlXh0dHRc6SUFYZhJKSUZigU2mnbtlRKHUZES4UQIQAPGIZhK6XItu04ES0nolXx" +
            "eDzZ3d29lNucEBFtkVK2hcPhCSllCMCkbdtNSqlloVBI2rZth0KhMIDKRCKxFMD27u7uhdRKaNbCOUopUwgBpZRi6YwAARa1BysfgnUlsvckdHKtiI1puVZ4" +
            "tdACjWfwzf0D0KGM46FVv8+FDglk+r0G6CTcy6Dzs0rN1crkCdqG0sNaW5gAFkuw3Ps2zuO1cQZXHBK6is0hWOvYM+LNu+jkffAbuypMVRHfhbmrDs2FFJ+j" +
            "U3yOYTXK3/C5lOu8ka+Rc/gaac9wPF+GFg3OxxDa0CHDh3nRk0vc9BDoCtRLkF1gtigPVmNj4x1EpMLhsC2lJNu2QUQdRPQ0ALJte7OUckwIcY5SqlYI8TwR" +
            "jQkhLCmlIaXcRkS2lLLGtu0wEb1gGEa1bdsRIURMKTUupYzYth1RSplKqRUAbCnlDinlMIJejb4QQoSZaCnOgQsQYNESrFyqsSk2+C/z+d+z7B16CrpKbIzJ" +
            "VQU/KqFFCpfwow46nFTJjwYmbY3Inc+1Floe4H18c/87P66CVg4/HzpE1ZHpusfUXK1/Qocfb8P0SrtsWJmFHJVKZIb4pu09J/m0Lgp7PFi9TFRm2p37KBNL" +
            "J/k/4UOQdvBcORw6xOu+6a7A1FYzG5EWKJ2PeNLnvRATrNnOyQnzddQM7VleyaTmUJ7nrVkWHo9Dh46LUct/BDqP6/eY6n30w7m8OPtiuR0lg4ODfvNk2sJp" +
            "7dq1t2zYsCHrddDc3BwPh8N1nPheq5Tql1IORiKRvsnJySh7wZ4AMNDb2zuAABlhWdakEGJUKWUahhHkYAVY1Pghe58yPT4Andie9Lz/Y76xFwNiQhVhI3Am" +
            "dFn4f3Psi2Jj/vYM222CbhZ8DdKimLkez0CXlp+M3NVSYehwm992Pl2Gc0FstLzbvhvZc8/AZLXH9Z3bkL8CfNhFgisK3Oc6JpeKPVoXMpE/jUnvGv7cddDe" +
            "uajn+5d5jvXqeX69nIF0f0j345slLnw6PASZ+JxXM+FeBZ3n9Spo7SqnB2gXdLg3med8fxa64KEc7ThWMiHO9ZtDyF65GmDfQqSpqWnNkiVLLojH483BcMwO" +
            "WltbXxSLxV4bj8fXxWKxU1paWlYuXbo0EYvFWoLRmTv8PsfN8d1sVNzv/QdprZ9yoho6nHB3HiTr1Tm21czbuhbp5PFsjyR0Sf1HoduD+BGaVug8Ir/vv7ZM" +
            "Y/DZDEYxn0rKMdd3vpfHb62Dbm9zP3R4qx+68uuryBwK9UJASxI4v/sp/r5DQgah8+jew69f4vn+pzzH+v55fr00e4is87iXz1GEvUrV0OHteia/MWhv7Voe" +
            "95OgPa7vhpZ42APtCf46dNPmm/k62MDnxcmfU0U8dkN7f9+A/CtS88UpvO+59uFm5FdJHCBAgMIRikaj97W1tal4PD6eSCSSiURiOB6PD8VisZ7W1tZvNTY2" +
            "1gXDNLMwfV7nWmFMIK1f5QiS3oiZERMchU7G/hN0ddon4R8eC0O3G9mEzP3qdvK2/sDE6EQmiqdharXd3gnKROAY6NDJI9D5RbdBJ4InecXup+I8yZ8pB57G" +
            "9ErCZjbY2RL0l3s8cNnymNYC+DAT0GofAnEkdFubV0OHALNBQnv1LuDXpwM4Gjpcdh0Thg9Ae0rB277D9f39Xc8V8m+4PVcYYCJ+oef9o6ErVquZxNRBewMj" +
            "SOvDCaTzE52H4Tkva0vcvxRfm8/zuXuQidoW+JdWV0PnkIWQlkkpJKx8N3Qe1+dyfO48vvb+FtyGAwQoL+Lx+Eql1BGs7u9EIULcRLoOwLuFEDegTALO8Xi8" +
            "mYiOU0q1shTKGBH1T05Obq+oqOjs7OxclPpnfqQiF8FKQecFJdlg2Ci9H2EuTEKHiu7n1bxfnkcTk6wzeHWfDTuYFN7Ihu9oaMmJU6DDn15m7whfngyd47Ue" +
            "2tMXy+DZ2onyJWZv4ON3h+oqoENr2dTcYy4CrOAvGUHQIpCfwvRQnRdr+Jj/zF6oFJ/7JP91Xk/ybzukMMFEcBl7bvYwoXVyq9w9KCOYmtM2uQAIloLO37vQ" +
            "h/T/m0nNKl4YxKAlKpYg3Yqoiv86OYp+cz+FdNWXI+iX4sXOOI/vKHTobSfPix3QXsgtPBcH4Z9YTtCVhGdDy2O4c7Um+LvPQHup/4H8Wvt8i8n6ETnuPVfy" +
            "2AV5OQEClPOmpNSxRJRVnNu27TXlIFgtLS01RPRnAEeTS9lWKWVxFe7TsVjsDb29vRsW23nwI1i5QgYpNnov8I15FMX1UysG/2XPyG8wVenbwbEA3gsdVssX" +
            "e/gm/08XMTkJuuLqSPYg1CGty1TJ3q8TkbnU+WmUz6P3AhvNdo/xjgF4Itu8dz23fMiYCZ1o/AGX4XbIkkMqvQnRK5AWEs0XNdAK4O9hz8YAtHp8F5/Po3lM" +
            "x5lguY/T6To/3/F33tdqD3GJMiH1EhpHaFewx0oA+C6A13g+m4RWTn/KdV6cjgeOF9n910L+gn8E4Czodj6nwz/EX8/HcDy/HoYO7X0mxwJihM/19chePfwS" +
            "6M4P9yFAgAAOBEoU7lRKHZ5NxZ+IYBjGmrKQCNM8joiO8WnRZAKoIaKjDcPYDzPfVWXeE6w65M7tcTwVf4AOnXXBv2feTKGHDdFfebXtxf9Ca1wV6vmIQFdb" +
            "tUGHOZweb43sVVkNHXZr5XEyoCui/EKET5ZxVT7CE9NNPIw8PE6tHi+It22PAV1e/242nE7O1TBf4PszWT01j32U7D15Gtq79zh0qX+CvTX/ZkN6AnQYdxN/" +
            "73HoPpIxJpJNmCoT0o3MPS/nE56DDk2/2PP+qUxUxzwerxSmVk62Qxd2eNHJ5K3c7vWToBPjz0X2vqNe1EIr9L8IwMVIq7z74Y88F7JVFYZ4ewHBChAAwNq1" +
            "a8P9/f2N/f39vSVsRgA4IOsHhEAoFFpTDjInhDjD3XTch+yBiCoX4/n0Eiyn+W42OGGGn0IrQG9BmTVt8kAnr7xvw/RGuy3QVYUfKnCb74b2fEWgBT4vZ6LV" +
            "x48HPJ9PsAfAD+VUHrfZkHkNcC4tLDfB2u3jwZqElqXIhKeh2wy9isficJ4bFrQ21XPQyfbPMQF8AtrT5uTrvJLHKALtBXycz5f3NwxoT+gLfO7c82875meL" +
            "HL9z9EcfgrUaukDi4RzfvxBTPY4Oyk2u2qArBt8K/3BkvlgNXeV7SZaFxDi0sGgu2Ybz+dj7ESDAIkcymaSKigpRyjZaWlqqiGh1Hh9dE41GK/v6+ooW2+7o" +
            "6KiwLOt07l+ZDVWL8XyKAgmW7SJTW6BzLbowN32IHuDf98OrMhisbKhEOim8A7pVSLbS9aPgL8o6ivK3dvHzFGQ7vjCm6n9tLtJQj0NLXJwO7S08DmntsLOh" +
            "lcC/CZ2o3I2pydDufc6kFea4jA/ivw0e0t+JhdPj6s+YrtcVRm4PoIC/90oyaSsXLoYOg7+nRHLl4CXI3OTcwS3QuV/ZkOD5FSBAgPIgBt3wPOMH2KuUUEpF" +
            "S/mhkZGRg23bXpvtt9i7Vb0YT4QfwcpWOi0xNdzxXehQ2lzhu0z0vGhHfj3SvB4dN9ZieuKyGyfBP7zyPLQHrNwEK+lzrrKtFtwq+8+gtLYtTmHD49DJ8sPI" +
            "HQJ1V1GuyvAZp9mzQ8C8jcYXkjL28/BPGH0xsofhGqArVb14BrodTamoZxL8O6Q1yLJhAtrbmatyMAz/8Dg85y+f8N8ZgU0MECA/tLW1HRaLxTJWFxuGsX8+" +
            "iyilVJUQoqQ8LCHE6UQUyZbvxdhXCBZFo9HWZcuWNSCP7jTeG3+uCkIbU6UBdkKHkeYKffBvJgwmWIW051nvQxpekmEbkSyeiQdQ/pDpcz6egKYsx+fkPrmN" +
            "9WzjCRepOwT+oq1D0KEhJ78s5GOgFwokgJt83j8G2ZX3D8xAlsshfXIgtBfpvTkWTilo79Y7oYtIrkbubgY7kbsAQSE/GYaTMT3UHyBAAD8jbNsXSikzLkqk" +
            "lKuJKGeYUQiRM1crBwz4e9/3ZYIlTNM82rbtKzs6OiI5P+x5nUvN2Uuw5gNugH/467g8Vthu3AOdjO3GaqSrB91YBX99IoWpmk7lgpNA7iVYmcK5K5CWdZAo" +
            "nyZXIdgA3Z7HGce2DIZ9h4vYu71XFvylJeYzbsP0XKJGZM9D2t/nPE5CV+uVggugddtOyfKZcV6gnATtre0E8HFo2Y5czZuvZZKVC/fnseBYhtL1vgIEyBvt" +
            "7e2VsViso729fSEmX0vWmspEnFbkuyGlVNEerObm5hVElCvHEuzd2ldysBQRhZVSrclkMjeJ9Y7ZAiRYz8C/H1yiQHaexPSS+qXwbxVzeoYJM8gGpdywML0K" +
            "MIzMHqz9Xed2NmU0vKTQ0Uergb8mkoQON9a4CJebZCw0gtUFnZg+5f6C7G1hlvu89x9kl+DIhQ9Di5wuz3STYAJ3EoDX80Lkz9DerlOQ2/N7L7Q6fz7YlMd5" +
            "DCF3o+gAAcoCTsz+NRE9YVnWXfF4vCQvTjQabUVh0ZKZBCFz/10/8rMGRXZUEEK8xDCM2lzhQaUUlFI1+8r8UUpRvufbr4owF8Gab4qsSTbkR/vctNegMBHU" +
            "+5nMOONSjekeLAOZc7P+5fLalBMhTG2ADCaVmSrs3DeM56ClLWZ9HkJ7817Ok/EIaGkP73FFXWM2irRA6SCyC6nOV/weusjCfQEexK+Vz1w6zmcbf0bxTbk/" +
            "Cl3hlwlPQHuobobWjfsTtFxDvgbibwCuQP7SLGP8m/vn+Fw9AgTIgaamplohRFZCE4lEkEwmh3fs2NHnOyHHxkwhxFFEVEtERwohIsXuTzwej9i2fdratWv/" +
            "kKuB+CyRx8jk5OSyPIkCAKzu6Oio2bp16+4iiFwhuZOLsorQTbBEHgRrHKUlS88Unsvw/ooCt/MMe16aXGPinRhr2TD54S+Ymaq3ekxPUL43Cxk7wOMNmfT5" +
            "zMFs+Ov5nPZCJ9N3l5FE38fbquTf8mquNEEn4zth1T4mFhHosObYArym7uD56CYUq/mYvKGy5Zie4D4BrfFWDN6OzC1qJqH7UX6WFxHf5M/n28x7DLpq9/Mo" +
            "zIutkF9OooEAM4L29vZK27YvllKuBSCllONENCGEmFBKTQghJgBMKKUmlFITpmmOK6UmlVLjUspJKeV4f3//YAmkv2wQQlwqhPg4EY3x62mfkVKahmH8DsCn" +
            "/bbR398/0tTU9NOKioqrAIwlk8m+YvfHMAyllEolk8l54cHatWtXVVVVVVu2qj4vZx0bG+tA7pzLKWhpaYkKIU7KI7kdLmfFoiZY+ai4j2J+ls13Ynq/PqDw" +
            "RrZDSAteOizd6+V7aQY2PoDpIcZy4WBMzY/bBeCuDJ+tZYPuJlhuvJiN5LGYGiJWfH43A7iTjfy9JZKc53l7BzFBjHjI2wE8vk6OWDcTgQh0Dpdd7H0YaYX0" +
            "vfddpNvMOH0And5/Jv+tghaRdR41TEAqXNsa43EaRFpk131d7GHvkFuHbSlvy0s0TsX0tkz/hq7WLBQnQ6un++UFPAzgI0z+1kD3hDyqgG3fAd0i6r5ZuhcF" +
            "KB+5arRt++dCiJeapgnbtmGapteLoW92Oq9HSiltcJ6PYRjSMAyZSCTusG37daVoJpUDSimDiD4UiUTuyPIZklJmJfUDAwNfjcVi+xuGcXJ9ff1Yf39xMmyd" +
            "nZ12LBYbS6VS84JgVVZWJpRStQUQnwhXEhZ0zzEM4yQiylsKiYiqUQZR032dYI1gfvYN28PG2PTx/BSCJKbmOknP8ZrI7Bb9B2YuZ+gEz7HdneW3VkCX/oM9" +
            "U26CdTp0CGs3dI+8BHSIzmCyUQOtZn8otIjs49Bikb9h71KhGOffPwi6kq7OQ7CcxOZnXCR1K3Q+zn/yXBW1s7doBXQifZyPv5aJmuBzmES6FZABHfoN8THX" +
            "8OfDSLexMVzj4ueVSTEZHIQOgT3O5+UB6MKL9yBdOVnJ4+xNCvcjOTcWcY0tYe9Snc//vsUr+d3Q4cjrkL9n9wno5tzXl+i9yGc5HXiwZgDj4+NXhsPhl0op" +
            "kYdXQwAQRGR6jCOI6OJUKvXBTF6h2YJhGFIIMVRESGuas6CmpuaNw8PDp2/atKkUMWMphJhPYsgdRJR3yJN7BxaT6H4GCss7q1q3bp2xfv36RUuwwi7DnI1g" +
            "zccBSmW4iYeLMATeHCq3sYtBN4P2+94fZuqeAi0X4cZvshitA1yGvQ9pMc8qNvofZINp8XtHQatpX4CpSdEGdC/GI6FV7q8B8AsU3hvwade5aPEQtRU8n5wQ" +
            "7wQb9YPhr35eDa2ZdRKTznVMqqowu0mmxMcTZmLWwWP4Eeik7r8x8Yq7Fi/NPnPzSM97Y0zUC8WV8E+k/xp70hR0DtzvMLXlUiZsgw4n/hTlaYOlCrwXBSgT" +
            "hBCtLCq5lywVzCCYnAkhjpgPx6SUEuXYDhOrP+c596i9vb2is7NzwjOflZQyvHz5cmvr1q1zPjZEtJSIRAEhwoIrCRsbG+sAnFbgOaseGhoSi+36Mz2r4FzM" +
            "d756sCrhHxopZtU94DEMtsfj4OcV60d5RCH9sApTE/ifxfSWM16C5eBRpNXFD2YD69YNm4Suevs7dO7O+QBezQQm4iFCn4NuT/RLfjyb5/6/4CIZXg9LHZPj" +
            "Xa73HmGysJFfN0A31j4HOrzZgfIokc8UGV7DD+nj8XKjBdMTv59Euk9jvlgJrajvxe+gm2wrHrPr8iBXu5hIZxLwDTxYCwzhcHiL29gWYnh9jOTEvjIusVjs" +
            "aG4nczwRHQig27KsXiFEHxH1KKU6DcPYHQ6He0dGRkaFEC22bb8iHo9Pjo2N3VVRUXGAUmocwGYiOn7z5s3PJhKJ3UuWLBnesGGDnEM7ubxAQgYhhLMoz8sT" +
            "V1FRcYyUssNN3PP4nerh4WETC6P12YwQrHz6EM5XD1Z9hht0MTeEUY9hsDwEy4/IPYSZ66V2AaaKMP4UOlcsEw5yPV/vOl8jyO5l6wfwMyZgR/Hvnod07hSg" +
            "c4k+Di1I+ScAt0JXTu7mubSUt+OuWux17QP5eGxM6BCdQ7LuZNJwKoBXQPd77MD8KYPO23ngem75eIL2w/TEz/uLWBS8HdO9Y8+xVysF7Sn7FnLrTP0OOjfv" +
            "vzPhdAg8WHPm7el1jGCx5Mrl/ZrzJHfDMEoiiQCQSCSOUErdzK1ikkQUBrA3N43f+65t2/bExMTLQ6GQrZR6FMAjSqnWSCTyahbpHAfQIaU80rbtlJRyeHBw" +
            "cH08Hj/cNM2+7du3/zYajR5ERB1KqZ1SyoH+/v4XZtCGCinlWsMoeK2yX2tr65JMVZc+OIOIjHzPA3+u2rKsfcKDRURK5XnwxRCs+YhMPdGKKfN3Eyzp8mAJ" +
            "TA/pOLhvhi6aCuimyQ62svcoE5axtwe83+4G1c/kuY8WtLTFg9AVZ4cx2TkaOiTXAu3tfC0/xni/Opmc/dazvWHeF+kzfzYwMT4aWrV9NbQExoXsLdtXjG4l" +
            "dO7Ku1xEa4XP9fafArfbAuAyz3uSf8vJJXwbsrd8GgHwAQA/nMHjlwXeiwKUj2AliwkLTrPcQoCIFrz3oaGhoV4p9QMhRII9MGGvrWTCdQWAJBE1cp5SjVLK" +
            "JqJm0zRPd42tZRiGDeAAIhogojOllI8lk8nqWCz2DiFEg1KqAUDSMIyJhoaGn+/atasHGarxjzjiCOuhhx4qypY0NTVVAzi4UAJKRLWGYaxGfnm2FdlU5DMR" +
            "LCFEVU1NjTEwkD3joKWl5X9N02xOJBKfW79+/XxULIBt20opNZnPdeW+qTUie8+0+UywEhneL0aTyn2MKZdxqIdO/vYihZkLD56Oqbk1385xTOe5vBnPYqoG" +
            "WDEX7biLbAE6pLeUvS8x9sCkoMNJD8Pfi+dc7ROYrsd1E3To8T287xcjdx7gbEO6CKK7AtEswKtGTJTjAF7HZNKrVTNRhPfofJ/Fxb3QSfYO4f5Ilu/vBvAm" +
            "+Lf4mW0PVhAinAmXhhBUqsfHZYhTC308DMN4NxEdk8eY1Ho8f1EhxCtdrx0iFnZ93ikemTQMo9+yrIsBNBDROBFNKKUmwuHwZfF4fAeAXillH5OaXqXUdsMw" +
            "Bu+9997xcDhMxdgu0zSXAYj5SVfkOK8h27b3Rx5Vws3NzQcppdYWQtr5s2HkloQRAC4gotN7e3v/gOK96SHMoJyUYRhk23Ze+d1eD1Yh5GM+IdOJ21PEtvZ4" +
            "njserAPh3z5kK0pT3c5mcN7uIr3/hQ4PZkKEjbeD387A+doDrZX1VIHeGxNasmG36/0lAM5mj9nJ/CgVTqXgJHTIccw1z8M8RgZffM5nR6FDrs5jl+exhz8z" +
            "ziRL8HaWMMlcxcT7KOTuhHAKdCjuYkztFQnopPhCsmQJWiDUS2R+gHSY8d1ZFh9J9qjdNE+u4X2JYBnRaLSiurq6emJiIkFEbUqpWqXUIICdQogdExMTQ9Fo" +
            "dHIWxCnLJvColFroBIsMwxjCVDHpgjwxeRrgC4kITqiOJQqquRqzDcBapRRM04SruvNapdRGIgpblhWPx+NPCCFMIvp7Z2fnk3nu4sFCiMosC8WvATiMiM7y" +
            "OZaVeZKlM4QQkQxjofh3DJ+xM6SUWbWw2tvbI8lkMq6UGrdtu2Db3dzcHIfuu3oMgN1E9IRhGE8QUa9SatwwjF4iGgCAzs7OkrQe8y0k2FcIVjmxG+lS/t0u" +
            "Jnw0/EOoD8zQuJyKdCNNC1qHKFvu1UuRFkAdgE5qng9oZjLwTzbqy6ET6V+H0hqNJqHDko9CJ8Q/x48dTFaSLnLseJ0c7SvpuhnYPL52CftiMNk6i4/r1Cyf" +
            "fRET5VEfoj5W4Lie6HnveWixW7Bn6/VZvv9tAL+apTmwT4cIW1paagzDOAA6hL6Wq7KWj4+Pt/LiLwItf2ArpVJKqWQkEhncvXt3Vzwe3wydKP20UupxwzC2" +
            "lnrzd8OyrPpQKOS0KynVg7WgQ4QNDQ11RPTWmSbzzlj7eXm8BQdMugDgEr7+9/D7V7An6u62trbPdHV13Znrd4UQB3u9V87vKaUmk8nktyoqKi7j+5R3P/bL" +
            "5z5HRGdk8lJJKb9ARAcR0UXeuZYPwZJSVhmGsZSINvT19XUXMuZLly5NWJZ1oxDiWNfYX8TnIkVEtpRygO2DEY/HNwJ4Wghxd1dX171FeLwKzsFqzOPz85Vg" +
            "lTMBejcbXC/BelGGz89EeNCEzotxCN2vAfwxxyr1/S5v1y/Z2M4HxKHDXy9Aayq9BloTqhjs5PG+H7qw4L8ozktZbtjQoqPXQOehXcyEOFNi+TmYWjnpEKxC" +
            "vBmHQ+dgufFn13i83Of/Dp6ATmifLeyLSe6R5ubm0w3DuBDAKUqpZUKICsfYOIbLY/AMIjKYdNUR0XIiOsFl5EZt234+Ho/fq5T6s2mad5VKtoQQdeUgVwBg" +
            "2/aC9mAZhtHK5Hc+FsxUAahSSjU7c8a2bSilTlFK3dLW1nZiV1dXtpAZSSnXugibF0M1NTWDqVSqJwPpW7527dpwNo9qS0vLfkKIo/3mklKqN5lMfjkcDn8q" +
            "0/ArpapzzK+4YRi1vGguyLObTCb3NwzjWBehdJO/ENvSNvYgApzuI6W0otHoXQDe2tfX90Ke10HeF5PYxwlWMXcVh2A5zyV0/pVfz7hhZFZULwVnQudfAVoJ" +
            "/ZM5vADvcBHALuiqsfmAMHSSPEGrjL+vCHLVzwTzjdBFBpcA+AZ0vsCeeTgXU9BhwDOh9cYyzVfv9VZov8gjPStxiXTLoRCPU6Zr4usosDVGQLDSiEaj50ej" +
            "0TuJ6I/sadifiCocIpMvofH5bLUQ4lAhxDuFEH+SUt4VjUZfUaLXqc6yrFLlGRwCmBfBWrZsWUNDQ0N9e3t7JeZR6NcwjBQR3YZ5rCZORFPmBP+ttSzrZR0d" +
            "HUsyfa+9vb2CGzf7bpOItm3dunUSWuMu6f0/gOVdXV3ucLIRj8erPON3GhHV+m0fwL8GBgaGAQz4ETwi8ms75/3MUv2H1hexkIjnc16916hSyhRCnA6dizpj" +
            "Hqx8+hDOZ4JVzvLPXdA5PNUuL8Nx8K9UfBjl1QsC/+5VfG5S7JnKphB/BKYmMv8/FJbLMxOIAbgIusrwWD6WQhqqTiKdrP0X6KTwhYYuAG+ATmJ9bx6fL1TQ" +
            "80CfefsQP98f/sKjgA6nznbe1T6R5F5fX7+koqLiU6ZpvptX5N4wT+kDlSZCgoiOMQzjt4lE4qRUKvXR/v7+gu+/4+PjdZFIpKT9c4y+bds5Q4Stra0vSiaT" +
            "14fD4Ugymextbm7uB9CnlPrZwMDAnXN5/pRSK10ejIUESUTLJiYmlmRaGNm23cIEBRk8TFsAKCLaJqWccKQpXOd4SWVlZWJoaGi3yyNGUz9CZ2Sa60qpu/np" +
            "YJbruzoXwZJS2kKIh4qYo+cWKrDq+f6MzAvTteLNRbAkFkeIcIyNVSPSlRwXZSBxf0RpuTt+eDvSDYC/Ad3XLuM9H1oU0jl3t0JrWc0FQtCJ3pcBeBkyS2dk" +
            "wzY2/r+BFhy1sLCRhA71roauksyGwQK2G4ZOrnfjaRdJOznLavFGzL7nb8ETrHg8vg7AdwzDOM6yrL2kqlzEKhvZIqJ3hUKhVbFY7O29vb0FFUIopeqllCi0" +
            "siyDEcrHg3WCYRjLpZQAEDcMw8nPOSgej5/U09MzZw3cDcM4UAhxRLmqKmfTgaCUOjIUCu3Jcm72z0FgtgJAMpncbZpmPxHVecJoESHEfkh3/rD6+vr23n9b" +
            "WlqiRHRShnk6QUR383ZCWeZidY75vlwp1aWU2ljgtdmslHpJiddaFPn3Siw4RJgPwbKxOEKEKaTDNZ3Q1V5+OkK7kT0vqhisZIPskKXP5CA03wJwPL/eBC13" +
            "MJt5EgYb+ndDt3i5i/ehEHKloHOqHGL5XmhZiIVOrtzXzffzIOKFXFsRTFdl3+A695lamljQqv2zvgIv4F407xCLxV5GRH8WQhxXiHp1OYkWEZ0thPhrW1vb" +
            "sYVcn0RUVxYLLwSEEDnzYgzDWOIihnsfpmkeSUSvL/fYtLe3HxKPx98aj8cvbG9vP6a9vb0xiz1oWag3EcMwVgkhlmT5yBrO78tEwLYAQH9//wQRbfX5v5BS" +
            "rsjy+77Nnfn8PtPd3f0Mz5NqPzLP10x1jjm2nIgeLJSEK6VO5hBhKYuHWEdHRzjPz6p8uYVw3bCX5PistUg8WEmk27s8A+At0CEvL/6E8oYHDWhNqBi0DML/" +
            "YGpjZO/xfgHA5fx6D7Sg5AuzMNaV0AmC7+UxWM9E72QU3vsR0OHQl0ALXfZh38R9eZybQm4qdZiuF7bZ5d06JMP3+qCbUs8FyVyQHqzm5ub3QFfkRmciJFgg" +
            "yTpQKXVTPB4/M8+vmYZh1JUxfJlz8SaEaLRtG+zBmrL/AN4fi8XKSnJs2/6EEOKHRHSTbdv3SCnva2lpyZTnGVuoNxCl1AgRZfNyr8nyXekQLACWUiqTF3R5" +
            "FlJxeiY7a9v23eCuKUqpmiz7mC0Hy1RKxVBETrMQ4pxSOAAXo8QMw4iU+7w5IcIleRjH+RwiLPfq9zGkQzrvyeDluhrFecgy4TXQYpT9AN4MncOTyRB9weXp" +
            "GmNydccMjGsFG/PV0BVxR0A3WV6N4vsBPgedtN7PRO0rKK5n5ELCHuiQ56pM1zgK69Hl13Vhm+smlulG+RTmpjBgQYYIW1tbryKiq2i22VQWQwAgLoT4dTwe" +
            "f3VPT8/t2T4fjUYNpVTZCFY+rXKklI1CCCil9pIs1++vgvZUf7aMwzKZ3j2KKKUSpmla/rtP0YV48+AcuB5kbv1mZCNYRDRh2/YLXm+Wz+f2Y6Iy5XrlZPeT" +
            "fM41oJtd7yVFlmVVOy2HfOZuRg9WU1NTJYAqIiooT6++vn6JUur0Uue4UqrOtu0GZJdCKvSetpdg5dMmZ7GECAHgdp6wV8K/Qe6tAP5dxv1fAeCLTJbekmXb" +
            "NUxI/sdFrt4BnbNUCBmNMEFqhXabN/IcaGay3QBd7eeottcW6Z1yE9L7APyCx24Qiw9P5rhYC8nlq/MQEgvptlAxTO1d6fVy2XNw7HYJ1/CcIBqNfoiIPl2O" +
            "3KUZQBMR/TIej5/X09OTseKqurraHB8fry9HzhGv8nMRLEMp1ZjBuDp4RzQavS7fkvgcCDmJ3S6SMJBKpfyISAg6Z3VBgoh6tm7dmsxATqqyESwp5dD4+HiP" +
            "63xkkvBZ1d7eXuGVBgmFQgdalrXCp6UQpJQ7ofvRZvRSOR5f27YzEqxwONwAoLOnp2dzIeNSU1NzAoBlpc5xKWV4fHw8hvyiUnn/mEOwGpC7TDqJzCGr+Uqw" +
            "SjGGfdD9qLzYDZ0bVS5DZUIr7CaYXGXK61oO4HtIq3fvZKJ1QxYiVcskaX9ePa6Abp/SBq1PVcXEycTMGLhOALdAq8r/C/tOXlUx2J7jgi3kDlHlQ7Ac0tqS" +
            "ZbHUNUfHnk8OluG3ep4jcvWKMntZyu7JIqKobds/7OjoOH3r1q27fVmtbVcSUWW5krqVUlkJ1qpVq8yxsbEGb3jQbWgBxGzbfhd0dXRJaG9vr5VSrnHnfCml" +
            "BquqqvzuMxbfMxcqejNdR+FwuA1Ai9955jHZOjQ0NO4iE5sMw0i6F8383WW82J5yn0ilUicRUSTD+bx3x44dO1zvhfw8XUyyqrMQnLhS6m8oPJpxdinVg+79" +
            "LjWPKxvBWoLcLvrReWwgy73MrISuhPMjHV9F8T2S/PBuaGHKjyJzK5zzoCsK9+fXT0GHBe93X2dMnI6B1p46FDoXpxllbJeRB4YB3A1dDfhn7Lt5VYViB9Kt" +
            "dkpdJIQ9n7eRzuGqz7JY2jWPCda8cBUlEon9pZTfRGke21khWUKIdZOTk2/ie8M0pFKpOpRRXyxXFeHQ0FDINM2mLEYUUkqYpvm6aDT6nb6+vi2l7I9t24L1" +
            "ldy/MbB169Zp+9nc3BxVSp22QO8dKSnl9iznZTWy9/nb4iYu1dXVL4yPjw8TUZNnTlUrpVZ7CBYR0YmOVIfPPPyre1GklApl8mAppTLaISFEnW3bDxYyKC0t" +
            "LTUAzizHAoKIiHPA8rr8UGCIcEkenx3B3IQX5sKDtQr+vZluAfDNMv7O8dCJ7Z8F8CWf/8cBfJg9VWE+qddBhy4HmFCdAK01dQyTqro5GP8haA2m26ET3zfO" +
            "B0/EPMMwL1DCGchFIYbQ8CFYTlikJgtZGZ6jY7cLOKY5nTdEdIlhGAln1V0OIpTptRN+zPY72YyHEAJSymz6PVRGSQKVK8k9EomELcuq9+6jhxRCCNEihHgz" +
            "tIBy0bAsqz0UCtV6zt8uv/kWDodjSqnKMs6Tae1wZkL+gcfvH0KIP7reU8r1Y0S0ClrKwXc/bdve4r6ubNveI6XcJoRocu8/EZm2ba+BK9G8oaGhDlp+Z9q8" +
            "tCxr0LKs2zNwCj9UZ5lcMSLqKfAcHKuUWlmG8QURIZlMlr0IohCCNboACVaxM36dz4qgB8D/onxh0hboyrkfQVfSuVEDnfD+fqT79W2E1rx6BFrV/BRo9fbm" +
            "ORjvMeik6n9DC4Lexauk+To/5sUqNIsnhwokWMrHQzTuIioZbdI892DNeR6WZVkHmKZZMrni/JRJpdQ2vl4IOvexnq/vmkxegQK2fyt07mYmj9EEyqdaLpVS" +
            "kzmM1RJMFxS2lVJjRFTrHlMp5RubmpquHhgY6C52hyKRyHIppZc07cowXjGUzyvZJaW8F8CJSqn/co/GcQAvBhDPNHeKOdc8R5I8j5zt2ETk7mW6Osdmtrhf" +
            "bN26dTIWi22CR86FPU37u9+rrKxcq5RK+O0XgNt27dq1zXOMoRwEy3cRZRjGnVLKQnNzz0YZi2Py9GAVdGMolGDN1xYD5b4xH+bz3j0on6J4CMD/8Tbf75pw" +
            "NdAtTv6XSR74wt0MXX13OXSIsmKWvA4p6CqdPujehhuh+9g9BC07MBrwprKRjEJKhC2eM+R6nczjWpgr79CCkGmIxWIdyN6ou5Cb9fVCiG8nk8knI5GIDQCp" +
            "VEpMTEyEQqFQi2mah0opTwPwCiFEUyHGl43uXwzDeENnZ+dgNoJlGIYsk2dFSSmzerCSyWSTUirkJhiWZfUT0VuEED9hkuN4stoqKipeD3/PfX4XlJQNHNpx" +
            "k7yBDOcjCkA4+WHFFi/w2PcS0a+llO9OJpOTkUjk5T09Pde0tLRETdM8TSl1PnTLmB6lVBsRxdhDEwPQqJQKc06TyOQRc54rpSyl1O97e3v7M1zLhlJqVSZS" +
            "Z1mWbRjGFp9zuSkcDsMnX241XIKbSqljhBAhH0+sEkLc4jM+uTxYwu9+0NXV1VnIeWhvb6+cnJw8q4zkCtAFQjnFRh0drHyuq0IJ1kLLwSrmzmIAOCgDwSoX" +
            "3gktU/ABnmwh6F5I7wA3oXQZTgEdsjyo2EU5k6QJ/s1+6ET9IV7tDTOJG3P9HYUu5+9ncjXE/5tLgm3yCtQJJTkeD+l6OERjPoYnK5A9z6iQPDnnXAgfUpXN" +
            "CM5VXlE+54Pm0oPV0dFRMTk5+XMhRMEVSexNcoz2IBF9uLOz8ydZvrKbF0x/aG9vv1op9Uml1KX5ykFwWfzl2cgVAExOTiYrKiqsMsk0KCFEKsc4NMLjiVVK" +
            "De3YsePPiUTiaiL6jHtslVJXHHDAAT9+5plnBorcpwYfL9quTN6JMqpt/LO7u/tWAGhqaqplsmT09/f3AvgVP6Zg1apVkV27doWrq6trLMuKSSljRJSQUtpK" +
            "qZCU8kwiqjIMYzcR2QBWSykfBnBvb2/v7zM5FdauXVu5e/fuVVmIw6QQYovPudqUgWSsiUajlX19faM8nke49d9cnx23LMurqSeUUmaWeVu9du1aY8OGDSVH" +
            "OiYnJ48kogPKvcZiWzxZpntawTlY8zWvppw35jpozSevQSsHwQoBOJ+9FR92EdYwdHPgDp/zk2/oaJLJ0ib2NG2Bbo+wBUA3dAXNBBMQax6fywh02NMhlauh" +
            "JSNa+VHD4xVhspXk45pgItjHjx187M8AeJbJ5FzqbVXk8NIUkh/ihOtN16LAIVsTHu9WsSRuUXmwJicnTwVwSrFK7U5DXSJ67fbt2+/N93udnZ1PAHhFW1vb" +
            "pVLKTxHRIZ4WJlOeW5bVZRjG27u7u3NWxBmGYadSqclQKFTy+CilpGEYWQ2PbduNRGQ4+0xECIVCuwCIurq6Hw8PD78dOq/UMdgrhoaGXg3gO0XuVpPHgMOy" +
            "rMFMHizO/yrd2BCNx2Kxjt7e3q1KKcrHBm3atGkSwCQ3RPbLNfoxAHHKKaeIjRs3Npimaeci0AAwNDQUB9CaaVFgGMbuioqKXp9jeN627ZS76o+1y9oty2pn" +
            "GxKRUh7sHTOe61sGBga2+cwBkUkHSylVvWfPnrJc50KIc0KhUChTxarntzcC6CCiihzXS6ypqSk8MDAwWa77isk3tnwI1hjmL8pJsFZjekuFDbziLBVhAK8G" +
            "cK2LJYcBnMPkIV8DaEOX5W+EVuZ+DFpa4nn2PE1iYaEeWsjudOjG2mt4LEJl2HaKx2QjtOr8g9B5Y52zTDLrc3iwiiFYfgTFS768i4e5wLzPwVJKvUoIUYqm" +
            "6BYAl23fvv2hYr7c1dV1Qzwev8u27fcS0buIqN5r1JRSO4UQb+ru7s6rV5thGNKyrInZChGyB8uLQQB45plnetra2q4nove590dK+fbGxsZfDA4O5i2AyyEa" +
            "2Lbd4DHmSim1K4NBjpZpntjcU+8kXsCW9Trp7+83w+GwuW3btv4c9o54DFYLISozkX4p5ZaKiopxn7nxvFJqDB5tMCKqDIVChwDY2N7e3iylXJlh/twH/3xk" +
            "yjJ2VZOTkyUTrFWrVkXGxsbOcvcEzeYYUkp9joi+hRypNUKIJRUVFfXIXQxUkA5WCPmHCOcryhkiPATTQyn3lIm0jAJ4FXuQTAAXQLecOSnH9yagdVAehU5y" +
            "X8/Eaq69MqViJXRe2WVMbGfCwDp9No/nx//yTf8+aM2xv2RYUZYbTTmOrxSCRS6Ctcs1v7xonMcEy5grgtXY2NgG4JwS+gwOV1RUvHbz5s0PlbIfPT09OwF8" +
            "IhaL3Qzg0wDO40pBSCkfAXBlT0/PfQWs8hWAZDlCY0Qkc4UIlVKNXm+HUmrQOf9Syh8T0Zsce8O5WGtDodClAK4pwovhDRFahmEMZLBzZakQU0rZADqEEPfM" +
            "xFxMJpPk8opl2w/i87Iqkw4Ue422bNiwYZqNkFIOElE3EdV7ekeSZVlHAbhhcnJyuWEYvr0FhRD3FersIKJqy7JKdiGOjIwc4nh6s81tJpgPSSn/bhhGPlwg" +
            "Ytt2jBffOU9BvgTLzHNlO19V3MvtwTrEZyDLeTFZ7Kn5GHTVSSZC9RSAhwH8h/9u+v/tfXl4HEeZ/vtV98zoti3ZkmYk28F2LoeczgEhkHAE2ARCgM1ysyzL" +
            "sbCw8GO5F5ZlF9gry3Is17JA2CVACDckARJCTAjkck5iJ7GcRLas0WFJtmxJo5nu+n5/VHXUanfP9BySRnK9z9PPSD09fVRXd731He+HpUuzXwhrzjuhYtGW" +
            "oj5Yuya3l0FpvvwQSoNsIev0larBVo77Loxgeda+MUTHSi5VqZA4LsIl08FqbGx8LjOvi+NuCBvEiOirjz322G21Op+hoaG7AVzW3d39atd1TyOiu/P5/A3a" +
            "vVTOYG1bllUrqyXncrnZUhasYGakv35eNpt9OJ1Of1sI8fbANn/d29v7naCCeGhHcl14g2VQx4mICpZlHWXBSqfTyRr2/VkicqIsZYs+8CkNrEiCgQhl8mw2" +
            "m0un07uJ6OSjSIFtP0NbuboR4kWQUk4mEonQ/m5ZRQ1UjYVCoRZeiRcCSMWpCUpE146MjBzIZDKHEHAph2yb8BIxSvRB9rVvzQhWPVuwaiXTYGMue8/DMOYL" +
            "elaD06Fir64IsTBIKDffT/XyIKJrTy1nPA2qOPS5dXI+PZrsvQHAd6BEGx9ZgONkSo3zZezLizdb7bP+NPksWJNQsWph12ph8eU04pbKoSV6d1xCRGXH5+iY" +
            "lbFEIvGFBTgvOTQ09K1qdmDb9loiqlUtQmlZVqliz+3auvHkAM/MY4E2+y9mfo2eZHnbnCmlfAnKL/m1xj/QMXMhrCAyETWiSJxSGWQGzHzYcZw/JpPJoaV6" +
            "YXk1APW/W4r0TUgpn4jaDVRISZjV58xMJvNGZn5dsO9oq9g9e/fu7Y9upnD5ESKybNtu0pPAymbmq1atgZIwivN8jgohfqaf8YlSsihEJKSUcdXcWUpJcTpp" +
            "KubLfTkSrHKxHvOz+AClSl5tiYVmTaxugnIR+snVGJR46GVQLqyPaovVSiRXbwVwQx2RKz9aAbwFwG+gCnwnatw/e0PIv1uhBasQ6JOWj1DloJIaokheagna" +
            "1lnEZ7gsbNiwYbWU8oJKNYoA/Hzv3r2P1ePDZtt2xrKsVI3qKXIymSwWjkBCiKNchEHZhKGhoV1E9B3/wC2EIMdx3hG3b7quy1u3brVxtMt76siRI2Hj1FpU" +
            "Xpw+iDbLsi5wXXdVlZP5WsAqJrSp3ZlPFPk+NJNQl7T5mhDiogiCd1PEpImKWbCIyGpoaGiu5oKTyeQrieiUUs+rp9M1MDCwX1/XZMxnuqYeFaGtV3Ey1eqV" +
            "YHkp+7XAszHfmsdQ7qNqHp6naVLxL5gvCvowgI9osvE6qLIyK1VXKgFVpPrLiBfvFxycPZmJGczPhFwIpKE0yr6L8ELflaABqg6kH3mouLpKCdZ44Dlu8n0X" +
            "RbC6sDSZhHVb7Nl13TOIqFL3kSSin9XtrJMoE1YbrkLLjXQcpxjBShDRmuBgjRDhT8dx/is44Akhnt7e3n5JjPsFABgeHk4x82r/ORLReCqVckIIQRdqIFGi" +
            "yUcLACaijwJIjo+Pz2pZhcQi92HZ1dXVAaA7SsGdiHLM/HiR+9onpXSLXW/Eu+fmEsQmkhCiiJp7nDmDEOJVZViYPPV7VwhxJOY9jkOwygpyX7XMCVaxlzOX" +
            "uY+XBtb1A7ixCvL6DqhgVf+L5w9QKbk/xtLVhltMtEC5BN9YYrs8lJDrg1AZm/1QOlxjUPF/jn64PXdYg+67XXrJQAXKb4HytVc7Y30ZVBD+q6GySKtBO5R1" +
            "1I8jUNmfPRUQLBfzzey278UlEV3UuUkTyMUuelu3BEtKea4Qwi7XgsXMcF33kOM4d9Txs9dRjVp8YKB1p6enIyc16XQ6zKIkAxMBjxw9lMlkvktEb/EFWAvb" +
            "tv8GqtRWKVckaz2pROBejmez2ULEoFlLi7Rk5kczmcwHmflmKWVjOp1+CxH9YnBw8JGNGzeu7u/vP4wFdMXrpIPNJd5z467rjkTOXB1nDxHNWJbVUoYbeff6" +
            "9evv99V3jv0cE5ElpayYYK1du/Y0IjonTn+WUmahvE8e2ZqNY8nVFqyiJbuUti3HDnJvQ2kNGsbKdxGejqODzr9VIQlqA3AlgDf71t0NpfdyLWpXbqfesRrA" +
            "/0Cp00dhL4BvQ1nw7kd1emsJTSI2QtXPOgfKgngyKnONnQ5lwXxZlSTr+JCZ236oBIZLfeSnnPioAwEy74+5isqCSWlL2oOL3A/iWBuXSqbhxEpJh+M4e8bH" +
            "x0fq9eFjZqeG9RQLHR0dfOjQodBtGhsbE9PT0+2B2oP5MILlWbFs234VgFafbtYzu7q6nj88PHxdqVOanZ1NWZYl/IkJhUJhPKyvCSFq6/YR4kVarR0APkRE" +
            "ri5f84p0Or23UChs6urq+rge6E+2bXuTZVm7XNf9SXNz88GZmZk2x3HyR44cQUtLy5Qn6lkmwXKllJuFEHYEwUA+n39ifHw8cqwZHR0dbm9vHxZCxCJYOj7r" +
            "5h07dkwX4QmyhAWrYgu6bdsvJqKGmO7Bm7PZ7GiZ7yA/Ga9Jdn5cC5aLle8ifEdgEDwAlVlWLjoBXAWlbQUoH/i/A/gmjq3SMq26/V4W8f00lMvwPxEvLTYO" +
            "ClDB3w/o5et6hnc6VObJpVBJDOWMOifqe/ciqISHSglW8Bl7EKrckAdP6T0uwRoJIfUeHke42KhAeBHzeiBYSwFLCLGu0h8zcz/qWCaFiPK10MDSA9bswYMH" +
            "I3c2OzvbGtRjIiJndnY2NKB5ZGTkwUwm8z0i+kvvHG3btpj5bwD8skifsaFifZLwFbPWRY0nwiZnnshorYoxBzIgG3xt9HQAT9fffw9Ag23bwiM8Qoi/n56e" +
            "zgshWoQQ32pqanqeZVmFTCZznZTyOtu270omk+7s7GwpggdmJiHEphIWyidKWANnpJR74r4TmFlKKW8ssY1bhKwJy7IqtWDZzPzcuBMGZr4+0BeTce4rEXWv" +
            "W7cuOTo6WpPnWsS0YEnUt0xDMctbHFwAFXzux1dQJECwCLm6RpMr1tabCwF88RgjV81QRayjyNXtAF4AVYdxYIHPZUYf7x+g9MZeAuWeLecBOhsqhqxSkbww" +
            "K8kOzNffssskfsNFCNaeIi/WpSBYdSnTcOGFF5KUsqL3mhfzU9cvvxLFmcudvFiWFWmdKBQK7VLKROD4+UQicTCSdTvO5/ztr4nCc9Lp9LMjGbFl3ZdKpR4m" +
            "osagXlQymRyPsOZ01YpclRqgfWVlmohIBAjZWiLKMHObEOLNyWTyBCI6RQjxfiHETVLK301OTj6tRKyblx3Y6Lru5iLthFQqVWr8cpPJZF8cN7LeZtC27dtK" +
            "jLdFd+S6bkUEa8OGDRsAnB7nPjLziOM4v/H+37ZtW4KZ18QiREJ0NDU1tZQ6hCd2G5dgUYwXZD0ThGrUYddqK4rfdPlHva4ctAD4BlSx2H4AfwblItyLYwsJ" +
            "qJirqFTaL2pL0u+W4NxyAH6mid/zobI64+I1mpxV0jdPDXme7sJ8PatyCcZw4GW2KjBzjdJM2oTFL0sTN4twUV2ETzzxhE1EJ1Rh2anriglCiJqcn7YaFLRw" +
            "afhDn0h0CCGCcU4HC4VC5DmMjIw8wMzXBo5lCyH+JqqPDg8P37l3796slPLJuCpPYiNCm0oIIWpZh7Bia1eAHCQClpMEEZ2pYwIbYgzwjUS0uRjhkFLGUZrf" +
            "U0pPyufCvWVwcHCsxHm5xfYjhKiIYOXz+WcKIdpi9tU/jI6OPmnhHxwcTMRNZHFdNzU9PV2zQPdg7EYxglWvcUMC8ev1RVmdzvD9PwWlrl6uVsc/ArhEE4c/" +
            "AfB9HJv4ewB/GbJ+EkoG4a8REZexmO89qADIS6GsaHFSeC0oqY1yg+fbADw1sC4LFeA+7SMfdpkkazhgpWoLtHUUsT8etUtZrzXBWgpUVMCciJBKpbieH0Rt" +
            "CalNnRzm2UQiUayt5hV6llIil8uNj46OFkqc4+eZeSpgBXpBb2/vBSVO6WSorLInjyeEOOq9smXLlgQzL4oFS7O50CXMyhVc9DPwb67rXhSDYLXh6Nq1fnIl" +
            "ES+koY+ZZan2kVKCiH4VkysUa59KXYTPKNaugXP9rf+5PuGEE/LMPBjzuU5qgdWqyZVHTppjNlo9B2ZXMyPfDRUrNKMHpg8A+HWZ+7hYk7IfQWUi7jpGydXb" +
            "AXwoZP0+KIveV+vsfPNQwqKvjPkyOgcqlqscnIj58hyAyiQ9oo8vK+zDw5jv5vQTrFmEiAhqeFmXi4m6zCJMJBKlgnJLzuqXgQWrVplshRLlRtqDbUJEY6XI" +
            "9YEDB+4F8P1AUeuE4zjvKjbh8NdF9CwwYQRrYmIiWWtto4W0dhERCSEu7+3tbS/S91wAx5UwjhRs2x6N0Ud2E1GuWH/W5GscSiOw1DVwCaJWdpD7xo0bGyzL" +
            "OidmGxaklH/wr9u+fbtDRHF1sEQtkyL8+jmlZnn1KnxJRQanOEyzABXgfj6UJlW5qswpAP8M4AcAXo/FT4GvF1wKFcwfvBc7oURUf1nH534DgL9A6ThDT8qj" +
            "nNH1DITXtoR+plwfwSpnvxOY77YP6rc9GvG7RgAnLHL71iXBSiaTjNKSAMsWzDzLtTPdFJqbm2WRgbM9hICOx7z3n9OFh/0D+qVr1659ZpGBMFjixdV1D4Pn" +
            "tRqBgsbLgGS93JelGPo8MfMWRFiidbxUoVAolCRYs7Ozg2HtFoLb9u/fH8cKJItdWyUyDY7jrGfm42NmDw4WCoWdZXCEsPOMo+Ye20UY54IXUthxIQlW7HsI" +
            "5bKppETKpVDumDdieSYC1AInA/hSCFm/B8Dlum3rHTdAWbNK4SLEKy3l4azA/zOY02cpoHIXzizmZxK2BWb8uyN+Z0G5CRcTTozrXPQYrJ07d7pENAODODP7" +
            "2Z07dxbTBmqPsHqURDabvYeZfxiwYiWllP8v6t0uhGgIuN4KYcdLpVI1ERldZJLFKBKiIqVkXYMwVeR+TM/OzpaUGJqYmJiGjsMqQVx+jRjWXiIqxROaK2iP" +
            "s2IagsDM909MTBwOIUOx6nhKKUuKjcYNcC+HYOWwNKUAyrmOpYANJSL6N1g5hZjLxRqojMGgkOYfoPSvdi+ja/kiSmc1dpZBUAhH17a8B0rFP4wwleOuymO+" +
            "WzNYkeFRRGdKLoUFKw7BWmy4UsqK6qJ5td7qHGuJyK7RvgrF+qffgkVEsG27rCxLZv6slHLGv49EInFJR0fHhXEsJUTkaJmG4H5rLTK6GARrlohGo54JrX21" +
            "tsRuBltbW3Mx7+ueEueTl1LeHud9x8zJYkRNl+EpF0+j+D75B8P6KTPHLmelEyhK3qa4xCQOM8yhwliFRSJX9gLst0WThjOhxCqfCeVCPFGTioSemX8bCy81" +
            "UM/E9l+hZC78uAOqoPUTy+x6hjFnXYpCChEFVkOI5wcAnBJYfx3C3VLlEiw3QLCCenZ7ipD+E7C4mYRxLFhLMkkiokq1zcDMi92O5T2cKnuOatRORQPmhRBH" +
            "WbB0DFYsDA0N7SCiHwVqFCYSicRRVqwLL7zQBrDFvy0zzyaTyYMhu163hBPwStv6iOu6Z3R1dW2MIAD7mfkPJW7tYwMDA3HDevqKkSJmHiwUCiXjijdu3Jgi" +
            "ok0lNisrBqujoyPDzC+PO+lBdPzzr7TwbUnoIPdEteTKe6nFtWDV83TNqrYhNE4G8D6oYPX7oOQafq8H3ZuhMgTv0x3yt5pcnIyly4BaarwBR2cM3gPgFYgu" +
            "11Lv6ItJnqKQgSoWfStUbJ7fjD8F4Ce+/5O+l79fsqEcQughaME6CCUXEobjsbg1Cd2Yz+KiP0dSyicqDVMionN6e3vrNoCambtquK9IC5YmPO2BdoWUspwq" +
            "GOy67udc180FBswXdHZ2Pse/4cMPP5wionRA8PPg7OxsPuQeLccYu8Ou66aLkNn7iahUBYGHYltZhOiLegb0+jvGx8dLemiam5ullHK6xDPTXA7hTSaTbxFC" +
            "rI+pf+VGxZO5rtsRZzKkSWt3V1dXTdzKNuJbsNw67YzVxGCt1RaGE7SV6mWILkYsoVwus1D+8YNQGWW7oUq8uDi2cIYmmCLwUP9ZkYF9OaBc7aAUlNvwfCjx" +
            "1BdC1fsLw3bMDz5v8vXdQxVMYvwEqyUw68rrY50VMatPY/Hc2nVrwWLmR5lZeqKQZVqI1uTz+QuhrNj1aAmpJcGKnP3v2bMnAWCNNwhq2QEOy+or2pmHh+/s" +
            "7Oz8sWVZr/QptCeEEB/Sz04eAFpbW52ZmZkpTyBTl3AZX7VqVWF0dDTYBoellJKZxXLI/NTYXSgUftDW1jYUcS8OqO4nELDi+bW2YusMuq77kBBiuggXuDEO" +
            "Wcvn8ySlTJSo+des33kl33U9PT29zPzmMg0tn+/s7PyeEGIvM48TkWNZVouU8m1EZMUhakS0loiaUFz7M3YtwjiaOPVswSqHYNl69v4cvZwPVRg4EUKm9mni" +
            "9CCAx/T/g1CBxdN6+W8o9+CxRq5aoOoq+uMA9kIVRt6zzK9tdYxtnq37zSYoC+aJJaxaDwG4GkoOxAkQLOEjWOViNGSyNOZ7AURZ4xqhFN0frSOCtSSjnxDi" +
            "QWY+TESVZJqREOIVAL6DGsaotre3n0xEZxFRBxG5lmVNEtEwEfU3NTVl+/r64lg7CRXIcXgDNjPLAOmNtARNT08nUqlUR4DA5CtQumcAn5NSvpSIUr6B+qLu" +
            "7u5XDQ0NfRMApqamugBs0sTKc2ON9/X1hdUhPMzM7kIR+GAcXpyCwqXa33XduycmJv44MRFpAPwzIhKu614phCCoWLsuABuJKCOlvNu27VvLOOYTzDwohNgS" +
            "FEaVUo4LIW6MZXY7fNhm5rYSRL1p48aNVn9/fyFG275VCJGJa2HW/W+zZVkf8t8Lj4TH3Q8zN2rr72jEcWIn59qIVwS3gPoOco/jItygCdEFiHaLMpR78OsA" +
            "btODXrHr3qgtX784xgjW+zA/7moMwJ9D1f9b7uiJsc0Vein2vAxC6cZcByVREWYtSviIxXQF5zqiJwMC4e7+PUWsRVsWsU3jTM6WhGBls9lsd3f3Q3qyVQme" +
            "29nZ+dSRkZGaFNBOp9NvYeZ/A7DKp6ANAC4R5XK53Hgmk9nFzA8R0f2u697d29v76I4dO4IDFjFzqgyrDQOYZOY7mfl6rR31Ad+gEmnZtW27kZlbA/FTTqFQ" +
            "KDuBYGRk5I6enp6fArjCZ8UiIcS7N27ceE1/f39OSmlZlpUIEIGJMNLpuu7ptm0nAtadqknQQgqXElGmxPdrANw0PDz8Rf8Y2NXV1ZBMJlfNzMxMDQ0NzZTx" +
            "DEx3d3d/n5nfBiDPzAmtLG8R0dey2WysaiSFQsESQqwKI+w+otOay+VKGkQ2bNiwxnGc11c6Qaiy/T2x0T9Wuy8b8VJYHdR3kHscC9bFUC4c6AfxIQC/AvAm" +
            "bbWQAD4M5faKiyNQLqF/OoasWM+EUj/3MAPgrQBuWQHXlgDQG+NZ8K61Vfe/GT3byUJJfTwAZfksFYPif6Yq6T+emntKPwNBgtWnvw8L2DxuEdu1LmUavHFB" +
            "CLGdiM6vZNAkomZd2uXN1Z5Ib2/vFinlPwohVoWci8XMzczcDGC9EOL5zAzLsqaHhoY+gqNLe0kimoh5DWDmvVLKS4aGhh4B4KbT6VcHZBMiLQ6WZa2BL/5P" +
            "W5YKtm1PVNAMUkr5WSK6zD/5Z+ZT8/n8swD8KplMCtd1552/EGIshKw2MfMbakSGmJn3Wpa1gYjIdd1Z5QUVCc+K5QmeVhHTB2a+gYh2lmojZg6aytzh4eEp" +
            "VFjSbmho6KMbN278LIDczMxMyrKsNczcYtv2Q3H3MT4+nuvo6NgJFX7A3jnatv2kpY+ZU7FeGI6zjYh6F0uBP9ilS2QSxq5FWA7BqlcQytc5+RRUAPJxUOrj" +
            "gIqp+u8y9/MolIjmSZqwrXS0ALgyMJB/FEpkdSUgFcOCdQRKUHbUR+wlKhOs9Ad/V/KMjUDFpUQRrCc0+QsjWBv1s7MYb7C6dRHql/4NzPy+SiQNNAl5bSaT" +
            "uWZwcPCmSs9h69atyUOHDv0HEXXFDOj1/mxi5k9kMpkThRBXDgwM9PmYyoRlxQ5PPdze3t43NDTk6usKFm4u1r87/NtrS8Xk6tWrZ4aHy0/SzGazf8hkMj/X" +
            "gpteO1tQVvJfua57jr+v63swEWJZW+267lNqNEiPEtE/OI7zbgD/adv2Ltd1U1LKc5j5L4lIMvNOZk4z86naAkkhFhzv3oRaeJj5eiHE8BI8Bk5/f/9QYPJW" +
            "LvLM/IZ8Pn8mALYsq1UI0ZrP51cR0SlElAbw9eHh4ekYz9WFRCSWgmDpe1LKvS6L1eYsl2AV6tyCFSeOzB+kuUsPPP6ZVyXXeLse2K44RgjWO6CkKjx8GeUX" +
            "xa5ntEIFgBfDE1CChk4NJh4ion/GxSFN+FojnoMJ/aJsiyBYKSxOhYYl08Fqa2s7N5FIvNq27ZuGh4d/HjGg39Xd3f2AEOKsSl7oujjv57u7u184NDRUUYLH" +
            "wYMHP8bMlwUH3ZhoEkK81XGcHFTJLm+gKCcGiiYmJuyofsjMs0VMTu1+l50XdJ7L5SrN4JPM/BkAL/bGJ31fLlu3bt0WbTmiQFB9mIr7Ou3uqnrAZebxmZmZ" +
            "HzU2Nv56cHBwn+/rO7u6ugotLS3f7Ovrm9y2bVtiaGioS0q5zXXdcyzL6oLKrN4G4GIi2sPMa6SUjUKIE/XzN6Sv5RdE9B0iaohzWvX4Ah0fH9+P6AxyC/Es" +
            "9TaAZy2p1aZ4gghpWRAZ50LiiLDVswVrA6KVtTniGrwaTrO+bVKIF4/mx21QpXFeq4nGIaxcPBUq9srDbwC8H/Ut31FJXyr1ctuJ8jMNo9Dgs4JVUgUgr/tf" +
            "WhOs4LOc04QwTBi1Vx9/MQhWnBADsRCDhmVZm23bfpdlWe/s7Oz82MjIyCdCNssB+BbCMy7jzHZBRCcJIb7b29v7Or8VKc4uuru7/05K+UFN1ipjsK47aVnW" +
            "NwKkKNb7SA/ujVJKKrJNoUgbtIfcu7H+/v6Kx41sNvv7TCZzHRG91GfFarFt+/MAssFgbGaeZ8FKp9NNrutuFkLURGSUmYcmJiaOTExMzGvT9vb2FBE5Z555" +
            "5lRfXx90LNyAXn4S2LZtfHw8t27duqQQYp2U8pJEIrEHwIMNDQ2HPYI2OjqaxMpErDCIrq6uXgBnLJF7MA7BAhHFGvcElr+LcGMRYuR/uPwviKTvxer6yGZL" +
            "mcceBfBjqIysK1YwuRIAPoY5rZt+qLirlaZe/5QYz8ODNTxetQTLwVx5kLBsWhfRIrgtCGgXLTDBWqoZuauDoIUQ4gMdHR0nhm1UKBSukVIOVGrt0O6fpxUK" +
            "hV90dna+esuWLSUna+vXr9+cTqevIqJ/QhVZbpZlwbbtb+7fv//+gAWno4zddCYSiXSRAaVYDFZ7SLuNVzluSCnlZ/1FnXUbv5CI/iLY/JZljQV+/GwAzwyJ" +
            "Varo3kop9xUhCHTttdeWPM74+PgkgPzo6OiR4eHhx4eHh78wMDDwi4GBgf19fX2TAHDo0CHBzLREz0pdwLbtC4iobSnPQUrZVeSZZACpfD5f8p7HJVj1LNbW" +
            "WKQhWgPX4LdWQRMEP8GqZMD5pt7HOysgaMsFzwfwEv33DFTcWjUlcJJQMgf1huNKvLwkgB01PJ5fd6ZSguWfuYfFEA0VuQeLJZJZF6VyiKjFsqzQAsJjY2OD" +
            "UDIaVQ3ERLRZCHH1kSNHtnd3d3+0s7Pzsu7u7rN7enpO6+npOW39+vVn9/T0XNHT0/Nfruv+Tgjx+mpn6o7jjAD4bPBymXlTGftukVK+KnKgEKKY1bY9pK3H" +
            "q71fQ0NDv5NS3hBnfApasBKJRKcQosmyrFr1q01dXV3Pjvpy27ZtMKgZuXlOmc/dLJT36BB0kL+XcOAtFbwrOjdu3FiMG9nFLL7+F3KcKMh6zpBLhLDLgh5A" +
            "GkIIlj8oflIThla9bl0Fx78dqhDm86GUzf9rBfX1Jk0aP+pr538DcH2V+30egHMAfLwOCVbRSShqK0Wx2tdnKxmQgkVhyyFYiTokWAtOsoQQmSIz5/9zXffd" +
            "UGWHYpOqwIvZ+zyPiM4TQjAzz0opWQ8eREQNPr2pit2CPumBn+7bt2+eJMeWLVuSk5OTTylzl+/p6el5aP/+/T9EwA1ezILlOE67bc/veq7rjtWi3ziO8xkh" +
            "xJ8Eg+599xMAjqpDKKVcgwoKC0cMthBC3JxIJO4z9GdhsWnTplW5XO6iOLIaXvYrgNcmEondUkrhum4rEZ0rpTxBj//riOipzHwCEbWWMVHqSiQSSVQZQhE3" +
            "a6aeTZKJkJe5Rxr95NEfb5X0ka5xKCVugdIFNKOsCP8KJVz6twC+X2RQq3eshnJ3nqhnpUMAzsOcRtBNmmBVi0uhguU/hfqxjloxCNb9UDFPtcIaXz+sdL+l" +
            "LFgjRZ7pNYvUtnGyCBfMcOW9jLVW0i+jNty3b9+eTCZzLRG9qZpU+wD5orCg5VrFlwgh4DjOnUeZdAqFRiHERn/mWpznX0r5nUwmcxUzO4FryRc5hzAL1kQt" +
            "rm9sbOy36XT6l0T0oiJtVmhoaPATOmLmOwCcX6t2Zubde/funYDBgiKXy51NRBvKuC/XZbPZoKjqI/5/Nm7c2FAoFDYw8zeEEHH7ROvU1NRqbYSp/PlEndYI" +
            "K3NgDJLGKIIlAwNRIWABWFfhOdwCFYt1HIAPLaP+3KbJ0/sB/C+A7wJ4nSap10EJqJ7tveugMpSmqzxmA4CLoAKzG+qoLVJQMVjFcBtqa831CE6+CoLlfwGE" +
            "BV4WK8GzWHEOSxatSkQFZp5i5kkA7x0eHr6jxE/+nZmXxQRJq34/1tzc/NOQgYcQL4EpuM8kEb2FiN4esEgVirx/O4PksdwyOcWsWEKI/ywWZM/MRw4fPux/" +
            "L3E2m70trsUi1iATiPEyWDA8XwhhxSRBzMw3l9qov78/Nzg4+CgRXV0GcUvWopZnXNt0PRMsEfM7f7mfhI9gTdSAYEkA/6D39VYoa1ZdvpOhyru8CcD3oAK2" +
            "r4bKnvoVlL7TuwFcA+BxTYS8dNl/Qm2kKE6Gqv1oo76q3Hcjuoagd49/V+NjrvX1zUoHpMMxCFZUsPGqRWrbRIx3yILUOyWiG3XK/Lbh4eGvl9p+cHDwUcuy" +
            "PkREst5r1zFzgYg++Pjjjx+lWXT48GHJzLOVXEPY4EZExSxYe4noMICcbjdJRDXTctq/f/92LcAZSjKJaDyVSs3r4729vY2ojQs8z8zfJqK9WOHB5UuNbdu2" +
            "NQkhXuQ4DmJqwY1KKWOXBHJdd5fruk7M90aiBMGKV0h7BRAsinl9YRasYAzL2irO4yEo8dIUgE9Xua+FIA9vgrJK7YTSr+oC8I9QJW9eCZWmPhJo19foNvw1" +
            "gK/U6Fyerdu/3uQdTkLxmI1B1DbAXfgGgCFU7uv3B8c7EQQs6qXStEhtm0ZpCZQDWAB38djY2OGxsbFHRkdHY0sn7Nu37yohxJX1PBhJKWU+n/+7oaGhayNI" +
            "j1ecvhZEDkKIqH25tm2/TQhxuhDiWQBeLIR4GRHdXMPLdQFcWUSLayKTyRQCBDPFzF01cBHazCxc1316R0fHSk1iqgsMDQ1dJKU8MU5/lFJCSnnbyMjISNz9" +
            "FwqFR13Xjat0LxCwzPrGRS4hvDvXeVDHdcJqTLD8Fix/doDfgtWB6tStvwBVkudiAP8CVT5jKWs4ngfl8vtTTaiGNVH6NoC7S1gMNkCVAcoB+HvURi9JYM66" +
            "dwT1lTxxUokJx3aULn1TDvxZfIOoXFtr2jdZCKs/VqyOqL1IbXs8Smcr99eKENQCnZ2dHxkcHGwVQrwtTHV7iTEL4ENjY2P/WcSqxCUy/8olWZH3pr+/Pwdl" +
            "8X58oS44m83elslktnslgnyWBkgpD+3YsWPeJKKhoWENEVUd5K7VxMebm5v/N5vN1k3/XIlwHOdiIYQV9zkTQtxUzviaSCQOMvMoYljuNYnrKtIv8nGV3Ksl" +
            "MUuNuC7CSd9MviUww/fQBhVTUKl+yzSUXMOvAfylJjFfXoI2OQfK1fdn+h7vBPAJKLdgXMZ/AVTQ+1UAfl+j8+qBKo4NFHddLRXBKoZf1Zgs+wlWtgqy6ZEq" +
            "ifD4uGIB5tYite15MbbZVU8vlR07dhS2bdv2rv379x8hovdpq1HFGX81M+W47oBt2+8eGhoqWp4qlUq5Usp8rQoTF8siXCRIKeUnAdzHzJ3MvI6IOpm5S0p5" +
            "e7CPa+tVskakuLevr28WBguJhB634vRFMPNULpf7TTkHGB4eznd2dg4iRqF7IQQsy+qMOD5DuY5LHtOOOWiIOr4xIiYxnISS8F8F4FQod1AuMGturZJgASqD" +
            "4V1QsU3/DuAxPTgvBjZABdm/UQ/g90PVDvwxytdZOlu3w+dqeH7Px5z+1VAdWSwSULFhURiHUq6vJdZhLsh8fxX7yelnOIpgFYt/WoxBsxkqlq/o4AlVTqSu" +
            "oFW5379u3bp+y7I+hcVLCohiGL9JJpPv3LdvX8lYSMuyWEpZkhT4VNK9yeYBAE1E1AIgxcw2ynCJLCSGhoZ+C+C3vvd+oqOjIzk2NjYdcv3dUdIOFeCszs7O" +
            "LsdxEuPj42HCvQyDqrB27dpTiejsOFmvOu7u/vHx8b4yD1Ng5tjvWiFElAWLAcxallXyvouYL9lEHd+bYnfDCsz0vWKs26C0nG4A8DbfNi01mtX/AMqt1ggl" +
            "XnjmIrTDJfr6/gpKYf7dUAHq30JlIparAfwBwH01JMIv9f0/gPqJw2qDCryPws2IVkSvhgx7WZT9VezHkx9xEJ5SnCoyCVmMWfmFULIfxTAC4M56fcGMjo5+" +
            "AcCLmflBHfuxuC84NWO/NplMvjwOuQKARCLBxeoHBgjWmJTyo0KIs2ZnZ0+3bftkKeXZzPxCAN8mIpJS1pt7TAKYHRsb84tFzxscqQbmKz3g99q2/b+2bV/U" +
            "0dFx0Zo1a1al0+m1ADA+Pp7zkXGDCmHb9qVCiFQZFuKbKpkg2radjWvVFUJ0IuDlu/DCC+G67pFCoXAkDsGy9Qy4lE+yAdXFJi2VBSv43Weh4qNOxlx2nGcB" +
            "8NKaq7XWnQzg5VA6T1momm/XALgcylW3EHg7lLWsCcCPAHwYwMNV7vMW3S7VWvT87XKh7//dddSHtqK4iv+PFqDvr8dcDOTeKvZT8H2ORxDlqAnSkUVo29fG" +
            "mLTcjNrqiy2I9WT9+vUvdBznY8z850SUWshaaT5uMCal/I/m5uZPl+Om6uvrk5lMJh/jOHuklK/xy1eMjY0BKt7w4Z6enqcCeLUQYlkRCGbuqmXMHBE9Xwhx" +
            "ihBiLRH93HXdvkwm83sp5QVCiIu6u7tPEEL8fO3atbc/8MADUzAoB0kiujQu8WFmx2csKXu+VMxKps/hCWZ2iaint7c3MTAw8OT4t337djedTj9s2/bUcccd" +
            "5/T398ciWKXgzYLrUdE9bpA7oNx1l0AFfq+FcktshlIqR5WDqADwAQDv9Q3WrNvseADXAngFgD/W+Pr/GsDn9XE+COUSrMV9+j9tVUjViGD9OeZi3+QCks1K" +
            "sA3R8YgDAG5cgGNu8BH8aixY3sB3COFB7h1Frm1sEdr1slLvSyiLb927Wfbt2zcI4K3pdPpbUsq/BvAnRNRWqzgnP7FyHGeciH5g2/bns9lspfUvqcSxRoUQ" +
            "r8pms3cVGcwSRATLspZbDFKmxoQNQoge/e/LLcvKA3ivp9kkhDgHwDvGxsYe6e7u/jmAXUS0h5lbAKwloiPMPNDU1LT7scceiyzCnUwmeXb22Ar36u7uPp2I" +
            "YhV31kkNjzmOc28lx7Is60AxCzQzPy6lfAURvQfAJUKIhsB7lbPZ7DSARwYHB0tbzBBPOLJJz0LrkWBZZVq3noDSdPLwEd/fU1Vc4+uglMmDLzhL36CtAH6q" +
            "t7utRtf+Yk2o8lD6W9+sYbtK1C7w+DhtyfBwELUtOVMtigVXfh/K5VprrNefk6hO+d/V/WwU4TFt64sQm5EFbFOCqmxQKpNrJxYvRrEm0MrRt3Z3d58spbxc" +
            "CPFCItrmz1orh3B5BM113SNSytuJ6AZm/mk50hJBbN26lSYmJhJFrDiSmd+/f//+u4q+BKT0SN9ysmBZAMaY+QgWqD4sESW99vHdQ5uZT7Es6xRd6iUvhLB8" +
            "Y1RuZmZmfyaTuUlKOcjMm4no50KIB2ZnZw+nUqnOfD6/C8cYiOi5QohUXNc7Ef1mdHS0Iuu767oHdJA6hT2HjuN8aXh4+K50Ov0UAA3M3I4qssdtzM+ii0Ir" +
            "Fi/jaCEtWGE43vf3CCqLS0lpS1IUZrQF6/VQAefvgpJKqAZpAP8J5b59V43JVa3xBswX8bwXSjKiHtAK4OkR301DZVHWGsJHfAYiLE/l9H+CCpQPI1ibIn43" +
            "qycbC4U/gXKVl8JXsTiuyppjaGhoF4Bd27Ztu3JwcHAzMz+DiM4DcBYzbyGiFiKyAoHkXg3BKWbOQunnPQxgl+M4t4+Nje1BDSzG+XyeooK8tRXg+hNOOOFb" +
            "pWbhhUIBiUQCUsrlRLA8DbDGhT6QP2bII8q++50MtHsDgM1EtNmyLG/Af63rukcsy3IcxxmcnJz8n8bGxmuOMY71Y9d1NxLRxczcK4RIlbBCVVMLd1QL9CYj" +
            "9s3d3d3nADjTcRyhA933VEOw4tTaacXiaeZUMlhV8p0Fpcl0sW/dLlQWeH0iVGZiFJoBfFFbrj4DlWH4dKhA+ErZ8Xuh3JvfRn0XmG4GcEVg3U2oH2vo2UWs" +
            "PDdAqd3XGg2YcxH2o7pgc2/isxdHu9lsAKdH/G4SwL4FatPVUNbcUtpXj0AlYSxr6ADnh/XytY0bNzbk8/lOZj6ZmU8UQgw6jnM6EeWEEDlmfoyIHnIcZ3B0" +
            "dHQKC+AezeVygpntMAuWlDInpfzE9u3bYxE5ZuZEIrGc/FYMlQlpLWScXBR5jdGe88Yoz81MRO1SypNd1z2m9Lay2ezDAN7W3t7e1tTUdJLruqcT0SaoMJ61" +
            "zNxCRC4RDUkpb9y/f/91VdyfA8wsw9z6Ojbr45ZlSV0qhx3Hqapcjg0Vu1EKbTFelsvJgnU+VGmbizA/APjXFZ7DWSheV8+GMlX/N4A+KOmDd+jz+KgeyMt5" +
            "E2yDcglmAfwd6k8V3Y/nYr7GlAuVnVgveEXE5CGv79NCtG0z5jSw9lY5wHoEK4wsdRch/rtQZSHTIvjHIsTOPwh+CgsfB7bo0MKbe/XiFZf+/mKeg+u6FNav" +
            "9cDy0+Hh4bhZmwRAFqlFWI+wmHlbvZc6iiAAjzY3Nx+TGYnj4+OT4+Pjd+LojGJPTqrqSfnU1NRIS0tLloieEkG+m7znxLIsghLorsr6Eyd7J4W5wrTLnWC9" +
            "DqpkzMUBcnU9Ks9M2FzqfeezUtysScfnAZymz+UnAF6AeMWPN0OJlzZrcvZEnT83bwjch/1QLsJ6QA9UdmcYvo/a1x70kMFcbNLeKvdlQcXHhMXrXKitSWG4" +
            "GwsTV/MqzJc+icJNUMXFDRYAUkoSQqRCZukuEf13OaSeiGQikVg2VpVMJrMZwLmLbb2qFtq9eP7hw4fTpgfPg4MaeTwOHTo0kc/nX+e67nZPxsQj4n5Cri2K" +
            "ALCxmuPZiBfomoQy1/UtsxsTJF/PA/AlzA+8PQwVH/URVF4OJh2jg/iJ7DCAv4GSb3gfgJdABazfr4nenVDukwl9DR2aWF0AFSzeDSU58Y06bG//crYmjn54" +
            "1qtVehuh+5etF79Uho2jxXAJc9bUvO+7gm7nvCazeSjrkxuyeL95WcQM5aC2riyUZXC9nrQwqnfTeUkUj4Z8d1nEBIRRO3V+P86DsvqVCic4CCWIa0qPLBBy" +
            "uVwilUqt9mKEhBCe9equ1atX3xonA8r7HQBeZhYsIqJZqNCWukaI7tNlRPRfEc+zQQ0wOjp627Zt2y4eGBg4i4ieIaV8KhGliWgfEbUBEJZljTmOsxvAL6ol" +
            "WHGCjROocdrrEhCsJj1o+snV96BKyFQbZ1NK4flIBJG9TS9PB/BqTbI+5Pu+4Gt/D7ug3JtfrZAAkI/IeBkuDbpdWvSnf2nQS8r3mQqsS+r9eZ8JfYxNOLqg" +
            "8MVQUhUJH5kSIeQMgb/nvZe8ibp/0q6Jg6dqLnX7TUEFq0/pZVIT10NQgdhhuBYq+HihsF5f1yyqk2iAbv8DIZawk6FqSYYhC+DWGl/TJqiEgDhFzj+G2hbO" +
            "Ngh2ClWLrynESnLrzp07YxNbTczYcZzlRIaP13E7y/HWCSll0vTghYWOm7xDL95EteZxwbZ+MRdQXK2dMBeUu1wJ1kXaouLhagB/gdq4SUo9yY+ieKbUH/Ty" +
            "YaiYmTOhpA1W6Zs+BpVttgNKWb0QYsVI6mWVtsqshdLjWhOytEO5jlo1iUr6yJZ/WQi0o7ioZz3g2VCSGgNQBWx362VAk7Rqs7x69ecMqleIXwMldRDsX39V" +
            "hPj/GrWVnlgP4DsoXc/RI69fMq/4BTfhdEgpE0ELSbluM53t5iSTycIyuvbTiKhhubkIfRPFGdODFx0LknRlQ4lv5lC6HM7mZdhofuLzNN//U1DWrFq9NEol" +
            "CvQjnjvkMJTrJsp9swpKT2uDHqQzvqVLL62YsyQJ89xUhC2YXxCU9UtvHCpT7I+a1DygyfNBlBeo7mUtZlF9oPkqfT7+F8RpULFvUS+Sq2vYVhs0uTo3xrZ3" +
            "QiV3mLIiCz1auO5ay7KOeqcz89P0uyHWPWBmApCPUxakjtCxXO8bM0/btj1uevDKgA0VdDyB0v7qp6J+xUbjECx/sNp+1DY4vNS+WlG61JCA0m1ZpQetDfqc" +
            "N0BZszZiLjg6hdJWs2pnUWGxSzOYc7X53W45zMU95fR1vB7zM09nMD9rzIulCl4H637ZoAeClN7O+/SWRr00+z6b9N9+92ctLHKk992kie3z9PpZKPfcvVDW" +
            "RW8ZLvKc2Jhztw+g+nqAAvMLJXsVBaKsV3ehdoWrT4aSWTgrxrb9UBbjERgsOCzLWhucYGnF8XPT6fRp2Ww2touWiAoHDx5cTgTr/uV4z3SM3Egul5s1PXjl" +
            "EKwjUHE9xVyAMwDO0INL/3Lqs76/E4FZfC3xCObqGYah3UeuGvVA3eOzlGzSn5uhAuZT5U58MBd35Ab+ntX3eEp/Bv8+rJcp39/+7/yEqhBCvmQIcXw1gDcG" +
            "1t0AFe9Wy3srNHESPhIlMBdT5sWVea7QVv3/czG/8LSHvZowrcKcNImt9+t9+u9xSt/HHgAv0usOQWXo/R4qC/EuzNc6czGXTCFqQJQdzC/IfQ5U8H5UP/kM" +
            "ahNcfhFUHOCWGNsOa8K9EwaLAinlWtu2jypMrTMLX4/4MXDEzAXLsuRyuXYiulZK+ddCiHMXuzB3DSxYQ7Ztm+SPFUSwHKgg7xcUsWZcDRWMva4OCRbF/M4/" +
            "yHmutOkancODmoQ2RXy/GcB79EB8nLZgNGGulE5Bn0uf3lfOZxXyPv1LzrfMFPk8ord39H10fMRoIfvUXwVmzwXUXgyVq7iWM0PWTUNpYt2HuezFJt1P2jQx" +
            "W6WX1Xrx/71aE+l1AJ4BJWKb0+TiD1BB5Tfr58fLKG1GdcW0hbaCZX3rXo9ouY+boQpXV4u3Q1kjV8XYdkQT7t+a1+2ikowOIcRRBEvHJb16w4YNn9m7d+/j" +
            "Mfc1K4RYNhasgYGBmZ6eniullFdJKRuISPitREKIJ2PR6i1Oi4iGk8mkIVgriGABKjYiygIjAPyZnvHcvdzeM76//XL3q6DcGjfU6Dh79cB5csT3bbrtvqet" +
            "B46P7AStToxlUPi2CM6GStf346Y6GmAzUNmaQVwP4PbAuoNlPkteZmQjVJLBOgCdmtB3aqKxG/Ey7eIgifkJFOsQres1C+CTqM56tRHKCvnauGMdVCzYzeZV" +
            "u7iwLMty3fC5hxBiLTN/CKq8V9FYLK2nVVhOBAsA9u/f/+Ourq7nuK67Vkp5IYAWIQQSiQTruLLzoLINs8zcAV82tCdp4avDGCRBXtvM+14rgT+5TSXkjYj2" +
            "H2tK7scCwboNKjZmbRGC8EUoF+HHMBcDs5yC8X6vBxcvY+7SGhKsaU1ATy7SzlOoPmNsOeByzI+9cqGsV/USu/cCTXb8cAB8pcr9eqR5BipwPUr+pBFzMVzT" +
            "VbZLHvPj/56DaDmVXwLYXsV74pX62d8S8zc7oUR976nnztra2nq+ZVnv0wPijM4+c4QQjiYWDhE588dAamNmz8rpElFBja9cAMBE5Oq/QQoJIrKZOUFE3u8c" +
            "AHlmzjNzXm/rjcheDCHrQTwJn0WYmb3YRcrn8y4zzxJRExFxQ0ODt5+djuO8zHPt+Qd713WJmfPpdPrP8vn8ZcycCkxKrxofH/dbOgvJZFIus/dQYXh42EvB" +
            "P6q0SkdHR2sikehl5r2WZTUAWCul7GbmLmZ+ipTyVGa+iIgaieiAvm8dzJwiogZ/XUmfKGVRYlYKzDxKRN9wHMeCwYoiWEPawvCyEtagv9Mk7P16JtukZ/07" +
            "MZdNlVvkayg2TVgN4BTM6TmNQrnpACXu+Ql97bXAjiIz+6Se/a907Z8UgOcH1t2OyhXyaw0RYeG5rQryUS5mfM/IVJUESwYsUi8o8oz8L8rXTbOhJCve7yOF" +
            "cXAjVCmnx+u9wwohckKIIS1nQFAxdOQNlnT0SMnMfND/3tEWEW+AzWMugUMKIRxWmNHfefvwtOJcIYSr11maXM3CZ31n5lzUO0/LKBCAQ57VhIgcZi7Ytv0U" +
            "Zo7qX4KZt9q2vcZ13R26EDHpdjjkax8ionwikeCV9KIaGxs7DBV77D2HY1CxtE8inU5vIKIOZt5XKBRyDQ0NbY7jpF3X3QjgaZZlPQ/Accx8SEq5HcA0M28V" +
            "QpynJTKsMOtWmGVLE7M9+Xx+hIgMwVphBEvqF/DlKJ3a/1ZNWLJQJTH+HMrMfES/UJ+AytIb1J9DejY/AhU0PY3ausCKdcZXAXiNPr8s5sdc9WpCdGWNzuMe" +
            "PSu1I8hp5hjoT9ugsk39+BLqR7H7OADPChmsvorFlQ5g34u9Vs9CCir2Kwx7APy8jOcpDSVS+iqocjtxX/gugE9D1SI8shw67KFDh+5BvNI+ywrpdPottm1/" +
            "JUaQ96O2bf/L/v37Q924RFRg5sKqVaskjjFks1mvnqSHI3pc2wHgh729vY2FQqFbCPHibDb7uU2bNq2anZ09S0p5KoBHmPlsKeU6IUQjM5/OzAcA9BJRD4A1" +
            "XjFqZvYqUHzswIEDQ+vXrzelclYYwQKUu+wWKDdDKbwWyg3ixW0lMCdieVbIS9crXzIEpSN0n7aY7ahyFm+huP7OXijByB1QcSCd+riemvtfQwXwZ2vQljv1" +
            "LCiqOOSxQLCuwPxszYd0+9cLLsXRtfkeLYN81ArTvhd2pHHFt/ilJjzrSMq3JKGKKz8lYl/jUO46T+LCHy8W/PskTZTLjRN7FMrC/X0YLDmEEDNSyjhxQCcw" +
            "8y8ymcz3AHzXcZy7XNedFkI027a9xXXd8yzLmtmxY4c0rTofAwMDM11dXSPaHWw/9thjh6AkUDwZFK/QN7q6upqHh4dnent7U0S0xnGcU5n5pEKhcBYzfz+Z" +
            "TA5ms9l7t27dmjh8+LBp3BVIsPJQ+jm/RDyl7baYx7Awp1m0Wr/AL9fWnv1QGUnXV3j+EsWzGm8E8C7/MwGVRfVan0XjAwDeXYO2nIDKAIwiWD0rvC+1YU6q" +
            "wMNVUFbLeoAFVZsviKtRWii21pgIEC0/WgCcD+Wa2wRVd7ITc7IRnoBssLRQsoil6VzEEwKtBI6+z/+I6usqGtQOU8VcUgErVYKIXsPMryGiCdu2J6GyZ1tt" +
            "204w8/VYmMSbRj3xDpI3e8OGDa179+6dKDF2WaheR64qFAoFy7ZteeGFF2L79ugog+Hh4SmPlEGFCQz6CdiTg3A+T6brrkyCBahMtzcD+FrITH8hjj2F6kTh" +
            "WHfUcvBpTfBa9P9vAfADVF+bzYUSnIyKVenG8hNqLQfnBiwoY1BZk/WCLVBq/kGic/USnMueIgRrBioh434oV91JAE7Uy2aoWL5ViJZiWEzcDOCfUT8xdgZz" +
            "pOkOAP/AzM9h5uOhLJ2WliwQzOyRdEFE3v9CCLFGCLFG7wNSygIzj2FhCp/PRhA3d+/evaVczC4Wrhh7/AFIxd+527dvZ9PrDEoRLAD4IVS81CdxdLxKLXE3" +
            "lGbP/ir3I8r87l4AXwbwXt8s6t+hAoSrtWQ8UOS7ddrKsFLrTF0UsKDciKMLEC8lnu8j1R5+BlUqarHxe8wJuYYNHJ7Q6zDmi4h62bsZKOvWU6BiCbcAuER/" +
            "t9BwoQRUv6wnJqbsTR1iYGBgP4CPA/jUpk2bmhzHEblcLimEaBBCpFzXbUgmkynXdVMAGlzXTdm2nWLmBp1V2ADAYeadjY2Nf1yg05RFJs6l+lVdyNnYtu0K" +
            "IQrbtm0TO3bscE3PM4iLBJSGzT5fZ67Fsg/KnVCrelEfLHKsr0X8pgtKj8i/7WdrcC5nQ2WIhZ1LP+K7VZcjUb8lcL2vq6PzE1BuaP/5OSgvM67W+H9QQeS1" +
            "QAbKGhfW7x6H0rkbwly8YyXPbRYqEeYFKF231MDgmMDWrVuTq1evPh3VleJ6Elu2bEmtX7++aLxud3f3R7q6ut5pWn9lYDOUNet+zGUAxl2knok/CuD/ALwJ" +
            "tQ/2Lkawvl7kd6/Sgyz7ZkyvrPJcOvRAFnYu41jGRUhLIA3lEvRf64Y6Or/jQgjInSi/JFGtUavjP1v337B+97f6OGugJEsugcqa+xRUHcFbNfmf1PvwSvkc" +
            "hLKefVWTZZPZZFAVurq6mgOrvPhBAEBvb29RC2w6nW5a6W1kCNbKszyUwh6o7KBPQMWDnArlnlgHFQyfwlx19ln9Yp7QM95+Ta4GsDRp28Xch9doC8YbfW3x" +
            "WX29d1V4vEmocjddEW3dirlixysJp2F+2ZR7UF+iqs/D0TGFV2OJA2RrePwtEc+yhEq88EosTUBldvqRhHIHrYWK70rp7QY0UV6pLm2DxSNWpwghLnZd90Bn" +
            "Z2cnEX3LsqwMM1+STCY/nc/ntwK42HXd8c7OTjiOc00ymXw+gO1DQ0OjGzZsSOfz+cuklIXe3l7R1tb23Z07dx4xLWuwEgiWhxmo+KV7Q74jLL/yLhLAh6EC" +
            "n7fqdZ0AvgmVzl+JSGJBE6xnRJC91ArtR0/FfBP5H1AHAai+vhl0BY5AxRquFGyOWO/VtyyGvF4msTTxaAYrH9MAHrIsq8myrOdZltUzPT19KhGNNzc3y3w+" +
            "/y5m/pdUKvX47OzsnyeTyTcB6HRd914Ao47jvN+yrJ1QGoudU1NTa7FMdNYMDMGqBeqVXJUSTR2G0sL6KZR1CVDlbq4C8FJUVgpooMhAv1IVek8I9IV76+jc" +
            "1uLoZI0bsHIkBQjKohzVv0fMa85gKWFZ1mYp5RVCiJuY+Zv9/f0PpdPpswC4niyBEMLN5/NClxmaBiAsy3pBV1fXNwG0MPOpUsqcEOIl+j26v7u7+/3M/O3h" +
            "4eHHTSsvL2zZsqVtenr6HGYWUkpHCOEAYMuy8gAgpSwQkes4jrQsqwAAukYjW5blFgqFAgDk83nPC8BevUwhhNSf7C2WZbHui5xIJDiZTHJjYyMDwI4dOwr6" +
            "PSowVw+4rgjWUg8wlXzn4RaoUiBf8BGyZ0HFb70B5RX8BYqX3lmJqbw2lISAhykUz6ZcbJyPo122v1tB7Z9EtAWrD8bFZ7DEcBxnRAjxKDO3CiHWbty48d7Z" +
            "2dlLoSyn/0tE/8nMFwkhWErZzMxfBfAcIjrRsqznEtHHXde9TAhhMfOvGhoafgaV4XhbIpE4ZFp4+WF6enozgJ8QUYNlWcxKrI1d1/XGSGZmjxh55MjzirBt" +
            "2952UgvqOpiT7vBqghb0/67rug5Ubc98Pp/nqakp5+DBgy4AZDKZG6HCI3qZeVb//slFCJHX+y8w8/ZsNvuTY4lgVUq+/PgygOMBvMe37iU+kjVZxjGjCJm7" +
            "Qge7Ft12HvpRvfRGLfFczLdkzqK+LGzVog3RCQV9WLm6awbLBCMjIw8AeGDLli2pvr6+WQBIp9OfBjCj/78PwH3+76EkVH6GOe3ALwa+x/Dw8C2mdZcntO5a" +
            "wqu7WG5xbG/7RCJR1vZhx5JSdgNoEEKsjzoPb73ruk0ADMEqk2ABwEegdIVe6lv3UqhMwzcjvkbWVNREDuHCkssd6zFf+f/+OiKSjVAZdsH7s3cFtX835ko/" +
            "BWFiqgzqBn5ylM1mf1fs+8DEtNj3BssQlmUJn7VqMQhdqXHiADOvj0HSyhrDxQq/j+UQrBlNpIJFT68A8B09kFWDsSLkazljA5SbysOuOjq3rZhvXQOUdW0l" +
            "Bcj2BNr/yXcKTOkaAwODOoS2YNUHSSDy6rOWJkwqVswQrAoIlkeCXg+lMu/Hn0DVMNwSYx9RWi37oWIOVhp6Av2onqwmF+LozM0nsPTyDLVEBuHJEwXUl1SG" +
            "gYGBQT2SvY6QiXgYEYNlWYZgVUGwPCL0KgDB8hBPA3AdjnY5BdEZsX4XVmZZEb8oXr6OCJbQBCuIftSPhESt29+PWVQWC7fS3wkGBvU+4B8LBZ+bUV1WvWTm" +
            "Qol2nIAqR+Z6BClsEUJYQohUzHtT1hi+0mOwKh0s+qDir64FcIZv/QkAfgwlvPoFhGcFnhSxz/tXaBv3+v6egrIQ1QPW4ejizh7BWqkE148JvZSLdqhyOFfD" +
            "wMBgUdHX1+ek0+mJFXhpVm9v7wWu664mIglVUUJCxSYLqBCdGWa2iahVryMfsZnREh4OETnMnIOKpT1P78fbnvQ7/nEo7wUz8yEAGWae1scGgGlNlmaJaB2A" +
            "NmbuIKLewDEb/YHvruuuymQyHYODg+OIoQpgmy5dlGS9HMB3AZzjW98G4PMALtBEa0+AlT8zZF8zWFnSAH4C6y+hsg/VF8yuFc6B0sCaNwGpIwJYCxCiYwMH" +
            "UJkrdBIqg7YPwB3mNWBgsKhws9nsSkyGElLKc4lovZRSCiFmhBBf98iRlPIAgLVEtBmqMogFLdyti48fgdL1s5hZaNKTAPBtAGPMnNTvQ4uI8lBWq9WaiK0C" +
            "cLcQYpCZz2bmVgC7hRDjzLxV66s5RJRn5hYoTUxJRBMANjJzIzNbzDwthGgB8Mp0Ov2NOPfJWLCK4zFNsr6Oo9XAX6EtJF5Nt2k9MJ0Ysp/bATy8Ats3ESAx" +
            "e6Hq2NUDzg/cf1fPllaSBcuGstSFIYvKXNKem/fDUFZcCQMDA4PqUEgkEp/P5/PC07BqaGiQyWSSd+7cKXt6el5CRFNSSpuZZ4lIuq7rWpaVF0I0SClbmXkD" +
            "EQ0TEUspVxORC2Cv67oPNDQ0THoCogAwNjaWyOfzdnNzc56ZT2fmZsdxbieiH6ZSKYuZZ/P5/BZm3m3b9j4tauoKISQzNwshklC6XMcLIdJSSkgp9xDRFDOT" +
            "T4frmCZYtfBl74PKJPwcVNFbPzYC+ApUEeufQwXIh5G6r+vBfSUSrPbAoF4PYqq2JlgeZqDq7U1jZUk0JBBdQHy0intxK4B3AjgdK0szzMDAYInQ39//5OR7" +
            "27ZticHBwcTU1BTS6TQsy7qZiGYGBgacDRs2tM7Ozh5v2zZJKR1mzjFzlojuZeZ/Y+bdQog/SCkPSSkLiUSis7+/f17Fit7e3nVCiIuYeT8zP+i6bpsQ4gwA" +
            "Tfl8fgYAhBBbpJSNAKaIyLEs6/HGxsbRI0eOnCqltAuFwkgikdgJYA8R9Y2Ojo5WMhAZglUaBwH8JZR76QM4Oi3+HMx3I/rxewA/WKHtm8T8IsrZOjmvjCYH" +
            "HgY1GR5CeaKxy6H9owjWgSr2ezeU5epNUKWkDAwMDKqB1dXVdaG2PPHAwMDpAJp1TBTn8/kZIprt7u5uc113tRCCmLmTiDIA+izLGncc5x4iOkhEe6BCILqZ" +
            "WTqO09HV1bURwAHbttullGtcV8mnMfNWImpPJBK7C4XCaiLaYFnWTUSUcRxnyLKsHDPPOo6zP5lMHhgbG2tIJpO7WlpanL6+Pk6n03Yul7OJiHt7exsLhYIQ" +
            "QnA2m53BMRKDVapUTq0KURcA/D2AHQA+jej6b34cAvA+rNxyJaugLEN+IlMPOFefG6BclsNQ5WSewMqSaFgFJZJXa4J1AMpydQWAf4CyhhkYGBhUCnYcB8xM" +
            "Qog8gDuZ2SIiKaX0JGV6U6nUCQDSRLSKiGwiuk9Kud913Ycsy5pg5hOgStr0ENFTiCgppdwPwCaiGcdxyLKsLgDEzLsBNEgpNwHoFULkiOgEHXd1SAgx67pu" +
            "BxE9TkSJXC7XmkqlhojInp6ePpzJZDqIKJVKpRqg3IXCsqwEMx/q7e39zMDAQMlx3ViwysdPAOwE8EkAf1rkGDNQbpbfr+D2bff1IYn6sWCd47svWczJFaw0" +
            "iYa1UG7CMFRDilyoepLPBHAxVCCpgYGBQaWQY2NjNxfbIJ1OP5FMJu8sFArfkVIKKaUYGRk5oN9HyGQy5zNzQghxAMB9+Xz+s47jWM3NzXkAcF2X8vm8JaXk" +
            "fD5vNzY2JmzbTjiOcyoRpWzbvnVmZqZdCNHAzAds214F4HQimtG/hxBCJBIJRxtlRgD0EFFaSskAHhdCTFiWVfAKSxuCtTDYDRXkfjlU/cKnBdqyX6//4Qpv" +
            "3zbfdRegLEVLDRvz3bV3YM6NudIkGjoiCJaL6ixYwJwi/0ugKhkwDAwMDBYIOisvMjPPtu1dyWRyR19fn0eAJABMTISrWhw69GRC+1Amk9niOM42y7IKOoC+" +
            "23GcZwghqFAo3G7b9pSU8vGNGzeOZLPZU4goRURjzDwuhNhXKBR2j46O7qlkMDIEqzIwlLr7dQCeAeBZUBlde6FirvYcA8+EXyyuAKWEv9RYC+BU3z36LYB3" +
            "rFCCtQrRKu7jVe7ba6tnaiJ3AAYGBgZLhL1791aqDyYHBwcfBfAo5utl3QyAent7U4VCQXR3dxd27Ngh29vbH2ttbRW5XK7Q3Nw86jiOWLVq1XQFMe7HhExD" +
            "rWKwopAH8Bu9HGto9pHYAlQywFLjDABr9N8jAB6CEkN1VyDBaotY79TgXgzre9ql2/Qm84o3MDBY5giGiLAXSzU8rBww4+Pjk+Pj4zU5mCmVY1AN/HUXD6I+" +
            "NLDOwZxVZzuUC60FKiZu7wpr/2IEq1rB18N68iAAbDNd3cDAwMAQLEOwFg/Nvr/HsPRaXwTgLN//10NJNggoiYaDxwjBOoLqsyVnfbO9k0xXNzAwMDj2CFYc" +
            "mQaDhYFfIuBgHRCsZszFX01BWbA8Zf0nUD8q87VCa8T6QzW4F5bv2XkKorMVDQwMDAxWKMEyWDr4Y/ierFq+hDgOc8WPH4DSVtms/9+Llaem37aABKsFc67W" +
            "LhwtrmtgYGBgEHOANARy6e5BQn82QgVor9GDZ7Me6PyfjXqwS+rfJXz/B6/XxVw9OoaKqZkNWXJQbqVJ3+dhvUzqbQr69/6B2588MImlT+U/DXNWtVv0uR6n" +
            "/9+/Avt3c8T6yRoQrHU+UtUGUxjewMDAwBAsH5baPWhBKZ2vBpDWloA0gG79dxeUWGeH/mzzkS0b4Sn4Cw2piZlXHNmB0iYZg0rV9z6zUCn8HpJQEgk5HyFb" +
            "CoLlEcubAaQAbNDrBldg326K+G4K1QuqbvL1vxSMq93AwMDAEKzAIESLcIwmTZI2Q8WrbACwXi8bNZFKIdzKVG8QevHH3KzGnOstCn8K4IWagGWhgsoHfEu/" +
            "XiY1CZMLcN5P9ZGpO/Q5r4ayrO2vszaWNeh3UWVypmtIVqEJsxEaNTAwMDAEa94gVEt4xY1PArAVwBYAxwM4QQ/mTTh2XSkJzLk3t4R8PwsllTAI4HGooPN+" +
            "/fm4j3xVmv3WiLmA9jug3JtnQ1kQC3VGsNbqvlmN8r21gASrEfOtk7WI6TIwMDAwBMsQrCcHsNUATgFwpiZUp2pCtQomq6pcpPSyWrelH14M2GMAHoYqRfSo" +
            "/nsvlMurlMsxgzkrm1f/cSOUtcgjdvUCBvACAP9XpwTrXMyXZtiLlZeBaWCwXGExs2WawRCspSZR5RCsFFR81DZNqLYBOB3FC+oa1AYNelmrB3cPMwAmAPRp" +
            "svUQgAeh6uRNYL616wRNOBwfwVqvP0c1gasXHIISRL0ZlVvWRBGCNVXl+f1FoM8/hqXPEDUwMABARD+HSjgyMARryckXFbEAdEEVan6GXk5GdOp7LawWXuC4" +
            "9zmrB8OcXmb04gWKe7/xrDd5zMXCpHzXmNSfto+s+JcUVMZZEnPB895nPQcvN+olA1XrEbrdJqEsXA8A+COAe/R9JE3G7tbbegHu+1G98GYt4WVjvgrAlVUQ" +
            "rIYFIFjnQsXT+XG3eVUaGNQHstnsDtMKhmDVC8Hyz7yboZS+LwRwAVSMTkeVx3D0gJnTlpJhzM+2G9PLQU0MPAmESU2mXMxl7snAUsn1iojFgooRa/Utbfpz" +
            "FeYyGTsCyxrMBegn6qTPtmtC9TQfYfF//3oAOzAn0dCPpclqLIaHAPwNgC9VSIg8Yh2GauLYPon58g+TUJIXBgYGBgaGYM0bhLqg3DEXA3guVAB2uUQhpwfB" +
            "Qah4lH4A+7RlJKuXEajYl/wSDuaexSvKnXOwDOuIp7GVgtJE6taLJzPRCeB8KNcc9DVbWJosST/R2ALg6/peePe5B8oC9pBug3pwd90LZTG9FMD3Kvi9KPL8" +
            "Vuo++BiA5wXW3QyViGBgYGBgYAjWkzgVwF1QLqZSrjDWM/8GTaa+D+ARAHug3E579aC9EBID9QaJORHSI1AWuIdDtvs7AJ/wDc73Q+kneRIVG/TSrq0ji0m+" +
            "/BpRz9UEawzAfVAur7ugXIujWBr3YR+AcQBvAfCDCkgfFZkoVHI9HwTw3pB+8PVjoL8bGBgYGIIVQQai4MkGhOEIlAXqj3rpB/BOqAB3AeAzejA2iIY/s2wX" +
            "VHFlP5KasKahLEubNQHbope0Jl6L4XpMQFneXqgXhgo2fxjKnXivJl57sDgB8Uf08V4IFff0hzJ/XysLVrMmx+8L+e43AH5purmBgYHBsUewCCp+qBRmoeKh" +
            "7tMD6X1Q1pYs5uJfPqvJFfSg/3xDsGK1q/9ehA30eag4nkcC5KARyrK1GcpVdiKUNMDJUNmETYvQd1ZjfizXjCbd9+h+cj+UW3FUf1fricE9UC7Cv6yAYCUQ" +
            "bRGMS7DOBfAvAJ4d8t0UgI/CZCsZGBgYHFNoBXAFgJ9Bue04YhkE8B4AT4eyZEUNSK/RA57/t9+HKQ9SCm/ytddlNdifBRV4f4q+vx8FcLUmOpMh92ihFxfK" +
            "ynUvgG8CeD+AS6D0tRprcL0v18cZh6oAUA569LmFnffLSvz2JACfh0q2iLr2D5vubWBgYHDsoBfAB6C0kOIMkLfF2OcqADtDfrsD0WnwBgqv9bXXixfwOI2a" +
            "gLwEwEeggsIfgXKzMZaGdN0P4BqoGLQ3aBLfVWaf2ewjOe8vs03WRxAsGXEv2jQ5vBpKQ6zYNX4L0RmKBgYGBgYrCCcB+Dcoi5Q3CMwAuBWqLErUQHE75vSi" +
            "ovCWiN8+gvnp6gbzIQB8HHNWpcsX+fjNul+8EipWiKFcefklIF1egsSYJubfAfDPAN4O4EVQdf06EB7o/3v9+3tj9FU/oixYriZYzVCWwNcB+B+o2DI3xnX8" +
            "EPHc7gYGBgYGRVDvMVhPBfAuAK+GisnJAbgJwA3682EAf4v56t9BElAMSW19CINf1NPgaKyDys5zdT9abHmGKX3/HwZwHpSm2flQgexna2Jx5iKeTxIqpqwd" +
            "SmvNg5eROQUV3zUAJenhLV6SxqlQrupf6u0LPkIUBEG5vKNc2B8B8O9QVq5yYtmu0s/bpOneBgYGBiuTYJ0I4N0A/lzP6rdDxVv9AkrB25/SXqwmUzEld+gB" +
            "+ZyI7w7DFLgthrOhMgLjktmFRA9UwejHoeoY3golD3EmlLzGv0JZc87TfatlEc/NC+hvhArePz1iOwvAV6BiCqX+nEa4fIMNFaDfEnG8c8s8x0kogdH/gCmJ" +
            "Y2BgYLAiCdZqPYN+I1Tg76cA/ARKAsApQqIqxZ8WaYMR1J/6dz1hG5S1hpa4L5E+j0cDfaRVf44D+KL+u0GTsbMBnAFlafLcd/WiUt/mexYWA78F8CHM1W80" +
            "MDAwMFhhBOs4qEDfPJR75w5ULwBZzKqyBipFPgpZGBdhMVKzVfcfCWV9SS3RuVhQ8UZ3BdZ78XOz+txmoVzMe/Ryjf7taijr1lmadG3TfbFlhd/DBwB8Diro" +
            "PWe6tIGBgcHKJViHodLyx2pMBKIsXM+CSrePQr/pHpFIQmXAzej7lsbSZVx6Bav7Avfdk1Eoprzv6v72W70AKmapByr+byuULtepuq+0oLhLut6Rh7JUXQXg" +
            "RzCxVgYGBgbHBMEaW4B9FnMf/kmR7xnKymEQjiZNOI4AGNIEa6ksWARlndoXWC9897IcS+Q0VBzXbk1CgDlR1K2aeJ0E4HioGLQO3R6iTu/VDJSL/UaoOMY7" +
            "YVzfBgYGBscUwVqowTcMrTi6qK0fs3qANQhHD1Qq/z4Awz4SslTIQWXo+eH6+ni15MdTeN+viYq330aorMXNUKV/NmGuFmNa97MUFj++qw9KA+5u/bkLxg1o" +
            "YGBgYAjWIhAsL84mCuMAnjDdoyjBSkIJVnrttFQxSwLK1TXqW+cJbnp9fCEU+R0o9+jhABknTapSUFmDPVDFxjOadK2Fsnq1Q8V/tUHFi7UGiFgu5HqkJo6H" +
            "oTSwTgp5hj3R0h+ZbmpgYGBgCNZCEqywwfW5KB5L46mEG4SjW39OYs6VupTilPtwdELEtP5co/v57CKdC2tylNMkaE9Ev0zo87J1X/wIVFknbx+fgtJ7YyiX" +
            "XkFf0xRULFUTlJp8ZwT5MzAwMDAwBKtqElXOdwmEF7f1Y6cZpIoirT/9rtTVS3QuEsBjOFq/yYvpWwflypuqo/ZjzBXC9vALKIkSL2j/RAD/VGQfLsILUBNM" +
            "iScDAwODJYdY4dcXRrA2Q6XjF8N9pmsUhWfBygH4oyZa65aoP7lQbsogIfayQJtRfiHlpcA9mItnA1QSxoYSv5mJWJ8yXdTAwMDAEKyFJlhBknURitcYnIWq" +
            "C2cQjS79OQWllL4bKsZoKcQ6HSgLVjBTcAeUWy2F4gkN9YJxqNqZHtpRXKfNxZwb1BAsAwMDA0OwlvT6CEr/qhiGMV9TyWA+LKhAbUAFWxegNKSOw9K4phjh" +
            "Fqx7MZdZeMIyaFfGnBaXh5ciOlZQItqCZVyEBgYGBoZgLSiC1qtWAE8v8Zv7NXEwCEfSR7AO6c+rdV/atkTnFFazjwNkZDngFszPHjwfKlMwDC6i48qaTDc1" +
            "MDAwMARrMQnWaQB6S/zmvmU0IC8FElDxVn6C9XsAf4v6spycCyWRACwf0dhHADzs+78ZwOVFCNbBiO/aTDc1MDAwMARroQmWn2RdgOKZkwwT4F4KLZgrpHzI" +
            "t/6/AVxfJ+e4FioDLwHlRrt+mbRtDsqK5cfliI6pGjcEy8DAwMAQrIUkUXG+EwCeUWJfR2AC3OOQl2QIwaoXnAbgB1DuNQD4GpTbd7ngN5hvQT0d0a7XiYj1" +
            "q0w3NTAwMDAEa6HJlzdYrQFwTontd+HokisG0QSrnooFbwHwSQC/xlwiwy8B/D3Kq0W41Lgd81XpE1DB7mEYiljfieVdlNrAwMDAEKxlcH0tekb/QszFDkXh" +
            "DswXfzQIJ1gCKmtvKS1YSaiC068B8G197z6sz88FcJX+bmKZte8ogD8E1r1YTxBSUHFZq/R1RhHHHkOwDAwMDJYWK71UTgYqpqVdD0qlCOWdpkvEIljQRHRo" +
            "kfpoCiquaAuUwvnJUEHsp+Jod1gewIcAfHqZti/rPnu5b93xAK6Dssiu1tfciDlLYhDHQUlT/NF0VwMDAwNDsBYCKT0Yx8EUgLtMl4hNsCwAV2CuDqC35H2f" +
            "ecwVKi7o3yUxl3zQgLnCyE2aRK3Sn+1Qrq4MVOZnF5T1JkzMdBzKHbgKwCUAXgXgJgAPLNM2vgUq4N3LyhQoLS/iRxtUwec3wGTEGhgYGBhUiI/pQbza5V4Y" +
            "gcY4+HyRNpRQrsO8JgjTmCtQfEQv075lVhMvt4z75Lkm7wbwJQCvw1xJmbP1PhlK3f28ZdrGDVDZrNX054dh9LAMDAwMlgwrvdhzObgT80UeDaLb6aAmAV5h" +
            "YoayLJFeV2n8j6sJlEfSDgIYBDCgl8egtKJ2AxgJuV/3APgZgJdD1R/8EYD/gwoc3wUgq4ldoc7bOKev4/Qq9jEAE09oYGBgYAhWFajVYGnir+Lh/wD8DkAH" +
            "lGsvAWVFHIWSR/C7/WxNuvyxQp67kDFn6cpB6VVNQlmnJqGC03OYczfGgQTwb1A1/BoApKFcZYCyoh0C8CiU9eunUAKpbp2282ehimq/CMo1avuWUpOKwwD+" +
            "A0eXDzIwMDAwWCTQCriGF+nZfjWYhNIaMjUIy8c5UNpNbwTwvTo5pyuhlOVLEfNboFyev0D9WrXWQMVUrQ4srZp4tUAFvLdBxauNAfgGjhYsNTAwMDAwKAsp" +
            "ANeguniVT5pmrAgCyhIkoTL66gU2gPdABeCXuvdSE8SXYPlbdIXpkgYGBgYGtUQbgI9DuX8OQbmDZqDcS44e5l4jcAAABVhJREFURMMG1lGokiop04QV4Qzd" +
            "xv2YK59TT+gF8E4AN0BlGpYiWjdC6aWRubUGBgYGBtVgpQ0kLVDp/Z7bpBEqkyqJOXkA77pzAB7U5MCgMvy9JrbXQ4lh1qskgAUlvvk8AK8G8Nwi20oozakr" +
            "AfzW3GIDAwMDAwODxYQN5VpjAP+1zM775VAB7sUsWrMArkZ0HUADAwMDAwMDg5qjC8ABTUY+tgzPvwnA2wDsKUG0DgP4HJToqYGBgYGBgYHBguLpmFNq/9tl" +
            "fB29UGV1DpcgWvdACZkaGBgYGBgYGCwYrvCRj/esgOs5F8CPEZ4Q4S2DUBpbBgYGBgYGBgYLgr/wEY+PrJBrIgB/CuD+IiRrHMALzO03MDAwMDAwWAj8lY90" +
            "fHaFXVsHVIbkoQiStR/AaaYLGBgYGBgYGNQar/cRjh9hZWpHXQSl7h9Gsm6FkgMxMDAwMDAwMKgZXuojGw9j5aqIn6KvL4xkvd90AwMDAwODMBjFaoNKcQ6U" +
            "FScFpRl1JYAh/bdXwHkWc6r6R6BqPk5C1f3LYy4Lsd5xNpSY6rrA+iyA86BK8hgYGBgYGBiCZVA11gHYBRWvFAUG4EJl5rlQZYvymmQN62UQwBNQrrjdAB7X" +
            "ZKze8BYAXw55Zj4CU8vSwMDAwMDAoEZIAvgdqiuyHVymNMm6GsD/g1JRT9XR9d4acs4PAmg23cHAwMDAwMCgVvigJhnDUIWzD0O5BmWNCNcMgNsBfADAxjq4" +
            "3teFXJsD4NmmKxgYGBgY+GGbJjCoAp7l5p8AfAvA2pClQy9dANIAugGsBtAAIFFi/w1QMU7nAXirJnTfW8LrvQ7AAID1vnUWgOdA1WU0MDAwMDAwMKgaX4Sy" +
            "4rw5xrYE5e5rA3AclATCawB8Cco1GMei5UIF0zcs4TV/K+S8fqGJloGBgYGBAYCVm1pvsDjwAr4Px9iWobIKJ6GC2m8B8EcAJyM8zmomor/+LYBvAmhfomv+" +
            "fci6UzVxNDAwMDAwMDCoGp4F63KUb8F5B1TZmaA1KA9VfPlMAB8G8BjCrVlhsgmLgQs0UfSfSw6mELSBgYGBQYgFwsCgEnwBwNuhpBX2asI0DmWlOqKJRwEq" +
            "EJygYq4SUGVmrgjsqwDg1wD+HcDNvvXHA/gKwgPJbwLwaqgA+8VCJ4CdOFqe4hVY2vgwAwMDAwMDgxWCSzQpugdKXiELFU/lIH6m4BiAq6BisqJc1u1Q5XjC" +
            "fv9LqGD6xUIDgAdgVN0NDAwMDIrAWLAMqoWtFwHlJrQBtAJYBWXtyehlPYBNADZDZRTuAXANgB/ov0uhDSrA/MUh3/0KKmD+wCJd8w+hSgX58SUoa56BgYGB" +
            "gYGBwaJCQEk7pAE0VfD7tVDuwzBL1i+wODFZvRHncANM0oiBgYGBgYHBMkUGwB0RJOtGAD0LcEwLKlPwU1CxZmHHvh9Ao7k9BgYGBgYGBssVW6ACzcOIzg4A" +
            "Z1S5/wRU3NfTAbwXyjp2GMVjyW5BaeFUAwMDA4NjBCYGy2C54gwAP0Z4CZ0hANfqzwmo2KzDUPIKOSgpCAGlv5WCclt2YS5mbCuAkzTJSsY4l0moMjo/NbfF" +
            "wMDAwMDAYLnjXAD7EC9b0YGSgpiFEjGd0X8XUF3txFsBPNPcCgMDAwMDA4OVhPMA9KE2xaXLWR6AKhFk4q4MDAwMDAwMViROAXDXIpCqKah4rNdByVAYGBgY" +
            "GBgYGKxodAL4GpTrr5aEqh/A96FqIJ4GU9TZwMDAwCAGTJC7wUrDswGcDhW03g0VtL4OSvy0SX82AnChYq/yejkAYEQvA1DK9A8A2AVV/sfAwMDAwCA2/j8L" +
            "pua3ft8DgQAAAABJRU5ErkJggg==";

    internal static Bitmap Create()
    {
        using(MemoryStream ms=new MemoryStream(Convert.FromBase64String(encoded)))
        using(Image source=Image.FromStream(ms))return new Bitmap(source);
    }
}


// Smart Colorization: independent, offline, scribble-constrained chroma diffusion.
// Original luminance and alpha are retained. No learned model or additional native library.
// File identity captured before preview, checked again when exporting.
sealed class SakiColorSource
{
    internal readonly string Path;
    internal readonly long Length,LastWriteTicks;
    internal SakiColorSource(string file)
    {
        Path=System.IO.Path.GetFullPath(file);
        FileInfo info=new FileInfo(Path);
        Length=info.Length;LastWriteTicks=info.LastWriteTimeUtc.Ticks;
    }
}

sealed class SakiColorRecipe
{
    readonly SakiColorSource source;
    internal readonly SakiColorGrid Grid;
    internal readonly int Intensity,Edge;
    readonly List<SakiColorMark> marks;
    internal SakiColorRecipe(SakiColorSource file,SakiColorGrid grid,int intensity,int edge,List<SakiColorMark> strokes)
    {source=file;Grid=grid;Intensity=intensity;Edge=edge;marks=CloneMarks(strokes);}
    static List<SakiColorMark> CloneMarks(IEnumerable<SakiColorMark> strokes)
    {
        var copy=new List<SakiColorMark>();
        foreach(SakiColorMark mark in strokes) {
            var clone=new SakiColorMark(mark.Color,mark.Radius,mark.Points[0]);
            clone.Points.Clear();clone.Points.AddRange(mark.Points);copy.Add(clone);
        }
        return copy;
    }
    internal List<SakiColorMark> RestoreMarks(){return CloneMarks(marks);}
    internal void Validate()
    {
        FileInfo info=new FileInfo(source.Path);
        if(info.Length!=source.Length||info.LastWriteTimeUtc.Ticks!=source.LastWriteTicks)
            throw new IOException("Source changed since colorization. Reset the adjustments and reopen the photograph.");
    }
    internal void Apply(Bitmap image)
    {Validate();SakiColorRender.FullResolution(image,Grid,Intensity,null);}
    static float Room(float l,float c){return c>0?(1-l)/c:c<0?-l/c:1;}
    internal void ApplyRaw(SakiRawFrame frame)
    {
        Validate();System.Threading.Tasks.Parallel.For(0,frame.Height,SakiRawEngine.Options(),delegate(int y){
            for(int x=0;x<frame.Width;x++){
                int i=(y*frame.Width+x)*3;float l=frame.LumaAt(i),r=0,b=0;
                if(Grid!=null&&Intensity!=0)Grid.Sample((x+.5f)/frame.Width,(y+.5f)/frame.Height,l*255,out r,out b);
                r*=Intensity/25500f;b*=Intensity/25500f;float g=-(.2126f*r+.0722f*b)/.7152f;
                float scale=Math.Min(1,Math.Min(Room(l,r),Math.Min(Room(l,g),Room(l,b))));
                frame.Pixels[i]=SakiRawFrame.Clip(l+r*scale);frame.Pixels[i+1]=SakiRawFrame.Clip(l+g*scale);frame.Pixels[i+2]=SakiRawFrame.Clip(l+b*scale);
            }
        });
    }
}

sealed class SakiColorPlane
{
    internal readonly int Width, Height;
    internal readonly byte[] Luma, Alpha;
    internal SakiColorPlane(Bitmap image)
    {
        Width=image.Width; Height=image.Height;
        Luma=new byte[checked(Width*Height)]; Alpha=new byte[Luma.Length];
        BitmapData data=image.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            byte[] row=new byte[checked(Width*4)];
            for(int y=0;y<Height;y++) {
                Marshal.Copy(IntPtr.Add(data.Scan0,checked(y*data.Stride)),row,0,row.Length);
                for(int x=0;x<Width;x++) {
                    int i=y*Width+x,j=x*4;
                    Luma[i]=SakiChroma.Luma(row[j+2],row[j+1],row[j]); Alpha[i]=row[j+3];
                }
            }
        } finally {image.UnlockBits(data);}
    }
}

static class SakiChroma
{
    const float R=.2126f,G=.7152f,B=.0722f;
    internal static byte Luma(int r,int g,int b)
    {return (byte)((2126*r+7152*g+722*b+5000)/10000);}
    internal static float Red(Color c){return c.R-(R*c.R+G*c.G+B*c.B);}
    internal static float Blue(Color c){return c.B-(R*c.R+G*c.G+B*c.B);}
    static float Room(float l,float c)
    {return c>0?(255-l)/c:c<0?-l/c:1;}
    static byte Byte(float v){return (byte)Math.Max(0,Math.Min(255,(int)Math.Round(v)));}
    internal static void Write(byte[] row,int at,float l,float cr,float cb)
    {
        float cg=-(R*cr+B*cb)/G;
        // Reduce chroma uniformly rather than clipping RGB channels independently.
        float scale=Math.Min(1,Math.Min(Room(l,cr),Math.Min(Room(l,cg),Room(l,cb))));
        row[at]=Byte(l+cb*scale);row[at+1]=Byte(l+cg*scale);row[at+2]=Byte(l+cr*scale);
    }
}

sealed class SakiColorMark
{
    internal readonly Color Color;
    internal readonly int Radius;
    internal readonly List<Point> Points=new List<Point>();
    internal SakiColorMark(Color color,int radius,Point first)
    {Color=color;Radius=radius;Points.Add(first);}
}

// Rasterize hard constraints at the preview resolution. Transparent means unmarked.
static class SakiColorMask
{
    internal static void Draw(Bitmap target,IEnumerable<SakiColorMark> marks)
    {
        using(Graphics g=Graphics.FromImage(target)) {
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
            g.Clear(Color.Transparent);
            foreach(SakiColorMark mark in marks) DrawMark(g,mark);
        }
    }
    static void DrawMark(Graphics g,SakiColorMark mark)
    {
        int d=mark.Radius*2+1;
        Color color=mark.Color.IsEmpty?Color.Transparent:Color.FromArgb(255,mark.Color);
        using(SolidBrush brush=new SolidBrush(color))
        using(Pen pen=new Pen(color,d)) {
            pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            for(int i=0;i<mark.Points.Count;i++) {
                Point point=mark.Points[i];
                if(i>0)g.DrawLine(pen,mark.Points[i-1],point);
                g.FillEllipse(brush,point.X-mark.Radius,point.Y-mark.Radius,d,d);
            }
        }
    }
    internal static void DrawSegment(Bitmap target,Color ink,int radius,Point a,Point b)
    {
        Color color=ink.IsEmpty?Color.Transparent:Color.FromArgb(255,ink);
        using(Graphics g=Graphics.FromImage(target))
        using(Pen pen=new Pen(color,2*radius+1))
        using(SolidBrush brush=new SolidBrush(color)) {
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.None;
            pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            if(a!=b)g.DrawLine(pen,a,b);
            g.FillEllipse(brush,b.X-radius,b.Y-radius,2*radius+1,2*radius+1);
        }
    }
    internal static int[] Read(Bitmap mask,SakiColorPlane source)
    {
        int[] pixels=new int[source.Luma.Length];
        BitmapData data=mask.LockBits(new Rectangle(0,0,mask.Width,mask.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            for(int y=0;y<mask.Height;y++) {
                int start=y*mask.Width;
                Marshal.Copy(IntPtr.Add(data.Scan0,checked(y*data.Stride)),pixels,start,mask.Width);
                for(int x=0;x<mask.Width;x++)if(source.Alpha[start+x]==0)pixels[start+x]=0;
            }
        } finally {mask.UnlockBits(data);}
        return pixels;
    }
}

// A weighted four-neighbour graph. Dirichlet constraints come from user strokes.
// Solves a simpler harmonic-energy variant of optimization-based colorization.
sealed class SakiColorGrid
{
    internal readonly int W,H;
    internal readonly float[] Y,Red,Blue;
    internal readonly bool[] Fixed;
    readonly float[] east,south,diagonal,opacity;
    readonly float sensitivity;
    float seedRed,seedBlue;int seededCells;
    internal SakiColorGrid(SakiColorPlane source,int[] marks,int maxSide,int protection)
    {
        double scale=Math.Min(1.0,maxSide/(double)Math.Max(source.Width,source.Height));
        W=Math.Max(1,(int)Math.Round(source.Width*scale));H=Math.Max(1,(int)Math.Round(source.Height*scale));
        int n=checked(W*H);Y=new float[n];Red=new float[n];Blue=new float[n];Fixed=new bool[n];
        east=new float[n];south=new float[n];diagonal=new float[n];opacity=new float[n];
        sensitivity=4f+(100-protection)*.48f;
        Fill(source,marks); BuildEdges();
    }
    internal SakiColorGrid(int w,int h,float[][] values,int protection)
    {
        W=w;H=h;Y=values[0];Red=values[1];Blue=values[2];Fixed=new bool[Y.Length];
        east=south=diagonal=opacity=new float[0];sensitivity=4f+(100-protection)*.48f;
    }
    void Fill(SakiColorPlane source,int[] marks)
    {
        int[] count=new int[Y.Length],seeds=new int[Y.Length];
        for(int y=0;y<source.Height;y++) {
            int gy=y*H/source.Height;
            for(int x=0;x<source.Width;x++) {
                int i=y*source.Width+x,k=gy*W+x*W/source.Width;
                Y[k]+=source.Luma[i];opacity[k]+=source.Alpha[i];count[k]++;
                int value=marks[i];if((value&unchecked((int)0xff000000))==0)continue;
                Color c=Color.FromArgb(value);Red[k]+=SakiChroma.Red(c);Blue[k]+=SakiChroma.Blue(c);seeds[k]++;
            }
        }
        for(int y=0;y<H;y++) NormalizeRow(y,count,seeds);
    }
    void NormalizeRow(int y,int[] count,int[] seeds)
    {
        // Normalize each cell and collect the seed mean in the same row-major pass.
        int end=(y+1)*W;
        for(int i=y*W;i<end;i++) {
            Y[i]/=Math.Max(1,count[i]);opacity[i]/=255f*Math.Max(1,count[i]);
            if(seeds[i]==0)continue;
            Fixed[i]=true;Red[i]/=seeds[i];Blue[i]/=seeds[i];
            seedRed+=Red[i];seedBlue+=Blue[i];seededCells++;
        }
    }
    float Weight(float a,float b)
    {
        float d=(a-b)/sensitivity;
        return .002f+.998f/(1+d*d*d*d);
    }
    float EdgeWeight(int a,int b)
    {return Weight(Y[a],Y[b])*(.02f+.98f*Math.Min(opacity[a],opacity[b]));}
    void BuildEdges()
    {
        for(int y=0;y<H;y++)for(int x=0;x<W;x++) {
            int i=y*W+x;
            if(x+1<W)east[i]=EdgeWeight(i,i+1);
            if(y+1<H)south[i]=EdgeWeight(i,i+W);
            diagonal[i]=east[i]+south[i]+(x>0?east[i-1]:0)+(y>0?south[i-W]:0);
        }
    }
    internal void Initialize(SakiColorGrid prior)
    {
        if(seededCells==0)throw new InvalidOperationException("Paint at least one color on a visible region.");
        float r=seedRed/seededCells,b=seedBlue/seededCells;
        for(int y=0;y<H;y++)for(int x=0;x<W;x++) {
            int i=y*W+x;if(Fixed[i])continue;
            if(prior==null){Red[i]=r;Blue[i]=b;}
            else prior.Sample((x+.5f)/W,(y+.5f)/H,Y[i],out Red[i],out Blue[i]);
        }
    }
    internal void ApplyRow(int y,float[] v,float[] result)
    {
        for(int x=0;x<W;x++) {
            int i=y*W+x;
            if(Fixed[i]){result[i]=0;continue;}
            float sum=diagonal[i]*v[i];
            if(x>0&&!Fixed[i-1])sum-=east[i-1]*v[i-1];
            if(x+1<W&&!Fixed[i+1])sum-=east[i]*v[i+1];
            if(y>0&&!Fixed[i-W])sum-=south[i-W]*v[i-W];
            if(y+1<H&&!Fixed[i+W])sum-=south[i]*v[i+W];
            result[i]=sum;
        }
    }
    internal float[] RightSide(float[] known)
    {
        float[] rhs=new float[known.Length];
        for(int y=0;y<H;y++)for(int x=0;x<W;x++) {
            int i=y*W+x;if(Fixed[i])continue;
            float sum=0;
            if(x>0&&Fixed[i-1])sum+=east[i-1]*known[i-1];
            if(x+1<W&&Fixed[i+1])sum+=east[i]*known[i+1];
            if(y>0&&Fixed[i-W])sum+=south[i-W]*known[i-W];
            if(y+1<H&&Fixed[i+W])sum+=south[i]*known[i+W];
            rhs[i]=sum;
        }
        return rhs;
    }
    internal float InverseDiagonal(int i){return 1f/Math.Max(.00001f,diagonal[i]);}
    // Edge-aware interpolation: prefer nearby grid samples with similar brightness.
    internal void Sample(float u,float v,float l,out float r,out float b)
    {
        float x=Math.Max(0,Math.Min(W-1,u*W-.5f)),y=Math.Max(0,Math.Min(H-1,v*H-.5f));
        int x0=(int)x,y0=(int)y,x1=Math.Min(W-1,x0+1),y1=Math.Min(H-1,y0+1);
        float fx=x-x0,fy=y-y0,weight=0;r=0;b=0;
        Accumulate(y0*W+x0,(1-fx)*(1-fy),l,ref r,ref b,ref weight);
        Accumulate(y0*W+x1,fx*(1-fy),l,ref r,ref b,ref weight);
        Accumulate(y1*W+x0,(1-fx)*fy,l,ref r,ref b,ref weight);
        Accumulate(y1*W+x1,fx*fy,l,ref r,ref b,ref weight);
        r/=weight;b/=weight;
    }
    void Accumulate(int i,float spatial,float l,ref float r,ref float b,ref float weight)
    {
        float w=spatial*Weight(l,Y[i]);r+=w*Red[i];b+=w*Blue[i];weight+=w;
    }
}

// Preconditioned conjugate gradients for the unknown chroma values.
sealed class SakiColorSolver
{
    readonly SakiColorGrid grid;
    readonly float[] residual,direction,product;
    readonly System.Threading.Tasks.ParallelOptions options;
    readonly Func<bool> cancelled;
    readonly double[] sums;
    internal SakiColorSolver(SakiColorGrid graph,Func<bool> stop)
    {
        grid=graph;cancelled=stop;int n=graph.Y.Length;
        residual=new float[n];direction=new float[n];product=new float[n];
        options=SakiColorRender.ParallelOptions();sums=new double[grid.H];
    }
    void Multiply(float[] v)
    {System.Threading.Tasks.Parallel.For(0,grid.H,options,y=>grid.ApplyRow(y,v,product));}
    double Dot(float[] a,float[] b)
    {
        System.Threading.Tasks.Parallel.For(0,grid.H,options,delegate(int y) {
            double sum=0;int end=(y+1)*grid.W;
            for(int i=y*grid.W;i<end;i++)sum+=(double)a[i]*b[i];
            sums[y]=sum;
        });
        double total=0;foreach(double s in sums)total+=s;return total;
    }
    double Precondition()
    {
        // Reuse the matrix-vector buffer only after its previous product is consumed.
        System.Threading.Tasks.Parallel.For(0,grid.H,options,delegate(int y) {
            for(int i=y*grid.W;i<(y+1)*grid.W;i++)product[i]=residual[i]*grid.InverseDiagonal(i);
        });
        return Dot(residual,product);
    }
    void Update(float[] values,float step)
    {
        System.Threading.Tasks.Parallel.For(0,grid.H,options,delegate(int y) {
            for(int i=y*grid.W;i<(y+1)*grid.W;i++) {
                if(grid.Fixed[i])continue;
                values[i]+=step*direction[i];residual[i]-=step*product[i];
            }
        });
    }
    void UpdateDirection(float beta)
    {
        System.Threading.Tasks.Parallel.For(0,grid.H,options,delegate(int y) {
            for(int i=y*grid.W;i<(y+1)*grid.W;i++)direction[i]=product[i]+beta*direction[i];
        });
    }
    internal void Solve(float[] values,int iterations)
    {
        float[] rhs=grid.RightSide(values);Multiply(values);
        double initial=InitializeResidual(rhs),rho=initial;
        if(initial<1e-10)return;
        Array.Copy(product,direction,product.Length);
        for(int k=0;k<iterations;k++) {
            SakiColorRender.CheckCancel(cancelled);Multiply(direction);
            double denominator=Dot(direction,product);if(denominator<=1e-16)break;
            Update(values,(float)(rho/denominator));
            double next=Precondition();if(next<Math.Max(1e-8,initial*1e-7))break;
            UpdateDirection((float)(next/rho));rho=next;
        }
        // An iteration limit is intentional: preview-quality approximate solution.
        ClampSolution(values);
    }
    double InitializeResidual(float[] rhs)
    {
        // Fuse residual initialization and diagonal preconditioning, saving a full pass.
        System.Threading.Tasks.Parallel.For(0,grid.H,options,delegate(int y) {
            int end=(y+1)*grid.W;
            for(int i=y*grid.W;i<end;i++) {
                residual[i]=rhs[i]-product[i];
                product[i]=residual[i]*grid.InverseDiagonal(i);
            }
        });
        return Dot(residual,product);
    }
    void ClampSolution(float[] values)
    {
        System.Threading.Tasks.Parallel.For(0,grid.H,options,delegate(int y) {
            int end=(y+1)*grid.W;
            for(int i=y*grid.W;i<end;i++)values[i]=Math.Max(-255,Math.Min(255,values[i]));
        });
    }
}

static class SakiColorRender
{
    internal static System.Threading.Tasks.ParallelOptions ParallelOptions()
    {return new System.Threading.Tasks.ParallelOptions {MaxDegreeOfParallelism=Math.Max(1,Math.Min(8,Environment.ProcessorCount-1))};}
    internal static void CheckCancel(Func<bool> stop)
    {if(stop!=null&&stop())throw new OperationCanceledException();}
    internal static SakiColorGrid Optimize(SakiColorPlane plane,int[] mask,int edge,Func<bool> stop,Action<int> progress)
    {
        SakiColorGrid previous=null;int max=Math.Max(plane.Width,plane.Height);
        int[] sizes={48,96,192,384,768};
        for(int i=0;i<sizes.Length;i++) {
            CheckCancel(stop);
            SakiColorGrid grid=new SakiColorGrid(plane,mask,sizes[i],edge);
            grid.Initialize(previous);
            SakiColorSolver solver=new SakiColorSolver(grid,stop);
            int steps=i<2?220:i<4?140:100;
            solver.Solve(grid.Red,steps);solver.Solve(grid.Blue,steps);
            previous=grid;progress((i+1)*16);
            if(sizes[i]>=max)break;
        }
        return previous;
    }
    internal static Bitmap GrayPreview(SakiColorPlane plane)
    {return Preview(plane,null,0,null);}
    internal static Bitmap Preview(SakiColorPlane plane,SakiColorGrid grid,int intensity,Func<bool> stop)
    {
        Bitmap image=new Bitmap(plane.Width,plane.Height,PixelFormat.Format32bppArgb);
        try {
            BitmapData data=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try {PaintPlane(data,plane,grid,intensity,stop);}finally{image.UnlockBits(data);}
            return image;
        }catch{image.Dispose();throw;}
    }
    static void PaintPlane(BitmapData data,SakiColorPlane plane,SakiColorGrid grid,int intensity,Func<bool> stop)
    {
        byte[] row=new byte[checked(plane.Width*4)];
        for(int y=0;y<plane.Height;y++) {
            CheckCancel(stop);
            for(int x=0;x<plane.Width;x++) {
                int i=y*plane.Width+x,j=x*4;
                Pixel(row,j,plane.Luma[i],grid,new PointF((x+.5f)/plane.Width,(y+.5f)/plane.Height),intensity);
                row[j+3]=plane.Alpha[i];
            }
            Marshal.Copy(row,0,IntPtr.Add(data.Scan0,checked(y*data.Stride)),row.Length);
        }
    }
    static void Pixel(byte[] row,int j,byte l,SakiColorGrid grid,PointF uv,int intensity)
    {
        if(grid==null||intensity==0){row[j]=row[j+1]=row[j+2]=l;return;}
        float r,b;grid.Sample(uv.X,uv.Y,l,out r,out b);
        float strength=intensity/100f;SakiChroma.Write(row,j,l,r*strength,b*strength);
    }
    internal static void FullResolution(Bitmap image,SakiColorGrid grid,int intensity,Func<bool> stop)
    {
        int w=image.Width,h=image.Height;
        BitmapData data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try {
            var options=ParallelOptions();int chunks=Math.Min(h,options.MaxDegreeOfParallelism);
            System.Threading.Tasks.Parallel.For(0,chunks,options,delegate(int chunk) {
                PaintRows(data,grid,intensity,stop,chunk*h/chunks,(chunk+1)*h/chunks);
            });
            CheckCancel(stop);
        }finally{image.UnlockBits(data);}
    }
    static void PaintRows(BitmapData data,SakiColorGrid grid,int intensity,Func<bool> stop,int first,int end)
    {
        int w=data.Width,h=data.Height;byte[] row=new byte[checked(w*4)];
        for(int y=first;y<end;y++) {
            if(stop!=null&&stop())return;
            IntPtr ptr=IntPtr.Add(data.Scan0,checked(y*data.Stride));Marshal.Copy(ptr,row,0,row.Length);
            for(int x=0;x<w;x++) {
                int j=x*4;byte l=SakiChroma.Luma(row[j+2],row[j+1],row[j]);
                Pixel(row,j,l,grid,new PointF((x+.5f)/w,(y+.5f)/h),intensity);
            }
            Marshal.Copy(row,0,ptr,row.Length);
        }
    }
}

sealed class SakiColorCanvas : Control
{
    readonly Bitmap original,mask;
    readonly List<SakiColorMark> marks=new List<SakiColorMark>();
    readonly Stack<SakiColorMark> undone=new Stack<SakiColorMark>();
    Bitmap preview;
    SakiColorMark active;
    float zoom=1;
    PointF pan;
    Point lastMouse;
    bool panning;
    internal Color Ink=Color.FromArgb(204,142,105);
    internal int BrushSize=14;
    internal int Mode; // 0: marks; 1: result; 2: original grayscale
    internal event EventHandler MarksChanged;
    internal SakiColorCanvas(Bitmap gray)
    {
        original=gray;mask=new Bitmap(gray.Width,gray.Height,PixelFormat.Format32bppArgb);
        DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(235,235,235);TabStop=true;
    }
    internal Bitmap Mask{get{return mask;}}
    internal bool HasPreview{get{return preview!=null;}}
    internal void SetPreview(Bitmap image)
    {Bitmap old=preview;preview=image;if(old!=null)old.Dispose();Mode=image==null?0:1;Invalidate();}
    internal void Fit(){zoom=1;pan=PointF.Empty;Invalidate();}
    internal void Undo()
    {if(marks.Count==0)return;int i=marks.Count-1;undone.Push(marks[i]);marks.RemoveAt(i);Rebuild();}
    internal void Redo()
    {if(undone.Count==0)return;marks.Add(undone.Pop());Rebuild();}
    internal void ClearMarks(){marks.Clear();undone.Clear();Rebuild();}
    internal List<SakiColorMark> CaptureMarks(){return new List<SakiColorMark>(marks);}
    internal void RestoreMarks(IEnumerable<SakiColorMark> strokes){marks.Clear();marks.AddRange(strokes);undone.Clear();Rebuild();}
    void Rebuild(){SakiColorMask.Draw(mask,marks);Changed();}
    void Changed(){Mode=0;Invalidate();if(MarksChanged!=null)MarksChanged(this,EventArgs.Empty);}
    RectangleF ImageRect()
    {
        float scale=Math.Min(Math.Max(1,Width-16)/(float)original.Width,Math.Max(1,Height-16)/(float)original.Height)*zoom;
        float w=original.Width*scale,h=original.Height*scale;
        return new RectangleF((Width-w)/2+pan.X,(Height-h)/2+pan.Y,w,h);
    }
    Point ToImage(Point point,RectangleF r)
    {return new Point(Math.Max(0,Math.Min(original.Width-1,(int)((point.X-r.X)*original.Width/r.Width))),Math.Max(0,Math.Min(original.Height-1,(int)((point.Y-r.Y)*original.Height/r.Height))));}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);RectangleF r=ImageRect();
        e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        e.Graphics.FillRectangle(Brushes.White,r);
        e.Graphics.DrawImage(Mode==1&&preview!=null?preview:original,r);
        if(Mode==0)e.Graphics.DrawImage(mask,r);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);Focus();lastMouse=e.Location;
        if(e.Button==MouseButtons.Right||e.Button==MouseButtons.Middle){panning=true;Capture=true;return;}
        RectangleF r=ImageRect();if(e.Button!=MouseButtons.Left||!r.Contains(e.Location))return;
        active=new SakiColorMark(Ink,Math.Max(1,BrushSize/2),ToImage(e.Location,r));
        marks.Add(active);undone.Clear();Capture=true;
        SakiColorMask.DrawSegment(mask,active.Color,active.Radius,active.Points[0],active.Points[0]);Changed();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(panning&&Capture){pan.X+=e.X-lastMouse.X;pan.Y+=e.Y-lastMouse.Y;lastMouse=e.Location;Invalidate();return;}
        if(active==null||!Capture)return;
        Point next=ToImage(e.Location,ImageRect()),prior=active.Points[active.Points.Count-1];
        if(next==prior)return;
        active.Points.Add(next);SakiColorMask.DrawSegment(mask,active.Color,active.Radius,prior,next);Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {base.OnMouseUp(e);active=null;panning=false;Capture=false;}
    protected override void OnMouseCaptureChanged(EventArgs e)
    {base.OnMouseCaptureChanged(e);if(!Capture){active=null;panning=false;}}
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);RectangleF before=ImageRect();
        float u=(e.X-before.X)/before.Width,v=(e.Y-before.Y)/before.Height;
        zoom=Math.Max(.5f,Math.Min(8,zoom*(e.Delta>0?1.25f:.8f)));
        RectangleF after=ImageRect();pan.X+=e.X-(after.X+u*after.Width);pan.Y+=e.Y-(after.Y+v*after.Height);Invalidate();
    }
    protected override void Dispose(bool disposing)
    {if(disposing){mask.Dispose();if(preview!=null)preview.Dispose();}base.Dispose(disposing);}
}

sealed class SakiColorizeForm : SakiWindow
{
    readonly SakiColorSource source;
    readonly SakiColorPlane plane;
    readonly Bitmap gray;
    readonly SakiColorCanvas canvas;
    readonly SakiPhotoSlider brush=new SakiPhotoSlider("Brush size",2,80,14,1);
    readonly SakiPhotoSlider intensity=new SakiPhotoSlider("Color intensity",0,100,100,1);
    readonly SakiPhotoSlider edge=new SakiPhotoSlider("Edge protection",0,100,85,1);
    readonly Button ink=new Button{Text="Choose color...",Dock=DockStyle.Fill};
    readonly Button solve=new Button{Text="Colorize / Preview",Dock=DockStyle.Fill,BackColor=Color.FromArgb(192,0,108),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
    readonly Button save=new Button{Text="Apply to photo",Dock=DockStyle.Fill,Enabled=false};
    readonly Button stop=new Button{Text="Cancel processing",Dock=DockStyle.Fill,Enabled=false};
    readonly Button close=new Button{Text="Cancel",Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel};
    readonly Label status=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill,Minimum=0,Maximum=100};
    readonly Panel tools=new Panel{Dock=DockStyle.Fill,AutoScroll=false,BackColor=Color.White};
    readonly System.ComponentModel.BackgroundWorker worker=new System.ComponentModel.BackgroundWorker();
    SakiColorGrid solution;
    internal SakiColorRecipe AcceptedRecipe {get;private set;}
    Bitmap pendingPreview;
    SakiColorGrid pendingGrid;
    Color selectedInk=Color.FromArgb(204,142,105);
    internal SakiColorizeForm(string file,SakiColorRecipe previous)
    {
        if(previous!=null)previous.Validate();
        source=new SakiColorSource(file);string path=source.Path;
        using(Bitmap thumb=Program.SakiPhotoThumbnail(path,1200))plane=new SakiColorPlane(thumb);
        gray=SakiColorRender.GrayPreview(plane);canvas=new SakiColorCanvas(gray){Dock=DockStyle.Fill,Margin=Padding.Empty};
        Text="SAKI | Smart Colorization - "+Path.GetFileName(path);
        StartPosition=FormStartPosition.CenterParent;BackColor=Color.White;Font=new Font("Segoe UI",9f);AutoScaleMode=AutoScaleMode.Font;
        Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(1140,Math.Max(760,work.Width-60)),Math.Min(790,Math.Max(540,work.Height-80)));
        MinimumSize=new Size(760,560);
        BuildLayout(previous!=null);WireEvents();SetInk(selectedInk);
        if(previous==null)status.Text="Mark different regions with their intended colors, then click Colorize.";
        else RestoreRecipe(previous);
    }
    void RestoreRecipe(SakiColorRecipe recipe)
    {
        intensity.Value=recipe.Intensity;edge.Value=recipe.Edge;canvas.RestoreMarks(recipe.RestoreMarks());
        solution=recipe.Grid;canvas.SetPreview(SakiColorRender.Preview(plane,solution,intensity.Value,null));
        save.Enabled=true;status.Text="Colorization restored. Refine the marks or apply to the photograph.";
    }
    void RemoveColorization()
    {
        if(worker.IsBusy)return;
        AcceptedRecipe=null;DialogResult=DialogResult.OK;Close();
    }
    static void Add(TableLayoutPanel table,Control control,int height)
    {
        int row=table.RowCount++;table.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
        control.Dock=DockStyle.Fill;control.Margin=new Padding(2);table.Controls.Add(control,0,row);
    }
    static Button ActionButton(string text,Action action)
    {Button b=new Button{Text=text,Dock=DockStyle.Fill,Margin=new Padding(2)};b.Click+=delegate{action();};return b;}
    static TableLayoutPanel ButtonRow(params Control[] items)
    {
        TableLayoutPanel row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=items.Length,RowCount=1,Margin=Padding.Empty};
        for(int i=0;i<items.Length;i++){row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/items.Length));row.Controls.Add(items[i],i,0);}
        return row;
    }
    void BuildLayout(bool hasPrevious)
    {
        TableLayoutPanel root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(8)};
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,28));root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        TableLayoutPanel body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,270));
        body.Controls.Add(canvas,0,0);body.Controls.Add(tools,1,0);tools.Controls.Add(BuildTools());root.Controls.Add(body,0,0);
        TableLayoutPanel line=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));line.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,155));
        line.Controls.Add(status,0,0);line.Controls.Add(progress,1,0);root.Controls.Add(line,0,1);
        Control actions=hasPrevious?ButtonRow(ActionButton("Remove colorization",RemoveColorization),close,stop,save):ButtonRow(close,stop,save);
        root.Controls.Add(actions,0,2);Controls.Add(root);CancelButton=close;
    }
    TableLayoutPanel BuildTools()
    {
        TableLayoutPanel stack=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=0,Padding=new Padding(4,0,0,0),AutoScroll=false};
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        Add(stack,new Label{Text="SMART COLORIZATION",Font=new Font("Segoe UI",11f,FontStyle.Bold),ForeColor=Color.FromArgb(80,30,49),TextAlign=ContentAlignment.MiddleLeft},30);
        Add(stack,new Label{Text="Paint short strokes on skin, sky, clothes, vegetation and other regions.",TextAlign=ContentAlignment.MiddleLeft},43);
        Add(stack,Palette(),34);Add(stack,ink,32);
        Add(stack,ButtonRow(ActionButton("Brush",delegate{SetInk(selectedInk);}),ActionButton("Eraser",delegate{canvas.Ink=Color.Empty;ink.Text="Eraser active";ink.BackColor=Color.White;ink.ForeColor=Color.Black;})),31);
        Add(stack,brush,28);Add(stack,intensity,28);Add(stack,edge,28);
        Add(stack,ButtonRow(ActionButton("Undo",canvas.Undo),ActionButton("Redo",canvas.Redo),ActionButton("Reset",ResetMarks)),31);
        Add(stack,ButtonRow(ActionButton("Marks",delegate{View(0);}),ActionButton("Original",delegate{View(2);}),ActionButton("Result",delegate{View(1);})),31);
        Add(stack,ActionButton("Fit image",canvas.Fit),30);
        Add(stack,new Label{Text="Wheel: zoom | Right drag: pan",ForeColor=Color.DimGray,TextAlign=ContentAlignment.MiddleLeft},26);
        solve.FlatAppearance.BorderSize=0;Add(stack,solve,40);
        stack.RowCount++;stack.RowStyles.Add(new RowStyle(SizeType.Percent,100));return stack;
    }
    TableLayoutPanel Palette()
    {
        Color[] colors={Color.FromArgb(204,142,105),Color.FromArgb(63,133,201),Color.FromArgb(77,128,63),Color.FromArgb(149,49,48),Color.FromArgb(125,85,53),Color.FromArgb(225,198,138),Color.Gray};
        TableLayoutPanel row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=colors.Length,RowCount=1,Margin=Padding.Empty};
        foreach(Color c in colors) {
            Color choice=c;Button tile=ActionButton("",delegate{SetInk(choice);});tile.BackColor=c;tile.FlatStyle=FlatStyle.Flat;tile.FlatAppearance.BorderColor=Color.Silver;
            tile.AccessibleName="Color "+c.R+", "+c.G+", "+c.B;row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/colors.Length));row.Controls.Add(tile);
        }
        return row;
    }
    void SetInk(Color color)
    {selectedInk=color;canvas.Ink=color;ink.BackColor=color;ink.ForeColor=color.GetBrightness()<.5?Color.White:Color.Black;ink.Text="Choose color...";}
    void View(int mode)
    {if(mode==1&&!canvas.HasPreview){status.Text="Generate a new preview first.";return;}canvas.Mode=mode;canvas.Invalidate();}
    void ResetMarks()
    {if(MessageBox.Show(this,"Remove all color marks?",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)canvas.ClearMarks();}
    void InvalidateSolution()
    {solution=null;canvas.SetPreview(null);save.Enabled=false;status.Text="Marks or settings changed. Generate a new preview.";progress.Value=0;}
    void WireEvents()
    {
        ink.Click+=delegate{using(ColorDialog d=new ColorDialog{Color=selectedInk,FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK)SetInk(d.Color);};
        brush.ValueChanged+=delegate{canvas.BrushSize=brush.Value;};
        intensity.ValueChanged+=delegate{InvalidateSolution();};edge.ValueChanged+=delegate{InvalidateSolution();};
        canvas.MarksChanged+=delegate{InvalidateSolution();};solve.Click+=delegate{StartPreview();};save.Click+=delegate{ApplyToPhoto();};
        stop.Click+=delegate{if(worker.IsBusy){worker.CancelAsync();stop.Enabled=false;status.Text="Cancelling...";}};
        worker.WorkerReportsProgress=true;worker.WorkerSupportsCancellation=true;
        worker.DoWork+=RunWork;worker.ProgressChanged+=delegate(object sender,System.ComponentModel.ProgressChangedEventArgs e){progress.Value=Math.Max(0,Math.Min(100,e.ProgressPercentage));};
        worker.RunWorkerCompleted+=WorkCompleted;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(worker.IsBusy){e.Cancel=true;worker.CancelAsync();DialogResult=DialogResult.None;status.Text="Cancelling...";}};
    }
    sealed class Job
    {
        internal int[] Mask;internal int Edge,Intensity;
    }
    void SetBusy(bool busy)
    {tools.Enabled=!busy;canvas.Enabled=!busy;close.Enabled=!busy;stop.Enabled=busy;save.Enabled=!busy&&solution!=null;UseWaitCursor=busy;}
    void StartPreview()
    {
        int[] mask=SakiColorMask.Read(canvas.Mask,plane);bool found=false;
        foreach(int p in mask)if((p&unchecked((int)0xff000000))!=0){found=true;break;}
        if(!found){status.Text="Paint at least one color on the photograph.";return;}
        InvalidateSolution();SetBusy(true);status.Text="Optimizing color propagation...";
        worker.RunWorkerAsync(new Job{Mask=mask,Edge=edge.Value,Intensity=intensity.Value});
    }
    void ApplyToPhoto()
    {
        if(solution==null||worker.IsBusy)return;
        AcceptedRecipe=new SakiColorRecipe(source,solution,intensity.Value,edge.Value,canvas.CaptureMarks());
        DialogResult=DialogResult.OK;Close();
    }
    void RunWork(object sender,System.ComponentModel.DoWorkEventArgs e)
    {
        Job job=(Job)e.Argument;Func<bool> cancel=()=>worker.CancellationPending;
        try {
            pendingGrid=SakiColorRender.Optimize(plane,job.Mask,job.Edge,cancel,p=>worker.ReportProgress(p));
            pendingPreview=SakiColorRender.Preview(plane,pendingGrid,job.Intensity,cancel);worker.ReportProgress(100);
            SakiColorRender.CheckCancel(cancel);
        }catch(OperationCanceledException){e.Cancel=true;}
    }
    void WorkCompleted(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e)
    {
        if(e.Error!=null||e.Cancelled) {
            if(pendingPreview!=null){pendingPreview.Dispose();pendingPreview=null;}pendingGrid=null;
            SetBusy(false);progress.Value=0;status.Text=e.Cancelled?"Cancelled.":"Error: "+e.Error.Message;
            if(e.Error!=null)MessageBox.Show(this,e.Error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return;
        }
        solution=pendingGrid;pendingGrid=null;canvas.SetPreview(pendingPreview);pendingPreview=null;SetBusy(false);progress.Value=100;
        status.Text="Preview ready. Add marks to refine, or apply to the photograph.";
    }
    protected override void Dispose(bool disposing)
    {if(disposing){worker.Dispose();if(pendingPreview!=null)pendingPreview.Dispose();base.Dispose(disposing);gray.Dispose();return;}base.Dispose(disposing);}
}


// RAW support uses the stable LibRaw C API; no marshaling of libraw_data_t.
// The sensor is developed into linear sRGB 16-bit RGB, then converted to a
// floating point sRGB working buffer. Only display/JPEG quantizes to 8 bits.
static class SakiRaw
{
    internal static readonly string[] Extensions={"cr2","cr3","crw","nef","nrw","arw","sr2","srf","raf","rw2","raw","orf","pef","ptx","dng","3fr","fff","iiq","rwl","x3f","srw","kdc","dcr","mrw","erf"};
    static readonly HashSet<string> extensions=new HashSet<string>(Extensions,StringComparer.OrdinalIgnoreCase);
    const string Dll="libraw.dll";
    static readonly object gate=new object();
    static readonly object decodeGate=new object();
    static IntPtr library;
    static readonly float[] srgb=BuildTransfer();
    internal static bool IsRaw(string path){return extensions.Contains(Path.GetExtension(path).TrimStart('.'));}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    static extern IntPtr LoadLibraryExW(string file,IntPtr reserved,uint flags);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libraw_init(uint flags);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_close(IntPtr raw);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int libraw_open_wfile(IntPtr raw,string path);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int libraw_unpack(IntPtr raw);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int libraw_unpack_thumb(IntPtr raw);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libraw_dcraw_make_mem_thumb(IntPtr raw,out int error);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern int libraw_dcraw_process(IntPtr raw);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libraw_dcraw_make_mem_image(IntPtr raw,out int error);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_dcraw_clear_mem(IntPtr image);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr libraw_strerror(int error);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_set_output_bps(IntPtr raw,int value);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_set_output_color(IntPtr raw,int value);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_set_no_auto_bright(IntPtr raw,int value);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_set_gamma(IntPtr raw,int index,float value);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_set_highlight(IntPtr raw,int value);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern float libraw_get_cam_mul(IntPtr raw,int index);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] static extern void libraw_set_user_mul(IntPtr raw,int index,float value);
    static void EnsureLibrary()
    {
        lock(gate){
            if(library!=IntPtr.Zero)return;
            if(IntPtr.Size!=8)throw new NotSupportedException("RAW requires the x64 build of SAKI.");
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Dll);
            if(!File.Exists(path))throw new FileNotFoundException("RAW requires libraw.dll (x64) next to SAKI.exe.",path);
            library=LoadLibraryExW(path,IntPtr.Zero,0x00001100); // DLL directory + safe default directories
            if(library==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Cannot load libraw.dll x64 or one of its dependencies.");
        }
    }
    static void Check(int error,string stage)
    {if(error!=0)throw new InvalidDataException("LibRaw "+stage+": "+Marshal.PtrToStringAnsi(libraw_strerror(error))+" ("+error+")");}
    static void Configure(IntPtr raw)
    {
        libraw_set_output_bps(raw,16);libraw_set_output_color(raw,1); // sRGB primaries
        libraw_set_gamma(raw,0,1f);libraw_set_gamma(raw,1,1f); // linear
        libraw_set_no_auto_bright(raw,1);libraw_set_highlight(raw,2); // blend highlights
        float[] mul=new float[4];bool valid=true;
        for(int i=0;i<4;i++){mul[i]=libraw_get_cam_mul(raw,i);if(i<3&&(mul[i]<=0||float.IsNaN(mul[i])||float.IsInfinity(mul[i])))valid=false;}
        if(valid){if(mul[3]<=0||float.IsNaN(mul[3])||float.IsInfinity(mul[3]))mul[3]=mul[1];for(int i=0;i<4;i++)libraw_set_user_mul(raw,i,mul[i]);}
    }
    internal static SakiRawFrame Decode(string path,int maxSide=0)
    {
        lock(decodeGate) return DecodeCore(path,maxSide);
    }
    internal static Bitmap CameraJpeg(string path)
    {
        lock(decodeGate){
            EnsureLibrary();IntPtr raw=IntPtr.Zero,image=IntPtr.Zero;
            try{
                raw=libraw_init(0);if(raw==IntPtr.Zero)throw new OutOfMemoryException("LibRaw initialization failed.");
                Check(libraw_open_wfile(raw,Path.GetFullPath(path)),"open");
                Check(libraw_unpack_thumb(raw),"embedded preview");int error;
                image=libraw_dcraw_make_mem_thumb(raw,out error);Check(error,"memory preview");
                if(image==IntPtr.Zero||Marshal.ReadInt32(image)!=1)throw new NotSupportedException("No supported embedded JPEG preview is available.");
                int size=Marshal.ReadInt32(image,12);
                if(size<2||size>64*1024*1024)throw new InvalidDataException("Invalid embedded JPEG size.");
                byte[] data=new byte[size];Marshal.Copy(IntPtr.Add(image,16),data,0,size);
                if(data[0]!=255||data[1]!=216)throw new InvalidDataException("Embedded preview is not JPEG.");
                using(var stream=new MemoryStream(data,false))using(var source=Image.FromStream(stream,true,true))return new Bitmap(source);
            }catch(EntryPointNotFoundException ex){throw new NotSupportedException("This LibRaw build does not expose the embedded preview API.",ex);}
            finally{try{if(image!=IntPtr.Zero)libraw_dcraw_clear_mem(image);}finally{if(raw!=IntPtr.Zero)libraw_close(raw);}}
        }
    }
    static SakiRawFrame DecodeCore(string path,int maxSide)
    {
        EnsureLibrary();IntPtr raw=IntPtr.Zero,image=IntPtr.Zero;
        try {
            raw=libraw_init(0);if(raw==IntPtr.Zero)throw new OutOfMemoryException("LibRaw initialization failed.");
            Check(libraw_open_wfile(raw,Path.GetFullPath(path)),"open");
            Check(libraw_unpack(raw),"unpack");Configure(raw);
            Check(libraw_dcraw_process(raw),"develop");int error;
            image=libraw_dcraw_make_mem_image(raw,out error);Check(error,"memory image");
            if(image==IntPtr.Zero)throw new InvalidDataException("LibRaw returned no image.");
            // The processed image owns its allocation independently of the LibRaw context.
            libraw_close(raw);raw=IntPtr.Zero;
            return ReadFrame(image,maxSide);
        } catch(EntryPointNotFoundException ex){throw new NotSupportedException("Incompatible LibRaw C API. Use a recent official x64 build.",ex);}
        finally {try{if(image!=IntPtr.Zero)libraw_dcraw_clear_mem(image);}finally{if(raw!=IntPtr.Zero)libraw_close(raw);}}
    }
    static SakiRawFrame ReadFrame(IntPtr image,int maxSide)
    {
        // libraw_processed_image_t: enum, height, width, colors, bits, data_size, data[1].
        int h=(ushort)Marshal.ReadInt16(image,4),w=(ushort)Marshal.ReadInt16(image,6);
        int colors=(ushort)Marshal.ReadInt16(image,8),bits=(ushort)Marshal.ReadInt16(image,10);
        long bytes=(uint)Marshal.ReadInt32(image,12),expected=(long)w*h*colors*2;
        if(Marshal.ReadInt32(image)!=2||w<1||h<1||colors!=3||bits!=16||bytes<expected||expected>int.MaxValue-16)
            throw new InvalidDataException("LibRaw did not return a supported 16-bit RGB bitmap.");
        double scale=maxSide<=0?1:Math.Min(1.0,maxSide/(double)Math.Max(w,h));
        int dw=Math.Max(1,(int)Math.Round(w*scale)),dh=Math.Max(1,(int)Math.Round(h*scale));
        if((long)dw*dh>100000000)throw new NotSupportedException("RAW exceeds the 100 MP memory safety limit.");
        var frame=new SakiRawFrame(dw,dh);short[] row=new short[checked(w*3)];
        frame.BaseGain=EstimateBaseGain(image,w,h,row);
        for(int y=0;y<dh;y++){
            int sy=Math.Min(h-1,(int)((y+.5)*h/dh));
            Marshal.Copy(IntPtr.Add(image,checked(16+sy*w*6)),row,0,row.Length);
            for(int x=0;x<dw;x++){
                int sx=Math.Min(w-1,(int)((x+.5)*w/dw))*3,i=(y*dw+x)*3;
                for(int c=0;c<3;c++)frame.Pixels[i+c]=srgb[(ushort)row[sx+c]];
            }
        }
        return frame;
    }
    static float EstimateBaseGain(IntPtr image,int w,int h,short[] row)
    {
        // Use the same native-resolution sampling grid for every preview and export.
        int[] histogram=new int[1024];int count=0;
        int nx=Math.Min(w,96),ny=Math.Min(h,96);
        for(int y=0;y<ny;y++){
            int sy=(int)((y+.5)*h/ny);Marshal.Copy(IntPtr.Add(image,checked(16+sy*w*6)),row,0,row.Length);
            for(int x=0;x<nx;x++){
                int i=(int)((x+.5)*w/nx)*3;
                double l=(.2126*(ushort)row[i]+.7152*(ushort)row[i+1]+.0722*(ushort)row[i+2])/65535.0;
                histogram[Math.Min(1023,(int)(l*1024))]++;count++;
            }
        }
        int target=(int)Math.Ceiling(count*.95),sum=0,bin=0;
        while(bin<1023&&(sum+=histogram[bin])<target)bin++;
        double white=(bin+.5)/1024.0;
        // A bounded exposure lift; do not force a nearly black scene to daylight.
        return (float)Math.Max(1,Math.Min(Math.Min(4.5,1+3.5*Math.Min(1,white/.045)),.64/white));
    }
    static float[] BuildTransfer()
    {float[] table=new float[65536];for(int i=0;i<table.Length;i++){double v=i/65535.0;table[i]=(float)(v<=.0031308?12.92*v:1.055*Math.Pow(v,1/2.4)-.055);}return table;}
}

sealed class SakiRawFrame
{
    internal readonly int Width,Height;
    internal readonly float[] Pixels;
    internal float BaseGain=1f;
    internal SakiRawFrame(int w,int h){Width=w;Height=h;Pixels=new float[checked(w*h*3)];}
    internal SakiRawFrame Copy(){var result=new SakiRawFrame(Width,Height){BaseGain=BaseGain};Array.Copy(Pixels,result.Pixels,Pixels.Length);return result;}
    internal Bitmap BaseBitmap(bool standard)
    {if(!standard)return Bitmap8();var frame=Copy();SakiRawBaseDevelopment.Apply(frame);return frame.Bitmap8();}
    internal static float Clip(double v){return (float)Math.Max(0,Math.Min(1,v));}
    internal static byte Byte(float v){return (byte)Math.Round(Clip(v)*255);}
    internal static ushort Word(float v){return (ushort)Math.Round(Clip(v)*65535);}
    internal static float Luma(float r,float g,float b){return .2126f*r+.7152f*g+.0722f*b;}
    internal float LumaAt(int i){return Luma(Pixels[i],Pixels[i+1],Pixels[i+2]);}
    internal int Index(int x,int y){return (Math.Max(0,Math.Min(Height-1,y))*Width+Math.Max(0,Math.Min(Width-1,x)))*3;}
    internal Bitmap Bitmap8()
    {
        Bitmap bmp=new Bitmap(Width,Height,PixelFormat.Format32bppArgb);
        try {
            BitmapData data=bmp.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try {
                byte[] row=new byte[Width*4];
                for(int y=0;y<Height;y++){
                    for(int x=0;x<Width;x++){int i=(y*Width+x)*3,j=x*4;row[j]=Byte(Pixels[i+2]);row[j+1]=Byte(Pixels[i+1]);row[j+2]=Byte(Pixels[i]);row[j+3]=255;}
                    Marshal.Copy(row,0,IntPtr.Add(data.Scan0,checked(y*data.Stride)),row.Length);
                }
            }finally{bmp.UnlockBits(data);}
            return bmp;
        }catch{bmp.Dispose();throw;}
    }
}


// Bounded, hue-preserving base tone mapping on linear-light RGB. The neutral
// source remains untouched; use the same gain and curve for preview and export.
static class SakiRawBaseDevelopment
{
    const int Steps=4096;
    static readonly float[] linear=Transfer(false),display=Transfer(true);
    static float[] Transfer(bool encode)
    {
        var table=new float[Steps+1];
        for(int i=0;i<=Steps;i++){
            double x=i/(double)Steps;
            table[i]=(float)(encode?(x<=.0031308?12.92*x:1.055*Math.Pow(x,1/2.4)-.055):(x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4)));
        }
        return table;
    }
    static float Lookup(float[] table,float value)
    {float p=SakiRawFrame.Clip(value)*Steps;int i=Math.Min(Steps-1,(int)p);return table[i]+(table[i+1]-table[i])*(p-i);}
    internal static float Linear(float value){return Lookup(linear,value);}
    internal static float Display(float value){return Lookup(display,value);}
    internal static void Apply(SakiRawFrame frame)
    {
        float gain=frame.BaseGain;if(gain<=1)return;
        const float knee=.45f;float shoulder=1/(1-knee)-1/(gain-knee);
        System.Threading.Tasks.Parallel.For(0,frame.Height,SakiRawEngine.Options(),delegate(int y){
            int end=(y+1)*frame.Width*3;
            for(int i=y*frame.Width*3;i<end;i+=3){
                float r=Lookup(linear,frame.Pixels[i]),g=Lookup(linear,frame.Pixels[i+1]),b=Lookup(linear,frame.Pixels[i+2]);
                float peak=Math.Max(r,Math.Max(g,b));if(peak<=0)continue;
                float x=peak*gain,d=Math.Max(0,x-knee);
                float mapped=x<=knee?x:knee+d/(1+shoulder*d);
                float scale=mapped/peak;
                frame.Pixels[i]=Lookup(display,r*scale);frame.Pixels[i+1]=Lookup(display,g*scale);frame.Pixels[i+2]=Lookup(display,b*scale);
            }
        });
    }
}

// Local exposure compensation using an image-relative, edge-aware illumination map.
// RGB values are decoded to linear light, scaled together, and encoded once.
// The map is built before writing any pixels; no full-size auxiliary RGB buffer.
static class SakiSmartPhotometry
{
    static float Smooth(float lo,float hi,float value)
    {float t=Math.Max(0f,Math.Min(1f,(value-lo)/(hi-lo)));return t*t*(3f-2f*t);}
    static float Guide(float r,float g,float b)
    {return SakiRawBaseDevelopment.Display(SakiRawFrame.Luma(r,g,b));}
    static float Sample(float r,float g,float b)
    {return Guide(SakiRawBaseDevelopment.Linear(r),SakiRawBaseDevelopment.Linear(g),SakiRawBaseDevelopment.Linear(b));}
    sealed class Illumination
    {
        readonly int width,height,columns,rows;
        readonly float[] map;
        readonly float strength;
        internal Illumination(Size size,int amount,Func<int,int,float> sample)
        {
            width=size.Width;height=size.Height;strength=amount/100f;
            double scale=64.0/Math.Max(width,height);
            columns=Math.Max(1,Math.Min(width,(int)Math.Round(width*scale)));
            rows=Math.Max(1,Math.Min(height,(int)Math.Round(height*scale)));
            map=new float[columns*rows];
            for(int y=0;y<rows;y++)for(int x=0;x<columns;x++)map[y*columns+x]=Cell(x,y,sample);
        }
        float Cell(int x,int y,Func<int,int,float> sample)
        {
            int x0=x*width/columns,x1=(x+1)*width/columns;
            int y0=y*height/rows,y1=(y+1)*height/rows;
            int nx=Math.Min(6,x1-x0),ny=Math.Min(6,y1-y0),count=0;float sum=0;
            for(int j=0;j<ny;j++)for(int i=0;i<nx;i++){
                float v=sample(x0+(2*i+1)*(x1-x0)/(2*nx),y0+(2*j+1)*(y1-y0)/(2*ny));
                if(v>=0){sum+=v;count++;}
            }
            return count==0?-1f:sum/count;
        }
        void Accumulate(int index,float spatial,float center,ref float total,ref float weights)
        {
            float v=map[index];if(v<0)return;
            float d=(v-center)/.085f,w=spatial/(1f+d*d);
            total+=v*w;weights+=w;
        }
        float At(int x,int y,float center)
        {
            float gx=Math.Max(0f,Math.Min(columns-1,(x+.5f)*columns/width-.5f));
            float gy=Math.Max(0f,Math.Min(rows-1,(y+.5f)*rows/height-.5f));
            int a=(int)gx,b=(int)gy,c=Math.Min(columns-1,a+1),d=Math.Min(rows-1,b+1);
            float tx=gx-a,ty=gy-b,total=center*.22f,weights=.22f;
            Accumulate(b*columns+a,(1-tx)*(1-ty),center,ref total,ref weights);
            Accumulate(b*columns+c,tx*(1-ty),center,ref total,ref weights);
            Accumulate(d*columns+a,(1-tx)*ty,center,ref total,ref weights);
            Accumulate(d*columns+c,tx*ty,center,ref total,ref weights);
            return total/weights;
        }
        internal void Correct(int x,int y,ref float r,ref float g,ref float b)
        {
            r=SakiRawBaseDevelopment.Linear(r);g=SakiRawBaseDevelopment.Linear(g);b=SakiRawBaseDevelopment.Linear(b);
            float peak=Math.Max(r,Math.Max(g,b));
            if(peak>0){
                float center=Guide(r,g,b),local=At(x,y,center);
                float blacks=Smooth(.012f,.095f,center);
                float regions=1f-Smooth(.18f,.65f,local);
                float lights=1f-Smooth(.23f,.70f,center);
                float lift=peak*5f*strength*blacks*regions*lights;
                float headroom=1f-peak;
                float factor=1f+lift*headroom/(Math.Max(.000001f,headroom+lift)*peak);
                r*=factor;g*=factor;b*=factor;
            }
            r=SakiRawBaseDevelopment.Display(r);g=SakiRawBaseDevelopment.Display(g);b=SakiRawBaseDevelopment.Display(b);
        }
    }
    internal static void ApplyRaw(SakiRawFrame frame,int amount)
    {
        if(amount<=0)return;
        var guide=new Illumination(new Size(frame.Width,frame.Height),amount,delegate(int x,int y){
            int i=(y*frame.Width+x)*3;return Sample(frame.Pixels[i],frame.Pixels[i+1],frame.Pixels[i+2]);
        });
        System.Threading.Tasks.Parallel.For(0,frame.Height,SakiRawEngine.Options(),delegate(int y){
            for(int x=0;x<frame.Width;x++){
                int i=(y*frame.Width+x)*3;
                guide.Correct(x,y,ref frame.Pixels[i],ref frame.Pixels[i+1],ref frame.Pixels[i+2]);
            }
        });
    }
    internal static void ApplyBitmap(BitmapData data,Size size,int amount)
    {
        if(amount<=0)return;
        var guide=new Illumination(size,amount,delegate(int x,int y){
            IntPtr p=IntPtr.Add(data.Scan0,checked(y*data.Stride+x*4));
            if(Marshal.ReadByte(p,3)==0)return -1f;
            return Sample(Marshal.ReadByte(p,2)/255f,Marshal.ReadByte(p,1)/255f,Marshal.ReadByte(p)/255f);
        });
        int bytes=checked(size.Width*4);
        System.Threading.Tasks.Parallel.For(0,size.Height,SakiRawEngine.Options(),delegate(int y){
            byte[] row=new byte[bytes];IntPtr target=IntPtr.Add(data.Scan0,checked(y*data.Stride));
            Marshal.Copy(target,row,0,bytes);
            for(int x=0;x<size.Width;x++){
                int i=x*4;if(row[i+3]==0)continue;
                float r=row[i+2]/255f,g=row[i+1]/255f,b=row[i]/255f;
                guide.Correct(x,y,ref r,ref g,ref b);
                row[i+2]=SakiRawFrame.Byte(r);row[i+1]=SakiRawFrame.Byte(g);row[i]=SakiRawFrame.Byte(b);
            }
            Marshal.Copy(row,0,target,bytes);
        });
    }
}

// Shared multiscale luminance enhancement. Original neighbours are retained in
// overlapping bands; the RAW path never quantizes RGB or duplicates the frame.
static class SakiNatureDetails
{
    const int BandRows=32;
    sealed class Band
    {
        internal readonly int Width,Height,Halo;
        internal readonly float[] Luma,Alpha;
        readonly int fine,medium,coarse;
        readonly float strength;
        internal Band(Size size,int amount,bool alpha)
        {
            Width=size.Width;Height=size.Height;strength=Math.Max(0,Math.Min(100,amount))/100f;
            float scale=Math.Max(1f,Math.Min(4f,Math.Max(Width,Height)/1600f));
            fine=Math.Max(1,(int)Math.Round(scale));medium=3*fine;coarse=8*fine;Halo=coarse;
            int length=checked((Math.Min(BandRows,Height)+2*Halo)*Width);
            Luma=new float[length];if(alpha)Alpha=new float[length];
        }
        internal void Run(Action<int,int> read,Action<int,int> write)
        {
            int capacity=Math.Min(BandRows,Height)+2*Halo;
            for(int row=0;row<capacity;row++)ReadClamped(read,row-Halo,row);
            for(int start=0;start<Height;start+=BandRows){
                int first=start,rows=Math.Min(BandRows,Height-first);
                System.Threading.Tasks.Parallel.For(0,rows,SakiRawEngine.Options(),delegate(int row){write(first+row,row+Halo);});
                if(first+rows>=Height)break;
                // Retain original pixels on both sides of the next band boundary.
                int keep=capacity-rows,offset=checked(rows*Width),count=checked(keep*Width);
                Array.Copy(Luma,offset,Luma,0,count);
                if(Alpha!=null)Array.Copy(Alpha,offset,Alpha,0,count);
                for(int row=keep;row<capacity;row++)ReadClamped(read,first+rows+row-Halo,row);
            }
        }
        void ReadClamped(Action<int,int> read,int y,int row)
        {read(Math.Max(0,Math.Min(Height-1,y)),row*Width);}
        float NeighbourWeight(int index,float center,float sigma)
        {
            float d=(Luma[index]-center)/sigma;
            return (Alpha==null?1f:Alpha[index])/(1f+d*d);
        }
        float Detail(int x,int row,int radius,float center,float sigma)
        {
            int left=Math.Max(0,x-radius),right=Math.Min(Width-1,x+radius);
            int top=(row-radius)*Width,mid=row*Width,bottom=(row+radius)*Width;
            float sum=0,weight=0;
            Accumulate(top+x,center,sigma,2,ref sum,ref weight);
            Accumulate(bottom+x,center,sigma,2,ref sum,ref weight);
            Accumulate(mid+left,center,sigma,2,ref sum,ref weight);
            Accumulate(mid+right,center,sigma,2,ref sum,ref weight);
            Accumulate(top+left,center,sigma,1,ref sum,ref weight);
            Accumulate(top+right,center,sigma,1,ref sum,ref weight);
            Accumulate(bottom+left,center,sigma,1,ref sum,ref weight);
            Accumulate(bottom+right,center,sigma,1,ref sum,ref weight);
            return sum/(weight+4f);
        }
        void Accumulate(int i,float center,float sigma,float spatial,ref float sum,ref float weight)
        {
            float w=spatial*NeighbourWeight(i,center,sigma);sum+=(center-Luma[i])*w;weight+=w;
        }
        static float Soft(float value,float threshold)
        {return value>threshold?value-threshold:value < -threshold?value+threshold:0f;}
        internal float Shift(int x,int row)
        {
            int i=row*Width+x;float v=Luma[i];if(Alpha!=null&&Alpha[i]==0)return 0;
            // Fine-scale noise gate is stronger in dark regions. The medium
            // and coarse responses reveal structures without a hard edge mask.
            float noise=.003f+.005f*(1-v)*(1-v);
            float a=Soft(Detail(x,row,fine,v,.055f),noise);
            float b=Soft(Detail(x,row,medium,v,.085f),noise*.65f);
            float c=Soft(Detail(x,row,coarse,v,.12f),noise*.4f);
            float protection=Math.Min(1f,Math.Min(v*12f,(1-v)*12f));
            float shift=strength*protection*(.95f*a+.8f*b+.55f*c);
            return Math.Max(-.11f,Math.Min(.11f,shift));
        }
    }
    // Limit the luminance offset using RGB headroom, rather than clipping
    // channels independently (which could change their relative differences).
    static float SafeShift(float r,float g,float b,float shift)
    {
        float low=Math.Min(r,Math.Min(g,b)),high=Math.Max(r,Math.Max(g,b));
        return Math.Max(-low,Math.Min(1f-high,shift));
    }
    internal static void ApplyRaw(SakiRawFrame frame,int amount)
    {
        if(amount<=0)return;
        Band band=new Band(new Size(frame.Width,frame.Height),amount,false);
        band.Run(delegate(int y,int offset){
            int source=y*frame.Width*3;
            for(int x=0;x<frame.Width;x++)band.Luma[offset+x]=frame.LumaAt(source+x*3);
        },delegate(int y,int row){
            int start=y*frame.Width*3;
            for(int x=0;x<frame.Width;x++){
                int i=start+x*3;float d=SafeShift(frame.Pixels[i],frame.Pixels[i+1],frame.Pixels[i+2],band.Shift(x,row));
                for(int c=0;c<3;c++)frame.Pixels[i+c]=SakiRawFrame.Clip(frame.Pixels[i+c]+d);
            }
        });
    }
    internal static void ApplyBitmap(BitmapData data,Size size,int amount)
    {
        if(amount<=0)return;
        Band band=new Band(size,amount,true);int bytes=checked(size.Width*4);
        byte[] input=new byte[bytes];
        var outputRows=new byte[Math.Min(BandRows,size.Height)][];
        for(int row=0;row<Math.Min(BandRows,size.Height);row++)outputRows[row]=new byte[bytes];
        band.Run(delegate(int y,int offset){
            Marshal.Copy(IntPtr.Add(data.Scan0,checked(y*data.Stride)),input,0,bytes);
            for(int x=0;x<size.Width;x++){
                int i=x*4;band.Luma[offset+x]=SakiRawFrame.Luma(input[i+2]/255f,input[i+1]/255f,input[i]/255f);
                band.Alpha[offset+x]=input[i+3]/255f;
            }
        },delegate(int y,int row){
            byte[] pixels=outputRows[row-band.Halo];IntPtr target=IntPtr.Add(data.Scan0,checked(y*data.Stride));
            Marshal.Copy(target,pixels,0,bytes);
            for(int x=0;x<size.Width;x++){
                int i=x*4;if(pixels[i+3]==0)continue;
                float d=SafeShift(pixels[i+2]/255f,pixels[i+1]/255f,pixels[i]/255f,band.Shift(x,row));
                int delta=(int)Math.Round(d*255f);
                for(int c=0;c<3;c++)pixels[i+c]=(byte)Math.Max(0,Math.Min(255,pixels[i+c]+delta));
            }
            Marshal.Copy(pixels,0,target,bytes);
        });
    }
}

// High precision implementation of the existing Cinema controls. All image
// buffers are float, and interpolated tables are not quantized to bytes.
sealed class SakiRawEngine
{
    readonly SakiPhotoSettings s;readonly SakiHue hue;
    readonly float[][] preset=new float[3][],manual=new float[3][];
    const int N=4096;
    internal SakiRawEngine(SakiPhotoSettings settings)
    {
        s=settings;hue=new SakiHue(s);
        double ev=Math.Pow(2,s.Exposure),contrast=Math.Pow(2,s.Contrast/50.0);
        for(int c=0;c<3;c++){
            preset[c]=new float[N+1];manual[c]=new float[N+1];
            for(int i=0;i<=N;i++){
                double x=i/(double)N;
                preset[c][i]=PresetValue(c,x,s.Preset);
                manual[c][i]=ManualValue(c,x,ev,contrast);
            }
        }
    }
    static float Clip(double v){return SakiRawFrame.Clip(v);}
    static float Exposure(double v,double ev)
    {
        if(ev==1)return Clip(v);
        double linear=v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
        linear*=ev;return Clip(linear<=.0031308?12.92*linear:1.055*Math.Pow(linear,1/2.4)-.055);
    }
    static float PresetValue(int c,double x,SakiPhotoPreset p)
    {
        if(p==null)return (float)x;
        double y=Exposure(x,Math.Pow(2,p.Exposure));y=Clip((y-.5)*(1+p.Contrast)+.5);
        y=Clip(y+p.Curve*(2*y-1)*4*y*(1-y));y=p.Fade+(1-p.Fade)*y;
        double mid=4*y*(1-y),split=p.Split*(2*y-1)*mid;
        y+=c==0?p.Warmth*mid+split+p.Tint*mid*.45:c==1?-p.Tint*mid-split*.35:-p.Warmth*mid-split+p.Tint*mid*.45;
        return Clip(y);
    }
    float ManualValue(int c,double x,double ev,double contrast)
    {
        double y=Clip(x+s.Temperature/100.0*.19*(c==0?1:c==1?.12:-1)*4*x*(1-x));
        y=Exposure(y,ev);y=Clip(y+s.Brightness/200.0);y=Clip((y-.5)*contrast+.5);
        y=Math.Pow(Clip((y*255-s.Black)/(s.White-s.Black)),1/s.Gamma);
        if(s.FloatCurves!=null){y=Lookup(s.FloatCurves[0],(float)y);y=Lookup(s.FloatCurves[c+1],(float)y);}
        return Clip(y);
    }
    static float Lookup(float[] table,float x)
    {float p=Clip(x)*(table.Length-1);int i=Math.Min(table.Length-2,(int)p);return table[i]+(table[i+1]-table[i])*(p-i);}
    static void Sat(float[] rgb,double scale)
    {
        if(scale==1)return;
        float l=SakiRawFrame.Luma(rgb[0],rgb[1],rgb[2]);for(int c=0;c<3;c++)rgb[c]=Clip(l+(rgb[c]-l)*scale);
    }
    static double Edge(int x,int y,SakiRawFrame frame)
    {double dx=2.0*(x+.5)/frame.Width-1,dy=2.0*(y+.5)/frame.Height-1;return Math.Min(1,(dx*dx+dy*dy)*.5);}
    static double Hash(int x,int y)
    {uint v=unchecked((uint)x*374761393u+(uint)y*668265263u+1274126177u);v=unchecked((v^(v>>13))*1274126177u);v^=v>>16;return (v&65535)/32767.5-1;}
    internal static System.Threading.Tasks.ParallelOptions Options()
    {return new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=Math.Max(1,Math.Min(8,Environment.ProcessorCount-1))};}
    internal void Render(SakiRawFrame frame,string path)
    {
        if(s.StandardRaw)SakiRawBaseDevelopment.Apply(frame);
        SakiRetouchRecipe edit=s.RetouchFor(path);
        SakiRetouchEngine.ApplyRaw(frame,edit,true);
        SakiColorRecipe recipe;
        if(s.Colorizations!=null&&path!=null&&s.Colorizations.TryGetValue(path,out recipe))recipe.ApplyRaw(frame);
        if(s.SmartPhotometry>0)SakiSmartPhotometry.ApplyRaw(frame,s.SmartPhotometry);
        System.Threading.Tasks.Parallel.For(0,frame.Height,Options(),delegate(int y){RenderRow(frame,y);});
        if(s.NoiseReduction!=0)Denoise(frame);
        if(s.Hdr!=0||s.Sharpness!=0||s.Clarity!=0||s.Dehaze!=0)Detail(frame);
        if(s.NatureDetails!=0)SakiNatureDetails.ApplyRaw(frame,s.NatureDetails);
        if(s.Grain!=0||s.Vignette!=0||s.Bloom!=0)Film(frame);
        SakiRetouchEngine.ApplyRaw(frame,edit,false);
    }
    void RenderRow(SakiRawFrame frame,int y)
    {
        float[] rgb=new float[3],look=new float[3];
        for(int x=0;x<frame.Width;x++){
            int i=(y*frame.Width+x)*3;for(int c=0;c<3;c++)rgb[c]=frame.Pixels[i+c];
            if(s.Strength!=0&&(s.Preset!=null||s.Lut!=null)){
                for(int c=0;c<3;c++)look[c]=Lookup(preset[c],rgb[c]);
                if(s.Preset!=null)Sat(look,1+s.Preset.Saturation);
                if(s.Lut!=null)s.Lut.ApplyFloat(ref look[0],ref look[1],ref look[2]);
                if(s.Preset!=null&&(s.Preset.Grain!=0||s.Preset.Vignette!=0)){
                    double shade=1-s.Preset.Vignette*Edge(x,y,frame),noise=s.Preset.Grain*Hash(x,y);
                    for(int c=0;c<3;c++)look[c]=Clip(look[c]*shade+noise);
                }
                for(int c=0;c<3;c++)rgb[c]=Clip(rgb[c]+(look[c]-rgb[c])*s.Strength);
            }
            for(int c=0;c<3;c++)rgb[c]=Lookup(manual[c],rgb[c]);
            Sat(rgb,1+s.Saturation/100.0);hue.ApplyFloat(ref rgb[0],ref rgb[1],ref rgb[2]);
            Advanced(rgb);
            for(int c=0;c<3;c++)frame.Pixels[i+c]=rgb[c];
        }
    }
    void Advanced(float[] rgb)
    {
        if(s.Highlights!=0||s.Shadows!=0){
            double x=SakiRawFrame.Luma(rgb[0],rgb[1],rgb[2]),a=1-x;
            double shift=.32*6.75*(s.Shadows*x*a*a*a+s.Highlights*x*x*x*a)/100;
            for(int c=0;c<3;c++)rgb[c]=Clip(rgb[c]+shift);
        }
        if(s.Vibrance!=0){double range=Math.Max(rgb[0],Math.Max(rgb[1],rgb[2]))-Math.Min(rgb[0],Math.Min(rgb[1],rgb[2]));Sat(rgb,1+.75*s.Vibrance/100*(s.Vibrance>0?1-range:1));}
    }
    void Denoise(SakiRawFrame frame)
    {
        int stride=checked(frame.Width*3), bandRows=32;
        float[] band=new float[checked((Math.Min(bandRows,frame.Height)+2)*stride)];
        float[] prior=new float[stride];
        double amount=s.NoiseReduction/100.0,sigma=(12+42*amount)/255;
        for(int start=0;start<frame.Height;start+=bandRows)
        {
            int rows=Math.Min(bandRows,frame.Height-start);
            Array.Copy(frame.Pixels,start*stride,band,stride,rows*stride);
            if(start==0)Array.Copy(band,stride,band,0,stride);
            else Array.Copy(prior,0,band,0,stride);
            Array.Copy(band,rows*stride,prior,0,stride);
            if(start+rows<frame.Height)Array.Copy(frame.Pixels,(start+rows)*stride,band,(rows+1)*stride,stride);
            else Array.Copy(band,rows*stride,band,(rows+1)*stride,stride);
            int first=start;
            System.Threading.Tasks.Parallel.For(0,rows,Options(),delegate(int row){
                double[] sum=new double[3];
                for(int x=0;x<frame.Width;x++){
                    int i=(row+1)*stride+x*3,destination=(first+row)*stride+x*3;
                    double weight=4;for(int c=0;c<3;c++)sum[c]=4*band[i+c];
                    for(int oy=-1;oy<=1;oy++)for(int ox=-1;ox<=1;ox++){
                        if(ox==0&&oy==0)continue;
                        int k=(row+1+oy)*stride+Math.Max(0,Math.Min(frame.Width-1,x+ox))*3;
                        double d=0;for(int c=0;c<3;c++)d+=Math.Abs(band[i+c]-band[k+c]);
                        double w=Math.Exp(-.5*d*d/(sigma*sigma))*(Math.Abs(ox)+Math.Abs(oy)==1?2:1);
                        weight+=w;for(int c=0;c<3;c++)sum[c]+=w*band[k+c];
                    }
                    for(int c=0;c<3;c++)frame.Pixels[destination+c]=Clip(band[i+c]+(sum[c]/weight-band[i+c])*amount);
                }
            });
        }
    }
    void Detail(SakiRawFrame frame)
    {
        // A single-channel immutable luminance buffer avoids another full RGB copy.
        float[] lum=new float[frame.Width*frame.Height];for(int i=0;i<lum.Length;i++)lum[i]=frame.LumaAt(i*3);
        SakiRawLocalTone local=new SakiRawLocalTone(frame,lum,false);
        System.Threading.Tasks.Parallel.For(0,frame.Height,Options(),delegate(int y){
            for(int x=0;x<frame.Width;x++){
                int i=(y*frame.Width+x)*3;double v=lum[i/3],tone=local.At(x,y,frame),d=v-tone;
                double shift=s.Hdr/100.0*((.5-tone)*.36+d*.50)*4*v*(1-v)+s.Clarity/100.0*d*.90;
                shift+=s.Dehaze/100.0*(-Math.Min(42/255.0,tone*.18)*(1-v)+d*.65);
                if(s.Sharpness>0){double blur=0;for(int oy=-1;oy<=1;oy++)for(int ox=-1;ox<=1;ox++)blur+=lum[frame.Index(x+ox,y+oy)/3]*(ox==0?2:1)*(oy==0?2:1);shift+=s.Sharpness/100.0*1.3*(v-blur/16);}
                shift=Math.Max(-64/255.0,Math.Min(64/255.0,shift));for(int c=0;c<3;c++)frame.Pixels[i+c]=Clip(frame.Pixels[i+c]+shift);
            }
        });
    }
    void Film(SakiRawFrame frame)
    {
        SakiRawLocalTone glow=null;
        if(s.Bloom>0)glow=new SakiRawLocalTone(frame,null,true);
        double iso=Math.Sqrt(Math.Max(100,s.FilmIso)/400.0),frequency=1500.0/(Math.Max(frame.Width,frame.Height)*(1+s.GrainSize/100.0*5)*Math.Sqrt(iso));
        System.Threading.Tasks.Parallel.For(0,frame.Height,Options(),delegate(int y){
            for(int x=0;x<frame.Width;x++){
                int i=(y*frame.Width+x)*3;double edge=Edge(x,y,frame),shade=1-s.Vignette/100.0*.75*edge*edge;
                double light=glow==null?0:glow.At(x,y,frame)/(85/255.0)*s.Bloom/100.0*.65;
                double gx=x*frequency,gy=y*frequency,l=frame.LumaAt(i);int a=(int)gx,b=(int)gy;double tx=gx-a,ty=gy-b;
                double soft=(Hash(a,b)*(1-tx)+Hash(a+1,b)*tx)*(1-ty)+(Hash(a,b+1)*(1-tx)+Hash(a+1,b+1)*tx)*ty;
                double noise=s.Grain/100.0*18/255*Math.Min(2.8,iso)*(.25+.75*4*l*(1-l))*(soft*(1-s.GrainRoughness/100.0)+Hash((int)(gx*2),(int)(gy*2))*s.GrainRoughness/100.0);
                for(int c=0;c<3;c++){double v=frame.Pixels[i+c];frame.Pixels[i+c]=Clip((v+(1-v)*light)*shade+noise);}
            }
        });
    }
}

sealed class SakiRawLocalTone
{
    readonly int w,h;readonly float[] grid;
    internal SakiRawLocalTone(SakiRawFrame frame,float[] lum,bool highlights)
    {
        double scale=Math.Min(1,384.0/Math.Max(frame.Width,frame.Height));
        w=Math.Max(1,(int)Math.Round(frame.Width*scale));h=Math.Max(1,(int)Math.Round(frame.Height*scale));grid=new float[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int x0=x*frame.Width/w,x1=(x+1)*frame.Width/w,y0=y*frame.Height/h,y1=(y+1)*frame.Height/h;double sum=0;
            for(int yy=y0;yy<y1;yy++)for(int xx=x0;xx<x1;xx++){float v=lum==null?frame.LumaAt((yy*frame.Width+xx)*3):lum[yy*frame.Width+xx];sum+=highlights?Math.Max(0,v-170/255f):v;}
            grid[y*w+x]=(float)(sum/((x1-x0)*(y1-y0)));
        }
        int radius=Math.Max(1,(int)Math.Round(Math.Min(w,h)*(highlights?.025:.045)));float[] tmp=new float[grid.Length];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){float sum=0;int a=Math.Max(0,x-radius),b=Math.Min(w-1,x+radius);for(int k=a;k<=b;k++)sum+=grid[y*w+k];tmp[y*w+x]=sum/(b-a+1);}
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){float sum=0;int a=Math.Max(0,y-radius),b=Math.Min(h-1,y+radius);for(int k=a;k<=b;k++)sum+=tmp[k*w+x];grid[y*w+x]=sum/(b-a+1);}
    }
    internal float At(int x,int y,SakiRawFrame frame)
    {
        double gx=Math.Max(0,Math.Min(w-1,(x+.5)*w/frame.Width-.5)),gy=Math.Max(0,Math.Min(h-1,(y+.5)*h/frame.Height-.5));
        int a=(int)gx,b=(int)gy,c=Math.Min(w-1,a+1),d=Math.Min(h-1,b+1);double tx=gx-a,ty=gy-b;
        return (float)((grid[b*w+a]*(1-tx)+grid[b*w+c]*tx)*(1-ty)+(grid[d*w+a]*(1-tx)+grid[d*w+c]*tx)*ty);
    }
}

// RGB16 encoders do not pass through System.Drawing (which may truncate high-bit-depth data).
static class SakiRawOutput
{
    internal static void Save(SakiRawFrame frame,string folder,string extension,ref string temp)
    {
        string file=Path.Combine(folder,".saki-raw-"+Guid.NewGuid().ToString("N")+".tmp");
        using(FileStream stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            temp=file;
            if(extension==".tif")WriteTiff(frame,stream);
            else if(extension==".png")WritePng(frame,stream);
            else throw new NotSupportedException("RAW output format unavailable.");
            stream.Flush(true);
        }
        // Verify headers, dimensions, bit depth and the expected uncompressed TIFF length.
        using(FileStream stream=File.OpenRead(file))using(BinaryReader reader=new BinaryReader(stream)){
            if(extension==".tif"){
                ValidateTiff(reader,frame);
            }else{
                byte[] h=reader.ReadBytes(29);
                if(h.Length!=29||h[0]!=137||h[12]!=73||h[13]!=72||h[14]!=68||h[15]!=82||ReadBE(h,16)!=(uint)frame.Width||ReadBE(h,20)!=(uint)frame.Height||h[24]!=16||h[25]!=2)throw new InvalidDataException("PNG16 validation failed.");
                stream.Seek(-12,SeekOrigin.End);byte[] end=reader.ReadBytes(12);if(end[4]!=73||end[5]!=69||end[6]!=78||end[7]!=68)throw new InvalidDataException("PNG16 missing IEND.");
            }
        }
    }
    internal static void VerifyMetadataCopy(string before,string after,string ext)
    {
        string original=PixelSignature(before,ext),updated=PixelSignature(after,ext);
        if(!String.Equals(original,updated,StringComparison.Ordinal))throw new InvalidDataException("Metadata write changed the RAW export pixel data or RGB16 layout.");
    }
    static string PixelSignature(string path,string ext)
    {
        using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream))
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            byte[] buffer=new byte[65536];string layout;
            if(ext==".png"){
                byte[] signature=reader.ReadBytes(8);
                if(signature.Length!=8||signature[0]!=137||signature[1]!=80||signature[2]!=78||signature[3]!=71)throw new InvalidDataException("PNG signature invalid.");
                layout=null;bool end=false,hasData=false;
                while(stream.Position<stream.Length){
                    byte[] header=reader.ReadBytes(8);if(header.Length!=8)throw new EndOfStreamException();
                    long length=ReadBE(header,0);string type=Encoding.ASCII.GetString(header,4,4);
                    if(length>stream.Length-stream.Position-4)throw new InvalidDataException("PNG chunk outside file.");
                    if(type=="IHDR"){
                        if(length!=13)throw new InvalidDataException("Invalid PNG IHDR length.");byte[] h=reader.ReadBytes(13);if(h.Length!=13||h[8]!=16||h[9]!=2)throw new InvalidDataException("PNG is not RGB16.");
                        layout=Convert.ToBase64String(h);
                    }else if(type=="IDAT"){HashBytes(stream,hash,buffer,length);hasData=true;}
                    else {stream.Seek(length,SeekOrigin.Current);if(type=="IEND")end=true;}
                    stream.Seek(4,SeekOrigin.Current);if(end)break;
                }
                if(layout==null||!end||!hasData)throw new InvalidDataException("Incomplete RGB16 PNG.");
            }else{
                if(reader.ReadUInt32()!=0x002a4949)throw new InvalidDataException("RGB16 TIFF byte order changed.");
                uint ifd=reader.ReadUInt32();if(ifd>stream.Length-2)throw new InvalidDataException("TIFF IFD outside file.");
                stream.Position=ifd;int count=reader.ReadUInt16();uint w=0,h=0,bits=0,strip=0,bytes=0,samples=0,compression=0,photo=0,planar=0;
                for(int i=0;i<count;i++){
                    ushort tag=reader.ReadUInt16(),type=reader.ReadUInt16();uint n=reader.ReadUInt32(),v=reader.ReadUInt32();
                    if(tag==258&&type==3&&n==3)bits=v;
                    if(n!=1)continue;if(type==3)v&=65535;else if(type!=4)continue;
                    switch(tag){case 256:w=v;break;case 257:h=v;break;case 259:compression=v;break;case 262:photo=v;break;case 273:strip=v;break;case 277:samples=v;break;case 279:bytes=v;break;case 284:planar=v;break;}
                }
                if(w==0||h==0||samples!=3||compression!=1||photo!=2||planar!=1||bits==0||bits>stream.Length-6||strip==0||bytes!=6L*w*h||(long)strip+bytes>stream.Length)throw new InvalidDataException("TIFF RGB16 pixel layout changed.");
                stream.Position=bits;if(reader.ReadUInt16()!=16||reader.ReadUInt16()!=16||reader.ReadUInt16()!=16)throw new InvalidDataException("TIFF is not RGB16.");
                layout=w+"x"+h+" RGB16";stream.Position=strip;HashBytes(stream,hash,buffer,bytes);
            }
            hash.TransformFinalBlock(new byte[0],0,0);return layout+":"+Convert.ToBase64String(hash.Hash);
        }
    }
    static void HashBytes(Stream stream,System.Security.Cryptography.HashAlgorithm hash,byte[] buffer,long length)
    {
        while(length>0){int n=stream.Read(buffer,0,(int)Math.Min(length,buffer.Length));if(n==0)throw new EndOfStreamException();hash.TransformBlock(buffer,0,n,buffer,0);length-=n;}
    }
    static void ValidateTiff(BinaryReader reader,SakiRawFrame frame)
    {
        Stream stream=reader.BaseStream;
        if(reader.ReadUInt32()!=0x002a4949||reader.ReadUInt32()!=8||reader.ReadUInt16()!=13||stream.Length!=TiffOffset+6L*frame.Width*frame.Height)throw new InvalidDataException("TIFF16 header validation failed.");
        uint w=0,h=0,bits=0,offset=0,samples=0,bytes=0;
        for(int i=0;i<13;i++){
            ushort tag=reader.ReadUInt16();reader.ReadUInt16();reader.ReadUInt32();uint value=reader.ReadUInt32();
            switch(tag){case 256:w=value;break;case 257:h=value;break;case 258:bits=value;break;case 273:offset=value;break;case 277:samples=value;break;case 279:bytes=value;break;}
        }
        if(w!=frame.Width||h!=frame.Height||bits!=170||offset!=TiffOffset||samples!=3||bytes!=6L*frame.Width*frame.Height)throw new InvalidDataException("TIFF16 tags validation failed.");
        stream.Position=bits;
        if(reader.ReadUInt16()!=16||reader.ReadUInt16()!=16||reader.ReadUInt16()!=16)throw new InvalidDataException("TIFF16 bit depth validation failed.");
    }
    const uint TiffOffset=8+2+13*12+4+6+8+8;
    static void Tag(BinaryWriter w,ushort tag,ushort type,uint count,uint value){w.Write(tag);w.Write(type);w.Write(count);w.Write(value);}
    static void WriteTiff(SakiRawFrame f,Stream stream)
    {
        // Baseline little-endian RGB, 16 bits per channel, one uncompressed strip, top-left orientation.
        using(BinaryWriter w=new BinaryWriter(stream,Encoding.UTF8,true)){
            w.Write(0x002a4949u);w.Write(8u);w.Write((ushort)13);uint extra=8+2+13*12+4;
            Tag(w,256,4,1,(uint)f.Width);Tag(w,257,4,1,(uint)f.Height);Tag(w,258,3,3,extra);
            Tag(w,259,3,1,1);Tag(w,262,3,1,2);Tag(w,273,4,1,TiffOffset);Tag(w,274,3,1,1);
            Tag(w,277,3,1,3);Tag(w,278,4,1,(uint)f.Height);Tag(w,279,4,1,checked((uint)(6L*f.Width*f.Height)));
            Tag(w,282,5,1,extra+6);Tag(w,283,5,1,extra+14);Tag(w,284,3,1,1);w.Write(0u);
            w.Write((ushort)16);w.Write((ushort)16);w.Write((ushort)16);w.Write(72u);w.Write(1u);w.Write(72u);w.Write(1u);
            byte[] row=new byte[f.Width*6];for(int y=0;y<f.Height;y++){
                int start=y*f.Width*3;for(int i=0;i<f.Width*3;i++){ushort v=SakiRawFrame.Word(f.Pixels[start+i]);row[i*2]=(byte)v;row[i*2+1]=(byte)(v>>8);}w.Write(row);
            }
        }
    }
    static uint ReadBE(byte[] a,int i){return ((uint)a[i]<<24)|((uint)a[i+1]<<16)|((uint)a[i+2]<<8)|a[i+3];}
    static void BE(Stream s,uint v){s.WriteByte((byte)(v>>24));s.WriteByte((byte)(v>>16));s.WriteByte((byte)(v>>8));s.WriteByte((byte)v);}
    static readonly uint[] crc=MakeCrc();
    static uint[] MakeCrc(){uint[] t=new uint[256];for(uint i=0;i<256;i++){uint x=i;for(int b=0;b<8;b++)x=(x&1)!=0?0xedb88320u^(x>>1):x>>1;t[i]=x;}return t;}
    static void Chunk(Stream s,string type,byte[] data,int count)
    {
        byte[] name=Encoding.ASCII.GetBytes(type);BE(s,(uint)count);s.Write(name,0,4);s.Write(data,0,count);
        uint c=0xffffffff;foreach(byte b in name)c=crc[(c^b)&255]^(c>>8);for(int i=0;i<count;i++)c=crc[(c^data[i])&255]^(c>>8);BE(s,c^0xffffffff);
    }
    static void WritePng(SakiRawFrame f,Stream stream)
    {
        stream.Write(new byte[]{137,80,78,71,13,10,26,10},0,8);
        using(MemoryStream h=new MemoryStream()){BE(h,(uint)f.Width);BE(h,(uint)f.Height);h.Write(new byte[]{16,2,0,0,0},0,5);Chunk(stream,"IHDR",h.ToArray(),13);}
        Chunk(stream,"sRGB",new byte[]{0},1);
        // .NET Framework DeflateStream writes raw DEFLATE. PNG requires zlib framing + Adler32.
        using(IdatStream idat=new IdatStream(stream)){
            idat.WriteByte(0x78);idat.WriteByte(0x9c);uint a=1,b=0;
            using(var deflate=new System.IO.Compression.DeflateStream(idat,System.IO.Compression.CompressionMode.Compress,true)){
                byte[] row=new byte[1+f.Width*6];
                for(int y=0;y<f.Height;y++){
                    row[0]=0;int start=y*f.Width*3;
                    for(int i=0;i<f.Width*3;i++){ushort v=SakiRawFrame.Word(f.Pixels[start+i]);row[1+i*2]=(byte)(v>>8);row[2+i*2]=(byte)v;}
                    foreach(byte v in row){a=(a+v)%65521;b=(b+a)%65521;}deflate.Write(row,0,row.Length);
                }
            }
            BE(idat,(b<<16)|a);idat.Flush();
        }
        Chunk(stream,"IEND",new byte[0],0);
    }
    sealed class IdatStream:Stream
    {
        readonly Stream output;readonly byte[] buffer=new byte[65536];int used;
        internal IdatStream(Stream stream){output=stream;}
        public override bool CanRead{get{return false;}}public override bool CanSeek{get{return false;}}public override bool CanWrite{get{return true;}}
        public override long Length{get{throw new NotSupportedException();}}public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
        public override int Read(byte[] b,int o,int n){throw new NotSupportedException();}public override long Seek(long o,SeekOrigin s){throw new NotSupportedException();}public override void SetLength(long l){throw new NotSupportedException();}
        public override void Write(byte[] b,int offset,int count){while(count>0){int n=Math.Min(count,buffer.Length-used);Buffer.BlockCopy(b,offset,buffer,used,n);used+=n;offset+=n;count-=n;if(used==buffer.Length)Flush();}}
        public override void Flush(){if(used>0){Chunk(output,"IDAT",buffer,used);used=0;}}
        protected override void Dispose(bool disposing){if(disposing)Flush();base.Dispose(disposing);}
    }
}


// Read-only metadata inspection. Does not decode image pixels or modify files.
static class SakiMetadata
{
    internal static void Show(string path)
    {
        using (Form form = new SakiWindow { Text = "SAKI | Image Metadata", Size = new Size(820, 620), StartPosition = FormStartPosition.CenterScreen, Font = new Font("Segoe UI", 9f) })
        {
            TextBox output = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10f) };
            FlowLayoutPanel footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft };
            Button close = new Button { Text = "Close", Width = 100, Height = 30, DialogResult = DialogResult.OK };
            Button copy = new Button { Text = "Copy all", Width = 100, Height = 30, Enabled = false };
            copy.Click += delegate { try { if (output.TextLength > 0) Clipboard.SetText(output.Text); } catch (Exception ex) { MessageBox.Show(ex.Message, "SAKI | Clipboard"); } };
            footer.Controls.Add(close); footer.Controls.Add(copy);
            form.Controls.Add(output); form.Controls.Add(footer); form.AcceptButton = close;
            output.Text = "Reading metadata...";
            form.Shown += delegate {
                Thread worker = new Thread(delegate() {
                    string result;
                    try { result = Read(path); } catch (Exception ex) { result = "Metadata could not be read: " + ex.Message; }
                    try { form.BeginInvoke((MethodInvoker)delegate { if (!form.IsDisposed) { output.Text = result; output.SelectionStart = 0; copy.Enabled = true; } }); }
                    catch (InvalidOperationException ex) { System.Diagnostics.Trace.TraceInformation("Metadata window closed: " + ex.Message); }
                });
                worker.IsBackground = true; worker.Start();
            };
            form.ShowDialog();
        }
    }

    internal static string Read(string path)
    {
        StringBuilder text = new StringBuilder();
        FileInfo file = new FileInfo(path);
        text.AppendLine(file.FullName);
        text.AppendLine("File size: " + file.Length.ToString("N0") + " bytes");
        text.AppendLine("Modified: " + file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
        try
        {
            foreach (var directory in MetadataExtractor.ImageMetadataReader.ReadMetadata(path))
            {
                text.AppendLine(); text.AppendLine("[" + directory.Name + "]");
                foreach (var tag in directory.Tags)
                {
                    try { text.AppendLine(tag.Name + ": " + (tag.Description ?? "(no description)")); }
                    catch (Exception ex) { text.AppendLine(tag.Name + ": [" + ex.Message + "]"); }
                }
                var xmp = directory as MetadataExtractor.Formats.Xmp.XmpDirectory;
                if (xmp != null)
                {
                    try
                    {
                        foreach (var property in xmp.GetXmpProperties())
                            text.AppendLine(property.Key + ": " + property.Value);
                    }
                    catch (Exception ex) { text.AppendLine("XMP property read error: " + ex.Message); }
                }
                foreach (string error in directory.Errors) text.AppendLine("Warning: " + error);
            }
        }
        catch (Exception ex) { text.AppendLine("Embedded metadata could not be read: " + ex.Message); }
        if (SakiRaw.IsRaw(path))
        {
            AppendSidecar(text, path + ".xmp", "SAKI XMP sidecar");
            AppendSidecar(text, Path.ChangeExtension(path, ".xmp"), "External XMP sidecar (read only)");
        }
        return text.ToString();
    }

    static void AppendSidecar(StringBuilder text, string sidecar, string title)
    {
        if (!File.Exists(sidecar)) return;
        text.AppendLine(); text.AppendLine("[" + title + "]");
        text.AppendLine(sidecar);
        try
        {
            using (StreamReader reader = new StreamReader(sidecar, Encoding.UTF8, true))
            {
                char[] data = new char[65536];
                int count = reader.ReadBlock(data, 0, data.Length);
                text.AppendLine(new string(data, 0, count));
                if (!reader.EndOfStream) text.AppendLine("[Additional sidecar content omitted]");
            }
        }
        catch (Exception ex) { text.AppendLine("Sidecar read error: " + ex.Message); }
    }
}

// Embedded metadata panel; one background read per panel at a time.
sealed class SakiMetadataPanel : UserControl
{
    readonly TextBox output = new TextBox { Dock=DockStyle.Fill, Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Both, WordWrap=false, Font=new Font("Consolas",9f) };
    readonly Button copy = new Button { Text="Copy all", Dock=DockStyle.Right, Width=90, Enabled=false };
    readonly Button edit = new Button { Text="Edit metadata", Dock=DockStyle.Right, Width=110, Enabled=false };
    readonly Label heading = new Label { Text="Image metadata (EXIF / IPTC / XMP)", Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, AutoEllipsis=true };
    readonly System.ComponentModel.BackgroundWorker worker = new System.ComponentModel.BackgroundWorker();
    string requested, running, loaded;
    string metadataReadResult;
    bool disposed;
    internal SakiMetadataPanel(bool editable = false)
    {
        BackColor=Color.White;
        Panel bar=new Panel { Dock=DockStyle.Top, Height=30 };
        bar.Controls.Add(heading); bar.Controls.Add(copy);
        if(editable) { bar.Controls.Add(edit); edit.Click += delegate {
            string path=requested;
            if(path!=null && SakiExifToolEditor.Show(FindForm(),path)) { loaded=null; StartRead(); }
        }; }
        Controls.Add(output); Controls.Add(bar);
        copy.Click += delegate { try { if(output.TextLength>0) Clipboard.SetText(output.Text); } catch(Exception ex) { MessageBox.Show(ex.Message,"SAKI | Clipboard"); } };
        worker.DoWork += delegate(object sender,System.ComponentModel.DoWorkEventArgs e) {
            try { metadataReadResult=SakiMetadata.Read((string)e.Argument); }
            catch(Exception ex) { metadataReadResult="Metadata could not be read: "+ex.Message; }
        };
        worker.RunWorkerCompleted += delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e) {
            if(disposed||IsDisposed)return;
            if(String.Equals(requested,running,StringComparison.OrdinalIgnoreCase)) {
                loaded=running; output.Text=e.Error==null?metadataReadResult:e.Error.Message; output.SelectionStart=0; output.SelectionLength=0; copy.Enabled=true; edit.Enabled=SakiExifToolEditor.Supports(loaded);
            }
            StartRead();
        };
    }
    internal void SetPath(string path)
    {
        if(disposed)return;
        if(String.Equals(requested,path,StringComparison.OrdinalIgnoreCase))return;
        requested=path; loaded=null; copy.Enabled=false; edit.Enabled=false;
        output.Text=path==null?"Select an image.":"Reading metadata...";
        StartRead();
    }
    void StartRead()
    {
        if(disposed||worker.IsBusy||requested==null||String.Equals(loaded,requested,StringComparison.OrdinalIgnoreCase))return;
        running=requested; worker.RunWorkerAsync(running);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){disposed=true;worker.Dispose();}
        base.Dispose(disposing);
    }
}


// Optional metadata writer. Never uses cmd.exe or a shell.
static class SakiExifToolEditor
{
    static string Executable()
    {
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string nested=Path.Combine(Path.Combine(root,"ExifTool"),"exiftool.exe");
        if(File.Exists(nested))return nested;
        return Path.Combine(root,"exiftool.exe");
    }
    internal static void PreserveExport(string source,ref string temporary,string extension,List<string> warnings)
    {
        string exe=Executable();
        if(!File.Exists(exe)){
            const string missing="Metadata preservation skipped: ExifTool is not installed. Images are still exported.";
            if(!warnings.Contains(missing))warnings.Add(missing);return;
        }
        string ext=extension.ToLowerInvariant();
        if(ext!=".jpg"&&ext!=".jpeg"&&ext!=".jfif"&&ext!=".tif"&&ext!=".tiff"&&ext!=".png"&&ext!=".webp"){
            warnings.Add(Path.GetFileName(source)+": metadata preservation unavailable for "+extension);return;
        }
        string stage=Path.Combine(Path.GetDirectoryName(temporary),".saki-metadata-"+Guid.NewGuid().ToString("N")+ext);
        try {
            File.Copy(temporary,stage,false);
            var args=new List<string>{"-overwrite_original","-tagsFromFile",Path.GetFullPath(source).Replace("%","%%")};
            // Only descriptive, capture and location data. Never copy orientation,
            // dimensions, embedded previews, maker notes or the source color profile.
            args.AddRange(new string[]{"-EXIF:Artist","-EXIF:Copyright","-EXIF:ImageDescription","-EXIF:DateTimeOriginal","-EXIF:CreateDate","-EXIF:OffsetTimeOriginal","-EXIF:Make","-EXIF:Model","-EXIF:LensModel","-EXIF:ExposureTime","-EXIF:FNumber","-EXIF:ISO","-EXIF:FocalLength","-GPS:All","-XMP-dc:All","-XMP-xmp:Rating","-XMP-xmp:Label","-XMP-photoshop:City","-XMP-photoshop:State","-XMP-photoshop:Country","-XMP-photoshop:Credit","-XMP-photoshop:Headline","-XMP-iptcCore:All"});
            if(ext==".jpg"||ext==".jpeg"||ext==".jfif"||ext==".tif"||ext==".tiff")args.Add("-IPTC:All");
            if(SakiRaw.IsRaw(source)){
                string external=Path.ChangeExtension(source,".xmp"), own=source+".xmp";
                if(File.Exists(external))AddSidecarCopy(args,external);
                if(File.Exists(own))AddSidecarCopy(args,own);
            }
            args.Add("--");args.Add(stage);
            string report=Run(exe,args,stage);
            if(report.IndexOf("Warning:",StringComparison.OrdinalIgnoreCase)>=0)warnings.Add(Path.GetFileName(source)+" | metadata: "+report);
            if(new FileInfo(stage).Length==0)throw new InvalidDataException("ExifTool output is empty.");
            if(SakiRaw.IsRaw(source)&&(ext==".tif"||ext==".png"))SakiRawOutput.VerifyMetadataCopy(temporary,stage,ext);
            string old=temporary;temporary=stage;stage=null; // only promote the verified copy
            try {File.Delete(old);}catch(Exception ex){warnings.Add("Previous export temporary cleanup: "+ex.Message);}
        }catch(Exception ex){warnings.Add(Path.GetFileName(source)+" | metadata preservation failed; original rendered export retained: "+ex.Message);}
        finally {try{if(stage!=null&&File.Exists(stage))File.Delete(stage);}catch(Exception ex){warnings.Add("Metadata temporary cleanup: "+ex.Message);}}
    }
    static void AddSidecarCopy(List<string> args,string path)
    {
        args.Add("-tagsFromFile");args.Add(Path.GetFullPath(path).Replace("%","%%"));
        args.AddRange(new string[]{"-XMP-dc:All","-XMP-xmp:Rating","-XMP-xmp:Label","-XMP-photoshop:City","-XMP-photoshop:State","-XMP-photoshop:Country","-XMP-photoshop:Credit","-XMP-photoshop:Headline","-XMP-iptcCore:All"});
    }
    internal static bool Supports(string path)
    {
        if(String.IsNullOrEmpty(path))return false;
        string ext=Path.GetExtension(path).ToLowerInvariant();
        return SakiRaw.IsRaw(path)||ext==".jpg"||ext==".jpeg"||ext==".jfif"||ext==".tif"||ext==".tiff"||ext==".png"||ext==".webp";
    }
    internal static bool Show(IWin32Window owner,string path)
    {
        string exe=Executable();
        if(!File.Exists(exe)) { MessageBox.Show(owner,"Install ExifTool/exiftool.exe with its exiftool_files folder to enable editing.","SAKI | Metadata"); return false; }
        bool raw=SakiRaw.IsRaw(path); string ext=Path.GetExtension(path).ToLowerInvariant();
        bool full=!raw&&(ext==".jpg"||ext==".jpeg"||ext==".jfif"||ext==".tif"||ext==".tiff");
        string[] tags=full?new string[]{"EXIF:Artist","EXIF:Copyright","EXIF:ImageDescription","IPTC:ObjectName","IPTC:Caption-Abstract","IPTC:By-line","XMP-dc:Title","XMP-dc:Description","XMP-dc:Creator","XMP-dc:Rights","XMP-xmp:Rating"}:new string[]{"XMP-dc:Title","XMP-dc:Description","XMP-dc:Creator","XMP-dc:Rights","XMP-xmp:Rating"};
        using(Form dialog=new SakiWindow { Text="SAKI | Edit Metadata",Size=new Size(720,570),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false }) {
            bool busy=false, writeAttempted=false;
            string writeReport=null;
            using (var writer = new System.ComponentModel.BackgroundWorker())
            {
            Label note=new Label { Dock=DockStyle.Top,Height=70,Padding=new Padding(8),Text=Path.GetFileName(path)+Environment.NewLine+(raw?"RAW preserved. Changes are stored in "+Path.GetFileName(path)+".xmp.":"Changes modify this file; ExifTool keeps its original backup.")+Environment.NewLine+"Check only the fields to change. Checked empty values remove the field." };
            TableLayoutPanel grid=new TableLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=2,Padding=new Padding(8) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var fields = new List<KeyValuePair<CheckBox, TextBox>>();
            foreach (string tag in tags)
            {
                CheckBox check = new CheckBox { Text=tag, AutoSize=true, Anchor=AnchorStyles.Left };
                TextBox value = new TextBox { Dock=DockStyle.Top, Enabled=false, MaxLength=32768 };
                check.CheckedChanged += delegate { value.Enabled=check.Checked; };
                int row = fields.Count;
                fields.Add(new KeyValuePair<CheckBox, TextBox>(check, value));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
                grid.Controls.Add(check,0,row); grid.Controls.Add(value,1,row);
            }
            FlowLayoutPanel footer=new FlowLayoutPanel { Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft };
            Button save=new Button { Text="Save",Width=100,Height=30 }, cancel=new Button { Text="Close",Width=100,Height=30 };
            footer.Controls.Add(cancel);footer.Controls.Add(save);dialog.Controls.Add(grid);dialog.Controls.Add(note);dialog.Controls.Add(footer);
            cancel.Click+=delegate { dialog.Close(); };dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(busy)e.Cancel=true; };
            save.Click+=delegate {
                List<string> args=new List<string>();
                foreach(var field in fields) {
                    if(!field.Key.Checked)continue;
                    string tag=field.Key.Text;
                    string value=field.Value.Text;
                    if(value.IndexOfAny(new char[]{'\r','\n','\0'})>=0){MessageBox.Show(dialog,"Use single-line values.");return;}
                    if(tag=="XMP-xmp:Rating"&&value.Length>0) {int rating;if(!Int32.TryParse(value,out rating)||rating<0||rating>5){MessageBox.Show(dialog,"Rating must be 0 to 5.");return;}}
                    args.Add("-"+tag+"="+value);
                }
                if(args.Count==0)return;
                if(MessageBox.Show(dialog,"Write the selected fields?", "SAKI | Metadata",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                busy=true;grid.Enabled=false;save.Enabled=false;cancel.Enabled=false;note.Text="Saving metadata...";
                writeAttempted=true;
                writer.RunWorkerAsync(args);
            };
            writer.DoWork += delegate(object sender, System.ComponentModel.DoWorkEventArgs e) {
                writeReport=Write(exe,path,raw,(List<string>)e.Argument);
            };
            writer.RunWorkerCompleted += delegate(object sender, System.ComponentModel.RunWorkerCompletedEventArgs e) {
                busy=false;grid.Enabled=true;save.Enabled=true;cancel.Enabled=true;
                if (e.Error != null)
                {
                    note.Text="Metadata write failed. Review the file and backup before retrying.";
                    MessageBox.Show(dialog,e.Error.ToString(),"SAKI | ExifTool",MessageBoxButtons.OK,MessageBoxIcon.Error);
                }
                else
                {
                    bool hasWarning=writeReport.IndexOf("Warning:",StringComparison.OrdinalIgnoreCase)>=0;
                    MessageBox.Show(dialog,writeReport,"SAKI | ExifTool",MessageBoxButtons.OK,hasWarning?MessageBoxIcon.Warning:MessageBoxIcon.Information);
                    dialog.Close();
                }
            };
            dialog.ShowDialog(owner);
            // Even an unsuccessful command may have changed some fields. Reload the panel.
            return writeAttempted;
            }
        }
    }

    static string Write(string exe,string path,bool raw,List<string> changes)
    {
        string source=Path.GetFullPath(path), target=source, expected=source;
        if(!File.Exists(source))throw new FileNotFoundException("Source image not found.",source);
        List<string> args=new List<string>(changes);
        if(raw) {
            expected=source+".xmp";
            target=expected;
            if(!File.Exists(expected)) {
                // ExifTool expands -o format codes; derive the name from the source
                // instead of interpreting a literal percent sign in a Windows path.
                args.Add("-o");args.Add("%d%f.%e.xmp");target=source;
            }
        }
        args.Add("--");args.Add(target);
        return Run(exe,args,expected);
    }

    static string Run(string exe,List<string> args,string expected)
    {
        foreach(string arg in args)
            if(arg.IndexOfAny(new char[]{'\r','\n','\0'})>=0)
                throw new InvalidDataException("ExifTool arguments cannot contain line breaks or NUL characters.");
        var psi=new System.Diagnostics.ProcessStartInfo {
            FileName=exe,Arguments="-charset filename=utf8 -@ -",WorkingDirectory=Path.GetDirectoryName(exe),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        byte[] payload=new UTF8Encoding(false,true).GetBytes(String.Join("\n",args.ToArray())+"\n");
        string output=null, errors=null;
        Exception inputError=null, outputError=null, errorReadError=null;
        using(var process=new System.Diagnostics.Process { StartInfo=psi }) {
            if(!process.Start())throw new IOException("ExifTool could not start.");
            // All three pipes are serviced concurrently. A stalled stdin write is
            // covered by the same process timeout as a stalled ExifTool command.
            Thread input=new Thread(delegate() {
                try {
                    Stream stream=process.StandardInput.BaseStream;
                    stream.Write(payload,0,payload.Length);stream.Flush();
                    process.StandardInput.Close();
                } catch(Exception ex) { inputError=ex; }
            });
            Thread stdout=new Thread(delegate() {
                try { output=process.StandardOutput.ReadToEnd(); }
                catch(Exception ex) { outputError=ex; }
            });
            Thread stderr=new Thread(delegate() {
                try { errors=process.StandardError.ReadToEnd(); }
                catch(Exception ex) { errorReadError=ex; }
            });
            input.IsBackground=true;stdout.IsBackground=true;stderr.IsBackground=true;
            try {
                stdout.Start();stderr.Start();input.Start();
                if(!process.WaitForExit(120000))
                    throw new IOException("ExifTool timed out; inspect the original and backup before retrying.");
                bool inputDone=input.Join(5000), stdoutDone=stdout.Join(5000), stderrDone=stderr.Join(5000);
                if(!inputDone||!stdoutDone||!stderrDone)
                    throw new IOException("ExifTool communication did not finish. Inspect the file and backup before retrying.");
                string report=(output??"")+(errors??"");
                if(inputError!=null||outputError!=null||errorReadError!=null)
                {
                    var failures=new List<Exception>();
                    if(inputError!=null)failures.Add(inputError);
                    if(outputError!=null)failures.Add(outputError);
                    if(errorReadError!=null)failures.Add(errorReadError);
                    throw new IOException("ExifTool communication failed. "+report,new AggregateException(failures));
                }
                if(process.ExitCode!=0||report.IndexOf("Error:",StringComparison.OrdinalIgnoreCase)>=0)
                    throw new IOException("ExifTool exit code: "+process.ExitCode+Environment.NewLine+report);
                if(!File.Exists(expected))
                    throw new IOException("Expected metadata output was not created: "+expected+Environment.NewLine+report);
                if(String.IsNullOrWhiteSpace(report))
                    throw new IOException("ExifTool returned no confirmation. Check the file before retrying.");
                return report;
            } catch(Exception writeError) {
                try {
                    if(!process.HasExited) {
                        process.Kill();
                        if(!process.WaitForExit(5000))throw new IOException("ExifTool did not exit after termination.");
                    }
                } catch(Exception cleanupError) {
                    throw new IOException("ExifTool failed and its process could not be stopped. " +
                        "Inspect the original and backup before retrying.",
                        new AggregateException(writeError,cleanupError));
                }
                throw;
            }
        }
    }
}

// Immutable snapshots are shared by previews, export and history; dialogs edit private copies.
sealed class SakiRetouchRecipe
{
    internal float Red=1,Green=1,Blue=1,RedScale,BlueScale,Defringe;
    internal readonly List<SakiSpot> Spots=new List<SakiSpot>();
    internal readonly List<SakiMask> Masks=new List<SakiMask>();
    internal SakiRetouchRecipe Copy(){var r=new SakiRetouchRecipe{Red=Red,Green=Green,Blue=Blue,RedScale=RedScale,BlueScale=BlueScale,Defringe=Defringe};r.Spots.AddRange(Spots);r.Masks.AddRange(Masks);return r;}
    internal bool Empty{get{return Red==1&&Green==1&&Blue==1&&RedScale==0&&BlueScale==0&&Defringe==0&&Spots.Count==0&&Masks.Count==0;}}
    internal bool Equivalent(SakiRetouchRecipe other)
    {
        if(Red!=other.Red||Green!=other.Green||Blue!=other.Blue||RedScale!=other.RedScale||BlueScale!=other.BlueScale||Defringe!=other.Defringe||Spots.Count!=other.Spots.Count||Masks.Count!=other.Masks.Count)return false;
        int index=0;
        foreach(SakiSpot a in Spots)
        {
            SakiSpot b=other.Spots[index++];
            if(a.Source!=b.Source||a.Target!=b.Target||a.Radius!=b.Radius||a.Feather!=b.Feather)return false;
        }
        index=0;
        foreach(SakiMask a in Masks)
        {
            SakiMask b=other.Masks[index++];
            if(a.Start!=b.Start||a.End!=b.End||a.Radial!=b.Radial||!a.Tone.Equivalent(b.Tone))return false;
        }
        return true;
    }
}
sealed class SakiSpot
{
    internal readonly PointF Target,Source;
    internal readonly float Radius,Feather;
    internal SakiSpot(PointF target,PointF source,float radius,float feather){Target=target;Source=source;Radius=radius;Feather=feather;}
}
// Immutable tone settings travel together with a mask when its geometry changes.
struct SakiMaskTone
{
    internal readonly float Exposure,Contrast,Saturation,Temperature,Clarity,Feather;
    internal SakiMaskTone(float exposure,float contrast,float saturation,float temperature,float clarity,float feather)
    {
        Exposure=exposure;Contrast=contrast;Saturation=saturation;
        Temperature=temperature;Clarity=clarity;Feather=feather;
    }
    internal bool Equivalent(SakiMaskTone other)
    {
        return Exposure==other.Exposure&&Contrast==other.Contrast&&Saturation==other.Saturation&&
            Temperature==other.Temperature&&Clarity==other.Clarity&&Feather==other.Feather;
    }
}
sealed class SakiMask
{
    internal readonly PointF Start,End;
    internal readonly bool Radial;
    internal readonly SakiMaskTone Tone;
    internal float Exposure{get{return Tone.Exposure;}}
    internal float Contrast{get{return Tone.Contrast;}}
    internal float Saturation{get{return Tone.Saturation;}}
    internal float Temperature{get{return Tone.Temperature;}}
    internal float Clarity{get{return Tone.Clarity;}}
    internal float Feather{get{return Tone.Feather;}}
    internal SakiMask(PointF start,PointF end,bool radial,SakiMaskTone tone)
    {Start=start;End=end;Radial=radial;Tone=tone;}
}
// Shared math on developed RGB. RAW never goes through an 8-bit bitmap for export.
static class SakiRetouchEngine
{
    abstract class Pixels
    {
        internal readonly int W,H;
        protected Pixels(int w,int h){W=w;H=h;}
        internal abstract float Get(int x,int y,int c);
        internal abstract void Put(int x,int y,int c,float v);
        internal virtual bool Visible(int x,int y){return true;}
        internal float Sample(double x,double y,int c)
        {
            x=Math.Max(0,Math.Min(W-1,x));y=Math.Max(0,Math.Min(H-1,y));
            int a=(int)x,b=(int)y,d=Math.Min(W-1,a+1),e=Math.Min(H-1,b+1);
            double u=x-a,v=y-b;
            return (float)((Get(a,b,c)*(1-u)+Get(d,b,c)*u)*(1-v)+(Get(a,e,c)*(1-u)+Get(d,e,c)*u)*v);
        }
    }
    sealed class RawPixels:Pixels
    {
        readonly SakiRawFrame f;
        internal RawPixels(SakiRawFrame frame):base(frame.Width,frame.Height){f=frame;}
        internal override float Get(int x,int y,int c){return f.Pixels[(y*W+x)*3+c];}
        internal override void Put(int x,int y,int c,float v){f.Pixels[(y*W+x)*3+c]=SakiRawFrame.Clip(v);}
    }
    sealed class BitmapPixels:Pixels
    {
        readonly byte[] data;
        internal BitmapPixels(BitmapData b,int w,int h):base(w,h){data=new byte[checked(w*h*4)];for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(b.Scan0,checked(y*b.Stride)),data,y*w*4,w*4);}
        internal override float Get(int x,int y,int c){return data[(y*W+x)*4+2-c]/255f;}
        internal override void Put(int x,int y,int c,float v){data[(y*W+x)*4+2-c]=SakiRawFrame.Byte(v);}
        internal override bool Visible(int x,int y){return data[(y*W+x)*4+3]!=0;}
        internal void Write(BitmapData b){for(int y=0;y<H;y++)Marshal.Copy(data,y*W*4,IntPtr.Add(b.Scan0,checked(y*b.Stride)),W*4);}
    }
    internal static void ApplyRaw(SakiRawFrame frame,SakiRetouchRecipe recipe,bool initial)
    {if(recipe!=null&&(initial?HasInitial(recipe):HasFinal(recipe)))Apply(new RawPixels(frame),recipe,initial);}
    internal static void ApplyBitmap(Bitmap bitmap,SakiRetouchRecipe recipe,bool initial)
    {
        if(recipe==null||recipe.Empty||!(initial?HasInitial(recipe):HasFinal(recipe)))return;
        BitmapData data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{var p=new BitmapPixels(data,bitmap.Width,bitmap.Height);Apply(p,recipe,initial);p.Write(data);}finally{bitmap.UnlockBits(data);}
    }
    static bool HasInitial(SakiRetouchRecipe r){return r.RedScale!=0||r.BlueScale!=0||r.Defringe!=0||r.Red!=1||r.Green!=1||r.Blue!=1||r.Spots.Count!=0;}
    static bool HasFinal(SakiRetouchRecipe r){return r.Masks.Count!=0;}
    static void Apply(Pixels p,SakiRetouchRecipe r,bool initial)
    {
        if(initial){
            if(r.RedScale!=0||r.BlueScale!=0||r.Defringe!=0){
                float[] channel=new float[checked(p.W*p.H)];
                if(r.RedScale!=0)ScaleChannel(p,0,r.RedScale,channel);
                if(r.BlueScale!=0)ScaleChannel(p,2,r.BlueScale,channel);
                if(r.Defringe!=0)ReduceFringe(p,r.Defringe,channel);
            }
            if(r.Red!=1||r.Green!=1||r.Blue!=1)Balance(p,r);
            foreach(SakiSpot s in r.Spots)CloneSpot(p,s);
        }else foreach(SakiMask mask in r.Masks)ApplyMask(p,mask);
    }
    static void ScaleChannel(Pixels p,int c,float scale,float[] channel)
    {
        // Reuse one plane for both channels and defringe; green is the anchor.
        for(int y=0;y<p.H;y++)for(int x=0;x<p.W;x++)channel[y*p.W+x]=p.Get(x,y,c);
        double cx=(p.W-1)*.5,cy=(p.H-1)*.5,inv=1/(1.0+scale);
        System.Threading.Tasks.Parallel.For(0,p.H,SakiRawEngine.Options(),delegate(int y){
            double sy=Math.Max(0,Math.Min(p.H-1,cy+(y-cy)*inv));int b=(int)sy,e=Math.Min(p.H-1,b+1);double v=sy-b;
            for(int x=0;x<p.W;x++){
                double sx=Math.Max(0,Math.Min(p.W-1,cx+(x-cx)*inv));int a=(int)sx,d=Math.Min(p.W-1,a+1);double u=sx-a;
                p.Put(x,y,c,(float)((channel[b*p.W+a]*(1-u)+channel[b*p.W+d]*u)*(1-v)+(channel[e*p.W+a]*(1-u)+channel[e*p.W+d]*u)*v));
            }
        });
    }
    static void ReduceFringe(Pixels p,float amount,float[] reference)
    {
        // Heuristic defringe, not a lens profile: only purple / green chroma near strong edges.
        for(int y=0;y<p.H;y++)for(int x=0;x<p.W;x++)reference[y*p.W+x]=SakiRawFrame.Luma(p.Get(x,y,0),p.Get(x,y,1),p.Get(x,y,2));
        int radius=Math.Max(1,(int)Math.Round(Math.Min(p.W,p.H)*.001));
        System.Threading.Tasks.Parallel.For(0,p.H,SakiRawEngine.Options(),delegate(int y){
            int above=Math.Max(0,y-radius)*p.W,below=Math.Min(p.H-1,y+radius)*p.W;
            for(int x=0;x<p.W;x++){
                float r=p.Get(x,y,0),g=p.Get(x,y,1),b=p.Get(x,y,2);
                double purple=Math.Min(r,b)-g,green=g-Math.Max(r,b),chroma=Math.Max(purple,green);
                if(chroma<=.035)continue;
                double edge=Math.Max(Math.Abs(reference[y*p.W+Math.Min(p.W-1,x+radius)]-reference[y*p.W+Math.Max(0,x-radius)]),Math.Abs(reference[above+x]-reference[below+x]));
                float a=amount*Smooth((edge-.035)/.22)*Smooth((chroma-.035)/.20);
                if(a<=0)continue;
                float l=reference[y*p.W+x];p.Put(x,y,0,r+(l-r)*a);p.Put(x,y,1,g+(l-g)*a);p.Put(x,y,2,b+(l-b)*a);
            }
        });
    }
    static double Linear(double v){return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
    static float Encoded(double v){return SakiRawFrame.Clip(v<=.0031308?12.92*v:1.055*Math.Pow(v,1/2.4)-.055);}
    static float[] GainTable(float gain)
    {
        var t=new float[4097];for(int i=0;i<t.Length;i++)t[i]=Encoded(Linear(i/4096.0)*gain);return t;
    }
    static float Lookup(float[] table,float v){float f=SakiRawFrame.Clip(v)*4096;int i=Math.Min(4095,(int)f);return table[i]+(table[i+1]-table[i])*(f-i);}
    static void Balance(Pixels p,SakiRetouchRecipe r)
    {
        float[][] t={GainTable(r.Red),GainTable(r.Green),GainTable(r.Blue)};
        System.Threading.Tasks.Parallel.For(0,p.H,SakiRawEngine.Options(),delegate(int y){for(int x=0;x<p.W;x++)for(int c=0;c<3;c++)p.Put(x,y,c,Lookup(t[c],p.Get(x,y,c)));});
    }
    internal static bool Neutral(Bitmap bitmap,SakiRawFrame raw,PointF point,SakiRetouchRecipe r)
    {
        if(raw!=null)return NeutralPixels(new RawPixels(raw),point,r);
        using(Bitmap copy=new Bitmap(bitmap.Width,bitmap.Height,PixelFormat.Format32bppArgb)){
            using(Graphics g=Graphics.FromImage(copy)){g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.DrawImageUnscaled(bitmap,0,0);}
            BitmapData data=copy.LockBits(new Rectangle(0,0,copy.Width,copy.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{return NeutralPixels(new BitmapPixels(data,copy.Width,copy.Height),point,r);}finally{copy.UnlockBits(data);}
        }
    }
    static bool NeutralPixels(Pixels p,PointF point,SakiRetouchRecipe r)
    {
        int px=(int)Math.Round(point.X*(p.W-1)),py=(int)Math.Round(point.Y*(p.H-1));double[] sum=new double[3];int count=0;
        int radius=Math.Max(2,(int)(Math.Min(p.W,p.H)*.004));
        for(int y=Math.Max(0,py-radius);y<=Math.Min(p.H-1,py+radius);y++)for(int x=Math.Max(0,px-radius);x<=Math.Min(p.W-1,px+radius);x++){
            if(!p.Visible(x,y))continue;
            float red=p.Get(x,y,0),green=p.Get(x,y,1),blue=p.Get(x,y,2);
            if(Math.Min(red,Math.Min(green,blue))<.035||Math.Max(red,Math.Max(green,blue))>.97)continue;
            sum[0]+=Linear(red);sum[1]+=Linear(green);sum[2]+=Linear(blue);count++;
        }
        if(count==0)return false;
        double target=(sum[0]+sum[1]+sum[2])/3;
        r.Red=(float)Math.Max(.25,Math.Min(4,target/sum[0]));r.Green=(float)Math.Max(.25,Math.Min(4,target/sum[1]));r.Blue=(float)Math.Max(.25,Math.Min(4,target/sum[2]));return true;
    }
    static float Smooth(double x){x=Math.Max(0,Math.Min(1,x));return (float)(x*x*(3-2*x));}
    static void CloneSpot(Pixels p,SakiSpot spot)
    {
        double tx=spot.Target.X*(p.W-1),ty=spot.Target.Y*(p.H-1),sx=spot.Source.X*(p.W-1),sy=spot.Source.Y*(p.H-1);
        double radius=Math.Max(1,spot.Radius*Math.Min(p.W,p.H));
        int l=Math.Max(0,(int)Math.Floor(tx-radius)),t=Math.Max(0,(int)Math.Floor(ty-radius)),r=Math.Min(p.W-1,(int)Math.Ceiling(tx+radius)),b=Math.Min(p.H-1,(int)Math.Ceiling(ty+radius));
        int width=r-l+1,height=b-t+1;
        // Snapshot only the patch so overlapping source/target cannot smear.
        float[] patch=new float[checked(width*height*3)];
        for(int y=t;y<=b;y++)for(int x=l;x<=r;x++)for(int c=0;c<3;c++)patch[((y-t)*width+x-l)*3+c]=p.Sample(sx+x-tx,sy+y-ty,c);
        double feather=Math.Max(.01,spot.Feather);
        for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){
            double dx=x-tx,dy=y-ty,d=Math.Sqrt(dx*dx+dy*dy)/radius;
            if(d>=1)continue;
            float a=Smooth((1-d)/feather);
            for(int c=0;c<3;c++){float old=p.Get(x,y,c);p.Put(x,y,c,old+(patch[((y-t)*width+x-l)*3+c]-old)*a);}
        }
    }
    static void ApplyMask(Pixels p,SakiMask m)
    {
        double ax=m.Start.X*(p.W-1),ay=m.Start.Y*(p.H-1),dx=(m.End.X-m.Start.X)*(p.W-1),dy=(m.End.Y-m.Start.Y)*(p.H-1),length2=dx*dx+dy*dy;
        if(length2<1e-6||(m.Exposure==0&&m.Contrast==0&&m.Saturation==0&&m.Temperature==0&&m.Clarity==0))return;
        double contrast=Math.Pow(2,m.Contrast),sat=1+m.Saturation;
        float[] exp=GainTable((float)Math.Pow(2,m.Exposure));
        LocalLuma blur=m.Clarity==0?null:new LocalLuma(p);
        int left=0,right=p.W,top=0,bottom=p.H;
        if(m.Radial){double radius=Math.Sqrt(length2);left=Math.Max(0,(int)Math.Floor(ax-radius));right=Math.Min(p.W,(int)Math.Ceiling(ax+radius)+1);top=Math.Max(0,(int)Math.Floor(ay-radius));bottom=Math.Min(p.H,(int)Math.Ceiling(ay+radius)+1);}
        System.Threading.Tasks.Parallel.For(top,bottom,SakiRawEngine.Options(),delegate(int y){
            for(int x=left;x<right;x++){
                double u=x-ax,v=y-ay;
                float a=m.Radial?Smooth((1-Math.Sqrt((u*u+v*v)/length2))/Math.Max(.01,m.Feather)):1-Smooth((u*dx+v*dy)/length2);
                if(a<=0)continue;
                float r=p.Get(x,y,0),g=p.Get(x,y,1),b=p.Get(x,y,2);
                double rr=(Lookup(exp,r)-.5)*contrast+.5,gg=(Lookup(exp,g)-.5)*contrast+.5,bb=(Lookup(exp,b)-.5)*contrast+.5;
                double l=.2126*rr+.7152*gg+.0722*bb;
                double clarity=blur==null?0:Math.Max(-.25,Math.Min(.25,(SakiRawFrame.Luma(r,g,b)-blur.At(x,y))*m.Clarity*.9));
                rr=l+(rr-l)*sat+m.Temperature*.12+clarity;gg=l+(gg-l)*sat+clarity;bb=l+(bb-l)*sat-m.Temperature*.12+clarity;
                p.Put(x,y,0,r+(SakiRawFrame.Clip(rr)-r)*a);p.Put(x,y,1,g+(SakiRawFrame.Clip(gg)-g)*a);p.Put(x,y,2,b+(SakiRawFrame.Clip(bb)-b)*a);
            }
        });
    }
    // Fixed-size averaged luminance grid provides the local-contrast reference without a full image copy.
    sealed class LocalLuma
    {
        readonly int w,h,sourceW,sourceH;readonly float[] grid;
        internal LocalLuma(Pixels p)
        {
            sourceW=p.W;sourceH=p.H;double scale=Math.Min(1,384.0/Math.Max(p.W,p.H));
            w=Math.Max(1,(int)Math.Round(p.W*scale));h=Math.Max(1,(int)Math.Round(p.H*scale));grid=new float[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int l=x*p.W/w,r=(x+1)*p.W/w,t=y*p.H/h,b=(y+1)*p.H/h;double sum=0;
                for(int yy=t;yy<b;yy++)for(int xx=l;xx<r;xx++)sum+=SakiRawFrame.Luma(p.Get(xx,yy,0),p.Get(xx,yy,1),p.Get(xx,yy,2));
                grid[y*w+x]=(float)(sum/((r-l)*(b-t)));
            }
            int radius=Math.Max(1,(int)Math.Round(Math.Min(w,h)*.045));float[] temp=new float[grid.Length];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){int a=Math.Max(0,x-radius),b=Math.Min(w-1,x+radius);float sum=0;for(int k=a;k<=b;k++)sum+=grid[y*w+k];temp[y*w+x]=sum/(b-a+1);}
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){int a=Math.Max(0,y-radius),b=Math.Min(h-1,y+radius);float sum=0;for(int k=a;k<=b;k++)sum+=temp[k*w+x];grid[y*w+x]=sum/(b-a+1);}
        }
        internal float At(int x,int y)
        {
            double gx=Math.Max(0,Math.Min(w-1,(x+.5)*w/sourceW-.5)),gy=Math.Max(0,Math.Min(h-1,(y+.5)*h/sourceH-.5));
            int a=(int)gx,b=(int)gy,c=Math.Min(w-1,a+1),d=Math.Min(h-1,b+1);double u=gx-a,v=gy-b;
            return (float)((grid[b*w+a]*(1-u)+grid[b*w+c]*u)*(1-v)+(grid[d*w+a]*(1-u)+grid[d*w+c]*u)*v);
        }
    }
}

// Histogram of the displayed edited preview; no new RAW decode and no full-sized copy.
sealed class SakiRgbHistogram:Control
{
    readonly int[,] bins=new int[3,256];int peak;
    internal SakiRgbHistogram(){DoubleBuffered=true;BackColor=Color.FromArgb(32,32,32);ResizeRedraw=true;}
    internal void SetImage(Bitmap image)
    {
        Array.Clear(bins,0,bins.Length);peak=0;
        if(image!=null){
            BitmapData d=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{byte[] row=new byte[image.Width*4];for(int y=0;y<image.Height;y++){Marshal.Copy(IntPtr.Add(d.Scan0,checked(y*d.Stride)),row,0,row.Length);for(int x=0;x<row.Length;x+=4){if(row[x+3]==0)continue;for(int c=0;c<3;c++){int n=++bins[c,row[x+2-c]];if(n>peak)peak=n;}}}}finally{image.UnlockBits(d);}
        }Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);Graphics g=e.Graphics;int w=ClientSize.Width,h=ClientSize.Height;if(w<10||h<25)return;
        g.DrawString("RGB histogram (preview)",Font,Brushes.White,6,3);
        Rectangle r=new Rectangle(7,22,w-14,h-28);if(r.Width<1||r.Height<1)return;
        using(Pen pen=new Pen(Color.FromArgb(65,65,65)))for(int i=0;i<=4;i++){float x=r.Left+r.Width*i/4f;g.DrawLine(pen,x,r.Top,x,r.Bottom);}
        if(peak==0)return;
        Color[] colors={Color.FromArgb(170,255,65,65),Color.FromArgb(165,70,220,100),Color.FromArgb(170,75,130,255)};
        for(int c=0;c<3;c++){PointF[] line=new PointF[258];line[0]=new PointF(r.Left,r.Bottom);line[257]=new PointF(r.Right,r.Bottom);for(int j=0;j<256;j++)line[j+1]=new PointF(r.Left+r.Width*j/255f,r.Bottom-r.Height*(float)Math.Sqrt(bins[c,j]/(double)peak));using(Brush brush=new SolidBrush(colors[c]))g.FillPolygon(brush,line);}
    }
}
// Tool canvas uses uncropped coordinates; the same recipe is evaluated before geometry on export.
sealed class SakiRetouchCanvas:Control
{
    Bitmap image;
    internal SakiRetouchRecipe Recipe;
    internal PointF? Pending;
    internal bool Overlay=true;
    internal event Action<PointF> Picked;
    internal event Action<int> HandleSelected;
    internal event Action HandleChanged;
    internal SakiRetouchMode Mode;
    int handleIndex=-1,handleEnd;
    bool gesture, moved;
    Point mouseStart;
    PointF pointStart,originalHandle,gestureEnd;
    RectangleF gestureBounds;
    SakiSpot startSpot;
    SakiMask startMask;
    internal SakiRetouchCanvas(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(35,35,35);Cursor=Cursors.Cross;Dock=DockStyle.Fill;}
    internal void SetImage(Bitmap value){Bitmap old=image;image=value;if(old!=null)old.Dispose();Invalidate();}
    RectangleF BoundsOfImage(){if(image==null||Width<=24||Height<=24)return RectangleF.Empty;float s=Math.Min((Width-24)/(float)image.Width,(Height-24)/(float)image.Height);return new RectangleF((Width-image.Width*s)/2,(Height-image.Height*s)/2,image.Width*s,image.Height*s);}
    static PointF Project(PointF p,RectangleF r){return new PointF(r.X+p.X*r.Width,r.Y+p.Y*r.Height);}
    static float Limit(float v){return Math.Max(0,Math.Min(1,v));}
    static PointF Normalize(Point p,RectangleF r){return new PointF(Limit((p.X-r.X)/r.Width),Limit((p.Y-r.Y)/r.Height));}
    struct HandleHit
    {
        internal float DistanceSquared;
        internal int Index,Side;
    }
    void CheckHandle(Point p,RectangleF r,PointF point,int index,int end,ref HandleHit best)
    {
        PointF h=Project(point,r);float dx=p.X-h.X,dy=p.Y-h.Y,d=dx*dx+dy*dy;
        if(d<best.DistanceSquared){best.DistanceSquared=d;best.Index=index;best.Side=end;}
    }
    int Hit(Point p,RectangleF r,out int side)
    {
        side=0;
        if(!Overlay||Recipe==null||r.IsEmpty||Pending.HasValue||(ModifierKeys&Keys.Shift)!=0)return -1;
        var best=new HandleHit{DistanceSquared=144,Index=-1,Side=0};
        if(Mode==SakiRetouchMode.Spot){int i=0;foreach(SakiSpot spot in Recipe.Spots){CheckHandle(p,r,spot.Target,i,0,ref best);CheckHandle(p,r,spot.Source,i,1,ref best);i++;}}
        else if(Mode==SakiRetouchMode.Local){int i=0;foreach(SakiMask mask in Recipe.Masks){CheckHandle(p,r,mask.Start,i,0,ref best);CheckHandle(p,r,mask.End,i,1,ref best);i++;}}
        side=best.Side;
        return best.Index;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);RectangleF r=BoundsOfImage();
        if(e.Button!=MouseButtons.Left||r.IsEmpty||Picked==null)return;
        if(Mode==SakiRetouchMode.WhiteBalance){if(r.Contains(e.Location))Picked(Normalize(e.Location,r));return;}
        if(Mode==SakiRetouchMode.Aberration)return;
        handleIndex=Hit(e.Location,r,out handleEnd);
        if(handleIndex<0&&!r.Contains(e.Location))return;
        mouseStart=e.Location;gestureBounds=r;pointStart=Normalize(e.Location,r);gestureEnd=pointStart;gesture=true;moved=false;
        if(handleIndex>=0){
            if(Mode==SakiRetouchMode.Spot){startSpot=Recipe.Spots[handleIndex];originalHandle=handleEnd==0?startSpot.Target:startSpot.Source;}
            else{startMask=Recipe.Masks[handleIndex];originalHandle=handleEnd==0?startMask.Start:startMask.End;}
            if(HandleSelected!=null)HandleSelected(handleIndex);
        }
        Capture=true;
    }
    void MoveHandle(Point p)
    {
        if(handleIndex<0)return;
        PointF next=new PointF(Limit(originalHandle.X+(p.X-mouseStart.X)/gestureBounds.Width),Limit(originalHandle.Y+(p.Y-mouseStart.Y)/gestureBounds.Height));
        if(Mode==SakiRetouchMode.Spot&&handleIndex<Recipe.Spots.Count){
            PointF a=handleEnd==0?next:startSpot.Target,b=handleEnd==1?next:startSpot.Source;
            if(Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)<.002f)return;
            Recipe.Spots[handleIndex]=new SakiSpot(a,b,startSpot.Radius,startSpot.Feather);
        }else if(Mode==SakiRetouchMode.Local&&handleIndex<Recipe.Masks.Count){
            PointF a=handleEnd==0?next:startMask.Start,b=handleEnd==1?next:startMask.End;
            if(Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)<.002f)return;
            Recipe.Masks[handleIndex]=new SakiMask(a,b,startMask.Radial,startMask.Tone);
        }
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(gesture&&Capture){
            if(Math.Abs(e.X-mouseStart.X)+Math.Abs(e.Y-mouseStart.Y)>=4)moved=true;
            if(moved&&handleIndex>=0)MoveHandle(e.Location);
            else if(moved){gestureEnd=Normalize(e.Location,gestureBounds);Invalidate();}
            return;
        }
        int side;Cursor=Hit(e.Location,BoundsOfImage(),out side)>=0?Cursors.SizeAll:Cursors.Cross;
    }
    void FinishGesture()
    {
        bool notify=gesture&&moved&&handleIndex>=0;
        gesture=false;handleIndex=-1;startSpot=null;startMask=null;if(Capture)Capture=false;
        Invalidate();if(notify&&HandleChanged!=null)HandleChanged();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Left&&gesture){
            if(handleIndex>=0){if(moved)MoveHandle(e.Location);FinishGesture();}
            else{
                PointF end=Normalize(e.Location,gestureBounds);bool pair=moved&&!Pending.HasValue;PointF start=pointStart;
                FinishGesture();if(pair)Picked(start);Picked(end);
            }
        }
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture&&gesture)FinishGesture();base.OnMouseCaptureChanged(e);}
    protected override void OnResize(EventArgs e){if(gesture)FinishGesture();base.OnResize(e);}
    static void Grip(Graphics g,PointF p,Color color)
    {
        g.FillRectangle(Brushes.Black,p.X-5,p.Y-5,10,10);
        using(Brush brush=new SolidBrush(color))g.FillRectangle(brush,p.X-3,p.Y-3,6,6);
    }
    static void Circle(Graphics g,Pen p,PointF center,float radius){g.DrawEllipse(p,center.X-radius,center.Y-radius,radius*2,radius*2);}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);if(image==null)return;RectangleF r=BoundsOfImage();if(r.IsEmpty)return;Graphics g=e.Graphics;g.DrawImage(image,r);
        if(!Overlay||Recipe==null)return;
        var state=g.Save();try{
            g.SetClip(r);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(Pen pen=new Pen(Color.White,1.5f))using(Pen source=new Pen(Color.FromArgb(255,60,155,255),1.5f)){
                if(Mode==SakiRetouchMode.Spot)foreach(SakiSpot spot in Recipe.Spots){PointF a=Project(spot.Target,r),b=Project(spot.Source,r);float radius=spot.Radius*Math.Min(r.Width,r.Height);Circle(g,pen,a,radius);Circle(g,source,b,radius);g.DrawLine(source,a,b);}
                if(Mode==SakiRetouchMode.Local)foreach(SakiMask mask in Recipe.Masks){PointF a=Project(mask.Start,r),b=Project(mask.End,r);float dx=b.X-a.X,dy=b.Y-a.Y;float len=(float)Math.Sqrt(dx*dx+dy*dy);if(len<1)continue;g.DrawLine(source,a,b);if(mask.Radial)Circle(g,pen,a,len);else{float nx=-dy/len,ny=dx/len,span=Math.Max(r.Width,r.Height)*2;g.DrawLine(pen,a.X-nx*span,a.Y-ny*span,a.X+nx*span,a.Y+ny*span);g.DrawLine(pen,b.X-nx*span,b.Y-ny*span,b.X+nx*span,b.Y+ny*span);}Circle(g,source,a,4);Circle(g,source,b,4);}
                if(Pending.HasValue)Circle(g,pen,Project(Pending.Value,r),6);
                if(gesture&&moved&&handleIndex<0){
                    PointF a=Project(Pending.HasValue?Pending.Value:pointStart,r),b=Project(gestureEnd,r);
                    g.DrawLine(source,a,b);Circle(g,pen,a,6);Circle(g,source,b,6);
                }
            }
        }finally{g.Restore(state);}
        if(Mode==SakiRetouchMode.Spot)foreach(SakiSpot spot in Recipe.Spots){Grip(g,Project(spot.Target,r),Color.White);Grip(g,Project(spot.Source,r),Color.DeepSkyBlue);}
        if(Mode==SakiRetouchMode.Local)foreach(SakiMask mask in Recipe.Masks){Grip(g,Project(mask.Start,r),Color.White);Grip(g,Project(mask.End,r),Color.DeepSkyBlue);}
    }
    protected override void Dispose(bool disposing){if(disposing&&image!=null){image.Dispose();image=null;}base.Dispose(disposing);}
}

enum SakiRetouchMode { WhiteBalance, Aberration, Spot, Local }
sealed class SakiRetouchDialog:SakiWindow
{
    readonly Bitmap original;
    readonly SakiRawFrame raw;
    readonly SakiRetouchMode mode;
    readonly SakiPhotoSettings globalSettings;
    readonly string path;
    readonly System.ComponentModel.BackgroundWorker renderWorker=new System.ComponentModel.BackgroundWorker();
    bool finished;
    int requested;
    sealed class ToolPreviewJob
    {
        internal int Revision;internal Bitmap Input,Output;internal SakiPhotoSettings Settings;internal Exception Error;
    }
    readonly SakiRetouchCanvas canvas=new SakiRetouchCanvas();
    readonly Label status=new Label{AutoSize=false,Height=55,Dock=DockStyle.Top};
    readonly FlowLayoutPanel options=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8)};
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer{Interval=140};
    readonly ListBox items=new ListBox{Width=210,Height=120};
    NumericUpDown radius,feather,red,blue,defringe,exposure,contrast,saturation,temperature,clarity;
    ComboBox shape;
    bool loading;
    PointF? pending;
    internal SakiRetouchRecipe Recipe{get;private set;}
    internal SakiRetouchDialog(Bitmap source,SakiRawFrame frame,SakiRetouchRecipe previous,SakiRetouchMode tool,SakiPhotoSettings settings,string file)
    {
        original=source;raw=frame;mode=tool;globalSettings=settings;path=file;Recipe=previous==null?new SakiRetouchRecipe():previous.Copy();
        Text="SAKI | "+(mode==SakiRetouchMode.WhiteBalance?"White balance":mode==SakiRetouchMode.Aberration?"Chromatic aberration":mode==SakiRetouchMode.Spot?"Spot removal":"Local adjustments");
        StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9f);ClientSize=new Size(960,640);MinimumSize=new Size(680,430);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,242));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
        layout.Controls.Add(canvas,0,0);layout.Controls.Add(options,1,0);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        var ok=new Button{Text="OK",Width=95,Height=30,DialogResult=DialogResult.OK};var cancel=new Button{Text="Cancel",Width=95,Height=30,DialogResult=DialogResult.Cancel};
        footer.Controls.Add(ok);footer.Controls.Add(cancel);layout.Controls.Add(footer,0,1);layout.SetColumnSpan(footer,2);Controls.Add(layout);AcceptButton=ok;CancelButton=cancel;
        options.Controls.Add(status);status.Width=210;
        if(mode==SakiRetouchMode.WhiteBalance)status.Text="Click a neutral gray or white area. Avoid clipped highlights and dark shadows.";
        else if(mode==SakiRetouchMode.Aberration)BuildAberration();
        else if(mode==SakiRetouchMode.Spot)BuildSpot();
        else BuildLocal();
        var overlay=new CheckBox{Text="Show guides",Checked=true,AutoSize=true};overlay.CheckedChanged+=delegate{canvas.Overlay=overlay.Checked;canvas.Invalidate();};options.Controls.Add(overlay);
        var reset=new Button{Text="Reset this tool",Width=210,Height=28};reset.Click+=delegate{ResetTool();};options.Controls.Add(reset);
        canvas.Mode=mode;canvas.Picked+=Pick;canvas.HandleSelected+=delegate(int index){items.SelectedIndex=index;};canvas.HandleChanged+=Queue;refresh.Tick+=delegate{refresh.Stop();RefreshImage();};
        renderWorker.DoWork+=RenderJob;renderWorker.RunWorkerCompleted+=PreviewCompleted;
        options.Controls.Add(new Label{Text="Preview before crop / straighten. Edits affect the selected photo only.",Width=210,Height=45});
        canvas.Recipe=Recipe;canvas.SetImage(new Bitmap(original));
        UpdateItems();Shown+=delegate{Queue();};
    }
    NumericUpDown Number(string name,decimal min,decimal max,decimal value,decimal increment,int decimals)
    {
        var row=new TableLayoutPanel{Width=210,Height=28,ColumnCount=2,RowCount=1,Margin=new Padding(0,1,0,1)};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,75));
        row.Controls.Add(new Label{Text=name,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        var n=new NumericUpDown{Minimum=min,Maximum=max,DecimalPlaces=decimals,Increment=increment,Value=value,Dock=DockStyle.Fill};row.Controls.Add(n,1,0);options.Controls.Add(row);return n;
    }
    void BuildAberration()
    {
        status.Text="Align red and blue with green. Adjust scale to reduce lateral color fringes.";
        red=Number("Red scale (%)",-3,3,(decimal)Recipe.RedScale*100,.05m,2);blue=Number("Blue scale (%)",-3,3,(decimal)Recipe.BlueScale*100,.05m,2);
        defringe=Number("Defringe (%)",0,100,Math.Round((decimal)Recipe.Defringe*100),5,0);
        red.ValueChanged+=delegate{if(!loading){Recipe.RedScale=(float)red.Value/100;Queue();}};
        blue.ValueChanged+=delegate{if(!loading){Recipe.BlueScale=(float)blue.Value/100;Queue();}};
        defringe.ValueChanged+=delegate{if(!loading){Recipe.Defringe=(float)defringe.Value/100;Queue();}};
    }
    void BuildSpot()
    {
        status.Text="Drag from blemish to clean source, or click both. Drag existing handles to move them.";
        radius=Number("Radius (% short side)",.2m,15,2,.2m,1);feather=Number("Feather (%)",5,100,65,5,0);BuildList();
        radius.ValueChanged+=delegate{ChangeSpot();};feather.ValueChanged+=delegate{ChangeSpot();};
    }
    void BuildLocal()
    {
        status.Text="Drag from center / start to end, or click both. Drag existing handles to move them.";
        shape=new ComboBox{Width=210,DropDownStyle=ComboBoxStyle.DropDownList};shape.Items.AddRange(new object[]{"Radial mask","Linear gradient"});shape.SelectedIndex=0;options.Controls.Add(shape);
        exposure=Number("Exposure (EV)",-4,4,.5m,.1m,1);contrast=Number("Contrast",-100,100,0,5,0);saturation=Number("Saturation",-100,100,0,5,0);temperature=Number("Temperature",-100,100,0,5,0);clarity=Number("Clarity",-100,100,0,5,0);feather=Number("Radial feather (%)",5,100,70,5,0);
        BuildList();
        foreach(NumericUpDown n in new[]{exposure,contrast,saturation,temperature,clarity,feather})n.ValueChanged+=delegate{ChangeMask();};
    }
    void BuildList()
    {
        options.Controls.Add(items);var remove=new Button{Text="Remove selected",Width=210,Height=28};options.Controls.Add(remove);
        remove.Click+=delegate{int i=items.SelectedIndex;if(i<0)return;if(mode==SakiRetouchMode.Spot)Recipe.Spots.RemoveAt(i);else Recipe.Masks.RemoveAt(i);UpdateItems();Queue();};
        items.SelectedIndexChanged+=delegate{if(mode==SakiRetouchMode.Spot)LoadSpot();else LoadMask();};
    }
    void UpdateItems()
    {
        if(mode!=SakiRetouchMode.Spot&&mode!=SakiRetouchMode.Local)return;
        loading=true;try{items.Items.Clear();int count=mode==SakiRetouchMode.Spot?Recipe.Spots.Count:Recipe.Masks.Count;for(int i=0;i<count;i++)items.Items.Add(mode==SakiRetouchMode.Spot?"Spot "+(i+1):(Recipe.Masks[i].Radial?"Radial ":"Linear ")+(i+1));}finally{loading=false;}
    }
    void LoadSpot()
    {
        if(loading||items.SelectedIndex<0)return;
        SakiSpot spot=Recipe.Spots[items.SelectedIndex];loading=true;
        try{radius.Value=Math.Max(radius.Minimum,Math.Min(radius.Maximum,Math.Round((decimal)spot.Radius*100,1)));feather.Value=Math.Max(feather.Minimum,Math.Min(feather.Maximum,Math.Round((decimal)spot.Feather*100)));}finally{loading=false;}
    }
    void ChangeSpot()
    {
        if(loading||items.SelectedIndex<0)return;
        int i=items.SelectedIndex;SakiSpot old=Recipe.Spots[i];Recipe.Spots[i]=new SakiSpot(old.Target,old.Source,(float)radius.Value/100,(float)feather.Value/100);Queue();
    }
    void LoadMask()
    {
        if(loading||mode!=SakiRetouchMode.Local||items.SelectedIndex<0)return;
        SakiMask m=Recipe.Masks[items.SelectedIndex];loading=true;
        try{exposure.Value=Math.Max(exposure.Minimum,Math.Min(exposure.Maximum,Math.Round((decimal)m.Exposure,1)));contrast.Value=Math.Round((decimal)m.Contrast*100);saturation.Value=Math.Round((decimal)m.Saturation*100);temperature.Value=Math.Round((decimal)m.Temperature*100);clarity.Value=Math.Round((decimal)m.Clarity*100);feather.Value=Math.Round((decimal)m.Feather*100);shape.SelectedIndex=m.Radial?0:1;}finally{loading=false;}
    }
    SakiMask MakeMask(PointF a,PointF b,bool radial)
    {
        var tone=new SakiMaskTone((float)exposure.Value,(float)contrast.Value/100,
            (float)saturation.Value/100,(float)temperature.Value/100,(float)clarity.Value/100,(float)feather.Value/100);
        return new SakiMask(a,b,radial,tone);
    }
    void ChangeMask()
    {if(loading||items.SelectedIndex<0)return;int i=items.SelectedIndex;SakiMask old=Recipe.Masks[i];Recipe.Masks[i]=MakeMask(old.Start,old.End,old.Radial);Queue();}
    void Pick(PointF p)
    {
        if(mode==SakiRetouchMode.WhiteBalance){
            try{status.Text=SakiRetouchEngine.Neutral(original,raw,p,Recipe)?"Neutral sample applied. Click again to replace it.":"Sample too dark or clipped. Choose another neutral point.";Queue();}
            catch(Exception ex){status.Text="White balance failed: "+ex.Message;}return;
        }
        if(mode==SakiRetouchMode.Aberration)return;
        if(!pending.HasValue){items.ClearSelected();pending=p;canvas.Pending=p;canvas.Invalidate();status.Text=mode==SakiRetouchMode.Spot?"Now click the clean source.":"Now click the mask end / radius.";return;}
        PointF a=pending.GetValueOrDefault();pending=null;canvas.Pending=null;
        if(Math.Abs(a.X-p.X)+Math.Abs(a.Y-p.Y)<.002f){status.Text="Choose two distinct points.";canvas.Invalidate();return;}
        if(mode==SakiRetouchMode.Spot){Recipe.Spots.Add(new SakiSpot(a,p,(float)radius.Value/100,(float)feather.Value/100));status.Text="Spot added. Drag handles to move it, or add another.";}
        else{Recipe.Masks.Add(MakeMask(a,p,shape.SelectedIndex==0));status.Text="Mask added. Drag handles to move it, or add another.";}
        UpdateItems();items.SelectedIndex=items.Items.Count-1;Queue();
    }
    void ResetTool()
    {
        pending=null;canvas.Pending=null;
        if(mode==SakiRetouchMode.WhiteBalance)Recipe.Red=Recipe.Green=Recipe.Blue=1;
        else if(mode==SakiRetouchMode.Aberration){loading=true;try{red.Value=blue.Value=defringe.Value=0;Recipe.RedScale=Recipe.BlueScale=Recipe.Defringe=0;}finally{loading=false;}}
        else if(mode==SakiRetouchMode.Spot)Recipe.Spots.Clear();else Recipe.Masks.Clear();
        UpdateItems();Queue();
    }
    void Queue(){if(finished)return;requested++;canvas.Invalidate();refresh.Stop();refresh.Start();}
    void RefreshImage()
    {
        if(finished||renderWorker.IsBusy)return;
        var job=new ToolPreviewJob{Revision=requested,Settings=globalSettings.Copy()};
        try{
            job.Settings.Retouch=new Dictionary<string,SakiRetouchRecipe>(StringComparer.OrdinalIgnoreCase);
            job.Settings.Retouch[Path.GetFullPath(path)]=Recipe.Copy();
            // Only the dialog's own copy is handed to the worker; the editor retains its original.
            if(raw==null)job.Input=new Bitmap(original);
            activeJob=job;renderWorker.RunWorkerAsync(job);
        }catch(Exception ex){if(job.Input!=null)job.Input.Dispose();activeJob=null;status.Text="Preview error: "+ex.Message;}
    }
    ToolPreviewJob activeJob;
    void RenderJob(object sender,System.ComponentModel.DoWorkEventArgs e)
    {
        ToolPreviewJob job=(ToolPreviewJob)e.Argument;
        try{
            if(raw!=null){SakiRawFrame f=raw.Copy();new SakiRawEngine(job.Settings).Render(f,path);job.Output=f.Bitmap8();}
            else job.Output=new SakiPhotoEngine(job.Settings).Render(job.Input,path);
        }catch(Exception ex){job.Error=ex;}
        finally{if(job.Input!=null){job.Input.Dispose();job.Input=null;}}
    }
    void PreviewCompleted(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e)
    {
        ToolPreviewJob job=activeJob;activeJob=null;if(job==null)return;
        try{
            if(!finished&&job.Revision==requested){
                Exception failure=e.Error??job.Error;
                if(failure!=null)status.Text="Preview error: "+failure.Message;
                else if(job.Output!=null){canvas.SetImage(job.Output);job.Output=null;}
            }
        }finally{if(job.Output!=null)job.Output.Dispose();if(finished)renderWorker.Dispose();}
        if(!finished&&job.Revision!=requested&&!refresh.Enabled)RefreshImage();
    }
    protected override void Dispose(bool disposing){if(disposing&&!finished){finished=true;refresh.Stop();refresh.Dispose();if(!renderWorker.IsBusy)renderWorker.Dispose();}base.Dispose(disposing);}
}

// Portable LUT library: stable content IDs and no dependency on the import path.
static class SakiLutLibrary
{
    const int MaxCount=128;
    const long MaxMemory=128L*1024*1024;
    const string ImportedCategory="User Imported";
    static string Folder {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SAKI_LUTS");}}
    static string Hash(string path)
    {
        if(new FileInfo(path).Length>MaxMemory)throw new InvalidDataException("LUT exceeds 128 MB.");
        using(var sha=System.Security.Cryptography.SHA256.Create())using(var input=File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    }
    static bool ValidId(string id)
    {
        if(String.IsNullOrEmpty(id)||id.Length<70||id.Length>220||id[64]!='_'||id!=Path.GetFileName(id)||!id.EndsWith(".cube",StringComparison.OrdinalIgnoreCase))return false;
        foreach(char c in id.Substring(0,64))if("0123456789abcdef".IndexOf(c)<0)return false;
        return id.IndexOfAny(Path.GetInvalidFileNameChars())<0;
    }
    internal static string DisplayName(string path)
    {
        string name=Path.GetFileName(path);return Path.GetFileNameWithoutExtension(ValidId(name)?name.Substring(65):name);
    }
    static string ContentId(string path,string hash)
    {
        string name=DisplayName(path);if(name.Length>100)name=name.Substring(0,100);
        if(name.Length==0)name="LUT";
        return hash+"_"+name+".cube";
    }
    static string CategoryOf(string path)
    {
        string parent=Path.GetDirectoryName(path),root=Folder;
        if(String.Equals(parent,root,StringComparison.OrdinalIgnoreCase))return ValidId(Path.GetFileName(path))?ImportedCategory:"Uncategorized";
        string relative=parent.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        int separator=relative.IndexOfAny(new[]{Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar});
        return separator<0?relative:relative.Substring(0,separator);
    }
    static List<string> LibraryFiles(List<string> errors)
    {
        var files=new List<string>();if(!Directory.Exists(Folder))return files;
        var pending=new Stack<string>();pending.Push(Folder);
        while(pending.Count>0){
            string directory=pending.Pop();
            try{
                foreach(string file in Directory.GetFiles(directory,"*.cube"))
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)==0&&String.Equals(Path.GetExtension(file),".cube",StringComparison.OrdinalIgnoreCase))files.Add(file);
                foreach(string child in Directory.GetDirectories(directory))
                    if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)pending.Push(child);
            }catch(Exception ex){errors.Add(directory+": "+ex.Message);}
        }
        files.Sort(StringComparer.OrdinalIgnoreCase);return files;
    }
    static string CheckedHash(string file)
    {
        string hash=Hash(file),name=Path.GetFileName(file);
        if(ValidId(name)&&hash!=name.Substring(0,64))throw new InvalidDataException("Stored LUT has changed: "+DisplayName(file));
        return hash;
    }
    static SakiCube Find(List<SakiCube> list,string hash)
    {return list.Find(x=>ValidId(x.LibraryId)&&x.LibraryId.StartsWith(hash+"_",StringComparison.Ordinal));}
    static SakiCube Read(string path,string hash)
    {
        SakiCube lut=SakiCube.Load(path);
        if(CheckedHash(path)!=hash)throw new IOException("LUT changed while loading.");
        lut.LibraryId=ContentId(path,hash);lut.Category=CategoryOf(path);return lut;
    }
    static void Add(List<SakiCube> list,SakiCube lut)
    {
        if(list.Count>=MaxCount)throw new InvalidDataException("Maximum 128 loaded LUTs per editor session.");
        long memory=lut.MemoryBytes;foreach(SakiCube old in list)memory+=old.MemoryBytes;
        if(memory>MaxMemory)throw new InvalidDataException("Loaded LUT memory limit reached (128 MiB).");
        list.Add(lut);
    }
    static string FindFile(string hash)
    {
        foreach(string file in LibraryFiles(new List<string>())){
            string name=Path.GetFileName(file);
            if(ValidId(name)&&!name.StartsWith(hash+"_",StringComparison.Ordinal))continue;
            try{if(CheckedHash(file)==hash)return file;}
            catch(Exception ex){System.Diagnostics.Trace.TraceWarning("LUT lookup: "+file+": "+ex.Message);}
        }
        return null;
    }
    internal static void Import(string path,List<SakiCube> list)
    {
        string hash=Hash(path);SakiCube known=Find(list,hash);
        string existing=FindFile(hash);
        if(existing!=null){if(known==null)Add(list,Read(existing,hash));return;}
        string id=ContentId(path,hash),folder=Path.Combine(Folder,ImportedCategory);
        Directory.CreateDirectory(folder);
        string dest=Path.Combine(folder,id),tmp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        try{
            File.Copy(path,tmp,false);
            if(Hash(tmp)!=hash)throw new IOException("LUT changed while importing.");
            SakiCube lut=SakiCube.Load(tmp,DisplayName(id));
            lut.LibraryId=id;lut.Category=ImportedCategory;
            if(known==null)Add(list,lut);
            try{File.Move(tmp,dest);}catch{if(known==null)list.Remove(lut);throw;}
            if(known!=null)known.Category=ImportedCategory;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static SakiCube Resolve(string id,List<SakiCube> list)
    {
        if(!ValidId(id))throw new InvalidDataException("Invalid stored LUT identifier.");
        string hash=id.Substring(0,64);SakiCube known=Find(list,hash);if(known!=null)return known;
        string file=FindFile(hash);
        if(file==null)throw new FileNotFoundException("Missing LUT in SAKI_LUTS: "+DisplayName(id));
        SakiCube lut=Read(file,hash);Add(list,lut);return lut;
    }
    internal static void RefreshWithProgress(List<SakiCube> list)
    {
        var errors=new List<string>();
        if(!Directory.Exists(Folder)){list.Clear();return;}
        Program.ExecutarComProgresso("SAKI | LUT library",100,delegate(Action<int,string> report){
            report(0,"Scanning SAKI_LUTS...");
            List<string> files=LibraryFiles(errors);var updated=new List<SakiCube>();int done=0;
            foreach(string file in files){
                report(files.Count==0?0:100*done/files.Count,"Loading: "+DisplayName(file));done++;
                if(updated.Count>=MaxCount){errors.Add("Maximum 128 LUTs loaded; remaining files were kept on disk.");break;}
                try{
                    string hash=CheckedHash(file);if(Find(updated,hash)!=null)continue;
                    SakiCube lut=Find(list,hash);
                    if(lut==null)lut=Read(file,hash);
                    Add(updated,lut);lut.Category=CategoryOf(file);
                }catch(Exception ex){errors.Add(DisplayName(file)+": "+ex.Message);}
            }
            list.Clear();list.AddRange(updated);report(100,"LUT library updated.");
        });
        if(errors.Count>0)Program.MostrarRelatorioLote("SAKI | LUT library","Some stored LUTs were not loaded.",errors);
    }
}

// An XMP packet with a versioned private recipe property. Separate from the
// descriptive metadata sidecar, so ExifTool and other editors cannot replace it.
static class SakiEditXmp
{
    const string Rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#",Ns="https://github.com/BrunoMaiaGiordano/SWISS-ARMY-KNIFE-of-IMAGES-WITH-AI/ns/adjustments/1.0/",Meta="adobe:ns:meta/";
    const int MaxPacket=64*1024*1024;
    internal static string Sidecar(string path){return Path.GetFullPath(path)+".saki.xmp";}
    static InvalidDataException Bad(){return new InvalidDataException("Invalid or unsupported SAKI XMP recipe.");}
    internal static void Save(string path,SakiHistoryState state)
    {
        if(!File.Exists(path))throw new FileNotFoundException("Source photograph not found.",path);
        string target=Sidecar(path),tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            byte[] data=Encode(path,state);
            if(data.Length>MaxPacket/2)throw new InvalidDataException("SAKI recipe is too large.");
            using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                using(var x=System.Xml.XmlWriter.Create(stream,new System.Xml.XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true,CloseOutput=false})){
                    x.WriteStartElement("x","xmpmeta",Meta);x.WriteStartElement("rdf","RDF",Rdf);
                    x.WriteStartElement("rdf","Description",Rdf);x.WriteAttributeString("rdf","about",Rdf,"");
                    x.WriteElementString("saki","Recipe",Ns,Convert.ToBase64String(data));
                    x.WriteEndElement();x.WriteEndElement();x.WriteEndElement();
                }stream.Flush(true);
            }
            if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static SakiHistoryState Load(string path,SakiHistoryState previous,List<SakiCube> luts)
    {
        string file=Sidecar(path);if(new FileInfo(file).Length>MaxPacket)throw Bad();
        var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;
        using(var reader=System.Xml.XmlReader.Create(file,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=MaxPacket}))doc.Load(reader);
        var nodes=doc.GetElementsByTagName("Recipe",Ns);if(nodes.Count!=1)throw Bad();
        byte[] data=Convert.FromBase64String(nodes[0].InnerText);if(data.Length>MaxPacket/2)throw Bad();
        using(var stream=new MemoryStream(data,false))using(var r=new BinaryReader(stream,Encoding.UTF8)){
            int version=r.ReadInt32();if(version<1||version>4)throw Bad();
            SakiPhotoSettings h=ReadSettings(r,version);PointF[][] points=ReadCurves(r);
            h.Geometry=new Dictionary<string,SakiGeometry>(previous.Settings.Geometry,StringComparer.OrdinalIgnoreCase);
            h.Retouch=new Dictionary<string,SakiRetouchRecipe>(previous.Settings.Retouch,StringComparer.OrdinalIgnoreCase);
            h.Colorizations=new Dictionary<string,SakiColorRecipe>(previous.Settings.Colorizations,StringComparer.OrdinalIgnoreCase);
            h.Geometry.Remove(path);h.Retouch.Remove(path);h.Colorizations.Remove(path);
            ReadPhoto(r,path,h);
            string lut=r.ReadString();if(stream.Position!=stream.Length)throw Bad();
            if(lut.Length>0)h.Lut=SakiLutLibrary.Resolve(lut,luts);
            if(h.Preset!=null&&h.Lut!=null)throw Bad();
            return new SakiHistoryState(h,points);
        }
    }
    static byte[] Encode(string path,SakiHistoryState state)
    {
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream,Encoding.UTF8)){
            w.Write(4);WriteSettings(w,state.Settings);WriteCurves(w,state.Points);WritePhoto(w,path,state.Settings);
            if(state.Settings.Lut!=null&&String.IsNullOrEmpty(state.Settings.Lut.LibraryId))throw new InvalidDataException("Import the selected LUT into SAKI_LUTS before saving.");
            w.Write(state.Settings.Lut==null?"":state.Settings.Lut.LibraryId);w.Flush();return stream.ToArray();
        }
    }
    static void WriteSettings(BinaryWriter w,SakiPhotoSettings h)
    {
        w.Write(h.Preset==null?"":h.Preset.Name);w.Write(h.UseGpu);w.Write(h.Strength);w.Write(h.Gamma);w.Write(h.Exposure);
        foreach(int v in new[]{h.Black,h.White,h.Brightness,h.Contrast,h.Saturation,h.Temperature,h.Highlights,h.Shadows,h.Vibrance,h.Hdr,h.Sharpness,h.Clarity,h.Dehaze,h.NoiseReduction,h.Grain,h.Vignette,h.Bloom,h.GrainSize,h.GrainRoughness,h.FilmIso,h.HueOverlap})w.Write(v);
        foreach(int[] a in new[]{h.Hue,h.HueSat,h.HueLight})foreach(int v in a)w.Write(v);
        w.Write(h.NatureDetails);w.Write(h.StandardRaw);w.Write(h.SmartPhotometry);
    }
    static SakiPhotoSettings ReadSettings(BinaryReader r,int version)
    {
        var h=new SakiPhotoSettings();string preset=r.ReadString();
        if(preset.Length>0){foreach(var group in new[]{SakiPhotoPresets.Instagram,SakiPhotoPresets.Cinema,SakiPhotoPresets.Analog}){h.Preset=Array.Find(group,p=>p.Name==preset);if(h.Preset!=null)break;}if(h.Preset==null)throw new InvalidDataException("Unknown saved preset: "+preset);}
        h.UseGpu=r.ReadBoolean();h.Strength=Range(r.ReadDouble(),0,1);h.Gamma=Range(r.ReadDouble(),.2,3);h.Exposure=Range(r.ReadDouble(),-4,4);
        h.Black=Int(r,0,254);h.White=Int(r,1,255);h.Brightness=Int(r,-100,100);h.Contrast=Int(r,-100,100);h.Saturation=Int(r,-100,100);
        h.Temperature=Int(r,-100,100);h.Highlights=Int(r,-100,100);h.Shadows=Int(r,-100,100);h.Vibrance=Int(r,-100,100);
        h.Hdr=Int(r,0,100);h.Sharpness=Int(r,0,100);h.Clarity=Int(r,-100,100);h.Dehaze=Int(r,0,100);h.NoiseReduction=Int(r,0,100);
        h.Grain=Int(r,0,100);h.Vignette=Int(r,0,100);h.Bloom=Int(r,0,100);h.GrainSize=Int(r,0,100);h.GrainRoughness=Int(r,0,100);h.FilmIso=Int(r,1,100000);h.HueOverlap=Int(r,0,100);
        for(int i=0;i<7;i++)h.Hue[i]=Int(r,-180,180);for(int i=0;i<7;i++)h.HueSat[i]=Int(r,-100,100);for(int i=0;i<7;i++)h.HueLight[i]=Int(r,-100,100);
        h.NatureDetails=version>=2?Int(r,0,100):0;
        h.StandardRaw=version>=3&&r.ReadBoolean();
        h.SmartPhotometry=version>=4?Int(r,0,100):0;
        return h;
    }
    static int Int(BinaryReader r,int min,int max){int v=r.ReadInt32();if(v<min||v>max)throw Bad();return v;}
    static double Range(double v,double min,double max){if(Double.IsNaN(v)||Double.IsInfinity(v)||v<min||v>max)throw Bad();return v;}
    static float F(BinaryReader r,float min,float max){return (float)Range(r.ReadSingle(),min,max);}
    static void Point(BinaryWriter w,PointF p){w.Write(p.X);w.Write(p.Y);}
    static PointF Point(BinaryReader r){return new PointF(F(r,0,1),F(r,0,1));}
    static void WriteCurves(BinaryWriter w,PointF[][] curves)
    {
        foreach(PointF[] curve in curves){
            w.Write(curve.Length);
            foreach(PointF p in curve)Point(w,p);
        }
    }
    static PointF[][] ReadCurves(BinaryReader r)
    {
        var curves=new PointF[4][];
        for(int c=0;c<4;c++){
            int pointCount=Int(r,2,1024);var points=new PointF[pointCount];float last=-1;int index=0;
            while(index<pointCount){PointF p=Point(r);if(p.X<=last)throw Bad();points[index++]=p;last=p.X;}
            if(points[0].X!=0||last!=1)throw Bad();curves[c]=points;
        }return curves;
    }
    static void WritePhoto(BinaryWriter w,string path,SakiPhotoSettings h)
    {
        SakiGeometry g;bool geo=h.Geometry.TryGetValue(path,out g);w.Write(geo);
        if(geo){w.Write(g.Angle);w.Write(g.Crop.X);w.Write(g.Crop.Y);w.Write(g.Crop.Width);w.Write(g.Crop.Height);}
        SakiRetouchRecipe t;bool ret=h.Retouch.TryGetValue(path,out t);w.Write(ret);if(ret)WriteRetouch(w,t);
        SakiColorRecipe color;bool hasColor=h.Colorizations.TryGetValue(path,out color);w.Write(hasColor);if(hasColor)WriteColor(w,path,color);
    }
    static void ReadPhoto(BinaryReader r,string path,SakiPhotoSettings h)
    {
        if(r.ReadBoolean()){
            double angle=Range(r.ReadDouble(),-45,45);float x=F(r,0,1),y=F(r,0,1),w=F(r,.000001f,1),z=F(r,.000001f,1);
            if(x+w>1.00001f||y+z>1.00001f)throw Bad();h.Geometry[path]=new SakiGeometry(angle,new RectangleF(x,y,w,z));
        }
        if(r.ReadBoolean())h.Retouch[path]=ReadRetouch(r);
        if(r.ReadBoolean())h.Colorizations[path]=ReadColor(r,path);
    }
    static void WriteRetouch(BinaryWriter w,SakiRetouchRecipe t)
    {
        foreach(float v in new[]{t.Red,t.Green,t.Blue,t.RedScale,t.BlueScale,t.Defringe})w.Write(v);
        w.Write(t.Spots.Count);foreach(SakiSpot spot in t.Spots){Point(w,spot.Target);Point(w,spot.Source);w.Write(spot.Radius);w.Write(spot.Feather);}
        w.Write(t.Masks.Count);foreach(SakiMask m in t.Masks){Point(w,m.Start);Point(w,m.End);w.Write(m.Radial);foreach(float v in new[]{m.Exposure,m.Contrast,m.Saturation,m.Temperature,m.Clarity,m.Feather})w.Write(v);}
    }
    static SakiRetouchRecipe ReadRetouch(BinaryReader r)
    {
        var t=new SakiRetouchRecipe{Red=F(r,.01f,100),Green=F(r,.01f,100),Blue=F(r,.01f,100),RedScale=F(r,-.031f,.031f),BlueScale=F(r,-.031f,.031f),Defringe=F(r,0,1)};
        int n=Int(r,0,10000);for(int i=0;i<n;i++)t.Spots.Add(new SakiSpot(Point(r),Point(r),F(r,.001f,.151f),F(r,.049f,1)));
        n=Int(r,0,10000);for(int i=0;i<n;i++){PointF a=Point(r),b=Point(r);bool radial=r.ReadBoolean();var tone=new SakiMaskTone(F(r,-4,4),F(r,-1,1),F(r,-1,1),F(r,-1,1),F(r,-1,1),F(r,.049f,1));t.Masks.Add(new SakiMask(a,b,radial,tone));}
        return t;
    }
    static void WriteColor(BinaryWriter w,string path,SakiColorRecipe color)
    {
        color.Validate();var info=new FileInfo(path);w.Write(info.Length);w.Write(info.LastWriteTimeUtc.Ticks);w.Write(color.Intensity);w.Write(color.Edge);
        w.Write(color.Grid!=null);if(color.Grid!=null){w.Write(color.Grid.W);w.Write(color.Grid.H);foreach(float[] array in new[]{color.Grid.Y,color.Grid.Red,color.Grid.Blue})foreach(float v in array)w.Write(v);}
        var marks=color.RestoreMarks();w.Write(marks.Count);foreach(SakiColorMark m in marks){w.Write(m.Color.ToArgb());w.Write(m.Radius);w.Write(m.Points.Count);foreach(Point p in m.Points){w.Write(p.X);w.Write(p.Y);}}
    }
    static SakiColorRecipe ReadColor(BinaryReader r,string path)
    {
        var source=new SakiColorSource(path);if(r.ReadInt64()!=source.Length||r.ReadInt64()!=source.LastWriteTicks)throw new IOException("Source has changed since the colorization was saved.");
        int intensity=Int(r,0,100),edge=Int(r,0,100);SakiColorGrid grid=null;
        if(r.ReadBoolean()){
            int w=Int(r,1,768),h=Int(r,1,768);var values=new float[3][];
            int sampleCount=w*h;
            for(int c=0;c<3;c++){
                var a=new float[sampleCount];
                for(int i=0;i<sampleCount;i++)a[i]=F(r,-100000,100000);
                values[c]=a;
            }
            grid=new SakiColorGrid(w,h,values,edge);
        }
        var marks=new List<SakiColorMark>();int count=Int(r,0,10000),total=0;
        for(int i=0;i<count;i++){
            Color color=Color.FromArgb(r.ReadInt32());int radius=Int(r,1,10000),n=Int(r,1,1000000);total+=n;if(total>1000000)throw Bad();
            var mark=new SakiColorMark(color,radius,new Point(Int(r,0,100000),Int(r,0,100000)));
            for(int j=1;j<n;j++)mark.Points.Add(new Point(Int(r,0,100000),Int(r,0,100000)));marks.Add(mark);
        }
        return new SakiColorRecipe(source,grid,intensity,edge,marks);
    }
}
