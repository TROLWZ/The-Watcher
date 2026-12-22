using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Media.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

namespace Watcher {
class Integration {
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp);
    static void Check(bool truth,string caption) {
        if(!truth)throw new Exception("FAIL "+caption);Console.WriteLine("OK "+caption);
    }
    static System.Collections.Generic.IEnumerable<System.Windows.DependencyObject> Tree(System.Windows.DependencyObject node) {
        yield return node;
        int n=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
        for(int i=0;i<n;i++) {
            var c=System.Windows.Media.VisualTreeHelper.GetChild(node,i);
            foreach(var d in Tree(c))yield return d;
        }
    }
    static int CheckSliders(Session app) {
        int count=0;
        var rows=Tree(app.Panel).OfType<System.Windows.Controls.Grid>().Where(g=>g.Uid!="").ToArray();
        foreach(var row in rows) {
            var slider=Tree(row).OfType<System.Windows.Controls.Slider>().SingleOrDefault();
            if(slider==null)continue;
            int value=app.S.N(row.Uid);
            int next=value==slider.Maximum?value-1:value+1;
            slider.Value=next;
            if(app.S.N(row.Uid)!=next)throw new Exception("Slider "+row.Uid);
            slider.Value=value;
            count++;
        }
        return count;
    }
    static void Pump(int ms) {
        var t=Stopwatch.StartNew();
        do {Application.DoEvents();Thread.Sleep(2);}while(t.ElapsedMilliseconds<ms);
    }
    static void Snapshot(Panel p,string name) {
        p.UpdateLayout();
        var img=new RenderTargetBitmap((int)p.ActualWidth,(int)p.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
        img.Render(p);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));
        using(var file=File.Create("obj/"+name+".png"))encoder.Save(file);
    }
    static void CheckZoom(Session app) {
        app.OpenPanel();
        app.Panel.SelectTab(4);Pump(350);
        var row=Tree(app.Panel).OfType<System.Windows.Controls.Grid>().Single(g=>g.Uid=="Zoom");
        var zoom=Tree(row).OfType<System.Windows.Controls.Slider>().Single();
        var before=app.S.Values.Where(p=>p.Key!="Zoom").ToArray();
        foreach(int n in new[]{100,75,93,107,125,145,100}) {
            zoom.Value=n;Pump(110);
            Snapshot(app.Panel,"zoom"+n);
            Check(app.S.N("Zoom")==n && before.All(p=>Equals(app.S.Values[p.Key],p.Value)),"zoom "+n+" only");
            using(var b=new Bitmap("obj/zoom"+n+".png")) {
                var colors=new System.Collections.Generic.Dictionary<int,int>();
                for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++) {
                    int c=b.GetPixel(x,y).ToArgb()&0xffffff;
                    int count;colors.TryGetValue(c,out count);colors[c]=count+1;
                }
                Console.WriteLine(string.Join(" ",colors.OrderByDescending(p=>p.Value).Take(8).Select(p=>p.Key.ToString("X6")+"="+p.Value)));
                foreach(int rgb in new[]{0x0C0C0E,0x111113,0x141416,0x291419,0x2E2C2F,0xD2CFCE,0x700D18})
                    if(!colors.ContainsKey(rgb)||colors[rgb]<50)throw new Exception("Missing panel color "+rgb.ToString("X6"));
            }
        }
    }
    [STAThread] static int Main(string[] args) {
        try {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string dir=Path.GetFullPath("obj/session-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            var s=new Settings();
            Check(!s.B("Mic")&&!s.B("Sound")&&s.S("Mode")=="SENTIENT"&&s.N("Scale")==75,"defaults");
            foreach(var p in Catalog.Numbers) {
                s.Values[p.Id]=p.Min;new Settings().Read(s.Values);s.Values[p.Id]=p.Max;new Settings().Read(s.Values);
            }
            Check(true,Catalog.Numbers.Length+" ranges");
            bool rejected=false;s.Values["Font"]=-3;
            try {new Settings().Read(s.Values);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"range rejection");
            s=new Settings();s.Values["Eye"]="#123456";
            string json=Path.Combine(dir,"export.json");
            Settings.Write(json,s.Appearance());
            var bank=new Presets(dir);bank.Save("Тест",Settings.Load(json));bank=new Presets(dir);
            var look=new Settings();bank.Apply("Тест",look);Check(look.S("Eye")=="#123456","preset round trip");
            bank.Delete("Тест");Check(new Presets(dir).Custom.Count==0,"preset removal");
            foreach(var n in Presets.Builtins.Keys)bank.Apply(n,look);
            Check(Input.Axis(-1280,960,-1280,1920)==-1&&Input.Axis(1920,-640,-1280,1920)==1,"signed desktop");
            s=new Settings();s.Values["Random"]=0;s.Values["Micro"]=0;s.Values["Sleep"]=5;
            var mind=new Mind(false,4);
            for(int j=0;j<600;j++)mind.Step(s,new Stimulus{X=.85f},1f/60);
            Check(mind.X>.8,"gaze response");
            for(int j=0;j<900;j++)mind.Step(s,new Stimulus{Idle=15},1f/60);
            Check(mind.Asleep,"sleep");
            for(int j=0;j<240;j++)mind.Step(s,new Stimulus{Keys=1},1f/60);
            Check(!mind.Asleep&&mind.Mood.Excitement>.55,"wake");
            int peak=Enumerable.Range(0,220500).Max(n=>Math.Abs((int)Audio.Tone(n/22050.0,1)));
            Check(peak>0&&peak<4000,"tone amplitude");
            var run=new Settings();run.Values["Intro"]=false;
            Settings.Write(Path.Combine(dir,"settings.json"),run.Values);
            using(var app=new Session(dir)) {
                if(args.Contains("zoom")) {CheckZoom(app);return 0;}
                app.Start(false);app.Eye.Show();Pump(300);
                var display=Monitors.Pick(app.S,true);
                Console.WriteLine("Bounds "+app.Eye.Bounds+" expected "+display.Bounds+"  "+app.Metrics());
                Check(app.Eye.Bounds==display.Bounds,"fullscreen placement");
                Check(app.Tray.Visible,"tray");
                Console.WriteLine("Hotkey conflicts: "+app.ConflictText);
                if(!app.Keys.Conflicts.Contains("Ctrl+Alt+E")){
                    using(var other=new EyeWindow())using(var conflicts=new Shortcuts(other.Handle)) {
                        conflicts.Bind(app.S);Check(conflicts.Conflicts.Contains("Ctrl+Alt+E"),"conflict detection");
                    }
                }
                SendMessage(app.Eye.Handle,0x0312,(IntPtr)382,IntPtr.Zero);Pump(180);
                Check(app.Eye.Bounds==Monitors.Pick(app.S).Bounds,"monitor switch");
                app.Command(2);
                SendMessage(app.Eye.Handle,0x100,(IntPtr)27,IntPtr.Zero);Pump(130);
                Check(app.S.N("Window")==1&&app.Eye.FormBorderStyle==FormBorderStyle.Sizable,"escape");
                app.Change("Window",2);Pump(140);Check(app.Eye.Borderless,"borderless");
                app.Command(1);Pump(140);Check(app.S.N("Window")==0,"return fullscreen");
                app.Command(3);app.Command(4);float t=app.Mind.Time;Pump(160);
                Check(app.Mind.Time==t&&app.S.S("Mode")=="THE WATCHER","pause + mode change");app.Command(4);
                app.Command(5);Pump(850);Check(!app.Eye.Visible,"hide");app.Command(5);Pump(950);
                Console.WriteLine(app.Metrics());
                app.OpenPanel();Pump(530);
                Check(app.Panel.IsVisible,"open panel");Snapshot(app.Panel,"panel");int tested=CheckSliders(app);
                for(int j=1;j<=5;j++){app.Panel.SelectTab(j);Pump(245);Snapshot(app.Panel,"tab"+j);tested+=CheckSliders(app);}
                Check(tested==40,"40 slider bindings");
                app.Change("English",true);app.Panel.Build();Pump(300);Snapshot(app.Panel,"english");
                app.Change("Stats",true);app.Change("Software",true);Pump(450);
                Check(app.Renderer=="WARP","renderer switch");
                app.Change("Software",false);
                var imported=new Settings();imported.Values["Mic"]=true;imported.Values["Sound"]=true;imported.Values["Mode"]="PARANOIA";
                Settings.Write(json,imported.Values);app.Import(json);Pump(300);
                Check(!app.S.B("Mic")&&!app.S.B("Sound")&&app.S.S("Mode")=="PARANOIA","safe config import");
                app.Command(0);app.Change("Intro",false);app.Persist();app.Change("VSync",false);
                app.Change("FPS",0);Pump(2720);Console.WriteLine("30 cap "+app.Metrics());
                app.Change("FPS",2);Pump(2700);Console.WriteLine("120 cap "+app.Metrics());
                app.Change("FPS",1);
                Pump(2700);Console.WriteLine("no sync "+app.Metrics());
                app.Change("VSync",true);Pump(2800);Console.WriteLine("sync "+app.Metrics());
                Check(app.Stats.Fps>10,"render loop");
                app.Command(7);Pump(1000);Check(app.Eye.IsDisposed,"closed");
            }
            var restored=new Settings();restored.Read(Settings.Load(Path.Combine(dir,"settings.json")));
            Check(restored.S("Mode")=="PARANOIA"&&!restored.B("Intro"),"save and reload");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
}

