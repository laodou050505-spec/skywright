# 《筑天》碎块石材着色器（只用于烘焙）：多层细节 → 颜色 / 粗糙度 / 法线。
# 全部按物体坐标三维采样（1 单位 = 5 cm），烘焙到 UV 上没有接缝。
# 层次（由大到小）：大色斑 → 斑驳 → 石材特征（纹脉 / 层理 / 孔洞 / 化石点）→ 凿痕 → 细裂纹 → 小凹坑 → 细颗粒；
# 再叠：缝里积灰（AO）、竖向水渍、朝上的面落灰、棱角磨出新鲜石色、大理石凹处的彩绘残迹。
import bpy

def stone_material(kind):
    mat = bpy.data.materials.new('bake_' + kind); mat.use_nodes = True
    nt = mat.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial')
    tc = N.new('ShaderNodeTexCoord')
    sc = N.new('ShaderNodeVectorMath'); sc.operation = 'SCALE'; sc.inputs[3].default_value = 20.0
    L.new(tc.outputs['Object'], sc.inputs[0]); P = sc.outputs[0]

    def lk(a, b):
        if isinstance(a, (int, float)): b.default_value = a
        else: L.new(a, b)
    def mapping(scale=(1, 1, 1), rot=(0, 0, 0), loc=(0, 0, 0), vec=None):
        m = N.new('ShaderNodeMapping'); L.new(vec or P, m.inputs['Vector'])
        m.inputs['Scale'].default_value = scale; m.inputs['Rotation'].default_value = rot; m.inputs['Location'].default_value = loc
        return m.outputs[0]
    def noise(scale, detail=6, rough=0.55, dist=0.0, vec=None):
        n = N.new('ShaderNodeTexNoise'); n.noise_dimensions = '3D'
        n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        n.inputs['Roughness'].default_value = rough; n.inputs['Distortion'].default_value = dist
        L.new(vec or P, n.inputs['Vector']); return n.outputs['Fac']
    def voro(scale, feature='F1', vec=None, rnd=1.0, out='Distance'):
        v = N.new('ShaderNodeTexVoronoi'); v.feature = feature; v.inputs['Scale'].default_value = scale
        v.inputs['Randomness'].default_value = rnd; L.new(vec or P, v.inputs['Vector']); return v.outputs[out]
    def wave(scale, dist, axis='X', vec=None, detail=3):
        w = N.new('ShaderNodeTexWave'); w.wave_type = 'BANDS'; w.bands_direction = axis
        w.inputs['Scale'].default_value = scale; w.inputs['Distortion'].default_value = dist; w.inputs['Detail'].default_value = detail
        L.new(vec or P, w.inputs['Vector']); return w.outputs['Fac']
    def rng(x, a, b, c=0.0, d=1.0, smooth=True):
        m = N.new('ShaderNodeMapRange'); m.interpolation_type = 'SMOOTHSTEP' if smooth else 'LINEAR'; m.clamp = True
        lk(x, m.inputs['Value']); m.inputs['From Min'].default_value = a; m.inputs['From Max'].default_value = b
        m.inputs['To Min'].default_value = c; m.inputs['To Max'].default_value = d; return m.outputs['Result']
    def op(o, a, b=0.0):
        m = N.new('ShaderNodeMath'); m.operation = o; lk(a, m.inputs[0]); lk(b, m.inputs[1]); return m.outputs[0]
    def add(*xs):
        r = xs[0]
        for x in xs[1:]: r = op('ADD', r, x)
        return r
    def mul(a, b): return op('MULTIPLY', a, b)
    def rgb(c):
        n = N.new('ShaderNodeRGB'); n.outputs[0].default_value = (*c, 1); return n.outputs[0]
    def mix(a, b, f, mode='MIX'):
        m = N.new('ShaderNodeMix'); m.data_type = 'RGBA'; m.blend_type = mode; m.clamp_result = True
        lk(f, m.inputs['Factor']); lk(a, m.inputs[6]); lk(b, m.inputs[7]); return m.outputs[2]
    def grey(v):
        c = N.new('ShaderNodeCombineColor'); lk(v, c.inputs[0]); lk(v, c.inputs[1]); lk(v, c.inputs[2]); return c.outputs[0]

    geo = N.new('ShaderNodeNewGeometry')
    up = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], up.inputs[0]); upz = up.outputs['Z']   # 法线朝上程度（Blender z 向上）
    aon = N.new('ShaderNodeAmbientOcclusion'); aon.samples = 16; aon.inputs['Distance'].default_value = 0.012
    occ = rng(op('SUBTRACT', 1.0, aon.outputs['AO']), 0.0, 1.0, 0.0, 1.0, smooth=False)   # 夹到 0～1：AO 偶尔略大于 1，负数求幂会得到非数 → 烘出黑点
    point = geo.outputs['Pointiness']

    # ── 通用层 ──
    macro = noise(0.45, 3)                              # 大色斑（几块石头之间的差别）
    meso = noise(3.5, 8, 0.6)                           # 斑驳
    grain = noise(140, 2, 0.5)                          # 细颗粒（0.4 mm 级）
    fine = noise(45, 4, 0.6)
    pits = op('MAXIMUM', rng(voro(26, rnd=1.0), 0.06, 0.025), mul(rng(voro(9, rnd=1.0), 0.05, 0.02), 0.8))   # 小凹坑：两种大小
    pits = mul(pits, rng(noise(1.6, 2), 0.5, 0.66))     # 成簇：只在部分区域多
    cw = mapping(vec=None, scale=(1, 1, 1))
    crack_v = voro(2.2, 'DISTANCE_TO_EDGE', vec=add_vec(N, L, P, noise_vec(N, L, P, 1.6, 0.35)))
    cracks = mul(rng(crack_v, 0.011, 0.0), rng(noise(0.8, 2), 0.64, 0.74))  # 细发丝裂纹：稀疏、只在局部出现
    dust = mul(rng(upz, 0.55, 0.9), rng(noise(5, 4), 0.42, 0.7))          # 朝上的面落灰
    edge = mul(rng(point, 0.52, 0.6), rng(noise(18, 3), 0.35, 0.6))       # 棱角磨损（断续）

    # ── 各石材 ──
    H_extra = 0.0; rough_base = 0.8; metal = False
    if kind == 'marble':
        warp = noise_vec(N, L, P, 0.35, 1.6)
        v1 = wave(0.55, 7, 'X', vec=add_vec(N, L, P, warp), detail=6)
        v2 = wave(1.6, 5, 'Z', vec=add_vec(N, L, mapping(scale=(1.3, 0.8, 1.1)), warp), detail=4)
        vein = op('MAXIMUM', rng(op('ABSOLUTE', op('SUBTRACT', v1, 0.5)), 0.035, 0.0), mul(rng(op('ABSOLUTE', op('SUBTRACT', v2, 0.5)), 0.018, 0.0), 0.6))
        col = mix(rgb((0.88, 0.85, 0.79)), rgb((0.78, 0.74, 0.66)), add(mul(macro, 0.6), mul(meso, 0.5)))
        col = mix(col, rgb((0.47, 0.46, 0.45)), mul(vein, 0.55))
        col = mix(col, rgb((0.82, 0.72, 0.55)), mul(rng(noise(1.1, 4), 0.55, 0.8), 0.35))   # 泛黄包浆
        rough_base = 0.44; H_extra = mul(vein, -0.15)
    elif kind == 'travertine':
        bands = wave(1.8, 2.5, 'Z', detail=5)
        col = mix(rgb((0.83, 0.75, 0.61)), rgb((0.69, 0.60, 0.46)), add(mul(bands, 0.7), mul(meso, 0.4)))
        cl = rng(noise(1.1, 3), 0.42, 0.66)                                # 成簇
        h1 = rng(voro(4.5, vec=mapping(scale=(1.0, 1.0, 3.0))), 0.13, 0.05)       # 大孔（横向拉长）
        h2 = rng(voro(11, vec=mapping(scale=(1.0, 1.0, 2.4))), 0.09, 0.03)        # 小孔
        holes = mul(op('MAXIMUM', mul(h1, rng(noise(3, 2), 0.5, 0.7)), h2), cl)
        col = mix(col, rgb((0.33, 0.28, 0.22)), mul(holes, 0.85))
        H_extra = mul(holes, -0.9); rough_base = 0.82
    elif kind == 'sandstone':
        layer = wave(2.6, 1.2, 'Z', vec=mapping(rot=(0.25, 0.0, 0.4)), detail=4)    # 交错层理（略斜）
        col = mix(rgb((0.75, 0.64, 0.50)), rgb((0.60, 0.50, 0.39)), add(mul(layer, 0.6), mul(meso, 0.4)))
        col = mix(col, rgb((0.58, 0.40, 0.28)), mul(rng(noise(1.4, 4), 0.62, 0.8), 0.25))   # 铁锈色晕
        col = mix(col, rgb((0.92, 0.82, 0.66)), mul(rng(grain, 0.62, 0.75), 0.35))
        H_extra = mul(grain, 0.35); rough_base = 0.9
    elif kind == 'limestone':
        col = mix(rgb((0.79, 0.75, 0.66)), rgb((0.64, 0.60, 0.52)), add(mul(macro, 0.5), mul(meso, 0.5)))
        fossil = rng(voro(9, rnd=1.0), 0.07, 0.03)                         # 化石碎点
        col = mix(col, rgb((0.9, 0.88, 0.82)), mul(fossil, 0.6))
        rough_base = 0.85
    elif kind == 'terracotta':
        col = mix(rgb((0.60, 0.29, 0.18)), rgb((0.71, 0.38, 0.24)), add(mul(macro, 0.5), mul(meso, 0.5)))
        z = N.new('ShaderNodeSeparateXYZ'); L.new(P, z.inputs[0])
        band = rng(op('PINGPONG', z.outputs['Z'], 0.5), 0.075, 0.06)
        col = mix(col, rgb((0.11, 0.08, 0.06)), mul(band, mul(rng(noise(6, 3), 0.25, 0.4), 0.9)))   # 黑釉带（有剥落）
        rough_base = 0.72
    elif kind == 'bronze':
        crust = noise(9, 8, 0.65)
        col = mix(rgb((0.22, 0.47, 0.39)), rgb((0.42, 0.64, 0.53)), add(mul(crust, 0.8), mul(meso, 0.3)))
        col = mix(col, rgb((0.45, 0.17, 0.10)), mul(rng(noise(4, 3), 0.66, 0.74), 0.7))       # 赤铜锈点
        col = mix(col, rgb((0.62, 0.42, 0.22)), edge)                                           # 磨出铜色
        H_extra = mul(crust, 0.5); rough_base = 0.62; metal = True
    else:  # gold
        ham = voro(14, 'SMOOTH_F1')
        col = mix(rgb((0.80, 0.60, 0.22)), rgb((0.95, 0.77, 0.38)), add(mul(meso, 0.6), mul(rng(ham, 0.0, 0.25), 0.4)))
        H_extra = mul(ham, 0.6); rough_base = 0.22; metal = True

    # 凿痕：平整的石面上一道道浅凿纹（大理石、金属不加）
    if kind in ('limestone', 'sandstone', 'travertine'):
        chisel = wave(26, 1.5, 'X', vec=mapping(rot=(0.0, 0.0, 0.6)), detail=1)
        chis = mul(mul(rng(chisel, 0.3, 0.7), rng(noise(1.5, 2), 0.55, 0.7)), rng(noise(7, 2), 0.3, 0.7))
    else: chis = 0.0

    # ── 叠加：积灰 / 水渍 / 落灰 / 磨边 / 彩绘残迹 ──
    if kind not in ('gold',):
        grime = op('SUBTRACT', 1.0, mul(op('POWER', occ, 1.05), 0.82))
        col = mix(col, grey(grime), 1.0, 'MULTIPLY')
        stv = mapping(scale=(2.5, 2.5, 0.3))
        stain = rng(noise(1.0, 4, vec=stv), 0.55, 0.75)
        col = mix(col, mix(col, rgb((0.55, 0.47, 0.37)), 1.0, 'MULTIPLY'), mul(stain, 0.55))
        col = mix(col, rgb((0.52, 0.48, 0.42)), mul(pits, 0.6))
        col = mix(col, rgb((0.36, 0.33, 0.29)), mul(cracks, 0.5))
        col = mix(col, rgb((0.86, 0.83, 0.77)), mul(dust, 0.12 if kind == 'terracotta' else 0.35))
        if kind not in ('bronze', 'terracotta'): col = mix(col, rgb((0.93, 0.90, 0.84)), mul(edge, 0.3))
        elif kind == 'terracotta': col = mix(col, rgb((0.78, 0.50, 0.36)), mul(edge, 0.3))   # 陶器磨边：浅一点的陶色，不发白
    else:
        col = mix(col, grey(op('SUBTRACT', 1.0, mul(occ, 0.5))), 1.0, 'MULTIPLY')
    if kind == 'marble':
        pig = noise(0.7, 2)
        sel = rng(op('ABSOLUTE', op('SUBTRACT', pig, 0.5)), 0.14, 0.2)
        amt = mul(mul(sel, rng(occ, 0.25, 0.55)), 0.3)
        tint = mix(rgb((0.84, 0.66, 0.6)), rgb((0.64, 0.7, 0.76)), rng(pig, 0.49, 0.51))
        col = mix(col, mix(col, tint, 1.0, 'MULTIPLY'), amt)

    # 粗糙度
    rough = add(rough_base, mul(op('SUBTRACT', fine, 0.5), 0.12), mul(pits, 0.12), mul(dust, 0.12), mul(cracks, 0.1), mul(edge, -0.12))
    rough = rng(rough, 0.0, 1.0, 0.05, 0.98, smooth=False)

    # 高度 → 凹凸（烘进法线）
    height = add(mul(grain, 0.18), mul(fine, 0.12), mul(meso, 0.06), mul(pits, -0.6), mul(cracks, -0.5), mul(chis, -0.12), H_extra)
    bump = N.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.9; bump.inputs['Distance'].default_value = 0.0007
    L.new(height, bump.inputs['Height'])
    pr = N.new('ShaderNodeBsdfPrincipled'); L.new(bump.outputs['Normal'], pr.inputs['Normal'])
    em = N.new('ShaderNodeEmission')
    return mat, out, em, pr, col, rough

def noise_vec(N, L, P, scale, amp):
    """三维噪声位移向量（用来扭曲纹理坐标）"""
    n = N.new('ShaderNodeTexNoise'); n.noise_dimensions = '3D'; n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = 3
    L.new(P, n.inputs['Vector'])
    s = N.new('ShaderNodeVectorMath'); s.operation = 'SUBTRACT'; L.new(n.outputs['Color'], s.inputs[0]); s.inputs[1].default_value = (0.5, 0.5, 0.5)
    k = N.new('ShaderNodeVectorMath'); k.operation = 'SCALE'; L.new(s.outputs[0], k.inputs[0]); k.inputs[3].default_value = amp
    return k.outputs[0]

def add_vec(N, L, a, b):
    m = N.new('ShaderNodeVectorMath'); m.operation = 'ADD'; L.new(a, m.inputs[0]); L.new(b, m.inputs[1]); return m.outputs[0]
