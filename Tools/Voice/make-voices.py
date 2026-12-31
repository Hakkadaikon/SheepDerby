#!/usr/bin/env python3
"""台本から、乗り手の声と実況と羊の鳴き声を作る。Irodori-TTS v5 (MIT) を使う。

  python make-voices.py <Irodori-TTS のフォルダ> <作業フォルダ> refs          声の見本を作る
  python make-voices.py <Irodori-TTS のフォルダ> <作業フォルダ> lines [役,…]  台本の候補を作る（済んだ分は飛ばす）
  python make-voices.py <Irodori-TTS のフォルダ> <作業フォルダ> again 名前,… 番号  気に入らない声を、別の乱数で作り直す
  python make-voices.py <Irodori-TTS のフォルダ> <作業フォルダ> pick          候補を1つずつ選び、ゲームの素材にする

できた声は Assets/_Project/Resources/Voice に置く。生成物なので Git には入れない。
"""
import csv, json, pathlib, sys, time
import numpy as np, soundfile as sf

here = pathlib.Path(__file__).resolve().parent
repo, work, mode = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), sys.argv[3]
dest = here.parent.parent / "Assets/_Project/Resources/Voice"
TAKES = 3
PLAIN = ("an", "sh")  # 声の加工をしない役
# 見本の声色より、演技の指定を強く効かせる
ACTING = dict(cfg_scale_speaker=4.0, cfg_scale_style=6.0, cfg_scale_tag=6.0, duration_scale=0.92)
# 怒鳴ると声が高くなるので、仕上げで低くする。遅くなる分は duration_scale で先に詰めておく
LOW = 0.9
# こもり取り。(ここから Hz, ここまで Hz, 100〜1000Hz に対して欲しい強さ dB, 足してよい上限 dB)
CLEAR = [(1000, 2000, -4, 4), (2000, 4000, -7, 9), (4000, 8000, -14, 12), (8000, 16000, -22, 8)]

# 場面 → (演技のタグ, 話し方の説明, 長さの指定)。{0} には役ごとの地声（voices.csv）が入る
STYLE = {
    "select": ("[{0}]", "これから走る羊にまたがり、自信たっぷりに名乗る。", None),
    "start": ("[{0}, confrontational shouting]<forceful>", "レースが始まる瞬間の、気合いに満ちた大声。", None),
    "boost": ("[{0}, exhilarated shouting]<forceful>", "羊が急に加速して、風を切りながら叫ぶ。", None),
    "ram": ("[{0}, aggressive shout]<forceful>", "羊ごと体当たりする瞬間の、短く鋭い掛け声。", None),
    "hit": ("[{0}, triumphant shouting]<forceful>", "相手を弾き飛ばして、得意げに言い放つ。", None),
    "hurt": ("[agonized scream]<forceful>", "羊から転げ落ちそうになって上げる、情けない悲鳴。", None),
    "shear": ("[shocked, dismayed shouting]<forceful>", "自分の羊の毛を刈られて、うろたえて叫ぶ。", None),
    "startle": ("[startled shouting]<forceful>", "大きな音に飛び上がって驚く。", None),
    "overtake": ("[{0}, triumphant shouting]<forceful>", "相手を抜き去りながら、振り返って大声で言う。", None),
    "golden": ("[{0}, ecstatic shouting]<forceful>", "羊が金色に輝き、有頂天になって叫ぶ。", None),
    "jump": ("[{0}, exhilarated shouting]<forceful>", "羊ごと空へ飛び出しながらの叫び。", None),
    "win": ("[{0}, triumphant shouting]<forceful>", "一着でゴールして、牧場じゅうに響かせる勝ち名乗り。", None),
    "lose": ("[{0}, sighing, dejected]", "負けて肩を落とし、しみじみとつぶやく。", None),
}
# 実況。競馬の中継のように
PA = {
    "title": ("[booming, excited announcer shouting]<forceful>", "番組の題名を高らかに叫ぶ。", None),
    "select": ("[bright, polite announcer]", "にこやかに、期待を込めて案内する。", None),
    "ready": ("[tense, hushed sports commentator]", "発走の直前の、息をのむような静かな実況。", None),
    "settings": ("[warm, friendly]", "くつろいで、やさしく話しかける。", None),
    "last": ("[encouraging sports commentator]", "苦笑いしながらも、あたたかく応援する。", None),
}
PA_STYLE = ("[excited sports commentator, shouting]<forceful>", "競馬中継の山場のように、早口で熱く叫ぶ。", None)
SHEEP = {
    "cry": ("[bleating like a sheep, nasal, trembling]", "羊になりきって、鼻にかけて震わせながら長く鳴く。", 1.4),
    "hurt": ("[startled bleating scream like a sheep]<forceful>", "驚いた羊になりきって、短く叫ぶ。", 0.9),
}


def rows(name):
    with open(here / name, encoding="utf-8", newline="") as f:
        return list(csv.reader(f))[1:]


def script():
    """(名前, 役, 読む文, 話し方, 長さ)"""
    seen, manner = {}, {r[0]: (r[3], r[4]) for r in rows("voices.csv")}
    for who, scene, text, act in rows("lines.csv"):
        n = seen[who, scene] = seen.get((who, scene), 0) + 1
        tag, style, seconds = PA.get(scene, PA_STYLE) if who == "an" else SHEEP[scene] if who == "sh" else STYLE[scene]
        tag = f"[{act}]" if act else tag.format(manner[who][0])
        yield f"{who}-{scene}-{n}", who, tag + text + ("</forceful>" if "<forceful>" in tag else ""), manner[who][1] + style, seconds


def loudest(x, rate):
    n = rate // 20
    return max(np.sqrt(np.mean(x[i:i + n] ** 2)) for i in range(0, max(1, len(x) - n), n // 2)) + 1e-9


def mouth(x, rate):
    """口の開きを1秒30個、A(閉じる)〜Z(いっぱい) の文字で並べる。VoiceClip.Open が引く表。"""
    n, wide = rate // 30, rate // 40
    level = np.array([np.sqrt(np.mean(x[max(0, i - wide):i + wide] ** 2)) for i in range(n // 2, len(x), n)])
    level = np.clip(level / (np.percentile(level, 92) + 1e-9), 0, 1) ** 0.8
    level[level < 0.12] = 0  # 息や余韻では開けない
    return "".join(chr(65 + int(round(v * 25))) for v in level)


def pitch(x, rate):
    import torch, torchaudio
    return float(np.median(torchaudio.functional.detect_pitch_frequency(torch.tensor(x[None], dtype=torch.float32), rate, freq_low=60, freq_high=700).numpy()))


def deepen(x, low):
    """声を低く、体を大きく聞かせる。low=0.85 なら高さも響きも 0.85 倍になり、そのぶん長くなる。"""
    from fractions import Fraction
    from scipy.signal import resample_poly
    q = Fraction(low).limit_denominator(50)
    return x if q == 1 else np.clip(resample_poly(x, q.denominator, q.numerator), -1, 1)


def clear(x, rate, up):
    """声のこもりを取る。高さはそのまま、響き（声道の山）だけを up 倍へ戻し、言葉の輪郭になる高い音を補う。"""
    from scipy.signal import istft, stft
    n = 2048
    f, _, z = stft(x, rate, nperseg=n, noverlap=n * 3 // 4)
    level = np.log(np.abs(z) + 1e-7)
    # 声の高さの縞（倍音）をならして、響きの山だけにする
    q = np.fft.irfft(level, axis=0)
    q[80:-80] = 0
    shape = np.fft.rfft(q, axis=0).real
    at = np.arange(len(f)) / up
    lo = at.astype(int)
    hi = np.minimum(lo + 1, len(f) - 1)
    moved = shape[lo] + (shape[hi] - shape[lo]) * (at - lo)[:, None]
    z = z * np.exp(np.clip(moved - shape, -2.3, 2.3))
    power = (np.abs(z[:, np.abs(z).sum(0) > np.abs(z).sum(0).max() * 0.1]) ** 2).mean(1)
    band = lambda a, b: 10 * np.log10(power[(f >= a) & (f < b)].sum() + 1e-12)
    body = band(100, 1000)
    lift = [np.clip(want - (band(a, b) - body), 0, most) for a, b, want, most in CLEAR]
    gain = np.interp(np.log2(f + 1), np.log2([900, *[(a * b) ** 0.5 for a, b, *_ in CLEAR]]), [0, *lift])
    gain[f < 70] = -24
    _, y = istft(z * 10 ** (gain / 20)[:, None], rate, nperseg=n, noverlap=n * 3 // 4)
    return y[:len(x)]


def runtime():
    sys.path.insert(0, str(repo))
    from irodori_tts import inference_runtime as m
    m.rt = m.InferenceRuntime.from_key(m.RuntimeKey(checkpoint=str(m.download_hf_checkpoint("Aratako/Irodori-TTS-v5-Small")), model_device="cuda", codec_device="cuda", model_precision="bf16"))
    return m


work.mkdir(parents=True, exist_ok=True)
if mode == "refs":
    m = runtime()
    only = sys.argv[4].split(",") if len(sys.argv) > 4 else None
    for who, name, voice, _, _, low, text in rows("voices.csv"):
        if only and who not in only: continue
        r = m.rt.synthesize(m.SamplingRequest(text=text, voice_caption=voice, num_candidates=8, seed=31))
        for i, x in enumerate(r.audios):
            p = work / f"ref-{who}-{i + 1}.wav"
            m.save_wav(p, x, r.sample_rate)
            d, rate = sf.read(p)
            d = deepen(d, float(low))
            sf.write(p, d, rate)
            print(p.name, name, f"{len(d) / rate:.1f}秒 高さ{pitch(d, rate):.0f}Hz", flush=True)
elif mode in ("lines", "again"):
    only = sys.argv[4].split(",") if len(sys.argv) > 4 else None
    seed = int(sys.argv[5]) if mode == "again" else 21
    refs = json.loads((here / "refs.json").read_text(encoding="utf-8"))
    m, todo = runtime(), [x for x in script() if x[0] in only] if mode == "again" else [x for x in script() if (not only or x[1] in only) and not (work / f"{x[0]}@{TAKES}.wav").exists()]
    print("残り", len(todo), flush=True)
    todo.sort(key=lambda x: (x[1] in PLAIN, len(x[2])))  # 長さの近い物をまとめると速い。演技の強さが違う物は混ぜられない
    SIZE = 4
    start = time.time()
    cast = sum(x[1] not in PLAIN for x in todo)
    for at in [*range(0, cast, SIZE), *range(cast, len(todo), SIZE)]:
        part = todo[at:min(at + SIZE, cast if at < cast else len(todo))]
        rs = m.rt.synthesize_batch([m.SamplingRequest(text=t, style_caption=s, ref_wav=str(work / f"ref-{who}-{refs[who]}.wav"), seconds=sec, num_candidates=TAKES, seed=seed, **({} if who in PLAIN else ACTING)) for _, who, t, s, sec in part])
        for (name, *_), r in zip(part, rs):
            for i, x in enumerate(r.audios): m.save_wav(work / f"{name}@{i + 1}.wav", x, r.sample_rate)
        if at // SIZE % 5 == 0: print(at + len(part), "/", len(todo), f"{time.time() - start:.0f}秒", flush=True)
    print("DONE", flush=True)
elif mode == "pick":
    # scores.json は {"名前@番号": 聞き取れた度合い 0〜1}。無ければ音の形だけで選ぶ
    p = work / "scores.json"
    scores = json.loads(p.read_text(encoding="utf-8-sig")) if p.exists() else {}
    dest.mkdir(parents=True, exist_ok=True)
    names, weak, mouths = set(), [], []
    low = {r[0]: float(r[5]) for r in rows("voices.csv")}
    for name, who, text, *_ in script():
        best = None
        for i in range(1, TAKES + 1):
            x, rate = sf.read(work / f"{name}@{i}.wav")
            burst = np.sum(np.abs(x) > 0.999) > 3
            if who not in PLAIN: x = deepen(x, LOW)
            x = clear(x, rate, 1 / LOW / low[who] ** 0.5 if who not in PLAIN else 1)
            x *= min(1, 0.95 / np.abs(x).max())
            top, tail = loudest(x, rate), loudest(x[-rate // 50:], rate)
            cut = 20 * np.log10(tail / top) > -20  # 言い終わる前に切れている
            clip = burst
            s = scores.get(f"{name}@{i}", 0) - cut * 0.6 - clip * 0.3
            if best is None or s > best[0]: best = (s, i, x, rate, top, cut)
        s, i, x, rate, top, cut = best
        if cut or s < 0: weak.append((name, text, round(float(s), 2)))
        on = np.where(np.abs(x) > np.abs(x).max() * 0.02)[0]
        x = x[max(0, on[0] - rate // 100):on[-1] + rate // 25]
        fade = min(len(x), rate // 50)
        x[-fade:] *= np.linspace(1, 0, fade)
        x = x * min(0.24 / top, 0.95 / np.abs(x).max())
        with sf.SoundFile(dest / f"{name}.ogg", "w", rate, 1, format="OGG", subtype="VORBIS") as f:
            for at in range(0, len(x), 4096): f.write(x[at:at + 4096])  # 一度に長く書くと落ちる
        mouths.append(f"{name} {mouth(x, rate)}")
        names.add(name + ".ogg")
    (dest / "mouth.txt").write_text("\n".join(mouths) + "\n", encoding="utf-8", newline="\n")
    for f in dest.glob("*.ogg"):
        if f.name not in names: f.unlink()  # 台本から消えたセリフ
    print(len(names), "個を置きました。気になる物:", *weak, sep="\n")
