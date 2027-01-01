# おっさん羊ダービー

中年男性が羊にまたがり、牧場を爆走する3Dレーシングゲームです。未年にちなんで作りました。
干し草をかき込んで加速し、バリカンで前の羊の毛を刈り、頭突きで柵まで吹き飛ばして、1着を目指します。

空・土・草の色と質感は、実際の牧場の写真をもとに作っています。企画は [docs/企画書.md](docs/企画書.md)、細かい決まりは [docs/仕様.md](docs/仕様.md) にあります。

**[ブラウザで遊ぶ](https://hakkadaikon.github.io/SheepDerby/)**（PC は約55MB、スマホは約40MBを最初に読み込みます）／[Windows 版をダウンロード](https://github.com/Hakkadaikon/SheepDerby/releases)

## 遊び方

| 操作 | キーボード | ゲームパッド |
|---|---|---|
| 曲がる | A D / ← → | 左スティック / 十字キー |
| 走る | W / ↑ | A / RT |
| 止まる・後ずさり | S / ↓ | B / LT |
| 跳ねる・ドリフト | Space | RB |
| 頭突き | J / 左Shift | X |
| アイテムを使う | K / E | Y / LB |
| 後ろを見る | L / Q | 右スティック押し込み |
| 一時停止 | Esc | START |

- **ドリフト**: 跳ねて着地する瞬間にハンドルを切っていると始まります。火花が青 → 橙 → 桃と育ってから離すと、段に応じて加速します。
- **頭突き**: 右下の「元気」を使います。横や前の相手を弾き飛ばし、道の干し草も突き破れます。
- **ロケットスタート**: 合図の「1」が消える直前に走り始めます。早すぎると出遅れます。
- **風よけ**: 前の羊の真後ろに付き続けると加速します。
- クローバーは加速、ぬかるみと草地は減速です。羊の群れ、トラクター、転がる大きな干し草には気をつけてください。

| アイテム | 効き目 |
|---|---|
| 干し草 | 食べて一気に加速する |
| バリカン | 前の羊を追いかけて毛を刈る。刈られると、生えるまで遅くなる |
| 干し草ロール | 後ろへ転がして足止めする |
| カウベル | 前の羊をみんな驚かせる |
| 黄金の毛 | しばらく無敵で速い |
| 牧羊犬 | 先頭の羊へまっしぐらに走る |

後ろの順位ほど、逆転できるアイテムが出やすくなります。

### モード

- **グランプリ**: 3コースを続けて走り、合計点で優勝を決めます。
- **1レース**: コース、相手の強さ（5段階）、頭数（2〜4）、周回数（1〜5）を選んで走ります。
- **タイムアタック**: 1人で3周します。いちばん速かった自分の走りが、半透明で一緒に走ります。

### コース

| コース | 特徴 |
|---|---|
| サイロ牧場 | 広くてゆるやか。羊の群れが横切る |
| 穀物うねり街道 | 小麦とトウモロコシの間を抜ける曲がりくねった道。ジャンプ台とトラクター |
| 赤納屋の丘 | 夕方の丘。上り下りと、坂を転がる大きな干し草 |

## 開き方

プログラムから作り直せる物（シーン、人と羊とコースの形、画面の絵、ジェネレーターの DLL）と、音と声は Git に入れていません。最初に1度だけ作ります。

1. Unity で開く**前に**、次の2つを実行する（先に開くと、足りないファイルの設定が Unity に消される。消えたら `git checkout -- Assets` で戻す）

   ```powershell
   powershell -ExecutionPolicy Bypass -File Tools/Generators/build-generators.ps1
   ```

   ```powershell
   powershell -ExecutionPolicy Bypass -File Tools/NuGet/restore-nuget.ps1
   ```

2. 音と声を置く（[効果音](#効果音)、[ボイス](#ボイス)）。無くても、鳴らないだけで遊べる
3. Unity Hub に、このフォルダを追加して Unity 6000.7.1f1 で開く
4. メニューの Tools > おっさん羊ダービー > シーンを再生成 を実行する
5. `Assets/_Project/Scenes/Main.unity` を開いて再生

## テストとビルド

```powershell
bash Tools/test.sh
```

Model と ViewModel のテストを Unity なしで動かします。Unity を使う手順は次のとおりです（Unity Hub を起動しておく）。

| コマンド | すること |
|---|---|
| `powershell -ExecutionPolicy Bypass -File Tools/unity-ci.ps1 -Step test` | Unity の中で同じテストを動かす |
| `… -Step scene` | モデルとシーンを作り直す |
| `… -Step build` | 配布版（IL2CPP）を `Build/SheepDerby` に作る |
| `… -Step build-mono` | 早く作れる確認用を `Build/SheepDerby-Mono` に作る |
| `… -Step build-web` | ブラウザ版を `Build/SheepDerby-Web` に作る。`python Tools/web_serve.py` で、手元のブラウザで試せる |
| `bash Tools/publish-web.sh` | 作ったブラウザ版を GitHub Pages に公開する |
| `… -Step check` | ビルドした exe を自動で操作し、画像と合否を `TestResults/check` に出す |

ブラウザ版は、Windows のフォントの代わりに `WebSource/Fonts` のフォントを使います。画面に新しい漢字を足したら `python Tools/web_font.py` で作り直してください。

スマホは画面に触れて遊びます（横向き）。走るのは自動で、左側を横にすべらせて曲がり、右側のボタンでドリフト・頭突き・アイテムを使います。スマホの GPU は PC 用の絵の圧縮を読めないので、`build-web` は絵だけが違うデータをもう1つ作ります。

ブラウザ版は、結果画面の「共有」から Nostr に投稿できます。NIP-07 に対応した拡張機能（スマホでは対応ブラウザ）が要ります。送り先のリレーは設定画面で変えられます。

## アーキテクチャ（MVVM）

矢印はデータの流れです。ViewModel と View は R3、点線は MessagePipe でつなぎます。

```mermaid
flowchart TB
    CSV[("Balance/*.csv")]
    FILE[("設定と記録")]

    subgraph M["Model（UnityEngine を参照しない）"]
        BAL["BalanceSet<br/>調整表"]
        COURSE["Course<br/>コースの形"]
        SRC["IInputSource<br/>手元 / CPU / 過去の自分 / 将来の通信"]
        RS["RaceSession"]
        SIM["Simulation<br/>毎秒60回の計算"]
        ST["SettingsStore"]
    end

    subgraph VM["ViewModel（UnityEngine を参照しない）"]
        FLOW["AppFlowViewModel<br/>画面の流れ"]
        RV["RaceViewModel<br/>ResultViewModel"]
        SV["SettingsViewModel<br/>RecordViewModel"]
        CUE["CueViewModel<br/>誰がいつ何を話すか"]
    end

    subgraph V["View（Unity）"]
        IN["LocalInput"]
        WORLD["羊・人・牧場の表示"]
        FX["カメラ・エフェクト・音"]
        UI["画面の文字とボタン"]
    end

    CSV --> BAL --> SIM
    COURSE --> SIM
    COURSE --> WORLD
    FILE <--> ST <--> SV
    IN --> SRC --> RS --> SIM
    FLOW -->|"レースを始める"| RS
    SIM -->|"RaceState"| RV
    SIM -->|"RaceState"| WORLD
    SIM -.->|"RaceEvent（当たった、跳ねた）"| FX
    SIM -.-> CUE --> FX
    RV & FLOW & SV --> UI
```

- 層の境界は asmdef で守っています。Model と ViewModel は `noEngineReferences` なので、UnityEngine を使うとコンパイルエラーになります。
- 順位に関わる計算はすべて `Simulation` にあります。View は結果を見せるだけで、当たり判定に Unity の物理を使いません。
- `Simulation` は全員の操作だけから次の状態を決めます。過去の自分は、操作の記録をもう一度計算して走らせています。
- **通信対戦はまだありません。** 相手の操作を届ける `IInputSource` を足せば、計算はそのまま使える作りにしてあります。

```
Assets/_Project/Scripts/Model      レースの計算、コースの形、調整表、CPU、設定の保存
Assets/_Project/Scripts/ViewModel  画面の状態と操作
Assets/_Project/Scripts/View       3D表示、入力、カメラ、音、画面
Assets/_Project/Scripts/Editor     人・羊・コース・画面の絵の生成
Assets/_Project/Tests/EditMode     Model / ViewModel のテスト
Assets/StreamingAssets/Balance     調整表（CSV）
ModelSource                        元の写真と、人体・服・髪の素材
Tools                              テスト、ビルド、ソースジェネレーター、声の生成
```

### 使っているライブラリ

| ライブラリ | 使いどころ |
|---|---|
| [R3](https://github.com/Cysharp/R3) | ViewModel の値と画面をつなぐ |
| [ObservableCollections](https://github.com/Cysharp/ObservableCollections) | 順位表 |
| [MessagePipe](https://github.com/Cysharp/MessagePipe) | レースの出来事を、音・エフェクト・カメラへ配る |
| [MemoryPack](https://github.com/Cysharp/MemoryPack) | 設定と記録の保存、状態の複製 |
| [UniTask](https://github.com/Cysharp/UniTask) | 自動確認の待ち合わせ |
| [ZLogger](https://github.com/Cysharp/ZLogger) / [ZString](https://github.com/Cysharp/ZString) / [ZLinq](https://github.com/Cysharp/ZLinq) | 記録、文字列、集計 |
| [VContainer](https://github.com/hadashiA/VContainer) | 全体の組み立て（`GameLifetimeScope`） |

## 強さの調整

`Assets/StreamingAssets/Balance` の CSV を書き換えます。ビルドした後も `SheepDerby_Data/StreamingAssets/Balance` に CSV のまま置かれ、遊んでいる最中に F5 で読み直せます（タイムアタック中は記録を守るため効きません）。

| ファイル | 中身 |
|---|---|
| `riders.csv` | 乗り手4人の速さ、加速、曲がり、重さ |
| `items.csv` | アイテムの説明と、順位ごとの出やすさ |
| `cpu.csv` | CPU の5段階 |
| `rules.csv` | 速さ、ドリフト、頭突き、アイテムの効き目など |

## 効果音

[効果音ラボ](https://soundeffect-lab.info/) の素材です。素材だけの再配布が禁止されているので、Git には入れていません。
ブラウザで1つずつ保存し、名前を変えずに `Assets/_Project/Resources/Sfx` に置いてください。無い音は鳴らず、起動時に足りない名前を記録に出します。

使っている素材:

`best-step-into1`, `bicycle-bell1`, `building-collapse-little1`, `cancel1`, `cursor8`, `dash-school1`, `decision7`, `firewood-break1`, `futon-dive1`, `gauge-recovery3`, `gong-played1`, `gong-played2`, `grap1`, `hyoushigi1`, `iron-plate2`, `kick-middle1`, `knife-throw1`, `ko1`, `machine-hard-hit2`, `missile1`, `punch-heavy2`, `punch-real-swing1`, `real-down1`, `rubbing-clothes-kick2`, `rubbing-clothes-punch1`, `setup1`, `shakin2`, `shoulder-throw1`, `sprinkle-water1`, `stick-fall1`, `stupid2`, `sword-gesture1`, `sword-gesture2`, `trumpet1`

次の素材は**まだ入っていません**。いまは近い音で代えています。置いてからビルドし直すと、自動で切り替わります。

| 名前 | ページ | 使いどころ | いまの代わり |
|---|---|---|---|
| `sheep-cry1.mp3` | [動物](https://soundeffect-lab.info/sound/animal/) | やられたときと跳んだときの鳴き声 | 合成音声の「めぇ」 |
| `horse-dash1.mp3` | [動物](https://soundeffect-lab.info/sound/animal/) | ひづめの音 | 人の走る音を低くしたもの |
| `dog1.mp3` | [動物](https://soundeffect-lab.info/sound/animal/) | 牧羊犬 | 別の音 |
| `wind1.mp3` | [環境音](https://soundeffect-lab.info/sound/environment/) | 風を切る音 | プログラムで作った風の音 |

BGM はありません。

## ボイス

実況と乗り手4人の声は [Irodori-TTS](https://github.com/Aratako/Irodori-TTS) v5 で作った合成音声です。台本は `Tools/Voice/lines.csv`、声の指定は `voices.csv` にあります。作り方は `Tools/Voice/make-voices.py` の先頭に書いてあります。

## 権利

使っているソフトウェアと素材は [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) にまとめています。ビルドにも同じ物が付きます。
