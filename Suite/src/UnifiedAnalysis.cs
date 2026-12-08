using System;
using System.IO;
using System.Threading;
using PptFontes;
using PptVideoSeparador;

namespace XumPptOptimizer
{
    public sealed class PresentationWorkspace
    {
        public Analysis Media {get;set;}
        public FontReport Fonts {get;set;}
        public string Source {get{return Media.Source;}}
        public void EnsureUnchanged()
        {
            Engine.EnsureUnchanged(Media);
            if(!string.Equals(Path.GetFullPath(Fonts.Presentation),Media.Source,StringComparison.OrdinalIgnoreCase) || Fonts.SourceBytes!=Media.SourceBytes || Fonts.SourceModifiedTicks!=Media.SourceModifiedTicks || Fonts.SlideCount!=Media.SlideCount)
                throw new InvalidDataException("A apresentação mudou durante a análise. Salve o PPT e analise novamente.");
        }
    }
    public static class UnifiedScanner
    {
        public static PresentationWorkspace Scan(string path,int width,int height,CancellationToken cancel,Action<int,string> progress=null,bool inspectMedia=true)
        {
            cancel.ThrowIfCancellationRequested();
            var media=Engine.Analyze(path,delegate(int p,string s){cancel.ThrowIfCancellationRequested();if(progress!=null)progress(p*25/100,s);});
            cancel.ThrowIfCancellationRequested();if(progress!=null)progress(26,"Conferindo fontes, temas e estilos");
            var fonts=Scanner.Scan(path,cancel);var result=new PresentationWorkspace {Media=media,Fonts=fonts};result.EnsureUnchanged();
            if(inspectMedia)QualityAdvisor.Inspect(media,delegate(int p,string s){if(progress!=null)progress(30+p*65/100,s);},cancel);
            cancel.ThrowIfCancellationRequested();QualityAdvisor.Recalculate(media,width,height);result.EnsureUnchanged();
            if(progress!=null)progress(100,"Fontes e mídias prontas para revisão");return result;
        }
    }
}
