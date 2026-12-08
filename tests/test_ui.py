"""Instantiate WinForms and exercise real handlers without opening desktop windows."""
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]

class UiTests(unittest.TestCase):
    def test_dialog_initialization_and_slide_selection_regression(self):
        with tempfile.TemporaryDirectory(prefix='ppt-ui-tests-') as directory:
            out=Path(directory)/'UiRegressionTests.exe'
            compiler=Path(r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe')
            sources=list((ROOT/'src').glob('*.cs'))+[ROOT/'tests/UiRegressionTests.cs']
            references=['System.Windows.Forms.dll','System.Drawing.dll','Microsoft.CSharp.dll',
                'System.IO.Compression.dll','System.IO.Compression.FileSystem.dll',
                'System.Xml.Linq.dll','System.Web.Extensions.dll']
            command=[str(compiler),'/nologo','/target:exe','/main:UiRegressionTests',f'/out:{out}',
                *['/reference:'+s for s in references],*map(str,sources)]
            build=subprocess.run(command,capture_output=True,timeout=30)
            self.assertEqual(build.returncode,0,build.stdout.decode(errors='replace'))
            run=subprocess.run([str(out)],capture_output=True,timeout=30)
            self.assertEqual(run.returncode,0,run.stderr.decode(errors='replace'))

if __name__=='__main__':unittest.main(verbosity=2)
