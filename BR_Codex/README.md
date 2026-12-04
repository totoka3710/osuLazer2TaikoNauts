# BeatmapRespacer (Codex)

BeatmapRespacer は `osuTaiko/manifest.json` と osu!lazer の `client.realm` を読み、TaikøNauts 用の `category.def`、`box.def`、`order.def` を作る Windows アプリです。

## 起動

- エクスプローラーから起動: GUIを表示します。
- PowerShell / コマンドプロンプトから起動: `BR_config.json` に従ってCLIで生成します。
- `--gui` / `--cli`: 起動モードを明示します。
- `--config <path>`: 読み込む設定ファイルを指定します。
- `--delete-invalid-category`: 無効カテゴリー削除の確認を省略します。

五十音ソートには通常の昇順・降順に加え、「英語も五十音順」を用意しています。英語タイトルをカタカナ読みへ変換して並べます。`INTERNET YAMERO` などよく使われる語の読み辞書と、ローマ字からの読み変換を使います。

GUIは全体設定と5カテゴリーのON/OFFを行えます。各カテゴリーの詳細画面でソート順、`box.def` の各項目、検索フォルダーの追加・編集・削除・並べ替えを設定できます。GUIでJSONを直接編集する必要はありません。設定ファイルは全エディション共通仕様の `BR_config.json` に保存します。初回CLI起動時はテンプレートを隣に作成して終了コード1を返します。

`#BACKCOLOR` には「フチなし」と「#BOXCOLORと同じ色」、`#FORECOLOR` には「オーバーレイに馴染む色」と「#BOXCOLORと同じ色」を追加しています。Overlay画像を選ぶと、画像の表示ピクセルを `#BOXCOLOR` 上に合成した平均色を計算します。フチなし色を使う設定では画像パスが必須です。

## 出力

既定では `output_path` が空欄なら `osuTaiko` の親フォルダーを使います。タイトルカテゴリーの出力先は `use_osu_taiko_folder_for_title` で切り替えられます。譜面や素材をコピーせず、`order.def` と `box.def` からの相対パスを出力します。Realmは一時領域にコピーして読み取り専用で開きます。

カスタム検索は引用符付きフレーズ、スペース区切りAND、大文字 `OR` のグループ、文字列の部分一致、数値比較演算子に対応します。譜面・ボックスのソートは `gojuon_asc/desc`、`gojuon_en_asc/desc`、`romaji_asc/desc`、`difficulty_asc/desc`、`collection_order` を受け付けます。

## ビルドと発行

必要環境は .NET 10 SDK です。

```powershell
dotnet build
dotnet publish -c Release
```

発行EXEは `bin/Release/net10.0-windows/win-x64/publish/BeatmapRespacer.Codex.exe` です。PDBシンボルはEXEに埋め込み、アプリのアイコンもEXEに設定します。





---
Made by 6 Luna High in Codex