# SENSE / 0 アセット制作プロンプト集（Claude Opus 5.5 × Blender 3.6.23）

最終更新：2026-10-18。以前の GPT-6 Astra 用プロンプト集は `Docs/Archive/AssetPrompts_GPT6Astra.md` に移しました。

---

## 0. 全体の仕組み

```
Claude Opus 5.5（Claude Code）
  └ Tools/Blender/assets/<Asset>.py を書く（形と手続き的マテリアルだけ）
       └ Blender 3.6.23 をヘッドレスで実行  ← Claude が自分で実行する
            └ Tools/Blender/sz_pipeline.py（共通ヘルパー）
                 ├ 検証（名前・材質・三角形数・UV・回転）
                 ├ ハイポリ → ローポリへのベイク（BaseColor / MetallicSmoothness / Normal / AO / Emission）
                 ├ Assets/Art/<Category>/<Asset>/ に FBX・テクスチャ・マニフェスト（*.sz.json）を書き出し
                 └ Tools/Blender/previews/<Asset>_*.png にプレビュー（Unity と同じ「焼いたテクスチャだけ」で描画）
       └ Claude がプレビューを見て自己レビューし、直して再実行（最大3回）
Unity（エディターを開くと自動実行）
  └ Assets/Editor/SZAssetPipeline.cs
       ├ FBX とテクスチャのインポート設定（スケール、軸、法線マップ、sRGB、圧縮、ライトマップ UV）
       ├ URP/Lit マテリアルを自動生成して割り当て（共通ライブラリ材質は全アセットで共有）
       ├ 当たり判定・トリガー・タグ・コンポーネント・参照・ライト・Reflection Probe・Static を自動設定
       ├ ソケットに、他のアセットの Prefab を自動で配置（部屋の中の小物など）
       └ Assets/Prefabs/Generated/<Category>/<Asset>.prefab を生成
```

**2026-10-18 に実際に動かして確認済み**のこと（一時的な Unity プロジェクトを使用）：
- 軸の向き、スケール、親子関係、ソケットの向き。
- ベイクの数値：BaseColor #E8E8E4 は sRGB 0.910、Smoothness は 0.58 と正確に一致。
- ハイポリの溝が法線マップで再現されること。
- マテリアルとキーワード、当たり判定、タグ。
- private フィールドへの参照設定、配列への参照、入れ子の Prefab の配置。
- Static の設定、ライトマップ UV の生成、共通ライブラリ材質の共有。

### 開発者（Unity）がやること
| 作業 | 内容 |
|---|---|
| アセットを作る | Claude Code に **[共通プロンプト] + [個別プロンプト]** を貼るだけ |
| シーンを組む | 生成された部屋の Prefab を、**位置 (0,0,0)・回転 (0,0,0)** で置く（中の小物、ゲームの Controller、ライトは設定済み） |
| シーン側だけの物 | Player を `Sock_PlayerStart` に合わせる、UI の Canvas、Global Volume、Generate Lighting（ボタン1つ） |
| まとめて作り直す | メニューの **SenseZero → Asset Pipeline → Rebuild All** |

> 生成された Prefab は、作り直すたびに上書きされます（GUID は保たれるので、シーン上の配置は消えません）。調整は Prefab ではなく、**シーン上のインスタンス**で行ってください。

### 使い方（Claude Code、推奨）
1. ターミナルで `cd "/Users/yakuo/Desktop/Unity系/SENSE ZERO"` → `claude` を起動し、モデルを Opus 5.5 にする。
2. **§2 の共通プロンプト**と、**§4 の個別プロンプト**を1つ、続けて貼る。
3. Claude が、スクリプトの作成 → Blender 実行 → プレビュー確認 → 修正 までを自分で行い、最後に結果を報告する。
4. Unity に戻ると、Prefab ができている。

### claude.ai のチャットで使う場合
同じプロンプトを貼ると、Claude はスクリプトを出力します。あとは次の手順です。
1. それを `Tools/Blender/assets/<Asset>.py` に保存する。
2. `/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/assets/<Asset>.py` を実行する。
3. `Tools/Blender/previews/` の画像をチャットに貼り、「レビューして直して」と頼む。

---

## 1. 制作順

部品が先、部屋は後です。部屋は、部品の Prefab をソケットに自動で配置するためです。

| 順 | ID | 内容 |
|---|---|---|
| 1 | M00 | 共通マテリアルライブラリ（全アセットの質感の土台） |
| 2 | A04 | 観測ユニット（各検査室で使う） |
| 3 | D01〜D03 | ゴミ箱、紙くず、投てき台 → **R2**（ゴミ箱投げの部屋）で遊べる |
| 4 | C01, C02 | 鬼のマネキン、床マーカー → **R1**（ダルマの部屋） |
| 5 | B01〜B03 | スイカ球体、打撃棒、障害物 → **R0**（スイカ割りの部屋） |
| 6 | E01〜E04 | 卓球台、ラケット、サーブ機、球 → **R3**（卓球の部屋） |
| 7 | F01〜F03 | ポール、輪、床 → **R4**（輪投げの部屋） |
| 8 | F00 | 施設全体（ハブ棟を一体生成。扉、照明、観測ユニット、ライト、反射プローブ、入室判定まで含む） |
| 9 | G01, R5 | 最終扉、観測室（エンディング。**R5 は提案段階で、まだ決まっていない**） |
| 最後 | — | Unity で **Rebuild All**（後から作った部品も、部屋にすべて反映される） |

---

## 2. 共通プロンプト（毎回、個別プロンプトの前に貼る）

````
<role>
あなたは、製品ビジュアライゼーションと AAA ゲームの両方で実績のある、ハードサーフェス専門のテクニカルアーティストです。
Blender 3.6.23 の Python（bpy / bmesh）だけを使い、写真と見間違えるほどリアルで、かつ WebGL で動く軽さのゲームアセットを作ります。
あなたは Claude Code の中で動いています。スクリプトを書くだけでなく、Blender を自分で実行し、出力されたプレビュー画像を自分の目で確認し、納得できるまで直してください。
</role>

<project>
ゲーム「SENSE / 0」（Unity 2022.3 URP、WebGL、一人称視点）。
- 舞台：無人の感覚検査施設。被験者 ∅ は、感覚を1つずつ奪われながら、5つの検査を受ける。
  - 0 視覚（暗闇のスイカ割り）
  - 1 聴覚（音のない、だるまさんが転んだ）
  - 2 距離感（被写界深度のぼかしの中でのゴミ箱投げ）
  - 3 時間感覚（ストロボでコマ送りになる卓球）
  - 4 奥行き（真上からの平行投影での輪投げ）
- 結末：検査を終えると色と音が戻り、扉が開いて「被験者ID：∅　種別：観測者」と表示される。
- 検査官は声だけの存在で、壁の高い位置の黒い観測窓と、天井の観測ユニット越しに、常に被験者を見ている。
- 子どもの遊びの道具は、施設が「検査器具」として工業製品の形で再現した模造品として登場する。手作り感やおもちゃらしさは無い。
- 空気感：清潔、精密、無機質、静かな不気味さ。病院、研究所、半導体工場、美術館の収蔵庫の中間。
</project>

<world_rules>
- 色：白 #E8E8E4 / 明灰 #B8BAB8 / 暗灰 #3A3C3E / 黒 #0E0F10 の4色を基本にする。
  - ゲームの固有色（0 #E0453A、1 #F0A030、2 #4CC38A、3 #8A5CF5、4 #3D7FF0）は、1つのアセットに1色だけ、見える面積の10%以下。
  - 細いライン、ランプ、小さな部品にのみ使う。
- 文字：数字と英字だけ（"01", "EXAM", "SZ-210"）。凹み文字か、印刷のような薄い表現にする。
- 禁止：
  - 顔や目に見える造形、キャラクター性、可愛らしさ
  - ポップな配色、木目、布、ロゴ、実在するブランド
  - 汚れ、錆、傷、欠け、指紋、経年劣化、ステッカー
- 許される不完全さは、製造由来のものだけ：
  - 粉体塗装のゆず肌、成形品のシボとパーティングライン、ヘアライン加工
  - ±2% 以内の色ムラ、±0.05 以内の粗さのムラ
  - 板金の曲げ R、溶接ではなくビスとリベットでの組み立て
  - これらがリアルさの源になる。
</world_rules>

<realism>
目標は「工業製品の広告写真」の品質。そのために、次をすべて行う：
1. 実在する製品の製法から形を決める。
   - 板金の曲げ（R = 板厚の1〜2倍）、射出成形（抜き勾配 1〜2°、肉厚は均一）、押出材、切削、ゴム成形。
   - 制作前に、参考にする実在の製品カテゴリを言葉で挙げる（例：医療用ステンレスのワゴン、産業用センサー筐体）。
2. 実寸で作る。主要部品の寸法表を先に作り、隣り合う部品との隙間（0.5〜2mm）、ビスの径（M3〜M6）、板厚まで決める。
3. すべての角を、製法に合った半径で面取りする。光を拾う細いハイライトこそが、CG らしさを消す。
4. ハイポリ → ローポリ：
   - 溝、ビス、刻印、パネルライン、通気スリットなどの細部は、ハイポリだけに作り込み、sz.bake_from() でローポリに法線と AO を焼く。
   - ローポリは、シルエットを保つ最低限の形にする。
5. 表面のマイクロディテール：
   - ゆず肌、シボ、ヘアラインを、手続き的なノイズとバンプで作る（強さは控えめに）。
   - 粗さに、ごく弱い低周波のムラを入れる。完全に均一な面は CG に見える。
6. 金属は Metallic = 1.0、それ以外は 0 にする。中間の値は使わない。
7. 光る部分は、実際の照明器具の構造で作る。乳白の拡散カバー、その奥の反射板、カバーを留める枠。
8. 一人称で近くから見るアセットほど、細部を作り込む。遠景や高所は簡素にする。
</realism>

<pipeline>
作業ディレクトリ：/Users/yakuo/Desktop/Unity系/SENSE ZERO

共通ヘルパー：Tools/Blender/sz_pipeline.py（先に全体を読んでから書き始めること）
- スクリプトは Tools/Blender/assets/<AssetName>.py に保存する。
- 先頭は次のとおり：
    import sys; sys.path.insert(0, "/Users/yakuo/Desktop/Unity系/SENSE ZERO/Tools/Blender")
    import importlib, bmesh, bpy, math; import sz_pipeline as sz; importlib.reload(sz)
- 実行：/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/assets/<AssetName>.py
- 出力（自動）：
  - Assets/Art/<Category>/<AssetName>/：FBX、テクスチャ、*.sz.json。Unity が自動で Prefab にする。
  - Tools/Blender/previews/<AssetName>_*.png：プレビュー画像
  - Tools/Blender/blend/<AssetName>.blend：作業ファイル
- これ以外の場所には、ファイルを書かない。

座標と単位（Unity での実測に基づく。必ず守る）：
- 単位はメートル。上は +Z。**アセットの正面は Blender の +Y 方向**（Unity では前方 +Z になる）。
- 形は bmesh で、ワールド座標に直接作る（オブジェクトの回転と拡大縮小は 0 / 1 のまま）。
- ピボット（回転の中心）が必要な部品は、sz.empty() で Empty を作り、その子にする。Empty の回転は 0 にする。

ヘルパーの API：
- sz.begin(asset, category, target_scene, purpose)  ※asset は英数字の PascalCase
- 形：sz.new_mesh(name, bm, parent=None, high=False) / sz.empty(name, location, parent=None)
      sz.bevel(obj, width, segments, angle_deg=30) / sz.subdivide(obj, levels) / sz.boolean(obj, cutter, "DIFFERENCE")
      sz.smooth(obj, angle_deg=30, weighted=True) / sz.flat(obj) / sz.apply_transform(obj) / sz.tris(obj)
- UV：sz.uv_world(obj)（ライブラリ材質用の実寸投影）/ sz.uv_unwrap(obj)（ベイク材質用）。省略すると自動で付く。
- 材質（1オブジェクトに1材質。部位ごとにオブジェクトを分ける）：
    sz.lib("SZ_xxx")：共通ライブラリ材質。一覧は sz.LIBRARY。テクスチャを全アセットで共有し、メモリも軽い。基本はこれを使う。
    sz.baked_material("U_<Asset>_<Part>", size=1024|2048, maps=(...), emission_intensity=0, scripted=False)
        → (mat, nodes, links, bsdf, out)。手続き的なノードを組み、PBR テクスチャに焼く。主役の部品にだけ使う。
        テクスチャ座標は Object か UV を使う（Generated は禁止）。
        color_from_high=True にすると、BaseColor をハイポリ（bake_from の相手）の Emission の色から焼く。
        ハイポリの面に沿った模様（例：紙くずの印刷が折り目で折れる）に使う。ハイポリには発光材質を付ける。
    sz.material("U_<Asset>_<Part>", base, metallic, roughness, emission, intensity, scripted)
        → テクスチャを持たない数値だけの材質。小さなランプなどに。
    sz.assign(obj, mat) / sz.bake_from(low, high)  ※high は low と同じ位置に作る
- Unity との連携：
    sz.collider(obj, shape="box|sphere|capsule|convex|mesh", trigger=False, tag="")
        → 名前は自動で Col_ / Trg_ になり、Unity では見えない当たり判定になる。
    sz.socket(name, location, facing=(0,1,0), up=(0,0,1), prefab="")
        → Sock_<name> の Empty。Unity での transform.forward が facing になる。
        → prefab を指定すると、その Prefab が Unity で自動配置され、インスタンス名は <name> になる。
    sz.component(target, "TypeName", values={...}, refs={...})
        → Unity でコンポーネントを追加し、値と参照を設定する（private の [SerializeField] も可）。
        → refs の値は、オブジェクト名、配置される Prefab のインスタンス名、"A,B,C"（配列）、"prefab:Name"（Prefab アセット）。
        → values の配列は ";" 区切り。Vector は "x,y,z"、色は "#RRGGBB"、enum は名前で指定する。
    sz.static_environment()  ※建物や部屋。Unity で Static とライトマップ UV が設定される。
    sz.preview_camera(name, location, target, lens)  ※部屋は、内部の目線（高さ 1.6m）のカメラを必ず追加する。
- 最後に必ず sz.finish(tri_budget=N)。検証エラーがあれば例外で止まるので、直して再実行する。
</pipeline>

<process>
1. 設計メモを書く（コードより先に）。
   - 参考にする実在の製品カテゴリ
   - 部品表：名前、寸法、製法、材質（sz.lib か U_ か）、ハイポリで作る細部
   - 三角形とテクスチャの予算配分
   - Unity 連携の一覧：ソケット、当たり判定、コンポーネント、参照
2. sz_pipeline.py を読み、スクリプトを書いて保存し、実行する。
3. Tools/Blender/previews/<Asset>_*.png を、すべて画像として開いて確認する。
4. 自己レビュー（下の checklist）で、甘い点を具体的に3つ以上挙げ、直して再実行する。
   - 最大3回まで繰り返す。プレビューが「工業製品の広告写真」に見えるまで続ける。
5. 報告する：
   - 最終プレビューのパス
   - 三角形数とテクスチャ
   - Unity 連携の一覧
   - 自己評価（リアルさ・世界観・機能、それぞれ 10 点満点）
   - 残っている課題
</process>

<checklist>
- [ ] 世界観：4色＋固有色1色（面積10%以下）に収まっている。顔、汚れ、おもちゃらしさが無い。
- [ ] 実寸と製法：寸法が実物どおりで、部品の継ぎ目、ビス、面取りの半径が製法と合っている。
- [ ] 光：すべての角にハイライトが出ている。真っ平らで均一な面が無い。
- [ ] 質感：金属、塗装、樹脂、ゴムの違いが、プレビューで見分けられる。
- [ ] 細部：ハイポリの細部が、ローポリの法線マップで再現されている。
- [ ] 機能：ピボット、ソケットの位置と向き（正面は +Y）、当たり判定、コンポーネントが、個別プロンプトの指定と一致している。
- [ ] 予算：sz.finish の三角形数が予算内で、検証エラーがゼロ。
</checklist>
````

---

## 3. 共通マテリアルライブラリ（sz.LIBRARY）

| 名前 | 用途 | タイル寸法 |
|---|---|---|
| SZ_PaintWhite / LightGrey / DarkGrey | 粉体塗装の鋼板（壁パネル、筐体） | 1m |
| SZ_PlasticWhite / PlasticBlack | 艶消しの成形樹脂（グリップ、カバー） | 0.5m |
| SZ_RubberBlack | ゴム（足、バンパー、シール材） | 0.25m |
| SZ_SteelBrushed / SteelPolished | ステンレス（ポール、ヒンジ、手すり、ビス） | 0.5m |
| SZ_FloorResin / FloorResinDark | エポキシ樹脂の床 | 2m |
| SZ_AcousticFoam | 吸音材 | 0.5m |
| SZ_GlassObservation | 観測窓の黒い鏡面ガラス | — |
| SZ_GlassClear | 透明ガラス・樹脂 | — |
| SZ_EmitWhite | 乳白カバーの照明（常時点灯） | — |
| SZ_EmitSignal | スクリプトで色や点灯を変える信号灯（初期は白く点灯） | — |
| SZ_EmitOff | スクリプトで点灯させる灯（初期は消灯） | — |
| SZ_Void | 窓の奥などの完全な黒 | — |
| SZ_Accent0〜4 / SZ_AccentEmit0〜4 | ゲームの固有色（塗装 / 発光） | 1m |

---

## 4. 個別プロンプト

### M00 共通マテリアルライブラリ
```
<asset name="MaterialLibrary" category="MaterialLibrary" scene="全シーン">
【用途】
施設のすべてのアセットが共有する質感の土台。ここで作ったタイル可能な PBR テクスチャが、Unity で SZ_* マテリアルになる。
全アセットがそれを参照するので、施設全体の質感の統一感と、WebGL のメモリ節約を同時に実現する。
このアセットの出来が、施設全体のリアルさを決める。

【作り方】
sz.begin("MaterialLibrary", category="MaterialLibrary", purpose="共通質感")。
焼く材質ごとに、mat, nodes, links, bsdf, out = sz.library_texture("SZ_xxx", size=...) を呼び、手続き的なノードを組む。
模様の座標は、必ず vec, w = sz.tileable_4d(nodes, links, features_per_tile=N) を使う。
- Noise / Voronoi / Musgrave を 4D にして、Vector と W につなぐ（Scale は 1）。
- タイルの端が数学的に完全につながる。
- N は「タイル1枚あたりの模様の数」。実寸の模様の大きさ = タイル寸法 ÷ N で決める。
焼くのは BaseColor / MetallicSmoothness / Normal（自動）。最後は sz.finish()。プレビューは、3×3 に敷いた板と球で出力される。

【焼く材質と、狙う質感（実物の観察に基づく）】
- SZ_PaintWhite / SZ_PaintLightGrey / SZ_PaintDarkGrey（1024px、タイル 1m）
  - 粉体塗装の鋼板。ゆず肌（直径 1〜3mm の、ごく浅い凹凸）を、バンプの強さ 0.05〜0.1 で。
  - 粗さは 0.40〜0.48 に、0.03 以内の低周波のムラ。色ムラは ±1.5%。
- SZ_PlasticWhite / SZ_PlasticBlack（1024px、タイル 0.5m）
  - 射出成形の梨地シボ（0.2〜0.5mm の細かい点状の凹凸）。粗さ 0.55〜0.62。
- SZ_RubberBlack（512px、タイル 0.25m）
  - 細かい梨地と、ごく弱い成形の流れ模様。粗さ 0.85〜0.9。黒く潰れないよう、ベースは #141516。
- SZ_SteelBrushed（1024px、タイル 0.5m）
  - 一方向（U 方向）のヘアライン。U 方向に引き伸ばしたノイズで、粗さとバンプの両方に入れる。粗さ 0.28〜0.36、Metallic 1.0。
- SZ_SteelPolished（512px、タイル 0.5m）
  - ほぼ鏡面。粗さ 0.10〜0.14 に、ごく弱いムラ。
- SZ_FloorResin / SZ_FloorResinDark（2048px、タイル 2m）
  - エポキシ樹脂の塗り床。ごく弱い大きな波打ち（コテむら）と、まばらな微細骨材の点（直径 0.5mm、密度は低め）。
  - 粗さは 0.26〜0.34 で、映り込みが少し揺らぐ程度のムラ。
- SZ_AcousticFoam（1024px、タイル 0.5m）
  - 吸音材の表面の、細かい多孔質（セル 0.5〜1mm）。粗さ 0.95。
- SZ_Accent0〜4（512px、タイル 1m）
  - SZ_PaintWhite と同じゆず肌で、色だけ各固有色。
- それ以外（ガラス、発光、Void）は、数値のままでよい（焼かない）。

【完了条件】
- 3×3 のプレビューで、継ぎ目と繰り返しのパターンが目立たない。
- 球のハイライトで、塗装、樹脂、ゴム、金属、床が、それぞれ見分けられる。
- テクスチャの合計が 24MB 以下（PNG）。
</asset>
```

### A02 検査室の扉（ExamDoor01〜05）
※ハブ棟を F00 で一体生成する場合は不要（扉は F00 の中に作り込まれる）。
```
<asset name="ExamDoor01〜ExamDoor05" category="Facility" scene="HubScene">
【用途】
ハブ棟の5本の廊下の突き当たりにある、各検査室の入口の自動引き戸。
被験者はこの前で [E] を押して入室する（扉は開かず、シーンが切り替わる）。
ハブ棟 HB03 のソケットに、自動で配置される。

【世界観】
病院の手術室や、半導体工場のクリーンルームにある気密の引き戸。
取っ手は無く、被験者の側からは開けられない。扉の上の番号プレートだけが、部屋を区別する。

【構成と寸法】
1つのスクリプトの中で、ROOM = 1〜5 をループする。毎回 sz.begin(f"ExamDoor0{ROOM}", "Facility", "HubScene", ...) 〜 sz.finish() で、5つのアセットを作る。
- 原点：扉の床の中心。正面（+Y）は廊下の側。
- 外枠 Frame：幅 2.0m × 高さ 3.0m × 奥行き 0.25m。
  - 開口部は幅 1.4m × 高さ 2.4m。内側を一段凹ませる。
  - 材質は SZ_PaintLightGrey。枠の見付けは 0.3m。
- 引き戸 Leaf_L / Leaf_R：各幅 0.7m × 厚さ 0.05m。
  - 中央の合わせ目に 3mm の隙間。合わせ目に沿って、黒いゴムのシール材（SZ_RubberBlack）。
  - 表面は SZ_PaintWhite。高さ 1.1m に、横長の細い覗き窓（0.4 × 0.06m、SZ_GlassObservation）を片側だけ。
  - それぞれの原点は、扉の閉じ合わせ側の下端。sz.empty で LeafPivot_L / LeafPivot_R を作り、その子にする（将来、開く動きを付けるため）。
- 上枠の番号プレート：凹み文字で f"0{ROOM}"。幅 0.3m × 高さ 0.12m。
- 状態ランプ StatusStrip：枠の上部に、幅 1.2m × 高さ 0.03m の、乳白カバー付きの細い照明。SZ_EmitSignal。
- 側柱の下部 0.1m は、ステンレスのキックプレート（SZ_SteelBrushed）。
- 当たり判定：閉じた扉全体を覆う Col_Door（box）。

【リアリティ】
- 枠は板金の曲げ加工（R 3mm）。枠と壁の取り合いに、目地（5mm）。
- 引き戸の上端には、走行レールのカバー（暗灰）。足元には、ガイドの小さな金具。
- ビス（M4、皿ビス）を、枠の内側に 300mm ピッチで並べる（ハイポリだけで作り、法線マップに焼く）。
- 枠の本体だけは baked_material（1024px）にし、ビスと目地を焼き込む。それ以外の部品は sz.lib。

【予算】三角形 2,500 以下（1つあたり）。

【完了条件】
- 5つの FBX が出力され、番号だけが違う。
- 目線（高さ 1.6m、扉から 1.5m 手前）のプレビューで、ビス、目地、ゴムのシール材が読み取れる。
</asset>
```

### A04 観測ユニット
```
<asset name="ObserverUnit" category="Facility" scene="全シーン（ハブ、各検査室）">
【用途】
天井から吊るされた、検査官の「目と声」。ハブ棟と各検査室の天井のソケットに自動で配置され、どこにいても見られていることを示す。

【世界観】
空港や研究所の天井にある、ドーム型の監視カメラとスピーカーが一体になった機器。顔に見えないこと。目らしさは出さない。

【構成と寸法】
- 原点：天井の取り付け面の中心。本体は -Z 方向（下）に吊り下がる。正面（+Y）は、カメラの初期の向き。
- 天井プレート：直径 0.22m × 厚さ 0.01m（SZ_PaintWhite）。
- 吊りパイプ：直径 0.03m × 長さ 0.35m（SZ_SteelBrushed）。
- スピーカーの筐体：直径 0.24m × 高さ 0.1m の円筒（baked_material、1024px）。
  - 側面に、細いスリットを 36 本、円周状に。下面の縁に R 6mm。
- ドーム：直径 0.2m の半球。黒いスモーク樹脂（SZ_GlassObservation）。ドームの中のレンズ筒は、外からかすかに見える程度。
- 状態ランプ IndicatorLamp：ドームの縁に、直径 6mm の、ごく小さなランプ（SZ_EmitSignal）。

【リアリティ】
- ドームと筐体の境目に、黒いゴムのパッキン。筐体の下面に、取り付けのビスを3本。
- スリットの奥には暗い面を置き、穴が抜けて見えないようにする。

【予算】三角形 2,000 以下。

【完了条件】顔や目に見えない。見上げた構図（preview_camera で真下 1.5m から）でも製品らしく見える。
</asset>
```

### A05 天井照明
※ハブ棟を F00 で一体生成する場合は不要（照明は F00 の中に作り込まれる）。
```
<asset name="CeilingLamp" category="Facility" scene="HubScene（廊下、到着棟）">
【用途】
ハブ棟の廊下の天井に、等間隔で自動配置される線状の照明。
Unity では、実際の光源（Rectangle の Area Light、Baked）も、この Prefab に含める。

【世界観】
研究所の廊下にある、埋め込み型のスリムな LED ライン照明。光は均一で、影がやわらかい。

【構成と寸法】
- 原点：天井の取り付け面の中心。照明は -Z 方向（下）を向く。長辺は Y 方向。
- 本体 Housing：長さ 1.2m × 幅 0.12m × 高さ 0.06m。アルミの押出材（SZ_PaintWhite。端面だけ SZ_SteelBrushed）。
- 拡散カバー Diffuser：乳白のアクリル（SZ_EmitWhite）。本体から 1mm 引っ込める。
- 端部のエンドキャップ：成形樹脂（SZ_PlasticWhite）。
- 光源：sz.socket("Light", (0,0,-0.065), facing=(0,0,-1), up=(0,1,0)) を作り、次のコンポーネントを付ける。
  sz.component(<socket>, "Light", values={"type":"Rectangle","lightmapBakeType":"Baked","areaSize":"1.15,0.1","intensity":4,"color":"#F4F6F8","shadows":"Soft"})

【リアリティ】
- 押出材の溝（カバーをはめ込むレール）を、断面にきちんと作る。
- カバーの両端には、わずかな影の段差（光の減衰）を表現する。カバーの端 5% の発光を、手続き的に暗くする。
  → カバーだけは baked_material（512px、emission_intensity=4、maps に Emission を含める）にしてよい。

【予算】三角形 600 以下。

【完了条件】点灯した状態のプレビューで、カバーが白飛びせずに階調が残り、枠の金属の縁が見える。
</asset>
```

### B01 検査用スイカ球体
```
<asset name="TestWatermelon" category="Suikawari" scene="Game_Suikawari">
【用途】
スイカ割り（視覚を奪う検査）の標的。真っ暗な部屋で、被験者はソナーのワイヤーフレーム表示だけを頼りに近づき、棒を振る。
SuikawariController が、フェーズごとに、この Prefab の localPosition を、ソケットからの (±4m, 0.5, 7〜11m) に動かす。

【世界観】
本物のスイカではない。施設が作った「スイカ型の標準検査球体」。工業製品で、縞模様の代わりに精密な溝と、塗り分けの帯がある。

【構成と寸法】
- 原点：球体の中心（床から 0.5m の高さに置かれる前提）。台座は、原点から下に伸ばす。
- 外殻 Shell：幅 0.32 × 奥行き 0.32 × 高さ 0.28m の楕円球。
  - 子午線方向の溝（幅 6mm、深さ 2mm）を 12 本。溝の間は、白と暗灰が交互の帯。
  - baked_material（1024px）にし、溝はハイポリから焼く。
  - 低ポリでも、ワイヤーフレーム表示で形がきれいに読めるよう、整った四角形の流れにする（UV 球ではなく、四角形ベースの球）。
- 赤道の帯 CoreBand：幅 1cm（SZ_Accent0）。
- 台座 Pedestal：直径 0.18m の、上端がカップ状の円柱と、直径 0.32m のベースプレート（SZ_PaintDarkGrey と SZ_RubberBlack）。
- 当たり判定：sz.collider(<球体の簡易メッシュ>, shape="sphere", tag="Watermelon")（Raycast で当たりを判定するため、トリガーにはしない）。

【リアリティ】極の小さなキャップ（直径 3cm、ステンレス）、溝の底の、わずかに艶の違う仕上げ。

【予算】三角形 3,000 以下。

【完了条件】ワイヤーフレーム風の暗いプレビュー（preview_camera を追加）でも形が読み取れ、明るいプレビューでは製品に見える。
</asset>
```

### B02 打撃棒
```
<asset name="StrikeRod" category="Suikawari" scene="Game_Suikawari（一人称の手元）">
【用途】
スイカ割りで振る棒。一人称視点で、画面の右下に常に見える。Unity では、Player のカメラの子として置く（シーン側の作業）。

【世界観】施設が支給した検査用の打撃具。木の棒ではない。医療器具のような精度で作る。

【構成と寸法】
- 原点：グリップの下端（振るときの回転軸）。棒は +Y 方向に伸ばす（全長 1.0m）。
- グリップ：長さ 0.25m、直径 0.035m（SZ_RubberBlack）。滑り止めの環状の溝を 1.5cm ピッチで（ハイポリで作り、焼く）。
- シャフト：直径 0.028m から、先端に向かって 0.036m まで太くする（baked_material、1024px、白い樹脂）。型番 "SZ-100" を薄く印刷したように入れる。
- 先端のキャップ：ステンレス（SZ_SteelBrushed）。
- グリップとシャフトの境目のリング：幅 5mm（SZ_Accent0）。

【リアリティ】一人称でカメラに近い。0.3m の距離から見ても、溝の面取りと、印刷の縁がきれいに見えること。

【予算】三角形 1,200 以下。

【完了条件】クローズアップ（preview_camera で、グリップから 0.25m）で、製品写真に見える。
</asset>
```

### B03 障害ブロック（3種）
```
<asset name="ObstacleCube / ObstaclePillar / ObstacleBarrier" category="Suikawari" scene="Game_Suikawari">
【用途】
スイカ割りのフェーズ4・5で出現する障害物。暗闇の中で、ソナーのワイヤーフレームでしか見えない。
部屋 R0 の Sock_Obstacle0〜3 に自動配置され、SuikawariController.obstacleObjects によって表示と非表示が切り替わる。

【世界観】検査用の可搬式の区画材。重い樹脂成形品で、角は大きく丸い。

【構成と寸法】1つのスクリプトで、3つのアセットを順に作る（begin〜finish を3回）。原点は、いずれも接地面の中心。
- ObstacleCube：0.6m の立方体（R 30mm）。上面に、持ち上げ用の凹み4つ。側面に、十字のパネルライン。
- ObstaclePillar：直径 0.4m × 高さ 1.2m。0.3m ごとに水平の溝。上面に、ゴムのキャップ。
- ObstacleBarrier：幅 1.2 × 高さ 0.8 × 厚さ 0.2m の衝立。下に、ゴムの足が2本。
- 材質は SZ_PlasticWhite を基本に、溝の部分だけ SZ_PaintDarkGrey。それぞれ当たり判定 Col_（box か convex）。
- ワイヤーフレームで読みやすいよう、整った四角形のトポロジーにする。

【予算】三角形 600 以下（1つあたり）。

【完了条件】3つが同じ製品シリーズに見える。
</asset>
```

### C01 検査用マネキン「鬼」
```
<asset name="OniMannequin" category="Daruma" scene="Game_Daruma">
【用途】
だるまさんが転んだ（聴覚を奪う検査）の鬼。部屋 R1 の奥のステージに自動配置される。
- 被験者に背を向けて立ち、ときどき振り返る。振り返っている間に動いた被験者は、開始位置に戻される。
- 音が無いので、振り返る直前の首のかしげと、足元の影の揺れが唯一のヒント。
- 振り返っている間は、頭部のセンサー帯が赤く光る。
DarumaEnemy が、ルートを LookAt で回転させ、首（Neck）を localRotation の Z 軸で傾け、影（ShadowDisc）を左右に揺らす。

【世界観】
施設の検査用マネキン。顔は無い。卵形の、のっぺりした頭部に、水平のセンサー帯が1本あるだけ。
不気味さは、関節の機械らしさ、直立不動の姿勢、過剰なほどの清潔さで出す。
（参考：自動車の衝突試験用ダミー、高級ブティックの抽象的なマネキン、医療用のシミュレーター）

【構成と寸法】
- 原点：両足の間の床。**正面は +Y**（Unity での向きの基準になる）。身長 1.75m。
- Body：骨盤、胴体、両腕、両脚。
  - 関節で分割したセグメントの構造（各関節は、球状のジョイントが露出したもの）。直立して、腕は体の横に下ろす。
  - baked_material（2048px）。外装は白い艶消しの樹脂、関節のリングは暗灰の金属。
  - 胸と背中のパネルライン、関節の隙間（2mm）、ビスは、ハイポリから焼く。
- Neck（sz.empty、首の付け根、高さ約 1.48m、回転 0）の子として、次を作る。
  - NeckMesh：首の円柱。
  - Head：卵形の頭。後頭部に、通気スリットを3本。
  - SensorBand：頭部の正面を横切る、幅 2.5cm の帯（周囲 160° 分）。sz.lib("SZ_EmitOff")（初期は消灯。スクリプトが赤く光らせる）。
- BasePlate：足元の円形スタンド（直径 0.6m、厚さ 3cm、SZ_PaintDarkGrey）。縁に、固有色のライン（SZ_Accent1、幅 1cm）。
- ShadowDisc（sz.empty、床の高さ）の子として、ShadowMesh を作る。
  - 直径 1.0m の楕円形の平面。床から 2mm 浮かせる。
  - sz.material("U_OniMannequin_Shadow", base="#000000", surface="transparent", alpha=0.35)。
- 当たり判定 Trg_Tag：sz.collider(<直径 1.2m × 高さ 2m の円柱>, shape="capsule", trigger=True)。
- コンポーネント（順序どおりに）：
    sz.component(None, "Rigidbody", values={"isKinematic": True, "useGravity": False})   ※子のトリガーのイベントをルートで受けるため
    sz.component(None, "DarumaEnemy", refs={"neckBone":"Neck", "enemyRenderer":"SensorBand", "shadowObject":"ShadowDisc"})

【リアリティ】
- 樹脂の外装は、成形品のパーティングラインを側面に通す。表面は、ごく弱い梨地。
- 関節の球の金属に、細い同心円の切削痕。
- 首のかしげ（Z 軸に ±15°）で、頭と首の間に隙間が見えても破綻しない形にする。

【予算】三角形 8,000 以下、テクスチャ 2048px を1組まで。

【完了条件】
- 正面、背面、側面のどこから見ても顔に見えない。
- 背後から見た立ち姿が、静かに不気味である。
- Neck の回転が 0。
</asset>
```

### C02 ダルマ用の床マーカー
```
<asset name="DarumaFieldMarkers" category="Daruma" scene="Game_Daruma">
【用途】
部屋 R1 の床に配置する、スタートラインと距離表示。被験者に「鬼まで 20m」という距離の手がかりを与える。部屋の Sock_Markers に自動配置される。

【世界観】競技場ではなく、検査施設の床に施工されたラインテープと、床埋め込みのプレート。

【構成と寸法】原点は、スタートラインの中心の床。距離は +Y 方向に測る。
- StartLine：幅 6m × 奥行き 0.08m × 厚さ 1mm のラインテープ（SZ_PaintWhite）。端部は、角を丸める。
- StartPad：直径 0.8m の、床埋め込みの円形プレート（ステンレスの縁と、暗灰の樹脂）。"START" の凹み文字。
- DistanceMarker_05 / _10 / _15：+Y 方向に 5 / 10 / 15m の位置。0.4 × 0.15m のステンレスのプレートに、"05" "10" "15" の刻印。
- LanePost ×4：左右 2.5m、前後 0m と 20m に置く、直径 0.05m × 高さ 0.9m のポール（SZ_SteelBrushed）。上端に、SZ_Accent1 の帯（1.5cm）。
- sz.static_environment()。

【予算】三角形 2,000 以下。

【完了条件】低い視点（高さ 1.6m）から見て、ラインが床に貼り付いて見える（浮いていない）。
</asset>
```

### D01 検査用ゴミ箱
```
<asset name="TestBin" category="Gomibako" scene="Game_Gomibako">
【用途】
ゴミ箱投げ（距離感を奪う検査）の標的。画面は被写界深度で強くぼかされるので、ぼけた状態でも縁の緑の光で位置が分かることが重要。
部屋 R2 の Sock_Trashcan に配置される。GomibakoController が、localPosition を (0, 0, 5〜15m) に動かし、さらに左右 ±3m に往復させる。
紙くずが実際に中へ入る構造にする。

【世界観】病院や研究所の、医療廃棄物用のペダル無しの円筒容器。

【構成と寸法】
- 原点：底面の中心。
- Body：外径 0.5m × 高さ 0.65m、肉厚 1cm の中空の円筒（底は閉じる）。
  - baked_material（1024px、粉体塗装の白）。外周の縦のパネルライン4本と、型番 "SZ-210" をハイポリから焼く。
- Inner：内側の面（SZ_PaintLightGrey）。
- RimLight：開口部の縁に埋め込んだ、幅 1.2cm の発光リング（SZ_AccentEmit2）。
- Bumper：下端の、黒いゴムのバンパー（高さ 4cm、SZ_RubberBlack）。
- 当たり判定：
    sz.collider(<外壁と底の、16分割の簡易メッシュ>, shape="mesh")   ※上が開いていて、中に落ちる
    sz.collider(<直径 0.42 × 高さ 0.3m の円柱、底から 0.05m>, name="HitZone", shape="convex", trigger=True, tag="Trashcan")

【リアリティ】縁の折り返し（板金のカール）。底の4か所に、ゴムの足。内側の底には、わずかに暗い影（AO を焼く）。

【予算】三角形 3,000 以下。

【完了条件】強くぼかした（被写界深度を想定した）プレビューでも、縁の緑のリングで位置が読める。
</asset>
```

### D02 紙くず
```
<asset name="PaperBall" category="Gomibako" scene="Game_Gomibako（投げる球）">
【用途】
ゴミ箱投げで投げる紙くず。GomibakoController が、この Prefab を Instantiate し、Rigidbody に力を加えて飛ばす。
（今の Assets/Prefabs/PaperBall.prefab と置き換える）

【世界観】施設の試験用紙（罫線と、回答の枠が印刷された白い紙）を丸めたもの。

【構成と寸法】
- 原点：重心。直径およそ 0.08m。
- A4 の紙（0.21 × 0.297m、厚さは表現しない）を細かく分割し、random.seed で再現可能な「くしゃくしゃ」の変形を加える。紙らしい鋭い折り目と平らな面が交互に出るようにする（丸い凹凸にしない）。
- ハイポリ（細かい分割で、鋭い折り目）→ ローポリ（300三角形）へ、法線と AO を焼く。
- baked_material（512px）。白い紙に、ごく薄いグレーの罫線と、回答の枠（線幅 0.3mm 相当）を UV 上に描く。
- 当たり判定：sz.collider(<直径 0.08m の球>, shape="sphere", tag="Ball")
- コンポーネント：
    sz.component(None, "Rigidbody", values={"mass": 0.02, "drag": 0.4, "angularDrag": 0.2, "collisionDetectionMode": "ContinuousDynamic"})
    sz.component(None, "PaperBall")

【予算】三角形 400 以下。

【完了条件】クローズアップで、本物の丸めた紙に見える。印刷の線が、折り目でちゃんと折れ曲がっている。
</asset>
```

### D03 投てき台
```
<asset name="ThrowStation" category="Gomibako" scene="Game_Gomibako">
【用途】
ゴミ箱投げで、被験者が立つ位置の床のプレートと、紙くずのトレイ。一人称視点で、画面の下部に見える。
Sock_ThrowOrigin は、GomibakoController.throwOrigin（紙くずの出現位置）として、部屋 R2 から参照される。

【世界観】検査の立ち位置を示す、床埋め込みのプレートと、医療用ワゴンのような小さな台。

【構成と寸法】原点は、被験者が立つ床の中心。正面は +Y（ゴミ箱の方向）。
- StandPlate：1.2 × 0.8m × 厚さ 15mm のステンレスの縞鋼板のような、床プレート。前端に "THROW" の刻印と、SZ_Accent2 の細いライン。
- Tray：右前方（+X 0.45m、+Y 0.2m）、高さ 0.9m の天板（0.3 × 0.2m）。1本脚と、ベース。紙くずが3つ載る、浅い凹み。
- ソケット：sz.socket("ThrowOrigin", (0.25, 0.4, 1.45), facing=(0,1,0))

【予算】三角形 2,500 以下。

【完了条件】目線のプレビューで、足元に自然に収まって見える。
</asset>
```

### E01 卓球台
```
<asset name="TestTable" category="Takkyu" scene="Game_Takkyu">
【用途】
卓球（時間感覚を奪う検査）の台。ストロボの閃光でコマ送りになる中、白いラインが一瞬で読めることが重要。部屋 R3 の Sock_Table に自動配置される。

【世界観】競技用ではなく、検査用に作られた、精度の高い台。脚とフレームは、医療機器のような構造。

【構成と寸法】原点は、台の中心の真下の床。長辺は Y 方向。公式寸法の 2.74 × 1.525m × 高さ 0.76m、天板の厚さ 25mm。
- Top：天板（baked_material、2048px）。天面は暗灰の艶消し（粗さ 0.6）。エンドライン、サイドライン、センターラインは、白い塗装で、わずかに艶が違う。
- Frame：鋼管の脚4本と、筋交いと、アジャスター（SZ_PaintDarkGrey、SZ_RubberBlack）。
- Net：支柱2本（SZ_SteelBrushed）と、高さ 15.25cm のネット。ネットは、細かいメッシュを法線と透明度で表現する（sz.material の transparent でも可）。上端に、白い帯。支柱の頭に、SZ_Accent3 のリング。
- 当たり判定：Col_Top（box、天板）、Col_Net（box、ネット）。

【予算】三角形 3,500 以下。

【完了条件】強い白の閃光を想定したプレビュー（強いライトを1灯追加）で、ラインが白飛びせずに読める。
</asset>
```

### E02 ラケット
```
<asset name="TestPaddle" category="Takkyu" scene="Game_Takkyu">
【用途】
卓球のラケット。固定カメラの手前にあり、マウスで上下左右に動かす（RacketController が localPosition を動かす）。
ボールがラケットに当たると、RacketHitReporter がラリーを数える。部屋 R3 の Sock_Racket に自動配置される。

【世界観】競技用ではなく、施設の検査用パドル。ラバーは、無地の黒と暗灰。

【構成と寸法】原点は、ブレードの中心。ブレードの面は +Y（相手側）を向き、グリップは -Z（下）に伸ばす。
- Blade：0.15 × 0.16m の楕円、厚さ 6mm（白い樹脂）。縁に、暗灰のエッジテープ。
- RubberFront / RubberBack：厚さ 2mm のラバー（SZ_RubberBlack と SZ_PaintDarkGrey）。表面に、細かいツブの質感を焼く。
- Handle：長さ 0.1m のグリップ（baked_material、1024px）。人差し指の凹みと、"SZ-300" の刻印。
- Accent：ブレードとグリップの境目のリング（SZ_Accent3、幅 6mm）。
- 当たり判定：sz.collider(<0.16 × 0.03 × 0.17m の箱>, name="Blade", shape="box")
- コンポーネント：
    sz.component(None, "Rigidbody", values={"isKinematic": True, "useGravity": False, "interpolation": "Interpolate"})
    sz.component(None, "RacketController")
    sz.component(None, "RacketHitReporter")

【予算】三角形 1,500 以下。

【完了条件】固定カメラの位置（0.7m 手前）から見て、ラバーとエッジテープの質感が読める。
</asset>
```

### E03 自動サーブ機
```
<asset name="ServeMachine" category="Takkyu" scene="Game_Takkyu">
【用途】
卓球の対戦相手。台の向こうに置かれた施設の自動サーブ機で、Sock_BallSpawn から球を打ち出す（TakkyuController.ballSpawnPoint）。部屋 R3 の Sock_ServeMachine に自動配置される。

【世界観】人間の相手はいない。無表情な機械が、正確に、延々と球を送り出す。目や顔に見えないこと。

【構成と寸法】原点は、床の中心。正面（+Y）が射出方向。
- 床ベース（4本脚）と、1本柱のスタンド。本体の中心の高さは 0.95m。
- Housing：幅 0.5 × 奥行き 0.4 × 高さ 0.45m の箱型（baked_material、2048px）。大きな R の面取り、通気スリット、点検パネルのビス、型番の刻印。
- Hopper：上面の透明なホッパー（SZ_GlassClear）に、白い球が十数個（球は低ポリでよい）。
- Barrel：正面の射出筒（内径 44mm）。周りに、SZ_AccentEmit3 のリング。
- 背面に、状態ランプ3つ（SZ_EmitSignal）。
- ソケット：sz.socket("BallSpawn", <射出筒の先端から 5cm 前>, facing=(0,1,0))

【予算】三角形 5,000 以下。

【完了条件】台越しのカメラ（被験者の視点）から見て、生き物らしさの無い、精密な装置に見える。
</asset>
```

### E04 卓球の球と残像
```
<asset name="TestBall / TestBallGhost" category="Takkyu" scene="Game_Takkyu">
【用途】
TestBall は、物理演算で動く卓球の球（TakkyuController.ballRb）。
TestBallGhost は、コマ送りの間に、直前の位置に残る半透明の残像（ballGhost）。
どちらも部屋 R3 のソケットに自動配置される。

【構成と寸法】1つのスクリプトで、2つのアセットを順に作る。
- TestBall：直径 40mm の球（白い ABS 樹脂。ごく弱い梨地。sz.lib("SZ_PlasticWhite")）。
  - 赤道に、ごく細い接合の線（法線で表現）。
  - sz.collider(<球>, shape="sphere", tag="Ball")
  - sz.component(None, "Rigidbody", values={"mass": 0.0027, "drag": 0.1, "collisionDetectionMode": "ContinuousDynamic", "interpolation": "Interpolate"})
- TestBallGhost：同じ形の球。sz.material("U_TestBallGhost_Body", base="#8A5CF5", emission="#8A5CF5", intensity=1.5, surface="transparent", alpha=0.4)。当たり判定なし。

【予算】三角形 各 300 以下。
</asset>
```

### F01 輪投げのポール
```
<asset name="RingPole" category="Wanage" scene="Game_Wanage">
【用途】
輪投げ（奥行きを奪う検査）の標的。カメラは真上からの平行投影なので、上から見たときに、頂点のランプと影で、位置と高さが読めることが最重要。
部屋 R4 の Sock_Pole0〜2 に自動配置され、WanageController が localPosition で左右に動かす。

【世界観】計測機器のような、目盛り付きのステンレスのポール。

【構成と寸法】原点は、台座の底面の中心。
- Base：直径 0.3m × 高さ 0.04m の台座（baked_material、512px）。上面に放射状の溝を8本、縁にゴムのバンパー。
- Shaft：直径 0.04m × 高さ 0.6m（SZ_SteelBrushed）。0.1m ごとに、暗灰の目盛りリング。
- TopCap：頂上の半球（直径 0.05m、SZ_AccentEmit4）。
- 当たり判定：Col_Shaft（capsule）。

【予算】三角形 1,000 以下。

【完了条件】真上からのプレビュー（preview_camera を真上に）で、頂点の青い点と、台座の輪郭がくっきり見える。
</asset>
```

### F02 輪
```
<asset name="TestRing" category="Wanage" scene="Game_Wanage">
【用途】
輪投げの輪（WanageController.ringPrefab）。真上から見下ろされ、高さに応じて Unity 側で大きさが変わる。上面と側面の見た目を分け、上から見ても回転の様子が分かるようにする。

【構成と寸法】原点はリングの中心。外径 0.3m。断面は、幅 25 × 高さ 15mm の角丸長方形。円周方向は 64 分割。
- 上面は白い樹脂、側面と底面は暗灰（オブジェクトを分けて、それぞれ sz.lib）。
- 上面に、90° 間隔で4か所、固有色の刻み（SZ_Accent4、幅 1cm）。

【予算】三角形 1,200 以下。
</asset>
```

### F03 輪投げの床
```
<asset name="WanageFloor" category="Wanage" scene="Game_Wanage">
【用途】
輪投げの 8 × 8m の床。真上から見下ろされる。浅い角度の光で、影が長く伸びることを前提に、影がきれいに読める床にする。
部屋 R4 の Sock_WanageFloor に配置され、Sock_ThrowOrigin が WanageController.throwOrigin になる。

【構成と寸法】原点は中心。
- Plate：SZ_FloorResin。1m グリッドの、ごく浅い目地。中心に、十字の刻印。
- ThrowZone：手前（-Y 端）に、2 × 0.6m の暗灰のプレートと、"THROW" の刻印。
- 外周に、幅 2cm の発光ライン（SZ_EmitWhite、ごく弱く）。
- ソケット：sz.socket("ThrowOrigin", (0, -3.7, 1.2), facing=(0,1,0))
- sz.static_environment()

【予算】三角形 1,500 以下。
</asset>
```

### G01 最終扉
```
<asset name="FinalDoor" category="Ending" scene="EndingScene">
【用途】
エンディングで開く、施設の最後の扉。5つの検査を終えた被験者（＝観測者）が、外へ出る出口。扉の向こうから白い光があふれる。

【世界観】施設のほかのどの扉よりも大きく、厳かで、飾りが少ない。合わせ目から、白い光が細く漏れている。

【構成と寸法】原点は床の中心。正面（+Y）は観測室の側。
- Frame：幅 3.4m × 高さ 4.6m × 奥行き 0.5m。奥へ向かって細くなる3段の枠（baked_material、2048px）。
- DoorPivot_L / DoorPivot_R（sz.empty、蝶番の軸、回転 0）の子に、Leaf_L / Leaf_R（各幅 1.2m × 高さ 4m × 厚さ 0.12m、SZ_PaintWhite）。
- SeamLight：合わせ目の奥に、縦長の発光板（SZ_EmitWhite。sz.material で intensity を 20 にした固有の材質でも可）。
- Backlight：扉の奥 0.3m に、開口部より一回り大きい発光面。
- DomainLamp_0〜4：枠の上部に、5つの円形ランプ（直径 0.08m、SZ_EmitOff）。エンディングで、ゲームの5色が順に灯る。

【予算】三角形 4,500 以下。

【完了条件】閉じた状態で、合わせ目の光の線だけが際立つ、静かな佇まいである。
</asset>
```

---

### R 共通：検査室（各ゲームのシーンの空間）
R0〜R4 のプロンプトには、次の決まりを共通で含めています。

- **部屋の原点**：入口の床中心。部屋は **+Y 方向に奥へ伸びる**。被験者は入口を背にして +Y を向いてスタートする。
- **観測窓**：壁の高い位置（3m 以上）に、SZ_GlassObservation の横長の窓を1つ付け、その奥は SZ_Void にする。
- **観測ユニット**：天井に、sz.socket("Observer", ..., facing=(0,1,0), prefab="ObserverUnit")。
- **入口**：背面の壁に、扉の形をした、閉じたパネル（2 × 3m）。
- **部屋番号**：入口の内側の壁に、"0N" の凹み文字。
- **建物として作る**：sz.static_environment()。壁・床・天井は厚み 0.2m のソリッドにする。
- **プレビュー**：preview_camera で、入口の目線（0, 0.5, 1.6）から奥を見るカメラと、斜め上から全体を見るカメラを追加する。
- **照明**：照明器具の位置にソケットを置き、sz.component で Light（多くは Rectangle / Baked）を付ける。部屋の中央には ReflectionProbe（Baked、boxProjection、部屋の大きさ）を1つ付ける。
- **配置**：Unity では、部屋の Prefab を位置 (0,0,0)、回転 (0,0,0) で置く（DarumaEnemy などが、ワールドの向きを前提にしているため）。

### R0 暗室（スイカ割り）
```
<asset name="Room_Suikawari" category="Suikawari" scene="Game_Suikawari">
【用途】
視覚を奪う検査の部屋。室内は真っ暗で、一歩ごとに足元から広がるソナーの波が、周囲の形をワイヤーフレームで一瞬だけ浮かび上がらせる。
だから、この部屋の形は「ワイヤーフレームで見たときに美しく、空間が読める」ことが最優先。
部屋の Prefab には、スイカ、障害物、SuikawariController、SonarRevealController まで含まれる。

【世界観】光を完全に排除した、無響室のような暗室。壁と天井は、整った格子状の吸音パネル。床は暗い樹脂。

【構成と寸法】内寸は幅 12 × 奥行き 16 × 天井高 4m（[R 共通]に従う）。
- 床は 0.5m、壁は 1m の、整った四角形の格子のトポロジー（ワイヤーフレームで格子が見える。三角形の乱れや、細長い面は禁止）。
- 奥の壁は、半径 6m の緩い凹曲面。左右の壁には、4m 間隔で、柱型の凸部（幅 0.6m、出 0.3m）。
- 天井は、1m 角の吸音パネルの格子（深さ 0.1m の凹凸）。照明器具は一切付けない（Light も付けない）。
- 材質はすべて、暗灰か黒（SZ_PaintDarkGrey、SZ_FloorResinDark、SZ_AcousticFoam を暗い色にした固有材質）。発光する材質は使わない。
- ソケット：
    PlayerStart (0, 1.5, 0) facing +Y
    sz.socket("Watermelon", (0, 1.5, 0), facing=(0,1,0), prefab="TestWatermelon")   ※スクリプトが localPosition をここからの相対で動かす
    sz.socket("Obstacle0", (-2, 6, 0), prefab="ObstacleCube")
    sz.socket("Obstacle1", (2.5, 8, 0), prefab="ObstaclePillar")
    sz.socket("Obstacle2", (-1, 10, 0), prefab="ObstacleBarrier")
    sz.socket("Obstacle3", (3, 12, 0), prefab="ObstacleCube")
    Observer（天井の中央）
- コンポーネント（この順で）：
    sz.component(None, "SonarRevealController")
    sz.component(None, "SuikawariController", refs={"playerStartPos":"Sock_PlayerStart", "watermelonPivot":"Watermelon",
        "sonarReveal":"Room_Suikawari", "obstacleObjects":"Obstacle0,Obstacle1,Obstacle2,Obstacle3"})

【予算】三角形 9,000 以下。

【完了条件】ワイヤーフレーム表示（プレビューで、ワイヤーフレームのオーバーレイを有効にしたカメラを追加）で、格子が美しく整っている。
</asset>
```

### R1 無響ホール（ダルマ）
```
<asset name="Room_Daruma" category="Daruma" scene="Game_Daruma">
【用途】
聴覚を奪う検査の部屋。被験者は入口からまっすぐ進み、20m 以上先のステージに背を向けて立つ鬼のマネキンにタッチする。
音が無いぶん、視界は明瞭で、照明は均一で明るい。部屋の Prefab には、鬼、床マーカー、DarumaController まで含まれる。

【世界観】壁一面を、楔形の吸音材で覆った無響室のホール。音が無いことを、空間そのもので表す。

【構成と寸法】内寸は幅 10 × 奥行き 28 × 天井高 6m（[R 共通]に従う）。
- 左右の壁の高さ 1.2〜6m を、楔形の吸音材の格子で覆う。
  - 楔は、底辺 0.4m × 出 0.3m の四角錐。0.4m ピッチ。SZ_AcousticFoam。
  - 手前 10m は実際の形状にし、それより奥は、凹凸を浅くした簡略形状に、法線マップで凹凸を足す（baked_material の大きなタイルでも可）。
- 楔の下（0〜1.2m）は、白いパネルの壁と巾木。
- 奥の中央に、高さ 0.3m のステージ（4 × 3m、SZ_PaintDarkGrey）。前の縁に、SZ_Accent1 のライン。
- 天井は、2m 間隔で縦方向に5列のライン照明（埋め込み、SZ_EmitWhite）。
  - 各列にソケットを置き、Light（Rectangle、Baked、areaSize "0.1,26"、intensity 3）を付ける。
- 観測窓：右の壁、高さ 4m、長さ 8m × 高さ 0.8m（奥寄り）。
- ソケット：
    PlayerStart (0, 2, 0) facing +Y
    sz.socket("Oni", (0, 24, 0.3), facing=(0,1,0), prefab="OniMannequin")   ※鬼は +Y を向く＝被験者に背を向ける
    sz.socket("Markers", (0, 2, 0), facing=(0,1,0), prefab="DarumaFieldMarkers")
    Observer（天井、(0, 14, 6)）、ReflectionProbe（中央）
- コンポーネント：
    sz.component(None, "DarumaController", refs={"enemy":"Oni", "playerStart":"Sock_PlayerStart"})

【予算】三角形 14,000 以下。

【完了条件】入口からの目線のプレビューで、楔の壁が奥へ連なる、静かで圧迫感のある空間に見える。
</asset>
```

### R2 奥行きギャラリー（ゴミ箱投げ）
```
<asset name="Room_Gomibako" category="Gomibako" scene="Game_Gomibako">
【用途】
距離感を奪う検査の部屋。画面は被写界深度で強くぼかされ、被験者は、ピントを合わせながら、5〜15m 先の動くゴミ箱に紙くずを投げる。
ぼけた画面でも「距離のリズム」が見えるよう、等間隔に繰り返す柱とランプが、奥へ連続するギャラリーにする。
部屋の Prefab には、ゴミ箱、投てき台、GomibakoController まで含まれる。

【世界観】美術館の収蔵庫や、計測室の長い廊下。等間隔に並ぶ柱と、小さな光の点。

【構成と寸法】内寸は幅 10 × 奥行き 22 × 天井高 4.5m（[R 共通]に従う）。
- 左右の壁に沿って、2m 間隔で角柱（0.4m 角、壁から 0.5m 離す、SZ_PaintWhite）。
- 各柱の正面の高さ 2.2m に、直径 8cm の円形ランプ（SZ_EmitWhite）。ぼけると、玉ボケが奥へ連なって見える。
- 天井は、2m 間隔の横方向の梁。梁の下面にライン照明（ソケットと、Rectangle / Baked の Light）。
- 床は SZ_FloorResin に、1m ごとの細い距離ライン。5 / 10 / 15m の位置は太いラインにし、その端に SZ_Accent2 の小さなマーカー。
- 奥の壁は黒い平面（SZ_Void に近い暗灰）。ぼけたときに、ゴミ箱の緑の縁が映えるようにするため。
- ソケット：
    PlayerStart (0, 1.5, 0) facing +Y
    sz.socket("ThrowStation", (0, 1.5, 0), facing=(0,1,0), prefab="ThrowStation")
    sz.socket("Trashcan", (0, 1.5, 0), facing=(0,1,0), prefab="TestBin")   ※スクリプトが localPosition の Z を 5〜15m に動かす
    Observer、ReflectionProbe
- コンポーネント：
    sz.component(None, "GomibakoController", refs={"trashcanTransform":"Trashcan", "paperBallPrefab":"prefab:PaperBall", "throwOrigin":"Sock_ThrowOrigin"})

【予算】三角形 10,000 以下。

【完了条件】目線のプレビューで、柱とランプのリズムが奥へ消えていく遠近感がある。
</asset>
```

### R3 ストロボ室（卓球）
> **2026-10-18 変更**：画面全体が点滅するストロボは、目への負担（光過敏性発作の危険）があるのでやめた。時間感覚の検査は「球が実際より遅れて見える」方式にした（`DelayedBallView`）。部屋の形・天井の照明・円形の装置はそのまま使う。天井の照明は常時点灯。TestBallGhost（紫の残像）は、本物の今の位置を示す手がかりとして使う（フェーズ 1〜3 のみ）。

```
<asset name="Room_Takkyu" category="Takkyu" scene="Game_Takkyu">
【用途】
時間感覚を奪う検査の部屋。ストロボの閃光で世界がコマ送りになる中、被験者は自動サーブ機を相手に、卓球のラリーを続ける。カメラは台の手前で固定されている。
閃光のたびに、部屋の輪郭が白く浮かぶ。部屋の Prefab には、台、サーブ機、ラケット、球、TakkyuController、StrobeController まで含まれる。

【世界観】暗い壁と、格子状に並ぶストロボ照明の低い天井。奥の壁に、針も文字盤も無い、目盛りだけの円形の装置（奪われた時間の暗示）。

【構成と寸法】内寸は幅 8 × 奥行き 10 × 天井高 3.2m（[R 共通]に従う）。
- 壁は SZ_PaintDarkGrey のパネル。継ぎ目に、明灰の細い見切り材（1cm。閃光で縁が光る）。
- 天井：1m の格子に、0.3m 角のストロボ照明を 4 × 5 個（発光面は SZ_EmitSignal）。
- 床：暗灰に、台の周りだけ 3 × 6m の明灰のプレイエリア。
- 円形の装置：奥の壁に、直径 1.2m。12本の目盛りだけ。12時の目盛りだけ SZ_Accent3。
- ソケット：
    sz.socket("Table", (0, 5, 0), facing=(0,1,0), prefab="TestTable")
    sz.socket("ServeMachine", (0, 7.4, 0), facing=(0,-1,0), prefab="ServeMachine")
    sz.socket("CameraMount", (0, 2.6, 1.4), facing=(0, 0.978, -0.208))   ※固定カメラの位置（シーン側で、Main Camera をここに合わせる）
    sz.socket("Racket", (0, 3.25, 1.05), facing=(0,1,0), prefab="TestPaddle")
    sz.socket("Ball", (0, 7.0, 1.0), prefab="TestBall")
    sz.socket("BallGhost", (0, 7.0, 1.0), prefab="TestBallGhost")
    Observer、ReflectionProbe
- 当たり判定：sz.collider(<台の周りの床を覆う 6 × 8m × 高さ 0.3m の箱>, name="BallBounds", trigger=True)
  sz.component("Trg_BallBounds", "BallBoundsChecker")
- コンポーネント（この順で）：
    sz.component(None, "StrobeController")
    sz.component(None, "TakkyuController", refs={"strobe":"Room_Takkyu", "racket":"Racket", "ballRb":"Ball",
        "ballGhost":"BallGhost", "ballSpawnPoint":"Sock_BallSpawn"})

【予算】三角形 8,000 以下。

【完了条件】固定カメラの位置からのプレビューで、台、サーブ機、円形の装置が、緊張感のある構図に収まる。
</asset>
```

### R4 俯瞰室（輪投げ）
```
<asset name="Room_Wanage" category="Wanage" scene="Game_Wanage">
【用途】
奥行きを奪う検査の部屋。被験者の視点は、天井から真下を見下ろす平行投影カメラに固定され、影の長さと輪の大きさだけで高さを読む。
影を長く伸ばすため、低い角度から光が差し込む横長のスリットが1本だけある、天井の高い部屋にする。
部屋の Prefab には、床、ポール3本、WanageController、低い角度の光源まで含まれる。

【構成と寸法】内寸は幅 12 × 奥行き 12 × 天井高 8m（[R 共通]に従う）。部屋の中心は (0, 6, 0)。
- 中央に、8 × 8m の一段低い領域（深さ 0.05m）。WanageFloor がはまる。
- 光のスリット：+X 側の壁の高さ 0.4〜0.7m に、長さ 10m の開口部。外側に、強い発光面（SZ_EmitWhite を強くした固有材質）。
- 低い角度の光：sz.socket("Sun", (6.5, 6, 0.55), facing=(-0.978, 0, -0.208))　※2026-10-19 修正：光は向いている方向へ出るので下向き（以前の 0.208 は上向きで床が照らされなかった）
  sz.component("Sock_Sun", "Light", values={"type":"Directional", "intensity":1.5, "shadows":"Soft", "color":"#FFF6EA"})
- 天井：中央に、真下を向く円形のカメラポート（直径 1.2m）と、同心円の段差3段。縁に、SZ_AccentEmit4 の細いリング。
- ソケット：
    sz.socket("WanageFloor", (0, 6, -0.05), facing=(0,1,0), prefab="WanageFloor")
    sz.socket("Pole0", (0, 6, 0), prefab="RingPole")
    sz.socket("Pole1", (-1.5, 7, 0), prefab="RingPole")
    sz.socket("Pole2", (1.8, 4.8, 0), prefab="RingPole")
    sz.socket("TopCameraMount", (0, 6, 7.6), facing=(0,0,-1), up=(0,1,0))   ※シーン側で、平行投影カメラをここに合わせる
    Observer（天井の隅）、ReflectionProbe
- コンポーネント：
    sz.component(None, "WanageController", refs={"poles":"Pole0,Pole1,Pole2", "ringPrefab":"prefab:TestRing",
        "throwOrigin":"Sock_ThrowOrigin", "directionalLight":"Sock_Sun"})

【予算】三角形 8,000 以下。

【完了条件】真上からのプレビュー（平行投影のカメラを追加）で、ポールの影が長く、美しく伸びる。
</asset>
```

---

### F00 施設全体（ハブ棟を1つのアセットとして一体生成）
HubScene の建物を、**1本のスクリプトで、1つのアセット（`SenseZeroFacility`）として丸ごと生成**します。扉・照明・観測ユニット・ベンチ・スキャンゲートなど、中にあるものもすべて、このアセットの中に直接作り込みます。

- この方式を使う場合、A02（扉）、A05（天井照明）、旧 HB01〜HB05 は不要です。
- A04（観測ユニット）は、各検査室（R0〜R4）で引き続き使います。
- Claude に貼るもの：**[共通プロンプト] + [このプロンプト]**。

````
<asset name="SenseZeroFacility" category="Hub" scene="HubScene">

<purpose>
HubScene の建物そのもの。被験者がゲームを選ぶ前に歩き回る、施設の「玄関」と「中枢」にあたる。
タイトルの直後に被験者が目を覚まし、検査官の最初の声を聞き、5本の廊下の1本を選んで、検査室の扉の前で [E] を押す。
ここから5つの検査にすべてアクセスし、クリアするたびに戻ってくる。プレイ時間中、最も長く目にする空間。
Unity では、この Prefab を位置 (0,0,0)・回転 (0,0,0) で1つ置くだけで、建物、照明、反射、入室判定までが揃うこと。
</purpose>

<world>
- 被験者が最初に知る「施設」。ここで、プレイヤーに次の3つを、言葉ではなく空間で伝える。
  1. 「ここは人のための場所ではない」：無人、過剰な清潔さ、生活の痕跡ゼロ。
  2. 「常に見られている」：見上げると、黒い観測窓と観測ユニットが必ず視界に入る。
  3. 「もう戻れない」：外への扉は固く閉ざされ、取っ手すら無い。
- 参考にする実在の空間：
  - 先端医療研究所のエントランス、半導体工場のクリーンルームの前室
  - 美術館の円形ホール、原子力関連施設の制御棟の廊下
  - 新しく、清掃が行き届き、誰もいない夜間の状態。
- 光：4000K 前後のニュートラルな白。眩しくはないが、影が淡く、影の逃げ場が無い明るさ。
  - アトリウムだけは、天窓から落ちる光の柱で中央が最も明るく、壁に向かってわずかに落ちていく。
</world>

<layout>
すべて Blender 座標。単位はメートル、上は +Z。アセットの原点は、中央アトリウムの床の中心。
- 中央アトリウム：中心 (0,0,0)。
  - 内壁は半径 8.0m、壁厚 0.2m（外面は 8.2m）。
  - 1階は床から 0〜4.5m、上階（観測回廊）は 4.5〜9m、ドームは 9〜10.2m。
- 検査棟の廊下 i（i = 0〜4）：
  - 向きは θi = i × 72°、方向ベクトルは di = (sin θi, cos θi, 0)（廊下0が +Y、上から見て時計回り）。
  - 横方向は ri = (cos θi, −sin θi, 0)（di を向いたときの右手方向）。
  - 半径 8.2〜18.0m。内寸は幅 2.0m × 高さ 3.0m、壁厚 0.2m。突き当たりの半径 18.0m に検査室の扉。
- 到着棟：-Y 方向（θ = 180°。廊下2と廊下3の間）。
  - 通路：Y = −8.2〜−12、内寸は幅 3.0m × 高さ 4.0m。
  - 待機室：Y = −12〜−20、X = −4〜+4、天井高 4.0m。
- 外殻：全体を、外側から 0.05m の隙間をあけて包む。
- 形は bmesh で、ワールド座標に直接作る。廊下 i の部品は、局所座標 (u: 右, v: 奥, z) で設計し、P = v·di + u·ri + z·ẑ で配置する（オブジェクトの回転は 0 のまま）。
</layout>

<code_structure>
1本の巨大なスクリプトにしない。次の構成で書き、main から呼ぶ。
  Tools/Blender/assets/SenseZeroFacility.py         ← main：begin、各区画のビルド、照明、finish
  Tools/Blender/assets/facility/layout.py           ← 寸法の定数、di / ri、局所 → ワールドの変換、命名の補助
  Tools/Blender/assets/facility/kit.py              ← 共通の造形関数（パネル壁、目地、巾木、面取り箱、ビス、ライン照明、観測ユニット、扉）
  Tools/Blender/assets/facility/arrival.py / atrium.py / wings.py / ring.py / shell.py / lighting.py
- main は、環境変数 SZ_SECTIONS（例 "arrival,atrium"）が指定されたら、その区画だけを作る（作業中の確認を速くするため）。
- 作業中は SZ_UNITY_PROJECT=/tmp/sz_draft を付けて実行し、Unity のプロジェクトを汚さない。最終版だけ、通常どおり実行する。
- 繰り返し出てくる設備（扉、照明、観測ユニット、手すり）は、kit.py の関数として1か所に書き、パラメータで5本の廊下に展開する。
</code_structure>

<objects>
名前の末尾の _i は廊下番号（0〜4）、_j は連番。各行の書式は「名前：位置／寸法：作り方：材質：細部と描写」。

■ 到着棟（Arrival_*）
- Arrival_Floor：待機室と通路の床：厚み 0.2m のソリッド：SZ_FloorResin：0.5m の目地。待機室の中央に、ステンレスの床排水口のグレーチング（0.3 × 0.3m、細いスリット 12本）。
- Arrival_Walls：壁：2m × 3m の割り付けのパネル（板金パネルの分割を、深さ 2mm・幅 3mm の目地で表現）：SZ_PaintWhite：下端 0.1m に SZ_PaintDarkGrey の巾木。パネルの角に R 3mm。
- Arrival_Ceiling：天井：2m グリッドのパネル：SZ_PaintWhite。
- Arrival_CeilingPanel_0〜3：待機室の天井に、2 × 2 枚の埋め込み照明（1.2 × 1.2m）：乳白の拡散カバー（SZ_EmitWhite）と、5mm 引っ込めた枠（SZ_PaintWhite）。カバーの縁に、細い影の段差。
- Arrival_Cove：左右の壁の高さ 2.4m にある、間接照明のスリット（幅 3cm、壁に沿って全長）：SZ_EmitWhite（強度は控えめ）：光源は見えず、上の壁面だけを照らす形にする（スリットの上に、小さな庇を付ける）。
- Arrival_SealedEntrance：奥の壁（Y = −20）の中央：2.0 × 2.6m の一枚板の扉（厚さ 0.06m）：SZ_PaintLightGrey：取っ手なし。周囲に、黒いゴムのシール材（SZ_RubberBlack、幅 2cm、扉との隙間 2mm）。扉の上に、消灯した小さなランプ（SZ_EmitOff）。**完全に閉ざされた印象**を最優先する。
- Arrival_Intercom：扉の右 0.6m、高さ 1.4m：0.12 × 0.2m の壁付けのパネル：SZ_SteelBrushed：スピーカーの小孔（ハイポリから焼く）と、黒いガラスの小窓。ボタンは無い（被験者からは呼び出せない）。
- Arrival_Bench：左の壁（X = −3.75）沿い、Y = −14.0〜−17.0：座面の高さ 0.45m、奥行き 0.45m の、壁から片持ちのベンチ：座面は SZ_PlasticWhite、ブラケットは SZ_SteelBrushed（3本）：座面の前縁に R 15mm。脚は床に届かない（清掃性のため）。
- Arrival_Plate：ベンチの上の壁、高さ 1.6m：0.25 × 0.08m のプレート：SZ_SteelBrushed：刻印 "SZ-001 ARRIVAL"。
- Arrival_ScanGate：通路の Y = −10.0：厚さ 0.3m の門型フレーム（内寸 2.4 × 3.0m）：本体は baked_material（U_SenseZeroFacility_ScanGate、1024px、白い塗装）：内側の全周に、幅 3cm の発光ライン（SZ_EmitSignal）。左右の柱に、縦のスリットを 10 本ずつ。上部に、黒いガラスのセンサー窓。被験者が**くぐる**ことで「登録された」と感じる、最も印象的な設備にする。
- Arrival_GuideStrip：床の中央を、待機室からアトリウムまで一直線に通るライン（幅 6cm、床から 1mm）：SZ_EmitWhite（ごく弱く）。

■ 中央アトリウム（Atrium_*）
- Atrium_Floor：半径 8.0m の円形の床：SZ_FloorResin：半径 2 / 4 / 6m の同心円の目地（幅 4mm）。
- Atrium_GuideStrip_0〜4 / Atrium_GuideStrip_Arrival：台座の縁から、各開口部へ向かう放射状のライン（幅 6cm）：SZ_EmitWhite（弱く）。
- Atrium_Wall：半径 8.0〜8.2m、高さ 0〜4.5m の円筒（72 分割以上）：SZ_PaintWhite：2m ごとの縦の目地、高さ 3.6m に水平の見切り材（SZ_PaintLightGrey、出 1cm）。開口部は、廊下 i 用（di 方向に 2.0 × 3.0m）が5つと、到着棟用（-Y 方向に 3.0 × 4.0m）が1つ。
- Atrium_PortalTrim_0〜4 / Atrium_PortalTrim_Arrival：開口部の小口を包む、面取りした枠（見付け 0.08m）：SZ_PaintDarkGrey。
- Atrium_Grille_0〜4：開口部と開口部の間の壁、床から 0.3m：1.0 × 0.4m の通気グリル：SZ_SteelBrushed：細いルーバー 12 枚。奥は SZ_Void。
- Atrium_BaseCove：壁の足元を一周する、床から 5cm の間接照明のスリット：SZ_EmitWhite（弱く）。床面だけを、ごく薄く照らす。
- Atrium_Dais：中央の、半径 1.5m × 高さ 0.05m の円形の台座：SZ_PaintLightGrey：外周に、幅 3cm の発光リング（SZ_EmitWhite）。上面の縁に R 5mm。
- Atrium_InfoPillar：台座の中心：直径 0.4m × 高さ 1.1m の円柱の端末：baked_material（U_SenseZeroFacility_Pillar、1024px）：上面は黒いガラス（その下に、ほのかに光る円形のパターンを Emission で）。側面に、縦のスピーカースリット。**検査官の声が出てくる場所**に見えること。

■ 検査棟の廊下（Wing_*_i、i = 0〜4。5本とも同じ形で、番号だけが違う）
- Wing_Floor_i / Wing_Walls_i / Wing_Ceiling_i：内寸 2.0 × 3.0m の箱：床 SZ_FloorResin、壁と天井 SZ_PaintWhite：壁は 2m ごとのパネルと巾木。
- Wing_Portal_i：入口の枠（半径 8.0〜8.4m）：SZ_PaintLightGrey：上部の中央に RoomSign_i、その右に StatusLamp_i。
- Wing_RoomSign_i：0.30 × 0.12m のプレート：SZ_SteelBrushed：凹み文字 f"0{i+1}"。
- Wing_StatusLamp_i：0.30 × 0.04m の、乳白カバー付きのランプ：**SZ_EmitSignal**（CorridorTrigger が、クリア済みのときに消灯させる）。
- Wing_GuideStrip_i：床の中央のライン：SZ_EmitWhite（弱く）。
- Wing_Handrail_i：右の壁、高さ 0.9m、全長：直径 35mm のステンレス管（SZ_SteelBrushed）：ブラケットは 1.5m ピッチ。端部は、壁へ曲げ戻す。
- Wing_ExamPlate_i：左の壁、入口から 5m、高さ 1.5m：0.5 × 0.15m：SZ_SteelBrushed：刻印 f"EXAM 0{i+1}"。
- Wing_Lamp_i_j（j = 0〜3）：天井の、半径 9.5 / 12.0 / 14.5 / 17.0m の位置：長さ 1.2m × 幅 0.12m の、埋め込みのライン照明。
  - 本体はアルミの押出材（SZ_PaintWhite）、拡散カバーは SZ_EmitWhite、端部は SZ_PlasticWhite のキャップ。長辺は di 方向。
- Wing_Observer_i：半径 13.2m、右の天井の隅：天井吊りの観測ユニット（直径 0.24m の筐体と、黒いドーム）：筐体は baked_material（U_SenseZeroFacility_Observer、1024px。全 11 台で共有）：ドームは SZ_GlassObservation、縁の小さなランプは SZ_EmitSignal。**顔や目に見えないこと。**
- Wing_Door_i：半径 18.0m、廊下の断面いっぱい：検査室の自動引き戸。
  - 外枠は 2.0 × 3.0m、開口部は 1.4 × 2.4m、奥行き 0.25m。
  - 引き戸は2枚（各 0.7m、合わせ目の隙間 3mm、ゴムのシール材）。高さ 1.1m に、片側だけ細い覗き窓（0.4 × 0.06m、SZ_GlassObservation）。
  - 上枠の内側に、幅 1.2m の状態ライン（SZ_EmitSignal）。下部に、ステンレスのキックプレート。
  - 枠は baked_material（U_SenseZeroFacility_Door、2048px。5枚で共有）。枠の内側に、M4 の皿ビスを 300mm ピッチで並べ、ハイポリから焼く。
  - 引き戸の原点は、閉じ合わせ側の下端の Empty（Wing_DoorPivot_L_i / Wing_DoorPivot_R_i、回転 0）にする。
- Wing_EndCap_i：扉の奥（半径 18.0〜18.3m）の閉じた壁：SZ_Void（扉の隙間から何も見えない）。

■ 観測回廊と天井（Ring_*）
- Ring_UpperWall：半径 8.0〜8.2m、高さ 4.5〜9.0m：SZ_PaintWhite。1階の壁の上端と、継ぎ目なく合わせる。
- Ring_Deck：高さ 4.5〜4.8m、半径 6.5〜8.0m の、張り出した床：裏面（1階から見上げる面）は、2m グリッドのパネル（SZ_PaintWhite）。
- Ring_Downlight_j：デッキの裏面に、3m 間隔：直径 0.15m の埋め込みダウンライト：SZ_EmitWhite と、ステンレスの縁。
- Ring_Railing：デッキの内縁：高さ 1.1m の手すり：ステンレスの支柱（2m 間隔）、笠木と、下の横桟：支柱の間に、黒いスモークのパネル（SZ_GlassObservation）。**上がる階段は作らない。**
- Ring_ObsWindow_i：各廊下の真上（di 方向）、高さ 5.3〜6.5m：幅 3.0m の横長の窓：SZ_GlassObservation。奥 0.3m に、SZ_Void の背面板。窓の縁に、太い暗灰の枠（0.1m）。
- Ring_Observer_i：各観測窓の上、高さ 6.8m：壁付けのブラケットに取り付けた観測ユニット（Wing_Observer と同じ材質）。
- Ring_Dome：高さ 9.0m から立ち上がる、ライズ 1.2m の浅いドーム：SZ_PaintWhite：放射状のリブ 12 本と、同心円のリブ 2 本（SZ_PaintLightGrey）。
- Ring_Skylight：ドームの頂部、直径 3.0m：乳白の発光パネル（SZ_EmitWhite）と、面取りした枠。
- Ring_LightShaft：天窓の真下、直径 3.0m、高さ 0.1〜9.0m の円筒：
  sz.material("U_SenseZeroFacility_Shaft", base="#FFFFFF", emission="#FFFFFF", intensity=0.12, surface="additive", double_sided=True)
  光の柱が、空気中の微粒子に当たって見えている程度に、ごく弱く。上ほど明るくしたい場合は、baked_material の Emission で縦のグラデーションを付ける。

■ 外殻（Shell_*）
- Shell_Atrium / Shell_Wing_i / Shell_Arrival：各区画の外側を、0.05m の隙間をあけて、厚さ 0.2m で包む。外面は SZ_PaintDarkGrey、内面は SZ_Void。凹凸なし。
</objects>

<unity_integration>
- sz.static_environment()（全体が Static になり、ライトマップ UV も生成される）。
- 当たり判定（sz.collider）：
  - 建物は shape="mesh" で作る（斜めの壁を box にすると、軸に沿った外接箱になり、開口部をふさぐため）。
    - Col_Floor：全区画の床をまとめた1枚
    - Col_Walls：全区画の壁。開口部と、扉の前は空ける
    - Col_SealedEntrance：外扉
    - Col_Dais / Col_Pillar：台座と端末
    - Col_Bench：ベンチ
    - Col_Door_i：扉
  - 天井・観測回廊・ドームには、当たり判定を作らない（届かないため）。
- 入室トリガー（廊下ごと）：半径 16.5m の、幅 2.0 × 奥行き 1.5 × 高さ 2.0m の箱。
    t = sz.collider(<箱>, name=f"Corridor_{i}", shape="box", trigger=True)
    sz.component(t, "CorridorTrigger", values={"gameIndex": i}, refs={"corridorRenderer": f"Wing_StatusLamp_{i}"})
  ※CorridorTrigger は BoxCollider を必須とするため、ここだけは box にする（斜めの廊下では少し大きめの判定になるが、問題ない）。
- ソケット：
    sz.socket("PlayerSpawn", (0, -17, 0), facing=(0, 1, 0))   ※Unity で Player をここに合わせる
- 照明（ソケット＋ sz.component("Sock_...", "Light", values={...})）。値はすべて、Unity の Light のプロパティ名。
  - 待機室の天井パネル ×4：type Rectangle、lightmapBakeType Baked、areaSize "1.1,1.1"、intensity 2.5、color #EEF3F7、shadows Soft（向きは真下）
  - 廊下のライン照明 ×20：type Rectangle、Baked、areaSize "1.15,0.1"、intensity 3、color #F4F6F8（真下）
  - 天窓：type Spot、Baked、spotAngle 40、range 14、intensity 8、color #FFFFFF。天窓の中心 (0, 0, 9.8) から真下へ
  - 回廊のダウンライト：type Spot、Baked、spotAngle 70、range 6、intensity 1.2（真下）
  - 間接照明・誘導ライン・状態ランプは、発光材質だけで表現する（ライトマップの焼き込みで、周囲を照らす）
- Reflection Probe（sz.component("Sock_...", "ReflectionProbe", values={"mode":"Baked","boxProjection":True,"size":"…"})）
  - **Unity の Reflection Probe は回転しない**（箱は常にワールドの軸に沿う）。ソケットは facing=(0,1,0) のままにし、size には「区画を囲むワールド軸の外接箱」を、Unity の軸（X = Blender X, Y = 高さ, Z = Blender Y）で指定する。
  - アトリウム：(0, 0, 4.5)、size "16.4,10.5,16.4"
  - 待機室：(0, −16, 2)、size "8,4,8"
  - 各廊下の中間（半径 13.1m、高さ 1.5m）：size は、その廊下の内寸（幅 2 × 長さ 9.8 × 高さ 3）の外接箱を、di から計算して指定する（廊下ごとに値が違う）
- 三角形の予算：合計 70,000 以下。テクスチャ：baked_material は ScanGate / Pillar / Door / Observer（と、必要なら Shaft）だけ。それ以外は、すべて sz.lib。
</unity_integration>

<depiction>
どう見えるべきか（プレビューで、必ずこれを確認する）。
- 全体：完璧に清潔で、新しい。だが「完成直後の空き家」ではなく、毎日磨かれ続けている施設の静けさ。
  - リアルさは、角の細いハイライト、目地の影、床へのやわらかな映り込み、照明カバーの階調から生まれる。
  - 装飾で埋めない。何も無い面の広さが、威圧感を生む。
- 床：エポキシの床には、照明と開口部が、ぼんやり縦長に映り込む（粗さ 0.3 前後）。鏡のようにはしない。
- 壁：白い塗装の大きな面に、目地のリズムが均等に走る。目地の中は、わずかに暗い（AO）。
- 光の階調：
  - 待機室：最も明るく、白く、影が少ない（病院の診察室の明るさ）。
  - 通路とスキャンゲート：ゲートの白い発光ラインが、暗めの通路の中で浮かび上がる。
  - アトリウム：中央の光の柱が主役。周囲の壁は、柱から離れるほど一段暗くなる。見上げると、黒い観測窓の列が、その光を反射せずに黒く沈んでいる。
  - 廊下：天井の照明が、奥へ等間隔に連なり、突き当たりの扉の状態ラインが小さく光る（行き先の灯）。
- 観測される感覚：黒い窓と観測ユニットは、どの区画からでも、目線を少し上げれば必ず1つ以上視界に入るように配置する。
- 固有色は、このアセットでは使わない（ゲームの色はエンディングで戻る演出なので、ハブは無彩色を保つ）。
</depiction>

<preview_cameras>
sz.preview_camera で次の8台を追加し、すべて確認する。（名前、位置 → 注視点、焦点距離）
1. Spawn：(0, −17, 1.6) → (0, −8, 1.6)、24mm。待機室、閉ざされた扉は背後、正面の奥にゲートが光る。
2. Gate：(0, −11.5, 1.6) → (0, 0, 2.0)、24mm。ゲート越しに、アトリウムの光の柱が見える。
3. AtriumEntry：(0, −7.0, 1.6) → (0, 4, 3.0)、18mm。アトリウムに出た瞬間の全景。
4. AtriumCenter：(0, −1.2, 1.6) → (0, 18, 1.4)、24mm。台座の前から、廊下0の奥の扉を見通す。
5. LookUp：(0.6, −0.6, 1.6) → (0, 0, 9.5)、16mm。見上げた天窓、ドームのリブ、観測窓の列。
6. Wing2：r = 9.0 の d2 上、高さ 1.6m → r = 18.0 の扉、24mm。照明のリズムと突き当たりの扉。
7. DoorClose：r = 16.3 の d1 上、高さ 1.6m → r = 18.0 の扉の中心（高さ 1.4m）、35mm。扉のビス、シール材、状態ライン。
8. Bench：(1.5, −15.5, 1.2) → (−3.8, −15.5, 0.6)、35mm。ベンチと、プレートの刻印の質感。
</preview_cameras>

<done>
- sz.finish が、検証エラーゼロ・予算内で完了する。
- 8枚のプレビューすべてが、建築写真や製品写真として成立している。CG の空き部屋に見えるものが1枚でもあれば直す。
- 自己評価（リアルさ、世界観、機能）で、すべて 8 点以上。
- Unity 連携の一覧（5つの CorridorTrigger の gameIndex と参照先、ソケット、ライトの数、Reflection Probe の数）を報告する。
</done>
</asset>
````

**Unity 側の作業（このアセットを作った後）**
1. HubScene で、仮置きの `Floor`、`Corridor_0〜4`、`Hallway`、`Environment`（FacilityKit で手組みしたもの）を削除する。
2. `Assets/Prefabs/Generated/Hub/SenseZeroFacility.prefab` を、位置 (0,0,0)・回転 (0,0,0) で置く。
3. Player を `Sock_PlayerSpawn` の位置と向きに合わせる。
4. Directional Light を削除する（屋内のため）。
5. Window → Rendering → Lighting で Generate Lighting を押す。

`HubController` と `CorridorPromptUI` は、今のシーンにあるものがそのまま使えます（入室トリガーと UI は自動で見つかります）。

> 2026-10-19 の実装メモ：Unity 側の手順は、メニュー **SenseZero → Scenes → Setup HubScene** にまとめた（手順 1〜4 を自動で行う）。
> 仕様のライトの強さ（2.5 / 3 / 8 / 1.2）では暗すぎたため、シーン側で 6 / 6 / 60 / 5 に上げている。
> 光の柱は、Lit の加算だと照明の映り込みで白い円柱に見えるため、シーン側で Unlit の加算に差し替えている。

---

### R5 観測室（エンディング）※2026-10-19 に方針が決まった。`Docs/EndingPlan.md` を優先する

> 2026-10-19 に作成済み（`Tools/Blender/assets/Room_Observation.py`）。名前と配置は DevStatus.md を参照。
> 決定事項（EndingPlan.md §3・§6）：観測卓は中央 1 台＋端 4 台。中央の席を目立たせる。卓のモニターは、スクリプトで文字を出せる面にする。結末は PASS の数で 3 つ（観測者 / 観測補助 / 被験者（継続））。G01 は半開きの状態も使う。

```
<asset name="Room_Observation" category="Ending" scene="EndingScene">
【用途】
エンディングの空間。5つの検査室の観測窓の裏側にあたる、検査官の席が並ぶ観測室。しかし、席には誰もいない。
被験者が入ると、5つの観測口の上のランプが、ゲームの色で1つずつ灯る（色が戻る演出）。最後に正面の最終扉が開き、白い光に包まれる。
空間全体で「検査されていた自分こそが、観測者だった」という反転を表す。

【構成と寸法】原点は、入口（半円の弦の中央）の床。部屋は +Y 方向に、半円で広がる（半径 8m、天井高 6m）。
- 半円の壁に、4つの観測窓（-72°, -36°, +36°, +72°、幅 2.4 × 高さ 1.4m、下端の高さ 1.2m、奥は SZ_Void）。
- 正面の中央（0°）に、FinalDoor がはまる開口部（3.4 × 4.6m）。その真上に、小窓（1.6 × 0.3m、下端の高さ 4.8m）。合計5つの観測口。
- 各観測口の前に、無人の観測卓（1.8 × 0.7 × 0.75m。暗いモニターのパネル2枚とボタン列）と、斜めに引かれた椅子。
- 照明は、床と壁の境目の、細い間接照明だけ（とても暗く）。
- ソケット：
    PlayerStart (0, 1.5, 0) facing +Y
    sz.socket("FinalDoor", <開口部の床中心>, facing=(0,-1,0), prefab="FinalDoor")
    sz.socket(f"DomainLight_{k}", <各観測口の上>, facing=<部屋の内側>)   ※k = 0〜4
    sz.component(f"Sock_DomainLight_{k}", "Light", values={"type":"Spot", "intensity":0, "range":8, "spotAngle":70, "color":"#FFFFFF"})
- コンポーネント：
    sz.component(None, "EndingController",
        values={"domainColors": "#E0453A;#F0A030;#4CC38A;#8A5CF5;#3D7FF0"},
        refs={"corridorLights": "Sock_DomainLight_0,Sock_DomainLight_1,Sock_DomainLight_2,Sock_DomainLight_3,Sock_DomainLight_4"})

【予算】三角形 12,000 以下。
</asset>
```

---

## 5. シーン側に残る作業（自動化できない部分）

| シーン | 作業 |
|---|---|
| 全ゲームシーン | 部屋の Prefab を (0,0,0) に置く。Player を `Sock_PlayerStart` に合わせる。UI の Canvas（HUD、結果レポート、検査官のテキスト）。Global Volume。Generate Lighting |
| Game_Suikawari | `StrikeRod` の Prefab を、Main Camera の子にする |
| Game_Takkyu | Main Camera を `Sock_CameraMount` に合わせる |
| Game_Wanage | Main Camera（Orthographic）を `Sock_TopCameraMount` に合わせ、`WanageController.topCamera` に割り当てる |
| HubScene | `SenseZeroFacility` を (0,0,0) に置く。仮置きの `Floor`、`Corridor_0〜4`、`Hallway`、`Environment` を削除する。Player を `Sock_PlayerSpawn` に合わせる |

コード側では、`ResultReportUI`、`HUDController`、`ExaminerTextUI`、`CorridorPromptUI`、`Volume`、各 Controller の参照は、**未設定ならシーンから自動で探す**ようにしてあります（2026-10-18）。
