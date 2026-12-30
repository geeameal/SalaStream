using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

sealed class Server {
    readonly HttpClient http;
    readonly string identity="MediaBrowser Client=\"SalaStream\", Device=\"Windows\", DeviceId=\""+Guid.NewGuid().ToString("N")+"\", Version=\"0.1.0\"";
    string? token;
    public string Version="";
    public bool Ready;
    public Server(HttpMessageHandler? handler=null) {
        http=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){BaseAddress=new Uri(Host.Url),Timeout=TimeSpan.FromSeconds(25)};
    }
    async Task<JsonNode?> Call(string route, object? body=null) {
        using var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,route);
        req.Headers.Add("Authorization",identity+(token==null?"":", Token=\""+token+"\""));
        if(body!=null) req.Content=JsonContent.Create(body,options:new System.Text.Json.JsonSerializerOptions());
        using var result=await http.SendAsync(req);
        if(!result.IsSuccessStatusCode) throw new Exception(result.StatusCode switch {
            HttpStatusCode.Unauthorized=>"Please check your username and password. Reopen setup if your session expired.",
            HttpStatusCode.Forbidden=>"This step needs a Jellyfin administrator. Sign in with the account that manages your library.",
            _=>$"Jellyfin could not complete {route.Split('?')[0]} ({(int)result.StatusCode}). Open Jellyfin to finish the step or retry."
        });
        var text=await result.Content.ReadAsStringAsync();
        return string.IsNullOrWhiteSpace(text)?null:JsonNode.Parse(text);
    }
    public async Task Info() {
        var s=await Call("System/Info/Public");
        if(s?["ProductName"]?.ToString().Contains("Jellyfin")!=true || s["StartupWizardCompleted"]==null) throw new Exception("This server did not identify itself as Jellyfin.");
        Version=s["Version"]!.ToString();
        Ready=s["StartupWizardCompleted"]!.GetValue<bool>();
    }
    public async Task Login(string name,string pw,bool create) {
        await Info();
        if(create && !Ready) {
            await Call("Startup/Configuration",new {UICulture="en-US",MetadataCountryCode="US",PreferredMetadataLanguage="en"});
            await Call("Startup/User");
            await Call("Startup/User",new {Name=name,Password=pw});
            await Call("Startup/RemoteAccess",new {EnableRemoteAccess=false,EnableAutomaticPortMapping=false});
            await Call("Startup/Complete",new {});
            Ready=true;
        }
        var s=await Call("Users/AuthenticateByName",new {Username=name,Pw=pw});
        token=s?["AccessToken"]?.ToString()??throw new Exception("Sign in again to continue.");
        if(s["User"]?["Policy"]?["IsAdministrator"]?.GetValue<bool>()!=true) throw new Exception("Use your Jellyfin administrator account to manage folders.");
    }
    public static string Canon(string p)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
    public async Task<JsonArray> Libraries()=> (await Call("Library/VirtualFolders"))!.AsArray();
    public async Task<string> Add(string folder,string name,string type) {
        if(!Directory.Exists(folder)||name.Length==0) throw new Exception("Choose a connected folder and give the library a name.");
        var libs=await Libraries();
        var same=libs.FirstOrDefault(x=>string.Equals(x?["Name"]?.ToString(),name,StringComparison.OrdinalIgnoreCase));
        foreach(var lib in libs)
            foreach(var path in lib?["Locations"]?.AsArray()??new JsonArray())
                if(string.Equals(Canon(path!.ToString()),Canon(folder),StringComparison.OrdinalIgnoreCase))
                    return "Already shared in "+lib!["Name"]+".";
        var q="?name="+Uri.EscapeDataString(name)+"&refreshLibrary=true";
        if(same!=null) {
            if(!string.Equals(same["CollectionType"]?.ToString(),type,StringComparison.OrdinalIgnoreCase)) throw new Exception("That library uses another media type. Choose another name.");
            await Call("Library/VirtualFolders/Paths",new {Name=same["Name"]!.ToString(),Path=folder,PathInfo=new {Path=folder},RefreshLibrary=true});
        } else {
            await Call("Library/VirtualFolders"+q+"&collectionType="+type,new {LibraryOptions=new {EnableRealtimeMonitor=true,PathInfos=new[]{new {Path=folder}}}});
        }
        return "Folder added. Your TV library may take a few minutes to refresh.";
    }
    public async Task Pair(string code) {
        if(code.Length!=6 || !code.All(char.IsAsciiDigit)) throw new Exception("Enter the six digits shown on your TV.");
        if((await Call("QuickConnect/Authorize?code="+code,new {}))?.GetValue<bool>()!=true) throw new Exception("Request a fresh code on your TV and try again.");
    }
    public async Task Logout() {
        if(token!=null) { try {await Call("Sessions/Logout",new {});} finally {token=null;} }
    }
}
