using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace PptVideoSeparador
{
    public sealed class PicturePlan
    {
        public string MediaPart { get; set; }
        public string Name { get; set; }
        public int[] Slides { get; set; }
        public long Bytes { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int TargetWidth { get; set; }
        public int TargetHeight { get; set; }
        public string Format { get; set; }
        public bool ResizeAllowed { get; set; }
        public bool Selected { get; set; }
        public bool Eligible { get; set; }
        public string Reason { get; set; }
        public bool Resize { get { return ResizeAllowed && TargetWidth<Width && TargetHeight<Height; } }
    }
    public sealed class PictureChange
    {
        public string OldMedia { get; set; }
        public string NewMedia { get; set; }
        internal string Path { get; set; }
        public string ContentType { get; set; }
        public int[] Slides { get; set; }
        public long OriginalBytes { get; set; }
        public long NewBytes { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool PixelsUnchanged { get; set; }
        public string Status { get; set; }
        public string Detail { get; set; }
    }
    public static class PictureOptimizer
    {
        private static readonly byte[] PngSignature={137,80,78,71,13,10,26,10};
        private static uint Read32(Stream s){var b=new byte[4];if(s.Read(b,0,4)!=4)throw new InvalidDataException("PNG incompleto.");return ((uint)b[0]<<24)|((uint)b[1]<<16)|((uint)b[2]<<8)|b[3];}
        private static void Write32(Stream s,uint n){s.WriteByte((byte)(n>>24));s.WriteByte((byte)(n>>16));s.WriteByte((byte)(n>>8));s.WriteByte((byte)n);}
        private static string Type(Stream s){var b=new byte[4];if(s.Read(b,0,4)!=4)throw new InvalidDataException("PNG incompleto.");return System.Text.Encoding.ASCII.GetString(b);}
        private static XElement Read(ZipArchive z,string path){using(var s=z.GetEntry(path).Open())using(var r=XmlReader.Create(s,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null }))return XElement.Load(r);}
        private static string Resolve(string source,string target){return Uri.UnescapeDataString(new Uri(new Uri("https://ppt.local/"+source),target).AbsolutePath.TrimStart('/'));}
        private static string RelSource(string part){int n=part.LastIndexOf("/_rels/",StringComparison.Ordinal);return n<0?"":part.Substring(0,n+1)+part.Substring(n+7,part.Length-n-12);}
        private static void Copy(Stream src,Stream dst,long count,CancellationToken cancel)
        {var b=new byte[65536];while(count>0){cancel.ThrowIfCancellationRequested();int n=src.Read(b,0,(int)Math.Min(count,b.Length));if(n==0)throw new InvalidDataException("Imagem incompleta.");dst.Write(b,0,n);count-=n;}}
        public static List<PicturePlan> Inspect(Analysis a,int outputWidth,int outputHeight,CancellationToken cancel=default(CancellationToken),Action<int,string> progress=null)
        {
            if(outputWidth<320 || outputWidth>32768 || outputHeight<180 || outputHeight>32768)throw new ArgumentException("Saída de apresentação inválida.");
            Engine.EnsureUnchanged(a);var plans=new List<PicturePlan>();var groups=a.Pictures.GroupBy(p=>p.MediaPart).ToList();
            string staging=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"PptPictures-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
            try
            {
                using(var f=File.OpenRead(a.Source))using(var z=new ZipArchive(f,ZipArchiveMode.Read))
                {
                    var refs=new Dictionary<string,List<string>>();
                    foreach(var e in z.Entries.Where(e=>e.FullName.EndsWith(".rels",StringComparison.Ordinal)))
                    foreach(var rel in Read(z,e.FullName).Elements().Where(r=>(string)r.Attribute("TargetMode")!="External" && ((string)r.Attribute("Type")??"").EndsWith("/image",StringComparison.Ordinal)))
                    {string part=Resolve(RelSource(e.FullName),(string)rel.Attribute("Target"));List<string> uses;if(!refs.TryGetValue(part,out uses))refs[part]=uses=new List<string>();uses.Add(RelSource(e.FullName)+"|"+(string)rel.Attribute("Id"));}
                    for(int index=0;index<groups.Count;index++)
                    {
                        cancel.ThrowIfCancellationRequested();var group=groups[index];var first=group.First();var p=new PicturePlan { MediaPart=group.Key,Name=first.Name,Slides=group.Select(x=>x.Slide).Distinct().OrderBy(n=>n).ToArray(),Bytes=first.Bytes,Format="Preservada" };plans.Add(p);
                        string ext=System.IO.Path.GetExtension(group.Key).ToLowerInvariant(),path=System.IO.Path.Combine(staging,"source"+ext);
                        try
                        {
                            if(new[]{".svg",".emf",".wmf",".tif",".tiff",".gif"}.Contains(ext)){p.Reason="Vetor, imagem animada ou formato especial: preservado.";continue;}
                            using(var src=z.GetEntry(group.Key).Open())using(var dst=File.Create(path))Copy(src,dst,first.Bytes,cancel);
                            bool color=false,orientation=false,animated=false,cmyk=false;
                            using(var src=File.OpenRead(path))
                            {
                                var head=new byte[8];src.Read(head,0,8);
                                if(head.SequenceEqual(PngSignature))
                                {
                                    p.Format="PNG";
                                    while(src.Position<src.Length)
                                    {
                                        uint length=Read32(src);string type=Type(src);long end=src.Position+length+4;if(end>src.Length)throw new InvalidDataException("PNG inválido.");
                                        if(type=="IHDR"){p.Width=checked((int)Read32(src));p.Height=checked((int)Read32(src));if(src.ReadByte()>8)color=true;}
                                        if(new[]{"iCCP","gAMA","cHRM","sRGB"}.Contains(type))color=true;
                                        if(type=="eXIf")orientation=true;if(type=="acTL")animated=true;src.Position=end;
                                    }
                                }
                                else
                                {
                                    src.Position=0;using(var image=Image.FromStream(src,false,false))
                                    {
                                        p.Width=image.Width;p.Height=image.Height;p.Format=image.RawFormat.Guid==ImageFormat.Jpeg.Guid?"JPEG":"Preservada";
                                        color=image.PropertyIdList.Contains(0x8773);cmyk=(((ImageFlags)image.Flags)&(ImageFlags.ColorSpaceCmyk|ImageFlags.ColorSpaceYcck))!=0;
                                        if(image.PropertyIdList.Contains(0x112)){var bytes=image.GetPropertyItem(0x112).Value;orientation=bytes.Length<2 || BitConverter.ToUInt16(bytes,0)!=1;}
                                    }
                                    if(p.Format=="JPEG"){bool rawProfile,rawCmyk;JpegMetadata(path,out rawProfile,out rawCmyk);color|=rawProfile;cmyk|=rawCmyk;}
                                }
                            }
                            if(p.Width<=0 || p.Height<=0)throw new InvalidDataException("Dimensões da imagem não identificadas.");
                            var modeled=new HashSet<string>(group.Select(x=>x.SourcePart+"|"+x.RelationshipId));List<string> owners;
                            bool unknown=refs.TryGetValue(group.Key,out owners) && owners.Any(o=>!modeled.Contains(o));
                            unknown|=a.Videos.Any(v=>v.PosterPart==group.Key);
                            bool protect=color || orientation || cmyk || animated || unknown || group.Any(x=>x.KeepResolution || x.Bounds==null || x.Bounds.Area<=0 || x.CropX<=0 || x.CropY<=0 || x.CropX>1 || x.CropY>1);
                            double fit=Math.Min(outputWidth/Math.Max(1,a.SlideWidth),outputHeight/Math.Max(1,a.SlideHeight));
                            double ratio=protect?1:Math.Min(1,group.Max(x=>Math.Max(x.Bounds.W*fit/(p.Width*x.CropX),x.Bounds.H*fit/(p.Height*x.CropY)))*2);
                            if(ratio>.8)ratio=1;
                            p.ResizeAllowed=!protect && (long)p.Width*p.Height<=120000000;
                            p.TargetWidth=p.ResizeAllowed?Math.Min(p.Width,Math.Max(1,(int)Math.Ceiling(p.Width*ratio))):p.Width;
                            p.TargetHeight=p.ResizeAllowed?Math.Min(p.Height,Math.Max(1,(int)Math.Ceiling(p.Height*ratio))):p.Height;
                            p.Eligible=!animated && (p.Format=="PNG" || (p.Format=="JPEG" && p.Resize));p.Selected=p.Eligible;
                            p.Reason=animated?"PNG animado: preservado.":p.Resize?"Redução conservadora, mantendo pelo menos 2x os pixels necessários na maior utilização, incluindo recortes.":
                                color || cmyk?"Cor/perfil de cor protegido. PNG: só compactação sem alterar pixels; JPEG: preservado.":unknown?"Há uso em miniaturas, notas ou partes não modeladas: resolução preservada.":"Resolução preservada. PNG pode ser compactado sem mudar pixels; JPEG não será recomprimido.";
                            if(animated)p.Selected=false;
                        }
                        catch(OperationCanceledException){throw;}
                        catch(Exception ex){p.Eligible=false;p.Selected=false;p.Reason="Preservada: "+ex.Message;}
                        finally{if(File.Exists(path))File.Delete(path);}
                        if(progress!=null)progress((index+1)*100/Math.Max(1,groups.Count),"Analisando imagens ("+(index+1)+"/"+groups.Count+")");
                    }
                }
                Engine.EnsureUnchanged(a);return plans;
            }
            finally{foreach(var file in Directory.GetFiles(staging))try{File.Delete(file);}catch(IOException){}try{Directory.Delete(staging,false);}catch(IOException){}}
        }
        public static PictureChange Convert(ZipArchive zip,PicturePlan plan,bool allowResize,string staging,ExportOptions tools,CancellationToken cancel)
        {
            var change=new PictureChange { OldMedia=plan.MediaPart,Slides=plan.Slides,OriginalBytes=plan.Bytes,Status="Mantida",Width=plan.Width,Height=plan.Height };
            if(!plan.Eligible){change.Detail=plan.Reason;return change;}
            string input=System.IO.Path.Combine(staging,Guid.NewGuid().ToString("N")+(plan.Format=="JPEG"?".jpg":plan.Format=="PNG"?".png":System.IO.Path.GetExtension(plan.MediaPart)));
            using(var src=zip.GetEntry(plan.MediaPart).Open())using(var dst=File.Create(input))Copy(src,dst,plan.Bytes,cancel);
            bool resize=allowResize && plan.Resize;string ext=plan.Format=="PNG"?".png":".jpg",output=System.IO.Path.Combine(staging,Guid.NewGuid().ToString("N")+ext);
            if(resize)
            {
                if(plan.Format=="PNG")
                {
                    using(var stream=File.OpenRead(input))using(var image=Image.FromStream(stream,false,false))using(var target=new Bitmap(plan.TargetWidth,plan.TargetHeight,PixelFormat.Format32bppArgb))
                    using(var graphics=Graphics.FromImage(target))using(var attrs=new ImageAttributes())
                    {graphics.CompositingMode=CompositingMode.SourceCopy;graphics.CompositingQuality=CompositingQuality.HighQuality;graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;attrs.SetWrapMode(WrapMode.TileFlipXY);graphics.DrawImage(image,new Rectangle(0,0,target.Width,target.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attrs);target.Save(output,ImageFormat.Png);}
                }
                else if(plan.Format=="JPEG")VideoConverter.Run(tools.FFmpegPath,new[]{"-hide_banner","-nostdin","-v","error","-n","-i",input,"-vf","scale="+plan.TargetWidth+":"+plan.TargetHeight+":flags=lanczos","-frames:v","1","-c:v","mjpeg","-q:v","1","-pix_fmt","yuvj444p",output},cancel,null);
                else {change.Detail="Formato preservado.";return change;}
                change.Width=plan.TargetWidth;change.Height=plan.TargetHeight;change.PixelsUnchanged=false;
                using(var checkStream=File.OpenRead(output))using(var check=Image.FromStream(checkStream,false,true))if(check.Width!=change.Width || check.Height!=change.Height)throw new InvalidDataException("As dimensões da imagem convertida não conferem.");
            }
            else if(plan.Format=="PNG")
            {LosslessPng(input,output,staging,cancel);change.PixelsUnchanged=true;}
            else {change.Detail="JPEG preservado: redução de resolução não selecionada.";return change;}
            change.NewBytes=new FileInfo(output).Length;
            if(change.NewBytes>=change.OriginalBytes){change.Detail="Não gerou um arquivo menor; original preservado.";return change;}
            change.Status="Substituída";change.Path=output;change.NewMedia="ppt/media/pptImage_"+Guid.NewGuid().ToString("N")+ext;change.ContentType=plan.Format=="PNG"?"image/png":"image/jpeg";
            change.Detail=change.PixelsUnchanged?"PNG compactado com pixels e demais blocos preservados.":"Resolução reduzida com margem de 2x; revisar visualmente na saída do evento.";
            return change;
        }
        private static void LosslessPng(string input,string output,string staging,CancellationToken cancel)
        {
            string idat=System.IO.Path.Combine(staging,Guid.NewGuid().ToString("N")+".idat"),packed=idat+".new";
            try
            {
                using(var source=File.OpenRead(input))using(var data=File.Create(idat))
                {source.Position=8;while(source.Position<source.Length){uint n=Read32(source);string type=Type(source);if(type=="IDAT")Copy(source,data,n,cancel);else source.Position+=n;source.Position+=4;}}
                using(var source=File.OpenRead(idat))using(var dest=File.Create(packed))
                {
                    int cmf=source.ReadByte(),flags=source.ReadByte();if(cmf<0 || flags<0 || (cmf*256+flags)%31!=0 || (flags&32)!=0)throw new InvalidDataException("PNG com compressão não suportada.");
                    dest.WriteByte(0x78);dest.WriteByte(0x9c);uint s1=1,s2=0;long total=0;
                    using(var inflater=new DeflateStream(source,CompressionMode.Decompress,true))using(var deflater=new DeflateStream(dest,CompressionLevel.Optimal,true))
                    {var buffer=new byte[65536];int n;while((n=inflater.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();total+=n;if(total>512L*1024*1024)throw new InvalidDataException("PNG excede o limite conservador de processamento.");deflater.Write(buffer,0,n);for(int i=0;i<n;i++){s1=(s1+buffer[i])%65521;s2=(s2+s1)%65521;}}}
                    source.Position=source.Length-4;uint original=Read32(source),actual=(s2<<16)|s1;if(original!=actual)throw new InvalidDataException("Checksum do PNG original não confere.");Write32(dest,actual);
                }
                using(var source=File.OpenRead(input))using(var dest=File.Create(output))
                {
                    Copy(source,dest,8,cancel);bool inserted=false;
                    while(source.Position<source.Length)
                    {
                        long begin=source.Position;uint n=Read32(source);string type=Type(source);
                        if(type!="IDAT"){source.Position=begin;Copy(source,dest,n+12L,cancel);continue;}
                        source.Position+=n+4;if(inserted)continue;inserted=true;
                        using(var data=File.OpenRead(packed)){Write32(dest,checked((uint)data.Length));var tag=System.Text.Encoding.ASCII.GetBytes("IDAT");dest.Write(tag,0,4);uint crc=0xffffffff;foreach(byte b in tag)crc=UpdateCrc(crc,b);var buffer=new byte[65536];int count;while((count=data.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();dest.Write(buffer,0,count);for(int i=0;i<count;i++)crc=UpdateCrc(crc,buffer[i]);}Write32(dest,crc^0xffffffff);}
                    }
                }
            }
            finally{if(File.Exists(idat))File.Delete(idat);if(File.Exists(packed))File.Delete(packed);}
        }
        private static readonly uint[] CrcTable=CreateCrcTable();
        private static void JpegMetadata(string path,out bool profile,out bool cmyk)
        {
            profile=false;cmyk=false;using(var f=File.OpenRead(path))
            {
                if(f.ReadByte()!=255 || f.ReadByte()!=216)return;
                while(f.Position<f.Length)
                {
                    int b;do{b=f.ReadByte();}while(b>=0 && b!=255);if(b<0)break;do{b=f.ReadByte();}while(b==255);if(b<0 || b==218 || b==217)break;
                    if(b==1 || (b>=208 && b<=215))continue;int hi=f.ReadByte(),lo=f.ReadByte();if(hi<0 || lo<0)break;int n=(hi<<8)+lo-2;long start=f.Position;if(n<0 || start+n>f.Length)break;
                    if(b==226 && n>=12){var tag=new byte[12];f.Read(tag,0,12);if(System.Text.Encoding.ASCII.GetString(tag)=="ICC_PROFILE\0")profile=true;}
                    if(new[]{192,193,194,195,197,198,199,201,202,203,205,206,207}.Contains(b) && n>=6){f.Position=start+5;if(f.ReadByte()==4)cmyk=true;}
                    f.Position=start+n;
                }
            }
        }
        private static uint[] CreateCrcTable(){var table=new uint[256];for(uint i=0;i<256;i++){uint c=i;for(int j=0;j<8;j++)c=(c&1)!=0?0xedb88320^(c>>1):c>>1;table[i]=c;}return table;}
        private static uint UpdateCrc(uint crc,byte b){return CrcTable[(crc^b)&255]^(crc>>8);}
    }
}
