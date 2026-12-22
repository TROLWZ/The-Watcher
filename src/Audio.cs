using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Watcher {
// Two separate opt-in streams. No files, callbacks or audio history.
sealed class Audio : IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format {public ushort tag,channels; public int rate,bytes; public ushort align,bits,extra;}
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public IntPtr data;public int size,recorded;public IntPtr user;public int flags,loops;public IntPtr next,reserved;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Caps {public ushort mid,pid;public uint version;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;public uint formats;public ushort channels,reserved;}
    const string Lib="winmm.dll";
    [DllImport(Lib)] static extern uint waveInGetNumDevs();
    [DllImport(Lib)] static extern int waveInGetDevCapsW(UIntPtr id,out Caps caps,int size);
    [DllImport(Lib)] static extern int waveInOpen(out IntPtr h,int id,ref Format f,IntPtr cb,IntPtr user,int flags);
    [DllImport(Lib)] static extern int waveOutOpen(out IntPtr h,int id,ref Format f,IntPtr cb,IntPtr user,int flags);
    [DllImport(Lib)] static extern int waveInPrepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport(Lib)] static extern int waveOutPrepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport(Lib)] static extern int waveInUnprepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport(Lib)] static extern int waveOutUnprepareHeader(IntPtr h,IntPtr p,int size);
    [DllImport(Lib)] static extern int waveInAddBuffer(IntPtr h,IntPtr p,int size);
    [DllImport(Lib)] static extern int waveOutWrite(IntPtr h,IntPtr p,int size);
    [DllImport(Lib)] static extern int waveInStart(IntPtr h);
    [DllImport(Lib)] static extern int waveInReset(IntPtr h);
    [DllImport(Lib)] static extern int waveOutReset(IntPtr h);
    [DllImport(Lib)] static extern int waveInClose(IntPtr h);
    [DllImport(Lib)] static extern int waveOutClose(IntPtr h);
    public static List<string> Devices() {
        var devices=new List<string>();
        for(uint i=0;i<waveInGetNumDevs();i++) {
            Caps c;
            devices.Add(waveInGetDevCapsW((UIntPtr)i,out c,Marshal.SizeOf(typeof(Caps)))==0?c.name:"["+i+"]");
        }
        return devices;
    }
    const int Samples=1102,Hz=22050;
    readonly bool input;
    readonly IntPtr handle;
    readonly List<IntPtr> buffers=new List<IntPtr>();
    readonly int size=Marshal.SizeOf(typeof(Header));
    readonly short[] data=new short[Samples];
    readonly Thread worker;
    volatile bool stop;
    public volatile float Level,Volume;
    public volatile bool Fault;
    double t,volume;
    static void Check(int n){if(n!=0) throw new InvalidOperationException("Windows Audio · "+n);}
    public Audio(bool mic,string device) {
        input=mic;
        var fmt=new Format{tag=1,channels=1,rate=Hz,bytes=Hz*2,align=2,bits=16};
        int id=-1;
        if(input&&device!="") {id=Devices().IndexOf(device);if(id<0)throw new InvalidOperationException(device);}
        Check(input?waveInOpen(out handle,id,ref fmt,IntPtr.Zero,IntPtr.Zero,0):waveOutOpen(out handle,-1,ref fmt,IntPtr.Zero,IntPtr.Zero,0));
        try {
            for(int i=0;i<4;i++) {
                var p=Marshal.AllocHGlobal(size+Samples*2);
                buffers.Add(p);
                Marshal.StructureToPtr(new Header{data=p+size,size=Samples*2},p,false);
                Check(input?waveInPrepareHeader(handle,p,size):waveOutPrepareHeader(handle,p,size));
                Queue(p,0);
            }
            if(input) Check(waveInStart(handle));
            worker=new Thread(Run){IsBackground=true,Name=input?"Level":"Atmosphere"};worker.Start();
        } catch {Dispose();throw;}
    }
    public static short Tone(double time,double gain) {
        double slow=Math.Sin(time*.193);
        double wave=Math.Sin(2*Math.PI*47.2*time+.42*slow)+.52*Math.Sin(2*Math.PI*47.38*time)
            +.25*Math.Sin(2*Math.PI*70.8*time+.6*Math.Sin(time*.33));
        return (short)(wave*(.76+.18*slow)*gain*2210);
    }
    void Queue(IntPtr p,int recorded) {
        if(input) {
            if(recorded>0) {
                int n=Math.Min(Samples,recorded/2);double sum=0;
                Marshal.Copy(p+size,data,0,n);
                for(int j=0;j<n;j++) sum+=data[j]*(double)data[j];
                Level=(float)Math.Sqrt(sum/Math.Max(n,1))/32768f;
                Array.Clear(data,0,n);Marshal.Copy(data,0,p+size,n);
            }
            Check(waveInAddBuffer(handle,p,size));
        } else {
            for(int j=0;j<Samples;j++,t+=1.0/Hz) {
                volume+=(Volume-volume)*.00016;
                data[j]=Tone(t,volume);
            }
            Marshal.Copy(data,0,p+size,Samples);Check(waveOutWrite(handle,p,size));
        }
    }
    void Run() {
        try {
            while(!stop) {
                foreach(var p in buffers) {
                    var h=(Header)Marshal.PtrToStructure(p,typeof(Header));
                    if((h.flags&1)!=0) Queue(p,h.recorded);
                }
                Thread.Sleep(12);
            }
        } catch {Fault=true;Level=0;}
    }
    public void Dispose() {
        stop=true;worker?.Join();
        if(input) waveInReset(handle);else waveOutReset(handle);
        foreach(var p in buffers) {
            if(input) waveInUnprepareHeader(handle,p,size);else waveOutUnprepareHeader(handle,p,size);
            Marshal.FreeHGlobal(p);
        }
        buffers.Clear();
        if(input) waveInClose(handle);else waveOutClose(handle);
    }
}
}
