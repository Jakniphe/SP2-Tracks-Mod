"""Turn an OBJ exported from Blender (default axes) into the mod's model file.
   pack_model.py <in.obj> <out.mesh> [materials the model has to have a submesh for, even an empty one]
pack_model.py pair <light.obj> <light.mesh> <heavy.obj> <heavy.mesh> [materials]   for a model with two shapes to blend
Layout after gunzip, little-endian: 'TRKM', int32 vertices, int32 submeshes, vertices x (float32 position[3], normal[3]),
then per submesh int32 count and that many int32 indices. Submeshes follow the material names in alphabetical order.
Unity is left-handed, so Z is negated and the triangles are reversed."""
import gzip, struct, sys

def main(src, dst, *slots):
    P, N, mats, cur = [], [], {}, None
    verts, order = {}, []
    for name in slots: mats[name] = []
    for line in open(src, encoding='utf8'):
        t = line.split()
        if not t: continue
        if t[0] == 'v': P.append(tuple(map(float, t[1:4])))
        elif t[0] == 'vn': N.append(tuple(map(float, t[1:4])))
        elif t[0] == 'usemtl': cur = mats.setdefault(t[1], [])
        elif t[0] == 'f':
            ids = []
            for c in t[1:]:
                q = c.split('/'); k = (int(q[0]) - 1, int(q[2]) - 1)
                p, n = P[k[0]], N[k[1]]
                key = tuple(round(x, 5) for x in p) + tuple(round(x, 3) for x in n)
                if key not in verts: verts[key] = len(order); order.append((p[0], p[1], -p[2], n[0], n[1], -n[2]))
                ids.append(verts[key])
            for i in range(1, len(ids) - 1):
                tri = (ids[0], ids[i + 1], ids[i])
                if len(set(tri)) == 3: cur.extend(tri)
    out = bytearray(b'TRKM' + struct.pack('<ii', len(order), len(mats)))
    for v in order: out += struct.pack('<6f', *v)
    for m in sorted(mats): out += struct.pack('<i', len(mats[m])) + struct.pack('<%di' % len(mats[m]), *mats[m])
    with open(dst, 'wb') as f:
        with gzip.GzipFile('', 'wb', 9, f, mtime=0) as z: z.write(bytes(out))
    # triangles must face the way their normals point
    bad = tot = 0
    for ix in mats.values():
        for i in range(0, len(ix), 3):
            a, b, c = (order[j] for j in ix[i:i+3])
            u = [b[k]-a[k] for k in range(3)]; v = [c[k]-a[k] for k in range(3)]
            g = (u[1]*v[2]-u[2]*v[1], u[2]*v[0]-u[0]*v[2], u[0]*v[1]-u[1]*v[0])
            tot += 1; bad += sum(g[k]*(a[k+3]+b[k+3]+c[k+3]) for k in range(3)) < -1e-12
    print('vertices', len(order), 'triangles', {m: len(mats[m]) // 3 for m in sorted(mats)}, 'facing the wrong way: %d of %d' % (bad, tot))

def pair(src, dst, src2, dst2, *slots):
    """Two shapes of one model, with the same triangles in the same order: both files get the same points and indices, so the mod can blend them."""
    def read(path):
        P, N, faces, cur = [], [], [], None
        for line in open(path, encoding='utf8'):
            t = line.split()
            if not t: continue
            if t[0] == 'v': P.append(tuple(map(float, t[1:4])))
            elif t[0] == 'vn': N.append(tuple(map(float, t[1:4])))
            elif t[0] == 'usemtl': cur = t[1].split('.')[0]
            elif t[0] == 'f': faces.append((cur, [P[int(q.split('/')[0]) - 1] + N[int(q.split('/')[2]) - 1] for q in t[1:]]))
        return faces
    one, two = read(src), read(src2); assert [(m, len(c)) for m, c in one] == [(m, len(c)) for m, c in two]
    mats, verts, order = {n: [] for n in slots}, {}, []
    for (m, a), (_, b) in zip(one, two):
        assert len(a) == 3; ids = []
        for p, q in zip(a, b):
            key = tuple(round(x, 4) for x in p + q)
            if key not in verts: verts[key] = len(order); order.append((p, q))
            ids.append(verts[key])
        mats[m].extend((ids[0], ids[2], ids[1]))
    for k, path in enumerate((dst, dst2)):
        out = bytearray(b'TRKM' + struct.pack('<ii', len(order), len(mats)))
        for v in order: x, y, z, n, o, p = v[k]; out += struct.pack('<6f', x, y, -z, n, o, -p)
        for m in sorted(mats): out += struct.pack('<i', len(mats[m])) + struct.pack('<%di' % len(mats[m]), *mats[m])
        with open(path, 'wb') as f:
            with gzip.GzipFile('', 'wb', 9, f, mtime=0) as z: z.write(bytes(out))
    print('pair: vertices', len(order), 'triangles', {m: len(mats[m]) // 3 for m in sorted(mats)})

if sys.argv[1] == 'pair': pair(*sys.argv[2:])
else: main(*sys.argv[1:])
