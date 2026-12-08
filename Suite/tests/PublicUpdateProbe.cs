using System;
using System.IO;
using System.Net;
using System.Threading;
using XumPptOptimizer;
// Compile separately from the application's generated version. This simulates
// an older installed copy checking the actual public release, without a token.
namespace XumPptOptimizer { internal static class BuildVersion { public const string Value="3.0.0"; } }
public static class PublicUpdateProbe
{
    public static int Main(string[] args)
    {
        try
        {
            using(var timeout=new CancellationTokenSource(180000))
            {
                var service=new UpdateService(new GitHubTransport(),Path.GetFullPath(args[0]),args[1]=="installer");
                var release=service.CheckAndDownload(true,timeout.Token,null);
                if(release==null || service.Pending==null || !File.Exists(service.Pending.Archive))throw new Exception("Public release was not prepared.");
                if(UpdatePackage.Hash(service.Pending.Archive)!=service.Pending.Sha256)throw new Exception("Staged hash differs.");
                Console.WriteLine("PASS: unauthenticated "+release.Kind+" download, SHA-256 and executable identity ("+release.Version+")");return 0;
            }
        }
        catch(WebException ex)
        {
            var response=ex.Response as HttpWebResponse;
            if(response!=null && response.StatusCode==HttpStatusCode.NotFound){Console.WriteLine("SKIP: no public release exists yet.");return 0;}
            Console.Error.WriteLine(ex.ToString());return 1;
        }
        catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
    }
}
