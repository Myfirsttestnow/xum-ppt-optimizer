using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using XumPptOptimizer;

public static class UpdateTests
{
    static void Check(bool value,string message){SuiteTests.Check(value,message);}
    static void Reject(Action action,string message){try{action();throw new Exception("Expected rejection: "+message);}catch(InvalidDataException){Check(true,message);}}
    static string Json(object value){return new JavaScriptSerializer().Serialize(value);}
    static object Release(string version,int size,bool installer=false)
    {
        string name=installer?UpdatePackage.InstallerName(version):UpdatePackage.AssetName(version),baseUrl=Product.GitHubUrl+"/releases/download/v"+version+"/";
        return new {tag_name="v"+version,draft=false,prerelease=false,body="Updated app",assets=new object[]{new {name=name,browser_download_url=baseUrl+name,size=size},new {name="SHA256SUMS.txt",browser_download_url=baseUrl+"SHA256SUMS.txt",size=100}}};
    }
    static void Zip(string path,Dictionary<string,byte[]> files)
    {using(var f=File.Create(path))using(var z=new ZipArchive(f,ZipArchiveMode.Create))foreach(var item in files)using(var s=z.CreateEntry(item.Key).Open())s.Write(item.Value,0,item.Value.Length);}
    public static void Run(string root,string fixture,string nextVersion)
    {
        Check(Product.UpdateStateFolder(root,true)!=Product.UpdateStateFolder(root,false),"Installed and portable copies do not share pending update state");
        Check(Product.UpdateStateFolder(root,true)!=Product.UpdateStateFolder(Path.Combine(root,"another-copy"),true),"Separate app directories have separate update state");
        string name=UpdatePackage.AssetName(nextVersion),zip=Path.Combine(root,"valid-update.zip");
        var files=new Dictionary<string,byte[]> {{Product.Executable,File.ReadAllBytes(fixture)},{"tools/ffmpeg/ffmpeg.exe",new byte[]{1,2,3}},{"tools/ffmpeg/ffprobe.exe",new byte[]{4,5,6}},{"tools/ffmpeg/LICENSE",Encoding.UTF8.GetBytes("Test fixture only")},{"README.md",Encoding.UTF8.GetBytes("Xum test")}};
        Zip(zip,files);byte[] bytes=File.ReadAllBytes(zip);string hash=UpdatePackage.Hash(zip);
        Check(UpdatePackage.ReadRelease(Json(Release(Product.Version,bytes.Length)),Product.Version)==null,"Same release does not trigger update");
        Check(UpdatePackage.ReadRelease(Json(Release("1.0.0",bytes.Length)),Product.Version)==null,"Downgrade is skipped");
        var release=UpdatePackage.ReadRelease(Json(Release(nextVersion,bytes.Length)),Product.Version);Check(release.Name==name && release.Version==nextVersion,"Published package selected by product/version");
        Check(UpdatePackage.ReadChecksum(hash+"  "+name+"\r\n",name)==hash,"SHA-256 manifest parsed");
        Reject(()=>UpdatePackage.ReadChecksum(hash+"  other.zip",name),"Wrong package checksum is rejected");
        Reject(()=>UpdatePackage.ReadChecksum(hash+"  "+name+"\n"+hash+"  "+name,name),"Ambiguous checksum rejected");
        Reject(()=>UpdatePackage.Extract(zip,new string('0',64),Path.Combine(root,"wrong-hash"),CancellationToken.None),"Corrupt update rejected before extraction");
        string payload=UpdatePackage.Extract(zip,hash,Path.Combine(root,"extracted"),CancellationToken.None);UpdateService.ValidateExecutable(Path.Combine(payload,Product.Executable),nextVersion);Check(true,"Product and assembly version verified");
        foreach(string unsafePath in new[]{"../escaped.exe","/escaped.exe","source/../../escaped.exe","source/CON.txt","source/evil.exe:stream","source/name. /item.txt","other-app.exe"})
        {
            string bad=Path.Combine(root,"bad-"+Guid.NewGuid().ToString("N")+".zip");Zip(bad,new Dictionary<string,byte[]>{{unsafePath,new byte[]{1}}});
            Reject(()=>UpdatePackage.Extract(bad,UpdatePackage.Hash(bad),Path.Combine(root,"stage-"+Guid.NewGuid().ToString("N")),CancellationToken.None),"Unsafe archive path rejected: "+unsafePath);
        }
        var network=new FixtureTransport {ReleaseJson=Json(Release(nextVersion,bytes.Length)),Data=bytes,Checksums=hash+"  "+name};string settings=Path.Combine(root,"updates-settings");
        var service=new UpdateService(network,settings);Check(service.Preferences.Automatic,"Automatic update discovery defaults on");
        service.CheckAndDownload(true,CancellationToken.None,null);Check(service.Pending!=null && File.Exists(service.Pending.Archive),"Verified update staged without touching installed executable");
        Check(!Directory.Exists(Path.Combine(service.Pending.Directory,"payload")),"Validation payload cleaned after download");
        var restored=new UpdateService(network,settings);Check(restored.Pending!=null && restored.Pending.Version==nextVersion,"Staged update survives restart");
        int downloads=network.Downloads;restored.CheckAndDownload(true,CancellationToken.None,null);Check(network.Downloads==downloads,"Verified cached update reused");
        File.AppendAllText(restored.Pending.Archive,"corruption");restored.CheckAndDownload(true,CancellationToken.None,null);Check(network.Downloads==downloads+1,"Modified cached download is not trusted");
        var interrupted=new FixtureTransport {ReleaseJson=network.ReleaseJson,Data=bytes,Checksums=network.Checksums,CancelDownload=true};string canceledSettings=Path.Combine(root,"canceled-update");var canceled=new UpdateService(interrupted,canceledSettings);
        try{canceled.CheckAndDownload(true,CancellationToken.None,null);throw new Exception("Expected canceled download");}catch(OperationCanceledException){}
        Check(canceled.Pending==null && !File.Exists(Path.Combine(canceledSettings,"ready.json")),"Interrupted download never becomes an installable update");
        Check(!Directory.Exists(Path.Combine(canceledSettings,"updates")) || Directory.GetDirectories(Path.Combine(canceledSettings,"updates")).Length==0,"Incomplete staging folder cleaned");
        string target=Path.Combine(root,"app-target");Directory.CreateDirectory(target);File.WriteAllText(Path.Combine(target,Product.Executable),"old app");File.WriteAllText(Path.Combine(target,"client.pptx"),"private client presentation");
        UpdateService.ApplyFiles(payload,target);Check(File.ReadAllBytes(Path.Combine(target,Product.Executable)).SequenceEqual(files[Product.Executable]),"Installer copies new app");Check(File.ReadAllText(Path.Combine(target,"client.pptx"))=="private client presentation","Installer preserves user documents");
        string rollback=Path.Combine(root,"app-rollback");Directory.CreateDirectory(Path.Combine(rollback,"tools/ffmpeg"));File.WriteAllText(Path.Combine(rollback,Product.Executable),"old app");string locked=Path.Combine(rollback,"tools/ffmpeg/ffmpeg.exe");File.WriteAllText(locked,"locked converter");
        using(var hold=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.None))
        {try{UpdateService.ApplyFiles(payload,rollback);throw new Exception("Expected locked file failure");}catch(IOException){}}
        Check(File.ReadAllText(Path.Combine(rollback,Product.Executable))=="old app","Failed installation rolls executable back");
        Check(File.ReadAllText(locked)=="locked converter","Failed installation preserves locked existing component");
        var installerRelease=UpdatePackage.ReadRelease(Json(Release(nextVersion,bytes.Length,true)),Product.Version,true);
        Check(installerRelease.Kind=="installer" && installerRelease.Name.EndsWith("-Setup.exe"),"Installed app selects installer asset instead of portable ZIP");
        Reject(()=>UpdatePackage.ReadRelease(Json(Release(nextVersion,bytes.Length)),Product.Version,true),"Installed app does not silently switch to a portable archive");
        var installerBytes=File.ReadAllBytes(fixture);var installerNetwork=new FixtureTransport {ReleaseJson=Json(Release(nextVersion,installerBytes.Length,true)),Data=installerBytes,Checksums=UpdatePackage.Hash(fixture)+"  "+UpdatePackage.InstallerName(nextVersion)};
        string installerSettings=Path.Combine(root,"installer-settings");var installerService=new UpdateService(installerNetwork,installerSettings,true);
        installerService.CheckAndDownload(true,CancellationToken.None,null);
        Check(installerService.Pending.Kind=="installer" && File.Exists(installerService.Pending.Archive),"Installer download is hash and product verified before staging");
        Check(new UpdateService(installerNetwork,installerSettings,true).Pending.Kind=="installer","Installer update mode survives restart");
        var badInstallerNetwork=new FixtureTransport {ReleaseJson=installerNetwork.ReleaseJson,Data=installerBytes,Checksums=new string('0',64)+"  "+UpdatePackage.InstallerName(nextVersion)};
        var badInstaller=new UpdateService(badInstallerNetwork,Path.Combine(root,"bad-installer-settings"),true);
        Reject(()=>badInstaller.CheckAndDownload(true,CancellationToken.None,null),"Tampered installer is rejected");
        Check(badInstaller.Pending==null,"Rejected installer never becomes pending");
    }
    sealed class FixtureTransport : IUpdateTransport
    {
        public string ReleaseJson,Checksums;public byte[] Data;public bool CancelDownload;public int Downloads;
        public string GetText(string url,int max,CancellationToken token){token.ThrowIfCancellationRequested();return url==Product.ReleasesApi?ReleaseJson:Checksums;}
        public void Download(string url,string path,long expected,CancellationToken token,Action<long,long> progress)
        {Downloads++;if(CancelDownload){File.WriteAllBytes(path,new byte[]{1});throw new OperationCanceledException();}token.ThrowIfCancellationRequested();File.WriteAllBytes(path,Data);}
    }
}
