using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using PptVideoSeparador;

public static class NativeRenderSmoke
{
    private static void Release(object o){if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
    [STAThread]
    public static int Main(string[] args)
    {
        object app=null,pres=null;
        try
        {
            string folder=Path.GetFullPath(args[0]);Directory.CreateDirectory(folder);
            string input=Path.GetFullPath(args[1]);
            try{app=Marshal.GetActiveObject("PowerPoint.Application");}catch(COMException){app=Activator.CreateInstance(Type.GetTypeFromProgID("PowerPoint.Application"));}
            dynamic ppt=app;pres=ppt.Presentations.Add(0);dynamic p=pres;
            p.PageSetup.SlideWidth=640f;p.PageSetup.SlideHeight=360f;
            dynamic first=p.Slides.Add(1,12);Release(first);
            dynamic slide=p.Slides.Add(2,12);
            dynamic movie=slide.Shapes.AddMediaObject2(input,0,-1,0f,0f,640f,360f);
            movie.AnimationSettings.PlaySettings.PlayOnEntry=-1;
            movie.MediaFormat.StartPoint=200;movie.MediaFormat.EndPoint=900;
            movie.PictureFormat.CropLeft=32f;movie.PictureFormat.CropRight=32f;
            movie.PictureFormat.Brightness=0.7f;movie.Rotation=10f;
            movie.Line.Visible=-1;movie.Line.Weight=6f;movie.Line.ForeColor.RGB=255;
            dynamic text=slide.Shapes.AddTextbox(1,40f,50f,300f,50f);text.TextFrame.TextRange.Text="MARCA DE TESTE";
            text.TextFrame.TextRange.Font.Size=30f;text.TextFrame.TextRange.Font.Color.RGB=16777215;
            dynamic effect=slide.TimeLine.MainSequence.AddEffect(text,1,0,1);Release(effect);
            slide.FollowMasterBackground=0;slide.Background.Fill.Solid();slide.Background.Fill.ForeColor.RGB=16711680;
            string path=Path.Combine(folder,"Native_Render_Fixture.pptx");p.SaveAs(path,24,0);
            Release(movie);Release(text);Release(slide);p.Close();Release(pres);pres=null;
            var analysis=Engine.Analyze(path);if(analysis.Videos.Count!=1 || analysis.Videos[0].Slide!=2)throw new Exception("Native fixture slide mapping failed.");
            string sourceHash;using(var sha=SHA256.Create())sourceHash=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
            foreach(var v in analysis.Videos)v.Category="Tela cheia";
            foreach(bool includeOverlay in new[]{false,true})
            {
                var options=new ExportOptions { Format="h264",FFmpegPath=Path.GetFullPath(args[2]),FFprobePath=Path.GetFullPath(args[3]),
                    Render=new RenderSettings { Enabled=true,Overlays=includeOverlay,Background=includeOverlay,DurationSeconds=2,Height=360,FramesPerSecond=25 } };
                var result=Engine.Export(analysis,options,delegate(int percent,string stage){Console.WriteLine(percent+" "+stage);});
                if(result.Exported!=1 || result.Errors.Count!=0)throw new Exception("Native render failed: "+string.Join(" | ",result.Errors));
                var v=analysis.Videos[0];if(v.AppliedRenderSettings==null || v.ConvertedMedia.Height!=360)throw new Exception("Render settings not recorded.");
                File.Copy(v.Output,Path.Combine(folder,includeOverlay?"WITH_overlays.mp4":"WITHOUT_overlays.mp4"));
            }
            using(var sha=SHA256.Create())if(sourceHash!=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))))throw new Exception("Source PPT changed.");
            Console.WriteLine("PASS: native PowerPoint, isolated slide, per-effect settings, overlays on/off, source preservation");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex.ToString());return 1;}
        finally
        {
            if(pres!=null)try{dynamic p=pres;p.Saved=-1;p.Close();}catch(Exception){}
            Release(pres);Release(app);
        }
    }
}
