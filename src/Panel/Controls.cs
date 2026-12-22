using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Watcher {
sealed partial class Panel {
    TextBlock micLevel;
    void Rebuild() {
        micLevel=null;capture=-1;
        body.Children.Clear();
        switch(tab) {
            case 0:Appearance();break;
            case 1:Behavior();break;
            case 2:Effects();break;
            case 3:Sound();break;
            case 4:Display();break;
            case 5:SystemPage();break;
        }
        body.BeginAnimation(OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(165)));
    }
    void Group(string text) {
        var label=Text(T(text),13,red);label.FontWeight=FontWeights.Bold;label.Margin=new Thickness(0,12,0,9);
        body.Children.Add(label);
    }
    void Note(string dual) {
        var t=Text(T(dual),13,muted);t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,7,0,9);body.Children.Add(t);
    }
    Grid Row(string key,string label,FrameworkElement element) {
        var row=Columns(-.47,-.53);row.MinHeight=37;
        var title=Text(T(label),14);title.TextWrapping=TextWrapping.Wrap;title.Margin=new Thickness(0,3,7,3);
        Add(row,title); Add(row,element,1);
        element.Uid=key;System.Windows.Automation.AutomationProperties.SetName(element,title.Text);
        body.Children.Add(row);return row;
    }
    void Slide(Parameter def) {
        var row=Columns(-1,46);
        var field=Text(S.N(def.Id).ToString(),14);field.HorizontalAlignment=HorizontalAlignment.Right;
        var slider=new Slider{Minimum=def.Min,Maximum=def.Max,Value=S.N(def.Id),TickFrequency=1,SmallChange=1,LargeChange=5};
        slider.ValueChanged+=(o,e)=>{
            int n=(int)Math.Round(slider.Value);field.Text=n.ToString();app.Change(def.Id,n);
            if(def.Id=="Zoom"&&!slider.IsMouseCaptureWithin) Scale();
        };
        // Moving the track underneath the captured thumb feeds layout changes
        // back into the drag. Keep the readout live and resize once on release.
        if(def.Id=="Zoom")slider.LostMouseCapture+=(o,e)=>Scale();
        slider.MouseDoubleClick+=(o,e)=>slider.Value=def.Default;
        Add(row,slider);Add(row,field,1);
        Row(def.Id,def.Caption,row);
    }
    void Toggle(string key,string label,bool? current=null,Action<bool> apply=null) {
        var cb=new CheckBox{IsChecked=current??S.B(key),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        cb.Click+=(o,e)=>Try(()=>{
            bool value=cb.IsChecked==true;
            if(apply!=null)apply(value);else app.Change(key,value);
            cb.IsChecked=key=="Autorun"?Autorun.Enabled:S.B(key);
            Status();
        });
        Row(key,label,cb);
    }
    void Choice(string key,string label,string[] items,int selected,Action<int> change) {
        var box=new ComboBox{ItemsSource=items,SelectedIndex=selected};
        box.SelectionChanged+=(o,e)=>{if(box.SelectedIndex>=0) Try(()=>change(box.SelectedIndex));};
        Row(key,label,box);
    }
    void Buttons(params Button[] items) {
        var grid=Columns(items.Select(b=>-1d).ToArray());grid.Margin=new Thickness(0,6,0,7);
        for(int i=0;i<items.Length;i++){items[i].Margin=new Thickness(i==0?0:4,0,i==items.Length-1?0:4,0);Add(grid,items[i],i);}
        body.Children.Add(grid);
    }
    bool Yes(string message)=>MessageBox.Show(this,T(message),Title,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    void Try(Action action) {
        try{app.Warning="";action();}
        catch(Exception e){MessageBox.Show(this,e.Message,Title,MessageBoxButton.OK,MessageBoxImage.Warning);Rebuild();}
    }
    void Json(bool save,bool preset) {
        Try(()=>{
            FileDialog dialog=save?(FileDialog)new SaveFileDialog():new OpenFileDialog();
            dialog.Filter="JSON (*.json)|*.json";dialog.DefaultExt=".json";
            if(save)dialog.FileName=preset?"Entity-01-preset.json":"TheWatcher.json";
            if(dialog.ShowDialog(this)!=true)return;
            if(save){Settings.Write(dialog.FileName,preset?S.Appearance():S.Values);return;}
            if(!preset) {if(Yes("Заменить текущие настройки? Микрофон и звук будут выключены.|Replace settings? Sound and mic will be disabled."))app.Import(dialog.FileName);return;}
            SavePreset(Path.GetFileNameWithoutExtension(dialog.FileName),Settings.Load(dialog.FileName));
        });
    }
    void SavePreset(string name,System.Collections.Generic.Dictionary<string,object> data) {
        if(app.Presets.Custom.ContainsKey(name)&&!Yes("Заменить пресет?|Replace preset?"))return;
        app.Presets.Save(name,data);app.Presets.Apply(name,S);app.SaveLater();Rebuild();
    }
    void Appearance() {
        Group("01   ПАЛИТРА|01   PALETTE");
        var names=Presets.Builtins.Keys.Concat(app.Presets.Custom.Keys).ToArray();
        Choice("Palette","Пресет|Preset",names,Array.IndexOf(names,S.S("Palette")),i=>{
            app.Presets.Apply(names[i],S);app.SaveLater();Rebuild();
        });
        string[] labels={"Белок|Sclera","Радужка|Iris","Зрачок|Pupil"};
        for(int i=0;i<3;i++) {
            string key=Catalog.Colors[i];
            var swatch=Btn("",()=>{
                using(var picker=new Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(S.S(key))}) {
                    if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
                    var c=picker.Color;app.Change(key,$"#{c.R:X2}{c.G:X2}{c.B:X2}");Rebuild();
                }
            });
            swatch.Background=Brush(S.S(key));swatch.ToolTip=T("Выбрать цвет|Pick a color");
            var row=Columns(-1,8,56);row.Margin=new Thickness(0,2,0,2);
            var hex=new TextBox{Text=S.S(key),MaxLength=7};
            hex.TextChanged+=(o,e)=>{
                if(Settings.ColorOk(hex.Text)){app.Change(key,hex.Text.ToUpperInvariant());swatch.Background=Brush(hex.Text);hex.Foreground=ink;}
                else hex.Foreground=red;
            };
            hex.LostFocus+=(o,e)=>hex.Text=S.S(key);
            Add(row,hex);Add(row,swatch,2);Row(key,labels[i],row);
        }
        Group("02   ГЕОМЕТРИЯ|02   GEOMETRY");
        foreach(var p in Catalog.Look.Take(6))Slide(p);
        Group("03   ASCII  /  СВЕТ|03   ASCII  /  LIGHT");
        var chars=new TextBox{Text=S.S("Chars"),MaxLength=64};
        chars.TextChanged+=(o,e)=>{
            if(Settings.TextOk(chars.Text)){app.Change("Chars",chars.Text);chars.Foreground=ink;} else chars.Foreground=red;
        };
        chars.LostFocus+=(o,e)=>chars.Text=S.S("Chars");
        Row("Chars","Набор символов|Character set",chars);
        foreach(var p in Catalog.Look.Skip(6))Slide(p);
        Group("04   МОИ ПРЕСЕТЫ|04   MY PRESETS");
        var name=new TextBox{MaxLength=40,Text=app.Presets.Custom.ContainsKey(S.S("Palette"))?S.S("Palette"):""};
        Row("Name","Имя|Name",name);
        var del=Btn(T("Удалить|Delete"),()=>Try(()=>{
            if(!Yes("Удалить выбранный пресет?|Delete selected preset?"))return;
            app.Presets.Delete(S.S("Palette"));app.Change("Palette","");Rebuild();
        }));
        del.IsEnabled=app.Presets.Custom.ContainsKey(S.S("Palette"));
        Buttons(Btn(T("Сохранить|Save"),()=>Try(()=>SavePreset(name.Text.Trim(),S.Appearance())),true),del);
        Buttons(Btn(T("Импорт|Import"),()=>Json(false,true)),Btn(T("Экспорт|Export"),()=>Json(true,true)));
    }
    void Behavior() {
        Group("01   НАБЛЮДЕНИЕ|01   OBSERVATION");
        Choice("Mode","Режим|Mode",Catalog.Modes,Array.IndexOf(Catalog.Modes,S.S("Mode")),i=>app.Change("Mode",Catalog.Modes[i]));
        Toggle("Auto","Смена настроения в SENTIENT|Mood changes in SENTIENT");
        Toggle("Cursor","Следить за курсором|Track cursor");
        Buttons(Btn(T("Игнорировать 30 с|Ignore for 30 s"),()=>app.Mind.IgnoreUntil=app.Mind.Time+30),
                Btn(T("Вернуть слежение|Resume tracking"),()=>{app.Mind.IgnoreUntil=0;app.Change("Cursor",true);Rebuild();}));
        Group("02   ДВИЖЕНИЕ|02   MOTION");
        foreach(var p in Catalog.Motion) {
            if(p.Id=="Curiosity")Group("03   ТЕМПЕРАМЕНТ|03   TEMPERAMENT");
            Slide(p);
        }
    }
    void Effects() {
        Group("01   СИГНАЛ|01   SIGNAL");
        Toggle("Effects","Все эффекты|Master effects");
        Toggle("Intro","Вступление при запуске|Startup sequence");
        foreach(var p in Catalog.Fx)Slide(p);
        Note("Вспышки и скримеры отсутствуют. Отключение эффектов также убирает вступление.|No flashes or jump scares. Disabling effects also skips the intro.");
    }
    void Sound() {
        Group("01   АТМОСФЕРА|01   AMBIENCE");
        Toggle("Sound","Фоновый звук|Ambient sound");Slide(Catalog.Volume);
        Group("02   МИКРОФОН|02   MICROPHONE");
        Toggle("Mic","Реакция на громкость|React to sound");
        var devices=Audio.Devices();devices.Insert(0,"");
        var labels=devices.ToArray();labels[0]=T("По умолчанию|Default");
        Choice("Device","Устройство ввода|Input device",labels,devices.IndexOf(S.S("Device")),i=>app.Change("Device",devices[i]));
        Slide(Catalog.Gain);micLevel=Text("",13,red);body.Children.Add(micLevel);
        Note("Для реакции используется только уровень звука. Приложение не сохраняет и не передаёт аудио.|Only the input level influences behavior. Audio is never saved or transmitted.");
        Buttons(Btn(T("Обновить список|Refresh devices"),Rebuild));
    }
    void Display() {
        Group("01   ВЫВОД|01   OUTPUT");
        var all=Monitors.All;
        Choice("Monitor","Монитор|Monitor",all.Select((d,i)=>$"{i+1}   {d.Bounds.Width} × {d.Bounds.Height}"+(d.Primary?"   *":"")).ToArray(),
            Array.FindIndex(all,d=>d.DeviceName==Monitors.Pick(S).DeviceName),i=>app.Change("Monitor",all[i].DeviceName));
        Choice("Window","Режим окна|Window mode",new[]{T("Полный экран|Fullscreen"),T("Оконный|Windowed"),T("Без рамок|Borderless")},S.N("Window"),i=>app.Change("Window",i));
        Choice("Resolution","Разрешение|Render resolution",new[]{T("Исходное|Native"),"720p","1080p","1440p","2160p"},S.N("Resolution"),i=>app.Change("Resolution",i));
        Choice("FPS","Частота кадров|Frame limit",new[]{"30 FPS","60 FPS","120 FPS"},S.N("FPS"),i=>app.Change("FPS",i));
        Slide(Catalog.Zoom);
        Note("Максимальный масштаб зависит от размеров окна.|The maximum scale depends on the window size.");
        Toggle("VSync","Вертикальная синхронизация|Vertical sync");Toggle("HideCursor","Скрывать курсор|Hide cursor");
        Toggle("Always","Поверх окон|Always on top",null,v=>{app.Change("Always",v);Topmost=v;});
        Group("02   OLED");
        Toggle("OLED","Защита экрана|Panel protection");
        Note("Микросдвиг, ограничение яркости и затемнение при простое снижают риск выгорания, но не исключают его.|Small shifts, capped brightness and idle dimming reduce burn-in risk without eliminating it.");
    }
    void SystemPage() {
        Group("01   СИСТЕМА|01   SYSTEM");
        Choice("English","Язык|Language",new[]{"Русский","English"},S.B("English")?1:0,i=>{app.Change("English",i==1);Build();});
        Toggle("Autorun","Запускать с Windows|Run at sign-in",Autorun.Enabled,v=>Autorun.Enabled=v);
        Toggle("Minimized","Запускать свёрнутым|Start minimized");
        Toggle("Second","Старт на втором экране|Start on second display");
        Toggle("Tray","Значок в трее|System tray");
        Toggle("Economy","Энергосбережение|Power saving");
        Toggle("Software","Рендеринг WARP|Force software (WARP)");
        Toggle("Stats","FPS и нагрузка на экране|On-screen FPS and CPU");
        Group("02   ГОРЯЧИЕ КЛАВИШИ|02   HOTKEYS");
        if(app.Keys.Fallback!="")Note(app.ConflictText);
        Note("Нажмите кнопку и новое сочетание. Для глобальных команд нужен модификатор. Backspace отменяет ввод.|Select a binding and press the new keys. Global actions require a modifier. Backspace cancels.");
        for(int i=0;i<7;i++){
            int id=i;
            Button button=null;
            button=Btn(app.Keys.Effective(S,i),()=>{
                if(capture>=0) {Rebuild();return;}
                capture=id;button.Content=T("Нажмите клавиши|Press keys");button.Focus();
            });
            button.Margin=new Thickness(0,2,0,2);
            Row("Key"+i,Catalog.Actions[i],button);
        }
        Group("03   КОНФИГУРАЦИЯ|03   CONFIGURATION");
        Buttons(Btn(T("Сохранить|Save"),()=>{app.SaveLater();app.Persist();},true),Btn(T("Сбросить|Reset"),()=>Try(()=>{
            if(Yes("Вернуть стандартные параметры? Настройка автозапуска не изменится.|Restore defaults? Windows startup registration will stay unchanged."))app.Import(null);
        })));
        Buttons(Btn(T("Импорт|Import"),()=>Json(false,false)),Btn(T("Экспорт|Export"),()=>Json(true,false)));
        Note("Изменения сохраняются автоматически. Импорт не включает звук, микрофон и автозапуск.|Changes are saved automatically. Import cannot enable sound, microphone or startup registration.");
    }
    void KeyDownCapture(object sender,KeyEventArgs e) {
        if(capture<0) {if(e.Key==Key.Escape) {Hide();e.Handled=true;}return;}
        e.Handled=true;
        Key k=e.Key==Key.System?e.SystemKey:e.Key;
        if(k==Key.Back){Rebuild();return;}
        var mods=Keyboard.Modifiers;
        int vk=KeyInterop.VirtualKeyFromKey(k);
        string name=(mods.HasFlag(ModifierKeys.Control)?"Ctrl+":"")+(mods.HasFlag(ModifierKeys.Alt)?"Alt+":"")+
            (mods.HasFlag(ModifierKeys.Shift)?"Shift+":"")+(mods.HasFlag(ModifierKeys.Windows)?"Win+":"")+
            ((Forms.Keys)vk).ToString();
        if(!Shortcuts.Valid(name,capture==6)||(capture==6&&mods.HasFlag(ModifierKeys.Windows)))return;
        if(Enumerable.Range(0,7).Any(j=>j!=capture&&(S.S("Key"+j)==name||app.Keys.Effective(S,j)==name))){app.Warning=T("Уже назначено · |Already bound · ")+name;return;}
        string key="Key"+capture,old=S.S(key);
        app.Change(key,name);
        if(app.Keys.Conflicts.Contains(name)) {app.Change(key,old);app.Warning=T("Сочетание занято · |Shortcut in use · ")+name;}
        else app.Warning="";
        Rebuild();Status();
    }
}
}
