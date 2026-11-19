# Unity 確認チェックリスト：M00・D01〜D03（2026-10-18）

対象：
- 共通マテリアル（M00）
- `TestBin`（ゴミ箱）、`PaperBall`（紙くず）、`ThrowStation`（投てき台）

使い方：
- 終わった項目の `[ ]` を `[x]` にする。
- 気になった点は、各パートの「メモ」に書く。Claude に「チェック結果を見て」と頼めば、このファイルを読んで直す。

> 本番のシーン（Game_Gomibako など）は**直接いじらない**。見た目はテスト用の新しいシーンで確認し、動作は Game_Gomibako の**複製**で確認する。

---

## 0. 準備

- [ ] Unity 2022.3.62f3 で SENSE ZERO を開いた
- [ ] Console をクリアし、赤いエラーが出ていない
- [ ] 次の Prefab が 3 つある（Project ウィンドウ）
  - `Assets/Prefabs/Generated/Gomibako/TestBin.prefab`
  - `Assets/Prefabs/Generated/Gomibako/PaperBall.prefab`
  - `Assets/Prefabs/Generated/Gomibako/ThrowStation.prefab`
- [ ] Prefab が古い・無い場合：メニューの **SenseZero → Asset Pipeline → Rebuild All** を実行した

---

## 1. 共通マテリアル（M00）

`Assets/Art/MaterialLibrary/Materials/` を開いて確認する。

- [ ] `SZ_` で始まるマテリアルが 27 個ある
- [ ] どれもピンク色になっていない（シェーダーが見つからないとピンクになる）
- [ ] `SZ_SteelBrushed` を選び、Inspector で次を確認した
  - Shader が `Universal Render Pipeline/Lit`
  - Metallic Map と Normal Map にテクスチャが入っている
- [ ] プレビューの球で、次の違いが見分けられる
  - 塗装（`SZ_PaintWhite`）
  - 樹脂（`SZ_PlasticBlack`）
  - ゴム（`SZ_RubberBlack`）
  - 金属（`SZ_SteelPolished`）
  - 床（`SZ_FloorResin`）

メモ：

---

## 2. 見た目の確認（テスト用シーン）

### 2-1. シーンを作る
- [ ] **File → New Scene** で **Basic (URP)** を選んだ（カメラと Directional Light が入っている）
- [ ] `Assets/Scenes/_Test_Gomibako.unity` などのテスト用の名前で保存した（ビルド設定には入れない）
- [ ] 床として **3D Object → Plane** を置いた（位置 (0,0,0)、Scale (3,1,3)）
- [ ] 3 つの Prefab をドラッグして、次の位置に置いた（回転はすべて 0）

| Prefab | 位置 (X, Y, Z) |
|---|---|
| ThrowStation | (0, 0, 0) |
| TestBin | (0, 0, 3) |
| PaperBall | (0.45, 0.95, 0.2)（トレイの上） |

> 金属が真っ黒に見えるときは、アセットではなく環境の問題。**Window → Rendering → Lighting → Environment** で Skybox が入っているか確認し、**3D Object → Light → Reflection Probe** を 1 つ置いて **Bake** する。

### 2-2. TestBin（ゴミ箱）
- [ ] 大きさが、直径およそ 0.5m × 高さ 0.65m
  - 比較用に 1m の Cube を横に置くと分かりやすい
- [ ] 上端の少し下に、**緑の発光リング**がある
- [ ] 上端が、くるっと巻いた縁（カール）になっている
- [ ] 下端に黒いゴムのバンパーがあり、底に 4 つの小さな足がある
- [ ] 内側が明るいグレーで、内底が少し暗い（AO）
- [ ] **正面（+Z 側、Scene ビューの青い矢印の方向）** に、凹み文字 "SZ-210" が薄く見える
  - 近づかないと読めないのは想定どおり
- [ ] 縦の細いパネルラインが 4 本ある（斜め 45° の位置）
- [ ] 表面に、縞・にじみ・黒い斑点などのおかしな模様が無い
- [ ] 子の `Col_Body` と `Trg_HitZone` が、Game ビューに見えていない（当たり判定なので、見えないのが正しい）

### 2-3. PaperBall（紙くず）
- [ ] 大きさが、直径およそ 8cm（TestBin と並べて不自然でない）
- [ ] 丸めた紙に見える。平らな面と鋭い折り目がある
- [ ] 薄いグレーの罫線が見え、**折り目のところで線の向きが変わっている**
- [ ] 黒い斑点や、テクスチャの継ぎ目が目立たない
- [ ] 輪郭が少し丸い（既知の課題。気になるかどうかをメモに書く）

### 2-4. ThrowStation（投てき台）
- [ ] 床プレートが、横 1.2m（X）× 奥行き 0.8m（Z）
- [ ] プレートに、縞鋼板の突起が均一に並んでいる
- [ ] プレートの奥側（+Z）の端に、緑の細いラインがある
- [ ] その手前に、凹み文字 "THROW" がある
  - 原点に立って +Z を向いたとき、正しい向きで読める
- [ ] 右前に、器械台がある。天板の高さ 0.9m、浅い凹みがある
- [ ] 器械台の構成：灰色の円いベース、ステンレスの支柱、白い天板
- [ ] 子の `Sock_ThrowOrigin` を選ぶと、Transform が (0.25, 1.45, 0.4)
- [ ] `Sock_ThrowOrigin` の青い矢印が +Z（ゴミ箱の方向）を向いている

### 2-5. ぼかした状態での見え方（任意）
- [ ] **GameObject → Volume → Global Volume** を作り、Profile の **New** を押した
- [ ] **Add Override → Post-processing → Depth Of Field** を追加した
  - Mode：Bokeh
  - Focus Distance：1
  - Focal Length：70
- [ ] 同じ Volume に **Bloom**（Intensity 0.5 前後）を追加した
- [ ] Main Camera の **Rendering → Post Processing** にチェックを入れた
- [ ] Game ビューでゴミ箱が強くぼけた状態でも、**緑のリングで位置が分かる**
- [ ] 分かりにくい場合：Bloom の有無でどう変わるかをメモした（R2 の設定に使う）

メモ：

---

## 3. 物理の確認（テスト用シーンのまま）

Play ボタンを押す前に、PaperBall を次の位置に置き直して、それぞれ Play で確かめる。

- [ ] **床に落とす**：PaperBall を (1, 1, 1) に置く → 落ちて、床で止まる（すり抜けない）
- [ ] **ゴミ箱に落とす**：PaperBall を (0, 1.2, 3) に置く → ゴミ箱の中に入り、底で止まる
  - 底や壁をすり抜けない
- [ ] **縁に当てる**：PaperBall を (0.24, 1.2, 3) に置く → 縁で跳ねる
  - 中に入るか外に落ちるかは、どちらでもよい
- [ ] PaperBall を選んで、Inspector で次を確認した
  - `Rigidbody`：Mass 0.02、Collision Detection が Continuous Dynamic
  - `Paper Ball (Script)` が付いている
- [ ] 子の `Col_Ball` の Tag が `Ball`
- [ ] TestBin の子の `Col_Body` と `Trg_HitZone`
  - どちらも Tag が `Trashcan`
  - `Trg_HitZone` は Is Trigger にチェックが入っている

> このシーンにはゲームの Controller が無いので、「入った／外れた」の判定はここでは出ない。判定は次の 4 で確認する。

メモ：

---

## 4. 動作確認（Game_Gomibako の複製で遊ぶ）

> **更新（2026-10-18）**：Game_Gomibako は、部屋 R2 と新しい UI で組み直し済み（SenseZero → Scenes → Setup Game_Gomibako）。下の 4-1・4-2 の差し替えは不要。
> 代わりに **Game_Gomibako をそのまま Play** し、4-3 を確認する。
> - 操作：最初の説明パネルをクリックで閉じる → ホイールでピント → W/S で角度 → 左クリック長押しで投げる
> - 説明パネルは H キーで再表示、Esc で一時停止
> - 結果レポートが出るので、「resultReportUI が未アサイン」のエラーは出ないのが正しい

### 4-1. 複製を作る
- [ ] Project ウィンドウで `Assets/Scenes/Game_Gomibako` を選び、**⌘D** で複製した
- [ ] 複製の名前を `Game_Gomibako_Test` に変え、開いた

### 4-2. 新しいアセットに差し替える（複製の中だけ）
- [ ] `TestBin.prefab` をシーンのルートに置き、位置を **(0, 0, 5)** にした（今の `Trashcan` と同じ位置）
- [ ] 古い `Trashcan` を選び、Inspector 左上のチェックを外して無効にした
- [ ] `GameController` を選び、`Gomibako Controller` に次を設定した
  - **Trashcan Transform** → シーンの `TestBin`
  - **Paper Ball Prefab** → `Assets/Prefabs/Generated/Gomibako/PaperBall`
  - **Throw Origin** はそのままでよい（今のシーンの `ThrowOrigin`）
- [ ] （見た目用・任意）`ThrowStation.prefab` を Player の足元（Y=0）に置き、+Z がゴミ箱の方向を向くように回転した

### 4-3. 遊んで確かめる
- [ ] Play → フェーズ 1 が始まる
- [ ] 左クリックを押し続けるとチャージされ、離すと**新しい紙くず**が飛ぶ
- [ ] 紙くずがゴミ箱に入ると「入った」扱いになる
  - 必要な数が入るとフェーズが進む
- [ ] **縁で跳ねてから中に入った**紙くずも、「入った」扱いになる
  - `Col_Body` に Trashcan タグを付けた効果の確認
- [ ] 外れた紙くずは、床に落ちた時点で「外れ」になる
- [ ] フェーズ 4・5 で、ゴミ箱が左右（±3m）に往復する
- [ ] Console に `[GomibakoController] resultReportUI が未アサインです…` のエラーが出るのは**想定どおり**
  - 結果レポートの UI は、まだ作っていない（R2 / Step 3 で対応）
  - 1.5 秒後に次へ進めば OK
- [ ] それ以外の赤いエラーが出ない

### 4-4. 後片付け
- [ ] 元の `Game_Gomibako` には変更を保存していない
- [ ] `Game_Gomibako_Test` を残すか消すかを決めた
  - 残すなら、ビルド設定（Build Settings）には入れない

メモ：

---

## 5. 結果のまとめ

| 項目 | 結果（OK / 要修正） | 一言 |
|---|---|---|
| M00 マテリアル | | |
| TestBin の見た目 | | |
| PaperBall の見た目 | | |
| ThrowStation の見た目 | | |
| ぼかした状態のリング | | |
| 物理（落下・すり抜け） | | |
| ゲームでの判定 | | |
