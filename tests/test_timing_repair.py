"""Office-style playback timelines: prune GIF controls, preserve real animation."""
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
import xml.etree.ElementTree as E
import zipfile

from test_integration import make_deck,video,overlay,run_cli
from test_backgrounds import replace_entries,optimize,NS
import test_backgrounds as backgrounds

P=NS['p']

def timeline(stripped=False,mixed=False,dependent=False):
    def effect(ident,cmd):
        body='' if stripped else f'<p:childTnLst><p:cmd type="call" cmd="{cmd}"><p:cBhvr><p:cTn id="{ident+1}" dur="1" fill="hold"/><p:tgtEl><p:spTgt spid="2"/></p:tgtEl></p:cBhvr></p:cmd></p:childTnLst>'
        return f'<p:par><p:cTn id="{ident}" presetClass="mediacall" presetID="1" nodeType="clickEffect" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst>{body}</p:cTn></p:par>'
    movie='' if stripped else '<p:video><p:cMediaNode mute="1"><p:cTn id="7" repeatCount="indefinite" fill="remove" display="0"/><p:tgtEl><p:spTgt spid="2"/></p:tgtEl></p:cMediaNode></p:video>'
    reference='<p:cond evt="onEnd" delay="0"><p:tn val="5"/></p:cond>' if dependent else '<p:cond delay="0"/>'
    fade=f'<p:par><p:cTn id="20" fill="hold" nodeType="clickEffect"><p:stCondLst>{reference}</p:stCondLst><p:childTnLst><p:animEffect transition="in" filter="fade"><p:cBhvr><p:cTn id="21" dur="500"/><p:tgtEl><p:spTgt spid="99"/></p:tgtEl></p:cBhvr></p:animEffect></p:childTnLst></p:cTn></p:par>' if mixed or dependent else ''
    pause='<p:par><p:cTn id="50" dur="750"><p:childTnLst/></p:cTn></p:par>' if mixed else ''
    return f'''<p:timing><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"><p:childTnLst>
      <p:seq concurrent="1" nextAc="seek"><p:cTn id="2" dur="indefinite" nodeType="mainSeq"><p:childTnLst>
      <p:par><p:cTn id="3" fill="hold"><p:stCondLst><p:cond delay="indefinite"/><p:cond evt="onBegin" delay="0"><p:tn val="2"/></p:cond></p:stCondLst><p:childTnLst>
      <p:par><p:cTn id="4" fill="hold"><p:childTnLst>{effect(5,'playFrom(0.0)')}{fade}</p:childTnLst></p:cTn></p:par>
      </p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn><p:prevCondLst><p:cond evt="onPrev" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst><p:nextCondLst><p:cond evt="onNext" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst></p:seq>
      {movie}<p:seq concurrent="1" nextAc="seek"><p:cTn id="8" nodeType="interactiveSeq" restart="whenNotActive" fill="hold"><p:stCondLst><p:cond evt="onClick" delay="0"><p:tgtEl><p:spTgt spid="2"/></p:tgtEl></p:cond></p:stCondLst><p:childTnLst><p:par><p:cTn id="9"><p:childTnLst><p:par><p:cTn id="10"><p:childTnLst>{effect(11,'togglePause')}</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:seq>{pause}
      </p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>'''

def structure(x):return x.tag,sorted(x.attrib.items()),(x.text or '').strip(),[structure(c) for c in x]

class TimingRepairTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        backgrounds.BackgroundTests.setUpClass();cls.payload=backgrounds.BackgroundTests.payload
    @classmethod
    def tearDownClass(cls):backgrounds.BackgroundTests.tearDownClass()
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='ppt-timing-');self.folder=Path(self.tmp.name);self.deck=self.folder/'Deck.pptx'
    def tearDown(self):self.tmp.cleanup()
    def fixture(self,**kwargs):
        make_deck(self.deck,[dict(shapes=video()+overlay(),timing=timeline(**kwargs))])
        replace_entries(self.deck,{'ppt/media/shared.mp4':self.payload})
    def test_gif_removes_whole_office_playback_tree_when_no_animation_remains(self):
        self.fixture();result=optimize(self.deck,self.folder/'gif.json',mode='gif',extra=('--allow-larger',))
        self.assertEqual(result['ReplacedObjects'],1,result)
        with zipfile.ZipFile(result['Output']) as z:
            slide=E.fromstring(z.read('ppt/slides/slide42.xml'))
            self.assertIsNone(slide.find('p:timing',NS));self.assertIsNotNone(slide.find('.//p:sp',NS))
    def test_gif_preserves_other_animation_and_unrelated_intentional_pause(self):
        self.fixture(mixed=True)
        with zipfile.ZipFile(self.deck) as z:before=E.fromstring(z.read('ppt/slides/slide42.xml'))
        result=optimize(self.deck,self.folder/'mixed.json',mode='gif',extra=('--allow-larger',))
        self.assertEqual(result['ReplacedObjects'],1,result)
        with zipfile.ZipFile(result['Output']) as z:after=E.fromstring(z.read('ppt/slides/slide42.xml'))
        self.assertEqual(structure(before.find('.//p:animEffect',NS)),structure(after.find('.//p:animEffect',NS)))
        self.assertEqual(structure(before.find('.//p:cTn[@id="50"]',NS)),structure(after.find('.//p:cTn[@id="50"]',NS)))
        self.assertFalse(after.findall('.//p:cTn[@presetClass="mediacall"]',NS));self.assertFalse(after.findall('.//p:cTn[@nodeType="interactiveSeq"]',NS))
        ids={e.get('id') for e in after.findall('.//p:cTn',NS)}
        self.assertTrue(all(e.get('val') in ids for e in after.findall('.//p:tn',NS)))
    def test_gif_refuses_dependency_on_pruned_parent_timing(self):
        self.fixture(dependent=True)
        result=optimize(self.deck,self.folder/'dep.json',mode='gif',extra=('--allow-larger',),expected=2)
        self.assertIsNone(result['Output']);self.assertTrue(result['Errors'])
        with zipfile.ZipFile(self.deck) as z:self.assertIn('playFrom',z.read('ppt/slides/slide42.xml').decode())
    def test_recover_existing_copy_preserves_all_media_and_other_parts(self):
        self.fixture(stripped=True);before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        result=run_cli('--repair-timing',self.deck,self.folder/'repair.json')
        self.assertEqual(result['ModifiedParts'],['ppt/slides/slide42.xml'])
        with zipfile.ZipFile(self.deck) as old,zipfile.ZipFile(result['Output']) as new:
            self.assertEqual(set(old.namelist()),set(new.namelist()))
            for name in old.namelist():
                if name!='ppt/slides/slide42.xml':self.assertEqual(old.read(name),new.read(name),name)
            self.assertIsNone(E.fromstring(new.read('ppt/slides/slide42.xml')).find('p:timing',NS))
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
        repeat=run_cli('--repair-timing',result['Output'],self.folder/'repeat.json')
        self.assertIsNone(repeat['Output']);self.assertEqual(repeat['ModifiedParts'],[])
    def test_legacy_cleanup_preserves_live_effects(self):
        self.fixture(stripped=True,mixed=True)
        result=run_cli('--repair-timing',self.deck,self.folder/'mixed_repair.json')
        with zipfile.ZipFile(self.deck) as old,zipfile.ZipFile(result['Output']) as new:
            a=E.fromstring(old.read('ppt/slides/slide42.xml'));b=E.fromstring(new.read('ppt/slides/slide42.xml'))
            self.assertEqual(structure(a.find('.//p:animEffect',NS)),structure(b.find('.//p:animEffect',NS)))
            self.assertIsNotNone(b.find('.//p:cTn[@id="50"]/p:childTnLst',NS))
    def test_legacy_cleanup_refuses_external_timing_dependency(self):
        self.fixture(stripped=True,dependent=True)
        result=run_cli('--repair-timing',self.deck,self.folder/'blocked.json',expected=1)
        self.assertIn('sincronizacao',result['Error']);self.assertEqual(list(self.folder.glob('*corrigido*')),[])
    def test_mp4_optimization_also_repairs_existing_empty_media_effects(self):
        self.fixture(stripped=True)
        result=optimize(self.deck,self.folder/'mp4.json',extra=('--allow-larger',))
        self.assertEqual(result['RepairedTimingParts'],['ppt/slides/slide42.xml'])
        with zipfile.ZipFile(result['Output']) as z:self.assertIsNone(E.fromstring(z.read('ppt/slides/slide42.xml')).find('p:timing',NS))
    def test_valid_timeline_is_not_rewritten_by_recovery(self):
        self.fixture(mixed=True);result=run_cli('--repair-timing',self.deck,self.folder/'valid.json')
        self.assertIsNone(result['Output']);self.assertEqual(result['ModifiedParts'],[])

if __name__=='__main__':unittest.main(verbosity=2)
