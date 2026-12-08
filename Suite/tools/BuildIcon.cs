using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
public static class BuildIcon
{
    public static int Main(string[] args)
    {
        var sizes=new[]{16,24,32,48,64,128,256};var images=new List<byte[]>();
        using(var source=Image.FromFile(args[0]))foreach(int size in sizes)
        using(var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb))using(var g=Graphics.FromImage(bitmap))using(var s=new MemoryStream())
        {g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.DrawImage(source,0,0,size,size);bitmap.Save(s,ImageFormat.Png);images.Add(s.ToArray());}
        using(var file=File.Create(args[1]))using(var w=new BinaryWriter(file))
        {
            w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);uint offset=(uint)(6+16*sizes.Length);
            for(int i=0;i<sizes.Length;i++){w.Write((byte)(sizes[i]==256?0:sizes[i]));w.Write((byte)(sizes[i]==256?0:sizes[i]));w.Write((byte)0);w.Write((byte)0);w.Write((ushort)1);w.Write((ushort)32);w.Write((uint)images[i].Length);w.Write(offset);offset+=(uint)images[i].Length;}
            foreach(var image in images)w.Write(image);
        }
        return 0;
    }
}
