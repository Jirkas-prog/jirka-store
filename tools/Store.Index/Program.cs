using System.Text.Json;
using Jirka.Store;

static void FailUnless(bool ok,string message)
{
    if(!ok) throw new InvalidDataException(message);
}

static Catalog LocalManifest(string dir)
{
    string repo=new DirectoryInfo(dir).Name;
    var file=Path.Combine(dir,"jirka-store.json");
    var bytes=File.ReadAllBytes(file);
    FailUnless(bytes.Length<=512*1024,"Oversized manifest.");
    var manifest=GitHubIndex.ReadManifest(repo,bytes);
    foreach(var item in manifest.Apps)
    {
        foreach(var (url,png) in new[]{(item.IconUrl,true),(item.ScreenshotUrl,false)})
        {
            if(url=="")continue;
            var parts=new Uri(url).AbsolutePath.Trim('/').Split('/',4);
            var asset=CatalogIO.Inside(dir,Uri.UnescapeDataString(parts[3]));
            var image=File.ReadAllBytes(asset);
            FailUnless(image.Length<=3*1024*1024 && GitHubIndex.ValidImage(image,png),"Invalid media: "+asset);
        }
        Console.WriteLine($"{repo}  {item.Id}  {item.Version}  {item.Kind}");
    }
    return manifest;
}

static Catalog Legacy(Catalog source)
{
    var apps=new List<StoreApp>();
    foreach(var item in source.Apps)
    {
        var row=item;
        if(row.Category is "linux" or "macos") row=row with { Category="other" };
        if(row.Kind is "portable-exe" or "ha-addon")
            row=row with {Kind="link",InstallUrl=string.IsNullOrEmpty(row.InstallUrl)?row.Repository:row.InstallUrl};
        if(row.Kind=="link") row=row with { Url="",Sha256="",EntryPoint="" };
        apps.Add(row with { SourceRepo="",IconUrl="",ScreenshotUrl="" });
    }
    var result=new Catalog {Apps=apps};
    CatalogIO.Validate(result);
    return result;
}

try
{
    var options=new JsonSerializerOptions(CatalogIO.Json)
        { Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    async Task Write(Catalog data,string dir)
    {
        CatalogIO.Validate(data);
        Directory.CreateDirectory(dir);
        foreach(var (file,c) in new[]{("desktop.json",data),("catalog.json",Legacy(data))})
        {
            var path=Path.Combine(dir,file);
            await File.WriteAllTextAsync(path,JsonSerializer.Serialize(c,options)+"\n");
            await CatalogIO.LoadAsync(path);
            Console.WriteLine($"{file}  {c.Apps.Count} records");
        }
    }
    if(args is ["check", .. var folders] && folders.Length>0)
    {
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in folders)
            foreach(var a in LocalManifest(f).Apps)
                FailUnless(ids.Add(a.Id),"Duplicate app ID "+a.Id);
        Console.WriteLine($"Validated {ids.Count} IDs and their local images.");
    }
    else if(args is ["snapshot",var seedFile,var output,..var dirs] && dirs.Length>0)
    {
        var seed=await CatalogIO.LoadAsync(seedFile);
        var apps=dirs.SelectMany(d=>LocalManifest(d).Apps).ToDictionary(a=>a.Id);
        var rows=seed.Apps.Where(a=>apps.ContainsKey(a.Id)).Select(a=>apps[a.Id])
            .Concat(apps.Values.Where(a=>!seed.Apps.Any(b=>b.Id==a.Id)).OrderBy(a=>a.Name,StringComparer.Ordinal)).ToList();
        await Write(new Catalog {Apps=rows},output);
    }
    else if(args is ["live",var target])
    {
        // Deliberately start with no catalog. This proves discovery independently of any seed file.
        using var limit=new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var index=await GitHubIndex.RefreshAsync(new Catalog(),limit.Token);
        foreach(var app in index.Apps) Console.WriteLine($"{app.SourceRepo}  {app.Id}  {app.Version}  {app.Kind}");
        await GitHubIndex.CacheMediaAsync(index,target,limit.Token);
        foreach(var app in index.Apps)
            foreach(var icon in new[]{true,false})
                if(GitHubIndex.MediaPath(app,target,icon) is string path)FailUnless(File.Exists(path),"Missing media "+app.Id);
        await Write(index,target);
    }
    else throw new ArgumentException("Store.Index check <repo>... | snapshot <seed> <output> <repo>... | live <output>");
    return 0;
}
catch(Exception e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
