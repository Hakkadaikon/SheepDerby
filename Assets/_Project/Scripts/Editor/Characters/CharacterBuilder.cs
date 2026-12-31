using System;
using System.Collections.Generic;
using System.IO;
using SheepDerby.Model.Characters;
using SheepDerby.View.Characters;
using UnityEditor;
using UnityEngine;

namespace SheepDerby.Editor.Characters;

/// <summary>MakeHuman の CC0 素材から、乗り手を1人ずつ仕立てる。</summary>
public static class CharacterBuilder
{
    const string Folder = "Characters", Source = "ModelSource/MakeHuman/";
    public const string CatalogPath = AssetUtil.Root + "/" + Folder + "/CharacterCatalog.asset";

    /// <summary>体つきと顔立ち。Face は顔の変形データの名前と強さで、* は左右の両方（l と r）。</summary>
    sealed record Physique(float Muscle, float Weight, float Age, string Brow, params (string Name, float Weight)[] Face);

    /// <summary>並びは Roster と同じ。</summary>
    static readonly Physique[] People =
    [
        // 部長。面長で、目の下がたるんでいる
        new(0.30f, 0.52f, 0.72f, "eyebrow001", ("head__head-rectangular", 0.35f), ("eyes__*-eye-bag-incr", 0.7f), ("eyes__*-eye-corner2-down", 0.5f), ("mouth__mouth-laugh-lines-in", 0.6f), ("mouth__mouth-angles-down", 0.4f), ("neck__neck-double-incr", 0.3f), ("nose__nose-scale-vert-incr", 0.35f), ("stomach__stomach-pregnant-incr", 0.22f)),
        // 牧場主。丸顔で、鼻と頬が大きい
        new(0.50f, 0.85f, 0.88f, "eyebrow012", ("head__head-round", 0.4f), ("nose__nose-volume-incr", 0.6f), ("nose__nose-scale-horiz-incr", 0.5f), ("cheek__*-cheek-volume-incr", 0.5f), ("eyes__*-eye-bag-incr", 0.6f), ("mouth__mouth-laugh-lines-in", 0.8f), ("neck__neck-double-incr", 0.4f), ("ears__*-ear-lobe-incr", 0.8f), ("stomach__stomach-pregnant-incr", 0.32f)),
        // 八百屋。ひたいが広く、目尻が下がる
        new(0.38f, 0.58f, 0.74f, "eyebrow006", ("head__head-diamond", 0.3f), ("eyes__*-eye-corner2-down", 0.7f), ("eyes__*-eye-bag-incr", 0.4f), ("mouth__mouth-angles-up", 0.5f), ("mouth__mouth-dimples-in", 0.5f), ("nose__nose-flaring-incr", 0.5f), ("ears__*-ear-wing-incr", 0.5f), ("stomach__stomach-pregnant-incr", 0.18f)),
        // トラック野郎。大きな四角い顔で、首が短い
        new(0.62f, 0.98f, 0.52f, "eyebrow012", ("head__head-square", 0.5f), ("chin__chin-jaw-drop-incr", 0.3f), ("chin__chin-width-incr", 0.5f), ("neck__neck-double-incr", 0.5f), ("nose__nose-width1-incr", 0.5f), ("nose__nose-volume-incr", 0.35f), ("eyebrows__eyebrows-trans-down", 0.5f), ("stomach__stomach-pregnant-incr", 0.28f)),
    ];

    [MenuItem("Tools/おっさん羊ダービー/キャラクターを再生成")]
    public static CharacterCatalog Build()
    {
        Directory.CreateDirectory($"{AssetUtil.Root}/{Folder}");
        AssetDatabase.Refresh();
        var workshop = new Workshop();
        var catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
        catalog.riders = new RiderBody[Roster.All.Length];
        for (var who = 0; who < catalog.riders.Length; who++) catalog.riders[who] = new Fitting(workshop, who).Finish();
        catalog = AssetUtil.Save(catalog, $"{Folder}/CharacterCatalog.asset");
        AssetDatabase.SaveAssets();
        return catalog;
    }

    static Dictionary<string, float> Targets(Physique who)
    {
        var (muscle, weight, age) = (who.Muscle, who.Weight, who.Age);
        var targets = new Dictionary<string, float> { ["asian-male-young"] = 1 - age, ["asian-male-old"] = age };
        foreach (var (ageName, a) in (ReadOnlySpan<(string, float)>)[("young", 1 - age), ("old", age)])
            foreach (var (muscleName, m) in (ReadOnlySpan<(string, float)>)[("averagemuscle", 1 - muscle), ("maxmuscle", muscle)])
                foreach (var (weightName, w) in (ReadOnlySpan<(string, float)>)[("averageweight", 1 - weight), ("maxweight", weight)])
                    targets[$"universal-male-{ageName}-{muscleName}-{weightName}"] = a * m * w;
        foreach (var (name, amount) in who.Face)
            foreach (var side in name.Contains('*') ? new[] { "l", "r" } : new[] { "" }) targets[name.Replace("*", side)] = amount;
        return targets;
    }

    static Color ToColor(Rgb c) => new Color32(c.R, c.G, c.B, 255);

    /// <summary>全員で使い回す絵と材質。</summary>
    sealed class Workshop
    {
        public readonly Picture Middle = Picture.Load(Source + "skin/middle"), Old = Picture.Load(Source + "skin/old");
        public readonly Texture2D Pores, Weave;
        public readonly Material Eye;

        public Workshop()
        {
            Pores = Paint.Save($"{Folder}/Pores_N.png", Old.Relief(2048, 5.5f), normal: true);
            Weave = AssetUtil.NormalFromHeight($"{Folder}/ClothWeave_N.png", 256, 5, (u, v) => AssetUtil.Tile(u, v, 5, 2) * 0.5f);
            var eye = Picture.Load(Source + "skin/eye");
            const int size = 512;
            var pixels = new Color[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var c = eye.At((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                // 赤みの強い虹彩を、日本人に多い濃い茶色にする
                var iris = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.18f, 0.40f, (c.r - c.b) / Mathf.Max(c.r, 0.05f)));
                var light = Paint.Light(c);
                pixels[i] = Color.Lerp(c * 0.93f, new Color(light * 0.95f, light * 0.62f, light * 0.42f), iris);
            }
            Eye = Plain("Eye", 0.90f, Paint.Save($"{Folder}/Eye.png", pixels));
        }
    }

    static Material Plain(string name, float smoothness, Texture2D map = null, Texture2D bump = null, float bumpScale = 1, bool doubleSided = false, Color? color = null, Vector2? tiling = null)
    {
        var material = AssetUtil.Lit($"{Folder}/{name}", color ?? Color.white, smoothness, map: map, bump: bump, bumpScale: bumpScale, emission: Color.black, doubleSided: doubleSided, tiling: tiling);
        if (smoothness < 0.3f) // 布は映り込みを切る。袖の内側などの裏面が、浅い角度の反射で白く飛ぶのを防ぐ
        {
            material.SetFloat("_EnvironmentReflections", 0);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>毛。clip なら透明な所を切り抜き、そうでなければ薄く重ねる。</summary>
    static Material Hairy(string name, Texture2D map, bool clip)
    {
        var material = Plain(name, 0.32f, map, doubleSided: true);
        if (clip)
        {
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_AlphaToMask", 1);
            material.SetFloat("_Cutoff", 0.42f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        else
        {
            material.SetFloat("_Surface", 1);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>1人分の仕立て。</summary>
    sealed class Fitting
    {
        readonly Workshop shop;
        readonly int who;
        readonly Appearance look;
        readonly Physique body;
        readonly SourceHuman human;
        readonly Tailor tailor;
        readonly List<RiderPart> parts = [];
        readonly HashSet<int> hidden = [];
        /// <summary>前掛けを重ねるために取っておく、着た服。</summary>
        readonly List<Vtx[]> worn = [];
        readonly Color skin, hair;

        public Fitting(Workshop shop, int who)
        {
            (this.shop, this.who, look, body) = (shop, who, Roster.All[who].Rider, People[who]);
            human = SourceHuman.Load(Path.GetFullPath("ModelSource/MPFB2"), Targets(body));
            tailor = new(human);
            (skin, hair) = (ToColor(look.Skin), ToColor(look.HairColor));
        }

        public RiderBody Finish()
        {
            Dress();
            Head();
            Skin();
            Debug.Log($"[SD] {look.Name} height={tailor.Height:F2} " + string.Join(" ", parts.ConvertAll(x => $"{x.name}={x.mesh.vertexCount}")));
            return new() { height = tailor.Height, boneNames = [.. human.BoneNames], boneParents = [.. human.BoneParents], boneHeads = [.. human.BoneHeads], parts = [.. parts] };
        }

        void Add(string name, List<Vtx[]> triangles, Material material, bool inMouth = false)
        {
            var mesh = AssetUtil.Save(Surface.ToMesh(name, [triangles], human.BoneHeads, human.JawHinge), $"{Folder}/{who}{name}.asset");
            parts.Add(new() { name = name, mesh = mesh, material = material, inMouth = inMouth });
        }

        // ---- 服 ----

        /// <summary>染める色を決める。upper は上半身の布か。null なら元の色を残す。</summary>
        delegate Color? Dye(Color original, bool upper);

        void Dress()
        {
            Color top = ToColor(look.TopColor), pants = ToColor(look.PantsColor), shoes = ToColor(look.ShoesColor);
            static float Vivid(Color c) => Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            switch (look.Top)
            {
                case TopStyle.Suit: // ワイシャツとネクタイは元の色のまま
                    Wear("Clothes", "male_elegantsuit01", (c, _) => Paint.Light(c) < 0.24f && Vivid(c) < 0.05f ? top : null, 0.16f);
                    Wear("Shoes", "shoes03", (_, _) => shoes, 0.55f);
                    break;
                case TopStyle.Overalls: // 白い所が下のシャツ
                    Wear("Clothes", "male_worksuit01", (c, _) => Paint.Light(c) > 0.88f && Vivid(c) < 0.06f ? top : c.b > c.r + 0.12f ? pants : null, 0.10f);
                    Wear("Shoes", "shoes01", (_, _) => shoes, 0.30f);
                    break;
                case TopStyle.Sweater:
                    Wear("Clothes", "sweater", (_, _) => top, 0.06f);
                    Wear("Pants", "slacks", (_, _) => pants, 0.10f);
                    Wear("Shoes", "shoes01", (_, _) => shoes, 0.30f);
                    break;
                default: // 胸に文字の入った布なので、上は影だけを使って塗り直す
                    Wear("Clothes", "male_casualsuit06", (_, upper) => upper ? top : pants, 0.10f, plainTop: true);
                    Wear("Shoes", "shoes05", (_, _) => shoes, 0.30f);
                    break;
            }
            if (look.Apron) Add("Apron", tailor.Apron(worn, []), Plain($"{who}Apron", 0.10f, bump: shop.Weave, bumpScale: 0.25f, doubleSided: true, color: ToColor(look.ApronColor)));
        }

        void Wear(string name, string source, Dye dye, float smoothness, bool plainTop = false)
        {
            var garment = human.Wear(Source + source);
            hidden.UnionWith(garment.Hidden.Count > 0 ? garment.Hidden : Covered(garment.Triangles));
            worn.AddRange(garment.Triangles);
            Picture color = Picture.Load(Source + source + "/color"), shade = Picture.Load(Source + source + "/ao"), bump = Picture.Load(Source + source + "/normal");
            const int size = 1024;
            var upper = Upper(garment.Triangles);

            // 染める色ごとに元の布の平均の明るさを測り、それを基準に濃淡だけを移す
            Dictionary<Color, (float Sum, int Count)> mean = [];
            Paint.Each(garment.Triangles, 256, s =>
            {
                var c = color is null ? Color.white : color.At(s.Uv.x, s.Uv.y); // 絵の無い素材は無地
                if (dye(c, upper[s.Triangle]) is not { } to) return;
                var (sum, count) = mean.TryGetValue(to, out var m) ? m : default;
                mean[to] = (sum + Paint.Light(c), count + 1);
            });
            var pixels = Paint.Fill(garment.Triangles, size, Color.gray, s =>
            {
                var c = color is null ? Color.white : color.At(s.Uv.x, s.Uv.y); // 絵の無い素材は無地
                var dark = shade is null ? 1 : Mathf.Lerp(0.45f, 1, Paint.Light(shade.At(s.Uv.x, s.Uv.y)));
                if (dye(c, upper[s.Triangle]) is { } to)
                {
                    var (sum, count) = mean.TryGetValue(to, out var m) ? m : (0.5f, 1);
                    var ratio = Mathf.Clamp(Paint.Light(c) / Mathf.Max(sum / count, 0.02f), 0.35f, 1.7f);
                    if (plainTop && upper[s.Triangle]) ratio = 1;
                    c = to * ratio;
                }
                c *= dark * (0.97f + 0.06f * Paint.Grain(s.Index % size, s.Index / size));
                c.a = 1;
                return c;
            });
            Texture2D relief = null;
            if (bump is not null)
            {
                var normal = new Color[size * size];
                for (var i = 0; i < normal.Length; i++) normal[i] = bump.At((i % size + 0.5f) / size, (i / size + 0.5f) / size);
                relief = Paint.Save($"{Folder}/{who}{name}_N.png", normal, normal: true);
            }
            Add(name, garment.Triangles, Plain($"{who}{name}", smoothness, Paint.Save($"{Folder}/{who}{name}.png", pixels), relief, doubleSided: true));
        }

        /// <summary>つながった布ごとに、上半身の物かどうかを平均の高さで決める。</summary>
        bool[] Upper(List<Vtx[]> triangles)
        {
            Dictionary<int, int> parent = [];
            int Find(int i)
            {
                while (parent.TryGetValue(i, out var p) && p != i) i = p;
                return i;
            }
            foreach (var t in triangles)
                foreach (var v in t)
                {
                    parent.TryAdd(v.Id, v.Id);
                    parent[Find(v.Id)] = Find(t[0].Id);
                }
            Dictionary<int, (float Sum, int Count)> height = [];
            foreach (var t in triangles)
            {
                var root = Find(t[0].Id);
                var (sum, count) = height.TryGetValue(root, out var x) ? x : default;
                height[root] = (sum + t[0].P.y, count + 1);
            }
            return [.. triangles.ConvertAll(t => height[Find(t[0].Id)] is var (sum, count) && sum / count > tailor.Belt)];
        }

        /// <summary>隠す頂点の一覧を持たない服のために、すぐ外側を布が覆っている素体の頂点を探す。</summary>
        HashSet<int> Covered(List<Vtx[]> cloth)
        {
            const float cell = 0.04f;
            Dictionary<int, List<Vtx[]>> rows = [];
            foreach (var t in cloth)
            {
                int low = Mathf.FloorToInt((Mathf.Min(t[0].P.y, Mathf.Min(t[1].P.y, t[2].P.y)) - 0.05f) / cell), high = Mathf.FloorToInt((Mathf.Max(t[0].P.y, Mathf.Max(t[1].P.y, t[2].P.y)) + 0.05f) / cell);
                for (var i = low; i <= high; i++) (rows.TryGetValue(i, out var row) ? row : rows[i] = []).Add(t);
            }
            Dictionary<int, bool> under = [];
            foreach (var t in human.Groups["body"])
                foreach (var v in t)
                    if (!under.ContainsKey(v.Id))
                        under[v.Id] = rows.TryGetValue(Mathf.FloorToInt(v.P.y / cell), out var row) && Surface.Raycast(row, v.P - v.N * 0.012f, v.N, out var hit) && (hit.P - v.P).magnitude < 0.05f;
            // 袖口や裾のすぐ内側は見えるので、縁から面2枚分は残す
            for (var pass = 0; pass < 2; pass++)
            {
                HashSet<int> edge = [];
                foreach (var t in human.Groups["body"])
                    if (!under[t[0].Id] || !under[t[1].Id] || !under[t[2].Id]) foreach (var v in t) edge.Add(v.Id);
                foreach (var i in edge) under[i] = false;
            }
            HashSet<int> result = [];
            foreach (var (id, covered) in under) if (covered) result.Add(id);
            return result;
        }

        // ---- 頭 ----

        void Head()
        {
            var eyes = human.Wear(Source + "high-poly").Triangles;
            eyes.RemoveAll(static t => t[0].Uv is { x: > 0.86f, y: < 0.14f }); // 透明な角膜。色を持たないので使わない
            Add("Eyes", eyes, shop.Eye);
            var lashes = human.Wear(Source + "eyelashes01").Triangles;
            Add("Lashes", lashes, Hairy($"{who}Lashes", Strands("Lashes", "eyelashes01", lashes, 512, new(0.05f, 0.04f, 0.04f), 0), clip: false));
            var brows = human.Wear(Source + body.Brow).Triangles;
            Add("Brows", brows, Hairy($"{who}Brows", Strands("Brows", body.Brow, brows, 512, hair, look.Grey * 0.5f), clip: false));
            Add("Teeth", tailor.Teeth(), Plain("Teeth", 0.5f, color: new(0.86f, 0.82f, 0.72f), doubleSided: true), inMouth: true);
            Add("Tongue", tailor.Tongue(), Plain("Tongue", 0.45f, color: new(0.60f, 0.28f, 0.26f), doubleSided: true), inMouth: true);

            var style = look.Hair switch
            {
                HairStyle.Crop or HairStyle.Horseshoe => "short01", HairStyle.Thin => "short04", _ => null, // 坊主は肌に描く
            };
            if (style is not null)
            {
                var cut = human.Wear(Source + style).Triangles;
                if (look.Hat is not HatStyle.None) cut = Surface.Clip(cut, v => -tailor.UnderHat(v.P));
                if (look.Hair is HairStyle.Horseshoe) cut = Surface.Clip(cut, v => -tailor.Crown(v.P));
                Add("Hair", cut, Hairy($"{who}Hair", Strands("Hair", style, cut, 1024, hair, look.Grey, thin: look.Hair is HairStyle.Thin), clip: true));
            }
            if (look.Mustache)
            {
                var beard = human.Wear(Source + "moustache").Triangles;
                Add("Mustache", beard, Hairy($"{who}Mustache", Strands("Mustache", "moustache", beard, 512, hair, look.Grey), clip: true));
            }
            switch (look.Hat)
            {
                case HatStyle.Straw: Wear("Hat", "fedora01", (_, _) => ToColor(look.HatColor), 0.10f); break;
                case HatStyle.Cap: Wear("Hat", "cap", (_, _) => ToColor(look.HatColor), 0.10f); break;
            }
            if (look.Sunglasses) Add("Sunglasses", tailor.Sunglasses(), Plain("Sunglasses", 0.92f, color: new(0.03f, 0.03f, 0.035f), doubleSided: true));
            if (look.Glasses) Add("Glasses", tailor.Glasses(), Plain("Glasses", 0.80f, color: new(0.10f, 0.09f, 0.08f), doubleSided: true));
            if (look.Headband) Add("Headband", tailor.Headband(), Plain($"{who}Headband", 0.08f, bump: shop.Weave, bumpScale: 0.3f, color: ToColor(look.HeadbandColor), doubleSided: true));
        }

        /// <summary>毛の絵を髪の色に染める。元の明るさの差は残し、明るい筋から白髪にする。</summary>
        Texture2D Strands(string name, string source, List<Vtx[]> triangles, int size, Color tint, float grey, bool thin = false)
        {
            var picture = Picture.Load(Source + source + "/color");
            float sum = 0, count = 0;
            Paint.Each(triangles, 256, s =>
            {
                var c = picture.At(s.Uv.x, s.Uv.y);
                sum += Paint.Light(c) * c.a;
                count += c.a;
            });
            var mean = Mathf.Max(sum / Mathf.Max(count, 1), 0.02f);
            // 縁が別の色でにじまないよう、毛の無い所も髪の色で埋める
            var pixels = Paint.Fill(triangles, size, new(tint.r, tint.g, tint.b, 0), s =>
            {
                var c = picture.At(s.Uv.x, s.Uv.y);
                var light = Paint.Light(c) / mean;
                var streak = Mathf.PerlinNoise(s.Uv.x * 170 + 3, s.Uv.y * 60 + 8);
                var white = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1 - grey, 1.15f - grey, streak * 0.8f + Mathf.Clamp01(light - 0.8f) * 0.4f));
                var to = Color.Lerp(tint, new(0.62f, 0.61f, 0.59f), white * 0.85f) * Mathf.Clamp(Mathf.Pow(light, 0.8f), 0.35f, 1.8f);
                to.a = c.a;
                if (thin) to.a *= 1 - Mathf.Clamp01(Mathf.InverseLerp(-0.006f, 0.028f, tailor.Crown(s.Position))) * (0.25f + 0.55f * Mathf.PerlinNoise(s.Position.x * 420 + 5, s.Position.z * 40));
                return to;
            });
            return Paint.Save($"{Folder}/{who}{name}.png", pixels, alpha: true);
        }

        // ---- 肌 ----

        static readonly Color MouthInside = new(0.30f, 0.09f, 0.09f);

        void Skin()
        {
            var all = human.Groups["body"];
            var seen = all.FindAll(t => !hidden.Contains(t[0].Id) && !hidden.Contains(t[1].Id) && !hidden.Contains(t[2].Id));
            const int size = 2048;
            Color Base(Vector2 uv) => Color.Lerp(shop.Middle.At(uv.x, uv.y), shop.Old.At(uv.x, uv.y), Mathf.InverseLerp(0.35f, 0.85f, body.Age));

            // 顔の平均の色を測り、その人の肌の色へ寄せる
            Vector3 sum = default;
            var count = 0;
            Paint.Each(seen, 256, s =>
            {
                if (tailor.HairMask(s.Position) > -0.01f || s.Position.y < human.JawHinge.y - 0.08f || s.Inside > 0) return;
                var c = Base(s.Uv);
                sum += new Vector3(c.r, c.g, c.b);
                count++;
            });
            sum /= Mathf.Max(count, 1);
            var shift = new Color(skin.r / sum.x, skin.g / sum.y, skin.b / sum.z);

            var shaved = look.Hair switch { HairStyle.Buzz => 0.80f, HairStyle.Thin => 0.40f, HairStyle.Horseshoe => 0.55f, _ => 0.75f };
            var bald = look.Hair is HairStyle.Thin or HairStyle.Horseshoe;
            var root = Color.Lerp(hair, new(0.55f, 0.54f, 0.53f), look.Grey * 0.7f); // 白髪まじりの生え際は明るい
            var pixels = Paint.Fill(seen, size, skin, s =>
            {
                var c = Base(s.Uv) * shift;
                int x = s.Index % size, y = s.Index / size;
                var p = s.Position;
                var grain = Paint.Grain(x, y);
                var soft = (Paint.Grain(x / 2, y / 2) + grain) / 2;

                // 元の絵には刈り上げた頭が描いてあるので、一度肌に戻してから、その人の濃さで生やす
                var scalp = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.026f, -0.004f, tailor.HairMask(p)));
                if (scalp > 0)
                {
                    var bare = skin * (0.95f + 0.06f * Mathf.PerlinNoise(p.x * 45 + 9, p.y * 45 + p.z * 45 + 9));
                    c = Color.Lerp(c, bare, scalp);
                    var amount = shaved * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.006f, 0.012f, tailor.HairMask(p) + (soft - 0.5f) * 0.008f));
                    if (bald) amount *= 1 - 0.92f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.012f, 0.012f, tailor.Crown(p)));
                    c = Color.Lerp(c, root * (0.75f + 0.5f * soft), amount * (0.55f + 0.45f * grain));
                }
                // 無精ひげ。青みのある下地に、毛を1本ずつ点で打つ
                var (lip, jaw) = tailor.Beard(p);
                var beard = Mathf.Max(lip, jaw) * (1 - scalp) * look.Stubble;
                if (beard > 0.01f)
                {
                    c = Color.Lerp(c, new(c.r * 0.72f, c.g * 0.76f, c.b * 0.82f), beard * 0.55f);
                    var dot = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1 - beard * 0.62f, 1.05f - beard * 0.62f, soft * 0.55f + grain * 0.45f + 0.10f));
                    var white = Paint.Grain(x / 2 + 71, y / 2 + 13) < look.Grey;
                    c = Color.Lerp(c, white ? new(0.70f, 0.69f, 0.67f) : hair * 0.8f, dot * 0.72f);
                }
                c = Color.Lerp(c, MouthInside, s.Inside);
                c.a = 1;
                return c;
            });
            Add("Skin", seen, Plain($"{who}Skin", 0.38f, Paint.Save($"{Folder}/{who}Skin.png", pixels), shop.Pores));
        }
    }
}
