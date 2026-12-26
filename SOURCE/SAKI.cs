#if SAKI_CHOOSER
// The build script uses these exit codes to select the language and installer action.
using System;
using System.Drawing;
using System.Windows.Forms;

internal static class SakiLanguageDialog
{
    [STAThread]
    private static int Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new Form())
        using (var normal = new Font("Segoe UI", 9F))
        using (var title = new Font("Segoe UI", 14F, FontStyle.Bold))
        using (var buttons = new Font("Segoe UI", 10F, FontStyle.Bold))
        {
            Color accent = Color.FromArgb(183, 0, 88);
            form.Text = "SAKI | Absolute CINEMA!   •   Language / Idioma";
            form.StartPosition = FormStartPosition.CenterScreen;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.MaximizeBox = form.MinimizeBox = form.ShowIcon = false;
            form.BackColor = Color.White;
            form.Font = normal;
            form.AutoScaleDimensions = new SizeF(96F, 96F);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.ClientSize = new Size(470, 216);
            var heading = new Label {
                Text = "Choose a language for SAKI", ForeColor = accent,
                Font = title, Bounds = new Rectangle(19, 17, 440, 33)
            };
            var translation = new Label {
                Text = "Escolha o idioma do SAKI",
                ForeColor = Color.FromArgb(66, 52, 60), Bounds = new Rectangle(22, 53, 429, 24)
            };
            var en = new Button {
                Text = "&English", Font = buttons, TabIndex = 0, DialogResult = DialogResult.No,
                Bounds = new Rectangle(23, 91, 204, 46), FlatStyle = FlatStyle.Flat,
                BackColor = accent, ForeColor = Color.White
            };
            en.FlatAppearance.BorderSize = 0;
            var pt = new Button {
                Text = "&Português (Brasil)", Font = buttons, TabIndex = 1, DialogResult = DialogResult.Yes,
                Bounds = new Rectangle(243, 91, 204, 46), FlatStyle = FlatStyle.Flat,
                ForeColor = accent, BackColor = Color.White
            };
            var install = new CheckBox {
                Text = "&Open installer / Abrir instalador", Checked = true, TabIndex = 2,
                Bounds = new Rectangle(24, 162, 272, 32)
            };
            var cancel = new Button {
                Text = "Cancel / Cancelar", TabIndex = 3, DialogResult = DialogResult.Cancel,
                Bounds = new Rectangle(306, 162, 141, 32)
            };
            form.Controls.AddRange(new Control[] {heading, translation, en, pt, install, cancel});
            form.AcceptButton = en;
            form.ActiveControl = en;
            form.CancelButton = cancel;
            DialogResult answer = form.ShowDialog();
            return Choice(answer, install.Checked);
        }
    }

    internal static int Choice(DialogResult result, bool install)
    {
        if (result == DialogResult.Yes) return install ? 10 : 11;
        if (result == DialogResult.No) return install ? 20 : 21;
        return 0;
    }
}
#else
using System;
using Microsoft.Win32;
using ComData = System.Runtime.InteropServices.ComTypes.IDataObject;
using ComTypes = System.Runtime.InteropServices.ComTypes;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

#region Startup and Explorer commands

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Thread.CurrentThread.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(SakiText.Culture);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Application.AddMessageFilter(new SakiEscapeFilter());
        if (args.Length > 0)
        {
            ProcessarComando(args);
            return;
        }

        SakiInstaller.ExecutarInstalador();
    }

    static void ProcessarComando(string[] args)
    {
        string acao = args[0];
        if (acao == "-session" || SakiWorkspace.IsSessionFile(acao))
        {
            int index=acao=="-session"?1:0;
            if(args.Length!=index+1){MessageBox.Show(SakiText.OpenOneSession,"SAKI");return;}
            try{OpenSessionFile(args[index]);}
            catch(Exception ex){MessageBox.Show(SakiText.BatchOperationFailed+ex.Message,"SAKI",MessageBoxButtons.OK,MessageBoxIcon.Error);}
            return;
        }
        if (acao == "-shell" && args.Length >= 2)
        {
            AbrirSelecao(args[1], true);
            return;
        }
        if (acao == "-photoedit" && args.Length == 1)
        {
            if(SakiWorkspace.HasLast()){
                var choice=MessageBox.Show(SakiText.AskLast,"SAKI | Absolute CINEMA!",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(choice==DialogResult.Cancel)return;
                if(choice==DialogResult.Yes){
                    try{
                        var session=SakiWorkspace.Read(new List<SakiCube>());
                        if(session.Missing>0&&MessageBox.Show(String.Format(SakiText.MissingPhotos,session.Missing),"SAKI",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                        SakiExport.AbrirJanelaEdicaoFotos(session.Files,session);return;
                    }catch(Exception ex){MessageBox.Show(ex.Message,"SAKI");}
                }
            }
            AbrirSelecao(acao, false);
            return;
        }
        if (acao == "-uninstall") { SakiExplorer.DesinstalarCaniveteLocal(); return; }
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
                    MessageBox.Show(SakiText.PdfiumDllWasNotFoundPut,
                        "PDFium", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (BadImageFormatException)
                {
                    MessageBox.Show(SakiText.IncompatiblePdfiumDllTheApplicationAnd,
                        "PDFium", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(SakiText.CouldNotOpenPdf + ex.Message,
                        SakiText.PdfView, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            return;
        }

        switch (acao)
        {
            case "-view": case "-convert": case "-resize": case "-resizeai":
            case "-asciiart": case "-pixelart": case "-collage": case "-photoedit": case "-rotate": case "-rename": case "-colorize":
                SakiBatchQueue.ExecutarFilaLote(acao, args, ExecutarLote);
                break;
        }
    }

    static void AbrirSelecao(string acao, bool explorer)
    {
        try
        {
            List<string> files = explorer ? SakiShellSelection.Receive(acao) : EscolherFotos(acao=="-photoedit");
            if (files == null || files.Count == 0) return;
            if(!explorer&&acao=="-photoedit"&&files.Exists(SakiWorkspace.IsSessionFile)){
                if(files.Count!=1){MessageBox.Show(SakiText.OpenOneSession,"SAKI");return;}
                OpenSessionFile(files[0]);return;
            }
            if (acao == "-about") MostrarSobre();
            else ExecutarLote(acao, files);
        }
        catch (Exception ex)
        {
            MessageBox.Show(SakiText.BatchOperationFailed + ex.Message, "SAKI | " + acao,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    static void OpenSessionFile(string path)
    {
        if(!SakiWorkspace.IsSessionFile(path))throw new InvalidDataException(SakiText.OpenOneSession);
        path=Path.GetFullPath(path);
        var session=SakiWorkspace.ReadNamed(path,new List<SakiCube>());
        if(session.Missing>0&&MessageBox.Show(String.Format(SakiText.MissingPhotos,session.Missing),"SAKI",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        SakiWorkspace.Remember(path);
        SakiExport.AbrirJanelaEdicaoFotos(session.Files,session);
    }

    static List<string> EscolherFotos(bool sessions=false)
    {
        var formats = new List<string>(SakiImageIO.Extensions);
        formats.AddRange(SakiRaw.Extensions);
        using (var dialog = new OpenFileDialog {
            Title = "SAKI | Absolute CINEMA!", Multiselect = true, CheckFileExists = true,
            Filter = "SAKI|*." + string.Join(";*.", formats.ToArray())+(sessions?"|"+SakiText.SessionFileFilter:""), RestoreDirectory = true
        })
            return dialog.ShowDialog() == DialogResult.OK ? new List<string>(dialog.FileNames) : null;
    }

    static void DiagnosticarRaw(string[] args)
    {
        if(args.Length<2){MessageBox.Show(SakiText.UsageSakiExeRawcheckPhotoDng,SakiText.SakiRawCheck);return;}
        try{
            SakiRawFrame frame=SakiRaw.Decode(args[1]);var values=new HashSet<ushort>();
            int step=Math.Max(1,frame.Pixels.Length/1000000);
            for(int i=0;i<frame.Pixels.Length;i+=step)values.Add(SakiRawFrame.Word(frame.Pixels[i]));
            MessageBox.Show(SakiText.LibrawRgb16DecodedSuccessfully+frame.Width+" x "+frame.Height+SakiText.RawSampleValues+values.Count+SakiText.NoFilesWritten,SakiText.SakiRawCheck);
        }catch(Exception ex){MessageBox.Show(ex.GetType().Name+": "+ex.Message,SakiText.SakiRawCheck,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }

    static void ExecutarLote(string acao, List<string> arquivos)
    {
        if(acao!="-view"&&acao!="-convert"&&acao!="-photoedit"&&acao!="-colorize"&&arquivos.Exists(SakiRaw.IsRaw)){
            MessageBox.Show(SakiText.RawOriginalsAreProtectedUseAbsolute,"SAKI | RAW",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
        }
        switch (acao)
        {
            case "-view": ExecutarVisualizador(arquivos); break;
            case "-convert": SakiConverter.ExecutarJanelaConversao(arquivos); break;
            case "-resize": SakiResize.AbrirJanelaRedimensionar(arquivos); break;
            case "-resizeai": SakiResize.AbrirJanelaRedimensionarIA(arquivos); break;
            case "-asciiart": SakiAsciiArt.AbrirJanelaASCIIArt(arquivos); break;
            case "-pixelart": SakiPixelArt.AbrirJanelaPixelArt(arquivos); break;
            case "-collage": using (SakiCollageForm collage = new SakiCollageForm(arquivos)) { collage.ShowDialog(); } break;
            case "-photoedit": case "-colorize": SakiExport.AbrirJanelaEdicaoFotos(arquivos); break;
            case "-rotate": SakiFileTools.ProcessarRotacao(arquivos); break;
            case "-rename": SakiFileTools.AbrirJanelaRenomear(arquivos); break;
        }
    }

    static void ExecutarVisualizador(List<string> arquivos)
    {
        if (arquivos.Count > 1)
        {
            using (var selected = new VisualizadorForm(arquivos, 0)) Application.Run(selected);
            return;
        }
        string arquivoInicial = arquivos[0];
        string pasta = Path.GetDirectoryName(arquivoInicial);
        List<string> imagensDaPasta = new List<string>();

        try
        {
            HashSet<string> formatos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string ext in SakiImageIO.Extensions) formatos.Add("." + ext);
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
            SakiText.CreatedAndDevelopedByBrunoMaia +
            SakiText.LicenceFreeSoftwareUnderGpl3 +
            "https://BrunoMaiaGiordano/simpleandstupidprojects", 
            SakiText.AboutTheSakiSwissArmyKnife, 
            MessageBoxButtons.OK, 
            MessageBoxIcon.Information
        );
    }
}

sealed class SakiEscapeFilter : IMessageFilter
{
    internal static bool IsEscape(Message message)
    {
        const int KeyDown = 0x0100;
        return message.Msg == KeyDown && message.WParam == (IntPtr)Keys.Escape;
    }

    public bool PreFilterMessage(ref Message message)
    {
        if (!IsEscape(message) || Control.ModifierKeys != Keys.None) return false;
        Control focus = Control.FromChildHandle(message.HWnd);
        if (focus == null || focus is ToolStripDropDown) return false;
        Form window = focus.FindForm();
        if (window == null || window.IsDisposed || !window.Visible || !window.Enabled) return false;

        if ((message.LParam.ToInt64() & (1L << 30)) != 0) return true;
        ComboBox combo = focus as ComboBox ?? window.ActiveControl as ComboBox;
        if (combo != null && combo.DroppedDown) { combo.DroppedDown = false; return true; }
        if (window is SakiPhotoEditorForm) return true;
        window.Close();
        return true;
    }
}

class SakiWindow : Form
{
    static readonly Icon ApplicationIcon = LoadApplicationIcon();

    internal SakiWindow()
    {
        if (ApplicationIcon != null) Icon = ApplicationIcon;
    }

    // Restore only on first display. Later minimization belongs to the user.
    internal void PresentWindow()
    {
        if(!TopLevel||Disposing||IsDisposed||!Visible)return;
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        bool pinned=TopMost;
        try{
            if(!pinned)TopMost=true;
            BringToFront();Activate();
        }finally{if(!pinned&&!IsDisposed)TopMost=false;}
    }
    protected override void OnShown(EventArgs e)
    {
        PresentWindow();
        base.OnShown(e);
    }

    static Icon LoadApplicationIcon()
    {
        try { return System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.TraceWarning(SakiText.WindowIcon + ex.Message);
            return null;
        }
    }
}

#endregion

#region Installer and shell registration

internal static class SakiDesktopShortcut
{
    const string Title="Absolute CINEMA!";
    const string Args="-photoedit";
    static string LinkPath()
    {
        string folder=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(String.IsNullOrEmpty(folder)||!Directory.Exists(folder))throw new DirectoryNotFoundException("Desktop");
        return Path.Combine(folder,Title+".lnk");
    }
    static string IconPath()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SAKI","AbsoluteCinema.ico");
    }
    // The existing 600 x 319 embedded logo has the illustration on the left.
    internal static Bitmap Artwork(Bitmap logo)
    {
        int width=(int)Math.Round(logo.Width*300.0/600);
        var square=new Bitmap(logo.Height,logo.Height,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(square)){
            g.Clear(Color.Black);
            int left=(square.Width-width)/2;
            for(int y=0;y<logo.Height;y++)for(int x=0;x<width;x++){
                Color c=logo.GetPixel(x,y);
                int v=c.A*(255-c.R)/255;
                if(left+x>=0&&left+x<square.Width)square.SetPixel(left+x,y,Color.FromArgb(v,v,v));
            }
        }
        return square;
    }
    internal static void WriteIcon(BinaryWriter writer,Bitmap source)
    {
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        var frames=new List<byte[]>();
        int offset=6+sizes.Length*16;
        writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
        foreach(int size in sizes){
            using(var image=new Bitmap(size,size,PixelFormat.Format32bppArgb))
            using(var stream=new MemoryStream()){
                using(var g=Graphics.FromImage(image)){
                    g.Clear(Color.Black);
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    int margin=Math.Max(1,size/20);
                    g.DrawImage(source,new Rectangle(margin,margin,size-2*margin,size-2*margin),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
                }
                image.Save(stream,ImageFormat.Png);
                byte[] frame=stream.ToArray();frames.Add(frame);
                byte dim=(byte)(size==256?0:size);
                writer.Write(dim);writer.Write(dim);writer.Write((ushort)0);
                writer.Write((ushort)1);writer.Write((ushort)32);
                writer.Write(frame.Length);writer.Write(offset);offset+=frame.Length;
            }
        }
        foreach(byte[] frame in frames)writer.Write(frame);
    }
    internal static string EnsureIcon()
    {
        string path=IconPath();
        using(var logo=SakiCinemaLogo.Create())
        using(var square=Artwork(logo))
            SakiWorkspace.Write(path,delegate(BinaryWriter w){WriteIcon(w,square);});
        return path;
    }
    static object Invoke(object obj,string name,BindingFlags flags,params object[] args)
    {
        return obj.GetType().InvokeMember(name,flags,null,obj,args);
    }
    static void Manage(bool remove)
    {
        string path=LinkPath(),icon=IconPath();
        if(remove&&!File.Exists(path))return;
        object shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=Invoke(shell,"CreateShortcut",BindingFlags.InvokeMethod,path);
            if(File.Exists(path)){
                string target=(string)Invoke(link,"TargetPath",BindingFlags.GetProperty);
                string args=(string)Invoke(link,"Arguments",BindingFlags.GetProperty);
                string location=(string)Invoke(link,"IconLocation",BindingFlags.GetProperty);
                if(!String.Equals(target,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)||
                    args!=Args||!String.Equals(IconFile(location),icon,StringComparison.OrdinalIgnoreCase)){
                    if(remove)return;
                    throw new IOException(SakiText.ShortcutExists+" "+path);
                }
            }
            if(remove){File.Delete(path);return;}
            if(!File.Exists(icon))EnsureIcon();
            Invoke(link,"TargetPath",BindingFlags.SetProperty,Application.ExecutablePath);
            Invoke(link,"Arguments",BindingFlags.SetProperty,Args);
            Invoke(link,"WorkingDirectory",BindingFlags.SetProperty,Application.StartupPath);
            Invoke(link,"WindowStyle",BindingFlags.SetProperty,1);
            Invoke(link,"IconLocation",BindingFlags.SetProperty,icon+",0");
            Invoke(link,"Description",BindingFlags.SetProperty,Title);
            Invoke(link,"Save",BindingFlags.InvokeMethod);
            if(!File.Exists(path))throw new IOException(path);
        }finally{
            if(link!=null&&Marshal.IsComObject(link))Marshal.ReleaseComObject(link);
            if(shell!=null&&Marshal.IsComObject(shell))Marshal.ReleaseComObject(shell);
        }
    }
    static string IconFile(string location)
    {
        int comma=location.LastIndexOf(',');
        return (comma<0?location:location.Substring(0,comma)).Trim().Trim('"');
    }
    internal static void Offer()
    {
        if(MessageBox.Show(SakiText.AskShortcut,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        try{Manage(false);}
        catch(Exception ex){MessageBox.Show(SakiText.ShortcutFailed+"\n"+ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    internal static void Remove(List<string> errors)
    {
        try{Manage(true);}catch(Exception ex){errors.Add(Title+" - "+ex.Message);}
    }
}

internal static class SakiInstaller
{
    internal static void ExecutarInstalador()
    {
        string exePath = Application.ExecutablePath;

        List<string> avisosInstalacao = new List<string>();
        Form installForm = new SakiWindow {
            Text = SakiText.SakiLocalInstaller,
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
        catch (Exception ex) { avisosInstalacao.Add(SakiText.InstallerIcon + ex.Message); }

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
        } catch (Exception ex) { avisosInstalacao.Add(SakiText.InstallerArtwork + ex.Message); }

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
            Text = SakiText.ProductName, Left = 269, Top = 86,
            Width = 388, Height = 24,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(85, 26, 47)
        };
        Label tagline = new Label {
            Text = SakiText.InstallerTagline, Left = 269, Top = 111,
            Width = 390, Height = 40,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Color.FromArgb(92, 78, 90)
        };
        Label prompt = new Label {
            Text = SakiText.InstallSakiForTheCurrentWindows, Left = 268, Top = 155,
            Width = 392, Height = 40,
            Font = new Font("Segoe UI", 10f), ForeColor = Color.FromArgb(40, 35, 40)
        };
        Label scope = new Label {
            Text = SakiText.InstallScope,
            Left = 269, Top = 198, Width = 390, Height = 52,
            ForeColor = Color.FromArgb(100, 91, 100)
        };
        Label author = new Label {
            Text = SakiText.CreatedByBrunoMaiaGiordano, Left = 269, Top = 324,
            Width = 375, Height = 22, ForeColor = Color.FromArgb(110, 104, 110),
            Font = new Font("Segoe UI", 8f)
        };
        Button btnInstall = new Button {
            Text = SakiText.Install, Left = 382, Top = 264, Width = 129, Height = 39,
            BackColor = Color.FromArgb(192, 30, 83), ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.Yes
        };
        btnInstall.FlatAppearance.BorderSize = 0;
        Button btnCancel = new Button {
            Text = SakiText.Cancel, Left = 525, Top = 264, Width = 129, Height = 39,
            DialogResult = DialogResult.No
        };
        installForm.Controls.AddRange(new Control[] {
            artwork, heading, subtitle, tagline, prompt, scope, author, btnInstall, btnCancel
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
                SakiExplorer.InstalarCaniveteLocal(avisosInstalacao);
                SakiBatchUI.MostrarRelatorioLote(SakiText.SakiInstallation, avisosInstalacao.Count == 0
                    ? SakiText.InstallationSuccess
                    : SakiText.InstallationCompletedWithWarningsReviewThe, avisosInstalacao);
                SakiDesktopShortcut.Offer();
            }
            catch (Exception ex)
            {
                avisosInstalacao.Add(SakiText.InstallationError + ex.Message);
                SakiBatchUI.MostrarRelatorioLote(SakiText.SakiInstallation, SakiText.InstallationFailedAndMayBeIncomplete, avisosInstalacao);
            }
        }
    }
}

internal static class SakiExplorer
{
    const string baseMenuPath = @"Software\Classes\SystemFileAssociations\.{0}\Shell\CaniveteImagens";

    const string registryUninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CaniveteSuicoImagens";

    const string SessionProgId="SAKI.AbsoluteCinema.Session";
    const string ClassesPath=@"Software\Classes\";

    const int SHCNE_ASSOCCHANGED = 0x08000000;
    const uint SHCNF_IDLIST = 0;

    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    static string IconeDoMenu(string exePath)
    {
        string pasta = Path.GetDirectoryName(exePath);
        string icone = Path.Combine(pasta, "icon.ico");
        if (!File.Exists(icone)) icone = Path.Combine(pasta, "Resources", "icon.ico");
        if (!File.Exists(icone)) icone = exePath;
        return "\"" + icone + "\",0";
    }

    static void ConfigurarMenuPrincipal(RegistryKey key, string icone, bool pdf = false)
    {
        key.SetValue("MUIVerb", SakiText.ProductName);
        key.SetValue("SubCommands", "");
        if (!pdf) key.SetValue("MultiSelectModel", "Player");
        key.SetValue("Icon", icone, RegistryValueKind.String);
    }

    internal static void InstalarCaniveteLocal(List<string> avisos)
    {
        string exePath = Application.ExecutablePath;
        string icone = IconeDoMenu(exePath);

        SakiShellSelection.Register(exePath);
        string sessionIcon=icone;
        try{sessionIcon="\""+SakiDesktopShortcut.EnsureIcon()+"\",0";}
        catch(Exception ex){avisos.Add(SakiText.InstallerIcon+ex.Message);}
        try{RegisterSessionFile(exePath,sessionIcon);}
        catch(Exception ex){avisos.Add(SakiText.SessionFileType+": "+ex.Message);}

        foreach (string ext in SakiImageIO.Extensions)
        {
            string path = string.Format(baseMenuPath, ext);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(path))
            {
                ConfigurarMenuPrincipal(key, icone);

                using (RegistryKey shellKey = key.CreateSubKey("shell"))
                {
                    foreach (string legacy in new string[] { "0_View", "1_Converter", "2_Redimensionar", "2a_ResizeAI", "2b_ASCIIArt", "2c_PixelArt", "2d_Collage", "2e_PhotoEditor", "3_Rotacionar", "4_Renomear", "5_Sobre", "09a_Colorize", "09b_Metadata" })
                    {
                        try { shellKey.DeleteSubKeyTree(legacy, false); }
                        catch (Exception ex) { avisos.Add(SakiText.LegacyMenu + legacy + ": " + ex.Message); }
                    }
                    ConfigurarItemMenu(shellKey, "00_PhotoEditor", "🙌 Absolute CINEMA!", "-photoedit", avisos);
                    ConfigurarItemMenu(shellKey, "01_View", SakiText.ViewSlideshow, "-view", avisos);
                    ConfigurarItemMenu(shellKey, "02_Converter", SakiText.ConvertMenu, "-convert", avisos);
                    ConfigurarItemMenu(shellKey, "03_RestoreAI", "(<o>) Restore with AI", "-resizeai", avisos);
                    ConfigurarItemMenu(shellKey, "04_Rename", SakiText.BatchRename, "-rename", avisos);
                    ConfigurarItemMenu(shellKey, "05_Collage", SakiText.CreateCollage, "-collage", avisos);
                    ConfigurarItemMenu(shellKey, "06_PixelArt", "🫀 Pixel Art", "-pixelart", avisos);
                    ConfigurarItemMenu(shellKey, "07_Resize", SakiText.ResizeForWeb, "-resize", avisos);
                    ConfigurarItemMenu(shellKey, "08_Rotate", SakiText.Rotate, "-rotate", avisos);
                    ConfigurarItemMenu(shellKey, "09_ASCII", SakiText.CreateAsciiArt, "-asciiart", avisos);
                    ConfigurarItemMenu(shellKey, "10_About", SakiText.About, "-about", avisos);
                }
            }
        }

        InstalarMenuRaw(icone, avisos);
        using (RegistryKey pdfKey = Registry.CurrentUser.CreateSubKey(string.Format(baseMenuPath, "pdf")))
        {
            ConfigurarMenuPrincipal(pdfKey, icone, true);
            using (RegistryKey pdfShell = pdfKey.CreateSubKey("shell"))
            {
                using (RegistryKey item = pdfShell.CreateSubKey("0_PdfView"))
                using (RegistryKey command = item.CreateSubKey("command"))
                {
                    item.SetValue("MUIVerb", SakiText.PdfView);
                    item.DeleteValue("Icon", false);
                    command.SetValue("", string.Format("\"{0}\" -pdfview \"%1\"", exePath));
                }
            }
        }

        using (RegistryKey uninstallKey = Registry.CurrentUser.CreateSubKey(registryUninstallPath))
        {
            uninstallKey.SetValue("DisplayName", SakiText.ProductName);
            uninstallKey.SetValue("UninstallString", string.Format("\"{0}\" -uninstall", exePath));
            uninstallKey.SetValue("DisplayIcon", exePath);
        }

        SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
    }

    internal static void RegisterSessionFile(string exePath,string icon)
    {
        using(var kind=Registry.CurrentUser.CreateSubKey(ClassesPath+SessionProgId)){
            kind.SetValue("",SakiText.SessionFileType);
            using(var defaultIcon=kind.CreateSubKey("DefaultIcon"))defaultIcon.SetValue("",icon);
            using(var shell=kind.CreateSubKey("shell")){
                shell.SetValue("","open");
                using(var command=shell.CreateSubKey(@"open\command"))
                    command.SetValue("","\""+exePath+"\" -session \"%1\"");
            }
        }
        string registered=null;
        using(var extension=Registry.ClassesRoot.OpenSubKey(SakiWorkspace.SessionExtension))
            if(extension!=null)registered=extension.GetValue("") as string;
        using(var extension=Registry.CurrentUser.CreateSubKey(ClassesPath+SakiWorkspace.SessionExtension)){
            // Respect an existing association rather than replacing another handler.
            if(String.IsNullOrEmpty(registered)&&String.IsNullOrEmpty(extension.GetValue("") as string))
                extension.SetValue("",SessionProgId);
            using(var openWith=extension.CreateSubKey("OpenWithProgids"))openWith.SetValue(SessionProgId,"");
        }
    }

    internal static void UnregisterSessionFile(List<string> errors)
    {
        try{
            using(var openWith=Registry.CurrentUser.OpenSubKey(ClassesPath+SakiWorkspace.SessionExtension+@"\OpenWithProgids",true))
                if(openWith!=null)openWith.DeleteValue(SessionProgId,false);
        }catch(Exception ex){errors.Add(SakiText.SessionFileType+": "+ex.Message);}
        // Windows ignores extension defaults that point to an unregistered ProgID.
        // Leave other handlers and the user's default-app choice untouched.
        RemoverChaveRegistro(ClassesPath+SessionProgId,errors);
    }

    static void InstalarMenuRaw(string icone, List<string> avisos)
    {
        foreach(string ext in SakiRaw.Extensions){
            using(RegistryKey key=Registry.CurrentUser.CreateSubKey(string.Format(baseMenuPath,ext))){
                ConfigurarMenuPrincipal(key, icone);
                using(RegistryKey shell=key.CreateSubKey("shell")){
                    try { shell.DeleteSubKeyTree("09b_Metadata", false); }
                    catch (Exception ex) { avisos.Add(SakiText.LegacyRawMetadataMenu + ex.Message); }
                    ConfigurarItemMenu(shell,"00_PhotoEditor","🙌 Absolute CINEMA! (RAW)", "-photoedit", avisos);
                    ConfigurarItemMenu(shell,"01_View",SakiText.ViewSlideshow, "-view", avisos);
                    ConfigurarItemMenu(shell,"02_Converter",SakiText.ConvertMenu, "-convert", avisos);
                    ConfigurarItemMenu(shell,"10_About",SakiText.About, "-about", avisos);
                }
            }
        }
    }

    static void ConfigurarItemMenu(RegistryKey shellKey, string id, string texto, string action, List<string> avisos)
    {
        using (RegistryKey itemKey = shellKey.CreateSubKey(id))
        {
            itemKey.SetValue("MUIVerb", texto);
            try { itemKey.DeleteValue("Icon", false); }
            catch (Exception ex) { avisos.Add(itemKey.Name + SakiText.Icon + ex.Message); }
            SakiShellSelection.Bind(itemKey, action);
        }
    }

    internal static void DesinstalarCaniveteLocal()
    {
        List<string> falhas = new List<string>();
        foreach (string ext in SakiImageIO.Extensions)
            RemoverChaveRegistro(string.Format(baseMenuPath, ext), falhas);
        foreach(string ext in SakiRaw.Extensions)RemoverChaveRegistro(string.Format(baseMenuPath,ext),falhas);

        UnregisterSessionFile(falhas);
        SakiDesktopShortcut.Remove(falhas);
        SakiShellSelection.Unregister(falhas);
        RemoverChaveRegistro(string.Format(baseMenuPath, "pdf"), falhas);
        RemoverChaveRegistro(registryUninstallPath, falhas);
        SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
        SakiBatchUI.MostrarRelatorioLote(SakiText.SakiUninstall, falhas.Count == 0
            ? SakiText.Uninstalled
            : SakiText.UninstallationIncompleteReviewTheDetailsBelow, falhas);
    }

    static void RemoverChaveRegistro(string caminho, List<string> falhas)
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(caminho, false); }
        catch (Exception ex) { falhas.Add(caminho + ": " + ex.Message); }
    }
}

#endregion

#region Batch queue and progress

internal static class SakiShellSelection
{
    const string ClassRoot = @"Software\Classes\CLSID\";
    static readonly Dictionary<string, Guid> verbs = new Dictionary<string, Guid>
    {
        { "-photoedit", new Guid("341bb530-6523-4cf5-b8f1-5d0967eafce2") },
        { "-view", new Guid("9db3e4e3-b9b7-4cc3-8cad-d3b9edd31e69") },
        { "-convert", new Guid("04fd4f2a-2839-4e94-9afc-04de91694502") },
        { "-resizeai", new Guid("7a26bd82-75fb-4f67-8366-398d90d74419") },
        { "-rename", new Guid("a5cac5ac-7e54-4315-b3dc-4959e1bbee39") },
        { "-collage", new Guid("7da47889-a449-4a39-b236-e910f619ff70") },
        { "-pixelart", new Guid("20e996ba-1c4e-4696-b980-77ec2e1418a3") },
        { "-resize", new Guid("f0191404-ab01-4427-b844-58b469dbab7c") },
        { "-rotate", new Guid("2158e9e3-8412-45bd-ac73-6ef4758bdc13") },
        { "-asciiart", new Guid("d63fe405-b75c-47c9-a6b8-f5fc1c05022f") },
        { "-about", new Guid("53f370b5-79ef-4d1d-aa6e-42c15ff7f3d7") }
    };

    internal static void Register(string exe)
    {
        foreach (var verb in verbs)
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(ClassRoot + verb.Value.ToString("B")))
        using (RegistryKey server = key.CreateSubKey("LocalServer32"))
        {
            key.SetValue("", "SAKI | " + verb.Key.Substring(1));
            server.SetValue("", "\"" + exe + "\" -shell " + verb.Key);
            server.SetValue("ServerExecutable", exe);
        }
    }

    internal static void Unregister(List<string> errors)
    {
        foreach (Guid id in verbs.Values)
        {
            string path = ClassRoot + id.ToString("B");
            try { Registry.CurrentUser.DeleteSubKeyTree(path, false); }
            catch (Exception ex) { errors.Add(path + ": " + ex.Message); }
        }
    }

    internal static void Bind(RegistryKey key, string action)
    {
        key.SetValue("MultiSelectModel", "Player");
        using (RegistryKey drop = key.CreateSubKey("DropTarget"))
            drop.SetValue("CLSID", verbs[action].ToString("B"));
        key.DeleteSubKeyTree("command", false);
    }

    [DllImport("ole32.dll")]
    static extern int CoRegisterClassObject(ref Guid clsid, [MarshalAs(UnmanagedType.IUnknown)] object factory,
        uint context, uint flags, out uint cookie);
    [DllImport("ole32.dll")]
    static extern int CoRevokeClassObject(uint cookie);
    [DllImport("ole32.dll")]
    static extern int CoWaitForMultipleHandles(uint flags, uint timeout, uint count, ref IntPtr handle, out uint index);

    internal static List<string> Receive(string action)
    {
        Guid id;
        if (!verbs.TryGetValue(action, out id)) throw new ArgumentException(action);
        const uint LocalServer = 4, SingleUse = 0;
        Application.OleRequired();
        using (var ready = new ManualResetEvent(false))
        {
            var target = new SakiDropTarget(ready);
            var factory = new SakiDropFactory(target);
            uint cookie, index;
            Marshal.ThrowExceptionForHR(CoRegisterClassObject(ref id, factory, LocalServer, SingleUse, out cookie));
            try
            {
                IntPtr signal = ready.SafeWaitHandle.DangerousGetHandle();
                Marshal.ThrowExceptionForHR(CoWaitForMultipleHandles(0, 30000, 1, ref signal, out index));
                if (target.Error != null) throw new InvalidOperationException(target.Error.Message, target.Error);
                return target.Files;
            }
            finally
            {
                int result = CoRevokeClassObject(cookie);
                if (result < 0) Trace.TraceWarning("CoRevokeClassObject failed: {0}", Marshal.GetExceptionForHR(result));
                GC.KeepAlive(factory);
            }
        }
    }
}

[ComVisible(true), Guid("00000001-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISakiClassFactory
{
    [PreserveSig] int CreateInstance(IntPtr outer, ref Guid iid, out IntPtr instance);
    [PreserveSig] int LockServer([MarshalAs(UnmanagedType.Bool)] bool active);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class SakiDropFactory : ISakiClassFactory
{
    readonly SakiDropTarget target;
    internal SakiDropFactory(SakiDropTarget target) { this.target = target; }

    public int CreateInstance(IntPtr outer, ref Guid iid, out IntPtr instance)
    {
        instance = IntPtr.Zero;
        if (outer != IntPtr.Zero) return unchecked((int)0x80040110);
        IntPtr unknown = Marshal.GetIUnknownForObject(target);
        try { return Marshal.QueryInterface(unknown, ref iid, out instance); }
        finally { Marshal.Release(unknown); }
    }
    public int LockServer(bool active) { return 0; }
}

[ComVisible(true), Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISakiDropTarget
{
    [PreserveSig] int DragEnter([MarshalAs(UnmanagedType.Interface)] ComData data, uint keys, Point point, ref uint effect);
    [PreserveSig] int DragOver(uint keys, Point point, ref uint effect);
    [PreserveSig] int DragLeave();
    [PreserveSig] int Drop([MarshalAs(UnmanagedType.Interface)] ComData data, uint keys, Point point, ref uint effect);
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class SakiDropTarget : StandardOleMarshalObject, ISakiDropTarget
{
    const uint Copy = 1;
    readonly ManualResetEvent ready;
    bool delivered;
    internal List<string> Files { get; private set; }
    internal Exception Error { get; private set; }
    internal SakiDropTarget(ManualResetEvent ready) { this.ready = ready; }

    public int DragEnter(ComData data, uint keys, Point point, ref uint effect) { effect &= Copy; return 0; }
    public int DragOver(uint keys, Point point, ref uint effect) { effect &= Copy; return 0; }
    public int DragLeave() { return 0; }

    public int Drop(ComData data, uint keys, Point point, ref uint effect)
    {
        if (delivered) { effect = 0; return 0; }
        delivered = true;
        effect &= Copy;
        try { Files = ReadFiles(data); }
        catch (Exception ex) { effect = 0; Error = ex; }
        finally { ready.Set(); }
        return 0;
    }

    [DllImport("ole32.dll")]
    static extern void ReleaseStgMedium(ref ComTypes.STGMEDIUM medium);
    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern uint DragQueryFileW(IntPtr drop, uint index, [Out] StringBuilder buffer, uint capacity);

    static List<string> ReadFiles(ComData data)
    {
        var format = new ComTypes.FORMATETC {
            cfFormat = 15,
            dwAspect = ComTypes.DVASPECT.DVASPECT_CONTENT,
            lindex = -1, tymed = ComTypes.TYMED.TYMED_HGLOBAL
        };
        ComTypes.STGMEDIUM medium;
        data.GetData(ref format, out medium);
        try
        {
            if (medium.tymed != ComTypes.TYMED.TYMED_HGLOBAL || medium.unionmember == IntPtr.Zero)
                throw new InvalidDataException("CF_HDROP");
            return ReadPaths(medium.unionmember);
        }
        finally { ReleaseStgMedium(ref medium); }
    }

    static List<string> ReadPaths(IntPtr drop)
    {
        uint count = DragQueryFileW(drop, uint.MaxValue, null, 0);
        if (count == 0) throw new InvalidDataException("CF_HDROP");
        var files = new List<string>(checked((int)count));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new StringBuilder(260);
        for (uint i = 0; i < count; i++)
        {
            uint length = DragQueryFileW(drop, i, null, 0);
            if (length == 0) throw new InvalidDataException("CF_HDROP #" + (i + 1));
            buffer.Clear();
            buffer.EnsureCapacity(checked((int)length + 1));
            if (DragQueryFileW(drop, i, buffer, (uint)buffer.Capacity) != length)
                throw new InvalidDataException("CF_HDROP #" + (i + 1));
            string path = buffer.ToString();
            if (!Path.IsPathRooted(path)) throw new InvalidDataException(path);
            if (seen.Add(path)) files.Add(path);
        }
        return files;
    }
}

internal static class SakiBatchQueue
{
    static bool AguardarMutexLote(Mutex mutex, int timeout)
    {
        try { return mutex.WaitOne(timeout); }
        catch (AbandonedMutexException) { return true; }
    }

    internal static void ExecutarFilaLote(string acao, string[] args, Action<string, List<string>> executar)
    {
        if (args.Length < 2) return;
        bool visualizacao = acao == "-view";
        int esperaSilencio = visualizacao ? 200 : (acao == "-rename" ? 500 : 2000);
        int esperaMaxima = visualizacao ? 1000 : 15000;
        int intervalo = visualizacao || acao == "-rename" ? 50 : 150;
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
                    if (acao == "-photoedit" || acao == "-colorize")
                        caminhos = Array.ConvertAll(caminhos, Path.GetFullPath);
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
                            int count = LerPedidos(fila, lote, vistos);
                            if (count > 0) silencio.Restart();
                            if (lote.Count == 0 && count == 0)
                            {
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
                        try { executar(acao, lote); }
                        catch (Exception ex)
                        {
                            MessageBox.Show(SakiText.BatchOperationFailed + ex.Message, "SAKI | " + acao,
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(SakiText.BatchQueueError + ex.Message,
                    "SAKI | " + acao, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { if (executando) executor.ReleaseMutex(); }
        }
    }

    static int LerPedidos(string fila, List<string> lote, HashSet<string> vistos)
    {
        FileInfo[] pedidos = new DirectoryInfo(fila).GetFiles("*.req");
        Array.Sort(pedidos, delegate(FileInfo a, FileInfo b) {
            int cmp = a.CreationTimeUtc.CompareTo(b.CreationTimeUtc);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Name, b.Name);
        });
        foreach (FileInfo request in pedidos)
        {
            string pedido = request.FullName;
            foreach (string caminho in File.ReadAllLines(pedido, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(caminho)) continue;
                if (vistos.Add(caminho)) lote.Add(caminho);
            }
            File.Delete(pedido);
        }
        return pedidos.Length;
    }
}

internal static class SakiBatchUI
{
    internal static void ExecutarComProgresso(string titulo, int total, Action<Action<int, string>> executar)
    {
        ExecutarComProgresso(titulo, total, (report, cancelled) => executar(report), false);
    }

    internal static void ExecutarComProgresso(string titulo, int total, Action<Action<int, string>, Func<bool>> executar, bool cancelavel)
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
                AutoEllipsis = true, Text = SakiText.PreparingBatch };
            ProgressBar bar = new ProgressBar { Left = 18, Top = 51, Width = 439, Height = 23,
                Minimum = 0, Maximum = Math.Max(1, total), Value = 0 };
            Label count = new Label { Left = 18, Top = 87, Width = 439, Height = 23,
                Text = "0 / " + total + " (0%)", TextAlign = ContentAlignment.MiddleCenter };
            form.Controls.AddRange(new Control[] { status, bar, count });
            worker.WorkerReportsProgress = true;
            Exception erro = null;
            bool finished = false;
            worker.WorkerSupportsCancellation = cancelavel;
            Button cancel = null;
            if (cancelavel)
            {
                form.ClientSize = new Size(475, 155);
                form.ControlBox = true;
                cancel = new Button { Text = SakiText.Cancel, Left = 177, Top = 115, Width = 120 };
                form.Controls.Add(cancel);
                cancel.Click += delegate { form.Close(); };
                form.CancelButton = cancel;
                cancel.DialogResult = DialogResult.None;
            }
            form.FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (finished) return;
                e.Cancel = true;
                if (!cancelavel || worker.CancellationPending) return;
                worker.CancelAsync();
                cancel.Enabled = false;
                status.Text = SakiText.Cancelling;
            };
            worker.DoWork += delegate {
                var clock = Stopwatch.StartNew();
                executar(delegate(int done, string message) {
                    if (cancelavel && done != total && clock.ElapsedMilliseconds < 100) return;
                    if (cancelavel) clock.Restart();
                    int percent = total == 0 ? 100 : (int)(100L * done / total);
                    worker.ReportProgress(percent, new KeyValuePair<int, string>(done, message));
                }, () => cancelavel && worker.CancellationPending);
            };
            worker.ProgressChanged += delegate(object sender, System.ComponentModel.ProgressChangedEventArgs e) {
                KeyValuePair<int, string> state = (KeyValuePair<int, string>)e.UserState;
                int done = Math.Max(0, Math.Min(total, state.Key));
                bar.Value = done;
                int percent = total == 0 ? 100 : (int)(100L * done / total);
                count.Text = done + " / " + total + " (" + percent + "%)";
                if (!worker.CancellationPending) status.Text = state.Value;
            };
            worker.RunWorkerCompleted += delegate(object sender, System.ComponentModel.RunWorkerCompletedEventArgs e) {
                erro = e.Error;
                finished = true;
                form.Close();
            };
            form.Shown += delegate { worker.RunWorkerAsync(); };
            form.ShowDialog();
            if (erro != null) throw new InvalidOperationException(SakiText.BatchProcessingFailed + erro.Message, erro);
        }
    }

    internal static void MostrarRelatorioLote(string titulo, string resumo, List<string> falhas, bool fecharComEsc = false)
    {
        if (falhas.Count == 0 && !fecharComEsc)
        {
            MessageBox.Show(resumo, titulo, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using (Form form = new SakiWindow { Text = titulo, ClientSize = new Size(640, 420), StartPosition = FormStartPosition.CenterScreen })
        {
            TextBox texto = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Dock = DockStyle.Fill, Text = resumo + "\r\n\r\n" + string.Join("\r\n\r\n", falhas.ToArray()) };
            Button fechar = new Button { Text = SakiText.Close, Dock = DockStyle.Bottom, Height = 32, DialogResult = DialogResult.OK };
            form.Controls.Add(texto);
            form.Controls.Add(fechar);
            form.AcceptButton = fechar;
            form.CancelButton = fechar;
            form.ShowDialog();
        }
    }
}

#endregion

#region Metadata identifiers

internal static partial class SakiText
{
    internal const string LowProfile = "LowProfile";
    internal const string ProductName = "Swiss Army Knife of Images";
    internal const string Undo = "Undo";
    internal const string Redo = "Redo";
    internal const string Strength = "Strength (%)";
    internal const string Contrast = "Contrast";
    internal const string Saturation = "Saturation";
    internal const string ExposureEv = "Exposure (EV)";
    internal const string SmartPhotometry = "Smart Photometry";
    internal const string Temperature = "Temperature";
    internal const string Highlights = "Highlights";
    internal const string Shadows = "Shadows";
    internal const string Clarity = "Clarity";
    internal const string NatureDetails = "Nature Details";
    internal const string GpuAuto = "GPU (Auto)";
    internal const string CropC = "Crop (C)";
    internal const string StraightenH = "Straighten (H)";
    internal const string SmartColorization = "Smart Colorization";
    internal const string Tint = "Tint";
    internal const string StandardRaw = "Standard RAW";
    internal const string NeutralRaw = "Neutral RAW";
    internal const string ChromaticAberration = "Chromatic aberration";
    internal const string LensCorrection = "Lens Correction";
    internal const string SpotRemoval = "Spot removal";
    internal const string RedEyeRemoval = "Red Eye Removal";
    internal const string LocalAdjustments = "Local adjustments";
    internal const string ColorGrading = "Color Grading";
    internal const string RgbHistogram = "RGB histogram";
    internal const string Red = "Red";
    internal const string Green = "Green";
    internal const string Blue = "Blue";
    internal const string Open = "open";
    internal const string SakiMetadata = "SAKI | Metadata";
    internal const string AdjustmentBrush = "Adjustment Brush";
    internal const string RadiusShortSide = "Radius (% short side)";
    internal const string Feather = "Feather (%)";
    internal const string ImportedCategory = "User Imported";
    internal const string ManualCorrection = "Manual correction · ";
    internal const string CheckFraming = "Check framing";
    internal const string SakiAiResize = "SAKI | AI Resize";

    internal static string[] MetadataFields(bool full)
    {
        var xmp = new[] { "XMP-dc:Title", "XMP-dc:Description", "XMP-dc:Creator", "XMP-dc:Rights", "XMP-xmp:Rating" };
        if (!full) return xmp;
        var fields = new List<string> {
            "EXIF:Artist", "EXIF:Copyright", "EXIF:ImageDescription",
            "IPTC:ObjectName", "IPTC:Caption-Abstract", "IPTC:By-line"
        };
        fields.AddRange(xmp);
        return fields.ToArray();
    }
}

#endregion

#region File input and output

internal static class SakiImageIO
{
    internal static readonly string[] Extensions = { "jpg", "jpeg", "jfif", "png", "gif", "bmp", "webp", "tif", "tiff", "heic", "heif", "avif" };

    [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern UIntPtr WebPEncodeBGRA(IntPtr bgra, int width, int height, int stride, float quality_factor, out IntPtr output);

    [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr WebPDecodeBGRA(IntPtr data, UIntPtr data_size, out int width, out int height);

    [DllImport("libwebp.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void WebPFree(IntPtr ptr);

    internal static bool IsModernFormat(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        return extension == ".heic" || extension == ".heif" || extension == ".avif";
    }

    internal static bool IsTiff(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        return extension == ".tif" || extension == ".tiff";
    }

    public static Image CarregarImagem(string caminho)
    {
        if(SakiRaw.IsRaw(caminho))return SakiRaw.Decode(caminho).Bitmap8();
        if (IsModernFormat(caminho)) return SakiWic.Decode(caminho);
        if (IsTiff(caminho))
        {
            using (var stream = File.OpenRead(caminho))
            using (Image image = ReadTiff(stream))
            {
                SakiOutput.VerificarImagemEstatica(image);
                OrientarFotoEdicao(image);
                return new Bitmap(image);
            }
        }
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
            MessageBox.Show(SakiText.MissingWebP, SakiText.DependencyError, MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw;
        }
        catch (BadImageFormatException)
        {
            MessageBox.Show(SakiText.TheLibwebpDllFoundHasAn, SakiText.ArchitectureError, MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw;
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

    internal static Image LerImagemConversao(Stream stream)
    {
        FileStream file=stream as FileStream;
        if (file != null)
        {
            if (SakiRaw.IsRaw(file.Name)) return SakiRaw.Decode(file.Name).Bitmap8();
            if (IsModernFormat(file.Name)) return SakiWic.Decode(file.Name);
            if (IsTiff(file.Name)) return ReadTiff(file);
        }
        if (!EhWebPConversao(stream)) return Image.FromStream(stream, false, true);
        byte[] bytes = new byte[checked((int)stream.Length)];
        int lidos = 0;
        while (lidos < bytes.Length)
        {
            int n = stream.Read(bytes, lidos, bytes.Length - lidos);
            if (n == 0) throw new EndOfStreamException(SakiText.IncompleteWebpFile);
            lidos += n;
        }
        return DecodificarWebP(bytes);
    }

    static Image ReadTiff(FileStream stream)
    {
        Image image;
        try { image = Image.FromStream(stream, false, true); }
        catch (ArgumentException) { return SakiWic.Decode(stream.Name); }
        catch (ExternalException) { return SakiWic.Decode(stream.Name); }
        catch (OutOfMemoryException) { return SakiWic.Decode(stream.Name); }
        if (Environment.OSVersion.Platform == PlatformID.Win32NT && Image.GetPixelFormatSize(image.PixelFormat) > 32)
        {
            image.Dispose();
            return SakiWic.Decode(stream.Name);
        }
        return image;
    }

    static Bitmap DecodificarWebP(byte[] bytes)
    {
        if (bytes.Length < 12 || bytes[0] != 'R' || bytes[1] != 'I' ||
            bytes[2] != 'F' || bytes[3] != 'F' || bytes[8] != 'W' ||
            bytes[9] != 'E' || bytes[10] != 'B' || bytes[11] != 'P')
            throw new InvalidDataException(SakiText.InvalidWebpHeader);
        if (bytes.Length >= 21 && bytes[12] == 'V' && bytes[13] == 'P' &&
            bytes[14] == '8' && bytes[15] == 'X' && (bytes[20] & 2) != 0)
            throw new NotSupportedException(SakiText.AnimatedWebpIsNotSupportedOriginal);

        GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        IntPtr pixels = IntPtr.Zero;
        try
        {
            int w, h;
            pixels = WebPDecodeBGRA(pin.AddrOfPinnedObject(), (UIntPtr)bytes.Length, out w, out h);
            if (pixels == IntPtr.Zero || w <= 0 || h <= 0)
                throw new InvalidDataException(SakiText.WebpDecodingFailedCorruptOrUnsupported);
            return CopiarPixelsWebP(pixels, w, h);
        }
        catch (EntryPointNotFoundException ex)
        {
            throw new InvalidOperationException(SakiText.LibwebpDllDoesNotExportThe, ex);
        }
        finally
        {
            try { if (pixels != IntPtr.Zero) WebPFree(pixels); }
            finally { pin.Free(); }
        }
    }

    static Bitmap CopiarPixelsWebP(IntPtr pixels, int w, int h)
    {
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
                    throw new InvalidDataException(SakiText.InvalidWebpBitmapStride);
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

    internal static void GravarWebPConversao(Image img, Stream saida, float qualidade)
    {
        using (Bitmap bmp = new Bitmap(img))
        {
            BitmapData dados = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            IntPtr pixels = IntPtr.Zero;
            try
            {
                UIntPtr tamanho = WebPEncodeBGRA(dados.Scan0, bmp.Width, bmp.Height, dados.Stride, qualidade, out pixels);
                if (tamanho.ToUInt64() == 0 || pixels == IntPtr.Zero) throw new InvalidDataException(SakiText.WebpEncodingFailed);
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
                throw new InvalidDataException(SakiText.UnexpectedOutputFormatOrEmptyFile);
            using (Image img = LerImagemConversao(stream))
            {
                if ((!webp && img.RawFormat.Guid != formato.Guid) || img.Width != w || img.Height != h)
                    throw new InvalidDataException(SakiText.OutputFormatOrDimensionsDoNot);
                if (!webp)
                {
                    using (Bitmap decoded = new Bitmap(img))
                        if (decoded.Width != w || decoded.Height != h)
                            throw new InvalidDataException(SakiText.OutputDecodingFailed);
                }
            }
        }
    }

    internal static void OrientarFotoEdicao(Image img)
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
            SakiOutput.VerificarImagemEstatica(source);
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
}

// Use the installed WIC codecs instead of bundling proprietary platform codecs.
internal static class SakiWic
{
    [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Factory
    {
        void CreateDecoderFromFilename([MarshalAs(UnmanagedType.LPWStr)] string file,
            IntPtr vendor, uint access, uint cache, out Decoder decoder);
    }

    [ComImport, Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Decoder
    {
        void QueryCapability(IntPtr stream, out uint capability);
        void Initialize(IntPtr stream, uint cache);
        void GetContainerFormat(out Guid format);
        void GetDecoderInfo(out IntPtr info);
        void CopyPalette(IntPtr palette);
        void GetMetadataQueryReader(out IntPtr reader);
        void GetPreview(out IntPtr preview);
        void GetColorContexts(uint count, IntPtr contexts, out uint actual);
        void GetThumbnail(out IntPtr thumbnail);
        void GetFrameCount(out uint count);
        void GetFrame(uint index, out Source frame);
    }

    [ComImport, Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Source
    {
        void GetSize(out uint width, out uint height);
        void GetPixelFormat(out Guid format);
        void GetResolution(out double x, out double y);
        void CopyPalette(IntPtr palette);
        void CopyPixels(IntPtr rectangle, uint stride, uint bytes, IntPtr buffer);
    }

    [DllImport("windowscodecs.dll", ExactSpelling = true)]
    static extern int WICConvertBitmapSource(ref Guid format, Source source, out Source converted);

    internal static Bitmap Decode(string path)
    {
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            throw new NotSupportedException(SakiText.WicCodecUnavailable);
        Factory factory = null;
        Decoder decoder = null;
        Source frame = null, converted = null;
        try
        {
            var clsid = new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a");
            factory = (Factory)Activator.CreateInstance(Type.GetTypeFromCLSID(clsid, true));
            factory.CreateDecoderFromFilename(Path.GetFullPath(path), IntPtr.Zero, 0x80000000u, 0, out decoder);
            uint count;
            decoder.GetFrameCount(out count);
            if (count != 1) throw new NotSupportedException(SakiText.AnimatedOrMultiFrameSourceOriginal);
            decoder.GetFrame(0, out frame);
            Guid bgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90f");
            Guid actual;
            frame.GetPixelFormat(out actual);
            if (actual != bgra)
                Marshal.ThrowExceptionForHR(WICConvertBitmapSource(ref bgra, frame, out converted));
            return CopyBitmap(converted ?? frame);
        }
        catch (COMException ex) { throw new NotSupportedException(SakiText.WicCodecUnavailable + " " + ex.Message, ex); }
        finally
        {
            Release(converted);
            Release(frame);
            Release(decoder);
            Release(factory);
        }
    }

    static void Release(object value)
    {
        if (value != null) Marshal.ReleaseComObject(value);
    }

    static Bitmap CopyBitmap(Source source)
    {
        uint width, height;
        source.GetSize(out width, out height);
        if (width == 0 || height == 0 || (ulong)width * height > 100000000UL)
            throw new InvalidDataException(SakiText.WicImageTooLarge);
        int w = checked((int)width), h = checked((int)height);
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        try
        {
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, w, h),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                if (data.Stride < checked(w * 4)) throw new InvalidDataException(SakiText.WicImageTooLarge);
                source.CopyPixels(IntPtr.Zero, (uint)data.Stride, checked((uint)((long)data.Stride * h)), data.Scan0);
            }
            finally { bitmap.UnlockBits(data); }
            return bitmap;
        }
        catch { bitmap.Dispose(); throw; }
    }
}

internal static class SakiOutput
{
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

    internal static ImageFormat FormatoDeArquivo(string caminho)
    {
        switch (Path.GetExtension(caminho).ToLowerInvariant())
        {
            case ".jpg": case ".jpeg": case ".jfif": return ImageFormat.Jpeg;
            case ".png": case ".heic": case ".heif": case ".avif": return ImageFormat.Png;
            case ".tif": case ".tiff": return ImageFormat.Tiff;
            case ".gif": return ImageFormat.Gif;
            case ".bmp": return ImageFormat.Bmp;
            case ".webp": return null;
            default: throw new NotSupportedException(SakiText.NoEncoderAvailableForThisExtension);
        }
    }

    internal static void VerificarImagemEstatica(Image img)
    {
        foreach (Guid dimensao in img.FrameDimensionsList)
            if (img.GetFrameCount(new FrameDimension(dimensao)) > 1)
                throw new NotSupportedException(SakiText.AnimatedOrMultiFrameSourceOriginal);
    }

    internal static void GravarImagemVerificada(Image img, string pasta, ImageFormat formato, ref string temporario)
    {
        string candidato = Path.Combine(pasta, ".saki-" + Guid.NewGuid().ToString("N") + ".tmp");
        using (FileStream output = new FileStream(candidato, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            temporario = candidato;
            if (formato == null) SakiImageIO.GravarWebPConversao(img, output, 80f);
            else img.Save(output, formato);
            output.Flush(true);
        }
        SakiImageIO.ValidarImagemConversao(temporario, formato, formato == null, img.Width, img.Height);
    }

    internal static string PastaBackup(string caminho)
    {
        string pasta = Path.Combine(Path.GetDirectoryName(caminho), "BACKUP");
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    internal static string CopiarBackup(string origem)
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

    internal static void LimparTemporario(string caminho, List<string> falhas)
    {
        if (caminho == null) return;
        try { File.Delete(caminho); }
        catch (Exception ex) { falhas.Add(caminho + ": " + ex.Message); }
    }
}

#endregion

#region View and Slideshow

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
        
        this.Text = SakiText.ViewerSwissArmyKnifeForImages;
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
        Text=SakiText.Loading+Path.GetFileName(imagens[index]);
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
            try {request.Image=SakiRaw.IsRaw(request.Path)?SakiRaw.Decode(request.Path,request.MaxSide).Bitmap8():SakiImageIO.CarregarImagem(request.Path);}
            catch(Exception ex){request.Error=ex;}
        };
        worker.RunWorkerCompleted+=delegate {
            worker.Dispose();viewerLoading=false;
            if(viewerClosed||IsDisposed){if(request.Image!=null)request.Image.Dispose();return;}
            if(request.Revision!=viewerRevision){if(request.Image!=null)request.Image.Dispose();StartViewerRead();return;}
            if(request.Error!=null){Text=SakiText.ErrorLoading+Path.GetFileName(request.Path)+": "+request.Error.Message;return;}
            pb.Image=request.Image;
            Text=String.Format(SakiText.ViewerTitle,index+1,imagens.Count,Path.GetFileName(request.Path));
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

#endregion

#region Conversion, rotation, renaming and resizing

internal static class SakiConverter
{
    internal static void ExecutarJanelaConversao(List<string> arquivos)
    {
        using (Form form = new SakiWindow { Text = SakiText.ConvertTitle + arquivos.Count + SakiText.FilesTitle, ClientSize = new Size(350, 165), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen })
        {
            Label lbl = new Label { Text = SakiText.ChooseTheOutputFormat, Left = 20, Top = 15, Width = 310 };
            ComboBox combo = new ComboBox { Left = 20, Top = 40, Width = 310, DropDownStyle = ComboBoxStyle.DropDownList };
            combo.Items.AddRange(new string[] { "JPEG (.jpg)", "PNG (.png)", "GIF (.gif)", "BMP (.bmp)", "WebP (.webp)", "JFIF (.jfif)", "TIFF (.tif)" });
            bool rawOnly=arquivos.Count>0&&arquivos.TrueForAll(SakiRaw.IsRaw);
            if(rawOnly)combo.Items.AddRange(new object[]{"TIFF RGB16 (.tif)","PNG RGB16 (.png)"});
            combo.SelectedIndex = rawOnly?7:0;
            Label info = new Label { Text = rawOnly?SakiText.RawPrecisionNote:SakiText.ConvertBackupNote, Left = 20, Top = 75, Width = 310, Height = 43 };
            Button btn = new Button { Text = SakiText.Convert, Left = 230, Top = 125, Width = 100, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = SakiText.Cancel, Left = 120, Top = 125, Width = 100, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lbl, combo, info, btn, cancel });
            form.AcceptButton = btn;
            form.CancelButton = cancel;
            if (form.ShowDialog() != DialogResult.OK) return;

            if(rawOnly&&combo.SelectedIndex>=7){ExecutarConversaoRaw16(arquivos,combo.SelectedIndex==7?".tif":".png");return;}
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
                case 6: formatoAlvo = ImageFormat.Tiff; extAlvo = ".tif"; break;
            }

            ExecutarConversao(arquivos, formatoAlvo, extAlvo, converterParaWebP);
        }
    }

    static void ExecutarConversaoRaw16(List<string> arquivos,string extension)
    {
        int saved=0;var errors=new List<string>();
        SakiBatchUI.ExecutarComProgresso(SakiText.SakiConvertRawRgb16,arquivos.Count,delegate(Action<int,string> report){
            int done=0;
            foreach(string file in arquivos){
                string temp=null;
                try{
                    report(done,SakiText.Developing+Path.GetFileName(file));
                    string path=Path.GetFullPath(file);
                    SakiRawFrame frame=SakiRaw.Decode(path);
                    SakiRawOutput.Save(frame,Path.GetDirectoryName(path),extension,ref temp);
                    SakiOutput.MoverConversaoSemSobrescrever(temp,Path.ChangeExtension(path,extension));temp=null;saved++;
                }catch(Exception ex){errors.Add(file+" | "+ex.Message);}
                finally{SakiOutput.LimparTemporario(temp,errors);report(++done,SakiText.Processed+Path.GetFileName(file));}
            }
        });
        SakiBatchUI.MostrarRelatorioLote(SakiText.SakiConvertRawRgb16,SakiText.Converted+saved+" / "+arquivos.Count+SakiText.RawOriginalsKeptUnchanged,errors);
    }

    static void ExecutarConversao(List<string> arquivos, ImageFormat formatoAlvo, string extAlvo, bool converterParaWebP)
    {
        int convertidos = 0, backups = 0, ignorados = 0, falhas = 0;
        List<string> avisos = new List<string>();
        SakiBatchUI.ExecutarComProgresso(SakiText.SakiConvert, arquivos.Count, delegate(Action<int, string> report)
        {
            int processados = 0;
            foreach (string arquivo in arquivos)
            {
                report(processados, SakiText.Processing + Path.GetFileName(arquivo));
                string temporario = null;
                try
                {
                    string arq = Path.GetFullPath(arquivo);
                    if (!File.Exists(arq)) throw new FileNotFoundException(SakiText.SourceFileNotFound, arq);
                    if (string.Equals(Path.GetExtension(arq), extAlvo, StringComparison.OrdinalIgnoreCase))
                    {
                        ignorados++;
                        continue;
                    }

                    string pasta = Path.GetDirectoryName(arq);
                    int largura, altura;
                    using (FileStream origem = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (Image img = SakiImageIO.LerImagemConversao(origem))
                    {
                        foreach (Guid dimensao in img.FrameDimensionsList)
                            if (img.GetFrameCount(new FrameDimension(dimensao)) > 1)
                                throw new NotSupportedException(SakiText.AnimatedOrMultiFrameSourceKept);
                        largura = img.Width;
                        altura = img.Height;
                        string candidato = Path.Combine(pasta, ".saki-" + Guid.NewGuid().ToString("N") + ".tmp");
                        using (FileStream saida = new FileStream(candidato, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            temporario = candidato;
                            if (converterParaWebP) SakiImageIO.GravarWebPConversao(img, saida, 80f);
                            else img.Save(saida, formatoAlvo);
                            saida.Flush(true);
                        }
                    }

                    SakiImageIO.ValidarImagemConversao(temporario, formatoAlvo, converterParaWebP, largura, altura);
                    string destino = SakiOutput.MoverConversaoSemSobrescrever(temporario, Path.ChangeExtension(arq, extAlvo));
                    temporario = null;
                    convertidos++;
                    if(SakiRaw.IsRaw(arq))continue;
                    try
                    {
                        string pastaBackup=Path.Combine(pasta,"BACKUP");Directory.CreateDirectory(pastaBackup);
                        SakiOutput.MoverConversaoSemSobrescrever(arq, Path.Combine(pastaBackup, Path.GetFileName(arq)));
                        backups++;
                    }
                    catch (Exception ex)
                    {
                        avisos.Add(arq + SakiText.ConvertedTo + destino + SakiText.BackupMoveFailedSourceWasNot + ex.Message);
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
                        catch (Exception ex) { avisos.Add(temporario + SakiText.TemporaryFileCleanupFailed + ex.Message); }
                    }
                    report(++processados, SakiText.Processed + Path.GetFileName(arquivo));
                }
            }
        });

        string resumo = SakiText.Converted + convertidos + SakiText.OriginalsMovedToBackup + backups +
            SakiText.SkippedAlreadyTargetExtension + ignorados + SakiText.Failed + falhas;
        SakiBatchUI.MostrarRelatorioLote(SakiText.SakiConvert, resumo, avisos);
    }
}

internal static class SakiFileTools
{
    internal static void ProcessarRotacao(List<string> arquivos)
    {
        RotateFlipType transform;
        using (Form form = new SakiWindow { Text=SakiText.SakiRotate, ClientSize=new Size(340,142), StartPosition=FormStartPosition.CenterScreen, FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false, MinimizeBox=false, BackColor=Color.White })
        {
            Label label=new Label { Text=SakiText.ChooseTransformation, Left=16,Top=14,Width=308 };
            ComboBox choice=new ComboBox { Left=16,Top=39,Width=308,DropDownStyle=ComboBoxStyle.DropDownList };
            choice.Items.AddRange(new object[]{SakiText.MirrorHorizontalLeftRight,SakiText.MirrorVerticalTopBottom,SakiText.Text90Clockwise,"180°",SakiText.Text270Clockwise}); choice.SelectedIndex=2;
            Button ok=new Button {Text=SakiText.Apply,Left=224,Top=97,Width=100,DialogResult=DialogResult.OK};
            Button cancel=new Button {Text=SakiText.Cancel,Left=116,Top=97,Width=100,DialogResult=DialogResult.Cancel};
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
                ImageFormat formato = SakiOutput.FormatoDeArquivo(arq);
                using (FileStream origem = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (Image img = SakiImageIO.LerImagemConversao(origem))
                {
                    SakiOutput.VerificarImagemEstatica(img);
                    img.RotateFlip(transform);
                    SakiOutput.GravarImagemVerificada(img, Path.GetDirectoryName(arq), formato, ref temporario);
                }
                SakiOutput.CopiarBackup(arq);
                if (SakiImageIO.IsModernFormat(arq))
                    SakiOutput.MoverConversaoSemSobrescrever(temporario, Path.Combine(Path.GetDirectoryName(arq),
                        Path.GetFileNameWithoutExtension(arq) + "_rotated.png"));
                else File.Replace(temporario, arq, null);
                temporario = null;
                processados++;
            }
            catch (Exception ex) { falhas.Add(arq + ": " + ex.Message); }
            finally { SakiOutput.LimparTemporario(temporario, falhas); }
        }
        SakiBatchUI.MostrarRelatorioLote(SakiText.SakiRotate, SakiText.Rotated + processados + " / " + arquivos.Count + SakiText.OriginalCopiesKeptInBackup, falhas);
    }

    internal static void AbrirJanelaRenomear(List<string> arquivos)
    {
        string baseName;
        using (Form form = new SakiWindow {
            Text = SakiText.Rename + arquivos.Count + SakiText.Files, ClientSize = new Size(330, 120),
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen
        })
        {
            Label lblPattern = new Label { Text = SakiText.NewBaseName, Left = 20, Top = 20, Width = 285 };
            TextBox txtBase = new TextBox { Left = 20, Top = 45, Width = 290, Text = SakiText.Photo };
            Button btnOk = new Button { Text = SakiText.RenameAll, Left = 170, Top = 80, Width = 140, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = SakiText.Cancel, Left = 20, Top = 80, Width = 140, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lblPattern, txtBase, btnOk, cancel });
            form.CancelButton = cancel;
            form.AcceptButton = btnOk;
            if (form.ShowDialog() != DialogResult.OK) return;
            baseName = txtBase.Text.Trim();
        }
        if (string.IsNullOrEmpty(baseName)) baseName = SakiText.Image;
        if (baseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || baseName.EndsWith("."))
        {
            MessageBox.Show(SakiText.InvalidBaseName, SakiText.SakiRename, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        RenameResult result = null;
        SakiBatchUI.ExecutarComProgresso(SakiText.SakiRename, arquivos.Count, delegate(Action<int, string> report, Func<bool> cancelled) {
            result = RenomearLote(arquivos, baseName, report, cancelled);
        }, true);
        if (result.Completed == 0) return;
        string summary = SakiText.Renamed + result.Renamed + SakiText.AlreadyNamed + result.Unchanged +
            SakiText.Failed + result.Errors.Count + "\r\n" + result.Completed + " / " + arquivos.Count;
        if (result.Completed < arquivos.Count) summary += SakiText.OperationCancelled;
        SakiBatchUI.MostrarRelatorioLote(SakiText.SakiRename, summary, result.Errors, true);
    }

    internal sealed class RenameResult
    {
        internal int Renamed, Unchanged;
        internal readonly List<string> Errors = new List<string>();
        internal int Completed { get { return Renamed + Unchanged + Errors.Count; } }
    }

    internal static RenameResult RenomearLote(List<string> arquivos, string baseName,
        Action<int, string> report, Func<bool> cancelled)
    {
        var result = new RenameResult();
        int number = 1;
        foreach (string path in arquivos)
        {
            if (cancelled()) break;
            try
            {
                if (!RenomearArquivo(path, baseName, ref number, result, cancelled)) break;
            }
            catch (Exception ex) { result.Errors.Add(path + ": " + ex.Message); }
            report(result.Completed, SakiText.Processed + Path.GetFileName(path));
        }
        return result;
    }

    static bool RenomearArquivo(string source, string baseName, ref int number, RenameResult result, Func<bool> cancelled)
    {
        string dir = Path.GetDirectoryName(source), extension = Path.GetExtension(source);
        while (!cancelled())
        {
            string target = Path.Combine(dir, string.Format("{0} {1:D2}{2}", baseName, number++, extension));
            if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            {
                if (!File.Exists(source)) throw new FileNotFoundException(SakiText.SourceFileNotFound, source);
                result.Unchanged++;
                return true;
            }
            if (File.Exists(target) || Directory.Exists(target)) continue;
            if (cancelled()) return false;
            try
            {
                File.Move(source, target);
                result.Renamed++;
                return true;
            }
            catch (IOException)
            {
                if (!File.Exists(source) || (!File.Exists(target) && !Directory.Exists(target))) throw;
            }
        }
        return false;
    }
}

internal static class SakiResize
{
    internal static void AbrirJanelaRedimensionarIA(List<string> arquivos)
    {
        using (Form form = new SakiWindow {
            Text = "SAKI | Restore with AI - " + arquivos.Count + SakiText.ImageS,
            ClientSize = new Size(374, 182), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        })
        {
            Label lblModo = new Label { Text = SakiText.AiModel, Left = 18, Top = 21, Width = 76 };
            ComboBox comboModo = new ComboBox {
                Left = 96, Top = 17, Width = 256, DropDownStyle = ComboBoxStyle.DropDownList
            };
            comboModo.Items.AddRange(new string[] {
                "Real-ESRGAN 4x (Photo)", "Real-ESRGAN 4x (Anime)"
            });
            comboModo.SelectedIndex = 0;
            Label lblInfo = new Label {
                Text = SakiText.RequiresRealEsrganAndItsModels,
                Left = 18, Top = 63, Width = 338, Height = 43,
                ForeColor = Color.FromArgb(116, 38, 69)
            };
            Button btnOk = new Button {
                Text = SakiText.Execute, Left = 245, Top = 128, Width = 107, Height = 32,
                DialogResult = DialogResult.OK
            };
            Button btnCancel = new Button {
                Text = SakiText.Cancel, Left = 131, Top = 128, Width = 104, Height = 32,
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

    internal static void AbrirJanelaRedimensionar(List<string> arquivos)
    {
        Form form = new SakiWindow { Text = SakiText.Resize + arquivos.Count + SakiText.ImageS, Width = 320, Height = 220, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen };

        Label lblModo = new Label { Text = SakiText.Mode, Left = 20, Top = 20, Width = 60 };
        ComboBox comboModo = new ComboBox { Left = 90, Top = 18, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
        comboModo.Items.AddRange(new string[] { SakiText.Percentage, SakiText.FixedWidthPx, SakiText.FixedHeightPx });
        comboModo.SelectedIndex = 0;

        Label lblValor = new Label { Text = SakiText.Value, Left = 20, Top = 55, Width = 60 };
        TextBox txtValor = new TextBox { Left = 90, Top = 52, Width = 180, Text = "100" };
        Button btnOk = new Button { Text = SakiText.Execute, Left = 90, Top = 95, Width = 180, DialogResult = DialogResult.OK };
        Label info = new Label { Text = SakiText.OriginalsAreMovedToBackupAfter, Left = 20, Top = 135, Width = 270, Height = 36 };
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
            else MessageBox.Show(SakiText.EnterAFinitePositiveSize, SakiText.SakiResize, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                ImageFormat format = SakiOutput.FormatoDeArquivo(arq);
                using (FileStream origem = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (Image img = SakiImageIO.LerImagemConversao(origem))
                {
                    SakiOutput.VerificarImagemEstatica(img);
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
                        string ext = SakiImageIO.IsModernFormat(arq) ? ".png" : Path.GetExtension(arq);
                        string pasta = Path.GetDirectoryName(arq);
                        string nomeSemExt = Path.GetFileNameWithoutExtension(arq);
                        novoNome = Path.Combine(pasta, string.Format("{0}_{1}x{2}{3}", nomeSemExt, finalW, finalH, ext));
                        SakiOutput.GravarImagemVerificada(bmp, pasta, format, ref temporario);
                    }
                }
                string pastaBackup = SakiOutput.PastaBackup(arq);
                string destino = SakiOutput.MoverConversaoSemSobrescrever(temporario, novoNome);
                temporario = null;
                processados++;
                try
                {
                    SakiOutput.MoverConversaoSemSobrescrever(arq, Path.Combine(pastaBackup, Path.GetFileName(arq)));
                    backups++;
                }
                catch (Exception ex) { falhas.Add(arq + SakiText.Saved + destino + SakiText.BackupMoveFailed + ex.Message); }
            }
            catch (Exception ex) { falhas.Add(arq + ": " + ex.Message); }
            finally { SakiOutput.LimparTemporario(temporario, falhas); }
        }
        SakiBatchUI.MostrarRelatorioLote(SakiText.SakiResize, SakiText.Resized + processados + " / " + arquivos.Count + SakiText.OriginalsMovedToBackup + backups, falhas);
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
}

#endregion

#region Collage

sealed class SakiCollageForm : SakiWindow
{
    #region Photo selection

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
    readonly ComboBox layout = Choice(SakiText.AutomaticGrid, SakiText.CustomGrid, SakiText.HorizontalStrip, SakiText.VerticalStrip);
    readonly ComboBox fit = Choice(SakiText.FitKeepWholeImage, SakiText.FillCenterCrop);
    readonly ComboBox background = Choice(SakiText.White, SakiText.Black, SakiText.Transparent, SakiText.CustomColor);
    readonly ComboBox format = Choice("PNG", "JPEG");
    readonly NumericUpDown columns = Number(1, MaxImages, 2);
    readonly NumericUpDown canvasW = Number(64, 16384, 1920);
    readonly NumericUpDown canvasH = Number(64, 16384, 1080);
    readonly NumericUpDown gap = Number(0, 512, 12);
    readonly NumericUpDown margin = Number(0, 512, 12);
    readonly Label status = new Label { ForeColor = Color.FromArgb(116, 38, 69) };
    readonly Button save = new Button { Text = SakiText.SaveCollage };
    readonly Button colorButton = new Button { Text = SakiText.Choose };
    Color customColor = Color.FromArgb(192, 30, 83);
    bool ready;

    public SakiCollageForm(List<string> paths)
    {
        Text = SakiText.SakiCreateCollage;
        ClientSize = new Size(870, 570);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.White;

        Place(new Label { Text = SakiText.ImagesInCollageOrder }, 16, 15, 262, 22);
        Place(files, 16, 40, 262, 152);
        Place(ButtonFor(SakiText.Add, delegate { AddFiles(); }), 16, 198, 124, 30);
        Place(ButtonFor(SakiText.Remove, delegate { RemoveSelected(); }), 146, 198, 132, 30);
        Place(ButtonFor(SakiText.MoveUp, delegate { MoveSelected(-1); }), 16, 233, 124, 30);
        Place(ButtonFor(SakiText.MoveDown, delegate { MoveSelected(1); }), 146, 233, 132, 30);
        Row(SakiText.Layout, layout, 276);
        Row(SakiText.Columns, columns, 307);
        Row(SakiText.ImageFit, fit, 338);
        Row(SakiText.WidthPx, canvasW, 369);
        Row(SakiText.HeightPx, canvasH, 400);
        Row(SakiText.GapPx, gap, 431);
        Row(SakiText.MarginPx, margin, 462);
        Row(SakiText.Background, background, 493);
        Row(SakiText.Format, format, 524);

        Place(new Label { Text = SakiText.CollagePreview }, 294, 15, 558, 22);
        Place(preview, 294, 40, 558, 405);
        Place(colorButton, 294, 453, 110, 29);
        Place(status, 294, 487, 558, 40);
        Place(save, 724, 532, 128, 30);
        Button close = new Button { Text = SakiText.Close, DialogResult = DialogResult.Cancel };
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
            Filter = SakiText.ImageFilter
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
        if (limitReached) MessageBox.Show(this, SakiText.ACollageCanContainUpTo, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

    #endregion

    #region Rendering and export

    static void WithImage(string path, Action<Image> action)
    {
        if (string.Equals(System.IO.Path.GetExtension(path), ".webp", StringComparison.OrdinalIgnoreCase))
        {
            using (Image img = SakiImageIO.CarregarImagem(path)) { action(img); }
            return;
        }
        using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (Image img = SakiImageIO.IsModernFormat(path) || SakiImageIO.IsTiff(path)
            ? SakiImageIO.LerImagemConversao(stream) : Image.FromStream(stream, true, true))
        {
            ApplyExifOrientation(img);
            action(img);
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

    Rectangle[] Cells(int w, int h)
    {
        int n = entries.Count, cols;
        if (n < 2) throw new InvalidOperationException(SakiText.AddAtLeastTwoImages);
        if ((long)w * h > MaxPixels) throw new InvalidOperationException(SakiText.MaximumOutput40Megapixels);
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
        if (innerW < cols || innerH < rows) throw new InvalidOperationException(SakiText.ReduceSpacingOrIncreaseTheCanvas);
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
            if (failed != null) { status.Text = SakiText.CannotRead + failed + SakiText.RemoveOrReplaceIt + failed.Error; return; }
            status.Text = entries.Count + SakiText.Images + canvasW.Value + " x " + canvasH.Value + SakiText.PxOriginalsKept;
            if (background.SelectedIndex == 2 && format.SelectedIndex == 1) status.Text += SakiText.JpegUsesWhiteInsteadOfTransparency;
            save.Enabled = true;
        }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    void SaveCollage()
    {
        bool jpeg = format.SelectedIndex == 1;
        string extension = jpeg ? "jpg" : "png";
        using (SaveFileDialog dialog = new SaveFileDialog {
            Filter = jpeg ? SakiText.JpegImageJpgJpeg : SakiText.PngImagePng,
            DefaultExt = extension, AddExtension = true, OverwritePrompt = false,
            FileName = "SAKI_Collage." + extension, InitialDirectory = System.IO.Path.GetDirectoryName(entries[0].Path)
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string dest = System.IO.Path.GetFullPath(dialog.FileName);
            string ext = System.IO.Path.GetExtension(dest).ToLowerInvariant();
            if ((jpeg && ext != ".jpg" && ext != ".jpeg") || (!jpeg && ext != ".png"))
            { MessageBox.Show(this, SakiText.ChooseAFilenameMatchingTheSelected, Text); return; }
            if (File.Exists(dest)) { MessageBox.Show(this, SakiText.ThisFileAlreadyExistsChooseA, Text); return; }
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
                        if (codec == null) throw new InvalidOperationException(SakiText.JpegEncoderNotAvailable);
                        using (EncoderParameters parameters = new EncoderParameters(1))
                        {
                            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                            result.Save(output, codec, parameters);
                        }
                    }
                    else result.Save(output, ImageFormat.Png);
                }
                File.Move(temp, dest); created = false;
                MessageBox.Show(this, SakiText.CollageSavedOriginalImagesWereNot + dest, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, SakiText.CouldNotSaveCollage + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally
            {
                UseWaitCursor = false;
                if (created)
                {
                    try { File.Delete(temp); }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, SakiText.TemporaryCollageFileCouldNotBe + temp + "\n\n" + ex.Message,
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

    #endregion
}

#endregion

#region Pixel Art

internal static class SakiPixelArt
{
    #region Batch interface

    internal static void AbrirJanelaPixelArt(List<string> arquivos)
    {
        using (Form form = new SakiWindow {
            Text = "SAKI | Pixel Art - " + arquivos.Count + SakiText.ImageS,
            ClientSize = new Size(590, 531), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            Font = new Font("Segoe UI", 9f), AutoScaleMode = AutoScaleMode.Font
        })
        {
            PixelArtDialogControls controls = new PixelArtDialogControls(form);
            Image source = null;
            try { source = SakiImageIO.CarregarImagem(arquivos[0]); controls.before.Image = PixelArtPreview(source, 268, 148, false); }
            catch (Exception ex) { controls.lblBefore.Text = SakiText.PreviewUnavailable; controls.info.Text = ex.Message; }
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
            lblMode = new Label { Text = SakiText.Mode, Left = 16, Top = 20, Width = 110 };
            mode = new ComboBox { Left = 130, Top = 16, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            mode.Items.AddRange(new string[] { SakiText.ConvertToPixelArt, "Upscale existing Pixel Art (Nearest Neighbor)", SakiText.RotatePixelArt });
            mode.SelectedIndex = 0;
            lblPreset = new Label { Text = "Template:", Left = 16, Top = 57, Width = 110 };
            preset = new ComboBox { Left = 130, Top = 53, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            preset.Items.AddRange(new string[] {
                SakiText.Custom, "Character Small (32 px)", "Character Medium (64 px)",
                "Character Portrait (96 px)", "Scene Retro (160 px)",
                "Scene Standard (320 px)", "Scene Detailed (480 px)", "Scene HD (640 px)",
                "Vegetation Standard (320 px)", "Vegetation Detailed (384 px)",
                "Urban Standard (384 px)", "Tile 16 px", "Tile 32 px",
                "Lineless Geometry V3 (384 px)"
            });
            preset.SelectedIndex = 0;
            presets = new int[,] {
                { 32,  16, 8, 0 }, { 64,  32, 6, 0 }, { 96,  64, 6, 0 },
                { 160, 32, 8, 3 }, { 320,128, 6, 3 }, { 480,256, 4, 3 }, { 640,256, 3, 3 },
                { 320,128, 6, 3 }, { 384,128, 5, 3 }, { 384,128, 5, 3 },
                { 16,  16,16, 1 }, { 32,  32, 8, 1 },
                { 384,128, 3, 5 }
            };
            lblSize = new Label { Text = SakiText.LongestSidePx, Left = 16, Top = 94, Width = 112 };
            size = new NumericUpDown { Left = 130, Top = 90, Width = 105, Minimum = 8, Maximum = 640, Value = 96 };
            lblScale = new Label { Text = SakiText.OutputScale, Left = 267, Top = 94, Width = 110 };
            scale = new ComboBox { Left = 380, Top = 90, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            scale.Items.AddRange(new string[] { SakiText.Text1xNativeSize, "2x", "3x", "4x", "5x", "6x", "8x", "16x" });
            scale.SelectedIndex = 3;
            lblPalette = new Label { Text = SakiText.ColorPalette, Left = 16, Top = 131, Width = 110 };
            palette = new ComboBox { Left = 130, Top = 127, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
            palette.Items.AddRange(new string[] { SakiText.OriginalColors, SakiText.Text4Colors, SakiText.Text8Colors, SakiText.Text16Colors, SakiText.Text32Colors, SakiText.Text64Colors, SakiText.Text128Colors, SakiText.Text256Colors });
            palette.SelectedIndex = 5;
            colorLimits = new int[] { 0, 4, 8, 16, 32, 64, 128, 256 };
            lblDither = new Label { Text = "Dithering:", Left = 267, Top = 131, Width = 110 };
            dither = new ComboBox { Left = 380, Top = 127, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            dither.Items.AddRange(new string[] { SakiText.None, "Floyd-Steinberg" });
            dither.SelectedIndex = 0;
            lblAngle = new Label { Text = SakiText.AngleDegrees, Left = 16, Top = 168, Width = 110 };
            angle = new NumericUpDown { Left = 130, Top = 164, Width = 130, Minimum = -180, Maximum = 180, Value = 45 };
            lblAlgorithm = new Label { Text = SakiText.Rotation, Left = 267, Top = 168, Width = 110 };
            algorithm = new ComboBox { Left = 380, Top = 164, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
            algorithm.Items.AddRange(new string[] { "RotSprite (8x Scale2x)", "Nearest Neighbor" });
            algorithm.SelectedIndex = 0;
            lblStyle = new Label { Text = SakiText.Conversion, Left = 16, Top = 203, Width = 110 };
            style = new ComboBox { Left = 130, Top = 199, Width = 440, DropDownStyle = ComboBoxStyle.DropDownList };
            style.Items.AddRange(new string[] { "Crisp sprites (preserve dark outlines)", "Crisp colors (dominant color)", "Classic (bicubic)", "Scenic Pixel Art (adaptive palette)", "Lineless Pixel Art (color regions)", "Lineless Geometry V3 (square corners)" });
            style.SelectedIndex = 0;
            lblBefore = new Label { Text = SakiText.OriginalFirstSelectedImage, Left = 16, Top = 255, Width = 270 };
            lblAfter = new Label { Text = SakiText.PixelArtPreview, Left = 304, Top = 255, Width = 266 };
            before = new PictureBox { Left = 16, Top = 276, Width = 270, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            after = new PictureBox { Left = 304, Top = 276, Width = 266, Height = 150, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, SizeMode = PictureBoxSizeMode.CenterImage };
            info = new Label { Text = SakiText.NewPngFilesOriginalsAreKept, Left = 16, Top = 434, Width = 558, Height = 52 };
            ok = new Button { Text = SakiText.Execute, Left = 462, Top = 491, Width = 108, Height = 29, DialogResult = DialogResult.OK };
            cancel = new Button { Text = SakiText.Cancel, Left = 346, Top = 491, Width = 108, Height = 29, DialogResult = DialogResult.Cancel };
            form.Controls.AddRange(new Control[] { lblMode, mode, lblPreset, preset, lblSize, size, lblScale, scale, lblPalette, palette, lblDither, dither, lblAngle, angle, lblAlgorithm, algorithm, lblStyle, style, lblBefore, lblAfter, before, after, info, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            factors = new int[] { 1, 2, 3, 4, 5, 6, 8, 16 };
        }
        internal Action WirePreview(Image source, int batchCount)
        {
            bool applyingPreset = false;
            Action update = delegate { if (!applyingPreset) UpdatePreview(source, batchCount); };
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
                lblAfter.Text = SakiText.PixelArtPreview2 + w + " x " + h + " px";
                info.Text = rotate
                    ? SakiText.PositiveAnglesRotateClockwiseTransparentCanvas
                    : (convert && style.SelectedIndex == 3
                        ? SakiText.ScenicTry240320Px64
                        : (convert && style.SelectedIndex == 5
                            ? SakiText.LinelessGeometryV3StrictGeometryRecommended
                            : convert && style.SelectedIndex == 4
                            ? SakiText.LinelessReducesDarkStrokesAddsNo
                            : (convert && style.SelectedIndex != 2
                                ? SakiText.HardPixelEdgesBinaryTransparencyTry
                                : SakiText.NewPngFilesOriginalsAreKept)));
                if (convert)
                {
                    int nativeW, nativeH;
                    PixelArtBaseSize(source, true, (int)size.Value, out nativeW, out nativeH);
                    info.Text = SakiText.Native + nativeW + " x " + nativeH + " px. " + info.Text;
                }
                ok.Enabled = true;
            } catch (Exception ex) { lblAfter.Text = SakiText.PreviewUnavailable; info.Text = ex.Message; ok.Enabled = batchCount > 1; }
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
                using (Image img = SakiImageIO.CarregarImagem(arq))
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
                            SakiOutput.GravarImagemVerificada(result, Path.GetDirectoryName(arq), ImageFormat.Png, ref temporario);
                            SakiOutput.MoverConversaoSemSobrescrever(temporario, stem + ".png");
                            temporario = null;
                        }
                    }
                    count++;
                }
            } catch (Exception ex) { errors.Add(arq + ": " + ex.Message); }
            finally { SakiOutput.LimparTemporario(temporario, errors); }
        }
        SakiBatchUI.MostrarRelatorioLote("SAKI | Pixel Art", count + " / " + arquivos.Count + SakiText.PixelArtPngFileSCreated, errors);
    }

    #endregion

    #region Sampling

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
            throw new InvalidOperationException(SakiText.OutputTooLargeChooseASmaller);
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

    static Bitmap PixelArtCrispGrid(Image img, int w, int h, bool preserveInk)
    {
        int sw = img.Width, sh = img.Height;
        if ((long)sw * sh > 40000000L || sw > 32768 || sh > 32768)
            throw new InvalidOperationException(SakiText.CrispSizeLimit);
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

    #endregion

    #region Geometry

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

    #endregion

    #region Rotation and scaling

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

    static void PixelArtRotationGeometry(Size size, int angle,
        out int w, out int h, out double cos, out double sin)
    {
        int width = size.Width, height = size.Height;
        int normalized = ((angle % 360) + 360) % 360;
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
        if (rotSprite && angle % 90 != 0 && (long)width * height > 262144L)
            throw new InvalidOperationException(SakiText.RotationSizeLimit);
        long finalW = (long)w * factor, finalH = (long)h * factor;
        if (finalW > 16384 || finalH > 16384 || finalW * finalH > 40000000L)
            throw new InvalidOperationException(SakiText.OutputTooLargeChooseASmaller);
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

    #endregion

    #region Palette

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
            // aislop-ignore-next-line ai-slop/csharp-index-loop -- Retain the index of the selected box for the later palette split.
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

    #endregion

    #region Scenic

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
            // aislop-ignore-next-line ai-slop/csharp-index-loop -- Track both nearest palette indices for the dither decision.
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
            if (dither && second >= 0 && second != best && firstDistance > 0.000025)
            {
                ScenicLab a = centers[best], b = centers[second];
                double dl = b.L - a.L, da = b.A - a.A, db = b.B - a.B;
                double length = dl * dl + da * da + db * db;
                if (length > 0.000001 && length <= 0.01)
                {
                    double t = ((value.L - a.L) * dl + (value.A - a.A) * da + (value.B - a.B) * db) / length;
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

    #endregion
}

#endregion

#region ASCII Art

internal static class SakiAsciiArt
{
    internal static void AbrirJanelaASCIIArt(List<string> arquivos)
    {
        using (Form form = new SakiWindow {
            Text = SakiText.SakiCreateAsciiArt + arquivos.Count + SakiText.ImageS,
            ClientSize = new Size(390, 243),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.White, Font = new Font("Segoe UI", 9f)
        })
        {
            Label lblLargura = new Label {
                Text = SakiText.WidthCharacters, Left = 18, Top = 22, Width = 152
            };
            NumericUpDown largura = new NumericUpDown {
                Left = 176, Top = 18, Width = 184,
                Minimum = 10, Maximum = 300, Value = 100
            };
            CheckBox chkInverter = new CheckBox {
                Text = SakiText.InvertBrightnessForDarkBackgrounds,
                Left = 18, Top = 62, Width = 344, Height = 24
            };
            ComboBox colorMode = new ComboBox { Left=18,Top=96,Width=344,DropDownStyle=ComboBoxStyle.DropDownList };
            colorMode.Items.AddRange(new object[]{SakiText.BlackWhiteText,SakiText.ColorHtml}); colorMode.SelectedIndex=0;
            Label lblInfo = new Label {
                Text = SakiText.BWTxtColorHtmlOpen +
                       SakiText.UseAMonospacedFontEG,
                Left = 18, Top = 137, Width = 350, Height = 42,
                ForeColor = Color.FromArgb(116, 38, 69)
            };
            Button btnOk = new Button {
                Text = SakiText.Execute, Left = 254, Top = 196, Width = 107,
                Height = 32, DialogResult = DialogResult.OK
            };
            Button btnCancel = new Button {
                Text = SakiText.Cancel, Left = 139, Top = 196, Width = 105,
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
            Exportar(arquivos, colunas, inverter, color);
        }
    }

    static void Exportar(List<string> arquivos, int colunas, bool inverter, bool color)
    {
        int processados = 0;
        List<string> falhas = new List<string>();
        foreach (string arq in arquivos)
        {
            string temporario = null;
            try
            {
                using (Image img = SakiImageIO.CarregarImagem(arq))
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
                    SakiOutput.MoverConversaoSemSobrescrever(temporario, destinoBase + (color ? ".html" : ".txt"));
                    temporario = null;
                    processados++;
                }
            }
            catch (Exception ex)
            {
                falhas.Add(arq + ": " + ex.Message);
            }
            finally { SakiOutput.LimparTemporario(temporario, falhas); }
        }
        SakiBatchUI.MostrarRelatorioLote("SAKI | ASCII Art", processados + " / " + arquivos.Count + SakiText.AsciiArtFileSCreatedOriginals, falhas);
    }

    static string ConverterImagemParaASCII(Image img, int colunas, bool inverter, bool color)
    {
        int linhas = Math.Max(1, (int)Math.Min(2000, Math.Round(
            (double)img.Height / img.Width * colunas * 0.5)));
        const string escala = "@%#*+=-:. ";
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
}

#endregion
#endif
