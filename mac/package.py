"""Build a Mac application ZIP from the exact upstream Electron release.
Keep framework links in the ZIP even if the build filesystem lacks symlinks.
"""
import argparse
import hashlib
import json
from pathlib import Path
import plistlib
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
import urllib.request
import zipfile

MAC = Path(__file__).resolve().parent
BUILD = MAC.parent / 'build'
ELECTRON = '45.8.1'
VERSION = json.loads((MAC/'package.json').read_text())['version']
BUNDLE = 'io.github.iassongm-cpu.dropwave'
SHA = {
    'arm64': '953b6663354bfe9cc51a2a75eb272d1f661a5c508bb0dab0f00cc94325d595ac',
    'x64': '437f2d5572d70ba33109620f246045075849a2042bc2f3c487cf04adb1f5752f',
}
SOURCES = ['main.cjs', 'preload.cjs', 'index.html', 'media.cjs', 'tools.cjs',
           'ui.js', 'skin.css', 'softclub.js', 'softclub.css', 'package.json']


def runtime(arch):
    dest = BUILD / f'darwin-{arch}.zip'
    if not dest.exists():
        url = f'https://github.com/electron/electron/releases/download/v{ELECTRON}/electron-v{ELECTRON}-darwin-{arch}.zip'
        urllib.request.urlretrieve(url, dest)
    if hashlib.sha256(dest.read_bytes()).hexdigest() != SHA[arch]:
        raise ValueError(f'Unexpected digest for {dest}')
    return zipfile.ZipFile(dest)


def write_entry(out, name, mode, data):
    entry = zipfile.ZipInfo(name)
    entry.create_system = 3
    entry.external_attr = mode << 16
    out.writestr(entry, data)


def make_zip(arch, signer):
    scratch = Path(tempfile.mkdtemp(prefix=f'{arch}-', dir=BUILD))
    app = scratch / 'Dropwave.app'
    contents = app / 'Contents'
    resources = contents / 'Resources'
    links, modes = {}, {}
    with runtime(arch) as electron:
        for item in electron.infolist():
            if not item.filename.startswith('Electron.app/') or item.is_dir():
                continue
            rel = item.filename[len('Electron.app/'):].replace('Electron Helper', 'Dropwave Helper')
            if rel == 'Contents/Resources/default_app.asar':
                continue
            if rel == 'Contents/MacOS/Electron':
                rel = 'Contents/MacOS/Dropwave'
            data = electron.read(item)
            mode = item.external_attr >> 16
            if stat.S_ISLNK(mode):
                links[rel] = data
                continue
            target = app / rel
            modes[rel] = mode
            target.parent.mkdir(parents=True, exist_ok=True)
            if rel.endswith('/Contents/Info.plist') or rel == 'Contents/Info.plist':
                info = plistlib.loads(data)
                main = rel == 'Contents/Info.plist'
                name = 'Dropwave' if main else target.parents[1].stem
                suffix = name.split('Helper')[-1].strip(' ()').lower()
                ident = BUNDLE if main else BUNDLE+'.helper'+('.'+suffix if suffix else '')
                info.update(CFBundleExecutable=name, CFBundleName=name, CFBundleDisplayName=name,
                            CFBundleIdentifier=ident, CFBundleShortVersionString=VERSION,
                            CFBundleVersion=VERSION)
                if main:
                    info.pop('ElectronAsarIntegrity', None)
                    info['LSApplicationCategoryType'] = 'public.app-category.utilities'
                    info['NSDownloadsFolderUsageDescription'] = 'Dropwave saves the audio and video files you choose in Downloads.'
                data = plistlib.dumps(info)
            target.write_bytes(data)
            target.chmod(mode & 0o777)
        for license_name in ['LICENSE', 'LICENSES.chromium.html']:
            (resources/license_name).write_bytes(electron.read(license_name))
    png = (MAC/'assets/icon.png').read_bytes()
    (resources/'electron.icns').write_bytes(struct.pack('>4sI4sI', b'icns', len(png)+16, b'ic10', len(png)+8)+png)
    files = resources/'app'
    files.mkdir()
    for source in SOURCES:
        shutil.copyfile(MAC/source, files/source)
    # Package the five live assemblies, leaving legacy flat artwork out of the bundle.
    (files/'assets').mkdir()
    shutil.copyfile(MAC/'assets/icon.png', files/'assets/icon.png')
    shutil.copytree(MAC/'assets/SoftClub', files/'assets/SoftClub')
    for skin in ('Tidal','Plum','Pixie','Vortex'):
        target = files/'assets/Series'/skin
        target.mkdir(parents=True)
        for asset in ('plate.png','preview.png','video.png','body.bin'):
            shutil.copyfile(MAC/'assets/Series'/skin/asset, target/asset)
    shutil.copyfile(MAC/'assets/Series/Pixie/body-atlas.png', files/'assets/Series/Pixie/body-atlas.png')
    if sys.platform == 'darwin':
        for rel,data in links.items():
            (app/rel).symlink_to(data.decode())
        subprocess.run(['codesign','--force','--deep','--sign','-',app], check=True)
        subprocess.run(['codesign','--verify','--deep','--strict',app], check=True)
    else:
        # The Windows staging directory has no Unix symlinks. Sign each
        # nested bundle first. Give the outer signer a temporary view of the
        # two paths it needs to read a framework's identifier and CDHash.
        for component in (contents/'Frameworks').iterdir():
            if component.suffix == '.app':
                subprocess.run([signer,'sign',component], check=True)
            if component.suffix == '.framework':
                version = component/'Versions/A'
                subprocess.run([signer,'sign',version], check=True)
                (component/'Resources').mkdir()
                shutil.copyfile(version/'Resources/Info.plist',component/'Resources/Info.plist')
                shutil.copyfile(version/component.stem,component/component.stem)
        subprocess.run([signer,'sign','--shallow',app], check=True)
    dest = BUILD/f'Dropwave-{arch}.zip'
    with zipfile.ZipFile(dest, 'w') as out:
        for f in app.rglob('*'):
            if f.is_symlink() or not f.is_file():
                continue
            name = f.relative_to(app).as_posix()
            if any(name == link or name.startswith(link+'/') for link in links):
                continue
            write_entry(out,'Dropwave.app/'+name,modes.get(name,0o100644),f.read_bytes())
        for name,data in links.items():
            write_entry(out,'Dropwave.app/'+name,0o120777,data)
    print(app)
    print(dest)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('arch', choices=SHA)
    parser.add_argument('--signer',default='rcodesign')
    args = parser.parse_args()
    BUILD.mkdir(exist_ok=True)
    make_zip(args.arch, args.signer)
