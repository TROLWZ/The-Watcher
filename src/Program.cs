using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
using System.Drawing;
using System.Runtime.InteropServices;
using Timer=System.Windows.Forms.Timer;

[assembly:System.Reflection.AssemblyTitle("THE WATCHER — ENTITY 01")]
[assembly:System.Reflection.AssemblyProduct("THE WATCHER")]
[assembly:System.Reflection.AssemblyVersion("1.0.0.0")]
namespace Watcher {
static class Program {
    [STAThread] static void Main(string[] args) {
        bool owner;
        using(var mutex=new Mutex(true,@"Local\Watcher.Entity01.v1",out owner)) {
            if(!owner) {MessageBox.Show("THE WATCHER уже запущен / Already running","THE WATCHER");return;}
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TheWatcher");
            if(args.Contains("--portable")||File.Exists(Path.Combine(Application.StartupPath,"portable.flag")))dir=Path.Combine(Application.StartupPath,"data");
            try {
                using(var app=new Session(dir)) {app.Start(args.Contains("--settings"));Application.Run(app.Eye);}
            } catch(Exception e){MessageBox.Show(e.Message,"THE WATCHER",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
    }
}
sealed class Session : IDisposable {
    public readonly Settings S=new Settings();
    public readonly Presets Presets;
    public readonly EyeWindow Eye=new EyeWindow();
    public readonly Shortcuts Keys;
    public readonly Performance Stats=new Performance();
    public readonly Mind Mind;
    public readonly Tray Tray;
    public Panel Panel;
    public bool Paused,Hidden;
    public string Warning="";
    public string ConflictText=>Keys.Conflicts==""?"":S.T("Занято · |In use · ")+Keys.Conflicts+
        (Keys.Fallback==""?"":S.T("  Монитор · |  Monitor · ")+Keys.Fallback);
    public float SoundLevel;
    public string Renderer=>engine==null?"—":engine.Software?"WARP":"D3D11";
    public Size Resolution;
    public int Target;
    public bool Ending{get;private set;}
    readonly string file;
    readonly Input input=new Input();
    readonly Timer save=new Timer{Interval=420},topology=new Timer{Interval=490};
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly Label overlay=new Label{AutoSize=true,ForeColor=Color.Silver,BackColor=Color.Black,Font=new Font("Consolas",10)};
    FrameClock clock;
    Engine engine;
    Audio mic,sound;
    Rectangle desktop;
    double last,preview,readings,failedAt=-100;
    float fade;
    int previousMode=1;
    bool started,dirty,inFrame,exiting;
    public Session(string dir) {
        Directory.CreateDirectory(dir);
        file=Path.Combine(dir,"settings.json");
        if(File.Exists(file)) try{S.Read(Settings.Load(file));}catch(Exception e){
            Warning="settings.json · "+e.Message;
            File.Copy(file,file+"."+DateTime.Now.Ticks+".bak");
        }
        Presets=new Presets(dir);
        if(Presets.Warning!="")Warning=Presets.Warning;
        Mind=new Mind(S.B("Intro"));
        Keys=new Shortcuts(Eye.Handle);
        Tray=new Tray(Eye.Icon,Command,S.T,()=>Paused,()=>Hidden);
        Eye.Frame=Tick; Eye.Command=Command;
        Eye.IsEscape=k=>Keys.MatchesLocal(S.S("Key6"),k);
        Eye.HandleCreated+=(o,e)=>{if(started){clock.Target=Eye.Handle;clock.Taken();Keys.Bind(S);Recreate();}};
        Eye.Controls.Add(overlay);
        Eye.FormClosing+=(o,e)=>{
            if(e.CloseReason==CloseReason.UserClosing&&!Ending&&Eye.Visible&&!Hidden&&S.B("Effects")&&S.N("Fade")>0) {
                e.Cancel=true;exiting=true;
            }
        };
        Eye.DisplayChanged=()=>{topology.Stop();topology.Start();};
        Eye.Resume=()=>{Eye.DisplayChanged();AudioSync(true);};
        topology.Tick+=(o,e)=>{topology.Stop();Place(false);Recreate();Panel?.Build();};
        save.Tick+=(o,e)=>Persist();
    }
    public void Start(bool controls) {
        Place(true);
        Eye.HidePointer=S.B("HideCursor");Tray.Visible=S.B("Tray");
        Keys.Bind(S);AudioSync();Recreate();
        if(S.B("Minimized"))Eye.WindowState=FormWindowState.Minimized;
        if(!S.B("Intro")||!S.B("Effects"))fade=1;
        Eye.Shown+=(o,e)=>{
            if(controls||(!Tray.Visible&&Keys.Conflicts.Contains(S.S("Key0"))))OpenPanel();
            if(Keys.Conflicts!="")Tray.Alert(ConflictText);
            else if(Warning!="")Tray.Alert(Warning);
        };
        clock=new FrameClock(Eye.Handle);started=true;
    }
    public void Alert(string msg){Warning=msg;Tray.Alert(msg);Panel?.Status();}
    public void Place(bool launch=false) {
        Screen screen=Monitors.Pick(S,launch);
        if(launch||S.S("Monitor")=="")S.Values["Monitor"]=screen.DeviceName;
        desktop=Monitors.Desktop;
        bool minimized=Eye.WindowState==FormWindowState.Minimized;
        if(!minimized)Eye.WindowState=FormWindowState.Normal;
        int mode=S.N("Window");
        Eye.FormBorderStyle=mode==1?FormBorderStyle.Sizable:FormBorderStyle.None;
        Eye.Borderless=mode==2; Eye.TopMost=S.B("Always");
        Eye.Bounds=Monitors.WindowArea(screen,mode);
        if(Eye.Bounds!=Monitors.WindowArea(screen,mode)&&!minimized)Eye.Bounds=Monitors.WindowArea(screen,mode);
        if(mode!=0) previousMode=mode;
        if(Panel!=null&&Panel.IsVisible)Panel.Activate();
    }
    public void AudioSync(bool reset=false) {
        if(reset||!S.B("Mic")){mic?.Dispose();mic=null;}
        if(reset||!S.B("Sound")){sound?.Dispose();sound=null;}
        if(S.B("Mic")&&mic==null)try{mic=new Audio(true,S.S("Device"));}catch(Exception e){S.Values["Mic"]=false;Alert(e.Message);}
        if(S.B("Sound")&&sound==null)try{sound=new Audio(false,"");}catch(Exception e){S.Values["Sound"]=false;Alert(e.Message);}
        if(sound!=null)sound.Volume=S.P("Volume");
    }
    public void Change(string key,object value) {
        S.Values[key]=value;
        if(key=="Window"||key=="Monitor") Place();
        if(key=="Always"){Eye.TopMost=S.B("Always");if(Panel!=null)Panel.Topmost=Eye.TopMost;}
        if(key=="HideCursor")Eye.HidePointer=S.B("HideCursor");
        if(key=="Tray"){Tray.Visible=S.B("Tray");if(!Tray.Visible&&Hidden)Command(5);}
        if(key=="Software")Recreate();
        if(key=="Mic"||key=="Sound"||key=="Volume"||key=="Device")AudioSync(key=="Device");
        if(key.StartsWith("Key")) Keys.Bind(S);
        if(Catalog.Colors.Contains(key))S.Values["Palette"]="";
        SaveLater();
    }
    public void Import(string path) {
        var next=new Settings();
        if(path!=null) {
            next.Read(Settings.Load(path));
            // An untrusted document cannot grant access to the microphone.
            next.Values["Mic"]=false;
            next.Values["Sound"]=false;
        }
        S.Values=next.Values;
        if(path==null&&S.B("Second"))S.Values["Monitor"]=Monitors.Pick(S,true).DeviceName;
        Place();AudioSync(true);Recreate();Keys.Bind(S);Tray.Visible=S.B("Tray");Eye.HidePointer=S.B("HideCursor");
        SaveLater();Panel?.Build();
    }
    public void SaveLater() {dirty=true;save.Stop();save.Start();}
    public void Persist() {
        save.Stop();
        if(!dirty)return;
        try { Settings.Write(file,S.Values);dirty=false; }catch(Exception e){Alert(e.Message);}
    }
    void Recreate(bool warp=false) {
        engine?.Dispose();engine=null;
        engine=new Engine(Eye.Handle,warp||S.B("Software"));
    }
    public void OpenPanel() {
        if(Panel==null) Panel=new Panel(this);
        if(!Panel.IsVisible)Panel.Show();
        Panel.WindowState=System.Windows.WindowState.Normal;
        Panel.Topmost=Eye.TopMost;Panel.Activate();
    }
    public void Command(int id) {
        if(exiting||Ending)return;
        switch(id) {
            case 0:if(Panel!=null&&Panel.IsVisible&&Panel.WindowState!=System.Windows.WindowState.Minimized)Panel.Hide();else OpenPanel();return;
            case 1:Change("Window",S.N("Window")==0?previousMode:0);break;
            case 2:
                var all=Monitors.All;
                int next=(Array.FindIndex(all,d=>d.DeviceName==S.S("Monitor"))+1)%all.Length;
                Change("Monitor",all[next].DeviceName);break;
            case 3: Change("Mode",Catalog.Modes[(Array.IndexOf(Catalog.Modes,S.S("Mode"))+1)%Catalog.Modes.Length]);break;
            case 4:Paused=!Paused;break;
            case 5:
                Hidden=!Hidden&&Eye.WindowState!=FormWindowState.Minimized;
                if(!Hidden){Eye.Show();Eye.WindowState=FormWindowState.Normal;}
                if(Hidden&&!Tray.Visible&&Keys.Conflicts.Contains(S.S("Key5")))OpenPanel();
                break;
            case 6:if(S.N("Window")==0)Change("Window",previousMode);break;
            case 7:Eye.Close();return;
        }
        if(id<=3||id==6)Panel?.Build();else Panel?.Status();
    }
    void Tick() {
        if(clock==null||Ending)return;
        clock.Taken();
        if(inFrame)return;
        inFrame=true;
        try{Frame();}finally{inFrame=false;}
    }
    void Frame() {
        double now=time.Elapsed.TotalSeconds;
        float dt=(float)Math.Min(.1,now-last);last=now;
        if(mic?.Fault==true||sound?.Fault==true) {
            if(mic?.Fault==true)S.Values["Mic"]=false;
            if(sound?.Fault==true)S.Values["Sound"]=false;
            AudioSync();Alert(S.T("Аудиоустройство недоступно|Audio device unavailable"));Panel?.Build();
        }
        SoundLevel=Ease.Clamp((mic?.Level??0)*S.P("Gain")*19);
        var rect=Eye.RectangleToScreen(Eye.ClientRectangle);
        Stimulus i=input.Read(S,rect,desktop,now,dt,SoundLevel);
        if(!Paused) Mind.Step(S,i,dt);
        bool vanish=exiting||Hidden;
        if(vanish&&!Hidden&&Eye.WindowState==FormWindowState.Minimized)fade=0;
        float delta=S.B("Effects")&&S.N("Fade")>0?dt/(S.P("Fade")*.8f):1;
        fade=Ease.Clamp(fade+(vanish?-delta:delta));
        if(vanish&&fade==0) {
            if(exiting){Ending=true;Eye.Close();return;}
            if(Eye.Visible)Eye.Hide();
        }
        bool minimized=Eye.WindowState==FormWindowState.Minimized||!Eye.Visible;
        bool panel=Panel!=null&&Panel.IsVisible&&Panel.WindowState!=System.Windows.WindowState.Minimized;
        Target=Stats.Target(S,engine.Software,Paused||minimized||Mind.Asleep);
        clock.Limit=minimized&&!panel?6:Target;
        try {
            if(!minimized&&rect.Width>0&&rect.Height>0) {
                Resolution=Monitors.Resolution(rect.Size,S.N("Resolution"),Stats.Quality,engine.Software,S.B("Economy"));
                engine.Render(S,Mind,Resolution.Width,Resolution.Height,Stats.Quality,IntPtr.Zero,Ease.S(fade));
            }
            if(panel&&now>=preview) {Panel.Preview(engine,Mind);preview=now+(engine.Software?.16:.067);}
        }catch(COMException e) {
            bool repeat=now-failedAt<4;failedAt=now;
            if(engine.Software&&repeat)throw;
            Alert(e.Message);Recreate(repeat);
        }
        if(now>=readings) {
            readings=now+.25;
            overlay.Visible=S.B("Stats")&&!minimized;
            if(overlay.Visible){overlay.Location=new Point(16,16);overlay.Text=Metrics();}
            if(panel)Panel.Status();
        }
        Stats.Sample(now,time.Elapsed.TotalSeconds-now,Target,S.B("VSync"));
    }
    public string Metrics()=>string.Format("{0:F0} FPS   CPU {1:F1}%   {2}   {3}×{4}",Stats.Fps,Stats.Cpu,Renderer,Resolution.Width,Resolution.Height);
    public void Dispose() {
        Ending=true;started=false;
        clock?.Dispose();Persist();save.Dispose();topology.Dispose();
        Panel?.Close();Tray.Dispose();Keys.Dispose();mic?.Dispose();sound?.Dispose();
        engine?.Dispose();Eye.Dispose();
    }
}
}

