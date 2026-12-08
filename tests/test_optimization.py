"""Conservative picture optimization, shared video clips and principal extraction."""
import binascii
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
import zlib

from test_integration import EXE, make_deck, video, overlay, timing, run_cli, rels
from test_conversion import FFMPEG, command, probe, edit_slide
from test_backgrounds import replace_entries, NS

P='http://schemas.openxmlformats.org/presentationml/2006/main'
R='http://schemas.openxmlformats.org/officeDocument/2006/relationships'

def png(width,height,rgba=False,metadata=False,depth=8):
    channels=4 if rgba else 3
    row=b''.join(bytes((x%256,(x*3)%256,(x*7)%256,0 if x<width//3 else 255)[:channels]) for x in range(width))
    if depth==16:row=b''.join(bytes((b,b)) for b in row)
    raw=(b'\0'+row)*height
    def chunk(kind,data):return struct.pack('>I',len(data))+kind+data+struct.pack('>I',binascii.crc32(kind+data)&0xffffffff)
    out=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',width,height,depth,6 if rgba else 2,0,0,0))
    if metadata:out+=chunk(b'gAMA',struct.pack('>I',45455))+chunk(b'tEXt',b'Description\0Product reference color')
    out+=chunk(b'IDAT',zlib.compress(raw,0))+chunk(b'IEND',b'')
    return out

def png_chunks(data):
    offset=8;chunks=[]
    while offset<len(data):
        size=struct.unpack('>I',data[offset:offset+4])[0];kind=data[offset+4:offset+8];payload=data[offset+8:offset+8+size]
        crc=struct.unpack('>I',data[offset+8+size:offset+12+size])[0]
        assert crc==binascii.crc32(kind+payload)&0xffffffff
        chunks.append((kind,payload));offset+=size+12
    return chunks

def picture(shape=2,w=100,h=60,rid='photo',crop=''):
    return f'<p:pic><p:nvPicPr><p:cNvPr id="{shape}" name="Product image"/><p:cNvPicPr/><p:nvPr/></p:nvPicPr><p:blipFill><a:blip r:embed="{rid}"/>{crop}<a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{w}" cy="{h}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></p:spPr></p:pic>'

def image_deck(path,payload,shapes=None,extra_specs=None,unknown_reference=False):
    specs=[dict(shapes=picture() if shapes is None else shapes)]+(extra_specs or [])
    make_deck(path,specs)
    with zipfile.ZipFile(path) as z:entries={n:z.read(n) for n in z.namelist()}
    for index in range(len(specs)):
        name=f'ppt/slides/_rels/slide{42+index*7}.xml.rels';root=ET.fromstring(entries[name])
        ET.SubElement(root,'{http://schemas.openxmlformats.org/package/2006/relationships}Relationship',Id='photo',Type=R+'/image',Target='../media/product.png')
        entries[name]=ET.tostring(root)
    entries['ppt/media/product.png']=payload
    if unknown_reference:entries['ppt/notesSlides/_rels/notesSlide1.xml.rels']=rels([('image','image','../media/product.png',False)])
    with zipfile.ZipFile(path,'w',zipfile.ZIP_DEFLATED) as z:
        for name,data in entries.items():z.writestr(name,data)

class OptimizationTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix='ppt-opt-test-');self.folder=Path(self.tmp.name);self.deck=self.folder/'Products.pptx'
    def tearDown(self):self.tmp.cleanup()
    def optimize(self,*args):return run_cli('--optimize-ppt',self.deck,self.folder/'result.json',*args)
    def test_lossless_png_preserves_pixels_and_color_chunks(self):
        payload=png(700,420,rgba=True,metadata=True);image_deck(self.deck,payload)
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        plan=run_cli('--picture-advice',self.deck,self.folder/'plan.json')[0]
        self.assertFalse(plan['Resize']);self.assertTrue(plan['Selected'])
        result=self.optimize('--images-only','--lossless-images');self.assertEqual(result['ReplacedPictures'],1,result)
        change=result['PictureChanges'][0];self.assertTrue(change['PixelsUnchanged'])
        with zipfile.ZipFile(result['Output']) as z:
            output=z.read(change['NewMedia']);self.assertNotIn('ppt/media/product.png',z.namelist())
            old=png_chunks(payload);new=png_chunks(output)
            self.assertEqual([c for c in old if c[0]!=b'IDAT'],[c for c in new if c[0]!=b'IDAT'])
            self.assertEqual(zlib.decompress(b''.join(d for k,d in old if k==b'IDAT')),zlib.decompress(b''.join(d for k,d in new if k==b'IDAT')))
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
    def test_resize_oversized_png_preserves_alpha_and_two_times_footprint(self):
        image_deck(self.deck,png(1000,600,rgba=True))
        plan=run_cli('--picture-advice',self.deck,self.folder/'plan.json')[0]
        self.assertTrue(plan['Resize']);self.assertEqual((plan['TargetWidth'],plan['TargetHeight']),(360,216))
        result=self.optimize('--images-only');change=result['PictureChanges'][0]
        self.assertEqual(result['ReplacedPictures'],1,result);self.assertFalse(change['PixelsUnchanged'])
        with zipfile.ZipFile(result['Output']) as z:
            chunks=png_chunks(z.read(change['NewMedia']));header=dict(chunks)[b'IHDR'];self.assertEqual(struct.unpack('>II',header[:8]),(360,216));self.assertEqual(header[9],6)
    def test_all_image_uses_control_resolution_and_unknown_notes_protect_it(self):
        image_deck(self.deck,png(1000,600),extra_specs=[dict(shapes=picture(w=1000,h=600))])
        plan=run_cli('--picture-advice',self.deck,self.folder/'all.json')[0];self.assertFalse(plan['Resize']);self.assertEqual(plan['Slides'],[1,2])
        image_deck(self.deck,png(1000,600),unknown_reference=True)
        plan=run_cli('--picture-advice',self.deck,self.folder/'notes.json')[0];self.assertFalse(plan['Resize']);self.assertIn('notas',plan['Reason'])
    def test_crop_requires_more_pixels(self):
        image_deck(self.deck,png(1000,600),shapes=picture(crop='<a:srcRect l="25000" r="25000"/>'))
        plan=run_cli('--picture-advice',self.deck,self.folder/'crop.json')[0]
        self.assertGreaterEqual(plan['TargetWidth'],720)
    def test_sixteen_bit_png_is_only_optimized_losslessly(self):
        image_deck(self.deck,png(600,360,depth=16))
        plan=run_cli('--picture-advice',self.deck,self.folder/'16bit.json')[0];self.assertFalse(plan['Resize'])
        result=self.optimize('--images-only');self.assertTrue(result['PictureChanges'][0]['PixelsUnchanged'])
        with zipfile.ZipFile(result['Output']) as z:self.assertEqual(dict(png_chunks(z.read(result['PictureChanges'][0]['NewMedia'])))[b'IHDR'][8],16)
    def test_jpeg_resize_uses_full_chroma(self):
        photo=self.folder/'photo.jpg';command([FFMPEG,'-hide_banner','-v','error','-f','lavfi','-i','testsrc2=size=1600x900:rate=1','-frames:v','1','-c:v','mjpeg','-q:v','1',photo])
        image_deck(self.deck,photo.read_bytes())
        result=self.optimize('--images-only');self.assertEqual(result['ReplacedPictures'],1,result)
        change=result['PictureChanges'][0];out=self.folder/'resized.jpg'
        with zipfile.ZipFile(result['Output']) as z:out.write_bytes(z.read(change['NewMedia']))
        stream=probe(out)['streams'][0];self.assertEqual(stream['pix_fmt'],'yuvj444p');self.assertEqual(stream['width'],change['Width'])
    def test_shared_video_uses_are_trimmed_individually_and_audio_cache_separates_mute(self):
        movie=self.folder/'input.mkv';command([FFMPEG,'-hide_banner','-v','error','-f','lavfi','-i','testsrc=size=320x180:rate=25','-f','lavfi','-i','sine=frequency=500:sample_rate=48000','-t','1.2','-c:v','ffv1','-c:a','pcm_s16le',movie])
        make_deck(self.deck,[dict(shapes=video(),timing=timing(loop=True,mute=True)),dict(shapes=video())]);replace_entries(self.deck,{'ppt/media/shared.mp4':movie.read_bytes()})
        edit_slide(self.deck,42,start=200,end=300);edit_slide(self.deck,49,start=200,end=300)
        result=self.optimize('--videos-only','--slides','1');self.assertEqual(result['ReplacedObjects'],2,result)
        self.assertEqual(len({c['NewMedia'] for c in result['Changes']}),2)
        with zipfile.ZipFile(result['Output']) as z:
            self.assertNotIn('ppt/media/shared.mp4',z.namelist())
            for n,change in enumerate(result['Changes']):
                out=self.folder/f'clip{n}.mp4';out.write_bytes(z.read(change['NewMedia']));info=probe(out)
                self.assertEqual(len([s for s in info['streams'] if s['codec_type']=='audio']),n)
                self.assertAlmostEqual(float(info['streams'][0]['duration']),.7,delta=.08)
                self.assertEqual(info['streams'][0]['avg_frame_rate'],'25/1')
    def test_main_candidates_are_reviewable_and_export_both_formats(self):
        movie=self.folder/'input.mp4';command([FFMPEG,'-hide_banner','-v','error','-f','lavfi','-i','testsrc2=size=160x90:rate=25','-t','0.6','-c:v','mpeg4','-an',movie])
        make_deck(self.deck,[dict(shapes=video()),dict(shapes=video()+overlay()),dict(shapes=video(),timing=timing(loop=True,mute=True))]);replace_entries(self.deck,{'ppt/media/shared.mp4':movie.read_bytes()})
        scan=run_cli('--analyze',self.deck,self.folder/'scan.json');self.assertEqual([v['MainVideoCandidate'] for v in scan['Videos']],[True,False,False])
        refused=run_cli('--extract-main',self.deck,self.folder/'refused.json',expected=1);self.assertIn('--accept-candidates',refused['Error'])
        for fmt in ('h264','dxv3'):
            result=run_cli('--extract-main',self.deck,self.folder/(fmt+'.json'),'--accept-candidates','--format',fmt)
            self.assertEqual(result['Result']['Exported'],1,result);self.assertTrue(result['Analysis']['Videos'][0]['Output'])
            self.assertIsNone(result['Analysis']['Videos'][1]['Output'])

    def test_images_and_video_are_published_in_one_copy(self):
        movie=self.folder/'input.mkv';command([FFMPEG,'-hide_banner','-v','error','-f','lavfi','-i','testsrc=size=320x180:rate=25','-t','1.2','-c:v','ffv1','-an',movie])
        image_deck(self.deck,png(700,420,metadata=True),shapes=video()+picture(shape=8)+overlay())
        replace_entries(self.deck,{'ppt/media/shared.mp4':movie.read_bytes()})
        before=hashlib.sha256(self.deck.read_bytes()).hexdigest()
        result=self.optimize();self.assertEqual((result['ReplacedObjects'],result['ReplacedPictures']),(1,1),result)
        with zipfile.ZipFile(result['Output']) as z:
            self.assertIn(result['Changes'][0]['NewMedia'],z.namelist());self.assertIn(result['PictureChanges'][0]['NewMedia'],z.namelist())
            self.assertNotIn('ppt/media/shared.mp4',z.namelist());self.assertNotIn('ppt/media/product.png',z.namelist())
            xml=ET.fromstring(z.read('ppt/slides/slide42.xml'));self.assertIsNotNone(xml.find('.//p:sp',NS))
        self.assertEqual(hashlib.sha256(self.deck.read_bytes()).hexdigest(),before)
    def test_wide_gamut_video_is_preserved_in_design_profile(self):
        movie=self.folder/'hdr.mp4';command([FFMPEG,'-hide_banner','-v','error','-f','lavfi','-i','testsrc2=size=160x90:rate=25','-t','0.6','-c:v','libx264','-color_primaries','bt2020','-color_trc','smpte2084','-colorspace','bt2020nc','-an',movie])
        make_deck(self.deck,[dict(shapes=video())]);replace_entries(self.deck,{'ppt/media/shared.mp4':movie.read_bytes()})
        result=self.optimize('--videos-only');self.assertIsNone(result['Output']);self.assertEqual(result['Errors'],[])
        self.assertIn('HDR',result['Changes'][0]['Detail'])

if __name__=='__main__':unittest.main(verbosity=2)
