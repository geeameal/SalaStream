using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

sealed class Cinema:Window {
    [STAThread] public static int Main(string[] args) {
        if(args.Contains("--check")) {
            try { new Cinema(); Task.Run(Checks.Test).GetAwaiter().GetResult(); return 0; }
            catch(Exception e) {File.WriteAllText("check-error.txt",e.ToString());return 1;}
        }
        return new Application().Run(new Cinema());
    }
    readonly Server api=new();
    readonly StackPanel page=new();
    readonly TextBlock message=new(){TextWrapping=TextWrapping.Wrap,FontSize=15};
    readonly ProgressBar bar=new(){Height=4,Maximum=4};
    readonly ScrollViewer scroller=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    string user="";
    static Brush Ink(string color)=>(Brush)new BrushConverter().ConvertFromString("#"+color)!;
    public Cinema() {
        Title="SalaStream  /  Home cinema"; Width=640; Height=760; MinWidth=420; MinHeight=420;
        MaxHeight=SystemParameters.WorkArea.Height;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Ink("101928"); Foreground=Brushes.White; FontFamily=new FontFamily("Segoe UI");
        var root=new DockPanel{Margin=new Thickness(32,22,32,22)};
        Content=root;
        var brand=new TextBlock{Text="▶   SalaStream     /     HOME CINEMA",FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=Ink("71E3CC"),Margin=new Thickness(0,0,0,18)};
        DockPanel.SetDock(brand,Dock.Top);root.Children.Add(brand);
        DockPanel.SetDock(bar,Dock.Top);bar.Foreground=Ink("71E3CC");root.Children.Add(bar);
        DockPanel.SetDock(message,Dock.Bottom);message.Margin=new Thickness(0,12,0,0);root.Children.Add(message);
        scroller.Content=page;root.Children.Add(scroller);
        Welcome();
        Loaded+=async (_,_)=>await CheckUpdate(false);
    }
    bool checking,required;
    async Task CheckUpdate(bool manual){
        if(checking){Say("An update check is already running.");return;}
        checking=true;
        try{
            var update=await Updates.Find();
            if(!IsVisible)return;
            if(update==null){
                if(manual)Say("SalaStream is up to date.");
                return;
            }
            while(!manual && !page.IsEnabled && IsVisible)await Task.Delay(250);
            if(!IsVisible)return;
            required=update.Required;
            string prompt=required?"This update is required to continue using SalaStream.":"A new version is available.";
            if(MessageBox.Show(this,prompt+" Install "+update.Tag+" now? SalaStream will close. Jellyfin will keep running.","SalaStream update",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){
                if(required)Close();
                return;
            }
            manual=true;
            page.IsEnabled=false;
            bar.IsIndeterminate=true;
            Say("Downloading and checking the installer…");
            await update.Install();
            Close();
        }catch{
            if(manual && IsVisible){
                if(required){
                    MessageBox.Show(this,"The required update failed. Reopen SalaStream to retry. Jellyfin is unchanged.");
                    Close();
                }else Say("Update unavailable. Check your connection and try again. No changes made.",true);
            }
        }finally{
            checking=false;
            if(manual){page.IsEnabled=true;bar.IsIndeterminate=false;}
        }
    }
    void UpdateButton()=>ButtonFor("Check for updates",()=>CheckUpdate(true));
    void Say(string s,bool error=false){message.Text=s;message.Foreground=Ink(error?"FFB38D":"85E6D6");}
    void Text(string s,double size=16) {
        page.Children.Add(new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=size>=22?Brushes.White:Ink("C9D6E7"),Margin=new Thickness(0,10,0,4)});
    }
    void Screen(int step,string title) {
        page.Children.Clear();Say("");scroller.ScrollToTop();bar.Value=step;
        Text(step==0?"MY HOME CINEMA":$"STEP {step} OF 4",13); Text(title,30);
    }
    T Field<T>(string title,T box) where T:Control {
        Text(title,14); box.FontSize=17;box.Padding=new Thickness(9);box.MinHeight=38;
        page.Children.Add(box);return box;
    }
    void ButtonFor(string title,Func<Task> fn,bool primary=false) {
        var btn=new Button{Content=title,Background=Ink(primary?"71E3CC":"273954"),Foreground=primary?Ink("101928"):Brushes.White,FontSize=16,FontWeight=FontWeights.SemiBold,Padding=new Thickness(6,10,6,10),BorderThickness=new Thickness(0),Margin=new Thickness(0,10,0,0)};
        btn.Click+=async (_,_)=>{
            page.IsEnabled=false;bar.IsIndeterminate=true;Say("Working…");
            try {await fn();if(message.Text=="Working…") Say("");}
            catch(Exception e){Say(e.Message,true);}
            finally{page.IsEnabled=true;bar.IsIndeterminate=false;}
        };
        page.Children.Add(btn);
    }
    void Link(string title,Action action)=>ButtonFor(title,()=>{action();return Task.CompletedTask;});
    void Welcome() {
        Screen(1,"Can your TV install Jellyfin?");
        Text("Find Jellyfin in your TV’s app store and install it. Connect your TV and this PC to the same home Wi-Fi.");
        Text("Already set up? We’ll find your server. For a new PC, we’ll download Jellyfin using Windows Package Manager. Review any Windows prompts.");
        ButtonFor("Connect to Jellyfin or install it",async ()=>{
            await Host.Start(s=>Say(s));await Host.Verify();await api.Info();Account();
        },true);
        Link("Check compatible TV apps",()=>Host.Open("https://jellyfin.org/clients/"));
        Link("Get Jellyfin manually",()=>Host.Open("https://jellyfin.org/downloads/windows"));
        Text("No compatible TV app? You can still watch in a browser on a phone or computer. Set up before an outage and keep this PC awake.",14);
        UpdateButton();
        Text($"By Jay Amiel Ajoc   ·   {Updates.Current.ToString(3)} alpha   ·   Powered by Jellyfin",13);
    }
    void Account() {
        bool create=!api.Ready;
        Screen(2,create?"Create your account":"Welcome back");
        Text(create?"You’ll manage this new server. Finish setup on a trusted home network.":"Use your existing Jellyfin administrator account. Your libraries will stay in place.");
        var name=Field("Username",new TextBox{Text=user});
        var pass=Field("Password",new PasswordBox());
        var again=create?Field("Confirm password",new PasswordBox()):null;
        var auto=new CheckBox{Content="Start Jellyfin when I sign in to Windows",IsChecked=create,Foreground=Brushes.White,Margin=new Thickness(0,14,0,6)};
        page.Children.Add(auto);
        ButtonFor(create?"Create account":"Sign in",async ()=>{
            user=name.Text.Trim();
            if(user.Length==0 || pass.Password.Length==0)throw new Exception("Enter your username and password.");
            if(create && (pass.Password.Length<8 || pass.Password!=again!.Password))throw new Exception("Use at least eight characters and enter the same password twice.");
            await Host.Verify();
            try {await api.Login(user,pass.Password,create);}
            catch {if(create && api.Ready) Account();throw;}
            pass.Clear();again?.Clear();
            if(create) Folders(true); else Home();
            if(auto.IsChecked==true) Host.Auto();
        },true);
        Link("Open Jellyfin for setup or password recovery",()=>Host.Open(Host.Url+"/web/"));
        Link("Back",Welcome);
    }
    void Folders(bool first) {
        Screen(3,"Where are your movies?");
        Text("Choose a folder on this PC or a connected drive. Anyone with access to this library can see its contents. Files stay where they are.");
        var labels=new[]{"Movies","TV Shows","Music","Home videos and photos","Music videos"};
        var types=new[]{"movies","tvshows","music","homevideos","musicvideos"};
        var kind=Field("What’s in this folder?",new ComboBox{ItemsSource=labels,SelectedIndex=0});
        var name=Field("Library name",new TextBox{Text="Movies"});
        kind.SelectionChanged+=(_,_)=>name.Text=labels[kind.SelectedIndex];
        var path=Field("Selected folder",new TextBox{IsReadOnly=true});
        Link("Browse folders…",()=>{var dlg=new OpenFolderDialog();if(dlg.ShowDialog(this)==true)path.Text=dlg.FolderName;});
        Text("Using an existing library name adds this folder to that library.",14);
        ButtonFor("Add folder and scan",async ()=>{
            var notes=await api.Add(path.Text,name.Text.Trim(),types[kind.SelectedIndex]);
            if(first) Pair(); else Home();Say(notes);
        },true);
        Link(first?"Choose later":"Cancel",()=>{if(first)Pair();else Home();});
    }
    void Pair() {
        Screen(4,"Connect your TV");
        Text("Open Jellyfin on your TV. Select this PC or enter the address matching your home network.");
        string urls=Host.Addresses();
        Text(urls.Length>0?urls:"No home address found. Check your Wi-Fi.",22);
        Text("On your TV choose Add account → Use Quick Connect. Enter the code here only for a TV you trust. This signs it in as "+user+", including administrator access.");
        var code=Field("Six-digit TV code",new TextBox{MaxLength=6});
        ButtonFor("Authorize my TV",async ()=>{await api.Pair(code.Text); Home();Say("TV authorized. Open your library on the TV.");},true);
        Link("Open Jellyfin to create a separate family account",()=>Host.Open(Host.Url+"/web/"));
        ButtonFor("TV can’t connect? Allow home network access",async ()=>{
            if(MessageBox.Show("Allow nearby devices on private networks to contact Jellyfin on TCP 8096? Windows will ask for approval.","Home network",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            await Host.Verify();await Host.Firewall();Say("Try connecting again. Both devices should be on your home Wi-Fi.");
        });
        Link("Finish without pairing",Home);
    }
    void Home() {
        Screen(0,"Movie night, ready to go");
        Text("Signed in as "+user+"   ·   Jellyfin "+api.Version);
        Text(Host.Addresses());
        ButtonFor("Open my library",()=>{Host.Open(Host.Url+"/web/");return Task.CompletedTask;},true);
        Link("Add a media folder",()=>Folders(false));
        Link("Connect a TV or fix a connection",Pair);
        ButtonFor("Check server and folders",async ()=>{
            await api.Info();var libraries=await api.Libraries();
            var paths=libraries.SelectMany(x=>x?["Locations"]?.AsArray().Select(y=>y!.ToString())??Array.Empty<string>()).ToList();
            Say($"Server online. {libraries.Count} libraries. {paths.Count(x=>!Directory.Exists(x))} folders unavailable. Check external drives if needed.");
        });
        Link("Enable startup at Windows sign-in",()=>{Host.Auto();Say("Jellyfin startup configured. Test after your next sign-in.");});
        UpdateButton();
        ButtonFor("Sign out of SalaStream",async ()=>{try{await api.Logout();}finally{Welcome();}});
        Text("You can close SalaStream. Keep Jellyfin running in the Windows tray and your media drive connected.",14);
    }
}
