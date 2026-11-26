#!/usr/bin/env python3
"""《筑天》封面资源 → Unity 原始数据（多子网格版 glb_to_unity）。
  python3 cover_to_unity.py <封面石件目录 ArtSource/CoverProps> <巨神 repaired.glb> <Unity 工程根目录>
产出到 Assets/_Skywright/Art/Cover/：
  <名>.bytes —— 头部 JSON {vertices, tangents, submeshes:[各子网格索引数]} + 小端浮点：位置、法线、[切线]、UV，再跟 uint32 索引（按子网格依次）
  Tex/<名>_albedo.png、<名>_normal.png、<名>_ms.png（R = 金属度，A = 光滑度 = 1 - 粗糙度）
子网格顺序 = glTF 材质下标（石件：0 大理石 / 1 金箔槽；封印：只有 0 青铜）。巨神只有颜色贴图（Tripo 烘焙的大理石本色）。"""
import json, struct, sys, os, shutil
import numpy as np
from PIL import Image

SRC, TITAN, PROJ = sys.argv[1], sys.argv[2], sys.argv[3]
OUT = os.path.join(PROJ, 'Assets/_Skywright/Art/Cover'); TEX = os.path.join(OUT, 'Tex')
os.makedirs(TEX, exist_ok=True)
CTYPE = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}
NCOMP = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}


def read_glb(path):
    data = open(path, 'rb').read(); assert data[:4] == b'glTF'
    off = 12; js = bin_ = None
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
        return raw[:, :np.dtype(dt).itemsize * nc].copy().view(dt).reshape(a['count'], nc)
    # 所有图元按材质下标排序，顶点拼接、索引加偏移；同一材质的多个图元合进一个子网格
    prims = [p for m in js['meshes'] for p in m['primitives']]
    groups = {}
    P, Nn, T, UV = [], [], [], []
    base = 0; hast = all('TANGENT' in p['attributes'] for p in prims)
    for p in prims:
        at = p['attributes']
        pos = acc(at['POSITION']); P.append(pos); Nn.append(acc(at['NORMAL'])); UV.append(acc(at['TEXCOORD_0']))
        if hast: T.append(acc(at['TANGENT']))
        groups.setdefault(p.get('material', 0), []).append(acc(p['indices']).reshape(-1).astype(np.uint32) + base)
        base += len(pos)
    subs = [np.concatenate(groups[k]) for k in sorted(groups)]
    return (np.concatenate(P), np.concatenate(Nn), np.concatenate(T) if hast else None, np.concatenate(UV)), subs, js, bin_


def write(name, glb, texdir=None, albedo_png=None):
    (pos, nrm, tan, uv), subs, js, bin_ = read_glb(glb)
    mp = os.path.join(SRC, 'depth', name.replace('cover_', '', 1) + '_meta.json')
    sx = json.load(open(mp)).get('seal_x') if os.path.exists(mp) else None   # 无尽台阶：封印中心离石面中心（米，阅读方向向右为正）
    head = json.dumps({'vertices': len(pos), 'tangents': tan is not None, 'submeshes': [int(len(s)) for s in subs], 'sealX': sx if sx is not None else -999.0}).encode()
    with open(os.path.join(OUT, name + '.bytes'), 'wb') as o:
        o.write(struct.pack('<I', len(head))); o.write(head)
        for arr in ((pos, nrm, tan, uv) if tan is not None else (pos, nrm, uv)): o.write(arr.astype('<f4').tobytes())
        for s in subs: o.write(s.astype('<u4').tobytes())
    if texdir:
        for k in ('albedo', 'normal'):
            shutil.copy(os.path.join(texdir, f'{name}_{k}.png'), os.path.join(TEX, f'{name}_{k}.png'))
        r = np.asarray(Image.open(os.path.join(texdir, f'{name}_rough.png')).convert('L'), dtype=np.float32) / 255.0
        ms = np.zeros(r.shape + (4,), dtype=np.uint8)
        mp = os.path.join(texdir, f'{name}_metal.png')
        ms[..., 0] = np.asarray(Image.open(mp).convert('L')) if os.path.exists(mp) else 0
        ms[..., 3] = ((1.0 - r) * 255).astype(np.uint8)
        Image.fromarray(ms, 'RGBA').save(os.path.join(TEX, f'{name}_ms.png'))
    if albedo_png:
        shutil.copy(albedo_png, os.path.join(TEX, f'{name}_albedo.png'))
    lo, hi = pos.min(0), pos.max(0)
    print(f'{name:22s} 顶点 {len(pos):6d}  子网格三角面 {[len(s) // 3 for s in subs]}  尺寸 {np.round(hi - lo, 3)}')


for f in sorted(os.listdir(SRC)):
    if f.endswith('.glb'): write(f[:-4], os.path.join(SRC, f), os.path.join(SRC, 'tex'))
write('cover_titan', TITAN, albedo_png=os.path.join(os.path.dirname(TITAN), 'repaired_albedo.png'))
