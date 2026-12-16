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
(root/'artifacts').mkdir(exist_ok=True)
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
    for n in ['README.md','CHANGELOG.md','LICENSE','NOTICE.md']: assert f.read(n)
    dll=next(c for c in cfg['build']['copy'] if c['target'].endswith('.dll'))
    assert [p for p in names if p.lower().endswith('.dll')]==[dll['target']]
    assert f.read(dll['target'])==(root/dll['source']).read_bytes()
    assert not any(p.lower().endswith(('.ttf','.ttc','.otf','.pdb','.log','chn-core.json','chn-regex.cfg')) for p in names)
    expected={'manifest.json','README.md','CHANGELOG.md','icon.png','LICENSE','NOTICE.md',dll['target']}
    if set(names)!=expected: raise ValueError(set(names)^expected)
    print('PASS',z,len(names))
