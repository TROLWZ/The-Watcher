using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Watcher {
sealed class Input {
    [StructLayout(LayoutKind.Sequential)] struct Last {public uint cbSize, tick;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Last last);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point pt);
    struct Sample {public double When;public float X,Y;}
    readonly Queue<Sample> history=new Queue<Sample>();
    Sample delayed;
    Point prev;
    uint tick;
    float keys,speed;
    bool first=true;
    public Stimulus Read(Settings s,Rectangle surface,Rectangle desktop,double now,float dt,float sound) {
        var last=new Last{cbSize=8}; Point pt;
        if(!GetCursorPos(out pt)) pt=prev;
        if(!GetLastInputInfo(ref last)) last.tick=(uint)Environment.TickCount;
        int rx=pt.X-prev.X,ry=pt.Y-prev.Y;
        float velocity=first?0:Ease.Clamp((float)Math.Sqrt((double)rx*rx+(double)ry*ry)/Math.Max(1,dt*2450));
        speed=Ease.Follow(speed,velocity,dt,.119f);
        // The last-input clock also includes clicks. No keyboard hook or key data.
        keys=Ease.Follow(keys,!first&&tick!=last.tick&&rx==0&&ry==0?1:0,dt,.135f);
        prev=pt;tick=last.tick;first=false;
        Sample sample=new Sample{When=now,
            X=Axis(pt.X,surface.Left+surface.Width*(.5f+s.P("X")),desktop.Left,desktop.Right),
            Y=Axis(pt.Y,surface.Top+surface.Height*(.5f+s.P("Y")),desktop.Top,desktop.Bottom)};
        history.Enqueue(sample);
        while(history.Count>0 && history.Peek().When<=now-s.N("Delay")*.001) delayed=history.Dequeue();
        return new Stimulus{X=delayed.X,Y=delayed.Y,Keys=keys,Speed=speed,Sound=sound,
            Idle=unchecked((uint)Environment.TickCount-tick)/1000f};
    }
    public static float Axis(float p,float center,float min,float max) {
        float d=p-center;
        return Ease.Clamp(d/Math.Max(1,d<0?center-min:max-center),-1,1);
    }
}
sealed class Shortcuts : IDisposable {
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    readonly IntPtr window;
    public string Conflicts="",Fallback="";
    public string Effective(Settings settings,int id)=>id==2&&Fallback!=""?Fallback:settings.S("Key"+id);
    readonly List<int> registered=new List<int>();
    public Shortcuts(IntPtr handle){window=handle;}
    static bool Parse(string s,out uint mods,out uint vk) {
        mods=vk=0;
        var pieces=s.Split('+');
        for(int i=0;i<pieces.Length-1;i++) {
            switch(pieces[i]) {
                case "Ctrl":mods|=2;break;case "Alt":mods|=1;break;
                case "Shift":mods|=4;break;case "Win":mods|=8;break;default:return false;
            }
        }
        Keys k;
        if(!Enum.TryParse(pieces[pieces.Length-1],true,out k)||!Enum.IsDefined(typeof(Keys),k)) return false;
        vk=(uint)k;
        return (vk>=0x30&&vk<=0x39)||(vk>=65&&vk<=90)||(vk>=112&&vk<=135)||k==Keys.Escape||k==Keys.Space||k==Keys.Pause;
    }
    public static bool Valid(string s,bool local) {
        uint m,k;return Parse(s,out m,out k)&&(local||m!=0);
    }
    public bool MatchesLocal(string shortcut,Keys input) {
        uint m,k;
        return Parse(shortcut,out m,out k)&&k==(uint)(input&Keys.KeyCode)&&
           m==(((input&Keys.Control)!=0?2u:0)|((input&Keys.Alt)!=0?1u:0)|((input&Keys.Shift)!=0?4u:0));
    }
    public void Bind(Settings s) {
        Dispose(); Conflicts=Fallback="";
        for(int i=0;i<6;i++) {
            string key=s.S("Key"+i);uint mod,vk;
            if(Parse(key,out mod,out vk)&&mod!=0&&RegisterHotKey(window,380+i,mod|0x4000,vk)) registered.Add(i);
            else {
                Conflicts+=key+"  ";
                if(i==2 && key==Catalog.Keys[2] && !s.Values.ContainsValue("Ctrl+Alt+Shift+M") &&
                   RegisterHotKey(window,380+i,7|0x4000,vk)) {
                    Fallback="Ctrl+Alt+Shift+M";
                    registered.Add(i);
                }
            }
        }
    }
    public void Dispose(){foreach(int i in registered) UnregisterHotKey(window,380+i);registered.Clear();}
}
}
