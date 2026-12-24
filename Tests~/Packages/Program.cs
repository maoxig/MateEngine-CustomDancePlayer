using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text.Json;
using CustomDancePlayer;
using Maoxig.RuntimeVmd;
using System.Linq;
using System.Threading.Tasks;

var output=Path.GetFullPath(args[0]);
Directory.CreateDirectory(output);
var results=new List<object>();
string Make(string name, params (string name,string text)[] entries)
{
    var file=Path.Combine(output,name+".me");
    using(var zip=ZipFile.Open(file,ZipArchiveMode.Create))
        foreach(var entry in entries)
            using(var writer=new StreamWriter(zip.CreateEntry(entry.name).Open()))writer.Write(entry.text);
    return file;
}
void Check(string name,Action test)
{
    test();results.Add(new{name,pass=true});
}
void Reject(string name,string file)
{
    Check(name,()=>{
        try{OfficialDancePackage.Extract(file,Path.Combine(output,"cache"));}
        catch(InvalidDataException){return;}
        throw new Exception("Unsafe archive accepted: "+name);
    });
}
var valid=Make("valid",("dance_meta.json","{\"title\":\"Test\"}"),("nested/test.bundle","bundle"));
Check("valid-nested-extraction",()=>{var folder=OfficialDancePackage.Extract(valid,Path.Combine(output,"cache"));if(File.ReadAllText(Path.Combine(folder,"nested/test.bundle"))!="bundle")throw new Exception("Missing content");});
Check("metadata",()=>{if((string)OfficialDancePackage.ReadMetadata(valid)["title"]!="Test")throw new Exception("Missing title");});
Check("object-mod-excluded",()=>{if(OfficialDancePackage.ReadMetadata(Make("object",("mod.json","{}")))!=null)throw new Exception("Object accepted");});
Reject("parent-traversal",Make("traversal",("../escaped.txt","x")));
Reject("backslash-traversal",Make("backslash",("..\\escaped.txt","x")));
Reject("absolute-path",Make("absolute",("C:/escaped.txt","x")));
Reject("alternate-stream",Make("ads",("test.bundle:stream","x")));
var entries=new (string,string)[513];for(int i=0;i<entries.Length;i++)entries[i]=("entry"+i,"x");
Reject("entry-count-limit",Make("many",entries));
var dance=Path.Combine(output,"动作 test.vmdance");
using(var zip=ZipFile.Open(dance,ZipArchiveMode.Create))
{
    using(var writer=new StreamWriter(zip.CreateEntry("dance.json").Open()))
        writer.Write(JsonSerializer.Serialize(new {formatVersion=1,id="parallel",motionVmd="motion.vmd",audioFile="music.ogg"}));
    using(var writer=new StreamWriter(zip.CreateEntry("motion.vmd").Open()))writer.Write("fixture");
    using(var writer=new StreamWriter(zip.CreateEntry("music.ogg").Open()))writer.Write("fixture");
}
string IndexFixture(string name, params (string name,string text)[] entries)
{
    var path=Make(name,entries);
    var archive=Path.ChangeExtension(path,".vmdance");
    File.Move(path,archive);
    return archive;
}
void BadIndex(string name,params (string name,string text)[] entries)
{
    Check(name,()=>{
        string archive=IndexFixture(name,entries);
        try { VmdDancePackage.ReadArchiveIndex(archive); }
        catch(InvalidDataException){return;}
        catch(FileNotFoundException){return;}
        throw new Exception("Invalid package listed: "+name);
    });
}
const string json="{\"formatVersion\":1,\"id\":\"nested\",\"title\":\"曲目\",\"motionVmd\":\"body.vmd\"}";
Check("index-no-cache",()=>{
    string archive=IndexFixture("nested",("路径/dance.json",json),("路径/body.vmd","body"));
    var item=VmdDancePackage.ReadArchiveIndex(archive);
    if(!item.IsIndexOnly || !item.SourceIsCurrent() || !item.IsArchive || item.PrimaryVmdPath!=null ||
        item.Title!="曲目" || item.ContentHash!=null)throw new Exception("Unexpected index data");
    File.SetLastWriteTimeUtc(archive,File.GetLastWriteTimeUtc(archive).AddSeconds(10));
    if(item.SourceIsCurrent())throw new Exception("Index retained a changed archive");
});
BadIndex("index-missing",("dance.json",json));
BadIndex("index-duplicate",("dance.json",json),("body.vmd","body"),("BODY.VMD","more"));
BadIndex("index-unsafe",("dance.json",json),("body.vmd","body"),("../outside","oops"));
BadIndex("index-manifests",("dance.json",json),("body.vmd","body"),("sub/dance.json",json));
BadIndex("index-size",("dance.json",json+new string(' ',1048576)),("body.vmd","body"));
VmdDancePackageDescriptor OpenDance(string cache)
{
    if (!VmdDancePackage.TryOpenArchive(dance,cache,out var d,out var error)) throw new Exception(error);
    if (!d.SourceIsCurrent() || !File.Exists(d.PrimaryVmdPath) || !File.Exists(d.AudioPath))
        throw new Exception("Cache was incomplete");
    return d;
}
Check("vmdance-cold-concurrent",()=>{
    for(int i=0;i<8;i++)
    {
        string cache=Path.Combine(output,"cold-"+i);
        var paths=new string[16];
        Parallel.For(0,paths.Length,j=>paths[j]=OpenDance(cache).PackageRoot);
        if(paths.Distinct().Count()!=1 || Directory.GetDirectories(cache).Length!=1)
            throw new Exception("Cache publication was not atomic");
    }
});
Check("vmdance-repair-incomplete",()=>{
    var cache=Path.Combine(output,"repair");
    File.Delete(OpenDance(cache).PrimaryVmdPath);
    OpenDance(cache);
});
Check("vmdance-replaced",()=>{
    var d=OpenDance(Path.Combine(output,"changed"));
    File.SetLastWriteTimeUtc(dance,File.GetLastWriteTimeUtc(dance).AddSeconds(10));
    if(d.SourceIsCurrent())throw new Exception("Stale cache");
});
File.WriteAllText(Path.Combine(output,"results.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine("Package checks passed: "+results.Count);
