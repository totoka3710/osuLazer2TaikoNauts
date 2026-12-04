# BeatmapRespacer (Antigravity Edition)

`BeatmapLinker` で同期された `osuTaiko` フォルダーおよび osu!lazer の `client.realm` をもとに、[TaikøNauts](https://taikonauts-docs.pages.dev/) の定義ファイル（`category.def`・`box.def`・`order.def`）を自動生成・整理する Windows 向け独立ツールです。

実体ファイルやシンボリックリンクを一切複製せず、各定義ファイルから `osuTaiko` への相対パス参照のみで **タイトル順・難易度順・ステータス別・コレクション・カスタム** の複数カテゴリーを構築します。

---

## 🌟 主な特徴

- **GUI / CLI ハイブリッド動作**:
  - エクスプローラーから直接ダブルクリックで起動すると **GUI 設定画面** が開きます。
  - コマンドプロンプト・PowerShell・バッチファイルから起動すると **CLI モード** として `BR_config.json` に従い自動生成を行います。
- **アコーディオン式 GUI & ダークモード完備**:
  - Windows のテーマ設定（ライト / ダーク）に自動連動し、手動切り替えにも対応。
  - 5つのカテゴリー（タイトル順・難易度順・ステータス別・コレクション・カスタム）をトグル ON/OFF に連動してアコーディオン展開し、`order.def` や `box.def` 全12項目、カスタムフォルダーの追加・編集・並べ替え・削除を直感的に設定可能。
- **高精度な五十音順・英語も五十音順・ローマ字順・難易度順・コレクション順ソート**:
  - Windows 標準の Microsoft IME 形態素解析（`IFELanguage`）による漢字読み解決に加え、英単語・ローマ字・略語を発音ベースのひらがなへ変換して五十音に統合する **「英語も五十音（昇順・降順）」**（`gojuon_en_asc` / `gojuon_en_desc`）を搭載。`INTERNET YAMERO` も「いんたーねっと」として「い」行に並びます。
- **高度なカスタムフォルダー検索エンジン**:
  - フリーワード検索、`""` フレーズ検索（クォート内は演算子無効）、`OR` 優先グルーピング、AND 結合、`client.realm` プロパティ名および osu! 公式検索エイリアス（`stars`, `bpm`, `od`, `ar`, `cs`, `hp`, `length`, `status`, `artist`, `creator`, `source`, `tag` 等）に対応。
- **正確なカラー算出と差分出力**:
  - `d3.interpolateRgb.gamma(2.2)` 相当の Star Rating スペクトル補間、HSL 変換による `#FORECOLOR` / `#BACKCOLOR` 自動算出、`#EXPLANATION` 難易度の均等割り改行を実装。
  - 既存 `.def` ファイルと内容が同一の場合は書き込みをスキップし、ストレージ負荷を最小限に抑えます。
- **完全読み取り専用 & 安全なクリーンアップ**:
  - `client.realm` は一時コピー＋読み取り専用で開くため原本には一切触れません。
  - 「無効のカテゴリーを消去」機能でも確認ポップアップ（CLI では確認プロンプト）を経由し、`osuTaiko` 内のシンボリックリンクや `manifest.json` を誤削除しない安全設計です。

---

## 🛠️ ビルド方法

`BR_Antigravity` フォルダーで以下のコマンドを実行すると、ランタイムとネイティブライブラリを内包した単一 EXE が出力されます。

```powershell
cd BR_Antigravity
dotnet publish -c Release
```

出力先:
```text
BR_Antigravity\bin\Release\net10.0-windows\win-x64\publish\BeatmapRespacer.exe
```

---

## 🚀 使い方

### 1. GUI モード（エクスプローラーから起動）

1. `BeatmapRespacer.exe` をダブルクリックして起動します。
2. **全体設定** で `Realm`（`client.realm`）と `osuTaiko` フォルダーを指定します（`output` 空欄時は `osuTaiko` の親フォルダーを自動採用）。
3. **カテゴリーの設定** で有効にしたいカテゴリーのトグルを ON にし、ソート順・`box.def` スタイル・カスタムフォルダーを設定します。
4. **「保存して実行」** をクリックすると `BR_config.json` に保存した上で定義ファイルを一括生成します（**「設定保存」** で設定のみ保存することも可能です）。
5. 生成完了後、TaikøNauts の選曲画面で **F2 キー** を押すと反映されます。

### 2. CLI モード（ターミナル・バッチファイルから起動）

```powershell
# 同階層の BR_config.json を読み込んで自動生成
.\BeatmapRespacer.exe

# 無効カテゴリー消去が ON の場合、確認プロンプトなしで自動実行（ログ出力のみ）
.\BeatmapRespacer.exe --delete-invalid-category
```

※ 初回 CLI 起動時に同階層の `BR_config.json` が存在しない場合は、テンプレートの `BR_config.json` を出力した上でエラーメッセージを表示し、終了コード `1` で終了します。

#### CLI オプション一覧

| オプション | 説明 |
| :--- | :--- |
| `--delete-invalid-category` | 「無効のカテゴリーを消去」ON 時に確認待ちをスキップし、削除対象ログを出力して続行 |
| `--config <パス>` | 読み込む `BR_config.json` のパスを明示指定（省略時は EXE と同階層の `BR_config.json`） |
| `--cli` | 明示的に CLI モードで起動 |
| `--gui` | 明示的に GUI モードで起動 |

---

## 🔍 カスタムフォルダー検索クエリ仕様

- **フリーワード検索**: `Title`, `TitleUnicode`, `Artist`, `ArtistUnicode`, `Source`, `Tags`, `UserTags`, `Author.Username`, `DifficultyName` の部分一致（大文字小文字区別なし）。
- **フレーズ検索**: `"Taiko no Tatsujin"` のように `""` で囲むと空白込みの連続文字列として検索（`""` 内では条件演算子を無効化）。
- **論理演算**: スペース区切りは `AND` 結合、大文字 `OR` で挟まれた隣接条件は先に `OR` グループとして結合。
  - 例: `太鼓の達人 OR "Taiko no Tatsujin" かめりあ OR Camellia BPM>="200" StarRating>="8.80" StarRating<"10.30"`
- **対応演算子**: `=`, `!=`, `>`, `>=`, `<`, `<=`
- **主な対応属性**:
  - 数値系: `StarRating` (`star`, `stars`), `BPM` (`bpm`), `OverallDifficulty` (`od`), `ApproachRate` (`ar`), `CircleSize` (`cs`), `DrainRate` (`hp`, `drain`), `Length` (`length` ※秒単位、`180`, `3m`, `2:30`, `90000ms` 等に対応), `BeatDivisor` (`divisor`), `TotalObjectCount` (`objects`), `OnlineID` (`id`), `Status` (`status`)
  - 文字列・ステータス系: `title`, `titleunicode`, `artist`, `artistunicode`, `creator` (`mapper`, `author`), `source`, `tag` (`tags`), `diff` (`difficulty`, `version`), `status=ranked` (`r`, `qualified`/`q`, `loved`/`l`, `pending`/`p`, `wip`/`w`, `graveyard`/`g`, `unknown`)
- **難易度競合ルール**: ワード入力欄に `StarRating` / `stars` 条件が含まれる場合、フィルタリングはワード入力欄を優先します（`#BOXCOLOR` の「難易度の平均値の色」計算には引き続き最低・最高難易度入力欄の平均値を使用します）。





---
Made by Gemiin 4 Neon Extra High in Antigravity