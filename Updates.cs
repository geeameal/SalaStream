using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

sealed record Updates(string Tag, string Digest, bool Required) {
    const string Repo="geeameal/SalaStream";
    const string Asset="SalaStream-Setup.exe";
    static readonly HttpClient Http=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        MaxResponseContentBufferSize=4*1024*1024
    };
    static Updates(){Http.DefaultRequestHeaders.UserAgent.ParseAdd("SalaStream/Windows");}
    public static readonly Version Current=typeof(Updates).Assembly.GetName().Version!;
    public static string Url(string tag)=> $"https://github.com/{Repo}/releases/download/{tag}/{Asset}";

    internal static Updates? Select(string data,Version installed){
        Updates? result=null;
        var best=installed;
        foreach(var r in JsonNode.Parse(data)!.AsArray()){
            if(r?["draft"]?.GetValue<bool>()!=false)continue;
            string tag=r["tag_name"]!.ToString();
            if(!tag.StartsWith('v') || !Version.TryParse(tag[1..].Split('-')[0],out var v)
                || v.Build<0 || v.Revision>=0 || (tag!="v"+v && tag!="v"+v+"-alpha") || v<=best)continue;
            var asset=r["assets"]!.AsArray().FirstOrDefault(a=>a?["name"]?.ToString()==Asset);
            string digest=asset?["digest"]?.ToString()??"";
            if(asset?["browser_download_url"]?.ToString()!=Url(tag) || !digest.StartsWith("sha256:",StringComparison.Ordinal)
                || digest.Length!=71 || !digest.Skip(7).All(Uri.IsHexDigit))
                throw new InvalidDataException("The release could not be verified.");
            bool required=false;
            foreach(var line in (r["body"]?.ToString()??"").Split('\n')){
                const string key="Minimum-Version:";
                if(line.StartsWith(key,StringComparison.Ordinal) && Version.TryParse(line[key.Length..].Trim(),out var min)
                   && min<=v && installed<min)required=true;
            }
            best=v;
            result=new(tag,digest[7..],required);
        }
        return result;
    }
    public static async Task<Updates?> Find(){
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var json=await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases?per_page=30",timeout.Token);
        return Select(json,Current);
    }
    internal bool Matches(Stream s)=>Convert.ToHexString(SHA256.HashData(s)).Equals(Digest,StringComparison.OrdinalIgnoreCase);
    public async Task Install(){
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        var ct=timeout.Token;
        using var redirect=await Http.GetAsync(Url(Tag),HttpCompletionOption.ResponseHeadersRead,ct);
        var uri=redirect.Headers.Location;
        if((int)redirect.StatusCode!=302 || uri==null || !uri.IsAbsoluteUri || uri.Scheme!="https" ||
            uri.Host!="release-assets.githubusercontent.com")throw new InvalidDataException();
        using var download=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct);
        download.EnsureSuccessStatusCode();
        var folder=Directory.CreateTempSubdirectory("SalaStream-");
        var path=Path.Combine(folder.FullName,Asset);
        try{
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var source=await download.Content.ReadAsStreamAsync(ct);
                var buffer=new byte[81920];
                int n;
                while((n=await source.ReadAsync(buffer,ct))>0){
                    if(output.Length+n>256L*1024*1024)throw new InvalidDataException();
                    await output.WriteAsync(buffer.AsMemory(0,n),ct);
                }
            }
            using var input=File.OpenRead(path);
            if(!await Task.Run(()=>Matches(input)))throw new InvalidDataException();
            if(Process.Start(new ProcessStartInfo(path,"/SILENT /NORESTART /RESTARTAPPLICATIONS"){
                UseShellExecute=false,WorkingDirectory=folder.FullName})==null)throw new IOException();
        }catch{
            folder.Delete(true);
            throw;
        }
    }
}
