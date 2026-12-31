#!/usr/bin/env python3
"""Turns the Unity project's VRMs, voice lines, scripts and lip sync into phone-sized web assets.
Usage: python3 tools/build_assets.py [vrm] [voice] [veil]   (needs numpy, Pillow, ffmpeg)"""
import json, struct, sys, io, os, re, subprocess
import numpy as np
from PIL import Image
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
JM = ROOT + '/Unity Projects/JungleMomentum/Assets/_JungleMomentum'
OUT = ROOT + '/web/assets'
CHARS = ['Solana', 'Kora', 'Vexa', 'Lumi']
DT = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}

def pack(path, data):
    """Base64 in JSON: some static hosts refuse .glb and .bin files, every one serves JSON."""
    import base64; open(path, 'w').write('{"b64":"' + base64.b64encode(data).decode() + '"}')

def optimise(name):
    d = open(f'{JM}/Art/Characters/{name}/{name}.vrm', 'rb').read()
    n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); B = d[28 + n:]
    bvs = j['bufferViews']; accs = j['accessors']
    def view(i): v = bvs[i]; o = v.get('byteOffset', 0); return B[o:o + v['byteLength']], v.get('byteStride')
    def read(i):
        a = accs[i]; t = DT[a['componentType']]; c = NC[a['type']]; cnt = a['count']
        if 'bufferView' in a:
            b, st = view(a['bufferView']); o = a.get('byteOffset', 0); w = np.dtype(t).itemsize * c
            if st and st != w: arr = np.stack([np.frombuffer(b, t, c, o + k * st) for k in range(cnt)])
            else: arr = np.frombuffer(b, t, cnt * c, o).reshape(cnt, c)
            arr = arr.copy()
        else: arr = np.zeros((cnt, c), t)
        if 'sparse' in a:
            s = a['sparse']; ib, _ = view(s['indices']['bufferView']); vb, _ = view(s['values']['bufferView'])
            idx = np.frombuffer(ib, DT[s['indices']['componentType']], s['count'], s['indices'].get('byteOffset', 0))
            arr[idx] = np.frombuffer(vb, t, s['count'] * c, s['values'].get('byteOffset', 0)).reshape(-1, c)
        return arr
    blob = bytearray(); nv = []; na = []
    def put(b, target=None):
        while len(blob) % 4: blob.append(0)
        v = {'buffer': 0, 'byteOffset': len(blob), 'byteLength': len(b)}
        if target: v['target'] = target
        blob.extend(b); nv.append(v); return len(nv) - 1
    def add(arr, typ, comp, norm=False, target=34962, mm=False):
        c = arr.shape[1]; w = arr.dtype.itemsize * c; stride = (w + 3) // 4 * 4
        if stride != w:
            p = np.zeros((len(arr), stride), np.uint8); p[:, :w] = np.frombuffer(arr.tobytes(), np.uint8).reshape(-1, w); raw = p.tobytes()
        else: raw = arr.tobytes()
        i = put(raw, target)
        if stride != w: nv[i]['byteStride'] = stride
        a = {'bufferView': i, 'componentType': comp, 'count': len(arr), 'type': typ}
        if norm: a['normalized'] = True
        if mm: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
        na.append(a); return len(na) - 1

    # Bake every preset expression into a single morph target
    ex = j['extensions']['VRMC_vrm']['expressions']['preset']; ex = {k: v for k, v in ex.items() if v.get('morphTargetBinds')}
    keys = list(ex); node_mesh = {i: nd['mesh'] for i, nd in enumerate(j['nodes']) if 'mesh' in nd}
    mesh_node = {m: i for i, m in node_mesh.items()}
    cache = {}
    for mi, m in enumerate(j['meshes']):
        for p in m['primitives']:
            A = p['attributes']; idx = read(p['indices'])[:, 0].astype(np.int64); used, inv = np.unique(idx, return_inverse=True)
            get = lambda i: cache.setdefault(i, read(i))
            pos = get(A['POSITION'])[used].astype(np.float32); nor = get(A['NORMAL'])[used].astype(np.float32)
            nor /= np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-6); uv = get(A['TEXCOORD_0'])[used].astype(np.float32)
            jn = get(A['JOINTS_0'])[used]; w = get(A['WEIGHTS_0'])[used].astype(np.float32)
            if accs[A['WEIGHTS_0']]['componentType'] == 5121: w /= 255
            w = np.round(w / np.maximum(w.sum(1, keepdims=True), 1e-6) * 255); w[np.arange(len(w)), w.argmax(1)] += 255 - w.sum(1)
            wide = jn.max() > 255
            if 'Body_00_SKIN' in j['materials'][p['material']]['name']: raw_body = (pos, w, jn, inv.reshape(-1, 3))
            q = {'POSITION': add(pos, 'VEC3', 5126, mm=True), 'NORMAL': add(np.round(nor * 127).astype(np.int8), 'VEC3', 5120, True),
                 'JOINTS_0': add(jn.astype(np.uint16 if wide else np.uint8), 'VEC4', 5123 if wide else 5121), 'WEIGHTS_0': add(w.astype(np.uint8), 'VEC4', 5121, True)}
            q['TEXCOORD_0'] = add(np.round(uv * 65535).astype(np.uint16), 'VEC2', 5123, True) if uv.min() >= 0 and uv.max() <= 1 else add(uv, 'VEC2', 5126)
            T = p.pop('targets', None)
            if T:
                out = []
                for k in keys:
                    acc = np.zeros_like(pos)
                    for b in ex[k]['morphTargetBinds']:
                        if node_mesh.get(b['node']) == mi: acc += get(T[b['index']]['POSITION'])[used] * b['weight']
                    out.append({'POSITION': add(acc.astype(np.float32), 'VEC3', 5126, mm=True)})
                p['targets'] = out
            p['attributes'] = q; big = len(used) > 65535
            p['indices'] = add(inv.astype(np.uint32 if big else np.uint16).reshape(-1, 1), 'SCALAR', 5125 if big else 5123, target=34963)
            if not big:  # index buffers are tightly packed
                v = nv[na[p['indices']]['bufferView']]; raw = inv.astype(np.uint16).tobytes(); del blob[v['byteOffset']:]; blob.extend(raw); v['byteLength'] = len(raw); v.pop('byteStride', None)
        if name in ('Kora', 'Solana') and m['name'].startswith('Body'):
            sk = m['primitives'][0]; tie = next(p['material'] for p in m['primitives'] if 'CLOTH' in j['materials'][p['material']]['name'] and 'Shoes' not in j['materials'][p['material']]['name'])  # after the loop above the body skin is primitive 0
            for Q, N, w8, jj, uv, t, mat in dress(name, j, raw_body, tie, add):
                q = {'POSITION': add(Q, 'VEC3', 5126, mm=True), 'NORMAL': add(np.round(N * 127).astype(np.int8), 'VEC3', 5120, True), 'JOINTS_0': add(jj.astype(np.uint8), 'VEC4', 5121), 'WEIGHTS_0': add(w8.astype(np.uint8), 'VEC4', 5121, True), 'TEXCOORD_0': add(uv.astype(np.float32), 'VEC2', 5126)}
                ii = put(t.astype(np.uint16).tobytes(), 34963); na.append({'bufferView': ii, 'componentType': 5123, 'count': t.size, 'type': 'SCALAR'})
                m['primitives'].append({'attributes': q, 'indices': len(na) - 1, 'material': mat, 'mode': 4})
        if 'weights' in m: m['weights'] = [0] * len(keys)
        m.pop('extras', None)
        if any('targets' in p for p in m['primitives']): m['extras'] = {'targetNames': keys}
    face = next(mi for mi, m in enumerate(j['meshes']) if 'targets' in m['primitives'][0])
    for i, k in enumerate(keys): ex[k]['morphTargetBinds'] = [{'node': mesh_node[face], 'index': i, 'weight': 1}]
    P = j['extensions']['VRMC_vrm']['expressions']; P['preset'] = ex; P.pop('custom', None)
    for s in j.get('skins', []):
        if 'inverseBindMatrices' in s: s['inverseBindMatrices'] = add(read(s['inverseBindMatrices']).astype(np.float32), 'MAT4', 5126, target=None)

    if name == 'Kora':
        b = io.BytesIO(); spots().save(b, 'PNG'); j['textures'].append({'source': len(j['images']), 'sampler': 0}); SP = len(j['textures']) - 1
        j['images'].append({'name': 'spots', 'mimeType': 'image/png', 'raw': b.getvalue()})
        for m in j['materials']:
            for t in (m['pbrMetallicRoughness'].get('baseColorTexture'), m.get('extensions', {}).get('VRMC_materials_mtoon', {}).get('shadeMultiplyTexture')):
                if t and t['index'] == 'SPOTS': t['index'] = SP
    # Materials: drop normal maps and matcaps (invisible at phone size), keep colour and shade
    for m in j['materials']:
        m.pop('normalTexture', None); mt = m.get('extensions', {}).get('VRMC_materials_mtoon')
        if mt:
            for k in ['matcapTexture', 'rimMultiplyTexture', 'outlineWidthMultiplyTexture', 'uvAnimationMaskTexture', 'shadingShiftTexture']: mt.pop(k, None)
    j['extensions']['VRMC_vrm'].get('meta', {}).pop('thumbnailImage', None)
    used = []
    def walk(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k.endswith('Texture') and isinstance(v, dict) and 'index' in v:
                    s = j['textures'][v['index']]['source']
                    if s not in used: used.append(s)
                else: walk(v)
        elif isinstance(o, list): [walk(v) for v in o]
    walk(j['materials']); imgs = []; remap = {}
    for s in used:
        im = Image.open(io.BytesIO(j['images'][s].get('raw') or view(j['images'][s]['bufferView'])[0])); im = im.convert('RGBA' if 'A' in im.getbands() or im.mode == 'P' else 'RGB')
        if im.mode == 'RGBA' and im.getextrema()[3][0] == 255: im = im.convert('RGB')
        im.thumbnail((1024, 1024), Image.LANCZOS); b = io.BytesIO(); im.save(b, 'WEBP', quality=86, method=6)
        remap[s] = len(imgs); imgs.append({'name': j['images'][s].get('name', ''), 'mimeType': 'image/webp', 'bufferView': put(b.getvalue())})
    for t in j['textures']: t['source'] = remap.get(t['source'], 0)
    j['images'] = imgs; j['bufferViews'] = nv; j['accessors'] = na; j['buffers'] = [{'byteLength': len(blob)}]
    j['extensionsUsed'] = sorted(set(j.get('extensionsUsed', [])) | {'KHR_mesh_quantization'})
    while len(blob) % 4: blob.append(0)
    j['buffers'][0]['byteLength'] = len(blob)
    js = json.dumps(j, separators=(',', ':')).encode(); js += b' ' * (-len(js) % 4)
    f = f'{OUT}/{name.lower()}.glb.json'
    pack(f, struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(blob)) + struct.pack('<I4s', len(js), b'JSON') + js + struct.pack('<I4s', len(blob), b'BIN\0') + blob)
    print(name, os.path.getsize(f) // 1024, 'KB', keys)


def clip(P, W, J, T, field):
    """Cut triangles along field(P) >= 0 so hems are clean lines instead of jagged triangle edges."""
    f = field(P); P = list(P); W = list(W); J = list(J); out = []; memo = {}
    def mid(a, b):
        k = (min(a, b), max(a, b))
        if k not in memo:
            t = f[a] / (f[a] - f[b]); P.append(P[a] + (P[b] - P[a]) * t); src = a if t < .5 else b; W.append(W[src]); J.append(J[src]); memo[k] = len(P) - 1
        return memo[k]
    for t in T:
        poly = []
        for i in range(3):
            a, b = t[i], t[(i + 1) % 3]
            if f[a] >= 0: poly.append(a)
            if (f[a] >= 0) != (f[b] >= 0): poly.append(mid(a, b))
        for i in range(1, len(poly) - 1): out.append((poly[0], poly[i], poly[i + 1]))
    return np.array(P), np.array(W), np.array(J), np.array(out)

def garment(P, W, J, T, fields, off, smooth):
    """A fabric shell grown from the body: same skinning, smoothed so it hangs instead of clinging."""
    _, first, inv = np.unique(np.round(P, 5), axis=0, return_index=True, return_inverse=True); inv = inv.reshape(-1)
    P, W, J = P[first], W[first], J[first]; T = inv[T]; T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]
    def normals(Q, T):
        n = np.zeros_like(Q); fn = np.cross(Q[T[:, 1]] - Q[T[:, 0]], Q[T[:, 2]] - Q[T[:, 0]]); [np.add.at(n, T[:, i], fn) for i in range(3)]
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    N0 = normals(P, T); Q = P.copy(); E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]); E = np.concatenate([E, E[:, ::-1]]); deg = np.maximum(np.bincount(E[:, 0], minlength=len(P)), 1)[:, None]
    for _ in range(smooth):
        s = np.zeros_like(Q); np.add.at(s, E[:, 0], Q[E[:, 1]]); Q = Q * .4 + s / deg * .6
        d = ((Q - P) * N0).sum(1, keepdims=True); Q += N0 * np.maximum(0, -d)   # never sink into the body
    Q += normals(Q, T) * off; keep = P
    PP = np.concatenate([Q, keep], 1)
    for f in fields: PP, W, J, T = clip(PP, W, J, T, lambda X: f(X[:, 3:]))
    used, ix = np.unique(T, return_inverse=True); Q = PP[used, :3]; T = ix.reshape(-1, 3)
    return Q.astype(np.float32), normals(Q, T).astype(np.float32), W[used], J[used], T

def dress(name, j, prim, mat, add):
    """Her outfit from AGENTS.md: cropped olive bomber with yellow ribbing, athletic top, high-waisted dark shorts."""
    P, W, J, T = prim; ax = lambda X: np.abs(X[:, 0]); y = lambda X: X[:, 1]; z = lambda X: X[:, 2]
    neck = lambda r, h: (lambda X: np.maximum(np.hypot(X[:, 0], X[:, 2] - .004) - r, h - y(X)))
    front = lambda X: np.maximum(.052 + .10 * np.clip(1.34 - y(X), 0, 1) - z(X) * 0 , 0) - ax(X)
    openf = lambda X: np.where(z(X) > .0, -front(X), 1.)                # the jacket stays open at the front
    under = lambda X: np.minimum(y(X) - 1.115, 1.405 - y(X))
    sleeve = lambda X: .455 - ax(X)
    pieces = [
        ('Top', [lambda X: np.minimum(y(X) - .975, 1.405 - y(X)), neck(.066, 1.335), lambda X: .135 - ax(X)], .007, 14, 'spots', 'top'),
        ('Shorts', [lambda X: 1.035 - y(X), lambda X: y(X) - .735, lambda X: .3 - ax(X)], .011, 10, '#2b2d38', 0),
        ('ShortsHem', [lambda X: .757 - y(X), lambda X: y(X) - .728, lambda X: .3 - ax(X)], .0145, 10, '#e9b93b', 0),
        ('Jacket', [under, neck(.083, 1.33), openf, sleeve], .019, 10, '#66733a', 0),
        ('JacketHem', [lambda X: 1.137 - y(X), lambda X: y(X) - 1.10, lambda X: .2 - ax(X), openf], .023, 10, '#e9b93b', 0),
        ('JacketCuff', [lambda X: ax(X) - .445, lambda X: .487 - ax(X), lambda X: y(X) - 1.1], .016, 4, '#e9b93b', 0),
        ('JacketCollar', [lambda X: .093 - np.hypot(X[:, 0], X[:, 2] - .004), neck(.072, 1.325), lambda X: np.minimum(y(X) - 1.31, 1.405 - y(X)), openf], .024, 3, '#e9b93b', 0)]
    if name == 'Solana': pieces = [('Undershorts', [lambda X: 1.04 - y(X), lambda X: y(X) - .755, lambda X: .3 - ax(X)], .006, 6, '#23242e', 0)]
    base = json.dumps(j['materials'][mat]); lin = lambda h, k=1: [((int(h[i:i + 2], 16) / 255) ** 2.2) * k for i in (1, 3, 5)]; prims = []
    for nm, fields, off, sm, col, uvm in pieces:
        Q, N, w, jn, t = garment(P, W, J, T, fields, off, sm)
        m = json.loads(base); m['name'] = name + '_' + nm; m['doubleSided'] = True; m['alphaMode'] = 'OPAQUE'; pb = m['pbrMetallicRoughness']; mt = m['extensions']['VRMC_materials_mtoon']
        pb.pop('baseColorTexture', None); mt.pop('shadeMultiplyTexture', None); m.pop('emissiveTexture', None); m['emissiveFactor'] = [0, 0, 0]
        c = '#f3efe6' if col == 'spots' else col; pb['baseColorFactor'] = lin(c) + [1]; mt['shadeColorFactor'] = lin(c, .55)
        if col == 'spots': pb['baseColorTexture'] = {'index': 'SPOTS'}; mt['shadeMultiplyTexture'] = {'index': 'SPOTS'}; pb['baseColorFactor'] = [1, 1, 1, 1]; mt['shadeColorFactor'] = [.6, .55, .62]
        j['materials'].append(m); uv = np.stack([Q[:, 0] * 2.2 + .5, (Q[:, 1] - .95) * 2.2], 1).clip(0, 1)
        prims.append((Q, N, w, jn, uv, t, len(j['materials']) - 1))
    return prims

def spots():
    from PIL import ImageDraw
    im = Image.new('RGB', (512, 512), '#f3efe6'); d = ImageDraw.Draw(im); r = np.random.default_rng(5)
    for cx, cy, s in [(120, 330, 60), (330, 300, 72), (245, 170, 46), (400, 430, 50), (60, 180, 44), (230, 430, 40), (420, 130, 48), (180, 60, 40)]:
        a = np.linspace(0, 2 * np.pi, 40, endpoint=False); k = s * (1 + .22 * np.sin(a * 2 + r.uniform(0, 6)) + .14 * np.sin(a * 3 + r.uniform(0, 6)))
        d.polygon([(cx + np.cos(t) * q, cy + np.sin(t) * q * .85) for t, q in zip(a, k)], fill='#2a2526')
    return im

def veil():
    """Solana's nun veil, shrink-wrapped around her actual hair so it sits on her head. Model space, +Z is forward."""
    import base64; d = base64.b64decode(json.load(open(OUT + '/solana.glb.json'))['b64']); k = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + k]); B = d[28 + k:]
    def pos(p): a = j['accessors'][p['attributes']['POSITION']]; v = j['bufferViews'][a['bufferView']]; return np.frombuffer(B, np.float32, a['count'] * 3, v['byteOffset']).reshape(-1, 3)
    H = np.concatenate([pos(p) for m in j['meshes'] for p in m['primitives'] if 'HAIR' in j['materials'][p['material']]['name'] or 'Face_00_SKIN' in j['materials'][p['material']]['name']])
    C = np.array([0, 1.565, -.01]); R = H - C; up = R[R[:, 1] > -.12]; L = np.linalg.norm(up, axis=1); U = up / L[:, None]
    def rad(dirs, pad): return np.array([L[(U @ q) > .955].max(initial=.12) for q in dirs]) + pad
    def grid(P, n, m):
        P = P.reshape(n, m, 3)
        for _ in range(3): Q = np.pad(P, ((1, 1), (1, 1), (0, 0)), 'edge'); P = (P * 2 + Q[:-2, 1:-1] + Q[2:, 1:-1] + Q[1:-1, :-2] + Q[1:-1, 2:]) / 6
        i = np.arange(n * m).reshape(n, m); T = np.concatenate([np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:]], -1).reshape(-1, 3), np.stack([i[:-1, :-1], i[1:, 1:], i[:-1, 1:]], -1).reshape(-1, 3)])
        N = np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)); N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9); out = np.sign((N * (P - C)).sum(2, keepdims=True).sum()) or 1
        return {'p': np.round(P, 4).flatten().tolist(), 'n': np.round(N * out, 3).flatten().tolist(), 'i': T.flatten().tolist()}
    def hood(b0, b1, nb, pad, a1=112):
        a = np.radians(np.linspace(-a1, a1, 33)); b = np.radians(np.linspace(b0, b1, nb)); A, Bb = np.meshgrid(a, b, indexing='ij')
        D = np.stack([np.sin(A) * np.cos(Bb), np.cos(A) * np.cos(Bb), -np.sin(Bb)], -1).reshape(-1, 3); return grid(C + D * rad(D, pad)[:, None], 33, nb)
    phi = np.radians(np.linspace(-100, 100, 33)); ys = np.linspace(1.60, 1.09, 18); G = []
    ang = np.arctan2(H[:, 0], -(H[:, 2] - C[2])); hr = np.hypot(H[:, 0], H[:, 2] - C[2])
    for f in phi:
        near = np.abs((ang - f + np.pi) % (2 * np.pi) - np.pi) < .3; last = .1
        for y in ys:
            s = near & (np.abs(H[:, 1] - y) < .05); r = hr[s].max(initial=0) + .02 + .03 * min(1, (1.6 - y) / .2); last = max(r, last * .992, .11); G.append([np.sin(f) * last, y, C[2] - np.cos(f) * last])
    cape = grid(np.array(G), 33, 18); out = {'black': [hood(8, 92, 16, .016), cape], 'white': [hood(-6, 12, 5, .02, 92)]}
    json.dump(out, open(OUT + '/veil.json', 'w'), separators=(',', ':')); print('veil', os.path.getsize(OUT + '/veil.json') // 1024, 'KB')

TAG = re.compile(r'\[(\w+): ([^\]]+)\]')
def voice():
    data = {}
    for c in CHARS:
        t = open(f'{JM}/Resources/Dialogue/{c.lower()}_dating_script.txt', encoding='utf-8-sig').read().replace('\r', '')
        lip = {q['cueId']: q for q in json.load(open(f'{JM}/Resources/Dialogue/{c.lower()}_lipsync.json'))['cues']}
        g = lambda k: re.search(rf'^{k}: "?(.*?)"?$', t, re.M)[1]
        o = {'bio': g('Bio'), 'tags': [x.strip() for x in g('Tags').split('|')], 'dates': []}; cues = {'0': [f'VO_{c}_Profile_01']}
        for part in re.split(r'^=== DATE ', t, flags=re.M)[1:]:
            head, body = part.split('\n', 1); num = head[0]; date = {'title': head.split('): ')[1].replace(' ===', '').title().replace("'S", "'s").replace("O'Clock", "o'Clock"), 'scene': '', 'beats': []}
            sink = date['beats']; opts = None; cues[num] = []
            for line in body.split('\n'):
                line = line.strip()
                if not line: continue
                if line.startswith('#'): date['scene'] += (' ' if date['scene'] else '') + line[1:].strip(); continue
                tags = {}; rest = line
                while (m := TAG.match(rest)): tags[m[1]] = m[2]; rest = rest[m.end():].strip()
                if 'Choice' in tags: opts = []; date['beats'].append({'choice': opts}); continue
                if 'Branch' in tags: sink = opts[ord(tags['Branch'][-1]) - 65]['beats']; continue
                if 'Merge' in tags: sink = date['beats']; opts = None; continue
                if opts is not None and (m := re.match(r'^([A-D]): (.*)$', rest)) and not tags: opts.append({'text': m[2], 'beats': []}); continue
                m = re.match(r'^(\w+): (.*)$', rest)
                b = {'who': 'you' if m and m[1].lower() == 'you' else 'her' if m else 'note', 'text': m[2] if m else rest, 'e': tags.get('Expression', 'neutral').split()[0]}
                if 'close' in tags.get('Camera', ''): b['close'] = 1
                v = tags.get('Voice')
                if v and os.path.exists(f'{ROOT}/FMOD/JungleMomentum/AudioTables/{v}.wav'): b['v'] = v; cues[num].append(v)
                sink.append(b)
            o['dates'].append(date)
        for num, ids in cues.items():  # one pack per date: a JSON index followed by the MP3s
            blob = b''; idx = {}
            for v in ids:
                mp3 = subprocess.run(['ffmpeg', '-v', 'error', '-i', f'{ROOT}/FMOD/JungleMomentum/AudioTables/{v}.wav', '-ac', '1', '-ar', '32000', '-b:a', '56k', '-f', 'mp3', '-'], capture_output=True, check=True).stdout
                q = lip.get(v); lips = ''
                if q:
                    arr = np.zeros(int(q['duration'] * 30) + 2)
                    for f in q['frames']: arr[min(len(arr) - 1, round(f['t'] * 30))] = f['w'] if f['v'] != 'sil' else 0
                    top = max(arr.max(), .01); lips = ''.join(chr(48 + int(x / top * 9)) for x in arr)
                idx[v] = [len(blob), len(mp3), lips]; blob += mp3
            h = json.dumps(idx, separators=(',', ':')).encode()
            pack(f'{OUT}/voice_{c.lower()}_{num}.json', struct.pack('<I', len(h)) + h + blob)
        data[c.lower()] = o; print(c, [(d['title'], len(d['beats'])) for d in o['dates']], {k: len(v) for k, v in cues.items()})
    open(ROOT + '/web/src/script-data.js', 'w').write('// Generated from Resources/Dialogue by tools/build_assets.py\nexport const SCRIPTS = ' + json.dumps(data, ensure_ascii=False, indent=0) + ';\n')

if __name__ == '__main__':
    want = sys.argv[1:] or ['vrm', 'voice', 'veil']; os.makedirs(OUT, exist_ok=True)
    if 'vrm' in want: [optimise(c) for c in CHARS]
    if 'veil' in want: veil()
    if 'voice' in want: voice()
