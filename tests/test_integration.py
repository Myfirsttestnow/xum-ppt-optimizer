"""End-to-end package and byte preservation tests; Python standard library only.

Fixtures are synthetic OOXML packages with deterministic media bytes, not playable
video samples. They test extraction and slide mapping, not codec playback.
"""
import base64
import hashlib
import os
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path(__file__).resolve().parents[1]
EXE = Path(os.environ.get('XUM_TEST_EXE',str(ROOT / 'dist' / 'PptVideoSeparador-2.0.1.exe')))
P = 'http://schemas.openxmlformats.org/presentationml/2006/main'
A = 'http://schemas.openxmlformats.org/drawingml/2006/main'
R = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'
P14 = 'http://schemas.microsoft.com/office/powerpoint/2010/main'
REL = 'http://schemas.openxmlformats.org/package/2006/relationships'
PAYLOAD = bytes(range(256)) * 200 + b'\x00PPT video integrity test\xff'
PNG = base64.b64decode('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a1ioAAAAASUVORK5CYII=')

def rels(items):
    root = ET.Element('Relationships', xmlns=REL)
    for rid, typ, target, external in items:
        a = dict(Id=rid, Type='http://schemas.microsoft.com/office/2007/relationships/media' if typ=='media' else R+'/'+typ, Target=target)
        if external:
            a['TargetMode'] = 'External'
        ET.SubElement(root, 'Relationship', a)
    return ET.tostring(root)

def video(shape=2, x=0, y=0, w=1000, h=600, audio=False, trimmed=False, hidden=False):
    kind = 'audioFile' if audio else 'videoFile'
    trim = '<p14:trim st="1500.5" end="2000"/>' if trimmed else ''
    return f'''<p:pic><p:nvPicPr><p:cNvPr id="{shape}" name="Vídeo {shape}" hidden="{int(hidden)}"/>
      <p:cNvPicPr/><p:nvPr><a:{kind} r:link="vid"/><p:extLst><p:ext uri="media">
      <p14:media r:embed="embed">{trim}</p14:media></p:ext></p:extLst></p:nvPr></p:nvPicPr>
      <p:blipFill><a:blip r:embed="poster"/></p:blipFill>
      <p:spPr><a:xfrm><a:off x="{x}" y="{y}"/><a:ext cx="{w}" cy="{h}"/></a:xfrm></p:spPr></p:pic>'''

def overlay():
    return '''<p:sp><p:nvSpPr><p:cNvPr id="99" name="Title"/></p:nvSpPr><p:spPr>
      <a:xfrm><a:off x="10" y="10"/><a:ext cx="500" cy="100"/></a:xfrm><a:noFill/>
      </p:spPr><p:txBody><a:p><a:r><a:t>Title above video</a:t></a:r></a:p></p:txBody></p:sp>'''

def timing(shape=2, full=False, loop=False, mute=False, ancestor=False):
    repeat = ' repeatCount="indefinite"' if loop and not ancestor else ''
    outer = ' repeatCount="indefinite"' if ancestor else ''
    return f'''<p:timing><p:tnLst><p:par><p:cTn id="1" nodeType="tmRoot"><p:childTnLst>
      <p:par><p:cTn id="2"{outer}><p:childTnLst><p:video fullScrn="{int(full)}"><p:cMediaNode mute="{int(mute)}">
      <p:cTn id="3"{repeat}/><p:tgtEl><p:spTgt spid="{shape}"/></p:tgtEl></p:cMediaNode>
      </p:video></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>'''

def slide_xml(shapes, time='', hidden=False, master=True, tag='sld'):
    return f'''<p:{tag} xmlns:p="{P}" xmlns:a="{A}" xmlns:r="{R}" xmlns:p14="{P14}"
      xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
      show="{int(not hidden)}" showMasterSp="{int(master)}"><p:cSld><p:spTree>{shapes}</p:spTree></p:cSld>{time}</p:{tag}>'''

def make_deck(path, specs, master_video=False):
    """Slide part numbers deliberately differ from presentation order."""
    with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED) as z:
        z.writestr('[Content_Types].xml', '''<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="mp4" ContentType="video/mp4"/><Default Extension="wav" ContentType="audio/wav"/>
          <Default Extension="png" ContentType="image/png"/></Types>''')
        z.writestr('_rels/.rels', rels([('rId1','officeDocument','ppt/presentation.xml',False)]))
        z.writestr('ppt/presentation.xml', f'<p:presentation xmlns:p="{P}" xmlns:r="{R}"><p:sldIdLst>'+
            ''.join(f'<p:sldId id="{256+i}" r:id="s{i}"/>' for i in range(len(specs)))+
            '</p:sldIdLst><p:sldSz cx="1000" cy="600"/></p:presentation>')
        part_numbers = [42 + i*7 for i in range(len(specs))]
        z.writestr('ppt/_rels/presentation.xml.rels', rels([(f's{i}','slide',f'slides/slide{n}.xml',False) for i,n in enumerate(part_numbers)]))
        for n, spec in zip(part_numbers,specs):
            z.writestr(f'ppt/slides/slide{n}.xml',slide_xml(spec['shapes'],spec.get('timing',''),spec.get('hidden',False),spec.get('master',True)))
            target=spec.get('target','../media/shared.mp4');external=spec.get('external',False)
            relations=[('vid','video',target,external),('embed','media',target,external),('poster','image','../media/poster.png',False)]
            if master_video:
                relations.append(('layout','slideLayout','../slideLayouts/slideLayout1.xml',False))
            z.writestr(f'ppt/slides/_rels/slide{n}.xml.rels',rels(relations))
        z.writestr('ppt/media/shared.mp4',PAYLOAD)
        z.writestr('ppt/media/sound.wav',b'RIFF audio excluded')
        z.writestr('ppt/media/poster.png',PNG)
        if master_video:
            z.writestr('ppt/slideLayouts/slideLayout1.xml',slide_xml('',tag='sldLayout'))
            z.writestr('ppt/slideLayouts/_rels/slideLayout1.xml.rels',rels([('master','slideMaster','../slideMasters/slideMaster1.xml',False)]))
            z.writestr('ppt/slideMasters/slideMaster1.xml',slide_xml(video(shape=88),tag='sldMaster'))
            z.writestr('ppt/slideMasters/_rels/slideMaster1.xml.rels',rels([('vid','video','../media/shared.mp4',False),('embed','media','../media/shared.mp4',False),('poster','image','../media/poster.png',False)]))

def run_cli(mode, deck, report, *flags, expected=0):
    p=subprocess.run([str(EXE),mode,str(deck),str(report),*flags],capture_output=True,timeout=25)
    content=json.loads(report.read_text(encoding='utf-8')) if report.exists() else None
    if p.returncode != expected:
        raise AssertionError((p.returncode,expected,content,p.stderr.decode(errors='replace')))
    return content

class IntegrationTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='ppt-videos-test-')
        self.dir=Path(self.tmp.name);self.deck=self.dir/'Convenção técnica.pptx'
    def tearDown(self):
        self.tmp.cleanup()
    def test_slide_order_classifier_and_dedup(self):
        make_deck(self.deck,[
            dict(shapes=video(trimmed=True)+overlay()),
            dict(shapes=video(w=250,h=150),timing=timing(full=True),hidden=True),
            dict(shapes=video(w=250,h=150)),
            dict(shapes=video(),timing=timing(loop=True,mute=True)),
            dict(shapes=video(),timing=timing(loop=True)),
            dict(shapes=video()+video(shape=3,x=50,y=50,w=200,h=100)),
            dict(shapes=video(audio=True),target='../media/sound.wav'),
            dict(shapes=video(),target='https://example.com/movie.mp4',external=True),
        ])
        a=run_cli('--analyze',self.deck,self.dir/'scan.json')
        vs=a['Videos'];self.assertEqual(a['SlideCount'],8);self.assertEqual(len(vs),8)
        self.assertEqual([v['Slide'] for v in vs],[1,2,3,4,5,6,6,8])
        self.assertEqual([v['SuggestedCategory'] for v in vs[:5]],['Fundo','Tela cheia','Vídeo no slide','Fundo','Revisar'])
        self.assertTrue(vs[1]['HiddenSlide']);self.assertEqual(vs[0]['TrimStartMs'],'1500.5')
        self.assertTrue(all(v['Category']=='A classificar' for v in vs))
        self.assertFalse(vs[-1]['Embedded']);self.assertFalse(vs[-1]['Selected'])
        self.assertEqual(vs[5]['VideoNumber'],1);self.assertEqual(vs[6]['VideoNumber'],2)
    def test_export_bytes_names_source_and_collision(self):
        make_deck(self.deck,[dict(shapes=video()),dict(shapes=video()+overlay())])
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        result=run_cli('--export',self.deck,self.dir/'export1.json','--use-suggestions')
        self.assertEqual(result['Result']['Exported'],2)
        for v in result['Analysis']['Videos']:
            p=Path(v['Output']);self.assertTrue(p.parent.samefile(self.dir));self.assertEqual(p.read_bytes(),PAYLOAD)
            self.assertIn(f"_slide_{v['Slide']:03d}_",p.name)
            self.assertEqual(v['Sha256'],hashlib.sha256(PAYLOAD).hexdigest())
        first_paths=[Path(v['Output']) for v in result['Analysis']['Videos']]
        again=run_cli('--export',self.deck,self.dir/'export2.json','--use-suggestions')
        self.assertTrue(all(v['Output'].endswith('_2.mp4') for v in again['Analysis']['Videos']))
        self.assertTrue(all(p.read_bytes()==PAYLOAD for p in first_paths))
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
        self.assertTrue(Path(again['Result']['CsvReport']).exists())
    def test_group_transform_and_alternate_content(self):
        group='''<p:grpSp><p:nvGrpSpPr><p:cNvPr id="77" name="Group"/></p:nvGrpSpPr><p:grpSpPr><a:xfrm>
          <a:off x="0" y="0"/><a:ext cx="1000" cy="600"/><a:chOff x="10" y="20"/><a:chExt cx="100" cy="60"/>
          </a:xfrm></p:grpSpPr>'''+video(x=10,y=20,w=100,h=60)+'</p:grpSp>'
        alt='<mc:AlternateContent><mc:Choice Requires="p14">'+group+'</mc:Choice><mc:Fallback>'+video()+'</mc:Fallback></mc:AlternateContent>'
        make_deck(self.deck,[dict(shapes=alt)])
        a=run_cli('--analyze',self.deck,self.dir/'group.json');self.assertEqual(len(a['Videos']),1)
        self.assertEqual(a['Videos'][0]['Coverage'],1);self.assertEqual(a['Videos'][0]['Bounds']['X'],0)
    def test_master_inheritance_and_hidden_master(self):
        make_deck(self.deck,[dict(shapes=overlay()),dict(shapes='',master=False)],master_video=True)
        a=run_cli('--analyze',self.deck,self.dir/'master.json')
        self.assertEqual(len(a['Videos']),1);self.assertEqual(a['Videos'][0]['Slide'],1)
        self.assertEqual(a['Videos'][0]['Origin'],'Slide mestre')
    def test_missing_linked_audio_and_unused_media(self):
        make_deck(self.deck,[dict(shapes=video(),target='../media/missing.mp4'),dict(shapes=video(audio=True),target='../media/sound.wav')])
        a=run_cli('--analyze',self.deck,self.dir/'missing.json');self.assertEqual(len(a['Videos']),1)
        self.assertFalse(a['Videos'][0]['Available']);self.assertTrue(a['Warnings'])
    def test_corrupt_and_legacy_files_fail_clearly(self):
        self.deck.write_bytes(b'not a pptx')
        self.assertIn('Error',run_cli('--analyze',self.deck,self.dir/'corrupt.json',expected=1))
        legacy=self.dir/'old.ppt';legacy.write_bytes(b'legacy')
        error=run_cli('--analyze',legacy,self.dir/'legacy.json',expected=1)
        self.assertIn('salve uma cópia',error['Error'])
    def test_nested_loop_and_rotated_hidden_review(self):
        rotated=video().replace('<a:xfrm>','<a:xfrm rot="5400000">')
        make_deck(self.deck,[dict(shapes=video(),timing=timing(ancestor=True)),dict(shapes=rotated),dict(shapes=video(hidden=True))])
        a=run_cli('--analyze',self.deck,self.dir/'complex.json')
        self.assertTrue(a['Videos'][0]['Loop'])
        self.assertEqual([v['SuggestedCategory'] for v in a['Videos']],['Revisar']*3)
    def test_manual_review_guards(self):
        make_deck(self.deck,[dict(shapes=video()),dict(shapes=video()+overlay())])
        csc=Path(r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe')
        harness=self.dir/'GuardTests.exe'
        result=subprocess.run([str(csc),'/nologo','/target:exe',f'/out:{harness}',
            '/reference:System.IO.Compression.dll','/reference:System.IO.Compression.FileSystem.dll',
            '/reference:System.Xml.Linq.dll','/reference:System.Web.Extensions.dll','/reference:Microsoft.CSharp.dll',str(ROOT/'src'/'Engine.cs'),str(ROOT/'src'/'Conversion.cs'),str(ROOT/'src'/'PowerPointRenderer.cs'),str(ROOT/'tests'/'GuardTests.cs')],capture_output=True,timeout=25)
        self.assertEqual(result.returncode,0,result.stdout.decode(errors='replace'))
        run=subprocess.run([str(harness),str(self.deck)],capture_output=True,timeout=25)
        self.assertEqual(run.returncode,0,run.stderr.decode(errors='replace'))
    def test_subfolders_and_macro_enabled_container(self):
        self.deck=self.dir/'Apresentação.pptm';make_deck(self.deck,[dict(shapes=video())])
        a=run_cli('--export',self.deck,self.dir/'subfolders.json','--use-suggestions','--subfolders')
        self.assertIn('tela_cheia',Path(a['Analysis']['Videos'][0]['Output']).parts)
    def test_xml_external_entities_rejected(self):
        make_deck(self.deck,[dict(shapes=video())])
        with zipfile.ZipFile(self.deck) as z:
            contents={n:z.read(n) for n in z.namelist()}
        contents['ppt/presentation.xml']=b'<!DOCTYPE a [<!ENTITY boom SYSTEM "file:///C:/secret">]><a>&boom;</a>'
        with zipfile.ZipFile(self.deck,'w') as z:
            for n,b in contents.items():z.writestr(n,b)
        self.assertIn('Error',run_cli('--analyze',self.deck,self.dir/'dtd.json',expected=1))

if __name__=='__main__':
    unittest.main(verbosity=2)
