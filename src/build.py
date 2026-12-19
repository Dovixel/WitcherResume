"""Build the Witcher Resume ZIP (Remastered 5.x): script, options menu, key and v164 strings."""
from pathlib import Path
from struct import pack
from xml.etree import ElementTree as ET
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
VERSION = '1.0.0-alpha'
OUT = ROOT / f'Witcher-Resume-{VERSION}-Remastered.zip'
MOD = 'Mods/modWitcherResume/'
MENU = 'bin/config/r4game/user_config_matrix/pc/modWitcherResume.xml'
BASE_ID = 1975228100
# Remastered RTSW v164 language identifiers (same table verified for the installed 5.0 build).
LANG = {name: (0, 0) for name in 'ar br cn esmx kr tr ua'.split()}
LANG.update({'es': (0x18796651, 0x42387566), 'en': (0x43975139, 0x79321793),
             'fr': (0x23863176, 0x75921975), 'de': (0x75886138, 0x42791159),
             'pl': (0x83496237, 0x73946816), 'cz': (0x24987354, 0x21793217),
             'it': (0x45931894, 0x12375973), 'hu': (0x42378932, 0x67823218),
             'zh': (0x18632176, 0x16875467), 'ru': (0x63481486, 0x42386347),
             'jp': (0x54834893, 0x59825646)})
KEY_LABEL = ('Witcher Resume - Suspend (save and exit)', 'Witcher Resume - Suspender (guardar y salir)')
TEXT = {
    'panel_qkres_title': ('Witcher Resume', 'Witcher Resume'),
    'option_qkres_boot': ('Resume instantly when the game starts', 'Reanudar al instante al iniciar el juego'),
    'option_qkres_pause': ('Resume point when pausing', 'Punto de reanudación al pausar'),
    'option_qkres_exit': ('Resume point when exiting', 'Punto de reanudación al salir'),
    'option_qkres_interval': ('Periodic resume point', 'Punto de reanudación periódico'),
    'option_qkres_slot': ('Resume point type', 'Tipo de punto de reanudación'),
    'option_qkres_suspend': ('Suspend key action', 'Acción de la tecla Suspender'),
    'option_qkres_toast': ('"Resumed" notice', 'Aviso de "Reanudado"'),
    'qkres_key_suspend': KEY_LABEL,
    'option_qkres_key_suspend': KEY_LABEL,
    'input_qkres_key_suspend': KEY_LABEL,
    'qkres_off': ('Off', 'Desactivado'),
    'qkres_on': ('On', 'Activado'),
    'qkres_min5': ('Every 5 min', 'Cada 5 min'),
    'qkres_min10': ('Every 10 min', 'Cada 10 min'),
    'qkres_min15': ('Every 15 min', 'Cada 15 min'),
    'qkres_min30': ('Every 30 min', 'Cada 30 min'),
    'qkres_slot_quick': ('Quick save (1 slot, recommended)', 'Guardado rápido (1 ranura, recomendado)'),
    'qkres_slot_auto': ('New autosave (uses more disk)', 'Autoguardado nuevo (ocupa más disco)'),
    'qkres_to_desktop': ('Save and exit to desktop', 'Guardar y salir al escritorio'),
    'qkres_to_menu': ('Save and exit to main menu', 'Guardar y salir al menú principal'),
    'qkres_resumed': ('Witcher Resume: game resumed where you left off.',
                      'Witcher Resume: partida reanudada donde la dejaste.'),
    'qkres_suspending': ('Witcher Resume: suspending...', 'Witcher Resume: suspendiendo...'),
    'qkres_saving_exit': ('Witcher Resume: saving resume point...', 'Witcher Resume: guardando punto de reanudación...'),
    'qkres_cannot_suspend': ('Witcher Resume: you cannot suspend right now.',
                             'Witcher Resume: ahora no se puede suspender.'),
    'qkres_save_failed': ('Witcher Resume: the resume point could not be saved. Exit again to leave without it.',
                          'Witcher Resume: no se pudo guardar el punto. Vuelve a salir para salir sin él.'),
}
# (variable, option labels, default index)
OPTIONS = [
    ('Boot', ['qkres_off', 'qkres_on'], 1),
    ('Pause', ['qkres_off', 'qkres_on'], 1),
    ('Exit', ['qkres_off', 'qkres_on'], 1),
    ('Interval', ['qkres_off', 'qkres_min5', 'qkres_min10', 'qkres_min15', 'qkres_min30'], 2),
    ('Slot', ['qkres_slot_quick', 'qkres_slot_auto'], 0),
    ('Suspend', ['qkres_to_desktop', 'qkres_to_menu'], 0),
    ('Toast', ['qkres_off', 'qkres_on'], 1),
]
CONTROLS = (b'[Exploration]\r\nIK_F7=(Action=QkResSuspend)\r\n\r\n'
            b'[Horse]\r\nIK_F7=(Action=QkResSuspend)\r\n\r\n')


def key_rows():
    return [dict(builder='Input', id='QkResKeySuspend', displayName='qkres_key_suspend',
                 displayType='INPUTPC', actions='QkResSuspend')]


def menu():
    root = ET.Element('UserConfig')
    group = ET.SubElement(root, 'Group', id='QkRes', displayName='Mods.qkres_title')
    preset = ET.SubElement(ET.SubElement(group, 'PresetsArray'), 'Preset', id='0', displayName='qkres_on')
    for suffix, _, default in OPTIONS:
        ET.SubElement(preset, 'Entry', varId='QkRes' + suffix, value=str(default))
    visible = ET.SubElement(group, 'VisibleVars')
    for suffix, labels, _ in OPTIONS:
        var = 'QkRes' + suffix
        node = ET.SubElement(visible, 'Var', id=var, displayName='qkres_' + suffix.lower(),
                             displayType='OPTIONS', tags='customNames')
        opts = ET.SubElement(node, 'OptionsArray')
        for i, key in enumerate(labels):
            item = ET.SubElement(opts, 'Option', id=str(i), displayName=key)
            ET.SubElement(item, 'Entry', varId=var, value=str(i))
    native = ET.SubElement(root, 'Group', builder='Input', id='QkResInput', displayName='controls_pc', tags='keybinds')
    keys = ET.SubElement(native, 'VisibleVars')
    for row in key_rows():
        ET.SubElement(keys, 'Var', **row)
    ET.indent(root, space='    ')
    return ET.tostring(root, encoding='utf-8', xml_declaration=True) + b'\n'


def keyboard():
    return b'\r\n'.join(ET.tostring(ET.Element('Var', **row), encoding='utf-8') for row in key_rows()) + b'\r\n'


def hashed(s):
    value = 0
    for ch in s.lower():
        value = (31 * value + ord(ch)) & 0xFFFFFFFF
    return value


def vlq(n):
    result = bytearray()
    stride = 6
    while True:
        mask = 1 << stride
        result.append((n & (mask - 1)) | (mask if n >= mask else 0))
        n >>= stride
        if not n:
            return bytes(result)
        stride = 7


def localize(lang):
    # Verified 2026-12-19 by decoding the installed 5.0 es.w3strings: v164 stores UTF-8.
    code, magic = LANG[lang]
    records, hashes, payload = [], [], bytearray()
    for i, (tag, values) in enumerate(TEXT.items()):
        raw = values[int(lang in ('es', 'esmx'))].encode('utf-8')
        ident = (BASE_ID + i) ^ magic
        records.append((ident, len(payload), len(raw)))
        hashes.append((hashed(tag), ident))
        seed = (magic >> 8) & 65535
        for byte in raw:
            payload.append(byte ^ ((seed * (len(raw) + 1)) & 255))
            seed = ((seed << 1) | (seed >> 15)) & 65535
        payload.append(0)
    return (pack('<4sIH', b'RTSW', 164, code >> 16) +
            vlq(len(records)) + b''.join(pack('<III', *r) for r in sorted(records)) +
            vlq(len(hashes)) + b''.join(pack('<II', *r) for r in sorted(hashes)) +
            vlq(len(payload)) + payload + pack('<H', code & 65535))


def build():
    files = {MENU: menu(), MOD + 'input.settings.part.txt': CONTROLS, MOD + 'keyboard.txt': keyboard(),
             MOD + 'content/scripts/local/WitcherResume.ws': (HERE / 'WitcherResume.ws').read_bytes()}
    for lang in sorted(LANG):
        files[MOD + 'content/' + lang + '.w3strings'] = localize(lang)
    with ZipFile(OUT, 'w', ZIP_DEFLATED, compresslevel=9) as archive:
        for name, data in files.items():
            info = ZipInfo(name, (2026, 12, 19, 0, 0, 0))
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data, compress_type=ZIP_DEFLATED, compresslevel=9)
    return OUT


if __name__ == '__main__':
    print(build())
