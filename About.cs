using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class MainWindow
{
    FrameworkElement BuildAbout()
    {
        const string website = "https://dno-it.ru";
        var root = new DockPanel { Margin = new Thickness(22,16,22,18) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,12,0,0) };
        DockPanel.SetDock(buttons,Dock.Bottom);
        void Open(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch(Exception e) { MessageBox.Show(this,e.Message,"DNO.FPS",MessageBoxButton.OK,MessageBoxImage.Warning); }
        }
        void AddButton(string label, Action callback)
        {
            var button = new Button { Content = label, Padding = new Thickness(12,0,12,0), Margin = new Thickness(0,0,8,0), Height = 32 };
            button.Click += (_,_) => callback();
            buttons.Children.Add(button);
        }
        AddButton("Открыть сайт",()=>Open(website));
        AddButton("Лицензии",()=>{
            var folder=Path.Combine(AppContext.BaseDirectory,"licenses");
            var file=Path.Combine(AppContext.BaseDirectory,"LICENSE.txt");
            if(Directory.Exists(folder)) Open(folder);
            else if(File.Exists(file)) Open(file);
            else MessageBox.Show(this,"Лицензионные документы отсутствуют в этой папке.","DNO.FPS");
        });
        root.Children.Add(buttons);
        var scroll=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        var content=new StackPanel();
        scroll.Content=content;root.Children.Add(scroll);
        var title=T("Информация о программе","#E6E9ED",16,true);
        title.Margin=new Thickness(0,0,0,20);content.Children.Add(title);
        var header=new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Image Picture(string asset,double size)=>new Image { Source=new BitmapImage(new Uri("pack://application:,,,/assets/"+asset)), Width=size, Height=size, Stretch=Stretch.Uniform, VerticalAlignment=VerticalAlignment.Top };
        var icon=Picture("DNO.FPS.png",64);icon.Margin=new Thickness(0,1,16,0);header.Children.Add(icon);
        var brand=new StackPanel();Grid.SetColumn(brand,1);
        brand.Children.Add(T("DNO.FPS","#E6E9ED",24,true));
        var version=T("Версия "+typeof(MainWindow).Assembly.GetName().Version!.ToString(3),"#3A9BF5",13,true);
        version.Margin=new Thickness(0,5,0,7);brand.Children.Add(version);
        brand.Children.Add(T("Разработчик: DNO-iT"));
        var site=new TextBlock { Margin=new Thickness(0,6,0,0) };
        var link=new Hyperlink(new Run(website)) { Foreground=B("#3A9BF5"), Cursor=System.Windows.Input.Cursors.Hand };
        link.Click+=(_,_)=>Open(website);site.Inlines.Add(link);brand.Children.Add(site);header.Children.Add(brand);
        var mascot=Picture("dno_logo.png",110);Grid.SetColumn(mascot,2);mascot.Margin=new Thickness(12,0,0,0);header.Children.Add(mascot);
        content.Children.Add(header);
        content.Children.Add(new Border { Height=1, Background=B("#3A4049"), Margin=new Thickness(0,16,0,16) });
        var rows=new Grid();rows.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(154)});rows.ColumnDefinitions.Add(new ColumnDefinition());
        void AddRow(string label,string value)
        {
            int row=rows.RowDefinitions.Count;rows.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var labelText=T(label,"#8B939E");labelText.TextWrapping=TextWrapping.Wrap;labelText.VerticalAlignment=VerticalAlignment.Top;labelText.Margin=new Thickness(0,0,12,9);
            var valueText=T(value);valueText.TextWrapping=TextWrapping.Wrap;valueText.TextTrimming=TextTrimming.None;valueText.VerticalAlignment=VerticalAlignment.Top;valueText.Margin=new Thickness(0,0,8,9);
            Grid.SetRow(labelText,row);Grid.SetRow(valueText,row);Grid.SetColumn(valueText,1);rows.Children.Add(labelText);rows.Children.Add(valueText);
        }
        AddRow("Назначение","Мониторинг FPS, времени кадра и показателей оборудования; настраиваемый экранный оверлей.");
        AddRow("Язык интерфейса","Русский");
        AddRow("Платформа","Windows 10/11 · "+RuntimeInformation.ProcessArchitecture);
        AddRow("Язык разработки","C# / "+RuntimeInformation.FrameworkDescription+" · WPF");
        AddRow("Библиотеки","Intel PresentMon 2.6.1 · LibreHardwareMonitor 0.9.6\nBlackSharp.Core 1.0.7 · DiskInfoToolkit 1.1.2 · RAMSPDToolkit-NDD 1.4.2\nHidSharp 2.6.4 · Mono.Posix.NETStandard 1.0.0 · PawnIO.Modules 0.2.2");
        AddRow("Модули программы","FPS и статистика времени кадра, CPU/GPU, память, датчики, горячие клавиши, трей, настройки и профили оверлея. Драйвер PawnIO для дополнительных датчиков устанавливается отдельно и не входит в комплект.");
        AddRow("Лицензия","Freeware + restricted Source Available (No Derivatives). Бесплатное использование; сторонние компоненты сохраняют свои лицензии.");
        AddRow("Конфиденциальность","Данные мониторинга обрабатываются локально, без отправки в облако.");
        content.Children.Add(rows);
        return root;
    }
}
