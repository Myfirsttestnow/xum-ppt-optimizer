from pathlib import Path
import base64,subprocess
root=Path(__file__).resolve().parents[2]
source=root/'Suite/assets/app-icon.png'
if not source.exists():
    source.write_bytes(base64.b64decode(source.with_name(source.name+'.b64').read_text()))
(root/'packaging').mkdir(exist_ok=True)
compiler=Path(r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe')
helper=root/'packaging/BuildIcon.exe'
subprocess.run([str(compiler),'/nologo','/reference:System.Drawing.dll',f'/out:{helper}',str(root/'Suite/tools/BuildIcon.cs')],check=True)
subprocess.run([str(helper),str(source),str(root/'Suite/assets/app.ico')],check=True)
print('Icon assets created')
