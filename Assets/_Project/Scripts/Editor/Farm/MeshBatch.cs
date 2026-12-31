using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SheepDerby.Editor.Farm;

/// <summary>UV の決め方。Fixed=色見本の1点, World=実寸で繰り返す, Fit=1面に1枚。</summary>
public enum UvMode : byte { Fixed, World, Fit }

/// <summary>塗り方。材質と UV の決め方の組。</summary>
public readonly record struct Paint(Material Material, UvMode Mode, Rect Uv, bool Turn = false)
{
    public Vector2 At(float u, float v, float width, float height) => (Mode, Turn) switch
    {
        (UvMode.Fixed, _) => Uv.position,
        (UvMode.World, false) => new(u * width * Uv.width + Uv.x, v * height * Uv.height + Uv.y),
        (UvMode.World, true) => new(v * height * Uv.width + Uv.x, u * width * Uv.height + Uv.y),
        (_, false) => new(Uv.x + u * Uv.width, Uv.y + v * Uv.height),
        (_, true) => new(Uv.x + v * Uv.width, Uv.y + u * Uv.height),
    };
}

/// <summary>同じ材質の形をまとめて1つのメッシュにする。</summary>
public sealed class MeshBatch
{
    sealed class Part
    {
        public readonly List<Vector3> P = [], N = [];
        public readonly List<Vector2> Uv = [];
        public readonly List<int> I = [];
        /// <summary>三角形ごとの、それが属する塊の中心。砕くときに塊のまま分けるため。</summary>
        public readonly List<Vector3> Core = [];
    }

    readonly Dictionary<Material, Part> parts = [];
    /// <summary>これから足す形の置き場所。</summary>
    public Matrix4x4 Matrix = Matrix4x4.identity;

    public int Triangles { get; private set; }

    public void At(Vector3 position, float yaw, Action draw) => At(Matrix4x4.TRS(position, Quaternion.Euler(0, yaw, 0), Vector3.one), draw);

    public void At(Matrix4x4 local, Action draw)
    {
        var before = Matrix;
        Matrix *= local;
        draw();
        Matrix = before;
    }

    Vector3? core;

    /// <summary>draw で足す形を、砕いてもばらばらにしない1つの塊にする。</summary>
    public void Solid(Vector3 center, Action draw)
    {
        var outer = core;
        core ??= Matrix.MultiplyPoint3x4(center);
        draw();
        core = outer;
    }

    static readonly Vector3 Inside = Vector3.positiveInfinity;

    /// <summary>隙間から奥が透けないよう中に入れる詰め物。砕いたときは出さない。</summary>
    public void Filler(Action draw)
    {
        core = Inside;
        draw();
        core = null;
    }

    Part For(Material m) => parts.TryGetValue(m, out var p) ? p : parts[m] = new();

    /// <summary>a=左下 b=左上 c=右上 d=右下（表から見て）</summary>
    public void Quad(in Paint paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var n = Vector3.Cross(b - a, d - a).normalized;
        Quad(paint, a, b, c, d, n, n, n, n);
    }

    public void Quad(in Paint paint, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
    {
        float w = (d - a).magnitude, h = (b - a).magnitude;
        Quad(paint.Material, (a, na, paint.At(0, 0, w, h)), (b, nb, paint.At(0, 1, w, h)), (c, nc, paint.At(1, 1, w, h)), (d, nd, paint.At(1, 0, w, h)));
    }

    void Quad(Material m, (Vector3 p, Vector3 n, Vector2 uv) a, (Vector3 p, Vector3 n, Vector2 uv) b, (Vector3 p, Vector3 n, Vector2 uv) c, (Vector3 p, Vector3 n, Vector2 uv) d)
    {
        var part = For(m);
        var i = part.P.Count;
        Add(a); Add(b); Add(c); Add(d);
        foreach (var k in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3]) part.I.Add(i + k);
        var center = core ?? Matrix.MultiplyPoint3x4((a.p + b.p + c.p + d.p) / 4);
        part.Core.Add(center); part.Core.Add(center);
        Triangles += 2;

        void Add((Vector3 p, Vector3 n, Vector2 uv) v)
        {
            part.P.Add(Matrix.MultiplyPoint3x4(v.p));
            part.N.Add(Matrix.MultiplyVector(v.n).normalized);
            part.Uv.Add(v.uv);
        }
    }

    [Flags] public enum Face { Front = 1, Back = 2, Left = 4, Right = 8, Top = 16, Bottom = 32, All = 63, Sides = 15, NoBottom = 31 }

    /// <summary>直方体。Front は +Z。</summary>
    public void Box(in Paint paint, Vector3 center, Vector3 size, Face faces = Face.All)
    {
        var p = paint;
        Solid(center, () => Sides(p, center, size, faces));
    }

    void Sides(in Paint paint, Vector3 center, Vector3 size, Face faces)
    {
        var h = size / 2;
        Vector3 P(int x, int y, int z) => center + new Vector3(x * h.x, y * h.y, z * h.z);
        if (faces.HasFlag(Face.Front)) Quad(paint, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
        if (faces.HasFlag(Face.Back)) Quad(paint, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1));
        if (faces.HasFlag(Face.Left)) Quad(paint, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1));
        if (faces.HasFlag(Face.Right)) Quad(paint, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
        if (faces.HasFlag(Face.Top)) Quad(paint, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
        if (faces.HasFlag(Face.Bottom)) Quad(paint, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1));
    }

    /// <summary>2点を結ぶ角棒。</summary>
    public void Bar(in Paint paint, Vector3 from, Vector3 to, float width, float height)
    {
        var p = paint;
        At(Matrix4x4.TRS((from + to) / 2, Look(to - from), Vector3.one), () => Box(p, Vector3.zero, new(width, height, (to - from).magnitude)));
    }

    static Quaternion Look(Vector3 d) => Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);

    /// <summary>2点を結ぶ丸棒。r1 は終点の太さ。</summary>
    public void Rod(in Paint paint, Vector3 from, Vector3 to, float r, int sides = 8, float r1 = -1, bool caps = true, Paint? capPaint = null)
    {
        var p = paint;
        Solid((from + to) / 2, () => Tube(p, from, to, r, sides, r1, caps, capPaint));
    }

    void Tube(in Paint paint, Vector3 from, Vector3 to, float r, int sides, float r1, bool caps, Paint? capPaint)
    {
        if (r1 < 0) r1 = r;
        var rotation = Look(to - from);
        for (var i = 0; i < sides; i++)
        {
            Vector3 d0 = rotation * Circle(i, sides), d1 = rotation * Circle(i + 1, sides);
            float u0 = i / (float)sides, u1 = (i + 1) / (float)sides, w = Mathf.PI * 2 * r, h = (to - from).magnitude;
            Quad(paint.Material, (from + d1 * r, d1, paint.At(u1, 0, w, h)), (to + d1 * r1, d1, paint.At(u1, 1, w, h)),
                (to + d0 * r1, d0, paint.At(u0, 1, w, h)), (from + d0 * r, d0, paint.At(u0, 0, w, h)));
        }
        if (!caps) return;
        Disc(capPaint ?? paint, to, rotation * Vector3.forward, r1, sides);
        Disc(capPaint ?? paint, from, rotation * Vector3.back, r, sides);
    }

    static Vector3 Circle(int i, int sides) { var a = i * Mathf.PI * 2 / sides; return new(Mathf.Cos(a), Mathf.Sin(a), 0); }

    public void Disc(in Paint paint, Vector3 center, Vector3 normal, float r, int sides = 12)
    {
        var rotation = Look(normal);
        var part = For(paint.Material);
        var start = part.P.Count;
        for (var i = 0; i <= sides; i++)
        {
            var c = i == sides ? Vector3.zero : Circle(i, sides);
            part.P.Add(Matrix.MultiplyPoint3x4(center + rotation * c * r));
            part.N.Add(Matrix.MultiplyVector(normal).normalized);
            part.Uv.Add(paint.At(c.x * 0.5f + 0.5f, c.y * 0.5f + 0.5f, r * 2, r * 2));
        }
        var core = this.core ?? Matrix.MultiplyPoint3x4(center);
        for (var i = 0; i < sides; i++) part.Core.Add(core);
        for (var i = 0; i < sides; i++) { part.I.Add(start + sides); part.I.Add(start + (i + 1) % sides); part.I.Add(start + i); }
        Triangles += sides;
        // 巻き順は法線の向きに合わせる
        var last = part.I.Count - sides * 3;
        Vector3 a = part.P[part.I[last]], b = part.P[part.I[last + 1]], q = part.P[part.I[last + 2]];
        if (Vector3.Dot(Vector3.Cross(b - a, q - a), part.N[start]) >= 0) return;
        for (var i = last; i < part.I.Count; i += 3) (part.I[i + 1], part.I[i + 2]) = (part.I[i + 2], part.I[i + 1]);
    }

    /// <summary>X 軸まわりの輪。angle は度。</summary>
    public void Ring(in Paint paint, Vector3 center, float radius, float thickness, float width, int sides = 28, int section = 6, float start = 0, float sweep = 360)
    {
        var steps = Mathf.CeilToInt(sides * sweep / 360);
        (Vector3 p, Vector3 n) V(int i, int j)
        {
            float a = (start + sweep * i / steps) * Mathf.Deg2Rad, b = j * Mathf.PI * 2 / section;
            var outward = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
            var n = (outward * Mathf.Cos(b) + Vector3.right * Mathf.Sin(b)).normalized;
            return (center + outward * (radius + Mathf.Cos(b) * thickness) + Vector3.right * (Mathf.Sin(b) * width), n);
        }
        for (var i = 0; i < steps; i++)
            for (var j = 0; j < section; j++)
            {
                var (a, b, c, d) = (V(i, j + 1), V(i + 1, j + 1), V(i + 1, j), V(i, j));
                Quad(paint, a.p, b.p, c.p, d.p, a.n, b.n, c.n, d.n);
            }
    }

    /// <summary>水平な輪。</summary>
    public void Ring4(Paint paint, Vector3 center, float radius, float thickness) => At(Matrix4x4.TRS(center, Quaternion.Euler(0, 0, 90), Vector3.one), () => Ring(paint, Vector3.zero, radius, thickness, thickness, 28, 4));

    /// <summary>角の丸い袋（超楕円体）。</summary>
    public void Bag(Paint paint, Vector3 center, Vector3 size, float wrinkle, int seed) => Solid(center, () => Sack(paint, center, size, wrinkle, seed));

    void Sack(Paint paint, Vector3 center, Vector3 size, float wrinkle, int seed)
    {
        const int nu = 14, nv = 8;
        static float Pow(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
        Vector3 V(int i, int j)
        {
            float a = i % nu * Mathf.PI * 2 / nu, b = (j / (float)nv - 0.5f) * Mathf.PI, r = Pow(Mathf.Cos(b), 0.45f);
            var p = new Vector3(Pow(Mathf.Cos(a), 0.42f) * r, Pow(Mathf.Sin(b), 0.8f), Pow(Mathf.Sin(a), 0.42f) * r);
            return Vector3.Scale(p, size / 2) + p * ((Mathf.PerlinNoise(p.x * 3 + seed * 7.1f, p.z * 3 + p.y * 2 + seed) - 0.5f) * wrinkle);
        }
        Vector2 Uv(Vector3 p) => paint.At(Mathf.Clamp01(p.x / size.x + 0.5f), Mathf.Clamp01(p.y / size.y * 0.55f + p.z / size.z * 0.4f + 0.5f), size.x, size.z);
        for (var i = 0; i < nu; i++)
            for (var j = 0; j < nv; j++)
            {
                Vector3 a = V(i, j), b = V(i, j + 1), c = V(i + 1, j + 1), d = V(i + 1, j);
                Vector3 N(Vector3 p) => new Vector3(p.x / size.x, p.y / size.y * 1.6f, p.z / size.z).normalized;
                Quad(paint.Material, (center + a, N(a), Uv(a)), (center + b, N(b), Uv(b)), (center + c, N(c), Uv(c)), (center + d, N(d), Uv(d)));
            }
    }

    /// <summary>できあがったメッシュを、材質ごとに詰め直して足す。</summary>
    public void Append(Mesh mesh, Material[] materials, Matrix4x4 local)
    {
        var (vertices, normals, uvs, to) = (mesh.vertices, mesh.normals, mesh.uv, Matrix * local);
        for (var k = 0; k < materials.Length; k++)
        {
            var part = For(materials[k]);
            Dictionary<int, int> moved = [];
            var triangles = mesh.GetTriangles(k);
            for (var i = 0; i < triangles.Length; i++)
            {
                var v = triangles[i];
                if (!moved.TryGetValue(v, out var n))
                {
                    moved[v] = n = part.P.Count;
                    part.P.Add(to.MultiplyPoint3x4(vertices[v]));
                    part.N.Add(to.MultiplyVector(normals[v]).normalized);
                    part.Uv.Add(uvs[v]);
                }
                part.I.Add(n);
                if (i % 3 == 0) part.Core.Add(core ?? part.P[n]);
            }
            Triangles += triangles.Length / 3;
        }
    }

    /// <summary>塊の中心を cell の升目で分け、升ごとの小さな形にする。形の原点は升に入った物の中心。</summary>
    public List<(Vector3 Center, MeshBatch Batch)> Shatter(Vector3 cell)
    {
        Dictionary<Vector3Int, MeshBatch> cells = [];
        foreach (var (material, part) in parts)
            for (var i = 0; i < part.I.Count; i += 3)
            {
                var c = part.Core[i / 3];
                if (c == Inside) continue;
                var key = Vector3Int.FloorToInt(new(c.x / cell.x + 0.5f, c.y / cell.y, c.z / cell.z + 0.5f));
                if (!cells.TryGetValue(key, out var batch)) cells[key] = batch = new();
                var to = batch.For(material);
                for (var k = 0; k < 3; k++)
                {
                    var v = part.I[i + k];
                    to.I.Add(to.P.Count);
                    to.P.Add(part.P[v]); to.N.Add(part.N[v]); to.Uv.Add(part.Uv[v]);
                }
                to.Core.Add(c);
            }
        List<(Vector3, MeshBatch)> list = [];
        foreach (var batch in cells.Values)
        {
            Bounds? all = null;
            foreach (var x in batch.parts.Values) foreach (var p in x.P) { var b = all ?? new Bounds(p, Vector3.zero); b.Encapsulate(p); all = b; }
            var center = all.Value.center;
            foreach (var x in batch.parts.Values) for (var i = 0; i < x.P.Count; i++) x.P[i] -= center;
            list.Add((center, batch));
        }
        return list;
    }

    /// <summary>全材質を1つのメッシュ（材質ごとのサブメッシュ）にする。</summary>
    public (Mesh mesh, Material[] materials) ToMesh(string name)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        List<Vector3> p = [], n = [];
        List<Vector2> uv = [];
        foreach (var x in parts.Values) { p.AddRange(x.P); n.AddRange(x.N); uv.AddRange(x.Uv); }
        mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetUVs(0, uv);
        mesh.subMeshCount = parts.Count;
        var (offset, s) = (0, 0);
        foreach (var x in parts.Values) { mesh.SetTriangles(x.I, s++, true, offset); offset += x.P.Count; }
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return (mesh, [.. parts.Keys]);
    }

    public GameObject ToObject(string name, Transform parent, Func<Mesh, Mesh> save, bool shadows = true)
    {
        var (mesh, materials) = ToMesh(name);
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        if (parent != null) go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = save(mesh);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterials = materials;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }
}
