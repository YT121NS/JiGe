from pathlib import Path
import hashlib,io,zipfile,sys
bundled="--bundled" in sys.argv
root=Path(__file__).resolve().parent
dest=root/('bundled-feed' if bundled else 'sample-feed')
dest.mkdir(exist_ok=True)
themes=[
('cloud.apricot','杏子云','B4542D','59233F','FFE08B'),
('fjord.pine','松间雾','215B52','102838','97F1BF'),
('night.lilac','紫藤夜','594980','24233C','C2B2FF'),
('sea.dawn','黎明海','166491','132948','68DFEF'),
('earth.dune','沙丘','735239','342620','FFBE77'),
('garden.rose','蔷薇园','8D3C61','411E34','FF9CBC')]
if bundled:
    # No downloadable production themes have been approved. Keep all six samples only in sample-feed.
    for key, *_ in themes:
        for suffix in ('.cover','.jigetheme'):
            path=dest/(key+suffix)
            if path.is_file(): path.unlink()
    for name in ('page1.txt','page2.txt'):
        path=dest/name
        if path.is_file(): path.unlink()
    themes=[]
def put(name,b):
    (dest/name).write_bytes(b)
    return hashlib.sha256(b).hexdigest()
hashes=[]
for page in range((len(themes)+2)//3):
    entries=[]
    for key,name,top,bottom,accent in themes[page*3:page*3+3]:
        version='1.1.0' if key=='cloud.apricot' else '1.0.0'
        minimum='1.1.0' if not bundled and key=='garden.rose' else '1.0.3'
        ini=(f'format=1\nid={key}\nversion={version}\nminimum={minimum}\nname={name}\nauthor=几格\ntop={top}\nbottom={bottom}\nink=F5FAFF\naccent={accent}\ncharge=FFE992\ntexture=none\n').encode()
        data=io.BytesIO()
        with zipfile.ZipFile(data,'w') as z:z.writestr(zipfile.ZipInfo('theme.ini'),ini)
        cover=put(key+'.cover',bytes.fromhex(top+bottom+accent))
        pack=put(key+'.jigetheme',data.getvalue())
        entries.append('|'.join([key,name,version,str(len(data.getvalue())),cover,pack,minimum]))
    hashes.append(put('page'+str(page+1)+'.txt','\n'.join(entries).encode()))
pins='namespace JiGe {internal static class CatalogPins {internal static readonly string[] Pages={'+','.join('"'+h+'"' for h in hashes)+'};}}\n'
if bundled:
    (root/'tools'/'CatalogPins.bundled.cs').write_text(pins,encoding='utf8')
else:
    (root/'src'/'CatalogPins.cs').write_text(pins,encoding='utf8')
