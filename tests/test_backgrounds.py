"""Background replacement tests with real media and relationship graph checks."""
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile

from test_integration import EXE, ROOT, make_deck, overlay, timing, video
from test_conversion import FFMPEG, command, edit_slide, probe

NS={'p':'http://schemas.openxmlformats.org/presentationml/2006/main',
    'a':'http://schemas.openxmlformats.org/drawingml/2006/main',
    'r':'http://schemas.openxmlformats.org/officeDocument/2006/relationships',
    'p14':'http://schemas.microsoft.com/office/powerpoint/2010/main'}

def replace_entries(deck,updates):
    with zipfile.ZipFile(deck) as z:data={n:z.read(n) for n in z.namelist()}
    data.update(updates)
    with zipfile.ZipFile(deck,'w',zipfile.ZIP_DEFLATED) as z:
        for name,content in data.items():z.writestr(name,content)

def xml_structure(element):
    return (element.tag, sorted(element.attrib.items()), (element.text or '').strip(),
            tuple(xml_structure(child) for child in element))

def optimize(deck,report,slides='1',mode='mp4',extra=(),expected=0):
    p=subprocess.run([str(EXE),'--optimize-backgrounds',str(deck),str(report),
        '--background-slides',slides,'--background-format',mode,*extra],capture_output=True,timeout=55)
    result=json.loads(report.read_text(encoding='utf-8'))
    if p.returncode!=expected:raise AssertionError((p.returncode,result,p.stderr.decode(errors='replace')))
    return result

class BackgroundTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.samples=tempfile.TemporaryDirectory(prefix='ppt-bg-media-')
        sample=Path(cls.samples.name)/'input.mkv'
        command([FFMPEG,'-hide_banner','-loglevel','error','-f','lavfi','-i',
            'testsrc=size=320x180:rate=25','-f','lavfi','-i','sine=frequency=500:sample_rate=48000',
            '-t','1.2','-c:v','ffv1','-c:a','pcm_s16le',sample])
        cls.payload=sample.read_bytes()
        small=Path(cls.samples.name)/'small.mp4'
        command([FFMPEG,'-hide_banner','-loglevel','error','-f','lavfi','-i',
            'color=black:size=64x64:rate=5','-t','0.8','-c:v','libx264','-crf','35','-an',small])
        cls.small=small.read_bytes()
    @classmethod
    def tearDownClass(cls):cls.samples.cleanup()
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='ppt-bg-test-');self.folder=Path(self.tmp.name)
        self.deck=self.folder/'Fundos e filmes.pptx'
    def tearDown(self):self.tmp.cleanup()
    def fixture(self,specs=None,**kwargs):
        make_deck(self.deck,specs or [dict(shapes=video()+overlay(),timing=timing(loop=True,mute=True))],**kwargs)
        replace_entries(self.deck,{'ppt/media/shared.mp4':self.payload})
    def assert_original(self,before):self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
    def test_mp4_reinserted_same_object_and_timing(self):
        self.fixture();edit_slide(self.deck,42,start=200,end=300,crop=dict(l=10000,r=10000))
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        with zipfile.ZipFile(self.deck) as z:original=ET.fromstring(z.read('ppt/slides/slide42.xml'))
        result=optimize(self.deck,self.folder/'result.json')
        self.assertEqual(result['ReplacedObjects'],1);self.assertTrue(result['Output'])
        self.assertLess(result['OutputBytes'],result['OriginalBytes']);self.assert_original(before)
        with zipfile.ZipFile(result['Output']) as z:
            updated=ET.fromstring(z.read('ppt/slides/slide42.xml'))
            self.assertEqual(xml_structure(original.find('p:timing',NS)),xml_structure(updated.find('p:timing',NS)))
            self.assertEqual(xml_structure(original.find('.//p:spPr',NS)),xml_structure(updated.find('.//p:spPr',NS)))
            self.assertIsNone(updated.find('.//p14:trim',NS))
            self.assertEqual(updated.find('.//a:srcRect',NS).attrib,{'l':'10000','r':'10000'})
            self.assertNotIn('ppt/media/shared.mp4',z.namelist())
            relations=ET.fromstring(z.read('ppt/slides/_rels/slide42.xml.rels'))
            self.assertTrue(any(r.get('Type')=='http://schemas.microsoft.com/office/2007/relationships/media' for r in relations))
            media=result['Changes'][0]['NewMedia'];path=self.folder/'encoded.mp4';path.write_bytes(z.read(media))
            metadata=probe(path);streams=metadata['streams'];self.assertEqual(streams[0]['codec_name'],'h264')
            self.assertFalse(any(s['codec_type']=='audio' for s in streams))
            self.assertAlmostEqual(float(streams[0]['duration']),.7,delta=.08)
            self.assertAlmostEqual(result['Changes'][0]['TimeWindow']['UsedSeconds'],.7,delta=.01)

    def test_keep_entire_media_preserves_trim_metadata(self):
        self.fixture();edit_slide(self.deck,42,start=200,end=300)
        result=optimize(self.deck,self.folder/'entire.json',extra=('--keep-entire-media','--allow-larger'))
        with zipfile.ZipFile(result['Output']) as z:
            updated=ET.fromstring(z.read('ppt/slides/slide42.xml'))
            self.assertEqual(updated.find('.//p14:trim',NS).attrib,{'st':'200','end':'300'})
            out=self.folder/'full.mp4';out.write_bytes(z.read(result['Changes'][0]['NewMedia']))
            self.assertAlmostEqual(float(probe(out)['streams'][0]['duration']),1.2,delta=.08)

    def test_time_window_in_cache_key_and_audio_clipped(self):
        self.fixture([dict(shapes=video(shape=2)+video(shape=3))]);edit_slide(self.deck,42,start=200,end=300)
        with zipfile.ZipFile(self.deck) as z:xml=z.read('ppt/slides/slide42.xml').decode()
        # Both objects refer to one source, but their saved time windows differ.
        xml=xml.replace('st="200" end="300"','st="100" end="100"',1)
        replace_entries(self.deck,{'ppt/slides/slide42.xml':xml.encode()})
        result=optimize(self.deck,self.folder/'windows.json',extra=('--keep-bg-audio','--allow-larger'))
        self.assertEqual(result['ReplacedObjects'],2,result)
        self.assertEqual(len({c['NewMedia'] for c in result['Changes']}),2)
        with zipfile.ZipFile(result['Output']) as z:
            for index,change in enumerate(result['Changes']):
                out=self.folder/f'window{index}.mp4';out.write_bytes(z.read(change['NewMedia']))
                info=probe(out);expected=change['TimeWindow']['UsedSeconds']
                for stream in info['streams']:
                    self.assertAlmostEqual(float(stream['duration']),expected,delta=.08)

    def test_trimmed_bookmarks_require_entire_media(self):
        self.fixture();edit_slide(self.deck,42,start=200,end=300)
        with zipfile.ZipFile(self.deck) as z:xml=z.read('ppt/slides/slide42.xml').decode()
        xml=xml.replace('</p14:media>','<p14:bmkLst><p14:bmk name="trigger" time="500"/></p14:bmkLst></p14:media>')
        replace_entries(self.deck,{'ppt/slides/slide42.xml':xml.encode()})
        result=optimize(self.deck,self.folder/'book.json',extra=('--allow-larger',),expected=2)
        self.assertIsNone(result['Output']);self.assertIn('bookmarks',result['Errors'][0])
        ok=optimize(self.deck,self.folder/'book_full.json',extra=('--keep-entire-media','--allow-larger'))
        self.assertEqual(ok['ReplacedObjects'],1)

    def test_three_minutes_to_ten_seconds_loop_mp4_and_gif(self):
        long=self.folder/'long.mp4'
        command([FFMPEG,'-hide_banner','-loglevel','error','-f','lavfi','-i',
            'testsrc=size=160x90:rate=10','-t','180','-c:v','mpeg4','-q:v','2','-an',long])
        self.fixture();replace_entries(self.deck,{'ppt/media/shared.mp4':long.read_bytes()})
        edit_slide(self.deck,42,start=80000,end=90000)
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        for mode in ('mp4','gif'):
            result=optimize(self.deck,self.folder/(mode+'.json'),mode=mode,extra=('--keep-bg-audio',))
            self.assertEqual(result['ReplacedObjects'],1,result)
            self.assertLess(result['OutputBytes'],result['OriginalBytes'])
            change=result['Changes'][0];self.assertEqual(change['TimeWindow']['UsedSeconds'],10)
            with zipfile.ZipFile(result['Output']) as z:
                self.assertNotIn('ppt/media/shared.mp4',z.namelist())
                out=self.folder/('ten.'+mode);out.write_bytes(z.read(change['NewMedia']))
                self.assertAlmostEqual(float(probe(out)['format']['duration']),10,delta=.15)
                root=ET.fromstring(z.read('ppt/slides/slide42.xml'))
                if mode=='mp4':
                    self.assertIsNone(root.find('.//p14:trim',NS))
                    self.assertEqual(root.find('.//p:video/p:cMediaNode/p:cTn',NS).get('repeatCount'),'indefinite')
                else:self.assertIn(b'NETSCAPE2.0',out.read_bytes())
        self.assert_original(before)
    def test_foreground_sharing_original_video_untouched(self):
        self.fixture([dict(shapes=video()+overlay()),dict(shapes=video())])
        with zipfile.ZipFile(self.deck) as z:untouched=z.read('ppt/slides/slide49.xml');rels=z.read('ppt/slides/_rels/slide49.xml.rels')
        result=optimize(self.deck,self.folder/'shared.json',extra=('--allow-larger',))
        self.assertEqual(result['ReplacedObjects'],1)
        with zipfile.ZipFile(result['Output']) as z:
            self.assertEqual(z.read('ppt/media/shared.mp4'),self.payload)
            self.assertEqual(z.read('ppt/slides/slide49.xml'),untouched)
            self.assertEqual(z.read('ppt/slides/_rels/slide49.xml.rels'),rels)
    def test_smaller_gif_on_shared_source_publishes_larger_ppt(self):
        self.fixture([dict(shapes=video()+overlay(),timing=timing(loop=True)),dict(shapes=video())])
        edit_slide(self.deck,42,start=200,end=300)
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        with zipfile.ZipFile(self.deck) as z:untouched=z.read('ppt/slides/slide49.xml')
        result=optimize(self.deck,self.folder/'shared_gif.json',mode='gif',extra=('--background-fps','12'))
        self.assertEqual(result['ReplacedObjects'],1,result);self.assertTrue(result['Output'])
        change=result['Changes'][0]
        self.assertLess(change['NewBytes'],change['OriginalBytes'])
        self.assertGreater(result['OutputBytes'],result['OriginalBytes'])
        self.assertTrue(change['OriginalMediaRetained'])
        self.assertEqual(change['OtherSlidesUsingOriginal'],[2])
        self.assertTrue(any('salva' in w and 'maior' in w for w in result['Warnings']))
        with zipfile.ZipFile(result['Output']) as z:
            self.assertEqual(z.read('ppt/media/shared.mp4'),self.payload)
            self.assertEqual(z.read('ppt/slides/slide49.xml'),untouched)
            self.assertIn(z.read(change['NewMedia'])[:6],(b'GIF89a',b'GIF87a'))
            self.assertIsNone(ET.fromstring(z.read('ppt/slides/slide42.xml')).find('.//a:videoFile',NS))
        self.assert_original(before)
    def test_gif_replaces_media_with_animated_picture(self):
        self.fixture();edit_slide(self.deck,42,start=200,end=300,crop=dict(l=10000))
        with zipfile.ZipFile(self.deck) as z:original=ET.fromstring(z.read('ppt/slides/slide42.xml'))
        result=optimize(self.deck,self.folder/'gif.json',mode='gif',extra=('--allow-larger','--background-fps','12'))
        self.assertEqual(result['ReplacedObjects'],1)
        with zipfile.ZipFile(result['Output']) as z:
            root=ET.fromstring(z.read('ppt/slides/slide42.xml'))
            self.assertIsNone(root.find('.//a:videoFile',NS));self.assertIsNone(root.find('.//p14:media',NS))
            self.assertIsNone(root.find('.//p:video',NS));self.assertIsNotNone(root.find('.//p:sp',NS))
            self.assertEqual(root.find('.//p:cNvPr',NS).get('id'),'2')
            self.assertEqual(root.find('.//a:srcRect',NS).get('l'),'10000')
            self.assertEqual(xml_structure(original.find('.//p:spPr',NS)),xml_structure(root.find('.//p:spPr',NS)))
            media=result['Changes'][0]['NewMedia'];payload=z.read(media)
            self.assertIn(payload[:6],(b'GIF87a',b'GIF89a'))
            out=self.folder/'check.gif';out.write_bytes(payload)
            info=probe(out);self.assertEqual(info['streams'][0]['codec_name'],'gif')
            self.assertAlmostEqual(float(info['format']['duration']),.7,delta=.15)
            command([FFMPEG,'-hide_banner','-loglevel','error','-i',out,'-f','null','-'])
            rels=ET.fromstring(z.read('ppt/slides/_rels/slide42.xml.rels'))
            self.assertFalse(any(r.get('Type').endswith(('/video','/media')) for r in rels))
    def test_only_smaller_keeps_tiny_source(self):
        self.fixture();replace_entries(self.deck,{'ppt/media/shared.mp4':self.small})
        result=optimize(self.deck,self.folder/'keep.json',mode='gif')
        if result['Changes'][0]['NewBytes']>=len(self.small):
            self.assertIsNone(result['Output']);self.assertEqual(result['ReplacedObjects'],0)
        else:self.assertLess(result['OutputBytes'],result['OriginalBytes'])
    def test_macro_bytes_and_extension_preserved(self):
        self.deck=self.folder/'Macro.pptm';self.fixture()
        macro=b'VBA bytes retained without execution'
        replace_entries(self.deck,{'ppt/vbaProject.bin':macro})
        result=optimize(self.deck,self.folder/'macro.json',extra=('--allow-larger',))
        self.assertTrue(result['Output'].endswith('.pptm'))
        with zipfile.ZipFile(result['Output']) as z:self.assertEqual(z.read('ppt/vbaProject.bin'),macro)
    def test_keep_audio_and_existing_output_not_overwritten(self):
        self.fixture()
        a=optimize(self.deck,self.folder/'a.json',extra=('--keep-bg-audio','--allow-larger'))
        first=Path(a['Output']);before=hashlib.sha256(first.read_bytes()).hexdigest()
        b=optimize(self.deck,self.folder/'b.json',extra=('--keep-bg-audio','--allow-larger'))
        self.assertNotEqual(a['Output'],b['Output']);self.assertTrue(b['Output'].endswith('_2.pptx'))
        self.assertEqual(hashlib.sha256(first.read_bytes()).hexdigest(),before)
        with zipfile.ZipFile(a['Output']) as z:
            out=self.folder/'audio.mp4';out.write_bytes(z.read(a['Changes'][0]['NewMedia']))
            self.assertTrue(any(s['codec_type']=='audio' for s in probe(out)['streams']))
    def test_inherited_master_requires_consistent_selection(self):
        self.fixture([dict(shapes=''),dict(shapes='')],master_video=True)
        result=optimize(self.deck,self.folder/'master.json',slides='1',extra=('--allow-larger',),expected=1)
        self.assertIn('compartilhado',result['Error'])
        ok=optimize(self.deck,self.folder/'master_ok.json',slides='1,2',extra=('--allow-larger',))
        self.assertEqual(ok['ReplacedObjects'],1);self.assertEqual(ok['Changes'][0]['Slides'],[1,2])
    def test_gif_bookmark_does_not_break_timeline(self):
        self.fixture()
        with zipfile.ZipFile(self.deck) as z:xml=z.read('ppt/slides/slide42.xml').decode()
        xml=xml.replace('</p14:media>','<p14:bmkLst><p14:bmk name="trigger" time="500"/></p14:bmkLst></p14:media>')
        replace_entries(self.deck,{'ppt/slides/slide42.xml':xml.encode()})
        result=optimize(self.deck,self.folder/'bookmarks.json',mode='gif',extra=('--allow-larger',),expected=2)
        self.assertIsNone(result['Output']);self.assertIn('bookmarks',result['Errors'][0])

    def test_adaptive_resolution_cache_uses_object_footprint(self):
        self.fixture([dict(shapes=video(shape=2,w=100,h=60)+video(shape=3,w=1000,h=600))])
        report=self.folder/'auto.json'
        run=subprocess.run([str(EXE),'--replace-in-ppt',str(self.deck),str(report),'--slides','1',
            '--format','mp4','--auto-resolution','--allow-larger'],capture_output=True,timeout=60)
        result=json.loads(report.read_text(encoding='utf-8'))
        self.assertEqual(run.returncode,0,result);self.assertEqual(result['ReplacedObjects'],2)
        self.assertNotEqual(result['Changes'][0]['NewMedia'],result['Changes'][1]['NewMedia'])
        sizes=[]
        with zipfile.ZipFile(result['Output']) as z:
            for n,change in enumerate(result['Changes']):
                plan=change['Recommendation'];self.assertEqual(plan['FrameRate'],25)
                clip=self.folder/f'auto{n}.mp4';clip.write_bytes(z.read(change['NewMedia']))
                stream=probe(clip)['streams'][0];sizes.append((stream['width'],stream['height']))
                self.assertLessEqual(stream['width'],plan['Width']);self.assertLessEqual(stream['height'],plan['Height'])
                self.assertEqual(stream['avg_frame_rate'],'25/1')
        self.assertLess(sizes[0][0],sizes[1][0]);self.assertLess(sizes[0][1],sizes[1][1])

    def test_automatic_gif_resolution_respects_fps_limit(self):
        self.fixture()
        report=self.folder/'gif_auto_fps.json'
        run=subprocess.run([str(EXE),'--replace-in-ppt',str(self.deck),str(report),'--slides','1',
            '--format','gif','--auto-resolution','--fps','5'],capture_output=True,timeout=60)
        result=json.loads(report.read_text(encoding='utf-8'))
        self.assertEqual(run.returncode,0,result);self.assertEqual(result['ReplacedObjects'],1)
        with zipfile.ZipFile(result['Output']) as z:
            out=self.folder/'five_fps.gif';out.write_bytes(z.read(result['Changes'][0]['NewMedia']))
            stream=probe(out)['streams'][0]
            self.assertEqual(stream['avg_frame_rate'],'5/1')

    def test_slide_58_six_gifs_without_background_classification(self):
        specs=[dict(shapes='') for _ in range(99)]
        specs[56]=dict(shapes=video())
        specs[61]=dict(shapes=video())
        shapes=[]
        for n in range(6):
            shapes.append(video(shape=n+2,x=50+n*140,y=100,w=100,h=300)
                .replace('r:link="vid"',f'r:link="vid{n}"').replace('r:embed="embed"',f'r:embed="embed{n}"'))
        specs[57]=dict(shapes=''.join(shapes),timing=timing())
        make_deck(self.deck,specs)
        part=42+57*7
        relations=ET.Element('Relationships',xmlns='http://schemas.openxmlformats.org/package/2006/relationships')
        for n in range(6):
            for rid,typ in [(f'vid{n}','http://schemas.openxmlformats.org/officeDocument/2006/relationships/video'),
                            (f'embed{n}','http://schemas.microsoft.com/office/2007/relationships/media')]:
                ET.SubElement(relations,'Relationship',Id=rid,Type=typ,Target=f'../media/clip{n}.mp4')
        ET.SubElement(relations,'Relationship',Id='poster',Type=NS['r']+'/image',Target='../media/poster.png')
        updates={f'ppt/media/clip{n}.mp4':self.payload for n in range(6)}
        updates[f'ppt/slides/_rels/slide{part}.xml.rels']=ET.tostring(relations)
        replace_entries(self.deck,updates)
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        with zipfile.ZipFile(self.deck) as z:
            original=ET.fromstring(z.read(f'ppt/slides/slide{part}.xml'))
            other=z.read(f'ppt/slides/slide{42+61*7}.xml')
        report=self.folder/'six_gifs.json'
        run=subprocess.run([str(EXE),'--replace-in-ppt',str(self.deck),str(report),
            '--slides','58','--format','gif','--allow-larger'],capture_output=True,timeout=60)
        result=json.loads(report.read_text(encoding='utf-8'))
        self.assertEqual(run.returncode,0,result)
        self.assertEqual(result['ReplacedObjects'],6);self.assertEqual(len(result['Changes']),6)
        self.assertTrue(all(c['Slides']==[58] for c in result['Changes']))
        self.assertEqual(len({c['NewMedia'] for c in result['Changes']}),6)
        self.assert_original(before)
        with zipfile.ZipFile(result['Output']) as z:
            changed=ET.fromstring(z.read(f'ppt/slides/slide{part}.xml'))
            self.assertEqual(len(changed.findall('.//p:pic',NS)),6)
            self.assertIsNone(changed.find('.//a:videoFile',NS));self.assertIsNone(changed.find('.//p14:media',NS))
            for old,new in zip(original.findall('.//p:pic',NS),changed.findall('.//p:pic',NS)):
                self.assertEqual(xml_structure(old.find('p:spPr',NS)),xml_structure(new.find('p:spPr',NS)))
                self.assertEqual(old.find('p:nvPicPr/p:cNvPr',NS).get('id'),new.find('p:nvPicPr/p:cNvPr',NS).get('id'))
            for change in result['Changes']:
                self.assertNotIn(change['OldMedia'],z.namelist())
                self.assertIn(z.read(change['NewMedia'])[:6],(b'GIF87a',b'GIF89a'))
            self.assertEqual(z.read(f'ppt/slides/slide{42+61*7}.xml'),other)

if __name__=='__main__':unittest.main(verbosity=2)
