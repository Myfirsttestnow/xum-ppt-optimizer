using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace XumPptOptimizer
{
    public sealed class UpdatePreferences
    {
        public bool Automatic {get;set;}
        public string LastCheckUtc {get;set;}
        public UpdatePreferences(){Automatic=true;}
    }
    public sealed class ReleasePackage
    {
        public string Kind {get;set;}
        public string Version {get;set;}
        public string Name {get;set;}
        public string Url {get;set;}
        public string ChecksumsUrl {get;set;}
        public string Notes {get;set;}
        public long Bytes {get;set;}
    }
    public sealed class PendingUpdate
    {
        public string Kind {get;set;}
        public string Version {get;set;}
        public string Archive {get;set;}
        public string Sha256 {get;set;}
        public string Directory {get;set;}
    }
    public interface IUpdateTransport
    {
        string GetText(string url,int maxBytes,CancellationToken token);
        void Download(string url,string path,long expectedBytes,CancellationToken token,Action<long,long> progress);
    }
    public sealed class GitHubTransport : IUpdateTransport
    {
        static HttpWebResponse Open(string url,CancellationToken token,out CancellationTokenRegistration registration)
        {
            if(!url.StartsWith("https://",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Endereço de atualização inválido.");
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(url);request.UserAgent="XumPPTOptimizer/"+Product.Version;request.Accept="application/vnd.github+json";request.Timeout=15000;request.ReadWriteTimeout=15000;request.AllowAutoRedirect=true;
            registration=token.Register(request.Abort);
            try
            {
                var response=(HttpWebResponse)request.GetResponse();var uri=response.ResponseUri;
                if(uri.Scheme!="https" || !(uri.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase) || uri.Host.Equals("api.github.com",StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
                {response.Dispose();throw new InvalidDataException("O download saiu dos servidores esperados do GitHub.");}
                return response;
            }
            catch{registration.Dispose();token.ThrowIfCancellationRequested();throw;}
        }
        public string GetText(string url,int maxBytes,CancellationToken token)
        {
            CancellationTokenRegistration registration;
            using(var response=Open(url,token,out registration))using(registration)using(var input=response.GetResponseStream())using(var output=new MemoryStream())
            {var buffer=new byte[16384];int n;while((n=input.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();if(output.Length+n>maxBytes)throw new InvalidDataException("Resposta de atualização muito grande.");output.Write(buffer,0,n);}return Encoding.UTF8.GetString(output.ToArray());}
        }
        public void Download(string url,string path,long expectedBytes,CancellationToken token,Action<long,long> progress)
        {
            if(expectedBytes<=0 || expectedBytes>536870912)throw new InvalidDataException("Tamanho do pacote de atualização inválido.");
            CancellationTokenRegistration registration;
            using(var response=Open(url,token,out registration))using(registration)using(var input=response.GetResponseStream())using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))
            {var buffer=new byte[1024*1024];long total=0;int n;while((n=input.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();total+=n;if(total>expectedBytes)throw new InvalidDataException("O download ultrapassou o tamanho publicado.");output.Write(buffer,0,n);if(progress!=null)progress(total,expectedBytes);}if(total!=expectedBytes)throw new InvalidDataException("Download incompleto.");}
        }
    }
    public static class UpdatePackage
    {
        public static Version ParseVersion(string text)
        {
            text=(text??"").Trim();if(text.StartsWith("v",StringComparison.OrdinalIgnoreCase))text=text.Substring(1);
            Version v;if(!Regex.IsMatch(text,@"^\d+\.\d+\.\d+$") || !Version.TryParse(text,out v))throw new InvalidDataException("A versão publicada tem formato inválido.");return v;
        }
        public static string AssetName(string version){ParseVersion(version);return "Xum_PPT_Optimizer-"+version.TrimStart('v','V')+"-Windows-x64.zip";}
        public static string InstallerName(string version){ParseVersion(version);return "Xum_PPT_Optimizer-"+version.TrimStart('v','V')+"-Setup.exe";}
        static string AssetUrl(object asset)
        {
            var item=asset as Dictionary<string,object>;string url=item!=null && item.ContainsKey("browser_download_url")?Convert.ToString(item["browser_download_url"]):"";
            string prefix=Product.GitHubUrl+"/releases/download/";
            if(!url.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("O pacote não pertence ao repositório do Xum PPT Optimizer.");return url;
        }
        public static ReleasePackage ReadRelease(string json,string installedVersion,bool useInstaller=false)
        {
            var value=new JavaScriptSerializer {MaxJsonLength=2*1024*1024}.DeserializeObject(json) as Dictionary<string,object>;
            if(value==null)throw new InvalidDataException("Resposta de versão inválida.");
            if((value.ContainsKey("draft") && Convert.ToBoolean(value["draft"])) || (value.ContainsKey("prerelease") && Convert.ToBoolean(value["prerelease"])))return null;
            string tag=value.ContainsKey("tag_name")?Convert.ToString(value["tag_name"]):"";Version version=ParseVersion(tag);
            if(version<=ParseVersion(installedVersion))return null;
            string normalized=version.ToString(3),name=useInstaller?InstallerName(normalized):AssetName(normalized);var assets=value.ContainsKey("assets")?value["assets"] as object[]:null;
            if(assets==null)throw new InvalidDataException("A versão não contém os arquivos de atualização.");
            var zip=assets.OfType<Dictionary<string,object>>().Where(x=>x.ContainsKey("name") && Convert.ToString(x["name"])==name).ToList();
            var sums=assets.OfType<Dictionary<string,object>>().Where(x=>x.ContainsKey("name") && Convert.ToString(x["name"])=="SHA256SUMS.txt").ToList();
            if(zip.Count!=1 || sums.Count!=1)throw new InvalidDataException("O pacote completo e sua conferência SHA-256 precisam acompanhar a versão.");
            long bytes=zip[0].ContainsKey("size")?Convert.ToInt64(zip[0]["size"],CultureInfo.InvariantCulture):0;
            if(bytes<=0 || bytes>536870912)throw new InvalidDataException("Tamanho do pacote inválido.");
            return new ReleasePackage {Kind=useInstaller?"installer":"zip", Version=normalized,Name=name,Url=AssetUrl(zip[0]),ChecksumsUrl=AssetUrl(sums[0]),Bytes=bytes,Notes=value.ContainsKey("body")?Convert.ToString(value["body"]):"" };
        }
        public static string ReadChecksum(string text,string assetName)
        {
            var matches=text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>Regex.Match(line.Trim(),@"^([a-fA-F0-9]{64})\s+\*?"+Regex.Escape(assetName)+"$")).Where(m=>m.Success).ToList();
            if(matches.Count!=1)throw new InvalidDataException("Não encontrei uma conferência SHA-256 única para este pacote.");return matches[0].Groups[1].Value.ToLowerInvariant();
        }
        public static string Hash(string file){using(var input=File.OpenRead(file))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(input)).Replace("-","").ToLowerInvariant();}
        public static string Extract(string archive,string expectedHash,string destination,CancellationToken token)
        {
            if(!Regex.IsMatch(expectedHash??"",@"^[a-fA-F0-9]{64}$") || !string.Equals(Hash(archive),expectedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("O SHA-256 não confere. A atualização foi descartada.");
            string root=Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            Directory.CreateDirectory(root);var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
            using(var input=File.OpenRead(archive))using(var zip=new ZipArchive(input,ZipArchiveMode.Read))
            {
                if(zip.Entries.Count>2500)throw new InvalidDataException("O pacote contém arquivos demais.");
                foreach(var entry in zip.Entries)
                {
                    token.ThrowIfCancellationRequested();string name=entry.FullName.Replace('\\','/');
                    if(name.StartsWith("/",StringComparison.Ordinal) || name.Contains(":") || name.Split('/').Any(p=>p==".." || p=="." || p.TrimEnd(' ','.')!=p || Regex.IsMatch(p,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)",RegexOptions.IgnoreCase)) || (entry.ExternalAttributes>>16&0xf000)==0xa000)
                        throw new InvalidDataException("O pacote contém um caminho inseguro.");
                    string file=Path.GetFullPath(Path.Combine(root,name.Replace('/',Path.DirectorySeparatorChar)));
                    if(!file.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !names.Add(file))throw new InvalidDataException("Caminho duplicado ou fora da pasta de atualização.");
                    if(name.EndsWith("/",StringComparison.Ordinal)){Directory.CreateDirectory(file);continue;}
                    if(!Allowed(name))throw new InvalidDataException("Arquivo inesperado na atualização: "+name);
                    total+=entry.Length;if(total>1024L*1024*1024 || entry.Length>300L*1024*1024)throw new InvalidDataException("O pacote descompactado excede o limite permitido.");
                    Directory.CreateDirectory(Path.GetDirectoryName(file));using(var src=entry.Open())using(var target=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
                    {var buffer=new byte[1024*1024];int n;long written=0;while((n=src.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();written+=n;if(written>entry.Length)throw new InvalidDataException("Tamanho de arquivo incorreto.");target.Write(buffer,0,n);}if(written!=entry.Length)throw new InvalidDataException("Arquivo incompleto.");}
                }
            }
            foreach(string required in new[]{Product.Executable,"tools/ffmpeg/ffmpeg.exe","tools/ffmpeg/ffprobe.exe","tools/ffmpeg/LICENSE"})
                if(!File.Exists(Path.Combine(root,required.Replace('/',Path.DirectorySeparatorChar))))throw new InvalidDataException("O pacote está incompleto: "+required);
            return root;
        }
        public static bool Allowed(string path)
        {
            return path==Product.Executable || path=="README.md" || path=="LEIA-PRIMEIRO.txt" || path=="LICENSE.txt" || path=="SHA256SUMS.txt" || path.StartsWith("source/",StringComparison.Ordinal) || path.StartsWith("docs/",StringComparison.Ordinal) ||
                new[]{"tools/ffmpeg/ffmpeg.exe","tools/ffmpeg/ffprobe.exe","tools/ffmpeg/LICENSE","tools/ffmpeg/README.txt"}.Contains(path);
        }
    }
    public sealed class UpdateService
    {
        readonly IUpdateTransport transport;readonly string settings;readonly bool installed;
        public UpdatePreferences Preferences {get;private set;}
        public PendingUpdate Pending {get;private set;}
        public UpdateService(IUpdateTransport transport=null,string settingsFolder=null,bool? useInstaller=null)
        {
            installed=useInstaller??Product.IsInstalled(AppDomain.CurrentDomain.BaseDirectory);
            this.transport=transport??new GitHubTransport();settings=settingsFolder??Product.UpdateStateFolder(AppDomain.CurrentDomain.BaseDirectory,installed);Preferences=new UpdatePreferences();
            try{if(File.Exists(Path.Combine(settings,"preferences.json")))Preferences=Json().Deserialize<UpdatePreferences>(File.ReadAllText(Path.Combine(settings,"preferences.json")))??new UpdatePreferences();}catch{}
            try{if(File.Exists(Path.Combine(settings,"ready.json"))){var p=Json().Deserialize<PendingUpdate>(File.ReadAllText(Path.Combine(settings,"ready.json")));if(p!=null && OwnStage(p.Directory) && File.Exists(p.Archive) && UpdatePackage.ParseVersion(p.Version)>UpdatePackage.ParseVersion(Product.Version))Pending=p;}}catch{}
        }
        static JavaScriptSerializer Json(){return new JavaScriptSerializer {MaxJsonLength=2*1024*1024};}
        public void SavePreferences(){Directory.CreateDirectory(settings);File.WriteAllText(Path.Combine(settings,"preferences.json"),Json().Serialize(Preferences),Encoding.UTF8);}
        public bool Due(bool force)
        {if(force)return true;if(!Preferences.Automatic)return false;DateTime last;return !DateTime.TryParse(Preferences.LastCheckUtc,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out last) || DateTime.UtcNow-last.ToUniversalTime()>TimeSpan.FromHours(24);}
        bool OwnStage(string path)
        {if(string.IsNullOrEmpty(path))return false;string root=Path.GetFullPath(Path.Combine(settings,"updates"))+Path.DirectorySeparatorChar;return Path.GetFullPath(path).StartsWith(root,StringComparison.OrdinalIgnoreCase) && Path.GetFullPath(path).Length>root.Length;}
        public ReleasePackage CheckAndDownload(bool force,CancellationToken token,Action<int,string> progress)
        {
            if(!Due(force))return null;
            if(progress!=null)progress(0,"Consultando versões no GitHub");
            var release=UpdatePackage.ReadRelease(transport.GetText(Product.ReleasesApi,2*1024*1024,token),Product.Version,installed);
            Preferences.LastCheckUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);SavePreferences();
            if(release==null){if(progress!=null)progress(100,"Você está na versão mais recente.");return null;}
            if(Pending!=null && (Pending.Kind??"zip")==release.Kind && Pending.Version==release.Version && File.Exists(Pending.Archive) && string.Equals(UpdatePackage.Hash(Pending.Archive),Pending.Sha256,StringComparison.OrdinalIgnoreCase)){if(progress!=null)progress(100,"Versão "+release.Version+" pronta para aplicar ao fechar.");return release;}
            string sum=UpdatePackage.ReadChecksum(transport.GetText(release.ChecksumsUrl,32768,token),release.Name);
            string stage=Path.Combine(settings,"updates",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);string archive=Path.Combine(stage,release.Name);bool ready=false;
            try
            {
                transport.Download(release.Url,archive,release.Bytes,token,delegate(long n,long total){if(progress!=null)progress((int)Math.Min(90,n*90/Math.Max(1,total)),"Baixando versão "+release.Version);});
                if(progress!=null)progress(93,"Conferindo pacote de atualização");
                if(release.Kind=="installer")
                {
                    if(!string.Equals(UpdatePackage.Hash(archive),sum,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("O SHA-256 do instalador nao confere.");
                    ValidateExecutable(archive,release.Version);token.ThrowIfCancellationRequested();
                }
                else
                {
                    string payload=Path.Combine(stage,"payload");UpdatePackage.Extract(archive,sum,payload,token);
                    ValidateExecutable(Path.Combine(payload,Product.Executable),release.Version);token.ThrowIfCancellationRequested();DeleteOwnedStage(payload);
                }
                Pending=new PendingUpdate {Kind=release.Kind,Version=release.Version,Archive=archive,Sha256=sum,Directory=stage};
                Directory.CreateDirectory(settings);File.WriteAllText(Path.Combine(settings,"ready.json"),Json().Serialize(Pending),Encoding.UTF8);ready=true;
                if(progress!=null)progress(100,"Versão "+release.Version+" pronta. Será aplicada ao fechar o programa.");return release;
            }
            finally{if(!ready && OwnStage(stage))DeleteOwnedStage(stage);}
        }
        static void DeleteOwnedStage(string root)
        {
            // Only directories created for this download are passed here. Never
            // follow reparse points while cleaning a failed update.
            if(!Directory.Exists(root))return;
            foreach(string file in Directory.GetFiles(root))File.Delete(file);
            foreach(string dir in Directory.GetDirectories(root))
            {if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)Directory.Delete(dir);else DeleteOwnedStage(dir);}
            Directory.Delete(root);
        }
        public static void ValidateExecutable(string file,string version)
        {
            var info=FileVersionInfo.GetVersionInfo(file);
            // Inno Setup pads these Windows version-resource strings with spaces.
            Version found;if((info.ProductName??"").Trim()!=Product.Name || (info.CompanyName??"").Trim()!=Product.Publisher || !Version.TryParse((info.FileVersion??"").Trim(),out found) || found.Major!=UpdatePackage.ParseVersion(version).Major || found.Minor!=UpdatePackage.ParseVersion(version).Minor || found.Build!=UpdatePackage.ParseVersion(version).Build)
                throw new InvalidDataException("O executável não corresponde ao produto e à versão publicados.");
        }
        public void LaunchInstaller(bool restart)
        {
            if(Pending==null || !OwnStage(Pending.Directory))return;
            string assembly=Assembly.GetExecutingAssembly().Location,target=Path.GetDirectoryName(assembly);
            if(!string.Equals(Path.GetFileName(assembly),Product.Executable,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Execute o aplicativo com o nome original para aplicar a atualização.");
            string helper=Path.Combine(Pending.Directory,"XumUpdateHelper.exe");File.Copy(assembly,helper,true);
            string args="--apply-update "+Quote(Pending.Directory)+" "+Quote(target)+" "+Process.GetCurrentProcess().Id+" "+(restart?"1":"0");
            Process.Start(new ProcessStartInfo(helper,args){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
        }
        static string Quote(string text){return "\""+text.Replace("\"","\\\"").TrimEnd('\\')+"\"";}
        public static int ApplyFromHelper(string stage,string target,int parentId,bool restart)
        {
            string log=Path.Combine(stage,"install-result.txt");
            try
            {
                stage=Path.GetFullPath(stage);target=Path.GetFullPath(target);
                string settings=Path.GetDirectoryName(Path.GetDirectoryName(stage));
                var pending=Json().Deserialize<PendingUpdate>(File.ReadAllText(Path.Combine(settings,"ready.json")));
                if(pending==null || !string.Equals(Path.GetFullPath(pending.Directory),stage,StringComparison.OrdinalIgnoreCase) || !string.Equals(Path.GetDirectoryName(Path.GetFullPath(pending.Archive)),stage,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Origem da atualização inválida.");
                string old=Path.Combine(target,Product.Executable);ValidateExecutable(old,Product.Version);
                if(parentId==Process.GetCurrentProcess().Id)throw new InvalidDataException("Processo de atualização inválido.");
                try{using(var parent=Process.GetProcessById(parentId))if(!parent.WaitForExit(120000))throw new TimeoutException("O aplicativo ainda está aberto. A atualização ficou para a próxima vez.");}catch(ArgumentException){}
                foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Product.Executable)))
                    using(process){try{if(!process.HasExited && string.Equals(process.MainModule.FileName,old,StringComparison.OrdinalIgnoreCase))throw new IOException("Outra janela do Xum PPT Optimizer ainda está aberta.");}catch(System.ComponentModel.Win32Exception){}}
                if(pending.Kind=="installer")
                {
                    if(!Product.IsInstalled(target) || Path.GetFileName(pending.Archive)!=UpdatePackage.InstallerName(pending.Version))throw new InvalidDataException("Modo de instalacao incompativel.");
                    if(!string.Equals(UpdatePackage.Hash(pending.Archive),pending.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("O instalador foi alterado depois do download.");
                    ValidateExecutable(pending.Archive,pending.Version);
                    var start=new ProcessStartInfo(pending.Archive,"/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /NOICONS /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /DIR="+Quote(target)+" /LOG="+Quote(Path.Combine(stage,"setup.log"))){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                    using(var setup=Process.Start(start))
                    {if(!setup.WaitForExit(300000))throw new TimeoutException("O instalador continua em execucao. Confira a atualizacao ao abrir novamente.");if(setup.ExitCode!=0)throw new IOException("O instalador nao concluiu (codigo "+setup.ExitCode+"). Consulte setup.log.");}
                    ValidateExecutable(old,pending.Version);
                }
                else
                {
                    string payload=Path.Combine(stage,"install-payload-"+Guid.NewGuid().ToString("N"));UpdatePackage.Extract(pending.Archive,pending.Sha256,payload,CancellationToken.None);ValidateExecutable(Path.Combine(payload,Product.Executable),pending.Version);
                    ApplyFiles(payload,target);DeleteOwnedStage(payload);
                }
                File.Delete(Path.Combine(settings,"ready.json"));File.Delete(pending.Archive);File.WriteAllText(log,"Atualizacao "+pending.Version+" concluida.",Encoding.UTF8);
                if(restart)Process.Start(new ProcessStartInfo(old){UseShellExecute=true});return 0;
            }
            catch(Exception ex){try{File.WriteAllText(log,ex.ToString(),Encoding.UTF8);Console.Error.WriteLine(ex.ToString());}catch{}return 1;}
        }
        public static void ApplyFiles(string payload,string target)
        {
            string fullTarget=Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("A pasta do aplicativo é um vínculo de sistema.");
            string backup=Path.Combine(fullTarget,".xum-update-backup-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(backup);
            var replaced=new List<string>();var added=new List<string>();
            try
            {
                foreach(string source in Directory.GetFiles(payload,"*",SearchOption.AllDirectories))
                {
                    string relative=source.Substring(Path.GetFullPath(payload).TrimEnd(Path.DirectorySeparatorChar).Length+1);
                    if(!UpdatePackage.Allowed(relative.Replace('\\','/')))throw new InvalidDataException("Arquivo não permitido na instalação.");
                    string destination=Path.GetFullPath(Path.Combine(fullTarget,relative));if(!destination.StartsWith(fullTarget,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Destino de instalação inválido.");
                    if(File.Exists(destination) && new FileInfo(destination).Length==new FileInfo(source).Length && UpdatePackage.Hash(destination)==UpdatePackage.Hash(source))continue;
                    // Reject links in existing destination directories; a portable
                    // application's update must stay inside its own folder.
                    for(string dir=Path.GetDirectoryName(destination);dir!=null && dir.StartsWith(fullTarget,StringComparison.OrdinalIgnoreCase);dir=Path.GetDirectoryName(dir))
                        if(Directory.Exists(dir) && (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("A pasta de destino contém um vínculo de sistema.");
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if(File.Exists(destination)){string previous=Path.Combine(backup,relative);Directory.CreateDirectory(Path.GetDirectoryName(previous));File.Move(destination,previous);replaced.Add(relative);}
                    else added.Add(relative);
                    File.Copy(source,destination,false);
                }
            }
            catch
            {
                foreach(string name in added){string file=Path.Combine(fullTarget,name);if(File.Exists(file))File.Delete(file);}
                foreach(string name in replaced.AsEnumerable().Reverse()){string file=Path.Combine(fullTarget,name);if(File.Exists(file))File.Delete(file);File.Move(Path.Combine(backup,name),file);}
                throw;
            }
            // Keep the preceding application in this uniquely named backup. It
            // provides a recovery path without deleting any user's presentations.
        }
    }
}
