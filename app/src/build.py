"""Compile the Witcher Resume app with the C# compiler that ships with Windows, self-test it and zip it."""
import struct
import os
import subprocess
import sys
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
VERSION = '1.1.0'
BIN = ROOT / 'bin'
RELEASE = ROOT.parent
ART = RELEASE / 'art'
EXE = BIN / 'WitcherResume.exe'
ICO = BIN / 'WitcherResume.ico'
BG = BIN / 'app_bg.jpg'
# Optional QA preview only: set W3_GAME_DIR to your The Witcher 3 folder to render qa/panel-preview.png
GAME_DIR = os.environ.get('W3_GAME_DIR')
WITCHER = Path(GAME_DIR) / 'bin' / 'x64_dx12' / 'witcher3.exe' if GAME_DIR else None
OUT = RELEASE / f'Witcher-Resume-App-{VERSION}.zip'
CSC = Path(r'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe')


def run(cmd):
    result = subprocess.run(cmd, capture_output=True, text=True)
    out = '\n'.join(l for l in (result.stdout + result.stderr).splitlines() if 'error' in l.lower() or 'warning' in l.lower())
    if out:
        print(out)
    if result.returncode:
        sys.exit('failed: ' + ' '.join(cmd[:2]))


def icon():
    """Ink raven art and multi-size icon from art/raven.py (Pillow + NumPy)."""
    sys.path.insert(0, str(ART))
    import raven
    raven.build()
    ICO.write_bytes((ART / 'out' / 'WitcherResume.ico').read_bytes())
    BG.write_bytes((ART / 'out' / 'app_bg.jpg').read_bytes())


def images():
    """Presentation images (EN/ES, 1920x1080) drawn by ImageGen.cs: original art only."""
    gen = BIN / 'ImageGen.exe'
    run([str(CSC), '/nologo', '/codepage:65001', f'/out:{gen}', '/r:System.Drawing.dll',
         str(HERE / 'ImageGen.cs')])
    run([str(gen), str(RELEASE / 'images'), str(ART / 'out')])
    gen.unlink()


def build():
    BIN.mkdir(exist_ok=True)
    (ROOT / 'qa').mkdir(exist_ok=True)
    icon()
    images()
    cmd = [str(CSC), '/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
           f'/out:{EXE}', f'/win32icon:{ICO}', f'/resource:{ICO},WitcherResume.ico', f'/resource:{BG},app_bg.jpg',
           '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
           str(HERE / 'WitcherResumeApp.cs'), str(HERE / 'Dashboard.cs'), str(HERE / 'Resume.cs'),
           str(HERE / 'ProgramGroup.cs')]
    result = subprocess.run(cmd, capture_output=True, text=True)
    print(result.stdout + result.stderr)
    if result.returncode:
        sys.exit('compile failed')

    if WITCHER and WITCHER.exists():
        panel = ROOT / 'qa' / 'panel-preview.png'
        panel.parent.mkdir(exist_ok=True)
        subprocess.run([str(EXE), '--render', str(panel), str(WITCHER)], timeout=60, check=True)
        print(panel)

    report = ROOT / 'qa' / 'selftest.txt'
    report.parent.mkdir(exist_ok=True)
    code = subprocess.run([str(EXE), '--selftest', str(report)], timeout=60).returncode
    print(report.read_text(encoding='utf-8'))
    if code:
        sys.exit('self-test failed')

    files = {'Witcher Resume App/WitcherResume.exe': EXE.read_bytes(),
             'Witcher Resume App/LEEME.md': (ROOT / 'LEEME.md').read_bytes(),
             'Witcher Resume App/COMO-FUNCIONA.txt': (ROOT / 'COMO-FUNCIONA.txt').read_bytes()}
    with ZipFile(OUT, 'w', ZIP_DEFLATED, compresslevel=9) as archive:
        for name, data in files.items():
            info = ZipInfo(name, (2026, 12, 19, 0, 0, 0))
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data, compress_type=ZIP_DEFLATED, compresslevel=9)
    print(OUT)


if __name__ == '__main__':
    build()
