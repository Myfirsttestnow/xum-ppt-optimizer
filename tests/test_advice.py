from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]

class AdviceTests(unittest.TestCase):
    def test_resolution_estimates_and_conservative_cases(self):
        with tempfile.TemporaryDirectory(prefix='ppt-advice-tests-') as directory:
            out=Path(directory)/'AdviceTests.exe'
            compiler=Path(r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe')
            references=['System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Xml.Linq.dll','System.Web.Extensions.dll','Microsoft.CSharp.dll']
            sources=[ROOT/'src'/name for name in ['Engine.cs','Conversion.cs','PowerPointRenderer.cs','QualityAdvisor.cs']]+[ROOT/'tests/AdviceTests.cs']
            build=subprocess.run([str(compiler),'/nologo','/target:exe',f'/out:{out}',*['/reference:'+r for r in references],*map(str,sources)],capture_output=True,timeout=30)
            self.assertEqual(build.returncode,0,build.stdout.decode(errors='replace'))
            run=subprocess.run([str(out)],capture_output=True,timeout=30)
            self.assertEqual(run.returncode,0,run.stderr.decode(errors='replace'))

if __name__=='__main__':unittest.main(verbosity=2)
