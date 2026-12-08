using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using PptVideoSeparador;

public static class UiRegressionTests
{
    private static void Check(bool value,string message){if(!value)throw new Exception(message);}
    private static T Control<T>(Form dialog,string name) where T:System.Windows.Forms.Control
    {return (T)dialog.Controls.Find(name,true).Single();}
    [STAThread]
    public static int Main()
    {
        try
        {
            var a=new Analysis();
            for(int n=0;n<8;n++)a.Videos.Add(new VideoItem { Slide=n<6?58:62,VideoNumber=n+1,ShapeId=(n+2).ToString(),SourcePart=n<6?"ppt/slides/slide58.xml":"ppt/slides/slide62.xml",Name="clip "+n,Available=true,Embedded=true,Selected=n>=6,Category="Vídeo no slide" });
            var choices=ReplacementSelection.Choices(a,new[]{a.Videos[0]},58);
            Check(choices[0].Videos.Count==6 && choices[0].Videos.All(v=>v.Slide==58),"The current slide must select its six clips independently of category and checkmarks.");
            using(var dialog=new BackgroundDialog(choices))
            {
                var size=Control<ComboBox>(dialog,"replacementSize");
                var format=Control<ComboBox>(dialog,"replacementFormat");
                Check(size.Items.Count==5 && size.SelectedIndex==2,"Resolution choices must exist before SelectedIndex is assigned, with manual fallback when metadata is unknown.");
                Check(!Control<CheckBox>(dialog,"removeAudio").Checked,"Generic MP4 replacement should keep audio by default.");
                Check(Control<CheckBox>(dialog,"onlyUsedSegment").Checked,"Optimization must discard unused source time by default.");
                format.SelectedIndex=1;
                Check(size.SelectedIndex==4 && Control<NumericUpDown>(dialog,"replacementFps").Value==12,"Switching to GIF must select valid GIF defaults without a binding exception.");
                Check(!Control<CheckBox>(dialog,"removeAudio").Enabled && Control<CheckBox>(dialog,"gifLoop").Enabled,"GIF controls must match the format.");
                Check(!Control<CheckBox>(dialog,"onlySmaller").Checked,"Choosing GIF must generate the requested conversion by default even when it is larger.");
                var click=typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic);
                click.Invoke(Control<Button>(dialog,"createOptimizedCopy"),new object[]{EventArgs.Empty});
                Check(dialog.DialogResult==DialogResult.OK && dialog.Options.Format=="gif" && !dialog.Options.OnlyIfSmaller && dialog.SelectedVideos.Count==6,"The dialog must pass its explicit six-video selection to the conversion handler.");
            }
            var selected=ReplacementSelection.Choices(a,new[]{a.Videos[1],a.Videos[4]},58);
            Check(selected[0].Videos.SequenceEqual(new[]{a.Videos[1],a.Videos[4]}),"Two highlighted rows must take precedence over the current slide.");
            Check(a.Videos.All(v=>v.Category=="Vídeo no slide"),"Choosing replacement must never rewrite the manual categories.");
            using(var form=new MainForm(null))
            {
                typeof(MainForm).GetField("analysis",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(form,a);
                typeof(MainForm).GetMethod("UpdateSummary",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);
                var button=(Button)typeof(MainForm).GetField("optimizeButton",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                Check(button.Enabled,"Reinsert must be enabled even when every video is classified as Video on slide.");
                var grid=(DataGridView)typeof(MainForm).GetField("grid",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                typeof(MainForm).GetField("selectingSlide",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(form,true);
                Check(grid.Columns["codec"].ReadOnly && grid.Columns["extension"].ReadOnly,"Codec and extension must be displayed without changing the source video.");
                foreach(var v in a.Videos){int index=grid.Rows.Add(v.Selected,v.Slide,v.Name,"Vídeo no slide",v.Category,MediaDescription.Codec(v),MediaDescription.Extension(v),"Não medido","Não medida","1 MB","Incorporado");grid.Rows[index].Tag=v;}
                grid.CurrentCell=grid.Rows[0].Cells[0];
                typeof(MainForm).GetField("selectingSlide",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(form,false);
                var bulkScope=(ComboBox)typeof(MainForm).GetField("bulkScope",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                var category=(ComboBox)typeof(MainForm).GetField("bulkCategory",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                // Use a real BindingContext for the existing category drop-down, as the displayed main form does.
                form.BindingContext=new BindingContext();category.BindingContext=form.BindingContext;
                bulkScope.SelectedIndex=2;category.SelectedItem="Fundo";
                typeof(MainForm).GetMethod("ApplyCategory",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{false});
                Check(a.Videos.Take(6).All(v=>v.Category=="Fundo") && a.Videos.Skip(6).All(v=>v.Category=="Vídeo no slide"),"One Apply action must classify all six videos on the current slide and preserve other slides.");
                bulkScope.SelectedIndex=1;category.SelectedItem="Revisar";
                typeof(MainForm).GetMethod("ApplyCategory",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{false});
                Check(a.Videos.Take(6).All(v=>v.Category=="Fundo") && a.Videos.Skip(6).All(v=>v.Category=="Revisar"),"Checkbox scope must apply to all checked videos in one action.");
                typeof(MainForm).GetMethod("SelectCurrentSlide",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,null);
                Check(grid.SelectedRows.Count==6,"Select slide must highlight all six videos at once.");
            }
            a.SlideWidth=1920;a.SlideHeight=1080;
            foreach(var v in a.Videos){v.OriginalMedia=new MediaInfo { Width=400,Height=720,FrameRate="24/1" };v.Bounds=new Box { W=240,H=418 };}
            QualityAdvisor.Recalculate(a,1920,1080);
            using(var auto=new BackgroundDialog(ReplacementSelection.Choices(a,new[]{a.Videos[0]},58)))
            {
                var size=Control<ComboBox>(auto,"replacementSize");Check(size.SelectedIndex==0 && !Control<NumericUpDown>(auto,"replacementFps").Enabled,"Known metadata should select per-video automatic resolution and FPS.");
                Control<ComboBox>(auto,"replacementFormat").SelectedIndex=1;
                Check(size.SelectedIndex==0,"Switching to GIF must retain the automatic recommendation.");
                Check(Control<NumericUpDown>(auto,"replacementFps").Enabled && Control<NumericUpDown>(auto,"replacementFps").Value==12,"Automatic GIF sizing must allow a separate FPS limit, with a lighter default.");
                typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Control<Button>(auto,"createOptimizedCopy"),new object[]{EventArgs.Empty});
                Check(auto.Options.UseRecommendedResolution && auto.Options.OutputWidth==1920 && auto.SelectedVideos.Count==6,"The dialog must send automatic resolution, output dimensions and the six selected objects.");
            }
            using(var render=new RenderDialog(new RenderSettings { Height=720,FramesPerSecond=25 }))
            {
                var panel=render.Controls[0];
                var combos=panel.Controls.Cast<System.Windows.Forms.Control>().SelectMany(c=>c.Controls.Cast<System.Windows.Forms.Control>()).OfType<ComboBox>().ToList();
                Check(combos.Any(c=>object.Equals(c.SelectedItem,720)) && combos.Any(c=>object.Equals(c.SelectedItem,25)),"The edition dialog must retain its selected resolution and FPS before display.");
            }
            foreach(var v in a.Videos){v.OriginalMedia.Duration=30;v.Origin="Slide";}
            using(var optimization=new OptimizationDialog(a,new List<PicturePlan>(),new[]{a.Videos[0]},58,1920,1080))
            {
                Check(Control<CheckBox>(optimization,"includeSharedVideos").Checked,"Optimization should include shared uses, with a visible opt-out.");
                Check(Control<ComboBox>(optimization,"optimizationQuality").SelectedIndex==0,"The default profile must prioritize design/product quality.");
                typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Control<Button>(optimization,"createPlaybackCopy"),new object[]{EventArgs.Empty});
                Check(optimization.Options.PlaybackMode && optimization.Options.Crf==18 && optimization.Options.KeepOnlyUsedSegment && optimization.SelectedVideos.Count==8,"The optimization dialog must pass the design profile, exact cuts and selected scope.");
            }
            a.Videos[0].Coverage=1;a.Videos[0].ObjectsAbove=0;a.Videos[0].Loop=false;
            using(var principal=new MainVideosDialog(a,2))
            {
                var grid=Control<DataGridView>(principal,"mainVideosGrid");Check(grid.Rows.Count==1 && Convert.ToBoolean(grid.Rows[0].Cells["use"].Value),"The principal review should mark only the fullscreen candidate.");
                typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Control<Button>(principal,"exportMainVideos"),new object[]{EventArgs.Empty});
                Check(principal.SelectedVideos.Count==1 && principal.FormatIndex==2,"The review should keep the explicitly chosen DXV3 format.");
            }
            Console.WriteLine("PASS: dialog construction, resolution binding, six clips on slide 58, GIF settings, highlighted rows, category preservation and enabled button.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
