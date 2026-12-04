# BeatmapRespacer (Claude版)

`BeatmapLinker`が同期した `osuTaiko` フォルダーと osu!lazer の `client.realm` から、
TaikøNauts 用の `category.def` / `box.def` / `order.def` を自動生成する独立ツールです。
タイトル順・難易度順・ステータス別・コレクション・カスタムの各カテゴリーを作れます。

実体ファイルやシンボリックリンクは複製せず、すべて `osuTaiko` 内の `.osu` や素材への**相対パス**で参照します。

## 使い方

| 起動方法 | 動作 |
| :-- | :-- |
| exe をダブルクリック | GUI を表示(設定編集 → 「設定保存」/「保存して実行」) |
| ターミナル・バッチから引数なしで起動 | exe と同じフォルダーの `BR_config.json` を読んで CLI 実行(同じウィンドウで続行) |
| `--gui` / `--cli` | モードを強制 |

```bat
BeatmapRespacer.exe
BeatmapRespacer.exe --delete-invalid-category
BeatmapRespacer.exe --config D:\path\to\BR_config.json
```

* `BR_config.json` が無い場合: 未設定のテンプレートを出力し、エラーを表示して終了コード `1` で終了します。
* 「無効のカテゴリーを消去」が ON の場合、削除対象のカテゴリー名を表示して確認します。
  CLI では `[y/N]` で確認し、`--delete-invalid-category` を付けるとログ出力のみで確認なしに続行します。
* 終了コード: `0` 成功 / `1` エラー / `2` キャンセル

## 出力レイアウト

`output_path` が空なら `osu_taiko_path` の親フォルダーが出力先です。

```text
<output>/
 ├ osuTaiko_Title/        (タイトル順 ※「osuTaikoフォルダーを使う」ON時は osuTaiko 内に直接生成)
 ├ osuTaiko_Difficulty/   (Star_05/ など)
 ├ osuTaiko_Status/       (Status_Ranked/ など)
 ├ osuTaiko_Collection/   (Col_01/ など)
 └ osuTaiko_Custom/       (Custom_01/ など)
```

各カテゴリーに `category.def` / `order.def`、各ボックスに `box.def` / `order.def` を出力します。
内容が変わらないファイルは書き換えません(差分生成)。

## BR_config.json

Antigravity 版・Codex 版と共通仕様の `BR_config.json`（仕様書 3 章準拠）を読み書きするため、エディション間での設定移行が可能です。
仕様書からの共通拡張項目:

* `categories.title.box_style.genre_source_fallback_to_title` … `#GENRE` が「ソース」のとき、ソースが空なら `#TITLE` を使うトグル
* `gojuon_en_asc` / `gojuon_en_desc` … 英単語・ローマ字を発音ベースのひらがなに変換して五十音に統合する「英語も五十音順」ソート
* `#FORECOLOR` / `#BACKCOLOR` の `box_color`（`#BOXCOLOR`と同じ色）・`borderless`（オーバーレイ画像合成、パスは `fore_color_overlay_path` / `back_color_overlay_path`）

## ビルド

.NET 8 SDK が必要です(Windows)。

```bat
publish.bat
```

`publish\BeatmapRespacer.exe` が単一ファイル(self-contained)で出力されます。

## 実装上の判断(仕様書に明記が無かった点)

* **manifest.json**: `folder_name` を持つオブジェクトを再帰的に探して読みます。キー(または `folder_name` 末尾)が UUID = `BeatmapSet.ID` です。`files` があれば .osu の存在確認に使います。
* **.osu の特定**: `BeatmapSet.Files` の `.osu` のうち、SHA-256 が `Beatmap.Hash` と一致するファイル名を使います。
* **Realm の読み込み**: `client.realm` を一時フォルダーへコピーし、Dynamic API(スキーマ非依存)で開きます。osu!lazer 起動中でも読めます。
* **ステータス**: `Approved` と不明値は `Unknown` 扱い(仕様書 2.5-A の表どおり)。
* **難易度帯**: `floor(StarRating)` で ★N.00〜★N.99 に振り分けます。カスタムフォルダーの最低/最高難易度は両端を含みます。
* **検索クエリ**: `=` は文字列では「含む」、数値では ±0.005 の一致です。`Length` / `length` は**秒**(`3:30`・`180s`・`3m` 可)。
* **EXPLANATION**: 各項目は値のみを `\n`(バックスラッシュ + n)区切りで出力し、ラベルは付けません。
* **def ファイルの文字コード**: UTF-8(BOM なし)・改行 LF。
* **五十音順 / 英語も五十音順**: 記号 → 数字 → 英字 → かな(カタカナはひらがな扱い、濁点・小書き・長音は第 1 キーで無視) → 漢字などその他。「英語も五十音順」では英字タイトルも発音ベースのひらがなに変換して五十音に統合します。
* **カスタムフォルダーの並び順**: コレクション順は使えないため、指定されていた場合は難易度昇順になります。
* **該当譜面が 0 件**のカスタムフォルダーは出力しません(警告ログあり)。
* **削除対象**: 無効(OFF・出力なし)カテゴリーの出力フォルダー。`.def` 以外のファイルを含むフォルダーは `.def` のみ削除します。
  タイトル順の出力先を切り替えた場合の、使われなくなった側(`osuTaiko_Title` または osuTaiko 内の定義)も対象です。

## 既知の注意点

* Realm パッケージ(`csproj` の `Realm` のバージョン)は osu!lazer が使っているものに合わせてください。
  ファイルが開けない場合は、エラーメッセージにその旨が表示されます。
* Realm のプロパティ名は osu!lazer のスキーマ(`BeatmapSet` / `Beatmap` / `BeatmapMetadata` / `BeatmapCollection` など)に依存します。
  読み取れなかったプロパティは警告ログに出ます。





---
Made by Sonnet 5.5 medium in Desktop app