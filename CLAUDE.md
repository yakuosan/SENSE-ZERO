# SENSE / 0（SENSE ZERO）— Claude 向けプロジェクト案内

このファイルは、Claude Code（CLI、またはデスクトップアプリの Code タブ）が自動で読み込みます。作業を始める前に、ここで挙げている資料を読んでください。

## まず読む資料
1. `Docs/DevStatus.md`：開発の現状、既知の問題、作業の順番、決まっていないこと（§7 が最新）
2. `Docs/AssetPrompts.md`：アセット制作の全手順。共通プロンプトと、全アセットの個別プロンプト
3. `Tools/Blender/sz_pipeline.py`：Blender 側の共通ヘルパー（アセットを作る前に必ず全体を読む）

## プロジェクトの概要
- Unity 2022.3.62f3、URP 14、旧 Input Manager、WebGL を想定した、一人称のゲーム。
- **世界観**：無人の感覚検査施設。被験者 ∅ が、感覚を1つずつ奪われながら、5つの検査を受ける。最後に「種別：観測者」と明かされる。
  - 0 視覚：スイカ割り
  - 1 聴覚：だるまさんが転んだ
  - 2 距離感：ゴミ箱投げ
  - 3 時間感覚：卓球
  - 4 奥行き：輪投げ
- **色**：白 #E8E8E4 / 明灰 #B8BAB8 / 暗灰 #3A3C3E / 黒 #0E0F10。ゲームの固有色（0〜4）は #E0453A / #F0A030 / #4CC38A / #8A5CF5 / #3D7FF0（1つのアセットに1色、面積10%以下）。
- **禁止**：顔や目に見える造形、汚れ・錆・傷、ポップな色、おもちゃらしさ、ロゴ。

## アセット制作の仕組み（2026-10-18 に実測で確認済み）
- Claude が `Tools/Blender/assets/<Asset>.py` を書き、次のコマンドで実行する。
  `/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/assets/<Asset>.py`
- 出力：
  - `Assets/Art/<Category>/<Asset>/`：FBX、テクスチャ、`*.sz.json`
  - `Tools/Blender/previews/`：プレビュー画像（必ず開いて自己レビューする）
- Unity の `Assets/Editor/SZAssetPipeline.cs` が自動で URP マテリアル、当たり判定、コンポーネント、参照、ライトを設定し、Prefab を作る。
  - 出力先は `Assets/Prefabs/Generated/<Category>/<Asset>.prefab`。
  - まとめて作り直すときは、メニューの SenseZero → Asset Pipeline → Rebuild All。
- **座標の決まり**：単位はメートル。上は +Z。**アセットの正面は Blender の +Y**（Unity の前方 +Z になる）。
- **1オブジェクト1マテリアル**。名前は英数字だけ。固有の材質名は `U_<Asset>_<Part>`、共通ライブラリの材質名は `SZ_*`。
- 生成された Prefab は、作り直すたびに上書きされる。調整はシーン上のインスタンスで行う。

## 作業の約束
- 推測で答えず、ファイルを読んで確認する。コードを変えたら、コンパイルの確認方法も添えて報告する。
- 進めた内容と次の作業は、`Docs/DevStatus.md` に追記していく。
- 古い成果物（`Assets/FacilityKit/`、`~/SenseZero_Export/`）は、旧方式（GPT-6 Astra）のもの。新しいアセットができたら置き換える。

## 次の作業（2026-10-18 時点）
`Docs/AssetPrompts.md` の §1 の順番どおりに進める。最初は次の3つ。
1. M00（共通マテリアルライブラリ）
2. D01〜D03（ゴミ箱、紙くず、投てき台）
3. R2（ゴミ箱投げの部屋）
