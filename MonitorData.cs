using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Management;
using LibreHardwareMonitor.Hardware;

class MonitorData : IDisposable {
    public volatile Dictionary<string,double> Values=new();
    public string Cpu="CPU",Gpu="GPU",Status="Подключение датчиков…",Capture="Ожидание кадров",App="—",Api="—";
    public readonly List<double> Frames=new();
    public double Latency=double.NaN;
    public long Last;
    public int Stutters;
    int target;
    volatile bool stop;
    Task sensors;
    Process pm;
    readonly string session="DNO.FPS."+Environment.ProcessId;
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
    public void Focus(){
        GetWindowThreadProcessId(GetForegroundWindow(),out var id);
        if(Environment.GetCommandLineArgs().Contains("--check")&&int.TryParse(Environment.GetCommandLineArgs().Last(),out var checkId))id=checkId;
        if(id<=0||id==Environment.ProcessId||id==target)return;
        try{
            using var p=Process.GetProcessById(id);
            var name=p.ProcessName;
            if(name is "explorer" or "ShellExperienceHost" or "StartMenuExperienceHost")return;
            lock(Frames){target=id; App=name+".exe"; Frames.Clear(); Last=0; Stutters=0; Api="—"; Latency=double.NaN;}
        }catch{}
    }
    ProcessStartInfo Info(string options)=>new(Path.Combine(AppContext.BaseDirectory,"PresentMon.exe"),"--session_name "+session+" "+options){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    public void Start(){
        sensors=Task.Run(Poll);
        try{
            pm=Process.Start(Info("--output_stdout --v1_metrics --no_console_stats --no_track_input --no_track_gpu"));
            pm.BeginErrorReadLine();
            Task.Run(()=>{
                try{while(pm.StandardOutput.ReadLine() is string line)Read(line);}catch(IOException){}
                Capture="Захват остановлен · проверьте права";
            });
        }catch{Capture="PresentMon недоступен";}
    }
    int pid=-1,ms,delay,api;
    public void Read(string line){
        var a=line.Split(',');
        if(line.StartsWith("Application,")){
            pid=Array.IndexOf(a,"ProcessID"); ms=Array.IndexOf(a,"msBetweenPresents");
            delay=Array.IndexOf(a,"msUntilDisplayed"); api=Array.IndexOf(a,"Runtime");return;
        }
        if(pid<0||ms<0||a.Length<=Math.Max(pid,ms)||!int.TryParse(a[pid],out var id)||id!=target||id==0)return;
        if(!double.TryParse(a[ms],CultureInfo.InvariantCulture,out double t)||!(t>0&&t<60000))return;
        lock(Frames){
            if(id!=target)return;
            if(Environment.TickCount64-Last>2500)Frames.Clear();
            if(t>50&&Frames.Count>=30&&t>Frames.TakeLast(30).Average()*2)Stutters++;
            Frames.Add(t);if(Frames.Count>3000)Frames.RemoveRange(0,250);
            if(api>=0&&api<a.Length)Api=a[api];
            if(delay>=0&&delay<a.Length&&double.TryParse(a[delay],CultureInfo.InvariantCulture,out var d)&&d>0)Latency=d;
            Last=Environment.TickCount64;Capture="Захват кадров";
        }
    }
    static Dictionary<string,double> ReadWindowsClocks(ManagementObjectSearcher query){
        var result=new Dictionary<string,double>();
        try{
            using var samples=query.Get();
            foreach(ManagementObject sample in samples){
                using(sample){
                    var name=sample["Name"] as string;
                    var indexes=name?.Split(',');
                    if(indexes?.Length!=2||!int.TryParse(indexes[0],out var group)||!int.TryParse(indexes[1],out var cpu))continue;
                    var nominal=Convert.ToDouble(sample["ProcessorFrequency"]);
                    var performance=Convert.ToDouble(sample["PercentProcessorPerformance"]);
                    if(nominal<=0||performance<=0)continue;
                    var index=group*64+cpu;
                    result["winfreq"+index]=nominal*performance/100;
                    result["winnominal"+index]=nominal;
                }
            }
        }catch(ManagementException e){Debug.WriteLine(e);}
        return result;
    }
    public static bool Elevated {
        get {
            using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus {
        public uint Size;
        public uint Load;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    static void ReadPhysicalMemory(Dictionary<string,double> values){
        var status=new MemoryStatus{Size=(uint)Marshal.SizeOf<MemoryStatus>()};
        if(!GlobalMemoryStatusEx(ref status)||status.TotalPhysical==0||status.AvailablePhysical>status.TotalPhysical)return;

        const double bytesPerGiB=1024d*1024*1024;
        var used=status.TotalPhysical-status.AvailablePhysical;
        values["ra"]=status.TotalPhysical/bytesPerGiB;
        values["ru"]=used/bytesPerGiB;
        values["rl"]=100d*used/status.TotalPhysical;
    }

    void Poll(){
        var pc=new Computer{IsCpuEnabled=true,IsGpuEnabled=true};
        try{
            pc.Open();
            var speed=0;
            try{using var q=new ManagementObjectSearcher("SELECT ConfiguredClockSpeed FROM Win32_PhysicalMemory");foreach(var m in q.Get())speed=Convert.ToInt32(m["ConfiguredClockSpeed"]);}catch{}
            using var clockQuery=new ManagementObjectSearcher("SELECT Name, ProcessorFrequency, PercentProcessorPerformance FROM Win32_PerfFormattedData_Counters_ProcessorInformation");
            var windowsClocks=new Dictionary<string,double>();
            long nextClockRead=0;
            while(!stop){
                var v=new Dictionary<string,double>();
                ReadPhysicalMemory(v);
                if(speed>0)v["rs"]=speed;
                foreach(var h in pc.Hardware){
                    try{
                        h.Update();
                        var s=h.Sensors.Where(x=>x.Value.HasValue).ToArray();
                        void Put(string k,string type,params string[] names){
                            foreach(var n in names){
                                var x=s.FirstOrDefault(x=>x.SensorType.ToString()==type&&x.Name.Contains(n,StringComparison.OrdinalIgnoreCase));
                                if(x!=null){v[k]=x.Value.Value;break;}
                            }
                        }
                        if(h.HardwareType==HardwareType.Cpu){
                            Cpu=h.Name;Put("cl","Load","CPU Total");Put("ct","Temperature","Package","Tctl","Core Average","Core Max","Core #1");
                            Put("cp","Power","Package","Cores");Put("cc","Clock","Core #1","Core #0","Core");if(v.GetValueOrDefault("cc")<=0)v.Remove("cc");
                            Put("ce","Clock","Effective");
                            foreach(var x in s.Where(x=>x.SensorType==SensorType.Load&&x.Name.Contains("Core #")))v["core"+x.Index]=x.Value.Value;
                            foreach(var x in s.Where(x=>x.SensorType==SensorType.Clock&&x.Value>0&&x.Name.Contains("Core #")&&!x.Name.Contains("Effective")))v["freq"+x.Index]=x.Value.Value;
                            foreach(var x in s.Where(x=>x.SensorType==SensorType.Temperature&&x.Name.Contains("CCD")))v["ccd"+x.Index]=x.Value.Value;
                        }else if(h.HardwareType.ToString().StartsWith("Gpu")&&(!v.ContainsKey("gl")||h.HardwareType==HardwareType.GpuNvidia)){
                            foreach(var k in v.Keys.Where(k=>k.StartsWith("g")).ToArray())v.Remove(k);
                            Gpu=h.Name;Put("gl","Load","GPU Core","D3D 3D","GPU 3D");Put("gt","Temperature","Core","GPU Temperature");
                            Put("gc","Clock","Core","Graphics");Put("gm","Clock","Memory");Put("gp","Power","Package","Board","GPU");
                            Put("gv","Voltage","Core","GPU");Put("gf","Fan","Fan");Put("gx","Control","Fan");
                            Put("gh","Temperature","Hot Spot","Hotspot");Put("gj","Temperature","Memory");
                            Put("gu","SmallData","Memory Used","Dedicated Memory Used");Put("ga","SmallData","Memory Total","Dedicated Memory Total");
                        }
                    }catch(Exception e){Debug.WriteLine(e);}
                }
                if(v.GetValueOrDefault("cp")<=0)v.Remove("cp");
                if(!v.ContainsKey("cc")||!v.Keys.Any(k=>k.StartsWith("freq"))){
                    var now=Environment.TickCount64;
                    if(now>=nextClockRead){
                        windowsClocks=ReadWindowsClocks(clockQuery);
                        nextClockRead=now+1000;
                    }
                    foreach(var reading in windowsClocks)v[reading.Key]=reading.Value;
                    var clocks=windowsClocks.Where(x=>x.Key.StartsWith("winfreq")).Select(x=>x.Value).ToArray();
                    if(!v.ContainsKey("cc")&&clocks.Length>0)v["ccestimate"]=clocks.Average();
                }
                Values=v;Status=v.Count==0?"Датчики недоступны":"Датчики подключены";
                for(int i=0;i<5&&!stop;i++)Thread.Sleep(100);
            }
        }catch(Exception e){Status="Ошибка датчиков · "+e.GetType().Name;}
        finally{pc.Close();}
    }
    public void Dispose(){
        stop=true;
        try{if(pm!=null&&!pm.HasExited){
            using var end=Process.Start(Info("--terminate_existing_session"));end.WaitForExit(1500);
            if(!pm.WaitForExit(1200))pm.Kill();
        }}catch{}
        sensors?.Wait(1800);
    }
}



