"""Composite layer planning, without requiring desktop PowerPoint."""
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

from test_integration import EXE, ROOT, make_deck, video, overlay
from test_backgrounds import replace_entries

class CompositeTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='ppt-composite-test-')
        self.folder=Path(self.tmp.name);self.deck=self.folder/'Twenty loops.pptx'
    def tearDown(self):self.tmp.cleanup()
    def plan(self,expected=0):
        report=self.folder/'plan.json'
        run=subprocess.run([str(EXE),'--composite-plan',str(self.deck),str(report),'--slides','1'],capture_output=True,timeout=30)
        data=json.loads(report.read_text(encoding='utf-8'))
        self.assertEqual(run.returncode,expected,data);return data
    def test_twenty_loops_with_interleaved_static_layer_and_editable_title(self):
        static=overlay().replace('id="99"','id="88"')
        shapes=video(shape=2)+static+''.join(video(shape=i+3) for i in range(19))+overlay()
        make_deck(self.deck,[dict(shapes=shapes)])
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        plan=self.plan();self.assertEqual(len(plan['Videos']),20)
        self.assertEqual(len(plan['BakedIds']),21);self.assertIn('88',plan['BakedIds'])
        self.assertEqual(plan['ForegroundIds'],['99'])
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
    def test_grouped_video_requires_ungrouping(self):
        group='<p:grpSp><p:nvGrpSpPr><p:cNvPr id="80" name="Group"/></p:nvGrpSpPr><p:grpSpPr/>'+video(shape=3)+'</p:grpSp>'
        make_deck(self.deck,[dict(shapes=video(shape=2)+group)])
        result=self.plan(expected=1);self.assertIn('grupos',result['Error'])
    def test_shared_master_video_is_rejected(self):
        make_deck(self.deck,[dict(shapes=video(shape=2)+video(shape=3))],master_video=True)
        result=self.plan(expected=1);self.assertIn('mestre/layout',result['Error'])
    def test_signed_deck_is_rejected(self):
        make_deck(self.deck,[dict(shapes=video(shape=2)+video(shape=3))])
        replace_entries(self.deck,{'_xmlsignatures/sig1.xml':b'signed'})
        self.assertIn('assinatura',self.plan(expected=1)['Error'])

if __name__=='__main__':unittest.main(verbosity=2)
