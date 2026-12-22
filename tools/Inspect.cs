using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
namespace Watcher {
static class Inspect {
    static void Check(bool ok,string condition) {
        if(!ok) throw new Exception(condition);
        Console.WriteLine("OK  "+condition);
    }
    static void Frame(Engine engine,Mind m,Settings s,string file,int w,int h,int reps=1) {
        using(var b=new Bitmap(w,h,PixelFormat.Format32bppArgb)) {
            var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,b.PixelFormat);
            var sw=Stopwatch.StartNew();
            for(int i=0;i<reps;i++) {
                engine.Render(s,m,w,h,1,bits.Scan0);m.Step(s,new Stimulus(),1f/60);
            }
            sw.Stop();b.UnlockBits(bits);
            int lit=0;
            for(int y=0;y<h;y+=3) for(int x=0;x<w;x+=3) if((b.GetPixel(x,y).ToArgb()&0xffffff)>0x080808) lit++;
            Console.WriteLine("{0}  {1}x{2}   {3:0.00} ms/frame, lit {4}",file,w,h,sw.Elapsed.TotalMilliseconds/reps,lit);
            if(file=="black"?lit!=0:lit==0) throw new Exception(file);
            b.Save("obj/"+file+".png",ImageFormat.Png);
        }
    }
    static void Stress(Engine engine) {
        var settings=new Settings();
        var mind=new Mind(false,739);
        using(var proc=Process.GetCurrentProcess()) {
            IntPtr mem=Marshal.AllocHGlobal(1920*1080*4);
            try {
                for(int batch=0;batch<6;batch++) {
                    var clock=Stopwatch.StartNew();
                    for(int i=0;i<1000;i++) {
                        if(i%100==0)settings.Values["Mode"]=Catalog.Modes[(i/100+batch)%Catalog.Modes.Length];
                        mind.Step(settings,new Stimulus{X=Ease.Sin(i*.01),Y=Ease.Sin(i*.02),Idle=i%50},1f/60);
                        engine.Render(settings,mind,1920,1080,1,mem);
                        if(i%4==0)engine.Render(settings,mind,760,426,1,mem,1,true);
                    }
                    GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();proc.Refresh();
                    Console.WriteLine("Batch {0}: {1} ms private={2:F2} MiB managed={3:F2} MiB handles={4}",
                        batch+1,clock.ElapsedMilliseconds,proc.PrivateMemorySize64/1048576d,GC.GetTotalMemory(false)/1048576d,proc.HandleCount);
                }
            } finally {Marshal.FreeHGlobal(mem);}
        }
    }
    static void Main(string[] args) {
        var s=new Settings();
        var m=new Mind(true,85);
        using(var engine=new Engine(IntPtr.Zero,args.Contains("warp"))) {
            Console.WriteLine(engine.Software?"WARP":"GPU");
            Frame(engine,m,s,"black",800,600);
            for(int i=0;i<155;i++)m.Step(s,new Stimulus(),1f/60);
            Frame(engine,m,s,"opening",1280,1024);
            for(int i=0;i<202;i++)m.Step(s,new Stimulus(),1f/60);
            Frame(engine,m,s,"eye",1920,1080);
            Frame(engine,m,s,"left",1280,1024);
            if(args.Contains("quick"))return;
            foreach(string mode in Catalog.Modes) {
                s.Values["Mode"]=mode; s.Values["Blinks"]=0;
                for(int i=0;i<480;i++)m.Step(s,new Stimulus{Idle=12},1f/60);
                Check(mode=="SENTIENT"||m.State==mode,mode);
                Frame(engine,m,s,mode,1280,720);
            }
            s=new Settings();m=new Mind(false,221);
            Frame(engine,m,s,"bench",1920,1080,120);
            Frame(engine,m,s,"uhd",3840,2160,24);
            Frame(engine,m,s,"wide",3440,1440,24);
            Frame(engine,m,s,"qhd",2560,1440,30);
            if(args.Contains("stress"))Stress(engine);
        }
    }
}
}
