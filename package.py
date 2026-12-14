# SPDX-License-Identifier: GPL-3.0-only
from pathlib import Path
import json, subprocess, shutil, zipfile, tempfile, tomllib, struct
root=Path(__file__).resolve().parent
def run(*args):
    subprocess.run(args,cwd=root,check=True)
cfg=tomllib.loads((root/'thunderstore.toml').read_text('utf-8-sig'))
meta=json.loads((root/'thunderstore/manifest.json').read_text('utf-8-sig'))
project='.'
run('dotnet','build',project,'-c','Release','-p:NuGetAudit=false')
stage=root/'artifacts/source'
if stage.exists():
    if stage.is_symlink() or stage.resolve()!=stage: raise ValueError('Unsafe staging path')
    shutil.rmtree(stage)
stage.mkdir(parents=True)
paths=[x for x in subprocess.check_output(['git','ls-files','--cached','--others','--exclude-standard','-z'],cwd=root).decode().split('\0') if x] if (root/'.git').exists() else [x.relative_to(root).as_posix() for x in root.rglob('*') if x.is_file() and not {'lib','artifacts','dist','bin','obj','.git'}.intersection(x.relative_to(root).parts)]
for name in paths:
    p=root/name
    if name.endswith(('.dll','.zip','.pdb','.ttf','.otf','.ttc','.log','chn-core.json','chn-regex.cfg')) or name.startswith(('assets/fonts/','assets/textures/')): raise ValueError(name)
    out=stage/name
    out.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(p,out)
run('tcli','build')
z=root/'dist'/f"ALAN_TEAM-{meta['name']}-{meta['version_number']}.zip"
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    m=json.loads(f.read('manifest.json').decode('utf-8-sig'))
    assert all(m[k]==v for k,v in meta.items()),m
    assert len(m['description'])<=250
    assert struct.unpack('>II',f.read('icon.png')[16:24])==(256,256)
    names=f.namelist()
    assert len(names)==len(set(names))
    for n in ['README.md','CHANGELOG.md','LICENSE','NOTICE.md','Source/BUILD.md','Source/package.py']: assert f.read(n)
    for n in paths: assert f.read('Source/'+n)==(root/n).read_bytes(),n
    dll=next(c for c in cfg['build']['copy'] if c['target'].endswith('.dll'))
    assert [p for p in names if p.lower().endswith('.dll')]==[dll['target']]
    assert f.read(dll['target'])==(root/dll['source']).read_bytes()
    assert not any(p.lower().endswith(('.ttf','.ttc','.otf','.pdb','.log','chn-core.json','chn-regex.cfg')) for p in names)
    if meta['name']=='LethalChinese':
        for n in paths:
            if n.startswith('assets/locales/'): assert f.read('BepInEx/plugins/LethalChinese/'+n)==(root/n).read_bytes()
    print('PASS',z,len(names))
