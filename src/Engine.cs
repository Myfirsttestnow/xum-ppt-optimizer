using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace PptVideoSeparador
{
    public sealed class Box
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public double Area { get { return Math.Max(0, W) * Math.Max(0, H); } }
        public double Intersection(Box b)
        {
            return Math.Max(0, Math.Min(X + W, b.X + b.W) - Math.Max(X, b.X)) *
                   Math.Max(0, Math.Min(Y + H, b.Y + b.H) - Math.Max(Y, b.Y));
        }
    }
    public sealed class VideoItem
    {
        public int Slide { get; set; }
        public bool HiddenSlide { get; set; }
        public int VideoNumber { get; set; }
        public string ShapeId { get; set; }
        public string Name { get; set; }
        public string Origin { get; set; }
        public string SourcePart { get; set; }
        public string MediaPart { get; set; }
        public string ExternalTarget { get; set; }
        public bool Embedded { get; set; }
        public bool Available { get; set; }
        public long Bytes { get; set; }
        public string Extension { get; set; }
        public string PosterPart { get; set; }
        public Box Bounds { get; set; }
        public double Coverage { get; set; }
        public int ObjectsAbove { get; set; }
        public bool Loop { get; set; }
        public bool Muted { get; set; }
        public bool FullScreen { get; set; }
        public bool ComplexGeometry { get; set; }
        public string TrimStartMs { get; set; }
        public string TrimEndMs { get; set; }
        public string SuggestedCategory { get; set; }
        public string Reason { get; set; }
        public string Category { get; set; }
        public bool Selected { get; set; }
        public string Output { get; set; }
        public string Sha256 { get; set; }
        public string ExportFormat { get; set; }
        public MediaInfo ConvertedMedia { get; set; }
        public string ConversionError { get; set; }
        public List<string> ConversionWarnings { get; set; }
        public VideoEdits Edits { get; set; }
        public bool PowerPointEditsApplied { get; set; }
        public MediaInfo OriginalMedia { get; set; }
        public ResolutionAdvice QualityAdvice { get; set; }
        public string QualityProbeError { get; set; }
        public bool MayChangeSize { get; set; }
        public RenderSettings AppliedRenderSettings { get; set; }
        public bool MainVideoCandidate { get { return Available && Embedded && Origin=="Slide" && !HiddenSlide && SuggestedCategory!="Revisar" && !ComplexGeometry && !Loop && ObjectsAbove==0 && (FullScreen || Coverage>=.95); } }
    }
    public sealed class PictureItem
    {
        public int Slide { get; set; }
        public string Name { get; set; }
        public string ShapeId { get; set; }
        public string SourcePart { get; set; }
        public string RelationshipId { get; set; }
        public string MediaPart { get; set; }
        public long Bytes { get; set; }
        public Box Bounds { get; set; }
        public double CropX { get; set; }
        public double CropY { get; set; }
        public bool KeepResolution { get; set; }
    }
    public sealed class ResolutionAdvice
    {
        public int OutputWidth { get; set; }
        public int OutputHeight { get; set; }
        public int DisplayWidth { get; set; }
        public int DisplayHeight { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double FrameRate { get; set; }
        public bool SourceTooSmall { get; set; }
        public bool KeepOriginalSize { get; set; }
        public string Summary { get; set; }
        public string Reason { get; set; }
        public string Warning { get; set; }
    }
    public sealed class Analysis
    {
        public string Source { get; set; }
        public long SourceBytes { get; set; }
        public long SourceModifiedTicks { get; set; }
        public int SlideCount { get; set; }
        public double SlideWidth { get; set; }
        public double SlideHeight { get; set; }
        public List<VideoItem> Videos { get; set; }
        public List<PictureItem> Pictures { get; set; }
        public List<string> Warnings { get; set; }
        public Analysis() { Videos = new List<VideoItem>(); Pictures = new List<PictureItem>(); Warnings = new List<string>(); }
    }
    public sealed class ExportResult
    {
        public int Exported { get; set; }
        public string Folder { get; set; }
        public string JsonReport { get; set; }
        public string CsvReport { get; set; }
        public bool Canceled { get; set; }
        public string Format { get; set; }
        public List<string> Errors { get; set; }
        public ExportResult() { Errors = new List<string>(); }
    }
    internal sealed class Relation
    {
        public string Id, Target, Type;
        public bool External;
    }
    internal sealed class Shape
    {
        public XElement Xml;
        public string Id, Name, Part, Origin;
        public int Layer, Order;
        public Box Bounds;
        public bool Complex, Hidden, VisibleContent;
    }
    internal sealed class Affine
    {
        public double A = 1, B, C, D = 1, E, F;
        public Affine Then(Affine t)
        {
            return new Affine { A=A*t.A+C*t.B, B=B*t.A+D*t.B, C=A*t.C+C*t.D,
                D=B*t.C+D*t.D, E=A*t.E+C*t.F+E, F=B*t.E+D*t.F+F };
        }
        public Box Bounds(double x, double y, double w, double h)
        {
            double[] xs = { x, x+w, x+w, x }, ys = { y, y, y+h, y+h };
            for (int i=0; i<4; i++) { double px=xs[i], py=ys[i]; xs[i]=A*px+C*py+E; ys[i]=B*px+D*py+F; }
            return new Box { X=xs.Min(), Y=ys.Min(), W=xs.Max()-xs.Min(), H=ys.Max()-ys.Min() };
        }
        public static Affine Around(double cx, double cy, double deg, bool flipH, bool flipV)
        {
            double r=deg*Math.PI/180, c=Math.Cos(r), s=Math.Sin(r), hx=flipH?-1:1, vy=flipV?-1:1;
            return new Affine { A=c*hx, B=s*hx, C=-s*vy, D=c*vy,
                E=cx-c*hx*cx+s*vy*cy, F=cy-s*hx*cx-c*vy*cy };
        }
    }
    public static class Engine
    {
        public const string Unclassified = "A classificar";
        public static readonly string[] Categories = { Unclassified, "Fundo", "Tela cheia", "Vídeo no slide", "Revisar" };
        private static readonly HashSet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { ".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mpeg", ".mpg", ".mpe", ".webm", ".asf", ".3gp", ".ogv", ".mkv", ".vob", ".ts", ".mts" };
        private static bool Is(XElement e, string name) { return e.Name.LocalName == name; }
        private static XElement Child(XElement e, string name) { return e == null ? null : e.Elements().FirstOrDefault(x=>Is(x,name)); }
        private static string Attr(XElement e, string name, string fallback = "")
        { return e == null ? fallback : (string)e.Attributes().FirstOrDefault(x=>x.Name.LocalName==name) ?? fallback; }
        private static double Num(XElement e, string name, double fallback = 0)
        { double n; return double.TryParse(Attr(e,name),NumberStyles.Float,CultureInfo.InvariantCulture,out n) ? n : fallback; }
        private static bool Yes(string s) { return s=="1" || s=="true"; }
        private static double Fraction(XElement element,string attribute)
        {
            string value=Attr(element,attribute,"0");double number;
            bool percent=value.EndsWith("%",StringComparison.Ordinal);
            if(!double.TryParse(value.TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out number))return 0;
            return number/(percent?100.0:100000.0);
        }
        private static XElement ReadXml(ZipArchive z, string part, bool required = true)
        {
            var entry=z.GetEntry(part);
            if (entry==null) { if(required)throw new InvalidDataException("Parte ausente no PPT: "+part); return null; }
            if(entry.Length>64L*1024*1024)throw new InvalidDataException("XML maior que o limite de análise: "+part);
            using(var stream=entry.Open())
            using(var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=64L*1024*1024 }))
                return XElement.Load(reader);
        }
        private static string Resolve(string source, string target)
        {
            if(string.IsNullOrWhiteSpace(target))throw new InvalidDataException("Relacionamento sem destino.");
            Uri resolved=new Uri(new Uri("https://ppt.local/"+source),target.Replace("\\","/"));
            if(resolved.Host!="ppt.local" || resolved.Scheme!="https")throw new InvalidDataException("Destino interno inválido.");
            return Uri.UnescapeDataString(resolved.AbsolutePath.TrimStart('/'));
        }
        private static Dictionary<string,Relation> Rels(ZipArchive z,string part)
        {
            int slash=part.LastIndexOf('/');
            string rel=(slash<0?"":part.Substring(0,slash+1))+"_rels/"+part.Substring(slash+1)+".rels";
            var root=ReadXml(z,rel,false);
            var result=new Dictionary<string,Relation>();
            if(root!=null)foreach(var e in root.Elements().Where(x=>Is(x,"Relationship")))
            {
                bool external=Attr(e,"TargetMode").Equals("External",StringComparison.OrdinalIgnoreCase);
                string id=Attr(e,"Id"), target=Attr(e,"Target");
                if(id.Length>0)result[id]=new Relation { Id=id, Type=Attr(e,"Type"), External=external,
                    Target=external?target:Resolve(part,target) };
            }
            return result;
        }
        private static string Related(Dictionary<string,Relation> rels,string type)
        { var r=rels.Values.FirstOrDefault(x=>!x.External && x.Type.EndsWith("/"+type,StringComparison.Ordinal));return r==null?null:r.Target; }
        private static IEnumerable<XElement> ShapeChildren(XElement tree)
        {
            foreach(var node in tree.Elements())
            {
                if(Is(node,"AlternateContent"))
                {
                    // Read one representation. PowerPoint commonly keeps a duplicate in Fallback.
                    var branch=node.Elements().FirstOrDefault(x=>Is(x,"Choice")) ?? Child(node,"Fallback");
                    if(branch!=null)foreach(var item in ShapeChildren(branch))yield return item;
                }
                else if(new[]{"sp","pic","graphicFrame","cxnSp","grpSp"}.Contains(node.Name.LocalName))yield return node;
            }
        }
        private static void Flatten(XElement tree, Affine parent, string part, string origin,int layer,
            List<Shape> list, bool inheritedComplex=false, bool inheritedHidden=false)
        {
            foreach(var node in ShapeChildren(tree))
            {
                XElement nv=node.Elements().FirstOrDefault(el=>el.Name.LocalName.StartsWith("nv",StringComparison.Ordinal));
                XElement props=Child(nv,"cNvPr");
                bool hidden=inheritedHidden || Yes(Attr(props,"hidden"));
                XElement sp=Child(node,Is(node,"grpSp")?"grpSpPr":"spPr");
                XElement xf=Child(sp,"xfrm") ?? Child(node,"xfrm");
                double x=Num(Child(xf,"off"),"x"), y=Num(Child(xf,"off"),"y");
                double w=Num(Child(xf,"ext"),"cx"), h=Num(Child(xf,"ext"),"cy");
                double rotation=Num(xf,"rot")/60000.0;
                bool fh=Yes(Attr(xf,"flipH")), fv=Yes(Attr(xf,"flipV"));
                bool complex=inheritedComplex || Math.Abs(rotation)>0.001;
                Affine own=parent.Then(Affine.Around(x+w/2,y+h/2,rotation,fh,fv));
                if(Is(node,"grpSp"))
                {
                    double cx=Num(Child(xf,"chOff"),"x"),cy=Num(Child(xf,"chOff"),"y");
                    double cw=Num(Child(xf,"chExt"),"cx",w),ch=Num(Child(xf,"chExt"),"cy",h);
                    double sx=cw==0?1:w/cw,sy=ch==0?1:h/ch;
                    Flatten(node,own.Then(new Affine { A=sx,D=sy,E=x-cx*sx,F=y-cy*sy }),part,origin,layer,list,complex,hidden);
                    continue;
                }
                bool text=node.Descendants().Any(e=>Is(e,"t") && !string.IsNullOrWhiteSpace(e.Value));
                bool hasFill=sp==null || !sp.Elements().Any(e=>Is(e,"noFill"));
                bool completelyTransparent=sp!=null && sp.Descendants().Any(e=>Is(e,"alpha") && Attr(e,"val")=="0");
                list.Add(new Shape { Xml=node, Id=Attr(props,"id"), Name=Attr(props,"name","Vídeo"), Part=part,Origin=origin,
                    Layer=layer,Order=list.Count,Bounds=own.Bounds(x,y,w,h),Complex=complex,Hidden=hidden,
                    VisibleContent=text || Is(node,"pic") || Is(node,"graphicFrame") || (hasFill && !completelyTransparent) });
            }
        }
        private static List<XElement> VideoRefs(XElement shape, Dictionary<string,Relation> rels,
            Dictionary<string,string> mime)
        {
            var refs=shape.Descendants().Where(e=>Is(e,"videoFile") || Is(e,"quickTimeFile")).ToList();
            bool audio=shape.Descendants().Any(e=>Is(e,"audioFile") || Is(e,"wavAudioFile"));
            foreach(var m in shape.Descendants().Where(e=>Is(e,"media")))
            {
                string id=Attr(m,"embed",Attr(m,"link"));Relation r; string ct;
                if(rels.TryGetValue(id,out r))
                {
                    bool knownVideo=VideoExtensions.Contains(Path.GetExtension(r.Target)) ||
                        (mime.TryGetValue(r.Target,out ct) && ct.StartsWith("video/",StringComparison.OrdinalIgnoreCase));
                    if(refs.Count>0 || (!audio && knownVideo))refs.Insert(0,m);
                }
            }
            return refs;
        }
        public static Analysis Analyze(string path, Action<int,string> progress=null)
        {
            path=Path.GetFullPath(path);
            if(!new[]{".pptx",".pptm",".ppsx",".ppsm",".potx",".potm"}.Contains(Path.GetExtension(path).ToLowerInvariant()))
                throw new InvalidDataException("Use um arquivo .pptx, .pptm, .ppsx ou .ppsm. Para .ppt antigo, salve uma cópia como .pptx no PowerPoint.");
            var before=new FileInfo(path);
            var result=new Analysis { Source=path,SourceBytes=before.Length,SourceModifiedTicks=before.LastWriteTimeUtc.Ticks };
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
            {
                var types=ReadXml(zip,"[Content_Types].xml");
                var defaults=types.Elements().Where(x=>Is(x,"Default")).ToDictionary(x=>Attr(x,"Extension"),x=>Attr(x,"ContentType"),StringComparer.OrdinalIgnoreCase);
                var mime=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(var entry in zip.Entries)
                { string ct; if(defaults.TryGetValue(Path.GetExtension(entry.FullName).TrimStart('.'),out ct))mime[entry.FullName]=ct; }
                foreach(var ov in types.Elements().Where(x=>Is(x,"Override")))mime[Attr(ov,"PartName").TrimStart('/')]=Attr(ov,"ContentType");
                const string presentation="ppt/presentation.xml";
                var root=ReadXml(zip,presentation);var pr=Rels(zip,presentation);
                result.SlideWidth=Num(Child(root,"sldSz"),"cx"); result.SlideHeight=Num(Child(root,"sldSz"),"cy");
                if(result.SlideWidth<=0 || result.SlideHeight<=0)throw new InvalidDataException("O tamanho dos slides não está definido.");
                var slides=Child(root,"sldIdLst");
                if(slides==null)throw new InvalidDataException("A apresentação não contém lista de slides.");
                var ids=slides.Elements().Where(x=>Is(x,"sldId")).ToList();result.SlideCount=ids.Count;
                var slideBox=new Box { W=result.SlideWidth,H=result.SlideHeight };
                for(int index=0;index<ids.Count;index++)
                {
                    if(progress!=null)progress((int)(100.0*index/Math.Max(1,ids.Count)),"Analisando slide "+(index+1)+" de "+ids.Count);
                    var idAttr=ids[index].Attributes().FirstOrDefault(x=>x.Name.LocalName=="id" && x.Name.NamespaceName.Length>0);
                    Relation slideRelation;
                    if(idAttr==null || !pr.TryGetValue(idAttr.Value,out slideRelation) || slideRelation.External)
                        throw new InvalidDataException("Relacionamento inválido no slide "+(index+1));
                    string part=slideRelation.Target;var slide=ReadXml(zip,part);var sr=Rels(zip,part);
                    string layoutPart=Related(sr,"slideLayout"),masterPart=null;
                    XElement layout=null,master=null;
                    if(layoutPart!=null) { layout=ReadXml(zip,layoutPart);masterPart=Related(Rels(zip,layoutPart),"slideMaster"); }
                    bool masterVisible=Attr(slide,"showMasterSp","1")!="0" && Attr(slide,"showMasterSp","true")!="false";
                    if(layout!=null && (Attr(layout,"showMasterSp")=="0" || Attr(layout,"showMasterSp")=="false"))masterVisible=false;
                    if(masterPart!=null && masterVisible)master=ReadXml(zip,masterPart);
                    var shapes=new List<Shape>();
                    if(master!=null)Flatten(Child(Child(master,"cSld"),"spTree") ?? new XElement("empty"),new Affine(),masterPart,"Slide mestre",0,shapes);
                    if(layout!=null)Flatten(Child(Child(layout,"cSld"),"spTree") ?? new XElement("empty"),new Affine(),layoutPart,"Layout",1,shapes);
                    Flatten(Child(Child(slide,"cSld"),"spTree") ?? new XElement("empty"),new Affine(),part,"Slide",2,shapes);
                    int number=0;
                    foreach(var shape in shapes)
                    {
                        var relationships=shape.Part==part?sr:Rels(zip,shape.Part);
                        var refs=VideoRefs(shape.Xml,relationships,mime);
                        if(refs.Count==0)
                        {
                            var imageRoot=shape.Part==part?slide:ReadXml(zip,shape.Part);
                            bool moves=imageRoot.Descendants().Any(n=>new[]{"animScale","animMotion","anim"}.Contains(n.Name.LocalName) && n.Descendants().Any(t=>Is(t,"spTgt") && Attr(t,"spid")==shape.Id));
                            moves|=shape.Xml.Ancestors().Any(n=>Is(n,"grpSp"));
                            foreach(var image in shape.Xml.Descendants().Where(n=>Is(n,"blip")))
                            {
                                string rid=Attr(image,"embed");Relation relation;
                                if(!relationships.TryGetValue(rid,out relation) || relation.External || zip.GetEntry(relation.Target)==null)continue;
                                var fill=image.Parent;var rect=fill==null?null:Child(fill,"srcRect");
                                result.Pictures.Add(new PictureItem { Slide=index+1,Name=shape.Name,ShapeId=shape.Id,SourcePart=shape.Part,RelationshipId=rid,MediaPart=relation.Target,Bytes=zip.GetEntry(relation.Target).Length,Bounds=shape.Bounds,CropX=1-Fraction(rect,"l")-Fraction(rect,"r"),CropY=1-Fraction(rect,"t")-Fraction(rect,"b"),KeepResolution=shape.Complex || shape.Hidden || moves || shape.Xml.Ancestors().Any(n=>Is(n,"AlternateContent")) });
                            }
                            continue;
                        }
                        // Prefer an embedded p14:media, then other available internal media, then external.
                        var candidates=new List<Relation>();
                        foreach(var reference in refs)
                        { Relation rel;string rid=Attr(reference,"embed",Attr(reference,"link"));if(relationships.TryGetValue(rid,out rel) && !candidates.Contains(rel))candidates.Add(rel); }
                        var chosen=candidates.FirstOrDefault(r=>!r.External && zip.GetEntry(r.Target)!=null) ?? candidates.FirstOrDefault();
                        bool embedded=chosen!=null && !chosen.External;
                        var mediaEntry=embedded?zip.GetEntry(chosen.Target):null;
                        var v=new VideoItem { Slide=index+1,HiddenSlide=Attr(slide,"show","1")=="0" || Attr(slide,"show")=="false",
                            VideoNumber=++number,ShapeId=shape.Id,Name=shape.Name,Origin=shape.Origin,SourcePart=shape.Part,
                            MediaPart=embedded?chosen.Target:null,ExternalTarget=chosen!=null && chosen.External?chosen.Target:null,
                            Embedded=embedded,Available=mediaEntry!=null,Bytes=mediaEntry==null?0:mediaEntry.Length,
                            Extension=SafeExtension(chosen==null?"":chosen.Target),Bounds=shape.Bounds,ComplexGeometry=shape.Complex,
                            Category=Unclassified,Selected=mediaEntry!=null };
                        var blip=shape.Xml.Descendants().FirstOrDefault(x=>Is(x,"blip")); Relation poster;
                        if(blip!=null && relationships.TryGetValue(Attr(blip,"embed"),out poster) && !poster.External)v.PosterPart=poster.Target;
                        var timingRoot=shape.Part==part?slide:ReadXml(zip,shape.Part);
                        foreach(var video in timingRoot.Descendants().Where(x=>Is(x,"video")))
                        {
                            var common=Child(video,"cMediaNode");
                            var target=common==null?null:common.Descendants().FirstOrDefault(x=>Is(x,"spTgt"));
                            if(target==null || Attr(target,"spid")!=shape.Id)continue;
                            v.FullScreen|=Yes(Attr(video,"fullScrn"));v.Muted|=Yes(Attr(common,"mute")) || Attr(common,"vol")=="0";
                            var time=Child(common,"cTn");
                            var times=new List<XElement>(); if(time!=null)times.Add(time);
                            // Loop may be set on the enclosing animation container. Do not inherit the timing root.
                            times.AddRange(video.Ancestors().Where(x=>Is(x,"par") || Is(x,"seq")).Select(x=>Child(x,"cTn")).Where(x=>x!=null && Attr(x,"nodeType")!="tmRoot"));
                            v.Loop|=times.Any(t=>Attr(t,"repeatCount")=="indefinite" || Num(t,"repeatCount")>1000 || Attr(t,"repeatDur")=="indefinite");
                        }
                        var trim=shape.Xml.Descendants().FirstOrDefault(x=>Is(x,"trim"));
                        v.TrimStartMs=Attr(trim,"st","0");v.TrimEndMs=Attr(trim,"end","0");
                        var crop=Child(Child(shape.Xml,"blipFill"),"srcRect");
                        v.Edits=new VideoEdits { CropLeft=Fraction(crop,"l"),CropRight=Fraction(crop,"r"),CropTop=Fraction(crop,"t"),CropBottom=Fraction(crop,"b") };
                        var shapeProperties=Child(shape.Xml,"spPr");var transform=Child(shapeProperties,"xfrm");
                        if(shape.Complex || Yes(Attr(transform,"flipH")) || Yes(Attr(transform,"flipV")))v.Edits.RequiresRendering.Add("rotação ou espelhamento");
                        var geom=Child(shapeProperties,"prstGeom");
                        if((geom!=null && Attr(geom,"prst")!="rect") || Child(shapeProperties,"custGeom")!=null)v.Edits.RequiresRendering.Add("recorte em forma ou máscara");
                        if(shapeProperties!=null && shapeProperties.Descendants().Any(x=>new[]{"effectDag","scene3d","sp3d"}.Contains(x.Name.LocalName) || (Is(x,"effectLst") && x.HasElements)))v.Edits.RequiresRendering.Add("efeitos visuais ou 3D");
                        var border=Child(shapeProperties,"ln");
                        if(border!=null && Child(border,"noFill")==null && Num(border,"w",1)>0)v.Edits.RequiresRendering.Add("moldura ou contorno");
                        if(blip!=null && blip.Elements().Any(x=>!new[]{"extLst"}.Contains(x.Name.LocalName)))v.Edits.RequiresRendering.Add("cor, brilho, contraste ou transparência");
                        var stretch=Child(Child(shape.Xml,"blipFill"),"stretch");var fillRect=Child(stretch,"fillRect");
                        if(fillRect!=null && new[]{"l","r","t","b"}.Any(key=>Fraction(fillRect,key)!=0))v.Edits.RequiresRendering.Add("enquadramento com margens");
                        if(timingRoot.Descendants().Any(x=>new[]{"animEffect","animMotion","animRot","animScale","animClr","anim"}.Contains(x.Name.LocalName) && x.Descendants().Any(t=>Is(t,"spTgt") && Attr(t,"spid")==shape.Id)))v.Edits.RequiresRendering.Add("animações no objeto");
                        var sizeTargets=new HashSet<string>(new[]{shape.Id}.Concat(shape.Xml.Ancestors().Where(x=>Is(x,"grpSp")).Select(x=>Attr(x.Elements().Where(n=>n.Name.LocalName.StartsWith("nv",StringComparison.Ordinal)).SelectMany(n=>n.Elements()).FirstOrDefault(n=>Is(n,"cNvPr")),"id"))));
                        v.MayChangeSize=timingRoot.Descendants().Any(x=>new[]{"animScale","animMotion","anim"}.Contains(x.Name.LocalName) && x.Descendants().Any(t=>Is(t,"spTgt") && sizeTargets.Contains(Attr(t,"spid"))));
                        v.Coverage=Math.Round(Math.Min(1,shape.Bounds.Intersection(slideBox)/slideBox.Area),4);
                        v.ObjectsAbove=shapes.Count(s=>!s.Hidden && s.VisibleContent && s.Order>shape.Order &&
                            s.Bounds.Intersection(slideBox)>0 && s.Bounds.Intersection(shape.Bounds)>slideBox.Area*0.0001);
                        Suggest(v,shape.Hidden);
                        result.Videos.Add(v);
                    }
                    // Include raster slide backgrounds, not only picture objects.
                    foreach(var background in slide.Descendants().Where(n=>Is(n,"bgPr")).SelectMany(n=>n.Descendants().Where(b=>Is(b,"blip"))))
                    {
                        string rid=Attr(background,"embed");Relation rel;
                        if(sr.TryGetValue(rid,out rel) && !rel.External && zip.GetEntry(rel.Target)!=null)result.Pictures.Add(new PictureItem { Slide=index+1,Name="Fundo do slide",ShapeId="background",SourcePart=part,RelationshipId=rid,MediaPart=rel.Target,Bytes=zip.GetEntry(rel.Target).Length,Bounds=slideBox,CropX=1,CropY=1 });
                    }
                }
                var referenced=new HashSet<string>(result.Videos.Where(v=>v.Embedded).Select(v=>v.MediaPart));
                int unused=zip.Entries.Count(e=>!referenced.Contains(e.FullName) && e.FullName.StartsWith("ppt/media/",StringComparison.Ordinal) &&
                    (VideoExtensions.Contains(Path.GetExtension(e.FullName)) || (mime.ContainsKey(e.FullName) && mime[e.FullName].StartsWith("video/",StringComparison.OrdinalIgnoreCase))));
                if(unused>0)result.Warnings.Add(unused+" mídia(s) de vídeo sem vínculo com os slides visíveis à análise. Elas não entram na exportação por slide.");
            }
            EnsureUnchanged(result);
            if(result.Videos.Any(v=>!v.Embedded))result.Warnings.Add("Vídeos vinculados/online são listados, mas não são baixados nem copiados. Incorpore-os no PowerPoint para extrair.");
            if(result.Videos.Any(v=>v.Origin!="Slide"))result.Warnings.Add("Vídeos do mestre/layout são listados por slide que os herda. Confirme a presença deles na apresentação.");
            if(result.Videos.Any(v=>v.TrimStartMs!="0" || v.TrimEndMs!="0" || v.Edits.HasCrop))result.Warnings.Add("Há cortes/recortes. Ao converter, marque Aplicar cortes e recorte do PPT para preservá-los. O modo Original recupera o arquivo completo.");
            if(progress!=null)progress(100,"Análise concluída");
            return result;
        }
        private static void Suggest(VideoItem v,bool hidden)
        {
            if(!v.Available) {v.SuggestedCategory="Revisar";v.Reason=v.Embedded?"Mídia incorporada ausente no arquivo.":"Vídeo vinculado/online; não está incorporado no PPT.";return;}
            if(hidden || v.ComplexGeometry || v.Bounds.Area==0) {v.SuggestedCategory="Revisar";v.Reason="Objeto oculto, sem tamanho próprio ou com rotação. Confira no PowerPoint.";return;}
            if(v.FullScreen) {v.SuggestedCategory="Tela cheia";v.Reason="Opção Reproduzir em tela cheia ativada no PowerPoint.";return;}
            if(v.Origin!="Slide") {v.SuggestedCategory="Fundo";v.Reason="Vídeo herdado do mestre/layout; confirme sua função.";return;}
            if(v.Coverage>=0.90 && v.ObjectsAbove>0) {v.SuggestedCategory="Fundo";v.Reason="Ocupa o slide e há objetos sobre ele. A ordem das animações pode alterar essa leitura.";return;}
            if(v.Coverage>=0.90 && v.Loop && v.Muted) {v.SuggestedCategory="Fundo";v.Reason="Ocupa o slide, repete e está sem som.";return;}
            if(v.Coverage>=0.90 && v.Loop) {v.SuggestedCategory="Revisar";v.Reason="Ocupa o slide e repete; pode ser fundo ou vídeo principal.";return;}
            if(v.Coverage>=0.90) {v.SuggestedCategory="Tela cheia";v.Reason="Ocupa pelo menos 90% da área do slide e não há objetos sobre ele.";return;}
            if(v.Coverage<=0) {v.SuggestedCategory="Revisar";v.Reason="Vídeo fora da área do slide.";return;}
            v.SuggestedCategory="Vídeo no slide";v.Reason="Ocupa apenas parte do slide e não tem reprodução em tela cheia ativada.";
        }
        private static string SafeExtension(string target)
        {
            string clean=target.Split('?','#')[0];string ext=Path.GetExtension(clean).ToLowerInvariant();
            return VideoExtensions.Contains(ext)?ext:".bin";
        }
        public static void EnsureUnchanged(Analysis a)
        {
            var f=new FileInfo(a.Source);
            if(!f.Exists || f.Length!=a.SourceBytes || f.LastWriteTimeUtc.Ticks!=a.SourceModifiedTicks)
                throw new IOException("O PPT mudou desde a análise. Clique em Analisar novamente antes de exportar.");
        }
        public static byte[] ReadPoster(Analysis a,VideoItem v)
        {
            if(string.IsNullOrEmpty(v.PosterPart))return null;
            EnsureUnchanged(a);
            using(var f=new FileStream(a.Source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var z=new ZipArchive(f,ZipArchiveMode.Read))
            { var e=z.GetEntry(v.PosterPart);if(e==null || e.Length>16*1024*1024)return null;
                using(var s=e.Open())using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();} }
        }
        public static string Json(object obj)
        { return new JavaScriptSerializer { MaxJsonLength=int.MaxValue,RecursionLimit=100 }.Serialize(obj); }
        public static void SaveJsonNew(string path,object obj)
        { using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(Json(obj)); }
        public static string SafeName(string name,int max=100)
        {
            var invalid=Path.GetInvalidFileNameChars();
            string clean=new string(name.Select(c=>invalid.Contains(c) || char.IsControl(c)?'_':c).ToArray()).Trim().TrimEnd('.');
            if(clean.Length==0)clean="Apresentacao";
            if(clean.Length>max)clean=clean.Substring(0,max).TrimEnd('.',' ');
            return clean;
        }
        private static string Tag(string category)
        { return category=="Fundo"?"fundo":category=="Tela cheia"?"tela_cheia":category=="Vídeo no slide"?"no_slide":"revisar"; }
        private static string Unique(string path)
        {
            if(!File.Exists(path) && !Directory.Exists(path))return path;
            string dir=Path.GetDirectoryName(path),name=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);
            for(int i=2;;i++){string candidate=Path.Combine(dir,name+"_"+i+ext);if(!File.Exists(candidate) && !Directory.Exists(candidate))return candidate;}
        }
        private static string Csv(string s)
        { s=s??"";if(s.Length>0 && "=+-@\t\r".IndexOf(s[0])>=0)s="'"+s;return "\""+s.Replace("\"","\"\"")+"\""; }
        public static ExportResult Export(Analysis a,bool subfolders,Action<int,string> progress=null)
        { return Export(a,new ExportOptions { Subfolders=subfolders },progress,CancellationToken.None); }
        public static ExportResult Export(Analysis a,ExportOptions options,Action<int,string> progress=null,CancellationToken cancel=default(CancellationToken))
        {
            EnsureUnchanged(a);
            var selected=a.Videos.Where(v=>v.Selected).ToList();
            if(selected.Count==0)throw new InvalidOperationException("Marque ao menos um vídeo para exportar.");
            if(selected.Any(v=>!v.Available || !v.Embedded))throw new InvalidOperationException("Desmarque os vídeos vinculados ou indisponíveis.");
            if(selected.Any(v=>!Categories.Skip(1).Contains(v.Category)))throw new InvalidOperationException("Classifique todos os vídeos marcados antes de exportar.");
            VideoConverter.Prepare(options,cancel);
            string folder=Path.GetDirectoryName(a.Source),baseName=SafeName(Path.GetFileNameWithoutExtension(a.Source));
            var result=new ExportResult { Folder=folder,Format=options.Format };
            var completedMedia=new Dictionary<string,VideoItem>();
            foreach(var v in a.Videos){v.Output=null;v.Sha256=null;v.ExportFormat=null;v.ConvertedMedia=null;v.ConversionError=null;v.ConversionWarnings=new List<string>();v.PowerPointEditsApplied=false;v.AppliedRenderSettings=null;}
            using(var file=new FileStream(a.Source,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read))
            {
                EnsureUnchanged(a);
                for(int i=0;i<selected.Count;i++)
                {
                    if(cancel.IsCancellationRequested){result.Canceled=true;break;}
                    var v=selected[i];string tmp=null,converted=null,rendered=null;
                    if(progress!=null)progress((int)(100.0*i/selected.Count),"Exportando slide "+v.Slide+" ("+(i+1)+"/"+selected.Count+")");
                    try
                    {
                        var entry=zip.GetEntry(v.MediaPart);if(entry==null)throw new InvalidDataException("Mídia ausente: "+v.MediaPart);
                        string destination=folder;
                        if(options.Subfolders){destination=Path.Combine(folder,baseName+"_videos",Tag(v.Category));Directory.CreateDirectory(destination);}
                        string extension=options.Extension(v.Extension);
                        string codecTag=options.Format=="original"?"":"_"+options.Format;
                        string name=baseName+"_slide_"+v.Slide.ToString("D3")+"_"+Tag(v.Category)+"_"+v.VideoNumber.ToString("D2")+codecTag+extension;
                        string output=Unique(Path.Combine(destination,name));tmp=Path.Combine(destination,".pptvideo-"+Guid.NewGuid().ToString("N")+v.Extension);
                        bool native=options.Render!=null && options.Render.Enabled;
                        string conversionKey=v.MediaPart+(native?"|native|"+v.Slide+"|"+v.ShapeId+"|"+Json(options.Render):options.ApplyPowerPointEdits?"|"+Json(v.Edits)+"|"+v.TrimStartMs+"|"+v.TrimEndMs:"");
                        VideoItem cached;
                        if(options.Format!="original" && completedMedia.TryGetValue(conversionKey,out cached))
                        {
                            // Repeated media has the same full source; each occurrence still gets its own slide filename.
                            using(var input=new FileStream(cached.Output,FileMode.Open,FileAccess.Read))
                            using(var dest=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
                            {byte[] buffer=new byte[1024*1024];int read;while((read=input.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();dest.Write(buffer,0,read);}}
                            v.Sha256=cached.Sha256;v.ConvertedMedia=cached.ConvertedMedia;v.ExportFormat=options.Format;
                            v.PowerPointEditsApplied=cached.PowerPointEditsApplied;
                            v.AppliedRenderSettings=cached.AppliedRenderSettings;
                            v.ConversionWarnings.AddRange(cached.ConversionWarnings);File.Move(tmp,output);tmp=null;v.Output=output;result.Exported++;continue;
                        }
                        using(var input=entry.Open())
                        using(var dest=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
                        using(var sha=SHA256.Create())
                        {
                            byte[] buffer=new byte[1024*1024];int read;long written=0;
                            while((read=input.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();dest.Write(buffer,0,read);sha.TransformBlock(buffer,0,read,buffer,0);written+=read;}
                            sha.TransformFinalBlock(new byte[0],0,0);
                            if(written!=entry.Length)throw new IOException("A cópia ficou incompleta.");
                            v.Sha256=BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
                        }
                        if(options.Format!="original")
                        {
                            converted=Path.Combine(destination,".pptvideo-"+Guid.NewGuid().ToString("N")+extension);
                            int itemIndex=i;
                            string conversionInput=tmp;var conversionOptions=options;
                            if(native)
                            {
                                rendered=Path.Combine(destination,".pptvideo-"+Guid.NewGuid().ToString("N")+".render.mp4");
                                var source=VideoConverter.Probe(tmp,options,cancel);
                                PowerPointRenderer.Render(a,v,source,rendered,options.Render,cancel,delegate(int pct,string stage)
                                {if(progress!=null)progress((int)((itemIndex+pct/200.0)*100/selected.Count),stage+" — slide "+v.Slide);},v.ConversionWarnings);
                                conversionInput=rendered;conversionOptions=new ExportOptions { Format=options.Format,FFmpegPath=options.FFmpegPath,FFprobePath=options.FFprobePath,ApplyPowerPointEdits=false };
                                v.AppliedRenderSettings=options.Render;
                            }
                            v.ConvertedMedia=VideoConverter.ConvertFile(conversionInput,converted,conversionOptions,cancel,delegate(int pct,string stage)
                            {double fraction=native?0.5+pct/200.0:pct/100.0;if(progress!=null)progress((int)((itemIndex+fraction)*100/selected.Count),stage+" — slide "+v.Slide+" ("+(itemIndex+1)+"/"+selected.Count+") "+pct+"%");},v.ConversionWarnings,native?null:v);
                            cancel.ThrowIfCancellationRequested();
                            using(var stream=new FileStream(converted,FileMode.Open,FileAccess.Read))using(var sha=SHA256.Create())
                                v.Sha256=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
                            File.Move(converted,output);converted=null;
                            v.Output=output;v.ExportFormat=options.Format;v.PowerPointEditsApplied=native || options.ApplyPowerPointEdits;result.Exported++;completedMedia[conversionKey]=v;continue;
                        }
                        cancel.ThrowIfCancellationRequested();v.ExportFormat=options.Format;
                        File.Move(tmp,output);tmp=null;v.Output=output;result.Exported++;
                    }
                    catch(OperationCanceledException){v.Sha256=null;result.Canceled=true;break;}
                    catch(Exception ex){v.Sha256=null;v.ConversionError=ex.Message;result.Errors.Add("Slide "+v.Slide+" / "+v.Name+": "+ex.Message);}
                    finally
                    {
                        foreach(string temp in new[]{tmp,converted,rendered})if(temp!=null && File.Exists(temp))try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                }
            }
            string reportBase=Path.Combine(folder,baseName+"_videos_relatorio");
            try
            {
                string csvPath=Unique(reportBase+".csv");
                using(var stream=new FileStream(csvPath,FileMode.CreateNew,FileAccess.Write))
                using(var w=new StreamWriter(stream,new UTF8Encoding(true)))
                {
                    w.WriteLine("Slide;Slide oculto;Video;Objeto;Origem;Incorporado;Disponivel;Classificacao;Sugestao;Motivo;Cobertura;Loop;Sem som;Tela cheia PPT;Corte inicio ms;Corte final ms;Bytes;Exportado;SHA256;Vinculo externo;Formato exportado;Codec;Avisos conversao;Erro conversao");
                    foreach(var v in a.Videos)w.WriteLine(string.Join(";",new[]{v.Slide.ToString(),v.HiddenSlide.ToString(),v.VideoNumber.ToString(),v.Name,v.Origin,v.Embedded.ToString(),v.Available.ToString(),v.Category,v.SuggestedCategory,v.Reason,v.Coverage.ToString("P1",CultureInfo.GetCultureInfo("pt-BR")),v.Loop.ToString(),v.Muted.ToString(),v.FullScreen.ToString(),v.TrimStartMs,v.TrimEndMs,v.Bytes.ToString(),v.Output,v.Sha256,v.ExternalTarget,v.ExportFormat,v.ConvertedMedia==null?"":v.ConvertedMedia.Codec,string.Join(" | ",v.ConversionWarnings),v.ConversionError}.Select(Csv)));
                }
                result.CsvReport=csvPath;
            }
            catch(Exception ex){result.Errors.Add("Não foi possível salvar o relatório CSV: "+ex.Message);}
            try
            {
                string jsonPath=Unique(reportBase+".json");
                SaveJsonNew(jsonPath,new { Version="1.2.0",CreatedUtc=DateTime.UtcNow.ToString("o"),Format=options.Format,ApplyPowerPointEdits=options.ApplyPowerPointEdits,Canceled=result.Canceled,Analysis=a,Exported=result.Exported,Errors=result.Errors });result.JsonReport=jsonPath;
            }
            catch(Exception ex){result.Errors.Add("Não foi possível salvar o relatório JSON: "+ex.Message);}
            if(progress!=null)progress(result.Canceled?0:100,result.Canceled?"Cancelado; arquivos concluídos foram preservados":"Exportação concluída");return result;
        }
    }
}
