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
