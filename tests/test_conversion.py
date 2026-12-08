"""Real transcodes: inspect codecs, dimensions, audio, DXV3 headers and decoding."""
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
import zipfile

from test_integration import ROOT, make_deck, video, run_cli

FFMPEG=ROOT/'tools'/'ffmpeg'/'ffmpeg.exe'
FFPROBE=ROOT/'tools'/'ffmpeg'/'ffprobe.exe'

def command(args):
    p=subprocess.run([str(x) for x in args],capture_output=True,timeout=55)
    if p.returncode:
        raise AssertionError(p.stderr.decode(errors='replace'))
    return p.stdout

def probe(path):
    return json.loads(command([FFPROBE,'-v','error','-show_streams','-show_format','-of','json',path]))

def with_media(deck,payload,slides=1):
    make_deck(deck,[dict(shapes=video()) for _ in range(slides)])
    with zipfile.ZipFile(deck) as z:
        entries={n:z.read(n) for n in z.namelist()}
    entries['ppt/media/shared.mp4']=payload
    with zipfile.ZipFile(deck,'w',zipfile.ZIP_DEFLATED) as z:
        for name,content in entries.items():z.writestr(name,content)

def edit_slide(deck,part_number,start=0,end=0,crop=None,effect=False):
    with zipfile.ZipFile(deck) as z:
        entries={n:z.read(n) for n in z.namelist()}
    name=f'ppt/slides/slide{part_number}.xml';text=entries[name].decode()
    text=text.replace('<p14:media r:embed="embed">',f'<p14:media r:embed="embed"><p14:trim st="{start}" end="{end}"/>')
    if crop:
        text=text.replace('</p:blipFill>','<a:srcRect '+ ' '.join(f'{k}="{v}"' for k,v in crop.items())+'/></p:blipFill>')
    if effect:
        text=text.replace('</p:spPr>','<a:effectLst><a:softEdge rad="1000"/></a:effectLst></p:spPr>')
    entries[name]=text.encode()
    with zipfile.ZipFile(deck,'w',zipfile.ZIP_DEFLATED) as z:
        for n,data in entries.items():z.writestr(n,data)

class ConversionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.samples=tempfile.TemporaryDirectory(prefix='ppt-conversion-samples-')
        sample=Path(cls.samples.name)/'test.mkv'
        command([FFMPEG,'-hide_banner','-loglevel','error','-f','lavfi','-i',
            'testsrc=size=321x181:rate=30000/1001','-f','lavfi','-i','sine=frequency=440:sample_rate=48000',
            '-f','lavfi','-i','sine=frequency=880:sample_rate=48000','-t','1.2',
            '-map','0:v','-map','1:a','-map','2:a','-c:v','ffv1','-c:a','pcm_s16le',sample])
        cls.payload=sample.read_bytes()
        silent=Path(cls.samples.name)/'silent.mp4'
        command([FFMPEG,'-hide_banner','-loglevel','error','-f','lavfi','-i',
            'testsrc2=size=320x180:rate=25','-t','0.6','-c:v','mpeg4','-an',silent])
        cls.silent=silent.read_bytes()
    @classmethod
    def tearDownClass(cls):cls.samples.cleanup()
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='ppt-transcode-');self.folder=Path(self.tmp.name)
        self.deck=self.folder/"Convenção & Demo (100%) 's.pptx"
    def tearDown(self):self.tmp.cleanup()
    def export(self,mode,payload=None,slides=1):
        with_media(self.deck,self.payload if payload is None else payload,slides)
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        result=run_cli('--export',self.deck,self.folder/'result.json','--use-suggestions','--format',mode)
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
        self.assertEqual(result['Result']['Exported'],slides)
        self.assertEqual(result['Result']['Errors'],[])
        self.assertEqual(list(self.folder.glob('.pptvideo-*')),[])
        return result
    def test_h264_true_codec_audio_and_odd_dimensions(self):
        result=self.export('h264');v=result['Analysis']['Videos'][0];out=Path(v['Output'])
        self.assertEqual(out.suffix,'.mp4');self.assertIn('_h264',out.stem)
        streams=probe(out)['streams'];vs=[s for s in streams if s['codec_type']=='video'][0]
        self.assertEqual(vs['codec_name'],'h264');self.assertEqual((vs['width'],vs['height']),(322,182))
        self.assertEqual(vs['pix_fmt'],'yuv420p')
        self.assertEqual(v['ConvertedMedia']['CodecDisplay'],'H.264')
        self.assertIn('mp4',v['ConvertedMedia']['Container'])
        self.assertEqual([s['codec_name'] for s in streams if s['codec_type']=='audio'],['aac','aac'])
        self.assertTrue(v['ConversionWarnings']);self.assertEqual(v['ExportFormat'],'h264')
        command([FFMPEG,'-hide_banner','-loglevel','error','-i',out,'-f','null','-'])
    def test_dxv3_real_header_preserved_size_audio_and_decode(self):
        result=self.export('dxv3');v=result['Analysis']['Videos'][0];out=Path(v['Output'])
        self.assertEqual(out.suffix,'.mov');self.assertIn('_dxv3',out.stem)
        streams=probe(out)['streams'];vs=[s for s in streams if s['codec_type']=='video'][0]
        self.assertEqual(vs['codec_name'],'dxv');self.assertEqual(vs['codec_tag_string'],'DXD3')
        self.assertEqual(v['ConvertedMedia']['CodecDisplay'],'DXV3')
        self.assertEqual(v['ConvertedMedia']['DxvVersion'],3)
        self.assertIn('mov',v['ConvertedMedia']['Container'])
        self.assertEqual((vs['width'],vs['height']),(321,181))
        self.assertEqual([s['codec_name'] for s in streams if s['codec_type']=='audio'],['pcm_s16le','pcm_s16le'])
        packet=json.loads(command([FFPROBE,'-v','error','-select_streams','v:0','-read_intervals','%+#1',
            '-show_packets','-show_entries','packet=pos,size','-of','json',out]))['packets'][0]
        with out.open('rb') as f:
            f.seek(int(packet['pos']));header=f.read(12)
        self.assertEqual(int.from_bytes(header[:4],'little'),1146639409)
        self.assertEqual(header[4]-1,3)
        command([FFMPEG,'-hide_banner','-loglevel','error','-i',out,'-f','null','-'])
    def test_silent_source_stays_silent(self):
        result=self.export('dxv3',self.silent)
        streams=probe(result['Analysis']['Videos'][0]['Output'])['streams']
        self.assertFalse(any(s['codec_type']=='audio' for s in streams))
    def test_duplicate_source_gets_each_slide_name(self):
        result=self.export('h264',self.silent,slides=2)
        vs=result['Analysis']['Videos'];self.assertNotEqual(vs[0]['Output'],vs[1]['Output'])
        self.assertEqual(Path(vs[0]['Output']).read_bytes(),Path(vs[1]['Output']).read_bytes())
        self.assertEqual(vs[0]['Sha256'],vs[1]['Sha256'])
        self.assertIn('_slide_002_',vs[1]['Output'])
    def test_invalid_media_not_published_as_success(self):
        with_media(self.deck,b'not a movie')
        result=run_cli('--export',self.deck,self.folder/'failed.json','--use-suggestions','--format','h264',expected=2)
        self.assertEqual(result['Result']['Exported'],0);self.assertTrue(result['Result']['Errors'])
        self.assertIsNone(result['Analysis']['Videos'][0]['Output'])
        self.assertEqual(list(self.folder.glob('.pptvideo-*')),[])
        self.assertEqual(list(self.folder.glob('*_slide_*.mp4')),[])
    def test_analyze_detects_codec_and_container_independently_of_extension(self):
        # A Matroska/FFV1 stream is deliberately stored under a .mp4 media part.
        with_media(self.deck,self.payload)
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        result=run_cli('--analyze',self.deck,self.folder/'codecs.json','--advise')
        clip=result['Videos'][0]
        self.assertEqual(clip['Extension'],'.mp4')
        self.assertEqual(clip['OriginalMedia']['Codec'],'ffv1')
        self.assertEqual(clip['OriginalMedia']['CodecDisplay'],'FFV1')
        self.assertIn('matroska',clip['OriginalMedia']['Container'])
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
    def test_unknown_mode_rejected_before_writes(self):
        with_media(self.deck,self.silent)
        result=run_cli('--export',self.deck,self.folder/'unknown.json','--use-suggestions','--format','hevc',expected=1)
        self.assertIn('Formato inválido',result['Error'])
        self.assertEqual(list(self.folder.glob('*_slide_*')),[])
    def test_powerpoint_trim_and_crop_applied_to_both_formats(self):
        with_media(self.deck,self.payload)
        edit_slide(self.deck,42,start=200,end=300,crop=dict(l=20000,t=10000,r=10000,b=15000))
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        for mode,expected_size in [('h264',(226,136)),('dxv3',(225,136))]:
            with self.subTest(mode=mode):
                result=run_cli('--export',self.deck,self.folder/f'{mode}.json','--use-suggestions','--format',mode,'--apply-ppt-edits')
                self.assertEqual(result['Result']['Exported'],1)
                v=result['Analysis']['Videos'][0];self.assertTrue(v['PowerPointEditsApplied'])
                self.assertEqual((v['ConvertedMedia']['Width'],v['ConvertedMedia']['Height']),expected_size)
                self.assertAlmostEqual(v['ConvertedMedia']['Duration'],0.7,delta=0.08)
                command([FFMPEG,'-hide_banner','-loglevel','error','-i',v['Output'],'-f','null','-'])
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
    def test_same_media_with_different_edits_not_reused(self):
        with_media(self.deck,self.payload,slides=2)
        edit_slide(self.deck,42,start=100,end=0)
        edit_slide(self.deck,49,start=500,end=300)
        result=run_cli('--export',self.deck,self.folder/'cuts.json','--use-suggestions','--format','h264','--apply-ppt-edits')
        self.assertEqual(result['Result']['Exported'],2)
        a,b=result['Analysis']['Videos'];self.assertNotEqual(a['Sha256'],b['Sha256'])
        self.assertAlmostEqual(a['ConvertedMedia']['Duration'],1.1,delta=0.08)
        self.assertAlmostEqual(b['ConvertedMedia']['Duration'],0.4,delta=0.08)
    def test_unrepresentable_effects_not_silently_omitted(self):
        with_media(self.deck,self.payload)
        edit_slide(self.deck,42,effect=True)
        result=run_cli('--export',self.deck,self.folder/'effects.json','--use-suggestions','--format','h264','--apply-ppt-edits',expected=2)
        self.assertEqual(result['Result']['Exported'],0)
        self.assertIn('renderização',result['Result']['Errors'][0])
        self.assertEqual(list(self.folder.glob('.pptvideo-*')),[])
        complete=run_cli('--export',self.deck,self.folder/'unedited.json','--use-suggestions','--format','h264')
        self.assertEqual(complete['Result']['Exported'],1)
        self.assertTrue(complete['Analysis']['Videos'][0]['ConversionWarnings'])
    def test_invalid_trim_not_published(self):
        with_media(self.deck,self.payload)
        edit_slide(self.deck,42,start=1200,end=500)
        result=run_cli('--export',self.deck,self.folder/'invalid_trim.json','--use-suggestions','--format','dxv3','--apply-ppt-edits',expected=2)
        self.assertEqual(result['Result']['Exported'],0)
        self.assertEqual(list(self.folder.glob('*_slide_*.mov')),[])
    def test_cancel_active_conversion_leaves_no_partial_video(self):
        with_media(self.deck,self.payload)
        harness=self.folder/'CancelTest.cs'
        harness.write_text('''using System;using System.IO;using System.Linq;using System.Threading;using PptVideoSeparador;
public class CancelTest{public static int Main(string[] args){var a=Engine.Analyze(args[0]);
foreach(var v in a.Videos)v.Category=v.SuggestedCategory;var cancel=new CancellationTokenSource();
var result=Engine.Export(a,new ExportOptions{Format="dxv3",FFmpegPath=args[1],FFprobePath=args[2]},
delegate(int p,string s){if(s.Contains("Convertendo"))cancel.Cancel();},cancel.Token);
if(!result.Canceled || result.Exported!=0 || Directory.GetFiles(Path.GetDirectoryName(args[0]),".pptvideo-*").Any())return 1;
return 0;}}''',encoding='utf-8')
        exe=self.folder/'CancelTest.exe'
        command([r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe','/nologo','/target:exe',f'/out:{exe}',
            '/reference:System.IO.Compression.dll','/reference:System.IO.Compression.FileSystem.dll',
            '/reference:System.Xml.Linq.dll','/reference:System.Web.Extensions.dll','/reference:Microsoft.CSharp.dll',ROOT/'src'/'Engine.cs',ROOT/'src'/'Conversion.cs',ROOT/'src'/'PowerPointRenderer.cs',harness])
        command([exe,self.deck,FFMPEG,FFPROBE])

if __name__=='__main__':unittest.main(verbosity=2)
