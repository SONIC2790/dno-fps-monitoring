using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using D=System.Collections.Generic.Dictionary<string,string>;

public partial class MainWindow:Window {
    readonly MonitorData data=new();
    static readonly bool DemoCheck=Environment.GetCommandLineArgs().Contains("--demo-check");
    readonly string file=Path.Combine(DemoCheck?Path.GetTempPath():Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),DemoCheck?"DNO.FPS-Demo-"+Environment.ProcessId:"DNO.FPS","settings.json");
    readonly DispatcherTimer timer=new();
    readonly Window hud=new(){WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight};
    readonly Forms.NotifyIcon tray=new(){Text="DNO.FPS"};
    readonly string[] pages={"Общие","Внешний вид","FPS","Видеокарта","Процессор","Оперативная память","Статистика","Время кадра","О программе"};
    readonly string[] icons={"\uE713","\uE790","\uE9D9","\uE7F4","\uE950","\uE964","\uE9D2","\uE9D9","\uE946"};
    record Field(int Page,string Key,string Label,string Default,string Options);
    List<Field> schema=new();
    D saved,draft,defaults;
    int page;
    ComboBox openDropdown;
    TextBlock cpuHelp;
    readonly Version pawnIoVersion=DemoCheck?new Version(2,2):LibreHardwareMonitor.PawnIo.PawnIo.Version;
    bool NeedsPawnIo=>pawnIoVersion==null||pawnIoVersion<new Version(2,2);
    bool hot;
    static SolidColorBrush B(string c)=>new((Color)ColorConverter.ConvertFromString(c));
    static TextBlock T(string s,string color="#E6E9ED",double size=12,bool bold=false)=>new(){Text=s,Foreground=B(color),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    void Schema(){
        int p=0;
        void add(string k,string l,string d="1",string o="bool")=>schema.Add(new(p,k,l,d,o));
        void section(string l)=>add("",l,"","section");
        void range(string k,string l,int n,string limits)=>add(k,l,n.ToString(),"@"+limits);
        void color(string k,string l,string c)=>add(k,l,c,"color");
        section("Отображение");add("on","Включить оверлей","0");add("time","Показывать время","0");add("sep","Разделители");add("mode","Режим оверлея","Панель","Панель|Строка");
        range("width","Ширина панели",268,"220 420 4 пикс.");range("scale","Масштаб",100,"60 180 5 %");
        add("interval","Обновление","500","100|250|500|1000|2000");
        section("Единицы измерения");add("temp","Температура","°C","°C|°F");add("hz","Частота","ГГц","ГГц|МГц");add("mem","Объём памяти","ГБ","ГБ|МБ");
        section("Положение");add("pos","Позиция","Слева вверху","Слева вверху|Справа вверху|По центру|Слева внизу|Справа внизу");
        range("x","Отступ по X",16,"0 500 1 px");range("y","Отступ по Y",16,"0 500 1 px");
        p=1;section("Фон панели");color("bg","Цвет фона","#0C0D10");range("alpha","Прозрачность",14,"0 100 1 %");range("radius","Скругление",2,"0 24 1 px");
        section("Типографика");add("font","Шрифт","Segoe UI","Segoe UI|Consolas|Arial|Tahoma|Verdana");range("size","Размер текста",13,"10 22 1 px");
        p=2;section("Частота кадров");add("fps","Показывать FPS");add("avg","Среднее значение");add("one","1% Low");add("low","0,1% Low");add("lat","От Present до показа");add("app","Активный процесс");add("api","Графический API","0");
        color("ft","Подписи","#E6E9ED");color("fv","Значение FPS","#3A9BF5");
        foreach(var k in new[]{"g","c","r"}){
            p++;section("Показатели");add(k,"Показывать блок");
            if(k=="r"){add("ru","Использовано");add("rs","Скорость памяти");add("format","Формат","Занято / всего","Занято / всего|Занято");}
            add(k+"l","Загрузка");
            if(k!="r"){add(k+"t","Температура");add(k+"c","Частота ядра");add(k+"p","Потребление");
                if(k=="g"){add("gm","Частота памяти");add("gu","Видеопамять");add("gv","Напряжение","0");add("gf","Вентилятор, об/мин","0");add("gx","Управление вентилятором, %","0");add("gh","Горячая точка","0");add("gj","Температура памяти","0");}
                else{add("ce","Эффективная частота","0");add("ccd","Температуры CCD","0");add("cores","Загрузка по ядрам","0");add("freqs","Частоты по ядрам","0");}
            }
            section("Оформление");add(k+"name","Своё название","","text");
            var col=k=="g"?"#3DC23D":k=="c"?"#3A9BF5":"#E0A030";
            color(k+"title","Заголовок",col);color(k+"label","Подписи",col);color(k+"value","Значения","#E6E9ED");
            if(k!="r"){section("Предупреждения");add(k+"mark","Выделять высокую нагрузку");range(k+"warn","Предупреждение",75,"40 110 1 °C");range(k+"crit","Критическая температура",85,"45 115 1 °C");}
        }
        p=6;section("Минимум и максимум за сеанс");add("stats","Показывать статистику","0");add("sgt","Температура GPU");add("sct","Температура CPU");add("sgh","Горячая точка","0");add("sgp","Мощность GPU","0");add("scp","Мощность CPU","0");add("stutter","Считать статтеры","0");
        p=7;section("График");add("graph","Показывать график");range("height","Высота",64,"24 160 4 px");range("fill","Непрозрачность заливки",30,"0 100 1 %");range("limit","Верхняя граница",50,"10 200 5 мс");add("frame","Время кадра");color("line","Линия","#3A9BF5");color("plot","Фон графика","#000000");
        defaults=schema.Where(f=>f.Key!="").ToDictionary(f=>f.Key,f=>f.Default);
    }
    D Load(string path){
        var input=JsonSerializer.Deserialize<D>(File.ReadAllText(path))??throw new InvalidDataException();
        var result=new D(defaults);
        if(!input.Keys.Any(defaults.ContainsKey))throw new InvalidDataException();
        foreach(var f in schema.Where(f=>f.Key!="")){
            if(!input.TryGetValue(f.Key,out var v))continue;
            var o=f.Options;
            if(v==null||v.Length>48)throw new InvalidDataException();
            if(o.StartsWith("@")){
                var a=o[1..].Split();if(!int.TryParse(v,out var n)||n<int.Parse(a[0])||n>int.Parse(a[1]))throw new InvalidDataException();
            }else if(o=="color"){if(!System.Text.RegularExpressions.Regex.IsMatch(v,"^#[a-fA-F0-9]{6}$"))throw new InvalidDataException();}
            else if(o!="text"&&!(o=="bool"?"0|1":o).Split('|').Contains(v))throw new InvalidDataException();
            result[f.Key]=v;
        }return result;
    }
    void Change(string key,string value){draft[key]=value;Render();}
    void Page(int n){
        page=n;nav.Children.Clear();fields.Children.Clear();scroll.ScrollToTop();heading.Text=pages[n];
        for(int i=0;i<pages.Length;i++){
            int index=i;
            if(i==0||i==2){var h=T(i==0?"ОВЕРЛЕЙ":"ПОКАЗАТЕЛИ","#8B939E",11);h.Margin=new(16,20,0,8);nav.Children.Add(h);}
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            var icon=T(icons[i],i==n?"#3A9BF5":"#8B939E",16);icon.FontFamily=new("Segoe MDL2 Assets");icon.Width=30;row.Children.Add(icon);row.Children.Add(T(pages[i],size:13,bold:i==n));
            var btn=new Button{Content=row,Height=38,HorizontalContentAlignment=HorizontalAlignment.Left,Background=B(i==n?"#1D3A5C":"#14171B"),BorderBrush=B(i==n?"#2D8CEB":"#14171B"),BorderThickness=new(2,0,0,0)};
            btn.Click+=(_,_)=>Page(index);nav.Children.Add(btn);
        }
        SettingsPane.Visibility=PreviewPane.Visibility=n==8?Visibility.Collapsed:Visibility.Visible;
        AboutPane.Visibility=n==8?Visibility.Visible:Visibility.Collapsed;
        if(n==8){AboutPane.Child??=BuildAbout();return;}
        if(n==4){
            cpuHelp=T("","#8B939E");
            cpuHelp.TextWrapping=TextWrapping.Wrap;
            cpuHelp.Margin=new(0,12,0,4);
            fields.Children.Add(cpuHelp);
            if(!NeedsPawnIo&&!MonitorData.Elevated){
                var elevate=new Button{Content="Перезапустить от администратора",HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,4,0,0)};
                elevate.Click+=Elevate;
                fields.Children.Add(elevate);
            }
        }
        foreach(var f in schema.Where(f=>f.Page==n)){
            if(f.Key==""){var h=T(f.Label.ToUpperInvariant(),"#8B939E",11,true);h.Margin=new(0,20,0,8);fields.Children.Add(h);continue;}
            string k=f.Key,v=draft[k],o=f.Options;
            FrameworkElement input;
            if(o=="bool"){var c=new CheckBox{IsChecked=v=="1"};c.Click+=(_,_)=>Change(k,c.IsChecked==true?"1":"0");input=c;}
            else if(o.StartsWith("@")){
                var a=o[1..].Split();var box=new StackPanel{Orientation=Orientation.Horizontal};
                var val=T(v+" "+a[3]);val.Width=65;val.TextAlignment=TextAlignment.Right;
                var s=new Slider{Minimum=int.Parse(a[0]),Maximum=int.Parse(a[1]),TickFrequency=int.Parse(a[2]),IsSnapToTickEnabled=true,Value=int.Parse(v),Width=106,VerticalAlignment=VerticalAlignment.Center};
                s.ValueChanged+=(_,_)=>{val.Text=s.Value+" "+a[3];Change(k,s.Value.ToString());};box.Children.Add(s);box.Children.Add(val);input=box;
            }else if(o=="color"){
                var sw=new Border{Width=18,Height=16,Background=B(v),Margin=new(0,0,12,0)};var label=T(v);var stack=new StackPanel{Orientation=Orientation.Horizontal};stack.Children.Add(sw);stack.Children.Add(label);
                var b=new Button{Content=stack,Width=126};b.Click+=(_,_)=>{using var dlg=new Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(draft[k])};if(dlg.ShowDialog()==Forms.DialogResult.OK){var c=dlg.Color;label.Text=$"#{c.R:X2}{c.G:X2}{c.B:X2}";sw.Background=B(label.Text);Change(k,label.Text);}};input=b;
            }else if(o=="text"){
                var t=new TextBox{Text=v,MaxLength=48,Background=B("#1B1F24"),Foreground=Foreground,BorderBrush=B("#3A4049"),Padding=new(6,4,6,0),Width=170,Height=28};t.TextChanged+=(_,_)=>Change(k,t.Text);input=t;
            }else{
                var options=o.Split('|');
                var combo=new ComboBox{
                    ItemsSource=options.Select(option=>k=="interval"?option+" мс":option).ToArray(),
                    SelectedIndex=Array.IndexOf(options,v)
                };
                combo.SelectionChanged+=(_,_)=>{
                    if(combo.SelectedIndex>=0)Change(k,options[combo.SelectedIndex]);
                };
                combo.DropDownOpened+=(_,_)=>openDropdown=combo;
                combo.DropDownClosed+=(_,_)=>{if(openDropdown==combo)openDropdown=null;};
                input=combo;
            }
            if(k=="ccd"&&data.Cpu.Contains("Intel",StringComparison.OrdinalIgnoreCase)){
                input.IsEnabled=false;
                input.ToolTip="CCD доступны на поддерживаемых процессорах AMD Ryzen.";
            }
            System.Windows.Automation.AutomationProperties.SetName(input,f.Label);
            input.VerticalAlignment=VerticalAlignment.Center;
            var r=new DockPanel{Height=44};DockPanel.SetDock(input,Dock.Right);r.Children.Add(input);var caption=T(f.Label,size:13);caption.ToolTip=f.Label;r.Children.Add(caption);
            fields.Children.Add(new Border{Child=r,BorderBrush=B("#2A2F36"),BorderThickness=new(0,0,0,1)});
        }
        Render();
    }
    readonly Dictionary<string,(double min,double max)> extremes=new();
    double[] frames=Array.Empty<double>();
    Dictionary<string,double> values=new();
    FrameworkElement Panel(D d){
        bool on(string k)=>d[k]=="1";
        int num(string k)=>int.Parse(d[k]);
        bool slim=d["mode"]=="Строка";
        var size=num("size");
        var root=new StackPanel{Width=slim?650:num("width")};
        var wrap=new WrapPanel();if(slim)root.Children.Add(wrap);
        var bg=B(d["bg"]);bg.Opacity=1-num("alpha")/100d;
        void row(string l,string v="",string lc="#E6E9ED",string vc="#E6E9ED",bool title=false){
            var r=new DockPanel{Margin=new(0,title?4:1,slim?12:0,1)};
            if(slim){
                r.Children.Add(T(l+" ",lc,size,title));r.Children.Add(T(v,vc,size,true));wrap.Children.Add(r);
            }else{
                var val=T(v,vc,title?size+3:size,true);DockPanel.SetDock(val,Dock.Right);r.Children.Add(val);
                var txt=T(l,lc,title?size+2:size,title);txt.ToolTip=l;r.Children.Add(txt);root.Children.Add(r);
            }
        }
        void sep(){if(!slim&&on("sep")&&root.Children.Count>0)root.Children.Add(new Border{Height=1,Background=B("#3A4049"),Margin=new(0,7,0,3)});}
        if(on("time"))row(DateTime.Now.ToString("HH:mm:ss"));
        var a=frames;
        string fps(double[] f)=>f.Length==0?"—":(1000/f.Average()).ToString("0");
        if(on("fps")){
            var sorted=a.OrderDescending().ToArray();
            row("FPS",fps(a.TakeLast(60).ToArray()),d["ft"],d["fv"],true);
            var bits=new List<string>();
            if(on("avg"))bits.Add("AVG  "+fps(a));
            if(on("one"))bits.Add("1%  "+fps(sorted.Take((int)Math.Ceiling(a.Length*.01)).ToArray()));
            if(on("low"))bits.Add("0,1%  "+fps(sorted.Take((int)Math.Ceiling(a.Length*.001)).ToArray()));
            if(bits.Count>0){var t=T(string.Join("    ",bits),d["ft"],size-1);t.TextWrapping=TextWrapping.Wrap;t.Margin=new(0,2,8,2);if(slim)wrap.Children.Add(t);else root.Children.Add(t);}
            if(on("lat"))row(slim?"Показ":"До показа",a.Length==0||double.IsNaN(data.Latency)?"—":$"{data.Latency:F1} мс",d["ft"]);
            if(on("app"))row(slim?"":"Процесс",data.App,d["ft"]);if(on("api"))row("API",data.Api,d["ft"]);
        }
        string temp(double x)=>(d["temp"]=="°F"?x*1.8+32:x).ToString("0")+" "+d["temp"];
        string hz(double x)=>(d["hz"]=="ГГц"?(x/1000).ToString("F2"):x.ToString("0"))+" "+d["hz"];
        string mem(double x)=>(d["mem"]=="ГБ"?x.ToString("0.#"):(x*1024).ToString("0"));
        foreach(var k in new[]{"g","c","r"}){
            if(!on(k))continue;
            sep();
            string name=d[k+"name"];
            if(string.IsNullOrWhiteSpace(name))name=k=="g"?(slim?"GPU":data.Gpu.Replace("NVIDIA GeForce ","")):k=="c"?(slim?"CPU":data.Cpu.Split(" Processor")[0]):"ОЗУ";
            row(name,"",d[k+"title"],title:true);
            foreach(var f in schema.Where(f=>f.Page==(k=="g"?3:k=="c"?4:5)&&f.Options=="bool"&&f.Key.Length==2&&on(f.Key))){
                var key=f.Key;if(slim&&(key=="cp"||key[1] is not ('l' or 't' or 'p')))continue;var color=d[k+"value"];string v="—";
                if(key=="cc"&&!values.ContainsKey(key)&&values.TryGetValue("ccestimate",out var estimate)){
                    row("Частота (оценка)",hz(estimate),d[k+"label"],color);
                    continue;
                }
                if(values.TryGetValue(key,out var x)){
                    v=key[1] switch{
                        'l' or 'x'=>$"{x:0} %",'t' or 'h' or 'j'=>temp(x),'p'=>$"{x:0} Вт",'v'=>$"{x:F2} В",'f'=>$"{x:0} об/мин",
                        'u'=>mem(x/(k=="g"?1024:1))+((k=="g"||d["format"]!="Занято")&&values.TryGetValue(k+"a",out var total)?" / "+mem(total/(k=="g"?1024:1)):"")+" "+d["mem"],
                        's'=>$"{x:0} МТ/с",_=>hz(x)};
                    if(k!="r"&&key[1] is 't' or 'h' or 'j')color=x>=num(k+"crit")?"#E5483D":x>=num(k+"warn")?"#E0A030":color;
                    if(k!="r"&&key[1]=='l'&&on(k+"mark")&&x>=90)color="#E0A030";
                }
                row(slim ? key[1] switch {'l' or 't' or 'p' or 'u'=>"",'c'=>"Ядро",_=>f.Label} : key switch{"gx"=>"Вентилятор","gf"=>"Обороты","gj"=>"Темп. памяти","gm"=>"Память","cc" or "gc"=>"Частота",_=>f.Label},v,d[k+"label"],color);
            }
            if(k=="c"&&!slim){
                foreach(var (opt,source,labelText) in new[]{("cores","core","Ядра"),("freqs","freq","Частоты"),("ccd","ccd","CCD")}){
                    var prefix=source;
                    var label=labelText;
                    if(!on(opt)||opt=="ccd"&&data.Cpu.Contains("Intel",StringComparison.OrdinalIgnoreCase))continue;
                    if(opt=="freqs"&&!values.Keys.Any(x=>x.StartsWith(prefix))){
                        var groups=values.Where(x=>x.Key.StartsWith("winfreq"))
                            .GroupBy(x=>values["winnominal"+x.Key["winfreq".Length..]])
                            .OrderByDescending(x=>x.Key);
                        foreach(var group in groups){
                            var min=hz(group.Min(x=>x.Value));
                            var max=hz(group.Max(x=>x.Value));
                            row($"Оценка CPU ×{group.Count()}",min==max?min:min+" — "+max,d["clabel"],d["cvalue"]);
                        }
                        if(!groups.Any())row(label,"—",d["clabel"]);
                        continue;
                    }
                    var items=values.Where(x=>x.Key.StartsWith(prefix)).OrderBy(x=>int.Parse(x.Key[prefix.Length..])).Select(x=>opt=="cores"?$"{x.Value:0}%":opt=="freqs"?hz(x.Value):temp(x.Value)).ToArray();
                    if(items.Length==0)row(label,"—",d["clabel"]);
                    foreach(var chunk in items.Chunk(opt=="cores"?4:2))row(label,string.Join("  ",chunk),d["clabel"],d["cvalue"]);
                }
            }
        }
        if(on("stats")){
            sep();row("Мин. / макс.","","#8B939E",title:true);
            foreach(var f in schema.Where(f=>f.Page==6&&f.Key.Length==3&&on(f.Key))){
                string fmt(double x)=>f.Key.EndsWith("p")?$"{x:0} Вт":temp(x);
                row(f.Label,extremes.TryGetValue(f.Key[1..],out var pair)?fmt(pair.min)+" / "+fmt(pair.max):"—");
            }
            if(on("stutter"))row("Статтеры",data.Stutters.ToString());
        }
        if(on("graph")){
            if(!slim){
                sep();var w=root.Width-24;var h=num("height");var canvas=new Canvas{Width=w,Height=h,Background=B(d["plot"]),ClipToBounds=true};
                var points=new PointCollection();var tail=a.TakeLast((int)w).ToArray();
                for(int i=0;i<tail.Length;i++)points.Add(new(w-tail.Length+i,h-Math.Min(1,tail[i]/num("limit"))*h));
                if(points.Count>0){
                    var area=new PointCollection(points){new(w,h),new(points[0].X,h)};
                    canvas.Children.Add(new System.Windows.Shapes.Polygon{Points=area,Fill=B(d["line"]),Opacity=num("fill")/100d});
                    canvas.Children.Add(new System.Windows.Shapes.Polyline{Points=points,Stroke=B(d["line"]),StrokeThickness=1.5});
                }else{var wait=T("Ожидание кадров","#8B939E",11);Canvas.SetTop(wait,h/2-8);Canvas.SetLeft(wait,8);canvas.Children.Add(wait);}
                root.Children.Add(canvas);
            }
            if(on("frame"))row(slim?"":"Время кадра",a.Length==0?"—":$"{a[^1]:F1} мс",d["line"]);
        }
        var scale=num("scale")/100d;
        var panel=new Border{Child=root,Background=bg,CornerRadius=new(num("radius")),Padding=new(12,8,12,10),LayoutTransform=new ScaleTransform(scale,scale)};
        TextElementFont(panel,d["font"]);return panel;
    }
    static void TextElementFont(Border panel,string font)=>System.Windows.Documents.TextElement.SetFontFamily(panel,new FontFamily(font));
    void Render(){
        values=data.Values;
        if(page==4&&cpuHelp!=null){
            if(values.ContainsKey("ct")&&values.ContainsKey("cp"))
                cpuHelp.Text="Температура и мощность CPU поступают с аппаратных датчиков.";
            else if(NeedsPawnIo)
                cpuHelp.Text=pawnIoVersion==null
                    ?"PawnIO не установлен. Для температуры и мощности CPU установите подписанный драйвер с pawnio.eu и перезапустите DNO.FPS."
                    :$"Установлен PawnIO {pawnIoVersion}. Обновите драйвер до 2.2 или новее и перезапустите DNO.FPS.";
            else
                cpuHelp.Text=MonitorData.Elevated
                    ?"PawnIO установлен. Часть датчиков CPU недоступна. Проверьте запуск драйвера и поддержку процессора."
                    :"PawnIO установлен. Если температура или мощность CPU не отображается, попробуйте перезапуск от администратора.";
        }
        foreach(var (key,x) in values){
            if(!extremes.TryGetValue(key,out var e))e=(x,x);
            extremes[key]=(Math.Min(x,e.min),Math.Max(x,e.max));
        }
        lock(data.Frames)frames=Environment.TickCount64-data.Last<2500?data.Frames.ToArray():Array.Empty<double>();
        var changes=draft.Count(x=>saved[x.Key]!=x.Value);
        dirty.Text=changes==0?"Настройки сохранены":$"Изменено параметров — {changes}";
        clock.Text=DateTime.Now.ToString("HH:mm:ss");
        state.Text=saved["on"]=="1"?"Оверлей включён":"Оверлей выключен";dot.Fill=B(saved["on"]=="1"?"#3DC23D":"#8B939E");
        if(WindowState!=WindowState.Minimized&&IsVisible){
            detail.Text=page switch{3=>data.Gpu,4=>data.Cpu,5=>values.TryGetValue("ra",out var ram)?$"{ram:0} ГБ":"",_=>""};
            kind.Text=draft["mode"]=="Строка"?"Краткая сводка":changes==0?"Текущие настройки":"Черновик";
            hint.Text=data.Status+"  ·  "+(frames.Length==0&&data.Capture=="Захват кадров"?"Ожидание кадров":data.Capture)+"\n"+(frames.Length==0?"Переключитесь на окно игры для замера FPS.":"Источник — "+data.App)+"  Прочерк — нет данных.";
            preview.Child=Panel(draft);
        }
        if(saved["on"]=="0"){hud.Hide();return;}
        var rect=SystemParameters.WorkArea;
        hud.Content=new Viewbox{Child=Panel(saved),MaxHeight=rect.Height,MaxWidth=rect.Width,StretchDirection=StretchDirection.DownOnly};
        if(!hud.IsVisible)hud.Show();hud.UpdateLayout();
        var pos=saved["pos"];var xoff=int.Parse(saved["x"]);var yoff=int.Parse(saved["y"]);
        var w=Math.Max(0,rect.Width-hud.ActualWidth);var h=Math.Max(0,rect.Height-hud.ActualHeight);
        hud.Left=rect.X+Math.Clamp(pos=="По центру"?w/2+xoff:pos.StartsWith("Справа")?w-xoff:xoff,0,w);
        hud.Top=rect.Y+Math.Clamp(pos=="По центру"?h/2+yoff:pos.EndsWith("внизу")?h-yoff:yoff,0,h);
    }
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int i);
    [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int i,int value);
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    void Save(D config){
        Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file+".tmp",JsonSerializer.Serialize(config));File.Move(file+".tmp",file,true);
        saved=new(config);timer.Interval=TimeSpan.FromMilliseconds(int.Parse(saved["interval"]));Render();
    }
    void Toggle(){
        try{var d=new D(saved);d["on"]=saved["on"]=="1"?"0":"1";draft["on"]=d["on"];Save(d);Page(page);}catch(Exception e){MessageBox.Show(e.Message);}
    }
    void Apply(object s,RoutedEventArgs e){
        foreach(var k in new[]{"g","c"})if(int.Parse(draft[k+"warn"])>=int.Parse(draft[k+"crit"])){MessageBox.Show("Критическая температура должна быть выше порога предупреждения.");return;}
        try{Save(draft);}catch(Exception ex){MessageBox.Show(ex.Message);}
    }
    void Undo(object s,RoutedEventArgs e){draft=new(saved);Page(page);}
    void Reset(object s,RoutedEventArgs e){draft=new(defaults);Page(page);}
    void Export(object s,RoutedEventArgs e){
        var dlg=new Microsoft.Win32.SaveFileDialog{FileName="DNO.FPS.json",Filter="Профиль|*.json"};
        if(dlg.ShowDialog()==true)try{File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(draft,new JsonSerializerOptions{WriteIndented=true}));}catch(Exception ex){MessageBox.Show(ex.Message);}
    }
    void Import(object s,RoutedEventArgs e){
        var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Профиль|*.json"};
        if(dlg.ShowDialog()==true)try{draft=Load(dlg.FileName);Page(page);}catch{MessageBox.Show("Не удалось прочитать профиль DNO.FPS.");}
    }
    void Elevate(object sender,RoutedEventArgs e){
        if(draft.Any(x=>saved[x.Key]!=x.Value)&&MessageBox.Show(this,"Несохранённые изменения будут потеряны. Перезапустить DNO.FPS?","DNO.FPS",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        try{
            using var elevated=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath,"--elevated-restart"){UseShellExecute=true,Verb="runas"});
            if(elevated!=null)Application.Current.Shutdown();
        }catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223){
            // The UAC prompt was cancelled.
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"DNO.FPS");}
    }
    void Min(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void Max(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void Quit(object s,RoutedEventArgs e)=>Close();
    public MainWindow(){
        InitializeComponent();Schema();
        using(var iconStream=Application.GetResourceStream(new Uri("assets/DNO.FPS.ico",UriKind.Relative)).Stream){
            using var icon=new System.Drawing.Icon(iconStream,16,16);
            tray.Icon=(System.Drawing.Icon)icon.Clone();
        }
        try{saved=Load(file);}catch{saved=new(defaults);}draft=new(saved);
        hud.SourceInitialized+=(_,_)=>{var h=new WindowInteropHelper(hud).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);};
        SourceInitialized+=(_,_)=>{
            var h=new WindowInteropHelper(this).Handle;
            if(!DemoCheck)hot=RegisterHotKey(h,1,0x4003,0x79);
            HwndSource.FromHwnd(h).AddHook((IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{if(msg==0x312){Toggle();handled=true;}return IntPtr.Zero;});
        };
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape&&openDropdown?.IsDropDownOpen!=true){
                Undo(null,null);
                e.Handled=true;
            }
            if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control)Apply(null,null);
        };
        Closing+=(_,e)=>{
            if(!tray.Visible)return;
            e.Cancel=true;
            Hide();
        };
        Loaded+=(_,_)=>{
            void Restore(){Show();WindowState=WindowState.Normal;Activate();}
            tray.ContextMenuStrip=new();tray.ContextMenuStrip.Items.Add("Настройки",null,(_,_)=>Restore());tray.ContextMenuStrip.Items.Add("Включить / скрыть оверлей",null,(_,_)=>Toggle());tray.ContextMenuStrip.Items.Add("Выход",null,(_,_)=>Application.Current.Shutdown());tray.DoubleClick+=(_,_)=>Restore();tray.Visible=true;
            if(DemoCheck){
                data.Cpu="Demo CPU";data.Gpu="Demo GPU";data.App="DemoGame.exe";data.Api="DXGI";data.Status="Демонстрационные данные";data.Capture="Захват кадров";data.Latency=12.4;
                data.Values=new(){["gl"]=66,["gt"]=58,["gc"]=2100,["gp"]=130,["gm"]=7000,["gu"]=4200,["ga"]=8192,["cl"]=34,["ct"]=51,["cc"]=4200,["cp"]=45,["rl"]=48,["ru"]=15.4,["ra"]=32,["rs"]=5600};
                data.Frames.AddRange(Enumerable.Range(0,240).Select(i=>11.2+Math.Sin(i*.21)*2.1));data.Last=Environment.TickCount64;
            }else data.Start();Page(0);if(!hot)shortcut.Text="Ctrl + S   Сохранить      ·      Ctrl + Alt + F10 занято";
            timer.Interval=TimeSpan.FromMilliseconds(int.Parse(saved["interval"]));timer.Tick+=(_,_)=>{if(DemoCheck)data.Last=Environment.TickCount64;else data.Focus();Render();};timer.Start();
            if(DemoCheck||Environment.GetCommandLineArgs().Contains("--check"))Check();
        };
        Closed+=(_,_)=>{timer.Stop();if(hot)UnregisterHotKey(new WindowInteropHelper(this).Handle,1);hud.Close();var icon=tray.Icon;tray.Dispose();icon?.Dispose();data.Dispose();};
    }
    async void Check(){
        await System.Threading.Tasks.Task.Delay(5000);
        foreach(var i in Enumerable.Range(0,pages.Length)){Page(i);UpdateLayout();}
        Page(4);
        var cpuDiagnostic=cpuHelp.Text;
        Page(0);UpdateLayout();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var combo=fields.Children.OfType<Border>().Select(x=>x.Child).OfType<DockPanel>()
            .SelectMany(x=>x.Children.OfType<ComboBox>())
            .First(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="Режим оверлея");
        var source=PresentationSource.FromVisual(combo);
        void Press(Key key)=>combo.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,key){
            RoutedEvent=Keyboard.KeyDownEvent
        });
        Press(Key.F4);
        var popup=(System.Windows.Controls.Primitives.Popup)combo.Template.FindName("PART_Popup",combo);
        if(!popup.IsOpen)throw new InvalidOperationException("Dropdown did not open.");
        var options=(FrameworkElement)popup.Child;
        options.Measure(new Size(combo.ActualWidth,double.PositiveInfinity));
        options.Arrange(new Rect(options.DesiredSize));
        var menuImage=new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)options.ActualWidth,(int)options.ActualHeight,96,96,PixelFormats.Pbgra32);
        menuImage.Render(options);
        var menuPng=new System.Windows.Media.Imaging.PngBitmapEncoder();
        menuPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(menuImage));
        using(var stream=File.Create("dropdown-check.png"))menuPng.Save(stream);
        Press(Key.Escape);
        if(combo.IsDropDownOpen)throw new InvalidOperationException("Dropdown did not close.");
        combo.SelectedIndex=1;
        if(draft["mode"]!="Строка")throw new InvalidOperationException("Dropdown did not update draft.");
        Undo(null,null);
        var original=new D(draft);
        var path=Path.GetTempFileName();
        try{
            draft["mode"]="Строка";draft["size"]="17";
            File.WriteAllText(path,JsonSerializer.Serialize(draft));
            if(Load(path).Any(kv=>draft[kv.Key]!=kv.Value))throw new InvalidDataException();
            File.WriteAllText(path,"{\"size\":\"-100\"}");
            try{Load(path);throw new Exception("Invalid profile accepted");}catch(InvalidDataException){}
        }finally{File.Delete(path);draft=original;}
        void CaptureWindow(string name){UpdateLayout();var img=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);img.Render(this);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));using(var stream=File.Create(name))png.Save(stream);}
        CaptureWindow("check.png");if(DemoCheck){Page(3);CaptureWindow("gpu-check.png");Page(4);CaptureWindow("cpu-check.png");Page(7);CaptureWindow("frame-check.png");Page(8);CaptureWindow("about-check.png");Page(0);}
        saved=new(saved);saved["on"]="1";Render();saved["mode"]="Строка";Render();
        Close();
        if(IsVisible||!tray.Visible||!timer.IsEnabled||!hud.IsVisible)throw new Exception("Tray hide failed");
        tray.ContextMenuStrip.Items[0].PerformClick();
        if(!IsVisible)throw new Exception("Tray restore failed");
        File.WriteAllText("check.log","Tray OK · "+cpuDiagnostic+" · "+data.Cpu+" "+data.Gpu+" "+data.Status+" "+data.Capture+" "+data.App+" "+frames.Length+" "+JsonSerializer.Serialize(values)+" HUD "+hud.ActualWidth+" "+hud.ActualHeight);
        tray.ContextMenuStrip.Items[2].PerformClick();
    }
    [STAThread]static void Main(){
        using var mutex=new System.Threading.Mutex(true,(DemoCheck||Environment.GetCommandLineArgs().Contains("--check"))?"DNO.FPS.Check":"DNO.FPS.Main",out var first);if(!first){
            if(!Environment.GetCommandLineArgs().Contains("--elevated-restart"))return;
            try{if(!mutex.WaitOne(TimeSpan.FromSeconds(15)))return;}
            catch(System.Threading.AbandonedMutexException){}
        }
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        app.DispatcherUnhandledException+=(_,e)=>File.WriteAllText(Path.Combine(Path.GetTempPath(),"DNO.FPS-error.log"),e.Exception.ToString());
        app.Run(new MainWindow());
    }
}






