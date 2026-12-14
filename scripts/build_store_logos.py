"""Generate MSIX square logos from the approved vector geometry."""
import struct
import zlib
import sys
from pathlib import Path
from build_icon import read_source, dib

def chunk(tag, data):
    return struct.pack(">I",len(data))+tag+data+struct.pack(">I",zlib.crc32(tag+data)&0xffffffff)

def render(size, shapes):
    raw=dib(size,shapes)[40:40+size*size*4]
    rows=[]
    for y in range(size-1,-1,-1):
        row=bytearray([0])
        for x in range(size):
            off=(y*size+x)*4
            b,g,r,a=raw[off:off+4]
            row.extend((r,g,b,a))
        rows.append(row)
    return b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",size,size,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(b"".join(rows)))+chunk(b"IEND",b"")

def main():
    out=Path(sys.argv[1])
    out.mkdir(parents=True,exist_ok=True)
    shapes=read_source()
    for name,size in [("StoreLogo",50),("Square44x44Logo",44),("Square150x150Logo",150)]:
        path=out/(name+".png")
        path.write_bytes(render(size,shapes))
        assert struct.unpack_from(">II",path.read_bytes(),16)==(size,size)
    print("PASS: 3 MSIX logo dimensions")
if __name__=="__main__":
    main()
