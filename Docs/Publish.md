# 公開の手順（Roadmap 段階 5、2026-11-08）

公開するファイルは `Builds/Publish/` と `Builds/WebGL_unityroom/` にまとめた。アカウントの作成・ログイン・公開のボタンは、本人が行う。

## 用意したもの
| 公開先 | ファイル | 中身 |
|---|---|---|
| unityroom | `Builds/WebGL_unityroom/Build/` の 4 つ | `WebGL_unityroom.loader.js`、`.data.gz`、`.framework.js.gz`、`.wasm.gz`（Gzip、展開のフォールバックなし。unityroom の推奨） |
| itch.io | `Builds/Publish/SENSE0_itchio.zip`（35MB） | `index.html` が一番上にある zip（Gzip ＋ 展開のフォールバック。サーバーの設定がいらない） |
| 共通の画像 | `Builds/Publish/images/` | サムネイル 1280×720、カバー 630×500（itch.io 用）、画面 7 枚（1280×720） |

- ビルドし直すとき：メニュー SenseZero → Build → `WebGL`（itch.io 用）／`WebGL (unityroom)`。
- 画面の大きさ：1280×720（16:9）。

## unityroom
1. https://unityroom.com にログインし、「ゲームを登録」。
2. 種類は WebGL。`Builds/WebGL_unityroom/Build/` の 4 つのファイルを、それぞれの欄にアップロードする。
3. 画面の大きさ 1280×720。サムネイルに `thumbnail_1280x720.jpg`、スクリーンショットに `screenshot_*.jpg`。
4. 下の「作品の説明」と「操作方法」を貼り付け、公開する。

## itch.io
1. https://itch.io にログインし、Dashboard → Create new project。
2. Kind of project：HTML。Uploads に `SENSE0_itchio.zip` を上げ、「This file will be played in the browser」に印を付ける。
3. Embed options：Viewport 1280×720、「Fullscreen button」に印。
4. Cover image に `cover_630x500.jpg`、Screenshots に `screenshot_*.jpg`。
5. 説明を貼り付け、Visibility を Public にして保存する。

## 作品の説明（貼り付け用）
```text
無人の感覚検査施設。被験者∅は、検査室に入るたびに、感覚をひとつ奪われる。

スイカ割り（視覚）　最初の数秒だけ見えた部屋を覚え、暗闇を歩いてスイカを打つ。
だるまさんが転んだ（聴覚）　音の無い部屋で、光で灯る掛け声を読む。
ゴミ箱投げ（距離感）　ぼやけた視界の先へ、ピントで距離を測って投げ入れる。
卓球（時間感覚）　遅れて見える球の、今の位置を予測して打ち返す。
クレーン（奥行き）　真上からの視点で、影の長さから高さを測ってつかむ。

検査は全 5 段階。1 回落とすと終わる。外れるたびに、ずれが記録される。
PASS の数で、結末は 3 つに分かれる。

この検査の、本当の目的は。
```

## 操作方法（貼り付け用）
```text
クリック：操作開始（マウスが画面に固定される）　Esc：一時停止・マウスの解放　H：説明を見る
移動：W A S D　視点：マウス
スイカ割り：左クリックで打撃棒を振る
ゴミ箱投げ：ホイールでピント、W/S で角度、A/D で強さ、クリックで投げる
卓球：マウスでラケットを動かす
クレーン：W A S D でアームを動かす、押し続けて下ろし、離した高さでつかむ
音量とマウス感度は、タイトルまたは一時停止の「設定」で変えられる。
推奨：PC の Chrome / Edge。
```

## 公開のあとにやること
- Chrome・Edge・Safari で、通しで遊べるか確かめる（とくに Safari と、普段のブラウザでのマウス操作）。
- ゲームクリエイター甲子園の作品ページに、公開した URL を載せる（出し直せる期間なら）。
