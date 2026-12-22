using System;
using System.Windows.Forms;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using Microsoft.Win32;

namespace Watcher {
static class Monitors {
    public static Screen[] All=>Screen.AllScreens.OrderByDescending(x=>x.Primary).ThenBy(x=>x.DeviceName).ToArray();
    public static Screen Pick(Settings s,bool launch=false) {
        Screen[] screens=All;
        if(launch&&s.B("Second")&&screens.Length>1)return screens[1];
        return screens.FirstOrDefault(x=>x.DeviceName==s.S("Monitor"))??screens[0];
    }
    public static Rectangle Desktop {
        get {return All.Select(x=>x.Bounds).Aggregate(Rectangle.Union);}
    }
    public static Rectangle WindowArea(Screen screen,int mode) {
        var r=screen.WorkingArea;
        if(mode==0)return screen.Bounds;
        int w=(int)(r.Width*.79), h=(int)(r.Height*.77);
        return new Rectangle(r.Left+(r.Width-w)/2,r.Top+(r.Height-h)/2,w,h);
    }
    public static Size Resolution(Size size,int index,float quality,bool software,bool economy) {
        int limit=new[]{8192,720,1080,1440,2160}[index];
        if(software) limit=Math.Min(720,limit);
        if(economy) limit=Math.Min(1080,limit);
        double k=Math.Min(1,Math.Min(limit/(double)Math.Max(1,size.Height),8192.0/Math.Max(1,size.Width)));
        k*=Math.Ceiling(quality*4)/4;
        return new Size(Math.Max(2,(int)(size.Width*k)),Math.Max(2,(int)(size.Height*k)));
    }
}
sealed class EyeWindow : Form {
    public Action<int> Command;
    public Action Frame,DisplayChanged,Resume;
    public Func<Keys,bool> IsEscape;
    public bool HidePointer,Borderless;
    [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr h);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
    public EyeWindow() {
        Text="THE WATCHER — ENTITY 01";BackColor=Color.Black;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        MinimumSize=new Size(220,140);
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        MouseDown+=(o,e)=>{
            if(e.Button==MouseButtons.Right) Command?.Invoke(0);
            if(Borderless&&e.Button==MouseButtons.Left&&e.Clicks==1) {
                ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);
            }
        };
        MouseDoubleClick+=(o,e)=>{if(e.Button==MouseButtons.Left)Command?.Invoke(1);};
    }
    protected override void OnPaint(PaintEventArgs e) {}
    protected override void WndProc(ref Message m) {
        switch(m.Msg) {
            case 0x8001:Frame?.Invoke();return;
            case 0x0312:Command?.Invoke(m.WParam.ToInt32()-380);return;
            case 0x100:case 0x104:
                if(IsEscape?.Invoke((Keys)m.WParam.ToInt32()|ModifierKeys)==true) {Command?.Invoke(6);return;}
                break;
            case 0x20:
                if(HidePointer&&(m.LParam.ToInt64()&0xffff)==1) {SetCursor(IntPtr.Zero);m.Result=(IntPtr)1;return;}
                break;
            case 0x7E: DisplayChanged?.Invoke();break;
            case 0x218: if(m.WParam.ToInt32()==18||m.WParam.ToInt32()==7) Resume?.Invoke();break;
        }
        base.WndProc(ref m);
    }
}
// At most one frame message can be pending during a resize or modal dialog.
sealed class FrameClock : IDisposable {
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
    [DllImport("winmm.dll")]static extern uint timeBeginPeriod(uint value);
    [DllImport("winmm.dll")]static extern uint timeEndPeriod(uint value);
    readonly Thread thread;
    readonly AutoResetEvent changed=new AutoResetEvent(false);
    volatile bool stop;
    public volatile IntPtr Target;
    public volatile int Limit=60;
    int posted;
    public FrameClock(IntPtr h) {
        Target=h;thread=new Thread(Run){Name="Frame limiter",IsBackground=true};thread.Start();
    }
    public void Taken() { Interlocked.Exchange(ref posted,0); }
    void Run() {
        var time=Stopwatch.StartNew(); double due=0;
        timeBeginPeriod(1);
        try {
            while(!stop) {
                double now=time.Elapsed.TotalSeconds;
                if(due-now>.0005){changed.WaitOne((int)Math.Max(1,Math.Round((due-now)*1000)));continue;}
                if(Interlocked.Exchange(ref posted,1)==0&&!PostMessage(Target,0x8001,IntPtr.Zero,IntPtr.Zero)) Taken();
                due=Math.Max(due,now-.004)+1.0/Limit;
            }
        }finally{timeEndPeriod(1);}
    }
    public void Dispose(){stop=true;changed.Set();thread.Join();changed.Dispose();}
}
static class Autorun {
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name="TheWatcherEntity01";
    static string Value=>"\""+Application.ExecutablePath+"\"";
    public static bool Enabled {
        get {try {using(var k=Registry.CurrentUser.OpenSubKey(Key))return k?.GetValue(Name) as string==Value;}catch{return false;}}
        set {using(var k=Registry.CurrentUser.CreateSubKey(Key)) {
            if(value)k.SetValue(Name,Value);else k.DeleteValue(Name,false);
        }}
    }
}
sealed class Tray : IDisposable {
    readonly NotifyIcon icon;
    readonly ContextMenuStrip menu;
    public Tray(Icon image,Action<int> command,Func<string,string> translate,Func<bool> paused,Func<bool> hidden) {
        menu=new ContextMenuStrip{ShowImageMargin=false,Font=new Font("Segoe UI",10)};
        string[] labels={"Панель управления|Control panel","Во весь экран|Fullscreen","Следующий монитор|Next display","Сменить режим|Next behavior","Пауза|Pause","Скрыть|Hide","Выход|Quit"};
        for(int i=0;i<7;i++) {
            int id=i==6?7:i;
            menu.Items.Add(labels[i],null,(o,e)=>command(id));
        }
        menu.Opening+=(o,e)=>{
            for(int i=0;i<7;i++) menu.Items[i].Text=translate(labels[i]);
            if(paused()) menu.Items[4].Text=translate("Продолжить|Resume");
            if(hidden()) menu.Items[5].Text=translate("Показать|Show");
        };
        icon=new NotifyIcon{Icon=image,Text="THE WATCHER — ENTITY 01",ContextMenuStrip=menu};
        icon.MouseClick+=(o,e)=>{if(e.Button==MouseButtons.Left)command(0);};
    }
    public bool Visible {get=>icon.Visible;set=>icon.Visible=value;}
    public void Alert(string msg) { if(Visible)icon.ShowBalloonTip(3800,"THE WATCHER",msg,ToolTipIcon.Warning); }
    public void Dispose(){icon.Visible=false;icon.Dispose();menu.Dispose();}
}
}
