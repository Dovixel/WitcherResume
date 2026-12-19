"""Offline checks of the Witcher Resume package against the installed Remastered 5.x game."""
import hashlib
import io
import os
import re
import struct
import sys
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / 'src'))
import build  # noqa: E402

if not os.environ.get('W3_GAME_DIR'):
    sys.exit('Set W3_GAME_DIR to your The Witcher 3 install folder')
GAME = Path(os.environ['W3_GAME_DIR'])
SCRIPTS = GAME / 'content/content0/scripts'
USER_INPUT = Path(os.environ['USERPROFILE']) / 'Documents/The Witcher 3/input.settings'


def varint(f):
    b = f.read(1)[0]
    n, shift, more = b & 63, 6, b & 64
    while more:
        b = f.read(1)[0]
        n |= (b & 127) << shift
        shift += 7
        more = b & 128
    return n


def table(data, magic):
    f = io.BytesIO(data)
    assert f.read(8) == b'RTSW\xa4\x00\x00\x00'
    f.read(2)
    rows = {i ^ magic: (o, n) for i, o, n in struct.iter_unpack('<III', f.read(12 * varint(f)))}
    keys = {k: i ^ magic for k, i in struct.iter_unpack('<II', f.read(8 * varint(f)))}
    payload = f.read(varint(f))
    return rows, keys, payload


def decode(payload, off, n, magic):
    seed, out = (magic >> 8) & 65535, bytearray()
    for i, v in enumerate(payload[off:off + n]):
        s = i % 16
        out.append(v ^ ((((seed << s) | (seed >> (16 - s))) & 0xFFFFFFFF) * (n + 1) & 255))
    return out.decode('utf-8')


build.build()
h1 = hashlib.sha256(build.OUT.read_bytes()).hexdigest()
build.build()
assert hashlib.sha256(build.OUT.read_bytes()).hexdigest() == h1, 'non-deterministic zip'

with ZipFile(build.OUT) as z:
    assert z.testzip() is None
    names = z.namelist()
    assert len(names) == len(set(names)) == 4 + len(build.LANG)
    menu = ET.fromstring(z.read(build.MENU))
    for lang in ('en', 'es'):
        _, magic = build.LANG[lang]
        rows, keys, payload = table(z.read(build.MOD + f'content/{lang}.w3strings'), magic)
        for tag, values in build.TEXT.items():
            assert decode(payload, *rows[keys[build.hashed(tag)]], magic) == values[lang == 'es'], tag
        vrows, vkeys, _ = table((GAME / f'content/content0/{lang}.w3strings').read_bytes(), magic)
        assert not set(rows) & set(vrows), 'string id collides with vanilla'
        assert not set(keys) & set(vkeys), 'string key collides with vanilla'
print('PASS: deterministic ZIP, layout, XML menu, v164 strings round trip (en/es UTF-8), no vanilla id/key collisions')

# every option/label referenced by the menu has a string; every script string exists
labels = {v.get('displayName') for v in menu.iter('Var')} | {o.get('displayName') for o in menu.iter('Option')}
for lab in labels:
    assert lab in build.TEXT or 'option_' + lab in build.TEXT, lab
src = (ROOT / 'src/WitcherResume.ws').read_text(encoding='ascii')
for key in re.findall(r'QkResNotify\("(\w+)"\)', src):
    assert key in build.TEXT, key
for var in re.findall(r"QkResOpt\('(\w+)'", src):
    assert var in {'QkRes' + o[0] for o in build.OPTIONS}, var
assert src.count('{') == src.count('}') and src.count('(') == src.count(')')
print('PASS: menu labels, notification keys and option ids are consistent; braces balanced')

# APIs the script calls must exist in the installed vanilla scripts
vanilla = '\n'.join(p.read_text(encoding='utf-16' if p.read_bytes()[:2] == b'\xff\xfe' else 'latin-1')
                    for p in SCRIPTS.rglob('*.ws'))
apis = ['GetVarValue', 'StringToInt', 'ShowNotification', 'GetLocStringByKeyExt', 'AreSavesLocked', 'SaveGame',
        'GetNumSaveSlots', 'Unpause', 'Pause', 'RequestExit', 'RequestEndGame', 'OnSaveCompleted',
        'OnGameSaveListUpdated', 'GetRootMenu', 'GetSubMenu', 'AreSavesInitialized', 'GetPopup',
        'GetRecentListSG', 'LoadLastSave', 'OnConfigUI', 'OnActionConfirmed', 'IsDialogOrCutscenePlaying',
        'IsInCombat', 'IsInNonGameplayCutscene', 'IsBlackscreenOrFading', 'HasBlackscreenRequested',
        'IsPaused', 'IsAnyMenu', 'RegisterListener', 'UnregisterListener', 'IsPressed', 'OnSpawned', 'OnDestroyed']
missing = [a for a in apis if not re.search(r'function\s+' + a + r'\s*\(|event\s+' + a + r'\s*\(', vanilla)]
assert not missing, missing
for field in ('public var isMainMenu', 'private var panelMode', 'IGMActionType_CloseGame', 'IGMActionType_Quit'):
    assert field in vanilla, field
print('PASS: all', len(apis), 'called APIs/events exist in installed scripts')

if USER_INPUT.exists():
    text = USER_INPUT.read_text(encoding='utf-16' if USER_INPUT.read_bytes()[:2] == b'\xff\xfe' else 'latin-1')
    assert 'IK_F7=' not in text, 'F7 already bound in input.settings'
    print('PASS: F7 is free in the local input.settings')
print('SHA256:', h1)
print('LIMIT: offline checks only; in-game compile, boot auto-continue and save/exit flow need a real test.')
