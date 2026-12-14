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

def write_vector_control(path, shapes):
    # Generate GDI+ geometry from the same validated SVG used for Windows ICO.
    # No bitmap decoding, scaling or external renderer in the application.
    def num(x):
        return format(x, ".9g")+"f"
    def color(c):
        return "Color.FromArgb("+",".join(map(str,c))+")"
    def point(x,y):
        return "new PointF("+num(x)+","+num(y)+")"
    lines = [
        "// Generated from assets/launcher-icon.svg; do not edit.",
        "using System;", "using System.Drawing;", "using System.Drawing.Drawing2D;",
        "using System.Windows.Forms;", "namespace VaumisDevLauncher {",
        "internal sealed class WorkspaceBrand : Control {",
        'internal WorkspaceBrand(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.SupportsTransparentBackColor,true);BackColor=Color.Transparent;TabStop=false;AccessibleRole=AccessibleRole.Graphic;AccessibleName="VAUMIS";}',
        "protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);DrawMark(e.Graphics,ClientRectangle);}",
        "internal static void DrawMark(Graphics g,Rectangle bounds){",
        "if(bounds.Width<=0||bounds.Height<=0)return;",
        "var state=g.Save();try{float scale=Math.Min(bounds.Width,bounds.Height)/256f;",
        "g.TranslateTransform(bounds.X+(bounds.Width-256f*scale)/2,bounds.Y+(bounds.Height-256f*scale)/2);g.ScaleTransform(scale,scale);",
        "g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;",
    ]
    for tag,shape,paint in shapes:
        lines.append("using(var p=new GraphicsPath()){")
        if tag=="rect":
            x,y,w,h,r=shape
            d=2*r
            if r==0:
                lines.append("p.AddRectangle(new RectangleF("+",".join(map(num,(x,y,w,h)))+"));")
            else:
                for ax,ay,ang in [(x,y,180),(x+w-d,y,270),(x+w-d,y+h-d,0),(x,y+h-d,90)]:
                    lines.append("p.AddArc("+",".join(map(num,(ax,ay,d,d,ang,90)))+");")
                lines.append("p.CloseFigure();")
        elif tag=="polygon":
            lines.append("p.AddPolygon(new[]{"+",".join(point(x,y) for x,y in shape)+"});")
        elif tag=="circle":
            x,y,r=shape
            lines.append("p.AddEllipse("+",".join(map(num,(x-r,y-r,2*r,2*r)))+");")
        if len(paint)==3:
            lines.append("using(var b=new SolidBrush("+color(paint)+"))g.FillPath(b,p);")
        else:
            x,y,dx,dy,den,stops=paint
            # Extend the brush across the full viewport so the SVG pad behavior
            # is reproduced without gradient tiling beyond its original stops.
            projections=[((px-x)*dx+(py-y)*dy)/den for px in (0,256) for py in (0,256)]
            lo=min(0,min(projections))-.01
            hi=max(1,max(projections))+.01
            stops=[(0,stops[0][1])]+[((t-lo)/(hi-lo),c) for t,c in stops]+[(1,stops[-1][1])]
            x,y,dx,dy=x+lo*dx,y+lo*dy,(hi-lo)*dx,(hi-lo)*dy
            lines.append("using(var b=new LinearGradientBrush("+point(x,y)+","+point(x+dx,y+dy)+","+color(stops[0][1])+","+color(stops[-1][1])+")){")
            lines.append("b.InterpolationColors=new ColorBlend{Positions=new[]{"+",".join(num(t) for t,c in stops)+"},Colors=new[]{"+",".join(color(c) for t,c in stops)+"}};")
            lines.append("b.WrapMode=WrapMode.TileFlipXY;g.FillPath(b,p);}")
        lines.append("}")
    lines.append("}finally{g.Restore(state);}}}}")
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_text("\n".join(lines)+"\n",encoding="utf-8")

def main():
    out=Path(sys.argv[1])
    out.parent.mkdir(parents=True,exist_ok=True)
    shapes=read_source()
    if len(sys.argv)>2:
        write_vector_control(Path(sys.argv[2]),shapes)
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
