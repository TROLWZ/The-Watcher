using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Collections.Generic;

class IconBuilder {
    static byte[] Draw(int n) {
        using(var b=new Bitmap(n,n,PixelFormat.Format32bppArgb))
        using(var g=Graphics.FromImage(b))
        using(var memory=new MemoryStream()) {
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            using(var baseBrush=new SolidBrush(Color.FromArgb(11,10,12)))g.FillEllipse(baseBrush,0,0,n,n);
            using(var brush=new SolidBrush(Color.FromArgb(222,217,212)))
            using(var blood=new SolidBrush(Color.FromArgb(184,40,59))) {
                int width=n>=128?23:n>=48?13:9;
                float step=n/(float)(width+1);
                var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
                using(var font=new Font("Consolas",step*1.6f,FontStyle.Bold,GraphicsUnit.Pixel)) {
                    for(int i=-width/2;i<=width/2;i++)for(int j=-width/3;j<=width/3;j++) {
                        double u=i*2.0/width,v=j*2.0/width;
                        double limit=.51*(1-Math.Pow(Math.Abs(u),1.6));
                        double r=Math.Sqrt(u*u+v*v);
                        if(Math.Abs(v)>limit+.4/width||r<.197)continue;
                        float x=n*.5f+i*step,y=n*.5f+j*step;
                        Brush color=r<.39?blood:brush;
                        if(n<=32)g.FillRectangle(color,x-step*.45f,y-step*.45f,step*.86f,step*.86f);
                        else g.DrawString(r<.39?"@":Math.Abs(v)>limit-.095?"#":((i+j)%2==0?"+":"%"),font,color,x,y,center);
                    }
                }
                g.FillEllipse(brush,n*.414f,n*.392f,n*.078f,n*.078f);
            }
            b.Save(memory,ImageFormat.Png);return memory.ToArray();
        }
    }
    static void Main() {
        int[] sizes={16,24,32,48,64,128,256};
        using(var writer=new BinaryWriter(File.Create("obj/Watcher.ico"))) {
            writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
            int offset=6+sizes.Length*16;
            var chunks=new List<byte[]>();
            foreach(int n in sizes) {
                var png=Draw(n);chunks.Add(png);
                writer.Write((byte)n);writer.Write((byte)n);writer.Write((ushort)0);
                writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(png.Length);writer.Write(offset);
                offset+=png.Length;
            }
            foreach(var bytes in chunks)writer.Write(bytes);
        }
    }
}
