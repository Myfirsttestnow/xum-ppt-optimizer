using System;
using PptVideoSeparador;

public static class AdviceTests
{
    private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    public static int Main()
    {
        try
        {
            var a=new Analysis { SlideWidth=1920,SlideHeight=1080 };
            var v=new VideoItem { Category="Vídeo no slide",Selected=true,Bounds=new Box { W=242,H=418 },OriginalMedia=new MediaInfo { Width=400,Height=720,FrameRate="24/1",SampleAspectRatio="203:200" } };a.Videos.Add(v);
            var full=QualityAdvisor.Calculate(a,v);
            Check(full.Width==266 && full.Height==480 && full.FrameRate==24 && !full.SourceTooSmall,"Slide 58 portrait tiles need a 266x480 recommendation at 24 FPS on Full HD.");
            var uhd=QualityAdvisor.Calculate(a,v,3840,2160);
            Check(uhd.Width==400 && uhd.Height==720 && uhd.SourceTooSmall,"4K must keep the original pixels and warn when they are insufficient.");
            var wide=QualityAdvisor.Calculate(a,v,3840,1080);
            Check(wide.Width==full.Width && wide.Height==full.Height,"Letterboxed slide calculations must fit the output instead of stretching it.");
            v.Bounds=new Box { W=320,H=180 };v.OriginalMedia=new MediaInfo { Width=1920,Height=1080,FrameRate="30000/1001" };
            var normal=QualityAdvisor.Calculate(a,v);v.Edits=new VideoEdits { CropLeft=.25,CropRight=.25 };
            var crop=QualityAdvisor.Calculate(a,v);
            Check(crop.Width>normal.Width && crop.Width*.5>=crop.DisplayWidth,"Recommendations must provide enough pixels for the visible cropped region.");
            Check(Math.Abs(crop.FrameRate-30000.0/1001)<.0001,"Fractional source FPS must be preserved.");
            v.MayChangeSize=true;var animated=QualityAdvisor.Calculate(a,v);
            Check(animated.Width==1920 && animated.Height==1080 && animated.KeepOriginalSize,"Zoom/motion animations must conservatively keep the original dimensions.");
            v.MayChangeSize=false;v.FullScreen=true;var fullscreen=QualityAdvisor.Calculate(a,v);
            Check(fullscreen.Width==1920 && fullscreen.Height==1080,"Fullscreen playback cannot be sized from the small editing rectangle.");
            v.Edits=new VideoEdits();v.OriginalMedia=new MediaInfo { Width=3840,Height=2160,FrameRate="25/1" };
            var playback=QualityAdvisor.Calculate(a,v,1920,1080,true);
            Check(playback.Width==1920 && playback.Height==1080,"Playback optimization must fit a fullscreen 4K source to the actual Full HD output.");
            v.FullScreen=false;v.OriginalMedia=new MediaInfo { Width=1920,Height=1080,FrameRate="1/1",Rotation=90 };var rotated=QualityAdvisor.Calculate(a,v);
            Check(rotated.Width==1080 && rotated.Height==1920 && rotated.FrameRate==1,"Rotation metadata and low FPS must not be interpreted as a landscape 30-FPS video.");
            QualityAdvisor.Recalculate(a,1920,1080);Check(v.Category=="Vídeo no slide" && v.Selected,"Recalculating must preserve manual classification and selection.");
            v.OriginalMedia=null;Check(QualityAdvisor.Calculate(a,v)==null,"Unknown metadata must not produce an invented resolution recommendation.");
            Console.WriteLine("PASS: native footprint, 4K warning, crop, letterbox, animation, fullscreen, fractional FPS, rotation and unchanged categories.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
