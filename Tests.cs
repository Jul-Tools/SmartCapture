using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Reflection;
using JulTools;
class Tests {
    static int total;
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        Console.WriteLine("OK "+label);total++;
    }
    static void Call(Studio f,string name){
        typeof(Studio).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(f,null);
    }
    static T Get<T>(Studio f,string name){
        return (T)typeof(Studio).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
    }
    [STAThread] static void Main(string[] args){
        string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString())).FullName;
        try{
            Check(String.Join(",",Studio.DisplayTargets(0,2))=="0","Only first monitor");
            Check(String.Join(",",Studio.DisplayTargets(1,2))=="1","Only second monitor");
            Check(String.Join(",",Studio.DisplayTargets(2,2))=="0,1","Both monitors");
            Check(Studio.NoticeBounds(new Rectangle(-1920,-120,1920,1200),new Size(360,144))==new Rectangle(-1140,408,360,144),"Left monitor with negative coordinates");
            Check(Studio.Allowed(Keys.F8)&&Studio.Allowed(Keys.F9)&&Studio.Allowed(Keys.F10),"Function keys");
            Check(!Studio.Allowed(Keys.F12)&&!Studio.Allowed(Keys.A),"Avoid reserved and ordinary typing keys");
            Check(Studio.Allowed(Keys.Control|Keys.Shift|Keys.S),"Modified keys");
            Check(Session.Difference(new byte[]{0,0,0},new byte[]{18,0,0})==0,"Noise threshold");
            Check(Session.Difference(new byte[]{0,0,0,0,0,0},new byte[]{19,0,0,0,0,0})==50,"Percent of changed pixels");
            Session s=new Session(root);
            using(Bitmap im=new Bitmap(640,360))
            using(Graphics g=Graphics.FromImage(im)){
                g.Clear(Color.Black);s.Save(im,"start",.15);Check(s.Black==1&&s.Saved==0,"Black screen");
                g.Clear(Color.White);s.Save(im,"change",.15);s.Save(im,"change",.15);
                Check(s.Saved==1&&s.Similar==1,"Duplicate filtered");
                g.FillRectangle(Brushes.DarkBlue,10,10,1,1);s.Save(im,"change",.15);
                Check(s.Saved==1,"Small change filtered");
                g.FillRectangle(Brushes.DarkBlue,10,10,100,100);s.Save(im,"change",.15);
                Check(s.Saved==2,"New step saved");
                s.Save(im,"manual",.15);s.Save(im,"resume",.15);
                Check(s.Saved==4,"Manual and resume force frames");
            }
            using(var pic=Image.FromFile(Path.Combine(s.Folder,"000004.png")))
                Check(pic.Width==640&&pic.Height==360,"PNG resolution");
            Check(Directory.GetFiles(s.Folder,"*.part").Length==0,"Atomic save");
            Check(File.ReadAllLines(Path.Combine(s.Folder,"capture.csv")).Length==5,"CSV row count");
            if(args.Length>0&&args[0]=="--ui"){
                using(Studio f=new Studio()){
                    f.Show();Application.DoEvents();
                    Get<TextBox>(f,"root").Text=root;
                    var clock=Get<Label>(f,"clock"); var rec=Get<Button>(f,"start");
                    Check(clock.Parent.Right<rec.Left,"Timer contained before REC");
                    Check(Get<NotifyIcon>(f,"tray").Visible,"Tray icon requested");
                    var menu=Get<ContextMenuStrip>(f,"menu");
                    Check(((ToolStripMenuItem)menu.Items[3]).ShortcutKeyDisplayString=="F10","Tray stop shortcut");
                    var help=Get<Button>(f,"help");var next=Get<Button>(f,"next");
                    Check(Get<NumericUpDown>(f,"threshold").Value==.50m,"Default threshold");
                    Get<NumericUpDown>(f,"threshold").Value=.75m;
                    Get<NumericUpDown>(f,"interval").Value=800;
                    help.PerformClick();
                    Check(Get<Panel>(f,"guide").Visible&&Get<Label>(f,"detail").Text.Contains("800 ms"),"Help reads interval");
                    next.PerformClick();Check(Get<Label>(f,"body").Text.Contains("Shift"),"Manual shortcut in Help");
                    next.PerformClick();Check(Get<Label>(f,"body").Text.Contains("800 ms"),"Interval explanation");
                    next.PerformClick();Check(Get<Label>(f,"body").Text.Contains(.75m.ToString("0.00")+"%"),"Threshold explanation");
                    next.PerformClick();Check(Get<TextBox>(f,"location").Text==root&&!Get<Button>(f,"visit").Visible,"Help before first session");
                    next.PerformClick();Check(!Get<Panel>(f,"guide").Visible,"Done closes Help");
                    Get<Button>(f,"settings").PerformClick();help.PerformClick();help.PerformClick();
                    Check(Get<Panel>(f,"options").Visible,"Help restores Settings");
                    var displays=Get<ComboBox>(f,"monitor");
                    var notices=Get<System.Collections.Generic.List<Form>>(f,"notices");
                    var identify=Get<Button>(f,"identify");
                    identify.PerformClick();Application.DoEvents();
                    Check(notices.Count==1&&notices[0].Visible,"Identify selected screen");
                    displays.SelectedIndex=displays.Items.Count-1;
                    Check(notices.Count==Screen.AllScreens.Length,"All displays notice count");
                    var until=DateTime.UtcNow.AddSeconds(3);
                    while(notices.Count>0&&DateTime.UtcNow<until){Application.DoEvents();System.Threading.Thread.Sleep(15);}
                    Check(notices.Count==0,"Auto-dismiss notices");
                    displays.SelectedIndex=0;
                    Check(notices.Count==1,"Changing selection identifies automatically");
                    Call(f,"Begin");Check(!f.Visible&&Get<bool>(f,"active"),"Start hides window");
                    Check(notices.Count==0&&!identify.Enabled,"REC clears indicators and locks Identify");
                    Check(Get<NotifyIcon>(f,"tray").Text.Contains("F9")&&Get<NotifyIcon>(f,"tray").Text.Contains("F10"),"Tray hints");
                    Call(f,"Toggle");Call(f,"Frame");Call(f,"Tick");
                    Check(Get<bool>(f,"paused")&&Get<Session>(f,"session").Saved==0,"Pause blocks manual and timed frames");
                    Call(f,"Toggle");Check(!Get<bool>(f,"paused")&&!f.Visible,"Resume stays hidden");
                    Call(f,"Reveal");Check(f.Visible&&Get<bool>(f,"paused"),"Showing controls pauses");
                    Call(f,"End");Check(f.Visible&&!Get<bool>(f,"active"),"Stop restores window");
                    help.PerformClick();next.PerformClick();next.PerformClick();next.PerformClick();next.PerformClick();
                    Check(Get<TextBox>(f,"location").Text==Get<Session>(f,"session").Folder&&Get<Button>(f,"visit").Visible,"Help opens correct session after stop");
                    var reader=typeof(Studio).GetField("readScreen",BindingFlags.Instance|BindingFlags.NonPublic);
                    Action<Graphics,Rectangle> denied=delegate{throw new System.ComponentModel.Win32Exception(5);};
                    Action<Graphics,Rectangle> allowed=delegate(Graphics g,Rectangle r){g.Clear(Color.White);};
                    Call(f,"Begin");
                    var current=Get<Session>(f,"session");
                    var timer=Get<System.Windows.Forms.Timer>(f,"timer");
                    Action sample=delegate{
                        Call(f,"Tick");
                        var deadline=DateTime.UtcNow.AddSeconds(5);
                        while(Get<bool>(f,"busy")&&DateTime.UtcNow<deadline){Application.DoEvents();System.Threading.Thread.Sleep(5);}
                        Check(!Get<bool>(f,"busy"),"Sampling completes");
                    };
                    reader.SetValue(f,allowed);sample();
                    reader.SetValue(f,denied);sample();sample();
                    Check(timer.Enabled&&Get<bool>(f,"active")&&!f.Visible,"Screen access denied keeps session running");
                    Check(current.Saved==1&&Get<int>(f,"interruptions")==1,"Repeated denials save nothing");
                    Check(Get<NotifyIcon>(f,"tray").Text.Contains("WAITING"),"Tray reports waiting");
                    reader.SetValue(f,allowed);sample();
                    Check(Get<Session>(f,"session")==current&&current.Saved==2,"Same session resumes on unchanged desktop");
                    Check(File.ReadAllLines(Path.Combine(current.Folder,"capture.csv"))[2].Contains(",resume,"),"Recovery marked in timeline");
                    reader.SetValue(f,denied);sample();Call(f,"Toggle");reader.SetValue(f,allowed);Call(f,"Tick");
                    Check(!timer.Enabled&&Get<bool>(f,"paused")&&current.Saved==2,"Manual pause overrides retries");
                    Call(f,"Toggle");reader.SetValue(f,denied);sample();Call(f,"End");
                    Check(!timer.Enabled&&!Get<bool>(f,"active")&&f.Visible,"Stop cancels retries");
                    Call(f,"Begin");reader.SetValue(f,allowed);
                    using(var locked=new FileStream(Path.Combine(Get<Session>(f,"session").Folder,"capture.csv"),FileMode.Open,FileAccess.Read,FileShare.None)){
                        sample();
                        Check(!Get<bool>(f,"active")&&Get<Label>(f,"summary").Text.Contains("Capture stopped"),"Write failures remain visible and fatal");
                    }
                    f.Close();
                }
            }
            Console.WriteLine(total+" checks passed");
        }finally{Directory.Delete(root,true);}
    }
}
