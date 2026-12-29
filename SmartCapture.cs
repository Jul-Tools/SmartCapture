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
[assembly:AssemblyVersion("1.0.0.0")]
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
    static readonly Color Paper=Color.FromArgb(244,247,251), Ink=Color.FromArgb(22,37,59),
        Accent=Color.FromArgb(0,115,102), Muted=Color.FromArgb(77,96,120);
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
    Button Btn(Control p,string text,int x,int y,int w,int h,Action action) {
        Button b=Put(p,new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Ink,Cursor=Cursors.Hand},x,y,w,h);
        b.FlatAppearance.BorderColor=Color.FromArgb(208,217,229);
        b.Click+=delegate{action();};return b;
    }
    void Green(Button b){b.BackColor=Accent;b.ForeColor=Color.White;b.FlatAppearance.BorderSize=0;}
    public Studio() {
        SuspendLayout();
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Font=new Font("Segoe UI",10);Text="SmartCapture  |  Jul-Tools";
        BackColor=Paper;ClientSize=new Size(620,556);FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        if(Windows) Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Panel header=Put(this,new Panel{BackColor=Ink},0,0,620,96);
        Caption(header,"JUL-TOOLS     /     DESKTOP",26,10,380,22,9,Color.Turquoise,true);
        Caption(header,"SmartCapture",24,31,350,54,24,Color.White,true);
        state=Caption(header,"READY",408,30,186,36,11,Color.Turquoise,true);
        state.TextAlign=ContentAlignment.MiddleRight;
        options=Put(this,new Panel{BackColor=Color.White},20,114,580,306);
        Caption(options,"Capture source",18,10,245,26,10,Ink,true);
        Caption(options,"Interval (ms)",291,10,128,26,10,Ink,true);
        Caption(options,"Change (%)",436,10,124,26,10,Ink,true);
        monitor=Put(options,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},18,40,252,30);
        foreach(Screen s in Screen.AllScreens) {
            monitor.Items.Add((s.Primary?"Primary":"Display "+(monitor.Items.Count+1))+"   "+s.Bounds.Width+" × "+s.Bounds.Height);
            if(s.Primary)monitor.SelectedIndex=monitor.Items.Count-1;
        }
        monitor.Items.Add("All displays");
        interval=Put(options,new NumericUpDown{Minimum=200,Maximum=5000,Increment=100,Value=500},291,40,125,30);
        threshold=Put(options,new NumericUpDown{DecimalPlaces=2,Minimum=0,Maximum=100,Increment=.05m,Value=.15m},436,40,124,30);
        Caption(options,"Save sessions to",18,79,365,24,10,Ink,true);
        root=Put(options,new TextBox{Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"SmartCapture")},18,108,430,30);
        Btn(options,"Browse…",458,105,102,32,delegate{
            using(var d=new FolderBrowserDialog{SelectedPath=root.Text})
                if(d.ShowDialog(this)==DialogResult.OK)root.Text=d.SelectedPath;
        });
        Caption(options,"Global shortcuts",18,150,185,25,10,Ink,true);
        Caption(options,"Click a shortcut, then press new keys.",219,150,348,25,9,Muted);
        string[] labels={"Start","Pause / resume","Stop","Save frame"};
        for(int i=0;i<4;i++){
            int j=i;
            Caption(options,labels[i],18+i*138,180,133,24,9,Muted);
            caps[i]=Btn(options,"",18+i*138,206,128,36,delegate{Edit(j);});
        }
        Btn(options,"Defaults",18,258,110,32,delegate{keys=(Keys[])Defaults.Clone();Bind();});
        Btn(options,"Save settings",410,258,150,32,delegate{if(Bind())Persist();});
        summary=Caption(this,"Local PNGs  •  Start hides this window. Use the tray icon for controls.",22,425,577,44,9,Muted);
        start=Btn(this,"Start",20,480,172,50,Begin);Green(start);
        pause=Btn(this,"Pause",202,480,118,50,Toggle);
        stop=Btn(this,"Stop",330,480,104,50,End);
        open=Btn(this,"Open folder",444,480,156,50,Open);
        menu.Items.Add("Start",null,delegate{Begin();});
        menu.Items.Add("Pause",null,delegate{Toggle();});
        menu.Items.Add("Save frame",null,delegate{Frame();});
        menu.Items.Add("Stop",null,delegate{End();});
        menu.Items.Add("Show controls",null,delegate{Reveal();});
        menu.Items.Add("Exit",null,delegate{Close();});
        tray.ContextMenuStrip=menu;tray.Icon=Icon;tray.DoubleClick+=delegate{Reveal();};
        timer.Tick+=delegate{Tick();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;End();}};
        FormClosed+=delegate{timer.Dispose();Unbind();tray.Visible=false;tray.Dispose();menu.Dispose();};
        Shown+=delegate{Restore();Bind();tray.Visible=true;};
        ResumeLayout();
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
            summary.Text="Settings saved. Pause before entering private information.";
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
        if(editing<0)return base.ProcessCmdKey(ref msg,key);
        if(key==Keys.Escape){if(Bind())summary.Text="Shortcut edit cancelled.";return true;}
        if(Allowed(key)){keys[editing]=key;summary.Text="Select Save settings to keep your shortcuts.";Bind();}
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
        bool running=active&&!paused&&!stopping;
        state.Text=stopping?"SAVING":paused?"PAUSED":running?"CAPTURING":valid?"READY":"CHECK KEYS";
        state.ForeColor=paused?Color.Gold:running?Color.Salmon:Color.Turquoise;
        options.Enabled=!active;
        start.Enabled=menu.Items[0].Enabled=valid&&!active;
        pause.Enabled=stop.Enabled=menu.Items[1].Enabled=menu.Items[3].Enabled=active&&!stopping;
        menu.Items[2].Enabled=running;
        menu.Items[1].Text=paused?"Resume":"Pause";
        start.Text="Start   "+KeyText(keys[0]);pause.Text=menu.Items[1].Text;stop.Text="Stop";
        open.Enabled=!active&&session!=null;
        tray.Text="SmartCapture • "+state.Text+(session==null?"":" • "+session.Saved+" PNG");
        tray.Icon=running?SystemIcons.Information:paused?SystemIcons.Warning:Icon;
        if(session!=null&&active)summary.Text=Stats();
    }
    string Stats(){return session.Saved+" saved    •    "+session.Similar+" similar    •    "+session.Black+" black frames skipped";}
    void Begin(){
        if(active||!valid)return;
        try{
            var screens=Screen.AllScreens;
            if(screens.Length+1!=monitor.Items.Count)throw new IOException("Displays changed. Restart SmartCapture.");
            area=monitor.SelectedIndex==screens.Length?SystemInformation.VirtualScreen:screens[monitor.SelectedIndex].Bounds;
            session=new Session(root.Text.Trim());Persist();
            active=true;pending="start";Hide();RefreshState();
            timer.Interval=Math.Max(500,(int)interval.Value);timer.Start();
        }catch(Exception e){summary.Text=e.Message;}
    }
    void Toggle(){
        if(!active||stopping)return;
        paused=!paused;
        if(paused){timer.Stop();pending="";}
        else{Hide();pending="resume";timer.Interval=Math.Max(500,(int)interval.Value);timer.Start();}
        RefreshState();
    }
    void Frame(){
        if(!active||paused||stopping)return;
        pending="manual";
        if(!busy && !menu.Visible)Tick();
    }
    async void Tick(){
        if(!active||paused||busy||stopping||menu.Visible)return;
        busy=true;
        timer.Interval=(int)interval.Value;
        string reason=pending==""?"change":pending;pending="";
        double limit=(double)threshold.Value;
        string error=null;
        try{
            using(Bitmap bmp=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb)){
                using(Graphics g=Graphics.FromImage(bmp))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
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
        timer.Stop();pending="";
        if(busy){stopping=true;RefreshState();return;}
        active=paused=stopping=false;RefreshState();summary.Text=Stats();Reveal();
    }
    void Open(){
        if(session==null||active)return;
        try{Process.Start(new ProcessStartInfo(session.Folder){UseShellExecute=true});}
        catch(Exception e){summary.Text=e.Message;}
    }
    [STAThread] public static void Main(){
        if(Windows)SetProcessDPIAware();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Studio());
    }
}
}
