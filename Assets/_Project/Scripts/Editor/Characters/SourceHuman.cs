using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>補間できる頂点。クリッピングや面の投影で使う。</summary>
public struct Vtx
{
    public Vector3 P, N;
    public Vector2 Uv;
    public BoneWeight W;
    /// <summary>口を開けたとき、顎と一緒に動く割合（0〜1）。</summary>
    public float Jaw;
    /// <summary>口の中か。色を付けるのに使う。</summary>
    public float Inside;
    /// <summary>まぶたを閉じたときの動き（m）。</summary>
    public Vector3 Blink;
    /// <summary>素体の頂点番号。割った面では意味を持たない。</summary>
    public int Id;

    public static Vtx Lerp(in Vtx a, in Vtx b, float t) => new()
    {
        P = Vector3.Lerp(a.P, b.P, t),
        N = Surface.Unit(Vector3.Lerp(a.N, b.N, t), a.N),
        Uv = Vector2.Lerp(a.Uv, b.Uv, t),
        W = Blend((a.W, 1 - t), (b.W, t)),
        Jaw = Mathf.Lerp(a.Jaw, b.Jaw, t),
        Inside = Mathf.Lerp(a.Inside, b.Inside, t),
        Blink = Vector3.Lerp(a.Blink, b.Blink, t),
    };

    public static BoneWeight Blend(params (BoneWeight w, float k)[] items)
    {
        Dictionary<int, float> sum = [];
        void Add(int bone, float v) { if (v > 0) sum[bone] = sum.TryGetValue(bone, out var x) ? x + v : v; }
        foreach (var (w, k) in items)
        {
            Add(w.boneIndex0, w.weight0 * k); Add(w.boneIndex1, w.weight1 * k);
            Add(w.boneIndex2, w.weight2 * k); Add(w.boneIndex3, w.weight3 * k);
        }
        return FromPairs(sum);
    }

    public static BoneWeight FromPairs(Dictionary<int, float> pairs)
    {
        List<KeyValuePair<int, float>> list = [.. pairs];
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        var total = 0f;
        for (var i = 0; i < Mathf.Min(4, list.Count); i++) total += list[i].Value;
        if (total <= 0) return new BoneWeight { weight0 = 1 };
        var r = new BoneWeight();
        for (var i = 0; i < Mathf.Min(4, list.Count); i++)
        {
            var (b, w) = (list[i].Key, list[i].Value / total);
            switch (i)
            {
                case 0: r.boneIndex0 = b; r.weight0 = w; break;
                case 1: r.boneIndex1 = b; r.weight1 = w; break;
                case 2: r.boneIndex2 = b; r.weight2 = w; break;
                case 3: r.boneIndex3 = b; r.weight3 = w; break;
            }
        }
        return r;
    }
}

/// <summary>体に合わせた衣服や髪。Hidden は、下に隠れるので描かない素体の頂点。</summary>
public sealed record Garment(List<Vtx[]> Triangles, HashSet<int> Hidden);

/// <summary>
/// MakeHuman / MPFB2（CC0）の素体を読み、体型ターゲットを混ぜて Unity 座標系（m, +Z正面, 足元が原点）に変換する。
/// </summary>
public sealed class SourceHuman
{
    public readonly List<string> BoneNames = [];
    public readonly List<int> BoneParents = [];
    public readonly List<Vector3> BoneHeads = [];
    public readonly Dictionary<string, List<Vtx[]>> Groups = [];
    readonly Dictionary<string, Vector3> joints = [];
    /// <summary>元の座標（dm、右手系）での頂点と、地面の高さ。衣服を体型に合わせるのに使う。</summary>
    Vector3[] raw;
    float ground;
    /// <summary>頂点番号ごとの頂点。Uv は面ごとに違うので持たない。</summary>
    Vtx[] points;

    public Vector3 Joint(string name) => joints[name];
    /// <summary>顎の付け根。口はここを軸に開く。</summary>
    public Vector3 JawHinge => joints["joint-mouth"];
    public Vector3 Bone(string name) => BoneHeads[BoneNames.IndexOf(name)];

    public static SourceHuman Load(string dir, IReadOnlyDictionary<string, float> targets)
    {
        var h = new SourceHuman();
        List<Vector3> positions = [];
        List<Vector2> uvs = [];
        List<(string group, int[] v, int[] t)> faces = [];
        var group = "";
        foreach (var line in File.ReadLines(Path.Combine(dir, "base.obj")))
        {
            if (line.StartsWith("v ")) { var s = line.Split(' '); positions.Add(new Vector3(F(s[1]), F(s[2]), F(s[3]))); }
            else if (line.StartsWith("vt ")) { var s = line.Split(' '); uvs.Add(new Vector2(F(s[1]), F(s[2]))); }
            else if (line.StartsWith("g ")) group = line[2..].Trim();
            else if (line.StartsWith("f "))
            {
                var s = line[2..].Trim().Split(' ');
                var v = new int[s.Length];
                var t = new int[s.Length];
                for (var i = 0; i < s.Length; i++)
                {
                    var q = s[i].Split('/');
                    v[i] = int.Parse(q[0]) - 1;
                    t[i] = q.Length > 1 && q[1] != "" ? int.Parse(q[1]) - 1 : -1;
                }
                faces.Add((group, v, t));
            }
        }

        // 体型を混ぜると番号ごとの位置が変わるので、口の範囲は元の形で決める
        var (jaw, inside) = Mouth(positions, faces);
        foreach (var (name, weight) in targets) Mix(name, weight, positions);
        var blink = new List<Vector3>(new Vector3[positions.Count]);
        foreach (var side in (System.ReadOnlySpan<string>)["left", "right"]) Mix($"expression__units__asian__eye-{side}-closure", 1, blink);

        void Mix(string name, float weight, List<Vector3> to)
        {
            if (weight == 0) return;
            using var gz = new GZipStream(File.OpenRead(Path.Combine(dir, "targets", name + ".target.gz")), CompressionMode.Decompress);
            using var reader = new StreamReader(gz);
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var s = line.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
                to[int.Parse(s[0])] += new Vector3(F(s[1]), F(s[2]), F(s[3])) * weight;
            }
        }

        // 単位は dm。右手系→左手系のため X を反転する
        var p = new Vector3[positions.Count];
        for (var i = 0; i < p.Length; i++) p[i] = new Vector3(-positions[i].x, positions[i].y, positions[i].z) * 0.1f;
        var ground = float.MaxValue;
        for (var i = 0; i < 13380; i++) ground = Mathf.Min(ground, p[i].y);
        for (var i = 0; i < p.Length; i++) p[i].y -= ground;
        (h.raw, h.ground) = ([.. positions], ground);

        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "basemesh_vertex_groups.json"))))
            foreach (var g in doc.RootElement.EnumerateObject())
            {
                if (!g.Name.StartsWith("joint-")) continue;
                var sum = Vector3.zero;
                var n = 0;
                foreach (var range in g.Value.EnumerateArray())
                    for (var i = range[0].GetInt32(); i <= range[1].GetInt32(); i++, n++) sum += p[i];
                h.joints[g.Name] = sum / n;
            }
        h.joints["joint-ground"] = Vector3.zero;

        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "rig.game_engine.json"))))
        {
            var rig = doc.RootElement.TryGetProperty("bones", out var b) ? b : doc.RootElement;
            void Add(string name)
            {
                if (name == "" || h.BoneNames.Contains(name)) return;
                var parent = rig.GetProperty(name).GetProperty("parent").GetString() ?? "";
                Add(parent);
                h.BoneNames.Add(name);
                h.BoneParents.Add(parent == "" ? -1 : h.BoneNames.IndexOf(parent));
                h.BoneHeads.Add(h.joints[rig.GetProperty(name).GetProperty("head").GetProperty("cube_name").GetString()]);
            }
            foreach (var bone in rig.EnumerateObject()) Add(bone.Name);
        }

        var weights = new Dictionary<int, float>[p.Length];
        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "weights.game_engine.json"))))
            foreach (var bone in doc.RootElement.GetProperty("weights").EnumerateObject())
            {
                var index = h.BoneNames.IndexOf(bone.Name);
                foreach (var pair in bone.Value.EnumerateArray())
                    (weights[pair[0].GetInt32()] ??= [])[index] = pair[1].GetSingle();
            }

        var normals = new Vector3[p.Length];
        foreach (var (_, v, _) in faces)
            for (var i = 1; i + 1 < v.Length; i++)
            {
                var n = Vector3.Cross(p[v[i + 1]] - p[v[0]], p[v[i]] - p[v[0]]);
                normals[v[0]] += n; normals[v[i]] += n; normals[v[i + 1]] += n;
            }

        h.points = new Vtx[p.Length];
        for (var i = 0; i < p.Length; i++)
            h.points[i] = new()
            {
                P = p[i], N = Surface.Unit(normals[i], Vector3.up), Jaw = jaw[i], Inside = inside[i], Id = i, Blink = new Vector3(-blink[i].x, blink[i].y, blink[i].z) * 0.1f,
                W = weights[i] is { } w ? Vtx.FromPairs(w) : new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("pelvis"), weight0 = 1 },
            };
        Vtx Make(int vi, int ti) => h.points[vi] with { Uv = ti >= 0 ? uvs[ti] : default };
        foreach (var (g, v, t) in faces)
        {
            if (g.StartsWith("joint-")) continue;
            if (!h.Groups.TryGetValue(g, out var list)) h.Groups[g] = list = [];
            for (var i = 1; i + 1 < v.Length; i++) // X反転に合わせて巻き順も反転
                list.Add([Make(v[0], t[0]), Make(v[i + 1], t[i + 1]), Make(v[i], t[i])]);
        }
        return h;
    }

    /// <summary>
    /// 頂点ごとの、顎と一緒に動く割合と、口の中かどうか。
    /// 素体の口は閉じていて上下の唇が触れているので、位置では分けられない。面をたどった距離が、上唇と下唇のどちらに近いかで分ける。
    /// </summary>
    static (float[] Jaw, float[] Inside) Mouth(List<Vector3> p, List<(string group, int[] v, int[] t)> faces)
    {
        var (jaw, inside, links, normals) = (new float[p.Count], new float[p.Count], new List<int>[p.Count], new Vector3[p.Count]);
        foreach (var (g, v, _) in faces)
        {
            if (g is "helper-lower-teeth" or "helper-tongue") foreach (var i in v) jaw[i] = 1;
            if (g != "body") continue;
            var n = Vector3.Cross(p[v[1]] - p[v[0]], p[v[^1]] - p[v[0]]);
            for (var i = 0; i < v.Length; i++)
            {
                var (a, b) = (v[i], v[(i + 1) % v.Length]);
                (links[a] ??= []).Add(b);
                (links[b] ??= []).Add(a);
                normals[a] += n;
            }
        }
        // 唇の合わせ目の中央と、口の天井・底（素体の頂点番号）
        float[] upper = Walk(474, 554, 622), lower = Walk(493, 557, 608);
        Vector3 center = new(0, 6.65f, 1.1f);
        for (var i = 0; i < p.Count; i++)
        {
            if (links[i] is null || p[i].y < 5.5f || upper[i] > 6 || lower[i] > 6) continue;
            static float Ramp(float from, float to, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, x));
            jaw[i] = Ramp(-0.35f, 0.45f, (upper[i] - lower[i]) / (upper[i] + lower[i] + 1e-6f)) * Ramp(0.25f, 0.95f, p[i].z) * Ramp(5.75f, 6.1f, p[i].y);
            // 唇より上の頬や目元は、離れるほど動かさない
            jaw[i] *= 1 - Ramp(6.55f, 6.95f, p[i].y);
            if (Mathf.Abs(p[i].x) < 0.4f && p[i].y is > 6.25f and < 6.97f && p[i].z is > 0.5f and < 1.515f && Vector3.Dot(normals[i], center - p[i]) > 0) inside[i] = 1;
        }
        return (jaw, inside);

        float[] Walk(params int[] seeds)
        {
            var far = new float[p.Count];
            System.Array.Fill(far, float.MaxValue);
            SortedSet<(float, int)> open = [];
            foreach (var i in seeds) { far[i] = 0; open.Add((0, i)); }
            while (open.Count > 0)
            {
                var (d, i) = open.Min;
                open.Remove((d, i));
                if (d > 7) break;
                foreach (var next in links[i])
                {
                    var to = d + Vector3.Distance(p[i], p[next]);
                    if (to >= far[next]) continue;
                    open.Remove((far[next], next));
                    far[next] = to;
                    open.Add((to, next));
                }
            }
            return far;
        }
    }

    /// <summary>MakeHuman の衣服や髪（.mhclo と .obj）を、この体型に合わせて着せる。</summary>
    public Garment Wear(string dir)
    {
        List<(int[] V, Vector3 W, Vector3 Offset)> fit = [];
        HashSet<int> hidden = [];
        var scale = Vector3.one;
        var section = "";
        foreach (var line in File.ReadLines(Path.Combine(dir, "fit.mhclo")))
        {
            var s = line.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            if (s.Length == 0 || s[0][0] == '#') continue;
            if (s[0] is "verts" or "delete_verts") { section = s[0]; continue; }
            if (s[0] is "x_scale" or "y_scale" or "z_scale")
            {
                var axis = s[0][0] - 'x';
                scale[axis] = Mathf.Abs(raw[int.Parse(s[1])][axis] - raw[int.Parse(s[2])][axis]) / F(s[3]);
            }
            else if (section == "delete_verts")
            {
                // "12 - 20 35 40 - 44" のように、範囲と1つずつが混ざる
                for (var i = 0; i < s.Length; i++)
                {
                    var from = int.Parse(s[i]);
                    var to = i + 2 < s.Length && s[i + 1] == "-" ? int.Parse(s[i += 2]) : from;
                    for (var v = from; v <= to; v++) hidden.Add(v);
                }
            }
            else if (section == "verts" && (char.IsDigit(s[0][0]) || s[0][0] == '-'))
                fit.Add(s.Length < 9 ? (new[] { int.Parse(s[0]), 0, 0 }, new Vector3(1, 0, 0), Vector3.zero)
                    : (new[] { int.Parse(s[0]), int.Parse(s[1]), int.Parse(s[2]) }, new Vector3(F(s[3]), F(s[4]), F(s[5])), new Vector3(F(s[6]), F(s[7]), F(s[8]))));
        }

        var at = new Vtx[fit.Count];
        for (var i = 0; i < at.Length; i++)
        {
            var (v, w, offset) = fit[i];
            var q = raw[v[0]] * w.x + raw[v[1]] * w.y + raw[v[2]] * w.z + Vector3.Scale(offset, scale);
            // 重みが負やとても大きいことがあるので、骨と口の動きは 0〜1 に直して混ぜる
            var k = Vector3.Max(w, Vector3.zero);
            k /= k.x + k.y + k.z;
            Vtx a = points[v[0]], b = points[v[1]], c = points[v[2]];
            at[i] = new() { P = new Vector3(-q.x, q.y, q.z) * 0.1f - Vector3.up * ground, Jaw = a.Jaw * k.x + b.Jaw * k.y + c.Jaw * k.z, Blink = a.Blink * k.x + b.Blink * k.y + c.Blink * k.z, W = Vtx.Blend((a.W, k.x), (b.W, k.y), (c.W, k.z)), Id = i };
        }

        List<Vector2> uvs = [];
        List<(int[] V, int[] T)> faces = [];
        foreach (var line in File.ReadLines(Path.Combine(dir, "mesh.obj")))
        {
            var s = line.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            if (s.Length < 3) continue;
            if (s[0] == "vt") uvs.Add(new(F(s[1]), F(s[2])));
            if (s[0] != "f") continue;
            var (v, t) = (new int[s.Length - 1], new int[s.Length - 1]);
            for (var i = 0; i < v.Length; i++)
            {
                var q = s[i + 1].Split('/');
                (v[i], t[i]) = (int.Parse(q[0]) - 1, q.Length > 1 && q[1] != "" ? int.Parse(q[1]) - 1 : -1);
            }
            faces.Add((v, t));
        }
        foreach (var (v, _) in faces)
            for (var i = 1; i + 1 < v.Length; i++)
            {
                var n = Vector3.Cross(at[v[i + 1]].P - at[v[0]].P, at[v[i]].P - at[v[0]].P);
                at[v[0]].N += n; at[v[i]].N += n; at[v[i + 1]].N += n;
            }
        for (var i = 0; i < at.Length; i++) at[i].N = Surface.Unit(at[i].N, Vector3.up);
        List<Vtx[]> triangles = [];
        foreach (var (v, t) in faces)
            for (var i = 1; i + 1 < v.Length; i++)
                triangles.Add([Corner(v[0], t[0]), Corner(v[i + 1], t[i + 1]), Corner(v[i], t[i])]);
        return new(triangles, hidden);

        Vtx Corner(int v, int t) => at[v] with { Uv = t >= 0 ? uvs[t] : default };
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
}