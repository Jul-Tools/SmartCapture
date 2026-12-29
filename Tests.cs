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
                    Call(f,"Begin");Check(!f.Visible&&Get<bool>(f,"active"),"Start hides window");
                    Call(f,"Toggle");Call(f,"Frame");Call(f,"Tick");
                    Check(Get<bool>(f,"paused")&&Get<Session>(f,"session").Saved==0,"Pause blocks manual and timed frames");
                    Call(f,"Toggle");Check(!Get<bool>(f,"paused")&&!f.Visible,"Resume stays hidden");
                    Call(f,"Reveal");Check(f.Visible&&Get<bool>(f,"paused"),"Showing controls pauses");
                    Call(f,"End");Check(f.Visible&&!Get<bool>(f,"active"),"Stop restores window");
                    f.Close();
                }
            }
            Console.WriteLine(total+" checks passed");
        }finally{Directory.Delete(root,true);}
    }
}
