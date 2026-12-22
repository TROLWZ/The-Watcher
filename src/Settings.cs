using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace Watcher {
using Map = Dictionary<string,object>;
sealed class Parameter {
    public readonly string Id, Caption;
    public readonly int Min, Max, Default;
    public Parameter(string id,string caption,int min,int max,int value) {
        Id=id; Caption=caption; Min=min; Max=max; Default=value;
    }
}
static class Catalog {
    public const string Glyphs="@#%&$MWNX01:;+=-.*";
    public static readonly string[] Modes={"SENTIENT","THE WATCHER","THE VOID","PARANOIA","HOSTILE","CORRUPTED","ABYSS","DORMANT","POSSESSED"};
    public static readonly string[] Keys={"Ctrl+Alt+E","Ctrl+Alt+F","Ctrl+Alt+M","Ctrl+Alt+S","Ctrl+Alt+P","Ctrl+Alt+H","Escape"};
    public static readonly string[] Actions={"Панель|Controls","Во весь экран|Fullscreen","Монитор|Monitor","Режим|Behavior","Пауза|Pause","Скрыть глаз|Hide eye","Выйти из полного экрана|Leave fullscreen"};
    public static readonly string[] Colors={"Eye","Iris","Pupil"};
    public static readonly Parameter[] Look={
        new Parameter("Scale","Размер глаза · %|Eye width · %",20,130,75),
        new Parameter("X","Позиция X · %|Horizontal · %",-50,50,0),
        new Parameter("Y","Позиция Y · %|Vertical · %",-50,50,0),
        new Parameter("Shape","Форма век|Lid shape",45,145,100),
        new Parameter("Radius","Зрачок|Pupil size",10,90,42),
        new Parameter("Detail","Волокна радужки|Iris detail",0,160,110),
        new Parameter("Font","Символы · px при 1080p|Glyphs · px at 1080p",6,32,10),
        new Parameter("Density","Плотность|Density",10,100,98),
        new Parameter("Bright","Яркость|Brightness",10,175,100),
        new Parameter("Contrast","Контраст|Contrast",40,190,103),
        new Parameter("Glow","Свечение|Glow",0,100,4),
        new Parameter("Shadow","Тени|Shadow depth",0,135,100),
        new Parameter("Opacity","Непрозрачность|Opacity",0,100,100),
        new Parameter("Soft","Размытие краёв|Edge softness",0,100,50)};
    public static readonly Parameter[] Motion={
        new Parameter("Speed","Скорость взгляда|Gaze speed",20,250,80),
        new Parameter("Smooth","Плавность|Smoothing",0,100,58),
        new Parameter("Inertia","Инерция|Inertia",0,100,48),
        new Parameter("Blinks","Частота моргания|Blink rate",0,250,85),
        new Parameter("BlinkSpeed","Скорость моргания|Blink speed",25,220,100),
        new Parameter("Sensitivity","Чувствительность|Cursor sensitivity",0,200,100),
        new Parameter("Delay","Реакция · мс|Response · ms",0,2000,145),
        new Parameter("Curiosity","Любопытство|Curiosity",0,100,56),
        new Parameter("Anxiety","Тревожность|Anxiety",0,100,25),
        new Parameter("Aggression","Агрессия|Aggression",0,100,15),
        new Parameter("Random","Случайные действия|Random actions",0,200,85),
        new Parameter("Micro","Микродвижения|Micro movements",0,200,70),
        new Parameter("Sleep","Сон · с  (0 выкл.)|Sleep · s  (0 off)",0,1800,300)};
    public static readonly Parameter[] Fx={
        new Parameter("Glitch","Сила глитчей|Glitch intensity",0,100,34),
        new Parameter("Rate","Частота глитчей|Glitch rate",0,100,18),
        new Parameter("VHS","Помехи VHS|VHS interference",0,100,30),
        new Parameter("Noise","Цифровой шум|Digital noise",0,100,20),
        new Parameter("Warp","Деформация|Distortion",0,100,42),
        new Parameter("Breath","Дыхание|Breathing",0,100,42),
        new Parameter("Pulse","Пульсация|Iris pulse",0,100,35),
        new Parameter("Break","Распад символов|Disintegration",0,100,45),
        new Parameter("Horror","Атмосфера ужаса|Horror intensity",0,100,49),
        new Parameter("Fade","Плавное затухание|Fade intensity",0,100,75)};
    public static readonly Parameter Volume=new Parameter("Volume","Громкость|Volume",0,100,16);
    public static readonly Parameter Gain=new Parameter("Gain","Чувствительность|Sensitivity",1,100,50);
    public static readonly Parameter Zoom=new Parameter("Zoom","Масштаб панели · %|Panel scale · %",75,145,100);
    public static readonly string[] Appearance=Look.Select(p=>p.Id).Concat(Colors).Concat(new[]{"Chars","Palette"}).ToArray();
    public static readonly Parameter[] Numbers=Look.Concat(Motion).Concat(Fx).Concat(new[]{Volume,Gain,Zoom,
        new Parameter("Resolution","",0,4,0),new Parameter("Window","",0,2,0),new Parameter("FPS","",0,2,1)}).ToArray();
}
sealed class Settings {
    public Map Values=new Map();
    public int N(string id)=>(int)Values[id];
    public float P(string id)=>N(id)*.01f;
    public string S(string id)=>(string)Values[id];
    public bool B(string id)=>(bool)Values[id];
    public string T(string both) { var parts=both.Split('|');return parts[!B("English")||parts.Length<2?0:1]; }
    public Settings() {
        foreach(var k in Catalog.Numbers) Values[k.Id]=k.Default;
        foreach(string key in new[]{"Intro","Cursor","Auto","Effects","VSync","HideCursor","OLED","Second","Tray"}) Values[key]=true;
        foreach(string key in new[]{"Sound","Mic","Always","English","Economy","Stats","Minimized","Software"}) Values[key]=false;
        Values["Eye"]="#C5C5C5"; Values["Iris"]="#BABABB"; Values["Pupil"]="#000000";
        Values["Chars"]=Catalog.Glyphs; Values["Mode"]="SENTIENT"; Values["Monitor"]=""; Values["Device"]="";
        Values["Palette"]="GHOST WHITE";
        for(int i=0;i<Catalog.Keys.Length;i++) Values["Key"+i]=Catalog.Keys[i];
    }
    public static bool ColorOk(string s) {
        uint value;
        return s!=null && s.Length==7 && s[0]=='#' && uint.TryParse(s.Substring(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out value);
    }
    public static bool TextOk(string s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=64&&s.All(c=>c>=33&&c<=126);
    public Map Appearance()=>Catalog.Appearance.ToDictionary(k=>k,k=>Values[k]);
    public void Read(Map data,bool lookOnly=false) {
        if(data==null || !data.ContainsKey("Eye") || (!lookOnly && !data.ContainsKey("Mode"))) throw new InvalidDataException("ENTITY 01");
        Map next=new Map(Values);
        foreach(var pair in data) {
            string key=pair.Key;
            if(!next.ContainsKey(key) || (lookOnly&&!Catalog.Appearance.Contains(key))) continue;
            var val=pair.Value;
            if(val==null || val.GetType()!=next[key].GetType()) throw new InvalidDataException(key);
            if(val is int) {
                var range=Catalog.Numbers.First(p=>p.Id==key);
                if((int)val<range.Min || (int)val>range.Max) throw new InvalidDataException(key);
            }
            if(val is string) {
                string s=(string)val;
                if(s.Length>256 || s.Any(char.IsControl) || (key=="Chars"&&!TextOk(s)) ||
                   (Catalog.Colors.Contains(key)&&!ColorOk(s)) || (key=="Mode"&&!Catalog.Modes.Contains(s)) ||
                   (key.StartsWith("Key")&&!Shortcuts.Valid(s,key=="Key6"))) throw new InvalidDataException(key);
            }
            next[key]=val;
        }
        Values=next;
    }
    public static Map Load(string path) {
        if(new FileInfo(path).Length>65536) throw new InvalidDataException("64 KB");
        // No type resolver. Only primitive members of the schema are accepted.
        return new JavaScriptSerializer {MaxJsonLength=65536,RecursionLimit=6}.Deserialize<Map>(File.ReadAllText(path,Encoding.UTF8));
    }
    public static void Write(string path,Map map) {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(map),new UTF8Encoding(false));
            if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
}
sealed class Presets {
    public static readonly Dictionary<string,string[]> Builtins=new Dictionary<string,string[]> {
        {"GHOST WHITE",new[]{"#C5C5C5","#BABABB"}},{"DRIED BLOOD",new[]{"#8D4446","#700D18"}},
        {"DEAD GREEN",new[]{"#667A5D","#344331"}},{"COLD ASH",new[]{"#777777","#68696C"}},
        {"ABYSS PURPLE",new[]{"#725787","#382449"}},{"PALE AMBER",new[]{"#B39666","#957039"}},
        {"BLACK VOID",new[]{"#1B1B1D","#111114"}},{"MONOCHROME",new[]{"#FFFFFF","#FFFFFF"}}};
    readonly string folder;
    public readonly Dictionary<string,Map> Custom=new Dictionary<string,Map>(StringComparer.OrdinalIgnoreCase);
    public string Warning="";
    public Presets(string dir) {
        folder=Path.Combine(dir,"presets");
        if(!Directory.Exists(folder)) return;
        foreach(string file in Directory.EnumerateFiles(folder,"*.json")) {
            try {
                var s=new Settings(); s.Read(Settings.Load(file),true);
                string name=Path.GetFileNameWithoutExtension(file);
                Validate(name); Custom[name]=s.Appearance();
            } catch {Warning=Path.GetFileName(file);}
        }
    }
    static void Validate(string name) {
        if(string.IsNullOrWhiteSpace(name)||name.Length>40||name.Any(char.IsControl)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
           name.EndsWith(".")||name.Trim()!=name||Builtins.Keys.Contains(name,StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("1–40");
    }
    public void Save(string name,Map data) {
        Validate(name);
        Directory.CreateDirectory(folder);
        var clean=new Settings(); clean.Read(data,true);
        clean.Values["Palette"]=name;
        Settings.Write(Path.Combine(folder,name+".json"),clean.Appearance());
        Custom[name]=clean.Appearance();
    }
    public void Apply(string name,Settings s) {
        if(Custom.ContainsKey(name)) s.Read(Custom[name],true);
        else {
            var c=Builtins[name];
            s.Values["Eye"]=c[0]; s.Values["Iris"]=c[1]; s.Values["Pupil"]="#000000";
        }
        s.Values["Palette"]=name;
    }
    public void Delete(string name) {
        if(Custom.ContainsKey(name)) { File.Delete(Path.Combine(folder,name+".json")); Custom.Remove(name); }
    }
}
}
