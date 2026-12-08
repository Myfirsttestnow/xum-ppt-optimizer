"""Compile the same verified release into an installer, with no private files."""
from pathlib import Path
import argparse, json, shutil, subprocess, uuid, zipfile
from package import ROOT, digest

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--version',required=True)
    parser.add_argument('--compiler',default=str(ROOT/'packaging/inno-6.7.4/ISCC.exe'))
    args=parser.parse_args()
    archive=ROOT/f'dist/Xum_PPT_Optimizer-{args.version}-Windows-x64.zip'
    receipt=json.loads((ROOT/f'dist/release-{args.version}.json').read_text(encoding='utf-8'))
    assert digest(archive)==receipt['sha256'], 'Portable release checksum mismatch'
    payload=ROOT/('packaging/installer-payload-'+uuid.uuid4().hex)
    payload.mkdir(parents=True)
    wanted=['XumPPTOptimizer.exe','README.md','LICENSE.txt','LEIA-PRIMEIRO.txt',
            'tools/ffmpeg/ffmpeg.exe','tools/ffmpeg/ffprobe.exe','tools/ffmpeg/LICENSE','tools/ffmpeg/README.txt']
    with zipfile.ZipFile(archive) as z:
        for name in wanted:
            target=payload/name
            target.parent.mkdir(parents=True,exist_ok=True)
            with z.open(name) as src, target.open('xb') as dst: shutil.copyfileobj(src,dst)
    (payload/'xum-installed.txt').write_text('C4DDFAD5-772E-4607-B3B5-4F5E99EF07DF',encoding='ascii')
    out=ROOT/f'dist/Xum_PPT_Optimizer-{args.version}-Setup.exe'
    if out.exists(): raise FileExistsError(out)
    subprocess.run([args.compiler,f'/DAppVersion={args.version}',f'/DPayloadDir={payload}',
                    f'/DRepoRoot={ROOT}',f'/DReleaseDir={ROOT}/dist',
                    str(ROOT/'Suite/installer/XumPPTOptimizer.iss')],check=True)
    checksum=digest(out)
    with (ROOT/'dist/SHA256SUMS.txt').open('a',encoding='ascii') as sums: sums.write(f'{checksum}  {out.name}\n')
    receipt['installer']={'name':out.name,'sha256':checksum,'bytes':out.stat().st_size}
    (ROOT/f'dist/release-{args.version}.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8')
    print(json.dumps(receipt['installer'],indent=2))

if __name__=='__main__': main()
