using System;
using System.Collections.Generic;

namespace Watcher {
static class Ease {
    public static float Clamp(float x,float min=0,float max=1)=>Math.Min(max,Math.Max(min,x));
    public static float S(float x) { x=Clamp(x);return x*x*(3-2*x); }
    public static float Follow(float from,float to,float dt,float seconds)=>from+(to-from)*(1-(float)Math.Exp(-dt/seconds));
    public static float Sin(double x)=>(float)Math.Sin(x);
}
struct Stimulus {
    public float X,Y,Speed,Keys,Sound,Idle;
}
sealed class Emotion {
    public float Curiosity=.52f,Vigilance=.48f,Irritation=.11f,Anxiety=.2f,Fatigue,Excitement,Calm=.65f,Attention=.62f;
    public void Step(Settings s,Stimulus i,float t,float dt) {
        float alert=Ease.Clamp(i.Speed+.6f*i.Keys+i.Sound);
        float idle=Ease.S(i.Idle/18);
        float stress=Ease.Clamp(alert*.65f+i.Sound*.32f+.12f*Ease.Sin(t*.11));
        Excitement=Ease.Follow(Excitement,alert,dt,alert>Excitement?.21f:3.4f);
        Fatigue=Ease.Follow(Fatigue,s.N("Sleep")==0?.23f*idle:Ease.Clamp(i.Idle/s.N("Sleep")),dt,1.7f);
        Curiosity=Ease.Follow(Curiosity,Ease.Clamp(s.P("Curiosity")+.2f*idle+.24f*alert+.12f*Ease.Sin(t*.19)),dt,2);
        Irritation=Ease.Follow(Irritation,Ease.Clamp(.7f*s.P("Aggression")+.53f*stress),dt,5.6f);
        Anxiety=Ease.Follow(Anxiety,Ease.Clamp(s.P("Anxiety")+.37f*stress+.12f*Irritation),dt,2.1f);
        Calm=Ease.Follow(Calm,Ease.Clamp(1-.54f*Anxiety-.26f*Excitement-.33f*Irritation),dt,3);
        Vigilance=Ease.Follow(Vigilance,Ease.Clamp(.17f+Anxiety*.5f+.41f*alert+.24f*(1-idle)),dt,.61f);
        Attention=Ease.Follow(Attention,Ease.Clamp(.42f*Curiosity+.51f*Vigilance+.27f*(1-idle)-.4f*Fatigue),dt,.57f);
    }
}
sealed class Effects {
    readonly Random rng;
    float next,duration,began=-100,kind;
    public float Tear,Vhs,Noise,Scatter,Scan,Dim=1,Change,Drift,Seed,Specks;
    public Effects(Random dice){rng=dice;next=13+Rand()*27;}
    float Rand()=>(float)rng.NextDouble();
    public void Step(float t,Settings s,Emotion e,float corrupt,float possessed) {
        float rate=s.P("Rate"),horror=s.P("Horror");
        if(t>=next && rate>0 && s.B("Effects")) {
            began=t; duration=.8f+Rand()*2.2f; kind=Rand(); Seed=Rand()*23;
            next=t+duration+(3.8f+Rand()*14)/(rate*(.68f+e.Anxiety+2*corrupt));
        }
        float x=(t-began)/Math.Max(.01f,duration);
        float env=s.B("Effects") && rate>0 ? Ease.S(x*5)*Ease.S((1-x)*1.46f) : 0;
        float burst=env*(.39f+.61f*horror);
        float c=s.B("Effects")?corrupt:0;
        float signal=Ease.Clamp(burst+c*(.42f+.24f*Ease.Sin(t*3.1)+.14f*Ease.Sin(t*8)));
        Tear=s.P("Glitch")*signal*(.75f+.25f*Ease.Sin(t*33));
        Noise=signal*s.P("Noise"); Vhs=signal*s.P("VHS");
        Scatter=s.P("Break")*Ease.Clamp(signal*1.14f+.53f*c);
        Scan=(kind<.46f?burst:0)*s.P("VHS");
        Dim=1-(kind>.73f?burst*.72f*s.P("Fade"):0);
        Change=kind>.51f&&kind<.81f?burst*.51f:0;
        Specks=s.B("Effects")?horror*(.08f+.92f*signal):0;
        Drift=s.B("Effects")?s.P("Warp")*(1.71f*possessed+.71f*signal):0;
    }
}
sealed class Mind {
    readonly Random rng;
    public readonly Emotion Mood=new Emotion();
    public readonly Effects Fx;
    public string State="THE WATCHER";
    double elapsed;
    public float Time,X,Y,Open,Radius=.42f,Intro,Light=1,Anger,Void,Possession,Corruption,Breath,Pulse=1,Sleep;
    public bool Ignoring {get;private set;}
    public bool Asleep=>Sleep>.8f;
    public float IgnoreUntil=0;
    float until=42,nextChoice=3.1f,freeUntil,sx,sy,tx,ty,dx,dy,microX,microY,nextMicro;
    float nextBlink=6.7f,blink=-10,blinkSpan=.29f,lid=1,focus=.42f,focusTime,phase,panic;
    bool second,blinkTwice,wasIdle;
    string lastMode="";
    float Rand()=>(float)rng.NextDouble();
    float Signed()=>2*Rand()-1;
    public Mind(bool intro,int? seed=null) {
        rng=seed.HasValue?new Random(seed.Value):new Random(); Fx=new Effects(rng); Intro=intro?0:1;
    }
    void Decide(Settings s,Stimulus i,float dt) {
        string mode=s.S("Mode");
        if(lastMode!=mode) {until=Time+30+40*Rand();State=mode=="SENTIENT"?"THE WATCHER":mode;lastMode=mode;freeUntil=0;}
        if(mode=="SENTIENT") {
            if(!s.B("Auto")) State="THE WATCHER";
            else if(Time>=until) {
                if(State!="THE WATCHER") State="THE WATCHER";
                else if(Mood.Irritation>.42f&&Rand()<.65f) State="HOSTILE";
                else if(Mood.Vigilance>.62f&&Rand()<.58f) State="PARANOIA";
                else if(i.Idle>30&&Rand()<.48f) State="THE VOID";
                else State=new[]{"ABYSS","PARANOIA","THE VOID","POSSESSED","CORRUPTED","HOSTILE","ABYSS"}[rng.Next(7)];
                until=Time+(State=="THE WATCHER"?34+Rand()*90:5+Rand()*16);
            }
        }
        bool idle=s.N("Sleep")>0&&i.Idle>s.N("Sleep");
        if(idle!=wasIdle){freeUntil=0; wasIdle=idle;}
        float sleep=idle?1:State=="DORMANT"?.38f+.62f*Ease.S(i.Idle/9):0;
        Sleep=Ease.Follow(Sleep,sleep,dt,sleep>Sleep?2.16f:.72f);
        Anger=Ease.Follow(Anger,State=="HOSTILE"?1:Mood.Irritation*.39f,dt,.68f);
        Void=Ease.Follow(Void,State=="THE VOID"?1:0,dt,1.05f);
        Possession=Ease.Follow(Possession,State=="POSSESSED"?1:0,dt,.84f);
        Corruption=Ease.Follow(Corruption,State=="CORRUPTED"?1:0,dt,.77f);
        panic=Ease.Follow(panic,State=="PARANOIA"?1:0,dt,.49f);
    }
    void Gaze(Settings s,Stimulus i,float dt) {
        bool free=!s.B("Cursor") || i.Idle>5.5f || Time<IgnoreUntil;
        if(!free && i.Speed>.37f)freeUntil=0;
        float random=s.P("Random");
        if(Time>=nextChoice) {
            float chance=.24f+.20f*Mood.Curiosity+.51f*panic+.39f*Possession;
            if(free || (random>0&&Rand()<chance)) {
                bool contact=Rand()<.32f;
                sx=contact?0:Signed()*.78f; sy=contact?0:Signed()*.65f;
                freeUntil=Time+(contact?1.7f+Rand()*4:.42f+Rand()*1.41f)/(1+panic*2);
            }
            nextChoice=Time+(1.35f+Rand()*4.6f)/(Math.Max(.15f,random)*(.68f+Mood.Curiosity+3.8f*panic+Possession));
        }
        Ignoring=free || Time<freeUntil;
        float gx=Ignoring?(random>0?sx:0):i.X*s.P("Sensitivity");
        float gy=Ignoring?(random>0?sy:0):i.Y*s.P("Sensitivity");
        if(Intro<1) { gx=.49f*Ease.Sin(Intro*17)*Ease.S((Intro-.46f)*4); gy=.14f*Ease.Sin(Intro*13); }
        if(Time>nextMicro) {
            microX=Signed(); microY=Signed();
            nextMicro=Time+(.12f+Rand()*.85f)/(1+2*panic+Mood.Excitement);
        }
        float jitter=s.P("Micro")*(.019f+.075f*panic+.024f*Mood.Anxiety+.03f*Mood.Excitement);
        gx+=microX*jitter+.43f*Possession*Ease.Sin(Time*2.7+3*Ease.Sin(Time*1.17));
        gy+=microY*jitter+.37f*Possession*Ease.Sin(Time*4.4);
        float speed=s.P("Speed")*(.81f+.38f*Mood.Attention+1.68f*panic+Possession);
        float filter=(.019f+.215f*s.P("Smooth"))/speed;
        tx=Ease.Follow(tx,Ease.Clamp(gx,-.94f,.94f)*(1-Sleep),dt,filter);
        ty=Ease.Follow(ty,Ease.Clamp(gy,-.92f,.92f)*(1-Sleep),dt,filter);
        float omega=Math.Min(68,speed*24/(.48f+s.P("Inertia")*2.4f));
        float damping=1.04f-.48f*s.P("Inertia");
        // Stable spring integration, including low frame rates and resumed sessions.
        for(float left=dt;left>0;left-=.005f) {
            float h=Math.Min(.005f,left);
            dx+=h*omega*((tx-X)*omega-2*damping*dx); dy+=h*omega*((ty-Y)*omega-2*damping*dy);
            X=Ease.Clamp(X+h*dx,-1,1); Y=Ease.Clamp(Y+h*dy,-1,1);
        }
    }
    void Blink(Settings s,float dt) {
        float rate=s.P("Blinks")*(.67f+.48f*Mood.Anxiety+.48f*Mood.Fatigue+1.7f*panic+.28f*Mood.Excitement);
        if(Time>=nextBlink && rate>0 && Intro>=1 && Sleep<.9f) {
            blink=Time;
            bool slow=!second && Rand()<.086f+Mood.Fatigue*.18f;
            blinkSpan=(slow?1.1f+Rand()*1.34f:.225f+Rand()*.14f)/s.P("BlinkSpeed");
            blinkTwice=!second && !slow && Rand()<.125f+panic*.29f;
            nextBlink=Time+blinkSpan+(blinkTwice?.074f:(1.75f+Rand()*6.68f)/rate);
            second=blinkTwice;
        }
        float z=(Time-blink)/blinkSpan;
        float closed=Ease.S(z/.35f)*(1-Ease.S((z-.41f)/.59f));
        float tension=Ease.Sin(Time*.47+Ease.Sin(Time*.147));
        float target=.99f+.062f*tension+.12f*Mood.Excitement+.09f*panic-.44f*Anger-.19f*Mood.Fatigue;
        target+=Possession*.16f*Ease.Sin(Time*3);
        lid=Ease.Follow(lid,target,dt,.26f);
        float sleepOpening=(1-Ease.S(Sleep))+.047f*Sleep*(1+Ease.Sin(phase*.6));
        Open=lid*(1-closed)*sleepOpening*(.13f+.87f*Ease.S((Intro-.265f)/.59f));
    }
    public void Step(Settings s,Stimulus i,float dt) {
        dt=Ease.Clamp(dt,0,.1f); elapsed+=dt;Time=(float)elapsed;
        Intro=s.B("Intro")&&s.B("Effects")?Ease.Clamp(Intro+dt/5.6f):1;
        Mood.Step(s,i,Time,dt); Decide(s,i,dt);
        phase+=dt*(1.035f+.31f*Mood.Excitement+.107f*Ease.Sin(Time*.237));
        Gaze(s,i,dt); Blink(s,dt);
        if(Time>=focusTime){focus=Signed()*.052f;focusTime=Time+1.24f+Rand()*3.88f;}
        float wanted=s.P("Radius")+focus+.18f*Mood.Excitement+.06f*Mood.Anxiety-.063f*Anger+.15f*i.Sound;
        if(State=="ABYSS") wanted=.925f+.017f*Ease.Sin(phase);
        wanted+=Possession*.224f*Ease.Sin(Time*3.5+Ease.Sin(Time));
        Radius=Ease.Follow(Radius,Ease.Clamp(wanted,.065f,.957f),dt,.64f);
        Fx.Step(Time,s,Mood,Corruption,Possession);
        Breath=s.B("Effects")?s.P("Breath")*.146f*Ease.Sin(phase):0;
        Pulse=1+(s.B("Effects")?s.P("Pulse")*.031f*Ease.Sin(phase*1.86+.44f):0);
        Light=Fx.Dim*(1-.45f*Sleep)*(.96f+.115f*Mood.Vigilance+.09f*i.Sound-.049f*Mood.Calm);
        if(s.B("OLED")) Light*=1-.49f*Ease.S((i.Idle-35)/124);
    }
}
}
