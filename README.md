# osuLazer2TaikoNauts

osu!lazer が管理するハッシュ化されたストレージから **osu!taiko 譜面** を抽出し、太鼓シミュレーター [TaikøNauts](https://taikonauts-docs.pages.dev/) で快適に遊べる環境を構築するための Windows 向けツールスイートです。

本プロジェクトは、役割の異なる **2つの独立ツール** で構成されています。

1. **BeatmapLinker** — osu!lazer の太鼓譜面をディスク容量ゼロ（シンボリックリンク）で TaikøNauts へ高速差分同期
2. **BeatmapRespacer** — 同期した譜面と `client.realm` のメタデータをもとに、タイトル順・難易度順・ステータス別・コレクション・カスタム検索などの選曲カテゴリー（`.def` 定義ファイル）を自動生成

---

##  全体ワークフロー

`BeatmapLinker` 単体でも TaikøNauts 上で譜面をプレイできますが、`BeatmapRespacer` と組み合わせることで、数百〜数万曲規模でも osu!lazer に近い感覚で快適に選曲できるようになります。

```text
osu!lazer (client.realm / files)
     │
     ▼  Step 1: BeatmapLinker（必須）
Songs/osuTaiko/
  └── シンボリックリンク群（追加容量ほぼゼロ） + manifest.json
     │
     ▼  Step 2: BeatmapRespacer（任意・おすすめ）
Songs/
  ├── osuTaiko_Title/       （タイトル順 ※osuTaiko内に直接生成も可）
  ├── osuTaiko_Difficulty/  （難易度帯別 ★N.00～★N.99）
  ├── osuTaiko_Status/      （Ranked / Qualified / Loved / ...）
  ├── osuTaiko_Collection/  （osu!lazer コレクション連携）
  └── osuTaiko_Custom/      （自由な検索条件のカスタムフォルダー）
     │
     ▼
TaikøNauts の選曲画面で F2 キーを押して再読み込み！
```

| ツール | 役割 | 主な入力 | 主な出力 |
| :--- | :--- | :--- | :--- |
| **BeatmapLinker** | osu!taiko 譜面の抽出・シンボリックリンク同期 | `client.realm`, `files` フォルダー | `Songs/osuTaiko/`（リンク群 + `manifest.json`） |
| **BeatmapRespacer** | 選曲カテゴリー・並び順・ボックス装飾の自動生成 | `client.realm`, `osuTaiko` フォルダー | `category.def`, `box.def`, `order.def`（相対パス参照） |

---

##  1. BeatmapLinker（譜面同期ツール）

osu!lazer 内のビートマップから **osu!taiko 譜面とその関連アセット** だけを抽出し、TaikøNauts の `Songs` フォルダー配下へシンボリックリンク形式で同期するツールです。

### 主な機能・共通仕様

- **容量ゼロのシンボリックリンク同期**
  - osu!lazer 内の原本（ハッシュファイル）を指すシンボリックリンクを生成するため、実体コピーによるストレージ消費がありません。
- **taiko 譜面専用フィルタリング**
  - osu!standard や mania などの他モード用 `.osu` ファイルを除外し、純粋な太鼓譜面と関連アセット（音源・背景画像・動画等）のみを抽出します。
- **`manifest.json` による超高速差分更新**
  - 前回同期時のハッシュ一覧と最新の Realm データをメモリ上で照合し、新規追加・更新・削除（osu! 側で消えた譜面の自動クリーンアップ）の差分だけをディスク操作します。
- **安心・安全設計（完全読み取り専用）**
  - osu!lazer の原本ファイル群や `client.realm` には一切書き込みません。
  - 削除対象となるのは、ツール管理下の `osuTaiko` 内にあるシンボリックリンクと空フォルダーのみです。
- **GUI / CLI ハイブリッド動作 & 設定永続化**
  - エクスプローラーからダブルクリックすると GUI が起動し、ターミナルやバッチファイルから呼び出すと自動で CLI モードとして動作します。
  - パス設定は同階層の `BL_config.json` に自動保存され、2回目以降は引数なしで自動実行できます。

### 生成されるディレクトリ構造

TaikøNauts の `Songs` フォルダーを指定すると、その直下に `osuTaiko` フォルダーが作成されます。

```text
Songs/
 └── osuTaiko/
      ├── manifest.json                     # 同期管理キャッシュ
      ├── error.log                         # エラー発生時のみ出力
      ├── <曲名>_<アーティスト>_<UUID>/
      │    ├── xxx [Oni].osu                # 譜面ファイル（シンボリックリンク）
      │    ├── audio.mp3                    # 音源ファイル（シンボリックリンク）
      │    └── bg.jpg                       # 背景画像等  （シンボリックリンク）
      └── ...
```

### BeatmapLinker の 3 つのエディション

共通の `manifest.json` 仕様のもと、3 つの AI（Antigravity / Claude / Codex）によって実装されたエディションを用意しています。詳細なオプションやビルド手順は各 README を参照してください。

| エディション | 特徴 | 詳細ドキュメント |
| :--- | :--- | :--- |
| **Antigravity Edition** | **洗練された GUI & ダークモード完備**<br>Windows テーマ自動連動ダークモード・参照ダイアログを備え、GUI 起動時にコンソール窓が出ないスマートな設計。`.NET 10` 完全単一 EXE。 | [👉 BL_Antigravity / README.md](BL_Antigravity/README.md) |
| **Claude Edition** | **CLI オプション充実 & 厳格な安全性チェック**<br>事前確認できる `--dry-run` やヘルプ表示の `--help` など豊富なコマンドライン引数、詳細な異常検知を実装。`.NET 8` 単一 EXE。 | [👉 BL_Claude / README.md](BL_Claude/README.md) |
| **Codex Edition** | **ミニマル堅牢設計 & スキーマ自動追従**<br>Realm スキーマバージョンの自動検出・手動指定オプション（`--realm-schema-version`）に対応したシンプルな `.NET 10` 実装。 | [👉 BL_Codex / README.md](BL_Codex/README.md) |

> **互換性について**: 3 エディションすべてが共通の `manifest.json` および `BL_config.json` スキーマで設計されているため、途中で別のエディションに切り替えても設定や差分更新がそのまま引き継がれます。

---

##  2. BeatmapRespacer（カテゴリー・選曲環境整理ツール）

`BeatmapLinker` で作成した `osuTaiko` フォルダーと osu!lazer の `client.realm` をもとに、TaikøNauts 用の定義ファイル（`category.def`・`box.def`・`order.def`）を一括生成し楽曲を整理する独立ツールです。

### 主な機能・共通仕様

- **実体・リンク一切無複製（相対パス参照）**
  - 譜面や音源・画像を複製せず、生成した `.def` ファイルから `osuTaiko` 内のリンクへ相対パスで参照します。変更のない `.def` ファイルは書き換えない差分出力仕様です。
- **5 つのカテゴリー + 自由なカスタムフォルダー**
  - **タイトル順** / **難易度順** / **ステータス別** / **コレクション** / **カスタム** の 5 カテゴリーを個別に ON/OFF 可能。
  - さらに、上記 **すべてのカテゴリー** に 0 個以上の **カスタムフォルダー** を自由に追加・並べ替えできます（例：難易度順カテゴリーに「適正難易度 ★8.80～9.20」ボックスを追加）。
- **多彩なソート順**
  - 五十音順・英語も五十音順（英字タイトルも発音ベースの読みで五十音に統合）・ローマ字順・難易度順・osu! コレクション順に対応しています。
- **強力なカスタムフォルダー検索エンジン**
  - フリーワード検索、`""` フレーズ検索、`OR` 優先グルーピング / スペース区切り AND 結合に対応。
  - `client.realm` のプロパティ名と osu! 公式検索エイリアス（`stars`, `bpm`, `od`, `ar`, `cs`, `hp`, `length`, `status`, `artist`, `creator`, `source`, `tag` 等）、比較演算子（`=`, `!=`, `>`, `>=`, `<`, `<=`）が使えます。
  - 例：`太鼓の達人 OR "Taiko no Tatsujin" かめりあ OR Camellia BPM>=200 stars>=8.80 stars<10.30`
- **`box.def` 全 12 項目カスタマイズ & 自動配色**
  - タイトル・ジャンル・説明文（アーティスト / 製作者 / ソース / ステータス / 難易度一覧の均等割り改行）や、背景画像・選曲音（複数素材時は「適正難易度」に最も近い譜面の素材を自動採用）まで細かく設定可能。
  - ステータスカラーや osu! 準拠の Star Rating カラー（`gamma(2.2)` 補間）、HSL 変換による `#FORECOLOR` / `#BACKCOLOR` 自動算出に対応しています。
- **GUI / CLI ハイブリッド & 安全なクリーンアップ**
  - GUI で設定した内容は同階層の `BR_config.json` に保存され、ターミナルやバッチから引数なしで自動再生成できます（3 エディション間で共通仕様のため、設定ファイルの相互移行が可能です）。
  - 「無効のカテゴリーを消去」ON 時は削除対象一覧の確認を挟み（CLI では `--delete-invalid-category` で確認スキップ可能）、`osuTaiko` 内のシンボリックリンクや `manifest.json` を誤削除しない安全設計です。

### 生成されるディレクトリ構造

`output` パスが空欄の場合は、`osuTaiko` の親フォルダー（通常は `Songs`）に出力されます。

```text
Songs/
 ├── osuTaiko/               # BeatmapLinker が管理
 │    ├── manifest.json
 │    ├── (category.def / order.def)  # ※「タイトル順にosuTaikoフォルダーを使う」ON時
 │    └── <曲名>_<アーティスト>_<UUID>/
 │
 ├── osuTaiko_Title/         # [タイトル順]（「タイトル順にosuTaikoフォルダーを使う」 OFF 時）
 ├── osuTaiko_Difficulty/    # [難易度順] Star_05/ など
 ├── osuTaiko_Status/        # [ステータス別] Status_Ranked/ など
 ├── osuTaiko_Collection/    # [コレクション] Col_01/ など
 └── osuTaiko_Custom/        # [カスタム] Custom_01/ など
```

### BeatmapRespacer の 3 つのエディション

こちらも共通仕様書をベースに、3 つの AI によるエディションを用意しています。細かな拡張機能や独自設定の詳細は各 README を参照してください。

| エディション | 特徴 | 詳細ドキュメント |
| :--- | :--- | :--- |
| **Antigravity Edition** | **WPF 製モダン GUI & 高精度ソート・フル機能搭載**<br>Windows 連動ダークモード・アコーディオン UI・専用 2D HSV カラーピッカーを搭載。Microsoft IME 形態素解析による漢字読み解決 + 充実した発音辞書による「英語も五十音順」、スキンのオーバーレイ画像から「フチなし色」自動合成にも対応。`.NET 10` 単一 EXE。 | [👉 BR_Antigravity / README.md](BR_Antigravity/README.md) |
| **Claude Edition** | **仕様書準拠の堅実設計 & .NET 8 対応**<br>シンプル構成と安定した動作が特徴。GUI でも詳細なログが確認可能。「英語も五十音順」やオーバーレイ合成/`#BOXCOLOR`色にも対応した `.NET 8` WinForms 実装。 | [👉 BR_Claude / README.md](BR_Claude/README.md) |
| **Codex Edition** | **軽量 WinForms & 独自カラー／読み変換対応**<br>オーバーレイ画像に馴染む `#FORECOLOR` / フチなし `#BACKCOLOR` の自動計算や、辞書＋ローマ字ベースの「英語も五十音順」を搭載。`.NET 10` 単一 EXE。 | [👉 BR_Codex / README.md](BR_Codex/README.md) |

---

##  エディションの選び方

`BeatmapLinker` と `BeatmapRespacer` は独立したツールのため、**どのエディション同士でも自由に組み合わせ可能** です（BL と BR を同じエディションで揃えることも、別々のエディションを組み合わせることもできます 例：`BL_Codex`と`BR_Antigravity`）。

迷った場合は、以下の特徴を目安に選んでみてください。

- **UI の使いやすさ・見た目・機能の充実度で選ぶなら → Antigravity Edition**
  - BL・BR ともにダークモード対応の見やすい GUI を備えており、特に BR は WPF 製 UI・IME 形態素解析による自然な日本語／英語五十音ソート・専用カラーピッカーなど、日常使いに嬉しい細部まで丁寧に作り込まれています。
- **ドライラン確認を重視するなら → Claude Edition**
  - BL の `--dry-run` 機能や細やかな異常検知が魅力です。`.NET 8` 環境でビルドしたい場合にも適しています。
- **ミニマルな構成を好むなら → Codex Edition**
  - 余計な要素を抑えた軽快な作りで、BL のスキーマバージョン指定や BR の軽量な WinForms 動作が特長です。

---

##  動作要件・前提設定

- **OS**: Windows 10 (バージョン 1703 以降) / Windows 11 (64bit)
- **Windows 開発者モード（BeatmapLinker 利用時に強く推奨）**:
  - Windows の **[設定] > [システム] > [詳細設定] > [開発者向け]** で **「開発者モード」をオン** にしてください。
  - 有効にすることで、シンボリックリンク作成時の管理者権限（UAC ダイアログ）昇格なしで実行できます。
- **TaikøNauts**:
  - `BeatmapRespacer` の `box.def` 全 12 項目仕様は TaikøNauts **β2025.1214.0 以降** を想定しています。
- **ビルド環境（ソースからビルドする場合のみ）**:
  - Antigravity Edition / Codex Edition: [.NET 10 SDK](https://dotnet.microsoft.com/download)
  - Claude Edition: [.NET 8 SDK](https://dotnet.microsoft.com/download)

---

##  クイックスタート（ビルド & 2ステップ実行）

リリースページからお好みのエディションをダウンロードして利用するか、各エディションのフォルダー内でビルドして単一の自己完結型 EXE を生成してください。

### Step 1: BeatmapLinker で譜面を同期する

```powershell
# 例: Antigravity 版をビルドする場合
cd BL_Antigravity
dotnet publish -c Release

# 生成された EXE を起動（初回のみ TaikøNauts の Songs パスを指定）
.\bin\Release\net10.0-windows\win-x64\publish\BeatmapLinker.exe --output_path "D:\TaikoNauts\Songs"
```

※ エクスプローラーから `BeatmapLinker.exe` をダブルクリックすれば、GUI 上でフォルダーを選択して実行することもできます。

### Step 2: BeatmapRespacer でカテゴリーを自動生成する

```powershell
# 例: Antigravity 版をビルドする場合
cd BR_Antigravity
dotnet publish -c Release
```

1. 出力された `BeatmapRespacer.exe` を **初回はエクスプローラーからダブルクリック** して GUI を開きます。
2. `client.realm` と Step 1 で作成した `osuTaiko` フォルダーを指定し、お好みのカテゴリーやデザインを設定して **「保存して実行」** をクリックします。
3. 完了後、TaikøNauts の選曲画面で **F2 キー** を押すと、同期された譜面と生成したカテゴリーが即座に反映されます。

> **Tip（2回目以降の自動化）**: `BeatmapLinker` は `BL_config.json`、`BeatmapRespacer` は `BR_config.json` に初回設定を保存するため、**同じフォルダーに並べて配置しても設定ファイルが競合しません**。2回目以降はバッチファイル等で `BeatmapLinker.exe` → `BeatmapRespacer.exe` を順番に引数なしで呼ぶだけで、譜面の差分同期からカテゴリーの再生成まで一気に完了します。

---

##  リポジトリ構成 & 設計ドキュメント

```text
osuLazer2TaikoNauts/
 ├── BL_Antigravity/                  # BeatmapLinker (Antigravity Edition)
 ├── BL_Claude/                       # BeatmapLinker (Claude Edition)
 ├── BL_Codex/                        # BeatmapLinker (Codex Edition)
 ├── BR_Antigravity/                  # BeatmapRespacer (Antigravity Edition)
 ├── BR_Claude/                       # BeatmapRespacer (Claude Edition)
 ├── BR_Codex/                        # BeatmapRespacer (Codex Edition)
 ├── BeatmapLinker設計仕様書(笑).md    # BeatmapLinker の設計仕様書
 └── BeatmapRespacer設計書･仕様著.md   # BeatmapRespacer の設計書・仕様書
```

- [📄 BeatmapLinker 設計仕様書](<BeatmapLinker設計仕様書(笑).md>)
- [📄 BeatmapRespacer 設計書・仕様書](<BeatmapRespacer設計書･仕様著.md>)

---

##  トラブルシューティング

- **「シンボリックリンクを作成できない」というエラーが出る（BeatmapLinker）**:
  - Windows の「開発者モード」を有効にするか、実行ファイルを右クリックして「管理者として実行」してください。
- **osu!lazer のデータベース（`client.realm`）が開けない**:
  - osu!lazer 起動中にロックされる場合があるため、一度 osu!lazer を終了してから再実行してください。
  - osu!lazer のアップデートにより Realm のファイル形式バージョンが上がった場合は、各 `.csproj` の `Realm` パッケージバージョンを更新して再ビルドする必要があります。
- **BeatmapRespacer をコマンドラインから初回実行するとエラー（終了コード `1`）になる**:
  - 初回 CLI 起動時は同階層にテンプレートの `BR_config.json` を自動生成して終了する仕様です。GUI から設定を保存するか、生成された `BR_config.json` にパスを記入してから再実行してください。
- **バッチファイル実行時に無効カテゴリー削除の確認で止まってしまう（BeatmapRespacer）**:
  - 実行時引数に `--delete-invalid-category` を付けることで、確認プロンプトをスキップしてログ出力のみで自動続行できます。
- **TaikøNauts に曲やカテゴリーが反映されない**:
  - TaikøNauts の `songPath` 設定を確認し、選曲画面で **F2 キー** を押して曲リストを再読み込みしてください。詳しくは TaikøNauts 公式ドキュメントを参照してください。

---

##  免責事項 / クレジット

- 本プロジェクトは趣味で開発された非公式ツールです。
- 設計以外はすべて AI に丸投げのため細かい実装は把握していません。問い合わせられても答えられる範囲には限界があります。
  - README の記述も AI が行っています (細かな修正は作者本人が行っています)。
- 本ソフトの使用において発生したいかなる損害に関して、作者は一切の責任を負いません。
- 全ての環境において正常な動作は保証できません。
  - 作者の環境は Windows Insider Preview 版のため、製品版と挙動・仕様が異なる場合があります。

### 参考リンク

- [osu! 公式サイト](https://osu.ppy.sh/)
- [TaikøNauts 公式ドキュメント](https://taikonauts-docs.pages.dev/)
- [TaikøNauts 譜面管理システム解説](https://taikonauts-docs.pages.dev/docs/SongSystem/CategoryAndOrder)
