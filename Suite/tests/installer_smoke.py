"""Exercise silent install, actual update helper, CLI and safe uninstall.

Uses a unique test directory and refuses an existing installation entry. No GUI
PowerPoint instance is opened and no user presentation is read.
"""
from pathlib import Path
import argparse, hashlib, json, os, shutil, subprocess, sys, time, uuid, winreg

ROOT=Path(__file__).resolve().parents[2]
APPID='C4DDFAD5-772E-4607-B3B5-4F5E99EF07DF'
KEY=rf'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{{APPID}}}_is1'

def registered():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER,KEY,0,winreg.KEY_READ|winreg.KEY_WOW64_64KEY) as key:
            return winreg.QueryValueEx(key,'DisplayVersion')[0]
    except FileNotFoundError: return None

def run(args):
    result=subprocess.run(list(map(str,args)),capture_output=True,timeout=360,creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode: raise RuntimeError(f'Command exited {result.returncode}: {args[0]}\n'+result.stderr.decode(errors='replace'))

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--version',required=True);args=parser.parse_args()
    if registered() is not None: raise RuntimeError('An existing installation is registered. Refusing to touch it.')
    setup=ROOT/f'dist/Xum_PPT_Optimizer-{args.version}-Setup.exe'
    folder=ROOT/('packaging/installer-smoke-'+uuid.uuid4().hex[:12]);folder.mkdir(parents=True)
    target=folder/'installed';settings=folder/'settings';stage=settings/'updates'/'fixture';stage.mkdir(parents=True)
    run([setup,'/SP-','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/CURRENTUSER','/NOICONS',f'/DIR={target}',f'/LOG={folder}/install.log'])
    assert registered()==args.version,'Installer registration version differs'
    exe=target/'XumPPTOptimizer.exe'
    assert exe.is_file() and (target/'tools/ffmpeg/ffmpeg.exe').is_file()
    assert (target/'xum-installed.txt').read_text().strip()==APPID
    sys.path.insert(0,str(ROOT/'tests'));from test_integration import make_deck
    deck=target/'client-test.pptx';make_deck(deck,[dict(shapes='')]);original=deck.read_bytes()
    report=folder/'analysis.json';run([exe,'--inspect',deck,report,'--skip-probe'])
    assert json.loads(report.read_text(encoding='utf-8-sig'))['Product']=='Xum PPT Optimizer'
    # The baseline has this update helper, but an older product version. Replace
    # only this isolated test EXE to exercise the real process handoff.
    baseline=ROOT/'dist/InstallerBaseline.exe'
    run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',ROOT/'Suite/build.ps1','-Version','3.0.0','-OutputName',baseline.name])
    shutil.copy2(baseline,exe)
    package=stage/setup.name;shutil.copy2(setup,package)
    sha=hashlib.sha256(package.read_bytes()).hexdigest()
    (settings/'ready.json').write_text(json.dumps({'Kind':'installer','Version':args.version,'Archive':str(package),'Sha256':sha,'Directory':str(stage)}),encoding='utf-8')
    try:
        run([baseline,'--apply-update',stage,target,'2147483000','0'])
    except RuntimeError:
        for log in [stage/'install-result.txt',stage/'setup.log']:
            if log.exists(): print(log.name+'\n'+log.read_text(encoding='utf-8-sig',errors='replace')[-6000:])
        raise
    assert not (settings/'ready.json').exists(),'Ready update was not applied'
    assert registered()==args.version
    updateReport=folder/'updated.json';run([exe,'--inspect',deck,updateReport,'--skip-probe'])
    assert json.loads(updateReport.read_text(encoding='utf-8-sig'))['Version']==args.version
    assert deck.read_bytes()==original,'Update changed the user presentation'
    run([target/'unins000.exe','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',f'/LOG={folder}/uninstall.log'])
    for _ in range(30):
        if not exe.exists() and registered() is None: break
        time.sleep(.2)
    assert not exe.exists() and registered() is None,'Uninstall did not remove application registration'
    assert deck.read_bytes()==original,'Uninstall removed the user presentation'
    result={'version':args.version,'installed':True,'helper_updated':True,'uninstalled':True,'user_file_preserved':True}
    (folder/'result.json').write_text(json.dumps(result,indent=2))
    print('PASS: installer, real update helper, installed CLI and safe uninstall')

if __name__=='__main__': main()
