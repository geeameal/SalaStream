using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using Microsoft.Win32;

static class Host {
    public const string Url="http://127.0.0.1:8096";
    public static string? Value(string name) {
        foreach(var key in new[]{@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Jellyfin\Server",@"HKEY_LOCAL_MACHINE\SOFTWARE\Jellyfin\Server"})
            if(Registry.GetValue(key,name,null) is string path && path.Length>0) return path;
        return null;
    }
    public static string Root=>Value("InstallFolder")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Jellyfin","Server");
    public static string Data=>Value("DataFolder")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Jellyfin","Server");
    public static string Exe=>Path.Combine(Root,"jellyfin.exe");
    public static string Tray=>Path.Combine(Root,"jellyfin-windows-tray","Jellyfin.Windows.Tray.exe");
    public static bool Running(string name)=>Process.GetProcessesByName(name).Length>0;
    public static bool Listening()=>IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e=>e.Port==8096);
    public static void Open(string path)=>Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
    public static async Task Run(string file,string args,bool admin=false) {
        using var p=Process.Start(new ProcessStartInfo(file,args){UseShellExecute=admin,Verb=admin?"runas":"",CreateNoWindow=!admin,WorkingDirectory=Environment.SystemDirectory})!;
        await p.WaitForExitAsync();
        if(p.ExitCode!=0) throw new Exception(admin?"Windows could not apply the home network rule. Check your Wi-Fi is Private, or skip this step.":"Windows could not install Jellyfin. Check App Installer and your internet connection, or use the official installer.");
    }
    public static async Task Start(Action<string> status) {
        if(Listening()) return;
        if(!File.Exists(Exe) && !Running("jellyfin")) {
            if(Value("InstallFolder")!=null || Directory.Exists(Data) || Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"jellyfin")))
                throw new Exception("An earlier setup was found. Start your existing Jellyfin server or repair it first. Your files were left alone.");
            foreach(var path in new[]{Data,Root}) {
                var drive=new DriveInfo(Path.GetPathRoot(path)!);
                if(drive.AvailableFreeSpace<3L*1024*1024*1024) throw new Exception($"Free at least 3 GB on {drive.Name} before installing.");
            }
            status("Installing Jellyfin. Approve the Windows prompt if it appears.");
            var winget=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps","winget.exe");
            if(!File.Exists(winget)) throw new Exception("Windows App Installer is missing. Install Jellyfin from the official site, then try again.");
            await Run(winget,"install --id Jellyfin.Server --exact --source winget --silent --disable-interactivity --no-upgrade");
        }
        if(!Running("jellyfin") && !Running("Jellyfin.Windows.Tray") && File.Exists(Tray)) Open(Tray);
        status("Waiting for Jellyfin. If the tray icon is already present, right-click it and choose Start Jellyfin.");
        for(int i=0;i<60&&!Listening();i++) await Task.Delay(1000);
        if(!Listening()) throw new Exception("Jellyfin is offline. Use Start Jellyfin in the Windows tray and check free space on the data drive. Then retry.");
    }
    public static bool Private(byte[] b)=>b.Length==4 && (b[0]==10 || b[0]==192 && b[1]==168 || b[0]==172 && b[1]>=16 && b[1]<=31);
    public static string Addresses()=>string.Join("\n",NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up && (n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType==NetworkInterfaceType.Ethernet))
        .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Where(a=>Private(a.Address.GetAddressBytes())).Select(a=>$"{n.Name}   http://{a.Address}:8096")));
    public static string Shell=>Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
    public static async Task Verify() {
        const string cmd=@"$ErrorActionPreference='Stop'; $ids=@(Get-NetTCPConnection -State Listen -LocalPort 8096 | Select-Object -ExpandProperty OwningProcess -Unique); if($ids.Count -ne 1){exit 1}; (Get-Process -Id $ids[0]).Path";
        if(!File.Exists(Exe)) throw new Exception("Start a registered Windows installation of Jellyfin to continue.");
        using var p=Process.Start(new ProcessStartInfo(Shell,"-NoProfile -NonInteractive -Command \""+cmd+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})!;
        var path=(await p.StandardOutput.ReadToEndAsync()).Trim();
        await p.WaitForExitAsync();
        if(p.ExitCode!=0 || !string.Equals(path,Exe,StringComparison.OrdinalIgnoreCase))
            throw new Exception("Could not verify Jellyfin on port 8096. Start the installed server under your Windows account and retry.");
    }
    public static Task Firewall() {
        const string cmd=@"$ErrorActionPreference='Stop'; if (!(Get-NetConnectionProfile | Where-Object NetworkCategory -eq Private)){exit 1}; $exe=(Get-Process jellyfin | Select-Object -First 1).Path; if(!$exe){exit 1}; if(!(Get-NetFirewallRule -Name SalaStreamHome8096 -ErrorAction SilentlyContinue)){New-NetFirewallRule -Name SalaStreamHome8096 -DisplayName 'SalaStream home TV' -Profile Private -Protocol TCP -LocalPort 8096 -RemoteAddress LocalSubnet -Direction Inbound -Action Allow -Program $exe}";
        return Run(Shell,"-NoProfile -NonInteractive -Command \""+cmd+"\"",true);
    }
    public static void Auto() {
        if(!File.Exists(Tray)) throw new Exception("Jellyfin tray app missing. Check your installation.");
        var startup=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        if(Directory.GetFiles(startup,"*Jellyfin*.lnk").Length>0) return;
        using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if(key.GetValueNames().Any(k=>key.GetValue(k)?.ToString()?.Contains("Jellyfin.Windows.Tray.exe",StringComparison.OrdinalIgnoreCase)==true)) return;
        key.SetValue("SalaStream Jellyfin","\""+Tray+"\"");
    }
}
