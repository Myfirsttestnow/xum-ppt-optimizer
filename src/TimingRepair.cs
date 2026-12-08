using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace PptVideoSeparador
{
    public static class TimingRepair
    {
        private static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main";
        private static string Attr(XElement x,string name){return x==null?null:(string)x.Attribute(name);}
        private static bool Container(XElement x){return x.Name==P+"par" || x.Name==P+"seq";}
        private static bool HasChildren(XElement time)
        {return time!=null && time.Elements().Where(x=>x.Name==P+"childTnLst" || x.Name==P+"subTnLst").Any(x=>x.HasElements);}

        // Removing just p:cmd leaves empty mediacall effects. Office repairs these
        // even though the schema permits them. Prune only the affected ancestry.
        public static int RemoveActions(XElement root,IEnumerable<XElement> actions)
        {
            var targets=actions.Distinct().ToList();if(targets.Count==0)return 0;
            var before=new HashSet<string>(root.DescendantsAndSelf(P+"cTn").Select(x=>Attr(x,"id")).Where(x=>x!=null));
            var parents=targets.SelectMany(x=>x.Ancestors().Where(Container)).Distinct().OrderByDescending(x=>x.Ancestors().Count()).ToList();
            var lists=targets.Concat(parents).Select(x=>x.Parent).Where(x=>x!=null && (x.Name==P+"childTnLst" || x.Name==P+"subTnLst" || x.Name==P+"tnLst")).Distinct().ToList();
            foreach(var item in targets)if(item.Parent!=null)item.Remove();
            foreach(var parent in parents)
                if(parent.Parent!=null && !HasChildren(parent.Element(P+"cTn")))parent.Remove();
            foreach(var list in lists.Where(x=>x.Parent!=null && !x.HasElements))list.Remove();
            foreach(var timing in root.Descendants(P+"timing").Where(x=>!x.HasElements).ToList())timing.Remove();
            var remaining=new HashSet<string>(root.DescendantsAndSelf(P+"cTn").Select(x=>Attr(x,"id")).Where(x=>x!=null));
            before.ExceptWith(remaining);
            if(root.Descendants(P+"tn").Any(x=>before.Contains(Attr(x,"val"))))
                throw new InvalidDataException("A linha de tempo usa sincronizacao com um controle removido. Use MP4 para preservar essa animacao; nenhuma copia foi publicada.");
            return targets.Count;
        }
        public static int CleanLegacy(XElement root)
        {
            // Recognize the exact residue left by older GIF replacement versions.
            // Intentional pauses and empty unrelated time nodes are preserved.
            var empty=root.Descendants().Where(Container).Where(x=>
                Attr(x.Element(P+"cTn"),"presetClass")=="mediacall" && !HasChildren(x.Element(P+"cTn"))).ToList();
            return RemoveActions(root,empty);
        }
    }

    public sealed class TimingRepairResult
    {
        public string Source {get;set;}
        public string Output {get;set;}
        public List<string> ModifiedParts {get;set;}
        public bool Canceled {get;set;}
        public TimingRepairResult(){ModifiedParts=new List<string>();}
    }
    public static class PresentationRepair
    {
        public static TimingRepairResult CreateCopy(Analysis a,string destinationFolder=null,Action<int,string> progress=null,CancellationToken cancel=default(CancellationToken))
        {
            Engine.EnsureUnchanged(a);var result=new TimingRepairResult { Source=a.Source };string temporary=null;
            string folder=destinationFolder??Path.GetDirectoryName(a.Source);
            if(!Directory.Exists(folder))throw new DirectoryNotFoundException("A pasta de destino nao existe.");
            try
            {
                using(var file=File.OpenRead(a.Source))using(var source=new ZipArchive(file,ZipArchiveMode.Read))
                {
                    if(source.Entries.Any(e=>e.FullName.StartsWith("_xmlsignatures/",StringComparison.Ordinal)))throw new InvalidOperationException("Use uma copia sem assinatura digital para corrigir a estrutura.");
                    var modified=new Dictionary<string,XElement>();
                    foreach(var entry in source.Entries.Where(e=>e.FullName.EndsWith(".xml",StringComparison.Ordinal) && e.FullName.StartsWith("ppt/",StringComparison.Ordinal)))
                    {
                        cancel.ThrowIfCancellationRequested();XElement root;
                        using(var s=entry.Open())using(var r=XmlReader.Create(s,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64L*1024*1024 }))root=XElement.Load(r,LoadOptions.PreserveWhitespace);
                        if(TimingRepair.CleanLegacy(root)>0){modified[entry.FullName]=root;result.ModifiedParts.Add(entry.FullName);}
                    }
                    if(modified.Count==0)return result;
                    string stem=Engine.SafeName(Path.GetFileNameWithoutExtension(a.Source))+"_corrigido",ext=Path.GetExtension(a.Source);
                    string final=Path.Combine(folder,stem+ext);for(int i=2;File.Exists(final)||Directory.Exists(final);i++)final=Path.Combine(folder,stem+"_"+i+ext);
                    temporary=Path.Combine(folder,".pptrepair-"+Guid.NewGuid().ToString("N")+ext);
                    using(var output=File.Create(temporary))using(var zip=new ZipArchive(output,ZipArchiveMode.Create))
                    {
                        int index=0;var buffer=new byte[1024*1024];
                        foreach(var entry in source.Entries)
                        {
                            cancel.ThrowIfCancellationRequested();XElement xml;
                            bool changed=modified.TryGetValue(entry.FullName,out xml);
                            var copy=zip.CreateEntry(entry.FullName,entry.FullName.EndsWith(".xml") || entry.FullName.EndsWith(".rels")?CompressionLevel.Optimal:CompressionLevel.NoCompression);
                            using(var target=copy.Open())
                            {
                                if(changed)xml.Save(target,SaveOptions.DisableFormatting);
                                else using(var input=entry.Open()){int n;while((n=input.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();target.Write(buffer,0,n);}}
                            }
                            if(progress!=null)progress(++index*95/source.Entries.Count,"Corrigindo controles de video sem recodificar midias");
                        }
                    }
                    Engine.EnsureUnchanged(a);cancel.ThrowIfCancellationRequested();File.Move(temporary,final);temporary=null;result.Output=final;
                }
            }
            catch(OperationCanceledException){result.Canceled=true;result.Output=null;}
            finally{if(temporary!=null && File.Exists(temporary))File.Delete(temporary);}
            if(progress!=null)progress(result.Canceled?0:100,result.Canceled?"Correcao cancelada":"Correcao concluida");return result;
        }
    }
}
