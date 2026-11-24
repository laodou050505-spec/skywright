#!/usr/bin/env python3
"""把烘焙好的碎块低模（GLB）转成 Unity 能直接建网格的原始数据 + URP 用的贴图。
glTF 坐标 = 游戏坐标 (x, 高度 y, z)，和 Unity 里 PieceShapes 的数字一致；左右手差异在 Unity 侧处理（翻绕序、切线 w 取反）。
产出（到 Unity 工程 Assets/_Skywright/Art/Pieces/）：
  <name>.bytes  —— 头部 JSON（顶点数 / 索引数）+ 小端浮点：位置、法线、切线、UV，再跟 uint32 索引
  Tex/<name>_albedo.png、<name>_normal.png（原样复制）、<name>_ms.png（URP 金属度-光滑度：R = 金属度，A = 1 - 粗糙度）
用法：python3 glb_to_unity.py <lod 目录> <Unity 工程根目录> [输出子目录，默认 Pieces；布景件用 Props]
有 <name>_metal.png（金属度遮罩，比如石圈上的金箔回纹）时，金属度逐像素取它
"""
import json, struct, sys, os, shutil
import numpy as np
from PIL import Image

LOD, PROJ = sys.argv[1], sys.argv[2]
SUB = sys.argv[3] if len(sys.argv) > 3 else 'Pieces'
OUT = os.path.join(PROJ, 'Assets/_Skywright/Art', SUB); TEX = os.path.join(OUT, 'Tex')
os.makedirs(TEX, exist_ok=True)
METAL = {'dome': 0.35, 'orb': 1.0, 'laurel': 1.0, 'brazier': 1.0}
CTYPE = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}
NCOMP = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

def read_glb(path):
    data = open(path, 'rb').read()
    assert data[:4] == b'glTF'
    off = 12; js = None; bin_ = None
    while off < len(data):
        ln, typ = struct.unpack_from('<I4s', data, off); off += 8
        chunk = data[off:off + ln]; off += ln
        if typ == b'JSON': js = json.loads(chunk)
        elif typ == b'BIN\x00': bin_ = chunk
    def acc(i):
        a = js['accessors'][i]; bv = js['bufferViews'][a['bufferView']]
        dt = CTYPE[a['componentType']]; nc = NCOMP[a['type']]
        start = bv.get('byteOffset', 0) + a.get('byteOffset', 0)
        stride = bv.get('byteStride', 0) or np.dtype(dt).itemsize * nc
        raw = np.frombuffer(bin_, dtype=np.uint8, count=stride * a['count'], offset=start).reshape(a['count'], stride)
        arr = raw[:, :np.dtype(dt).itemsize * nc].copy().view(dt).reshape(a['count'], nc)
        return arr
    prim = js['meshes'][0]['primitives'][0]; at = prim['attributes']
    out = {k: acc(at[k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0')}
    out['TANGENT'] = acc(at['TANGENT']) if 'TANGENT' in at else None   # 没有就让 Unity 重算（MikkTSpace）
    return out, acc(prim['indices']).reshape(-1).astype(np.uint32)

for f in sorted(os.listdir(LOD)):
    if not f.endswith('.glb'): continue
    name = f[:-4]
    attrs, idx = read_glb(os.path.join(LOD, f))
    pos, nrm, tan, uv = attrs['POSITION'], attrs['NORMAL'], attrs['TANGENT'], attrs['TEXCOORD_0']
    n = len(pos)
    hast = tan is not None
    head = json.dumps({'vertices': n, 'indices': len(idx), 'tangents': hast}).encode()
    with open(os.path.join(OUT, name + '.bytes'), 'wb') as o:
        o.write(struct.pack('<I', len(head))); o.write(head)
        for arr in ((pos, nrm, tan, uv) if hast else (pos, nrm, uv)): o.write(arr.astype('<f4').tobytes())
        o.write(idx.astype('<u4').tobytes())
    src = os.path.join(LOD, 'tex')
    shutil.copy(os.path.join(src, f'{name}_albedo.png'), os.path.join(TEX, f'{name}_albedo.png'))
    shutil.copy(os.path.join(src, f'{name}_normal.png'), os.path.join(TEX, f'{name}_normal.png'))
    r = np.asarray(Image.open(os.path.join(src, f'{name}_rough.png')).convert('L'), dtype=np.float32) / 255.0
    ms = np.zeros(r.shape + (4,), dtype=np.uint8)
    mpath = os.path.join(src, f'{name}_metal.png')
    if os.path.exists(mpath): ms[..., 0] = np.asarray(Image.open(mpath).convert('L'))
    else: ms[..., 0] = int(METAL.get(name, 0.0) * 255); ms[..., 3] = ((1.0 - r) * 255).astype(np.uint8)
    Image.fromarray(ms, 'RGBA').save(os.path.join(TEX, f'{name}_ms.png'))
    print(f'{name:9s} 顶点 {n:5d}  三角面 {len(idx) // 3:5d}  包围盒 {np.round(pos.min(0) / 0.05, 2)} ~ {np.round(pos.max(0) / 0.05, 2)}')
