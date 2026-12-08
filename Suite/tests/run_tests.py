from pathlib import Path
import sys,subprocess,re,json,os,uuid
root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/'tests'))
from test_integration import make_deck,video

folder=root/('packaging/suite-tests-'+uuid.uuid4().hex[:10]);folder.mkdir(parents=True,exist_ok=False)
text='<p:sp><p:nvSpPr><p:cNvPr id="99" name="Title"/><p:cNvSpPr/><p:nvPr/></p:nvSpPr><p:spPr/><p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r><a:rPr><a:latin typeface="Arial"/></a:rPr><a:t>Xum integration fixture</a:t></a:r></a:p></p:txBody></p:sp>'
make_deck(folder/'Primeiro.pptx',[dict(shapes=video()+text)])
make_deck(folder/'Segundo.pptx',[dict(shapes=text),dict(shapes=text)])
version=re.search(r'Value\s*=\s*"([\d.]+)"',(root/'Suite/.build/BuildVersion.cs').read_text(encoding='utf-8-sig')).group(1)
major,minor,patch=map(int,version.split('.'));next_version=f'{major}.{minor}.{patch+1}'
fixture=folder/'UpdatePayload.exe';cs=folder/'UpdatePayload.cs'
cs.write_text(f'using System.Reflection;[assembly:AssemblyProduct("Xum PPT Optimizer   ")][assembly:AssemblyCompany("XumWorks   ")][assembly:AssemblyFileVersion("{next_version}.0")]public static class EmptyPayload{{public static int Main(){{return 0;}}}}')
compiler=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
subprocess.run([str(compiler),'/nologo','/target:winexe',f'/out:{fixture}',str(cs)],check=True)
sources=sorted((root/'src').glob('*.cs'))+sorted((root/'PPT_Fontes/src').glob('*.cs'))+sorted((root/'Suite/src').glob('*.cs'))+[root/'Suite/.build/BuildVersion.cs',root/'Suite/tests/SuiteTests.cs',root/'Suite/tests/UpdateTests.cs']
test=folder/'SuiteTests.exe';refs=['System.Windows.Forms.dll','System.Drawing.dll','Microsoft.CSharp.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Xml.Linq.dll','System.Web.Extensions.dll']
subprocess.run([str(compiler),'/nologo','/codepage:65001','/target:exe','/main:SuiteTests',f'/out:{test}',f'/resource:{root}/Suite/assets/app-icon.png,Xum.Brand.png',f'/resource:{root}/Suite/assets/app.ico,Xum.App.ico',*['/reference:'+r for r in refs],*map(str,sources)],check=True)
result=subprocess.run([str(test),str(folder),str(fixture),next_version],capture_output=True,timeout=180)
print(result.stdout.decode(errors='replace'));print(result.stderr.decode(errors='replace'))
(folder/'test-result.json').write_text(json.dumps({'exit':result.returncode,'stdout':result.stdout.decode(errors='replace'),'stderr':result.stderr.decode(errors='replace')},indent=2))
assert result.returncode==0
