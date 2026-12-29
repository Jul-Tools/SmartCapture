using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;

[assembly:AssemblyProduct("SmartCapture")]
[assembly:AssemblyCompany("Jul-Tools")]
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:AssemblyTitle("SmartCapture")]

namespace JulTools {
public sealed class Session {
    public readonly string Folder;
    public int Saved, Similar, Black;
    byte[] previous;
    public Session(string root) {
        if (!Path.IsPathRooted(root)) throw new IOException("Choose an absolute output folder.");
        Folder = Path.Combine(root, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder,"capture.csv"),"file,time,reason,change_percent\r\n");
    }
    static byte[] Sample(Bitmap image) {
        using (Bitmap small=new Bitmap(320,180,PixelFormat.Format24bppRgb)) {
            using(Graphics g=Graphics.FromImage(small)) {
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.DrawImage(image,0,0,320,180);
            }
            BitmapData data=small.LockBits(new Rectangle(0,0,320,180),ImageLockMode.ReadOnly,small.PixelFormat);
            try {
                byte[] buf=new byte[320*180*3];
                Marshal.Copy(data.Scan0,buf,0,buf.Length);
                return buf;
            } finally { small.UnlockBits(data); }
        }
    }
    public static double Difference(byte[] a,byte[] b) {
        if (b==null) return 100;
        int changed=0;
        for(int i=0;i<a.Length;i+=3)
            if(Math.Abs(a[i]-b[i])>18 || Math.Abs(a[i+1]-b[i+1])>18 || Math.Abs(a[i+2]-b[i+2])>18) changed++;
        return 300.0*changed/a.Length;
    }
    public void Save(Bitmap image,string reason,double threshold) {
        byte[] sample=Sample(image);
        if(!sample.Any(x=>x>12)){Black++;return;}
        double diff=Difference(sample,previous);
        if(reason=="change" && previous!=null && (diff==0 || diff<threshold)){Similar++;return;}
        string name=(Saved+1).ToString("D6")+".png", path=Path.Combine(Folder,name);
        string timestamp=DateTimeOffset.Now.ToString("o");
        try {
            image.Save(path+".part",ImageFormat.Png);
            File.Move(path+".part",path);
        } finally { if(File.Exists(path+".part")) File.Delete(path+".part"); }
        previous=sample;
        Saved++;
        File.AppendAllText(Path.Combine(Folder,"capture.csv"),name+","+timestamp+","+reason+","+diff.ToString("F4",CultureInfo.InvariantCulture)+"\r\n");
    }
}

public sealed class Studio:Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static readonly bool Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
    static readonly string Pref=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Jul-Tools","SmartCapture","settings.txt");
    static readonly Keys[] Defaults={Keys.F8,Keys.F9,Keys.F10,Keys.Control|Keys.Shift|Keys.S};
    Keys[] keys=(Keys[])Defaults.Clone();
    Button[] caps=new Button[4];
    Button start,pause,stop,open;
    Label state,summary;
    Panel options;
    TextBox root;
    ComboBox monitor;
    NumericUpDown interval,threshold;
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    Icon recordingIcon,pausedIcon;
    static Icon Indicator(bool pause){
        using(var bmp=new Bitmap(32,32))
        using(var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using(var pen=new Pen(Color.White,3)){
                foreach(int x in new[]{2,29})foreach(int y in new[]{2,29}){
                    g.DrawLine(pen,x,y,x<10?10:21,y);
                    g.DrawLine(pen,x,y,x,y<10?10:21);
                }
            }
            if(pause){g.FillRectangle(Brushes.Gold,8,7,6,18);g.FillRectangle(Brushes.Gold,18,7,6,18);}
            else g.FillEllipse(Brushes.Red,5,5,22,22);
            IntPtr handle=bmp.GetHicon();
            try{using(var icon=Icon.FromHandle(handle))return (Icon)icon.Clone();}
            finally{DestroyIcon(handle);}
        }
    }
    NotifyIcon tray=new NotifyIcon();
    ContextMenuStrip menu=new ContextMenuStrip();
    Timer timer=new Timer();
    Session session;
    bool active,paused,busy,valid,stopping;
    int editing=-1;
    string pending="";
    Rectangle area;
    static string KeyText(Keys key){return new KeysConverter().ConvertToInvariantString(key);}
    public static bool Allowed(Keys key) {
        Keys k=key&Keys.KeyCode;
        return (k>=Keys.F1 && k<=Keys.F11) ||
            (((key&(Keys.Control|Keys.Alt))!=0) && ((k>=Keys.A && k<=Keys.Z)||(k>=Keys.D0 && k<=Keys.D9)));
    }
    T Put<T>(Control parent,T c,int x,int y,int w,int h) where T:Control {
        c.SetBounds(x,y,w,h);
        parent.Controls.Add(c);return c;
    }
    Label Caption(Control p,string s,int x,int y,int w,int h,float size,Color color,bool bold=false) {
        return Put(p,new Label{Text=s,ForeColor=color,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),
            TextAlign=ContentAlignment.MiddleLeft,BackColor=Color.Transparent},x,y,w,h);
    }
    static Color C(int rgb){return Color.FromArgb(255,Color.FromArgb(rgb));}
    static readonly Color Base=C(0x12161c), Strip=C(0x1b2028), Field=C(0x29313c), Ink=C(0xf5f7fb), Muted=C(0xafbbca), Lime=C(0xbafa72);
    sealed class KeyButton:Button {
        public string Symbol="";
        public bool Round;
        public KeyButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;DoubleBuffered=true;UseVisualStyleBackColor=false;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Parent.BackColor);
            bool hover=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color bg=Enabled?BackColor:Field, fg=Enabled?ForeColor:C(0x8491a1);
            if(hover)bg=MouseButtons==MouseButtons.Left?ControlPaint.Dark(bg,.12f):ControlPaint.Light(bg,.14f);
            float scale=g.DpiX/96f;
            int d=Math.Max(6,(int)(14*scale));
            using(var fill=new SolidBrush(bg))
            using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
                if(Round){
                    using(var rim=new Pen(Enabled?C(0x9f3c48):Field,2*scale))g.DrawEllipse(rim,2,2,Width-5,Height-5);
                    int inset=(int)(7*scale);g.FillEllipse(fill,inset,inset,Width-inset*2-1,Height-inset*2-1);
                }else{
                    path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d-1,0,d,d,270,90);
                    path.AddArc(Width-d-1,Height-d-1,d,d,0,90);path.AddArc(0,Height-d-1,d,d,90,90);path.CloseFigure();g.FillPath(fill,path);
                }
            }
            var rect=ClientRectangle;
            if(Symbol!=""){
                var saved=g.Save();
                float dx=Text==""?Width/2f:Width/2f-(TextRenderer.MeasureText(Text,Font).Width+21*scale)/2+9*scale;
                g.TranslateTransform(dx,Height/2f);g.ScaleTransform(scale,scale);
                using(var p=new Pen(fg,1.7f))using(var b=new SolidBrush(fg)){
                    p.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                    switch(Symbol){
                    case "pause":g.FillRectangle(b,-7,-8,5,16);g.FillRectangle(b,2,-8,5,16);break;
                    case "play":g.FillPolygon(b,new[]{new Point(-6,-9),new Point(9,0),new Point(-6,9)});break;
                    case "stop":g.FillRectangle(b,-7,-7,14,14);break;
                    case "folder":g.DrawPolygon(p,new[]{new Point(-9,-7),new Point(-3,-7),new Point(0,-4),new Point(9,-4),new Point(9,7),new Point(-9,7)});g.DrawLine(p,-9,-1,9,-1);break;
                    case "save":g.DrawPolygon(p,new[]{new Point(-7,-7),new Point(4,-7),new Point(7,-4),new Point(7,7),new Point(-7,7)});g.DrawRectangle(p,-4,1,8,6);g.DrawLine(p,-3,-4,2,-4);break;
                    case "check":g.DrawLines(p,new[]{new Point(-7,0),new Point(-2,5),new Point(7,-5)});break;
                    case "settings":for(int i=-1;i<=1;i++){int x=i==0?3:-3,y=i*6;g.DrawLine(p,-8,y,x-2,y);g.DrawLine(p,x+2,y,8,y);g.DrawEllipse(p,x-2,y-2,4,4);}break;
                    }
                }
                g.Restore(saved);rect.X+=(int)(24*scale);rect.Width-=rect.X;
            }
            TextRenderer.DrawText(g,Text,Font,rect,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),fg,bg);
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Invalidate();}
    }
    KeyButton Btn(Control p,string text,int x,int y,int w,int h,Action action,string symbol=""){
        var b=Put(p,new KeyButton{Text=text,Symbol=symbol,BackColor=Field,ForeColor=Ink,Font=new Font("Segoe UI",9,FontStyle.Bold)},x,y,w,h);
        b.Click+=delegate{action();};return b;
    }
    Label clock,count,rate,change,recKey,pauseKey,stopKey;
    KeyButton settings,save;
    Stopwatch elapsed=new Stopwatch();
    ToolTip tips=new ToolTip();
    void Clock(){
        var t=elapsed.Elapsed;
        string time=String.Format("{0:00}:{1:00}:{2:00}",(int)t.TotalHours,t.Minutes,t.Seconds);
        if(clock.Text!=time)clock.Text=time;
    }
    void Details(){
        rate.Text=interval.Value+" ms";
        change.Text=threshold.Value.ToString("0.00")+" %";
    }
    void Dirty(){
        Details();save.Text="Save settings";save.Symbol="save";save.BackColor=Lime;save.ForeColor=Base;save.Invalidate();
    }
    sealed class MonitorNotice:Form {
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {
                CreateParams cp=base.CreateParams;
                if(Windows)cp.ExStyle|=0x08000000|0x80|0x20; // No activation, tool window, transparent paint order
                return cp;
            }
        }
    }
    readonly Screen[] displays=Screen.AllScreens;
    readonly Timer noticeTimer=new Timer{Interval=2000};
    readonly System.Collections.Generic.List<Form> notices=new System.Collections.Generic.List<Form>();
    KeyButton identify;
    static string DisplayName(Screen screen,int index){
        return "Display "+(index+1)+(screen.Primary?" (Primary)":"");
    }
    public static int[] DisplayTargets(int index,int count){
        if(count<1||index<0||index>count)throw new IOException("Select a display.");
        return index==count?Enumerable.Range(0,count).ToArray():new[]{index};
    }
    public static Rectangle NoticeBounds(Rectangle area,Size size){
        int w=Math.Min(area.Width,size.Width),h=Math.Min(area.Height,size.Height);
        return new Rectangle(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
    }
    int[] SelectedDisplays(){
        Screen[] current=Screen.AllScreens;
        if(current.Length!=displays.Length||current.Where((s,i)=>s.DeviceName!=displays[i].DeviceName||
           s.Bounds!=displays[i].Bounds||s.Primary!=displays[i].Primary).Any())
            throw new IOException("Displays changed. Restart SmartCapture.");
        return DisplayTargets(monitor.SelectedIndex,displays.Length);
    }
    void ClearNotices(){
        noticeTimer.Stop();
        foreach(var notice in notices)notice.Dispose();
        notices.Clear();
    }
    void Identify(){
        ClearNotices();
        if(active||!Visible)return;
        try{
            var targets=SelectedDisplays();
            foreach(int i in targets){
                var screen=displays[i];
                var bounds=screen.Bounds;
                var notice=new MonitorNotice{FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,
                    StartPosition=FormStartPosition.Manual,TopMost=true,BackColor=Base,AutoScaleMode=AutoScaleMode.None};
                notices.Add(notice);
                notice.ClientSize=new Size(360,144);
                Put(notice,new Panel{BackColor=Lime},0,0,5,144);
                Caption(notice,targets.Length>1?"SMARTCAPTURE   /   ALL DISPLAYS":"SMARTCAPTURE   /   SELECTED",24,12,320,25,10,Lime,true);
                Caption(notice,DisplayName(screen,i),21,38,335,58,22,Ink,true);
                Caption(notice,bounds.Width+" × "+bounds.Height,24,96,318,32,13,Muted);
                using(var g=CreateGraphics()){
                    float scale=g.DpiX/96f;
                    if(Math.Abs(scale-1f)>.001f)notice.Scale(new SizeF(scale,scale));
                }
                notice.Bounds=NoticeBounds(bounds,notice.Size);
                notice.Show(this);
            }
            noticeTimer.Start();
        }catch(Exception ex){ClearNotices();summary.Text=ex.Message;}
    }
    Panel guide;
    KeyButton help,next,visit;
    KeyButton[] topics=new KeyButton[5];
    Label heading,body,detail;
    TextBox location;
    int page;
    bool returnSettings;
    void BuildGuide(Panel header){
        help=Btn(header,"?   Help",423,12,101,36,ToggleHelp);
        guide=Put(this,new Panel{BackColor=Strip},0,316,680,238);
        string[] titles={"1  Start","2  Shortcuts","3  Interval","4  Change %","5  Find files"};
        for(int i=0;i<5;i++){
            int index=i;
            topics[i]=Btn(guide,titles[i],20+i*129,12,123,32,delegate{GuidePage(index);});
        }
        heading=Caption(guide,"",20,50,640,31,13,Ink,true);
        body=Caption(guide,"",21,82,638,61,10,Ink);
        detail=Caption(guide,"",21,144,638,36,9,Lime,true);
        location=Put(guide,new TextBox{ReadOnly=true,BackColor=Field,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,AccessibleName="Session location"},23,150,633,27);
        Btn(guide,"Close help",20,188,121,35,ToggleHelp);
        visit=Btn(guide,"Open session",290,188,183,35,Open,"folder");
        next=Btn(guide,"Next",488,188,169,35,delegate{if(page==4)ToggleHelp();else GuidePage(page+1);});
        next.BackColor=Lime;next.ForeColor=Base;
        guide.Visible=false;
    }
    void ToggleHelp(){
        if(guide.Visible){Expand(returnSettings);help.Focus();return;}
        returnSettings=options.Visible;
        Expand(true);
        options.Visible=false;settings.ForeColor=Ink;
        guide.Visible=true;help.ForeColor=Lime;
        GuidePage(0);
    }
    void GuidePage(int index){
        page=index;
        for(int i=0;i<5;i++){
            topics[i].ForeColor=i==page?Lime:Muted;
            topics[i].BackColor=i==page?Base:Field;
        }
        next.Text=page==4?"Done":"Next  >";
        detail.Visible=page!=4;location.Visible=page==4;
        visit.Visible=page==4&&session!=null&&!active;
        if(page==0){
            heading.Text="Turn a walkthrough into screenshots";
            body.Text="Choose a display. Use Identify to see it. Press REC or "+KeyText(keys[0])+" to hide this window. Each saved step becomes a full-resolution PNG for your guide. SmartCapture records no video or audio.";
            detail.Text="Check every "+interval.Value+" ms   /   Save at "+threshold.Value.ToString("0.00")+"% change   /   "+monitor.Text;
        }else if(page==1){
            heading.Text="Keep important steps, skip repeats";
            body.Text="Press "+KeyText(keys[3])+" to keep small changes. Pause before typing private data. If Windows blocks screen access, capture retries automatically. Click the tray icon to pause and return.";
            detail.Text=KeyText(keys[1])+"   Pause / resume     •     "+KeyText(keys[2])+"   Stop     •     Right-click the tray icon for controls";
        }else if(page==2){
            heading.Text="Interval  /  How often to check";
            body.Text="Every "+interval.Value+" ms, SmartCapture checks the screen. A shorter interval can catch brief menus but uses more CPU. A longer one can miss quick steps. Each check only saves a PNG if enough has changed.";
            detail.Text="500 ms = 2 checks per second    •    1,000 ms = 1 check per second";
        }else if(page==3){
            heading.Text="Change  /  How much must be different?";
            body.Text="Compared with the last saved image, at least "+threshold.Value.ToString("0.00")+"% of sampled pixels must change. Raise this to skip small animations. Lower it to catch subtle edits. Identical samples are skipped even at zero.";
            detail.Text="0.50% = 288 of 57,600 sample pixels    •    Force a step with "+KeyText(keys[3]);
        }else{
            heading.Text=session==null?"Where your next session will go":active?"Current session":"Last session  /  "+session.Saved+" PNG";
            body.Text="Press "+KeyText(keys[2])+" to stop, then click Folder. Each session has its own folder with numbered PNGs and capture.csv, a timeline of saved steps. Review images before sharing. Cloud folders may sync automatically.";
            location.Text=session==null?root.Text.Trim():session.Folder;
            location.Select(location.Text.Length,0);location.ScrollToCaret();
            tips.SetToolTip(location,location.Text);
        }
    }
    void Expand(bool show){
        guide.Visible=false;help.ForeColor=Ink;
        options.Visible=show;
        settings.ForeColor=show?Lime:Ink;
        ClientSize=new Size(ClientSize.Width,show?options.Bottom:options.Top);
        var bounds=Screen.FromControl(this).WorkingArea;
        if(Bottom>bounds.Bottom)Top=Math.Max(bounds.Top,bounds.Bottom-Height);
    }
    public Studio() {
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.None;
        Font=new Font("Segoe UI",10);Text="SmartCapture  |  Jul-Tools";
        BackColor=Base;ClientSize=new Size(680,554);FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        if(Windows)Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Panel header=Put(this,new Panel{BackColor=Strip},0,0,680,60);
        var brand=Put(header,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},18,10,132,40);
        using(var stream=new MemoryStream(Convert.FromBase64String(BrandPng)))
        using(var img=Image.FromStream(stream))brand.Image=new Bitmap(img);
        Put(header,new Panel{BackColor=Field},165,17,1,26);
        Caption(header,"SmartCapture",182,9,226,42,13,Ink,true);
        settings=Btn(header,"Settings",534,12,126,36,delegate{Expand(!options.Visible);},"settings");
        state=Caption(this,"READY",23,74,148,25,9,Lime,true);
        count=Caption(this,"0 PNG",173,74,110,25,9,Muted,true);
        count.TextAlign=ContentAlignment.MiddleRight;
        var timePanel=Put(this,new Panel{BackColor=Base},16,100,280,68);
        clock=Caption(timePanel,"00:00:00",0,0,280,68,34,Ink,true);
        clock.Dock=DockStyle.Fill;clock.AutoSize=false;
        clock.Font=new Font("Consolas",34,FontStyle.Bold);
        Put(this,new Panel{BackColor=Field},304,83,1,84);
        start=Btn(this,"REC",326,70,92,92,Begin);
        ((KeyButton)start).Round=true;start.Font=new Font("Segoe UI",13,FontStyle.Bold);start.BackColor=C(0xe33043);start.ForeColor=Color.White;
        pause=Btn(this,"",442,89,54,54,Toggle,"pause");
        stop=Btn(this,"",521,89,54,54,End,"stop");
        open=Btn(this,"",600,89,54,54,Open,"folder");
        recKey=Caption(this,"F8",323,162,98,23,8.5f,Muted,true);
        pauseKey=Caption(this,"F9",425,162,88,23,8.5f,Muted,true);
        stopKey=Caption(this,"F10",504,162,88,23,8.5f,Muted,true);
        var folder=Caption(this,"Folder",592,162,70,23,8.5f,Muted,true);
        foreach(Label l in new[]{recKey,pauseKey,stopKey,folder}){l.TextAlign=ContentAlignment.MiddleCenter;l.AutoEllipsis=true;}
        tips.SetToolTip(open,"Open last session");open.AccessibleName="Open last session";
        Panel strip=Put(this,new Panel{BackColor=Strip},0,196,680,78);
        Caption(strip,"Capture display",20,6,210,24,9,Muted);
        monitor=Put(strip,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=Field,ForeColor=Ink,Font=new Font("Segoe UI",9)},23,34,248,30);
        foreach(Screen s in displays) {
            monitor.Items.Add(DisplayName(s,monitor.Items.Count)+"   "+s.Bounds.Width+" × "+s.Bounds.Height);
            if(s.Primary)monitor.SelectedIndex=monitor.Items.Count-1;
        }
        monitor.Items.Add("All displays");
        identify=Btn(strip,"Identify",280,30,86,32,Identify);
        identify.ForeColor=Lime;
        tips.SetToolTip(identify,"Show the selected display for two seconds");
        noticeTimer.Tick+=delegate{ClearNotices();};
        monitor.SelectedIndexChanged+=delegate{if(guide.Visible)GuidePage(page);Identify();};
        Caption(strip,"Interval",374,6,126,24,9,Muted);
        rate=Caption(strip,"",373,30,128,32,12,Ink,true);
        Caption(strip,"Min. change",521,6,139,24,9,Muted);
        change=Caption(strip,"",520,30,140,32,12,Ink,true);
        summary=Caption(this,"REC hides this window. Click SmartCapture near the clock (or under ^) to pause and return.",20,274,640,42,9,Muted);
        options=Put(this,new Panel{BackColor=Strip},0,316,680,238);
        Caption(options,"Session folder",20,9,312,24,9,Muted);
        root=Put(options,new TextBox{BackColor=C(0xdce4ed),ForeColor=Base,BorderStyle=BorderStyle.FixedSingle,Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"SmartCapture")},23,38,282,28);
        Btn(options,"",311,34,42,33,delegate{
            using(var d=new FolderBrowserDialog{SelectedPath=root.Text})
                if(d.ShowDialog(this)==DialogResult.OK)root.Text=d.SelectedPath;
        },"folder").AccessibleName="Browse for folder";
        Caption(options,"Interval (ms)",374,9,141,24,9,Muted);
        Caption(options,"Change (%)",521,9,141,24,9,Muted);
        interval=Put(options,new NumericUpDown{Minimum=200,Maximum=5000,Increment=100,Value=500},377,38,121,28);
        threshold=Put(options,new NumericUpDown{DecimalPlaces=2,Minimum=0,Maximum=100,Increment=.05m,Value=.50m},524,38,132,28);
        foreach(var n in new[]{interval,threshold}){n.BackColor=C(0xdce4ed);n.ForeColor=Base;n.BorderStyle=BorderStyle.FixedSingle;n.ValueChanged+=delegate{Dirty();};}
        root.TextChanged+=delegate{Dirty();};
        string[] labels={"Record","Pause / resume","Stop","Save frame"};
        for(int i=0;i<4;i++){
            int j=i;
            Caption(options,labels[i],20+i*162,83,153,25,9,Muted);
            caps[i]=Btn(options,"",23+i*162,111,147,35,delegate{Edit(j);});
            caps[i].AccessibleName=labels[i]+" shortcut";
        }
        Put(options,new Panel{BackColor=Field},22,164,635,1);
        var reset=Btn(options,"Reset shortcuts",15,180,157,40,delegate{keys=(Keys[])Defaults.Clone();Dirty();if(Bind())summary.Text="Default shortcuts restored. Save settings to keep them.";});
        reset.BackColor=Strip;reset.ForeColor=Muted;
        save=Btn(options,"Save settings",482,179,175,41,delegate{if(Bind())Persist();},"save");
        Dirty();
        BuildGuide(header);
        menu.Items.Add("Start",null,delegate{Begin();});
        menu.Items.Add("Pause",null,delegate{Toggle();});
        menu.Items.Add("Save frame",null,delegate{Frame();});
        menu.Items.Add("Stop",null,delegate{End();});
        menu.Items.Add("Show controls",null,delegate{Reveal();});
        menu.Items.Add("Exit",null,delegate{Close();});
        if(Windows){recordingIcon=Indicator(false);pausedIcon=Indicator(true);}
        tray.ContextMenuStrip=menu;tray.Icon=Icon;
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Reveal();};
        timer.Tick+=delegate{Tick();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;End();}};
        FormClosed+=delegate{ClearNotices();noticeTimer.Dispose();timer.Dispose();Unbind();tray.Visible=false;tips.Dispose();brand.Image.Dispose();tray.Dispose();menu.Dispose();if(recordingIcon!=null)recordingIcon.Dispose();if(pausedIcon!=null)pausedIcon.Dispose();};
        Shown+=delegate{Restore();if(!Bind())Expand(true);tray.Visible=true;};
        ResumeLayout();
        using(var g=CreateGraphics()){
            float scale=g.DpiX/96f;
            if(Math.Abs(scale-1f)>.001f)Scale(new SizeF(scale,scale));
        }
        Expand(false);
    }
    void Restore(){
        if(!Windows || !File.Exists(Pref))return;
        try {
            string[] s=File.ReadAllLines(Pref);
            if(s.Length!=7) return;
            Keys[] k=s.Skip(3).Select(v=>(Keys)int.Parse(v)).ToArray();
            if(k.All(Allowed)&&k.Distinct().Count()==4)keys=k;
            interval.Value=decimal.Parse(s[1],CultureInfo.InvariantCulture);
            threshold.Value=decimal.Parse(s[2],CultureInfo.InvariantCulture);
            root.Text=s[0];
        }catch(Exception){summary.Text="Some settings could not be loaded. Check your settings.";}
    }
    void Persist(){
        try{
            if(!Windows)return;
            Directory.CreateDirectory(Path.GetDirectoryName(Pref));
            File.WriteAllLines(Pref,new[]{root.Text,interval.Value.ToString(CultureInfo.InvariantCulture),threshold.Value.ToString(CultureInfo.InvariantCulture)}.Concat(keys.Select(k=>((int)k).ToString())).ToArray());
            save.Text="Saved";save.Symbol="check";save.BackColor=Field;save.ForeColor=Lime;save.Invalidate();
            summary.Text="Settings saved.";
        }catch(Exception e){summary.Text=e.Message;}
    }
    void Unbind(){
        if(Windows)for(int i=0;i<4;i++)UnregisterHotKey(Handle,100+i);
        valid=false;
    }
    bool Bind(){
        Unbind();editing=-1;
        for(int i=0;i<4;i++)caps[i].Text=KeyText(keys[i]);
        for(int i=0;i<4;i++){
            Keys k=keys[i];
            uint mod=(uint)(((k&Keys.Alt)!=0?1:0)|((k&Keys.Control)!=0?2:0)|((k&Keys.Shift)!=0?4:0)|0x4000);
            if(!Allowed(k)||keys.Take(i).Contains(k)||(Windows&&!RegisterHotKey(Handle,100+i,mod,(uint)(k&Keys.KeyCode)))){
                Unbind();summary.Text=KeyText(k)+" is unavailable or repeated. Choose another shortcut.";RefreshState();return false;
            }
        }
        valid=true;RefreshState();return true;
    }
    void Edit(int i){
        Unbind();editing=i;
        for(int n=0;n<4;n++) caps[n].Text=n==i?"Press keys…":KeyText(keys[n]);
        summary.Text="F1–F11 or Ctrl / Alt + a letter or digit. Esc cancels.";
        RefreshState();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(guide.Visible&&key==Keys.Escape){ToggleHelp();return true;}
        if(editing<0)return base.ProcessCmdKey(ref msg,key);
        if(key==Keys.Escape){if(Bind())summary.Text="Shortcut edit cancelled.";return true;}
        if(Allowed(key)){keys[editing]=key;Dirty();summary.Text="Select Save settings to keep your shortcuts.";Bind();}
        return true;
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x312 && valid){
            switch(msg.WParam.ToInt32()){
                case 100: Begin();break; case 101: Toggle();break;
                case 102: End();break; case 103: Frame();break;
            }
            return;
        }
        base.WndProc(ref msg);
    }
    void RefreshState(){
        help.Enabled=editing<0;
        if(guide.Visible)GuidePage(page);
        bool running=active&&!paused&&!stopping;
        state.Text=stopping?"SAVING":paused?"PAUSED":waitingForDesktop?"WAITING":running?"CAPTURING":valid?"READY":"CHECK KEYS";
        state.ForeColor=paused||waitingForDesktop||!valid?Color.Gold:running?Color.Salmon:Lime;
        options.Enabled=identify.Enabled=monitor.Enabled=settings.Enabled=!active;
        count.Text=(session==null?0:session.Saved)+" PNG";Clock();
        start.Enabled=menu.Items[0].Enabled=valid&&!active;
        pause.Enabled=stop.Enabled=menu.Items[1].Enabled=menu.Items[3].Enabled=active&&!stopping;
        menu.Items[2].Enabled=running;
        menu.Items[1].Text=paused?"Resume":"Pause";
        recKey.Text=KeyText(keys[0]);pauseKey.Text=KeyText(keys[1]);stopKey.Text=KeyText(keys[2]);
        ((KeyButton)pause).Symbol=paused?"play":"pause";pause.Invalidate();
        pause.AccessibleName=menu.Items[1].Text;stop.AccessibleName="Stop";
        tips.SetToolTip(start,"Record  "+recKey.Text);tips.SetToolTip(pause,pause.AccessibleName+"  "+pauseKey.Text);tips.SetToolTip(stop,"Stop  "+stopKey.Text);
        open.Enabled=!active&&session!=null;
        int[] order={0,1,3,2};
        for(int i=0;i<4;i++)((ToolStripMenuItem)menu.Items[i]).ShortcutKeyDisplayString=KeyText(keys[order[i]]);
        menu.Items[4].Text=running?"Pause and show controls":"Show controls";
        string hint="SmartCapture | "+state.Text+(active?" | "+pauseKey.Text+" "+menu.Items[1].Text+" | "+stopKey.Text+" Stop":" | Click to open");
        tray.Text=hint.Length<=63?hint:"SmartCapture | "+state.Text+" | Right-click for controls";
        Icon indicator=running?recordingIcon:paused?pausedIcon:Icon;
        if(indicator!=null&&tray.Icon!=indicator)tray.Icon=indicator;
        if(session!=null&&active)summary.Text=waitingForDesktop?"Screen unavailable. Recording will resume automatically.":Stats();
    }
    string Stats(){return session.Saved+" saved    •    "+session.Similar+" similar    •    "+session.Black+" black frames skipped"+(interruptions==0?"":"    •    Screen interruptions: "+interruptions);}
    void Begin(){
        if(active||!valid)return;
        try{
            ClearNotices();
            var targets=SelectedDisplays();
            area=targets.Select(i=>displays[i].Bounds).Aggregate(Rectangle.Union);
            session=new Session(root.Text.Trim());Persist();
            if(guide.Visible)Expand(false);
            interruptions=0;waitingForDesktop=false;
            elapsed.Restart();active=true;pending="start";Hide();RefreshState();
            timer.Interval=Math.Max(500,(int)interval.Value);timer.Start();
        }catch(Exception e){summary.Text=e.Message;}
    }
    void Toggle(){
        if(!active||stopping)return;
        paused=!paused;
        if(paused){waitingForDesktop=false;elapsed.Stop();timer.Stop();pending="";}
        else{if(guide.Visible)Expand(false);elapsed.Start();Hide();pending="resume";timer.Interval=Math.Max(500,(int)interval.Value);timer.Start();}
        RefreshState();
    }
    void Frame(){
        if(!active||paused||stopping)return;
        pending="manual";
        if(!busy && !menu.Visible)Tick();
    }
    bool waitingForDesktop;
    int interruptions;
    Action<Graphics,Rectangle> readScreen=delegate(Graphics g,Rectangle region){
        g.CopyFromScreen(region.Location,Point.Empty,region.Size);
    };
    async void Tick(){
        if(!active||paused||busy||stopping||menu.Visible)return;
        busy=true;
        timer.Interval=(int)interval.Value;
        string reason=pending==""?"change":pending;pending="";
        double limit=(double)threshold.Value;
        string error=null;
        try{
            using(Bitmap bmp=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb)){
                using(Graphics g=Graphics.FromImage(bmp)){
                    // Windows can temporarily deny screen reads during a secure desktop switch.
                    // Never retry file writes here or try to access the protected desktop.
                    try{readScreen(g,area);}
                    catch(ExternalException){
                        if(!waitingForDesktop)interruptions++;
                        waitingForDesktop=true;
                        timer.Interval=Math.Max(500,(int)interval.Value);
                        RefreshState();
                        return;
                    }
                }
                if(waitingForDesktop&&reason=="change")reason="resume";
                waitingForDesktop=false;
                await Task.Run(delegate{session.Save(bmp,reason,limit);});
            }
        }catch(Exception e){error=e.Message;}
        finally{busy=false;}
        if(stopping||error!=null){End();if(error!=null)summary.Text="Capture stopped: "+error;}
        else RefreshState();
    }
    void Reveal(){
        if(active&&!paused&&!stopping)Toggle();
        Show();WindowState=FormWindowState.Normal;Activate();
    }
    void End(){
        if(!active)return;
        elapsed.Stop();timer.Stop();pending="";
        if(busy){stopping=true;RefreshState();return;}
        active=paused=stopping=waitingForDesktop=false;RefreshState();summary.Text=Stats();Reveal();
    }
    void Open(){
        if(session==null||active)return;
        try{Process.Start(new ProcessStartInfo(session.Folder){UseShellExecute=true});}
        catch(Exception e){summary.Text=e.Message;}
    }
    [STAThread] public static void Main(){
        if(Windows)SetProcessDPIAware();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool created;
        using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
              @"Local\JulTools.SmartCapture.Show.140",out created)){
            if(!created){signal.Set();return;}
            using(var studio=new Studio())
            using(var listener=new Timer{Interval=300}){
                listener.Tick+=delegate{if(signal.WaitOne(0))studio.Reveal();};
                listener.Start();
                Application.Run(studio);
            }
        }
    }
    // Jul-Tools wordmark for dark backgrounds. Embedded for standalone builds.
    const string BrandPng=@"
iVBORw0KGgoAAAANSUhEUgAABLAAAAFoCAYAAABHdAIqAABcBElEQVR4nO3dd5xcZ3n3/899ZnZ3pJE0araxLfdeAONCD6K3QICAgCdOQoIJaQRICEl4iAk9
JJBQHkJCCRA6mBD6jw6mGleai4wptmUbS1Y5ko50dnfm3L8/zsjIjmxpd2fmzOx+3q/Xhtjanfua2WvHe7667+uAJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmS
JEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmS
JEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmS
JEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmSJEmS
JEmSJEmSJEmSJEmSJEmSJEmSJKnvQtUFLCCBX7/eAdb62quPDo5wQez+Q+x+SJIkSZIkAWVIVYN1NdaurZf/P0nFNUkJkJQ9eXtfGqJKkiRJkkaCF7Bz191Z
tTbp7nrp7OuTDjro1CVjy8KKPJ+MSRg7tlaLh3WKEInR74F6J4RIEkMsYhaLzhWwiLGJbOrWn/984118RVL27oURKHCnliRJkiRpCBmezE6gvPAPcGF77z9Y
s2bNot2heVqo1+8ROp0HQDwWwjHA4cDBMRKTJEyEkJgUqI8iRaeYDMQAYReB9RG21kguL4jXxCLeMFnwkx03X7P5Tl9Yg3XABYZZkiRJkqShYYA1M3t2q/w6
tDr11PHVO4t7BuIDYwxrQ+CcEMKRhEAgEIndGCAS4+15QIS4z51aUm+E7lFWgEAIAQJ36MkYO1sgXB7gm4HkO8l0+0e33HLtbXs9SPfr3ZklSZIkSaqWAdb+
dXdb/foi/vjjj5/Y1q7fPxThSRCfQAgnhJDQTQWIZVJVEGMsX+GwZ4D7XkPcpb7bO3Qqyn8TI4EAIRBCEvYErTESY7EJ+BokH5+i9tX0hh9v/fWXr6u5K0uS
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
IcaXJUntqKLoUF6Uh1rFBUrDrAAISS2JRZEDb0smx152660/ynDelSRJkiSpxxZwgAX8egdaceihJ65ujyfnEzkvJLVmLDoRYmGQJd1BATGGUKtBJBI+FYmv
uO36q6/o/rnhlSRJkiSp5xZ6gNX1691YB6856Z6xlrw6wG8RArEo4l47sny9tFB1IBJCrUYAYry8U4RXbL7xqk93/7xGuSvLI7iSJEmSpJ4zkPm1AGtre2b2
HHTEiQ8mJH8dQnhSCAl7HS102LsWigJihFALSQIEiMXlEP5l4/VXfZTb51zt+VxJkiRJkvrDAOt/u8MF+UFHnPrgmMRnhMizkiRZGmMkxgJibBNCgmGW5pei
e3Q2CSEkhARiQYzxUxDfv+mG9Z8C9gxm97igJEmSJGkgDLDuWo3yOFQBcMhRJx0dCU8pIs8KIdw7CQl3DLMIELrbVKSR0e3xGO8YWkVijL+E+KkYwn/tNeOK
vY/cSpIkSZI0CIYt+1eDdex1wR5WHXHSWQnJE0h4InBmEhIicc9Ff3dmFnSPG+79IVVlz2yqMqyKQAihPB4YCIQ9gewNwOcD4b9r04u/e8stl+3qfl0C6wJc
4JwrSZIkSdLAGaocuD0X8HfYebLqiJPOTgIPhfAQYjw7JMmh5clCiDECsfu/7BVsSYMUAlAjhO5GwdCdwx6JRbGNwA8IfJtO8h0m+famTVft3OuL77ATUZIk
SZKkKhhgzVx3N9XaZM/A9z0OOeRezdiYuleM4cGEeHiM8X7AoYFwaAhhPITErSuqQCQWnSlgB4TrIvGaEOONxPp3ao2py3513XWb7vj562pwAXhXQUmSJEnS
kDDAmrukG2ZF9jHQ+tBDz1qcNKdWTubtY5NaOLwoYpGEeDKEo2Isirhnu5bUA6E7zCpEdkTCd0liiEXM4sT4FY1d07tvvvmazfv4sm4PHxw9IihJkiRJ0vxX
HtVibb388A6FGjoJrKuxdm2d8nigIbYkSZIkaeh58dp/ew1xX+vrrQocHOGCciCbu6skSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIk
SZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIk
SZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIk
SZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIkSZIk
SZIkSZIkSZIk7cv/Dzja7b2DY96GAAAAAElFTkSuQmCC";
}
}
