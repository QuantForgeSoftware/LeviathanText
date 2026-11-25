"""Independent UTF16-code-unit -> replacement UTF8 oracle, no .NET invocation.
Unpaired surrogate code units each become U+FFFD; valid adjacent pairs combine.
No normalization, generic Python replacement handler, image/model/user data.
"""
import hashlib, json, pathlib
HERE=pathlib.Path(__file__).resolve().parent

def utf8(units):
    scalars=[];i=0
    while i<len(units):
        u=units[i];i+=1
        if 0xd800<=u<=0xdbff:
            if i<len(units) and 0xdc00<=units[i]<=0xdfff:
                u=0x10000+((u-0xd800)<<10)+(units[i]-0xdc00);i+=1
            else:u=0xfffd
        elif 0xdc00<=u<=0xdfff:u=0xfffd
        scalars.append(chr(u))
    return ''.join(scalars).encode('utf8','strict')

def units(text):
    b=text.encode('utf-16-le','strict');return [int.from_bytes(b[i:i+2],'little')for i in range(0,len(b),2)]

rows=[]
def add(name,pattern,repeats=1,suffix=None,large=False):
    suffix=suffix or [];all_units=pattern*repeats+suffix;raw=utf8(all_units)
    row={'name':name,'patternUnits':pattern,'repeats':repeats,'suffixUnits':suffix,'utf16Units':len(all_units),'utf8Bytes':len(raw),'sha256':hashlib.sha256(raw).hexdigest(),'largeWorkload':large}
    if len(raw)<=128:row['expectedUtf8Hex']=raw.hex()
    rows.append(row)
for name,text in [('empty',''),('ascii','generated text'),('greek-nfc','ἄνθρωπος λόγος'),('greek-nfd','α\u0313\u0301νθρωπος λο\u0301γος'),('astral','α😀ω'),('controls','\0\r\n\t α '),('high-adjacent','')]:
    if name!='high-adjacent':add(name,units(text))
for n in [1023,1024,1025,2047,2048,2049]:
    add(f'ascii-{n}',[97],n)
    add(f'greek-{n}',[0x3b1],n)
for n in [1023,1024,1025]:
    for label,tail in [('high',[0xd800]),('low',[0xdc00]),('pair',[0xd83d,0xde00]),('high-high-low',[0xd800,0xd83d,0xde00]),('low-high-low',[0xdc00,0xd83d,0xde00])]:
        add(f'boundary-{n}-{label}',[97],n,tail)
for label,u in [('high',[0xd800]),('low',[0xdc00]),('two-high',[0xd800,0xd800]),('two-low',[0xdc00,0xdc00]),('high-low',[0xd83d,0xde00]),('high-ascii-low',[0xd800,97,0xdc00])]:add(label,u)
add('large-ascii',[97],524288,large=True);add('large-greek',[0x3b1],524288,large=True);add('large-astral',[0xd83d,0xde00],262144,large=True)
path=HERE/'oracle-v1.json'
with path.open('x')as f:json.dump({'schemaVersion':1,'encoding':'Default UTF8 replacement: one U+FFFD for each unpaired UTF16 surrogate; adjacent valid pair combines; no normalization','vectors':rows},f,ensure_ascii=True,indent=2)
print(json.dumps({'vectors':len(rows),'sha256':hashlib.sha256(path.read_bytes()).hexdigest()}))
