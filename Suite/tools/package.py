"""Build a portable release from an explicit source allowlist, never the workspace."""
from pathlib import Path
import argparse, hashlib, json, re, zipfile

ROOT = Path(__file__).resolve().parents[2]
FILES = ['README.md', 'LICENSE.txt', 'LEIA-PRIMEIRO.txt', '.gitignore',
         '.github/workflows/release.yml', 'Suite/build.ps1',
         'Suite/assets/app-icon.png', 'Suite/assets/app.ico',
         'Suite/tools/BuildIcon.cs', 'Suite/tools/prepare_icon.py',
         'Suite/tools/bootstrap-ffmpeg.ps1', 'Suite/tools/package.py',
         'Suite/tools/bootstrap-inno.ps1', 'Suite/tools/build-installer.py',
         'Suite/installer/XumPPTOptimizer.iss',
         'Suite/tests/run_tests.py', 'PPT_Fontes/build.ps1',
         'Suite/tests/installer_smoke.py',
         'Suite/tests/public-update-check.ps1',
         'PPT_Fontes/tests/run.ps1', 'PPT_Fontes/README.md', 'build.ps1']
PATTERNS = ['src/*.cs', 'PPT_Fontes/src/*.cs', 'PPT_Fontes/tests/*.cs',
            'Suite/src/*.cs', 'Suite/tests/*.cs', 'tests/*.py', 'tests/*.cs', 'docs/*.md']
TOOL_HASHES = {
 'tools/ffmpeg/ffmpeg.exe':'ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07',
 'tools/ffmpeg/ffprobe.exe':'df0199f606faa88e9ad192732a7c3987acfb647663534c297772e17730611a08'}

def digest(path):
    with path.open('rb') as stream:
        h=hashlib.sha256()
        for block in iter(lambda: stream.read(1024*1024),b''): h.update(block)
        return h.hexdigest()

def source_files():
    paths={ROOT/name for name in FILES}
    for pattern in PATTERNS: paths.update(ROOT.glob(pattern))
    for path in paths:
        if not path.is_file(): raise FileNotFoundError(path)
        if path.suffix.lower() in {'.pptx','.pptm','.mp4','.mov','.zip','.b64'}:
            raise ValueError('Private/runtime file in source list: '+str(path))
    return sorted(paths,key=lambda p:p.relative_to(ROOT).as_posix())

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--version',default='3.0.0')
    parser.add_argument('--manifest-only',action='store_true')
    args=parser.parse_args()
    if not re.fullmatch(r'\d+\.\d+\.\d+',args.version): raise ValueError('Invalid version')
    sources=source_files()
    if args.manifest_only:
        print(json.dumps([p.relative_to(ROOT).as_posix() for p in sources],indent=2)); return
    exe=ROOT/'dist/XumPPTOptimizer.exe'
    if not exe.is_file(): raise FileNotFoundError(exe)
    for name,expected in TOOL_HASHES.items():
        if digest(ROOT/name)!=expected: raise ValueError('Unverified runtime: '+name)
    archive=ROOT/f'dist/Xum_PPT_Optimizer-{args.version}-Windows-x64.zip'
    if archive.exists(): raise FileExistsError('Release already exists: '+str(archive))
    entries={name:ROOT/name for name in ['README.md','LICENSE.txt','LEIA-PRIMEIRO.txt',*TOOL_HASHES,'tools/ffmpeg/LICENSE','tools/ffmpeg/README.txt']}
    entries['XumPPTOptimizer.exe']=exe
    entries.update({'source/'+p.relative_to(ROOT).as_posix():p for p in sources})
    with zipfile.ZipFile(archive,'x',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for name,path in sorted(entries.items()): z.write(path,name)
    checksum=digest(archive)
    (ROOT/'dist/SHA256SUMS.txt').write_text(f'{checksum}  {archive.name}\n',encoding='ascii')
    manifest={'version':args.version,'archive':archive.name,'bytes':archive.stat().st_size,
              'sha256':checksum,'entries':list(sorted(entries))}
    (ROOT/f'dist/release-{args.version}.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in manifest.items() if k!='entries'},indent=2))

if __name__=='__main__': main()
