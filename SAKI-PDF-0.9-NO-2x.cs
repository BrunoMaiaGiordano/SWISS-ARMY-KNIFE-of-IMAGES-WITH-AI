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
            BackColor = Color.FromArgb(245, 239, 248),
            BorderStyle = BorderStyle.FixedSingle
        };
        try {
            using (Stream asset = Assembly.GetExecutingAssembly().GetManifestResourceStream("SAKI.InstallerArt")) {
                if (asset != null) {
                    using (Image source = Image.FromStream(asset)) artwork.Image = new Bitmap(source);
                }
            }
        } catch (Exception ex) { avisosInstalacao.Add("Installer artwork: " + ex.Message); }

        Label heading = new Label {
            Text = "SAKI-0.9", Left = 266, Top = 28, Width = 392, Height = 49,
            Font = new Font("Segoe UI", 23f, FontStyle.Bold),
            ForeColor = Color.FromArgb(161, 21, 72)
        };
        Label subtitle = new Label {
            Text = "Swiss Army Knife of Images", Left = 269, Top = 86,
            Width = 388, Height = 28,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(85, 26, 47)
        };
        Label prompt = new Label {
            Text = "Install SAKI for the current Windows user?", Left = 268, Top = 139,
            Width = 392, Height = 40,
            Font = new Font("Segoe UI", 10f), ForeColor = Color.FromArgb(40, 35, 40)
        };
        Label scope = new Label {
            Text = "Local setup  |  No administrator privileges required\nAdds tools to the Windows Explorer context menu.",
            Left = 269, Top = 188, Width = 390, Height = 52,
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

        DialogResult result;
        try { result = installForm.ShowDialog(); }
        finally {
            if (artwork.Image != null) artwork.Image.Dispose();
            installForm.Dispose();
        }
        FinalizarInstalacao(result, avisosInstalacao);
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
                    ConfigurarItemMenu(shellKey, "0_View", "👁 View/Slideshow", "", string.Format("\"{0}\" -view \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "1_Converter", "🔀 Convert image(s)", "", string.Format("\"{0}\" -convert \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "2_Redimensionar", "📐 Resize", "", string.Format("\"{0}\" -resize \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "2a_ResizeAI", "(<o>) Resize with AI", "", string.Format("\"{0}\" -resizeai \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "2b_ASCIIArt", "₪ Convert to ASCII Art", "", string.Format("\"{0}\" -asciiart \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "2c_PixelArt", "🫀 Pixel Art", "", string.Format("\"{0}\" -pixelart \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "2d_Collage", "▦ Create Collage", "", string.Format("\"{0}\" -collage \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "3_Rotacionar", "🌀 Rotate 90°", "", string.Format("\"{0}\" -rotate \"%1\"", exePath), avisos);
                    ConfigurarItemMenu(shellKey, "4_Renomear", "🆔 Batch Rename", "", string.Format("\"{0}\" -rename \"%1\"", exePath), avisos); 
                    ConfigurarItemMenu(shellKey, "5_Sobre", "ℹ About", "", string.Format("\"{0}\" -about \"%1\"", exePath), avisos);
                }
            }
        }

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

    static RegistryKey ConfigurarItemMenu(RegistryKey shellKey, string id, string texto, string icone, string comando, List<string> avisos)
    {
        RegistryKey itemKey = shellKey.CreateSubKey(id);
        itemKey.SetValue("MUIVerb", texto);
        
        if (!string.IsNullOrEmpty(icone))
            itemKey.SetValue("Icon", icone);
        else
            try { itemKey.DeleteValue("Icon", false); }
            catch (Exception ex) { avisos.Add(itemKey.Name + " | Icon: " + ex.Message); }

        using (RegistryKey cmdKey = itemKey.CreateSubKey("command"))
        {
            cmdKey.SetValue("", comando);
        }
        return itemKey;
    }

    public static Image CarregarImagem(string caminho)
    {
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
            case "-asciiart": case "-pixelart": case "-collage": case "-rotate": case "-rename":
                ExecutarFilaLote(acao, args);
                break;
        }
    }

    static void ExecutarLote(string acao, List<string> arquivos)
    {
        switch (acao)
        {
            case "-view": ExecutarVisualizador(arquivos); break;
            case "-convert": ExecutarJanelaConversao(arquivos); break;
            case "-resize": AbrirJanelaRedimensionar(arquivos); break;
            case "-resizeai": AbrirJanelaRedimensionarIA(arquivos); break;
            case "-asciiart": AbrirJanelaASCIIArt(arquivos); break;
            case "-pixelart": AbrirJanelaPixelArt(arquivos); break;
            case "-collage": using (SakiCollageForm collage = new SakiCollageForm(arquivos)) { collage.ShowDialog(); } break;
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

    static void ExecutarComProgresso(string titulo, int total, Action<Action<int, string>> executar)
    {
        using (Form form = new Form {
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
        using (Form form = new Form { Text = "Convert " + arquivos.Count + " Files", ClientSize = new Size(350, 165), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen })
        {
            Label lbl = new Label { Text = "Choose the output format:", Left = 20, Top = 15, Width = 310 };
            ComboBox combo = new ComboBox { Left = 20, Top = 40, Width = 310, DropDownStyle = ComboBoxStyle.DropDownList };
            combo.Items.AddRange(new string[] { "JPEG (.jpg)", "PNG (.png)", "GIF (.gif)", "BMP (.bmp)", "WebP (.webp)" });
            combo.SelectedIndex = 0;
            Label info = new Label { Text = "Originals are moved to BACKUP after verification. Existing files are never overwritten.", Left = 20, Top = 75, Width = 310, Height = 43 };
            Button btn = new Button { Text = "Convert", Left = 230, Top = 125, Width = 100, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = "Cancel", Left = 120, Top = 125, Width = 100, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lbl, combo, info, btn, cancel });
            form.AcceptButton = btn;
            form.CancelButton = cancel;
            if (form.ShowDialog() != DialogResult.OK) return;

            ImageFormat formatoAlvo = ImageFormat.Jpeg;
            string extAlvo = ".jpg";
            bool converterParaWebP = false;
            switch (combo.SelectedIndex)
            {
                case 1: formatoAlvo = ImageFormat.Png; extAlvo = ".png"; break;
                case 2: formatoAlvo = ImageFormat.Gif; extAlvo = ".gif"; break;
                case 3: formatoAlvo = ImageFormat.Bmp; extAlvo = ".bmp"; break;
                case 4: converterParaWebP = true; extAlvo = ".webp"; break;
            }

            ExecutarConversao(arquivos, formatoAlvo, extAlvo, converterParaWebP);
        }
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
                    string pastaBackup = Path.Combine(pasta, "BACKUP");
                    Directory.CreateDirectory(pastaBackup);
                    string destino = MoverConversaoSemSobrescrever(temporario, Path.ChangeExtension(arq, extAlvo));
                    temporario = null;
                    convertidos++;
                    try
                    {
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
        using (Form form = new Form { Text = titulo, ClientSize = new Size(640, 420), StartPosition = FormStartPosition.CenterScreen })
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

    static void AbrirJanelaRedimensionarIA(List<string> arquivos)
    {
        using (Form form = new Form {
            Text = "SAKI | Resize with AI - " + arquivos.Count + " image(s)",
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
        Form form = new Form { Text = "Resize " + arquivos.Count + " image(s)", Width = 320, Height = 220, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };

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
        using (Form form = new Form {
            Text = "SAKI | Pixel Art - " + arquivos.Count + " image(s)",
            ClientSize = new Size(590, 531), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Segoe UI", 9f), AutoScaleMode = AutoScaleMode.Font
        })
        {
            Label lblMode = new Label { Text = "Mode:", Left = 16, Top = 20, Width = 110 };
            ComboBox mode = new ComboBox { Left = 130, Top = 16, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            mode.Items.AddRange(new string[] { "Convert to Pixel Art", "Upscale existing Pixel Art (Nearest Neighbor)", "Rotate Pixel Art" });
            mode.SelectedIndex = 0;
            Label lblPreset = new Label { Text = "Template:", Left = 16, Top = 57, Width = 110 };
            ComboBox preset = new ComboBox { Left = 130, Top = 53, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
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
            int[,] presets = {
                { 32,  16, 8, 0 }, { 64,  32, 6, 0 }, { 96,  64, 6, 0 },
                { 160, 32, 8, 3 }, { 320,128, 6, 3 }, { 480,256, 4, 3 }, { 640,256, 3, 3 },
                { 320,128, 6, 3 }, { 384,128, 5, 3 }, { 384,128, 5, 3 },
                { 16,  16,16, 1 }, { 32,  32, 8, 1 },
                { 384,128, 3, 5 }
            };
            Label lblSize = new Label { Text = "Longest side (px):", Left = 16, Top = 94, Width = 112 };
            NumericUpDown size = new NumericUpDown { Left = 130, Top = 90, Width = 105, Minimum = 8, Maximum = 640, Value = 96 };
            Label lblScale = new Label { Text = "Output scale:", Left = 267, Top = 94, Width = 110 };
            ComboBox scale = new ComboBox { Left = 380, Top = 90, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            scale.Items.AddRange(new string[] { "1x (native size)", "2x", "3x", "4x", "5x", "6x", "8x", "16x" });
            scale.SelectedIndex = 3;
            Label lblPalette = new Label { Text = "Color palette:", Left = 16, Top = 131, Width = 110 };
            ComboBox palette = new ComboBox { Left = 130, Top = 127, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
            palette.Items.AddRange(new string[] { "Original colors", "4 colors", "8 colors", "16 colors", "32 colors", "64 colors", "128 colors", "256 colors" });
            palette.SelectedIndex = 5;
            int[] colorLimits = { 0, 4, 8, 16, 32, 64, 128, 256 };
            Label lblDither = new Label { Text = "Dithering:", Left = 267, Top = 131, Width = 110 };
            ComboBox dither = new ComboBox { Left = 380, Top = 127, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            dither.Items.AddRange(new string[] { "None", "Floyd-Steinberg" });
            dither.SelectedIndex = 0;
            Label lblAngle = new Label { Text = "Angle (degrees):", Left = 16, Top = 168, Width = 110 };
            NumericUpDown angle = new NumericUpDown { Left = 130, Top = 164, Width = 130, Minimum = -180, Maximum = 180, Value = 45 };
            Label lblAlgorithm = new Label { Text = "Rotation:", Left = 267, Top = 168, Width = 110 };
            ComboBox algorithm = new ComboBox { Left = 380, Top = 164, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            algorithm.Items.AddRange(new string[] { "RotSprite (8x Scale2x)", "Nearest Neighbor" });
            algorithm.SelectedIndex = 0;
            Label lblStyle = new Label { Text = "Conversion:", Left = 16, Top = 203, Width = 110 };
            ComboBox style = new ComboBox { Left = 130, Top = 199, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            style.Items.AddRange(new string[] { "Crisp sprites (preserve dark outlines)", "Crisp colors (dominant color)", "Classic (bicubic)", "Scenic Pixel Art (adaptive palette)", "Lineless Pixel Art (color regions)", "Lineless Geometry V3 (square corners)" });
            style.SelectedIndex = 0;
            Label lblBefore = new Label { Text = "Original (first selected image)", Left = 16, Top = 255, Width = 270 };
            Label lblAfter = new Label { Text = "Pixel Art preview", Left = 304, Top = 255, Width = 266 };
            PictureBox before = new PictureBox { Left = 16, Top = 276, Width = 270, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            PictureBox after = new PictureBox { Left = 304, Top = 276, Width = 266, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            Label info = new Label { Text = "New PNG files. Originals are kept.", Left = 16, Top = 434, Width = 558, Height = 52 };
            Button ok = new Button { Text = "Execute", Left = 462, Top = 491, Width = 108, Height = 29, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = "Cancel", Left = 346, Top = 491, Width = 108, Height = 29, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lblMode, mode, lblPreset, preset, lblSize, size, lblScale, scale, lblPalette, palette, lblDither, dither, lblAngle, angle, lblAlgorithm, algorithm, lblStyle, style, lblBefore, lblAfter, before, after, info, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            int[] factors = { 1, 2, 3, 4, 5, 6, 8, 16 };
            Image source = null;
            // A failed first preview does not prevent processing the rest of the batch.
            try { source = CarregarImagem(arquivos[0]); before.Image = PixelArtPreview(source, 268, 148, false); }
            catch (Exception ex) { lblBefore.Text = "Preview unavailable"; info.Text = ex.Message; }
            bool applyingPreset = false;
            Action update = delegate {
                if (applyingPreset) return;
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
                } catch (Exception ex) { lblAfter.Text = "Preview unavailable"; info.Text = ex.Message; ok.Enabled = arquivos.Count > 1; }
            };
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
            bool accepted;
            try { update(); accepted = form.ShowDialog() == DialogResult.OK; }
            finally {
                if (before.Image != null) { before.Image.Dispose(); before.Image = null; }
                if (after.Image != null) { after.Image.Dispose(); after.Image = null; }
                if (source != null) source.Dispose();
            }
            if (!accepted) return;
            bool convertMode = mode.SelectedIndex == 0;
            bool rotateMode = mode.SelectedIndex == 2;
            int rotationAngle = (int)angle.Value;
            bool useRotSprite = algorithm.SelectedIndex == 0;
            int longest = (int)size.Value;
            int conversionStyle = style.SelectedIndex;
            int factor = factors[scale.SelectedIndex];
            int maxColors = convertMode ? colorLimits[palette.SelectedIndex] : 0;
            bool useDither = maxColors > 0 && dither.SelectedIndex == 1;
            form.Hide();
            int count = 0;
            List<string> errors = new List<string>();
            foreach (string arq in arquivos)
            {
                string temporario = null;
                try {
                    using (Image img = CarregarImagem(arq))
                    {
                        int w, h;
                        if (rotateMode)
                            PixelArtRotationDimensions(new Size(img.Width, img.Height), rotationAngle, useRotSprite, factor, out w, out h);
                        else
                            PixelArtDimensions(img, convertMode, longest, factor, out w, out h);
                        using (Bitmap grid = PixelArtBuildGrid(img, convertMode, longest, conversionStyle, maxColors, useDither))
                        {
                            using (Bitmap rotated = rotateMode ? PixelArtRotate(grid, rotationAngle, useRotSprite) : null)
                            using (Bitmap result = PixelArtExactScale(rotated ?? grid, w, h))
                            {
                                string operation = rotateMode
                                    ? (useRotSprite ? "_RotSprite_" : "_RotateNN_") + rotationAngle + "deg_"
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

    static int[] PixelArtReadArgb(Bitmap bitmap)
    {
        int w = bitmap.Width, h = bitmap.Height;
        int[] pixels = new int[checked(w * h)];
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try {
            for (int y = 0; y < h; y++)
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * w, w);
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
        int[] pixels = PixelArtReadArgb(source);
        // RGB under zero alpha is irrelevant for edge matching; keep partial alpha intact.
        for (int i = 0; i < pixels.Length; i++)
            if ((pixels[i] & unchecked((int)0xFF000000)) == 0) pixels[i] = 0;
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
        using (Form form = new Form {
            Text = "SAKI | Convert to ASCII Art - " + arquivos.Count + " image(s)",
            ClientSize = new Size(390, 205),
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
            Label lblInfo = new Label {
                Text = "Creates one .txt file per image. Original images are kept.\n" +
                       "Use a monospaced font (e.g. Consolas) to view the art.",
                Left = 18, Top = 99, Width = 350, Height = 42,
                ForeColor = Color.FromArgb(116, 38, 69)
            };
            Button btnOk = new Button {
                Text = "Execute", Left = 254, Top = 158, Width = 107,
                Height = 32, DialogResult = DialogResult.OK
            };
            Button btnCancel = new Button {
                Text = "Cancel", Left = 139, Top = 158, Width = 105,
                Height = 32, DialogResult = DialogResult.Cancel
            };
            form.Controls.AddRange(new Control[] {
                lblLargura, largura, chkInverter, lblInfo, btnOk, btnCancel
            });
            form.AcceptButton = btnOk;
            form.CancelButton = btnCancel;

            if (form.ShowDialog() != DialogResult.OK) return;
            int colunas = (int)largura.Value;
            bool inverter = chkInverter.Checked;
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
                        string arte = ConverterImagemParaASCII(img, colunas, inverter);
                        string pasta = Path.GetDirectoryName(arq);
                        string nome = Path.GetFileNameWithoutExtension(arq);
                        string destinoBase = Path.Combine(pasta, nome + "_ASCII");
                        string candidato = Path.Combine(pasta, ".saki-" + Guid.NewGuid().ToString("N") + ".tmp");
                        using (FileStream output = new FileStream(candidato, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            temporario = candidato;
                            using (StreamWriter writer = new StreamWriter(output, new UTF8Encoding(false))) writer.Write(arte);
                        }
                        MoverConversaoSemSobrescrever(temporario, destinoBase + ".txt");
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

    static string ConverterImagemParaASCII(Image img, int colunas, bool inverter)
    {
        // 0.5 compensa a proporcao vertical habitual de caracteres monoespacados.
        int linhas = Math.Max(1, (int)Math.Round(
            (double)img.Height / img.Width * colunas * 0.5));
        const string escala = "@%#*+=-:. "; // preto -> branco
        StringBuilder texto = new StringBuilder((colunas + Environment.NewLine.Length) * linhas);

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
                    texto.Append(escala[indice]);
                }
                texto.AppendLine();
            }
        }
        return texto.ToString();
    }

    static void ProcessarRotacao(List<string> arquivos)
    {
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
                    img.RotateFlip(RotateFlipType.Rotate90FlipNone);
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
        Form form = new Form { Text = "Rename " + arquivos.Count + " files", Width = 350, Height = 140, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };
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

class VisualizadorForm : Form
{
    private List<string> imagens;
    private int index;
    private PictureBox pb;
    private bool isFullscreen = false;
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

        Shown += delegate { BeginInvoke(new MethodInvoker(AtualizarImagem)); };
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Image antiga = pb.Image;
        pb.Image = null;
        if (antiga != null) antiga.Dispose();
        base.OnFormClosed(e);
    }

    private void AtualizarImagem()
    {
        if (imagens.Count == 0) return;
        try
        {
            string caminho = imagens[index];
            Image antiga = pb.Image;
            pb.Image = Program.CarregarImagem(caminho);
            if (antiga != null) antiga.Dispose();
            this.Text = string.Format("View - [{0}/{1}] - {2}", index + 1, imagens.Count, Path.GetFileName(caminho));
        }
        catch (Exception ex)
        {
            this.Text = "Error loading image: " + ex.Message;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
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

sealed class SakiCollageForm : Form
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
