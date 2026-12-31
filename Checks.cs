using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
sealed class Checks:HttpMessageHandler {
    bool ready;
    bool scan;
    readonly List<string> calls=new();
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,CancellationToken c) {
        var path=m.RequestUri!.AbsolutePath;
        calls.Add(path);
        if(path.StartsWith("/Library/VirtualFolders") && m.Method==HttpMethod.Post)
            scan=m.RequestUri.Query.Contains("refreshLibrary=true");
        string json=path switch {
            "/System/Info/Public"=>"{\"ProductName\":\"Jellyfin Server\",\"Version\":\"test\",\"StartupWizardCompleted\":"+(ready?"true":"false")+"}",
            "/Users/AuthenticateByName"=>"""{ "AccessToken":"fake","User":{"Policy":{"IsAdministrator":true}} }""",
            "/Library/VirtualFolders" when m.Method==HttpMethod.Get=>System.Text.Json.JsonSerializer.Serialize(new[]{new{Name="Movies",CollectionType="movies",Locations=new[]{Path.GetTempPath()}}}),
            "/QuickConnect/Authorize"=>"true",
            _=>""
        };
        if(path=="/Startup/Complete") ready=true;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json)});
    }
    public static async Task Test() {
        string tag="v0.3.0-alpha";
        var bytes=new byte[]{1,2,3};
        string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        var feed=System.Text.Json.JsonSerializer.Serialize(new[]{new{draft=false,tag_name=tag,body="Minimum-Version: 0.2.1",
            assets=new[]{new{name="SalaStream-Setup.exe",browser_download_url=Updates.Url(tag),digest="sha256:"+hash}}}});
        var next=Updates.Select(feed,new Version(0,2,0,0));
        if(next==null || !next.Required || !next.Matches(new MemoryStream(bytes)) || next.Matches(new MemoryStream(new byte[]{4}))
           || Updates.Select(feed,new Version(0,2,1))?.Required!=false || Updates.Select(feed,new Version(0,3,0,0))!=null
           || Updates.Select(feed,new Version(0,4,0))!=null)throw new Exception("Release policy");
        foreach(var bad in new[]{feed.Replace("geeameal","other"),feed.Replace(hash,"invalid")}){
            try{Updates.Select(bad,new Version(0,2,0));throw new Exception("Invalid release accepted");}
            catch(InvalidDataException){}
        }
        if(!Host.Private(new byte[]{192,168,1,1})||Host.Private(new byte[]{8,8,8,8})) throw new Exception("Address classification");
        var mock=new Checks();var client=new Server(mock);
        await client.Login("test","test-only",true);
        if(!mock.ready)throw new Exception("Wizard did not finish");
        mock.calls.Clear();
        await client.Login("test","test-only",true);
        if(mock.calls.Any(x=>x.StartsWith("/Startup")))throw new Exception("Existing account changed");
        var status=await client.Add(Path.GetTempPath(),"Movies","movies");
        if(!status.StartsWith("Already")||mock.calls.Count(x=>x=="/Library/VirtualFolders")!=1)throw new Exception("Duplicate folder");
        await client.Add(Environment.SystemDirectory,"Movies","movies");
        if(!mock.scan || !mock.calls.Contains("/Library/VirtualFolders/Paths")) throw new Exception("Folder scan");
        mock.scan=false;
        await client.Add(Environment.SystemDirectory,"Test","movies");
        if(!mock.scan) throw new Exception("New library scan");
        await client.Pair("123456");
    }
}
