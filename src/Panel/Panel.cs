using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Forms.Integration;

namespace Watcher {
sealed partial class Panel : Window {
    readonly Session app;
    Settings S=>app.S;
    string T(string both)=>S.T(both);
    static SolidColorBrush Brush(string hex) {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
    }
    static readonly SolidColorBrush ink=Brush("#D2CFCE"),muted=Brush("#969398"),red=Brush("#D47379"),
        rule=Brush("#2E2C2F"),black=Brush("#000000"),bg=Brush("#0C0C0E"),wine=Brush("#48151C");
    readonly Image feed=new Image{Stretch=Stretch.Uniform};
    WriteableBitmap preview;
    readonly TextBlock[] head=new TextBlock[5];
    readonly Border[] bars=new Border[8];
    readonly TextBlock[] values=new TextBlock[8];
    readonly TextBlock notice=Text("",12,red),metrics=Text("",12,muted),signal=Text("",12,red);
    readonly StackPanel body=new StackPanel{Margin=new Thickness(0,0,18,14)};
    readonly ScrollViewer scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    Button pause,hide;
    Grid root;
    int tab,capture=-1;
    readonly string[] tabs={"ВНЕШНИЙ ВИД|APPEARANCE","ПОВЕДЕНИЕ|BEHAVIOR","ЭФФЕКТЫ|EFFECTS","ЗВУК|AUDIO","ЭКРАН|DISPLAY","СИСТЕМА|SYSTEM"};
    public Panel(Session session) {
        app=session;
        Title="THE WATCHER  /  ENTITY CONTROL SYSTEM";
        Background=bg;Foreground=ink;FontFamily=new FontFamily("Consolas"); FontSize=14;
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0)});
        WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
        SnapsToDevicePixels=true;
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        // Keep the control surface independent of GPU compositing during a resize.
        // The eye and its preview still use the selected Direct3D renderer.
        SourceInitialized+=(o,e)=>{
            var source=PresentationSource.FromVisual(this) as HwndSource;
            if(source?.CompositionTarget!=null)
                source.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
        };
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Style.xaml"))
            Resources=(ResourceDictionary)XamlReader.Load(stream);
        Deactivated+=(o,e)=>{if(capture>=0)Rebuild();};
        Closing+=(o,e)=>{if(!app.Ending){e.Cancel=true;Hide();}};
        IsVisibleChanged+=(o,e)=>{if(!IsVisible&&capture>=0)Rebuild();};
        PreviewKeyDown+=KeyDownCapture;
        Loaded+=(o,e)=>{Fit();};
        SizeChanged+=(o,e)=>Scale();
        scroll.Content=body;
        Icon=Imaging.CreateBitmapSourceFromHIcon(app.Eye.Icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        var work=SystemParameters.WorkArea;
        Width=Math.Min(1100,work.Width*.94);Height=Math.Min(824,work.Height*.93);
        MinWidth=Math.Min(790,work.Width*.84);MinHeight=Math.Min(550,work.Height*.84);
        ElementHost.EnableModelessKeyboardInterop(this);
        Build();
    }
    void Fit() {
        var area=SystemParameters.WorkArea;
        if(Left+Width>area.Right||Left<area.Left)Left=area.Left+Math.Max(0,(area.Width-Width)*.5);
        if(Top+Height>area.Bottom||Top<area.Top)Top=area.Top+Math.Max(0,(area.Height-Height)*.5);
    }
    void Scale(){
        if(root==null)return;
        double scale=Math.Min(S.N("Zoom")/100.0,Math.Min((ActualWidth>0?ActualWidth:Width)/840,(ActualHeight>0?ActualHeight:Height)/603));
        if(root.LayoutTransform is ScaleTransform previous && previous.ScaleX==scale)return;
        root.LayoutTransform=new ScaleTransform(scale,scale);
    }
    static TextBlock Text(string text,double size=14,Brush color=null)=>new TextBlock{
        Text=text,FontSize=size,Foreground=color??ink,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    static Grid Columns(params double[] sizes) {
        Grid grid=new Grid();
        foreach(double w in sizes)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=w==0?GridLength.Auto:w>0?new GridLength(w):new GridLength(-w,GridUnitType.Star)});
        return grid;
    }
    static void Add(Grid g,UIElement child,int col=0,int row=0) {
        Grid.SetColumn(child,col);Grid.SetRow(child,row);g.Children.Add(child);
    }
    static Border Box(UIElement child,Thickness edges,Brush background=null) =>
        new Border{Child=child,BorderBrush=rule,BorderThickness=edges,Background=background??bg,SnapsToDevicePixels=true};
    static Button Btn(string label,Action click,bool primary=false) {
        var b=new Button{Content=label,MinHeight=30};
        if(primary){b.Background=wine;b.BorderBrush=Brush("#733039");}
        b.Click+=(o,e)=>click();return b;
    }
    static void Detach(UIElement item) {
        var p=VisualTreeHelper.GetParent(item);
        if(p is System.Windows.Controls.Panel) ((System.Windows.Controls.Panel)p).Children.Remove(item);
        if(p is Border)((Border)p).Child=null;
    }
    public void Build() {
        capture=-1;
        foreach(var x in new UIElement[]{feed,notice,metrics,signal,scroll})Detach(x);
        root=Columns(-1);
        foreach(int h in new[]{74,64,48,-1,37})root.RowDefinitions.Add(new RowDefinition{Height=h<0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
        var top=Columns(60,-1,0,0,0);top.Margin=new Thickness(19,0,20,0);
        top.Background=Brush("#0C0C0E");
        top.MouseLeftButtonDown+=(o,e)=>{if(e.ClickCount==2)Maximize();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();};
        Add(top,new Image{Source=Icon,Width=48,HorizontalAlignment=HorizontalAlignment.Left});
        var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=Text("THE WATCHER",24);name.FontWeight=FontWeights.Bold;
        title.Children.Add(name);title.Children.Add(Text("ENTITY CONTROL SYSTEM",12,muted));Add(top,title,1);
        string[] labels={"—","□","×"};
        Action[] actions={()=>WindowState=WindowState.Minimized,Maximize,Hide};
        for(int i=0;i<3;i++) {
            var b=Btn(labels[i],actions[i]);b.FontSize=17;b.Width=39;b.Height=31;b.Margin=new Thickness(3,0,0,0);
            b.ToolTip=T(new[]{"Свернуть|Minimize","Развернуть|Maximize","Скрыть панель|Hide controls"}[i]);Add(top,b,2+i);
        }
        Add(root,top);
        var status=Columns(-.72,-1,-1.2,-1.1,-1.2);
        var codes=new[]{"ENTITY","STATUS","CONTAINMENT","OBSERVATION","BEHAVIOR"};
        for(int i=0;i<5;i++){
            var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24,0,0,0)};
            stack.Children.Add(Text(codes[i],12,muted));head[i]=Text("",15,i==0?red:ink);
            head[i].Margin=new Thickness(0,4,0,0);stack.Children.Add(head[i]);Add(status,stack,i);
        }
        Add(root,Box(status,new Thickness(0,1,0,1),Brush("#111113")),0,1);
        var nav=Columns(-1.16,-1.08,-1,-1,-1,-1);
        for(int j=0;j<tabs.Length;j++) {
            int idx=j;
            var b=Btn(T(tabs[j]),()=>SelectTab(idx));
            b.BorderBrush=Brush("#171719");b.Background=tab==j?Brush("#291419"):bg;
            b.Foreground=tab==j?Brush("#E6C7C9"):muted;
            var outline=Box(b,new Thickness(0,0,0,tab==j?2:1));
            if(tab==j)outline.BorderBrush=Brush("#A93944");
            Add(nav,outline,j);
        }
        Add(root,nav,0,2);
        var lower=Columns(-.43,-.57);
        var side=Columns(-1);
        side.Margin=new Thickness(22,16,22,12);
        foreach(int h in new[]{30,-1,49,32,31,31,31,31,30})side.RowDefinitions.Add(new RowDefinition{Height=h<0?new GridLength(1,GridUnitType.Star):new GridLength(h)});
        var live=Columns(-1,0); Add(live,Text(T("ПРЯМОЙ ЭФИР  /  01|LIVE FEED  /  01"),12,muted));Add(live,signal,1);
        Add(side,live);
        var scope=Columns(-1);Add(scope,feed);
        for(int i=0;i<4;i++) {
            var marker=Box(null,new Thickness(i%2==0?1:0,i<2?1:0,i%2==1?1:0,i>=2?1:0),Brush("#00000000"));
            marker.Width=13;marker.Height=13;marker.BorderBrush=Brush("#734248");marker.Margin=new Thickness(8);
            marker.HorizontalAlignment=i%2==0?HorizontalAlignment.Left:HorizontalAlignment.Right;
            marker.VerticalAlignment=i<2?VerticalAlignment.Top:VerticalAlignment.Bottom;Add(scope,marker);
        }
        Add(side,Box(scope,new Thickness(1),black),0,1);
        var transport=Columns(-1,7,-1,7,-1);
        transport.Margin=new Thickness(0,9,0,8);
        Add(transport,pause=Btn("",()=>app.Command(4)));Add(transport,hide=Btn("",()=>app.Command(5)),2);
        Add(transport,Btn(T("Во весь экран|Fullscreen"),()=>app.Command(1)),4);
        Add(side,transport,0,2);
        Add(side,Text(T("СОСТОЯНИЕ СУЩНОСТИ|INTERNAL STATE"),12,muted),0,3);
        string[] senses={"Любопытство|Curiosity","Бдительность|Vigilance","Раздражение|Irritation","Тревожность|Anxiety","Усталость|Fatigue","Возбуждение|Excitement","Спокойствие|Calm","Внимание|Attention"};
        for(int i=0;i<8;i++) {
            var field=Columns(-1,0);
            field.Margin=new Thickness(i%2==0?0:10,0,i%2==0?10:0,0);
            Add(field,Text(T(senses[i]),12));values[i]=Text("",12,muted);Add(field,values[i],1);
            var baseline=Box(null,new Thickness(0),rule);baseline.Height=2;baseline.VerticalAlignment=VerticalAlignment.Bottom;
            var meter=new Border{Background=Brush("#9D3844"),RenderTransform=new ScaleTransform(.5,1)};
            baseline.Child=meter;bars[i]=meter;Grid.SetColumnSpan(baseline,2);Add(field,baseline);
            var pair=i%2==0?Columns(-1,-1):(Grid)side.Children[side.Children.Count-1];
            if(i%2==0)Add(side,pair,0,4+i/2);Add(pair,field,i%2);
        }
        Add(side,metrics,0,8);
        Add(lower,Box(side,new Thickness(0,0,1,0)));
        scroll.Margin=new Thickness(24,12,8,7);Add(lower,scroll,1);Add(root,lower,0,3);
        var bottom=Columns(-1,0);bottom.Margin=new Thickness(22,0,14,0);
        Add(bottom,notice);
        var quit=Btn(T("Завершить работу|Quit application"),()=>app.Command(7));
        quit.MinHeight=25;quit.Padding=new Thickness(9,2,9,2);quit.Height=26;Add(bottom,quit,1);
        Add(root,Box(bottom,new Thickness(0,1,0,0)),0,4);
        Content=Box(root,new Thickness(1));Scale();Rebuild();Status();
    }
    public void SelectTab(int idx){tab=idx;Build();scroll.ScrollToTop();}
    void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    public void Preview(Engine engine,Mind m) {
        int w=760,h=(int)Math.Max(240,Math.Min(760,Math.Round(w*(double)Math.Max(app.Resolution.Height,1)/Math.Max(app.Resolution.Width,1))));
        if(preview==null||preview.PixelHeight!=h) {
            preview=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);feed.Source=preview;
        }
        preview.Lock();
        try {engine.Render(S,m,w,h,1,preview.BackBuffer,1,true);preview.AddDirtyRect(new Int32Rect(0,0,w,h));}
        finally{preview.Unlock();}
    }
    public void Status() {
        var m=app.Mind;
        head[0].Text="01";
        head[1].Text=app.Hidden?"HIDDEN":app.Paused?"PAUSED":m.Asleep?"DORMANT":m.Intro<1?"WAKING":"ACTIVE";
        head[2].Text=m.Corruption>.51?"UNSTABLE":m.Anger>.55?"STRAINED":"STABLE";
        head[3].Text=!S.B("Cursor")?"DISABLED":m.Ignoring||app.Paused||m.Asleep?"IDLE":"ENABLED";
        head[4].Text=S.S("Mode");
        signal.Text=app.Paused?"Ⅱ  PAUSED":"●  "+m.State;
        pause.Content=T(app.Paused?"Продолжить|Resume":"Пауза|Pause");
        hide.Content=T(app.Hidden?"Показать|Show":"Скрыть|Hide");
        var e=m.Mood;
        float[] data={e.Curiosity,e.Vigilance,e.Irritation,e.Anxiety,e.Fatigue,e.Excitement,e.Calm,e.Attention};
        for(int i=0;i<8;i++){((ScaleTransform)bars[i].RenderTransform).ScaleX=data[i];values[i].Text=Math.Round(100*data[i]).ToString();}
        metrics.Text=app.Metrics();
        notice.Text=app.Warning!=""?app.Warning:app.Keys.Conflicts!=""?app.ConflictText:
            S.S("Key0")+"   /   "+T("Показать или скрыть панель|Toggle control panel");
        notice.ToolTip=notice.Text;notice.Foreground=app.Warning==""&&app.Keys.Conflicts==""?muted:red;
        if(micLevel!=null)micLevel.Text=T("Вход · |Input · ")+Math.Round(app.SoundLevel*100)+"%";
    }
}
}
