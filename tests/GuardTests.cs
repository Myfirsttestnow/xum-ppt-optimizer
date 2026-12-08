using System;
using System.IO;
using System.Linq;
using PptVideoSeparador;

public static class GuardTests
{
    private static void Check(bool pass,string message){if(!pass)throw new Exception(message);}
    public static int Main(string[] args)
    {
        try
        {
            var a=Engine.Analyze(args[0]);
            bool blocked=false;try{Engine.Export(a,false);}catch(InvalidOperationException){blocked=true;}
            Check(blocked,"Unclassified media must not be exported.");
            Check(!Directory.GetFiles(Path.GetDirectoryName(args[0]),"*_slide_*.mp4").Any(),"The classification guard must not write videos.");
            foreach(var v in a.Videos){v.Selected=false;v.Category="Fundo";}
            a.Videos[0].Selected=true;a.Videos[0].Category="Vídeo no slide";
            var exported=Engine.Export(a,false);
            Check(exported.Exported==1 && exported.Errors.Count==0,"Manual selection must export only one video.");
            Check(Path.GetFileName(a.Videos[0].Output).Contains("_no_slide_"),"Manual classification must override the suggestion.");
            Check(a.Videos[0].Sha256.Length==64,"Export must record a content hash.");
            var changed=Engine.Analyze(args[0]);File.SetLastWriteTimeUtc(args[0],File.GetLastWriteTimeUtc(args[0]).AddSeconds(2));
            blocked=false;try{Engine.Export(changed,false);}catch(IOException){blocked=true;}
            Check(blocked,"Changed presentations must require a new analysis.");
            Console.WriteLine("PASS: classification guard, manual override, selection, hash, source change guard");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
    }
}
