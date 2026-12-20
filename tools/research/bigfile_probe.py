import struct,collections,sys
def v7(d,p):
    r=s=0
    while True:
        b=d[p];p+=1;r|=(b&0x7f)<<s;s+=7
        if b<0x80:return r,p
def parse(d):
    n=struct.unpack_from('<i',d,0)[0];p=4;out=[]
    for i in range(n):
        l,p=v7(d,p);t=d[p:p+l].decode('utf-16le');p+=l
        l,p=v7(d,p);nm=d[p:p+l].decode('utf-16le');p+=l
        sz=struct.unpack_from('<i',d,p)[0];p+=4
        out.append((t,nm,p,sz));p+=sz
    return n,p,out

def pb(b, depth=0, maxdepth=12):
    """décode protobuf générique -> liste (champ, type, valeur)"""
    out=[];p=0
    while p<len(b):
        k,p=v7(b,p);f=k>>3;w=k&7
        if f==0: raise ValueError
        if w==0: v,p=v7(b,p);out.append((f,'v',v))
        elif w==1: out.append((f,'d',b[p:p+8]));p+=8
        elif w==5: out.append((f,'f',struct.unpack_from('<f',b,p)[0]));p+=4
        elif w==2:
            l,p=v7(b,p);s=b[p:p+l];p+=l
            if p>len(b): raise ValueError
            sub=None
            if depth<maxdepth and l>0:
                try: sub=pb(s,depth+1)
                except Exception: sub=None
            try:
                t=s.decode('utf-8')
                if t.isprintable() and (sub is None or len(t)>2 and all(c.isalnum() or c in '/_-. ' for c in t)): out.append((f,'s',t));continue
            except Exception: pass
            out.append((f,'m',sub) if sub is not None else (f,'b',s))
        else: raise ValueError
    return out
def flat(t,prefix=''):
    for f,ty,v in t:
        k=f'{prefix}.{f}' if prefix else str(f)
        if ty=='m': yield from flat(v,k)
        else: yield (k,ty,v)
