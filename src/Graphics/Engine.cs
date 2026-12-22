using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Diagnostics;

namespace Watcher {
sealed class Engine : IDisposable {
    const string Lib="Watcher.Graphics.dll";
    [DllImport(Lib)] static extern IntPtr CreateEye(IntPtr hwnd,int software);
    [DllImport(Lib)] static extern void DestroyEye(IntPtr engine);
    [DllImport(Lib)] static extern int SetAtlas(IntPtr engine,byte[] pixels,int w,int h);
    [DllImport(Lib)] static extern int DrawEye(IntPtr engine,float[] scene,int sync,IntPtr output);
    IntPtr handle;
    string glyphs;
    readonly float[] a=new float[48];
    public readonly bool Software;
    public Engine(IntPtr hwnd,bool force) {
        if(!force) handle=CreateEye(hwnd,0);
        if(handle==IntPtr.Zero) {handle=CreateEye(hwnd,1);Software=true;}
        if(handle==IntPtr.Zero) throw new InvalidOperationException("Direct3D 11 / WARP");
    }
    void Atlas(string chars) {
        // Put sparse punctuation first in the stock ramp. Preserve custom order.
        string ramp=chars==Catalog.Glyphs?".-:;=+*1X0NMW$&%#@":chars;
        const int w=28,h=40;
        using(var b=new Bitmap(ramp.Length*w,h,PixelFormat.Format32bppArgb))
        using(var g=Graphics.FromImage(b))
        using(var font=new Font("Consolas",35,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var format=new StringFormat(StringFormat.GenericTypographic)) {
            g.Clear(Color.Black); g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            format.Alignment=format.LineAlignment=StringAlignment.Center;
            for(int j=0;j<ramp.Length;j++)
                g.DrawString(ramp[j].ToString(),font,Brushes.White,new PointF(w*j+w*.5f,h*.48f),format);
            byte[] alpha=new byte[b.Width*h];
            for(int y=0;y<h;y++) for(int x=0;x<b.Width;x++) alpha[y*b.Width+x]=b.GetPixel(x,y).R;
            Marshal.ThrowExceptionForHR(SetAtlas(handle,alpha,b.Width,h));
        }
        glyphs=chars;
    }
    void ColorAt(int slot,string color) {
        int n=int.Parse(color.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        for(int i=0;i<3;i++) a[slot+i]=((n>>(16-i*8))&255)/255f;
    }
    public void Render(Settings s,Mind m,int w,int h,float quality=1,IntPtr pixels=default(IntPtr),float fade=1,bool preview=false) {
        if(glyphs!=s.S("Chars")) Atlas(s.S("Chars"));
        float unit=Math.Min(h/1080f,w/1920f);
        float cell=Math.Max(preview?3.5f:4.5f,s.N("Font")*unit/quality);
        a[0]=w; a[1]=h; a[2]=Math.Max(1,(int)Math.Round(w/(cell*.68f))); a[3]=Math.Max(1,(int)Math.Round(h/cell));
        float shift=s.B("OLED")?Math.Max(.5f,unit)*4.7f:0;
        a[4]=w*(.5f+s.P("X"))+shift*Ease.Sin(m.Time*.021);
        a[5]=h*(.5f+s.P("Y"))+shift*Ease.Sin(m.Time*.032);
        a[6]=Math.Min(w, h*2.39f)*s.P("Scale")*.5f;
        a[7]=m.Time; a[8]=m.X; a[9]=m.Y; a[10]=m.Open; a[11]=m.Radius;
        ColorAt(12,s.S("Eye")); ColorAt(16,s.S("Iris")); ColorAt(20,s.S("Pupil"));
        ColorAt(24,s.S("Palette")=="MONOCHROME"?"#646464":"#700D18");
        for(int i=0;i<3;i++) {
            a[12+i]+=(a[24+i]-a[12+i])*m.Fx.Change;
            float hostile=Ease.S((m.Anger-.18f)*1.24f);
            float target=i==0?112/255f:i==1?13/255f:24/255f;
            a[16+i]+=(target-a[16+i])*hostile;
        }
        a[15]=s.P("Bright"); a[19]=s.P("Detail"); a[23]=s.P("Density"); a[27]=s.P("Contrast");
        a[28]=s.P("Shape"); a[29]=s.P("Shadow"); a[30]=s.P("Soft"); a[31]=s.P("Glow");
        a[32]=m.Fx.Drift; a[33]=m.Pulse; a[34]=m.Anger; a[35]=m.Breath;
        a[36]=m.Fx.Tear; a[37]=m.Fx.Vhs; a[38]=m.Fx.Scatter; a[39]=m.Fx.Noise;
        a[40]=m.Intro; a[41]=s.P("Opacity")*m.Light*fade*Ease.S(m.Intro*5); a[42]=m.Fx.Scan; a[43]=m.Void;
        a[44]=glyphs.Length; a[45]=m.Fx.Seed; a[46]=s.B("OLED")?1:0; a[47]=m.Fx.Specks;
        Marshal.ThrowExceptionForHR(DrawEye(handle,a,s.B("VSync")?1:0,pixels));
    }
    public void Dispose() {if(handle!=IntPtr.Zero) DestroyEye(handle);handle=IntPtr.Zero;}
}
sealed class Performance {
    public float Quality=1,Fps,Cpu;
    int frames,late,good;
    double start,busy;
    readonly Process process=Process.GetCurrentProcess();
    TimeSpan previous;
    public Performance() {previous=process.TotalProcessorTime;}
    public int Target(Settings s,bool software,bool quiet) {
        int cap=30<<s.N("FPS");
        if(s.B("Economy")||software) cap=Math.Min(cap,30);
        return quiet?Math.Min(cap,15):cap;
    }
    public void Sample(double now,double render,int target,bool sync) {
        frames++; busy+=render;
        if(now-start<1.25) return;
        var cpu=process.TotalProcessorTime;
        Cpu=(float)((cpu-previous).TotalSeconds*100/(now-start)/Environment.ProcessorCount);
        previous=cpu; Fps=(float)(frames/(now-start));
        bool slow=Fps<target*.81 && busy/frames>(sync?.8:.52)/target;
        late=slow?late+1:0; good=!slow&&Fps>=target*.91?good+1:0;
        if(late>=2){ Quality=Math.Max(.58f,Quality-.105f);late=0; }
        if(good>=7){ Quality=Math.Min(1,Quality+.05f);good=0; }
        frames=0;busy=0;start=now;
    }
}
}

