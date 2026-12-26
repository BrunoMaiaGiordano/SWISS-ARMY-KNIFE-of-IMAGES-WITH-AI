using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

#region Startup and export

internal static class SakiExport
{
    internal static void AbrirJanelaEdicaoFotos(List<string> arquivos,SakiWorkspace.Session saved=null)
    {
        SakiBatchOutput settings;
        for(;;){
            using(var form=new SakiPhotoEditorForm(arquivos,saved)){
                var answer=form.ShowDialog();
                if(answer==DialogResult.Retry&&form.NextSession!=null){
                    saved=form.NextSession;arquivos=saved.Files;continue;
                }
                if(answer!=DialogResult.OK)return;
                settings=form.Settings;break;
            }
        }
        arquivos=settings.Paths;
        if(arquivos.Exists(SakiRaw.IsRaw)&&!EscolherSaidaRaw(settings))return;
        ExecutarEdicaoFotos(arquivos, settings);
    }

    static bool EscolherSaidaRaw(SakiBatchOutput settings)
    {
        using(Form form=new SakiWindow{Text=SakiText.SakiRawExport,ClientSize=new Size(410,155),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterScreen}){
            Label label=new Label{Text=SakiText.RawOutputFormatOriginalsAreKept,Left=15,Top=14,Width=380,Height=24};
            ComboBox format=new ComboBox{Left=15,Top=43,Width=380,DropDownStyle=ComboBoxStyle.DropDownList};
            format.Items.AddRange(new object[]{SakiText.Tiff16BitsChannelRgb,SakiText.Png16BitsChannelRgb,SakiText.Jpeg8BitsChannelQuality95});format.SelectedIndex=0;
            Label info=new Label{Text=SakiText.NonRawPhotosKeepTheirUsual,Left=15,Top=78,Width=380,Height=23};
            Button ok=new Button{Text=SakiText.Export,Left=215,Top=112,Width=85,DialogResult=DialogResult.OK};
            Button cancel=new Button{Text=SakiText.Cancel,Left=310,Top=112,Width=85,DialogResult=DialogResult.Cancel};
            form.Controls.AddRange(new Control[]{label,format,info,ok,cancel});form.AcceptButton=ok;form.CancelButton=cancel;
            if(form.ShowDialog()!=DialogResult.OK)return false;
            settings.RawExtension=format.SelectedIndex==0?".tif":format.SelectedIndex==1?".png":".jpg";return true;
        }
    }

    static void GravarFotoEditada(Bitmap img, string pasta, ImageFormat format, ref string temp)
    {
        string candidate = Path.Combine(pasta, ".saki-photo-" + Guid.NewGuid().ToString("N") + ".tmp");
        using (FileStream output = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            temp = candidate;
            if (format == null) SakiImageIO.GravarWebPConversao(img, output, 95f);
            else if (format.Guid == ImageFormat.Jpeg.Guid)
            {
                ImageCodecInfo jpeg = null;
                foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
                    if (codec.FormatID == ImageFormat.Jpeg.Guid) { jpeg = codec; break; }
                if (jpeg == null) throw new NotSupportedException(SakiText.NoJpegEncoder);
                using (EncoderParameters parameters = new EncoderParameters(1))
                {
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
                    img.Save(output, jpeg, parameters);
                }
            }
            else img.Save(output, format);
            output.Flush(true);
        }
        SakiImageIO.ValidarImagemConversao(temp, format, format == null, img.Width, img.Height);
    }

    static void ExecutarEdicaoFotos(List<string> arquivos, SakiBatchOutput batch)
    {
        int saved = 0, gpuSaved = 0;
        string backendDetail = "";
        List<string> errors = new List<string>();
        SakiBatchUI.ExecutarComProgresso("SAKI | Absolute CINEMA!", arquivos.Count, delegate(Action<int, string> report) {
            int done = 0;
            foreach (string file in arquivos)
            {
                string temp = null;
                string backend="CPU";
                try {
                    report(done, SakiText.Editing + Path.GetFileName(file));
                    string path = Path.GetFullPath(file), folder = Path.GetDirectoryName(path);
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    var settings=batch.RenderSettings(file);
                    if(SakiRaw.IsRaw(path)){
                        var rawEngine=new SakiRawEngine(settings);
                        extension=settings.RawExtension;
                        SakiRawFrame frame=SakiRaw.Decode(path);rawEngine.Render(frame,path);
                        frame=SakiGeometry.ApplyRaw(frame,settings.GeometryFor(file));
                        if(extension==".jpg")using(Bitmap edited=frame.Bitmap8())GravarFotoEditada(edited,folder,ImageFormat.Jpeg,ref temp);
                        else SakiRawOutput.Save(frame,folder,extension,ref temp);
                        if(settings.PreserveMetadata)SakiExifToolEditor.PreserveExport(path,ref temp,extension,errors);
                        SakiOutput.MoverConversaoSemSobrescrever(temp,Path.Combine(folder,Path.GetFileNameWithoutExtension(path)+"_edited"+extension));
                        temp=null;saved++;backendDetail="RAW Float32 / CPU multicore";continue;
                    }
                    var engine=new SakiPhotoEngine(settings);
                    ImageFormat format;
                    switch (extension) {
                        case ".jpg": case ".jpeg": case ".jfif": format = ImageFormat.Jpeg; break;
                        case ".webp": format = null; break;
                        case ".bmp": format = ImageFormat.Bmp; break;
                        case ".tif": case ".tiff": format = ImageFormat.Tiff; break;
                        default: format = ImageFormat.Png; extension = ".png"; break;
                    }
                    string destination = Path.Combine(folder, Path.GetFileNameWithoutExtension(path) + "_edited" + extension);
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (Image source = SakiImageIO.LerImagemConversao(stream)) {
                        SakiOutput.VerificarImagemEstatica(source);
                        SakiImageIO.OrientarFotoEdicao(source);
                        using (Bitmap edited = SakiGeometry.ApplyOwned(engine.Render(source,file),settings.GeometryFor(file)))
                            GravarFotoEditada(edited, folder, format, ref temp);
                    }
                    if(settings.PreserveMetadata)SakiExifToolEditor.PreserveExport(path,ref temp,extension,errors);
                    SakiOutput.MoverConversaoSemSobrescrever(temp, destination);
                    temp = null;
                    saved++;
                    backend=engine.Backend??"CPU";
                    if(engine.Backend=="GPU")gpuSaved++;
                    backendDetail=engine.BackendDetail??"";
                } catch (Exception ex) { errors.Add(file + "\r\n" + ex.GetType().Name + ": " + ex.Message); }
                finally { SakiOutput.LimparTemporario(temp, errors); report(++done, SakiText.Processed + Path.GetFileName(file) + " [" + (SakiRaw.IsRaw(file)?"RAW Float32 CPU":backend) + "]"); }
            }
        });
        SakiBatchUI.MostrarRelatorioLote("SAKI | Absolute CINEMA!", SakiText.Edited + saved + " / " + arquivos.Count +
            SakiText.GpuAssisted + gpuSaved + SakiText.CpuOnly + (saved-gpuSaved) + SakiText.LastSuccessfulRender + backendDetail +
            SakiText.NotProcessed + (arquivos.Count - saved) + SakiText.OriginalsKeptUnchangedNewFilesUse + (batch.PreserveMetadata?SakiText.RequestedSeeWarnings:SakiText.Disabled) , errors);
    }
}

#endregion

#region Editor window

sealed class SakiPreviewPane : Panel
{
    internal readonly Panel Stage=new Panel{BackColor=Color.White};
    readonly Panel grip=new Panel{BackColor=Color.FromArgb(230,230,233)};
    readonly SakiMetadataPanel info;
    bool side,shown,enlargedView;
    int width=350,height=184,grab;
    internal bool HasInfo{get{return shown;}}
    internal SakiPreviewPane(SakiMetadataPanel data)
    {
        Margin=Padding.Empty;Dock=DockStyle.Fill;DoubleBuffered=true;
        info=data;info.Dock=DockStyle.None;
        Controls.AddRange(new Control[]{Stage,grip,info});
        grip.Visible=false;grip.AccessibleName=SakiText.ImageMetadataExifIptcXmp;
        grip.MouseDown+=delegate(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            grab=side?e.X:e.Y;grip.Capture=true;
        };
        grip.MouseMove+=delegate(object sender,MouseEventArgs e){
            if(!grip.Capture||(e.Button&MouseButtons.Left)==0)return;
            Point p=PointToClient(grip.PointToScreen(e.Location));
            int requested=side?ClientSize.Width-p.X+grab-grip.Width:ClientSize.Height-p.Y+grab-grip.Height;
            if(side)width=requested;else height=requested;
            Reflow();
            if(side)width=info.Width;else height=info.Height;
        };
        grip.MouseUp+=delegate{grip.Capture=false;};
        grip.DoubleClick+=delegate{if(side)width=350;else height=184;Reflow();};
        grip.Paint+=delegate(object sender,PaintEventArgs e){
            int x=grip.Width/2,y=grip.Height/2;
            using(var pen=new Pen(Color.FromArgb(125,125,132),2))
                e.Graphics.DrawLine(pen,side?x:x-18,side?y-18:y,side?x:x+18,side?y+18:y);
        };
        ClientSizeChanged+=delegate{Reflow();};Reflow();
    }
    internal void Configure(bool show,bool enlarged)
    {
        grip.Capture=false;enlargedView=enlarged;shown=show;
        Reflow();grip.Visible=info.Visible=show;grip.Invalidate();
    }
    internal static int Extent(int span,bool right,int requested)
    {
        int lower=right?240:98,upper=Math.Max(0,span-Math.Min(right?295:130,span/2));
        return Math.Min(upper,Math.Max(lower,requested));
    }
    internal struct PaneBounds
    {
        internal Rectangle Image,Divider,Info;
    }
    // Never switch a large photo to a bottom panel during a resize or a drag.
    internal static PaneBounds Measure(Size size,bool show,bool right,int requested)
    {
        int w=Math.Max(0,size.Width),h=Math.Max(0,size.Height);
        if(!show)return new PaneBounds{Image=new Rectangle(0,0,w,h)};
        int span=right?w:h,bar=Math.Min(8,span/3);
        int extent=Extent(span-bar,right,requested);
        int split=span-bar-extent;
        return new PaneBounds{
            Image=new Rectangle(0,0,right?split:w,right?h:split),
            Divider=new Rectangle(right?split:0,right?0:split,right?bar:w,right?h:bar),
            Info=new Rectangle(right?split+bar:0,right?0:split+bar,right?extent:w,right?h:extent)
        };
    }
    internal void Reflow()
    {
        if(ClientSize.Width<2||ClientSize.Height<2||Disposing||IsDisposed)return;
        if(side!=enlargedView)grip.Capture=false;
        side=enlargedView;
        var bounds=Measure(ClientSize,shown,side,side?width:height);
        SuspendLayout();
        try{
            Stage.Bounds=bounds.Image;
            if(!shown)return;
            grip.Cursor=side?Cursors.VSplit:Cursors.HSplit;
            grip.Bounds=bounds.Divider;
            info.Bounds=bounds.Info;
            grip.Invalidate();
        }finally{ResumeLayout(false);}
    }
}

static class SakiWorkspace
{
    internal static string FilePath(string name)
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SAKI",name);
    }
    internal static readonly string Last=FilePath("LastSession.saki");
    static readonly string lastNamed=FilePath("LastSession.path");
    internal const string SessionExtension=".saki";
    const string LegacySessionExtension=".saki-session.xml";
    internal static string SessionDirectory(string sessionPath,IEnumerable<string> files)
    {
        if(!String.IsNullOrEmpty(sessionPath)){
            string savedFolder=Path.GetDirectoryName(Path.GetFullPath(sessionPath));
            if(Directory.Exists(savedFolder))return savedFolder;
        }
        foreach(string file in files){
            string sourceFolder=Path.GetDirectoryName(Path.GetFullPath(file));
            if(Directory.Exists(sourceFolder))return sourceFolder;
        }
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"SAKI Sessions");
        Directory.CreateDirectory(folder);return folder;
    }
    internal static bool IsSessionFile(string path)
    {
        return !String.IsNullOrEmpty(path)&&(path.EndsWith(SessionExtension,StringComparison.OrdinalIgnoreCase)||
            path.EndsWith(LegacySessionExtension,StringComparison.OrdinalIgnoreCase));
    }
    internal static string NamedSessionPath(string path)
    {
        if(path.EndsWith(LegacySessionExtension,StringComparison.OrdinalIgnoreCase))
            path=path.Substring(0,path.Length-LegacySessionExtension.Length);
        return path.EndsWith(SessionExtension,StringComparison.OrdinalIgnoreCase)?path:path+SessionExtension;
    }
    static string LastNamedPath()
    {
        if(!File.Exists(lastNamed))return null;
        try{
            using(var r=new BinaryReader(File.OpenRead(lastNamed),Encoding.UTF8)){
                if(r.BaseStream.Length>32768)return null;
                string path=r.ReadString();return IsSessionFile(path)&&File.Exists(path)?path:null;
            }
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
    }
    internal static bool HasLast(){return LastNamedPath()!=null||File.Exists(Last);}
    internal static void Remember(string path)
    {
        if(IsSessionFile(path))Write(lastNamed,delegate(BinaryWriter w){w.Write(Path.GetFullPath(path));});
    }
    internal static void Write(string path,Action<BinaryWriter> action)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new BinaryWriter(stream,Encoding.UTF8)){
                action(writer);writer.Flush();stream.Flush(true);
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    // Keep recipes in the session file. Saving a session never writes image sidecars.
    internal static void Save(List<string> files,SakiPhotoBatch batch,SakiBatchFrame frame,int page,int active,bool multi)
    {
        Write(Last,delegate(BinaryWriter w){
            w.Write("SAKI-session-1");w.Write(files.Count);w.Write(page);w.Write(active);w.Write(multi);
            for(int i=0;i<files.Count;i++){
                var bytes=SakiEditXmp.Encode(files[i],frame.At(i));
                if(bytes.Length>33554432)throw new InvalidDataException(SakiText.SakiRecipeIsTooLarge);
                w.Write(files[i]);w.Write(batch.IsSelected(i));w.Write(bytes.Length);w.Write(bytes);
            }
        });
    }
    internal sealed class Session
    {
        internal readonly List<string> Files=new List<string>();
        internal readonly List<SakiHistoryState> Looks=new List<SakiHistoryState>();
        internal readonly List<bool> Selection=new List<bool>();
        internal int Page,Active=-1,Missing;
        internal bool Multi;
        internal string SourcePath;
    }
    internal static Session Capture(List<string> files,SakiPhotoBatch batch,SakiBatchFrame frame,int page,int active,bool multi)
    {
        var session=new Session{Page=page,Active=active,Multi=multi};
        int index=0;
        foreach(string file in files){
            session.Files.Add(Path.GetFullPath(file));
            session.Selection.Add(batch.IsSelected(index));
            session.Looks.Add(frame.At(index++));
        }
        return session;
    }
    internal static void SaveNamed(string path,Session session)
    {
        Write(path,delegate(BinaryWriter binary){
            using(var writer=XmlWriter.Create(binary.BaseStream,new XmlWriterSettings{Encoding=Encoding.UTF8,Indent=true,CloseOutput=false})){
                writer.WriteStartDocument();
                writer.WriteStartElement("SakiSession");
                writer.WriteAttributeString("version","1");
                writer.WriteAttributeString("count",XmlConvert.ToString(session.Files.Count));
                writer.WriteAttributeString("page",XmlConvert.ToString(session.Page));
                writer.WriteAttributeString("active",XmlConvert.ToString(session.Active));
                writer.WriteAttributeString("multi",XmlConvert.ToString(session.Multi));
                int index=0;
                foreach(string file in session.Files){
                    byte[] recipe=SakiEditXmp.Encode(file,session.Looks[index]);
                    if(recipe.Length>33554432)throw new InvalidDataException(SakiText.SakiRecipeIsTooLarge);
                    writer.WriteStartElement("Photo");
                    writer.WriteAttributeString("path",file);
                    writer.WriteAttributeString("selected",XmlConvert.ToString(session.Selection[index++]));
                    writer.WriteBase64(recipe,0,recipe.Length);
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();writer.WriteEndDocument();
            }
        });
        Remember(path);
    }
    static byte[] ReadRecipe(XmlReader reader)
    {
        byte[] buffer=new byte[8192];
        using(var stream=new MemoryStream()){
            int size;
            while((size=reader.ReadElementContentAsBase64(buffer,0,buffer.Length))>0){
                if(stream.Length+size>33554432)throw new InvalidDataException(SakiText.SakiRecipeIsTooLarge);
                stream.Write(buffer,0,size);
            }
            if(stream.Length==0)throw new InvalidDataException();
            return stream.ToArray();
        }
    }
    internal static Session ReadNamed(string path,List<SakiCube> luts)
    {
        var s=new Session{SourcePath=Path.GetFullPath(path)};
        using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,IgnoreWhitespace=true})){
            reader.MoveToContent();
            if(reader.Name!="SakiSession"||reader.GetAttribute("version")!="1")throw new InvalidDataException();
            int count=XmlConvert.ToInt32(reader.GetAttribute("count"));
            int page=XmlConvert.ToInt32(reader.GetAttribute("page"));
            int active=XmlConvert.ToInt32(reader.GetAttribute("active"));
            if(count<0||count>1000000||page<0||page>(count-1)/9||active< -1||active>=count)throw new InvalidDataException();
            s.Multi=XmlConvert.ToBoolean(reader.GetAttribute("multi"));
            bool empty=reader.IsEmptyElement;
            reader.ReadStartElement("SakiSession");
            for(int i=0;i<count;i++){
                reader.MoveToContent();
                if(reader.Name!="Photo"||reader.NodeType!=XmlNodeType.Element)throw new InvalidDataException();
                string file=reader.GetAttribute("path");
                if(String.IsNullOrEmpty(file)||!Path.IsPathRooted(file))throw new InvalidDataException();
                bool selected=XmlConvert.ToBoolean(reader.GetAttribute("selected"));
                if(!File.Exists(file)){reader.Skip();s.Missing++;continue;}
                byte[] data=ReadRecipe(reader);
                if(i<page*9)s.Page++;
                if(i==active&&selected)s.Active=s.Files.Count;
                s.Files.Add(file);s.Selection.Add(selected);
                s.Looks.Add(SakiEditXmp.Decode(file,data,null,luts));
            }
            if(!empty){reader.MoveToContent();reader.ReadEndElement();}
            if(reader.MoveToContent()!=XmlNodeType.None)throw new InvalidDataException();
        }
        return ValidateSession(s);
    }
    internal static Session Read(List<SakiCube> luts)
    {
        string named=LastNamedPath();
        if(named!=null)return ReadNamed(named,luts);
        var s=new Session();
        using(var r=new BinaryReader(File.OpenRead(Last),Encoding.UTF8)){
            if(r.ReadString()!="SAKI-session-1")throw new InvalidDataException();
            int count=r.ReadInt32(),page=r.ReadInt32(),active=r.ReadInt32();
            if(count<0||count>1000000||page<0||page>(count-1)/9)throw new InvalidDataException();
            s.Multi=r.ReadBoolean();
            for(int i=0;i<count;i++){
                string path=r.ReadString();bool selected=r.ReadBoolean();int length=r.ReadInt32();
                if(length<1||length>33554432||length>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException();
                if(!File.Exists(path)){r.BaseStream.Seek(length,SeekOrigin.Current);s.Missing++;continue;}
                if(i<page*9)s.Page++;
                if(i==active&&selected)s.Active=s.Files.Count;
                s.Files.Add(path);s.Selection.Add(selected);
                s.Looks.Add(SakiEditXmp.Decode(path,r.ReadBytes(length),null,luts));
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
        }
        return ValidateSession(s);
    }
    static Session ValidateSession(Session s)
    {
        if(s.Files.Count==0&&s.Missing>0)throw new FileNotFoundException(SakiText.SourcePhotographNotFound);
        s.Page=s.Active>=0?s.Active/9:Math.Min(s.Page/9,(s.Files.Count-1)/9);
        return s;
    }
    // Ratings are per Windows user and keyed by source path.
    static readonly string ratingFile=FilePath("Ratings.dat");
    internal static Dictionary<string,int> Ratings()
    {
        var result=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        if(File.Exists(ratingFile))using(var r=new BinaryReader(File.OpenRead(ratingFile),Encoding.UTF8)){
            if(r.ReadString()!="SAKI-stars-1")throw new InvalidDataException();
            while(r.BaseStream.Position<r.BaseStream.Length){
                string path=r.ReadString();int stars=r.ReadByte();
                if(stars<1||stars>5)throw new InvalidDataException();
                result[path]=stars;
            }
        }
        return result;
    }
    static bool AcquireRatingLock(Mutex gate)
    {
        try{return gate.WaitOne(3000);}
        catch(AbandonedMutexException)
        {
            // WaitOne transferred ownership; Ratings validates the atomic file before writing.
            return true;
        }
    }
    internal static Dictionary<string,int> Rate(List<string> files,int stars)
    {
        if(stars<0||stars>5)throw new ArgumentOutOfRangeException("stars");
        using(var gate=new Mutex(false,@"Local\SAKI_PhotoRatings")){
            if(!AcquireRatingLock(gate))throw new IOException(SakiText.RatingBusy);
            try{
                var map=Ratings();
                foreach(string path in files)if(stars==0)map.Remove(path);else map[path]=stars;
                Write(ratingFile,delegate(BinaryWriter w){
                    w.Write("SAKI-stars-1");
                    foreach(var pair in map){w.Write(pair.Key);w.Write((byte)pair.Value);}
                });
                return map;
            }finally{gate.ReleaseMutex();}
        }
    }
}

static class SakiExplorerSelection
{
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern IntPtr ILCreateFromPathW(string path);
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern IntPtr ILFindLastID(IntPtr pidl);
    [DllImport("shell32.dll",ExactSpelling=true)]
    static extern int SHOpenFolderAndSelectItems(IntPtr folder,uint count,[In] IntPtr[] children,uint flags);
    static IntPtr Item(string path)
    {
        IntPtr p=ILCreateFromPathW(path);
        if(p==IntPtr.Zero)throw new FileNotFoundException(path);
        return p;
    }
    internal static void Open(IWin32Window owner,List<string> files)
    {
        var groups=new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach(string file in files){
            string dir=Path.GetDirectoryName(file);List<string> group;
            if(!groups.TryGetValue(dir,out group))groups[dir]=group=new List<string>();
            group.Add(file);
        }
        if(groups.Count>5&&MessageBox.Show(owner,String.Format(SakiText.ManyFolders,groups.Count),"SAKI",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        foreach(var group in groups){
            var children=new IntPtr[group.Value.Count];var handles=new IntPtr[children.Length];
            IntPtr parent=Item(group.Key);
            try{
                int index=0;
                foreach(string file in group.Value){
                    handles[index]=Item(file);
                    children[index]=ILFindLastID(handles[index]);
                    index++;
                }
                Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(parent,(uint)children.Length,children,0));
            }finally{
                foreach(IntPtr handle in handles)if(handle!=IntPtr.Zero)Marshal.FreeCoTaskMem(handle);
                Marshal.FreeCoTaskMem(parent);
            }
        }
    }
}

static class SakiRatingArt
{
    internal static void Draw(Graphics g,Rectangle box,int stars,bool dark)
    {
        var saved=g.Save();
        try{
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float step=Math.Min(box.Width/5f,box.Height),radius=step*.43f;
            using(var gold=new SolidBrush(dark?Color.FromArgb(255,220,112):Color.FromArgb(255,188,41)))
            using(var edge=new Pen(dark?Color.FromArgb(255,236,167):Color.FromArgb(173,110,12),1))
            using(var blank=new Pen(dark?Color.FromArgb(235,151,188):Color.FromArgb(155,152,163),1)){
                edge.LineJoin=blank.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                PointF[] points=new PointF[10];
                for(int i=0;i<5;i++){
                    for(int k=0;k<10;k++){
                        double a=k*Math.PI/5-Math.PI/2;
                        float size=k%2==0?radius:radius*.49f;
                        points[k]=new PointF(box.X+(i+.5f)*step+size*(float)Math.Cos(a),
                            box.Y+box.Height*.52f+size*(float)Math.Sin(a));
                    }
                    if(i<stars)g.FillPolygon(gold,points);
                    g.DrawPolygon(i<stars?edge:blank,points);
                }
            }
        }finally{g.Restore(saved);}
    }
}
sealed class SakiRatingItem:ToolStripMenuItem
{
    readonly int stars;
    internal SakiRatingItem(int value):base(new string(' ',27))
    {
        stars=value;AccessibleName=value+" / 5";ToolTipText=AccessibleName;
    }
    public override Size GetPreferredSize(Size proposedSize)
    {
        var size=base.GetPreferredSize(proposedSize);
        return new Size(Math.Max(size.Width,145),Math.Max(size.Height,26));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int h=Math.Min(Height-4,(Width-40)/5);
        if(h>0)SakiRatingArt.Draw(e.Graphics,new Rectangle(Width-5*h-7,(Height-h)/2,5*h,h),stars,false);
    }
}
sealed class SakiRatingCaption:Label
{
    internal int Stars;
    protected override void OnPaint(PaintEventArgs e)
    {
        if(Stars==0||Width<92){base.OnPaint(e);return;}
        int h=Math.Min(Math.Min(Height-2,18),Width/9);
        SakiRatingArt.Draw(e.Graphics,new Rectangle(3,(Height-h)/2,5*h,h),Stars,BackColor.GetBrightness()<.55f);
        int left=h*5+9;
        TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(left,0,Width-left-2,Height),ForeColor,
            TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
}

sealed class SakiLoadingBars:Control
{
    internal double Fraction;
    internal bool Finished;
    internal SakiLoadingBars(){DoubleBuffered=true;ResizeRedraw=true;TabStop=false;}
    internal static void Draw(Graphics g,int width,int height,double fraction,bool finished)
    {
        if(width<=0||height<=0)return;
        double t=finished?1:Math.Max(0,Math.Min(1,fraction));
        int start=Math.Max(1,(int)Math.Round(width*39.0/509));
        int marker=Math.Max(1,(int)Math.Round(width*44.0/509));
        // Two full-width layers slide on the same track. White always paints last.
        int travel=(int)Math.Round((width-start)*t);
        int blackX=start-width+travel;
        int whiteX=Math.Max(marker,width-start-travel);
        g.Clear(Color.FromArgb(92,0,0));
        g.FillRectangle(Brushes.Black,blackX,0,width,height);
        using(var light=new SolidBrush(Color.FromArgb(250,249,249)))
            g.FillRectangle(light,whiteX,0,width,height);
        if(finished)using(var red=new SolidBrush(Color.FromArgb(166,0,0)))
            g.FillRectangle(red,0,0,marker,height);
    }
    protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,Width,Height,Fraction,Finished);}
}

sealed class SakiStartup : SakiWindow
{
    readonly Label info=new Label{Dock=DockStyle.Fill,ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(14,0,0,0)};
    readonly SakiLoadingBars bar=new SakiLoadingBars();
    readonly System.Windows.Forms.Timer animation=new System.Windows.Forms.Timer{Interval=16};
    readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
    bool ready;
    long coveredAt=-1,redAt=-1;
    internal void Complete()
    {
        if(IsDisposed)return;
        Progress(count);ready=true;
    }
    void Animate(object sender,EventArgs e)
    {
        long time=clock.ElapsedMilliseconds;
        double t=Math.Min(1,time/860.0);
        if(t<1||coveredAt<0){
            bar.Fraction=t*t*(3-2*t);
            bar.Refresh();
            if(t>=1)coveredAt=clock.ElapsedMilliseconds;
            return;
        }
        // Only the preview worker can signal readiness. Keep both final frames visible.
        if(!ready||time-coveredAt<140)return;
        if(redAt<0){
            bar.Finished=true;bar.Refresh();redAt=clock.ElapsedMilliseconds;
        }else if(time-redAt>=300){
            animation.Stop();DialogResult=DialogResult.OK;
        }
    }
    readonly int total,count;
    readonly Bitmap art;
    internal SakiStartup(int total,int count,Rectangle area)
    {
        this.total=total;this.count=count;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        TopMost=true;AutoScaleMode=AutoScaleMode.None;MinimizeBox=false;MaximizeBox=false;
        BackColor=Color.FromArgb(22,20,25);DoubleBuffered=true;
        // Fit the artwork within half the monitor work area, preserving 16:9.
        double scale=Math.Min(1,Math.Min(area.Width/3840.0,area.Height/2160.0));
        int height=(int)(1080*scale);
        int barHeight=Math.Max(8,(int)Math.Round(1920*scale*13/509));
        ClientSize=new Size((int)(1920*scale),height+41+barHeight);
        Location=new Point(area.X+(area.Width-Width)/2,area.Y+(area.Height-Height)/2);
        string file=Path.Combine(Application.StartupPath,"Resources","SAKI_Splash.png");
        try{if(File.Exists(file))using(var source=Image.FromFile(file))art=new Bitmap(source);}
        catch(Exception ex){System.Diagnostics.Trace.TraceWarning("Splash artwork: {0}",ex.Message);}
        var picture=new PictureBox{Dock=DockStyle.Top,Height=height,Image=art,SizeMode=PictureBoxSizeMode.Zoom};
        var cancel=new Button{Dock=DockStyle.Right,Width=98,Text=SakiText.Cancel,FlatStyle=FlatStyle.Flat,ForeColor=Color.White};
        cancel.FlatAppearance.BorderSize=0;cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
        var footer=new Panel{Dock=DockStyle.Bottom,Height=41};
        footer.Controls.Add(info);footer.Controls.Add(cancel);
        Controls.Add(footer);Controls.Add(picture);
        if(art==null)picture.Controls.Add(new Label{Dock=DockStyle.Fill,Text="SAKI | Absolute CINEMA!",TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.White,Font=new Font("Segoe UI",22,FontStyle.Bold)});
        bar.SetBounds(0,height,ClientSize.Width,barHeight);Controls.Add(bar);bar.BringToFront();Progress(0);
        animation.Tick+=Animate;
        Shown+=delegate{clock.Start();animation.Start();Update();};
    }
    internal void Progress(int done)
    {
        if(IsDisposed)return;
        info.Text=String.Format(SakiText.StartingBatch,total,done,count);
    }
    protected override void Dispose(bool disposing){if(disposing){animation.Dispose();if(art!=null)art.Dispose();}base.Dispose(disposing);}
}

sealed class SakiPhotoEditorForm : SakiWindow
{
    #region State and initialization

    const int BlockSize=9, InitialSlotCount=BlockSize*3;
    int SlotCount{get{return slotPhotos.Length;}}
    readonly List<string> paths;
    int[] slotPhotos=new int[InitialSlotCount];
    bool[] failedSlots=new bool[InitialSlotCount];
    Rectangle[] slotBounds=new Rectangle[InitialSlotCount];
    readonly VScrollBar galleryScroll=new VScrollBar{Dock=DockStyle.Left,Visible=false};
    readonly System.Windows.Forms.Timer galleryLoadTimer=new System.Windows.Forms.Timer{Interval=85};
    Panel galleryHost;
    bool galleryReady,arrangingGallery,syncingScroll;
    int galleryHeight=1,windowStart,windowEnd,pendingFocus=-1,galleryJump=-1;
    SakiGalleryGeometry galleryGeometry;
    Bitmap[] originals = new Bitmap[InitialSlotCount];
    Bitmap[] alignedOriginals = new Bitmap[InitialSlotCount];
    readonly Dictionary<string,SakiGeometry> geometry=new Dictionary<string,SakiGeometry>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,SakiRetouchRecipe> retouch=new Dictionary<string,SakiRetouchRecipe>(StringComparer.OrdinalIgnoreCase);
    List<SakiBatchFrame> history=new List<SakiBatchFrame>();
    Icon editorIcon;
    int historyIndex=-1;bool historyPaused;
    readonly Button undoButton=new Button{Text=SakiText.Undo,Width=55,Height=30,Enabled=false};
    readonly Button redoButton=new Button{Text=SakiText.Redo,Width=55,Height=30,Enabled=false};
    readonly Button wbButton=new Button{Text="WB",Width=52,Height=30,Enabled=false};
    SakiLensEdit lensEdit;
    readonly Button blurButton=new Button{Enabled=false};
    readonly Button perspectiveButton=new Button{Enabled=false};
    readonly Button lensButton=new Button{Text="Lens",Width=52,Height=30,Enabled=false};
    readonly Button caButton=new Button{Text="CA",Width=52,Height=30,Enabled=false};
    readonly Button redEyeButton=new Button{Text="Red Eye",Width=52,Height=30,Enabled=false};
    readonly Button spotButton=new Button{Text="Spot",Width=56,Height=30,Enabled=false};
    readonly Button localButton=new Button{Text="Local",Width=60,Height=30,Enabled=false};
    readonly CheckBox histogramButton=new CheckBox{Text="Histogram",Appearance=Appearance.Button,TextAlign=ContentAlignment.MiddleCenter,Width=82,Height=30};
    readonly SakiRgbHistogram histogram=new SakiRgbHistogram{Dock=DockStyle.Fill,Visible=false};
    SakiRawFrame[] rawOriginals=new SakiRawFrame[InitialSlotCount];
    bool[] originalStandard=new bool[InitialSlotCount];
    readonly ComboBox rawMode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=124,Margin=new Padding(6,5,2,0)};
    readonly Button cameraPreview=new Button{Text="Camera Preview",Width=112,Height=28,Margin=new Padding(2,3,2,3),Enabled=false};
    readonly SakiRawPreviewCache rawCache=new SakiRawPreviewCache(48L*1024*1024);
    bool pageLoading;
    int pageRevision;
    System.ComponentModel.BackgroundWorker pageWorker;
    sealed class PageTile
    {
        internal int Index,Slot,MaxSide;
        internal string Path, Key;
        internal Bitmap Image,Edited,Aligned;
        internal SakiRawFrame Raw;
        internal SakiPhotoSettings PreviewSettings;
        internal Exception Error;
        internal string Backend,BackendDetail;
        internal bool Cached,Standard;
        internal void DisposeImages()
        {
            if(Image!=null)Image.Dispose();
            if(Edited!=null)Edited.Dispose();
            if(Aligned!=null)Aligned.Dispose();
            Image=Edited=Aligned=null;
        }
    }
    SakiComparePictureBox[] views = new SakiComparePictureBox[InitialSlotCount];
    Label[] captions = new Label[InitialSlotCount];
    readonly ToolTip tips = new ToolTip();
    Image cinemaLogo;
    SakiPhotoPreset selectedPreset;
    SakiCube selectedLut;
    readonly List<SakiCube> importedLuts=new List<SakiCube>();
    readonly Label presetName=new Label {Text=SakiText.NoneOriginal,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
    readonly SakiPreviewCache thumbCache=new SakiPreviewCache(45,48L*1024*1024);
    readonly SakiPreviewCache largeCache=new SakiPreviewCache(5,72L*1024*1024);
    readonly int[] hueValues=new int[7],hueSatValues=new int[7],hueLightValues=new int[7];
    int hueRangeIndex;
    readonly SakiPhotoSlider hueShift=new SakiPhotoSlider("Hue (degrees)",-180,180,0,1);
    readonly SakiPhotoSlider hueSat=new SakiPhotoSlider("Range sat.",-100,100,0,1);
    readonly SakiPhotoSlider hueLight=new SakiPhotoSlider("Lightness",-100,100,0,1);
    readonly SakiPhotoSlider hueOverlap=new SakiPhotoSlider("Overlap (%)",0,100,0,1);
    readonly ComboBox hueRange=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList};
    readonly SakiPhotoSlider strength = new SakiPhotoSlider(SakiText.Strength,0,100,100,1);
    readonly SakiPhotoCurve curve = new SakiPhotoCurve { Dock=DockStyle.Fill };
    readonly SakiPhotoSlider black = new SakiPhotoSlider("Black point",0,254,0,1);
    readonly SakiPhotoSlider white = new SakiPhotoSlider("White point",1,255,255,1);
    readonly SakiPhotoSlider gamma = new SakiPhotoSlider("Gamma",2,30,10,10);
    readonly SakiPhotoSlider brightness = new SakiPhotoSlider("Brightness",-100,100,0,1);
    readonly SakiPhotoSlider contrast = new SakiPhotoSlider(SakiText.Contrast,-100,100,0,1);
    readonly SakiPhotoSlider saturation = new SakiPhotoSlider(SakiText.Saturation,-100,100,0,1);
    readonly SakiPhotoSlider exposure = new SakiPhotoSlider(SakiText.ExposureEv,-40,40,0,10);
    readonly SakiPhotoSlider smartPhotometry=new SakiPhotoSlider(SakiText.SmartPhotometry,0,100,0,1);
    readonly SakiPhotoSlider temperature=new SakiPhotoSlider(SakiText.Temperature,-100,100,0,1);
    readonly SakiPhotoSlider highlights=new SakiPhotoSlider(SakiText.Highlights,-100,100,0,1);
    readonly SakiPhotoSlider shadows=new SakiPhotoSlider(SakiText.Shadows,-100,100,0,1);
    readonly SakiPhotoSlider vibrance=new SakiPhotoSlider("Vibrance",-100,100,0,1);
    readonly SakiPhotoSlider hdr=new SakiPhotoSlider("HDR Effect",0,100,0,1);
    readonly SakiPhotoSlider sharpness=new SakiPhotoSlider("Sharpness",0,100,0,1);
    readonly SakiPhotoSlider clarity=new SakiPhotoSlider(SakiText.Clarity,-100,100,0,1);
    readonly SakiPhotoSlider dehaze=new SakiPhotoSlider("Dehaze",0,100,0,1);
    readonly SakiPhotoSlider natureDetails=new SakiPhotoSlider(SakiText.NatureDetails,0,100,0,1);
    readonly SakiPhotoSlider noiseReduction=new SakiPhotoSlider("Noise reduction",0,100,0,1);
    readonly CheckBox before = new CheckBox { Text=SakiText.ShowOriginals, AutoSize=true, Margin=new Padding(12,8,5,0) };
    readonly CheckBox compare = new CheckBox { Text="Split (B)", Appearance=Appearance.Button, TextAlign=ContentAlignment.MiddleCenter, Width=76,Height=30,Margin=new Padding(4,3,4,3) };
    readonly CheckBox gpu = new CheckBox { Text=SakiText.GpuAuto,Checked=true,AutoSize=true,Margin=new Padding(6,8,0,0) };
    readonly Label pageLabel = new Label { AutoSize=true, Margin=new Padding(12,9,12,0) };
    readonly SakiMetadataPanel metadata = new SakiMetadataPanel(true) { Dock=DockStyle.Fill, Visible=false };
    readonly Button metadataButton = new Button { Text="Info (I)", Width=85, Height=30 };
    readonly Button cropButton = new Button { Text=SakiText.CropC, Width=84, Height=30, Enabled=false };
    readonly Button straightenButton = new Button { Text=SakiText.StraightenH, Width=112, Height=30, Enabled=false };
    readonly CheckBox saveOnExport=new CheckBox{Text=SakiText.SaveXmpOnExport,AutoSize=true,Margin=new Padding(8,7,0,0)};
    readonly Button saveXmp=new Button{Text=SakiText.SaveXmp,Width=85,Height=26};
    readonly Button loadXmp=new Button{Text=SakiText.LoadXmp,Width=85,Height=26,Enabled=false};
    bool lutLibraryLoaded,initialXmpChecked;
    readonly CheckBox preserveMetadata=new CheckBox {Text=SakiText.KeepMetadata,Checked=true,Dock=DockStyle.Fill};
    TableLayoutPanel previewLayout;
    readonly Label selectionLabel = new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, AutoEllipsis=true };
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval=160 };
    int page, activeTile=-1; bool updating, closed;
    int previewRevision;
    int photogramGrain, photogramVignette, photogramBloom;
    int filmIso=400,grainSize=35,grainRoughness=50;
    Panel body;
    SakiPreviewPane photoPane;
    FlowLayoutPanel toolsBar;
    bool expanded;
    bool pendingLayout;
    Panel previewGrid,controlHost;
    Panel[] previewTiles=new Panel[InitialSlotCount];
    SakiPhotoControlStack primaryControls,secondaryControls;
    bool arrangingControls;
    SakiPhotoLargePreview largePreview;
    readonly Dictionary<string,SakiColorRecipe> colorizations=new Dictionary<string,SakiColorRecipe>(StringComparer.OrdinalIgnoreCase);
    readonly Button colorize=new Button {Text=SakiText.SmartColorization,Enabled=false,Dock=DockStyle.Fill,Margin=new Padding(4,8,4,4)};
    readonly Button brushButton=new Button{Enabled=false};
    readonly Button gradeButton=new Button{Enabled=false};
    readonly CheckBox clipping=new CheckBox{Appearance=Appearance.Button};
    readonly SakiPhotoSlider tint=new SakiPhotoSlider(SakiText.Tint,-100,100,0,1);
    readonly ContextMenuStrip exportMenu=new ContextMenuStrip();
    readonly ToolStripButton copyLook=new ToolStripButton(SakiText.Copy);
    readonly ToolStripButton pasteLook=new ToolStripButton(SakiText.Paste);
    readonly ToolStripButton syncSelected=new ToolStripButton(SakiText.ApplyToSelected);
    readonly ToolStripButton syncAll=new ToolStripButton(SakiText.ApplyToAll);
    readonly ToolStripButton selectAll=new ToolStripButton(SakiText.SelectAll);
    readonly Button export=new Button{Text=SakiText.Export2,Dock=DockStyle.Fill,BackColor=Color.FromArgb(192,30,83),
        ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(4,8,4,4)};
    SakiGrade grading;
    SakiPhotoBatch batch;
    readonly SakiHistoryState neutralLook;
    SakiHistoryState copied;
    int panelIndex=-1;
    internal SakiBatchOutput Settings {get;private set;}

    readonly CheckBox multiSelect=new CheckBox{Text=SakiText.MultiSelect,AutoSize=true,Margin=new Padding(5,8,6,0)};
    CheckBox[] picks=new CheckBox[InitialSlotCount];
    readonly Button lowButton=new Button{Enabled=false};
    readonly ContextMenuStrip effects=new ContextMenuStrip();

    internal SakiWorkspace.Session NextSession;
    string sessionPath;
    Dictionary<string,int> ratings=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    readonly ToolStripDropDownButton sessionMenu=new ToolStripDropDownButton(SakiText.SessionMenu);
    bool bulkSelection;
    SakiStartup splash;
    void ReportError(Exception ex){MessageBox.Show(this,ex.Message,"SAKI",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    void SaveSession()
    {
        if(pageLoading||closed)return;
        try{
            using(var dialog=new SaveFileDialog{Title=SakiText.SaveSession,Filter=SakiText.SessionSaveFilter,
                DefaultExt="saki",AddExtension=true,OverwritePrompt=true,RestoreDirectory=true,
                InitialDirectory=SakiWorkspace.SessionDirectory(sessionPath,paths),
                FileName=sessionPath==null?"Session "+DateTime.Now.ToString("yyyy-MM-dd"):Path.GetFileName(SakiWorkspace.NamedSessionPath(sessionPath))}){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                CommitHistory();UseWaitCursor=true;
                var saved=SakiWorkspace.Capture(paths,batch,CurrentFrame(),page,panelIndex,multiSelect.Checked);
                string file=SakiWorkspace.NamedSessionPath(dialog.FileName);
                // Do not silently overwrite a file after appending the required extension.
                if(file!=dialog.FileName&&File.Exists(file)&&MessageBox.Show(this,SakiText.ConfirmSessionOverwrite,
                    "SAKI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                SakiWorkspace.SaveNamed(file,saved);
                sessionPath=file;selectionLabel.Text=SakiText.SessionSaved+" · "+Path.GetFileName(file);
            }
        }catch(Exception ex){ReportError(ex);}finally{UseWaitCursor=false;}
    }
    void OpenNamedSession()
    {
        if(pageLoading||closed)return;
        try{
            using(var dialog=new OpenFileDialog{Title=SakiText.OpenSession,Filter=SakiText.SessionFileFilter,
                CheckFileExists=true,RestoreDirectory=true,InitialDirectory=SakiWorkspace.SessionDirectory(sessionPath,paths)}){
                if(dialog.ShowDialog(this)==DialogResult.OK)ResumeSession(dialog.FileName);
            }
        }catch(Exception ex){ReportError(ex);}
    }
    void ResumeSession(string path=null)
    {
        if(pageLoading||closed)return;
        if(MessageBox.Show(this,path==null?SakiText.ReplaceSession:SakiText.ReplaceWithNamedSession,"SAKI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{
            UseWaitCursor=true;
            var saved=path==null?SakiWorkspace.Read(importedLuts):SakiWorkspace.ReadNamed(path,importedLuts);
            if(saved.Missing!=0&&MessageBox.Show(this,String.Format(SakiText.MissingPhotos,saved.Missing),"SAKI",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            if(saved.SourcePath!=null)SakiWorkspace.Remember(saved.SourcePath);
            NextSession=saved;DialogResult=DialogResult.Retry;
        }catch(Exception ex){ReportError(ex);}finally{UseWaitCursor=false;}
    }
    void RestoreSession(SakiWorkspace.Session saved)
    {
        initialXmpChecked=true;page=saved.Page;sessionPath=saved.SourcePath;
        batch.SetSelection(saved.Selection,saved.Active);
        bulkSelection=true;multiSelect.Checked=saved.Multi;bulkSelection=false;
        int index=0;
        foreach(var state in saved.Looks){
            batch.Looks[index++]=state.Detach();
            foreach(var pair in state.Settings.Geometry)geometry[pair.Key]=pair.Value;
            foreach(var pair in state.Settings.Retouch)retouch[pair.Key]=pair.Value;
            foreach(var pair in state.Settings.Colorizations)colorizations[pair.Key]=pair.Value;
        }
        saved.Looks.Clear();
    }
    void StartEditor(int preferred)
    {
        try{ratings=SakiWorkspace.Ratings();}catch(Exception ex){ReportError(ex);}
        ArrangeControls();
        splash=new SakiStartup(paths.Count,PagePhotoCount(),Screen.FromControl(this).WorkingArea);
        splash.Shown+=delegate{LoadPage(preferred);};
        DialogResult answer;
        try{answer=splash.ShowDialog(this);}
        finally{EndSplash();}
        if(answer!=DialogResult.OK){
            if(pageWorker!=null&&pageWorker.IsBusy)pageWorker.CancelAsync();
            DialogResult=DialogResult.Cancel;return;
        }
        PresentWindow();ScheduleLayout();FinishPageDisplay();
    }
    void EndSplash()
    {
        if(splash==null)return;
        splash.Dispose();splash=null;
    }
    void ChangeSelection(int mode,int stars)
    {
        if(pageLoading||closed)return;
        CommitHistory();
        var flags=new List<bool>(paths.Count);
        for(int i=0;i<paths.Count;i++)
            flags.Add(mode==1?!batch.IsSelected(i):mode==2?Stars(paths[i])==stars:mode==3);
        batch.SetSelection(flags,panelIndex);
        bulkSelection=true;multiSelect.Checked=true;bulkSelection=false;
        int tile=batch.IsSelected(panelIndex)?activeTile:FirstSelected();
        if(tile<0&&batch.Count>0&&mode==2){
            int first=flags.IndexOf(true);
            page=first/BlockSize;LoadPage(first%BlockSize);return;
        }
        ActivateTile(tile);
    }
    int Stars(string file){int value;return ratings.TryGetValue(file,out value)?value:0;}
    void SetPhotoTitle(int index,string path)
    {
        var title=(SakiRatingCaption)captions[index];
        title.Stars=Stars(path);title.Text=Path.GetFileName(path);
        title.AccessibleName=title.Text+" "+title.Stars+" / 5";title.Invalidate();
    }
    List<string> ContextFiles(int index)
    {
        var files=new List<string>();
        if(!batch.IsSelected(index)||(!multiSelect.Checked&&batch.Count==paths.Count))files.Add(paths[index]);
        else foreach(int i in batch.Targets(false))files.Add(paths[i]);
        return files;
    }
    void RatePhotos(List<string> files,int stars)
    {
        try{
            ratings=SakiWorkspace.Rate(files,stars);
            for(int i=0;i<SlotCount;i++)if(originals[i]!=null)SetPhotoTitle(i,paths[PhotoAt(i)]);
        }catch(Exception ex){ReportError(ex);}
    }
    void PhotoOptions(int index)
    {
        effects.Items.Add(SakiText.SelectAll,null,delegate{SelectEverything();});
        effects.Items.Add(SakiText.DeselectAll,null,delegate{ChangeSelection(0,0);});
        effects.Items.Add(SakiText.InvertSelection,null,delegate{ChangeSelection(1,0);});
        var files=ContextFiles(index);
        var rate=new ToolStripMenuItem(SakiText.RatingMenu+" ("+files.Count+")");
        var filter=new ToolStripMenuItem(SakiText.SelectRating);
        int current=Stars(paths[index]);bool uniform=files.TrueForAll(delegate(string f){return Stars(f)==current;});
        for(int i=5;i>=0;i--){
            int n=i;
            var item=i==0?new ToolStripMenuItem(SakiText.ClearRating):new SakiRatingItem(n);
            item.Checked=uniform&&current==i;
            item.Click+=delegate{RatePhotos(files,n);};rate.DropDownItems.Add(item);
            var byRating=i==0?new ToolStripMenuItem(SakiText.NoStars):new SakiRatingItem(n);
            byRating.Click+=delegate{ChangeSelection(2,n);};filter.DropDownItems.Add(byRating);
        }
        effects.Items.Add(filter);effects.Items.Add(new ToolStripSeparator());effects.Items.Add(rate);
        effects.Items.Add(SakiText.OpenInExplorer+" ("+files.Count+")",null,delegate{
            try{SakiExplorerSelection.Open(this,files);}catch(Exception ex){ReportError(ex);}
        });
        effects.Items.Add(new ToolStripSeparator());
        AddSessionCommands(effects.Items,delegate{return files;});
        effects.Items.Add(new ToolStripSeparator());
    }
    internal SakiPhotoEditorForm(List<string> files,SakiWorkspace.Session saved=null)
    {
        paths = new List<string>(files);
        for(int i=0;i<SlotCount;i++)slotPhotos[i]=-1;
        Text="SAKI | Absolute CINEMA! - "+paths.Count+SakiText.Images2+(paths.Exists(SakiRaw.IsRaw)?" | RAW Float32 (CPU)":"");
        StartPosition=FormStartPosition.CenterScreen; BackColor=Color.White;
        Font=new Font("Segoe UI",9f); AutoScaleMode=AutoScaleMode.Font;
        Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(1200,Math.Max(680,work.Width-70)),Math.Min(960,Math.Max(480,work.Height-70)));
        MinimumSize=new Size(990,660);
        WindowState=FormWindowState.Maximized;
        LoadEditorIcon();
        BuildLayout(); WireEvents();
        neutralLook=new SakiHistoryState(Snapshot(false),curve.CapturePoints()).Detach();
        batch=new SakiPhotoBatch(paths.Count,neutralLook);
        if(saved!=null)RestoreSession(saved);
        CommitHistory();
        Shown+=delegate{StartEditor(saved==null||saved.Active<0?-1:saved.Active%9);};
    }

    void LoadEditorIcon()
    {
        string file=Path.Combine(Application.StartupPath,"AbsoluteCinema.ico");
        if(!File.Exists(file))return;
        try{editorIcon=new Icon(file);Icon=editorIcon;}
        catch(Exception ex){System.Diagnostics.Trace.TraceWarning(SakiText.WindowIcon+ex.Message);}
    }

    #endregion

    #region Controls

    static Label Heading(string text)
    { return new Label { Text=text, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, Font=new Font("Segoe UI",10f,FontStyle.Bold), ForeColor=Color.FromArgb(80,30,49) }; }
    static void AddRow(SakiPhotoControlStack stack,Control control,int height)
    {stack.AddRow(control,height);}
    void BuildLayout()
    {
        TableLayoutPanel root=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, Padding=new Padding(0,12,12,12), BackColor=Color.White };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Percent,100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        body=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,3,3,3)};
        BuildPreview();BuildControls();
        body.Controls.Add(previewLayout);body.Controls.Add(controlHost);
        root.Controls.Add(body,0,0);
        TableLayoutPanel footer=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=new Padding(15,3,3,3) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,168)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160)); footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));
        tips.SetToolTip(preserveMetadata,SakiText.CopySupportedDescriptiveAndCaptureMetadata);
        Button cancel=new Button { Text=SakiText.Cancel,Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel,Margin=new Padding(4,8,4,4) };
        Button reset=new Button { Text=SakiText.ResetSelected,Dock=DockStyle.Fill,Margin=new Padding(4,8,4,4),DialogResult=DialogResult.None };
        reset.Click += delegate { ResetAll(); };
        colorize.Click += delegate { OpenColorizer(); };
        tips.SetToolTip(colorize,SakiText.ColorizeTheSelectedPhotographOtherPhotographs);
        export.FlatAppearance.BorderSize=0;
        export.Click+=delegate{ChooseExport();};
        tips.SetToolTip(export,SakiText.ExportEachPhotoWithItsOwn);
        footer.Controls.Add(preserveMetadata,0,0); footer.Controls.Add(cancel,1,0); footer.Controls.Add(colorize,2,0); footer.Controls.Add(reset,3,0); footer.Controls.Add(export,4,0); root.Controls.Add(footer,0,1);
        Controls.Add(root); CancelButton=cancel;
        body.ClientSizeChanged+=delegate{ArrangeControls();ScheduleLayout();};
        ResizeEnd+=delegate{ScheduleLayout();};
        SizeChanged+=delegate{ScheduleLayout();};
    }
    // Maximize/restore can send intermediate client sizes before the Form has
    // finished docking its rows. Reconcile once on the UI queue, without reloading files.
    void ScheduleLayout()
    {
        if(closed||pendingLayout||Disposing||IsDisposed||!IsHandleCreated||WindowState==FormWindowState.Minimized)return;
        pendingLayout=true;
        BeginInvoke((Action)delegate{
            pendingLayout=false;
            if(closed||Disposing||IsDisposed||WindowState==FormWindowState.Minimized)return;
            if(body.Parent!=null)body.Parent.PerformLayout();
            ArrangeControls();
            previewLayout.PerformLayout();
            photoPane.Reflow();
            photoPane.Stage.PerformLayout();
            LayoutPreviewTiles();
            photoPane.Invalidate(true);
            controlHost.Invalidate(true);
        });
    }
    void BuildPreview()
    {
        var panel=new TableLayoutPanel {ColumnCount=1,RowCount=5,Margin=Padding.Empty};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,30)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute,38)); panel.RowStyles.Add(new RowStyle(SizeType.Percent,100)); panel.RowStyles.Add(new RowStyle(SizeType.Absolute,26));
        previewLayout=panel;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute,0));
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(15,0,0,0)};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        selectionLabel.ForeColor=Color.FromArgb(112,26,58);
        header.Controls.Add(selectionLabel,0,0);
        var xmpBar=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Dock=DockStyle.Fill,Margin=Padding.Empty};
        saveXmp.Margin=loadXmp.Margin=new Padding(2,1,2,1);
        xmpBar.Controls.AddRange(new Control[]{saveXmp,loadXmp,saveOnExport});header.Controls.Add(xmpBar,1,0);panel.Controls.Add(header,0,0);
        tips.SetToolTip(saveXmp,SakiText.SaveEachSelectedPhotoToIts);
        tips.SetToolTip(loadXmp,SakiText.RestoreTheActivePhotoOnlyCtrl);
        tips.SetToolTip(saveOnExport,SakiText.AlsoSaveEditableXmpRecipesBefore);
        saveXmp.Click+=delegate{SaveAdjustments(true);};loadXmp.Click+=delegate{LoadAdjustments(false);};
        FlowLayoutPanel nav=toolsBar=new FlowLayoutPanel { Dock=DockStyle.Fill,WrapContents=true,AutoScroll=false,Margin=new Padding(15,0,0,0) };
        ConfigureToolbarIcons();
        nav.Controls.AddRange(new Control[]{pageLabel,multiSelect,before,undoButton,redoButton,compare,metadataButton,cropButton,straightenButton,wbButton,caButton,lensButton,perspectiveButton,blurButton,spotButton,redEyeButton,localButton,brushButton,gradeButton,histogramButton,clipping,lowButton});
        tips.SetToolTip(multiSelect,SakiText.CheckPhotosAcrossPagesClickTo);
        multiSelect.CheckedChanged+=delegate{SwitchMulti();};
        tips.SetToolTip(lowButton,SakiText.LowprofileTip);
        lowButton.Click+=delegate{ReviewLowprofile();};
        ConfigureRawControls(nav);panel.Controls.Add(nav,0,1);
        pageLabel.TextChanged+=delegate{ArrangeTools();};
        undoButton.Click+=delegate{MoveHistory(-1);};redoButton.Click+=delegate{MoveHistory(1);};
        wbButton.Click+=delegate{OpenRetouch(SakiRetouchMode.WhiteBalance);};
        caButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Aberration);};
        blurButton.Click+=delegate{OpenRetouch(SakiRetouchMode.LensBlur);};
        perspectiveButton.Click+=delegate{OpenPerspective();};
        tips.SetToolTip(perspectiveButton,SakiText.QuadTool);
        tips.SetToolTip(blurButton,SakiText.BlurTool);
        lensButton.Click+=delegate{OpenLens();};
        tips.SetToolTip(lensButton,SakiText.LensCorrectionManualSelectedPhotos);
        spotButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Spot);};
        redEyeButton.Click+=delegate{OpenRetouch(SakiRetouchMode.RedEye);};
        tips.SetToolTip(redEyeButton,SakiText.RedEyeRemovalSelectedPhoto);
        localButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Local);};
        brushButton.Click+=delegate{OpenRetouch(SakiRetouchMode.Brush);};
        gradeButton.Click+=delegate{OpenGrade();};
        clipping.CheckedChanged+=delegate{UpdateClipping();};
        tips.SetToolTip(brushButton,SakiText.AdjustmentBrushKActivePhotoOnly);
        tips.SetToolTip(gradeButton,SakiText.ColorGradingShadowsMidtonesAndHighlights);
        tips.SetToolTip(clipping,SakiText.ClippingWarningJRedHighlightsBlue);
        histogramButton.CheckedChanged+=delegate{previewLayout.RowStyles[4].Height=histogramButton.Checked?115:0;histogram.Visible=histogramButton.Checked;RefreshHistogram();};
        tips.SetToolTip(wbButton,SakiText.WhiteBalanceEyedropperSelectedPhoto);tips.SetToolTip(caButton,SakiText.LateralChromaticAberrationCorrectionSelectedPhoto);
        tips.SetToolTip(spotButton,SakiText.SpotRemovalFeatheredCloningSelectedPhoto);tips.SetToolTip(localButton,SakiText.MasksTool);
        tips.SetToolTip(undoButton,SakiText.UndoLastEditingStepCtrlZ);tips.SetToolTip(redoButton,SakiText.RedoEditingStepCtrlY);
        cropButton.Click += delegate { OpenGeometry(false); };
        straightenButton.Click += delegate { OpenGeometry(true); };
        tips.SetToolTip(cropButton,SakiText.CropTheSelectedPhotographC);
        tips.SetToolTip(straightenButton,SakiText.CorrectTheSelectedPhotographSHorizon);
        tips.SetToolTip(compare,SakiText.CompareTheOriginalAndEditedPreview);
        previewGrid=new Panel {Dock=DockStyle.Fill,BackColor=Color.White,Margin=Padding.Empty,AutoScroll=false};
        for(int i=0;i<SlotCount;i++)CreateGalleryTile(i);
        previewGrid.SizeChanged += delegate {LayoutPreviewTiles();};
        photoPane=new SakiPreviewPane(metadata);
        galleryHost=new Panel{Dock=DockStyle.Fill,BackColor=Color.White,Margin=Padding.Empty};
        galleryHost.Controls.Add(previewGrid);galleryHost.Controls.Add(galleryScroll);
        galleryScroll.Width=SystemInformation.VerticalScrollBarWidth;
        galleryScroll.AccessibleName=SakiText.GalleryScrollTip;
        tips.SetToolTip(galleryScroll,SakiText.GalleryScrollTip);
        previewGrid.MouseWheel+=GalleryWheel;
        galleryHost.MouseWheel+=GalleryWheel;
        photoPane.Stage.Controls.Add(galleryHost);
        panel.Controls.Add(photoPane,0,2);panel.Controls.Add(BuildSelectionBar(),0,3);
        histogram.Margin=new Padding(15,histogram.Margin.Top,histogram.Margin.Right,histogram.Margin.Bottom);panel.Controls.Add(histogram,0,4);
        metadataButton.Click += delegate { ToggleMetadata(); };
    }
    void ConfigureRawControls(FlowLayoutPanel nav)
    {
        if(!paths.Exists(SakiRaw.IsRaw))return;
        rawMode.Items.AddRange(new object[]{SakiText.StandardRaw,SakiText.NeutralRaw});rawMode.SelectedIndex=0;
        nav.Controls.Add(rawMode);nav.Controls.Add(cameraPreview);
        tips.SetToolTip(rawMode,SakiText.RawBaseDevelopmentForSelectedPhotos);
        tips.SetToolTip(cameraPreview,SakiText.ShowTheCameraSEmbeddedJpeg);
        rawMode.SelectedIndexChanged+=delegate{if(!updating&&!closed){InvalidateLargePreview();timer.Stop();CommitHistory();RenderPreviews();}};
        cameraPreview.Click+=delegate{ShowCameraPreview();};
    }
    void ShowCameraPreview()
    {
        if(pageLoading||activeTile<0||rawOriginals[activeTile]==null)return;
        string path=paths[PhotoAt(activeTile)];
        try{using(Bitmap image=SakiRaw.CameraJpeg(path))
            using(var form=new SakiWindow{Text=SakiText.CameraPreviewEmbeddedJpeg+Path.GetFileName(path),StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(900,620),BackColor=Color.Black}){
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
        SakiToolbarIcons.Bind(cropButton,SakiToolbarIcons.Glyph.Crop,SakiText.CropC,null);
        SakiToolbarIcons.Bind(straightenButton,SakiToolbarIcons.Glyph.Straighten,SakiText.StraightenH,null);
        SakiToolbarIcons.Bind(wbButton,SakiToolbarIcons.Glyph.WhiteBalance,"White balance eyedropper",null);
        SakiToolbarIcons.Bind(caButton,SakiToolbarIcons.Glyph.Aberration,SakiText.ChromaticAberration,null);
        SakiToolbarIcons.Bind(perspectiveButton,SakiToolbarIcons.Glyph.Quad,SakiText.QuadTool,null);
        SakiToolbarIcons.Bind(blurButton,SakiToolbarIcons.Glyph.Iris,SakiText.BlurTool,null);
        SakiToolbarIcons.Bind(lensButton,SakiToolbarIcons.Glyph.Lens,SakiText.LensCorrection,null);
        SakiToolbarIcons.Bind(spotButton,SakiToolbarIcons.Glyph.Spot,SakiText.SpotRemoval,null);
        SakiToolbarIcons.Bind(redEyeButton,SakiToolbarIcons.Glyph.RedEye,SakiText.RedEyeRemoval,null);
        SakiToolbarIcons.Bind(localButton,SakiToolbarIcons.Glyph.Local,SakiText.MasksTool,null);
        SakiToolbarIcons.Bind(lowButton,SakiToolbarIcons.Glyph.Lowprofile,SakiText.LowProfile,null);
        SakiToolbarIcons.Bind(brushButton,SakiToolbarIcons.Glyph.Brush,"Adjustment Brush (K)",null);
        SakiToolbarIcons.Bind(gradeButton,SakiToolbarIcons.Glyph.Grade,SakiText.ColorGrading,null);
        SakiToolbarIcons.Bind(clipping,SakiToolbarIcons.Glyph.Warning,"Clipping Warning (J)",delegate{return clipping.Checked;});
        SakiToolbarIcons.Bind(histogramButton,SakiToolbarIcons.Glyph.Histogram,SakiText.RgbHistogram,delegate{return histogramButton.Checked;});
        undoButton.Margin=new Padding(0,3,5,3);redoButton.Margin=new Padding(0,3,7,3);
        before.Margin=new Padding(4,8,10,0);
        tips.SetToolTip(metadataButton,"Image metadata (I)");tips.SetToolTip(histogramButton,SakiText.RgbHistogram);
    }
    void ToggleMetadata()
    {
        photoPane.Configure(!photoPane.HasInfo,largePreview!=null);ScheduleLayout();
        RefreshMetadata();
    }
    void RefreshMetadata()
    {
        int selected=PhotoAt(activeTile);
        if(photoPane.HasInfo) metadata.SetPath(!pageLoading&&activeTile>=0&&selected<paths.Count?paths[selected]:null);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==(Keys.Control|Keys.C)||keyData==(Keys.Control|Keys.V)){
            Control focus=ActiveControl;
            if(metadata.ContainsFocus)return base.ProcessCmdKey(ref msg,keyData);
            while(focus is ContainerControl&&!(focus is UpDownBase)){
                Control child=((ContainerControl)focus).ActiveControl;
                if(child==null||child==focus)break;
                focus=child;
            }
            if(!(focus is TextBoxBase)&&!(focus is UpDownBase)&&!(focus is ComboBox)){
                if(keyData==(Keys.Control|Keys.C))CopyLook();else SyncLook(false,true);
                return true;
            }
        }
        if(keyData==(Keys.Control|Keys.Shift|Keys.C)){CopyLook();return true;}
        if(keyData==(Keys.Control|Keys.Shift|Keys.V)){SyncLook(false,true);return true;}
        if(keyData==(Keys.Control|Keys.A)){SelectEverything();return true;}
        int zoom=SakiZoomView.Shortcut(keyData);
        if(zoom>=0&&activeTile>=0&&!pageLoading){
            OpenLargePreview();
            if(largePreview!=null&&!largePreview.IsDisposed)largePreview.ZoomCommand(zoom);
            return true;
        }
        if(keyData==Keys.F11&&largePreview!=null){ToggleExpansion();return true;}
        if(keyData==Keys.J){clipping.Checked=!clipping.Checked;return true;}
        if(keyData==Keys.P){OpenPerspective();return true;}
        if(keyData==Keys.L){OpenRetouch(SakiRetouchMode.LensBlur);return true;}
        if(keyData==Keys.S){OpenRetouch(SakiRetouchMode.Sky);return true;}
        if(keyData==Keys.M){OpenRetouch(SakiRetouchMode.Local);return true;}
        if(keyData==Keys.K){OpenRetouch(SakiRetouchMode.Brush);return true;}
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
    int PagePhotoCount(){return Math.Max(0,Math.Min(BlockSize,paths.Count-page*BlockSize));}
    int PhotoAt(int slot){return slot>=0&&slot<SlotCount?slotPhotos[slot]:-1;}
    int SlotFor(int index)
    {
        return index<0||index>=paths.Count?-1:Array.IndexOf(slotPhotos,index);
    }
    int BlockCount(){return Math.Max(1,(paths.Count+BlockSize-1)/BlockSize);}
    int ScrollLimit(){return Math.Max(0,galleryScroll.Maximum-galleryScroll.LargeChange+1);}
    void SetScrollGeometry(int target)
    {
        syncingScroll=true;
        try{
            galleryHeight=Math.Max(1,previewGrid.ClientSize.Height);
            galleryScroll.Maximum=Math.Max(0,galleryGeometry.TotalHeight-1);
            galleryScroll.LargeChange=galleryHeight;
            galleryScroll.SmallChange=Math.Max(1,galleryHeight/12);
            galleryScroll.Value=Math.Max(0,Math.Min(ScrollLimit(),target));
            page=galleryGeometry.BlockAt(galleryScroll.Value);
        }finally{syncingScroll=false;}
    }
    void GalleryWheel(object sender,MouseEventArgs e)
    {
        if(closed||!galleryReady||largePreview!=null||ScrollLimit()==0||e.Delta==0)return;
        if((ModifierKeys&(Keys.Control|Keys.Alt|Keys.Shift))!=0)return;
        int step=(int)Math.Round(e.Delta/120.0*galleryScroll.SmallChange);
        galleryScroll.Value=Math.Max(0,Math.Min(ScrollLimit(),galleryScroll.Value-step));
        var handled=e as HandledMouseEventArgs;
        if(handled!=null)handled.Handled=true;
    }
    void GalleryScrolled()
    {
        if(syncingScroll||arrangingGallery||closed||!galleryReady||galleryGeometry==null)return;
        if(galleryGeometry.BlockAt(galleryScroll.Value)!=page)pendingFocus=-1;
        LayoutPreviewTiles();
        UpdateGalleryFocus();
    }
    void ResetGallerySlots()
    {
        pageRevision++;
        if(pageWorker!=null&&pageWorker.IsBusy)pageWorker.CancelAsync();
        for(int i=0;i<SlotCount;i++){
            ClearTile(i);slotPhotos[i]=-1;failedSlots[i]=false;slotBounds[i]=Rectangle.Empty;
            previewTiles[i].Visible=false;
        }
        windowStart=windowEnd=0;galleryGeometry=null;
    }
    void CreateGalleryTile(int index)
    {
        var tile=new Panel{BackColor=Color.White,Visible=false};previewTiles[index]=tile;
        views[index]=new SakiComparePictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White,Margin=Padding.Empty,Cursor=Cursors.Hand};
        captions[index]=new SakiRatingCaption{Dock=DockStyle.Bottom,Height=20,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty,ForeColor=Color.DimGray};
        BuildPhotoTile(index,tile);
    }
    void EnsureGallerySlots(int required)
    {
        if(required<=SlotCount)return;
        int old=SlotCount;
        Array.Resize(ref slotPhotos,required);Array.Resize(ref failedSlots,required);Array.Resize(ref slotBounds,required);
        Array.Resize(ref originals,required);Array.Resize(ref alignedOriginals,required);
        Array.Resize(ref rawOriginals,required);Array.Resize(ref originalStandard,required);
        Array.Resize(ref views,required);Array.Resize(ref captions,required);
        Array.Resize(ref previewTiles,required);Array.Resize(ref picks,required);
        for(int i=old;i<required;i++){slotPhotos[i]=-1;CreateGalleryTile(i);}
    }
    void AssignGalleryWindow()
    {
        int first=page*BlockSize;
        int last=Math.Min(paths.Count,(galleryGeometry.BlockAt(galleryScroll.Value+galleryHeight-1)+1)*BlockSize);
        if(pendingFocus>=0){
            first=Math.Min(first,pendingFocus/BlockSize*BlockSize);
            last=Math.Min(paths.Count,Math.Max(last,(pendingFocus/BlockSize+1)*BlockSize));
        }
        int capacity=Math.Max(InitialSlotCount,last-first);
        int next=Math.Min(paths.Count,last+BlockSize);
        if(next-first<=capacity)last=next;
        int previous=Math.Max(0,first-BlockSize);
        if(last-previous<=capacity)first=previous;
        if(first==windowStart&&last==windowEnd)return;
        if(!pageLoading)CommitHistory();
        pageRevision++;
        if(pageWorker!=null&&pageWorker.IsBusy)pageWorker.CancelAsync();
        for(int i=0;i<SlotCount;i++){
            int index=PhotoAt(i);
            if(index<0||(index>=first&&index<last))continue;
            if(i==activeTile){activeTile=panelIndex=-1;}
            ClearTile(i);slotPhotos[i]=-1;failedSlots[i]=false;slotBounds[i]=Rectangle.Empty;
            previewTiles[i].Visible=false;
        }
        EnsureGallerySlots(last-first);
        windowStart=first;windowEnd=last;
        for(int index=first;index<last;index++){
            if(SlotFor(index)>=0)continue;
            int slot=Array.IndexOf(slotPhotos,-1);
            slotPhotos[slot]=index;
            SetPhotoTitle(slot,paths[index]);
            tips.SetToolTip(views[slot],paths[index]);tips.SetToolTip(captions[slot],paths[index]);
        }
        UpdateSelection();
        ScheduleGalleryLoad();
    }
    void MeasureGallery()
    {
        int footer=picks[0].Parent.Height;
        int spacing=Math.Max(4,footer/3);
        if(galleryGeometry==null)galleryGeometry=new SakiGalleryGeometry(paths.Count,BlockSize);
        galleryGeometry.Resize(previewGrid.ClientSize,spacing,footer);
        for(int slot=0;slot<SlotCount;slot++){
            int index=PhotoAt(slot);
            Image image=views[slot].Image??originals[slot];
            if(index>=0&&image!=null)galleryGeometry.Record(index,image.Size);
        }
        galleryGeometry.Reflow();
    }
    void LayoutPreviewTiles()
    {
        if(previewGrid==null||previewTiles[InitialSlotCount-1]==null||closed||!galleryReady||arrangingGallery)return;
        arrangingGallery=true;
        try{
            int anchor=galleryGeometry==null?galleryJump:galleryGeometry.BlockAt(galleryScroll.Value);
            double fraction=galleryGeometry==null?0:galleryGeometry.Fraction(anchor,galleryScroll.Value);
            bool atEnd=galleryGeometry!=null&&ScrollLimit()>0&&galleryScroll.Value==ScrollLimit();
            galleryScroll.Visible=BlockCount()>1;
            MeasureGallery();
            int target=galleryJump>=0?galleryGeometry.Top(galleryJump):
                atEnd?galleryGeometry.TotalHeight:galleryGeometry.Offset(Math.Max(0,anchor),fraction);
            galleryJump=-1;
            SetScrollGeometry(target);
            AssignGalleryWindow();
            for(int slot=0;slot<SlotCount;slot++)
                slotBounds[slot]=PhotoAt(slot)<0?Rectangle.Empty:galleryGeometry.Bounds(PhotoAt(slot));
            PositionGalleryTiles();
        }finally{arrangingGallery=false;}
    }
    bool SlotVisible(int slot)
    {
        if(PhotoAt(slot)<0)return false;
        var box=slotBounds[slot];
        long top=(long)box.Y-galleryScroll.Value;
        return box.Width>0&&box.Height>0&&top<galleryHeight&&top+box.Height>0;
    }
    void PositionGalleryTiles()
    {
        int first=paths.Count,last=-1;
        previewGrid.SuspendLayout();
        try{
            for(int slot=0;slot<SlotCount;slot++){
                Panel tile=previewTiles[slot];
                if(!SlotVisible(slot)){tile.Visible=false;continue;}
                int index=PhotoAt(slot);
                var box=slotBounds[slot];box.Y-=galleryScroll.Value;
                if(tile.Bounds!=box)tile.Bounds=box;
                tile.Visible=true;first=Math.Min(first,index);last=Math.Max(last,index);
            }
        }finally{previewGrid.ResumeLayout(true);}
        string label=last<0?"0 / "+paths.Count:(first+1)+"-"+(last+1)+" / "+paths.Count;
        if(pageLabel.Text!=label)pageLabel.Text=label;
    }
    void UpdateGalleryFocus()
    {
        if(pageLoading||largePreview!=null||closed)return;
        if(activeTile>=0&&SlotVisible(activeTile))return;
        int slot=FirstSelected();
        if(slot==activeTile)return;
        CommitHistory();ActivateTile(slot);
    }
    void ScheduleGalleryLoad()
    {
        if(closed||!galleryReady)return;
        galleryLoadTimer.Stop();galleryLoadTimer.Start();
    }
    void BuildControls()
    {
        controlHost=new Panel {BackColor=Color.White,Margin=Padding.Empty,AutoScroll=false};
        primaryControls=new SakiPhotoControlStack();secondaryControls=new SakiPhotoControlStack();
        BuildPrimaryControls(primaryControls);BuildSecondaryControls(secondaryControls);
        controlHost.Controls.Add(primaryControls);controlHost.Controls.Add(secondaryControls);
    }
    void BuildPrimaryControls(SakiPhotoControlStack stack)
    {
        PictureBox logo=new PictureBox {Image=cinemaLogo=SakiCinemaLogo.Create(),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.White};
        AddRow(stack,logo,74);
        Button browse=new Button {Text="🎞 PhotoGRAM/Absolute CINEMA!",BackColor=Color.FromArgb(192,0,108),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        browse.FlatAppearance.BorderSize=0;browse.Click += delegate { BrowsePresets(); };AddRow(stack,browse,28);
        AddRow(stack,presetName,18);AddRow(stack,strength,23);
        TableLayoutPanel engineHeader=new TableLayoutPanel {ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        engineHeader.RowStyles.Add(new RowStyle(SizeType.Percent,100));engineHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));engineHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));
        gpu.Margin=Padding.Empty;gpu.Dock=DockStyle.Fill;
        engineHeader.Controls.Add(Heading(SakiText.Controls),0,0);engineHeader.Controls.Add(gpu,1,0);AddRow(stack,engineHeader,20);
        tips.SetToolTip(gpu,SakiText.UseOpenclGpuWhenAvailableUncheck);
        TableLayoutPanel curveHeader=new TableLayoutPanel {ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        curveHeader.RowStyles.Add(new RowStyle(SizeType.Percent,100));curveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));curveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));curveHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,58));
        Label curveLabel=new Label {Text="Curves",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
        ComboBox channel=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,Margin=Padding.Empty};
        channel.Items.AddRange(new object[]{"RGB (master)",SakiText.Red,SakiText.Green,SakiText.Blue});channel.SelectedIndex=0;
        channel.SelectedIndexChanged += delegate {curve.Channel=channel.SelectedIndex;};
        Button resetCurve=new Button {Text=SakiText.Reset,Dock=DockStyle.Fill,Margin=new Padding(2,0,0,0)};resetCurve.Click += delegate {curve.ResetChannel();};
        curveHeader.Controls.Add(curveLabel,0,0);curveHeader.Controls.Add(channel,1,0);curveHeader.Controls.Add(resetCurve,2,0);AddRow(stack,curveHeader,25);
        curve.MinimumSize=new Size(180,76);AddRow(stack,curve,82);tips.SetToolTip(curve,SakiText.ClickDragPointsRightClickTo);
        AddRow(stack,Heading("Levels"),18);AddRow(stack,black,23);AddRow(stack,white,23);AddRow(stack,gamma,23);
    }
    void BuildSecondaryControls(SakiPhotoControlStack stack)
    {
        AddRow(stack,brightness,23);AddRow(stack,contrast,23);AddRow(stack,saturation,23);AddRow(stack,exposure,23);
        AddRow(stack,smartPhotometry,23);tips.SetToolTip(smartPhotometry,SakiText.AdaptiveLocalExposureCorrectionProtectsDeep);
        AddRow(stack,Heading("Hue / Saturation"),18);
        hueRange.Items.AddRange(new object[]{"Master",SakiText.Red,"Yellow",SakiText.Green,"Cyan",SakiText.Blue,"Magenta"});hueRange.SelectedIndex=0;AddRow(stack,hueRange,25);
        AddRow(stack,hueShift,23);AddRow(stack,hueSat,23);AddRow(stack,hueLight,23);AddRow(stack,hueOverlap,23);
        AddRow(stack,Heading(SakiText.AdvancedAdjustments),18);
        foreach(SakiPhotoSlider slider in new[]{temperature,tint,highlights,shadows,vibrance,hdr,sharpness,clarity,dehaze,natureDetails,noiseReduction}) AddRow(stack,slider,23);
        tips.SetToolTip(tint,SakiText.WhiteBalanceTintGreenToMagenta);
        tips.SetToolTip(hdr,SakiText.SingleImageHdrLookTonalCompression);
        tips.SetToolTip(natureDetails,SakiText.AdaptiveMultiscaleLuminanceDetailWaterFoliage);
        tips.SetToolTip(sharpness,SakiText.LuminanceSharpeningPreservesAlphaFullResolution);
    }
    void ArrangeTools()
    {
        if(toolsBar==null||previewLayout==null||closed)return;
        int room=toolsBar.ClientSize.Width;
        if(room<100)return;
        int used=0,row=0,total=0;
        foreach(Control item in toolsBar.Controls){
            Size size=item.AutoSize?item.GetPreferredSize(Size.Empty):item.Size;
            int width=size.Width+item.Margin.Horizontal;
            if(used>0&&used+width>room){total+=row;used=0;row=0;}
            used+=width;row=Math.Max(row,size.Height+item.Margin.Vertical);
        }
        int height=Math.Max(38,total+row+2);
        if(previewLayout.RowStyles[1].Height!=height)previewLayout.RowStyles[1].Height=height;
    }
    void ArrangeControls()
    {
        if(arrangingControls||body==null||controlHost==null||primaryControls==null||secondaryControls==null||closed)return;
        if(body.ClientSize.Width<2||body.ClientSize.Height<2||WindowState==FormWindowState.Minimized)return;
        arrangingControls=true;
        try {
            float normalScale=Math.Max(1f,Font.Height/15f);
            float scale=normalScale;
            float minimumScale=Math.Min(normalScale,Math.Max(.94f,(Font.Height+5)/23f));
            int gap=Math.Max(2,(int)Math.Round(4*normalScale));
            int first=primaryControls.RequiredHeight(scale),second=secondaryControls.RequiredHeight(scale);
            while(first+second+gap>body.ClientSize.Height && scale>minimumScale+.001f) {
                scale=Math.Max(minimumScale,scale-.02f);
                first=primaryControls.RequiredHeight(scale);second=secondaryControls.RequiredHeight(scale);
            }
            bool single=body.ClientSize.Height>=first+second+gap;
            if(!single){
                scale=normalScale;
                do{
                    first=primaryControls.RequiredHeight(scale);second=secondaryControls.RequiredHeight(scale);
                    if(Math.Max(first,second)<=body.ClientSize.Height||scale<=minimumScale+.001f)break;
                    scale=Math.Max(minimumScale,scale-.02f);
                }while(true);
            }
            int desired=(int)Math.Round((single?350:580)*normalScale);
            int available=Math.Min(desired,Math.Max(1,body.ClientSize.Width-370));
            int boundary=body.ClientSize.Width-available;
            previewLayout.SetBounds(0,0,Math.Max(1,boundary-12),body.ClientSize.Height);
            controlHost.SetBounds(boundary,0,available,body.ClientSize.Height);
            ArrangeTools();
            int required=single?first+gap+second:Math.Max(first,second);
            bool scroll=required>body.ClientSize.Height;
            if(controlHost.AutoScroll!=scroll)controlHost.AutoScroll=scroll;
            controlHost.AutoScrollMinSize=scroll?new Size(0,required):Size.Empty;
            if(scroll)available=Math.Max(1,available-SystemInformation.VerticalScrollBarWidth);
            int top=scroll?Math.Max(body.ClientSize.Height-required,Math.Min(0,controlHost.AutoScrollPosition.Y)):0;
            if(single){
                primaryControls.SetBounds(0,top,available,first);
                secondaryControls.SetBounds(0,top+first+gap,available,second);
            } else {
                int left=Math.Max(1,(available-gap)/2);
                primaryControls.SetBounds(0,top,left,first);
                secondaryControls.SetBounds(left+gap,top,Math.Max(1,available-left-gap),second);
            }
            primaryControls.ArrangeRows(scale);secondaryControls.ArrangeRows(scale);
            LayoutPreviewTiles();
        } finally {arrangingControls=false;}
    }

    #endregion

    #region Selection and context menus

    void BuildPhotoTile(int index,Panel tile)
    {
        var picture=views[index];var caption=captions[index];
        var strip=new Panel{Dock=DockStyle.Bottom,Height=22,Margin=Padding.Empty};
        var check=picks[index]=new CheckBox{Dock=DockStyle.Left,Width=24,Text="",Visible=false,AutoCheck=false,
            CheckAlign=ContentAlignment.MiddleCenter,AccessibleName=SakiText.SelectPhoto+(index+1)};
        check.Click+=delegate{ToggleTile(index,true,false);};
        picture.MouseWheel+=GalleryWheel;caption.MouseWheel+=GalleryWheel;check.MouseWheel+=GalleryWheel;
        picture.MouseClick+=delegate(object sender,MouseEventArgs e){PhotoClick(picture,index,e);};
        caption.MouseClick+=delegate(object sender,MouseEventArgs e){PhotoClick(caption,index,e);};
        picture.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Left||pageLoading||originals[index]==null)return;
            int k=PhotoAt(index);
            CommitHistory();
            if(!batch.IsSelected(k))batch.Select(k,multiSelect.Checked,false);
            ActivateTile(index);OpenLargePreview();
        };
        caption.Dock=DockStyle.Fill;
        strip.Controls.Add(caption);strip.Controls.Add(check);
        tile.Controls.Add(picture);tile.Controls.Add(strip);previewGrid.Controls.Add(tile);
    }
    void PhotoClick(Control source,int index,MouseEventArgs e)
    {
        if(pageLoading||closed||originals[index]==null)return;
        if(e.Button==MouseButtons.Right){EffectMenu(source,e.Location,PhotoAt(index));return;}
        if(e.Button==MouseButtons.Left){
            bool add=multiSelect.Checked||(ModifierKeys&Keys.Control)!=0;
            ToggleTile(index,add,(ModifierKeys&Keys.Shift)!=0);
        }
    }
    void SwitchMulti()
    {
        if(pageLoading||closed||bulkSelection)return;
        CommitHistory();
        if(multiSelect.Checked&&batch.Count==paths.Count&&panelIndex>=0)
            batch.Select(panelIndex,false,false);
        UpdateSelection();
    }
    void EffectMenu(Control target,Point position,int index)
    {
        if(closed||pageLoading||index<0||index>=paths.Count)return;
        CommitHistory();
        while(effects.Items.Count>0){var entry=effects.Items[0];effects.Items.RemoveAt(0);entry.Dispose();}
        PhotoOptions(index);
        effects.Items.Add(SakiText.CopyEffect,null,delegate{
            copied=batch.Looks[index].Detach();pasteLook.Enabled=true;
            pasteLook.ToolTipText=SakiText.PasteGlobalAdjustmentsFrom+Path.GetFileName(paths[index])+" (Ctrl+Shift+V)";
            selectionLabel.Text=SakiText.AdjustmentsCopied;
        });
        bool group=batch.Count>1&&batch.IsSelected(index)&&(multiSelect.Checked||batch.Count<paths.Count);
        var paste=effects.Items.Add(SakiText.PasteEffect+(group?" ("+batch.Count+")":""),null,delegate{
            if(copied==null)return;
            CommitHistory();
            if(group)batch.Stamp(copied,false);else batch.Looks[index]=copied.Detach();
            FinishBatchChange();
            selectionLabel.Text=group?batch.Count+SakiText.Updated:SakiText.OneUpdated;
        });
        paste.Enabled=copied!=null;
        effects.Show(target,position);
    }
    void ReviewLowprofile()
    {
        if(pageLoading||closed||paths.Count==0)return;
        CommitHistory();
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.Close();
        if(timer.Enabled){timer.Stop();RenderPreviews();}
        using(var dialog=new LowDialog(paths)){
            dialog.ShowDialog(this);
            if(dialog.Moved.Count>0)RemoveMoved(dialog.Moved);
        }
    }
    void RemoveMoved(HashSet<string> moved)
    {
        RemoveSessionMembers(moved,true);
    }

    List<string> SessionTargets()
    {
        if(panelIndex>=0&&!multiSelect.Checked)return ContextFiles(panelIndex);
        var files=new List<string>();
        foreach(int i in batch.Targets(false))files.Add(paths[i]);
        return files;
    }
    ToolStripItem AddSessionCommands(ToolStripItemCollection items,Func<List<string>> targets)
    {
        items.Add(SakiText.AddToSession,null,delegate{AddToSession();});
        return items.Add(SakiText.RemoveFromSession,null,delegate{RemoveFromSession(targets());});
    }
    void AddToSession()
    {
        if(closed||pageLoading)return;
        var formats=new List<string>(SakiImageIO.Extensions);
        formats.AddRange(SakiRaw.Extensions);
        using(var dialog=new OpenFileDialog{Title=SakiText.AddToSession,Multiselect=true,
            CheckFileExists=true,RestoreDirectory=true,Filter="SAKI|*."+string.Join(";*.",formats.ToArray())}){
            if(panelIndex>=0)dialog.InitialDirectory=Path.GetDirectoryName(paths[panelIndex]);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try{
                if(!AppendSessionFiles(dialog.FileNames))MessageBox.Show(this,SakiText.NoNewPhotos,"SAKI");
            }catch(Exception ex){ReportError(ex);}
        }
    }
    internal bool AppendSessionFiles(IEnumerable<string> files)
    {
        if(closed||pageLoading)return false;
        var additions=new List<string>();
        var known=new HashSet<string>(paths.ConvertAll(Path.GetFullPath),StringComparer.OrdinalIgnoreCase);
        var formats=new HashSet<string>(SakiImageIO.Extensions,StringComparer.OrdinalIgnoreCase);
        formats.UnionWith(SakiRaw.Extensions);
        foreach(string file in files){
            string path=Path.GetFullPath(file);
            if(formats.Contains(Path.GetExtension(path).TrimStart('.'))&&File.Exists(path)&&known.Add(path))additions.Add(path);
        }
        if(additions.Count==0)return false;
        CommitHistory();
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.Close();
        int first=paths.Count;
        batch=batch.Append(additions.Count,neutralLook);
        // New photos are not affected by edits made before they joined the session.
        history=history.ConvertAll(delegate(SakiBatchFrame frame){return frame.Append(additions.Count,neutralLook);});
        paths.AddRange(additions);
        bulkSelection=true;multiSelect.Checked=multiSelect.Checked||additions.Count>1;bulkSelection=false;
        ReloadSession(first);
        return true;
    }
    void RemoveFromSession(List<string> files)
    {
        if(closed||pageLoading||files.Count==0)return;
        string question=String.Format(SakiText.ConfirmSessionRemoval,files.Count);
        if(MessageBox.Show(this,question,"SAKI",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        RemoveSessionMembers(new HashSet<string>(files.ConvertAll(Path.GetFullPath),StringComparer.OrdinalIgnoreCase),false);
    }
    void RemoveSessionMembers(HashSet<string> removed,bool closeWhenEmpty)
    {
        if(closed||pageLoading)return;
        var keep=new List<int>();
        for(int i=0;i<paths.Count;i++)if(!removed.Contains(Path.GetFullPath(paths[i])))keep.Add(i);
        if(keep.Count==paths.Count)return;
        if(keep.Count==0&&closeWhenEmpty){DialogResult=DialogResult.Cancel;Close();return;}
        CommitHistory();
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.Close();
        int focus=keep.IndexOf(panelIndex);
        if(focus<0)focus=keep.FindIndex(delegate(int n){return batch.IsSelected(n);});
        if(focus<0&&keep.Count>0)focus=0;
        var remaining=keep.ConvertAll(delegate(int n){return paths[n];});
        batch=keep.Count==0?new SakiPhotoBatch(0,neutralLook):batch.Subset(keep,focus);
        history=history.ConvertAll(delegate(SakiBatchFrame frame){return frame.Restrict(keep,removed);});
        RestoreLocal(history[historyIndex].Local);
        if(keep.Count==0){history.Clear();historyIndex=-1;}
        paths.Clear();paths.AddRange(remaining);
        ReloadSession(focus);
        UpdateHistoryButtons();
    }
    void ReloadSession(int focus)
    {
        Text="SAKI | Absolute CINEMA! - "+paths.Count+SakiText.Images2+(paths.Exists(SakiRaw.IsRaw)?" | RAW Float32 (CPU)":"");
        panelIndex=activeTile=-1;page=Math.Max(0,focus)/BlockSize;
        ResetGallerySlots();
        initialXmpChecked=true;
        LoadPage(focus<0?-1:focus%9);
    }

    ToolStrip BuildSelectionBar()
    {
        var strip=new ToolStrip{GripStyle=ToolStripGripStyle.Hidden,Dock=DockStyle.Fill,AutoSize=false,
            Margin=new Padding(15,0,0,0),BackColor=Color.White,RenderMode=ToolStripRenderMode.System,CanOverflow=true};
        sessionMenu.DropDownItems.Add(SakiText.SaveSession,null,delegate{SaveSession();});
        sessionMenu.DropDownItems.Add(SakiText.OpenSession,null,delegate{OpenNamedSession();});
        var resume=sessionMenu.DropDownItems.Add(SakiText.ResumeSession,null,delegate{ResumeSession();});
        sessionMenu.DropDownItems.Add(new ToolStripSeparator());
        var remove=AddSessionCommands(sessionMenu.DropDownItems,SessionTargets);
        sessionMenu.DropDownOpening+=delegate{
            resume.Enabled=SakiWorkspace.HasLast();
            remove.Enabled=!pageLoading&&SessionTargets().Count>0;
        };
        strip.Items.AddRange(new ToolStripItem[]{sessionMenu,new ToolStripSeparator(),selectAll,new ToolStripSeparator(),copyLook,pasteLook,
            new ToolStripSeparator(),syncSelected,syncAll});
        selectAll.ToolTipText=SakiText.SelectEveryPhotoAcrossAllPages;
        copyLook.ToolTipText=SakiText.CopyGlobalAdjustmentsFromTheActive;
        pasteLook.ToolTipText=SakiText.PasteCopiedGlobalAdjustmentsToThe;
        syncSelected.ToolTipText=SakiText.MatchSelectedPhotosToTheActive;
        syncAll.ToolTipText=SakiText.MatchAllPagesToTheActive;
        selectAll.Click+=delegate{SelectEverything();};
        copyLook.Click+=delegate{CopyLook();};
        pasteLook.Click+=delegate{SyncLook(false,true);};
        syncSelected.Click+=delegate{SyncLook(false,false);};
        syncAll.Click+=delegate{SyncLook(true,false);};
        return strip;
    }
    void UpdateBatchButtons()
    {
        bool active=!pageLoading&&panelIndex>=0;
        copyLook.Enabled=active;pasteLook.Enabled=active&&copied!=null;
        syncSelected.Enabled=active&&batch.Count>1;
        syncAll.Enabled=active&&paths.Count>1;
        sessionMenu.Enabled=!pageLoading;
        selectAll.Enabled=multiSelect.Enabled=lowButton.Enabled=!pageLoading&&paths.Count>0;
        brushButton.Enabled=gradeButton.Enabled=active;
        export.Enabled=!pageLoading&&paths.Count>0;
        controlHost.Enabled=active;
        rawMode.Enabled=active;
        selectionLabel.Text=batch.Count+" / "+paths.Count+SakiText.SelectedSuffix;
        tips.SetToolTip(selectionLabel,SakiText.ClickForOnePhotoCtrlClick);
    }
    void SelectEverything()
    {
        if(closed||pageLoading)return;
        ChangeSelection(3,0);
    }
    int FirstSelected()
    {
        int first=-1;
        for(int i=0;i<SlotCount;i++){
            if(originals[i]==null||!SlotVisible(i)||!batch.IsSelected(PhotoAt(i)))continue;
            if(first<0||PhotoAt(i)<PhotoAt(first))first=i;
        }
        return first;
    }
    void ActivateTile(int index)
    {
        activeTile=index;panelIndex=PhotoAt(index);
        if(panelIndex>=0)DisplayLook(batch.Looks[panelIndex]);
        UpdateSelection();RefreshLargePreview();
    }
    void CopyLook()
    {
        if(closed||pageLoading||panelIndex<0)return;
        CommitHistory();copied=batch.Looks[panelIndex];pasteLook.Enabled=true;
        pasteLook.ToolTipText=SakiText.PasteGlobalAdjustmentsFrom+Path.GetFileName(paths[panelIndex])+" (Ctrl+Shift+V)";
        selectionLabel.Text=SakiText.AdjustmentsCopied;
    }
    void SyncLook(bool all,bool paste)
    {
        if(closed||pageLoading||panelIndex<0||(paste&&copied==null))return;
        CommitHistory();
        batch.Stamp(paste?copied:batch.Looks[panelIndex],all);
        FinishBatchChange();
        selectionLabel.Text=(all?paths.Count:batch.Count)+SakiText.Updated;
    }
    void FinishBatchChange()
    {
        if(panelIndex>=0)DisplayLook(batch.Looks[panelIndex]);
        before.Checked=false;CommitHistory();UpdateSelection();QueueRender();
    }
    SakiBatchFrame CurrentFrame()
    {
        var controls=new SakiHistoryState(Snapshot(false),curve.CapturePoints());
        return new SakiBatchFrame(batch.Preview(panelIndex,controls),controls);
    }
    void ChooseExport()
    {
        if(pageLoading||closed||paths.Count==0)return;
        if(paths.Count==batch.Count){FinishExport(true);return;}
        if(exportMenu.Items.Count==0){
            exportMenu.Items.Add(SakiText.ExportSelected,null,delegate{FinishExport(false);});
            exportMenu.Items.Add(SakiText.ExportAll,null,delegate{FinishExport(true);});
        }
        exportMenu.Items[0].Enabled=batch.Count>0;
        exportMenu.Items[0].Text=SakiText.ExportSelected2+batch.Count+")";
        exportMenu.Items[1].Text=SakiText.ExportAll2+paths.Count+")";
        exportMenu.Show(export,new Point(export.Width,0),ToolStripDropDownDirection.AboveLeft);
    }
    void FinishExport(bool all)
    {
        CommitHistory();
        var output=new SakiBatchOutput(paths,batch.Targets(all),CurrentFrame());
        if(output.Paths.Count==0)return;
        if(saveOnExport.Checked&&!WriteRecipes(output,false))return;
        output.PreserveMetadata=preserveMetadata.Checked;Settings=output;
        DialogResult=DialogResult.OK;Close();
    }
    void OpenGrade()
    {
        if(closed||pageLoading||panelIndex<0)return;
        CommitHistory();string path=paths[panelIndex];
        try{
            var s=Snapshot();s.Grading=new SakiGrade();
            var engine=new SakiPhotoEngine(s);
            using(Bitmap sample=SakiGeometry.ApplyOwned(rawOriginals[activeTile]==null?
                engine.Render(originals[activeTile],path):engine.RenderRawPreview(rawOriginals[activeTile],path),s.GeometryFor(path)))
            using(var dialog=new SakiGradingDialog(sample,grading)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                grading=dialog.Value;
            }
            before.Checked=false;CommitHistory();QueueRender();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void UpdateClipping()
    {
        bool enabled=clipping.Checked&&!before.Checked;
        foreach(var view in views)if(view!=null)view.ShowClipping(enabled);
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.ShowClipping(enabled);
    }
    void RestoreLocal(SakiHistoryState state)
    {
        var h=state.Settings;
        geometry.Clear();foreach(var pair in h.Geometry)geometry.Add(pair.Key,pair.Value);
        colorizations.Clear();foreach(var pair in h.Colorizations)colorizations.Add(pair.Key,pair.Value);
        retouch.Clear();foreach(var pair in h.Retouch)retouch.Add(pair.Key,pair.Value);
    }

    #endregion

    #region Preview and histogram events

    void WireEvents()
    {
        WireDraft();
        timer.Tick += delegate { timer.Stop(); CommitHistory(); RenderPreviews(); };
        gpu.CheckedChanged += delegate { QueueRender(); };
        hueRange.SelectedIndexChanged += delegate { SwitchHueRange(); };
        hueShift.ValueChanged += delegate { StoreHue(); }; hueSat.ValueChanged += delegate { StoreHue(); };hueLight.ValueChanged += delegate { StoreHue(); };
        hueOverlap.ValueChanged += delegate { QueueRender(); };
        strength.Enabled=false;
        foreach(SakiPhotoSlider s in new[]{strength,gamma,brightness,contrast,saturation,exposure,smartPhotometry,temperature,tint,highlights,shadows,vibrance,hdr,sharpness,clarity,dehaze,natureDetails,noiseReduction}) s.ValueChanged += delegate { QueueRender(); };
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
        galleryScroll.ValueChanged+=delegate{GalleryScrolled();};
        galleryLoadTimer.Tick+=delegate{galleryLoadTimer.Stop();StartGalleryWorker();};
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
        return new SakiPhotoSettings { Tint=tint.Value,Grading=grading,Lens=lensEdit,Retouch=new Dictionary<string,SakiRetouchRecipe>(retouch,StringComparer.OrdinalIgnoreCase),Geometry=new Dictionary<string,SakiGeometry>(geometry,StringComparer.OrdinalIgnoreCase),Colorizations=new Dictionary<string,SakiColorRecipe>(colorizations,StringComparer.OrdinalIgnoreCase),Preset=selectedPreset,Lut=selectedLut,UseGpu=gpu.Checked,StandardRaw=rawMode.SelectedIndex!=1,Strength=strength.Value/100.0,Black=black.Value,White=white.Value,Gamma=gamma.Value/10.0,
            Brightness=brightness.Value,Contrast=contrast.Value,Saturation=saturation.Value,Exposure=exposure.Value/10.0,SmartPhotometry=smartPhotometry.Value,Curves=buildCurves?curve.Snapshot():null,FloatCurves=buildCurves&&paths.Exists(SakiRaw.IsRaw)?curve.SnapshotFloat():null,
            Temperature=temperature.Value,Highlights=highlights.Value,Shadows=shadows.Value,Vibrance=vibrance.Value,Hdr=hdr.Value,Sharpness=sharpness.Value,Clarity=clarity.Value,Dehaze=dehaze.Value,NatureDetails=natureDetails.Value,NoiseReduction=noiseReduction.Value,
            Grain=photogramGrain,Vignette=photogramVignette,Bloom=photogramBloom,FilmIso=filmIso,GrainSize=grainSize,GrainRoughness=grainRoughness,Hue=(int[])hueValues.Clone(),HueSat=(int[])hueSatValues.Clone(),HueLight=(int[])hueLightValues.Clone(),HueOverlap=hueOverlap.Value };
    }
    void SetPreset(SakiPhotoPreset p,SakiCube lut)
    {
        selectedPreset=p;selectedLut=lut;strength.Enabled=p!=null||lut!=null;
        presetName.Text=p!=null?p.Name:lut!=null?lut.Name:SakiText.NoneOriginal;
    }
    void ResetAll()
    {
        if(closed||pageLoading||batch.Count==0)return;
        CommitHistory();
        var points=new PointF[4][];
        for(int c=0;c<4;c++)points[c]=new[]{new PointF(0,0),new PointF(1,1)};
        var neutral=new SakiPhotoSettings{UseGpu=gpu.Checked,StandardRaw=rawMode.SelectedIndex!=1};
        batch.Stamp(new SakiHistoryState(neutral,points),false);
        foreach(int i in batch.Targets(false)){
            string path=paths[i];geometry.Remove(path);retouch.Remove(path);colorizations.Remove(path);
        }
        FinishBatchChange();
    }
    void InvalidateLargePreview() { previewRevision++;largeCache.Clear(); }
    readonly System.Windows.Forms.Timer draftClock=new System.Windows.Forms.Timer{Interval=35};
    readonly System.ComponentModel.BackgroundWorker draftWorker=new System.ComponentModel.BackgroundWorker();
    sealed class QuickView:IDisposable
    {
        internal int Index,Epoch;
        internal string Path;
        internal Bitmap Input,Edited;
        internal SakiPhotoSettings Settings;
        internal void Process()
        {
            Settings.UseGpu=false;
            Edited=new SakiPhotoEngine(Settings).Render(Input,Path);
            var geometry=Settings.GeometryFor(Path);
            if(geometry==null)return;
            var adjusted=SakiGeometry.ApplyBitmap(Edited,geometry);Edited.Dispose();Edited=adjusted;
            var original=SakiGeometry.ApplyBitmap(Input,geometry);Input.Dispose();Input=original;
        }
        public void Dispose()
        {
            if(Input!=null)Input.Dispose();
            if(Edited!=null)Edited.Dispose();
        }
    }
    int draftEpoch;
    QuickView runningDraft;
    void WireDraft()
    {
        draftClock.Tick+=delegate{draftClock.Stop();BeginDraft();};
        draftWorker.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){((QuickView)e.Argument).Process();};
        draftWorker.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){
            var job=runningDraft;runningDraft=null;
            try{
                if(closed||pageLoading||job.Epoch!=draftEpoch||!timer.Enabled||before.Checked||
                   activeTile<0||job.Index!=PhotoAt(activeTile)||job.Path!=paths[job.Index])return;
                if(e.Error!=null){selectionLabel.Text=SakiText.PreviewError+e.Error.Message;return;}
                if(largePreview!=null&&!largePreview.IsDisposed)
                    largePreview.ShowDraft(job.Index,job.Edited,job.Input);
                var view=views[activeTile];view.SetComparison(null,false);
                var old=view.Image;view.Image=job.Edited;job.Edited=null;if(old!=null)old.Dispose();
                if(alignedOriginals[activeTile]!=null)alignedOriginals[activeTile].Dispose();
                alignedOriginals[activeTile]=job.Input;job.Input=null;
                UpdateComparison();RefreshHistogram();
            }finally{
                job.Dispose();
                if(closed)draftWorker.Dispose();
            }
        };
    }
    void BeginDraft()
    {
        if(closed||pageLoading||!timer.Enabled||before.Checked||draftWorker.IsBusy||
            activeTile<0||originals[activeTile]==null)return;
        int k=PhotoAt(activeTile);
        var job=new QuickView{Index=k,Path=paths[k],Epoch=draftEpoch};
        try{
            job.Settings=Snapshot();
            var recipe=job.Settings.RetouchFor(job.Path);
            int side=recipe!=null&&recipe.Blur.Aperture>0?320:largePreview==null?480:640;
            job.Input=SakiDraft.Reduce(originals[activeTile],side);
            runningDraft=job;draftWorker.RunWorkerAsync(job);
        }catch(Exception ex){
            runningDraft=null;job.Dispose();selectionLabel.Text=SakiText.PreviewError+ex.Message;
        }
    }
    void QueueRender()
    {
        if(updating||closed)return;
        InvalidateLargePreview();
        if(!timer.Enabled)draftEpoch++;
        timer.Stop();timer.Start();
        if(!draftClock.Enabled&&!draftWorker.IsBusy)draftClock.Start();
    }

    string ImageKey(string path){return path+"|"+File.GetLastWriteTimeUtc(path).Ticks;}
    void ToggleComparison() { if(!closed)compare.Checked=!compare.Checked; }
    void UpdateComparison()
    {
        for(int i=0;i<SlotCount;i++) {
            bool show=compare.Checked&&!before.Checked&&i==activeTile;
            views[i].SetComparison(show?(alignedOriginals[i]??originals[i]):null,show);
        }
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.SetComparison(compare.Checked&&!before.Checked);
    }
    void ClearTile(int i)
    {
        views[i].SetComparison(null,false);
        views[i].ShowClipping(false);
        Image old=views[i].Image; views[i].Image=null; if(old!=null)old.Dispose();
        if(originals[i]!=null){originals[i].Dispose();originals[i]=null;}
        if(alignedOriginals[i]!=null){alignedOriginals[i].Dispose();alignedOriginals[i]=null;}rawOriginals[i]=null;originalStandard[i]=false;
    }
    void LoadPage(int preferredTile=-1)
    {
        if(closed)return;
        CommitHistory();
        timer.Stop();galleryLoadTimer.Stop();
        panelIndex=activeTile=-1;pageLoading=true;galleryReady=true;
        pendingFocus=preferredTile<0?-1:page*BlockSize+preferredTile;
        InvalidateLargePreview();
        if(largePreview!=null&&!largePreview.IsDisposed)largePreview.SuspendForPage(page*BlockSize+Math.Max(0,preferredTile));
        galleryJump=page;
        LayoutPreviewTiles();UpdateBatchButtons();
        StartGalleryWorker();
    }
    int ThumbnailSide(int index)
    {
        int count=Math.Min(BlockSize,paths.Count-index/BlockSize*BlockSize);
        return count==1?1280:count<=4?800:420;
    }
    void QueueGalleryTile(List<PageTile> tiles,int index)
    {
        int slot=SlotFor(index);
        if(slot<0||originals[slot]!=null||failedSlots[slot])return;
        string path=paths[index];int maxSide=ThumbnailSide(index);
        var tile=new PageTile{Index=index,Slot=slot,MaxSide=maxSide,Path=path,Key=ImageKey(path)+"|"+maxSide};
        if(SakiRaw.IsRaw(path)){tile.Raw=rawCache.Get(tile.Key);tile.Cached=tile.Raw!=null;}
        else{tile.Image=thumbCache.TryGet(tile.Key);tile.Cached=tile.Image!=null;}
        tiles.Add(tile);
    }
    List<PageTile> CollectGalleryTiles()
    {
        var tiles=new List<PageTile>();
        int focus=pendingFocus<0?page:pendingFocus/BlockSize;
        int first=focus*BlockSize,last=Math.Min(paths.Count,first+BlockSize);
        for(int i=first;i<last;i++)QueueGalleryTile(tiles,i);
        if(tiles.Count==0)
            for(int i=page*BlockSize;i<Math.Min(paths.Count,(galleryGeometry.BlockAt(galleryScroll.Value+galleryHeight-1)+1)*BlockSize);i++)QueueGalleryTile(tiles,i);
        if(!pageLoading&&tiles.Count==0)
            for(int i=windowStart;i<windowEnd;i++)QueueGalleryTile(tiles,i);
        return tiles;
    }
    void StartGalleryWorker()
    {
        if(closed||!galleryReady||pageWorker!=null)return;
        galleryLoadTimer.Stop();
        var tiles=CollectGalleryTiles();
        if(tiles.Count==0){
            if(pageLoading)FinishGalleryLoad(splash);
            return;
        }
        int revision=pageRevision,renderVersion=previewRevision;
        var frame=CurrentFrame();
        foreach(PageTile tile in tiles){
            tile.Standard=frame.Looks[tile.Index].Settings.StandardRaw;
            tile.PreviewSettings=before.Checked?null:frame.At(tile.Index).RenderSettings(SakiRaw.IsRaw(tile.Path));
        }
        var opening=splash;
        var worker=new System.ComponentModel.BackgroundWorker{WorkerSupportsCancellation=true,WorkerReportsProgress=opening!=null};
        pageWorker=worker;
        if(pageLoading)selectionLabel.Text=SakiText.LoadingPreviews;
        worker.ProgressChanged+=delegate(object sender,System.ComponentModel.ProgressChangedEventArgs e){
            if(opening!=null&&!closed)opening.Progress(e.ProgressPercentage);
        };
        worker.DoWork+=delegate{
            int done=0;
            foreach(PageTile tile in tiles){
                if(worker.CancellationPending)break;
                DecodeGalleryTile(tile);
                if(opening!=null)worker.ReportProgress(++done);
            }
        };
        worker.RunWorkerCompleted+=delegate{
            if(pageWorker==worker)pageWorker=null;
            worker.Dispose();
            if(closed||revision!=pageRevision){
                foreach(PageTile tile in tiles)tile.DisposeImages();
                if(!closed)ScheduleGalleryLoad();
                return;
            }
            foreach(PageTile tile in tiles)AcceptGalleryTile(tile,renderVersion==previewRevision);
            LayoutPreviewTiles();
            FinishGalleryLoad(opening);
        };
        worker.RunWorkerAsync();
    }
    void DecodeGalleryTile(PageTile tile)
    {
        try{
            int maxSide=tile.MaxSide;
            if(SakiRaw.IsRaw(tile.Path)){
                if(tile.Raw==null)tile.Raw=SakiRaw.Decode(tile.Path,maxSide);
                tile.Image=tile.Raw.BaseBitmap(tile.Standard);
            }else if(tile.Image==null)tile.Image=SakiImageIO.SakiPhotoThumbnail(tile.Path,maxSide);
            RenderGalleryTile(tile);
        }catch(Exception ex){tile.Error=ex;}
    }
    static void RenderGalleryTile(PageTile tile)
    {
        var settings=tile.PreviewSettings;
        if(settings==null){tile.Edited=new Bitmap(tile.Image);return;}
        var engine=new SakiPhotoEngine(settings);
        Bitmap result=tile.Raw==null?engine.Render(tile.Image,tile.Path):engine.RenderRawPreview(tile.Raw,tile.Path);
        SakiGeometry edit=settings.GeometryFor(tile.Path);
        tile.Edited=SakiGeometry.ApplyOwned(result,edit);
        if(edit!=null)tile.Aligned=SakiGeometry.ApplyBitmap(tile.Image,edit);
        tile.Backend=engine.Backend;tile.BackendDetail=engine.BackendDetail;
    }
    void AcceptGalleryTile(PageTile tile,bool current)
    {
        int slot=tile.Slot;
        if(PhotoAt(slot)!=tile.Index){tile.DisposeImages();return;}
        if(tile.Error!=null){
            failedSlots[slot]=true;
            captions[slot].Text="[!] "+Path.GetFileName(tile.Path);
            tips.SetToolTip(views[slot],tile.Error.Message);tips.SetToolTip(captions[slot],tile.Error.Message);
            // A failed adjustment must not make a readable source unavailable.
            if(tile.Image==null){tile.DisposeImages();return;}
            if(tile.Edited!=null)tile.Edited.Dispose();
            if(tile.Aligned!=null)tile.Aligned.Dispose();
            tile.Edited=tile.Aligned=null;failedSlots[slot]=false;
        }
        if(tile.Image==null){tile.DisposeImages();return;}
        originals[slot]=tile.Image;rawOriginals[slot]=tile.Raw;originalStandard[slot]=tile.Standard;
        if(!tile.Cached){if(tile.Raw!=null)rawCache.Store(tile.Key,tile.Raw);else thumbCache.Store(tile.Key,new Bitmap(tile.Image));}
        tile.Image=null;
        if(current){
            views[slot].Image=tile.Edited;alignedOriginals[slot]=tile.Aligned;
            tile.Edited=tile.Aligned=null;
            if((slot==activeTile||tile.Index==pendingFocus)&&tile.Backend!=null){
                gpu.Text=gpu.Checked?(tile.Backend=="GPU"?SakiText.GpuActive:SakiText.GpuAuto):SakiText.CpuOnly2;
                tips.SetToolTip(gpu,tile.BackendDetail+SakiText.SmallPreviewsMayUseCpuUncheck);
            }
        }
        tile.DisposeImages();
    }
    void FinishGalleryLoad(SakiStartup opening)
    {
        if(pageLoading){
            pageLoading=false;
            int slot=SlotFor(pendingFocus);
            if(slot<0||originals[slot]==null)slot=FirstSelected();
            pendingFocus=-1;activeTile=slot;panelIndex=PhotoAt(slot);
            if(panelIndex>=0)DisplayLook(batch.Looks[panelIndex]);
        }else UpdateGalleryFocus();
        UpdateSelection();
        if(opening!=null){opening.Complete();return;}
        FinishPageDisplay();
    }
    void FinishPageDisplay()
    {
        if(!initialXmpChecked){
            initialXmpChecked=true;
            if(paths.Count==1&&activeTile>=0&&File.Exists(SakiEditXmp.Sidecar(paths[0])))LoadAdjustments(true);
        }
        RenderPreviews(true);
        ScheduleGalleryLoad();
    }
    bool ToggleTile(int index,bool ctrl,bool shift)
    {
        if(pageLoading||closed||originals[index]==null)return false;
        CommitHistory();
        batch.Select(PhotoAt(index),ctrl,shift);
        int chosen=(ctrl||shift)&&batch.IsSelected(panelIndex)?activeTile:
            batch.IsSelected(PhotoAt(index))?index:FirstSelected();
        ActivateTile(chosen);
        return chosen==index;
    }
    void UpdateSelection()
    {
        UpdateBatchButtons();
        for(int i=0;i<SlotCount;i++){
            bool selected=batch.IsSelected(PhotoAt(i));
            picks[i].Visible=multiSelect.Checked;picks[i].Checked=selected;
            picks[i].Enabled=!pageLoading&&originals[i]!=null;
            picks[i].AccessibleName=SakiText.Select+captions[i].Text;
            captions[i].BackColor=i==activeTile?Color.FromArgb(192,0,93):selected?Color.FromArgb(249,225,236):Color.White;
            captions[i].ForeColor=i==activeTile?Color.White:selected?Color.FromArgb(112,26,58):Color.DimGray;
        }
        colorize.Enabled=activeTile>=0&&originals[activeTile]!=null;
        cameraPreview.Enabled=activeTile>=0&&rawOriginals[activeTile]!=null&&!pageLoading;
        cropButton.Enabled=straightenButton.Enabled=wbButton.Enabled=caButton.Enabled=lensButton.Enabled=perspectiveButton.Enabled=blurButton.Enabled=spotButton.Enabled=redEyeButton.Enabled=localButton.Enabled=colorize.Enabled;
        if(activeTile>=0&&rawOriginals[activeTile]!=null){gpu.Text="RAW: CPU";tips.SetToolTip(gpu,SakiText.RawUsesFloat32CpuMulticoreOpencl);}
        else {gpu.Text=gpu.Checked?SakiText.GpuAuto:SakiText.CpuOnly2;tips.SetToolTip(gpu,SakiText.UseOpenclGpuWhenAvailableUncheck);}
        saveXmp.Enabled=!pageLoading&&batch.Count>0;
        loadXmp.Enabled=colorize.Enabled&&File.Exists(SakiEditXmp.Sidecar(paths[PhotoAt(activeTile)]));
        colorize.Text=colorize.Enabled&&colorizations.ContainsKey(paths[PhotoAt(activeTile)])?SakiText.EditColorization:SakiText.SmartColorization;
        RefreshMetadata();UpdateComparison();RefreshHistogram();
        if(activeTile>=0)tips.SetToolTip(selectionLabel,Path.GetFileName(paths[panelIndex])+SakiText.ActiveCtrlClickToAddShift);
    }
    void UpdateRawOriginals(SakiBatchFrame frame)
    {
        for(int i=0;i<SlotCount;i++){
            if(rawOriginals[i]==null)continue;
            bool standard=frame.Looks[PhotoAt(i)].Settings.StandardRaw;
            if(originalStandard[i]==standard)continue;
            Bitmap replacement=rawOriginals[i].BaseBitmap(standard);
            views[i].SetComparison(null,false);
            Bitmap old=originals[i];originals[i]=replacement;originalStandard[i]=standard;
            if(old!=null)old.Dispose();
            if(alignedOriginals[i]!=null){alignedOriginals[i].Dispose();alignedOriginals[i]=null;}
        }
    }
    void RenderPreviews(bool onlyMissing=false)
    {
        if(closed||pageLoading)return;
        var frame=CurrentFrame();
        try{UpdateRawOriginals(frame);}catch(Exception ex){selectionLabel.Text=SakiText.RawBasePreview+ex.Message;return;}
        SakiPhotoEngine engine=null;
        for(int i=0;i<SlotCount;i++) {
            if(originals[i]==null||(onlyMissing&&views[i].Image!=null))continue;
            try {
                int k=PhotoAt(i);
                bool raw=rawOriginals[i]!=null;
                var settings=before.Checked?null:frame.At(k).RenderSettings(raw);
                var renderer=settings==null?null:new SakiPhotoEngine(settings);
                if(i==activeTile)engine=renderer;
                Bitmap result=renderer==null?new Bitmap(originals[i]):
                    raw?renderer.RenderRawPreview(rawOriginals[i],paths[k]):renderer.Render(originals[i],paths[k]);
                SakiGeometry edit=settings==null?null:settings.GeometryFor(paths[PhotoAt(i)]);
                result=SakiGeometry.ApplyOwned(result,edit);
                Bitmap aligned=null;
                try { if(edit!=null)aligned=SakiGeometry.ApplyBitmap(originals[i],edit); }
                catch {result.Dispose();throw;}
                views[i].SetComparison(null,false);
                Image old=views[i].Image;views[i].Image=result;if(old!=null)old.Dispose();
                if(alignedOriginals[i]!=null)alignedOriginals[i].Dispose();alignedOriginals[i]=aligned;
            }
            catch(Exception ex) { tips.SetToolTip(views[i],ex.Message);selectionLabel.Text=SakiText.PreviewError+ex.Message; }
        }
        if(engine!=null&&engine.Backend!=null){
            gpu.Text=gpu.Checked?(engine.Backend=="GPU"?SakiText.GpuActive:SakiText.GpuAuto):SakiText.CpuOnly2;
            tips.SetToolTip(gpu,engine.BackendDetail+SakiText.SmallPreviewsMayUseCpuUncheck);
        } else if(!onlyMissing){gpu.Text=gpu.Checked?SakiText.GpuAuto:SakiText.CpuOnly2;}
        if(activeTile>=0&&rawOriginals[activeTile]!=null){gpu.Text="RAW: CPU";tips.SetToolTip(gpu,SakiText.OpenClRawNote);}
        LayoutPreviewTiles();
        UpdateClipping();UpdateComparison();RefreshHistogram();RefreshLargePreview();
    }
    void RefreshHistogram()
    {
        if(!histogramButton.Checked||closed)return;
        try{histogram.SetImage(activeTile>=0?views[activeTile].Image as Bitmap:null);}
        catch(Exception ex){selectionLabel.Text=SakiText.HistogramError+ex.Message;}
    }

    #endregion

    #region History and saving

    void OpenRetouch(SakiRetouchMode mode)
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=Path.GetFullPath(paths[PhotoAt(activeTile)]);SakiRetouchRecipe old;retouch.TryGetValue(path,out old);
        try{
            using(var dialog=new SakiRetouchDialog(originals[activeTile],rawOriginals[activeTile],old,mode,Snapshot(),paths[PhotoAt(activeTile)])){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(dialog.Recipe.Empty)retouch.Remove(path);else if(old==null||!old.Equivalent(dialog.Recipe))retouch[path]=dialog.Recipe.Copy();
            }
            before.Checked=false;CommitHistory();QueueRender();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void CommitHistory()
    {
        if(historyPaused||updating||closed)return;
        var state=CurrentFrame();batch.Restore(state.Looks);
        if(historyIndex>=0&&state.Same(history[historyIndex]))return;
        if(historyIndex+1<history.Count)history.RemoveRange(historyIndex+1,history.Count-historyIndex-1);
        history.Add(state);if(history.Count>40)history.RemoveAt(0);historyIndex=history.Count-1;UpdateHistoryButtons();
    }
    void UpdateHistoryButtons(){undoButton.Enabled=historyIndex>0;redoButton.Enabled=historyIndex>=0&&historyIndex+1<history.Count;}
    void MoveHistory(int direction)
    {
        if(closed||historyPaused||pageLoading)return;
        CommitHistory();int target=historyIndex+direction;if(target<0||target>=history.Count)return;
        historyIndex=target;
        var saved=history[target];
        batch.Restore(saved.Looks);RestoreLocal(saved.Local);
        if(panelIndex>=0)DisplayLook(batch.Looks[panelIndex]);
        before.Checked=false;UpdateSelection();UpdateHistoryButtons();QueueRender();
    }
    void DisplayLook(SakiHistoryState state)
    {
        SakiPhotoSettings h=state.Settings;updating=true;
        try{
            tint.Value=h.Tint;grading=h.Grading;lensEdit=h.Lens;SetPreset(h.Preset,h.Lut);CopyFilmSettings(h);strength.Value=(int)Math.Round(h.Strength*100);
            black.Value=h.Black;white.Value=h.White;gamma.Value=(int)Math.Round(h.Gamma*10);
            brightness.Value=h.Brightness;contrast.Value=h.Contrast;saturation.Value=h.Saturation;exposure.Value=(int)Math.Round(h.Exposure*10);smartPhotometry.Value=h.SmartPhotometry;
            temperature.Value=h.Temperature;highlights.Value=h.Highlights;shadows.Value=h.Shadows;vibrance.Value=h.Vibrance;hdr.Value=h.Hdr;
            sharpness.Value=h.Sharpness;clarity.Value=h.Clarity;dehaze.Value=h.Dehaze;natureDetails.Value=h.NatureDetails;noiseReduction.Value=h.NoiseReduction;
            Array.Copy(h.Hue,hueValues,7);Array.Copy(h.HueSat,hueSatValues,7);Array.Copy(h.HueLight,hueLightValues,7);
            hueShift.Value=hueValues[hueRangeIndex];hueSat.Value=hueSatValues[hueRangeIndex];hueLight.Value=hueLightValues[hueRangeIndex];hueOverlap.Value=h.HueOverlap;
            curve.RestorePoints(state.Points);gpu.Checked=h.UseGpu;if(rawMode.Items.Count>0)rawMode.SelectedIndex=h.StandardRaw?0:1;
        }finally{updating=false;}
    }
    void OpenPerspective()
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null||panelIndex!=PhotoAt(activeTile))return;
        CommitHistory();
        int active=panelIndex;
        int targets=batch.IsSelected(active)?batch.Count:1;
        string path=paths[active];
        try{
            var settings=Snapshot();settings.Lens.Quad=null;
            using(Bitmap sample=rawOriginals[activeTile]==null?
                new SakiPhotoEngine(settings).Render(originals[activeTile],path):
                new SakiPhotoEngine(settings).RenderRawPreview(rawOriginals[activeTile],path))
            using(var dialog=new SakiPerspectiveDialog(sample,lensEdit.Quad,targets,Path.GetFileName(path))){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                batch.ApplyPerspective(active,dialog.Edit,dialog.ApplySelected);
            }
            FinishBatchChange();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void OpenLens()
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=paths[PhotoAt(activeTile)];
        try {
            SakiPhotoSettings settings=Snapshot();settings.Lens=new SakiLensEdit();settings.Grading=new SakiGrade();
            using(Bitmap sample=rawOriginals[activeTile]==null?
                new SakiPhotoEngine(settings).Render(originals[activeTile],path):
                new SakiPhotoEngine(settings).RenderRawPreview(rawOriginals[activeTile],path))
            using(var dialog=new SakiLensDialog(sample,lensEdit,grading,batch.Count,paths.Count)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                lensEdit=dialog.Edit;
            }
            before.Checked=false;CommitHistory();QueueRender();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void OpenGeometry(bool straighten)
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=paths[PhotoAt(activeTile)];SakiGeometry old;
        geometry.TryGetValue(path,out old);
        try {
            using(var lensSample=new Bitmap(originals[activeTile])){
                SakiLensEngine.ApplyBitmap(lensSample,lensEdit);
                using(var dialog=new SakiGeometryDialog(lensSample,old,straighten)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                if(dialog.Edit.IsIdentity)geometry.Remove(path);else geometry[path]=dialog.Edit;
                }
            }
            before.Checked=false;CommitHistory();QueueRender();
        } catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
    void OpenColorizer()
    {
        if(activeTile<0||originals[activeTile]==null)return;
        CommitHistory();string path=paths[PhotoAt(activeTile)];SakiColorRecipe previous;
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
            if(colorizations.TryGetValue(paths[PhotoAt(activeTile)],out recipe))recipe.Apply(sample);
            return sample;
        }catch{sample.Dispose();throw;}
    }
    void BrowsePresets()
    {
        if(activeTile<0||originals[activeTile]==null){MessageBox.Show(this,SakiText.SelectAReadablePreviewImageFirst,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        if(!lutLibraryLoaded){
            try{SakiLutLibrary.RefreshWithProgress(importedLuts);lutLibraryLoaded=true;}
            catch(Exception ex){MessageBox.Show(this,SakiText.LutLibrary+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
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
        if(closed||pageLoading||batch.Count==0)return false;
        CommitHistory();
        var output=new SakiBatchOutput(paths,batch.Targets(false),CurrentFrame());
        if(confirm&&output.Paths.Count>1&&MessageBox.Show(this,SakiText.SaveIndividualAdjustmentsFor+output.Paths.Count+
            SakiText.SelectedPhotosExistingSakiRecipesFor,SakiText.SakiSaveXmp,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return false;
        return WriteRecipes(output,confirm);
    }
    bool WriteRecipes(SakiBatchOutput output,bool confirm)
    {
        var failures=new List<string>();int saved=0;
        SakiBatchUI.ExecutarComProgresso(SakiText.SakiSaveXmp,output.Paths.Count,delegate(Action<int,string> report){
            int done=0;
            foreach(string path in output.Paths){
                report(done,SakiText.Saving+Path.GetFileName(path));
                try{SakiEditXmp.Save(path,output.For(path));saved++;}catch(Exception ex){failures.Add(path+": "+ex.Message);}
                report(++done,SakiText.Processed+Path.GetFileName(path));
            }
        });
        if(confirm||failures.Count>0)SakiBatchUI.MostrarRelatorioLote(SakiText.SakiSaveXmp,SakiText.SavedAdjustmentRecipes+saved+" / "+output.Paths.Count+SakiText.OriginalPhotosWereNotModified,failures);
        UpdateSelection();return failures.Count==0;
    }
    void LoadAdjustments(bool initial)
    {
        if(closed||pageLoading||activeTile<0||originals[activeTile]==null)return;
        string path=paths[PhotoAt(activeTile)];if(!File.Exists(SakiEditXmp.Sidecar(path)))return;
        string prompt=initial?SakiText.RestoreTheSavedXmpAdjustments:SakiText.RestoreTheSelectedPhotoSXmp;
        if(paths.Count>1)prompt+=SakiText.OnlyTheActivePhotoWillChange;
        if(MessageBox.Show(this,prompt,SakiText.SakiLoadXmp,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        CommitHistory();var previous=CurrentFrame();
        try{
            var loaded=SakiEditXmp.Load(path,previous.At(panelIndex),importedLuts);
            batch.Looks[panelIndex]=loaded.Detach();RestoreLocal(loaded);
            FinishBatchChange();
        }catch(Exception ex){
            batch.Restore(previous.Looks);RestoreLocal(previous.Local);
            DisplayLook(batch.Looks[panelIndex]);UpdateSelection();QueueRender();
            MessageBox.Show(this,ex.Message,SakiText.SakiLoadXmp,MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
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
        if(timer.Enabled){timer.Stop();CommitHistory();RenderPreviews();}
        if(largePreview==null||largePreview.IsDisposed)
        {
            Rectangle work=Screen.FromControl(this).WorkingArea;
            largePreview=new SakiPhotoLargePreview(paths,largeCache,Math.Max(work.Width,work.Height),SelectLargePreviewIndex,ToggleComparison);
            largePreview.SetComparison(compare.Checked&&!before.Checked);
            largePreview.ShowEffects=EffectMenu;
            largePreview.ToggleClipping=delegate{clipping.Checked=!clipping.Checked;};
            largePreview.InfoCommand=ToggleMetadata;
            largePreview.ExpandCommand=ToggleExpansion;
            largePreview.FormClosed+=delegate{
                largePreview=null;
                if(closed||Disposing||IsDisposed)return;
                if(expanded)ToggleExpansion();
                photoPane.Configure(photoPane.HasInfo,false);
                galleryHost.Visible=true;LayoutPreviewTiles();RefreshMetadata();ScheduleLayout();
            };
            photoPane.Configure(photoPane.HasInfo,true);
            galleryHost.Visible=false;
            photoPane.Stage.Controls.Add(largePreview);
            largePreview.Show();largePreview.BringToFront();ScheduleLayout();
        }
        RefreshLargePreview();
        if(largePreview!=null)largePreview.FocusPhoto();
    }
    void ToggleExpansion()
    {
        if(closed)return;
        expanded=!expanded;
        if(expanded){
            Controls.Add(photoPane);photoPane.BringToFront();
        }else previewLayout.Controls.Add(photoPane,0,2);
        ScheduleLayout();
        if(largePreview!=null)largePreview.FocusPhoto();
    }
    void RefreshLargePreview()
    {
        if(closed||timer.Enabled||largePreview==null||largePreview.IsDisposed)return;
        if(activeTile<0){largePreview.Close();return;}
        int index=PhotoAt(activeTile);
        largePreview.ShowClipping(clipping.Checked&&!before.Checked);
        if(!largePreview.NeedsPreview(index,previewRevision))return;
        largePreview.NextSettings=delegate(int i){return CurrentFrame().At(i).RenderSettings(SakiRaw.IsRaw(paths[i]));};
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
        CommitHistory();batch.Select(index,false,false);
        int slot=SlotFor(index);
        if(index/BlockSize!=page||slot<0||originals[slot]==null){page=index/BlockSize;LoadPage(index%BlockSize);return;}
        ActivateTile(slot);
        if(timer.Enabled){timer.Stop();RenderPreviews();}
        else RefreshLargePreview();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&!closed){closed=true;EndSplash();galleryLoadTimer.Stop();galleryLoadTimer.Dispose();draftClock.Stop();draftClock.Dispose();
            if(!draftWorker.IsBusy)draftWorker.Dispose();
            if(pageWorker!=null&&pageWorker.IsBusy)pageWorker.CancelAsync();if(largePreview!=null&&!largePreview.IsDisposed)largePreview.Close();timer.Stop();timer.Dispose();for(int i=0;i<SlotCount;i++)if(views[i]!=null)ClearTile(i);thumbCache.Dispose();largeCache.Dispose();rawCache.Clear();effects.Dispose();exportMenu.Dispose();if(cinemaLogo!=null)cinemaLogo.Dispose();tips.Dispose();}
        base.Dispose(disposing);
        if(disposing&&editorIcon!=null){editorIcon.Dispose();editorIcon=null;}
    }

    #endregion
}

#endregion

#region Toolbar and curves

// Search the possible contiguous rows (at most 256 arrangements for nine photos).
// Maximize the smallest photo height, then prefer balanced rows and use spare height.
sealed class SakiPreviewMosaic
{
    sealed class Row
    {
        internal int First,Count,Limit,Height;
    }
    readonly double[] aspects;
    readonly int[,] limits;
    readonly int width,height,gap,footer,minTile;
    SakiPreviewMosaic(Size canvas,Size[] photos,int spacing,int caption)
    {
        width=canvas.Width;height=canvas.Height;
        gap=Math.Max(0,Math.Min(spacing,Math.Min(width,height)/(photos.Length+2)));
        footer=Math.Max(0,Math.Min(caption,height-2*gap-1));
        minTile=Math.Max(1,Math.Min(42,(width-gap*(photos.Length+1))/photos.Length));
        aspects=Array.ConvertAll(photos,delegate(Size photo){return Math.Max(1,photo.Width)/(double)Math.Max(1,photo.Height);});
        limits=new int[photos.Length,photos.Length];
    }
    internal static Rectangle[] Measure(Size canvas,Size[] photos,int spacing,int caption)
    {
        if(photos.Length==0||canvas.Width<1||canvas.Height<1)return new Rectangle[0];
        return new SakiPreviewMosaic(canvas,photos,spacing,caption).Pack();
    }
    double TileWidth(int index,int photoHeight)
    {
        return Math.Max(minTile,Math.Ceiling(aspects[index]*photoHeight));
    }
    double RowWidth(Row row,int photoHeight)
    {
        double total=gap*(row.Count-1);
        for(int i=row.First;i<row.First+row.Count;i++)total+=TileWidth(i,photoHeight);
        return total;
    }
    int Limit(Row row)
    {
        int last=row.First+row.Count-1;
        int cached=limits[row.First,last];
        if(cached>0)return cached;
        int low=0,high=Math.Max(0,height-footer-2*gap);
        while(low<high){
            int mid=low+(high-low+1)/2;
            if(RowWidth(row,mid)<=width-2*gap)low=mid;else high=mid-1;
        }
        limits[row.First,last]=low;
        return low;
    }
    List<Row> Rows(int mask)
    {
        var rows=new List<Row>();
        int first=0;
        for(int end=1;end<=aspects.Length;end++){
            if(end<aspects.Length&&(mask&(1<<(end-1)))==0)continue;
            var row=new Row{First=first,Count=end-first};
            row.Limit=Limit(row);rows.Add(row);first=end;
        }
        return rows;
    }
    int Budget(List<Row> rows){return height-(rows.Count+1)*gap-rows.Count*footer;}
    int CommonHeight(List<Row> rows)
    {
        int common=Budget(rows)/rows.Count;
        foreach(Row row in rows)common=Math.Min(common,row.Limit);
        return common;
    }
    double Waste(List<Row> rows,int common)
    {
        double value=0;
        foreach(Row row in rows){
            double unused=width-2*gap-RowWidth(row,common);
            value+=unused*unused;
        }
        return value;
    }
    List<Row> ChooseRows()
    {
        List<Row> best=null;int bestHeight=0;double bestWaste=double.MaxValue;
        for(int mask=(1<<(aspects.Length-1))-1;mask>=0;mask--){
            var rows=Rows(mask);int common=CommonHeight(rows);
            if(common<1||common<bestHeight)continue;
            double waste=Waste(rows,common);
            if(common==bestHeight&&waste>=bestWaste)continue;
            best=rows;bestHeight=common;bestWaste=waste;
        }
        return best;
    }
    static int UsedHeight(List<Row> rows,int level)
    {
        int used=0;
        foreach(Row row in rows)used+=Math.Min(level,row.Limit);
        return used;
    }
    void AllocateHeight(List<Row> rows)
    {
        int budget=Budget(rows),low=CommonHeight(rows),high=budget;
        while(low<high){
            int mid=low+(high-low+1)/2;
            if(UsedHeight(rows,mid)<=budget)low=mid;else high=mid-1;
        }
        int spare=budget-UsedHeight(rows,low);
        foreach(Row row in rows){
            row.Height=Math.Min(low,row.Limit);
            if(spare>0&&row.Height<row.Limit){row.Height++;spare--;}
        }
    }
    Rectangle[] Pack()
    {
        var rows=ChooseRows();
        if(rows==null)return new Rectangle[0];
        AllocateHeight(rows);
        int y=gap;
        var bounds=new Rectangle[aspects.Length];
        foreach(Row row in rows){
            int x=(width-(int)RowWidth(row,row.Height))/2;
            for(int i=row.First;i<row.First+row.Count;i++){
                int w=(int)TileWidth(i,row.Height);
                bounds[i]=new Rectangle(x,y,w,row.Height+footer);
                x+=w+gap;
            }
            y+=row.Height+footer+gap;
        }
        return bounds;
    }
}

// Cache only image dimensions and tile rectangles outside the rendered viewport.
sealed class SakiGalleryGeometry
{
    readonly int count,blockSize;
    readonly Size[] sizes;
    readonly Rectangle[][] layouts;
    readonly int[] offsets;
    readonly HashSet<int> dirty=new HashSet<int>();
    Size canvas;
    int gap,footer;
    internal SakiGalleryGeometry(int count,int blockSize)
    {
        this.count=count;this.blockSize=blockSize;
        int blocks=Math.Max(1,(count+blockSize-1)/blockSize);
        sizes=new Size[count];layouts=new Rectangle[blocks][];offsets=new int[blocks+1];
    }
    internal int TotalHeight{get{return count==0?0:offsets[layouts.Length]+gap;}}
    internal int Top(int block){return offsets[Math.Max(0,Math.Min(layouts.Length-1,block))];}
    internal int BlockAt(int position)
    {
        int index=Array.BinarySearch(offsets,Math.Max(0,position));
        if(index<0)index=~index-1;
        return Math.Max(0,Math.Min(layouts.Length-1,index));
    }
    internal double Fraction(int block,int position)
    {
        return Math.Max(0,Math.Min(1,(position-Top(block))/(double)Math.Max(1,offsets[block+1]-Top(block))));
    }
    internal int Offset(int block,double fraction)
    {
        block=Math.Max(0,Math.Min(layouts.Length-1,block));
        return Top(block)+(int)Math.Round((offsets[block+1]-Top(block))*fraction);
    }
    internal Rectangle Bounds(int index)
    {
        var box=layouts[index/blockSize][index%blockSize];
        box.Y+=Top(index/blockSize);return box;
    }
    internal void Resize(Size size,int spacing,int caption)
    {
        size=new Size(Math.Max(1,size.Width),Math.Max(1,size.Height));
        if(size==canvas&&spacing==gap&&caption==footer)return;
        canvas=size;gap=spacing;footer=caption;
        var defaults=new Dictionary<int,Rectangle[]>();
        for(int block=0;block<layouts.Length;block++){
            int first=block*blockSize,n=Math.Min(blockSize,count-first);
            if(n<=0){layouts[block]=new Rectangle[0];continue;}
            bool known=false;
            for(int i=0;i<n;i++)if(!sizes[first+i].IsEmpty){known=true;break;}
            Rectangle[] boxes;
            if(!known&&defaults.TryGetValue(n,out boxes)){layouts[block]=boxes;continue;}
            boxes=Measure(block);layouts[block]=boxes;
            if(!known)defaults[n]=boxes;
        }
        dirty.Clear();BuildOffsets();
    }
    internal void Record(int index,Size size)
    {
        if(sizes[index]==size)return;
        sizes[index]=size;dirty.Add(index/blockSize);
    }
    internal void Reflow()
    {
        if(dirty.Count==0)return;
        foreach(int block in dirty)layouts[block]=Measure(block);
        dirty.Clear();BuildOffsets();
    }
    Rectangle[] Measure(int block)
    {
        int first=block*blockSize,n=Math.Min(blockSize,count-first);
        var photos=new Size[n];
        for(int i=0;i<n;i++)photos[i]=sizes[first+i].IsEmpty?new Size(4,3):sizes[first+i];
        var boxes=SakiPreviewMosaic.Measure(canvas,photos,gap,footer);
        if(boxes.Length==n)return boxes;
        // Very narrow galleries and extreme panoramas can need more than one viewport.
        boxes=new Rectangle[n];int y=gap,w=Math.Max(1,canvas.Width-2*gap);
        for(int i=0;i<n;i++){
            int h=Math.Max(1,(int)Math.Min(Math.Max(1,canvas.Height-footer),w*(double)photos[i].Height/Math.Max(1,photos[i].Width)));
            int width=Math.Max(1,Math.Min(w,(int)Math.Min(w,h*(double)photos[i].Width/Math.Max(1,photos[i].Height))));
            boxes[i]=new Rectangle((canvas.Width-width)/2,y,width,h+footer);y+=h+footer+gap;
        }
        return boxes;
    }
    void BuildOffsets()
    {
        int block=0;
        foreach(var boxes in layouts){
            int bottom=0;
            foreach(var box in boxes)bottom=Math.Max(bottom,box.Bottom);
            offsets[block+1]=(int)Math.Min(Int32.MaxValue-gap,(long)offsets[block]+bottom);
            block++;
        }
    }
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

static class SakiToolbarIcons
{
    internal enum Glyph { Undo, Redo, Split, Info, Crop, Straighten, WhiteBalance, Aberration, Spot, Local, Histogram, Lens, RedEye, Brush, Grade, Warning, Lowprofile, Quad, Iris }
    static readonly Color Accent=Color.FromArgb(192,0,93);
    static readonly Color ActiveBackground=Color.FromArgb(250,232,241);
    internal static Action Bind(ButtonBase button,Glyph glyph,string accessibleName,Func<bool> active)
    {
        button.Text="";button.AccessibleName=accessibleName;button.AccessibleDescription=accessibleName;
        button.AutoSize=false;button.Size=new Size(30,30);button.Margin=new Padding(0,3,5,3);
        button.FlatStyle=FlatStyle.Flat;button.UseVisualStyleBackColor=false;
        button.FlatAppearance.BorderSize=0;button.FlatAppearance.MouseOverBackColor=Color.FromArgb(238,238,238);
        button.FlatAppearance.MouseDownBackColor=ActiveBackground;button.FlatAppearance.CheckedBackColor=Color.White;
        button.ImageAlign=ContentAlignment.MiddleCenter;button.TextImageRelation=TextImageRelation.Overlay;
        Bitmap owned=null;int lastSize=0;bool lastEnabled=false,lastActive=false;
        Action refresh=delegate {
            if(button.IsDisposed||button.Disposing)return;
            bool enabled=button.Enabled,on=active!=null&&active();
            int size=Math.Max(12,Math.Min(48,Math.Min(button.Width,button.Height)*3/4));
            button.BackColor=Color.White;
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
                    case Glyph.RedEye:
                        g.DrawBezier(p,2,12,7,3,17,3,22,12);
                        g.DrawBezier(p,22,12,17,21,7,21,2,12);
                        g.DrawEllipse(p,8,8,8,8);break;
                    case Glyph.Local:DrawLocal(g,p);break;
                    case Glyph.Quad:
                        g.DrawPolygon(p,new[]{new Point(6,4),new Point(18,4),new Point(22,20),new Point(2,20)});
                        g.DrawLine(p,12,4,12,20);g.DrawLine(p,4,11,20,11);break;
                    case Glyph.Iris:
                        g.DrawEllipse(p,2,2,20,20);
                        g.TranslateTransform(12,12);
                        for(int n=0;n<6;n++){g.DrawLine(p,-3,-4,9,-4);g.RotateTransform(60);}
                        break;
                    case Glyph.Lens:
                        g.DrawEllipse(p,3,3,18,18);g.DrawEllipse(p,7,7,10,10);g.DrawLine(p,12,3,12,7);g.DrawLine(p,21,12,17,12);break;
                    case Glyph.Brush:
                        g.DrawPolygon(p,new[]{new Point(8,14),new Point(19,3),new Point(21,5),new Point(12,17)});
                        g.DrawBezier(p,8,14,4,13,6,18,2,21);g.DrawBezier(p,2,21,8,21,12,21,12,17);break;
                    case Glyph.Grade:
                        g.DrawEllipse(p,7,2,10,10);g.DrawEllipse(p,2,11,10,10);g.DrawEllipse(p,12,11,10,10);break;
                    case Glyph.Lowprofile:
                        g.DrawPolygon(p,new[]{new Point(2,4),new Point(22,4),new Point(14,13),new Point(14,19),new Point(10,21),new Point(10,13)});
                        break;
                    case Glyph.Warning:
                        g.DrawPolygon(p,new[]{new Point(12,2),new Point(22,20),new Point(2,20)});
                        g.DrawLine(p,12,9,12,13);g.FillEllipse(ink,10.7f,15.3f,2.6f,2.6f);break;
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
    internal static byte[] BuildTable(List<PointF> p)
    {
        double[] values=BuildCurve(p,256);byte[] result=new byte[256];
        for(int i=0;i<256;i++)result[i]=(byte)Math.Max(0,Math.Min(255,(int)Math.Round(values[i]*255)));return result;
    }
    internal static float[] BuildFloatTable(List<PointF> p,int count)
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

#endregion

#region Batch editing and history

sealed class SakiHistoryState
{
    internal readonly SakiPhotoSettings Settings;internal readonly PointF[][] Points;
    internal SakiHistoryState(SakiPhotoSettings settings,PointF[][] points){Settings=settings;Points=points;}
    static int[] Values(SakiPhotoSettings s){return new[]{s.UseGpu?1:0,s.StandardRaw?1:0,(int)Math.Round(s.Strength*100),(int)Math.Round(s.Gamma*10),s.Black,s.White,s.Brightness,s.Contrast,s.Saturation,(int)Math.Round(s.Exposure*10),s.SmartPhotometry,s.Temperature,s.Highlights,s.Shadows,s.Vibrance,s.Hdr,s.Sharpness,s.Clarity,s.Dehaze,s.NatureDetails,s.NoiseReduction,s.Grain,s.Vignette,s.Bloom,s.GrainSize,s.GrainRoughness,s.FilmIso,s.HueOverlap,s.Lens.Distortion,s.Lens.Vignette,s.Lens.Vertical,s.Lens.Horizontal};}
    internal static bool Equal<T>(T[] a,T[] b)
    {
        if(a.Length!=b.Length)return false;
        var eq=EqualityComparer<T>.Default;
        int index=0;
        foreach(T value in a)
            if(!eq.Equals(value,b[index++]))return false;
        return true;
    }
    static bool SameMap<T>(Dictionary<string,T> a,Dictionary<string,T> b) where T:class
    {        if(Object.ReferenceEquals(a,b))return true;
        if(a==null||b==null)return false;
if(a.Count!=b.Count)return false;foreach(var pair in a){T value;if(!b.TryGetValue(pair.Key,out value)||!Object.ReferenceEquals(pair.Value,value))return false;}return true;}
    internal SakiHistoryState Detach()
    {
        var s=Settings.Copy();
        s.Geometry=null;s.Colorizations=null;s.Retouch=null;s.Curves=null;s.FloatCurves=null;
        return new SakiHistoryState(s,Points);
    }
    internal SakiPhotoSettings RenderSettings(bool raw)
    {
        var s=Settings.Copy();
        if(raw)s.FloatCurves=new float[4][];else s.Curves=new byte[4][];
        for(int i=0;i<4;i++){
            var knots=new List<PointF>(Points[i]);
            if(raw)s.FloatCurves[i]=SakiPhotoCurve.BuildFloatTable(knots,4097);
            else s.Curves[i]=SakiPhotoCurve.BuildTable(knots);
        }
        return s;
    }
    internal bool Same(SakiHistoryState other){return SameLook(other)&&SameLocal(other);}
    internal bool SameLook(SakiHistoryState other)
    {
        SakiPhotoSettings a=Settings,b=other.Settings;
        if(a.Tint!=b.Tint||!a.Grading.Equals(b.Grading)||!object.Equals(a.Lens.Quad,b.Lens.Quad))return false;
        if(a.Preset!=b.Preset||a.Lut!=b.Lut||!Equal(Values(a),Values(b))||!Equal(a.Hue,b.Hue)||!Equal(a.HueSat,b.HueSat)||!Equal(a.HueLight,b.HueLight))return false;
        for(int i=0;i<4;i++)if(!Equal(Points[i],other.Points[i]))return false;
        return true;
    }
    internal bool SameLocal(SakiHistoryState other)
    {
        SakiPhotoSettings a=Settings,b=other.Settings;
        return SameMap(a.Geometry,b.Geometry)&&SameMap(a.Colorizations,b.Colorizations)&&SameMap(a.Retouch,b.Retouch);
    }
}

sealed class SakiPhotoBatch
{
    internal SakiHistoryState[] Looks { get; private set; }
    readonly bool[] selected;
    int anchor;
    internal int Count { get; private set; }
    internal bool IsSelected(int i){return i>=0&&i<selected.Length&&selected[i];}
    internal SakiPhotoBatch(int count,SakiHistoryState initial)
    {
        selected=new bool[count];Looks=new SakiHistoryState[count];
        SakiHistoryState look=initial.Detach();
        for(int i=0;i<count;i++)Looks[i]=look;
        All(0);
    }
    internal void SetSelection(List<bool> flags,int focus)
    {
        Count=0;anchor=-1;
        for(int i=0;i<selected.Length;i++){
            selected[i]=flags[i];if(!selected[i])continue;
            Count++;if(anchor<0)anchor=i;
        }
        if(IsSelected(focus))anchor=focus;
        if(anchor<0)anchor=0;
    }
    internal void All(int focus)
    {
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- Write each bool array slot in place; Array.Fill is unavailable on .NET Framework 4.
        for(int i=0;i<selected.Length;i++)selected[i]=true;
        Count=selected.Length;anchor=Math.Max(0,focus);
    }
    internal SakiPhotoBatch Subset(List<int> keep,int focus)
    {
        var next=new SakiPhotoBatch(keep.Count,Looks[keep[0]]);
        next.Count=0;next.anchor=focus;
        int destination=0;
        foreach(int original in keep){
            next.Looks[destination]=Looks[original];
            next.selected[destination]=IsSelected(original);
            if(next.selected[destination])next.Count++;
            destination++;
        }
        if(next.Count==0)next.Select(focus,false,false);
        return next;
    }
    internal SakiPhotoBatch Append(int count,SakiHistoryState initial)
    {
        var next=new SakiPhotoBatch(Looks.Length+count,initial);
        Array.Copy(Looks,next.Looks,Looks.Length);
        Array.Clear(next.selected,0,Looks.Length);
        next.Count=count;next.anchor=Looks.Length;
        return next;
    }
    internal void Select(int index,bool control,bool shift)
    {
        if(index<0||index>=selected.Length)return;
        if(shift){
            int first=Math.Min(anchor,index),last=Math.Max(anchor,index);
            Count=0;
            for(int i=0;i<selected.Length;i++){
                selected[i]=(control&&selected[i])||(i>=first&&i<=last);
                if(selected[i])Count++;
            }
            return;
        }
        anchor=index;
        if(!control){Array.Clear(selected,0,selected.Length);Count=0;}
        if(selected[index]){selected[index]=false;Count--;}
        else if(!selected[index]){selected[index]=true;Count++;}
    }
    internal IEnumerable<int> Targets(bool all)
    {
        for(int i=0;i<selected.Length;i++)if(all||selected[i])yield return i;
    }
    internal void Restore(SakiHistoryState[] saved)
    {Looks=(SakiHistoryState[])saved.Clone();}
    internal void Stamp(SakiHistoryState source,bool all)
    {
        var look=source.Detach();
        foreach(int i in Targets(all))if(!Looks[i].SameLook(look))Looks[i]=look;
    }
    // Selected photos can share an immutable look and history can still refer to it.
    // Copy just the affected looks and change the projection, never the other settings.
    internal void ApplyPerspective(int active,SakiPerspective quad,bool includeSelected)
    {
        if(active<0||active>=Looks.Length)throw new ArgumentOutOfRangeException("active");
        var next=(SakiHistoryState[])Looks.Clone();
        var updated=new Dictionary<SakiHistoryState,SakiHistoryState>();
        for(int i=0;i<next.Length;i++){
            if(i!=active&&!(includeSelected&&IsSelected(i)))continue;
            SakiHistoryState old=Looks[i],replacement;
            if(object.Equals(old.Settings.Lens.Quad,quad))continue;
            if(!updated.TryGetValue(old,out replacement)){
                var settings=old.Settings.Copy();
                settings.Lens.Quad=quad;
                replacement=new SakiHistoryState(settings,old.Points);
                updated.Add(old,replacement);
            }
            next[i]=replacement;
        }
        Looks=next;
    }
    internal SakiHistoryState[] Preview(int active,SakiHistoryState controls)
    {
        var draft=(SakiHistoryState[])Looks.Clone();
        if(!IsSelected(active)||Looks[active].SameLook(controls))return draft;
        var from=Looks[active];
        var to=controls.Detach();
        var changed=new Dictionary<SakiHistoryState,SakiHistoryState>();
        changed[from]=to;
        foreach(int i in Targets(false)){
            SakiHistoryState original=Looks[i],result;
            if(!changed.TryGetValue(original,out result)){
                result=Merge(original,from,to);changed.Add(original,result);
            }
            draft[i]=result;
        }
        return draft;
    }
    static int[] MergeChannels(int[] current,int[] from,int[] to)
    {
        int[] v=(int[])current.Clone();
        for(int i=0;i<7;i++)if(from[i]!=to[i])v[i]=to[i];
        return v;
    }
    static SakiHistoryState Merge(SakiHistoryState current,SakiHistoryState from,SakiHistoryState to)
    {
        var h=current.Settings.Copy();var a=from.Settings;var b=to.Settings;
        if(a.Preset!=b.Preset||a.Lut!=b.Lut){h.Preset=b.Preset;h.Lut=b.Lut;h.Strength=b.Strength;}
        if(a.Black!=b.Black){h.Black=b.Black;h.White=Math.Max(h.White,h.Black+1);}
        if(a.White!=b.White){h.White=b.White;h.Black=Math.Min(h.Black,h.White-1);}
        h.Hue=MergeChannels(h.Hue,a.Hue,b.Hue);
        h.HueSat=MergeChannels(h.HueSat,a.HueSat,b.HueSat);
        h.HueLight=MergeChannels(h.HueLight,a.HueLight,b.HueLight);
        if(!object.Equals(a.Lens.Quad,b.Lens.Quad))h.Lens.Quad=b.Lens.Quad;
        if(a.Lens.Vertical!=b.Lens.Vertical)h.Lens.Vertical=b.Lens.Vertical;
        if(a.Lens.Horizontal!=b.Lens.Horizontal)h.Lens.Horizontal=b.Lens.Horizontal;
        if(a.Lens.Distortion!=b.Lens.Distortion)h.Lens.Distortion=b.Lens.Distortion;
        if(a.Lens.Vignette!=b.Lens.Vignette)h.Lens.Vignette=b.Lens.Vignette;
        if(!a.Grading.Equals(b.Grading))h.Grading=b.Grading;
        if(a.StandardRaw!=b.StandardRaw)h.StandardRaw=b.StandardRaw;
        if(a.UseGpu!=b.UseGpu)h.UseGpu=b.UseGpu;
        if(a.Strength!=b.Strength)h.Strength=b.Strength;
        if(a.Gamma!=b.Gamma)h.Gamma=b.Gamma;
        if(a.Exposure!=b.Exposure)h.Exposure=b.Exposure;
        if(a.Brightness!=b.Brightness)h.Brightness=b.Brightness;
        if(a.Contrast!=b.Contrast)h.Contrast=b.Contrast;
        if(a.Saturation!=b.Saturation)h.Saturation=b.Saturation;
        if(a.Temperature!=b.Temperature)h.Temperature=b.Temperature;
        if(a.Tint!=b.Tint)h.Tint=b.Tint;
        if(a.Highlights!=b.Highlights)h.Highlights=b.Highlights;
        if(a.Shadows!=b.Shadows)h.Shadows=b.Shadows;
        if(a.Vibrance!=b.Vibrance)h.Vibrance=b.Vibrance;
        if(a.Hdr!=b.Hdr)h.Hdr=b.Hdr;
        if(a.Sharpness!=b.Sharpness)h.Sharpness=b.Sharpness;
        if(a.Clarity!=b.Clarity)h.Clarity=b.Clarity;
        if(a.Dehaze!=b.Dehaze)h.Dehaze=b.Dehaze;
        if(a.NatureDetails!=b.NatureDetails)h.NatureDetails=b.NatureDetails;
        if(a.NoiseReduction!=b.NoiseReduction)h.NoiseReduction=b.NoiseReduction;
        if(a.Grain!=b.Grain)h.Grain=b.Grain;
        if(a.Vignette!=b.Vignette)h.Vignette=b.Vignette;
        if(a.Bloom!=b.Bloom)h.Bloom=b.Bloom;
        if(a.GrainSize!=b.GrainSize)h.GrainSize=b.GrainSize;
        if(a.GrainRoughness!=b.GrainRoughness)h.GrainRoughness=b.GrainRoughness;
        if(a.FilmIso!=b.FilmIso)h.FilmIso=b.FilmIso;
        if(a.HueOverlap!=b.HueOverlap)h.HueOverlap=b.HueOverlap;
        if(a.SmartPhotometry!=b.SmartPhotometry)h.SmartPhotometry=b.SmartPhotometry;
        var points=(PointF[][])current.Points.Clone();
        for(int c=0;c<4;c++)if(!SakiHistoryState.Equal(from.Points[c],to.Points[c]))points[c]=to.Points[c];
        var result=new SakiHistoryState(h,points);
        return current.SameLook(result)?current:result;
    }
}

sealed class SakiBatchFrame
{
    internal readonly SakiHistoryState[] Looks;
    internal readonly SakiHistoryState Local;
    internal SakiBatchFrame(SakiHistoryState[] looks,SakiHistoryState local){Looks=looks;Local=local;}
    internal SakiHistoryState At(int i)
    {
        var look=Looks[i];var h=look.Settings.Copy();
        h.Retouch=Local.Settings.Retouch;h.Geometry=Local.Settings.Geometry;
        h.Colorizations=Local.Settings.Colorizations;
        return new SakiHistoryState(h,look.Points);
    }
    internal SakiBatchFrame Append(int count,SakiHistoryState initial)
    {
        var extended=new SakiHistoryState[Looks.Length+count];
        Array.Copy(Looks,extended,Looks.Length);
        for(int i=Looks.Length;i<extended.Length;i++)extended[i]=initial;
        return new SakiBatchFrame(extended,Local);
    }
    static Dictionary<string,T> Without<T>(Dictionary<string,T> source,HashSet<string> removed)
    {
        var result=new Dictionary<string,T>(StringComparer.OrdinalIgnoreCase);
        foreach(var pair in source)
            if(!removed.Contains(Path.GetFullPath(pair.Key)))result.Add(pair.Key,pair.Value);
        return result;
    }
    internal SakiBatchFrame Restrict(List<int> keep,HashSet<string> removed)
    {
        var settings=Local.Settings.Copy();
        settings.Geometry=Without(settings.Geometry,removed);
        settings.Colorizations=Without(settings.Colorizations,removed);
        settings.Retouch=Without(settings.Retouch,removed);
        return new SakiBatchFrame(keep.ConvertAll(delegate(int i){return Looks[i];}).ToArray(),new SakiHistoryState(settings,Local.Points));
    }
    internal bool Same(SakiBatchFrame other)
    {return SakiHistoryState.Equal(Looks,other.Looks)&&Local.SameLocal(other.Local);}
}

sealed class SakiBatchOutput
{
    internal readonly List<string> Paths=new List<string>();
    readonly Dictionary<string,SakiHistoryState> photos=new Dictionary<string,SakiHistoryState>(StringComparer.OrdinalIgnoreCase);
    internal bool PreserveMetadata=true;
    internal string RawExtension=".tif";
    internal SakiBatchOutput(List<string> files,IEnumerable<int> targets,SakiBatchFrame frame)
    {
        foreach(int i in targets){
            string path=files[i];
            if(photos.ContainsKey(path))continue;
            photos.Add(path,frame.At(i));Paths.Add(path);
        }
    }
    internal SakiHistoryState For(string path){return photos[path];}
    internal SakiPhotoSettings RenderSettings(string path)
    {
        var s=For(path).RenderSettings(SakiRaw.IsRaw(path));
        s.PreserveMetadata=PreserveMetadata;s.RawExtension=RawExtension;return s;
    }
}

#endregion

#region Split, zoom and preview cache

sealed class SakiToolIcon:Control
{
    internal enum Symbol { ZoomOut,ZoomIn,Pan,Wand,FocusPoint,PaintBrush,Erase,Previous,Next,Expand,Close,Info }
    readonly Symbol symbol;
    readonly bool toggle;
    readonly bool caption;
    bool hover,selected;
    internal event EventHandler CheckedChanged;
    internal bool Checked
    {
        get{return selected;}
        set{if(selected==value)return;selected=value;Invalidate();if(CheckedChanged!=null)CheckedChanged(this,EventArgs.Empty);}
    }
    internal SakiToolIcon(Symbol glyph,string label,bool check,bool withText=false)
    {
        symbol=glyph;toggle=check;caption=withText;
        AccessibleName=label;AccessibleRole=check?AccessibleRole.CheckButton:AccessibleRole.PushButton;
        Cursor=Cursors.Hand;Size=new Size(32,28);Margin=new Padding(2);TabStop=true;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
            ControlStyles.ResizeRedraw|ControlStyles.Opaque|ControlStyles.Selectable,true);
    }
    protected override void OnClick(EventArgs e){if(toggle)Checked=!Checked;base.OnClick(e);}
    protected override bool ProcessDialogKey(Keys key)
    {
        if(key==Keys.Space||key==Keys.Enter){OnClick(EventArgs.Empty);return true;}
        return base.ProcessDialogKey(key);
    }
    protected override bool IsInputKey(Keys key){return key!=Keys.Space&&base.IsInputKey(key);}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        Color paper=Parent==null?BackColor:Parent.BackColor;
        Color ink=!Enabled?Color.FromArgb(164,164,168):Checked?Color.FromArgb(192,0,93):
            hover?Color.FromArgb(0,105,180):Color.FromArgb(43,45,49);
        var style=new IconStyle{Font=Font,Paper=paper.A==255?paper:SystemColors.Control,Ink=ink,
            Marked=Checked||(Focused&&ShowFocusCues)};
        PaintFace(e.Graphics,ClientSize,symbol,caption?AccessibleName:null,style);
    }
    internal struct IconStyle
    {
        internal Font Font;
        internal Color Paper,Ink;
        internal bool Marked;
    }
    // One opaque pass per button. The symbol and the label have disjoint drawing areas.
    // Vector paths do not depend on the user's icon font or a fallback glyph.
    internal static void PaintFace(Graphics g,Size size,Symbol glyph,string label,IconStyle style)
    {
        Font font=style.Font;
        Color paper=style.Paper,ink=style.Ink;
        int w=size.Width,h=size.Height;
        if(w<=0||h<=0)return;
        var state=g.Save();
        try{
            g.SetClip(new Rectangle(0,0,w,h),System.Drawing.Drawing2D.CombineMode.Intersect);
            using(var fill=new SolidBrush(paper))g.FillRectangle(fill,0,0,w,h);
            int edge=Math.Min(w,Math.Min(h,Math.Max(24,font.Height+7)));
            int gap=4;
            using(var format=new StringFormat(StringFormat.GenericTypographic)){
                format.FormatFlags|=StringFormatFlags.NoWrap;
                format.LineAlignment=StringAlignment.Center;
                int text=string.IsNullOrEmpty(label)?0:(int)Math.Ceiling(g.MeasureString(label,font,1000,format).Width)+2;
                bool show=text>0&&w>=edge+gap+text&&h>=font.Height+3;
                int x=show?(w-edge-gap-text)/2:(w-edge)/2;
                var icon=new Rectangle(x,(h-edge)/2,edge,edge);
                PaintSymbol(g,icon,glyph,ink);
                if(show){
                    var area=new Rectangle(icon.Right+gap,0,text,h-2);
                    var textState=g.Save();
                    g.SetClip(area,System.Drawing.Drawing2D.CombineMode.Intersect);
                    using(var brush=new SolidBrush(ink))g.DrawString(label,font,brush,area,format);
                    g.Restore(textState);
                }
            }
            if(style.Marked&&h>=3)
                using(var pen=new Pen(ink,2))g.DrawLine(pen,w/4,h-2,w*3/4,h-2);
        }finally{g.Restore(state);}
    }
    internal static void PaintSymbol(Graphics g,Rectangle rect,Symbol symbol,Color ink)
    {
        var save=g.Save();
        try{
            float size=Math.Min(rect.Width,rect.Height)-4;
            if(size<=0)return;
            g.TranslateTransform(rect.X+(rect.Width-size)/2,rect.Y+(rect.Height-size)/2);
            g.ScaleTransform(size/24,size/24);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var pen=new Pen(ink,1.95f)){
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                switch(symbol){
                case Symbol.Pan:
                    g.TranslateTransform(12,12);
                    for(int i=0;i<4;i++){
                        g.DrawLine(pen,0,0,0,-10);
                        g.DrawLines(pen,new[]{new PointF(-3,-7),new PointF(0,-10),new PointF(3,-7)});
                        g.RotateTransform(90);
                    }
                    break;
                case Symbol.Wand:
                    g.DrawPolygon(pen,new[]{new PointF(2,19),new PointF(14,7),new PointF(17,10),new PointF(5,22)});
                    g.DrawLine(pen,11,10,14,13);pen.Width=1.55f;
                    g.DrawLine(pen,14,2,14,4);g.DrawLine(pen,20,4,18,6);g.DrawLine(pen,20,10,22,10);
                    g.DrawLine(pen,8,3,10,5);g.DrawLine(pen,18,15,20,17);g.DrawLine(pen,6,8,8,8);
                    break;
                case Symbol.PaintBrush:
                    g.DrawPolygon(pen,new[]{new Point(8,13),new Point(19,2),new Point(22,5),new Point(12,16)});
                    g.DrawBezier(pen,8,13,2,13,6,19,2,21);
                    g.DrawBezier(pen,2,21,7,22,12,21,12,16);
                    break;
                case Symbol.Erase:
                    g.DrawPolygon(pen,new[]{new Point(2,14),new Point(14,2),new Point(22,10),new Point(12,20),new Point(8,20)});
                    g.DrawLine(pen,7,9,15,17);g.DrawLine(pen,12,20,22,20);
                    break;
                case Symbol.FocusPoint:
                case Symbol.Info:
                    g.DrawEllipse(pen,3,3,18,18);
                    if(symbol==Symbol.Info){g.DrawLine(pen,12,11,12,17);g.DrawLine(pen,12,7,12,7.7f);}
                    else{
                        g.DrawEllipse(pen,9,9,6,6);
                        g.DrawLine(pen,1,12,5,12);g.DrawLine(pen,19,12,23,12);
                        g.DrawLine(pen,12,1,12,5);g.DrawLine(pen,12,19,12,23);
                    }
                    break;
                case Symbol.Previous:
                case Symbol.Next:
                    int dx=symbol==Symbol.Previous?1:-1;
                    g.DrawLines(pen,new[]{new Point(12+3*dx,5),new Point(12-4*dx,12),new Point(12+3*dx,19)});
                    break;
                case Symbol.Expand:
                    g.TranslateTransform(12,12);
                    for(int i=0;i<4;i++){
                        g.DrawLines(pen,new[]{new Point(3,-9),new Point(9,-9),new Point(9,-3)});
                        g.RotateTransform(90);
                    }
                    break;
                case Symbol.Close:
                    g.DrawLine(pen,5,5,19,19);g.DrawLine(pen,5,19,19,5);
                    break;
                default:
                    g.DrawEllipse(pen,2.5f,2.5f,14,14);
                    pen.Width=2.8f;g.DrawLine(pen,15,15,21,21);
                    pen.Width=1.7f;g.DrawLine(pen,6.2f,9.5f,12.8f,9.5f);
                    if(symbol==Symbol.ZoomIn)g.DrawLine(pen,9.5f,6.2f,9.5f,12.8f);
                    break;
                }
            }
        }finally{g.Restore(save);}
    }
}

sealed class SakiZoomView
{
    internal float Level{get;private set;}
    internal bool PanTool;
    internal bool Panning{get;private set;}
    internal event Action Changed;
    PointF center=new PointF(.5f,.5f);
    Point start;
    RectangleF startBounds;
    internal SakiZoomView(){Level=1;}
    static float Offset(float room,float size,float focus)
    {return size<=room?(room-size)/2:Math.Max(room-size,Math.Min(0,room/2-size*focus));}
    internal RectangleF Bounds(Size client,Size content,int inset)
    {
        float w=client.Width-inset*2,h=client.Height-inset*2;
        if(content.Width<=0||content.Height<=0||w<=0||h<=0)return RectangleF.Empty;
        float scale=Math.Min(w/content.Width,h/content.Height)*Level;
        float iw=content.Width*scale,ih=content.Height*scale;
        return new RectangleF(inset+Offset(w,iw,center.X),inset+Offset(h,ih,center.Y),iw,ih);
    }
    static float Unit(float x){return Math.Max(0,Math.Min(1,x));}
    internal void ZoomAt(float factor,Point point,RectangleF bounds,Size client)
    {
        if(Panning||bounds.IsEmpty)return;
        float next=Math.Max(1,Math.Min(8,Level*factor));
        if(next==Level)return;
        if(next<=1){Fit();return;}
        float ratio=next/Level;
        center=new PointF(Unit((point.X-bounds.Left)/bounds.Width+(client.Width*.5f-point.X)/(bounds.Width*ratio)),
            Unit((point.Y-bounds.Top)/bounds.Height+(client.Height*.5f-point.Y)/(bounds.Height*ratio)));
        Level=next;Notify();
    }
    internal void Fit()
    {Panning=false;Level=1;PanTool=false;center=new PointF(.5f,.5f);Notify();}
    internal void LeavePan()
    {
        if(!PanTool&&!Panning)return;
        PanTool=false;Panning=false;Notify();
    }
    internal bool Start(MouseEventArgs e,RectangleF bounds)
    {
        if(e.Button!=MouseButtons.Middle&&!(e.Button==MouseButtons.Left&&PanTool))return false;
        if(Level>1&&!bounds.IsEmpty){Panning=true;start=e.Location;startBounds=bounds;}
        return true;
    }
    internal void Pan(Point p,Size client)
    {
        if(!Panning)return;
        center=new PointF(Unit((client.Width*.5f-startBounds.Left-(p.X-start.X))/startBounds.Width),
            Unit((client.Height*.5f-startBounds.Top-(p.Y-start.Y))/startBounds.Height));
        Notify();
    }
    internal void End(){Panning=false;}
    void Notify(){if(Changed!=null)Changed();}
    internal static int Shortcut(Keys key)
    {
        if(key==(Keys.Control|Keys.Shift|Keys.Oemplus))return 1;
        if((key&Keys.Modifiers)!=Keys.Control)return -1;
        switch(key&Keys.KeyCode){
            case Keys.Add:case Keys.Oemplus:return 1;
            case Keys.Subtract:case Keys.OemMinus:return 2;
            case Keys.D0:case Keys.NumPad0:return 0;
        }
        return -1;
    }
    internal FlowLayoutPanel Bar(Action<int> command)
    {
        var bar=new FlowLayoutPanel{Size=new Size(263,32),WrapContents=false,AutoScroll=false,Margin=Padding.Empty,BackColor=Color.White};
        var minus=new SakiToolIcon(SakiToolIcon.Symbol.ZoomOut,"Zoom out",false);
        var plus=new SakiToolIcon(SakiToolIcon.Symbol.ZoomIn,"Zoom in",false);
        var amount=new Label{Width=48,Height=30,Margin=Padding.Empty,TextAlign=ContentAlignment.MiddleCenter};
        var fit=new Button{Text=SakiText.FitImage,Width=87,Height=28,Margin=new Padding(2),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        fit.FlatAppearance.BorderSize=0;
        var pan=new SakiToolIcon(SakiToolIcon.Symbol.Pan,"Pan",true);
        var hints=new ToolTip();
        bar.Disposed+=delegate{hints.Dispose();};
        hints.SetToolTip(minus,"Zoom out (Ctrl+−)");hints.SetToolTip(plus,"Zoom in (Ctrl++)");
        hints.SetToolTip(fit,SakiText.FitImage+" (Ctrl+0)");hints.SetToolTip(pan,SakiText.ZoomPanHint);
        minus.Click+=delegate{command(2);};plus.Click+=delegate{command(1);};fit.Click+=delegate{command(0);};
        pan.CheckedChanged+=delegate{PanTool=pan.Checked;};
        Action sync=delegate{
            amount.Text=Level.ToString("0.##")+"×";plus.Enabled=Level<8;minus.Enabled=pan.Enabled=Level>1;
            pan.Checked=PanTool;
        };
        Changed+=sync;sync();
        bar.Controls.AddRange(new Control[]{minus,amount,plus,fit,pan});
        Action arrange=delegate{
            int w=bar.ClientSize.Width;
            int arrows=minus.Width+minus.Margin.Horizontal+plus.Width+plus.Margin.Horizontal;
            int withPan=arrows+pan.Width+pan.Margin.Horizontal;
            int withFit=withPan+fit.Width+fit.Margin.Horizontal;
            amount.Visible=w>=withFit+amount.Width+amount.Margin.Horizontal;
            fit.Visible=w>=withFit;
            pan.Visible=w>=withPan;
        };
        bar.ClientSizeChanged+=delegate{arrange();};
        bar.FontChanged+=delegate{arrange();};arrange();
        return bar;
    }
}

sealed class SakiComparePictureBox : PictureBox
{
    Image original;
    bool comparison,dragging,suppressClick;
    float split=.5f;
    int grabOffset;
    internal SakiComparePictureBox(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;}
    internal SakiZoomView Zoom{get;private set;}
    internal void EnableZoom()
    {
        Zoom=new SakiZoomView();Zoom.Changed+=Invalidate;
        SetStyle(ControlStyles.Selectable,true);
    }
    internal void ZoomCommand(int command)
    {
        if(Zoom==null||dragging||Zoom.Panning)return;
        if(command==0)Zoom.Fit();
        else Zoom.ZoomAt(command==1?1.25f:.8f,new Point(Width/2,Height/2),ImageBounds(),ClientSize);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if(Zoom==null||dragging||e.Delta==0)return;
        Rectangle bounds=ImageBounds();
        if(bounds.Contains(e.Location))Zoom.ZoomAt(e.Delta>0?1.25f:.8f,e.Location,bounds,ClientSize);
    }
    Bitmap warning;
    Image inspected;
    bool warn;
    internal void ShowClipping(bool enabled)
    {
        warn=enabled;RefreshWarning();Invalidate();
    }
    void RefreshWarning()
    {
        Image source=warn?Image:null;
        if(Object.ReferenceEquals(inspected,source))return;
        if(warning!=null){warning.Dispose();warning=null;}
        inspected=source;
        if(source!=null)warning=SakiClipping.Overlay((Bitmap)source);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&warning!=null){warning.Dispose();warning=null;}
        inspected=null;base.Dispose(disposing);
    }
    internal void SetComparison(Image source,bool enabled)
    {
        original=source;comparison=enabled;
        if(!CanCompare&&dragging){dragging=false;if(Capture)Capture=false;Cursor=Cursors.Hand;}
        Invalidate();
    }
    bool CanCompare {get{return comparison&&original!=null&&Image!=null&&original.Size==Image.Size;}}
    Rectangle ImageBounds()
    {
        Rectangle area=ClientRectangle;
        if(Image==null||area.Width<1||area.Height<1)return Rectangle.Empty;
        if(Zoom!=null&&Zoom.Level>1)return Rectangle.Round(Zoom.Bounds(ClientSize,Image.Size,0));
        float scale=Math.Min(area.Width/(float)Image.Width,area.Height/(float)Image.Height);
        int w=Math.Max(1,(int)(Image.Width*scale)),h=Math.Max(1,(int)(Image.Height*scale));
        return new Rectangle(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
    }
    Rectangle VisibleImage(){return Rectangle.Intersect(ClientRectangle,ImageBounds());}
    int DividerX(Rectangle r){return r.Left+(int)Math.Round(split*r.Width);}
    Rectangle Grip(Rectangle r)
    {
        int w=Math.Min(30,Math.Min(r.Width,r.Height)),h=w;
        int x=Math.Max(r.Left,Math.Min(r.Right-w,DividerX(r)-w/2));
        return new Rectangle(x,r.Top+(r.Height-h)/2,w,h);
    }
    bool HitDivider(Point p)
    {
        if(!CanCompare)return false;
        Rectangle r=VisibleImage();
        return r.Contains(p)&&(Math.Abs(p.X-DividerX(r))<=9||Grip(r).Contains(p));
    }
    void MoveDivider(int x)
    {
        Rectangle r=VisibleImage();if(r.Width<1)return;
        float value=Math.Max(0f,Math.Min(1f,(x-r.Left)/(float)r.Width));
        if(value!=split){split=value;Invalidate();}
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        RefreshWarning();
        Rectangle image=ImageBounds();
        if(!CanCompare){
            if(Zoom!=null&&Zoom.Level>1&&Image!=null&&!image.IsEmpty)DrawHalf(e.Graphics,Image,image,ClientRectangle);
            else base.OnPaint(e);
            if(warning!=null&&!image.IsEmpty)e.Graphics.DrawImage(warning,image);
            return;
        }
        Rectangle r=VisibleImage();if(r.IsEmpty)return;
        Graphics g=e.Graphics;
        int x=DividerX(r);
        var state=g.Save();
        try {
            g.SetClip(r,System.Drawing.Drawing2D.CombineMode.Intersect);
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            DrawHalf(g,original,image,Rectangle.FromLTRB(r.Left,r.Top,x,r.Bottom));
            DrawHalf(g,Image,image,Rectangle.FromLTRB(x,r.Top,r.Right,r.Bottom));
            if(warning!=null)DrawHalf(g,warning,image,Rectangle.FromLTRB(x,r.Top,r.Right,r.Bottom));
            using(Pen edge=new Pen(Color.FromArgb(170,0,0,0),3f))g.DrawLine(edge,x,r.Top,x,r.Bottom);
            g.DrawLine(Pens.White,x,r.Top,x,r.Bottom);
            Rectangle grip=Grip(r);
            DrawDividerGrip(g,grip);
        } finally {g.Restore(state);}
    }
    internal static void DrawDividerGrip(Graphics g,Rectangle grip)
    {
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Rectangle ring=new Rectangle(grip.X,grip.Y,Math.Max(0,grip.Width-1),Math.Max(0,grip.Height-1));
        if(ring.Width>0){
            using(Brush fill=new SolidBrush(Color.FromArgb(212,32,32,36)))g.FillEllipse(fill,ring);
            using(Pen outline=new Pen(Color.White,1.5f))g.DrawEllipse(outline,ring);
        }
        if(grip.Width>=24&&grip.Height>=18){
            int cx=grip.Left+grip.Width/2,cy=grip.Top+grip.Height/2;
            g.DrawLines(Pens.White,new[]{new Point(cx-4,cy-5),new Point(cx-9,cy),new Point(cx-4,cy+5)});
            g.DrawLines(Pens.White,new[]{new Point(cx+4,cy-5),new Point(cx+9,cy),new Point(cx+4,cy+5)});
        }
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
        if(Zoom!=null&&!dragging&&Zoom.Start(e,ImageBounds())){
            suppressClick=true;if(Zoom.Panning){Capture=true;Cursor=Cursors.SizeAll;}return;
        }
        if(e.Button==MouseButtons.Left&&HitDivider(e.Location)){
            grabOffset=e.X-DividerX(VisibleImage());dragging=true;suppressClick=true;Capture=true;Cursor=Cursors.SizeWE;return;
        }
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(Zoom!=null){
            if(Zoom.Panning){Zoom.Pan(e.Location,ClientSize);return;}
            if(!Focused&&FindForm()==Form.ActiveForm)Focus();
            if(Zoom.PanTool){Cursor=Cursors.SizeAll;return;}
        }
        if(dragging&&Capture){MoveDivider(e.X-grabOffset);return;}
        Cursor=HitDivider(e.Location)?Cursors.SizeWE:Cursors.Hand;base.OnMouseMove(e);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(Zoom!=null&&Zoom.Panning){Zoom.End();Capture=false;Cursor=Cursors.Hand;return;}
        if(dragging&&e.Button==MouseButtons.Left){MoveDivider(e.X-grabOffset);dragging=false;Capture=false;return;}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {if(!Capture){dragging=false;if(Zoom!=null)Zoom.End();}base.OnMouseCaptureChanged(e);}
    protected override void OnMouseLeave(EventArgs e)
    {if(!dragging)Cursor=Cursors.Hand;base.OnMouseLeave(e);}
    protected override void OnMouseClick(MouseEventArgs e){if(!suppressClick)base.OnMouseClick(e);}
    protected override void OnMouseDoubleClick(MouseEventArgs e){if(!suppressClick)base.OnMouseDoubleClick(e);}
    protected override void OnClick(EventArgs e){if(!suppressClick)base.OnClick(e);}
    protected override void OnDoubleClick(EventArgs e){if(!suppressClick)base.OnDoubleClick(e);}
}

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
    readonly Label label=new Label {TextAlign=ContentAlignment.MiddleCenter,AutoEllipsis=true};
    readonly SakiToolIcon previous=new SakiToolIcon(SakiToolIcon.Symbol.Previous,"←",false);
    readonly SakiToolIcon next=new SakiToolIcon(SakiToolIcon.Symbol.Next,"→",false);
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
        Text=SakiText.AbsoluteCinemaPhotoPreview;
        TopLevel=false;FormBorderStyle=FormBorderStyle.None;
        Dock=DockStyle.Fill;ShowInTaskbar=false;
        MaximizeBox=false;MinimizeBox=false;KeyPreview=true;
        AutoScaleMode=AutoScaleMode.None;BackColor=Color.Black;
        photo.EnableZoom();
        var zoom=photo.Zoom.Bar(photo.ZoomCommand);
        var footer=new Panel {Dock=DockStyle.Bottom,Height=34,BackColor=Color.White};
        var info=new SakiToolIcon(SakiToolIcon.Symbol.Info,"Metadata (I)",false);
        var expand=new SakiToolIcon(SakiToolIcon.Symbol.Expand,"F11",false);
        var close=new SakiToolIcon(SakiToolIcon.Symbol.Close,SakiText.Close+" (Esc)",false);
        var tips=new ToolTip();footer.Disposed+=delegate{tips.Dispose();};
        foreach(Control c in new Control[]{previous,next,info,expand,close})tips.SetToolTip(c,c.AccessibleName);
        info.Click+=delegate{if(InfoCommand!=null)InfoCommand();};
        expand.Click+=delegate{if(ExpandCommand!=null)ExpandCommand();};
        close.Click+=delegate{Close();};
        label.BackColor=Color.White;label.ForeColor=Color.FromArgb(54,54,58);
        footer.Controls.AddRange(new Control[]{label,zoom,previous,next,info,expand,close});
        Action arrangeFooter=delegate{
            int w=footer.ClientSize.Width,unit=Math.Min(33,w/5),right=w-3*unit;
            bool stacked=w<415;
            int height=stacked?68:34;
            if(footer.Height!=height)footer.Height=height;
            previous.SetBounds(0,1,unit,32);next.SetBounds(unit,1,unit,32);
            info.SetBounds(right,1,unit,32);expand.SetBounds(right+unit,1,unit,32);close.SetBounds(right+2*unit,1,unit,32);
            int room=Math.Max(0,right-unit*2);
            int zoomWidth=Math.Min(252,stacked?w:room);
            zoom.Visible=zoomWidth>=72;
            zoom.SetBounds(stacked?(w-zoomWidth)/2:unit*2,stacked?35:1,zoomWidth,32);
            int start=stacked?unit*2:zoom.Right;
            label.Visible=right-start>=55;
            label.SetBounds(start,1,Math.Max(0,right-start),32);
        };
        footer.ClientSizeChanged+=delegate{arrangeFooter();};
        Controls.Add(photo);Controls.Add(footer);arrangeFooter();
        previous.Click += delegate { Navigate(-1); };
        next.Click += delegate { Navigate(1); };
        photo.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Right&&ShowEffects!=null&&!suspendedForPage)ShowEffects(photo,e.Location,index);
            else if(e.Button==MouseButtons.Left)Close();
        };
        worker.DoWork += RenderImage;
        worker.RunWorkerCompleted += ImageReady;
    }
    bool suspendedForPage;
    bool showingDraft;
    internal void ShowDraft(int selected,Bitmap edit,Bitmap basis)
    {
        if(finished||suspendedForPage||index!=selected)return;
        showingDraft=true;
        ShowImages(new Bitmap(edit),new Bitmap(basis));
    }
    internal void SuspendForPage(int selected)
    {
        photo.Zoom.Fit();suspendedForPage=true;index=selected;revision=-1;ShowImages(null,null);Caption(SakiText.LoadingPreviews);previous.Enabled=false;next.Enabled=false;
    }
    internal bool NeedsPreview(int selected,int version)
    { return !finished&&(showingDraft||suspendedForPage||selected!=index||version!=revision); }
    internal void SetComparison(bool enabled){comparing=enabled;photo.SetComparison(original,enabled);}
    internal Action<Control,Point,int> ShowEffects;
    internal Action ToggleClipping,InfoCommand,ExpandCommand;
    internal void FocusPhoto(){if(!IsDisposed&&photo.CanFocus)photo.Focus();}
    internal Func<int,SakiPhotoSettings> NextSettings;
    internal void ShowClipping(bool enabled){photo.ShowClipping(enabled);}
    internal void SetRawMode(bool standard){standardRaw=standard;}
    internal void SetPreview(int selected,int version,SakiPhotoEngine snapshot,Bitmap quick,Bitmap quickOriginal)
    {
        if(finished){if(quick!=null)quick.Dispose();if(quickOriginal!=null)quickOriginal.Dispose();return;}
        showingDraft=false;suspendedForPage=false;
        if(index>=0&&selected!=index){photo.Zoom.Fit();direction=selected>index?1:-1;}
        index=selected;revision=version;engine=snapshot;
        previous.Enabled=index>0;next.Enabled=index+1<paths.Count;
        if(TryShowCached()){
            if(quick!=null)quick.Dispose();if(quickOriginal!=null)quickOriginal.Dispose();Prefetch();return;
        }
        ShowImages(quick,quickOriginal);Caption(SakiText.LoadingPreview);Request(index);
    }
    string Key(int k)
    { return paths[k]+"|"+File.GetLastWriteTimeUtc(paths[k]).Ticks+"|"+maxSide+"|"+revision; }
    void Caption(string extra)
    {
        Text="Absolute CINEMA! | "+Path.GetFileName(paths[index]);
        label.Text=(index+1)+" / "+paths.Count+"  ·  "+Path.GetFileName(paths[index])+
            (extra.Length==0?SakiText.EscClickClose:"  |  "+extra);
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
    internal void ZoomCommand(int key){photo.ZoomCommand(key);}
    void Navigate(int delta)
    { if(suspendedForPage)return;int target=index+delta;if(target>=0&&target<paths.Count)selectIndex(target); }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        int zoom=SakiZoomView.Shortcut(keyData);
        if(zoom>=0){photo.ZoomCommand(zoom);return true;}
        if(keyData==Keys.Escape){Close();return true;}
        if(keyData==Keys.I&&InfoCommand!=null){InfoCommand();return true;}
        if(keyData==Keys.F11&&ExpandCommand!=null){ExpandCommand();return true;}
        if(keyData==Keys.B){toggleComparison();return true;}
        if(keyData==Keys.J){if(ToggleClipping!=null)ToggleClipping();return true;}
        if(keyData==Keys.Left){Navigate(-1);return true;}
        if(keyData==Keys.Right){Navigate(1);return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    void Request(int k)
    {
        if(finished||worker.IsBusy||k<0||k>=paths.Count)return;
        SakiPhotoEngine render=engine;bool standard=standardRaw;
        if(k!=index&&NextSettings!=null){
            var nextPhoto=NextSettings(k);standard=nextPhoto.StandardRaw;
            if(engine!=null)render=new SakiPhotoEngine(nextPhoto);
        }
        loading=new PreviewRequest {Index=k,Revision=revision,Key=Key(k),Path=paths[k],Engine=render,StandardRaw=standard};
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
        request.Original=SakiImageIO.SakiPhotoThumbnail(request.Path,maxSide);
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
        if(finished||suspendedForPage||showingDraft){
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
    internal static Bitmap Create()
    {
        using(Stream ms=Assembly.GetExecutingAssembly().GetManifestResourceStream("SAKI.CinemaLogo"))
        using(Image source=Image.FromStream(ms))return new Bitmap(source);
    }
}

#endregion

#region Presets and LUTs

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
    readonly Button import=new Button {Text=SakiText.ImportCube,Dock=DockStyle.Fill};
    readonly Button refreshLuts=new Button {Text=SakiText.RefreshLuts,Dock=DockStyle.Fill};
    readonly LinkLabel moreLuts=new LinkLabel {Text=SakiText.GetMoreLuts,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter};
    readonly LinkLabel lutCredits=new LinkLabel {Text=SakiText.Credits,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Margin=Padding.Empty};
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
        galleryTips.SetToolTip(iso,SakiText.FilmGrainTip);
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
        Button none=new Button {Text=SakiText.NoneOriginal,Dock=DockStyle.Fill};none.Click += delegate {Choose(null,null);};
        Button cancel=new Button {Text=SakiText.Cancel,Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel};CancelButton=cancel;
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
        string count=tabs.SelectedIndex==3?" LUTs":SakiText.Filters;
        galleryInfo.Text=tiles.Count==0?SakiText.NoLutsFound:tiles.Count+count+(pending.Count>0?SakiText.LoadingPreviews2+(tiles.Count-pending.Count)+" / "+tiles.Count:"");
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
        string name=settings.Preset!=null?settings.Preset.Name:settings.Lut!=null?settings.Lut.Name:SakiText.NoneOriginal;
        selectedLook.Text=SakiText.Selected+name+SakiText.OkToConfirm;
        if(tabs.SelectedIndex!=0)return;
        try {Bitmap image=new SakiPhotoEngine(settings).Render(sample);Image old=selectedPreview.Image;selectedPreview.Image=image;if(old!=null)old.Dispose();}
        catch(Exception ex){selectedLook.Text=SakiText.PreviewError+ex.Message;}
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
            lutCategory.Items.Clear();lutCategory.Items.Add(SakiText.AllCategories);
            foreach(string category in categories)lutCategory.Items.Add(category);
            int selected=previous==null?-1:lutCategory.Items.IndexOf(previous);
            lutCategory.SelectedIndex=Math.Max(0,selected);
        }finally{updatingCategories=false;}
    }
    void OpenLutCredits()
    {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SAKI_LUTS","luts_credits.txt");
        try {
            if(!File.Exists(path))throw new FileNotFoundException(SakiText.PlaceLutsCreditsTxtInThe,path);
            using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true})){}
        }catch(Exception ex){MessageBox.Show(this,SakiText.CouldNotOpenLutCredits+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    void OpenLutWebsite()
    {
        try{using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://cubelut.com/"){UseShellExecute=true})){} }
        catch(Exception ex){MessageBox.Show(this,SakiText.CouldNotOpenCubelut+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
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
        using(OpenFileDialog dlg=new OpenFileDialog {Filter="Cube LUT (*.cube)|*.cube",Multiselect=true,CheckFileExists=true,Title=SakiText.ImportColorLookupTables}) {
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            refresh.Stop();thumbnailTimer.Stop();
            var errors=new List<string>();string[] files=dlg.FileNames;
            try{
                SakiBatchUI.ExecutarComProgresso(SakiText.SakiImportLuts,files.Length,delegate(Action<int,string> report){
                    int done=0;
                    foreach(string path in files){
                        report(done,SakiText.Importing+Path.GetFileName(path));
                        try{SakiLutLibrary.Import(path,luts);}catch(Exception ex){errors.Add(Path.GetFileName(path)+": "+ex.Message);}
                        report(++done,SakiText.Processed+Path.GetFileName(path));
                    }
                });
            }catch(Exception ex){errors.Add(ex.Message);}
            finally{UpdateLutCategories();RebuildGallery();}
            if(errors.Count>0)SakiBatchUI.MostrarRelatorioLote(SakiText.SakiLutImport,SakiText.SomeLutsCouldNotBeLoaded,errors);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&!disposed){disposed=true;ready=false;refresh.Stop();refresh.Dispose();ClearTiles();thumbnailTimer.Dispose();Image old=selectedPreview.Image;selectedPreview.Image=null;if(old!=null)old.Dispose();sample.Dispose();galleryTips.Dispose();}
        base.Dispose(disposing);
    }
}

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
    internal int SmartPhotometry,Tint;
    internal SakiGrade Grading;
    internal SakiLensEdit Lens;
    internal int Temperature, Highlights, Shadows, Vibrance, Hdr, Sharpness, Clarity, Dehaze, NatureDetails, NoiseReduction, Grain, Vignette, Bloom;
    internal int GrainSize=35, GrainRoughness=50, FilmIso=400;
    internal Dictionary<string,SakiColorRecipe> Colorizations;
    internal SakiPhotoSettings Copy() { return (SakiPhotoSettings)MemberwiseClone(); }
    internal byte[][] Curves;
    internal float[][] FloatCurves;
    internal string RawExtension=".tif";
    internal bool StandardRaw=true;
    internal bool PreserveMetadata=true;
    internal Dictionary<string,SakiRetouchRecipe> Retouch;
    internal SakiRetouchRecipe RetouchFor(string path)
    {SakiRetouchRecipe value;return path!=null&&Retouch!=null&&Retouch.TryGetValue(Path.GetFullPath(path),out value)?value:null;}
    internal Dictionary<string,SakiGeometry> Geometry;
    internal SakiGeometry GeometryFor(string path)
    { SakiGeometry value; return path!=null&&Geometry!=null&&Geometry.TryGetValue(path,out value)?value:null; }
}

sealed class SakiCube
{
    internal readonly string Name;
    internal string LibraryId;
    internal string Category=SakiText.Uncategorized;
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
            throw new InvalidDataException(SakiText.InvalidLutNumber+value);
        return v;
    }
    internal static SakiCube Load(string path,string displayName=null)
    {
        if(new FileInfo(path).Length>128L*1024*1024)throw new InvalidDataException(SakiText.LutExceeds128Mb);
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
                if(n!=0||parts.Length!=2)throw new InvalidDataException(SakiText.CombinedOrDuplicateLutSizesAre);
                three=key=="LUT_3D_SIZE";
                if(!int.TryParse(parts[1],out n)||n<2||n>(three?128:65536))throw new InvalidDataException(SakiText.UnsupportedLutSize);
                values=new float[checked(3*(three?n*n*n:n))];continue;
            }
            if(key=="DOMAIN_MIN"||key=="DOMAIN_MAX") {
                if(count!=0||parts.Length!=4)throw new InvalidDataException(SakiText.InvalidLutDomain);
                double[] dst=key=="DOMAIN_MIN"?min:max;for(int c=0;c<3;c++)dst[c]=Parse(parts[c+1]);continue;
            }
            if(key=="LUT_3D_INPUT_RANGE"||key=="LUT_1D_INPUT_RANGE") {
                if(count!=0||parts.Length!=3)throw new InvalidDataException(SakiText.InvalidLutInputRange);
                for(int c=0;c<3;c++){min[c]=Parse(parts[1]);max[c]=Parse(parts[2]);}continue;
            }
            if(values==null||parts.Length!=3||count>values.Length-3)throw new InvalidDataException(SakiText.UnexpectedLutData+line);
            for(int c=0;c<3;c++)values[count++]=(float)Parse(parts[c]);
        }
        if(values==null||count!=values.Length)throw new InvalidDataException(SakiText.IncompleteLutTable);
        for(int c=0;c<3;c++)if(max[c]<=min[c])throw new InvalidDataException(SakiText.LutDomainMaximumMustExceedMinimum);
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

static class SakiLutLibrary
{
    const int MaxCount=128;
    const long MaxMemory=128L*1024*1024;
    const string ImportedCategory="User Imported";
    static string Folder {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SAKI_LUTS");}}
    static string Hash(string path)
    {
        if(new FileInfo(path).Length>MaxMemory)throw new InvalidDataException(SakiText.LutExceeds128Mb);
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
        if(String.Equals(parent,root,StringComparison.OrdinalIgnoreCase))return ValidId(Path.GetFileName(path))?SakiText.ImportedCategory:SakiText.Uncategorized;
        string relative=parent.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        int separator=relative.IndexOfAny(new[]{Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar});
        string category=separator<0?relative:relative.Substring(0,separator);
        return string.Equals(category,ImportedCategory,StringComparison.OrdinalIgnoreCase)?SakiText.ImportedCategory:category;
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
        if(ValidId(name)&&hash!=name.Substring(0,64))throw new InvalidDataException(SakiText.StoredLutHasChanged+DisplayName(file));
        return hash;
    }
    static SakiCube Find(List<SakiCube> list,string hash)
    {return list.Find(x=>ValidId(x.LibraryId)&&x.LibraryId.StartsWith(hash+"_",StringComparison.Ordinal));}
    static SakiCube Read(string path,string hash)
    {
        SakiCube lut=SakiCube.Load(path);
        if(CheckedHash(path)!=hash)throw new IOException(SakiText.LutChangedWhileLoading);
        lut.LibraryId=ContentId(path,hash);lut.Category=CategoryOf(path);return lut;
    }
    static void Add(List<SakiCube> list,SakiCube lut)
    {
        if(list.Count>=MaxCount)throw new InvalidDataException(SakiText.Maximum128LoadedLutsPerEditor);
        long memory=lut.MemoryBytes;foreach(SakiCube old in list)memory+=old.MemoryBytes;
        if(memory>MaxMemory)throw new InvalidDataException(SakiText.LoadedLutMemoryLimitReached128);
        list.Add(lut);
    }
    static string FindFile(string hash)
    {
        foreach(string file in LibraryFiles(new List<string>())){
            string name=Path.GetFileName(file);
            if(ValidId(name)&&!name.StartsWith(hash+"_",StringComparison.Ordinal))continue;
            try{if(CheckedHash(file)==hash)return file;}
            catch(Exception ex){System.Diagnostics.Trace.TraceWarning(SakiText.LutLookup+file+": "+ex.Message);}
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
            if(Hash(tmp)!=hash)throw new IOException(SakiText.LutChangedWhileImporting);
            SakiCube lut=SakiCube.Load(tmp,DisplayName(id));
            lut.LibraryId=id;lut.Category=SakiText.ImportedCategory;
            if(known==null)Add(list,lut);
            try{File.Move(tmp,dest);}catch{if(known==null)list.Remove(lut);throw;}
            if(known!=null)known.Category=SakiText.ImportedCategory;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static SakiCube Resolve(string id,List<SakiCube> list)
    {
        if(!ValidId(id))throw new InvalidDataException(SakiText.InvalidStoredLutIdentifier);
        string hash=id.Substring(0,64);SakiCube known=Find(list,hash);if(known!=null)return known;
        string file=FindFile(hash);
        if(file==null)throw new FileNotFoundException(SakiText.MissingLutInSakiLuts+DisplayName(id));
        SakiCube lut=Read(file,hash);Add(list,lut);return lut;
    }
    internal static void RefreshWithProgress(List<SakiCube> list)
    {
        var errors=new List<string>();
        if(!Directory.Exists(Folder)){list.Clear();return;}
        SakiBatchUI.ExecutarComProgresso(SakiText.SakiLutLibrary,100,delegate(Action<int,string> report){
            report(0,SakiText.ScanningSakiLuts);
            List<string> files=LibraryFiles(errors);var updated=new List<SakiCube>();int done=0;
            foreach(string file in files){
                report(files.Count==0?0:100*done/files.Count,SakiText.Loading2+DisplayName(file));done++;
                if(updated.Count>=MaxCount){errors.Add(SakiText.Maximum128LutsLoadedRemainingFiles);break;}
                try{
                    string hash=CheckedHash(file);if(Find(updated,hash)!=null)continue;
                    SakiCube lut=Find(list,hash);
                    if(lut==null)lut=Read(file,hash);
                    Add(updated,lut);lut.Category=CategoryOf(file);
                }catch(Exception ex){errors.Add(DisplayName(file)+": "+ex.Message);}
            }
            list.Clear();list.AddRange(updated);report(100,SakiText.LutLibraryUpdated);
        });
        if(errors.Count>0)SakiBatchUI.MostrarRelatorioLote(SakiText.SakiLutLibrary,SakiText.SomeStoredLutsWereNotLoaded,errors);
    }
}

#endregion

#region Image processing

static class SakiDraft
{
    internal static Bitmap Reduce(Bitmap source,int side)
    {
        double scale=Math.Min(1,side/(double)Math.Max(source.Width,source.Height));
        int w=Math.Max(1,(int)Math.Round(source.Width*scale)),h=Math.Max(1,(int)Math.Round(source.Height*scale));
        var result=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        try{
            using(var graphics=Graphics.FromImage(result)){
                graphics.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                graphics.DrawImage(source,new Rectangle(0,0,w,h),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
            }
            return result;
        }catch{result.Dispose();throw;}
    }
}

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
                y=SakiGrade.WhiteBalance(x,c,s.Temperature,s.Tint);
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
            SakiLensEngine.ApplyBitmap(output,detailSettings.Lens);
            SakiGradeEngine.ApplyBitmap(output,detailSettings.Grading);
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
            row[x]=(byte)b; row[x+1]=(byte)g; row[x+2]=(byte)r;
        }
        Marshal.Copy(row,0,ptr,row.Length);
    }
    bool TryGpu(BitmapData data,Size frame)
    {
        long count=(long)frame.Width*frame.Height;
        if(!useGpu){BackendDetail=SakiText.GpuDisabledByUser;return false;}
        if(count<65536||count>33554432){BackendDetail=SakiText.CpuImageOutsideGpuSizePolicy;return false;}
        if(hue.RequiresExactRange){BackendDetail=SakiText.CpuHardHueRangeBoundaries;return false;}
        if(SakiOpenCl.Disabled){BackendDetail=SakiText.CpuFallback+SakiOpenCl.UnavailableReason;return false;}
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
        } catch(Exception ex){BackendDetail=SakiText.CpuFallback+ex.Message;return false;}
    }
    bool GpuPixels(BitmapData data,Size frame,int[] p,float[] f,float[] cubeData)
    {
        int rowBytes=checked(frame.Width*4);
        byte[] pixels=new byte[checked(rowBytes*frame.Height)];
        for(int y=0;y<frame.Height;y++)Marshal.Copy(IntPtr.Add(data.Scan0,checked(y*data.Stride)),pixels,y*rowBytes,rowBytes);
        string detail;
        if(!SakiOpenCl.TryRender(pixels,p,f,cubeData,out detail)){BackendDetail=SakiText.CpuFallback+detail;return false;}
        if(!CheckGpuSample(data,frame,pixels)){BackendDetail=SakiText.CpuFallbackGpuColorCheckExceeded;return false;}
        for(int y=0;y<frame.Height;y++)Marshal.Copy(pixels,y*rowBytes,IntPtr.Add(data.Scan0,checked(y*data.Stride)),rowBytes);
        Backend="GPU";BackendDetail="OpenCL: "+detail;return true;
    }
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

#endregion

#region Smart Photometry and Nature Details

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
            float noise=.003f+.005f*(1-v)*(1-v);
            float a=Soft(Detail(x,row,fine,v,.055f),noise);
            float b=Soft(Detail(x,row,medium,v,.085f),noise*.65f);
            float c=Soft(Detail(x,row,coarse,v,.12f),noise*.4f);
            float protection=Math.Min(1f,Math.Min(v*12f,(1-v)*12f));
            float shift=strength*protection*(.95f*a+.8f*b+.55f*c);
            return Math.Max(-.11f,Math.Min(.11f,shift));
        }
    }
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

#endregion

#region GPU and OpenCL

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
    { Check(code,operation);if(handle==IntPtr.Zero)throw new InvalidOperationException(operation+SakiText.NullHandle); }
    static string Decode(byte[] bytes)
    { return Encoding.UTF8.GetString(bytes).TrimEnd('\0').Trim(); }
    static string Name(IntPtr device)
    {
        UIntPtr length;
        Check(clGetDeviceInfo(device,DeviceName,UIntPtr.Zero,null,out length),SakiText.GpuNameSize);
        byte[] name=new byte[checked((int)length.ToUInt64())];
        Check(clGetDeviceInfo(device,DeviceName,length,name,out length),SakiText.GpuName);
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
        context=clCreateContext(IntPtr.Zero,1,devices,IntPtr.Zero,IntPtr.Zero,out error);CheckHandle(context,error,SakiText.CreateContext);
        queue=clCreateCommandQueue(context,device,0,out error);CheckHandle(queue,error,SakiText.CreateQueue);
        byte[] source=Encoding.ASCII.GetBytes(KernelSource);
        GCHandle pin=GCHandle.Alloc(source,GCHandleType.Pinned);
        try {program=clCreateProgramWithSource(context,1,new[]{pin.AddrOfPinnedObject()},new[]{(UIntPtr)source.Length},out error);CheckHandle(program,error,SakiText.CreateProgram);}
        finally {pin.Free();}
        error=clBuildProgram(program,1,devices,"-cl-std=CL1.2",IntPtr.Zero,IntPtr.Zero);
        if(error!=0)throw new InvalidOperationException(SakiText.OpenclBuild+error+": "+CompilerLog(device));
        kernel=clCreateKernel(program,"photo",out error);CheckHandle(kernel,error,SakiText.CreateKernel);
        deviceName=Name(device);
    }
    static bool Initialize()
    {
        if(attempted)return kernel!=IntPtr.Zero;
        attempted=true;
        try {
            uint count;
            Check(clGetPlatformIDs(0,null,out count),SakiText.FindOpenclPlatforms);
            IntPtr[] platforms=new IntPtr[checked((int)count)];
            Check(clGetPlatformIDs(count,platforms,out count),SakiText.ReadOpenclPlatforms);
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
            if(unavailable==null)unavailable=SakiText.NoCompatibleOpenclGpu;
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
        if(error!=0||buffer==IntPtr.Zero){if(buffer!=IntPtr.Zero)clReleaseMemObject(buffer);CheckHandle(buffer,error,SakiText.CreateGpuBuffer);}
        return buffer;
    }
    static void Bind(uint index,IntPtr buffer)
    { Check(SetMemArg(kernel,index,(UIntPtr)IntPtr.Size,ref buffer),SakiText.BindGpuBuffer); }
    static void Free(IntPtr buffer) {if(buffer!=IntPtr.Zero)clReleaseMemObject(buffer);}
    static void RunChunk(IntPtr host,int offset,int count)
    {
        IntPtr pixels=IntPtr.Zero;
        try {
            int length=checked(count*4);IntPtr destination=IntPtr.Add(host,checked(offset*4));
            pixels=Buffer(destination,length,MemReadWrite);Bind(0,pixels);
            Check(SetIntArg(kernel,4,(UIntPtr)4,ref offset),SakiText.SetGpuOffset);
            Check(clEnqueueNDRangeKernel(queue,kernel,1,IntPtr.Zero,new[]{(UIntPtr)count},IntPtr.Zero,0,IntPtr.Zero,IntPtr.Zero),SakiText.RunGpuKernel);
            Check(clEnqueueReadBuffer(queue,pixels,1,UIntPtr.Zero,(UIntPtr)length,destination,0,IntPtr.Zero,IntPtr.Zero),SakiText.ReadGpuResult);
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
    const string KernelSource =
        "\r\n" +
        "#pragma OPENCL FP_CONTRACT OFF\r\n" +
        "#define PL 0\r\n" +
        "#define ML 768\r\n" +
        "#define LOW 1536\r\n" +
        "#define HUE 2304\r\n" +
        "#define SAT 2311\r\n" +
        "#define LIGHT 2318\r\n" +
        "#define WIDTH 2325\r\n" +
        "#define HEIGHT 2326\r\n" +
        "#define STRENGTH 2327\r\n" +
        "#define PSAT 2328\r\n" +
        "#define MSAT 2329\r\n" +
        "#define CUBE_MODE 2330\r\n" +
        "#define CUBE_SIZE 2331\r\n" +
        "#define HUE_ACTIVE 2332\r\n" +
        "#define OVERLAP 2333\r\n" +
        @"inline int clip8(int v) { return clamp(v,0,255); }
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

#endregion

#region RAW decoding and export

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
            if(IntPtr.Size!=8)throw new NotSupportedException(SakiText.RawRequiresTheX64BuildOf);
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Dll);
            if(!File.Exists(path))throw new FileNotFoundException(SakiText.RawLibraryMissing,path);
            library=LoadLibraryExW(path,IntPtr.Zero,0x00001100);
            if(library==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),SakiText.RawLibraryLoadError);
        }
    }
    static void Check(int error,string stage)
    {if(error!=0)throw new InvalidDataException("LibRaw "+stage+": "+Marshal.PtrToStringAnsi(libraw_strerror(error))+" ("+error+")");}
    static void Configure(IntPtr raw)
    {
        libraw_set_output_bps(raw,16);libraw_set_output_color(raw,1);
        libraw_set_gamma(raw,0,1f);libraw_set_gamma(raw,1,1f);
        libraw_set_no_auto_bright(raw,1);libraw_set_highlight(raw,2);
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
                raw=libraw_init(0);if(raw==IntPtr.Zero)throw new OutOfMemoryException(SakiText.LibrawInitializationFailed);
                Check(libraw_open_wfile(raw,Path.GetFullPath(path)),SakiText.Open);
                Check(libraw_unpack_thumb(raw),"embedded preview");int error;
                image=libraw_dcraw_make_mem_thumb(raw,out error);Check(error,"memory preview");
                if(image==IntPtr.Zero||Marshal.ReadInt32(image)!=1)throw new NotSupportedException(SakiText.NoSupportedEmbeddedJpegPreviewIs);
                int size=Marshal.ReadInt32(image,12);
                if(size<2||size>64*1024*1024)throw new InvalidDataException(SakiText.InvalidEmbeddedJpegSize);
                byte[] data=new byte[size];Marshal.Copy(IntPtr.Add(image,16),data,0,size);
                if(data[0]!=255||data[1]!=216)throw new InvalidDataException(SakiText.EmbeddedPreviewIsNotJpeg);
                using(var stream=new MemoryStream(data,false))using(var source=Image.FromStream(stream,true,true))return new Bitmap(source);
            }catch(EntryPointNotFoundException ex){throw new NotSupportedException(SakiText.ThisLibrawBuildDoesNotExpose,ex);}
            finally{try{if(image!=IntPtr.Zero)libraw_dcraw_clear_mem(image);}finally{if(raw!=IntPtr.Zero)libraw_close(raw);}}
        }
    }
    static SakiRawFrame DecodeCore(string path,int maxSide)
    {
        EnsureLibrary();IntPtr raw=IntPtr.Zero,image=IntPtr.Zero;
        try {
            raw=libraw_init(0);if(raw==IntPtr.Zero)throw new OutOfMemoryException(SakiText.LibrawInitializationFailed);
            Check(libraw_open_wfile(raw,Path.GetFullPath(path)),SakiText.Open);
            Check(libraw_unpack(raw),"unpack");Configure(raw);
            Check(libraw_dcraw_process(raw),"develop");int error;
            image=libraw_dcraw_make_mem_image(raw,out error);Check(error,"memory image");
            if(image==IntPtr.Zero)throw new InvalidDataException(SakiText.LibrawReturnedNoImage);
            libraw_close(raw);raw=IntPtr.Zero;
            return ReadFrame(image,maxSide);
        } catch(EntryPointNotFoundException ex){throw new NotSupportedException(SakiText.IncompatibleLibrawCApiUseA,ex);}
        finally {try{if(image!=IntPtr.Zero)libraw_dcraw_clear_mem(image);}finally{if(raw!=IntPtr.Zero)libraw_close(raw);}}
    }
    static SakiRawFrame ReadFrame(IntPtr image,int maxSide)
    {
        int h=(ushort)Marshal.ReadInt16(image,4),w=(ushort)Marshal.ReadInt16(image,6);
        int colors=(ushort)Marshal.ReadInt16(image,8),bits=(ushort)Marshal.ReadInt16(image,10);
        long bytes=(uint)Marshal.ReadInt32(image,12),expected=(long)w*h*colors*2;
        if(Marshal.ReadInt32(image)!=2||w<1||h<1||colors!=3||bits!=16||bytes<expected||expected>int.MaxValue-16)
            throw new InvalidDataException(SakiText.LibrawDidNotReturnASupported);
        double scale=maxSide<=0?1:Math.Min(1.0,maxSide/(double)Math.Max(w,h));
        int dw=Math.Max(1,(int)Math.Round(w*scale)),dh=Math.Max(1,(int)Math.Round(h*scale));
        if((long)dw*dh>100000000)throw new NotSupportedException(SakiText.RawExceedsThe100MpMemory);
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
        double y=Clip(SakiGrade.WhiteBalance(x,c,s.Temperature,s.Tint));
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
        SakiLensEngine.ApplyRaw(frame,s.Lens);
        SakiGradeEngine.ApplyRaw(frame,s.Grading);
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

static class SakiRawOutput
{
    internal static void Save(SakiRawFrame frame,string folder,string extension,ref string temp)
    {
        string file=Path.Combine(folder,".saki-raw-"+Guid.NewGuid().ToString("N")+".tmp");
        using(FileStream stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            temp=file;
            if(extension==".tif")WriteTiff(frame,stream);
            else if(extension==".png")WritePng(frame,stream);
            else throw new NotSupportedException(SakiText.RawOutputFormatUnavailable);
            stream.Flush(true);
        }
        using(FileStream stream=File.OpenRead(file))using(BinaryReader reader=new BinaryReader(stream)){
            if(extension==".tif"){
                ValidateTiff(reader,frame);
            }else{
                byte[] h=reader.ReadBytes(29);
                if(h.Length!=29||h[0]!=137||h[12]!=73||h[13]!=72||h[14]!=68||h[15]!=82||ReadBE(h,16)!=(uint)frame.Width||ReadBE(h,20)!=(uint)frame.Height||h[24]!=16||h[25]!=2)throw new InvalidDataException(SakiText.Png16ValidationFailed);
                stream.Seek(-12,SeekOrigin.End);byte[] end=reader.ReadBytes(12);if(end[4]!=73||end[5]!=69||end[6]!=78||end[7]!=68)throw new InvalidDataException(SakiText.Png16MissingIend);
            }
        }
    }
    internal static void VerifyMetadataCopy(string before,string after,string ext)
    {
        string original=PixelSignature(before,ext),updated=PixelSignature(after,ext);
        if(!String.Equals(original,updated,StringComparison.Ordinal))throw new InvalidDataException(SakiText.MetadataWriteChangedTheRawExport);
    }
    static string PixelSignature(string path,string ext)
    {
        using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream))
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            byte[] buffer=new byte[65536];string layout;
            if(ext==".png"){
                byte[] signature=reader.ReadBytes(8);
                if(signature.Length!=8||signature[0]!=137||signature[1]!=80||signature[2]!=78||signature[3]!=71)throw new InvalidDataException(SakiText.PngSignatureInvalid);
                layout=null;bool end=false,hasData=false;
                while(stream.Position<stream.Length){
                    byte[] header=reader.ReadBytes(8);if(header.Length!=8)throw new EndOfStreamException();
                    long length=ReadBE(header,0);string type=Encoding.ASCII.GetString(header,4,4);
                    if(length>stream.Length-stream.Position-4)throw new InvalidDataException(SakiText.PngChunkOutsideFile);
                    if(type=="IHDR"){
                        if(length!=13)throw new InvalidDataException(SakiText.InvalidPngIhdrLength);byte[] h=reader.ReadBytes(13);if(h.Length!=13||h[8]!=16||h[9]!=2)throw new InvalidDataException(SakiText.PngIsNotRgb16);
                        layout=Convert.ToBase64String(h);
                    }else if(type=="IDAT"){HashBytes(stream,hash,buffer,length);hasData=true;}
                    else {stream.Seek(length,SeekOrigin.Current);if(type=="IEND")end=true;}
                    stream.Seek(4,SeekOrigin.Current);if(end)break;
                }
                if(layout==null||!end||!hasData)throw new InvalidDataException(SakiText.IncompleteRgb16Png);
            }else{
                if(reader.ReadUInt32()!=0x002a4949)throw new InvalidDataException(SakiText.Rgb16TiffByteOrderChanged);
                uint ifd=reader.ReadUInt32();if(ifd>stream.Length-2)throw new InvalidDataException(SakiText.TiffIfdOutsideFile);
                stream.Position=ifd;int count=reader.ReadUInt16();uint w=0,h=0,bits=0,strip=0,bytes=0,samples=0,compression=0,photo=0,planar=0;
                for(int i=0;i<count;i++){
                    ushort tag=reader.ReadUInt16(),type=reader.ReadUInt16();uint n=reader.ReadUInt32(),v=reader.ReadUInt32();
                    if(tag==258&&type==3&&n==3)bits=v;
                    if(n!=1)continue;if(type==3)v&=65535;else if(type!=4)continue;
                    switch(tag){case 256:w=v;break;case 257:h=v;break;case 259:compression=v;break;case 262:photo=v;break;case 273:strip=v;break;case 277:samples=v;break;case 279:bytes=v;break;case 284:planar=v;break;}
                }
                if(w==0||h==0||samples!=3||compression!=1||photo!=2||planar!=1||bits==0||bits>stream.Length-6||strip==0||bytes!=6L*w*h||(long)strip+bytes>stream.Length)throw new InvalidDataException(SakiText.TiffRgb16PixelLayoutChanged);
                stream.Position=bits;if(reader.ReadUInt16()!=16||reader.ReadUInt16()!=16||reader.ReadUInt16()!=16)throw new InvalidDataException(SakiText.TiffIsNotRgb16);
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
        if(reader.ReadUInt32()!=0x002a4949||reader.ReadUInt32()!=8||reader.ReadUInt16()!=13||stream.Length!=TiffOffset+6L*frame.Width*frame.Height)throw new InvalidDataException(SakiText.Tiff16HeaderValidationFailed);
        uint w=0,h=0,bits=0,offset=0,samples=0,bytes=0;
        for(int i=0;i<13;i++){
            ushort tag=reader.ReadUInt16();reader.ReadUInt16();reader.ReadUInt32();uint value=reader.ReadUInt32();
            switch(tag){case 256:w=value;break;case 257:h=value;break;case 258:bits=value;break;case 273:offset=value;break;case 277:samples=value;break;case 279:bytes=value;break;}
        }
        if(w!=frame.Width||h!=frame.Height||bits!=170||offset!=TiffOffset||samples!=3||bytes!=6L*frame.Width*frame.Height)throw new InvalidDataException(SakiText.Tiff16TagsValidationFailed);
        stream.Position=bits;
        if(reader.ReadUInt16()!=16||reader.ReadUInt16()!=16||reader.ReadUInt16()!=16)throw new InvalidDataException(SakiText.Tiff16BitDepthValidationFailed);
    }
    const uint TiffOffset=8+2+13*12+4+6+8+8;
    static void Tag(BinaryWriter w,ushort tag,ushort type,uint count,uint value){w.Write(tag);w.Write(type);w.Write(count);w.Write(value);}
    static void WriteTiff(SakiRawFrame f,Stream stream)
    {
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

#endregion

#region Crop and Straighten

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
        ratio.Items.AddRange(new object[]{SakiText.Free,"Original","1:1","4:3","3:2","4:5","16:9","9:16"});ratio.SelectedIndex=0;
        var reset=new Button {Text=SakiText.Reset,AutoSize=true};
        var ok=new Button {Text=SakiText.Apply,DialogResult=DialogResult.OK,Width=90,BackColor=Color.FromArgb(192,30,83),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        var cancel=new Button {Text=SakiText.Cancel,DialogResult=DialogResult.Cancel,Width=90};
        var footer=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=40,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(5)};
        footer.Controls.Add(ok);footer.Controls.Add(cancel);
        bar.Controls.Add(new Label {Text="Angle",AutoSize=true,Margin=new Padding(4,9,4,0)});bar.Controls.Add(angle);bar.Controls.Add(degrees);
        bar.Controls.Add(new Label {Text="Ratio",AutoSize=true,Margin=new Padding(10,9,4,0)});bar.Controls.Add(ratio);bar.Controls.Add(reset);
        bar.Controls.Add(new Label {Text=SakiText.DragHandlesToResizeDragInside,AutoSize=true,MaximumSize=new Size(585,0),Margin=new Padding(4,6,4,0)});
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

#endregion

#region Lens Correction

sealed class SakiPerspective
{
    readonly PointF[] corners;
    readonly double a,b,c,d,e,f,g,h;
    internal static readonly SakiPerspective Full=new SakiPerspective(new[]{
        new PointF(0,0),new PointF(1,0),new PointF(1,1),new PointF(0,1)});
    internal PointF this[int index]{get{return corners[index];}}
    internal static SakiPerspective Create(PointF[] points)
    {
        if(points==null||points.Length!=4)return null;
        for(int i=0;i<4;i++){
            PointF p=points[i],q=points[(i+1)%4],r=points[(i+2)%4];
            if(!(p.X>=0&&p.X<=1&&p.Y>=0&&p.Y<=1))return null;
            if((q.X-p.X)*(r.Y-q.Y)-(q.Y-p.Y)*(r.X-q.X)<.0005f)return null;
        }
        return new SakiPerspective((PointF[])points.Clone());
    }
    SakiPerspective(PointF[] points)
    {
        corners=points;
        PointF tl=points[0],tr=points[1],br=points[2],bl=points[3];
        double dx1=(double)tr.X-br.X,dx2=(double)bl.X-br.X,sx=(double)tl.X-tr.X+br.X-bl.X;
        double dy1=(double)tr.Y-br.Y,dy2=(double)bl.Y-br.Y,sy=(double)tl.Y-tr.Y+br.Y-bl.Y;
        double det=dx1*dy2-dx2*dy1;
        g=(sx*dy2-dx2*sy)/det;h=(dx1*sy-sx*dy1)/det;
        c=tl.X;f=tl.Y;a=tr.X*(1+g)-c;b=bl.X*(1+h)-c;
        d=tr.Y*(1+g)-f;e=bl.Y*(1+h)-f;
    }
    internal SakiPerspective Move(int index,PointF point)
    {
        PointF[] points=(PointF[])corners.Clone();points[index]=point;
        return Create(points)??this;
    }
    internal void Map(double u,double v,out double x,out double y)
    {
        double z=1+g*u+h*v;
        x=(a*u+b*v+c)/z;y=(d*u+e*v+f)/z;
    }
    public override bool Equals(object obj)
    {
        var other=obj as SakiPerspective;
        if(other==null)return false;
        for(int i=0;i<4;i++)if(corners[i]!=other[i])return false;
        return true;
    }
    public override int GetHashCode()
    {
        unchecked{int hash=17;foreach(PointF p in corners)hash=hash*31+p.GetHashCode();return hash;}
    }
}

sealed class SakiPerspectiveCanvas:Control
{
    readonly Bitmap source;
    Bitmap result;
    int drag=-1;
    PointF offset;
    internal SakiPerspective Shape{get;private set;}
    internal bool ShowGrid=true;
    internal SakiPerspectiveCanvas(Bitmap input,SakiPerspective shape)
    {
        source=input;Shape=shape??SakiPerspective.Full;
        Dock=DockStyle.Fill;DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(34,34,36);
    }
    SakiPerspective renderedShape;
    bool renderedDraft,preview;
    RectangleF Photo(bool output=false)
    {
        float w=Width,h=Height,x=0,y=0;
        if(preview){
            float horizontal=Math.Min((w/2-36)/source.Width,(h-36)/source.Height);
            float vertical=Math.Min((w-36)/source.Width,(h/2-36)/source.Height);
            if(horizontal>=vertical){w/=2;if(output)x=w;}
            else{h/=2;if(output)y=h;}
        }
        float scale=Math.Min((w-36)/source.Width,(h-36)/source.Height);
        if(scale<=0)return RectangleF.Empty;
        float iw=source.Width*scale,ih=source.Height*scale;
        return new RectangleF(x+(w-iw)/2,y+(h-ih)/2,iw,ih);
    }
    void UpdateResult()
    {
        bool draft=drag>=0;
        if(renderedShape==Shape&&draft==renderedDraft&&result!=null)return;
        var image=SakiDraft.Reduce(source,draft?460:1280);
        try{SakiLensEngine.ApplyBitmap(image,new SakiLensEdit{Quad=Shape});}
        catch{image.Dispose();throw;}
        if(result!=null)result.Dispose();
        result=image;renderedShape=Shape;renderedDraft=draft;
    }
    static PointF Project(RectangleF r,PointF p){return new PointF(r.X+p.X*r.Width,r.Y+p.Y*r.Height);}
    static PointF GridPoint(RectangleF r,SakiPerspective q,double u,double v)
    {
        double x,y;q.Map(u,v,out x,out y);
        return Project(r,new PointF((float)x,(float)y));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        RectangleF r=Photo();if(r.IsEmpty)return;
        Graphics g=e.Graphics;
        g.DrawImage(source,r);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if(preview){
            RectangleF output=Photo(true);
            try{UpdateResult();g.DrawImage(result,output);}
            catch(Exception ex){g.DrawString(SakiText.PreviewError+ex.Message,Font,Brushes.White,output);}
        }
        var q=Shape;
        var corners=new PointF[4];
        for(int i=0;i<4;i++)corners[i]=Project(r,q[i]);
        using(var edge=new Pen(Color.FromArgb(175,0,0,0),3))
        using(var grid=new Pen(Color.FromArgb(196,255,255,255),1)){
            if(ShowGrid)for(int i=1;i<6;i++){
                double t=i/6.0;
                var a=GridPoint(r,q,t,0);var b=GridPoint(r,q,t,1);
                var c=GridPoint(r,q,0,t);var d=GridPoint(r,q,1,t);
                g.DrawLine(edge,a,b);g.DrawLine(edge,c,d);g.DrawLine(grid,a,b);g.DrawLine(grid,c,d);
            }
            if(preview&&ShowGrid){
                RectangleF rect=Photo(true);
                for(int i=1;i<6;i++){
                    float x=rect.X+rect.Width*i/6,y=rect.Y+rect.Height*i/6;
                    g.DrawLine(edge,x,rect.Top,x,rect.Bottom);g.DrawLine(grid,x,rect.Top,x,rect.Bottom);
                    g.DrawLine(edge,rect.Left,y,rect.Right,y);g.DrawLine(grid,rect.Left,y,rect.Right,y);
                }
            }
            using(var shade=new Region(r))
            using(var boundary=new System.Drawing.Drawing2D.GraphicsPath())
            using(var ink=new SolidBrush(Color.FromArgb(115,0,0,0))){
                boundary.AddPolygon(corners);shade.Exclude(boundary);g.FillRegion(ink,shade);
            }
            g.DrawPolygon(edge,corners);g.DrawPolygon(Pens.White,corners);
            for(int i=0;i<4;i++){
                PointF p=corners[i];
                g.FillEllipse(Brushes.Black,p.X-9,p.Y-9,18,18);
                g.FillEllipse(Brushes.White,p.X-8,p.Y-8,16,16);
                g.FillEllipse(i==drag?Brushes.Orange:Brushes.DodgerBlue,p.X-5,p.Y-5,10,10);
            }
        }
    }
    int Hit(Point p)
    {
        RectangleF r=Photo();float best=16*16;int index=-1;
        for(int i=0;i<4;i++){
            PointF a=Project(r,Shape[i]);float x=a.X-p.X,y=a.Y-p.Y;
            if(x*x+y*y<best){index=i;best=x*x+y*y;}
        }
        return index;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        drag=Hit(e.Location);if(drag<0)return;
        var a=Project(Photo(),Shape[drag]);offset=new PointF(a.X-e.X,a.Y-e.Y);
        Capture=true;Invalidate();
    }
    static float Clamp(float value){return Math.Max(0,Math.Min(1,value));}
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(drag<0){Cursor=Hit(e.Location)<0?Cursors.Default:Cursors.Hand;return;}
        RectangleF r=Photo();if(r.IsEmpty)return;
        PointF pt=new PointF(Clamp((e.X+offset.X-r.X)/r.Width),Clamp((e.Y+offset.Y-r.Y)/r.Height));
        Shape=Shape.Move(drag,pt);Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {base.OnMouseUp(e);if(e.Button==MouseButtons.Left)Stop();}
    protected override void OnMouseCaptureChanged(EventArgs e)
    {base.OnMouseCaptureChanged(e);if(!Capture)Stop();}
    protected override void OnResize(EventArgs e){Stop();base.OnResize(e);}
    void Stop(){drag=-1;if(Capture)Capture=false;Invalidate();}
    internal void ResetShape(){Stop();Shape=SakiPerspective.Full;Invalidate();}
    internal void Preview(bool on)
    {
        Stop();preview=on;
        if(!on&&result!=null){result.Dispose();result=null;}
        Invalidate();
    }
    protected override void Dispose(bool disposing)
    {if(disposing&&result!=null){result.Dispose();result=null;}base.Dispose(disposing);}
}

sealed class SakiPerspectiveDialog:SakiWindow
{
    readonly SakiPerspectiveCanvas canvas;
    internal SakiPerspective Edit{get{return canvas.Shape.Equals(SakiPerspective.Full)?null:canvas.Shape;}}
    internal const bool LivePreviewDefault=true;
    internal bool ApplySelected{get;private set;}
    internal SakiPerspectiveDialog(Bitmap source,SakiPerspective shape,int count,string fileName)
    {
        Text="SAKI | Perspective - "+fileName;StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9f);
        ClientSize=new Size(960,640);MinimumSize=new Size(655,400);
        canvas=new SakiPerspectiveCanvas(source,shape);
        var hint=new Label{Text=SakiText.QuadHint,Dock=DockStyle.Top,Height=46,Padding=new Padding(12,0,12,0),
            TextAlign=ContentAlignment.MiddleLeft};
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=46,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(4),WrapContents=false};
        var ok=new Button{Text=SakiText.Apply+" (1)",DialogResult=DialogResult.OK,Width=120,Height=30};
        var scope=new FlowLayoutPanel{Dock=DockStyle.Top,Height=34,Padding=new Padding(9,0,9,0),WrapContents=false};
        var choice=new CheckBox{Text=SakiText.ApplyToSelected+" ("+count+")",AutoSize=true,
            Visible=count>1,Checked=false,Margin=new Padding(3,5,12,2)};
        var activeOnly=new Label{Text=SakiText.QuadActive,AutoSize=true,Margin=new Padding(3,6,3,2)};
        choice.CheckedChanged+=delegate{
            ApplySelected=count>1&&choice.Checked;
            activeOnly.Visible=!ApplySelected;
            ok.Text=SakiText.Apply+" ("+(ApplySelected?count:1)+")";
        };
        scope.Controls.AddRange(new Control[]{choice,activeOnly});
        var cancel=new Button{Text=SakiText.Cancel,DialogResult=DialogResult.Cancel,Width=95,Height=30};
        var reset=new Button{Text=SakiText.Reset,Width=95,Height=30};
        var preview=new CheckBox{Text=SakiText.QuadPreview,Width=136,Height=30};
        var grid=new CheckBox{Checked=true,Text=SakiText.QuadGrid,Width=96,Height=30};
        preview.CheckedChanged+=delegate{
            try{canvas.Preview(preview.Checked);}
            catch(Exception ex){preview.Checked=false;MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
        };
        grid.CheckedChanged+=delegate{canvas.ShowGrid=grid.Checked;canvas.Invalidate();};
        preview.Checked=LivePreviewDefault;
        reset.Click+=delegate{canvas.ResetShape();};
        footer.Controls.AddRange(new Control[]{ok,cancel,reset,preview,grid});
        Controls.Add(canvas);Controls.Add(footer);Controls.Add(scope);Controls.Add(hint);AcceptButton=ok;CancelButton=cancel;
    }
}


struct SakiLensEdit
{
    internal SakiPerspective Quad;
    internal int Distortion, Vignette, Vertical, Horizontal;
    internal bool IsIdentity { get { return Quad==null&&Distortion==0&&Vignette==0&&Vertical==0&&Horizontal==0; } }
}

sealed class SakiLensMap
{
    readonly int width,height;
    readonly SakiPerspective quad;
    readonly double k,v,h,shade,aspectX,aspectY,zoom;
    internal struct Sample
    {
        internal int X0,X1,Y0,Y1;
        internal double Fx,Fy,Gain;
        internal double Blend(double a,double b,double c,double d)
        {return ((a+(b-a)*Fx)*(1-Fy)+(c+(d-c)*Fx)*Fy);}
    }
    internal SakiLensMap(int w,int height,SakiLensEdit edit)
    {
        width=w;this.height=height;
        quad=edit.Quad;v=edit.Vertical*.0025;h=edit.Horizontal*.0025;shade=edit.Vignette/100.0;
        k=RadialCoefficient(edit.Distortion,Math.Abs(v)+Math.Abs(h));
        double sum=(double)w*w+(double)height*height;
        aspectX=w*(double)w/sum;aspectY=height*(double)height/sum;
        double fit=1;
        for(int iy=0;iy<=32;iy++)for(int ix=0;ix<=32;ix++){
            double u,t;Transform(ix/16.0-1,iy/16.0-1,out u,out t);
            fit=Math.Max(fit,Math.Max(Math.Abs(u),Math.Abs(t)));
        }
        zoom=fit;
    }
    static double RadialCoefficient(int distortion,double perspective)
    {
        double requested=distortion*.003;
        double limit=.99/(3+2*perspective);
        if(requested>=-.18||limit>=.30)return requested;
        double t=(-requested-.18)/.12;
        return requested+(.30-limit)*t*t;
    }
    void Transform(double x,double y,out double u,out double t)
    {
        double r2=x*x*aspectX+y*y*aspectY;
        double factor=(1+k*r2)/(1+v*y+h*x);
        u=x*factor;t=y*factor;
    }
    internal Sample At(int x,int y)
    {
        double nx=width<=1?0:2.0*x/(width-1)-1,ny=height<=1?0:2.0*y/(height-1)-1;
        if(quad!=null){
            double x1,y1;quad.Map((nx+1)*.5,(ny+1)*.5,out x1,out y1);
            nx=x1*2-1;ny=y1*2-1;
        }
        double u,vv;Transform(nx,ny,out u,out vv);
        u=Math.Max(0,Math.Min(width-1,(u/zoom+1)*(width-1)/2));
        vv=Math.Max(0,Math.Min(height-1,(vv/zoom+1)*(height-1)/2));
        int ix=(int)u,iy=(int)vv;
        double rx=width<=1?0:2*u/(width-1)-1,ry=height<=1?0:2*vv/(height-1)-1;
        return new Sample{X0=ix,X1=Math.Min(width-1,ix+1),Y0=iy,Y1=Math.Min(height-1,iy+1),
            Fx=u-ix,Fy=vv-iy,Gain=shade==0?1:Math.Pow(2,shade*(rx*rx*aspectX+ry*ry*aspectY)*.5)};
    }
}

static class SakiLensEngine
{
    internal static void ApplyRaw(SakiRawFrame frame,SakiLensEdit edit)
    {
        if(edit.IsIdentity)return;
        int w=frame.Width,h=frame.Height;var map=new SakiLensMap(w,h,edit);
        float[] input=(float[])frame.Pixels.Clone();
        System.Threading.Tasks.Parallel.For(0,h,SakiRawEngine.Options(),delegate(int y){
            for(int x=0;x<w;x++){
                var s=map.At(x,y);int dst=(y*w+x)*3;
                int a=(s.Y0*w+s.X0)*3,b=(s.Y0*w+s.X1)*3,c=(s.Y1*w+s.X0)*3,d=(s.Y1*w+s.X1)*3;
                for(int ch=0;ch<3;ch++)frame.Pixels[dst+ch]=SakiRawFrame.Clip(s.Blend(input[a+ch],input[b+ch],input[c+ch],input[d+ch])*s.Gain);
            }
        });
    }
    internal static void ApplyBitmap(Bitmap bmp,SakiLensEdit edit)
    {
        if(edit.IsIdentity)return;
        int w=bmp.Width,h=bmp.Height,row=checked(w*4);
        var map=new SakiLensMap(w,h,edit);
        byte[] input=new byte[checked(row*h)];
        BitmapData data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{
            for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),input,y*row,row);
            System.Threading.Tasks.Parallel.For<byte[]>(0,h,SakiRawEngine.Options(),delegate{return new byte[row];},
                delegate(int y,System.Threading.Tasks.ParallelLoopState state,byte[] output){
                    RenderRow(input,output,map,w,y);
                    Marshal.Copy(output,0,IntPtr.Add(data.Scan0,y*data.Stride),row);return output;
                },delegate(byte[] output){});
        }finally{bmp.UnlockBits(data);}
    }
    static void RenderRow(byte[] input,byte[] output,SakiLensMap map,int w,int y)
    {
        for(int x=0;x<w;x++){
            var s=map.At(x,y);int dst=x*4;
            int a=(s.Y0*w+s.X0)*4,b=(s.Y0*w+s.X1)*4,c=(s.Y1*w+s.X0)*4,d=(s.Y1*w+s.X1)*4;
            double alpha=s.Blend(input[a+3],input[b+3],input[c+3],input[d+3]);
            output[dst+3]=Byte(alpha);
            for(int ch=0;ch<3;ch++){
                double color=s.Blend(input[a+ch]*input[a+3],input[b+ch]*input[b+3],
                    input[c+ch]*input[c+3],input[d+ch]*input[d+3]);
                output[dst+ch]=alpha<=0?(byte)0:Byte(color*s.Gain/alpha);
            }
        }
    }
    static byte Byte(double n){return (byte)Math.Round(Math.Max(0,Math.Min(255,n)));}
}

static class SakiLensArt
{
    internal static readonly Bitmap Panel=Load();
    static Bitmap Load()
    {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("SAKI.LensPanel"))
        using(var bmp=new Bitmap(stream))
        {
            var panel=new Bitmap(bmp);
            if (!String.IsNullOrEmpty(SakiText.LensBatchCaption)) LocalizarPainel(panel);
            return panel;
        }
    }
    static void LocalizarPainel(Bitmap panel)
    {
        using(var g=Graphics.FromImage(panel))
        using(var regular=new Font("Arial",15,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var accent=new SolidBrush(Color.FromArgb(192,0,93)))
        using(var ink=new SolidBrush(Color.FromArgb(38,38,38)))
        using(var face=new SolidBrush(Color.FromArgb(243,243,243)))
        using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        {
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.FillRectangle(Brushes.White,10,32,820,27);
            g.DrawString(SakiText.LensBatchCaption,regular,ink,12,34);
            var areas=new[]{new Rectangle(15,195,106,30),new Rectangle(133,195,152,30),new Rectangle(608,195,108,30)};
            string[] labels={SakiText.Reset,SakiText.ShowOriginal,SakiText.Cancel};
            int index=0;
            foreach(var area in areas){
                g.FillRectangle(face,area);
                g.DrawString(labels[index++],regular,ink,area,center);
            }
            var apply=new Rectangle(727,194,119,32);
            g.FillRectangle(accent,apply);
            g.DrawString(SakiText.ApplyToAll,regular,Brushes.White,apply,center);
        }
    }
    internal static void Part(Graphics g,Rectangle dest,Rectangle src)
    {g.DrawImage(Panel,dest,src,GraphicsUnit.Pixel);}
    internal static void Value(Graphics g,int x,int y,int value)
    {
        string s=value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        int left=x+(65-s.Length*12)/2;
        foreach(char c in s){
            int index=c=='-'?10:c-'0';
            Part(g,new Rectangle(left,y,12,24),new Rectangle(index*12,240,12,24));left+=12;
        }
    }
}

sealed class SakiLensSlider : Control
{
    readonly Point origin;
    int value;
    bool dragging;
    internal event Action Changed;
    internal SakiLensSlider(string label,Point location,int initial)
    {
        origin=location;Location=location;Size=new Size(410,56);
        AccessibleName=label;AccessibleRole=AccessibleRole.Slider;TabStop=true;
        SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        Value=initial;AccessibleDescription=initial.ToString();
    }
    internal int Value
    {
        get{return value;}
        set{
            int next=Math.Max(-100,Math.Min(100,value));if(this.value==next)return;
            this.value=next;AccessibleDescription=next.ToString();Invalidate();if(Changed!=null)Changed();
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;SakiLensArt.Part(g,ClientRectangle,new Rectangle(origin,Size));
        int x=9+(int)Math.Round((value+100)*319/200.0);
        using(var ink=new SolidBrush(Color.FromArgb(0,120,215)))
            g.FillPolygon(ink,new[]{new Point(x-7,25),new Point(x+7,25),new Point(x+7,38),new Point(x,45),new Point(x-7,38)});
        SakiLensArt.Value(g,340,24,value);
        if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(1,1,Width-2,Height-2));
    }
    void Pick(int x){Value=(int)Math.Round((x-9)*200.0/319-100);}
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left||e.X<0||e.X>=338||e.Y<20||e.Y>=Height)return;
        Focus();Capture=true;dragging=Capture;
        if(dragging)Pick(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(dragging&&Capture&&(e.Button&MouseButtons.Left)!=0)Pick(e.X);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(dragging&&e.Button==MouseButtons.Left){
            dragging=false;
            if(Capture){Capture=false;Pick(e.X);}
        }
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if(!Capture)dragging=false;
        base.OnMouseCaptureChanged(e);
    }
    protected override bool IsInputKey(Keys k)
    {return k==Keys.Left||k==Keys.Right||k==Keys.Up||k==Keys.Down||k==Keys.Home||k==Keys.End||base.IsInputKey(k);}
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Down){Value--;e.Handled=true;}
        else if(e.KeyCode==Keys.Right||e.KeyCode==Keys.Up){Value++;e.Handled=true;}
        else if(e.KeyCode==Keys.Home){Value=-100;e.Handled=true;}
        else if(e.KeyCode==Keys.End){Value=100;e.Handled=true;}
        else base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
}

sealed class SakiLensAction : Button
{
    readonly Rectangle artwork;
    internal bool Selected;
    internal SakiLensAction(string label,Rectangle bounds)
    {
        Text=label;AccessibleName=label;Bounds=bounds;artwork=bounds;FlatStyle=FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatAppearance.BorderSize=0;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        SakiLensArt.Part(e.Graphics,ClientRectangle,artwork);
        if(artwork.X==727&&Text!=SakiText.ApplyToAll){
            using(var fill=new SolidBrush(Color.FromArgb(192,0,93)))e.Graphics.FillRectangle(fill,ClientRectangle);
            using(var font=new Font("Arial",15,FontStyle.Bold,GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics,Text,font,ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        if(Selected)using(var p=new Pen(Color.FromArgb(192,0,93),2))e.Graphics.DrawRectangle(p,1,1,Width-3,Height-3);
        if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(3,3,Width-6,Height-6));
    }
}

sealed class SakiLensDialog : SakiWindow
{
    readonly Bitmap source;
    readonly PictureBox picture=new PictureBox{Bounds=new Rectangle(0,0,860,450),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(28,28,28)};
    readonly Panel controls=new Panel{Bounds=new Rectangle(0,450,860,240),BackColor=Color.White};
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer{Interval=130};
    SakiLensSlider distortion,vignette,vertical,horizontal;
    SakiLensAction original;
    bool showOriginal;
    readonly SakiPerspective quad;
    internal SakiLensEdit Edit
    {get{return new SakiLensEdit{Quad=quad,Distortion=distortion.Value,Vignette=vignette.Value,Vertical=vertical.Value,Horizontal=horizontal.Value};}}
    readonly SakiGrade grading;
    internal SakiLensDialog(Bitmap image,SakiLensEdit edit,SakiGrade grade,int selected,int total)
    {
        grading=grade;quad=edit.Quad;
        Text="SAKI | Lens Correction";ClientSize=new Size(860,690);FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.None;
        double scale=Math.Min(1,Math.Min(860.0/image.Width,450.0/image.Height));
        source=new Bitmap(Math.Max(1,(int)Math.Round(image.Width*scale)),Math.Max(1,(int)Math.Round(image.Height*scale)),PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(source)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(image,new Rectangle(Point.Empty,source.Size));}
        Controls.Add(picture);Controls.Add(controls);controls.Paint+=delegate(object sender,PaintEventArgs e){
            SakiLensArt.Part(e.Graphics,controls.ClientRectangle,new Rectangle(0,0,860,240));
            if(selected!=total){
                e.Graphics.FillRectangle(Brushes.White,10,32,820,27);
                using(var font=new Font("Arial",15,FontStyle.Regular,GraphicsUnit.Pixel))
                    e.Graphics.DrawString(SakiText.ManualCorrection+selected+SakiText.OfCount+total+SakiText.PhotosSelected,font,Brushes.Black,12,35);
            }
        };
        distortion=Slider("Distortion (negative barrel, positive pincushion)",14,64,edit.Distortion);
        vignette=Slider("Vignette correction",436,64,edit.Vignette);
        vertical=Slider("Vertical perspective",14,122,edit.Vertical);
        horizontal=Slider("Horizontal perspective",436,122,edit.Horizontal);
        var reset=ActionButton(SakiText.Reset,14,108);reset.Click+=delegate{distortion.Value=vignette.Value=vertical.Value=horizontal.Value=0;Queue();};
        original=ActionButton(SakiText.ShowOriginal,132,154);original.Click+=delegate{showOriginal=!showOriginal;original.Selected=showOriginal;original.Invalidate();Queue();};
        var cancel=ActionButton(SakiText.Cancel,607,110);cancel.DialogResult=DialogResult.Cancel;CancelButton=cancel;
        var apply=ActionButton(selected==total?SakiText.ApplyToAll:SakiText.ApplyCount+selected+")",727,119);apply.DialogResult=DialogResult.OK;AcceptButton=apply;
        reduced=SakiDraft.Reduce(source,420);
        worker.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){
            Frame job=(Frame)e.Argument;
            RenderFrame(job.Image,job.Lens,grading,job.Original);
        };
        worker.RunWorkerCompleted+=FrameReady;
        pulse.Tick+=delegate{pulse.Stop();StartFrame();};
        refresh.Tick+=delegate{refresh.Stop();pulse.Stop();detail=true;waiting=true;StartFrame();};
        Shown+=delegate{detail=true;waiting=true;StartFrame();};picture.Image=new Bitmap(source);
    }
    SakiLensSlider Slider(string label,int x,int y,int value)
    {
        var slider=new SakiLensSlider(label,new Point(x,y),value);slider.Changed+=Queue;controls.Controls.Add(slider);return slider;
    }
    SakiLensAction ActionButton(string text,int x,int width)
    {var b=new SakiLensAction(text,new Rectangle(x,194,width,32));controls.Controls.Add(b);return b;}
    readonly System.ComponentModel.BackgroundWorker worker=new System.ComponentModel.BackgroundWorker();
    readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer{Interval=25};
    readonly Bitmap reduced;
    bool ended,waiting,detail;
    int revision;
    sealed class Frame
    {
        internal int Revision;
        internal bool Original,Detail;
        internal SakiLensEdit Lens;
        internal Bitmap Image;
    }
    Frame running;
    void Queue()
    {
        if(ended)return;
        revision++;detail=false;waiting=true;
        if(!pulse.Enabled&&!worker.IsBusy)pulse.Start();
        refresh.Stop();refresh.Start();
    }
    void StartFrame()
    {
        if(ended||!waiting||worker.IsBusy)return;
        waiting=false;
        try{
            running=new Frame{Revision=revision,Lens=Edit,Original=showOriginal,Detail=detail,
                Image=(Bitmap)(detail?source:reduced).Clone()};
            worker.RunWorkerAsync(running);
        }catch(Exception ex){
            if(running!=null)running.Image.Dispose();
            running=null;MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
        }
    }
    internal static void RenderFrame(Bitmap image,SakiLensEdit lens,SakiGrade grade,bool originalView)
    {
        if(!originalView)SakiLensEngine.ApplyBitmap(image,lens);
        SakiGradeEngine.ApplyBitmap(image,grade);
    }
    void FrameReady(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e)
    {
        Frame frame=running;running=null;
        try{
            if(ended)return;
            if(e.Error!=null){
                if(frame.Revision==revision&&frame.Detail)
                    MessageBox.Show(this,e.Error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
                else System.Diagnostics.Trace.TraceError(e.Error.ToString());
            }else if(frame.Revision==revision||(!frame.Detail&&!detail&&showOriginal==frame.Original)){
                Image old=picture.Image;picture.Image=frame.Image;frame.Image=null;
                if(old!=null)old.Dispose();
            }
        }finally{
            if(frame.Image!=null)frame.Image.Dispose();
            if(ended)worker.Dispose();
        }
        if(waiting)StartFrame();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing&&!ended){
            ended=true;refresh.Stop();refresh.Dispose();pulse.Stop();pulse.Dispose();
            if(!worker.IsBusy)worker.Dispose();
            Image old=picture.Image;picture.Image=null;if(old!=null)old.Dispose();
            if(reduced!=null)reduced.Dispose();if(source!=null)source.Dispose();
        }
        base.Dispose(disposing);
    }
}

#endregion

#region Color Grading and Clipping Warning

struct SakiWheel
{
    internal int Hue,Saturation,Light;
    internal bool Neutral {get{return Saturation==0&&Light==0;}}
    internal static Color ColorAt(double hue,double saturation)
    {
        double h=(hue%360+360)%360/60;
        double p=1-saturation,q=1-saturation*(h-Math.Floor(h)),t=1-saturation*(1-h+Math.Floor(h));
        switch((int)h){
            case 0:return Rgb(1,t,p);
            case 1:return Rgb(q,1,p);
            case 2:return Rgb(p,1,t);
            case 3:return Rgb(p,q,1);
            case 4:return Rgb(t,p,1);
            default:return Rgb(1,p,q);
        }
    }
    static Color Rgb(double r,double g,double b)
    {return Color.FromArgb((int)Math.Round(255*r),(int)Math.Round(255*g),(int)Math.Round(255*b));}
}

struct SakiGrade
{
    internal SakiWheel Shadows,Midtones,Highlights;
    internal int Balance;
    internal bool Neutral{get{return Shadows.Neutral&&Midtones.Neutral&&Highlights.Neutral;}}
    internal static double WhiteBalance(double x,int channel,int temperature,int tint)
    {
        if(temperature==0&&tint==0)return x;
        double warm=temperature/100.0*.19*(channel==0?1:channel==1?.12:-1);
        double magenta=tint/100.0*(channel==1?-.115:.115);
        return Math.Min(1,Math.Max(0,x+(warm+magenta)*4*x*(1-x)));
    }
}

sealed class SakiGradeEngine
{
    const int Steps=1024;
    readonly float[] red=new float[Steps+1],green=new float[Steps+1],blue=new float[Steps+1];
    SakiGradeEngine(SakiGrade grade)
    {
        double pivot=.5+.26*grade.Balance/100.0;
        for(int i=0;i<=Steps;i++){
            double y=(double)i/Steps;
            double shadow=1-Smooth(y/pivot),light=Smooth((y-pivot)/(1-pivot));
            Accumulate(i,grade.Shadows,shadow);
            Accumulate(i,grade.Midtones,1-shadow-light);
            Accumulate(i,grade.Highlights,light);
        }
    }
    static double Smooth(double t){t=Math.Min(1,Math.Max(0,t));return t*t*(3-2*t);}
    void Accumulate(int i,SakiWheel wheel,double weight)
    {
        if(wheel.Neutral||weight<=0)return;
        Color c=SakiWheel.ColorAt(wheel.Hue,1);
        double lum=.2126*c.R+.7152*c.G+.0722*c.B;
        double y=(double)i/Steps;
        double amount=weight*4*y*(1-y);
        double level=amount*.24*wheel.Light/100.0;
        double strength=amount*.42*wheel.Saturation/25500.0;
        red[i]+=(float)(level+(c.R-lum)*strength);
        green[i]+=(float)(level+(c.G-lum)*strength);
        blue[i]+=(float)(level+(c.B-lum)*strength);
    }
    void Apply(ref float r,ref float g,ref float b)
    {
        float index=SakiRawFrame.Luma(r,g,b)*Steps;
        int i=Math.Max(0,Math.Min(Steps-1,(int)index));float t=index-i;
        r=SakiRawFrame.Clip(r+red[i]+(red[i+1]-red[i])*t);
        g=SakiRawFrame.Clip(g+green[i]+(green[i+1]-green[i])*t);
        b=SakiRawFrame.Clip(b+blue[i]+(blue[i+1]-blue[i])*t);
    }
    internal static void ApplyRaw(SakiRawFrame image,SakiGrade grade)
    {
        if(grade.Neutral)return;
        var engine=new SakiGradeEngine(grade);
        float[] pixels=image.Pixels;
        System.Threading.Tasks.Parallel.For(0,image.Height,SakiRawEngine.Options(),delegate(int y){
            int end=(y+1)*image.Width*3;
            for(int i=y*image.Width*3;i<end;i+=3)engine.Apply(ref pixels[i],ref pixels[i+1],ref pixels[i+2]);
        });
    }
    internal static void ApplyBitmap(Bitmap image,SakiGrade grade)
    {
        if(grade.Neutral)return;
        var engine=new SakiGradeEngine(grade);
        int width=image.Width,height=image.Height;
        var data=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{
            System.Threading.Tasks.Parallel.For<byte[]>(0,height,SakiRawEngine.Options(),delegate{return new byte[width*4];},
                delegate(int y,System.Threading.Tasks.ParallelLoopState state,byte[] row){
                    IntPtr ptr=IntPtr.Add(data.Scan0,y*data.Stride);Marshal.Copy(ptr,row,0,row.Length);
                    for(int i=0;i<row.Length;i+=4){
                        if(row[i+3]==0)continue;
                        float r=row[i+2]/255f,g=row[i+1]/255f,b=row[i]/255f;
                        engine.Apply(ref r,ref g,ref b);
                        row[i]=SakiRawFrame.Byte(b);row[i+1]=SakiRawFrame.Byte(g);row[i+2]=SakiRawFrame.Byte(r);
                    }
                    Marshal.Copy(row,0,ptr,row.Length);return row;
                },delegate(byte[] row){});
        }finally{image.UnlockBits(data);}
    }
}

static class SakiClipping
{
    internal static Bitmap Overlay(Bitmap source)
    {
        int w=source.Width,h=source.Height;
        var result=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        var bounds=new Rectangle(0,0,w,h);
        try{
            BitmapData input=source.LockBits(bounds,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try{
                BitmapData output=result.LockBits(bounds,ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
                try{
                    int[] row=new int[w];
                    for(int y=0;y<h;y++){
                        Marshal.Copy(IntPtr.Add(input.Scan0,y*input.Stride),row,0,w);
                        for(int i=0;i<w;i++){
                            int pixel=row[i],rgb=pixel&0xffffff;
                            bool bright=(rgb&255)==255||(rgb&65280)==65280||(rgb>>16)==255;
                            row[i]=(pixel>>24)==0?0:rgb==0?unchecked((int)0xEE005BFF):
                                bright?unchecked((int)0xEEFF1826):0;
                        }
                        Marshal.Copy(row,0,IntPtr.Add(output.Scan0,y*output.Stride),w);
                    }
                }finally{result.UnlockBits(output);}
            }finally{source.UnlockBits(input);}
            return result;
        }catch{result.Dispose();throw;}
    }
}

sealed class SakiWheelControl : Control
{
    internal SakiWheel Wheel;
    internal event Action Changed;
    bool dragging;
    Bitmap disc;
    internal SakiWheelControl()
    {
        DoubleBuffered=true;TabStop=true;ResizeRedraw=true;Dock=DockStyle.Fill;
        SetStyle(ControlStyles.Selectable,true);Cursor=Cursors.Cross;BackColor=Color.White;
    }
    int Radius {get{return Math.Max(1,Math.Min(Width,Height)/2-8);}}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);int r=Radius;
        if(disc==null||disc.Width!=r*2+1){
            if(disc!=null)disc.Dispose();
            disc=new Bitmap(2*r+1,2*r+1,PixelFormat.Format32bppArgb);
            for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++){
                double s=Math.Sqrt(x*x+y*y)/r;
                if(s<=1)disc.SetPixel(r+x,r+y,SakiWheel.ColorAt(Math.Atan2(-y,x)*180/Math.PI,s));
            }
        }
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.DrawImageUnscaled(disc,Width/2-r,Height/2-r);
        int cx=Width/2,cy=Height/2;
        g.DrawEllipse(Pens.Silver,cx-r,cy-r,2*r,2*r);
        g.DrawLine(Pens.Gray,cx-3,cy,cx+3,cy);g.DrawLine(Pens.Gray,cx,cy-3,cx,cy+3);
        double angle=Wheel.Hue*Math.PI/180,distance=Wheel.Saturation*r/100.0;
        float px=(float)(cx+Math.Cos(angle)*distance),py=(float)(cy-Math.Sin(angle)*distance);
        using(var p=new Pen(Color.Black,3f))g.DrawEllipse(p,px-5,py-5,10,10);
        using(var p=new Pen(Color.White,1.5f))g.DrawEllipse(p,px-5,py-5,10,10);
        if(Focused)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
    }
    void Pick(Point p)
    {
        double x=p.X-Width/2,y=Height/2-p.Y;
        int sat=(int)Math.Round(Math.Min(1,Math.Sqrt(x*x+y*y)/Radius)*100);
        if(sat>0)Wheel.Hue=((int)Math.Round(Math.Atan2(y,x)*180/Math.PI)+360)%360;
        Wheel.Saturation=sat;
        Invalidate();if(Changed!=null)Changed();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        int dx=e.X-Width/2,dy=e.Y-Height/2;
        if(dx*dx+dy*dy>(Radius+6)*(Radius+6))return;
        Focus();Capture=true;dragging=true;Pick(e.Location);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {base.OnMouseMove(e);if(dragging&&Capture)Pick(e.Location);}
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(dragging&&e.Button==MouseButtons.Left){dragging=false;Capture=false;Pick(e.Location);}
        base.OnMouseUp(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)dragging=false;base.OnMouseCaptureChanged(e);}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void Dispose(bool disposing){if(disposing&&disc!=null){disc.Dispose();disc=null;}base.Dispose(disposing);}
}

sealed class SakiGradeBand : TableLayoutPanel
{
    readonly SakiWheelControl wheel=new SakiWheelControl();
    NumericUpDown hue,saturation,light;
    bool loading;
    internal event Action Changed;
    internal SakiWheel Value
    {
        get{return wheel.Wheel;}
        set{
            loading=true;
            try{wheel.Wheel=value;hue.Value=value.Hue;saturation.Value=value.Saturation;light.Value=value.Light;wheel.Invalidate();}
            finally{loading=false;}
        }
    }
    internal SakiGradeBand(string name,SakiWheel initial)
    {
        RowCount=3;ColumnCount=1;Dock=DockStyle.Fill;BackColor=Color.White;
        RowStyles.Add(new RowStyle(SizeType.Absolute,24));RowStyles.Add(new RowStyle(SizeType.Percent,100));
        RowStyles.Add(new RowStyle(SizeType.Absolute,48));
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        Controls.Add(new Label{Text=name,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,
            ForeColor=Color.FromArgb(123,15,67),Font=new Font("Segoe UI",10,FontStyle.Bold)},0,0);
        wheel.AccessibleName=name+" hue and saturation";Controls.Add(wheel,0,1);
        var fields=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,Margin=Padding.Empty};
        fields.RowStyles.Add(new RowStyle(SizeType.Absolute,18));fields.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        hue=Field(fields,0,"Hue (°)",0,359);saturation=Field(fields,1,SakiText.Saturation,0,100);light=Field(fields,2,"Luminance",-100,100);
        Controls.Add(fields,0,2);Value=initial;
        wheel.Changed+=delegate{Value=wheel.Wheel;if(Changed!=null)Changed();};
    }
    NumericUpDown Field(TableLayoutPanel fields,int column,string name,int low,int high)
    {
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
        fields.Controls.Add(new Label{Text=name,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill,Margin=Padding.Empty},column,0);
        var n=new NumericUpDown{Minimum=low,Maximum=high,Dock=DockStyle.Fill,TextAlign=HorizontalAlignment.Right,AccessibleName=wheel.AccessibleName+" "+name};
        n.ValueChanged+=delegate{
            if(loading)return;
            wheel.Wheel=new SakiWheel{Hue=(int)hue.Value,Saturation=(int)saturation.Value,Light=(int)light.Value};
            wheel.Invalidate();if(Changed!=null)Changed();
        };
        fields.Controls.Add(n,column,1);return n;
    }
}

sealed class SakiGradingDialog : SakiWindow
{
    readonly Bitmap source;
    readonly SakiGradeBand dark,middle,light;
    readonly SakiPhotoSlider balance=new SakiPhotoSlider("Balance",-100,100,0,1);
    readonly CheckBox original=new CheckBox{Text=SakiText.ShowOriginal,AutoSize=true,Anchor=AnchorStyles.Left};
    readonly PictureBox preview=new PictureBox{BackColor=Color.FromArgb(28,28,28),SizeMode=PictureBoxSizeMode.Zoom,Dock=DockStyle.Fill};
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer{Interval=50};
    internal SakiGrade Value{get{return new SakiGrade{Shadows=dark.Value,Midtones=middle.Value,Highlights=light.Value,Balance=balance.Value};}}
    internal SakiGradingDialog(Bitmap sample,SakiGrade initial)
    {
        Text="SAKI | Color Grading";Font=new Font("Segoe UI",9f);BackColor=Color.White;
        StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.Font;
        ClientSize=new Size(880,610);MinimumSize=new Size(730,485);
        source=sample;
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=3,Padding=new Padding(8)};
        for(int i=0;i<3;i++)root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
        root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,228));root.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
        root.Controls.Add(preview,0,0);root.SetColumnSpan(preview,3);
        dark=new SakiGradeBand(SakiText.Shadows,initial.Shadows);middle=new SakiGradeBand("Midtones",initial.Midtones);light=new SakiGradeBand(SakiText.Highlights,initial.Highlights);
        root.Controls.Add(dark,0,1);root.Controls.Add(middle,1,1);root.Controls.Add(light,2,1);
        Control footer=BuildFooter();root.Controls.Add(footer,0,2);root.SetColumnSpan(footer,3);
        Controls.Add(root);
        balance.Value=initial.Balance;
        dark.Changed+=Queue;middle.Changed+=Queue;light.Changed+=Queue;
        original.CheckedChanged+=delegate{Queue();};balance.ValueChanged+=delegate{Queue();};
        refresh.Tick+=delegate{refresh.Stop();Render();};Shown+=delegate{Render();};
    }
    Control BuildFooter()
    {
        var bar=new TableLayoutPanel{ColumnCount=5,RowCount=1,Dock=DockStyle.Fill};
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for(int i=0;i<3;i++)bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,92));
        balance.Anchor=AnchorStyles.Left|AnchorStyles.Right;balance.Dock=DockStyle.None;balance.Margin=new Padding(0,0,12,0);
        var reset=new Button{Text=SakiText.Reset,Dock=DockStyle.Fill};
        var cancel=new Button{Text=SakiText.Cancel,DialogResult=DialogResult.Cancel,Dock=DockStyle.Fill};
        var apply=new Button{Text=SakiText.Apply,DialogResult=DialogResult.OK,Dock=DockStyle.Fill,BackColor=Color.FromArgb(192,0,93),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        reset.Click+=delegate{dark.Value=middle.Value=light.Value=new SakiWheel();original.Checked=false;balance.Value=0;Queue();};
        bar.Controls.Add(balance,0,0);bar.Controls.Add(original,1,0);bar.Controls.Add(reset,2,0);bar.Controls.Add(cancel,3,0);bar.Controls.Add(apply,4,0);
        CancelButton=cancel;AcceptButton=apply;return bar;
    }
    void Queue(){refresh.Stop();refresh.Start();}
    void Render()
    {
        Bitmap result=null;
        try{
            result=new Bitmap(source);
            if(!original.Checked)SakiGradeEngine.ApplyBitmap(result,Value);
            var old=preview.Image;preview.Image=result;result=null;if(old!=null)old.Dispose();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);}
        finally{if(result!=null)result.Dispose();}
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){refresh.Stop();refresh.Dispose();var old=preview.Image;preview.Image=null;if(old!=null)old.Dispose();}
        base.Dispose(disposing);
    }
}

#endregion

#region Retouching, Red Eye and Adjustment Brush

enum SakiBlurArea { Background, Sky, Paint, Subject, Color }

struct SakiWandSeed
{
    internal readonly PointF Point;
    internal readonly bool Subtract;
    internal SakiWandSeed(PointF position,bool subtract){Point=position;Subtract=subtract;}
}

sealed class SakiWand
{
    internal const int Limit=48;
    internal int Tolerance=25;
    internal bool Contiguous=true;
    internal readonly List<SakiWandSeed> Seeds=new List<SakiWandSeed>();
    internal bool Modified{get{return Seeds.Count>0||Tolerance!=25||!Contiguous;}}
    internal SakiWand Copy()
    {
        var other=new SakiWand{Tolerance=Tolerance,Contiguous=Contiguous};
        other.Seeds.AddRange(Seeds);return other;
    }
    internal bool Same(SakiWand b)
    {
        if(Tolerance!=b.Tolerance||Contiguous!=b.Contiguous||Seeds.Count!=b.Seeds.Count)return false;
        int i=0;
        foreach(var p in Seeds){var q=b.Seeds[i++];if(p.Point!=q.Point||p.Subtract!=q.Subtract)return false;}
        return true;
    }
}

sealed class SakiOptics
{
    internal bool Enabled;
    internal int Focal=85,Blades,Highlights=45;
    internal float FStop=1.8f,Focus=2.5f,Background=12f;
    internal SakiOptics Copy(){return (SakiOptics)MemberwiseClone();}
    internal bool Same(SakiOptics b)
    {
        return Enabled==b.Enabled&&Focal==b.Focal&&Blades==b.Blades&&Highlights==b.Highlights&&
            FStop==b.FStop&&Focus==b.Focus&&Background==b.Background;
    }
    internal double Radius(int w,int h,float amount)
    {
        if(!Enabled)return Math.Min(w,h)*amount*.03;
        double s=1000.0*Focus,d=1000.0*Background;
        if(d<=s||s<=Focal||FStop<=0)return 0;
        double diameter=Focal*(double)Focal*(1-s/d)/(FStop*(s-Focal));
        return Math.Min(.18*Math.Min(w,h),diameter*Math.Max(w,h)/72)*amount;
    }
}

sealed class SakiLensBlur
{
    internal SakiBlurArea Area;
    internal float Aperture,Radius=.28f,Feather=.4f;
    internal PointF Center=new PointF(.5f,.5f);
    internal SakiBrushMask Corrections=new SakiBrushMask();
    internal SakiWand ColorPick=new SakiWand(),SubjectPick=new SakiWand();
    internal SakiOptics Camera=new SakiOptics();
    internal bool Advanced{get{return Area>SakiBlurArea.Paint||ColorPick.Modified||SubjectPick.Modified||!Camera.Same(standard);}}
    static readonly SakiOptics standard=new SakiOptics();
    internal SakiLensBlur Copy()
    {
        var result=(SakiLensBlur)MemberwiseClone();
        result.Corrections=Corrections.Copy();
        result.ColorPick=ColorPick.Copy();result.SubjectPick=SubjectPick.Copy();result.Camera=Camera.Copy();
        return result;
    }
    internal bool Same(SakiLensBlur b)
    {
        return Area==b.Area&&Aperture==b.Aperture&&Radius==b.Radius&&Feather==b.Feather&&
            Center==b.Center&&Corrections.Same(b.Corrections,true)&&Camera.Same(b.Camera)&&
            SubjectPick.Same(b.SubjectPick)&&ColorPick.Same(b.ColorPick);
    }
}

sealed class SakiRetouchRecipe
{
    internal float Red=1,Green=1,Blue=1,RedScale,BlueScale,Defringe;
    internal readonly List<SakiSpot> Spots=new List<SakiSpot>();
    internal SakiBrushMask Brush=new SakiBrushMask();
    internal readonly List<SakiRedEye> Eyes=new List<SakiRedEye>();
    internal readonly List<SakiMask> Masks=new List<SakiMask>();
    internal SakiBrushMask Sky=new SakiBrushMask{Tone=new SakiMaskTone()};
    internal float SkySensitivity=.5f;
    internal SakiWand SkyPick=new SakiWand();
    internal bool Advanced{get{return SkyPick.Modified||Blur.Advanced||Spots.Exists(spot=>spot.Heal);}}
    internal SakiLensBlur Blur=new SakiLensBlur();
    internal SakiRetouchEngine.SelectionCache Selection;
    internal Action<byte[]> SkyPreview,BlurPreview;
    internal bool Extended
    {
        get {
            return SkyPick.Modified||Brush.Inverted||SkySensitivity!=.5f||!Sky.Empty||Sky.Inverted||!Sky.Tone.Neutral||
                !Blur.Same(defaultBlur)||Masks.Exists(m=>m.Inverted||m.Opacity!=1);
        }
    }
    static readonly SakiLensBlur defaultBlur=new SakiLensBlur();
    internal SakiRetouchRecipe Copy()
    {
        var r=new SakiRetouchRecipe{Red=Red,Green=Green,Blue=Blue,RedScale=RedScale,BlueScale=BlueScale,
            Defringe=Defringe,Brush=Brush.Copy(),Sky=Sky.Copy(),SkyPick=SkyPick.Copy(),SkySensitivity=SkySensitivity,Blur=Blur.Copy()};
        r.Spots.AddRange(Spots);r.Masks.AddRange(Masks);r.Eyes.AddRange(Eyes);return r;
    }
    internal bool Empty{get{return Red==1&&Green==1&&Blue==1&&RedScale==0&&BlueScale==0&&Defringe==0&&Spots.Count==0&&Masks.Count==0&&Eyes.Count==0&&Brush.Empty&&!Extended;}}
    internal bool Equivalent(SakiRetouchRecipe other)
    {
        if(other==null||!Brush.Same(other.Brush)||SkySensitivity!=other.SkySensitivity||
            !Sky.Same(other.Sky,true)||!SkyPick.Same(other.SkyPick)||!Blur.Same(other.Blur))return false;
        if(Red!=other.Red||Green!=other.Green||Blue!=other.Blue||RedScale!=other.RedScale||BlueScale!=other.BlueScale||Defringe!=other.Defringe||Spots.Count!=other.Spots.Count||Masks.Count!=other.Masks.Count||Eyes.Count!=other.Eyes.Count)return false;
        int index=0;
        foreach(SakiSpot a in Spots)
        {
            SakiSpot b=other.Spots[index++];
            if(!a.Same(b))return false;
        }
        index=0;
        foreach(SakiMask a in Masks)
        {
            SakiMask b=other.Masks[index++];
            if(a.Start!=b.Start||a.End!=b.End||a.Radial!=b.Radial||a.Inverted!=b.Inverted||a.Opacity!=b.Opacity||!a.Tone.Equivalent(b.Tone))return false;
        }
        index=0;
        foreach(SakiRedEye eye in Eyes){
            SakiRedEye b=other.Eyes[index++];
            if(eye.Center!=b.Center||eye.Radius!=b.Radius||eye.Strength!=b.Strength)return false;
        }
        return true;
    }
}

sealed class SakiRedEye
{
    internal readonly PointF Center;
    internal readonly float Radius,Strength;
    internal SakiRedEye(PointF center,float radius,float strength){Center=center;Radius=radius;Strength=strength;}
}

sealed class SakiSpot
{
    internal readonly PointF Target,Source;
    internal readonly float Radius,Feather;
    internal readonly bool Heal;
    internal readonly PointF[] Trail;
    internal const int MaxTrail=8192;
    static readonly PointF[] none=new PointF[0];
    internal SakiSpot(PointF target,PointF source,float radius,float feather,bool heal=false,PointF[] trail=null)
    {
        Target=target;Source=source;Radius=radius;Feather=feather;Heal=heal;Trail=trail??none;
    }
    internal bool Same(SakiSpot b)
    {
        return Target==b.Target&&Source==b.Source&&Radius==b.Radius&&Feather==b.Feather&&
            Heal==b.Heal&&SakiHistoryState.Equal(Trail,b.Trail);
    }
    static float Clamp(float v){return Math.Max(0,Math.Min(1,v));}
    internal SakiSpot Move(PointF target,PointF source)
    {
        PointF[] points=Trail;
        if(target!=Target&&points.Length>0){
            float left=Target.X,right=Target.X,top=Target.Y,bottom=Target.Y;
            foreach(PointF p in Trail){
                left=Math.Min(left,p.X);right=Math.Max(right,p.X);
                top=Math.Min(top,p.Y);bottom=Math.Max(bottom,p.Y);
            }
            float dx=Math.Max(-left,Math.Min(1-right,target.X-Target.X));
            float dy=Math.Max(-top,Math.Min(1-bottom,target.Y-Target.Y));
            target=new PointF(Clamp(Target.X+dx),Clamp(Target.Y+dy));
            points=Array.ConvertAll(Trail,p=>new PointF(Clamp(p.X+dx),Clamp(p.Y+dy)));
        }
        return new SakiSpot(target,source,Radius,Feather,Heal,points);
    }
}

struct SakiMaskTone
{
    internal readonly float Exposure,Contrast,Saturation,Temperature,Clarity,Feather;
    internal SakiMaskTone(float exposure,float contrast,float saturation,float temperature,float clarity,float feather)
    {
        Exposure=exposure;Contrast=contrast;Saturation=saturation;
        Temperature=temperature;Clarity=clarity;Feather=feather;
    }
    internal bool Neutral{get{return Exposure==0&&Contrast==0&&Saturation==0&&Temperature==0&&Clarity==0;}}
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
    internal readonly bool Inverted;
    internal readonly float Opacity;
    internal SakiMask(PointF start,PointF end,bool radial,SakiMaskTone tone,bool inverted=false,float opacity=1)
    {Start=start;End=end;Radial=radial;Tone=tone;Inverted=inverted;Opacity=opacity;}
}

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
        internal byte[] Bytes{get{return data;}}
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
        if(recipe==null||!(initial?HasInitial(recipe):HasFinal(recipe)))return;
        BitmapData data=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{var p=new BitmapPixels(data,bitmap.Width,bitmap.Height);Apply(p,recipe,initial);p.Write(data);}finally{bitmap.UnlockBits(data);}
    }
    static bool HasInitial(SakiRetouchRecipe r){return r.RedScale!=0||r.BlueScale!=0||r.Defringe!=0||r.Red!=1||r.Green!=1||r.Blue!=1||r.Spots.Count!=0||r.Eyes.Count!=0;}
    static bool HasFinal(SakiRetouchRecipe r)
    {return r.Masks.Count!=0||!r.Brush.Empty||!r.Sky.Tone.Neutral||r.Blur.Aperture>0||r.BlurPreview!=null||r.SkyPreview!=null;}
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
            foreach(SakiSpot s in r.Spots)ApplySpot(p,s);
            foreach(SakiRedEye eye in r.Eyes)CorrectEye(p,eye);
        }else{
            bool lens=r.Blur.Aperture>0||r.BlurPreview!=null;
            bool sky=!r.Sky.Tone.Neutral||r.SkyPreview!=null||(lens&&r.Blur.Area==SakiBlurArea.Sky);
            byte[] skyMap=sky?SelectSky(p,r):null;
            if(r.SkyPreview!=null)r.SkyPreview(skyMap);
            foreach(SakiMask mask in r.Masks)ApplyMask(p,mask);
            if(!r.Brush.Empty)ApplyBrush(p,r.Brush);
            if(!r.Sky.Tone.Neutral)ApplySky(p,skyMap,r.Sky.Tone);
            if(lens)Defocus(p,r,skyMap);
        }
    }
    static void CorrectEye(Pixels p,SakiRedEye eye)
    {
        if(eye.Strength<=0)return;
        double cx=eye.Center.X*(p.W-1),cy=eye.Center.Y*(p.H-1),radius=Math.Max(1,eye.Radius*Math.Min(p.W,p.H));
        int left=Math.Max(0,(int)Math.Floor(cx-radius)),right=Math.Min(p.W-1,(int)Math.Ceiling(cx+radius));
        int top=Math.Max(0,(int)Math.Floor(cy-radius)),bottom=Math.Min(p.H-1,(int)Math.Ceiling(cy+radius));
        for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
            if(!p.Visible(x,y))continue;
            double dx=(x-cx)/radius,dy=(y-cy)/radius,d=Math.Sqrt(dx*dx+dy*dy);
            if(d>=1)continue;
            float r=p.Get(x,y,0),g=p.Get(x,y,1),b=p.Get(x,y,2);
            float neutral=Math.Max(g,b),excess=r-neutral;
            if(excess<=.025f)continue;
            float weight=eye.Strength*Smooth((1-d)/.25)*Smooth((excess-.025)/.20)*Smooth((r/(neutral+.025)-1.20)/.65);
            p.Put(x,y,0,r-excess*weight);
        }
    }
    static void ScaleChannel(Pixels p,int c,float scale,float[] channel)
    {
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
    internal static PointF Nearby(Bitmap photo,PointF target,float size,PointF? strokeEnd=null)
    {
        int w=photo.Width-1,h=photo.Height-1;
        if(w<2||h<2)return target;
        double tx=target.X*w,ty=target.Y*h,r=Math.Max(1,size*Math.Min(w+1,h+1));
        double best=double.PositiveInfinity;
        var source=target;
        double heading=strokeEnd.HasValue?Math.Atan2((strokeEnd.Value.Y-target.Y)*h,(strokeEnd.Value.X-target.X)*w):0;
        for(int ring=0;ring<3;ring++)for(int dir=0;dir<16;dir++){
            double angle=(dir+ring*.5)*Math.PI/8;
            if(strokeEnd.HasValue&&Math.Abs(Math.Cos(angle-heading))>.5)continue;
            double dist=(2.12+ring*.66)*r;
            double x=tx+dist*Math.Cos(angle),y=ty+dist*Math.Sin(angle);
            if(x<r||x>w-r||y<r||y>h-r)continue;
            double score=ring*8;
            for(int i=0;i<16;i++){
                double dx=r*Math.Cos(i*Math.PI/8),dy=r*Math.Sin(i*Math.PI/8);
                var dest=SampleColor(photo,tx+dx,ty+dy);
                var edge=SampleColor(photo,x+dx,y+dy);
                var core=SampleColor(photo,x+dx*.47,y+dy*.47);
                score+=ColorCost(dest,edge)+.36*ColorCost(dest,core);
                if(score>=best)break;
            }
            if(score>=best)continue;
            score+=2*ColorCost(SampleColor(photo,x,y),SampleColor(photo,tx+r,ty));
            if(score<best){best=score;source=new PointF((float)(x/w),(float)(y/h));}
        }
        if(double.IsInfinity(best)){
            if(strokeEnd.HasValue)return Nearby(photo,target,size);
            if(w>=h)source.X=target.X<.5f?.8f:.2f;
            else source.Y=target.Y<.5f?.8f:.2f;
        }
        return source;
    }
    static Color SampleColor(Bitmap photo,double x,double y)
    {
        return photo.GetPixel(Math.Max(0,Math.Min(photo.Width-1,(int)Math.Round(x))),
            Math.Max(0,Math.Min(photo.Height-1,(int)Math.Round(y))));
    }
    static double ColorCost(Color a,Color b)
    {
        if(b.A<15)return 1e6;
        double r=a.R-b.R,g=a.G-b.G,d=a.B-b.B;
        return .30*r*r+.55*g*g+.15*d*d;
    }
    static void ApplySpot(Pixels pixels,SakiSpot spot)
    {
        CloneSpot(pixels,spot);
        if(!spot.Heal)return;
        float mx=pixels.W-1,my=pixels.H-1;
        float radius=spot.Radius*Math.Min(pixels.W,pixels.H);
        float rx=Math.Min(.49f,radius/Math.Max(1,mx)),ry=Math.Min(.49f,radius/Math.Max(1,my));
        foreach(var target in spot.Trail){
            float sx=Math.Max(rx,Math.Min(1-rx,spot.Source.X+target.X-spot.Target.X));
            float sy=Math.Max(ry,Math.Min(1-ry,spot.Source.Y+target.Y-spot.Target.Y));
            CloneSpot(pixels,new SakiSpot(target,new PointF(sx,sy),spot.Radius,spot.Feather,true));
        }
    }
    sealed class HealingBoundary
    {
        const int Bands=4,Samples=32;
        readonly double[] coefficients=new double[3*(1+2*Bands)];
        internal HealingBoundary(Pixels p,double tx,double ty,double sx,double sy,double radius)
        {
            double[] delta=new double[3];
            for(int i=0;i<Samples;i++){
                double angle=i*2*Math.PI/Samples;
                double dx=radius*Math.Cos(angle),dy=radius*Math.Sin(angle);
                for(int c=0;c<3;c++){
                    delta[c]=(p.Sample(tx+dx,ty+dy,c)-p.Sample(sx+dx,sy+dy,c))/Samples;
                    coefficients[c]+=delta[c];
                }
                for(int k=0;k<Bands;k++){
                    double x=2*Math.Cos((k+1)*angle),y=2*Math.Sin((k+1)*angle);
                    for(int c=0;c<3;c++){
                        coefficients[3+6*k+c]+=x*delta[c];
                        coefficients[6+6*k+c]+=y*delta[c];
                    }
                }
            }
        }
        internal void Correct(float[] patch,int offset,double u,double v)
        {
            double red=coefficients[0],green=coefficients[1],blue=coefficients[2];
            double x=u,y=v;
            for(int k=0;k<Bands;k++){
                int i=k*6+3;
                red+=x*coefficients[i]+y*coefficients[i+3];
                green+=x*coefficients[i+1]+y*coefficients[i+4];
                blue+=x*coefficients[i+2]+y*coefficients[i+5];
                double xx=x*u-y*v;y=x*v+y*u;x=xx;
            }
            patch[offset]+=(float)red;patch[offset+1]+=(float)green;patch[offset+2]+=(float)blue;
        }
    }

    static void CloneSpot(Pixels p,SakiSpot spot)
    {
        double tx=spot.Target.X*(p.W-1),ty=spot.Target.Y*(p.H-1),sx=spot.Source.X*(p.W-1),sy=spot.Source.Y*(p.H-1);
        double radius=Math.Max(1,spot.Radius*Math.Min(p.W,p.H));
        int l=Math.Max(0,(int)Math.Floor(tx-radius)),t=Math.Max(0,(int)Math.Floor(ty-radius)),r=Math.Min(p.W-1,(int)Math.Ceiling(tx+radius)),b=Math.Min(p.H-1,(int)Math.Ceiling(ty+radius));
        int width=r-l+1,height=b-t+1;
        float[] patch=new float[checked(width*height*3)];
        for(int y=t;y<=b;y++)for(int x=l;x<=r;x++)for(int c=0;c<3;c++)patch[((y-t)*width+x-l)*3+c]=p.Sample(sx+x-tx,sy+y-ty,c);
        double feather=Math.Max(.01,spot.Feather);
        var boundary=spot.Heal?new HealingBoundary(p,tx,ty,sx,sy,radius):null;
        for(int y=t;y<=b;y++)for(int x=l;x<=r;x++){
            double dx=x-tx,dy=y-ty,d=Math.Sqrt(dx*dx+dy*dy)/radius;
            if(d>=1)continue;
            int offset=((y-t)*width+x-l)*3;
            if(boundary!=null){
                if(!p.Visible(x,y)||!p.Visible(Math.Min(p.W-1,Math.Max(0,(int)Math.Round(sx+dx))),
                    Math.Min(p.H-1,Math.Max(0,(int)Math.Round(sy+dy)))))continue;
                boundary.Correct(patch,offset,dx/radius,dy/radius);
            }
            float a=Smooth((1-d)/feather);
            for(int c=0;c<3;c++){float old=p.Get(x,y,c);p.Put(x,y,c,old+(patch[offset+c]-old)*a);}
        }
    }
    internal sealed class MaskField
    {
        readonly SakiMask mask;
        readonly double ax,ay,dx,dy,length2;
        internal readonly Rectangle Region;
        internal MaskField(SakiMask m,int w,int h)
        {
            mask=m;ax=m.Start.X*(w-1);ay=m.Start.Y*(h-1);
            dx=(m.End.X-m.Start.X)*(w-1);dy=(m.End.Y-m.Start.Y)*(h-1);length2=dx*dx+dy*dy;
            if(length2<1e-6){Region=Rectangle.Empty;return;}
            Region=new Rectangle(0,0,w,h);
            if(m.Radial&&!m.Inverted){
                double radius=Math.Sqrt(length2);
                Region=Rectangle.FromLTRB(Math.Max(0,(int)Math.Floor(ax-radius)),Math.Max(0,(int)Math.Floor(ay-radius)),
                    Math.Min(w,(int)Math.Ceiling(ax+radius)+1),Math.Min(h,(int)Math.Ceiling(ay+radius)+1));
            }
        }
        internal float At(int x,int y)
        {
            if(length2<1e-6)return 0;
            double u=x-ax,v=y-ay;
            float a=mask.Radial?Smooth((1-Math.Sqrt((u*u+v*v)/length2))/Math.Max(.01,mask.Feather)):1-Smooth((u*dx+v*dy)/length2);
            return mask.Opacity*(mask.Inverted?1-a:a);
        }
    }
    static void ApplyMask(Pixels p,SakiMask m)
    {
        if(m.Tone.Neutral||m.Opacity==0)return;
        var field=new MaskField(m,p.W,p.H);
        var paint=new LocalPaint(p,m.Tone);
        Rectangle bounds=field.Region;
        System.Threading.Tasks.Parallel.For(bounds.Top,bounds.Bottom,SakiRawEngine.Options(),delegate(int y){
            for(int x=bounds.Left;x<bounds.Right;x++)paint.Apply(x,y,field.At(x,y));
        });
    }

    static void Refine(Pixels p,byte[] map,SakiBrushMask strokes)
    {
        if(strokes.Empty&&!strokes.Inverted)return;
        int rows=Math.Min(p.H,Math.Max(1,Math.Min(96,1048576/p.W)));
        var brush=new SakiBrushCoverage(p.W,p.H,rows);
        for(int top=0;top<p.H;top+=rows){
            int bottom=Math.Min(p.H,top+rows);
            brush.Rasterize(strokes,top,bottom,map);
            for(int i=0;i<(bottom-top)*p.W;i++)map[top*p.W+i]=SakiRawFrame.Byte(brush.Mask[i]);
        }
    }
    static float SkyScore(Pixels p,int x,int y,float sensitivity)
    {
        if(!p.Visible(x,y))return 0;
        float r=p.Get(x,y,0),g=p.Get(x,y,1),b=p.Get(x,y,2);
        float light=SakiRawFrame.Luma(r,g,b);
        float chroma=Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b));
        double blue=Math.Min(b-r,(b-g)*1.7+.035);
        double clear=Smooth((blue-.065+.09*sensitivity)/.14)*Smooth((b-.24+.15*sensitivity)/.32);
        double cloud=Smooth((light-.72+.36*sensitivity)/.21)*(1-Smooth((chroma-.12-.1*sensitivity)/.19));
        double sunset=Smooth((r-.83+.23*sensitivity)/.2)*Smooth((g-.45+.2*sensitivity)/.23)*
            Smooth((g-b)/.12)*Smooth((r-g)/.16);
        double height=(double)y/Math.Max(1,p.H-1);
        return (float)(Math.Max(clear,Math.Max(cloud,sunset))*(1-Smooth((height-.57-.21*sensitivity)/.21)));
    }
    sealed class ColorSelection
    {
        readonly Pixels photo;
        readonly int w,h;
        readonly int[] colors;
        readonly float scaleX,scaleY;
        readonly byte[] mask;
        static int Pixel(Pixels p,int x,int y)
        {
            if(!p.Visible(x,y))return -1;
            return (SakiRawFrame.Byte(p.Get(x,y,0))<<16)|(SakiRawFrame.Byte(p.Get(x,y,1))<<8)|SakiRawFrame.Byte(p.Get(x,y,2));
        }
        static float Difference(int a,int b)
        {
            if(a<0||b<0)return 100000;
            int dr=(a>>16)-(b>>16),dg=((a>>8)&255)-((b>>8)&255),db=(a&255)-(b&255);
            return .30f*dr*dr+.52f*dg*dg+.18f*db*db;
        }
        internal ColorSelection(Pixels pixels)
        {
            photo=pixels;
            double scale=Math.Min(1,1000.0/Math.Max(photo.W,photo.H));
            w=Math.Max(1,(int)Math.Round(photo.W*scale));h=Math.Max(1,(int)Math.Round(photo.H*scale));
            scaleX=(w-1f)/Math.Max(1,photo.W-1);scaleY=(h-1f)/Math.Max(1,photo.H-1);
            colors=new int[w*h];mask=new byte[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                colors[y*w+x]=Pixel(photo,scaleX==0?0:(int)Math.Round(x/scaleX),scaleY==0?0:(int)Math.Round(y/scaleY));
        }
        int Index(PointF p){return (int)Math.Round(p.Y*(h-1))*w+(int)Math.Round(p.X*(w-1));}
        internal byte[] Pick(SakiWand wand)
        {
            if(wand.Seeds.Count==0)return new byte[checked(photo.W*photo.H)];
            var region=new byte[w*h];
            var queue=wand.Contiguous?new int[w*h]:null;
            float outer=wand.Tolerance*(1.5f+.0105f*wand.Tolerance);
            outer=outer*outer+.5f;
            foreach(var seed in wand.Seeds){
                int start=Index(seed.Point),refColor=colors[start];if(refColor<0)continue;
                // aislop-ignore-next-line ai-slop/csharp-index-loop -- Keep the color and region pixel arrays aligned by index.
                for(int i=0;i<colors.Length;i++){
                    float d=Difference(refColor,colors[i]);
                    region[i]=d>=outer?(byte)0:d<outer*.65f?(byte)255:SakiRawFrame.Byte(Smooth((outer-d)/(.35f*outer)));
                }
                if(wand.Contiguous)Flood(region,queue,start,seed.Subtract);
                else for(int i=0;i<region.Length;i++)Combine(i,region[i],seed.Subtract);
            }
            return Enlarge();
        }
        void Combine(int i,byte amount,bool subtract)
        {mask[i]=subtract?(byte)Math.Min(mask[i],255-amount):Math.Max(mask[i],amount);}
        void Flood(byte[] region,int[] queue,int start,bool subtract)
        {
            int count=0;Visit(region,queue,start,subtract,ref count);
            for(int j=0;j<count;j++){
                int i=queue[j],x=i%w;
                if(x>0)Visit(region,queue,i-1,subtract,ref count);
                if(x<w-1)Visit(region,queue,i+1,subtract,ref count);
                if(i>=w)Visit(region,queue,i-w,subtract,ref count);
                if(i<region.Length-w)Visit(region,queue,i+w,subtract,ref count);
            }
        }
        void Visit(byte[] region,int[] queue,int i,bool subtract,ref int count)
        {
            byte amount=region[i];if(amount==0)return;
            region[i]=0;Combine(i,amount,subtract);if(amount>=24)queue[count++]=i;
        }

        internal byte[] Background(SakiWand pick)
        {
            int n=w*h;
            var across=new float[n];var down=new float[n];
            float scale=1/(3f+pick.Tolerance*.22f);
            for(int i=0;i<n;i++){
                if(i%w>0)across[i]=1+scale*Difference(colors[i],colors[i-1]);
                if(i>=w)down[i]=1+scale*Difference(colors[i],colors[i-w]);
            }
            var subject=new float[n];var outside=new float[n];
            float bias=Math.Max(2,Math.Min(w,h)*.12f);
            for(int i=0;i<n;i++){
                int x=i%w;
                subject[i]=1e12f;
                outside[i]=x==0||x==w-1||i<w||i>=n-w?bias:1e12f;
            }
            if(!pick.Seeds.Exists(s=>!s.Subtract))subject[h/2*w+w/2]=0;
            foreach(var s in pick.Seeds){
                int i=Index(s.Point);subject[i]=s.Subtract?1e12f:0;outside[i]=s.Subtract?0:1e12f;
            }
            Spread(subject,across,down);Spread(outside,across,down);
            float tilt=(25-pick.Tolerance)*.007f;
            for(int i=0;i<n;i++){
                float fg=subject[i],bg=outside[i];
                float relative=(fg-bg)/(1+fg+bg);
                mask[i]=colors[i]<0?(byte)0:SakiRawFrame.Byte(Smooth(.5+(relative+tilt)*5));
            }
            return Enlarge();
        }
        void Spread(float[] cost,float[] across,float[] down)
        {
            for(int pass=0;pass<3;pass++){
                bool changed=false;
                for(int i=0;i<cost.Length;i++){
                    float a=cost[i];
                    if(i%w!=0)a=Math.Min(a,cost[i-1]+across[i]);
                    if(i>=w)a=Math.Min(a,cost[i-w]+down[i]);
                    if(a<cost[i]){cost[i]=a;changed=true;}
                }
                for(int i=cost.Length-1;i>=0;i--){
                    float a=cost[i];
                    if(i%w!=w-1)a=Math.Min(a,cost[i+1]+across[i+1]);
                    if(i+w<cost.Length)a=Math.Min(a,cost[i+w]+down[i+w]);
                    if(a<cost[i]){cost[i]=a;changed=true;}
                }
                if(!changed)break;
            }
        }
        byte[] Enlarge()
        {
            if(w==photo.W&&h==photo.H)return mask;
            byte[] result=new byte[checked(photo.W*photo.H)];
            System.Threading.Tasks.Parallel.For(0,photo.H,SakiRawEngine.Options(),delegate(int y){
                float fy=y*scaleY;int top=Math.Min(h-1,(int)fy),bottom=Math.Min(h-1,top+1);fy-=top;
                for(int x=0;x<photo.W;x++){
                    float fx=x*scaleX;int left=Math.Min(w-1,(int)fx),right=Math.Min(w-1,left+1);fx-=left;
                    int a=top*w+left,b=top*w+right,c=bottom*w+left,d=bottom*w+right;
                    int k=y*photo.W+x;
                    if(mask[a]==mask[b]&&mask[a]==mask[c]&&mask[a]==mask[d]){result[k]=mask[a];continue;}
                    int p=Pixel(photo,x,y);if(p<0)continue;
                    double wa=(1-fx)*(1-fy)/(80+Difference(colors[a],p)),wb=fx*(1-fy)/(80+Difference(colors[b],p));
                    double wc=(1-fx)*fy/(80+Difference(colors[c],p)),wd=fx*fy/(80+Difference(colors[d],p));
                    result[k]=(byte)Math.Round((wa*mask[a]+wb*mask[b]+wc*mask[c]+wd*mask[d])/(wa+wb+wc+wd));
                }
            });
            return result;
        }
    }

    static byte[] SelectSky(Pixels p,SakiRetouchRecipe recipe)
    {
        if(recipe.SkyPick.Seeds.Count>0){
            var picked=new ColorSelection(p).Pick(recipe.SkyPick);
            Refine(p,picked,recipe.Sky);return picked;
        }
        int step=Math.Max(1,(Math.Max(p.W,p.H)+767)/768);
        int w=(p.W+step-1)/step,h=(p.H+step-1)/step;
        var cells=new byte[w*h];var queue=new Queue<int>();
        float sensitivity=recipe.SkySensitivity;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int i=y*w+x;
            float score=SkyScore(p,Math.Min(p.W-1,x*step+step/2),Math.Min(p.H-1,y*step+step/2),sensitivity);
            if(score<.18f)continue;
            if((y==0||((x==0||x==w-1)&&y<h/8))&&score>=.42f){cells[i]=2;queue.Enqueue(i);}
            else cells[i]=1;
        }
        while(queue.Count>0){
            int i=queue.Dequeue(),x=i%w;
            if(x>0)Reach(cells,queue,i-1);
            if(x+1<w)Reach(cells,queue,i+1);
            if(i>=w)Reach(cells,queue,i-w);
            if(i+w<cells.Length)Reach(cells,queue,i+w);
        }
        var map=new byte[checked(p.W*p.H)];
        System.Threading.Tasks.Parallel.For(0,p.H,SakiRawEngine.Options(),delegate(int y){
            int row=y/step*w;
            for(int x=0;x<p.W;x++){
                int gx=x/step,i=row+gx;
                if(cells[i]!=2&&(step==1||!TouchesSky(cells,i,gx,w)))continue;
                map[y*p.W+x]=SakiRawFrame.Byte(Smooth((SkyScore(p,x,y,sensitivity)-.12)/.7));
            }
        });
        Refine(p,map,recipe.Sky);
        return map;
    }
    static bool TouchesSky(byte[] cells,int i,int x,int w)
    {
        return (x>0&&cells[i-1]==2)||(x+1<w&&cells[i+1]==2)||
            (i>=w&&cells[i-w]==2)||(i+w<cells.Length&&cells[i+w]==2);
    }
    static void Reach(byte[] cells,Queue<int> queue,int i)
    {if(cells[i]==1){cells[i]=2;queue.Enqueue(i);}}
    static void ApplySky(Pixels p,byte[] map,SakiMaskTone tone)
    {
        var paint=new LocalPaint(p,tone);
        System.Threading.Tasks.Parallel.For(0,p.H,SakiRawEngine.Options(),delegate(int y){
            for(int x=0;x<p.W;x++)paint.Apply(x,y,map[y*p.W+x]/255f);
        });
    }
    internal sealed class SelectionCache
    {
        int width,height;
        SakiWand sample;
        SakiBlurArea area;
        byte[] selection;
        internal byte[] Find(int w,int h,SakiLensBlur blur,SakiWand current,Func<byte[]> select)
        {
            if(selection==null||width!=w||height!=h||area!=blur.Area||!sample.Same(current)){
                selection=select();width=w;height=h;area=blur.Area;sample=current.Copy();
            }
            return blur.Corrections.Empty&&!blur.Corrections.Inverted?selection:(byte[])selection.Clone();
        }
    }
    static void Defocus(Pixels p,SakiRetouchRecipe recipe,byte[] sky)
    {
        var blur=recipe.Blur;
        byte[] map;
        if(blur.Area==SakiBlurArea.Sky)map=recipe.SkyPreview==null?sky:(byte[])sky.Clone();
        else if(blur.Area==SakiBlurArea.Subject||blur.Area==SakiBlurArea.Color){
            bool subject=blur.Area==SakiBlurArea.Subject;
            var pick=subject?blur.SubjectPick:blur.ColorPick;
            Func<byte[]> select=delegate{
                var colors=new ColorSelection(p);return subject?colors.Background(pick):colors.Pick(pick);
            };
            map=recipe.Selection==null?select():recipe.Selection.Find(p.W,p.H,blur,pick,select);
        }
        else map=new byte[checked(p.W*p.H)];
        if(blur.Area==SakiBlurArea.Background){
            double cx=blur.Center.X*(p.W-1),cy=blur.Center.Y*(p.H-1);
            double radius=blur.Radius*Math.Min(p.W,p.H),fade=Math.Max(1,radius*blur.Feather);
            for(int y=0;y<p.H;y++)for(int x=0;x<p.W;x++){
                double dx=x-cx,dy=y-cy;
                map[y*p.W+x]=SakiRawFrame.Byte(Smooth((Math.Sqrt(dx*dx+dy*dy)-radius)/fade));
            }
        }
        Refine(p,map,blur.Corrections);
        if(recipe.BlurPreview!=null)recipe.BlurPreview(map);
        if(blur.Aperture>0)new ApertureDisc(p,map,blur).Run();
    }
    sealed class ApertureDisc
    {
        readonly Pixels image;
        readonly byte[] mask;
        readonly int step,width,height,radius;
        readonly bool manual;
        readonly int[] chords;
        readonly double[][] rows;
        readonly float strength;
        int loaded;
        readonly float boost;
        readonly byte[] bytes;
        static readonly float[] decode=MakeDecode();
        static readonly byte[] encode=MakeEncode();
        static float[] MakeDecode()
        {
            var table=new float[256];
            for(int i=0;i<256;i++)table[i]=SakiRawBaseDevelopment.Linear(i/255f);
            return table;
        }
        static byte[] MakeEncode()
        {
            var table=new byte[65536];
            for(int i=0;i<65536;i++)table[i]=SakiRawFrame.Byte(SakiRawBaseDevelopment.Display(i/65535f));
            return table;
        }
        internal ApertureDisc(Pixels input,byte[] weights,SakiLensBlur blur)
        {
            image=input;mask=weights;
            manual=blur.Area==SakiBlurArea.Paint;
            var rgba=input as BitmapPixels;
            if(rgba!=null&&blur.Camera.Enabled)bytes=rgba.Bytes;
            var lens=blur.Camera;
            double pixels=lens.Radius(input.W,input.H,blur.Aperture);
            strength=(float)Math.Min(1,pixels);
            boost=lens.Enabled?lens.Highlights*.32f:0;
            step=Math.Max(1,(int)Math.Ceiling(pixels/(lens.Enabled?32:12)));
            width=(input.W+step-1)/step;height=(input.H+step-1)/step;
            radius=Math.Max(1,(int)Math.Round(pixels/step));
            chords=new int[radius+1];
            int blades=lens.Enabled?lens.Blades:0;
            for(int y=0;y<=radius;y++)chords[y]=Chord(radius,y,blades);
            rows=new double[2*radius+1][];
            // aislop-ignore-next-line ai-slop/csharp-index-loop -- Allocate an independent row buffer for each array slot.
            for(int i=0;i<rows.Length;i++)rows[i]=new double[checked((width+1)*4)];
        }
        static int Chord(int r,int y,int blades)
        {
            if(blades==0)return (int)Math.Floor(Math.Sqrt((double)r*r-(double)y*y));
            double span=r,apothem=r*Math.Cos(Math.PI/blades);
            for(int i=0;i<blades;i++){
                double a=Math.PI/2+(i*2+1)*Math.PI/blades,dx=Math.Cos(a);
                if(dx>1e-8)span=Math.Min(span,(apothem-y*Math.Sin(a))/dx);
            }
            return Math.Max(0,(int)Math.Floor(span+1e-6));
        }
        void ReadRow(int y)
        {
            double[] sum=rows[y%rows.Length];
            Array.Clear(sum,0,sum.Length);
            int end=Math.Min(image.H,(y+1)*step);
            for(int v=y*step;v<end;v++)for(int u=0;u<image.W;u++){
                int w=manual?255:mask[v*image.W+u];
                if(w==0||!image.Visible(u,v))continue;
                int i=4*(u/step+1);
                float red,green,blue;
                if(bytes!=null){
                    int k=(v*image.W+u)*4;
                    red=decode[bytes[k+2]];green=decode[bytes[k+1]];blue=decode[bytes[k]];
                }else{
                    red=SakiRawBaseDevelopment.Linear(image.Get(u,v,0));
                    green=SakiRawBaseDevelopment.Linear(image.Get(u,v,1));
                    blue=SakiRawBaseDevelopment.Linear(image.Get(u,v,2));
                }
                double weight=boost==0?w:w*(1+boost*Smooth((Math.Max(red,Math.Max(green,blue))-.64)/.36));
                sum[i]+=weight*red;sum[i+1]+=weight*green;sum[i+2]+=weight*blue;
                sum[i+3]+=weight;
            }
            for(int i=4;i<sum.Length;i++)sum[i]+=sum[i-4];
        }
        void DiscRow(int y,double[] output)
        {
            while(loaded<=Math.Min(height-1,y+radius))ReadRow(loaded++);
            Array.Clear(output,0,output.Length);
            for(int k=Math.Max(0,y-radius);k<=Math.Min(height-1,y+radius);k++){
                double[] row=rows[k%rows.Length];int span=chords[Math.Abs(k-y)];
                for(int x=0,i=0;x<width;x++,i+=4){
                    int start=x<span?0:(x-span)*4,end=x+span>=width?width*4:(x+span+1)*4;
                    output[i]+=row[end]-row[start];
                    output[i+1]+=row[end+1]-row[start+1];
                    output[i+2]+=row[end+2]-row[start+2];
                    output[i+3]+=row[end+3]-row[start+3];
                }
            }
        }
        internal void Run()
        {
            double[] a=new double[width*4],b=new double[width*4];
            int outY=0;
            for(int y=0;y<height;y++){
                DiscRow(y,b);
                if(bytes!=null&&step==1){BlendBytes(y,b);continue;}
                double cy=y*step+(step-1)*.5;
                int last=y==height-1?image.H-1:Math.Min(image.H-1,(int)cy);
                while(outY<=last){
                    double t=y==0?1:Math.Min(1,Math.Max(0,1+(outY-cy)/step));
                    BlendRow(outY++,a,b,t);
                }
                var swap=a;a=b;b=swap;
            }
        }
        void BlendBytes(int y,double[] row)
        {
            int start=y*width;
            for(int x=0,i=0;x<width;x++,i+=4){
                int offset=(start+x)*4,weight=mask[start+x];
                if(weight==0||bytes[offset+3]==0||row[i+3]<.0001)continue;
                double mix=weight*strength/255,scale=mix/row[i+3];
                for(int c=0;c<3;c++){
                    int channel=offset+2-c;
                    double value=decode[bytes[channel]]*(1-mix)+row[i+c]*scale;
                    int k=(int)(65535*value+.5);
                    bytes[channel]=encode[k<0?0:k>65535?65535:k];
                }
            }
        }
        void BlendRow(int y,double[] a,double[] b,double t)
        {
            for(int x=0;x<image.W;x++){
                int weight=mask[y*image.W+x];
                if(weight==0||!image.Visible(x,y))continue;
                double u=Math.Max(0,(x+.5)/step-.5);
                int l=(int)u,r=Math.Min(l+1,width-1);u-=l;l*=4;r*=4;
                double total=Mix(a,b,l+3,r+3,u,t);
                if(total<.0001)continue;
                double alpha=weight*strength/255;
                for(int c=0;c<3;c++){
                    float focused=SakiRawBaseDevelopment.Linear(image.Get(x,y,c));
                    double blurred=Mix(a,b,l+c,r+c,u,t)/total;
                    image.Put(x,y,c,SakiRawBaseDevelopment.Display((float)(focused+(blurred-focused)*alpha)));
                }
            }
        }
        static double Mix(double[] a,double[] b,int i,int j,double x,double y)
        {return ((1-x)*a[i]+x*a[j])*(1-y)+((1-x)*b[i]+x*b[j])*y;}
    }
    sealed class LocalPaint
    {
        readonly Pixels p;
        readonly SakiMaskTone tone;
        readonly double contrast,sat;
        readonly float[] exp;
        readonly LocalLuma blur;
        internal LocalPaint(Pixels pixels,SakiMaskTone settings)
        {
            p=pixels;tone=settings;contrast=Math.Pow(2,tone.Contrast);sat=1+tone.Saturation;
            exp=GainTable((float)Math.Pow(2,tone.Exposure));
            blur=tone.Clarity==0?null:new LocalLuma(p);
        }
        internal void Apply(int x,int y,float a)
        {
            if(a<=0||!p.Visible(x,y))return;
            float r=p.Get(x,y,0),g=p.Get(x,y,1),b=p.Get(x,y,2);
            double rr=(Lookup(exp,r)-.5)*contrast+.5,gg=(Lookup(exp,g)-.5)*contrast+.5,bb=(Lookup(exp,b)-.5)*contrast+.5;
            double l=.2126*rr+.7152*gg+.0722*bb;
            double clarity=blur==null?0:Math.Max(-.25,Math.Min(.25,(SakiRawFrame.Luma(r,g,b)-blur.At(x,y))*tone.Clarity*.9));
            rr=l+(rr-l)*sat+tone.Temperature*.12+clarity;gg=l+(gg-l)*sat+clarity;bb=l+(bb-l)*sat-tone.Temperature*.12+clarity;
            p.Put(x,y,0,r+(SakiRawFrame.Clip(rr)-r)*a);p.Put(x,y,1,g+(SakiRawFrame.Clip(gg)-g)*a);p.Put(x,y,2,b+(SakiRawFrame.Clip(bb)-b)*a);
        }
    }
    static void ApplyBrush(Pixels p,SakiBrushMask brush)
    {
        var tone=brush.Tone;
        if(tone.Neutral)return;
        var paint=new LocalPaint(p,tone);
        int rows=Math.Min(p.H,Math.Max(1,Math.Min(96,1048576/p.W)));
        var mask=new SakiBrushCoverage(p.W,p.H,rows);
        for(int start=0;start<p.H;start+=rows){
            int end=Math.Min(p.H,start+rows);
            if(!mask.Rasterize(brush,start,end))continue;
            for(int y=start;y<end;y++){
                int offset=(y-start)*p.W;
                for(int x=0;x<p.W;x++){
                    float weight=mask.Mask[offset+x];
                    if(weight>0)paint.Apply(x,y,weight);
                }
            }
        }
    }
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

sealed class SakiBrushStroke
{
    internal readonly PointF[] Points;
    internal readonly float Radius,Feather,Opacity;
    internal readonly bool Erase;
    internal SakiBrushStroke(PointF[] points,float radius,float feather,float opacity,bool erase)
    {Points=points;Radius=radius;Feather=feather;Opacity=opacity;Erase=erase;}
    internal bool Same(SakiBrushStroke other)
    {
        return Object.ReferenceEquals(this,other)||(Radius==other.Radius&&Feather==other.Feather&&
            Opacity==other.Opacity&&Erase==other.Erase&&SakiHistoryState.Equal(Points,other.Points));
    }
}

sealed class SakiBrushMask
{
    internal const int MaxStrokes=10000,MaxPoints=500000;
    internal readonly List<SakiBrushStroke> Strokes=new List<SakiBrushStroke>();
    internal SakiMaskTone Tone=new SakiMaskTone(.5f,0,0,0,0,0);
    internal bool Inverted;
    internal bool Empty{get{return Strokes.Count==0;}}
    internal SakiBrushMask Copy()
    {
        var copy=new SakiBrushMask{Tone=Tone,Inverted=Inverted};
        copy.Strokes.AddRange(Strokes);return copy;
    }
    internal bool Same(SakiBrushMask other,bool compareEmpty=false)
    {
        if(Strokes.Count!=other.Strokes.Count||Inverted!=other.Inverted)return false;
        if(Empty&&!compareEmpty)return true;
        if(!Tone.Equivalent(other.Tone))return false;
        int i=0;
        foreach(var stroke in Strokes)if(!stroke.Same(other.Strokes[i++]))return false;
        return true;
    }
    internal int PointCount()
    {int count=0;foreach(var s in Strokes)count+=s.Points.Length;return count;}
}

sealed class SakiBrushCoverage
{
    readonly int width,height;
    readonly float[] stroke;
    internal readonly float[] Mask;
    int top,bottom,minX,maxX,minY,maxY;
    float radius,feather;
    internal SakiBrushCoverage(int w,int h,int rows)
    {
        width=w;height=h;
        stroke=new float[checked(w*rows)];Mask=new float[stroke.Length];
    }
    internal bool Rasterize(SakiBrushMask brush,int start,int end,byte[] basis=null)
    {
        top=start;bottom=end;
        int count=(end-start)*width;
        if(basis==null)Array.Clear(Mask,0,count);
        else for(int i=0;i<count;i++)Mask[i]=basis[start*width+i]/255f;
        bool touched=false;
        foreach(var s in brush.Strokes){
            if(s.Points.Length==0||s.Opacity<=0)continue;
            radius=Math.Max(1.05f,s.Radius*Math.Min(width,height));feather=s.Feather;
            minX=width;maxX=-1;minY=bottom;maxY=-1;
            PointF previous=s.Points[0];
            foreach(var p in s.Points){Segment(previous,p);previous=p;}
            if(maxY<minY)continue;
            touched=true;
            for(int y=minY;y<=maxY;y++){
                int offset=(y-top)*width;
                for(int x=minX;x<=maxX;x++){
                    int i=offset+x;
                    if(stroke[i]<=0)continue;
                    float a=stroke[i]*s.Opacity;
                    Mask[i]+=((s.Erase?0f:1f)-Mask[i])*a;
                    stroke[i]=0;
                }
            }
        }
        if(brush.Inverted&&(basis!=null||!brush.Empty)){
            for(int i=0;i<count;i++)Mask[i]=1-Mask[i];
            return true;
        }
        return touched||basis!=null;
    }
    void Segment(PointF a,PointF b)
    {
        double ay=a.Y*(height-1),by=b.Y*(height-1);
        if(Math.Max(ay,by)+radius<top||Math.Min(ay,by)-radius>=bottom)return;
        double ax=a.X*(width-1),bx=b.X*(width-1),dx=bx-ax,dy=by-ay;
        double length=dx*dx+dy*dy,inv=length>0?1/length:0;
        double lo=0,hi=1;
        if(dy!=0){
            double u=(top-radius-ay)/dy,v=(bottom+radius-ay)/dy;
            lo=Math.Max(0,Math.Min(u,v));hi=Math.Min(1,Math.Max(u,v));
        }
        double x1=ax+lo*dx,x2=ax+hi*dx;
        int left=Math.Max(0,(int)Math.Floor(Math.Min(x1,x2)-radius)),right=Math.Min(width-1,(int)Math.Ceiling(Math.Max(x1,x2)+radius));
        int first=Math.Max(top,(int)Math.Floor(Math.Min(ay,by)-radius)),last=Math.Min(bottom-1,(int)Math.Ceiling(Math.Max(ay,by)+radius));
        minX=Math.Min(minX,left);maxX=Math.Max(maxX,right);minY=Math.Min(minY,first);maxY=Math.Max(maxY,last);
        double r2=radius*radius,core=Math.Max(.708,radius*(1.0-feather));
        double falloff=radius>core?1/(radius-core):0;
        for(int y=first;y<=last;y++){
            int offset=(y-top)*width;
            for(int x=left;x<=right;x++){
                int i=offset+x;if(stroke[i]>=1)continue;
                double u=x-ax,v=y-ay,t=Math.Max(0,Math.Min(1,(u*dx+v*dy)*inv));
                u-=dx*t;v-=dy*t;
                double d=u*u+v*v;
                if(d>=r2)continue;
                float amount=d<=core*core?1:(float)((radius-Math.Sqrt(d))*falloff);
                stroke[i]=Math.Max(stroke[i],amount*amount*(3-2*amount));
            }
        }
    }
    internal static Bitmap Overlay(SakiBrushMask mask,Size size)
    {
        int w=size.Width,h=size.Height;
        var coverage=new SakiBrushCoverage(w,h,h);
        coverage.Rasterize(mask,0,h);
        return Overlay(size,delegate(int x,int y){return coverage.Mask[y*w+x];});
    }
    internal static Bitmap Overlay(Size size,Func<int,int,float> weight)
    {
        int w=size.Width,h=size.Height;
        var img=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        try{
            var data=img.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try{
                int[] row=new int[w];
                for(int y=0;y<h;y++){
                    for(int x=0;x<w;x++)row[x]=((int)(weight(x,y)*139)<<24)|0xFF2777;
                    Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*data.Stride),w);
                }
            }finally{img.UnlockBits(data);}
            return img;
        }catch{img.Dispose();throw;}
    }
}

#endregion

#region Retouching and mask controls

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

// The on-disk order stays Target, Source. Manual gestures always run Source -> Target.
// A drag lives only in the preview until mouse-up, including when moving an old spot.
enum SakiSpotMode { Auto, Sample, Clone }

sealed class SakiSpotTool
{
    internal SakiSpotMode Mode;
    internal float Radius=.02f,Feather=.65f;
    internal bool Busy{get;private set;}
    internal bool Waiting{get{return !Busy&&Origin.HasValue;}}
    internal PointF? Origin{get;private set;}
    internal SakiSpot Draft{get;private set;}
    internal int Index{get;private set;}
    Point down;
    RectangleF bounds;
    SakiSpot original;
    bool dragSource,second;
    PointF start,sample;
    Bitmap sampling;
    readonly List<PointF> trail=new List<PointF>();

    internal SakiSpotTool(){Cancel();}
    internal void Cancel()
    {
        Busy=false;Origin=null;Draft=original=null;Index=-1;trail.Clear();
        ReleaseSample();
    }
    void ReleaseSample()
    {
        if(sampling!=null){sampling.Dispose();sampling=null;}
    }
    internal static PointF Project(PointF p,RectangleF r)
    {return new PointF(r.Left+p.X*r.Width,r.Top+p.Y*r.Height);}
    static float Unit(float v){return Math.Max(0,Math.Min(1,v));}
    static PointF Position(Point p,RectangleF r)
    {return new PointF(Unit((p.X-r.X)/r.Width),Unit((p.Y-r.Y)/r.Height));}
    static float Distance(Point p,PointF q)
    {float dx=p.X-q.X,dy=p.Y-q.Y;return dx*dx+dy*dy;}
    static float TargetDistance(Point p,RectangleF r,SakiSpot s)
    {
        float distance=Distance(p,Project(s.Target,r));
        foreach(PointF point in s.Trail)distance=Math.Min(distance,Distance(p,Project(point,r)));
        return distance;
    }
    // Always give the visible pair priority. Other repairs can be selected at the
    // repaired area, never at an invisible source. At small sizes allow a 6 px hit.
    internal static int Hit(List<SakiSpot> spots,int selected,Point p,RectangleF r,out bool source)
    {
        source=false;
        if(r.IsEmpty||!r.Contains(p))return -1;
        float side=Math.Min(r.Width,r.Height);
        if(selected>=0&&selected<spots.Count){
            var s=spots[selected];
            float radius=Math.Max(6,s.Radius*side+1);
            float a=Distance(p,Project(s.Source,r)),b=TargetDistance(p,r,s);
            if(Math.Min(a,b)<=radius*radius){source=a<b;return selected;}
        }
        int hit=-1;float nearest=float.PositiveInfinity;
        for(int i=spots.Count-1;i>=0;i--){
            if(i==selected)continue;
            var s=spots[i];float radius=Math.Max(6,s.Radius*side+1);
            float d=TargetDistance(p,r,s);
            if(d<=radius*radius&&d<nearest){nearest=d;hit=i;}
        }
        return hit;
    }
    internal void Begin(Bitmap image,RectangleF r,Point point,List<SakiSpot> spots,int hit,bool source)
    {
        if(Busy||r.IsEmpty||!r.Contains(point))return;
        bounds=r;down=point;start=Position(point,r);
        second=Waiting;Busy=true;Index=second?-1:hit;dragSource=source;
        if(Index>=0){
            original=spots[Index];Draft=original;
        }else if(Mode==SakiSpotMode.Auto){
            sample=SakiRetouchEngine.Nearby(image,start,Radius);
            sampling=new Bitmap(image);
            Draft=new SakiSpot(start,sample,Radius,Feather,true);
        }else{
            if(!second)Origin=start;
            Draft=Manual(start);
        }
    }
    SakiSpot Manual(PointF target)
    {
        var source=Origin.Value;
        float x=(target.X-source.X)*bounds.Width,y=(target.Y-source.Y)*bounds.Height;
        if(x*x+y*y<1)return null;
        return new SakiSpot(target,source,Radius,Feather,Mode==SakiSpotMode.Sample);
    }
    internal bool Move(Point p,RectangleF view,bool last=false)
    {
        if(!Busy&&!Waiting)return false;
        var previous=Draft;
        if(!Busy){
            bounds=view;
            Draft=!view.IsEmpty&&view.Contains(p)?Manual(Position(p,view)):null;
        }else if(Index>=0){
            PointF center=dragSource?original.Source:original.Target;
            var next=new PointF(Unit(center.X+(p.X-down.X)/bounds.Width),Unit(center.Y+(p.Y-down.Y)/bounds.Height));
            PointF target=dragSource?original.Target:next,source=dragSource?next:original.Source;
            if(target==original.Target&&source==original.Source)Draft=original;
            else Draft=original.Move(target,source);
        }else if(Mode==SakiSpotMode.Auto)ExtendStroke(Position(p,bounds),last);
        else Draft=second||Distance(p,down)>=9?Manual(Position(p,bounds)):null;
        return previous!=Draft;
    }
    void ExtendStroke(PointF next,bool last)
    {
        PointF from=trail.Count==0?start:trail[trail.Count-1];
        double dx=(next.X-from.X)*bounds.Width,dy=(next.Y-from.Y)*bounds.Height;
        double distance=Math.Sqrt(dx*dx+dy*dy);
        double spacing=Math.Max(1,Radius*Math.Min(bounds.Width,bounds.Height)*.48);
        if(distance<spacing&&(!last||distance<spacing*.3))return;
        int steps=Math.Min(SakiSpot.MaxTrail-trail.Count,(int)Math.Ceiling(distance/spacing));
        if(steps<1)return;
        // Once the brush has a direction, sample alongside the stroke, not
        // along the blemish being removed. Keep this offset for the whole stroke.
        if(sampling!=null){
            sample=SakiRetouchEngine.Nearby(sampling,start,Radius,next);
            ReleaseSample();
        }
        for(int i=1;i<=steps;i++){
            float t=i/(float)steps;
            trail.Add(new PointF(from.X+(next.X-from.X)*t,from.Y+(next.Y-from.Y)*t));
        }
        Draft=new SakiSpot(start,sample,Radius,Feather,true,trail.ToArray());
    }
    internal bool Leave()
    {
        if(!Waiting||Draft==null)return false;
        Draft=null;return true;
    }
    internal SakiSpot Finish(Point p)
    {
        if(!Busy)return null;
        Move(p,bounds,true);
        var result=Draft;
        if(result==null&&Origin.HasValue){Busy=false;return null;}
        if(original!=null&&original.Same(result))result=null;
        Cancel();return result;
    }
    internal void Preview(SakiRetouchRecipe snapshot)
    {
        if(Draft==null)return;
        if(Index>=0)snapshot.Spots[Index]=Draft;
        else snapshot.Spots.Add(Draft);
    }
}

// Each entry stores just the two immutable versions of one repair.
sealed class SakiSpotHistory
{
    struct Change { internal int Index;internal SakiSpot Before,After; }
    readonly List<Change> edits=new List<Change>();
    int position;
    internal bool CanUndo{get{return position>0;}}
    internal bool CanRedo{get{return position<edits.Count;}}
    internal void Clear(){edits.Clear();position=0;}
    static void Replace(List<SakiSpot> spots,int index,SakiSpot before,SakiSpot after)
    {
        if(before==null)spots.Insert(index,after);
        else if(after==null)spots.RemoveAt(index);
        else spots[index]=after;
    }
    internal void Apply(List<SakiSpot> spots,int index,SakiSpot after,bool merge=false)
    {
        SakiSpot before=index<spots.Count?spots[index]:null;
        if(before==after||(before!=null&&after!=null&&before.Same(after)))return;
        if(CanRedo)edits.RemoveRange(position,edits.Count-position);
        Replace(spots,index,before,after);
        if(merge&&CanUndo&&edits[position-1].Index==index&&edits[position-1].After==before){
            var prior=edits[position-1];prior.After=after;edits[position-1]=prior;
            return;
        }
        edits.Add(new Change{Index=index,Before=before,After=after});
        if(edits.Count>100)edits.RemoveAt(0);
        position=edits.Count;
    }
    internal int Step(List<SakiSpot> spots,bool redo)
    {
        if(redo?!CanRedo:!CanUndo)return -1;
        Change edit=edits[redo?position++:--position];
        var after=redo?edit.After:edit.Before;
        Replace(spots,edit.Index,redo?edit.Before:edit.After,after);
        return after==null?-1:edit.Index;
    }
}

// Only the current pair has guides. Labels, line styles and direction remain
// distinguishable on both light and dark photos, independently of color.
static class SakiSpotGuides
{
    static readonly Color Blue=Color.FromArgb(71,215,255);
    static readonly Color Dark=Color.FromArgb(220,15,23,31);
    static PointF Project(PointF p,RectangleF r){return SakiSpotTool.Project(p,r);}
    static void Ring(Graphics g,PointF center,float radius,bool source)
    {
        var circle=new RectangleF(center.X-radius,center.Y-radius,radius*2,radius*2);
        using(var edge=new Pen(Dark,3.6f))
        using(var line=new Pen(source?Blue:Color.White,1.7f)){
            if(source)line.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
            g.DrawEllipse(edge,circle);g.DrawEllipse(line,circle);
        }
    }
    static void Arrow(Graphics g,PointF sample,PointF target,float radius)
    {
        float dx=target.X-sample.X,dy=target.Y-sample.Y;
        float length=(float)Math.Sqrt(dx*dx+dy*dy);
        if(length<1)return;
        dx/=length;dy/=length;
        float gap=Math.Min(radius+2,Math.Max(0,(length-30)/2));
        float size=Math.Max(5,Math.Min(13,(length-2*gap)*.5f));
        PointF tip=new PointF(target.X-gap*dx,target.Y-gap*dy);
        PointF tail=new PointF(sample.X+gap*dx,sample.Y+gap*dy);
        PointF root=new PointF(tip.X-size*dx,tip.Y-size*dy);
        PointF[] head={tip,new PointF(root.X+dy*size*.58f,root.Y-dx*size*.58f),
            new PointF(root.X-dy*size*.58f,root.Y+dx*size*.58f)};
        using(var border=new Pen(Dark,4))
        using(var line=new Pen(Blue,2)){
            border.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
            g.DrawLine(border,tail,root);g.DrawPolygon(border,head);
            g.DrawLine(line,tail,root);g.FillPolygon(Brushes.White,head);
        }
    }
    static RectangleF LabelBox(RectangleF view,PointF center,float radius,SizeF size,PointF other,RectangleF avoid)
    {
        float w=(float)Math.Ceiling(size.Width)+14,h=(float)Math.Ceiling(size.Height)+4;
        if(view.Width<w||view.Height<h||!view.Contains(center))return RectangleF.Empty;
        float x=Math.Max(view.Left,Math.Min(view.Right-w,center.X-w/2));
        float y=Math.Max(view.Top,Math.Min(view.Bottom-h,center.Y-h/2));
        var above=new RectangleF(x,center.Y-radius-h-5,w,h);
        var below=new RectangleF(x,center.Y+radius+5,w,h);
        var left=new RectangleF(center.X-radius-w-5,y,w,h);
        var right=new RectangleF(center.X+radius+5,y,w,h);
        var blocked=new RectangleF(other.X-radius-2,other.Y-radius-2,2*radius+4,2*radius+4);
        bool top=center.Y<other.Y||(center.Y==other.Y&&center.X<=other.X);
        bool first=center.X<other.X;
        foreach(var box in new[]{top?above:below,first?left:right,first?right:left,top?below:above})
            if(view.Contains(box)&&!box.IntersectsWith(blocked)&&(avoid.IsEmpty||!box.IntersectsWith(avoid)))return box;
        return RectangleF.Empty;
    }
    static void Label(Graphics g,RectangleF box,string text,Font font,Color color)
    {
        if(box.IsEmpty)return;
        using(var path=new System.Drawing.Drawing2D.GraphicsPath())
        using(var shade=new SolidBrush(Dark))
        using(var ink=new SolidBrush(color))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
            float d=box.Height;
            path.AddArc(box.Left,box.Top,d,d,90,180);path.AddArc(box.Right-d,box.Top,d,d,270,180);
            path.CloseFigure();g.FillPath(shade,path);
            g.DrawString(text,font,ink,box,format);
        }
    }
    static void Trail(Graphics g,RectangleF r,SakiSpot spot)
    {
        if(spot.Trail.Length==0)return;
        PointF[] points=new PointF[spot.Trail.Length+1];points[0]=Project(spot.Target,r);
        for(int i=1;i<points.Length;i++)points[i]=Project(spot.Trail[i-1],r);
        using(var pen=new Pen(Color.FromArgb(185,255,255,255),1.4f)){
            pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;
            g.DrawLines(pen,points);
        }
    }
    internal static void Draw(Graphics g,RectangleF r,SakiSpot spot,Font font)
    {
        PointF a=Project(spot.Source,r),b=Project(spot.Target,r);
        float radius=Math.Max(2,spot.Radius*Math.Min(r.Width,r.Height));
        var view=RectangleF.Intersect(r,g.VisibleClipBounds);
        Trail(g,r,spot);Ring(g,a,radius,true);Ring(g,b,radius,false);
        Arrow(g,a,b,radius);
        string source=SakiText.SpotSource,target=SakiText.SpotTarget;
        var origin=LabelBox(view,a,radius,g.MeasureString(source,font),b,RectangleF.Empty);
        var destination=LabelBox(view,b,radius,g.MeasureString(target,font),a,origin);
        Label(g,origin,source,font,Blue);Label(g,destination,target,font,Color.White);
    }
    internal static void Start(Graphics g,RectangleF r,SakiSpotTool tool,Font font)
    {
        PointF a=Project(tool.Origin.Value,r);
        float radius=Math.Max(2,tool.Radius*Math.Min(r.Width,r.Height));
        Ring(g,a,radius,true);
        string text=SakiText.SpotSource;
        var view=RectangleF.Intersect(r,g.VisibleClipBounds);
        Label(g,LabelBox(view,a,radius,g.MeasureString(text,font),a,RectangleF.Empty),text,font,Blue);
    }
}

sealed class SakiRetouchCanvas:Control
{
    Bitmap image;
    internal SakiRetouchRecipe Recipe;
    PointF? pending;
    internal PointF? Pending{get{return pending;}set{pending=value;if(value.HasValue)gestureEnd=value.Value;}}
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
    SakiRedEye startEye;
    internal readonly SakiZoomView View=new SakiZoomView();
    internal bool ShowMask,SetFocus;
    internal int Selected=-1;
    bool focusing;
    internal bool Busy{get{return Spot.Busy||focusing||View.Panning||gesture||Painting;}}
    internal bool UsesBrush{get{return Mode==SakiRetouchMode.Brush||Mode==SakiRetouchMode.Sky||Mode==SakiRetouchMode.LensBlur;}}
    internal SakiBrushMask BrushMask
    {
        get{return Mode==SakiRetouchMode.Sky?Recipe.Sky:Mode==SakiRetouchMode.LensBlur?Recipe.Blur.Corrections:Recipe.Brush;}
    }
    SakiMask startMask;
    internal float BrushRadius=.03f,BrushFeather=.7f,BrushOpacity=1;
    internal bool EraseBrush;
    internal event Action<SakiBrushStroke> StrokeFinished;
    readonly List<PointF> line=new List<PointF>();
    internal bool Painting{get{return line.Count>0;}}
    Point? brushPosition;
    Bitmap maskPreview;
    bool erasing;
    int remaining;
    internal void InvalidateMask()
    {
        if(maskPreview!=null){maskPreview.Dispose();maskPreview=null;}
        Invalidate();
    }
    internal readonly SakiSpotTool Spot=new SakiSpotTool();
    internal SakiWand Wand;
    internal event Action Live;
    internal event Action<int,SakiSpot> SpotFinished;
    internal event Action SpotCancelled;
    internal event Action<PointF,bool> SamplePicked;
    int hoverSpot=-1;
    void NotifyLive(){if(Live!=null)Live();}
    internal void ClearSpotPointer(){hoverSpot=-1;brushPosition=null;Invalidate();}
    internal void CancelSpot()
    {
        if(!Spot.Busy&&!Spot.Waiting)return;
        Spot.Cancel();ClearSpotPointer();
        if(Capture)Capture=false;
        if(SpotCancelled!=null)SpotCancelled();
    }
    int SpotHit(Point p,RectangleF r,out bool source)
    {
        source=false;
        if(!Overlay||Spot.Waiting||(ModifierKeys&Keys.Shift)!=0)return -1;
        return SakiSpotTool.Hit(Recipe.Spots,Selected,p,r,out source);
    }
    void BeginSpot(MouseEventArgs e,RectangleF r)
    {
        if(e.Button!=MouseButtons.Left||r.IsEmpty||!r.Contains(e.Location))return;
        Focus();
        bool source;
        int hit=SpotHit(e.Location,r,out source);
        if(hit>=0&&HandleSelected!=null)HandleSelected(hit);
        ClearSpotPointer();
        Spot.Begin(image,r,e.Location,Recipe.Spots,hit,source);
        if(!Spot.Busy)return;
        Capture=true;Cursor=hit>=0?Cursors.SizeAll:Cursors.Cross;
        InvalidateMask();if(Spot.Draft!=null)NotifyLive();
    }
    void TrackSpot(Point p)
    {
        var r=BoundsOfImage();
        if(Spot.Busy||Spot.Waiting){
            if(Spot.Move(p,r)){InvalidateMask();NotifyLive();}
            return;
        }
        bool source;
        int hit=SpotHit(p,r,out source);
        Cursor=hit>=0?Cursors.SizeAll:Cursors.Cross;
        if(hoverSpot==hit&&hit>=0)return;
        hoverSpot=hit;
        brushPosition=hit<0&&r.Contains(p)?(Point?)p:null;
        Invalidate();
    }
    void EndSpot(Point p)
    {
        int index=Spot.Index;
        SakiSpot result=Spot.Finish(p);
        if(Capture)Capture=false;
        Cursor=Cursors.Cross;ClearSpotPointer();InvalidateMask();
        if(SpotFinished!=null)SpotFinished(index,result);
    }
    internal void AddLiveEdits(SakiRetouchRecipe snapshot)
    {
        if(Mode==SakiRetouchMode.Spot)Spot.Preview(snapshot);
        if(!Painting||!UsesBrush)return;
        var mask=Mode==SakiRetouchMode.Brush?snapshot.Brush:Mode==SakiRetouchMode.Sky?snapshot.Sky:snapshot.Blur.Corrections;
        mask.Strokes.Add(new SakiBrushStroke(line.ToArray(),BrushRadius,BrushFeather,BrushOpacity,erasing!=mask.Inverted));
    }
    void PaintSeeds(Graphics g,RectangleF r)
    {
        if(Wand==null||!Overlay)return;
        foreach(var seed in Wand.Seeds){
            PointF p=Project(seed.Point,r);
            g.FillEllipse(Brushes.Black,p.X-6,p.Y-6,12,12);
            g.FillEllipse(seed.Subtract?Brushes.Crimson:Brushes.DodgerBlue,p.X-5,p.Y-5,10,10);
            g.DrawLine(Pens.White,p.X-3,p.Y,p.X+3,p.Y);
            if(!seed.Subtract)g.DrawLine(Pens.White,p.X,p.Y-3,p.X,p.Y+3);
        }
    }
    void PaintSpot(Graphics g,RectangleF r)
    {
        if(View.Panning)return;
        var state=g.Save();
        try{
            g.SetClip(r,System.Drawing.Drawing2D.CombineMode.Intersect);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(Overlay){
                int i=hoverSpot>=0?hoverSpot:Selected;
                if(Spot.Draft!=null)SakiSpotGuides.Draw(g,r,Spot.Draft,Font);
                else if(Spot.Origin.HasValue)SakiSpotGuides.Start(g,r,Spot,Font);
                else if(i>=0&&i<Recipe.Spots.Count)SakiSpotGuides.Draw(g,r,Recipe.Spots[i],Font);
            }
            PointF center;
            if(Spot.Busy&&Spot.Draft!=null&&(!Overlay||Spot.Draft.Trail.Length>0))
                center=Project(Spot.Draft.Trail.Length>0?Spot.Draft.Trail[Spot.Draft.Trail.Length-1]:Spot.Draft.Target,r);
            else if(brushPosition.HasValue&&r.Contains(brushPosition.Value)&&!Spot.Busy&&!Spot.Waiting)
                center=brushPosition.Value;
            else return;
            float radius=Math.Max(2,Spot.Radius*Math.Min(r.Width,r.Height));
            using(var border=new Pen(Color.FromArgb(165,0,0,0),3))Circle(g,border,center,radius);
            Circle(g,Pens.White,center,radius);
        }finally{g.Restore(state);}
    }

    void StartStroke(MouseEventArgs e,RectangleF bounds)
    {
        if(Painting||bounds.IsEmpty||!bounds.Contains(e.Location)||
           (e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right))return;
        if(BrushMask.Strokes.Count>=SakiBrushMask.MaxStrokes)return;
        remaining=SakiBrushMask.MaxPoints-BrushMask.PointCount();
        if(remaining<1)return;
        Focus();gestureBounds=bounds;erasing=EraseBrush||e.Button==MouseButtons.Right;
        brushPosition=e.Location;line.Add(Normalize(e.Location,bounds));Capture=true;Invalidate();NotifyLive();
    }
    void TrackBrush(Point p,bool final)
    {
        brushPosition=p;
        if(Painting&&line.Count<remaining){
            PointF next=Normalize(p,gestureBounds),last=line[line.Count-1];
            double dx=(next.X-last.X)*gestureBounds.Width,dy=(next.Y-last.Y)*gestureBounds.Height;
            double spacing=final?.05:Math.Min(1.5,BrushRadius*Math.Min(gestureBounds.Width,gestureBounds.Height)*.25);
            if(dx*dx+dy*dy>=spacing*spacing){line.Add(next);NotifyLive();}
        }
        Invalidate();
    }
    void EndStroke()
    {
        if(!Painting)return;
        var stroke=new SakiBrushStroke(line.ToArray(),BrushRadius,BrushFeather,BrushOpacity,erasing!=BrushMask.Inverted);
        line.Clear();if(Capture)Capture=false;
        if(StrokeFinished!=null)StrokeFinished(stroke);
        if(Mode==SakiRetouchMode.Brush)InvalidateMask();else Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if(Mode==SakiRetouchMode.Spot&&!Spot.Busy){
            ClearSpotPointer();if(Spot.Leave()){InvalidateMask();NotifyLive();}
        }
        if(UsesBrush&&!Painting){brushPosition=null;Invalidate();}
    }
    void PaintBrush(Graphics g,RectangleF bounds)
    {
        var saved=g.Save();
        try{
            g.SetClip(bounds,System.Drawing.Drawing2D.CombineMode.Intersect);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(Mode==SakiRetouchMode.LensBlur&&Recipe.Blur.Area==SakiBlurArea.Background&&Overlay)
                PaintFocus(g,bounds);
            if(Wand!=null){PaintSeeds(g,bounds);return;}
            if(SetFocus||View.PanTool||View.Panning)return;
            float r=BrushRadius*Math.Min(bounds.Width,bounds.Height);
            if(Painting){
                Color ink=erasing?Color.Cyan:Color.FromArgb(235,10,99);
                ink=Color.FromArgb(45+(int)(100*BrushOpacity),ink);
                if(line.Count==1){
                    PointF a=Project(line[0],bounds);
                    using(var fill=new SolidBrush(ink))g.FillEllipse(fill,a.X-r,a.Y-r,2*r,2*r);
                }else{
                    var points=line.ConvertAll(delegate(PointF p){return Project(p,bounds);});
                    using(var pen=new Pen(ink,2*r)){
                        pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                        pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;g.DrawLines(pen,points.ToArray());
                    }
                }
            }
            if(!brushPosition.HasValue)return;
            PointF pos=brushPosition.Value;
            using(var edge=new Pen(Color.FromArgb(195,0,0,0),3))Circle(g,edge,pos,r);
            Circle(g,EraseBrush||(Painting&&erasing)?Pens.Cyan:Pens.White,pos,r);
            if(BrushFeather>0&&r*(1-BrushFeather)>1)
                using(var guide=new Pen(Color.White,1)){guide.DashStyle=System.Drawing.Drawing2D.DashStyle.Dot;Circle(g,guide,pos,r*(1-BrushFeather));}
        }finally{g.Restore(saved);}
    }

    internal SakiRetouchCanvas(){SetStyle(ControlStyles.Selectable,true);TabStop=true;DoubleBuffered=true;ResizeRedraw=true;View.Changed+=Invalidate;BackColor=Color.FromArgb(35,35,35);Cursor=Cursors.Cross;Dock=DockStyle.Fill;}
    internal void SetImage(Bitmap value,Bitmap coverage=null)
    {
        Bitmap old=image;image=value;if(old!=null)old.Dispose();
        if(maskPreview!=null)maskPreview.Dispose();maskPreview=coverage;Invalidate();
    }
    RectangleF BoundsOfImage()
    {return image==null?RectangleF.Empty:View.Bounds(ClientSize,image.Size,12);}
    internal void ZoomCommand(int command)
    {
        if(Busy)return;
        if(command==0)View.Fit();
        else View.ZoomAt(command==1?1.25f:.8f,new Point(Width/2,Height/2),BoundsOfImage(),ClientSize);
        Focus();
    }
    protected override void OnMouseEnter(EventArgs e)
    {base.OnMouseEnter(e);if(FindForm()==Form.ActiveForm&&CanFocus)Focus();}
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);if(Busy||e.Delta==0)return;
        var bounds=BoundsOfImage();
        if(bounds.Contains(e.Location))View.ZoomAt(e.Delta>0?1.25f:.8f,e.Location,bounds,ClientSize);
    }
    void UpdateFocus(Point point)
    {Recipe.Blur.Center=Normalize(point,gestureBounds);Invalidate();NotifyLive();}
    void FinishFocus()
    {focusing=false;if(Capture)Capture=false;if(HandleChanged!=null)HandleChanged();}
    void PaintFocus(Graphics g,RectangleF r)
    {
        var blur=Recipe.Blur;
        PointF c=Project(blur.Center,r);float radius=Math.Min(r.Width,r.Height)*blur.Radius;
        using(var edge=new Pen(Color.FromArgb(170,0,0,0),3))Circle(g,edge,c,radius);
        Circle(g,Pens.White,c,radius);
        using(var guide=new Pen(Color.DeepSkyBlue,1.4f)){
            guide.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
            if(blur.Feather>0)Circle(g,guide,c,radius*(1+blur.Feather));
        }
        Grip(g,c,Color.White);
    }
    void PaintMask(Graphics g,RectangleF r)
    {
        if(maskPreview==null){
            int w=image.Width,h=image.Height;
            double scale=Math.Min(1,(gesture?420.0:900.0)/Math.Max(w,h));
            var size=new Size(Math.Max(1,(int)Math.Round(w*scale)),Math.Max(1,(int)Math.Round(h*scale)));
            if(Mode==SakiRetouchMode.Brush&&!Recipe.Brush.Empty)maskPreview=SakiBrushCoverage.Overlay(Recipe.Brush,size);
            if(Mode==SakiRetouchMode.Local&&Selected>=0&&Selected<Recipe.Masks.Count){
                var field=new SakiRetouchEngine.MaskField(Recipe.Masks[Selected],size.Width,size.Height);
                maskPreview=SakiBrushCoverage.Overlay(size,field.At);
            }
            if(Mode==SakiRetouchMode.Spot&&(Spot.Draft!=null||(!Spot.Origin.HasValue&&Selected>=0&&Selected<Recipe.Spots.Count))){
                var spot=Spot.Draft??Recipe.Spots[Selected];
                var stroke=new PointF[spot.Trail.Length+1];stroke[0]=spot.Target;
                Array.Copy(spot.Trail,0,stroke,1,spot.Trail.Length);
                var mask=new SakiBrushMask();
                mask.Strokes.Add(new SakiBrushStroke(stroke,spot.Radius,spot.Feather,1,false));
                maskPreview=SakiBrushCoverage.Overlay(mask,size);
            }
        }
        if(maskPreview!=null)g.DrawImage(maskPreview,r);
    }
    static PointF Project(PointF p,RectangleF r){return new PointF(r.X+p.X*r.Width,r.Y+p.Y*r.Height);}
    static float Limit(float v){return Math.Max(0,Math.Min(1,v));}
    static PointF Normalize(Point p,RectangleF r)
    {return r.Width<=0||r.Height<=0?PointF.Empty:new PointF(Limit((p.X-r.X)/r.Width),Limit((p.Y-r.Y)/r.Height));}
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
        if(Mode==SakiRetouchMode.RedEye){int i=0;foreach(SakiRedEye eye in Recipe.Eyes){CheckHandle(p,r,eye.Center,i,0,ref best);i++;}}
        else if(Mode==SakiRetouchMode.Local){int i=0;foreach(SakiMask mask in Recipe.Masks){CheckHandle(p,r,mask.Start,i,0,ref best);CheckHandle(p,r,mask.End,i,1,ref best);i++;}}
        side=best.Side;
        return best.Index;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);RectangleF r=BoundsOfImage();
        if(Mode==SakiRetouchMode.Spot&&e.Button==MouseButtons.Right){CancelSpot();return;}
        if(Busy)return;
        if(View.Start(e,r)){if(View.Panning){Capture=true;Cursor=Cursors.SizeAll;}return;}
        if(Mode==SakiRetouchMode.Spot){BeginSpot(e,r);return;}
        if(Wand!=null){
            if(r.Contains(e.Location)&&SamplePicked!=null&&(e.Button==MouseButtons.Left||e.Button==MouseButtons.Right)){
                Focus();SamplePicked(Normalize(e.Location,r),e.Button==MouseButtons.Right);
            }
            return;
        }
        if(SetFocus&&e.Button==MouseButtons.Left&&r.Contains(e.Location)){
            Focus();focusing=true;gestureBounds=r;Capture=true;UpdateFocus(e.Location);return;
        }
        if(UsesBrush){StartStroke(e,r);return;}
        if(e.Button!=MouseButtons.Left||r.IsEmpty||Picked==null)return;
        if(Mode==SakiRetouchMode.WhiteBalance){if(r.Contains(e.Location))Picked(Normalize(e.Location,r));return;}
        if(Mode==SakiRetouchMode.Aberration)return;
        handleIndex=Hit(e.Location,r,out handleEnd);
        if(handleIndex<0&&!r.Contains(e.Location))return;
        Focus();mouseStart=e.Location;gestureBounds=r;pointStart=Normalize(e.Location,r);gestureEnd=pointStart;gesture=true;moved=false;
        if(handleIndex>=0){
            if(Mode==SakiRetouchMode.RedEye){startEye=Recipe.Eyes[handleIndex];originalHandle=startEye.Center;}
            else{startMask=Recipe.Masks[handleIndex];originalHandle=handleEnd==0?startMask.Start:startMask.End;}
            if(HandleSelected!=null)HandleSelected(handleIndex);
        }
        Capture=true;
    }
    void MoveHandle(Point p)
    {
        if(handleIndex<0)return;
        PointF next=new PointF(Limit(originalHandle.X+(p.X-mouseStart.X)/gestureBounds.Width),Limit(originalHandle.Y+(p.Y-mouseStart.Y)/gestureBounds.Height));
        if(Mode==SakiRetouchMode.RedEye&&handleIndex<Recipe.Eyes.Count){
            Recipe.Eyes[handleIndex]=new SakiRedEye(next,startEye.Radius,startEye.Strength);
        }else if(Mode==SakiRetouchMode.Local&&handleIndex<Recipe.Masks.Count){
            PointF a=handleEnd==0?next:startMask.Start,b=handleEnd==1?next:startMask.End;
            if(Math.Abs(a.X-b.X)+Math.Abs(a.Y-b.Y)<.002f)return;
            Recipe.Masks[handleIndex]=new SakiMask(a,b,startMask.Radial,startMask.Tone,startMask.Inverted,startMask.Opacity);
        }
        InvalidateMask();NotifyLive();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(View.Panning){View.Pan(e.Location,ClientSize);return;}
        if(focusing){UpdateFocus(e.Location);return;}
        if(View.PanTool&&!gesture&&!Painting){Cursor=Cursors.SizeAll;return;}
        if(Mode==SakiRetouchMode.Spot){TrackSpot(e.Location);return;}
        if(UsesBrush){Cursor=Cursors.Cross;TrackBrush(e.Location,false);return;}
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
        gesture=false;handleIndex=-1;startMask=null;startEye=null;if(Capture)Capture=false;
        Invalidate();if(notify&&HandleChanged!=null)HandleChanged();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(View.Panning){View.End();Capture=false;Cursor=Cursors.Cross;Invalidate();return;}
        if(Spot.Busy&&e.Button==MouseButtons.Left){EndSpot(e.Location);return;}
        if(focusing&&e.Button==MouseButtons.Left){UpdateFocus(e.Location);FinishFocus();return;}
        if(UsesBrush&&Painting){TrackBrush(e.Location,true);EndStroke();}
        if(e.Button==MouseButtons.Left&&gesture){
            if(handleIndex>=0){if(moved)MoveHandle(e.Location);FinishGesture();}
            else{
                PointF end=Normalize(e.Location,gestureBounds);bool pair=moved&&!Pending.HasValue;PointF start=pointStart;
                FinishGesture();
                if(Mode==SakiRetouchMode.RedEye)Picked(pair?end:start);
                else{if(pair)Picked(start);Picked(end);}
            }
        }
        base.OnMouseUp(e);
    }
    void EndInteraction()
    {
        if(View!=null)View.End();
        if(Spot!=null&&Spot.Busy)CancelSpot();
        if(focusing)FinishFocus();
        if(line!=null&&Painting)EndStroke();
        if(gesture)FinishGesture();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)EndInteraction();base.OnMouseCaptureChanged(e);}
    protected override void OnResize(EventArgs e){EndInteraction();base.OnResize(e);}
    static void Grip(Graphics g,PointF p,Color color)
    {
        g.FillRectangle(Brushes.Black,p.X-5,p.Y-5,10,10);
        using(Brush brush=new SolidBrush(color))g.FillRectangle(brush,p.X-3,p.Y-3,6,6);
    }
    static void Circle(Graphics g,Pen p,PointF center,float radius){g.DrawEllipse(p,center.X-radius,center.Y-radius,radius*2,radius*2);}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);if(image==null)return;RectangleF r=BoundsOfImage();if(r.IsEmpty)return;Graphics g=e.Graphics;g.DrawImage(image,r);
        if(Recipe==null)return;
        if(ShowMask)PaintMask(g,r);
        if(Mode==SakiRetouchMode.Spot){PaintSpot(g,r);return;}
        if(UsesBrush){PaintBrush(g,r);return;}
        if(!Overlay||Recipe==null)return;
        var state=g.Save();try{
            g.SetClip(r);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(Pen pen=new Pen(Color.White,1.5f))using(Pen source=new Pen(Color.FromArgb(255,60,155,255),1.5f)){
                if(Mode==SakiRetouchMode.RedEye){
                    using(var border=new Pen(Color.FromArgb(170,0,0,0),2.5f))
                    using(var ring=new Pen(Color.White,1f)){
                        foreach(SakiRedEye eye in Recipe.Eyes){
                            PointF center=Project(eye.Center,r);
                            float radius=Math.Max(2,eye.Radius*Math.Min(r.Width,r.Height));
                            Circle(g,border,center,radius);Circle(g,ring,center,radius);
                        }
                    }
                }
                if(Mode==SakiRetouchMode.Local)foreach(SakiMask mask in Recipe.Masks){PointF a=Project(mask.Start,r),b=Project(mask.End,r);float dx=b.X-a.X,dy=b.Y-a.Y;float len=(float)Math.Sqrt(dx*dx+dy*dy);if(len<1)continue;g.DrawLine(source,a,b);if(mask.Radial)Circle(g,pen,a,len);else{float nx=-dy/len,ny=dx/len,span=Math.Max(r.Width,r.Height)*2;g.DrawLine(pen,a.X-nx*span,a.Y-ny*span,a.X+nx*span,a.Y+ny*span);g.DrawLine(pen,b.X-nx*span,b.Y-ny*span,b.X+nx*span,b.Y+ny*span);}Circle(g,source,a,4);Circle(g,source,b,4);}
                if(Pending.HasValue)Circle(g,pen,Project(Pending.Value,r),6);
                if(gesture&&moved&&handleIndex<0){
                    PointF a=Project(Pending.HasValue?Pending.Value:pointStart,r),b=Project(gestureEnd,r);
                    if(Mode==SakiRetouchMode.RedEye)Circle(g,pen,b,6);
                    else{
                        g.DrawLine(source,a,b);
                        Circle(g,pen,a,6);Circle(g,source,b,6);
                    }
                }
            }
        }finally{g.Restore(state);}
        if(Mode==SakiRetouchMode.Local)foreach(SakiMask mask in Recipe.Masks){Grip(g,Project(mask.Start,r),Color.White);Grip(g,Project(mask.End,r),Color.DeepSkyBlue);}
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){
            Spot.Cancel();line.Clear();
            if(maskPreview!=null){maskPreview.Dispose();maskPreview=null;}
            if(image!=null){image.Dispose();image=null;}
        }
        base.Dispose(disposing);
    }
}

enum SakiRetouchMode { WhiteBalance, Aberration, Spot, Local, RedEye, Brush, Sky, LensBlur }

sealed class SakiRetouchDialog:SakiWindow
{
    readonly Bitmap original;
    readonly SakiRawFrame raw;
    SakiRetouchMode mode;
    readonly SakiPhotoSettings globalSettings;
    readonly string path;
    readonly System.ComponentModel.BackgroundWorker renderWorker=new System.ComponentModel.BackgroundWorker();
    bool finished;
    int requested;
    sealed class ToolPreviewJob
    {
        internal int Revision;
        internal Bitmap Input,Output,Overlay;
        internal byte[] Mask;
        internal bool Detail,Quick;
        internal int ViewVersion,Side;
        internal SakiPhotoSettings Settings;
        internal Exception Error;
    }
    readonly SakiRetouchCanvas canvas=new SakiRetouchCanvas();
    Label status;
    readonly FlowLayoutPanel toolHeader=new FlowLayoutPanel{Dock=DockStyle.Top,
        FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=false,
        AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Padding=new Padding(5,5,5,0)};
    readonly FlowLayoutPanel options=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(5)};
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer{Interval=180};
    readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer{Interval=32};
    readonly SakiRetouchEngine.SelectionCache selection=new SakiRetouchEngine.SelectionCache();
    bool draftNeeded,finalNeeded;
    int viewVersion;
    ListBox items;
    NumericUpDown radius,feather,red,blue,defringe,exposure,contrast,saturation,temperature,clarity,eyeStrength;
    ComboBox shape;
    bool loading;
    PointF? pending;
    internal SakiRetouchRecipe Recipe{get;private set;}
    internal SakiRetouchDialog(Bitmap source,SakiRawFrame frame,SakiRetouchRecipe previous,SakiRetouchMode tool,SakiPhotoSettings settings,string file)
    {
        original=source;raw=frame;mode=tool;globalSettings=settings;path=file;Recipe=previous==null?new SakiRetouchRecipe():previous.Copy();
        Text="SAKI | "+(mode==SakiRetouchMode.WhiteBalance?"White balance":mode==SakiRetouchMode.Aberration?SakiText.ChromaticAberration:mode==SakiRetouchMode.Spot?SakiText.SpotRemoval:mode==SakiRetouchMode.RedEye?SakiText.RedEyeRemoval:mode==SakiRetouchMode.LensBlur?"Lens Blur":SakiText.MasksTitle);
        StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9f);ClientSize=new Size(960,640);MinimumSize=new Size(680,430);
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,305));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
        var sidebar=new Panel{Dock=DockStyle.Fill};
        sidebar.Controls.Add(options);sidebar.Controls.Add(toolHeader);
        layout.Controls.Add(canvas,0,0);layout.Controls.Add(sidebar,1,0);
        var footer=new Panel{Dock=DockStyle.Fill};
        var actions=new FlowLayoutPanel{Dock=DockStyle.Right,Width=210,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        var ok=new Button{Text="OK",Width=95,Height=30,DialogResult=DialogResult.OK};
        var cancel=new Button{Text=SakiText.Cancel,Width=95,Height=30,DialogResult=DialogResult.Cancel};
        actions.Controls.AddRange(new Control[]{ok,cancel});footer.Controls.Add(actions);
        var zoom=canvas.View.Bar(canvas.ZoomCommand);zoom.Location=new Point(4,3);footer.Controls.Add(zoom);
        layout.Controls.Add(footer,0,1);layout.SetColumnSpan(footer,2);Controls.Add(layout);AcceptButton=ok;CancelButton=cancel;
        canvas.Recipe=Recipe;canvas.SetImage(new Bitmap(original));canvas.Picked+=Pick;
        canvas.HandleSelected+=delegate(int index){items.SelectedIndex=index;};canvas.HandleChanged+=Queue;
        canvas.StrokeFinished+=AddStroke;canvas.SpotFinished+=FinishSpot;canvas.SamplePicked+=PickColor;
        canvas.SpotCancelled+=delegate{if(!finished)RefreshSpot(SpotHelp());};
        canvas.Live+=delegate{if(enableBlur!=null)enableBlur();Queue();};
        canvas.View.Changed+=delegate{
            if(!detailRequested&&canvas.View.Level>1&&Math.Max(original.Width,original.Height)<1800){
                detailRequested=true;Queue();
            }
        };
        pulse.Tick+=delegate{pulse.Stop();RefreshImage();};
        refresh.Tick+=delegate{
            refresh.Stop();pulse.Stop();finalNeeded=true;draftNeeded=false;RefreshImage();
        };
        renderWorker.DoWork+=RenderJob;renderWorker.RunWorkerCompleted+=PreviewCompleted;
        BuildTool(tool);Shown+=delegate{Queue();};
    }
    bool IsMasks{get{return mode==SakiRetouchMode.Local||mode==SakiRetouchMode.Brush||mode==SakiRetouchMode.Sky;}}
    ComboBox BrushSelector(int selected,params string[] entries)
    {
        var combo=new ComboBox{Width=260,DropDownStyle=ComboBoxStyle.DropDownList};
        combo.Items.AddRange(entries);combo.SelectedIndex=selected;
        toolHeader.Controls.Add(combo);
        return combo;
    }
    ComboBox Choices(int selected,params string[] entries)
    {
        var combo=new ComboBox{Width=activePage==null?260:233,DropDownStyle=ComboBoxStyle.DropDownList};
        combo.Items.AddRange(entries);combo.SelectedIndex=selected;AddOption(combo);return combo;
    }
    CheckBox Tick(string name,bool value)
    {
        var check=new CheckBox{Text=name,Checked=value,AutoSize=true};
        AddOption(check);return check;
    }
    void SwitchTo(SakiRetouchMode next)
    {
        if(next==mode||canvas.Busy||finished)return;
        BuildTool(next);Queue();
    }
    void BuildTool(SakiRetouchMode next)
    {
        viewVersion++;options.SuspendLayout();toolHeader.SuspendLayout();
        try{
            loading=true;
            toolHelp.RemoveAll();
            while(toolHeader.Controls.Count!=0)toolHeader.Controls[0].Dispose();
            place=paint=erase=null;brushTools=null;
            while(options.Controls.Count!=0)options.Controls[0].Dispose();
            enableBlur=null;activePage=brushPage=null;pages=null;optionsRow=null;blurArea=null;
            canvas.View.LeavePan();
            mode=canvas.Mode=next;
            redoStrokes.Clear();pending=null;canvas.Pending=null;canvas.Selected=-1;
            canvas.Wand=null;picker=null;picking=null;
            canvas.Spot.Cancel();canvas.ClearSpotPointer();canvas.Spot.Mode=SakiSpotMode.Auto;
            canvas.Spot.Radius=.02f;canvas.Spot.Feather=.65f;mergeSpotSlider=false;
            canvas.Overlay=true;canvas.ShowMask=false;canvas.EraseBrush=canvas.SetFocus=false;
            canvas.InvalidateMask();maskToggle=null;invert=null;
            status=new Label{Width=261,Height=Font.Height*3+5,AutoSize=false,AutoEllipsis=true};
            items=null;
            if(IsMasks){
                var modes=new[]{SakiRetouchMode.Local,SakiRetouchMode.Brush,SakiRetouchMode.Sky};
                var selector=BrushSelector(Array.IndexOf(modes,mode),"Radial / Linear (M)",SakiText.AdjustmentBrush+" (K)","Sky Mask (S)");
                selector.SelectionChangeCommitted+=delegate{
                    SakiRetouchMode selected=modes[selector.SelectedIndex];
                    BeginInvoke((Action)delegate{SwitchTo(selected);});
                };
            }
            if(canvas.UsesBrush)BrushToolbar();
            options.Controls.Add(status);
            if(IsMasks||mode==SakiRetouchMode.Spot||mode==SakiRetouchMode.LensBlur){
                canvas.ShowMask=mode==SakiRetouchMode.Sky||mode==SakiRetouchMode.LensBlur;
                maskToggle=Tick(SakiText.ShowMaskOverlay,canvas.ShowMask);
                maskToggle.CheckedChanged+=delegate{viewVersion++;canvas.ShowMask=maskToggle.Checked;canvas.InvalidateMask();Queue();};
            }
            switch(mode){
                case SakiRetouchMode.WhiteBalance:status.Text=SakiText.ClickANeutralGrayOrWhite;break;
                case SakiRetouchMode.Aberration:BuildAberration();break;
                case SakiRetouchMode.Spot:BuildSpot();break;
                case SakiRetouchMode.RedEye:BuildEyes();break;
                default:
                    if(canvas.UsesBrush)BuildBrush();
                    else BuildLocal();
                    break;
            }
            if(mode!=SakiRetouchMode.Spot&&(items!=null||mode==SakiRetouchMode.LensBlur)){
                var guides=Tick(SakiText.ShowGuides,true);
                if(optionsRow!=null)optionsRow.Controls.Add(guides);
                guides.CheckedChanged+=delegate{canvas.Overlay=guides.Checked;canvas.Invalidate();};
            }
            var reset=new Button{Text=SakiText.ResetThisTool,Width=262,Height=28};
            reset.Click+=delegate{ResetTool();};options.Controls.Add(reset);
            toolHelp.SetToolTip(status,SakiText.PreviewBeforeLensCorrectionCropStraighten);
            if(!canvas.UsesBrush&&mode!=SakiRetouchMode.Local&&mode!=SakiRetouchMode.Spot)
                options.Controls.Add(new Label{Text=SakiText.PreviewBeforeLensCorrectionCropStraighten,Width=260,Height=Font.Height*3+5});
            loading=false;
            UpdateItems();
            if(mode!=SakiRetouchMode.Spot&&items!=null&&items.Items.Count>0)items.SelectedIndex=items.Items.Count-1;
            options.AutoScrollPosition=Point.Empty;
        }finally{loading=false;toolHeader.Visible=toolHeader.Controls.Count>0;toolHeader.ResumeLayout(true);options.ResumeLayout(true);}
    }
    NumericUpDown Number(string name,decimal min,decimal max,decimal value,decimal increment,int decimals)
    {
        var row=new TableLayoutPanel{Width=activePage==null?264:240,Height=28,ColumnCount=2,RowCount=1,Margin=new Padding(0,1,0,1)};
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,75));
        row.Controls.Add(new Label{Text=name,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        var n=new NumericUpDown{Minimum=min,Maximum=max,DecimalPlaces=decimals,Increment=increment,Value=value,Dock=DockStyle.Fill};row.Controls.Add(n,1,0);AddOption(row);return n;
    }
    readonly Stack<SakiBrushStroke> redoStrokes=new Stack<SakiBrushStroke>();
    Button undoStroke,redoStroke;
    CheckBox maskToggle,invert;
    NumericUpDown opacity;
    readonly ToolTip toolHelp=new ToolTip();
    SakiToolIcon place,paint,erase;
    ComboBox blurArea;
    FlowLayoutPanel brushTools,brushPage,activePage;
    TabControl pages;
    Control optionsRow;
    Action enableBlur;
    void AddOption(Control c)
    {
        (activePage??options).Controls.Add(c);
    }
    FlowLayoutPanel OptionPage(string title)
    {
        var tab=new TabPage(title){BackColor=Color.White,Padding=new Padding(3)};
        var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,
            Margin=Padding.Empty,WrapContents=false,BackColor=Color.White};
        tab.Controls.Add(flow);pages.TabPages.Add(tab);
        return flow;
    }
    SakiToolIcon Tool(SakiToolIcon.Symbol symbol,string text,int width)
    {
        var icon=new SakiToolIcon(symbol,text,false,true){Width=width,Height=32,Margin=Padding.Empty};
        toolHelp.SetToolTip(icon,text);brushTools.Controls.Add(icon);
        icon.Click+=delegate{
            if(canvas.Busy)return;
            if(picker!=null)picker.Checked=false;
            canvas.View.LeavePan();
            SelectBrush(icon==place,icon==erase);
            if(pages!=null)pages.SelectedIndex=1;
            status.Text=icon==place?SakiText.BlurFocusHint:icon==erase?SakiText.EraseHint:SakiText.PaintHint;
        };
        return icon;
    }
    void BrushToolbar()
    {
        if(mode==SakiRetouchMode.LensBlur)
            blurArea=BrushSelector((int)Recipe.Blur.Area,"Background","Sky Mask","Paint","Subject","Color Range");
        brushTools=new FlowLayoutPanel{Width=270,Height=34,Margin=Padding.Empty,WrapContents=false};
        toolHeader.Controls.Add(brushTools);
        place=Tool(SakiToolIcon.Symbol.FocusPoint,SakiText.SetFocus,106);
        paint=Tool(SakiToolIcon.Symbol.PaintBrush,"Paint",76);
        erase=Tool(SakiToolIcon.Symbol.Erase,"Erase",80);
        SelectBrush(mode==SakiRetouchMode.LensBlur&&Recipe.Blur.Area==SakiBlurArea.Background,false);
    }
    void SelectBrush(bool focus,bool remove)
    {
        bool background=mode==SakiRetouchMode.LensBlur&&Recipe.Blur.Area==SakiBlurArea.Background;
        place.Visible=background;
        paint.Width=background?76:130;erase.Width=background?80:130;
        canvas.SetFocus=background&&focus;
        canvas.EraseBrush=!canvas.SetFocus&&remove;
        place.Checked=canvas.SetFocus&&canvas.Wand==null;
        paint.Checked=!canvas.SetFocus&&!canvas.EraseBrush&&canvas.Wand==null;
        erase.Checked=canvas.EraseBrush&&canvas.Wand==null;
        canvas.Invalidate();
    }
    void BuildBrush()
    {
        bool blur=mode==SakiRetouchMode.LensBlur;
        var mask=canvas.BrushMask;
        status.Text=SakiText.DragToPaintRightDragTo;
        invert=Tick(SakiText.InvertMask,mask.Inverted);
        invert.CheckedChanged+=delegate{mask.Inverted=invert.Checked;Queue();};
        var flags=new FlowLayoutPanel{Width=266,Height=Font.Height+11,Margin=Padding.Empty,WrapContents=false};
        flags.Controls.AddRange(new Control[]{maskToggle,invert});options.Controls.Add(flags);
        pages=new TabControl{Width=264,Height=250,Margin=new Padding(0,2,0,3)};
        FlowLayoutPanel adjustments=OptionPage(blur?"Camera":SakiText.Controls);
        brushPage=OptionPage("Brush");
        if(blur)BuildBlur(adjustments);
        else{
            if(mode==SakiRetouchMode.Sky){
                BuildWand();ConfigureWand(Recipe.SkyPick,false);
                activePage=adjustments;
                var sensitivity=Number(SakiText.SkySensitivity,0,100,Math.Round((decimal)Recipe.SkySensitivity*100),1,0);
                sensitivity.ValueChanged+=delegate{Recipe.SkySensitivity=(float)sensitivity.Value/100;Queue();};
            }
            activePage=adjustments;BuildTone(mask);
        }
        activePage=brushPage;
        var size=Number(SakiText.RadiusShortSide,.1m,25,Math.Round((decimal)canvas.BrushRadius*100,1),.5m,1);
        var softness=Number(SakiText.Feather,0,100,Math.Round((decimal)canvas.BrushFeather*100),5,0);
        var density=Number("Opacity (%)",1,100,Math.Round((decimal)canvas.BrushOpacity*100),5,0);
        size.ValueChanged+=delegate{canvas.BrushRadius=(float)size.Value/100;canvas.Invalidate();};
        softness.ValueChanged+=delegate{canvas.BrushFeather=(float)softness.Value/100;canvas.Invalidate();};
        density.ValueChanged+=delegate{canvas.BrushOpacity=(float)density.Value/100;};
        var historyRow=new FlowLayoutPanel{Width=215,Height=32,WrapContents=false,Margin=Padding.Empty};
        undoStroke=new Button{Width=100,Height=26,Text=SakiText.UndoPaint};
        redoStroke=new Button{Width=100,Height=26,Text=SakiText.RedoPaint};
        historyRow.Controls.AddRange(new Control[]{undoStroke,redoStroke});AddOption(historyRow);
        activePage=null;options.Controls.Add(pages);
        undoStroke.Click+=delegate{StepBrush(false);};redoStroke.Click+=delegate{StepBrush(true);};
        RefreshBrushButtons();
    }
    SakiToolIcon picker;
    SakiWand picking;
    CheckBox contiguous;
    NumericUpDown tolerance;
    FlowLayoutPanel wandRow;
    Button clearSelection;
    bool syncingPicker;
    void BuildWand()
    {
        wandRow=new FlowLayoutPanel{Width=263,Height=32,WrapContents=false,Margin=Padding.Empty};
        picker=new SakiToolIcon(SakiToolIcon.Symbol.Wand,"Magic Wand",true,true){
            Width=157,Height=30,Margin=Padding.Empty};
        toolHelp.SetToolTip(picker,"Magic Wand (W)");
        clearSelection=new Button{Text=SakiText.ClearPick,Width=98,Height=27,Margin=new Padding(2)};
        wandRow.Controls.AddRange(new Control[]{picker,clearSelection});options.Controls.Add(wandRow);
        activePage=brushPage;
        tolerance=Number(SakiText.WandTolerance,0,100,25,1,0);
        contiguous=Tick(SakiText.WandContiguous,true);
        activePage=null;
        picker.CheckedChanged+=delegate{
            if(syncingPicker)return;
            if(picker.Checked){canvas.View.LeavePan();pages.SelectedIndex=1;}
            SetPickerState();
        };
        tolerance.ValueChanged+=delegate{if(syncingPicker||picking==null)return;picking.Tolerance=(int)tolerance.Value;Queue();};
        contiguous.CheckedChanged+=delegate{if(syncingPicker||picking==null)return;picking.Contiguous=contiguous.Checked;Queue();};
        clearSelection.Click+=delegate{
            if(picking==null)return;
            picking.Seeds.Clear();clearSelection.Enabled=false;SetPickerState();Queue();
        };
    }
    void ConfigureWand(SakiWand pick,bool active)
    {
        syncingPicker=true;
        try{
            picking=pick;wandRow.Visible=pick!=null;
            if(pick!=null){
                tolerance.Value=pick.Tolerance;contiguous.Checked=pick.Contiguous;
                clearSelection.Enabled=pick.Seeds.Count>0;
            }
            picker.Checked=pick!=null&&active;
        }finally{syncingPicker=false;}
        SetPickerState();
    }
    void SetPickerState()
    {
        canvas.Wand=picker.Checked?picking:null;
        bool subject=picking==Recipe.Blur.SubjectPick;
        tolerance.Parent.Visible=picking!=null&&(picker.Checked||picking.Seeds.Count>0||subject);
        contiguous.Visible=picking!=null&&!subject&&(picker.Checked||picking.Seeds.Count>0);
        if(canvas.Wand!=null){
            status.Text=subject?SakiText.SubjectHint:SakiText.PickHint;
            canvas.SetFocus=false;
        }else if(mode==SakiRetouchMode.Sky)status.Text=SakiText.SkyHint;
        else status.Text=Recipe.Blur.Area==SakiBlurArea.Background?SakiText.BlurFocusHint:
            Recipe.Blur.Area==SakiBlurArea.Sky?SakiText.BlurSkyHint:SakiText.BlurPaintHint;
        SelectBrush(canvas.SetFocus,canvas.EraseBrush);
    }
    void PickColor(PointF point,bool remove)
    {
        if(picking==null)return;
        if(picking.Seeds.Count>=SakiWand.Limit){status.Text=SakiText.PickLimit;return;}
        if(remove&&picking.Seeds.Count==0&&picking!=Recipe.Blur.SubjectPick)return;
        if(enableBlur!=null)enableBlur();
        picking.Seeds.Add(new SakiWandSeed(point,remove));
        clearSelection.Enabled=true;Queue();
    }
    void BuildBlur(FlowLayoutPanel adjustments)
    {
        var blur=Recipe.Blur;
        var lens=blur.Camera;
        var area=blurArea;
        BuildWand();
        var camera=Tick("Camera · Bokeh",lens.Enabled);
        var checks=new FlowLayoutPanel{Width=266,Height=Font.Height+11,Margin=Padding.Empty,WrapContents=false};
        checks.Controls.Add(camera);options.Controls.Add(checks);optionsRow=checks;
        var aperture=Number("F-Stop (f/)",1,32,(decimal)lens.FStop,.1m,1);
        Slider(aperture,310);
        activePage=adjustments;
        var amount=Number(SakiText.BlurAmount,0,100,Math.Round((decimal)blur.Aperture*100),1,0);
        bool autoStart=blur.Aperture==0;
        enableBlur=delegate{
            if(!autoStart)return;
            autoStart=false;camera.Checked=true;
            if(amount.Value==0)amount.Value=100;
        };
        Action optics=delegate{
            camera.Checked=true;
            if(amount.Value==0)amount.Value=100;
            Queue();
        };
        camera.CheckedChanged+=delegate{
            autoStart=false;lens.Enabled=camera.Checked;
            if(camera.Checked&&amount.Value==0)amount.Value=100;
            Queue();
        };
        amount.ValueChanged+=delegate{
            blur.Aperture=(float)amount.Value/100;
            if(autoStart&&blur.Aperture>0)enableBlur();
            Queue();
        };
        aperture.ValueChanged+=delegate{lens.FStop=(float)aperture.Value;optics();};
        BuildCamera(lens,optics);
        activePage=brushPage;
        var focus=Number(SakiText.FocusRadius,1,100,Math.Round((decimal)blur.Radius*100),1,0);
        var transition=Number("Focus feather (%)",0,100,Math.Round((decimal)blur.Feather*100),1,0);
        Action configure=delegate{
            bool background=blur.Area==SakiBlurArea.Background;
            focus.Parent.Visible=transition.Parent.Visible=background;
            canvas.View.LeavePan();
            ConfigureWand(blur.Area==SakiBlurArea.Sky?Recipe.SkyPick:
                blur.Area==SakiBlurArea.Color?blur.ColorPick:blur.Area==SakiBlurArea.Subject?blur.SubjectPick:null,
                blur.Area==SakiBlurArea.Subject||blur.Area==SakiBlurArea.Color);
            SelectBrush(background,false);
        };
        area.SelectedIndexChanged+=delegate{
            viewVersion++;blur.Area=(SakiBlurArea)area.SelectedIndex;configure();RefreshBrushButtons();
            enableBlur();Queue();
        };
        focus.ValueChanged+=delegate{blur.Radius=(float)focus.Value/100;enableBlur();Queue();};
        transition.ValueChanged+=delegate{blur.Feather=(float)transition.Value/100;enableBlur();Queue();};
        configure();
    }
    TrackBar Slider(NumericUpDown number,int steps)
    {
        var slider=new TrackBar{Minimum=0,Maximum=steps,AutoSize=false,Height=24,Width=210,TickStyle=TickStyle.None,
            Margin=new Padding(0,0,0,1),SmallChange=1,LargeChange=Math.Max(1,steps/10)};
        bool sync=false;
        Action show=delegate{
            sync=true;
            try{slider.Value=(int)Math.Round((number.Value-number.Minimum)*steps/(number.Maximum-number.Minimum));}
            finally{sync=false;}
        };
        number.ValueChanged+=delegate{if(!sync)show();};
        slider.ValueChanged+=delegate{
            if(sync)return;
            sync=true;
            try{number.Value=Math.Round(number.Minimum+slider.Value*(number.Maximum-number.Minimum)/steps,number.DecimalPlaces);}
            finally{sync=false;}
        };
        show();slider.Width=260;AddOption(slider);return slider;
    }
    void BuildCamera(SakiOptics lens,Action optics)
    {
        var focal=Number("Focal length (mm)",14,300,lens.Focal,1,0);
        var focus=Number(SakiText.SubjectMeters,.5m,100,(decimal)lens.Focus,.1m,1);
        var background=Number(SakiText.BackgroundMeters,.6m,500,(decimal)lens.Background,.5m,1);
        background.Minimum=focus.Value+.1m;
        var iris=Choices(lens.Blades==6?1:lens.Blades==8?2:0,SakiText.RoundIris,"Bokeh · 6 blades","Bokeh · 8 blades");
        var highlights=Number("Bokeh highlights",0,100,lens.Highlights,5,0);
        focal.ValueChanged+=delegate{lens.Focal=(int)focal.Value;optics();};
        focus.ValueChanged+=delegate{
            background.Minimum=focus.Value+.1m;lens.Focus=(float)focus.Value;
            lens.Background=(float)background.Value;optics();
        };
        background.ValueChanged+=delegate{lens.Background=(float)background.Value;optics();};
        iris.SelectedIndexChanged+=delegate{lens.Blades=iris.SelectedIndex==1?6:iris.SelectedIndex==2?8:0;optics();};
        highlights.ValueChanged+=delegate{lens.Highlights=(int)highlights.Value;optics();};
    }
    void BuildTone(SakiBrushMask mask)
    {
        var tone=mask.Tone;
        exposure=Number(SakiText.ExposureEv,-4,4,Math.Round((decimal)tone.Exposure,1),.1m,1);
        contrast=Number(SakiText.Contrast,-100,100,Math.Round((decimal)tone.Contrast*100),5,0);
        saturation=Number(SakiText.Saturation,-100,100,Math.Round((decimal)tone.Saturation*100),5,0);
        temperature=Number(SakiText.Temperature,-100,100,Math.Round((decimal)tone.Temperature*100),5,0);
        clarity=Number(SakiText.Clarity,-100,100,Math.Round((decimal)tone.Clarity*100),5,0);
        foreach(var n in new[]{exposure,contrast,saturation,temperature,clarity})
            n.ValueChanged+=delegate{
                mask.Tone=new SakiMaskTone((float)exposure.Value,(float)contrast.Value/100,
                    (float)saturation.Value/100,(float)temperature.Value/100,(float)clarity.Value/100,0);Queue();
            };
    }
    bool PaintOnly{get{return mode==SakiRetouchMode.Brush||
        (mode==SakiRetouchMode.LensBlur&&Recipe.Blur.Area==SakiBlurArea.Paint);}}
    void AddStroke(SakiBrushStroke stroke)
    {
        if(finished)return;
        var mask=canvas.BrushMask;
        if(stroke.Erase&&mask.Empty&&PaintOnly)return;
        mask.Strokes.Add(stroke);redoStrokes.Clear();BrushChanged();
    }
    void StepBrush(bool redo)
    {
        if(canvas.Busy)return;
        var strokes=canvas.BrushMask.Strokes;
        if(redo&&redoStrokes.Count>0)strokes.Add(redoStrokes.Pop());
        else if(!redo&&strokes.Count>0){
            redoStrokes.Push(strokes[strokes.Count-1]);strokes.RemoveAt(strokes.Count-1);
        }
        BrushChanged();
    }
    void RefreshBrushButtons()
    {
        var mask=canvas.BrushMask;
        undoStroke.Enabled=!mask.Empty;redoStroke.Enabled=redoStrokes.Count>0;
        invert.Enabled=!PaintOnly||!mask.Empty;
        if(!invert.Enabled)invert.Checked=false;
    }
    void BrushChanged()
    {
        viewVersion++;RefreshBrushButtons();
        var mask=canvas.BrushMask;
        if(mask.PointCount()>=SakiBrushMask.MaxPoints||mask.Strokes.Count>=SakiBrushMask.MaxStrokes)
            status.Text=SakiText.MaskLimitReachedUndoAStroke;
        else status.Text=SakiText.Strokes+mask.Strokes.Count+SakiText.RightDragToEraseCtrlZ;
        Queue();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys)
    {
        int command=SakiZoomView.Shortcut(keys);
        if(command>=0){canvas.ZoomCommand(command);return true;}
        if(mode==SakiRetouchMode.Spot&&keys==Keys.H){spotGuides.Checked=!spotGuides.Checked;return true;}
        if(mode==SakiRetouchMode.Spot&&keys==Keys.Delete&&(canvas.ContainsFocus||items.ContainsFocus)){
            RemoveSpot();return true;
        }
        if(mode==SakiRetouchMode.Spot&&(keys==(Keys.Control|Keys.Z)||keys==(Keys.Control|Keys.Y))){
            SpotHistory(keys==(Keys.Control|Keys.Y));return true;
        }
        if(picker!=null&&picking!=null&&keys==Keys.W){if(!canvas.Busy)picker.Checked=!picker.Checked;return true;}
        if(canvas.Wand!=null&&keys==(Keys.Control|Keys.Z)&&canvas.Wand.Seeds.Count>0){
            var seeds=canvas.Wand.Seeds;seeds.RemoveAt(seeds.Count-1);clearSelection.Enabled=seeds.Count>0;Queue();return true;
        }
        if(keys==Keys.O&&maskToggle!=null){maskToggle.Checked=!maskToggle.Checked;return true;}
        if(IsMasks){
            if(keys==Keys.K){SwitchTo(SakiRetouchMode.Brush);return true;}
            if(keys==Keys.M){SwitchTo(SakiRetouchMode.Local);return true;}
            if(keys==Keys.S){SwitchTo(SakiRetouchMode.Sky);return true;}
        }
        if(canvas.UsesBrush){
            if(keys==(Keys.Control|Keys.Z)){StepBrush(false);return true;}
            if(keys==(Keys.Control|Keys.Y)){StepBrush(true);return true;}
        }
        return base.ProcessCmdKey(ref msg,keys);
    }

    void BuildAberration()
    {
        status.Text=SakiText.AlignRedAndBlueWithGreen;
        red=Number("Red scale (%)",-3,3,(decimal)Recipe.RedScale*100,.05m,2);blue=Number("Blue scale (%)",-3,3,(decimal)Recipe.BlueScale*100,.05m,2);
        defringe=Number("Defringe (%)",0,100,Math.Round((decimal)Recipe.Defringe*100),5,0);
        red.ValueChanged+=delegate{if(!loading){Recipe.RedScale=(float)red.Value/100;Queue();}};
        blue.ValueChanged+=delegate{if(!loading){Recipe.BlueScale=(float)blue.Value/100;Queue();}};
        defringe.ValueChanged+=delegate{if(!loading){Recipe.Defringe=(float)defringe.Value/100;Queue();}};
    }
    readonly SakiSpotHistory spotHistory=new SakiSpotHistory();
    Button undoSpot,redoSpot;
    CheckBox spotGuides;
    bool mergeSpotSlider;
    string SpotHelp()
    {
        if(canvas.Spot.Mode==SakiSpotMode.Auto)return SakiText.HealHint;
        return canvas.Spot.Mode==SakiSpotMode.Sample?SakiText.SpotSampleHint:SakiText.SpotCloneHint;
    }
    void BuildSpot()
    {
        var tool=BrushSelector(0,"Heal · Auto","Heal · Sample","Clone");
        var key=new Panel{Width=258,Height=Font.Height+14,BackColor=Color.FromArgb(20,28,37)};
        key.Paint+=delegate(object sender,PaintEventArgs e){
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int cy=key.Height/2;
            using(var pen=new Pen(Color.FromArgb(71,215,255),1.7f)){
                pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
                g.DrawEllipse(pen,12,cy-7,14,14);
                pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Solid;
                g.DrawLine(pen,102,cy,149,cy);g.DrawLine(pen,141,cy-5,149,cy);g.DrawLine(pen,141,cy+5,149,cy);
                pen.Color=Color.White;g.DrawEllipse(pen,166,cy-7,14,14);
            }
            TextRenderer.DrawText(g,SakiText.SpotSource,key.Font,new Rectangle(31,0,69,key.Height),Color.FromArgb(71,215,255),TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g,SakiText.SpotTarget,key.Font,new Rectangle(185,0,72,key.Height),Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        };
        key.Visible=false;canvas.Overlay=false;
        options.Controls.Add(key);
        spotGuides=new CheckBox{Text=SakiText.ShowGuides+" (H)",AutoSize=true,Checked=false};
        spotGuides.CheckedChanged+=delegate{
            key.Visible=canvas.Overlay=spotGuides.Checked;
            canvas.ClearSpotPointer();
        };
        var flags=new FlowLayoutPanel{Width=270,Height=Font.Height+13,WrapContents=false,Margin=Padding.Empty};
        flags.Controls.AddRange(new Control[]{spotGuides,maskToggle});options.Controls.Add(flags);
        radius=Number(SakiText.RadiusShortSide,.2m,15,2,.2m,1);
        SpotSlider(radius,148);
        feather=Number(SakiText.Feather,5,100,65,5,0);
        SpotSlider(feather,95);
        var history=new FlowLayoutPanel{Width=264,Height=34,WrapContents=false,Margin=Padding.Empty};
        undoSpot=new Button{Width=125,Height=27,Text=SakiText.Undo};
        redoSpot=new Button{Width=125,Height=27,Text=SakiText.Redo};
        undoSpot.Click+=delegate{SpotHistory(false);};redoSpot.Click+=delegate{SpotHistory(true);};
        history.Controls.AddRange(new Control[]{undoSpot,redoSpot});options.Controls.Add(history);
        BuildList();
        tool.SelectedIndexChanged+=delegate{
            canvas.Spot.Cancel();canvas.ClearSpotPointer();items.ClearSelected();
            canvas.Spot.Mode=(SakiSpotMode)tool.SelectedIndex;
            spotGuides.Checked=canvas.Spot.Mode!=SakiSpotMode.Auto;
            RefreshSpot(SpotHelp());
        };
        status.Height=Font.Height*4+4;
        status.Text=SpotHelp();UpdateSpotButtons();
        radius.ValueChanged+=delegate{ChangeSpot();};feather.ValueChanged+=delegate{ChangeSpot();};
    }
    void SpotSlider(NumericUpDown value,int steps)
    {
        var slider=Slider(value,steps);
        slider.MouseDown+=delegate{mergeSpotSlider=false;};
        slider.MouseCaptureChanged+=delegate{mergeSpotSlider=false;};
        slider.MouseUp+=delegate{mergeSpotSlider=false;};
        value.ValueChanged+=delegate{
            if(!slider.Capture)mergeSpotSlider=false;
        };
        slider.ValueChanged+=delegate{if(slider.Capture)mergeSpotSlider=true;};
    }
    void UpdateSpotButtons()
    {
        undoSpot.Enabled=canvas.Spot.Waiting||spotHistory.CanUndo;
        redoSpot.Enabled=!canvas.Spot.Waiting&&spotHistory.CanRedo;
    }
    void RefreshSpot(string message)
    {
        viewVersion++;status.Text=message;UpdateSpotButtons();
        canvas.ClearSpotPointer();Queue();
    }
    void SelectSpot(int index)
    {
        UpdateItems();
        if(index>=0&&index<items.Items.Count){items.SelectedIndex=index;canvas.Selected=index;canvas.InvalidateMask();}
        RefreshSpot(index<0?SpotHelp():SakiText.SpotAddedDragHandlesToMove);
    }
    void SpotHistory(bool redo)
    {
        if(canvas.Busy)return;
        if(canvas.Spot.Waiting){canvas.CancelSpot();return;}
        if(redo?!spotHistory.CanRedo:!spotHistory.CanUndo)return;
        SelectSpot(spotHistory.Step(Recipe.Spots,redo));
    }
    void RemoveSpot()
    {
        int i=items.SelectedIndex;
        if(i<0||canvas.Busy)return;
        spotHistory.Apply(Recipe.Spots,i,null);SelectSpot(-1);
    }
    void FinishSpot(int index,SakiSpot spot)
    {
        if(finished)return;
        if(canvas.Spot.Waiting){
            items.ClearSelected();RefreshSpot(SakiText.SpotAwaitTarget);return;
        }
        if(spot==null){RefreshSpot(index>=0?SakiText.SpotAddedDragHandlesToMove:SpotHelp());return;}
        if(index<0){
            int used=spot.Trail.Length;
            foreach(var item in Recipe.Spots)used+=item.Trail.Length;
            if(Recipe.Spots.Count>=10000||used>SakiBrushMask.MaxPoints){
                RefreshSpot(SakiText.MaskLimitReachedUndoAStroke);return;
            }
            index=Recipe.Spots.Count;
        }
        spotHistory.Apply(Recipe.Spots,index,spot);SelectSpot(index);
    }
    void BuildEyes()
    {
        status.Text=SakiText.ClickThePupilWheelToZoom;
        radius=Number(SakiText.RadiusShortSide,.1m,15,.8m,.1m,1);
        eyeStrength=Number(SakiText.Strength,0,100,100,5,0);
        BuildList();radius.ValueChanged+=delegate{ChangeEye();};eyeStrength.ValueChanged+=delegate{ChangeEye();};
    }
    void LoadEye()
    {
        if(loading||items.SelectedIndex<0)return;
        SakiRedEye eye=Recipe.Eyes[items.SelectedIndex];loading=true;
        try{radius.Value=Math.Max(radius.Minimum,Math.Min(radius.Maximum,Math.Round((decimal)eye.Radius*100,1)));eyeStrength.Value=Math.Round((decimal)eye.Strength*100);}finally{loading=false;}
    }
    void ChangeEye()
    {
        if(loading||items.SelectedIndex<0)return;
        int i=items.SelectedIndex;Recipe.Eyes[i]=new SakiRedEye(Recipe.Eyes[i].Center,(float)radius.Value/100,(float)eyeStrength.Value/100);Queue();
    }
    void BuildLocal()
    {
        status.Text=SakiText.DragFromCenterStartToEnd;
        shape=new ComboBox{Width=210,DropDownStyle=ComboBoxStyle.DropDownList};shape.Items.AddRange(new object[]{"Radial mask","Linear gradient"});shape.SelectedIndex=0;options.Controls.Add(shape);
        exposure=Number(SakiText.ExposureEv,-4,4,.5m,.1m,1);contrast=Number(SakiText.Contrast,-100,100,0,5,0);saturation=Number(SakiText.Saturation,-100,100,0,5,0);temperature=Number(SakiText.Temperature,-100,100,0,5,0);clarity=Number(SakiText.Clarity,-100,100,0,5,0);feather=Number("Radial feather (%)",5,100,70,5,0);
        opacity=Number("Opacity (%)",0,100,100,1,0);
        invert=Tick(SakiText.InvertMask,false);
        var add=new Button{Width=210,Height=26,Text=SakiText.NewMaskAction};options.Controls.Add(add);
        Action create=delegate{
            if(loading)return;
            pending=null;canvas.Pending=null;items.ClearSelected();canvas.Selected=-1;
            feather.Enabled=shape.SelectedIndex==0;
            status.Text=SakiText.DragFromCenterStartToEnd;canvas.InvalidateMask();
        };
        shape.SelectedIndexChanged+=delegate{create();};
        add.Click+=delegate{create();};
        invert.CheckedChanged+=delegate{ChangeMask();};
        opacity.ValueChanged+=delegate{ChangeMask();};
        BuildList();
        foreach(NumericUpDown n in new[]{exposure,contrast,saturation,temperature,clarity,feather})n.ValueChanged+=delegate{ChangeMask();};
    }
    void BuildList()
    {
        int width=mode==SakiRetouchMode.Spot?256:210;
        items=new ListBox{Width=width,Height=86};options.Controls.Add(items);
        var remove=new Button{Text=SakiText.RemoveSelected,Width=width,Height=28};options.Controls.Add(remove);
        remove.Click+=delegate{
            int i=items.SelectedIndex;if(i<0)return;
            if(mode==SakiRetouchMode.Spot){RemoveSpot();return;}
            if(mode==SakiRetouchMode.RedEye)Recipe.Eyes.RemoveAt(i);else Recipe.Masks.RemoveAt(i);
            UpdateItems();Queue();
        };
        items.SelectedIndexChanged+=delegate{
            canvas.Selected=items.SelectedIndex;canvas.InvalidateMask();
            if(loading)return;
            if(canvas.Selected>=0){pending=null;canvas.Pending=null;}
            if(mode==SakiRetouchMode.Spot)LoadSpot();else if(mode==SakiRetouchMode.RedEye)LoadEye();else LoadMask();
        };
    }
    void UpdateItems()
    {
        if(mode!=SakiRetouchMode.Spot&&mode!=SakiRetouchMode.Local&&mode!=SakiRetouchMode.RedEye)return;
        loading=true;canvas.Selected=-1;try{items.Items.Clear();int count=mode==SakiRetouchMode.Spot?Recipe.Spots.Count:mode==SakiRetouchMode.RedEye?Recipe.Eyes.Count:Recipe.Masks.Count;for(int i=0;i<count;i++)items.Items.Add(mode==SakiRetouchMode.Spot?(Recipe.Spots[i].Heal?"Heal ":"Clone ")+(i+1):mode==SakiRetouchMode.RedEye?"Eye "+(i+1):(Recipe.Masks[i].Radial?"Radial ":"Linear ")+(i+1));}finally{loading=false;}
    }
    void LoadSpot()
    {
        if(loading||items.SelectedIndex<0)return;
        if(canvas.Spot.Waiting)canvas.CancelSpot();
        canvas.ClearSpotPointer();
        status.Text=SakiText.SpotAddedDragHandlesToMove;
        SakiSpot spot=Recipe.Spots[items.SelectedIndex];loading=true;
        try{radius.Value=Math.Max(radius.Minimum,Math.Min(radius.Maximum,Math.Round((decimal)spot.Radius*100,1)));feather.Value=Math.Max(feather.Minimum,Math.Min(feather.Maximum,Math.Round((decimal)spot.Feather*100)));}finally{loading=false;}
    }
    void ChangeSpot()
    {
        canvas.Spot.Radius=(float)radius.Value/100;canvas.Spot.Feather=(float)feather.Value/100;
        canvas.InvalidateMask();
        if(loading||items.SelectedIndex<0||canvas.Busy)return;
        int i=items.SelectedIndex;SakiSpot old=Recipe.Spots[i];
        var revised=new SakiSpot(old.Target,old.Source,canvas.Spot.Radius,canvas.Spot.Feather,old.Heal,old.Trail);
        spotHistory.Apply(Recipe.Spots,i,revised,mergeSpotSlider);
        UpdateSpotButtons();Queue();
    }
    void LoadMask()
    {
        if(loading||mode!=SakiRetouchMode.Local||items.SelectedIndex<0)return;
        SakiMask m=Recipe.Masks[items.SelectedIndex];loading=true;
        try{exposure.Value=Math.Max(exposure.Minimum,Math.Min(exposure.Maximum,Math.Round((decimal)m.Exposure,1)));contrast.Value=Math.Round((decimal)m.Contrast*100);saturation.Value=Math.Round((decimal)m.Saturation*100);temperature.Value=Math.Round((decimal)m.Temperature*100);clarity.Value=Math.Round((decimal)m.Clarity*100);feather.Value=Math.Round((decimal)m.Feather*100);shape.SelectedIndex=m.Radial?0:1;
            feather.Enabled=m.Radial;invert.Checked=m.Inverted;opacity.Value=Math.Round((decimal)m.Opacity*100);
        }finally{loading=false;}
    }
    SakiMask MakeMask(PointF a,PointF b,bool radial)
    {
        var tone=new SakiMaskTone((float)exposure.Value,(float)contrast.Value/100,
            (float)saturation.Value/100,(float)temperature.Value/100,(float)clarity.Value/100,(float)feather.Value/100);
        return new SakiMask(a,b,radial,tone,invert.Checked,(float)opacity.Value/100);
    }
    void ChangeMask()
    {if(loading||items.SelectedIndex<0)return;int i=items.SelectedIndex;SakiMask old=Recipe.Masks[i];Recipe.Masks[i]=MakeMask(old.Start,old.End,old.Radial);Queue();}
    void Pick(PointF p)
    {
        if(mode==SakiRetouchMode.WhiteBalance){
            try{status.Text=SakiRetouchEngine.Neutral(original,raw,p,Recipe)?SakiText.NeutralSampleAppliedClickAgainTo:SakiText.SampleTooDarkOrClippedChoose;Queue();}
            catch(Exception ex){status.Text=SakiText.WhiteBalanceFailed+ex.Message;}return;
        }
        if(mode==SakiRetouchMode.Aberration)return;
        if(mode==SakiRetouchMode.RedEye){
            Recipe.Eyes.Add(new SakiRedEye(p,(float)radius.Value/100,(float)eyeStrength.Value/100));
            UpdateItems();items.SelectedIndex=items.Items.Count-1;Queue();return;
        }
        if(!pending.HasValue){items.ClearSelected();pending=p;canvas.Pending=p;canvas.Invalidate();status.Text=SakiText.NowClickTheMaskEndRadius;return;}
        PointF a=pending.GetValueOrDefault();pending=null;canvas.Pending=null;
        if(Math.Abs(a.X-p.X)+Math.Abs(a.Y-p.Y)<.002f){status.Text=SakiText.ChooseTwoDistinctPoints;canvas.Invalidate();return;}
        Recipe.Masks.Add(MakeMask(a,p,shape.SelectedIndex==0));status.Text=SakiText.MaskAddedDragHandlesToMove;
        UpdateItems();items.SelectedIndex=items.Items.Count-1;Queue();
    }
    void ResetTool()
    {
        viewVersion++;pending=null;canvas.Pending=null;
        if(mode==SakiRetouchMode.WhiteBalance)Recipe.Red=Recipe.Green=Recipe.Blue=1;
        else if(mode==SakiRetouchMode.Aberration){loading=true;try{red.Value=blue.Value=defringe.Value=0;Recipe.RedScale=Recipe.BlueScale=Recipe.Defringe=0;}finally{loading=false;}}
        else if(canvas.UsesBrush){
            if(mode==SakiRetouchMode.Brush)Recipe.Brush=new SakiBrushMask();
            if(mode==SakiRetouchMode.Sky){Recipe.Sky=new SakiBrushMask{Tone=new SakiMaskTone()};Recipe.SkySensitivity=.5f;Recipe.SkyPick=new SakiWand();}
            if(mode==SakiRetouchMode.LensBlur)Recipe.Blur=new SakiLensBlur();
            BuildTool(mode);Queue();return;
        }
        else if(mode==SakiRetouchMode.Spot){Recipe.Spots.Clear();spotHistory.Clear();BuildTool(mode);Queue();return;}
        else if(mode==SakiRetouchMode.RedEye)Recipe.Eyes.Clear();else Recipe.Masks.Clear();
        UpdateItems();Queue();
    }
    void Queue()
    {
        if(finished||loading)return;
        requested++;
        if(mode==SakiRetouchMode.Sky||mode==SakiRetouchMode.LensBlur)canvas.Invalidate();
        else canvas.InvalidateMask();
        draftNeeded=true;finalNeeded=false;
        if(!pulse.Enabled&&!renderWorker.IsBusy)pulse.Start();
        refresh.Stop();refresh.Start();
    }
    void RefreshImage()
    {
        if(finished||renderWorker.IsBusy||(!draftNeeded&&!finalNeeded))return;
        var job=new ToolPreviewJob{Revision=requested,Settings=globalSettings.Copy(),Detail=detailRequested,
            Quick=!finalNeeded,ViewVersion=viewVersion};
        draftNeeded=finalNeeded=false;
        try{
            job.Settings.Lens=new SakiLensEdit();
            job.Settings.Retouch=new Dictionary<string,SakiRetouchRecipe>(StringComparer.OrdinalIgnoreCase);
            var edit=Recipe.Copy();canvas.AddLiveEdits(edit);
            if(canvas.ShowMask){
                if(mode==SakiRetouchMode.Sky)edit.SkyPreview=delegate(byte[] map){job.Mask=map;};
                if(mode==SakiRetouchMode.LensBlur)edit.BlurPreview=delegate(byte[] map){job.Mask=map;};
            }
            job.Settings.Retouch[Path.GetFullPath(path)]=edit;
            if(job.Quick){
                job.Settings.UseGpu=false;
                bool blur=mode==SakiRetouchMode.LensBlur;
                if(blur&&edit.Sky.Tone.Neutral)edit.Selection=selection;
                job.Side=blur?420:520;
                if(canvas.View.Level>1)job.Side=blur?640:mode==SakiRetouchMode.Spot?1100:800;
                if(canvas.UsesBrush&&canvas.BrushRadius<.006f)job.Side=Math.Max(job.Side,800);
                if(!job.Detail||!detailReady)job.Input=SakiDraft.Reduce(original,job.Side);
            }else if(raw==null&&!job.Detail)job.Input=new Bitmap(original);
            activeJob=job;renderWorker.RunWorkerAsync(job);
        }catch(Exception ex){if(job.Input!=null)job.Input.Dispose();activeJob=null;status.Text=SakiText.PreviewError+ex.Message;}
    }
    bool detailRequested,detailReady;
    SakiRawFrame detailRaw;
    Bitmap detailPhoto;
    void DisposePreviews()
    {
        if(detailPhoto!=null){detailPhoto.Dispose();detailPhoto=null;}
        detailRaw=null;renderWorker.Dispose();
    }
    ToolPreviewJob activeJob;
    void RenderJob(object sender,System.ComponentModel.DoWorkEventArgs e)
    {
        ToolPreviewJob job=(ToolPreviewJob)e.Argument;
        try{
            if(job.Quick){
                if(job.Input==null){
                    if(detailPhoto==null)detailPhoto=detailRaw.BaseBitmap(job.Settings.StandardRaw);
                    job.Input=SakiDraft.Reduce(detailPhoto,job.Side);
                }
                job.Output=new SakiPhotoEngine(job.Settings).Render(job.Input,path);
            }
            else if(raw!=null){
                if(job.Detail&&detailRaw==null)detailRaw=SakiRaw.Decode(path,1800);
                SakiRawFrame f=(job.Detail?detailRaw:raw).Copy();
                new SakiRawEngine(job.Settings).Render(f,path);job.Output=f.Bitmap8();
            }else{
                if(job.Detail&&detailPhoto==null)detailPhoto=SakiImageIO.SakiPhotoThumbnail(path,1800);
                job.Output=new SakiPhotoEngine(job.Settings).Render(job.Detail?detailPhoto:job.Input,path);
            }
            if(job.Mask!=null){
                int width=job.Output.Width;
                job.Overlay=SakiBrushCoverage.Overlay(job.Output.Size,delegate(int x,int y){return job.Mask[y*width+x]/255f;});
            }
        }catch(Exception ex){job.Error=ex;}
        finally{if(job.Input!=null){job.Input.Dispose();job.Input=null;}}
    }
    void PreviewCompleted(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e)
    {
        ToolPreviewJob job=activeJob;activeJob=null;if(job==null)return;
        try{
            if(job.Detail&&!job.Quick&&job.Error==null&&e.Error==null)detailReady=true;
            bool current=job.Revision==requested;
            if(!finished&&job.ViewVersion==viewVersion&&(current||(job.Quick&&draftNeeded))){
                Exception failure=e.Error??job.Error;
                if(failure!=null)status.Text=SakiText.PreviewError+failure.Message;
                else if(job.Output!=null){canvas.SetImage(job.Output,job.Overlay);job.Output=job.Overlay=null;}
            }
        }finally{
            if(job.Output!=null)job.Output.Dispose();
            if(job.Overlay!=null)job.Overlay.Dispose();
            if(finished)DisposePreviews();
        }
        if(!finished&&(draftNeeded||finalNeeded))RefreshImage();
    }
    protected override void Dispose(bool disposing){if(disposing&&!finished){finished=true;toolHelp.Dispose();pulse.Stop();pulse.Dispose();refresh.Stop();refresh.Dispose();if(!renderWorker.IsBusy)DisposePreviews();}base.Dispose(disposing);}
}

#endregion

#region Smart Colorization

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
            throw new IOException(SakiText.SourceChangedSinceColorizationResetThe);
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
        if(seededCells==0)throw new InvalidOperationException(SakiText.PaintAtLeastOneColorOn);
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
        ClampSolution(values);
    }
    double InitializeResidual(float[] rhs)
    {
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
    internal int Mode;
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
    readonly Button ink=new Button{Text=SakiText.ChooseColor,Dock=DockStyle.Fill};
    readonly Button solve=new Button{Text="Colorize / Preview",Dock=DockStyle.Fill,BackColor=Color.FromArgb(192,0,108),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
    readonly Button save=new Button{Text=SakiText.ApplyToPhoto,Dock=DockStyle.Fill,Enabled=false};
    readonly Button stop=new Button{Text=SakiText.CancelProcessing,Dock=DockStyle.Fill,Enabled=false};
    readonly Button close=new Button{Text=SakiText.Cancel,Dock=DockStyle.Fill,DialogResult=DialogResult.Cancel};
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
        using(Bitmap thumb=SakiImageIO.SakiPhotoThumbnail(path,1200))plane=new SakiColorPlane(thumb);
        gray=SakiColorRender.GrayPreview(plane);canvas=new SakiColorCanvas(gray){Dock=DockStyle.Fill,Margin=Padding.Empty};
        Text="SAKI | Smart Colorization - "+Path.GetFileName(path);
        StartPosition=FormStartPosition.CenterParent;BackColor=Color.White;Font=new Font("Segoe UI",9f);AutoScaleMode=AutoScaleMode.Font;
        Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize=new Size(Math.Min(1140,Math.Max(760,work.Width-60)),Math.Min(790,Math.Max(540,work.Height-80)));
        MinimumSize=new Size(760,560);
        BuildLayout(previous!=null);WireEvents();SetInk(selectedInk);
        if(previous==null)status.Text=SakiText.MarkDifferentRegionsWithTheirIntended;
        else RestoreRecipe(previous);
    }
    void RestoreRecipe(SakiColorRecipe recipe)
    {
        intensity.Value=recipe.Intensity;edge.Value=recipe.Edge;canvas.RestoreMarks(recipe.RestoreMarks());
        solution=recipe.Grid;canvas.SetPreview(SakiColorRender.Preview(plane,solution,intensity.Value,null));
        save.Enabled=true;status.Text=SakiText.ColorizationRestoredRefineTheMarksOr;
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
        Control actions=hasPrevious?ButtonRow(ActionButton(SakiText.RemoveColorization,RemoveColorization),close,stop,save):ButtonRow(close,stop,save);
        root.Controls.Add(actions,0,2);Controls.Add(root);CancelButton=close;
    }
    TableLayoutPanel BuildTools()
    {
        TableLayoutPanel stack=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=0,Padding=new Padding(4,0,0,0),AutoScroll=false};
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        Add(stack,new Label{Text="SMART COLORIZATION",Font=new Font("Segoe UI",11f,FontStyle.Bold),ForeColor=Color.FromArgb(80,30,49),TextAlign=ContentAlignment.MiddleLeft},30);
        Add(stack,new Label{Text=SakiText.PaintShortStrokesOnSkinSky,TextAlign=ContentAlignment.MiddleLeft},43);
        Add(stack,Palette(),34);Add(stack,ink,32);
        Add(stack,ButtonRow(ActionButton("Brush",delegate{SetInk(selectedInk);}),ActionButton("Eraser",delegate{canvas.Ink=Color.Empty;ink.Text=SakiText.EraserActive;ink.BackColor=Color.White;ink.ForeColor=Color.Black;})),31);
        Add(stack,brush,28);Add(stack,intensity,28);Add(stack,edge,28);
        Add(stack,ButtonRow(ActionButton(SakiText.Undo,canvas.Undo),ActionButton(SakiText.Redo,canvas.Redo),ActionButton(SakiText.Reset,ResetMarks)),31);
        Add(stack,ButtonRow(ActionButton(SakiText.Marks,delegate{View(0);}),ActionButton("Original",delegate{View(2);}),ActionButton(SakiText.ColorizationResult,delegate{View(1);})),31);
        Add(stack,ActionButton(SakiText.FitImage,canvas.Fit),30);
        Add(stack,new Label{Text=SakiText.WheelZoomRightDragPan,ForeColor=Color.DimGray,TextAlign=ContentAlignment.MiddleLeft},26);
        solve.FlatAppearance.BorderSize=0;Add(stack,solve,40);
        stack.RowCount++;stack.RowStyles.Add(new RowStyle(SizeType.Percent,100));return stack;
    }
    TableLayoutPanel Palette()
    {
        Color[] colors={Color.FromArgb(204,142,105),Color.FromArgb(63,133,201),Color.FromArgb(77,128,63),Color.FromArgb(149,49,48),Color.FromArgb(125,85,53),Color.FromArgb(225,198,138),Color.Gray};
        TableLayoutPanel row=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=colors.Length,RowCount=1,Margin=Padding.Empty};
        foreach(Color c in colors) {
            Color choice=c;Button tile=ActionButton("",delegate{SetInk(choice);});tile.BackColor=c;tile.FlatStyle=FlatStyle.Flat;tile.FlatAppearance.BorderColor=Color.Silver;
            tile.AccessibleName=SakiText.Color+c.R+", "+c.G+", "+c.B;row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/colors.Length));row.Controls.Add(tile);
        }
        return row;
    }
    void SetInk(Color color)
    {selectedInk=color;canvas.Ink=color;ink.BackColor=color;ink.ForeColor=color.GetBrightness()<.5?Color.White:Color.Black;ink.Text=SakiText.ChooseColor;}
    void View(int mode)
    {if(mode==1&&!canvas.HasPreview){status.Text=SakiText.GenerateANewPreviewFirst;return;}canvas.Mode=mode;canvas.Invalidate();}
    void ResetMarks()
    {if(MessageBox.Show(this,SakiText.RemoveAllColorMarks,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)canvas.ClearMarks();}
    void InvalidateSolution()
    {solution=null;canvas.SetPreview(null);save.Enabled=false;status.Text=SakiText.MarksOrSettingsChangedGenerateA;progress.Value=0;}
    void WireEvents()
    {
        ink.Click+=delegate{using(ColorDialog d=new ColorDialog{Color=selectedInk,FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK)SetInk(d.Color);};
        brush.ValueChanged+=delegate{canvas.BrushSize=brush.Value;};
        intensity.ValueChanged+=delegate{InvalidateSolution();};edge.ValueChanged+=delegate{InvalidateSolution();};
        canvas.MarksChanged+=delegate{InvalidateSolution();};solve.Click+=delegate{StartPreview();};save.Click+=delegate{ApplyToPhoto();};
        stop.Click+=delegate{if(worker.IsBusy){worker.CancelAsync();stop.Enabled=false;status.Text=SakiText.Cancelling;}};
        worker.WorkerReportsProgress=true;worker.WorkerSupportsCancellation=true;
        worker.DoWork+=RunWork;worker.ProgressChanged+=delegate(object sender,System.ComponentModel.ProgressChangedEventArgs e){progress.Value=Math.Max(0,Math.Min(100,e.ProgressPercentage));};
        worker.RunWorkerCompleted+=WorkCompleted;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(worker.IsBusy){e.Cancel=true;worker.CancelAsync();DialogResult=DialogResult.None;status.Text=SakiText.Cancelling;}};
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
        if(!found){status.Text=SakiText.PaintAtLeastOneColorOn2;return;}
        InvalidateSolution();SetBusy(true);status.Text=SakiText.OptimizingColorPropagation;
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
            SetBusy(false);progress.Value=0;status.Text=e.Cancelled?SakiText.Cancelled:SakiText.Error+e.Error.Message;
            if(e.Error!=null)MessageBox.Show(this,e.Error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return;
        }
        solution=pendingGrid;pendingGrid=null;canvas.SetPreview(pendingPreview);pendingPreview=null;SetBusy(false);progress.Value=100;
        status.Text=SakiText.PreviewReadyAddMarksToRefine;
    }
    protected override void Dispose(bool disposing)
    {if(disposing){worker.Dispose();if(pendingPreview!=null)pendingPreview.Dispose();base.Dispose(disposing);gray.Dispose();return;}base.Dispose(disposing);}
}

#endregion

#region Metadata, ExifTool and XMP

static class SakiMetadata
{
    internal static void Show(string path)
    {
        using (Form form = new SakiWindow { Text = "SAKI | Image Metadata", Size = new Size(820, 620), StartPosition = FormStartPosition.CenterScreen, Font = new Font("Segoe UI", 9f) })
        {
            TextBox output = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Font = new Font("Consolas", 10f) };
            FlowLayoutPanel footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, FlowDirection = FlowDirection.RightToLeft };
            Button close = new Button { Text = SakiText.Close, Width = 100, Height = 30, DialogResult = DialogResult.OK };
            Button copy = new Button { Text = SakiText.CopyAll, Width = 100, Height = 30, Enabled = false };
            copy.Click += delegate { try { if (output.TextLength > 0) Clipboard.SetText(output.Text); } catch (Exception ex) { MessageBox.Show(ex.Message, SakiText.SakiClipboard); } };
            footer.Controls.Add(close); footer.Controls.Add(copy);
            form.Controls.Add(output); form.Controls.Add(footer); form.AcceptButton = close;
            output.Text = SakiText.ReadingMetadata;
            form.Shown += delegate {
                Thread worker = new Thread(delegate() {
                    string result;
                    try { result = Read(path); } catch (Exception ex) { result = SakiText.MetadataReadError + ex.Message; }
                    try { form.BeginInvoke((MethodInvoker)delegate { if (!form.IsDisposed) { output.Text = result; output.SelectionStart = 0; copy.Enabled = true; } }); }
                    catch (InvalidOperationException ex) { System.Diagnostics.Trace.TraceInformation(SakiText.MetadataWindowClosed + ex.Message); }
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
        text.AppendLine(SakiText.FileSize + file.Length.ToString("N0") + " bytes");
        text.AppendLine(SakiText.Modified + file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
        try
        {
            foreach (var directory in MetadataExtractor.ImageMetadataReader.ReadMetadata(path))
            {
                text.AppendLine(); text.AppendLine("[" + directory.Name + "]");
                foreach (var tag in directory.Tags)
                {
                    try { text.AppendLine(tag.Name + ": " + (tag.Description ?? SakiText.NoDescription)); }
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
                    catch (Exception ex) { text.AppendLine(SakiText.XmpPropertyReadError + ex.Message); }
                }
                foreach (string error in directory.Errors) text.AppendLine(SakiText.Warning + error);
            }
        }
        catch (Exception ex) { text.AppendLine(SakiText.EmbeddedMetadataCouldNotBeRead + ex.Message); }
        if (SakiRaw.IsRaw(path))
        {
            AppendSidecar(text, path + ".xmp", "SAKI XMP sidecar");
            AppendSidecar(text, Path.ChangeExtension(path, ".xmp"), SakiText.ExternalXmpSidecarReadOnly);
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
                if (!reader.EndOfStream) text.AppendLine(SakiText.AdditionalSidecarContentOmitted);
            }
        }
        catch (Exception ex) { text.AppendLine(SakiText.SidecarReadError + ex.Message); }
    }
}

sealed class SakiMetadataPanel : UserControl
{
    readonly TextBox output = new TextBox { Dock=DockStyle.Fill, Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Both, WordWrap=false, Font=new Font("Consolas",9f) };
    readonly Button copy = new Button { Text=SakiText.CopyAll, Dock=DockStyle.Right, Width=90, Enabled=false };
    readonly Button edit = new Button { Text=SakiText.EditMetadata, Dock=DockStyle.Right, Width=110, Enabled=false };
    readonly Label heading = new Label { Text=SakiText.ImageMetadataExifIptcXmp, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, AutoEllipsis=true };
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
        if(editable){
            heading.Dock=DockStyle.None;copy.Dock=edit.Dock=DockStyle.None;
            Action fit=delegate{
                int w=bar.ClientSize.Width;
                int row=Math.Max(28,Font.Height+12);
                bool stacked=w<462;
                int buttons=Math.Min(238,Math.Max(0,w));
                int start=w-buttons;
                bool narrow=w<Math.Max(210,Font.Height*14);
                int y=stacked?row:0;
                heading.SetBounds(4,0,Math.Max(0,(stacked?w:start)-8),row);
                int gap=narrow?0:buttons*43/100;
                copy.SetBounds(start,y,narrow?buttons:gap,row);
                edit.SetBounds(start+gap,narrow?y+row:y,buttons-gap,row);
                bar.Height=y+(narrow?2:1)*row;
            };
            bar.Resize+=delegate{fit();};fit();
        }
        Controls.Add(output); Controls.Add(bar);
        copy.Click += delegate { try { if(output.TextLength>0) Clipboard.SetText(output.Text); } catch(Exception ex) { MessageBox.Show(ex.Message,SakiText.SakiClipboard); } };
        worker.DoWork += delegate(object sender,System.ComponentModel.DoWorkEventArgs e) {
            try { metadataReadResult=SakiMetadata.Read((string)e.Argument); }
            catch(Exception ex) { metadataReadResult=SakiText.MetadataReadError+ex.Message; }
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
        output.Text=path==null?SakiText.SelectAnImage:SakiText.ReadingMetadata;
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
            const string missing=SakiText.MetadataPreservationSkippedExiftoolIsNot;
            if(!warnings.Contains(missing))warnings.Add(missing);return;
        }
        string ext=extension.ToLowerInvariant();
        if(ext!=".jpg"&&ext!=".jpeg"&&ext!=".jfif"&&ext!=".tif"&&ext!=".tiff"&&ext!=".png"&&ext!=".webp"){
            warnings.Add(Path.GetFileName(source)+SakiText.MetadataPreservationUnavailableFor+extension);return;
        }
        string stage=Path.Combine(Path.GetDirectoryName(temporary),".saki-metadata-"+Guid.NewGuid().ToString("N")+ext);
        try {
            File.Copy(temporary,stage,false);
            var args=new List<string>{"-overwrite_original","-tagsFromFile",Path.GetFullPath(source).Replace("%","%%")};
            args.AddRange(new string[]{"-EXIF:Artist","-EXIF:Copyright","-EXIF:ImageDescription","-EXIF:DateTimeOriginal","-EXIF:CreateDate","-EXIF:OffsetTimeOriginal","-EXIF:Make","-EXIF:Model","-EXIF:LensModel","-EXIF:ExposureTime","-EXIF:FNumber","-EXIF:ISO","-EXIF:FocalLength","-GPS:All","-XMP-dc:All","-XMP-xmp:Rating","-XMP-xmp:Label","-XMP-photoshop:City","-XMP-photoshop:State","-XMP-photoshop:Country","-XMP-photoshop:Credit","-XMP-photoshop:Headline","-XMP-iptcCore:All"});
            if(ext==".jpg"||ext==".jpeg"||ext==".jfif"||ext==".tif"||ext==".tiff")args.Add("-IPTC:All");
            if(SakiRaw.IsRaw(source)){
                string external=Path.ChangeExtension(source,".xmp"), own=source+".xmp";
                if(File.Exists(external))AddSidecarCopy(args,external);
                if(File.Exists(own))AddSidecarCopy(args,own);
            }
            args.Add("--");args.Add(stage);
            string report=Run(exe,args,stage);
            if(report.IndexOf("Warning:",StringComparison.OrdinalIgnoreCase)>=0)warnings.Add(Path.GetFileName(source)+SakiText.MetadataSuffix+report);
            if(new FileInfo(stage).Length==0)throw new InvalidDataException(SakiText.ExiftoolOutputIsEmpty);
            if(SakiRaw.IsRaw(source)&&(ext==".tif"||ext==".png"))SakiRawOutput.VerifyMetadataCopy(temporary,stage,ext);
            string old=temporary;temporary=stage;stage=null;
            try {File.Delete(old);}catch(Exception ex){warnings.Add(SakiText.PreviousExportTemporaryCleanup+ex.Message);}
        }catch(Exception ex){warnings.Add(Path.GetFileName(source)+SakiText.MetadataPreservationFailedOriginalRenderedExport+ex.Message);}
        finally {try{if(stage!=null&&File.Exists(stage))File.Delete(stage);}catch(Exception ex){warnings.Add(SakiText.MetadataTemporaryCleanup+ex.Message);}}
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
        if(!File.Exists(exe)) { MessageBox.Show(owner,SakiText.InstallExiftoolExiftoolExeWithIts,SakiText.SakiMetadata); return false; }
        bool raw=SakiRaw.IsRaw(path); string ext=Path.GetExtension(path).ToLowerInvariant();
        bool full=!raw&&(ext==".jpg"||ext==".jpeg"||ext==".jfif"||ext==".tif"||ext==".tiff");
        string[] tags=SakiText.MetadataFields(full);
        using(Form dialog=new SakiWindow { Text=SakiText.SakiEditMetadata,Size=new Size(720,570),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false }) {
            bool busy=false, writeAttempted=false;
            string writeReport=null;
            using (var writer = new System.ComponentModel.BackgroundWorker())
            {
            Label note=new Label { Dock=DockStyle.Top,Height=70,Padding=new Padding(8),Text=Path.GetFileName(path)+Environment.NewLine+(raw?SakiText.RawPreservedChangesAreStoredIn+Path.GetFileName(path)+".xmp.":SakiText.ChangesModifyThisFileExiftoolKeeps)+Environment.NewLine+SakiText.CheckOnlyTheFieldsToChange };
            TableLayoutPanel grid=new TableLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=2,Padding=new Padding(8) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var fields = new List<KeyValuePair<CheckBox, TextBox>>();
            foreach (string tag in tags)
            {
                CheckBox check = new CheckBox { Text=tag, Tag=tag, AutoSize=true, Anchor=AnchorStyles.Left };
                TextBox value = new TextBox { Dock=DockStyle.Top, Enabled=false, MaxLength=32768 };
                check.CheckedChanged += delegate { value.Enabled=check.Checked; };
                int row = fields.Count;
                fields.Add(new KeyValuePair<CheckBox, TextBox>(check, value));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
                grid.Controls.Add(check,0,row); grid.Controls.Add(value,1,row);
            }
            FlowLayoutPanel footer=new FlowLayoutPanel { Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft };
            Button save=new Button { Text=SakiText.Save,Width=100,Height=30 }, cancel=new Button { Text=SakiText.Close,Width=100,Height=30 };
            footer.Controls.Add(cancel);footer.Controls.Add(save);dialog.Controls.Add(grid);dialog.Controls.Add(note);dialog.Controls.Add(footer);
            cancel.Click+=delegate { dialog.Close(); };dialog.FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(busy)e.Cancel=true; };
            save.Click+=delegate {
                List<string> args=new List<string>();
                foreach(var field in fields) {
                    if(!field.Key.Checked)continue;
                    string tag=(string)field.Key.Tag;
                    string value=field.Value.Text;
                    if(value.IndexOfAny(new char[]{'\r','\n','\0'})>=0){MessageBox.Show(dialog,SakiText.UseSingleLineValues);return;}
                    if(tag=="XMP-xmp:Rating"&&value.Length>0) {int rating;if(!Int32.TryParse(value,out rating)||rating<0||rating>5){MessageBox.Show(dialog,SakiText.RatingMustBe0To5);return;}}
                    args.Add("-"+tag+"="+value);
                }
                if(args.Count==0)return;
                if(MessageBox.Show(dialog,SakiText.WriteTheSelectedFields, SakiText.SakiMetadata,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
                busy=true;grid.Enabled=false;save.Enabled=false;cancel.Enabled=false;note.Text=SakiText.SavingMetadata;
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
                    note.Text=SakiText.MetadataWriteFailedReviewTheFile;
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
            return writeAttempted;
            }
        }
    }

    static string Write(string exe,string path,bool raw,List<string> changes)
    {
        string source=Path.GetFullPath(path), target=source, expected=source;
        if(!File.Exists(source))throw new FileNotFoundException(SakiText.SourceImageNotFound,source);
        List<string> args=new List<string>(changes);
        if(raw) {
            expected=source+".xmp";
            target=expected;
            if(!File.Exists(expected)) {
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
                throw new InvalidDataException(SakiText.ExiftoolArgumentsCannotContainLineBreaks);
        var psi=new System.Diagnostics.ProcessStartInfo {
            FileName=exe,Arguments="-charset filename=utf8 -@ -",WorkingDirectory=Path.GetDirectoryName(exe),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
        };
        byte[] payload=new UTF8Encoding(false,true).GetBytes(String.Join("\n",args.ToArray())+"\n");
        string output=null, errors=null;
        Exception inputError=null, outputError=null, errorReadError=null;
        using(var process=new System.Diagnostics.Process { StartInfo=psi }) {
            if(!process.Start())throw new IOException(SakiText.ExiftoolCouldNotStart);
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
                    throw new IOException(SakiText.ExiftoolTimedOutInspectTheOriginal);
                bool inputDone=input.Join(5000), stdoutDone=stdout.Join(5000), stderrDone=stderr.Join(5000);
                if(!inputDone||!stdoutDone||!stderrDone)
                    throw new IOException(SakiText.ExiftoolCommunicationDidNotFinishInspect);
                string report=(output??"")+(errors??"");
                if(inputError!=null||outputError!=null||errorReadError!=null)
                {
                    var failures=new List<Exception>();
                    if(inputError!=null)failures.Add(inputError);
                    if(outputError!=null)failures.Add(outputError);
                    if(errorReadError!=null)failures.Add(errorReadError);
                    throw new IOException(SakiText.ExiftoolCommunicationFailed+report,new AggregateException(failures));
                }
                if(process.ExitCode!=0||report.IndexOf("Error:",StringComparison.OrdinalIgnoreCase)>=0)
                    throw new IOException(SakiText.ExiftoolExitCode+process.ExitCode+Environment.NewLine+report);
                if(!File.Exists(expected))
                    throw new IOException(SakiText.ExpectedMetadataOutputWasNotCreated+expected+Environment.NewLine+report);
                if(String.IsNullOrWhiteSpace(report))
                    throw new IOException(SakiText.ExiftoolReturnedNoConfirmationCheckThe);
                return report;
            } catch(Exception writeError) {
                try {
                    if(!process.HasExited) {
                        process.Kill();
                        if(!process.WaitForExit(5000))throw new IOException(SakiText.ExiftoolDidNotExitAfterTermination);
                    }
                } catch(Exception cleanupError) {
                    throw new IOException(SakiText.ExiftoolFailedAndItsProcessCould +
                        SakiText.InspectTheOriginalAndBackupBefore,
                        new AggregateException(writeError,cleanupError));
                }
                throw;
            }
        }
    }
}

static class SakiEditXmp
{
    const string Rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#",Ns="https://github.com/BrunoMaiaGiordano/SWISS-ARMY-KNIFE-of-IMAGES-WITH-AI/ns/adjustments/1.0/",Meta="adobe:ns:meta/";
    const int MaxPacket=64*1024*1024;
    internal static string Sidecar(string path){return Path.GetFullPath(path)+".saki.xmp";}
    static InvalidDataException Bad(){return new InvalidDataException(SakiText.InvalidXmp);}
    internal static void Save(string path,SakiHistoryState state)
    {
        if(!File.Exists(path))throw new FileNotFoundException(SakiText.SourcePhotographNotFound,path);
        string target=Sidecar(path),tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            byte[] data=Encode(path,state);
            if(data.Length>MaxPacket/2)throw new InvalidDataException(SakiText.SakiRecipeIsTooLarge);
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
        return Decode(path,data,previous,luts);
    }
    internal static SakiHistoryState Decode(string path,byte[] data,SakiHistoryState previous,List<SakiCube> luts)
    {
        using(var stream=new MemoryStream(data,false))using(var r=new BinaryReader(stream,Encoding.UTF8)){
            int version=r.ReadInt32();if(version<1||version>9)throw Bad();
            SakiPhotoSettings h=ReadSettings(r,version);PointF[][] points=ReadCurves(r);
            h.Geometry=previous==null?new Dictionary<string,SakiGeometry>(StringComparer.OrdinalIgnoreCase):new Dictionary<string,SakiGeometry>(previous.Settings.Geometry,StringComparer.OrdinalIgnoreCase);
            h.Retouch=previous==null?new Dictionary<string,SakiRetouchRecipe>(StringComparer.OrdinalIgnoreCase):new Dictionary<string,SakiRetouchRecipe>(previous.Settings.Retouch,StringComparer.OrdinalIgnoreCase);
            h.Colorizations=previous==null?new Dictionary<string,SakiColorRecipe>(StringComparer.OrdinalIgnoreCase):new Dictionary<string,SakiColorRecipe>(previous.Settings.Colorizations,StringComparer.OrdinalIgnoreCase);
            h.Geometry.Remove(path);h.Retouch.Remove(Path.GetFullPath(path));h.Colorizations.Remove(path);
            ReadPhoto(r,path,h,version);
            if(version>=8){
                var retouch=h.RetouchFor(path);
                if(retouch!=null)ReadMaskTools(r,retouch,version);
                if(version>=9){if(retouch==null)throw Bad();ReadOptics(r,retouch);}
                if(r.ReadBoolean()){
                    var q=SakiPerspective.Create(new[]{Point(r),Point(r),Point(r),Point(r)});
                    if(q==null)throw Bad();
                    h.Lens.Quad=q;
                }
            }
            string lut=r.ReadString();if(stream.Position!=stream.Length)throw Bad();
            if(lut.Length>0)h.Lut=SakiLutLibrary.Resolve(lut,luts);
            if(h.Preset!=null&&h.Lut!=null)throw Bad();
            return new SakiHistoryState(h,points);
        }
    }
    internal static byte[] Encode(string path,SakiHistoryState state)
    {
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream,Encoding.UTF8)){
            SakiRetouchRecipe retouch=state.Settings.RetouchFor(path);
            bool advanced=retouch!=null&&retouch.Advanced;
            bool extended=advanced||state.Settings.Lens.Quad!=null||(retouch!=null&&retouch.Extended);
            w.Write(advanced?9:extended?8:7);WriteSettings(w,state.Settings);WriteCurves(w,state.Points);WritePhoto(w,path,state.Settings);
            if(extended){
                if(retouch!=null)WriteMaskTools(w,retouch);
                if(advanced)WriteOptics(w,retouch);
                var q=state.Settings.Lens.Quad;w.Write(q!=null);
                if(q!=null)for(int i=0;i<4;i++)Point(w,q[i]);
            }
            if(state.Settings.Lut!=null&&String.IsNullOrEmpty(state.Settings.Lut.LibraryId))throw new InvalidDataException(SakiText.ImportTheSelectedLutIntoSaki);
            w.Write(state.Settings.Lut==null?"":state.Settings.Lut.LibraryId);w.Flush();return stream.ToArray();
        }
    }
    static void WriteSettings(BinaryWriter w,SakiPhotoSettings h)
    {
        if(h.Black<0||h.White>255||h.White<=h.Black)throw Bad();
        w.Write(h.Preset==null?"":h.Preset.Name);w.Write(h.UseGpu);w.Write(h.Strength);w.Write(h.Gamma);w.Write(h.Exposure);
        foreach(int v in new[]{h.Black,h.White,h.Brightness,h.Contrast,h.Saturation,h.Temperature,h.Highlights,h.Shadows,h.Vibrance,h.Hdr,h.Sharpness,h.Clarity,h.Dehaze,h.NoiseReduction,h.Grain,h.Vignette,h.Bloom,h.GrainSize,h.GrainRoughness,h.FilmIso,h.HueOverlap})w.Write(v);
        foreach(int[] a in new[]{h.Hue,h.HueSat,h.HueLight})foreach(int v in a)w.Write(v);
        w.Write(h.NatureDetails);w.Write(h.StandardRaw);w.Write(h.SmartPhotometry);
        w.Write(h.Lens.Distortion);w.Write(h.Lens.Vignette);w.Write(h.Lens.Vertical);w.Write(h.Lens.Horizontal);
        w.Write(h.Tint);w.Write(h.Grading.Balance);
        foreach(var band in new[]{h.Grading.Shadows,h.Grading.Midtones,h.Grading.Highlights}){
            w.Write(band.Hue);w.Write(band.Saturation);w.Write(band.Light);
        }
    }
    static SakiPhotoSettings ReadSettings(BinaryReader r,int version)
    {
        var h=new SakiPhotoSettings();string preset=r.ReadString();
        if(preset.Length>0){foreach(var group in new[]{SakiPhotoPresets.Instagram,SakiPhotoPresets.Cinema,SakiPhotoPresets.Analog}){h.Preset=Array.Find(group,p=>p.Name==preset);if(h.Preset!=null)break;}if(h.Preset==null)throw new InvalidDataException(SakiText.UnknownSavedPreset+preset);}
        h.UseGpu=r.ReadBoolean();h.Strength=Range(r.ReadDouble(),0,1);h.Gamma=Range(r.ReadDouble(),.2,3);h.Exposure=Range(r.ReadDouble(),-4,4);
        h.Black=Int(r,0,254);h.White=Int(r,h.Black+1,255);
        h.Brightness=Int(r,-100,100);h.Contrast=Int(r,-100,100);h.Saturation=Int(r,-100,100);
        h.Temperature=Int(r,-100,100);h.Highlights=Int(r,-100,100);h.Shadows=Int(r,-100,100);h.Vibrance=Int(r,-100,100);
        h.Hdr=Int(r,0,100);h.Sharpness=Int(r,0,100);h.Clarity=Int(r,-100,100);h.Dehaze=Int(r,0,100);h.NoiseReduction=Int(r,0,100);
        h.Grain=Int(r,0,100);h.Vignette=Int(r,0,100);h.Bloom=Int(r,0,100);h.GrainSize=Int(r,0,100);h.GrainRoughness=Int(r,0,100);h.FilmIso=Int(r,1,100000);h.HueOverlap=Int(r,0,100);
        for(int i=0;i<7;i++)h.Hue[i]=Int(r,-180,180);for(int i=0;i<7;i++)h.HueSat[i]=Int(r,-100,100);for(int i=0;i<7;i++)h.HueLight[i]=Int(r,-100,100);
        h.NatureDetails=version>=2?Int(r,0,100):0;
        h.StandardRaw=version>=3&&r.ReadBoolean();
        h.SmartPhotometry=version>=4?Int(r,0,100):0;
        if(version>=5)h.Lens=new SakiLensEdit{Distortion=Int(r,-100,100),Vignette=Int(r,-100,100),Vertical=Int(r,-100,100),Horizontal=Int(r,-100,100)};
        if(version>=7){
            h.Tint=Int(r,-100,100);
            h.Grading=new SakiGrade{Balance=Int(r,-100,100),Shadows=ReadBand(r),Midtones=ReadBand(r),Highlights=ReadBand(r)};
        }
        return h;
    }
    static SakiWheel ReadBand(BinaryReader r)
    {return new SakiWheel{Hue=Int(r,0,359),Saturation=Int(r,0,100),Light=Int(r,-100,100)};}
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
        SakiRetouchRecipe t=h.RetouchFor(path);w.Write(t!=null);if(t!=null)WriteRetouch(w,t);
        SakiColorRecipe color;bool hasColor=h.Colorizations.TryGetValue(path,out color);w.Write(hasColor);if(hasColor)WriteColor(w,path,color);
    }
    static void ReadPhoto(BinaryReader r,string path,SakiPhotoSettings h,int version)
    {
        if(r.ReadBoolean()){
            double angle=Range(r.ReadDouble(),-45,45);float x=F(r,0,1),y=F(r,0,1),w=F(r,.000001f,1),z=F(r,.000001f,1);
            if(x+w>1.00001f||y+z>1.00001f)throw Bad();h.Geometry[path]=new SakiGeometry(angle,new RectangleF(x,y,w,z));
        }
        if(r.ReadBoolean())h.Retouch[Path.GetFullPath(path)]=ReadRetouch(r,version);
        if(r.ReadBoolean())h.Colorizations[path]=ReadColor(r,path);
    }
    static void WriteRetouch(BinaryWriter w,SakiRetouchRecipe t)
    {
        foreach(float v in new[]{t.Red,t.Green,t.Blue,t.RedScale,t.BlueScale,t.Defringe})w.Write(v);
        w.Write(t.Spots.Count);foreach(SakiSpot spot in t.Spots){Point(w,spot.Target);Point(w,spot.Source);w.Write(spot.Radius);w.Write(spot.Feather);}
        w.Write(t.Masks.Count);foreach(SakiMask m in t.Masks){Point(w,m.Start);Point(w,m.End);w.Write(m.Radial);foreach(float v in new[]{m.Exposure,m.Contrast,m.Saturation,m.Temperature,m.Clarity,m.Feather})w.Write(v);}
        w.Write(t.Eyes.Count);foreach(SakiRedEye eye in t.Eyes){Point(w,eye.Center);w.Write(eye.Radius);w.Write(eye.Strength);}
        WriteBrush(w,t.Brush);
    }
    static SakiRetouchRecipe ReadRetouch(BinaryReader r,int version)
    {
        var t=new SakiRetouchRecipe{Red=F(r,.01f,100),Green=F(r,.01f,100),Blue=F(r,.01f,100),RedScale=F(r,-.031f,.031f),BlueScale=F(r,-.031f,.031f),Defringe=F(r,0,1)};
        int n=Int(r,0,10000);for(int i=0;i<n;i++)t.Spots.Add(new SakiSpot(Point(r),Point(r),F(r,.001f,.151f),F(r,.049f,1)));
        n=Int(r,0,10000);for(int i=0;i<n;i++){PointF a=Point(r),b=Point(r);bool radial=r.ReadBoolean();var tone=new SakiMaskTone(F(r,-4,4),F(r,-1,1),F(r,-1,1),F(r,-1,1),F(r,-1,1),F(r,.049f,1));t.Masks.Add(new SakiMask(a,b,radial,tone));}
        if(version>=6){n=Int(r,0,10000);for(int i=0;i<n;i++)t.Eyes.Add(new SakiRedEye(Point(r),F(r,.001f,.151f),F(r,0,1)));}
        if(version>=7)t.Brush=ReadBrush(r);
        return t;
    }
    static void WriteOptics(BinaryWriter w,SakiRetouchRecipe t)
    {
        foreach(var pick in new[]{t.SkyPick,t.Blur.ColorPick,t.Blur.SubjectPick}){
            if(pick.Seeds.Count>SakiWand.Limit)throw Bad();
            w.Write(pick.Tolerance);w.Write(pick.Contiguous);w.Write(pick.Seeds.Count);
            foreach(var seed in pick.Seeds){Point(w,seed.Point);w.Write(seed.Subtract);}
        }
        var lens=t.Blur.Camera;
        w.Write(lens.Enabled);w.Write(lens.Focal);w.Write(lens.FStop);w.Write(lens.Focus);
        w.Write(lens.Background);w.Write(lens.Blades);w.Write(lens.Highlights);
        int remaining=SakiBrushMask.MaxPoints;
        foreach(var spot in t.Spots){
            w.Write(spot.Heal);if(!spot.Heal)continue;
            int count=spot.Trail.Length;if(count>Math.Min(remaining,SakiSpot.MaxTrail))throw Bad();
            w.Write(count);remaining-=count;
            foreach(var point in spot.Trail)Point(w,point);
        }
    }
    static void ReadOptics(BinaryReader r,SakiRetouchRecipe t)
    {
        foreach(var pick in new[]{t.SkyPick,t.Blur.ColorPick,t.Blur.SubjectPick}){
            pick.Tolerance=Int(r,0,100);pick.Contiguous=r.ReadBoolean();
            int n=Int(r,0,SakiWand.Limit);
            for(int i=0;i<n;i++)pick.Seeds.Add(new SakiWandSeed(Point(r),r.ReadBoolean()));
        }
        var lens=t.Blur.Camera;
        lens.Enabled=r.ReadBoolean();lens.Focal=Int(r,14,300);lens.FStop=F(r,1,32);
        lens.Focus=F(r,.5f,100);lens.Background=F(r,.6f,500);
        lens.Blades=Int(r,0,8);lens.Highlights=Int(r,0,100);
        if(lens.Background<=lens.Focus||(lens.Blades!=0&&lens.Blades!=6&&lens.Blades!=8))throw Bad();
        int remaining=SakiBrushMask.MaxPoints;
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- Restore each serialized Spot recipe to its original list position.
        for(int i=0;i<t.Spots.Count;i++){
            if(!r.ReadBoolean())continue;
            int n=Int(r,0,Math.Min(remaining,SakiSpot.MaxTrail));remaining-=n;
            var spot=t.Spots[i];var points=new PointF[n];
            for(int k=0;k<n;k++)points[k]=Point(r);
            t.Spots[i]=new SakiSpot(spot.Target,spot.Source,spot.Radius,spot.Feather,true,points);
        }
    }
    static void WriteMaskTools(BinaryWriter w,SakiRetouchRecipe t)
    {
        w.Write(t.Brush.Inverted);
        foreach(var m in t.Masks){w.Write(m.Inverted);w.Write(m.Opacity);}
        w.Write(t.SkySensitivity);
        var tone=t.Sky.Tone;
        w.Write(tone.Exposure);w.Write(tone.Contrast);w.Write(tone.Saturation);w.Write(tone.Temperature);w.Write(tone.Clarity);
        w.Write(t.Sky.Inverted);WriteBrush(w,t.Sky,false);
        var blur=t.Blur;
        w.Write((int)blur.Area);w.Write(blur.Aperture);Point(w,blur.Center);
        w.Write(blur.Radius);w.Write(blur.Feather);
        w.Write(blur.Corrections.Inverted);WriteBrush(w,blur.Corrections,false);
    }
    static void ReadMaskTools(BinaryReader r,SakiRetouchRecipe t,int version)
    {
        if(t==null)throw Bad();
        t.Brush.Inverted=r.ReadBoolean();
        // aislop-ignore-next-line ai-slop/csharp-index-loop -- Replace each mask in serialization order without invalidating a list enumerator.
        for(int i=0;i<t.Masks.Count;i++){
            var m=t.Masks[i];t.Masks[i]=new SakiMask(m.Start,m.End,m.Radial,m.Tone,r.ReadBoolean(),F(r,0,1));
        }
        t.SkySensitivity=F(r,0,1);
        var tone=new SakiMaskTone(F(r,-4,4),F(r,-1,1),F(r,-1,1),F(r,-1,1),F(r,-1,1),0);
        bool inverted=r.ReadBoolean();
        t.Sky=ReadBrush(r,false);t.Sky.Inverted=inverted;t.Sky.Tone=tone;
        var b=t.Blur;
        b.Area=(SakiBlurArea)Int(r,0,version>=9?4:2);b.Aperture=F(r,0,1);b.Center=Point(r);
        b.Radius=F(r,.01f,1);b.Feather=F(r,0,1);
        inverted=r.ReadBoolean();b.Corrections=ReadBrush(r,false);b.Corrections.Inverted=inverted;
    }
    static void WriteBrush(BinaryWriter w,SakiBrushMask mask,bool writeTone=true)
    {
        if(mask.Strokes.Count>SakiBrushMask.MaxStrokes||mask.PointCount()>SakiBrushMask.MaxPoints)throw Bad();
        w.Write(mask.Strokes.Count);if(mask.Empty)return;
        var t=mask.Tone;
        if(writeTone){w.Write(t.Exposure);w.Write(t.Contrast);w.Write(t.Saturation);w.Write(t.Temperature);w.Write(t.Clarity);}
        foreach(var stroke in mask.Strokes){
            w.Write(stroke.Erase);w.Write(stroke.Radius);w.Write(stroke.Feather);w.Write(stroke.Opacity);
            w.Write(stroke.Points.Length);
            foreach(PointF point in stroke.Points)Point(w,point);
        }
    }
    static SakiBrushMask ReadBrush(BinaryReader r,bool readTone=true)
    {
        var mask=new SakiBrushMask();
        int n=Int(r,0,SakiBrushMask.MaxStrokes);if(n==0)return mask;
        if(readTone)mask.Tone=new SakiMaskTone(F(r,-4,4),F(r,-1,1),F(r,-1,1),F(r,-1,1),F(r,-1,1),0);
        int remaining=SakiBrushMask.MaxPoints;
        for(int i=0;i<n;i++){
            bool erase=r.ReadBoolean();
            float radius=F(r,.001f,.25f),feather=F(r,0,1),opacity=F(r,.01f,1);
            int size=Int(r,1,remaining);remaining-=size;
            var points=new PointF[size];
            for(int k=0;k<size;k++)points[k]=Point(r);
            mask.Strokes.Add(new SakiBrushStroke(points,radius,feather,opacity,erase));
        }
        return mask;
    }
    static void WriteColor(BinaryWriter w,string path,SakiColorRecipe color)
    {
        color.Validate();var info=new FileInfo(path);w.Write(info.Length);w.Write(info.LastWriteTimeUtc.Ticks);w.Write(color.Intensity);w.Write(color.Edge);
        w.Write(color.Grid!=null);if(color.Grid!=null){w.Write(color.Grid.W);w.Write(color.Grid.H);foreach(float[] array in new[]{color.Grid.Y,color.Grid.Red,color.Grid.Blue})foreach(float v in array)w.Write(v);}
        var marks=color.RestoreMarks();w.Write(marks.Count);foreach(SakiColorMark m in marks){w.Write(m.Color.ToArgb());w.Write(m.Radius);w.Write(m.Points.Count);foreach(Point p in m.Points){w.Write(p.X);w.Write(p.Y);}}
    }
    static SakiColorRecipe ReadColor(BinaryReader r,string path)
    {
        var source=new SakiColorSource(path);if(r.ReadInt64()!=source.Length||r.ReadInt64()!=source.LastWriteTicks)throw new IOException(SakiText.SourceHasChangedSinceTheColorization);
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

#endregion

#region LowProfile review and moves

sealed class LowPhoto
{
    internal string FileName,Signature,Reason="";
    internal long Size,WriteTime;
    internal int Index;
    internal double Score,Mean,Deviation,Aspect;
    internal readonly double[] Luma=new double[256];
    internal double ChromaA,ChromaB;
    internal bool Suggested,Exact,Protected,Ready,Rejected;
    internal LowPhoto Keep;
    internal string Label { get { return Path.GetFileName(FileName); } }
    internal static LowPhoto Read(string path,int index)
    {
        var info=new FileInfo(Path.GetFullPath(path));
        if(String.Equals(info.Directory.Name,"Lowprofile",StringComparison.OrdinalIgnoreCase))
            throw new IOException(SakiText.AlreadyInLowprofile);
        var item=new LowPhoto{FileName=info.FullName,Index=index,Size=info.Length,WriteTime=info.LastWriteTimeUtc.Ticks};
        item.Signature=Digest(item.FileName);
        using(var image=Preview(item.FileName,512))item.Measure(image);
        if(!item.Unchanged(false))throw new IOException(SakiText.FileChangedDuringReview);
        item.Ready=true;
        return item;
    }
    internal static Bitmap Preview(string path,int side)
    {
        return SakiRaw.IsRaw(path)?SakiRaw.Decode(path,side).BaseBitmap(true):SakiImageIO.SakiPhotoThumbnail(path,side);
    }
    static string Digest(string path)
    {
        using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,131072,FileOptions.SequentialScan))
        using(var hash=System.Security.Cryptography.SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(stream));
    }
    internal bool Unchanged(bool verify)
    {
        var info=new FileInfo(FileName);
        return info.Exists&&info.Length==Size&&info.LastWriteTimeUtc.Ticks==WriteTime&&
            (info.Attributes&FileAttributes.ReparsePoint)==0&&(!verify||Digest(FileName)==Signature);
    }
    internal void Measure(Bitmap image)
    {
        const int width=160,area=width*width;
        Aspect=(double)image.Width/image.Height;
        var values=new double[area];
        double square=0,dark=0,bright=0;
        using(var sample=new Bitmap(width,width,PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(sample))
            using(var attr=new ImageAttributes()){
                g.Clear(Color.LightGray);
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                attr.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(image,new Rectangle(0,0,width,width),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attr);
            }
            var data=sample.LockBits(new Rectangle(0,0,width,width),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            var rgb=new byte[area*4];
            try{Marshal.Copy(data.Scan0,rgb,0,rgb.Length);}finally{sample.UnlockBits(data);}
            for(int i=0;i<area;i++){
                int b=rgb[4*i],g=rgb[4*i+1],r=rgb[4*i+2];
                double v=(54*r+183*g+19*b)/256.0;
                values[i]=v;Mean+=v;square+=v*v;ChromaA+=r-g;ChromaB+=b-g;
                Luma[(i/width/10)*16+i%width/10]+=v/100;
                if(v<=6)dark++;
                if(v>=249)bright++;
            }
        }
        ChromaA/=area;ChromaB/=area;Mean/=area;dark/=area;bright/=area;
        Deviation=Math.Sqrt(Math.Max(0,square/area-Mean*Mean));
        double edge=0,outer=0,center=0,lap=0;
        for(int y=1;y<width-1;y++)for(int x=1;x<width-1;x++){
            int i=y*width+x;
            double e=Math.Abs(values[i]-values[i-1])+Math.Abs(values[i]-values[i-width]);
            edge+=e;
            if(x<14||x>=width-14||y<14||y>=width-14)outer+=e;
            if(x>=40&&x<120&&y>=40&&y<120)center+=e;
            double d=4*values[i]-values[i-1]-values[i+1]-values[i-width]-values[i+width];
            lap+=Math.Min(1600,d*d);
        }
        double sharp=Math.Sqrt(lap/area);
        bool framing=edge>area*1.4&&outer/edge>.61&&center/edge<.085;
        var causes=new List<string>();
        if(bright>.22||dark>.32)causes.Add(bright>dark?"Clipped highlights":"Crushed shadows");
        if(Mean<36||Mean>222)causes.Add(Mean<36?SakiText.VeryDark:SakiText.VeryBright);
        if(Deviation<12)causes.Add("Low contrast");
        if(sharp<2.1&&Deviation>=12)causes.Add("Possible blur");
        if(framing)causes.Add(SakiText.CheckFraming);
        Reason=String.Join(", ",causes);
        Suggested=(dark>.72||bright>.72||Mean<12||Mean>246);
        Score=Math.Max(0,Math.Min(100,44+32*Math.Min(1,sharp/18)+Math.Min(20,Deviation/3)
            -Math.Max(0,Math.Abs(Mean-125)-36)*.32-48*(dark+bright)-(framing?9:0)));
    }
    internal bool Similar(LowPhoto b)
    {
        if(Math.Abs(Aspect-b.Aspect)>.035*Math.Min(Aspect,b.Aspect)||Math.Abs(Mean-b.Mean)>44||
            Math.Min(Deviation,b.Deviation)<10||Math.Abs(ChromaA-b.ChromaA)+Math.Abs(ChromaB-b.ChromaB)>40)return false;
        double aa=0,bb=0,ab=0,delta=0;
        for(int i=0;i<256;i++){
            double a=Luma[i]-Mean,v=b.Luma[i]-b.Mean;
            aa+=a*a;bb+=v*v;ab+=a*v;delta+=Math.Abs(a-v);
            if(delta>256*16)return false;
        }
        return aa>6400&&bb>6400&&ab>.955*Math.Sqrt(aa*bb);
    }
}

static class LowReview
{
    internal static List<LowPhoto> Scan(List<string> files,Func<bool> stop,Action<int,string> progress,List<string> issues)
    {
        var rows=new List<LowPhoto>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<files.Count;i++){
            if(stop())return null;
            string file=files[i];
            progress(i*85/files.Count,Path.GetFileName(file));
            try{if(seen.Add(Path.GetFullPath(file)))rows.Add(LowPhoto.Read(file,i));}
            catch(Exception ex){issues.Add(file+" | "+ex.Message);}
        }
        progress(86,SakiText.ComparingPhotos);
        return Rank(rows,stop,progress);
    }
    internal static List<LowPhoto> Rank(List<LowPhoto> rows,Func<bool> stop,Action<int,string> progress)
    {
        rows.Sort(delegate(LowPhoto a,LowPhoto b){
            int byQuality=b.Score.CompareTo(a.Score);
            return byQuality!=0?byQuality:a.Index.CompareTo(b.Index);
        });
        var bestRaw=new List<LowPhoto>();
        var bestOther=new List<LowPhoto>();
        var known=new Dictionary<string,LowPhoto>(StringComparer.Ordinal);
        int count=0;
        foreach(var p in rows){
            if(stop())return null;
            if((count++%32)==0)progress(86+count*13/rows.Count,SakiText.ComparingPhotos);
            var best=SakiRaw.IsRaw(p.FileName)?bestRaw:bestOther;
            LowPhoto match;
            if(known.TryGetValue(p.Signature,out match)){
                p.Exact=match.Keep==null;
                p.Keep=match.Keep??match;
            }else{
                known.Add(p.Signature,p);
                foreach(var good in best){
                    if(p.Similar(good)){p.Keep=good;break;}
                }
            }
            if(p.Keep==null){best.Add(p);continue;}
            p.Keep.Protected=true;
            p.Suggested=p.Exact||p.Keep.Score-p.Score>=3;
        }
        rows.RemoveAll(delegate(LowPhoto p){return p.Protected||(p.Keep==null&&p.Reason.Length==0);});
        rows.Sort(delegate(LowPhoto a,LowPhoto b){return a.Index.CompareTo(b.Index);});
        return rows;
    }
}

static class LowMove
{
    internal const string Folder="Lowprofile";
    internal static List<string> Sidecars(string path)
    {
        var result=new List<string>();
        foreach(string exact in new[]{path+".saki.xmp",path+".xmp"})if(File.Exists(exact))result.Add(exact);
        string external=Path.ChangeExtension(path,".xmp");
        if(!File.Exists(external))return result;
        string stem=Path.GetFileNameWithoutExtension(path);
        foreach(string other in Directory.EnumerateFiles(Path.GetDirectoryName(path))){
            if(String.Equals(other,path,StringComparison.OrdinalIgnoreCase)||String.Equals(other,external,StringComparison.OrdinalIgnoreCase))continue;
            if(String.Equals(Path.GetFileNameWithoutExtension(other),stem,StringComparison.OrdinalIgnoreCase))
                return result;
        }
        result.Add(external);
        return result;
    }
    static string FreeName(string folder,string source)
    {
        string stem=Path.GetFileNameWithoutExtension(source),ext=Path.GetExtension(source);
        for(int suffix=0;suffix<10000;suffix++){
            string photo=Path.Combine(folder,stem+(suffix==0?"":" ("+suffix+")")+ext);
            bool used=false;
            foreach(string candidate in new[]{photo,photo+".saki.xmp",photo+".xmp",Path.ChangeExtension(photo,".xmp")})
                if(File.Exists(candidate)||Directory.Exists(candidate)){used=true;break;}
            if(!used)return photo;
        }
        throw new IOException(SakiText.NoFreeDestinationName);
    }
    internal static string One(LowPhoto p)
    {
        if(!p.Rejected)throw new InvalidOperationException(SakiText.RejectedOnly);
        if(!p.Ready||p.Protected||!p.Unchanged(true))throw new IOException(SakiText.SourceChangedMissingOrProtectedScan);
        if(p.Keep!=null&&!p.Keep.Unchanged(true))throw new IOException(SakiText.ReferencePhotoChangedOrMissingScan);
        string original=p.FileName;
        var parent=new DirectoryInfo(Path.GetDirectoryName(original));
        if(String.Equals(parent.Name,Folder,StringComparison.OrdinalIgnoreCase))throw new IOException(SakiText.AlreadyInLowprofile);
        var target=Directory.CreateDirectory(Path.Combine(parent.FullName,Folder));
        if((target.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException(SakiText.LowprofileIsALinkMoveSkipped);
        string dest=FreeName(target.FullName,original);
        var done=new Stack<KeyValuePair<string,string>>();
        try{
            foreach(string old in Sidecars(original)){
                if((File.GetAttributes(old)&FileAttributes.ReparsePoint)!=0)throw new IOException(SakiText.LinkedXmpMoveSkipped);
                string moved=old.StartsWith(original+".",StringComparison.OrdinalIgnoreCase)?
                    dest+old.Substring(original.Length):Path.ChangeExtension(dest,".xmp");
                File.Move(old,moved);
                done.Push(new KeyValuePair<string,string>(old,moved));
            }
            if(!p.Unchanged(false))throw new IOException(SakiText.PhotoChangedWhileMoving);
            File.Move(original,dest);
            return dest;
        }catch(Exception ex){
            var message=new StringBuilder(ex.Message);
            foreach(var pair in done){
                try{File.Move(pair.Value,pair.Key);}
                catch(Exception failed){
                    message.Append(SakiText.RestoreXmpManuallyFrom).Append(pair.Value).Append(" : ").Append(failed.Message);
                }
            }
            throw new IOException(message.ToString(),ex);
        }
    }
}

sealed class LowDialog:SakiWindow
{
    internal readonly HashSet<string> Moved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly List<string> files;
    readonly List<string> issues=new List<string>();
    readonly ListView list=new ListView{Dock=DockStyle.Fill,View=View.Details,CheckBoxes=true,FullRowSelect=true,MultiSelect=false,HideSelection=false};
    readonly Label summary=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly Label candidateTitle=Title(SakiText.Review),keepTitle=Title(SakiText.Keep);
    readonly PictureBox candidate=Viewer(),keeper=Viewer();
    readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill};
    readonly Button close=new Button{Text=SakiText.Cancel,Width=90,Height=31};
    readonly Button move=new Button{Text=SakiText.MoveRejected,Width=186,Height=31,FlatStyle=FlatStyle.Flat,
        BackColor=Color.FromArgb(192,0,93),ForeColor=Color.White,Enabled=false};
    readonly Button reset=new Button{Text=SakiText.RejectSuggested,Width=148,Height=31,Enabled=false};
    readonly Button clear=new Button{Text=SakiText.ClearChecks,Width=110,Height=31,Enabled=false};
    readonly System.ComponentModel.BackgroundWorker scan=new System.ComponentModel.BackgroundWorker{WorkerReportsProgress=true,WorkerSupportsCancellation=true};
    readonly System.ComponentModel.BackgroundWorker show=new System.ComponentModel.BackgroundWorker();
    readonly System.ComponentModel.BackgroundWorker relocate=new System.ComponentModel.BackgroundWorker{WorkerReportsProgress=true};
    readonly List<LowPhoto> rejected=new List<LowPhoto>();
    LowPhoto current;
    bool filling,closing;
    static PictureBox Viewer()
    {return new PictureBox{Dock=DockStyle.Fill,BackColor=Color.FromArgb(30,30,30),SizeMode=PictureBoxSizeMode.Zoom};}
    static Label Title(string name)
    {return new Label{Text=name,Dock=DockStyle.Fill,ForeColor=Color.FromArgb(112,26,58),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};}
    internal LowDialog(List<string> originals)
    {
        files=new List<string>(originals);
        Text="SAKI | "+SakiText.LowProfile;BackColor=Color.White;StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Segoe UI",9f);MinimumSize=new Size(760,520);ClientSize=new Size(980,680);
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=6,Padding=new Padding(10)};
        for(int i=0;i<2;i++)panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        foreach(int height in new[]{34,26,-58,-42,14,44})
            panel.RowStyles.Add(new RowStyle(height<0?SizeType.Percent:SizeType.Absolute,Math.Abs(height)));
        panel.Controls.Add(summary,0,0);panel.SetColumnSpan(summary,2);
        panel.Controls.Add(candidateTitle,0,1);panel.Controls.Add(keepTitle,1,1);
        panel.Controls.Add(candidate,0,2);panel.Controls.Add(keeper,1,2);
        list.Columns.Add(SakiText.Reject,214);list.Columns.Add("Score",62);list.Columns.Add(SakiText.Reason,259);list.Columns.Add(SakiText.Keep,185);list.Columns.Add(SakiText.SourceFolder,320);
        panel.Controls.Add(list,0,3);panel.SetColumnSpan(list,2);
        panel.Controls.Add(progress,0,4);panel.SetColumnSpan(progress,2);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
        footer.Controls.AddRange(new Control[]{move,close,clear,reset});
        panel.Controls.Add(footer,0,5);panel.SetColumnSpan(footer,2);
        Controls.Add(panel);
        ConfigureWorkers();
        list.SelectedIndexChanged+=delegate{PreviewSelection();};
        list.ItemChecked+=delegate{if(!filling)Counts();};
        reset.Click+=delegate{CheckRows(true);};clear.Click+=delegate{CheckRows(false);};
        move.Click+=delegate{ConfirmRejections();};close.Click+=delegate{Close();};
        Shown+=delegate{summary.Text=SakiText.ReadingOriginals;scan.RunWorkerAsync();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){
            if(!scan.IsBusy&&!relocate.IsBusy&&!show.IsBusy)return;
            e.Cancel=true;
            if(relocate.IsBusy)return;
            closing=true;current=null;scan.CancelAsync();summary.Text=SakiText.Closing;
        };
    }
    void ConfigureWorkers()
    {
        scan.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){
            // aislop-ignore-next-line ai-slop/csharp-sync-over-async -- DoWorkEventArgs.Result is assigned on the worker thread.
            e.Result=LowReview.Scan(files,delegate{return scan.CancellationPending;},scan.ReportProgress,issues);
        };
        scan.ProgressChanged+=Progress;relocate.ProgressChanged+=Progress;
        scan.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){
            if(closing){Close();return;}
            if(e.Error!=null){MessageBox.Show(this,e.Error.Message,Text);Close();return;}
            // aislop-ignore-next-line ai-slop/csharp-sync-over-async -- RunWorkerCompletedEventArgs.Result is available after the worker has completed.
            Fill((List<LowPhoto>)e.Result);
        };
        // aislop-ignore-next-line ai-slop/csharp-sync-over-async -- DoWorkEventArgs.Result transports the preview pair; no Task is involved.
        show.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){e.Result=new Pair((LowPhoto)e.Argument);};
        show.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){
            if(e.Error!=null){summary.Text=e.Error.Message;current=null;}
            // aislop-ignore-next-line ai-slop/csharp-sync-over-async -- RunWorkerCompletedEventArgs.Result is read only after completion and error checking.
            else using(var loaded=(Pair)e.Result){
                if(loaded.Item==current){
                    candidate.Image=loaded.Left;keeper.Image=loaded.Right;loaded.Left=loaded.Right=null;
                    if(loaded.Error!=null)summary.Text=loaded.Error;
                }else if(current!=null&&!closing)show.RunWorkerAsync(current);
            }
            if(closing)Close();else move.Enabled=!show.IsBusy&&list.CheckedItems.Count>0&&!relocate.IsBusy;
        };
        relocate.DoWork+=delegate{
            int n=0;
            foreach(var p in rejected){
                relocate.ReportProgress(n++*100/rejected.Count,p.Label);
                try{LowMove.One(p);Moved.Add(p.FileName);}
                catch(Exception ex){issues.Add(p.FileName+" | "+ex.Message);}
            }
        };
        relocate.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){
            if(e.Error!=null)issues.Add(e.Error.Message);
            progress.Value=100;
            SakiBatchUI.MostrarRelatorioLote(Text,SakiText.MovedToLowprofile+Moved.Count+" / "+rejected.Count,issues);
            Close();
        };
    }
    void Progress(object sender,System.ComponentModel.ProgressChangedEventArgs e)
    {progress.Value=e.ProgressPercentage;summary.Text=(sender==scan?SakiText.Reviewing:SakiText.Moving)+e.UserState;}
    void Fill(List<LowPhoto> rows)
    {
        if(issues.Count>0){SakiBatchUI.MostrarRelatorioLote(Text,SakiText.SkippedFiles+issues.Count,issues);issues.Clear();}
        if(rows.Count==0){MessageBox.Show(this,SakiText.NoCandidatesFoundInTheReadable,Text);Close();return;}
        filling=true;list.BeginUpdate();
        try{
            foreach(var p in rows){
                string why=p.Keep==null?p.Reason:p.Exact?SakiText.ExactDuplicate:SakiText.SimilarFrame;
                var row=new ListViewItem(new[]{p.Label,Math.Round(p.Score).ToString(),why,p.Keep==null?"":p.Keep.Label,Path.GetDirectoryName(p.FileName)});
                row.Tag=p;row.Checked=false;list.Items.Add(row);
            }
        }finally{list.EndUpdate();filling=false;}
        progress.Value=100;clear.Enabled=reset.Enabled=true;
        list.Items[0].Selected=true;Counts();
    }
    void CheckRows(bool suggested)
    {
        filling=true;
        try{foreach(ListViewItem row in list.Items)row.Checked=suggested&&((LowPhoto)row.Tag).Suggested;}
        finally{filling=false;}
        Counts();
    }
    void Counts()
    {
        int n=list.CheckedItems.Count;
        summary.Text=n+SakiText.RejectedSuffix+list.Items.Count+SakiText.ReviewNote;
        move.Text=SakiText.MoveRejectedCount+n+")";move.Enabled=n>0&&!show.IsBusy&&!relocate.IsBusy;
    }
    sealed class Pair:IDisposable
    {
        internal Bitmap Left,Right;
        internal readonly LowPhoto Item;
        internal string Error;
        internal Pair(LowPhoto item)
        {
            Item=item;
            try{Left=LowPhoto.Preview(item.FileName,900);if(item.Keep!=null)Right=LowPhoto.Preview(item.Keep.FileName,900);}
            catch(Exception ex){Error=ex.Message;}
        }
        public void Dispose(){if(Left!=null)Left.Dispose();if(Right!=null)Right.Dispose();}
    }
    static void Release(PictureBox box)
    {Image previous=box.Image;box.Image=null;if(previous!=null)previous.Dispose();}
    void PreviewSelection()
    {
        if(list.SelectedItems.Count==0||closing||relocate.IsBusy)return;
        Release(candidate);Release(keeper);
        current=(LowPhoto)list.SelectedItems[0].Tag;
        candidateTitle.Text=SakiText.ReviewTitle+current.Label+"  ·  "+Math.Round(current.Score)+"/100";
        keepTitle.Text=current.Keep==null?"":(SakiText.KeepTitle+current.Keep.Label+"  ·  "+Math.Round(current.Keep.Score)+"/100");
        var grid=(TableLayoutPanel)candidate.Parent;
        bool compare=current.Keep!=null;
        keeper.Visible=keepTitle.Visible=compare;
        grid.SetColumnSpan(candidate,compare?1:2);
        move.Enabled=false;
        if(!show.IsBusy)show.RunWorkerAsync(current);
    }
    void ConfirmRejections()
    {
        if(show.IsBusy||scan.IsBusy||relocate.IsBusy)return;
        rejected.Clear();
        foreach(ListViewItem row in list.Items){
            var item=(LowPhoto)row.Tag;item.Rejected=row.Checked;
            if(item.Rejected)rejected.Add(item);
        }
        if(rejected.Count==0)return;
        string message=SakiText.Move+rejected.Count+SakiText.ConfirmMove+
            SakiText.UnsavedWarning;
        if(MessageBox.Show(this,message,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        list.Enabled=clear.Enabled=reset.Enabled=move.Enabled=close.Enabled=false;
        relocate.RunWorkerAsync();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){Release(candidate);Release(keeper);scan.Dispose();show.Dispose();relocate.Dispose();}
        base.Dispose(disposing);
    }
}

#endregion
