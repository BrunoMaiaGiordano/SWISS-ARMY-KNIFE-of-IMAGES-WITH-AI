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
            try { ProcessarComando(args); }
            catch (Exception ex) { MessageBox.Show("Operation error: " + ex.Message, "SAKI", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            return;
        }

        string exePath = Application.ExecutablePath;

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
        List<string> installWarnings = new List<string>();
        try { installForm.Icon = Icon.ExtractAssociatedIcon(exePath); }
        catch (Exception ex) { installWarnings.Add("Installer icon: " + ex.Message); }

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
        } catch (Exception ex) { installWarnings.Add("Installer artwork: " + ex.Message); }

        Label heading = new Label {
            Text = "SAKI-0.7", Left = 266, Top = 28, Width = 392, Height = 49,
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
        if (result == DialogResult.Yes)
        {
            try
            {
                InstalarCaniveteLocal(installWarnings);
                if (installWarnings.Count == 0)
                    MessageBox.Show("Swiss Army Knife successfully installed!", "All done!", MessageBoxButtons.OK, MessageBoxIcon.Information);
                else
                    MessageBox.Show("SAKI installed with warnings:\n\n" + string.Join("\n", installWarnings.ToArray()), "SAKI | Install", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Installation failed; some registry entries may already have been changed.\n\n" + ex.Message, "SAKI | Install", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    static void InstalarCaniveteLocal(List<string> warnings)
    {
        string exePath = Application.ExecutablePath;

        try 
        {
            using (RegistryKey expKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer")) 
            {
                expKey.SetValue("MultipleInvokePromptMinimum", 500, RegistryValueKind.DWord);
            }
        } 
        catch (Exception ex) { warnings.Add("Explorer multi-selection setting: " + ex.Message); }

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
                    // Adicionado a primeira entrada "View" e removido todas as referências a arquivos .dll externos
                    ConfigurarItemMenu(shellKey, "0_View", "👁 View/Slideshow", "", string.Format("\"{0}\" -view \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "1_Converter", "🔀 Convert image(s)", "", string.Format("\"{0}\" -convert \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "2_Redimensionar", "📐 Resize", "", string.Format("\"{0}\" -resize \"%1\"", exePath));
                    // Olho desenhado em ASCII; opcao propria para IA, sem mudar Resize normal.
                    ConfigurarItemMenu(shellKey, "2a_ResizeAI", "(<o>) Resize with AI", "", string.Format("\"{0}\" -resizeai \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "2b_ASCIIArt", "₪ Convert to ASCII Art", "", string.Format("\"{0}\" -asciiart \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "2c_PixelArt", "🫀 Pixel Art", "", string.Format("\"{0}\" -pixelart \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "2d_Collage", "▦ Create Collage", "", string.Format("\"{0}\" -collage \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "3_Rotacionar", "🌀 Rotate 90°", "", string.Format("\"{0}\" -rotate \"%1\"", exePath));
                    ConfigurarItemMenu(shellKey, "4_Renomear", "🆔 Batch Rename", "", string.Format("\"{0}\" -rename \"%1\"", exePath)); 
                    ConfigurarItemMenu(shellKey, "5_Sobre", "ℹ About", "", string.Format("\"{0}\" -about \"%1\"", exePath));
                }
            }
        }

        // PDF possui menu proprio: nao entra no array de formatos de imagem.
        using (RegistryKey pdfKey = Registry.CurrentUser.CreateSubKey(string.Format(baseMenuPath, "pdf")))
        {
            pdfKey.SetValue("MUIVerb", "Swiss Army Knife of Images");
            pdfKey.SetValue("SubCommands", "");
            pdfKey.SetValue("Icon", exePath);
            using (RegistryKey pdfShell = pdfKey.CreateSubKey("shell"))
            {
                ConfigurarItemMenu(pdfShell, "0_PdfView", "PDF View", "",
                    string.Format("\"{0}\" -pdfview \"%1\"", exePath));
            }
        }

        using (RegistryKey uninstallKey = Registry.CurrentUser.CreateSubKey(registryUninstallPath))
        {
            uninstallKey.SetValue("DisplayName", "Swiss Army Knife of Images");
            uninstallKey.SetValue("UninstallString", string.Format("\"{0}\" -uninstall", exePath));
            uninstallKey.SetValue("DisplayIcon", exePath);
        }
    }

    static RegistryKey ConfigurarItemMenu(RegistryKey shellKey, string id, string texto, string icone, string comando)
    {
        RegistryKey itemKey = shellKey.CreateSubKey(id);
        itemKey.SetValue("MUIVerb", texto);
        
        if (!string.IsNullOrEmpty(icone))
            itemKey.SetValue("Icon", icone);
        else
            itemKey.DeleteValue("Icon", false);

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
            if (Path.GetExtension(caminho).ToLower() == ".webp")
            {
                IntPtr unmanagedData = Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes, 0, unmanagedData, bytes.Length);
                int w, h;
                
                IntPtr decodificado = WebPDecodeBGRA(unmanagedData, (UIntPtr)bytes.Length, out w, out h);
                Marshal.FreeHGlobal(unmanagedData);

                if (decodificado == IntPtr.Zero)
                    throw new Exception("Falha ao decodificar arquivo WebP.");

                Bitmap bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppArgb, decodificado);
                Bitmap clone = new Bitmap(bmp);
                bmp.Dispose();
                WebPFree(decodificado);
                return clone;
            }
            else
            {
                MemoryStream ms = new MemoryStream(bytes);
                return Image.FromStream(ms);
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

        // PDF: visualizador independente, sem passar pelo pipeline de imagens.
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

        if (args.Length < 2 || !File.Exists(args[1])) return;
        string arquivo = args[1];

        string tempFile = Path.Combine(Path.GetTempPath(), "canivete_" + acao.Replace("-", "") + ".txt");
        
        for(int i = 0; i < 10; i++) 
        {
            try 
            {
                using (StreamWriter sw = new StreamWriter(new FileStream(tempFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))) 
                {
                    sw.WriteLine(arquivo);
                }
                break;
            } 
            catch (IOException ex)
            {
                if (i == 9) throw new IOException("Could not add image to the batch: " + arquivo, ex);
                Thread.Sleep(50);
            }
        }

        bool isFirstInstance;
        using (Mutex mutex = new Mutex(true, "CaniveteMutex_" + acao, out isFirstInstance))
        {
            if (!isFirstInstance) return;

            Thread.Sleep(600);

            List<string> arquivosEmLote = new List<string>();
            if (File.Exists(tempFile))
            {
                foreach (string linha in File.ReadAllLines(tempFile))
                {
                    if (!string.IsNullOrWhiteSpace(linha) && File.Exists(linha) && !arquivosEmLote.Contains(linha))
                    {
                        arquivosEmLote.Add(linha);
                    }
                }
                File.Delete(tempFile);
            }

            if (arquivosEmLote.Count == 0) return;

            try
            {
                switch (acao)
                {
                    case "-view": ExecutarVisualizador(arquivosEmLote); break;
                    case "-convert": ExecutarJanelaConversao(arquivosEmLote); break;
                    case "-resize": AbrirJanelaRedimensionar(arquivosEmLote); break;
                    case "-resizeai": AbrirJanelaRedimensionarIA(arquivosEmLote); break;
                    case "-asciiart": AbrirJanelaASCIIArt(arquivosEmLote); break;
                    case "-pixelart": AbrirJanelaPixelArt(arquivosEmLote); break;
                    case "-collage": using (SakiCollageForm collage = new SakiCollageForm(arquivosEmLote)) { collage.ShowDialog(); } break;
                    case "-rotate": ProcessarRotacao(arquivosEmLote); break;
                    case "-rename": AbrirJanelaRenomear(arquivosEmLote); break;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Operation Error: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    static void ExecutarVisualizador(List<string> arquivos)
    {
        string arquivoInicial = arquivos[0];
        string pasta = Path.GetDirectoryName(arquivoInicial);
        List<string> imagensDaPasta = new List<string>();

        try
        {
            foreach (string ext in extensoes)
            {
                imagensDaPasta.AddRange(Directory.GetFiles(pasta, "*." + ext));
            }
            HashSet<string> unique = new HashSet<string>(imagensDaPasta, StringComparer.OrdinalIgnoreCase);
            imagensDaPasta = new List<string>(unique);
            imagensDaPasta.Sort((a, b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not list the folder. Showing selected files only.\n\n" + ex.Message, "SAKI | View", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            imagensDaPasta = new List<string>(arquivos);
        }

        int indexInicial = imagensDaPasta.FindIndex(f => f.Equals(arquivoInicial, StringComparison.OrdinalIgnoreCase));
        if (indexInicial == -1)
        {
            imagensDaPasta.Insert(0, arquivoInicial);
            indexInicial = 0;
        }

        Application.Run(new VisualizadorForm(imagensDaPasta, indexInicial));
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

    static void ExecutarJanelaConversao(List<string> arquivos)
    {
        Form form = new Form { Text = "Convert " + arquivos.Count + " Files", Width = 280, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };
        Label lbl = new Label { Text = "Choose the output format:", Left = 20, Top = 15, Width = 200 };
        ComboBox combo = new ComboBox { Left = 20, Top = 40, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
        combo.Items.AddRange(new string[] { "JPEG (.jpg)", "PNG (.png)", "GIF (.gif)", "BMP (.bmp)", "WebP (.webp)" });
        combo.SelectedIndex = 0;
        Button btn = new Button { Text = "Converter", Left = 140, Top = 75, Width = 100, DialogResult = DialogResult.OK };

        form.Controls.AddRange(new Control[] { lbl, combo, btn });
        form.AcceptButton = btn;

        if (form.ShowDialog() == DialogResult.OK)
        {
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

            int convertidos = 0;
            List<string> errors = new List<string>();
            foreach (string arq in arquivos)
            {
                try 
                {
                    string novoCaminho = Path.ChangeExtension(arq, extAlvo);
                    if (arq.ToLower() == novoCaminho.ToLower()) continue;

                    bool sucessoGravacao = false;

                    using (Image img = CarregarImagem(arq))
                    {
                        if (converterParaWebP)
                        {
                            sucessoGravacao = SalvarComoWebP(img, novoCaminho, 80f);
                        }
                        else
                        {
                            img.Save(novoCaminho, formatoAlvo);
                            sucessoGravacao = true;
                        }
                        

                    }

                    if (sucessoGravacao)
                    {
                        File.Delete(arq);
                        convertidos++;
                    }
                } 
                catch (Exception ex)
                { 
                    errors.Add(Path.GetFileName(arq) + ": " + ex.Message);
                }
            }
            MostrarResultadoLote("Convert", convertidos + " file(s) converted and originals deleted.", errors);
        }
    }

    static bool SalvarComoWebP(Image img, string caminhoDestino, float qualidade)
    {
        using (Bitmap bmp = new Bitmap(img))
        {
            BitmapData bmpData = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            IntPtr outPtr = IntPtr.Zero;
            try
            {
                UIntPtr size = WebPEncodeBGRA(bmpData.Scan0, bmp.Width, bmp.Height, bmpData.Stride, qualidade, out outPtr);
                
                if (size.ToUInt64() == 0 || outPtr == IntPtr.Zero)
                    throw new IOException("WebP encoding failed: " + caminhoDestino);

                int length = checked((int)size.ToUInt64());
                byte[] buffer = new byte[length];
                Marshal.Copy(outPtr, buffer, 0, length);
                File.WriteAllBytes(caminhoDestino, buffer);
                return true;
            }
            finally
            {
                bmp.UnlockBits(bmpData);
                if (outPtr != IntPtr.Zero) WebPFree(outPtr);
            }
        }

    }

    // Entrada de menu separada: IA aparece diretamente no Explorer.
    // Reutiliza SakiRealEsrgan.cs (inalterado), incluindo correcao dos tiles do 0.3.1.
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
                // Fechar primeiro o seletor, antes de abrir a janela de progresso.
                form.Hide();
                SakiRealEsrgan.Executar(arquivos, escala, anime);
            }
        }
    }

    // Resize convencional: apenas percentual, largura e altura.
    static void AbrirJanelaRedimensionar(List<string> arquivos)
    {
        Form form = new Form { Text = "Resize " + arquivos.Count + " image(s)", Width = 320, Height = 190, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };

        Label lblModo = new Label { Text = "Mode:", Left = 20, Top = 20, Width = 60 };
        ComboBox comboModo = new ComboBox { Left = 90, Top = 18, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
        comboModo.Items.AddRange(new string[] { "Percentage (%)", "Fixed width (px)", "Fixed height (px)" });
        comboModo.SelectedIndex = 0;

        Label lblValor = new Label { Text = "Value:", Left = 20, Top = 55, Width = 60 };
        TextBox txtValor = new TextBox { Left = 90, Top = 52, Width = 180, Text = "100" };
        Button btnOk = new Button { Text = "Execute", Left = 90, Top = 95, Width = 180, DialogResult = DialogResult.OK };
        form.Controls.AddRange(new Control[] { lblModo, comboModo, lblValor, txtValor, btnOk });
        form.AcceptButton = btnOk;

        if (form.ShowDialog() == DialogResult.OK)
        {
            double valor;
            if (double.TryParse(txtValor.Text.Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out valor) && valor > 0)
            {
                int modo = comboModo.SelectedIndex;
                int processados = 0;
                List<string> errors = new List<string>();

                foreach (string arq in arquivos)
                {
                    try 
                    {
                        using (Image img = CarregarImagem(arq))
                        {
                            int finalW = img.Width;
                            int finalH = img.Height;

                            if (modo == 0)
                            {
                                double pct = valor / 100.0;
                                finalW = (int)(img.Width * pct);
                                finalH = (int)(img.Height * pct);
                            }
                            else if (modo == 1)
                            {
                                int targetW = (int)valor;
                                double ratio = (double)targetW / img.Width;
                                finalW = targetW;
                                finalH = (int)(img.Height * ratio);
                            }
                            else if (modo == 2)
                            {
                                int targetH = (int)valor;
                                double ratio = (double)targetH / img.Height;
                                finalW = (int)(img.Width * ratio);
                                finalH = targetH;
                            }

                            if (finalW < 1) finalW = 1;
                            if (finalH < 1) finalH = 1;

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
                                    
                                    string ext = Path.GetExtension(arq);
                                    string pasta = Path.GetDirectoryName(arq);
                                    string nomeSemExt = Path.GetFileNameWithoutExtension(arq);
                                    string novoNome = Path.Combine(pasta, string.Format("{0}_{1}x{2}{3}", nomeSemExt, finalW, finalH, ext));
                                    
                                    bool sucessoGravacao = false;
                                    if (ext.ToLower() == ".webp")
                                    {
                                        sucessoGravacao = SalvarComoWebP(bmp, novoNome, 80f);
                                    }
                                    else
                                    {
                                        ImageFormat format = img.RawFormat;
                                        string extLower = ext.ToLower();
                                        if (extLower == ".jpg" || extLower == ".jpeg" || extLower == ".jfif") format = ImageFormat.Jpeg;
                                        else if (extLower == ".png") format = ImageFormat.Png;
                                        else if (extLower == ".gif") format = ImageFormat.Gif;
                                        else if (extLower == ".bmp") format = ImageFormat.Bmp;

                                        bmp.Save(novoNome, format);
                                        sucessoGravacao = true;
                                    }

                                    if (sucessoGravacao)
                                    {
                                        File.Delete(arq);
                                        processados++;
                                    }
                                }
                            }
                        }
                    } 
                    catch (Exception ex)
                    {
                        errors.Add(Path.GetFileName(arq) + ": " + ex.Message);
                    }
                }
                MostrarResultadoLote("Resize", processados + " image(s) resized and originals deleted.", errors);
            }
        }
    }

    // Pixel Art: independent batch tool. PNG output, originals preserved.
    static void AbrirJanelaPixelArt(List<string> arquivos)
    {
        using (Form form = new Form {
            Text = "SAKI | Pixel Art - " + arquivos.Count + " image(s)",
            ClientSize = new Size(590, 494), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Segoe UI", 9f), AutoScaleMode = AutoScaleMode.Font
        })
        {
            Label lblMode = new Label { Text = "Mode:", Left = 16, Top = 20, Width = 110 };
            ComboBox mode = new ComboBox { Left = 130, Top = 16, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            mode.Items.AddRange(new string[] { "Convert to Pixel Art", "Upscale existing Pixel Art (Nearest Neighbor)", "Rotate Pixel Art" });
            mode.SelectedIndex = 0;
            Label lblSize = new Label { Text = "Longest side (px):", Left = 16, Top = 57, Width = 112 };
            NumericUpDown size = new NumericUpDown { Left = 130, Top = 53, Width = 105, Minimum = 8, Maximum = 512, Value = 96 };
            Label lblScale = new Label { Text = "Output scale:", Left = 267, Top = 57, Width = 110 };
            ComboBox scale = new ComboBox { Left = 380, Top = 53, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            scale.Items.AddRange(new string[] { "1x (native size)", "2x", "3x", "4x", "6x", "8x", "16x" });
            scale.SelectedIndex = 3;
            Label lblPalette = new Label { Text = "Color palette:", Left = 16, Top = 94, Width = 110 };
            ComboBox palette = new ComboBox { Left = 130, Top = 90, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
            palette.Items.AddRange(new string[] { "Original colors", "4 colors", "8 colors", "16 colors", "32 colors", "64 colors", "128 colors", "256 colors" });
            palette.SelectedIndex = 5;
            int[] colorLimits = { 0, 4, 8, 16, 32, 64, 128, 256 };
            Label lblDither = new Label { Text = "Dithering:", Left = 267, Top = 94, Width = 110 };
            ComboBox dither = new ComboBox { Left = 380, Top = 90, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            dither.Items.AddRange(new string[] { "None", "Floyd-Steinberg" });
            dither.SelectedIndex = 0;
            Label lblAngle = new Label { Text = "Angle (degrees):", Left = 16, Top = 131, Width = 110 };
            NumericUpDown angle = new NumericUpDown { Left = 130, Top = 127, Width = 130, Minimum = -180, Maximum = 180, Value = 45 };
            Label lblAlgorithm = new Label { Text = "Rotation:", Left = 267, Top = 131, Width = 110 };
            ComboBox algorithm = new ComboBox { Left = 380, Top = 127, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            algorithm.Items.AddRange(new string[] { "RotSprite (8x Scale2x)", "Nearest Neighbor" });
            algorithm.SelectedIndex = 0;
            Label lblStyle = new Label { Text = "Conversion:", Left = 16, Top = 166, Width = 110 };
            ComboBox style = new ComboBox { Left = 130, Top = 162, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            style.Items.AddRange(new string[] { "Crisp sprites (preserve dark outlines)", "Crisp colors (dominant color)", "Classic (bicubic)" });
            style.SelectedIndex = 0;
            Label lblBefore = new Label { Text = "Original (first selected image)", Left = 16, Top = 218, Width = 270 };
            Label lblAfter = new Label { Text = "Pixel Art preview", Left = 304, Top = 218, Width = 266 };
            PictureBox before = new PictureBox { Left = 16, Top = 239, Width = 270, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            PictureBox after = new PictureBox { Left = 304, Top = 239, Width = 266, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            Label info = new Label { Text = "New PNG files. Originals are kept.", Left = 16, Top = 397, Width = 558, Height = 52 };
            Button ok = new Button { Text = "Execute", Left = 462, Top = 454, Width = 108, Height = 29, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = "Cancel", Left = 346, Top = 454, Width = 108, Height = 29, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lblMode, mode, lblSize, size, lblScale, scale, lblPalette, palette, lblDither, dither, lblAngle, angle, lblAlgorithm, algorithm, lblStyle, style, lblBefore, lblAfter, before, after, info, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            int[] factors = { 1, 2, 3, 4, 6, 8, 16 };
            Image source = null;
            // A failed first preview does not prevent processing the rest of the batch.
            try { source = CarregarImagem(arquivos[0]); before.Image = PixelArtPreview(source, 268, 148, false); }
            catch (Exception ex) { lblBefore.Text = "Preview unavailable"; info.Text = ex.Message; }
            Action update = delegate {
                bool convert = mode.SelectedIndex == 0;
                bool rotate = mode.SelectedIndex == 2;
                angle.Enabled = lblAngle.Enabled = algorithm.Enabled = lblAlgorithm.Enabled = rotate;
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
                        PixelArtRotationDimensions(source.Width, source.Height, (int)angle.Value, algorithm.SelectedIndex == 0, factors[scale.SelectedIndex], out w, out h);
                    else
                        PixelArtDimensions(source, convert, (int)size.Value, factors[scale.SelectedIndex], out w, out h);
                    // Preview the low-resolution grid instead of allocating the full output.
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
                        : (convert && style.SelectedIndex != 2
                            ? "Hard pixel edges, binary transparency. Try 64-128 px, 32-64 colors, no dithering. Originals are kept."
                            : "New PNG files. Originals are kept.");
                    ok.Enabled = true;
                } catch (Exception ex) { lblAfter.Text = "Preview unavailable"; info.Text = ex.Message; ok.Enabled = false; }
            };
            // Rotation starts at native size; restore the previous resize scale on exit.
            int previousMode = mode.SelectedIndex, previousScale = scale.SelectedIndex;
            mode.SelectedIndexChanged += delegate {
                int nextMode = mode.SelectedIndex;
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
            scale.SelectedIndexChanged += delegate { update(); };
            size.ValueChanged += delegate { update(); };
            palette.SelectedIndexChanged += delegate { update(); };
            style.SelectedIndexChanged += delegate { update(); };
            dither.SelectedIndexChanged += delegate { update(); };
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
                try {
                    using (Image img = CarregarImagem(arq))
                    {
                        int w, h;
                        if (rotateMode)
                            PixelArtRotationDimensions(img.Width, img.Height, rotationAngle, useRotSprite, factor, out w, out h);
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
                                string dest = stem + ".png";
                                int n = 2;
                                while (File.Exists(dest)) dest = stem + "_" + (n++) + ".png";
                                // CreateNew prevents overwriting even if another process creates this name.
                                bool created = false;
                                try {
                                    using (FileStream output = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                                    { created = true; result.Save(output, ImageFormat.Png); }
                                } catch (Exception saveError) {
                                    if (created) {
                                        try { File.Delete(dest); }
                                        catch (Exception cleanupError) {
                                            throw new IOException("Save failed: " + saveError.Message + "; could not remove partial file " + dest + ": " + cleanupError.Message, saveError);
                                        }
                                    }
                                    throw;
                                }
                            }
                        }
                        count++;
                    }
                } catch (Exception ex) { errors.Add(Path.GetFileName(arq) + ": " + ex.Message); }
            }
            string message = count + " Pixel Art PNG file(s) created. Originals kept.";
            if (errors.Count > 0) message += "\n\nErrors (" + errors.Count + "):\n" + string.Join("\n", errors.GetRange(0, Math.Min(5, errors.Count)).ToArray());
            MessageBox.Show(message, "SAKI | Pixel Art", MessageBoxButtons.OK, errors.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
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

    // One pipeline for both the preview and batch export. Legacy mode remains available.
    static Bitmap PixelArtBuildGrid(Image img, bool convert, int longest, int style, int colors, bool dither)
    {
        int w, h;
        PixelArtBaseSize(img, convert, longest, out w, out h);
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
            int samples = sx * sy;
            int[][] rows = new int[sy][];
            for (int j = 0; j < sy; j++) rows[j] = new int[sw];
            int[] xs = new int[w * sx];
            for (int x = 0; x < w; x++)
                for (int k = 0; k < sx; k++)
                    xs[x * sx + k] = Math.Min(sw - 1, (int)(((long)(2 * (x * sx + k) + 1) * sw) / (2L * w * sx)));
            int[] output = new int[checked(w * h)];
            int[] counts = new int[samples], rs = new int[samples], gs = new int[samples], bs = new int[samples];
            int[] sampleColors = new int[samples], sampleClusters = new int[samples];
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
                        if (visible * 2 < samples || visible == 0) continue;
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
                        // Choose an actual sample close to the selected cluster mean.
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
                        output[y * w + x] = bestPixel | unchecked((int)0xFF000000);
                    }
                }
            }
            finally { source.UnlockBits(data); }
            return PixelArtWriteArgb(output, w, h);
        }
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

    // RotSprite-style rotation: Scale2x three times, then inverse nearest-neighbor
    // sampling at native resolution. This is an independent exact-color variant;
    // it does not implement Xenowhirl's optional subpixel offset search.
    static void PixelArtRotationGeometry(int width, int height, int angle,
        out int w, out int h, out double cos, out double sin)
    {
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

    static void PixelArtRotationDimensions(int width, int height, int angle,
        bool rotSprite, int factor, out int w, out int h)
    {
        double cos, sin;
        PixelArtRotationGeometry(width, height, angle, out w, out h, out cos, out sin);
        // Three Scale2x passes require 64 times the native pixel count.
        // Cap the largest working array at 64 MiB; no silent quality fallback.
        if (rotSprite && angle % 90 != 0 && (long)width * height > 262144L)
            throw new InvalidOperationException("RotSprite: maximum 262,144 source pixels for non-right-angle rotation. Use a smaller sprite or Nearest Neighbor.");
        long finalW = (long)w * factor, finalH = (long)h * factor;
        if (finalW > 16384 || finalH > 16384 || finalW * finalH > 40000000L)
            throw new InvalidOperationException("Output too large. Choose a smaller scale (max. 40 megapixels).");
        w = (int)finalW; h = (int)finalH;
    }

    // Read/write ARGB rows rather than using GetPixel/SetPixel for millions of pixels.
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
        PixelArtRotationDimensions(source.Width, source.Height, angle, rotSprite, 1, out w, out h);
        double cos, sin;
        PixelArtRotationGeometry(source.Width, source.Height, angle, out w, out h, out cos, out sin);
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
            // Snap each median-cut center to an actual color from its own box.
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
    static void PixelArtDiffuse(Color[] pixels, int width, int height, int x, int y,
        double[] er, double[] eg, double[] eb, double r, double g, double b, double weight)
    {
        if (x < 0 || x >= width || y < 0 || y >= height) return;
        int i = y * width + x;
        if (pixels[i].A == 0) return;
        er[i] += r * weight; eg[i] += g * weight; eb[i] += b * weight;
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
        // Already within the selected palette: preserve pixels exactly.
        if (histogram.Count <= limit) return;
        List<Color> palette = PixelArtMakePalette(histogram, limit, crisp);
        double[] er = dither ? new double[length] : null;
        double[] eg = dither ? new double[length] : null;
        double[] eb = dither ? new double[length] : null;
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
                PixelArtDiffuse(pixels, width, height, x + 1, y, er, eg, eb, dr, dg, db, 7.0 / 16.0);
                PixelArtDiffuse(pixels, width, height, x - 1, y + 1, er, eg, eb, dr, dg, db, 3.0 / 16.0);
                PixelArtDiffuse(pixels, width, height, x, y + 1, er, eg, eb, dr, dg, db, 5.0 / 16.0);
                PixelArtDiffuse(pixels, width, height, x + 1, y + 1, er, eg, eb, dr, dg, db, 1.0 / 16.0);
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

    // ASCII Art: conversao de imagens para texto, sem alterar os originais.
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
                try
                {
                    using (Image img = CarregarImagem(arq))
                    {
                        string arte = ConverterImagemParaASCII(img, colunas, inverter);
                        string pasta = Path.GetDirectoryName(arq);
                        string nome = Path.GetFileNameWithoutExtension(arq);
                        string destinoBase = Path.Combine(pasta, nome + "_ASCII");
                        string destino = destinoBase + ".txt";
                        int copia = 2;
                        while (File.Exists(destino))
                            destino = destinoBase + "_" + (copia++) + ".txt";
                        File.WriteAllText(destino, arte, new UTF8Encoding(false));
                        processados++;
                    }
                }
                catch (Exception ex)
                {
                    falhas.Add(Path.GetFileName(arq) + ": " + ex.Message);
                }
            }
            string mensagem = processados + " ASCII Art file(s) created. Originals kept.";
            if (falhas.Count > 0)
            {
                int exibidas = Math.Min(falhas.Count, 5);
                mensagem += "\n\nErrors (" + falhas.Count + "):\n" +
                    string.Join("\n", falhas.GetRange(0, exibidas).ToArray());
            }
            MessageBox.Show(mensagem, "SAKI | ASCII Art",
                MessageBoxButtons.OK,
                falhas.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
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

    static void MostrarResultadoLote(string operation, string message, List<string> errors)
    {
        if (errors.Count > 0)
        {
            message += "\n\nErrors (" + errors.Count + "):\n" + string.Join("\n", errors.GetRange(0, Math.Min(10, errors.Count)).ToArray());
            if (errors.Count > 10) message += "\nAdditional errors: " + (errors.Count - 10);
        }
        MessageBox.Show(message, "SAKI | " + operation, MessageBoxButtons.OK,
            errors.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    static void ProcessarRotacao(List<string> arquivos)
    {
        int completed = 0;
        List<string> errors = new List<string>();
        foreach (var arq in arquivos)
        {
            try 
            {
                using (Image img = CarregarImagem(arq))
                {
                    img.RotateFlip(RotateFlipType.Rotate90FlipNone);
                    if (Path.GetExtension(arq).ToLower() == ".webp")
                    {
                        SalvarComoWebP(img, arq, 80f);
                    }
                    else
                    {
                        img.Save(arq, img.RawFormat);
                    }
                }
                completed++;
            } 
            catch (Exception ex)
            {
                errors.Add(Path.GetFileName(arq) + ": " + ex.Message);
            }
        }
        if (errors.Count > 0) MostrarResultadoLote("Rotate", completed + " image(s) rotated.", errors);
    }

    static void AbrirJanelaRenomear(List<string> arquivos)
    {
        Form form = new Form { Text = "Rename " + arquivos.Count + " files", Width = 350, Height = 140, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };
        Label lblPattern = new Label { Text = "New Base Name:", Left = 20, Top = 20, Width = 180 };
        TextBox txtBase = new TextBox { Left = 20, Top = 45, Width = 290, Text = "Photo" };
        Button btnOk = new Button { Text = "Renomear Todos", Left = 170, Top = 80, Width = 140, DialogResult = DialogResult.OK };

        form.Controls.AddRange(new Control[] { lblPattern, txtBase, btnOk });
        form.AcceptButton = btnOk;

        if (form.ShowDialog() == DialogResult.OK)
        {
            string baseName = txtBase.Text.Trim();
            if (string.IsNullOrEmpty(baseName)) baseName = "Imagem";

            List<string> tempPaths = new List<string>();
            List<string> finalPaths = new List<string>();
            int num = 1;

            foreach (string arq in arquivos)
            {
                string dir = Path.GetDirectoryName(arq);
                string ext = Path.GetExtension(arq);
                
                string tempPath = Path.Combine(dir, Guid.NewGuid().ToString() + ext);
                File.Move(arq, tempPath); 
                
                string finalName = string.Format("{0} {1:D2}{2}", baseName, num, ext); 
                string finalPath = Path.Combine(dir, finalName);
                
                tempPaths.Add(tempPath);
                finalPaths.Add(finalPath);
                num++;
            }

            int processados = 0;
            for (int i = 0; i < tempPaths.Count; i++)
            {
                string target = finalPaths[i];
                while (File.Exists(target)) 
                {
                    target = target.Replace(Path.GetExtension(target), "_copia" + Path.GetExtension(target));
                }
                File.Move(tempPaths[i], target);
                processados++;
            }

            MessageBox.Show(processados + " Files successfully renamed!", "Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    static void DesinstalarCaniveteLocal()
    {
        List<string> errors = new List<string>();
        foreach (string ext in extensoes)
        {
            string path = string.Format(baseMenuPath, ext);
            try { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
            catch (Exception ex) { errors.Add(ext + ": " + ex.Message); }
        }
        try
        {
            using (RegistryKey expKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer", true))
            {
                if (expKey != null) expKey.DeleteValue("MultipleInvokePromptMinimum", false);
            }
        }
        catch (Exception ex) { errors.Add("Explorer setting: " + ex.Message); }

        try { Registry.CurrentUser.DeleteSubKeyTree(string.Format(baseMenuPath, "pdf"), false); }
        catch (Exception ex) { errors.Add("PDF menu: " + ex.Message); }
        // Retain uninstall entry if removal was incomplete, so the user can retry.
        if (errors.Count == 0)
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(registryUninstallPath, false); }
            catch (Exception ex) { errors.Add("Uninstall entry: " + ex.Message); }
        }
        MostrarResultadoLote("Uninstall", errors.Count == 0 ? "SAKI removed from the current user." : "Uninstallation incomplete. Retry after resolving the errors.", errors);
    }
}

// Classe dedicada para gerenciar a janela sem menus e atalhos de navegação nativos por Setas e Tela Cheia (F)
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

        AtualizarImagem();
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

// Independent collage editor. Uses only the existing WinForms/GDI+ references.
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
            // Center the incomplete final row rather than leaving empty slots on one side.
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
                for (int i = 0; i < entries.Count; i++)
                {
                    Entry entry = entries[i]; Rectangle cell = cells[i];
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
            finally {
                UseWaitCursor = false;
                if (created) {
                    try { File.Delete(temp); }
                    catch (Exception ex) { MessageBox.Show(this, "Could not remove temporary file: " + temp + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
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
