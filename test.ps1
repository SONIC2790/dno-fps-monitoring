Add-Type -AssemblyName PresentationFramework
$win=[Windows.Window]::new()
$win.Title="DNO.FPS test"
$win.Width=240;$win.Height=150
$el=[Windows.Controls.ProgressBar]::new()
$el.IsIndeterminate=$true
$win.Content=$el
$timer=[Windows.Threading.DispatcherTimer]::new()
$timer.Interval=[timespan]::FromSeconds(7)
$timer.add_Tick({$win.Close()})
$timer.Start()
$win.ShowDialog()
