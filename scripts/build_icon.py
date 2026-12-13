"""Deterministic multiresolution Windows ICO from the restricted vector icon source.
No image libraries or external downloads. Unsupported SVG features fail explicitly.
"""
import math
import struct
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)
NS = "{http://www.w3.org/2000/svg}"
ROOT = Path(__file__).resolve().parents[1]

def rgb(value):
    if len(value) != 7 or not value.startswith("#"):
        raise ValueError("Expected #RRGGBB")
    return tuple(int(value[i:i+2],16) for i in (1,3,5))

def read_source():
    doc = ET.parse(ROOT / "assets" / "launcher-icon.svg").getroot()
    if doc.get("viewBox") != "0 0 256 256":
        raise ValueError("Expected 256-unit square icon")
    gradients = {}
    shapes = []
    for child in doc:
        tag = child.tag.removeprefix(NS)
        a = child.attrib
        if tag in ("title", "desc"):
            continue
        if tag == "defs":
            for g in child:
                if g.tag != NS+"linearGradient" or g.get("gradientUnits") != "userSpaceOnUse":
                    raise ValueError("Unsupported gradient")
                x1,y1,x2,y2 = (float(g.get(k)) for k in ("x1","y1","x2","y2"))
                stops = [(float(s.get("offset")),rgb(s.get("stop-color"))) for s in g]
                if not stops or stops[0][0] != 0 or stops[-1][0] != 1:
                    raise ValueError("Gradient must span 0..1")
                dx,dy = x2-x1,y2-y1
                gradients[g.get("id")] = (x1,y1,dx,dy,dx*dx+dy*dy,stops)
            continue
        if tag == "rect":
            shape = tuple(float(a[k]) for k in ("x","y","width","height","rx"))
        elif tag == "polygon":
            shape = tuple(tuple(map(float,p.split(","))) for p in a["points"].split())
        elif tag == "circle":
            shape = tuple(float(a[k]) for k in ("cx","cy","r"))
        else:
            raise ValueError("Unsupported vector shape "+tag)
        fill=a["fill"]
        paint=gradients[fill[5:-1]] if fill.startswith("url(#") else rgb(fill)
        shapes.append((tag,shape,paint))
    if not shapes:
        raise ValueError("No icon geometry")
    return shapes

def contains(tag,s,x,y):
    if tag=="rect":
        l,t,w,h,r=s
        if not (l<=x<l+w and t<=y<t+h):
            return False
        dx=max(l+r-x,0,x-(l+w-r))
        dy=max(t+r-y,0,y-(t+h-r))
        return dx*dx+dy*dy<=r*r
    if tag=="circle":
        cx,cy,r=s
        return (x-cx)**2+(y-cy)**2<=r*r
    inside=False
    px,py=s[-1]
    for qx,qy in s:
        if (qy>y)!=(py>y) and x<(px-qx)*(y-qy)/(py-qy)+qx:
            inside=not inside
        px,py=qx,qy
    return inside

def paint_at(p,x,y):
    if len(p)==3:
        return p
    x1,y1,dx,dy,den,stops=p
    t=max(0,min(1,((x-x1)*dx+(y-y1)*dy)/den))
    for (a,c),(b,d) in zip(stops,stops[1:]):
        if t<=b:
            f=(t-a)/(b-a)
            return tuple(round(u+(v-u)*f) for u,v in zip(c,d))
    return stops[-1][1]

def dib(size,shapes):
    # BGRA bottom-up DIB and an explicit AND transparency mask.
    pixels=bytearray()
    mask=bytearray()
    stride=((size+31)//32)*4
    supersample=3
    total=supersample**2
    for iy in reversed(range(size)):
        row=bytearray(stride)
        for ix in range(size):
            r=g=b=hits=0
            for sy in range(supersample):
                y=(iy+(sy+.5)/supersample)*256/size
                for sx in range(supersample):
                    x=(ix+(sx+.5)/supersample)*256/size
                    for tag,shape,paint in reversed(shapes):
                        if contains(tag,shape,x,y):
                            cr,cg,cb=paint_at(paint,x,y)
                            r+=cr;g+=cg;b+=cb;hits+=1
                            break
            if hits:
                pixels.extend((round(b/hits),round(g/hits),round(r/hits),round(255*hits/total)))
            else:
                pixels.extend((0,0,0,0))
                row[ix//8]|=128>>(ix%8)
        mask.extend(row)
    header=struct.pack("<IiiHHIIiiII",40,size,size*2,1,32,0,len(pixels),0,0,0,0)
    return header+pixels+mask

def main():
    out=Path(sys.argv[1])
    out.parent.mkdir(parents=True,exist_ok=True)
    shapes=read_source()
    entries=[]
    chunks=[]
    offset=6+16*len(SIZES)
    for size in SIZES:
        chunk=dib(size,shapes)
        entries.append(struct.pack("<BBBBHHII",size%256,size%256,0,0,1,32,len(chunk),offset))
        chunks.append(chunk)
        offset+=len(chunk)
    out.write_bytes(struct.pack("<HHH",0,1,len(SIZES))+b"".join(entries)+b"".join(chunks))
    data=out.read_bytes()
    assert struct.unpack_from("<HHH",data)==(0,1,len(SIZES))
    for i,size in enumerate(SIZES):
        w,h,_,_,planes,bpp,n,off=struct.unpack_from("<BBBBHHII",data,6+i*16)
        assert (w or 256,h or 256,planes,bpp)==(size,size,1,32)
        assert off+n<=len(data)
        assert struct.unpack_from("<Iii",data,off)==(40,size,size*2)
    print("PASS: multiresolution icon generated and checked ("+str(len(SIZES))+" sizes)")

if __name__=="__main__":
    main()
