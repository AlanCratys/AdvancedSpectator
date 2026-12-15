# SPDX-License-Identifier: GPL-3.0-only
from pathlib import Path
import json, subprocess, shutil, zipfile, re, tomllib, struct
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
# Keep GIFs in GitHub, not in the installed mod. Use standalone Markdown
# images on Thunderstore so narrow clients need not render a two-column table.
readme=(root/'README.md').read_text('utf-8-sig')
repo=meta['website_url']
raw=repo.replace('https://github.com/', 'https://raw.githubusercontent.com/')+'/v'+meta['version_number']+'/'
image=r'!\[([^\]]+)\]\((assets/readme/[\w-]+\.gif)\)'
refs=re.findall(image,readme)
assert len(refs)==len({path for _,path in refs})==22
if (root/'assets/readme').is_dir() or (root/'.git').exists():
    for _,path in refs:
        with (root/path).open('rb') as source:
            assert source.read(6) in (b'GIF87a',b'GIF89a'),path
def pair(match):
    images=re.findall(image,match[0])
    assert len(images)==2
    return '\n\n'.join(f'**{label}**\n\n![{label}]({raw}{path})' for label,path in images)
readme='# Advanced Spectator\n\n'+readme[readme.index('## '+meta['version_number']):]
readme=re.sub(r'^\|[^\n]+\n\|:--:\|:--:\|\n\| *![^\n]+\n\|[^\n]+',pair,readme,flags=re.M)
for doc in ('LICENSE','NOTICE.md','BUILD.md','CHANGELOG.md'):
    readme=readme.replace(f']({doc})',f']({repo}/blob/v{meta["version_number"]}/{doc})')
assert readme.count('![')==len(refs) and all(readme.count(f']({raw}{path})')==1 for _,path in refs)
(root/'artifacts/README.md').write_text(readme,encoding='utf-8')
paths=[x for x in subprocess.check_output(['git','ls-files','--cached','--others','--exclude-standard','-z'],cwd=root).decode().split('\0') if x and not x.startswith('assets/readme/')] if (root/'.git').exists() else [x.relative_to(root).as_posix() for x in root.rglob('*') if x.is_file() and not {'lib','artifacts','dist','bin','obj','.git'}.intersection(x.relative_to(root).parts) and not x.relative_to(root).as_posix().startswith('assets/readme/')]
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
    assert f.read('README.md')==(root/'artifacts/README.md').read_bytes()
    assert not any(n.lower().endswith('.gif') for n in f.namelist())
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
