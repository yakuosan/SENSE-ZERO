# SENSE / 0 開発ステータスと再開ガイド

最終更新：2026-10-16。このファイルを読めば、すぐに続きの作業に入れるようにしています。

---

## 1. 全体方針（確定事項）

### ゲーム
- **コンセプト**：無人の感覚検査施設で、被験者 ∅ が、感覚を1つずつ奪われながら、5つの検査（ミニゲーム）を受ける。
- **流れ**：Title → Hub（施設のロビー）→ 5つの検査室（各5フェーズ、リトライは3回まで）→ Ending。
  - Ending では、色と音が戻り、扉が開いて「被験者ID：∅　種別：観測者」と表示される。
- **検査官**：声（テキスト）だけで登場する。最初は事務的で冷たいが、検査が進むにつれて感情がにじむ。

| index | シーン | 奪う感覚 | ゲームの色 |
|---|---|---|---|
| 0 | Game_Suikawari | 視覚（暗闇とソナー） | 赤 #E0453A |
| 1 | Game_Daruma | 聴覚（音なし、目で見るヒントのみ） | アンバー #F0A030 |
| 2 | Game_Gomibako | 距離感（被写界深度のぼかし） | グリーン #4CC38A |
| 3 | Game_Takkyu | 時間感覚（ストロボでコマ送り） | バイオレット #8A5CF5 |
| 4 | Game_Wanage | 奥行き（真上からの平行投影） | ブルー #3D7FF0 |

### 技術
- Unity 2022.3.62f3、URP 14、旧 Input Manager、WebGL を想定。
- **スクリプトの骨組み**：`GameManager`（DontDestroyOnLoad で常駐、PlayerPrefs で保存）、`BaseGameController`（5フェーズの進行、リトライ、レポート）、各ゲームの Controller。
- どのシーンも単体で再生できる。`GameManager.GetOrCreate()` が、GameManager がなければ自動で作るため。

### アセットの作り方
- GPT-6 Astra に、Blender 3.6.23 用の bpy スクリプトを書かせる → Blender で実行 → `~/SenseZero_Export/*.fbx` に書き出す → Unity に取り込む。
- プロンプト集は `Docs/AssetPrompts.md`。毎回、**[共通ブロック] + [個別プロンプト]** を貼る。
  - ハブの建物（HB01〜HB05）のときは、**[共通ブロック] + [環境用の追加ブロック] + [HB0x]**。
- **見た目のルール**
  - 検査器具は、工業製品の形で作る。
  - 色は、白・明灰・暗灰・黒の4色が基本。そこに、ゲームの色を1色だけ、面積10%以下で加える。
  - 顔、汚れ、ポップな色は入れない。
- **マテリアル**
  - マテリアルは数値だけで作り、Unity の URP/Lit で作り直す。
  - 金属らしさは、Unity 側の Reflection Probe と照明で出す。

---

## 2. 現状（2026-10-16 時点）

### コード（`Assets/Scripts`、29ファイル）
- 全体の骨組み、5つのゲームの Controller、UI、Title / Hub / Ending の Controller は、**一通り書いてある**。
- 10/16：Step 1 のコード修正が完了（§3-1〜3、8）。Unity の Roslyn コンパイラで全スクリプトをコンパイルし、エラーがゼロであることを確認済み（Unity エディター上での動作確認はまだ）。

### シーン
| シーン | 状態 |
|---|---|
| TitleScene | ✅ 10/19 に仕上げ（タイトル、メニュー、観測記録の画面、全シーン共通のフェード）。§7 の「タイトル画面の仕上げ」を参照 |
| HubScene | ✅ 10/19 に完成（F00 `SenseZeroFacility` を一体生成、焼き込み済みの照明、入室の扉、説明・状態の UI）。§7 の「ハブシーンの完成」を参照 |
| Game_Gomibako | ✅ 10/18 に完成（部屋 R2、UI、説明、操作）。§7 の「ゴミ箱投げシーンの完成」を参照 |
| Game_Daruma | ✅ 10/18 に完成（部屋 R1、鬼、床マーカー、UI、説明）。§7 の「ダルマシーンの完成」を参照 |
| Game_Suikawari | ✅ 10/18 に完成（部屋 R0、ソナーのワイヤーフレーム表示、UI、説明）。§7 の「スイカ割りシーンの完成」を参照 |
| Game_Takkyu | ✅ 10/18 に完成（部屋 R3、球が遅れて見える方式、ラリー、UI、説明）。§7 の「卓球：ストロボをやめて遅延方式に」を参照 |
| Game_Wanage | ✅ 10/19 に完成（部屋 R4、影で高さを読む輪投げ、UI、説明）。§7 の「輪投げシーンの完成」を参照 |
| EndingScene | ✅ 10/19 に完成（R5 観測室、3 つの結末、観測記録）。§7 の「エンディングの制御と記録の仕組み」を参照 |

### アセット
| ID | アセット | 状態 |
|---|---|---|
| A01 | FacilityKit | ✅ Unity に取り込み済み（`Assets/FacilityKit`、Prefab 7つ）。ただし `Models/untitled.blend` を直接読み込んでいる（§3-6 参照） |
| A02 | ExamDoor_01 | 🟡 FBX は書き出し済み（10/14）。Unity にはまだ取り込んでいない |
| A05 | CeilingLamp | 🟡 FBX は書き出し済み（10/14）。Unity にはまだ取り込んでいない |
| B01 | TestWatermelon | 🟡 FBX は書き出し済み（10/14）。Unity にはまだ取り込んでいない |
| それ以外 | A03 は HB02 に置き換え。A04、B02〜G01、HB01〜HB05 | ⬜ まだ作っていない |

---

## 3. 既知の問題（コード側）

| # | 問題 | 場所 | 影響 |
|---|---|---|---|
| 1 | ✅ 修正済み（10/16）：未設定ならエラーログを出し、1.5秒後に自動で次へ進む。~~`resultReportUI` が未設定だと、何もせず return する~~ | `Assets/Scripts/Core/BaseGameController.cs:102` | フェーズを合格・失敗した後、ゲームが進まなくなる（今のゴミ箱投げがこれ） |
| 2 | ✅ 修正済み（10/16）：`FPSController.Teleport()` を追加し、3か所をこれに置き換えた。~~CharacterController が付いたまま `transform.position` に代入している~~ | `Games/Daruma/DarumaController.cs:57,91`、`Games/Suikawari/SuikawariController.cs:79` | 開始位置に戻すテレポートが、効かないことがある |
| 3 | ✅ 修正済み（10/16）：`BaseGameController.examinerTextUI` に割り当てれば、画面に表示される（未設定のときは従来どおり Log）。~~リトライ時の検査官のセリフが `Debug.Log` に出るだけ~~ | `Core/BaseGameController.cs:118-123` | プレイヤーには、何が起きたか分からない |
| 4 | `hub_visited` が、どこでもリセットされない | `Hub/HubController.cs:12` | 2周目以降、最初のセリフが出ない |
| 5 | 結果レポートの罫線（╔═║）が、今の日本語フォントの SDF に入っているか確認していない | `UI/ResultReportUI.cs` | 罫線が □ に文字化けする可能性 |
| 6 | FacilityKit を `.blend` のまま `Assets` に置いている | `Assets/FacilityKit/Models/untitled.blend` | Unity は、裏で Blender を呼び出して変換している。Blender が入っていない環境や WebGL のビルドマシンでは、壊れる |
| 7 | `DebugClearTest` は一時的な動作確認用 | `Hub/DebugClearTest.cs` | シーンに置いたままだと、クリア状態が書き換わる |
| 8 | ✅ 修正済み（10/16）：Metallic は 0 か 1.0 のどちらかに統一した。~~プロンプト集の金属の設定が、物理的に正しくない~~ | `Docs/AssetPrompts.md:56` | 地金：Metallic 1.0、塗装：Metallic 0 に分けるべき |

---

## 4. これからやること（この順で進める）

### Step 1：コードの修正（Claude が担当、Unity での作業は不要）
- [x] §3-1：`resultReportUI` が未設定の場合は、エラーログを出したうえで、自動で次へ進むようにする。
- [x] §3-2：テレポートするときは、CharacterController を一度無効にしてから移動する（共通の処理として `FPSController.Teleport()` を作る）。
- [x] §3-3：リトライ時のセリフを、`ExaminerTextUI` で画面に出す。
- [x] §3-8：プロンプト集の金属の設定を直す。
- **完了の条件**：Unity でコンパイルエラーがゼロ。ダルマで「見つかった」ときに、開始位置に戻る。
- **状態**：コードは完了。残りは Unity での確認だけ（ダルマのテレポートは、Step 4 でシーンを組んだ後に確認する）。
- **Unity 側の任意の作業**：各ゲームの Controller の `examinerTextUI` に、`ExaminerTextUI` を割り当てる（Step 3 と Step 4 の UI 作業のときに一緒にやる）。

### Step 2：書き出し済みの FBX を Unity に取り込む（ユーザーが担当）
1. `~/SenseZero_Export/` の `ExamDoor_01.fbx`、`CeilingLamp.fbx`、`TestWatermelon.fbx` を、それぞれ次の場所に入れる。
   - `Assets/Models/Facility/`
   - `Assets/Models/Facility/`
   - `Assets/Models/Suikawari/`
2. インポート設定の Materials タブで、**Extract Materials** を実行する。
   - 抽出したマテリアルの Shader を、URP/Lit にする。
   - 名前が `_Status` / `_Diffuser` / `_Core` で終わるマテリアルは、Emission にチェックを入れる。
3. FacilityKit も、`~/SenseZero_Export/FacilityKit.fbx` に置き換える（§3-6）。
   - Prefab のメッシュ参照が切れないよう、**FBX を入れる → Prefab のメッシュを差し替える → .blend を削除** の順で行う。
- **完了の条件**：3つのアセットが、シーン上で正しい向きと大きさで表示される。

### Step 3：ゴミ箱投げを最後まで遊べるようにする
1. GPT-6 Astra で、D01（TestBin）、D02（PaperBall）、D03（ThrowStation）を作り、取り込む。
2. **結果レポートの UI を作る**（`GameCanvas` の下に置く）。
   - `GameCanvas` に `ResultReportUI` を付ける。
     - **注意**：`ResultReportUI` は、`reportPanel` 自体には付けないこと。`Awake` で `reportPanel` を非表示にするため、同じオブジェクトに付けると、`Update` が止まってキー入力を受け付けなくなる。
   - その子に `ReportPanel` を作り、`CanvasGroup` を付ける。中に、TMP のテキストを2つ（`PhaseReportText`、`GameCompleteText`）置く。
   - 次のように割り当てる：`reportPanel`→ReportPanel、`canvasGroup`→ReportPanel の CanvasGroup、`phaseReportText`、`gameCompleteText`。
   - `GomibakoController.resultReportUI` に、`GameCanvas` を割り当てる。
3. **ぼかしの設定**
   - シーンに Global Volume を作り、Volume Profile に Depth of Field を追加する。Mode は Bokeh にする。
   - `GomibakoController.ppVolume` に、その Volume を割り当てる。
4. 紙くずの Prefab のメッシュを D02 に差し替える。D01 の `HitZone` に、Trigger と tag `Trashcan` を設定する。
- **完了の条件**：フェーズ1から5まで進み、ハブに戻る。ホイールでピントが変わる。

### Step 4：ダルマを完成させる
1. GPT-6 Astra で、C01（OniMannequin）、C02（DarumaFieldMarkers）を作り、取り込む。
2. OniMannequin のルートに、`DarumaEnemy` と CapsuleCollider（isTrigger、`Col_Tag` と同じ大きさ）を付ける。
   - 割り当て：`neckBone`→`Neck`、`enemyRenderer`→`SensorBand`、`shadowObject`→`ShadowDisc`、`controller`→DarumaController。
   - **鬼のルートの回転は (0,0,0) にし、そのとき背中がプレイヤー側を向くように配置する**。`DarumaEnemy` は、振り返った後に `rotation = identity` に戻すため。
3. 空の GameObject に `DarumaController` を付ける。
   - 割り当て：`enemy`、`playerStart`（Empty）、`fpsController`、`hudController`（timerBar と crosshair）、`resultReportUI`（Step 3 と同じ構成）。
- **完了の条件**：動いているときに振り返られると、開始位置に戻される。タッチすると合格し、フェーズが進む。

### Step 5：ハブの建物をどう作るか決めて、作る
- 方針を決める（§5-1）。
- HB01〜HB05 を作る場合は、`AssetPrompts.md` の「Unity での組み立て手順（HubScene）」に従う。
- あわせて、`ExaminerTextUI` を配置し、`DebugClearTest` を削除する。

### Step 6 以降
- スイカ割り：B01〜B03、ワイヤーフレーム表示のシェーダー（Shader Graph）。
- 輪投げ：F01〜F03。
- 卓球：E01〜E03。
- エンディング：G01。
- 全体：効果音、フェード（`FadeController`）、検査官の口調がだんだん崩れていく演出。

---

## 5. 決まっていないこと（作業の途中で決める）

1. **ハブの作り方**：今組み始めている FacilityKit の手組みの `Hallway` を続けるか、HB01〜HB05 の建物アセットに置き換えるか。
   - 手組み：自由度は高いが、手間が大きい。
   - HB01〜HB05：見た目の統一感が高い。
2. **質感の画像（ベイク）**：共通の凹凸画像を1枚作るか。主役アセット（C01 / G01 / E03）に、ディテールを焼き込むか。
3. **クリア済みの廊下のシャッター**：HB03 のシャッターを動かすコードを、`CorridorTrigger` に足すか。
4. **2周目の扱い**：エンディングの後、セーブを消すか（`EndingController.cs:70` はコメントアウトのまま）。

---

## 6. 再開するときの確認手順（5分）
1. Unity Hub から、2022.3.62f3 でプロジェクトを開く。
2. Console にエラーがないかを確認する。
3. `TitleScene` で再生 → 任意のキー → Hub に入れるか確認する。
4. `Game_Gomibako` を単体で再生し、§3-1 の止まる現象が再現するか確認する（Step 1 と Step 3 の前の状態の確認）。

---

## 7. 2026-10-18 の変更：アセット制作を Claude Opus 5.5 ＋ 自動パイプラインに移行

- **アセットの作り方を変更**：GPT-6 Astra でスクリプトを書かせて手で貼る方式から、Claude Code（Opus 5.5）が Blender 3.6.23 を自分で実行し、プレビューを見て直す方式に変えた。
- **追加したもの**
  - `Tools/Blender/sz_pipeline.py`：Blender 側の共通ヘルパー（検証、PBR のベイク、マニフェスト、FBX、プレビュー）
  - `Assets/Editor/SZAssetPipeline.cs`：Unity 側の自動インポーター（URP マテリアル、当たり判定、タグ、コンポーネント、参照、ライト、Prefab の生成）
  - `Tools/Blender/assets/_PipelineTest.py`：動作確認用のテストアセット
- **プロンプト集**：`Docs/AssetPrompts.md` を全面的に書き直した（旧版は `Docs/Archive/`）。
- **一時プロジェクトで実測して確認したこと**
  - 軸の向き：Blender +Y が Unity の前方になる。
  - FBX の書き出しの不具合を回避した（2段目以降の子は、平らに書き出してから Unity で組み直す）。
  - ベイクの数値、マテリアル、当たり判定、参照、入れ子の Prefab、ライト。
- **コードの変更**：各 Controller の参照が未設定なら、シーンから自動で探すようにした（BaseGameController、DarumaEnemy、Takkyu の判定、CorridorTrigger、HubController、Gomibako の Volume、StrobeController）。
- **古いものの扱い**：`Assets/FacilityKit`（.blend）と `~/SenseZero_Export/*.fbx` は、旧方式の成果物。新方式のアセットができたら置き換える。
- **次にやること**：AssetPrompts.md §1 の順に、M00 → D01〜D03 → R2（ゴミ箱投げ）から制作する。

### 2026-10-18（続き）：M00 共通マテリアルライブラリ ✅
- **連携**：Claude Code から Blender MCP（ポート 9876）と Unity MCP（MCP for Unity、HTTP `127.0.0.1:8080/mcp`）の両方を操作できるようにした。
  - Unity MCP は、Unity の **Window → MCP for Unity → Toggle MCP Window → Start Server** でサーバーを起動しないと接続できない（Advanced Settings の Auto-Start on Editor Load を使ってもよい）。
- **スクリプト**：`Tools/Blender/assets/MaterialLibrary.py`。16 材質を焼いた（Paint×3、Plastic×2、Rubber、Steel×2、FloorResin×2、AcousticFoam、Accent0〜4）。ガラス・発光・Void は数値のまま。
  - 実行時間は約 100 秒。テクスチャの合計は 22MB（予算 24MB 以内）。
  - プレビュー：`Tools/Blender/previews/MaterialLibrary_library.png`
- **自己レビューで直したこと**
  - 床のコテむらのバンプが強すぎ、しわのある金属箔に見えた → Detail を 1 に下げ、強さを 0.05 → 0.012 にした。
  - 床の骨材の点が出ていなかった → 4D Voronoi は、2D の面がシードの近くを通らず小さな点を作れないため、細かいノイズの山を閾値で拾う方式に変えた。
- **Unity**：`Assets/Art/MaterialLibrary/Materials/` に SZ_* マテリアル 27 個ができた（URP/Lit、`_METALLICSPECGLOSSMAP` / `_NORMALMAP` 有効）。コンソールのエラーはゼロ。
- **注意**：Unity が背景にあると、`SZAssetPipeline` の `delayCall` が走らず、マテリアルが作られないことがあった。そのときは **SenseZero → Asset Pipeline → Rebuild All** を実行する（今回もこれで生成した）。
- **残っている課題**
  - 樹脂のシボと吸音材の孔も 4D Voronoi なので、実物よりは不規則なムラに近い。近くで見るアセットを作ったときに、Unity 上で見て判断する。
  - プレビューの照明では、ヘアラインの異方性の光り方は確認できない（Unity の URP/Lit も等方性）。
- **次にやること**：AssetPrompts.md §1 の 2 番目（A02、A04、A05）。CLAUDE.md の案内どおりに D01〜D03 → R2 を先にする場合は、そちらから。
### 2026-10-18（続き）：D01〜D03（ゴミ箱投げの部品）✅
| ID | スクリプト | 三角形 | テクスチャ | Prefab |
|---|---|---|---|---|
| D01 TestBin | `Tools/Blender/assets/TestBin.py` | 2,032 / 3,000 | Body 1024、Inner 512 | `Assets/Prefabs/Generated/Gomibako/TestBin.prefab` |
| D02 PaperBall | `Tools/Blender/assets/PaperBall.py` | 320 / 400 | 512 | `Assets/Prefabs/Generated/Gomibako/PaperBall.prefab` |
| D03 ThrowStation | `Tools/Blender/assets/ThrowStation.py` | 1,280 / 2,500 | Plate 1024 | `Assets/Prefabs/Generated/Gomibako/ThrowStation.prefab` |
- **Unity 側で確認したこと**（Rebuild All 後、コンソールのエラーはゼロ）
  - TestBin：`Col_Body`（MeshCollider、非 convex、tag Trashcan）、`Trg_HitZone`（convex trigger、tag Trashcan）
  - PaperBall：Rigidbody（mass 0.02、ContinuousDynamic）、`PaperBall`、`Col_Ball`（SphereCollider、tag Ball）
  - ThrowStation：`Sock_ThrowOrigin`、BoxCollider ×3（床プレート、天板、支柱）
- **仕様から変えたこと**
  - TestBin の `Col_Body` にも tag `Trashcan` を付けた。`PaperBall.OnCollisionEnter` は Trashcan 以外に当たると即「外れ」にするので、縁で跳ねてから入る球が外れ扱いになるのを防ぐため。
  - TestBin の Inner は `SZ_PaintLightGrey` ではなく固有材質 `U_TestBin_Inner`（AO 付き）にした。ライブラリ材質には内底の AO を焼けないため。
- **制作中に分かったこと（次のアセットでも注意）**
  - 回転体などを「外側だけの開いた殻」にしてからブーリアンで彫ると、溝や文字の底ができず穴になる。閉じた立体を彫ってから分ける。
  - 文字のカッターを鏡像の写像で曲面に巻くと、面が裏返って EXACT ブーリアンの結果が壊れる。回転だけの写像にする。
  - 大きな面に文字を彫ると、上面が大きな n 角形になり、面取りの傾いた法線が補間されて扇形の陰が出る（法線マップに焼かれる）。ハイポリに Weighted Normal を使う。
  - 3D Voronoi を球面で切ると折り目が曲線になり、紙くずが大理石に見えた。紙の折り目は、平面の集合の min / max で作る。
- **残っている課題**
  - TestBin の緑のリングは、ぼかした状態ではプレビュー上で淡い。ゲームでは R2 の Global Volume に **Bloom** を入れると読みやすくなるはず（R2 で確認する）。プレビュー：`Tools/Blender/previews/TestBin_dof.png`
  - 型番 "SZ-210" と "THROW" は、テクスチャの解像度に対して小さく、近くでないと読めない（ゲームの視距離では問題なし）。
  - ~~PaperBall は角度によって、まだ面が少なく宝石のように見える~~ → 下の「PaperBall の改善」で対応。
  - 古い `Assets/Prefabs/PaperBall.prefab` は残してある。Game_Gomibako の `GomibakoController.paperBallPrefab` は、R2 で `prefab:PaperBall`（新しい生成 Prefab）に置き換わる予定。
- **次にやること**：R2（ゴミ箱投げの部屋）。

#### PaperBall の改善（2026-10-18）
- 形：平面の数を増やし（80×3 ＋ 260）、局所的な短い折り目（尾根と谷）を 60 本重ねた。ローポリはスムーズシェーディングに変えた（フラットだと 320 三角形の辺が陰影に出て、宝石のように見えた）。
- 印刷：八面体写像の座標で描くと、8 つの領域で線の向きが反転して菱形の網目に見えた。そこで、面（形を決めている平面）ごとに罫線の向き・位置・種類（罫線 / 回答枠 / 余白線）を決めてハイポリの面の属性に入れ、BaseColor をハイポリから焼くようにした。線は面の上でまっすぐで、折り目で向きが変わる。
- **`sz_pipeline.py` に追加**：`sz.baked_material(..., color_from_high=True)`。BaseColor を、ハイポリの Emission の色から Selected to Active で焼く（16 サンプル）。ハイポリに発光材質を付けて使う。
- 注意：Blender では、メッシュの属性を追加すると、それより前に取得した属性の参照が無効になる。全部作ってから名前で取り直して書く。
- 残る課題：輪郭は、まだ少し丸い（ローポリ 320 三角形の限界）。

- 2026-10-18 追記：ハブ棟は、部品の組み合わせ（HB01〜05、A02、A05）をやめ、**F00 `SenseZeroFacility` として1アセットで一体生成する**方針に変更した（AssetPrompts.md の F00）。

### 2026-10-18（続き）：ゴミ箱投げシーン（Game_Gomibako）の完成 ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup Game_Gomibako**（`Assets/Editor/SZGomibakoSceneSetup.cs`）。何度実行しても同じ状態になる。元のシーンは `Backups/Game_Gomibako_before_R2_*.unity` に退避した。

- **部屋 R2**：`Tools/Blender/assets/Room_Gomibako.py` → `Assets/Prefabs/Generated/Gomibako/Room_Gomibako.prefab`（8,224 三角形）
  - 中身：柱 22 本＋円形ランプ、梁 10 本＋ライン照明（Rectangle / Baked の Light ×10）、1m ごとの距離ライン（5/10/15m は太線＋緑の印）、観測窓、入口の扉、"02"
  - その他：Reflection Probe、当たり判定、TestBin・ThrowStation・GomibakoController を含む
  - `Sock_Observer` は ObserverUnit（A04）を作ったら Rebuild All で自動配置される。
  - `SZAssetPipeline`：部屋を Static にするとき、ソケットに置いた Prefab（動くゴミ箱）は Static にしないようにした（静的バッチングで動かなくなるため）。
- **操作**（`GomibakoController`）
  - マウスで向き、ホイールでピント、**W/S（↑/↓）で投げる角度 10〜60°**、左クリック長押しで強さ（5〜16 m/s、2.2 秒で最大）
  - 球は、視線の水平方向を角度だけ上へ傾けた向きに、カメラの下中央から出る。
  - 被験者は歩けない（`FPSController.SetMovementEnabled(false)`）。視点だけ動かせる。
  - 投げた球は結果がそろうまで待ってから評価する（以前は最後の球の 2 秒後に固定で評価していた）。
  - 外れた球は 3 秒、入った球は 4 秒で消える。8 秒どこにも当たらない球は「外れ」。
- **UI**（GameCanvas）
  - 右下：THROWS（残り）、FOCUS（ピントの距離）、ANGLE（角度）とバー
  - 下中央：POWER バー
  - 左下：PHASE
  - 中央：照準点、IN / MISS の表示
  - 上中央：フェーズの条件
  - 下：検査官の一言
  - 結果レポート：罫線の文字をやめ、リッチテキストに変更（□ になる問題 §3-5 を解消）
  - 説明パネル：開始時に表示、H キーで再表示（`GomibakoGuideUI`）
  - 一時停止：Esc（検査に戻る / ハブに戻る）
  - フォント：日本語は BIZUDGothic-Bold SDF
- **ポストプロセス**：`Assets/Settings/Gomibako_PostProcess.asset`
  - Depth of Field（Bokeh、f/1.8）、Bloom、Vignette、Tonemapping Neutral
  - 焦点距離はフェーズごとに 35 → 140mm（コード側）。
- **ライト**：`Assets/Settings/Gomibako_Lighting.lighting`（Progressive GPU）で焼く。焼き直すときは Window → Rendering → Lighting → Generate Lighting。
- **ほかに直したこと**
  - `FPSController.cameraRoot` が未設定で、上下を向けなかった
  - Player の Rigidbody を Kinematic にした（CharacterController と押し合うため）
  - フェーズ 1 の合格コメントが「前回比で…」になっていた
- **Play での確認（MCP 経由）**
  - 5m に 18.9% のチャージで入り、IN になる
  - 外れ → 3 回まで再検査
  - 合格 → レポート → フェーズ 2（10m）
  - フェーズ 4 で左右に移動する
  - ぼかしの中で、緑の縁と玉ボケが見える
- **残っている課題・調整ポイント**
  - フェーズ 5（15m・移動・3 投全部）はかなり難しい。30° だと強さの許容が ±1% 程度。必要なら `PhasePassRequired` か `maxThrowSpeed` を調整する。
  - 効果音（clipInBin / clipMiss / clipFocusHit）は未設定（無音）。
  - 実際のマウスとキーボードでの操作感は、まだ人が試していない。

### 2026-10-18（続き）：A04・C01・C02・R1（途中まで）
- **完成**：
  - A04 `ObserverUnit`：1,764 三角形。R2 の天井に自動配置済み。
  - C01 `OniMannequin`：6,070 三角形、2048 × 1 組。胴を 1 本の断面ロフトに変え、玩具っぽさを解消した。
  - C02 `DarumaFieldMarkers`：1,856 三角形。
  - R1 `Room_Daruma`：7,964 三角形。楔形の吸音材が約 1,700 個、観測窓、ステージ、ライン照明 ×5。
  - 上の Prefab は `Assets/Prefabs/Generated/{Facility,Daruma}/` に生成済み（Rebuild All 済み）。
- **未着手（次にやること）**：
  1. ダルマのコード改善
     - 振り返っている 0.5 秒の間、動いたら捕まえる（今は振り返った瞬間だけ判定）
     - 捕まったときの CAUGHT 表示、残り時間の表示
  2. 説明パネルの共通化（`GomibakoGuideUI` → `ExamGuideUI`。ファイル名を変え、.meta の GUID は保つ）
  3. `SZGomibakoSceneSetup` の UI ヘルパーを共通化し、`Setup Game_Daruma` を作る
     - 今の Game_Daruma には Canvas も EventSystem も HUD も無い
     - ステージ（高さ 0.3m）に上がれるよう、CharacterController の stepOffset を 0.35 にする
  4. Game_Daruma の組み直し → Play で確認 → ライトを焼く
- R1 のプレビューは、まだ目視で確認していない（`Tools/Blender/previews/Room_Daruma_*.png`）。

### 2026-10-18（続き）：ダルマシーン（Game_Daruma）の完成 ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup Game_Daruma**（`Assets/Editor/SZDarumaSceneSetup.cs`）。元のシーンは `Backups/Game_Daruma_before_R1_*.unity` に退避した。

- **シーンの組み立てを共通化**：`Assets/Editor/SZSceneSetupCommon.cs`
  - 部屋の配置、プレイヤー（目の高さ 1.6m、cameraRoot、Rigidbody の Kinematic 化）、Volume、屋内の環境光
  - Canvas・EventSystem・HUD と共通 UI（PHASE、条件、結果の一言、検査官、結果レポート、説明パネル、一時停止）
  - ゴミ箱投げのセットアップも、これを使う形に書き直した（結果は前と同じ）。
- **説明パネルを共通化**：`GomibakoGuideUI` → `ExamGuideUI`。`.meta` の GUID を保ってファイル名を変えたので、シーンの参照は切れない。本文は各 Controller が `Show(title, body, firstTime, onClosed)` で渡す。
- **ダルマのコード**
  - `DarumaEnemy`
    - 振り返っている 0.8 秒の間、0.2 秒の猶予の後に動いたら捕まえる（以前は振り返った瞬間だけ判定していた）
    - 合図（首のかしげと影の揺れ）を同時に見せる
    - 再検査で振り返りのパターンが二重に動く不具合を直した
    - 背を向ける向きを、配置された向きで覚える
  - `DarumaController`
    - 説明パネルの表示中は時間を止める（`Time.timeScale = 0`）
    - 捕まったら CAUGHT 表示・検査官の一言・ビネットの点滅、スタート位置へ向きごと戻す
    - TIME UP / TOUCH の表示、残り時間のバーと数字、フェーズの条件（制限時間と合図の有無）
  - `HUDController`：`timerLabel` / `UpdateTimerText` を追加
- **UI**：上に残り時間（アンバーのバー＋ TIME）、中央に照準（動いていると揺れる）、ほかは共通 UI。強調色はゲーム 1 の #F0A030。
- **プレイヤー**：CharacterController の stepOffset を 0.35m にして、高さ 0.3m のステージに上がれるようにした。
- **Play での確認（MCP 経由）**
  - 説明 → 開始 → タイマーが減る
  - 鬼の横に移動 → TOUCH → レポート（スコア 293）→ フェーズ 2
  - 捕まる → スタートに戻る＋ビネット
  - 時間切れ → 再検査（retry 1、時間リセット）
  - 鬼の振り返りのパターンが動いている
- **ライト**：`Assets/Settings/Daruma_Lighting.lighting` で焼く（焼くまで、楔の凹凸は一様な環境光でほぼ見えない）。
- **残っている課題**
  - 「振り返っている間に動くと捕まる」判定は、コードは直したが、実際のキー操作ではまだ試していない（MCP では移動を再現できないため）。
  - 鬼のセンサー帯は、仕様どおり赤（#E0453A）で光る。ゲーム 1 の固有色はアンバーなので、色の扱いは要確認。
  - 効果音は無い（聴覚を奪う検査なので、意図どおり）。

### 2026-10-18（続き）：スイカ割りシーン（Game_Suikawari）の完成 ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup Game_Suikawari**（`Assets/Editor/SZSuikawariSceneSetup.cs`）。元のシーンは `Backups/Game_Suikawari_before_R0_*.unity` に退避した。

- **アセット**
  | ID | スクリプト | 三角形 | 内容 |
  |---|---|---|---|
  | B01 `TestWatermelon` | `TestWatermelon.py` | 2,180 | 四角形ベースの楕円球、子午線の溝 12 本、白と暗灰の帯、赤い赤道帯、台座 |
  | B02 `StrikeRod` | `StrikeRod.py` | 408 | 溝付きの黒いグリップ、白いシャフト、型番 "SZ-100" の印刷、ステンレスの先端 |
  | B03 `ObstacleCube` / `ObstaclePillar` / `ObstacleBarrier` | `Obstacles.py` | 252 / 512 / 156 | 白い樹脂の区画材、暗灰の溝の帯、ゴムの足やキャップ |
  | R0 `Room_Suikawari` | `Room_Suikawari.py` | 5,288 | 床 0.5m・壁 1m の格子、奥の凹曲面、柱型、天井の 1m 角パネル。照明なし |
  - R0 の奥の壁は、半径 12m の凹曲面にした（仕様の 6m だと、幅 12m の壁が半円になり「緩い」と合わないため）。
  - R0 には、ワイヤーフレーム表示の確認用プレビュー `Room_Suikawari_wire.png` を追加した。
- **ソナーのワイヤーフレーム表示（新規）**
  - `Assets/Shaders/SonarWire.shader`（URP、WebGL 対応）
    - ふだんは真っ黒。ソナーの輪が通った所だけ、辺が線で浮かぶ。
    - 線は、三角形ごとの重心座標（UV3）と fwidth で、画面上の太さを一定にして描く。
  - `SonarWireMesh.cs`：実行時にメッシュを三角形ごとに分け、重心座標を入れる。四角形の対角線は描かない（同一平面で最長の辺を共有する 2 つの三角形）。
  - `SonarRevealController`
    - 開始時に、シーンのメッシュをこの表示に置き換える。プレイヤーの子（手元の棒）は除く。
    - 線の色：部屋はグレー、球体は赤 #E0453A、障害物は白。
    - 波は減速しながら広がり、広がりきると消える。
  - `SZAssetPipeline`：Suikawari と Facility の FBX は Read/Write を有効にした（実行時にメッシュを読むため）。
  - 部屋の静的バッチングは、シーンのセットアップで切る。Play 開始時にメッシュが結合されると、置き換えられないため。
- **操作とルール**（`SuikawariController`）
  - 約 0.9m 歩くごとに 1 歩と数え、足元からソナーが出る。以前は 0.25 秒ごとだった。
  - 各フェーズの最初にも、1 回ソナーを出す。
  - 左クリックで打撃棒を振る（`StrikeRodSwing`。Animator ではなくコードで回す）。
  - 当たり判定は、カメラから 2.2m の SphereCast（太さ 0.12m）。
  - 当たると HIT と、球体から大きなソナー → レポート。外すと MISS → 再検査。歩数を使い切ると自動で振る。
  - 説明パネル（表示中は時間を止める）、検査官の一言、フェーズの条件（歩数、ソナーの半径、障害物）。
  - 以前のコードは、HUD を探す前に使って開始時に止まる不具合があった。これを直した。
- **UI**：右下に STEPS と歩数のバー（赤）、中央に照準。手元に打撃棒（カメラの子）と、棒だけを照らす小さなライト。
- **Play での確認（MCP 経由）**
  - 全体を照らした状態で、床・壁・天井の格子と、赤い球体のワイヤーフレームを確認。対角線は出ていない。
  - 球体の手前で振る → HIT → レポート（スコア 1000）
  - フェーズ 4 で障害物 4 つが出る
  - 空振り → 再検査（歩数が戻る）
  - 1m 歩く → 1 歩減ってソナーが出る
- **残っている課題**
  - 実際のキー操作とマウスで、歩数とソナーの間隔・見え方を試していない。Unity が裏に回るとフレームが進まず、MCP からは波が広がる様子を撮れなかった。
  - フェーズ 1 のソナーは 5m なので、スタート地点からは 8m 先の球体が見えない（歩いて近づく前提）。難しすぎる場合は、半径か開始位置を調整する。
  - 足音・ソナー音・打撃音は未設定（視覚を奪う検査なので、音があると手がかりになる。入れるかどうかは要判断）。
  - ResultReportUI の区切り線を短くした（2 行に折り返していたため）。

### 2026-10-18（続き）：卓球シーン（Game_Takkyu）の完成 ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup Game_Takkyu**（`Assets/Editor/SZTakkyuSceneSetup.cs`）。元のシーンは `Backups/Game_Takkyu_before_R3_*.unity` に退避した。

- **アセット**
  | ID | スクリプト | 三角形 | 内容 |
  |---|---|---|---|
  | E01 `TestTable` | `TestTable.py` | 728 | 暗灰の天板と白いライン（2048 にベイク）、鋼管のフレーム、ネットと支柱、紫のリング |
  | E02 `TestPaddle` | `TestPaddle.py` | 584 | 白い楕円のブレード、黒と暗灰のラバー、エッジテープ、指の凹みと "SZ-300" のグリップ |
  | E03 `ServeMachine` | `ServeMachine.py` | 1,332 | 白い箱型の筐体（2048）、通気スリット、上の点検パネル、透明なホッパーと球、紫に光る射出筒、背面の状態ランプ |
  | E04 `TestBall` / `TestBallGhost` | `TestBall.py` | 128 / 80 | 40mm の白い球と、紫の半透明の残像 |
  | R3 `Room_Takkyu` | `Room_Takkyu.py` | 2,184 | 暗い壁と明灰の見切り材、天井の格子とストロボ照明 4 × 5、目盛りだけの円形の装置、プレイエリア |
  - サーブ機は、最初は正面の中央に射出筒が 1 つあり「一つ目」の顔に見えた。そのため、射出筒を下寄り、点検パネルを上寄りに変えた。
- **ストロボの作り直し**（`StrobeController`）
  - 以前は `Time.timeScale` を 0 と 1 で切り替えて、時間そのものを止めていた。これだと全体がスローモーションになり、間隔が長いほど易しくなる。
  - 今は時間を止めず、画面だけを閃光のときに更新する（コマ送り）。
    - 部屋のカメラは RenderTexture に描き、閃光のときだけ有効にする。
    - ラケットは別のカメラ（レイヤー 30）で毎フレーム描き、その奥に最後のコマを貼った板（レイヤー 31）を置く。
    - 閃光の瞬間は、ColorAdjustments の露出を上げた明るいコマを一瞬見せ、通常の明るさのコマに差し替える。
- **ラリーの作り直し**（`TakkyuController`）
  - サーブ：ネットを 8cm 越えて、こちら側の台で弾み、ラケットの付近に来るように速度を計算する。
  - 打ち返し：球がラケットの面を通り抜けたかを幾何的に判定する（ラケットの面の ±11cm × ±12cm）。物理の衝突は保険（`RacketHitReporter`）。
  - 返した球が相手側に届いたら、サーブ機が次の球を出す。床に落ちる、またはラケットの後ろに抜けると MISS で、ラリーが 0 に戻る。
  - 球・台・ラケットに弾む物理マテリアル（反発 0.88）を、実行時に付ける。球の空気抵抗は 0（軌道の計算と合わせるため）。
  - 残像は、コマが更新されるたびに、ひとつ前のコマの位置へ動く。
  - 説明パネル（表示中は時間を止める）、検査官の一言、フェーズの条件（連続回数とコマの間隔）、TIME UP / MISS / CLEAR。
  - サーブの速さは、3 / 4 / 5 / 6 / 7 m/s にした（以前の 9 m/s は、コマ送りの中では見えないため）。
  - `RacketController`：マウスの移動量に Time.deltaTime を掛けていた（フレーム数で速さが変わる）のをやめた。
- **UI**：右下に RALLY、上に TIME、ほかは共通 UI。強調色はゲーム 3 の #8A5CF5。
- **シーン**
  - 固定カメラを Sock_CameraMount に置く。
  - 台の周りにライトプローブ（焼いた明るさを、動く球とラケットに渡す）を置く。
  - ラケットだけを照らすライトを置く。
- **Play での確認（MCP 経由）**
  - ストロボで部屋が映り、ラケットは常に見える。
  - 当たる範囲を広げた状態で、サーブ → 台で弾む → 打ち返し → 次のサーブをくり返し、ラリー 5 でクリア → レポート（スコア 533）。
  - ラケットを外すと MISS → ラリー 0 → 次のサーブ。
- **残っている課題**
  - 実際のマウス操作で、ラケットの動きの速さ（sensitivity 0.012）と、当たる範囲の広さが遊びやすいかを試していない。
  - コマの間隔 0.5 秒（フェーズ 5）は、相当に難しいはず。試して調整する。
  - 効果音（打球音・ミス）は未設定。時間感覚の検査なので、音が手がかりになりすぎないか要判断。

### 2026-10-18（続き）：卓球：ストロボをやめて「遅延」方式に ✅
- **理由**：ストロボは画面全体が 1 秒に 2〜10 回明滅し、目への負担（光過敏性発作の危険。一般に 1 秒 3 回を超える点滅は危険とされる）が大きい。
- **検討した案**：A 映像の遅延 / B 時間の伸び縮み / C リズムの消失 / D 見えない時間。ユーザーと相談して **A** に決めた。
- **新しい遊び方**
  - 目に見える白い球は、実際より遅れた位置に表示される。被験者は「今あるはずの球」を予測して打つ。
  - 紫の半透明の球（TestBallGhost）は、本物の今の位置の手がかりで、フェーズ 1〜3 だけ出す。
  - ラケットと部屋は遅れない。点滅は一切しない。
  - フェーズ：遅れ 0.10 / 0.18 / 0.26 / 0.34（紫なし）/ 0.42 秒（紫なし）。サーブの速さ 3〜5 m/s、連続 5 / 8 / 10 / 12 / 15 回。
- **コード**
  - 新規 `DelayedBallView`
    - 本物の球の位置を記録し、delay 秒前の位置に表示用の球を置く。テレポートは補間しない。
    - 本物の球の見た目は消し、物理だけ動かす。
  - `TakkyuController`
    - ストロボの呼び出しをやめた（`StrobeController` は部屋の Prefab に残るが、開始時に無効にする）。
    - 説明・フェーズの条件の文言を、遅延方式に合わせた。
  - `SZTakkyuSceneSetup`：ラケットをラケット専用のレイヤー（30）に移す（ラケット専用のライトだけが当たるように）。
  - `AssetPrompts.md` の R3 に、変更の注記を入れた。部屋の形・天井の照明（常時点灯）・円形の装置はそのまま。
- **Play での確認（MCP 経由）**
  - 本物の球（紫）より遅れて、白い球が同じ軌道を追う。
  - 当たる範囲を広げた状態で、ラリーが続く（3 回まで確認）。
  - カメラは画面に直接描き、ストロボは無効。
- **残っている課題**
  - 実際のマウス操作で、遅れの大きさと当たる範囲が遊びやすいかを試していない。
  - `StrobeController.cs` は使っていない。消すかどうかは、部屋の Prefab を作り直すときに決める（今は残しても害はない）。

### 2026-10-19：輪投げシーン（Game_Wanage）の完成 ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup Game_Wanage**（`Assets/Editor/SZWanageSceneSetup.cs`）。元のシーンは `Backups/Game_Wanage_before_R4_*.unity` に退避した。

- **アセット**
  | ID | スクリプト | 三角形 | 内容 |
  |---|---|---|---|
  | F01 `RingPole` | `RingPole.py` | 976 | 放射状の溝の台座（512 にベイク）、ゴムのバンパー、目盛り付きのステンレスの軸、青く光る頂上 |
  | F02 `TestRing` | `TestRing.py` | 776 | 外径 0.3m の輪。上面は白、側面と底は暗灰、上面に青い刻み 4 つ |
  | F03 `WanageFloor` | `WanageFloor.py` | 604 | 8 × 8m の床、1m の目地、中心の十字、THROW のプレート、外周のごく弱い発光ライン |
  | R4 `Room_Wanage` | `Room_Wanage.py` | 2,792 | 天井 8m の部屋、+X の壁の横長のスリットと外の発光面、天井の円形のカメラポートと同心円の段差 |
  - **仕様の誤りを修正**：低い光（Sock_Sun）の向きが上向き (−0.978, 0, +0.208) で、床が照らされなかった。下向き (−0.978, 0, −0.208) に直し、AssetPrompts.md も直した。
  - WanageFloor の原点は床の上面なので、ソケットは高さ 0 にした（仕様の −0.05 だと、部屋の床より 5cm 下がる）。
- **遊び方の作り直し**（`WanageController`）
  - 以前のコードは、マウスでポールの位置を指せば必ず入り、チャージも高さも関係なかった。
  - 今の遊び方
    - ポールの高さはフェーズごとに変わる（0.4〜1.0m）。真上の平行投影からはどれも同じ点に見え、高さの手がかりは低い光の影の長さだけ。
    - マウスで方向（床に青い短い線）、W/S・ホイールで POWER（初速 3〜8 m/s）を合わせ、クリックで投げる。角度は 40° で一定。
    - 輪は放物線で飛び、ポールの頂上の高さを下向きに通るとき、輪の内側にポールが入っていれば成功。ポールに沿って台座まで落ちる。
    - 頂上の縁に当たると弾かれ、頂上より低いと横に当たって落ちる。
    - 輪は高いほど大きく見える（高さ 1m で 1.25 倍。平行投影で失われる奥行きの代わり）。
  - 軌道は「投げてからの時間」で直接求め、頂上の高さを通る瞬間も方程式で解く（フレームレートに左右されない）。
  - フェーズ：1：1 本（0.6m）、2：2 本（0.45 / 0.9m）、3：2 本（0.8 / 0.5m、光が弱い）、4：2 本が動く、5：3 本が動く（光がさらに弱く、影が薄い）
  - 必要な成功数を満たした時点でフェーズを終える。合格すると、部屋の中心を軸にカメラが一瞬傾き、高さのある空間が見える。
  - 説明パネル（表示中は時間を止める）、検査官の一言、フェーズの条件、IN / MISS / CLEAR。
- **シーン**
  - Main Camera を平行投影（縦 8.8m）にして、Sock_TopCameraMount に置く。
  - 部屋の壁・天井・床は影を落とさない（8m の壁がスリットの低い光をさえぎり、床に光が届かなかったため）。ポールと輪だけが長い影を落とす。
- **UI**：右下に THROWS（青いランプ 3 つ）、POWER の数字とバー、ほかは共通 UI。強調色はゲーム 4 の #3D7FF0。
- **Play での確認（MCP 経由）**
  - 床が照らされ、背の高いポールほど影が長い。
  - 計算どおりの力（5.56）で投げる → 入る → 合格 → レポート。
  - 背の高いポールに弱い力で投げる → 外れ（MISS）、フェーズは続く。
  - Console に「PlayerLoop が再帰的に呼ばれた」という警告が出た。外部からのスクリーンショット・コード実行を Play 中に重ねたためで、ゲームのコードは関係しないと考えられる。
- **残っている課題**
  - 実際の操作で、POWER の刻み（W/S で毎秒 1.2、ホイールで 0.1）と、入る範囲（余裕 3cm）が遊びやすいかを試していない。
  - 動くポール（フェーズ 4・5）の速さ。

### 2026-10-19：ハブシーン（HubScene）の完成 ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup HubScene**（`Assets/Editor/SZHubSceneSetup.cs`）→ Window → Rendering → Lighting → Generate Lighting（設定は `Assets/Settings/Hub_Lighting.lighting`）。
元のシーンは `Backups/HubScene_before_F00_202610190912.unity` に退避した。

- **アセット F00 `SenseZeroFacility`**（43,640 三角形 / 予算 70,000、検証エラー 0、焼いた材質 5）
  - スクリプトは仕様どおり分割：`Tools/Blender/assets/SenseZeroFacility.py`（main）と `facility/` の layout・kit・arrival・atrium・wings・ring・shell・lighting。
    - 作業中の確認用：`SZ_SECTIONS`（区画を絞る）、`SZ_PREVIEWS`（プレビューのカメラを絞る）、`SZ_SAMPLES`、`SZ_UNITY_PROJECT`（下書きの出力先）。全体の出力は約 8 分。
  - 区画
    - 到着棟：待機室、閉ざされた外扉、インターホン、片持ちのベンチ、SZ-001 のプレート、スキャンゲート（内側に発光ライン、柱に縦スリット）。
    - アトリウム：半径 8m の円形ホール、台座と端末、放射状の誘導ライン、通気グリル、足元の間接照明。
    - 廊下 5 本：パネルの目地、手すり、EXAM プレート、天井のライン照明、観測ユニット、突き当たりの自動引き戸。
    - 上階とドーム：観測回廊と黒い観測窓、ダウンライト、手すり、リブ付きのドーム、天窓と光の柱。
    - 外殻：光漏れ防止の外殻。
  - 円筒の壁は `kit.ring_wall` で作り、開口部の小口が廊下の壁と同じ平面になるようにした（継ぎ目に段差が出ない）。
  - **仕様からの変更**
    - 同じ材質の繰り返し部品は 1 つのオブジェクトにまとめた（観測ユニット 11 台 → `Observer_*`、扉枠 5 枚 → `Wing_DoorFrames` など）。Unity が参照するもの（`Wing_StatusLamp_i`、扉のピボットと引き戸、`Trg_Corridor_i`、`Col_*`）は個別のまま。
    - 外殻は暗灰の 1 材質だけにした（内側の SZ_Void は省略。外からは見えないため）。
    - CorridorTrigger に、扉のピボット（`doorLeft` / `doorRight`）の参照を足した。
- **Unity との連携**
  - 入室トリガー：5 つ。gameIndex は 0〜4、参照先は `Wing_StatusLamp_i` と扉のピボット。
  - ソケット：`Sock_PlayerSpawn` (0, −17, 0)。
  - ライト：40 個（待機室 4、廊下 20、天窓 1、回廊のダウンライト 15）。
  - Reflection Probe：8 個（アトリウム、待機室、通路、廊下 5）。
- **シーンでの調整**（`SZHubSceneSetup`。生成した Prefab は変えない）
  - ライトの強さを上げた：待機室・廊下 6、天窓 60、ダウンライト 5。仕様の値では白い壁が灰色に沈み、天窓の光も床まで届かなかった。あわせて Post Exposure を +0.6 にした。
  - 光の柱は Unlit の加算の材質（`Assets/Settings/Hub_LightShaft.mat`）に差し替えた。Lit の加算では、照明の映り込みまで足されて白い円柱に見えたため。焼き込みでは光をさえぎらない。
  - 目地・文字・小物はライトマップに入れず、ライトプローブ（662 点）で照らす。
  - 引き戸は動くので、静的バッチングから外した。
- **コード**
  - `HubController`：書き直した。
    - GameManager が無ければ作るので、単体でも Play できる。
    - 初回は説明パネル（目的・操作・手がかり）を出し、閉じると検査官の声。H で開き直す。
    - 左上に 5 つの検査の状態（PASS / FAIL / SKIP / ――）を出す。2 回目以降は「残りの検査は N 件」。
    - 入ったときに timeScale と カーソルを戻す。全検査を終えたらエンディングへ移る。
  - `CorridorTrigger`：E で扉が左右に 0.68m 開いてから、検査室へ移る。表示は「[E] EXAM 01 視覚 に入室する」。
  - `PauseMenuUI`：`ReturnToTitle` を足した。ハブの一時停止は「再開する / タイトルに戻る」。
- **Play での確認（MCP 経由）**
  - 説明パネルが出て時間が止まる → 閉じると検査官の声と状態の表示。
  - 廊下 0 の扉の前で入室の表示が出る → 扉が開く → Game_Suikawari へ移る。
  - 検査 0 を PASS にしてハブに戻る → ランプ消灯、トリガー無効、PASS の表示、「残りの検査は 4 件です」。
  - このときに見つけた不具合：検査室で説明パネルを開いたまま戻ると、時間が止まったままだった → HubController の開始時に戻すよう直した（直したあとの Play はまだしていない）。
  - テストで書き込んだ記録（PlayerPrefs）は元に戻した。
- **残っている課題**
  - 幅 3〜4mm の目地と足元の発光帯は、遠くで 1 ピクセルより細くなり、点線のように見える（エイリアシング）。目地を太くするか、MSAA を検討する。
  - 廊下の突き当たり（扉の周り）がやや暗い。
  - `Tools/Blender/assets/facility/lighting.py` のライトの強さは、仕様の値のまま（シーン側で上書きしている）。
  - 実際の WASD・マウスでの歩行（当たり判定の引っかかり、段差）と、WebGL での負荷を試していない。

### 2026-10-19：エンディングの企画が決まった
企画書は `Docs/EndingPlan.md`。要点：
- 反転の意味：5 つの検査は、次の観測者を選ぶ適性検査。検査官は前任の観測者（かつての被験者 ∅）。本来の結末で、プレイヤーは観測者として施設に残る。
- 体験の形：R5 観測室を歩き、卓のモニターで自分の記録を見て、空席に座る（E）と結末が進む。2〜3 分。
- 結末は PASS の数で 3 つ：5 = 観測者、3〜4 = 観測補助、0〜2 = 被験者（継続）。観測者以外のあとは、FAIL と SKIP の検査だけを受け直せる。
- スコアの動機：各検査に前任者の記録を置き、超えると前任者の観測ログが 1 件開く（5 件で検査官の正体が分かる）。S / A / B / C の評価。
- 記録：自己ベスト・評価・観測ログ・結末の到達は残す。今回の結果とハブの初回フラグは、新しく検査を始めるたびに消す。タイトルに「観測記録」。
- 「再観測（高負荷版）」は今回は作らない。
- 決まっていないこと：各検査のスコアの基準（ゲームごとに実測して決める）、観測ログの最終的な文面。
- 次の作業：G01 FinalDoor → R5 Room_Observation → EndingController と記録の仕組み → タイトルの観測記録。

### 2026-10-19：G01 最終扉（FinalDoor）✅
- スクリプト `Tools/Blender/assets/FinalDoor.py` → `Assets/Prefabs/Generated/Ending/FinalDoor.prefab`（2,460 三角形 / 予算 4,500、検証エラー 0）。
- 形
  - 枠：外寸 3.4 × 4.6 × 0.5m。奥へ 3 段で細くなる（開口 3.0×4.36 → 2.7×4.18 → 2.4×4.0）。段付きの断面を逆 U 字の経路に沿って回した、継ぎ目のない 1 つの立体（角は留め）。U_FinalDoor_Frame（2048px）。
  - 引き戸：`DoorPivot_L` / `DoorPivot_R`（扉の奥側の外端の蝶番の軸、回転 0）の子に `Leaf_L` / `Leaf_R`（1.2 × 4.0 × 0.12m、SZ_PaintWhite）と当たり判定 `Col_Leaf_L` / `R`。
  - 合わせ目：隙間 6mm の奥に `SeamLight`（発光 20）。閉じた状態では、この光の線だけが際立つ。
  - `Backlight`：扉の奥 0.3m の発光面と、枠の裏を囲む光の井戸（発光 6）。
  - `DomainLamp_0〜4`：上枠の正面に φ0.08 のランプ 5 つ（SZ_EmitOff）と、ステンレスの縁。
  - `Sock_DoorLight`：扉の奥から観測室へ向く Spot（Realtime、強さ 0）。EndingController が扉の開きに合わせて上げる。
- **開け方**（EndingController で使う）
  - Unity の Y 軸回転で、`DoorPivot_L` を +θ、`DoorPivot_R` を −θ にすると、奥へ開く。
  - 観測者の結末は 70° 前後まで開く。観測補助の結末は数度だけ開け、光を漏らす。
  - 一時シーンで 70° 開いた状態を確かめた：奥の発光面から白い光があふれる。今の `EndingController` の `doorAnimator` は使わず、ピボットを直接回す形に書き直す予定。
- 作業中の問題と対処
  - 1 回目：ハイポリの枠に溝を彫るブーリアンで、重なった箱を 1 つの切り取り形にしたため、ハイポリが空になった。焼き込みの相手が無く、AO が真っ黒になった。
  - 2 回目：溝を 1 本ずつ彫る形に直した。今度は、ハイポリ（面取り 10mm）とローポリ（4mm）の形の差で、AO と法線に筋とうねりが出た。
  - 最終：ハイポリから焼くのをやめた。ローポリに 8mm の面取りを作り込み、AO はローポリ自身から焼く。平らな面が主役の大きな枠では、これがいちばん素直に見える。
- 次：R5 Room_Observation（観測室。中央の卓 1 台＋端の卓 4 台、文字を出せるモニター、FinalDoor のソケット）。

### 2026-10-19：R5 観測室（Room_Observation）✅
- スクリプト `Tools/Blender/assets/Room_Observation.py` → `Assets/Prefabs/Generated/Ending/Room_Observation.prefab`（7,576 三角形 / 予算 12,000、検証エラー 0）。
  - 円筒の壁は `facility/kit.ring_wall` を使った。半円だけを作れるよう、`arc=(φ0, φ1)` の指定を足した（ハブの形は変わらない）。
- 形（EndingPlan.md §6 どおり）
  - 半径 8m・天井高 6m の半円の部屋。暗い床と壁、天井の放射状の梁、床の同心円の目地。
  - 観測口 5 つ：φ = −72 / −36 / +36 / +72° の観測窓（2.4 × 1.4m）と、中央の FinalDoor の開口（3.4 × 4.6m）・その上の小窓。
    - k をゲーム番号として、左から順に割り当てた（k = 0〜4 ↔ φ = −72, −36, 0, +36, +72）。
    - 枠は明灰。暗い中でも、5 つの観測口の輪郭が読める。
  - 各観測口の上に `PortLamp_k`（SZ_EmitOff）と `Sock_DomainLight_k`（Spot、Realtime、強さ 0）。
  - 観測卓：中央 1 台（FinalDoor の正面、半径 5.2m）と、端 4 台（観測窓の前）。モニター 2 枚ずつ。
    - 画面は `Screens_<卓>`（SZ_EmitOff）。文字を出す位置は `Sock_Screen_<卓>_<0/1>`（見る人の側を向く）。卓の名前は C と 0・1・3・4。
  - 椅子 5 脚：中央の席はまっすぐ引かれ、真上に `Sock_SeatLight`（Spot、強さ 0）。端の席は斜めに引かれている。
  - 着席の判定：`Trg_Seat_C` / `Trg_Seat_0・1・3・4`。席の位置と向きは `Sock_Seat<卓>`。
  - 足元の間接照明（ごく弱い発光）、入口の扉（閉じたパネル）、SZ-000 OBSERVATION のプレート。
  - `Sock_FinalDoor` に FinalDoor が入れ子で配置される（Unity で (0, 0, 8)、観測室の側を向くことを確認）。
- プレビューでは、最終扉を読み込み、5 色が灯った瞬間の照明を再現して確かめた（書き出しには含めない）。
- Unity の一時シーンで、扉を開き、5 色と席のスポットを点けた構図を確かめた。
- **次の段階（EndingController）で調整すること**
  - 色のスポット（`Sock_DomainLight_k`）は、強さ 6 では弱い。もっと上げるか、範囲を狭める。
  - SZ_EmitOff のランプは、材質の発光（_EMISSION）がオフのまま。色を灯すときは、材質のインスタンスで発光を有効にする必要がある。
  - EndingController はまだ付けていない（企画書に合わせて書き直してから、部屋の Prefab のコンポーネントとして付ける）。
- 次：EndingController と記録の仕組み（GameManager の自己ベスト・評価・観測ログ・結末の到達、FAIL だけの受け直し）→ EndingScene の組み立て。

### 2026-10-19：エンディングの制御と記録の仕組み、EndingScene の組み立て ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup EndingScene**（`Assets/Editor/SZEndingSceneSetup.cs`）→ Generate Lighting（設定は `Assets/Settings/Ending_Lighting.lighting`）。元のシーンは `Backups/EndingScene_before_R5_202610191331.unity`。

- **記録の仕組み**（`GameManager`）
  - 今回の検査：結果・スコア・クリア数。新しく検査を始めるたびに消す（`StartNewRun`）。
  - 観測記録：自己ベスト・観測ログ・結末の到達。周回をまたいで残し、`ClearArchive` で全部消せる。
  - `ReopenFailed`：FAIL と SKIP だけを未受検に戻す。`EndingTier`：PASS の数で結末を決める（5 / 3〜4 / 0〜2）。
  - `RecordEnding`：本来の結末で `run_finished` を立てる。タイトルは、次の開始時に `StartNewRun` する。
  - 前任者の記録を自己ベストが超えると、観測ログが開く。ハブに戻ったときに検査官が知らせる。
  - **評価の区切りと前任者の記録は仮の値**（`GameManager.GradeThresholds` / `PredecessorScores`）。各ゲームのスコアの計算式から見積もった。実際のプレイの記録で直す必要がある。
- **表示**
  - 検査を終えたときのレポートに、評価・自己ベスト・前任者の記録を足した（`BaseGameController`）。
  - ハブの状態表示に、評価・自己ベスト／前任者の記録・ログの開示（●）を足した。
- **EndingController**（書き直し）と **EndingSeat**（新規）。観測室の Prefab の生成時に、ランプ・ライト・扉・席が自動で配線される。
  - 卓のモニターの内容
    - 中央の卓：1 枚目に自分の記録（5 検査の結果・評価・スコア）、2 枚目に観測ログ 03。
    - 端の卓 k：1 枚目に観測ログ k（開いていなければ、開く条件）、2 枚目に検査 k の記録（今回・自己ベスト・前任者）。
  - 結末
    - 観測者：中央の席 → 5 色が 1 つずつ灯る（「○○を、返却します」）→ 最終扉が 70° 開き白く → 文字 → ハブを観測ユニットの視点で映す（320×180 の低い解像度、周辺の暗さ、REC 表示、13 秒）→ タイトル。
    - 観測補助：中央の席は断られ、端の席に座る → PASS した色だけ灯る → 扉は 5° だけ開く → 文字 → FAIL だけ受け直し。
    - 被験者（継続）：どの席でも断られる → 暗転 → 文字 → FAIL だけ受け直し。
  - `FPSController.SetLookEnabled` を足した（着席の演出中は視点も止める）。
- **画面に出す ∅ は Ø にした**：日本語フォント（BIZ UDGothic の固定の字形セット）に ∅（U+2205）が無く、□ になったため。資料の表記は ∅ のまま。
- **Play での確認（MCP 経由。記録を一時的に書き換えて確かめ、最後に元に戻した）**
  - 全 PASS：モニターの文字 → 着席 → 色が灯る → 扉が開き白く → 観測ユニットの視点のハブ → TitleScene、まで通った。
  - PASS 3：中央の席は「適性：不足。その席は、まだあなたのものではありません。」→ 端の席で結末 → ハブで「再検査を開始します。対象は 2 件です」。廊下は FAIL・SKIP の 2 本だけ開いた。
  - PASS 2：結末の文字「被験者ID：Ø／種別：被験者」→ ハブで「対象は 3 件です」。
- **残っている課題**
  - 観測室がとても暗く、歩くときに卓や床の形がほとんど見えない。環境光や足元の間接照明を、実際の操作で見ながら上げる。
  - 色のスポットは、強さ 18 で卓が色づく程度。部屋全体に色が戻る感じは、まだ弱い。
  - 評価の区切りと前任者の記録は仮の値（上記）。
  - タイトルの「観測記録」の画面（自己ベスト・評価・ログ・結末の一覧、記録をすべて消す）はまだ作っていない。
  - 実際のキー操作（E での着席）では試していない。MCP から同じ処理を呼んで確かめた。

### 2026-10-19：エンディングのデバッグ用の道具
- メニュー **SenseZero → Debug → Ending**（`Assets/Editor/SZEndingDebug.cs`）
  - 3 つの結末で再生、ハブから再生、最後の画面だけ再生、観測ログの開閉、今の記録の表示、記録を元に戻す、記録をすべて消す。
  - 最初に記録を書き換えるとき、元の記録を EditorPrefs に退避する。「記録を元に戻す」で戻る。
- 再生中のキー（`EndingController`、エディターと開発ビルドだけ）：F5 早送り、F6 中央の席へ、F7 端の席へ、F8 結末の切り替え、F9 やり直し。画面の左上に状態を表示する。
- 「最後の画面だけ再生」のため、`HubController` が PlayerPrefs の `debug_observer_view` を一度だけ読む。
- 確認の手順：`Docs/UnityCheck_Ending.md`。
- 動作確認（MCP 経由）：観測補助のメニューで、PASS 3 の状態で再生される。F6 の処理で中央の席の前へ移り、着席の表示が出る。最後の画面だけ再生も動く。記録を元に戻すと、全部 0 の状態に戻る。

### 2026-10-19：EndingScene の落下の修正 ✅
- **症状**：観測室の暗いところで、プレイヤーが落下する場所があった（ユーザーの報告）。
- **原因**：入口の扉（弦の壁の中央、幅 2m × 高さ 3m）は見た目のパネルだけで、当たり判定が無かった。通り抜けると、床の端（奥行き −0.2m）から落ちる。プレイヤーは入口を背にして始まるので、後ろの暗い方へ下がると落ちた。
  - ほかのすき間：観測窓 4 つと扉の上の小窓が、壁の判定に穴のまま開いていた。最終扉の合わせ目は、左右の引き戸の判定が中央で接しているだけだった。どちらも普通は通れない。
- **対処**（`Tools/Blender/assets/Room_Observation.py`。見た目は変えず、当たり判定だけを足した）
  - 入口の扉の位置に、壁の判定を足した。
  - 観測窓 4 つと小窓を、判定でふさいだ。
  - 最終扉の奥（発光面のさらに後ろ）に、判定の板を置いた。扉は奥へ開くが、開くのは着席の演出の中なので邪魔にならない。
  - 部屋の下全体に、一回り大きい床の判定（±9m、上面は床と同じ高さ）を敷いた。
  - `EndingController.FallGuard`：万一、床より 1.5m 下に落ちたら、開始位置（Sock_PlayerStart）に戻す。
- **確認**（Play 中に、MCP から光線を当てて確かめた）
  - 床：±8.9m の範囲を 10cm 刻みで下へ。穴 0。
  - 壁：高さ 0.05〜5.5m、部屋の中の 0.5m 刻みの点から 360 方向へ、約 153 万本。すき間 0。
  - 体の幅（半径 0.35m）の球は、入口でも扉の合わせ目でも止まる。
  - わざと床の下に移すと、開始位置に戻る。
- メモ：Prefab を作り直した直後は、エディター（再生していない状態）の物理に新しいメッシュの判定が登録されておらず、光線の検査が当てにならなかった。判定の検査は Play 中に行う。

### 2026-10-19：タイトル画面の仕上げ ✅
**組み直し方**：Unity のメニュー **SenseZero → Scenes → Setup TitleScene**（`Assets/Editor/SZTitleSceneSetup.cs`）。元のシーンは `Backups/TitleScene_before_archive_202610191445.unity`。
- それまでの TitleScene には、画面の UI が 1 つも無かった（タイトルの文字も PRESS ANY KEY も無い）。
- **フェード**：シーンに FadeController が無いとき、GameManager が起動時に最前面の黒い全面を自分で作る（`FadeController.CreateRuntime`）。どのシーンの切り替えもフェード（0.6 秒）になった。
- **画面**（3D のものは置かない、無彩色の静かな画面）
  - タイトル：SENSE / 0、施設名、5 つの点。本来の結末に到達すると、5 つの点がゲームの色で灯る（色が戻ったしるし）。
  - PRESS ANY KEY → メニュー。項目は記録の状態で変わる。
    - 周回の途中：「検査を再開する／最初から検査する／観測記録」
    - それ以外：「検査を始める／観測記録」。本来の結末のあとに選ぶと、新しい周回になる。
  - 操作：↑↓・W S で選ぶ、Enter・Space・クリックで決める（マウスを乗せても選べる）。Esc で戻る。
  - 観測記録：5 検査の自己ベスト・評価・前任者の記録（超えたら「超えた」）、観測ログ 5 件（開いていれば文面、閉じていれば条件）、到達した結末 3 つ。
  - 記録をすべて消す：確認の画面つき（`GameManager.ClearArchive`）。
- コード：`TitleController` を書き直した。`HoverSelect`（マウスが乗ったら知らせる）を足した。
- **Play での確認（MCP 経由。記録を一時的に書き換え、最後に元に戻した）**
  - タイトルがフェードで現れ、到達済みなので 5 つの点が色で灯る。
  - メニュー → 観測記録 → 確認の画面 →「やめる」→「戻る」→ メニュー。
  - 「検査を始める」：今回の結果だけが消え、自己ベスト・ログ・結末の到達は残る。フェードを経てハブへ移り、説明パネルが最初から出る。
- 残っている課題
  - 実際のキーとマウスでの操作は試していない（同じ処理をコードから呼んで確かめた）。
  - 「記録をすべて消す」の実行（消える処理そのもの）は、テストの記録を守るため、Play では押していない。処理は GameManager.ClearArchive。

### 2026-10-19：観測室の明るさと、色が戻る演出の調整 ✅
- **測り方**：Play 中に、入口から正面・入口から左・左の卓の前・足元の 4 か所でカメラの映像を 320×180 に描き、平均の明るさとほぼ黒（0.03 未満）の画素の割合を出した。
  | | 調整前 | 1 回目 | 最終 |
  |---|---|---|---|
  | 平均の明るさ | 0.003〜0.014 | 0.017〜0.052 | **0.028〜0.065** |
  | ほぼ黒の画素 | 93〜99% | 78〜93% | **70〜80%** |
  - 最終でも黒が 7〜8 割残るのは、黒いガラスの観測窓と暗灰の壁のため（狙いどおりの黒）。壁の曲面・窓の枠・卓・椅子・足元の光の線は読める。
- **変えたこと**
  - 足元の間接照明の発光：0.8 → 5.0（`Room_Observation.py`、焼き込みで床と壁の下部に光が回る）。
  - 各卓のモニターの前に、焼き込みの点光源 `Sock_DeskGlow_<卓>` を足した（強さ 1.6、距離 4m、冷たい色 #A8BCC8）。卓のまわりにだけ光だまりができる。
  - 環境光：0.07 → 0.17（`SZEndingSceneSetup`）。
  - 色のスポット：距離 9 → 14m、角度 70 → 110°、強さ 18 → 28（`EndingController` が開始時に設定）。
  - ランプが 1 つ灯るたびに、環境光にその色を少し足す（`ambientTintPerLamp` 0.045）。卓だけでなく、床と壁にも色が戻っていく。シーンを出るとき（エディターで再生を止めたときも）、環境光を元に戻す。
- **確認**：本来の結末で、5 色が灯ったときに、床に 5 色の光だまりができ、壁と窓の枠も色づく。
- **気づいたこと（原因は未解明）**：Rebuild All のあと、開いているシーンが一度 Game_Gomibako に変わっていた。EndingScene の組み立てと焼き込みが、違うシーンで空振りした。Game_Gomibako を開くコードは、そのシーン自身の組み立てメニューにしか無い。焼き込みの前に、開いているシーンを確かめる。

### 2026-10-19：改善 7 項目（フォント・難しさ・UI・説明書・卓球・段階制・音）✅
企画は `Docs/ImprovementPlan.md`、確認の手順は `Docs/UnityCheck_Improvements.md`。

- **卓球のカメラ（#5）**：原因は、カメラがラケットの 0.65m 後ろ・12° 下向きで、球がラケットの面を通る高さ（台の反発 0.88 から計算して約 1.03〜1.15m）が画面の下のほうに映っていたこと。
  - カメラを (0, 1.55, 2.25)・21.5° 下向きにした（`SZTakkyuSceneSetup`、シーンにも反映）。
  - 計算上の映り方：球が通る高さ 1.1m は画面の下から 45%。サーブ機は 72%。
- **フォント（#1）**
  - 本文：Noto Sans JP。可変フォントの既定の太さは Thin（100）だったため、fontTools で Regular（400）と Light（300）の通常のフォントを書き出した（`Assets/Fonts/NotoSansJP/`）。
  - 英数字：IBM Plex Mono（ユーザーの許可を得てダウンロード、OFL。`Assets/Fonts/IBMPlexMono/`、OFL.txt つき）。
  - 使い分けは `SZSceneSetupCommon.PickFont`：英数字だけ → 等幅、64px 以上の日本語 → Light、ほか → Regular。
  - 全シーンの 118 個の文字を、メニュー **SenseZero → UI → Apply Fonts To All Scenes** で入れ替えた。TMP Settings の既定のフォントも Noto Sans JP にした。入れ替え前の全シーンは `Backups/Scenes_before_fonts_*` に退避。
  - Noto Sans JP には ∅ があるので、画面の記号を Ø から ∅ に戻した。
- **段階制（#6）**：`BaseGameController` を書き換えた。
  - 段階をクリアすると次へ進む（結果の画面なし）。落とすとミスで、同じ段階をやり直す。ミス 3 回で終了。段階 3 に届けば PASS。SKIP は無くなった。
  - 5 つのゲームは、段階ごとの表を `Idx(段階)` で引き、段階 5 より先は `Over(段階)` に応じて厳しくする。
  - 結果のレポートは 1 枚（`ResultReportUI.ShowExamResult`）。HUD の左下は「STAGE nn」と、ミスの印 ●○○。
  - 確認（輪投げ、MCP 経由）：クリア → STAGE 02 → STAGE 03（検査官「基準に到達しました」）→ ミス 3 回 → 「到達 STAGE 03、PASS」のレポート。
- **難しさ（#2）**：企画書の初期値を入れた。
  - スイカ割り：歩数 25〜12。ダルマ：40〜25 秒。
  - ゴミ箱・輪投げ：3 投中 1 投で合格。輪投げは、入る範囲の余裕を 4.5cm に広げた。
  - 卓球：続けて 3〜8 回、遅れ 0.08〜0.32 秒、球を 2 割遅く。
  - 評価の区切りと前任者の記録は、段階制のスコアに合わせて見積もり直した（仮の値）。
- **UI（#3）**
  - 計器の部品を作った（`SZSceneSetupCommon`）：Readout（小さな見出し＋大きな等幅の数字）、Bar（目盛りと針のあるゲージ）、Segments（残りの投数の区切り）、ArcGauge（弧の目盛りと針。ゴミ箱の ANGLE）。
  - 5 つの検査とハブの UI だけを、メニュー **SenseZero → UI → Rebuild Game UI (All)** で組み直した。部屋・照明・ライトプローブには触れない。
  - HUD のあとに検査官・レポート・説明・一時停止を手前に戻す処理（`RaiseOverlays`）を足した。
- **説明書（#4）**：`GuideText.Build` で、全ゲームとハブの説明書を共通の形にした。
  - 形は「感覚の一言 → 目的 → 操作（キーの図）→ 手がかり → 検査の進み方」。
  - カードを大きくし、本文は 28px を上限に自動で縮める。
  - キーの図の地は、半透明の明るい色。TextMeshPro の強調表示は文字の上に塗られるので、不透明だと文字が隠れたため。
- **音（#7）**：`Tools/Audio/synth.py` で、効果音 23 個と BGM 7 曲を numpy だけで合成した（`Assets/Resources/Audio/`）。
  - BGM は聞こえ方の大きさを -20 dB にそろえた。ステレオの広がりは高い音だけに付けた（低い音まで遅らせると、モノラルの再生で打ち消し合ったため）。
  - `SZAudio`（新規）：シーンをまたいで残り、シーン名から BGM を選んで 1.5 秒で入れ替える。効果音は `SZAudio.Play(Sfx.…)`。ダルマでは鳴らさない。
  - 取り込みの設定は `SZAudioImport` が自動で付ける（BGM は Vorbis、効果音は ADPCM で読み込み時に展開）。
  - 確認：タイトルで Title、ハブで Hub が鳴り、ダルマでは無音。
- **残っている課題**
  - 実際の操作で、難しさの手応えと音量のバランスを確かめていない。
  - 評価の区切りと前任者の記録は仮の値。遊んだスコアで直す。
  - Noto Sans JP のライセンスの文（OFL）は、まだプロジェクトに入れていない（配布の前に入れる）。
  - MCP からの再生中の操作で「PlayerLoop が再帰的に呼ばれた」が出ることがある（外からの操作が原因と見ている）。

### 2026-10-19：遊んだ結果の指摘と、ゲーム性の作り直しの企画
企画は `Docs/GameplayRedesign.md`。
- **卓球の不具合を修正**：サーブの球がネットの上端に当たり、手前に飛んでこなかった。
  - 原因：物理の 0.02 秒刻みで、球が計算より約 8cm 低く飛んでいた。球を 2 割遅くしたことで表に出た。
  - 対処：初速に刻みのずれを打ち消す補正を足し、ネットの上の余裕を 12cm にした（`TakkyuController`）。
  - 確認：調査用のスクリプトで、手前の台で弾んでプレイヤーへ飛んでくること、打ち返せることを確かめた（調査用のスクリプトは削除済み）。
- **ゲーム性の作り直し（決定、未実装）**
  - 原因の見立て：失敗から学べる情報が無い（ずれが分からない、操作に再現性が無い、代わりの手がかりが弱い）。
  - ダルマ：光の唱え声（10 個のランプ）＋大きな予備動作、段階 4〜はフェイント。
  - スイカ割り：右クリックのピンで、スイカからのエコー（左右と遅れ）を聞く。ソナーで見えた輪郭が薄く残って地図になる。
  - ゴミ箱：強さを目盛りの切り替えにして再現できる投げに。外れたらずれを表示、投げの記録を残す。
  - 輪投げ → クレーン：真上の視点で、影と大きさの変化から高さを読み、ちょうどの高さでつかむ。

### 2026-10-19：ダルマの作り直し（GameplayRedesign.md §1、実装済み）
- **ChantBoard（C03、新規アセット）**：`Tools/Blender/assets/ChantBoard.py`。6 × 1m の暗灰の板に、ランプ 10 個（φ0.32）と「だ る ま さ ん が こ ろ ん だ」。2,766 三角形。
  - `Room_Daruma.py` に `Sock_ChantBoard`（奥の壁、高さ 3.4m）を足し、Rebuild All で部屋に付いた。
  - 部屋のライトマップを焼き直さずに済むよう、静的にはしない（ライトプローブで照らす）。
  - `ChantBoard.cs`：`SetLit(個数)` で先頭から #F0A030 で灯す。振り返りの間は `SetAllBright` で全部を強く灯す。
- **DarumaEnemy の作り直し**：唱え声（ランプが 1 つずつ灯る）→ 予備動作（体を 35° ひねり、首が先に 30° 回る）→ 振り返り（0.25 秒）→ 1.2 秒見る（猶予 0.2 秒のあとに動いたら捕まる）→ 背を戻す（0.4 秒）。
  - 唱え声の進み方は毎回「一定・加速・減速・終盤で急に速く」から選び、段階の `variance` で混ぜる。
  - 段階 4〜：唱え声が途中で 0.7〜1.3 秒止まるフェイント（確率 0.4 / 0.5）。段階 6〜：予備動作を途中でやめて、唱え声の終わり 3 文字を唱え直すフェイント（0.25 + 0.05 × 段階 5 を超えた数、最大 0.5）。
  - 表（`DarumaController`）：唱え声の長さ 4.2〜5.0 秒（段階 1）→ 3.0〜4.2 秒（段階 5）、段階 6〜は 0.95 倍ずつ短く。予備動作 0.6 → 0.4 秒。制限時間は 40〜25 秒のまま。
  - 確認用に `logStates`（インスペクタ）を足した。オンにすると状態が変わるたびに Console に出る。
  - 確認（再生、段階 1）：唱え声 4.86 秒 → 予備動作 0.6 秒で向き 325°（-35°）→ 0.25 秒で 180°（プレイヤーの方）→ 1.2 秒後に背を戻す → 1 秒後に次の唱え声。ランプは 6/10 などと進み、振り返りで全部が強く灯る。
- **HUD**：残り時間の数字が段階の表示（STAGE 01）と重なっていたので、ゲージの右に並べた（`SZDarumaSceneSetup.BuildDarumaHUD`）。Rebuild Game UI (All) で反映し、画面で重ならないことを確かめた。
- **唱え声を速くした（ユーザーの指摘「簡単すぎる」）**：約 3 割速くした。唱え声の長さは段階 1 が 3.0〜3.6 秒、段階 5 が 2.0〜2.8 秒（前は 4.2〜5.0 秒、3.0〜4.2 秒）。
  - 確認（再生、段階 1）：3.53 秒、3.24 秒。予備動作と振り返りは前と同じ。
- **残り**：実際に遊んで、予備動作が読めるか、唱え声の速さの幅が妥当かを確かめる。次はゴミ箱（§3）。

### 2026-10-23：各検査のテーマと内容の練り直し（決定、未実装）
比較は `Docs/ThemeRework.md`、決定は `Docs/GameplayRedesign.md` §0.5・§2・§3・§5。
- 全体の軸：5 つの検査は「観測者の 5 つの技術」（記憶・予兆・較正・予測・推定）。検査官の台詞と観測記録に技術の名前を出す。
- スイカ割り：エコー案をやめ、「一度だけ見る」（段階の始めに照明が一瞬点く → 暗闇を歩く → 振ったら歩いた跡とずれを見せる）。
- ゴミ箱：決定済みの案に「ピントの針（数字なし）」と「距離が 1 投ごとに変わる」を足す。
- 卓球：打球音は遅れずに鳴らす。取りこぼしたら「0.12 秒 遅い」と出す。
- ダルマ・クレーンは今の案のまま。
- 実装の順番：ゴミ箱 → 卓球（小さな追加）→ スイカ割り → クレーン。
- 物語とのつながり（同日決定、未実装。EndingPlan.md §6.5、ThemeRework.md §4）：項目名（計測項目：記憶 など）を検査の始め・結果・ハブに出す／観測室のランプに項目名／最後の画面を 5 つの検査と同じ条件の視界に／観測ログを書き直す／検査官の一言に「自分も同じだった」をにじませる。

### 2026-10-24：ゲームクリエイター甲子園向けの企画書（PDF）と動画
- 出力：`Docs/Pitch/SENSE0_企画書.pdf`（16:9、19 ページ）と `Docs/Pitch/video/`（MP4、1920×1080、30fps）。ダイジェスト（72 秒）が 1 本と、待機室・スイカ割り・ダルマ・ゴミ箱・卓球・エンディングが 1 本ずつ。
  - 元の HTML は `Docs/Pitch/SenseZero_Pitch.html`、画像は `Docs/Pitch/img/`、録画したコマは `Docs/Pitch/raw/`。
  - PDF は Chrome のヘッドレス印刷で書き出す。
- 構成は参考の企画書にならった（表紙、目次、ターゲット、コンセプト、世界観、概要、5 つの検査、画面、エンディング、サイクル、アート、動画、裏表紙）。表紙の企画者名は「〇〇〇〇〇〇」のまま空けてある。
- 撮影用に足したもの
  - `Assets/Editor/SZPitchCapture.cs`：メニュー SenseZero → Pitch → Game View 1080p で、Game ビューを 1920×1080 に固定する。
  - `Assets/Scripts/Debug/SZFrameRecorder.cs`：再生中の画面を 1 コマずつ JPG に書き出す。Time.captureFramerate を使い、シーンをまたいでも続く。
  - `Assets/Scripts/Debug/SZDemoBot.cs`：撮影中に毎フレーム呼ばれる自動操作の入れ物。
  - `EndingController.HideDebugGUI`：撮影中だけ、左上のデバッグ表示を消す。
  - 3 つの Debug スクリプトは製品のビルドにも含まれる（害は無い）。気になる場合は、配布の前に `#if UNITY_EDITOR` で囲むか削除する。
- MCP サーバーは Unity から起動しなかったため、`uvx --from "mcpforunityserver==10.3.0" mcp-for-unity --transport http --http-url http://127.0.0.1:8080 --project-scoped-tools` で起動した。
- 未実装の機能（スイカ割りの一瞬の光、ゴミ箱のピントの針、卓球の打球音、クレーン）は、企画書では「コンセプト図」「企画段階」と書き分けた。
- 2026-10-25：企画書を、情報量を絞った版に作り直した（19 → 15 ページ）。
  - 各検査のページは「一言・奪う感覚・手がかり・遊び方・上達」だけにした。
  - プレイ動画のページと、ゲーム画面のページは外した。
  - 前の版の HTML は `Docs/Pitch/SenseZero_Pitch_v1.html` に残してある。動画ファイル（`Docs/Pitch/video/`）もそのまま残してある。
- 2026-10-25：企画書を完成とした。
  - 表紙の企画者の行を削除し、エンディングの「被験者」の古い画面は文字の組版に差し替えた。
  - 提出物：`Docs/Pitch/SENSE0_企画書.pdf`（15 ページ、約 5.9MB）と `Docs/Pitch/SENSE0_サムネイル.jpg`（1920×1080、131KB）。
  - 応募要項（企画書部門）の条件は満たしている：PDF は 10MB 以下、サムネイルは 16:9・2MB 以下。
  - 応募フォームの「自チームで制作していない部分」に、AI の使用箇所を書く必要がある。この企画書の文章とレイアウト、3D アセットのスクリプト、BGM と効果音、ゲームのコードが当たる。
  - 締切：エントリーとチーム登録は 2026-10-31 16:59、作品の提出は 2026-11-07 16:59。
- 2026-10-27：企画書部門への提出が完了（ユーザーが提出）。完成までの順番は `Docs/Roadmap.md` にまとめた。

### 2026-10-27：WebGL ビルド（Roadmap 段階 0、ゲーム部門の準備）
- **片付け**
  - 旧方式の `Assets/FacilityKit/` と `Hub/DebugClearTest.cs` は、どこからも参照されていなかった。削除はせず、プロジェクト直下の `Archive/`（Unity の外）へ移した。
  - 撮影用の `SZFrameRecorder` と `SZDemoBot` を `#if UNITY_EDITOR` で囲み、製品には含めないようにした。
- **ビルド**：`Assets/Editor/SZBuild.cs`
  - メニュー SenseZero → Build → WebGL。Unity を閉じた状態なら、コマンドラインからも動く（ファイル先頭のコメントを参照）。
  - 設定：Gzip 圧縮＋展開のフォールバック（公開先のサーバーを選ばない）、WebGL 2、キャンバス 1280×720、例外は明示的なものだけ。
  - 出力は `Builds/WebGL`（43.3MB）。1 回目は約 6 分、2 回目は 20 秒。警告・エラーはなし。
- **ページのひな形**：`Assets/WebGLTemplates/SenseZero`
  - 背景は暗い色で、16:9 のままウィンドウに収める。
  - 描画は 1 倍（devicePixelRatio = 1）にした。Retina 画面では 2 倍の 2560×1440 で描いて重くなるため。
  - 下の帯に「クリックで操作開始 / Esc でマウスを解放」と全画面のボタンを置いた。
- **確認**：アプリ内のブラウザで、読み込み → タイトル → メニュー → 待機室（照明・説明書・状態表示）まで動いた。
  - コンソールのエラーは、アプリ内ブラウザに特有のマウスの固定（pointer lock）の 1 件だけ。
  - 描画の速さと、通しのプレイは、普段のブラウザでは未確認。
- **提出物**：`Builds/Submission/`
  - `SENSE0_WebGL.zip`（45MB）
  - `SENSE0_SourceCode.zip`（スクリプト、エディター拡張、シェーダー、ひな形、ProjectSettings、Packages、Blender とサウンドの生成スクリプト）
  - `SENSE0_紹介動画.mp4`（ダイジェスト、72 秒）
  - `SENSE0_サムネイル.jpg`

### 2026-10-27：ブラッシュアップ（ゲーム部門の提出前。企画どおりの作り直し 4 検査＋物語）
Unity を閉じたまま、コマンドライン（batchmode）でコンパイル・シーンの組み直し・WebGL ビルドまで行った。コンパイルエラーはなし。**実際の操作での確認はまだ**。
- **ゴミ箱**（`GomibakoController`・`PaperBall`・`SZGomibakoSceneSetup`）
  - 強さは A/D で POWER 1〜10（5.5〜18 m/s）、角度は W/S で 2.5° 刻み、クリックで投げる。乱数は入れない（回転も固定）。
    - 計算で、3〜17.5m のどの距離にも、ゴミ箱の口（±18cm）に入る組み合わせがあることを確かめた。
  - ピントの計器は、数字の無い針にした。針の位置は 0〜40 の目盛りで、距離とは比例しない（1.6 乗）。
  - 外れたら、着地点に緑の印を残し、「1.2 m 手前　0.4 m 右」を出す。左に投げの記録（ピント・角度・強さ・結果）を 8 件まで並べる。
  - ゴミ箱は 1 投ごとに ±1m 動く（往復する段階を除く）。
  - 得点は「入った数 × 段階 × 100」に、1 投目で入れたら「段階 × 50」を上乗せ。
- **卓球**（`TakkyuController`）
  - 台で弾む音とサーブの音を、遅れずにその瞬間に鳴らす。
  - 空振りしたら、ラケットが本物の球の「何秒前／何秒後」の位置に合っていたかを探し、「0.12 秒　遅い」と出す。どの時刻にも合わなければ、通り抜けた位置の左右・上下のずれを出す。
- **スイカ割り**（`SuikawariController`・`SonarRevealController`・`SonarWire.shader` の `_SonarFlash`）
  - 段階の始めに部屋全体が一瞬だけ見える（2.0 → 0.8 秒）。
  - 振ったあと部屋が見え、歩いた跡の線と「スイカは 0.8 m 先・0.3 m 右」を出す。
- **クレーン**（`Games/Crane/CraneController.cs`、`SZCraneSceneSetup`。メニュー SenseZero → Scenes → Setup Crane (Game_Wanage)）
  - Game_Wanage の WanageController を止め、ポールを隠した。部屋・真上のカメラ・低い光はそのまま使う。
  - 台・箱・アームは、共通の材質と Unity の基本形状で実行時に組み立てる。
  - 遊び方：WASD で動かす → 押している間下りる → 離した高さでつかむ。
  - 判定：箱の上面からヘッドまでが「つかめる幅」（8 → 4.5cm）の中ならつかめる。箱に当たったら失敗。失敗したら「2.4 cm 高い」などを出す。
  - アームは下りるほど大きく見える（平行投影の奥行きの代わり）。
  - 表示名は CRANE、HUD は TRIES の 3 つの印。GameMode.Crane を足した。
- **物語**（EndingPlan.md §6.5）
  - 計測項目の名前（記憶・予兆・較正・予測・推定）を、`GameManager.SkillNames` にまとめた。検査の始めの一言、結果レポート（取得を確認／取得できず）、ハブの状態表示に出す。
  - 観測室：ランプのたびに「計測項目：〜」。5 つのあとに「記憶、予兆、較正、予測、推定。……それが、観測者の目です。」
  - 最後の画面を、5 つの検査と同じ条件の視界にした（真上寄り・約 4.5 コマ／秒の更新・浅いピント・無音・ときどき途切れる）。
  - 観測ログ 5 件を書き直した。
  - 検査の終わりの一言：2 件目は「……私も、……いえ。」、3 件目以降は「……私も、同じ部屋で止まりました。」などをにじませる。
- WebGL ビルドは 43.4MB。読み込み → タイトルまでは確認した。

### 2026-10-27：ブラッシュアップの動作確認（Unity エディター、MCP）
MCP の接続が切れていたため、サーバー（http://127.0.0.1:8080/mcp）に直接つなぐ小さなクライアントで操作した。
- **ゴミ箱**：OK。
  - わざと弱く投げると「1.4 m 手前」と出て、緑の印と記録が残った。計算どおりの角度 60°・P02 で投げると IN。
  - 見つけて直した不具合：古い長押し方式の強さ（5〜16 m/s）がシーンに保存されていて、新しい値を上書きしていた。`SZGomibakoSceneSetup` がシーンに 6〜20 m/s を書くようにした。
  - あわせて、実測に合わせて強さの幅を 6〜20 m/s にした（3〜17.5m のどの距離にも入る組み合わせがある）。
- **卓球**：OK。遅れて見える球をそのまま追うと「0.08〜0.10 秒　遅い」と出た（段階 1 の遅れは 0.08 秒）。
- **スイカ割り**：OK。
  - 段階の始めに部屋全体とスイカが見える。外すと部屋が見え、「スイカは 2.9 m 先・0.2 m 右」と出て、歩いた跡（18 点）が表示された。
  - 直したところ：検査官の一言の「計測項目：〜」を、改行して別の行にした。
- **クレーン**：OK。高すぎる位置で離すと「12.0 cm 高い」で MISS、ちょうどの高さで CATCH。床に残っていた輪投げの「THROW」の印は、`SZCraneSceneSetup` で隠すようにした。
- **結果レポート**：「計測項目　推定　取得できず」の行と、4 件目の検査官の一言（にじむ台詞）が出た。
- **最後の画面**：真上寄りの角度・浅いピント・無音・周辺の暗さを確かめた。テストで書き換えた記録は「記録を元に戻す」で戻した。
- **注意**
  - WebGL の設定で runInBackground を false にしたため、Unity が裏にあるとエディターの再生も止まる。MCP で確かめるときは、再生中に `Application.runInBackground = true` にする。
  - ビルドし直した（43.4MB、警告・エラーなし）。`Builds/Submission` の WebGL とソースコードの zip を作り直した。
  - **紹介動画は、作り直し前の版のまま**。

### 2026-10-27：1 プレイを短くする（ミス 1 回で終了、全 5 段階）
ユーザーの指摘「1 プレイが長すぎて飽きる」に対応した。
- `BaseGameController`
  - MaxMisses を 3 → 1 にした。段階を 1 回でも落とすと検査は終了する。
  - MaxStages = 5 を足した。段階 5 をクリアすると「ALL STAGES CLEAR」で完了する。PASS は今までどおり段階 3 に届くこと。
  - 到達した段階は最大 5。
- `HUDController.UpdateStage(stage, maxStages)`：左下の表示を「STAGE 03 / 05」と、5 つの印（クリア ●・今 ◉・未 ○）にした。MISS の印は外した。
- `GuideText.Rule`：「全 5 段階。クリアするたびに条件が厳しくなり、1 回でも落とすと終了。段階 3 に届けば PASS。」
- `GameManager`：5 段階では届かない値を見直した。
  - 卓球の評価の区切り：{ 900, 1900, 3600 } → { 700, 1500, 2500 }
  - ゴミ箱の S：3000 → 2600
  - 前任者の記録：ゴミ箱 2400 → 1800、卓球 3000 → 2300
- 「段階 5 より先」の処理（Over）は残っているが、段階 6 以降に進まないので使われない。
- **確認（Unity 再起動後）**
  - ダルマの段階 1 で 1 回落とすと、すぐに結果レポート（FAIL・到達 STAGE 01）になった。
  - 5 段階を続けてクリアすると、段階 5 のあとに完了し、PASS・到達 STAGE 05 になった。
  - 左下の表示「STAGE 04 / 05 ●●●◉○」も確かめた。
- **あわせて直したところ**
  - 結果レポートの検査官の一言が 2 行になると、カードからはみ出していた。文字を 80% にし、空行を 1 つ減らした。
  - Unity が応答しなくなった原因：前回ビルドの設定で `runInBackground` を false にしていた。そのため、Unity が裏にあると、エディターの再生も MCP の命令も止まっていた。`SZBuild` は true にするよう直した。WebGL では、裏のタブはブラウザが止めるので影響はない。
- WebGL を作り直し（43.5MB、エラーなし。警告 2 件は MCP の接続の切り替えによるもの）、`Builds/Submission` の 2 つの zip も作り直した。

### 2026-10-30：紹介動画の撮り直し（新しい版）
- 出力：`Docs/Pitch/video/SENSE0_紹介動画_v2.mp4`（88.4 秒、1920×1080、30fps）。`Builds/Submission/SENSE0_紹介動画.mp4` にも差し替えた。
- 構成
  - タイトル
  - 待機室
  - 5 つの検査を 10〜11 秒ずつ。左上に「検査 0X　感覚 ── 遊び」と一言の字幕を付けた
    - スイカ割り：一瞬の光 → 暗闇 → HIT
    - ダルマ：光の唱え声 → 振り返りで止まる
    - ゴミ箱：「0.7 m 手前」で MISS → 直して IN
    - 卓球：取りこぼして「ずれ」の表示 → 3 回続けて STAGE CLEAR
    - クレーン：「8.0 cm 高い」で MISS → CATCH
  - 「運や回数ではなく、読む技術で上手くなる。」のカード
  - エンディング（ランプ → 白い光 → 観測ユニットの視点）
  - 終わりのカード
- 録画した素材は `Docs/Pitch/raw2/`。操作は撮影用の自動操作で、ゴミ箱は計算した角度と強さ、卓球は本物の球に合わせて打ち返している。
- 撮影のときに、記録を「この周回は未受検」に戻した（自己ベストは残した）。エンディングで書き換えた記録は「記録を元に戻す」で戻した。

### 2026-10-30：紹介サイト
- `Docs/Pitch/site/`（index.html、画像 25 枚、hero.mp4 1.3MB、trailer.mp4 10.7MB）。claude.ai の Artifact として公開した（非公開。共有はページの Share から）：https://claude.ai/artifact/PLgQVbiGBpqtw1yb2XSkdt
- 構成：表紙（待機室の映像、5 つの感覚の印が順に消える）→ コンセプト（3 つの原則）→ 5 つの検査（1 検査 2 枚の画面＋手がかり・遊び方・上達・計測項目）→ 検査の進み方 → 世界観 → 3 つの結末と最後の画面 → プレイ映像 → アートディレクション。
- 見た目は「検査記録ファイル」。4 つの無彩色と、検査ごとの固有色、IBM Plex Mono と Noto Sans JP（Google Fonts）。

### 2026-11-02：企画書を作り直し（v3：情報量を減らし、楽しさが伝わる作りに）
- 参考：ゲームパレードの企画書部門の作品（ダッチゴー！、キューカンバーステークス、ドパオライフ）。1 ページ 1 つの言い切る見出し、大きな画面、吹き出し、下の帯の決め台詞、という作り。
- `Docs/Pitch/SenseZero_Pitch_v3.html` → `SENSE0_企画書.pdf`（12 ページ、約 3MB）。サムネイルも作り直した。
- 構成：表紙／知ってる遊びが感覚ひとつで別ゲームに／5 つの検査／検査 1 つにつき 1 ページ（5 ページ）／失敗するほどうまくなる／全 5 ステージ・1 回ミスで終わり／本当の目的は……？／終わり。
- 文字は太いゴシック（Noto Sans JP の 900）だけで、書類番号・トンボ・細い罫線をやめた。色は検査ごとの固有色を、そのページの見出しと帯に使う。
- 前の版は `SenseZero_Pitch_v2.html` と `SENSE0_企画書_v2.pdf` に残してある。
- 2026-11-02（v3.1）：語り口を淡々とした検査の調子に直した（「〜しろ！」「！」をやめ、「〜する。」「〜が記録される。」）。書体は Noto Sans JP の細め（300〜400）、見出しの左に検査の色の細い線、吹き出しは暗い帯に細い色線、下の帯は黒地に色の細線。情報量は v3 のまま。
- 2026-11-02（v3.2）：検査ごとの色分けをやめ、白黒だけにした（色はゲーム画面の中にだけ残る）。見出し・帯・名前はヒラギノ明朝、注記と小さな文字はヒラギノ角ゴシック。色線・枠の装飾を外した。
- 2026-11-02（v3.3）：色差を少しだけ戻した。検査の色をくすませた値（#C46A60 / #C9A066 / #74AE90 / #9787C4 / #7393C8）で、感覚の名前・その横の短い線・一覧の札の上端の細線・ずれの記録のラベルにだけ使う。見出しと帯は白のまま。

### 2026-11-07：段階 3「遊んで調整する」① 得点の形をそろえた（計算による見直し）
- **見つけた問題**：段階ごとの得点が、検査によって「難しい段階ほど低い」逆転になっていた。
  - スイカ割り（残り歩数 × 精度 × 100）：最短で歩いても、段階 1 は約 1,700、段階 5 は約 100。PASS の 3 段階だけで S（3,500）に届いた。
  - ダルマ（残り時間 × 10）：制限時間が段階ごとに短くなるので、段階 1 が一番高い。1 段階クリアで B（200）だった。
  - 卓球（ラリー数 × 100 ＋ 残り時間）：ラリー数は目標の回数で固定なので、得点はほぼ到達段階だけで決まり、腕前が出なかった。
- **直したところ**：5 検査とも、クリアした段階ごとに「段階 ×（100 ＋ 腕前 0〜100）」を足す形にした。腕前の中身だけ検査ごとに違う。
  | 検査 | 腕前（0〜100） |
  |---|---|
  | スイカ割り | 当てた位置（1.0 / 0.5 / 0.2）× 60 ＋ 残りの歩数の割合 × 40 |
  | ダルマ | 残り時間の割合 × 100 |
  | ゴミ箱 | 2 投目以降に入った数 × 40 ＋ 1 投目で入れたら 20 |
  | 卓球 | 残り時間の割合 × 100（取りこぼすほど減る） |
  | クレーン | つかめる幅の真ん中に近いほど高い（前から同じ） |
  - 得点の幅：段階 3 まで（PASS）600〜1,200／段階 4 まで 1,000〜2,000／段階 5 まで 1,500〜3,000。
  - 評価の区切りは 5 検査共通の { B 600, A 1,500, S 2,400 }。B ＝ PASS、S ＝ 段階 5 まで腕前 6 割。
  - 前任者の記録：{ 2100, 2000, 2200, 1900, 2100 }（A と S の間）。
- **難しさの表の見直し（計算）**：段階 5 のスイカ割りは、最短 10 歩（距離 11.2m − 棒の届く 2.2m、1 歩 0.9m）に対して上限 12 歩で、余裕が 2 歩しかなかった（段階 4 は余裕 7 歩）。上限を 13 歩にした。ほかの検査の表は、計算では無理な段階は見つからなかった。
  - ダルマ：距離 22m・速さ 4m/s で、最短およそ 8 秒（唱え声 1〜2 回分）。制限時間 40〜25 秒には十分な余裕がある。
- **確認**：batchmode でコンパイル、エラー・警告なし。**実際のプレイでの確認はまだ**。
- **注意**：前の得点の形で保存された自己ベストは、新しい区切りと比べると高すぎる・低すぎることがある（開発中の記録だけ。タイトルの「記録をすべて消す」で消せる）。
- **残り（段階 3）**：Unity で 5 検査を通しで遊び、段階ごとの手応えと得点を確かめる／音量のバランス／説明書の分かりやすさ／初めての人に遊んでもらう。

### 2026-11-08：段階 3 ② Unity での通しの確認・音量・説明書
- **通しの確認**（Unity エディター、MCP。各段階の「クリアの処理」を、本物のコードで順に呼ぶ自動操作で 5 段階まで進めた）
  | 検査 | 自動操作の条件 | 段階ごとの得点 | 合計・評価 |
  |---|---|---|---|
  | ダルマ | 各段階 10 秒でタッチ | 175 / 344 / 506 / 657 / 800 | 2,482 S |
  | ゴミ箱 | 入った数 1・2・3・3・3 | 100 / 320 / 600 / 800 / 1,000 | 2,820 S |
  | 卓球 | 各段階 9〜21 秒でクリア | 時間の割合どおり | 2,628 S |
  | クレーン | 幅の真ん中・端寄りなど | 200 / 300 / 600 / 720 / 1,000 | 2,820 S |
  | スイカ割り | 正面 1.4m から中心を打つ、歩数 8〜11 | 187 / 364 / 547 / 693 / 831 | 2,622 S |
  - どれも計算どおりの値で、段階 5 のあと「ALL STAGES CLEAR」→ 結果レポートまで進んだ。
- **見つけて直した不具合**：スイカ割りの「当てた位置」の判定。当たった表面の点と中心の距離を、外接箱の対角で割っていたため、真ん中に当てても 0.42（精度 0.5）にしかならず、精度 1.0 が出なかった。振った線と中心のずれ ÷ スイカの半径に直した（直す前の合計 2,172 A → 直した後 2,622 S）。
- **音量**（すべての音の実効の大きさを測った。BGM は 7 曲とも −25〜−26.5dB でそろっていた）
  - スイカ割りの足音（−27.9dB）と、卓球の台で弾む音（−27.7dB）が、その部屋の BGM より小さかった。どちらも手がかりの音なので上げた（足音 0.6 → 1.0、弾む音 1.0 → 1.5）。
- **説明書**
  - 検査の進み方に「先の段階ほど、また少ない手数で正確に決めるほど、得点は高い。」を足した。
  - ゴミ箱：「入った数が多いほど得点が高い。」、卓球：「制限時間内に」「台で弾む音は遅れずに鳴る。」を足した。
  - 5 検査とも、本文が枠（高さ 640）に収まることを測って確かめた（自動の文字の大きさ 26〜28）。
- **確認**：Unity でコンパイル、エラーなし。WebGL は作り直していない。
- **残り（段階 3）**：人が実際に遊んだときの手応え（難しさ、操作感、音の聞こえ方）。初めての人に遊んでもらい、詰まった所を直す。

### 2026-11-08：段階 4「仕上げ」設定・クレジット・片付け・WebGL の軽量化
- **設定の画面**（新規：`Core/SZSettings.cs`、`UI/SZSettingsUI.cs`）
  - BGM の音量・効果音の音量（0〜10、標準 7 ＝今までの大きさ）、マウス感度（×0.4〜×2.0）。PlayerPrefs に保存し、起動時に読み込む。
  - 感度は `FPSController`（視点）と `RacketController`（卓球のラケット）に掛ける。BGM の音量は鳴っている曲にもすぐ反映（`SZAudio.RefreshBgmVolume`）。
  - 画面はシーンに置かず、開くときにコードで組み立てる（全シーンの UI を作り直さずに済む）。↑↓ 選ぶ／←→ 変える／Enter 決める／Esc 閉じる。マウスでも押せる。
  - 入口：タイトルのメニューに「設定・クレジット」（ボタンが足りなければ実行時に 4 つ目を複製）、一時停止メニューに「設定」（「検査に戻る」を複製してカードを 1 段高くする）。
  - WebGL では Enter が続けて 2 回届くことがあり、クレジットが開いた直後に閉じていた。開いた・切り替えた・閉じた直後の 0.2 秒はキーを受け付けないようにした（`SZSettingsUI.JustClosed`）。
- **クレジットとライセンス**：設定の画面の「クレジット・ライセンス」。制作（やくお）、使ったもの（Unity、Blender、Claude / Anthropic）、Noto Sans JP と IBM Plex Mono の著作権表示、SIL Open Font License 1.1 の全文（`Resources/Licenses/OFL.txt`）。↑↓・ホイールで読み進める。
- **一時停止メニューの確認**：検査（ゴミ箱）とハブで、開く → 設定 → 閉じると一時停止に戻る（時間は止まったまま）ことを確かめた。
- **片付け**：`~/SenseZero_Export/`（旧方式の FBX 4 つ）を、消さずに `Archive/SenseZero_Export/` へ移した。
- **WebGL の軽量化**：読み込むファイルの合計 45.5MB → 35.7MB（data 37.5 → 27.7MB）。
  - TMP のフォント 3 つ：ビルドのときに、作業中に溜まった文字の画像を空にする（`Clear Dynamic Data On Build`）。文字は遊んでいる間に作られる。
  - Noto Sans JP の 2 書体を、使う文字に絞ったもの（JIS X 0208 の全文字＋プロジェクトにある文字、各 5.4 → 2.7MB）に置き換えた。元のファイルと作り方は `Archive/Fonts_original/`（README.txt）。JIS に無い文字を新しく使うときは作り直す。
  - `Assets/Art` のテクスチャ 119 枚：WebGL だけ最大 1024・Crunch 圧縮（品質 60）。ほかのビルド先の設定と元の画像はそのまま。
  - `Assets/Art` のモデル 28 個：メッシュの圧縮を Medium に。
  - ライトマップ 10 枚：WebGL だけ Crunch 圧縮（品質 70、大きさはそのまま）。
  - 残りで大きいもの：Unity のスプラッシュのロゴ（2.7MB、Personal では外せない）、ハブの建物の FBX（3.6MB）、BGM 7 曲（約 5MB）。
- **確認**：Unity でコンパイル、エラーなし。WebGL をビルドし（警告・エラーなし）、アプリ内のブラウザで、タイトル → 設定（BGM の音量を変える）→ クレジット → 戻る → 閉じる、待機室の一時停止メニューを確かめた。日本語・∅・記号は欠けずに表示された。
  - アプリ内のブラウザでは、Unity の画面のボタンをマウスで押せない（もとからある「再開する」も同じ。pointer lock のエラー）。普段のブラウザでのマウス操作は未確認。
  - `Builds/Submission` の zip は作り直していない（10/27 のまま）。
- **段階 4 の残り**：なし（WebGL の軽量化はさらに進められるが、見た目に影響するので今回はここまで）。

### 2026-11-08：段階 5「公開」の準備
- **公開先の条件（調べた）**：unityroom は「Gzip、展開のフォールバックなし（.gz）」が推奨。itch.io は zip（index.html が一番上）。
- **ビルド**：`SZBuild` に unityroom 向けを足した（メニュー SenseZero → Build → WebGL (unityroom)、出力 `Builds/WebGL_unityroom`）。普段の `WebGL`（フォールバックあり）は itch.io・自分のサーバー向け。どちらも 34.1MB、警告・エラーなし。
  - unityroom 向けは、.gz を Content-Encoding: gzip で返す小さなサーバーで読み込みを確かめた（エラーなし）。
- **公開用のファイル**：`Builds/Publish/SENSE0_itchio.zip`（35MB）、`Builds/Publish/images/`（サムネイル 1280×720、カバー 630×500、画面 7 枚）。
- `Builds/Submission/` の WebGL とソースコードの zip も作り直した（ソースには `Assets/Resources/Licenses` と `Tools/Audio` も入れた）。
- **手順と貼り付け用の文**：`Docs/Publish.md`。アカウントの作成・ログイン・公開は本人が行う。
- **未確認**：Safari と Edge、普段のブラウザでのマウス操作、公開先での動作。
