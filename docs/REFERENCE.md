# OHM-Kitten リファレンス

OHM-Kitten の言語（OHM 文法）、純粋 Z80 CLI、ライブラリ API のリファレンスです。文法の正本は OHM-Z80 のマニュアルであり、本書は現在の実装が受理する範囲を、実装と出荷パックの実物に基づいて記述します。確定できない要素は推測で補わず、診断で停止する範囲として明示します。

---

## 1. 言語リファレンス

### 1.1 ソースの形

- 1 行は「ラベル定義（行頭シンボル）」「ステートメント」「コメント（`;` 以降）」から構成されます。
- `:` で区切って 1 行に複数のステートメントを書けます（M スイッチ）。
- ニーモニックやレジスタ名の大文字・小文字は K スイッチで許可されます（既定は大文字のみ）。
- ソースの文字コードは既定で UTF-8、文字列リテラルの既定は Shift-JIS です（オプションで変更可能）。

### 1.2 スイッチ

原典の 12 スイッチを型付きで扱います。優先順位は「API 指定 ＞ ソース内の $SW ＞ 既定値」です。

| スイッチ | 意味 |
|---|---|
| A | オブジェクトのないアドレスもリストに出す |
| B | エラーでバッチを止める |
| C | `:` をデータ区切りとしても扱う |
| K | 小文字ニーモニックを許可する |
| L | ラベル定義で未定義参照をチェックする |
| M | マルチステートメントを許可する |
| S | 分割アセンブルでファイルごとにオブジェクトを保存する |
| T | リストでタブを展開する |
| Y | 乗除の優先順位体系を切り替える |
| 1 | パス 1 でもリストを出す |
| ? | 保存前に確認する（対話要素） |
| % | `%` 先行シンボルを許可する |

現在の実装の既定値は L のみ ON、その他は OFF です（既定値の最終確定は原典照合待ちのため、暫定値として分離されています）。

### 1.3 命令（Z80 パック）

- Zilog 記法の Z80 命令一式を、出荷パック `packs/z80/z80.pack.json` の命令定義（781 件）に基づいて受理します。命令表はアセンブラ本体ではなくパック側のデータです。
- 非公式命令（未文書化の半レジスタ IXH/IXL/IYH/IYL、SLL、IN (C)、OUT (C),0 など）は、実機・資料で確認できた範囲を「実証済み（EmpiricallyStable）」として収録しています。
- 各命令定義は証拠区分（Documented = 資料に明記／Corroborated = 原典プログラム等との照合／EmpiricallyStable = 実証済み／Unverified = 未確定）を保持します。

### 1.4 OHM 拡張表記

- **代入形**： `A=B` のような代入形は、対応する LD として受理されます。
- **ヘッドレス呼出**： ステートメント位置に裸のシンボル（または `$` で始まらない数値）を書くと CALL として扱われます。同じ行に RET が続けば JP に置き換わります（条件付きも同様）。
- **3 オペランド連鎖形**： LD の 3 オペランド形と代入の連鎖を、パックの規則データに基づいて受理します。
- **複数オペランド**： INC / PUSH などは `,` や `/` で区切った複数オペランドを受理します。
- **表記依存の最適化**： ソースに書かれたリテラルそのものに対してのみ適用されます（例： `LD A,0` → `XOR A`、`CP A,0` → `OR A`、`CP r,0` → `INC r` / `DEC r`。`00H` と書けば適用されません）。計算で得られた値や構造化下降の内部値には適用されません。

### 1.5 疑似命令

`ORG`、`OFFSET`、`DB`、`DM`、`DW`、`DS`、`EQU`、`ASET`、`END`、`NAMESPACE` の 10 種を分類・受理します（バイト生成はセッションが行います）。マクロについては `MACRO` / `ENDM`、モジュール連携については `PUBLIC` / `EXTRN` を受理します。

### 1.6 式

- リテラル： 10 進数、`$XXXX` 形式と `XXXXH` 形式の 16 進数、文字リテラル（`"A"` のように 1 文字＝その ASCII コード。複数文字は診断で停止します）、`$NO`（現在の行番号）。
- 数値リテラルは値と元の表記文字列の両方を保持します（`0` と `00H` は区別されます。これは表記依存最適化の前提です）。
- 演算子と優先順位は Y スイッチで 2 体系を切り替えます。単項の `+` / `-`、括弧、複合式を受理します。
- 処理はすべて InvariantCulture で行われ、ロケールに依存しません。

### 1.7 シンボルとスコープ

- シンボル書式は原典の禁止集合に基づきます。`#`、`[`、`]`、`!`、`@` を含む綴り（例： `#PEEK`、`[LABEL]`）も受理します。`%` 先行は % スイッチで許可されます。
- ローカルラベル（モジュールのライブラリ化のための機構）を備えます。
- `NAMESPACE <name>` は後続ラベルの名前空間を切り替えます。修飾参照は `NAMESPACE::LABEL` 形式です。修飾のない参照は同一ファイル内の一意な定義から解決され、曖昧な名前や別ファイルの定義には修飾が必要です。`StrictNamespaces` / `--strict-namespaces` を有効にすると常に修飾が必要になります。
- モジュール修飾 `MODULE::LABEL` とグローバルスコープ表記 `$$` も扱います。モジュール修飾と名前空間修飾は別の仕組みとして共存します。

### 1.8 構造化制御

- 形式： `IF` / `EF`（ELSEIF）/ `ELSE` / `FI`（ENDIF）、`WHILE`、`UNTIL`、`DO`、`EXIT`。ブロック区切りは `{ }` が正形で、`[ ]` で代用できます。行末の `:` は THEN の代用になります。1 行 IF（`IF <条件> THEN <文>`）も受理します。
- 条件式： レジスタと値の比較（`A=`、`HL=` など全形）、`BIT(n, r)`、メモリ参照形、AND / OR の短絡分解を受理します。
- 分岐方針は `$JMP`（既定）/ `$JR` / `$JP` で切り替えます。隠しラベルは利用者のシンボル表には現れません。
- ループ外の `EXIT` は診断（OHM-STR-004）で停止します。

### 1.9 マクロ

- `MACRO` / `ENDM` による定義、仮引数、マクロ内ローカルラベルを備えます。
- 無限ループ対策は 3 層です： (1) 同じマクロが同じ引数で展開中に再入したら、循環として即座にエラーにし、展開チェーンを示します（引数が変わる正当な再帰は通ります）。(2) 展開の深さに上限があります。(3) 生成行数の総量に上限があります。

### 1.10 条件付きアセンブルと $ コマンド

- 条件付きアセンブル： `$IF` / `$IF1` / `$IF2` / `$ELSE` / `$ENDIF`（文字列比較形を含む）。
- $ コマンド： `$INCLUDE`、`$CHAIN`（ソース供給ポート経由で解決）、`$SW`（スイッチのソース内指定）、`$LIST`、モジュール枠の `$BEGIN` / `$END` を受理します。

### 1.11 モジュールとリンク

- `PUBLIC` / `EXTRN` によるモジュール間連携を扱います。
- リンクは独立した責任領域で、配置モードは 4 つです： (a) 単一の ORG を無視してリンク、(b) 単一の ORG を基準にリンク、(c) すべての ORG を尊重、(d) ORG を完全に無視。
- `NAMESPACE` ごとの配置はリンク時に指定できます。CLI では `--org GROUP=ADDRESS` と `--alignment GROUP=N` を使い、開始アドレスと境界を設定します。未指定の名前空間は選択した配置モードに従います。
- ライブラリ（OHML 形式）からは、EXTRN で参照されたモジュールだけが推移的に引き込まれます。未解決の参照は診断で停止します（黙って読み飛ばしません）。

### 1.12 出力形式

- バイナリ： raw バイナリ、S-OS .OBJ 形式（18 バイトヘッダ＋本体。ヘッダのフィールド配置は原典照合待ちの暫定で、定数として分離されています）。
- オブジェクト形式 OHMO（マジック "OHMO"、末尾 CRC32）、ライブラリ形式 OHML（マジック "OHML"）。どちらも決定的な書き出し（同じ入力からは常に同じバイト列）です。
- リスティング： 最終アドレスとバイト列から生成され、各行に出所（インクルード／マクロ展開の由来）が付きます。

### 1.13 未確定の範囲（診断で停止するもの）

以下は根拠資料から確定できていないため、推測で生成せず診断で停止します（原典を実機環境で動かす収穫作業＝手順2の待ちです）。

- マニュアル付録表の合成セルのうち、文書と原典照合で確定できなかったもの。
- 構造化条件の下降のうち未確定の群（レジスタ同士の一部比較、IX/IY の 16 ビット比較、`DO IX` / `DO IY`、非ゼロの `rr <> nn`、裸のレジスタ真理値テストなど）。
- 複数文字リテラルの意味、`CALL ##` の `##` の意味、スイッチ既定値の最終確定、S-OS .OBJ ヘッダの実レイアウト。

### 1.14 診断

診断は構造化された値（コード、メッセージ、位置＝ソース名・行・列、出所チェーン）です。コードは `OHM-SYN-*`（文法）、`OHM-GEN-*`（一般）、`OHM-SYM-*`（シンボル）、`OHM-MAC-*`（マクロ）、`OHM-STR-*`（構造化制御）、`OHM-PCK-*`（パック）、`OHM-CMD-*`（$ コマンド）、`OHM-LNK-*`（リンク）などの体系です。アセンブル結果は all-or-nothing で、診断が 1 件でもあればバイナリは生成されません。

---

## 2. CLI リファレンス（ohm-kitten-pure）

OHM 独自の拡張文法を除いた、純粋な標準 Z80 アセンブラとしての CLI です（内部では `pure-z80` 方言を使います）。

```
ohm-kitten-pure <input.asm> [-o <output.bin>] [options]
ohm-kitten-pure <input.asm> <output.bin> [options]
```

| オプション | 意味 |
|---|---|
| `-o, --output <file>` | 出力バイナリのパス（既定： 入力名の拡張子を `.bin` に変えたもの） |
| `-l, --list <file>` | アセンブルリストをファイルに書く |
| `-k, --lowercase` | 小文字のニーモニックとレジスタ名を許可する |
| `--encoding <utf-8\|shift_jis>` | ソースの文字コード（既定： utf-8） |
| `--pack <file>` | Z80 CPU パック JSON のパスを上書きする |
| `--strict-namespaces` | シンボル参照に常に名前空間修飾を要求する |
| `--org GROUP=ADDRESS` | 名前空間の開始アドレスを設定する（10 進数または `0x` 形式） |
| `--alignment GROUP=N` | 名前空間の開始位置を N バイト境界に切り上げる |
| `-h, --help` | ヘルプを表示して終了 |
| `-v, --version` | バージョンとクレジットを表示して終了 |

終了コード：

| コード | 意味 |
|---|---|
| 0 | アセンブル成功、出力バイナリを書き出した |
| 1 | アセンブル診断あり（出力バイナリは生成されない）。診断は `<file>:<line>:<col>: [<CODE>] <message>` 形式で標準エラーに出る |
| 2 | 引数エラー、またはファイル入出力エラー |

言語範囲： 標準の Zilog Z80 ニーモニックと一般的な疑似命令（ORG、OFFSET、DB、DM、DW、DS、EQU、ASET、END）に加え、名前空間用の `NAMESPACE` を受理します。OHM 独自の拡張（代入形 `A=B`、構造化制御、$ コマンド、ヘッドレス呼出、CALL+RET の畳み込み、複数オペランド省略形、3 オペランド連鎖 LD）は診断で拒否します。同梱パックは実行ファイルの隣の `packs/z80/z80.pack.json` から自動で解決されます。

---

## 3. API リファレンス

### 3.1 構成

公開面は合成ルート `OhmKitten.Composition` の `OhmAssembler` です。

```csharp
using var assembler = OhmAssembler.Create(b => b
    .AddCpuPack(resolvedPack));          // ResolvedCpuPack / VerifiedCpuPack / AddCpuPacks も可
assembler.RegisteredCpuIds;              // 登録済み CPU パックの ID 一覧
assembler.Facade;                        // IAssemblerFacade
assembler.Library;                       // IOhmLibraryOperations
```

`OhmAssemblerBuilder` は `AddCpuPack` / `AddCpuPacks`（パックの明示登録。リフレクションによる自動発見はしません）と `ConfigureServices`（追加の DI 登録）を提供します。パック JSON の読み込みは `OhmKitten.CpuAbstraction` の `ICpuPackJsonReader` と `ICpuPackLoader` を使います。パックは検証キットのゲート（失敗 0 件かつ確定パス 1 件以上）を通らないと受理されません。

### 3.2 IAssemblerFacade

```csharp
public interface IAssemblerFacade
{
    Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources, string entrySource);
    Result<SourceObject> AssembleToObject(
        IReadOnlyDictionary<string, string> sources, string entrySource,
        AssemblySessionConfiguration? configuration, IInteractivePort? interactivePort = null);
    Result<SourceObject> AssembleToObject(
        ISourceStore sourceStore, string entrySource,
        AssemblySessionConfiguration? configuration = null, IInteractivePort? interactivePort = null);
    AssemblyResult Assemble(
        IReadOnlyDictionary<string, string> sources, string entrySource,
        AssemblySessionConfiguration? configuration = null, IInteractivePort? interactivePort = null);
    AssemblyResult Assemble(
        ISourceStore sourceStore, string entrySource,
        AssemblySessionConfiguration? configuration = null, IInteractivePort? interactivePort = null);
    AssemblyResult Assemble(
        string source, string entrySource = "main",
        AssemblySessionConfiguration? configuration = null, IInteractivePort? interactivePort = null);
}
```

- `AssembleToObject` はリンクせずにオブジェクト（SourceObject）を返します。
- `Assemble` は配置済みバイト列までを通しで実行します。単一文字列の overload は、動的に生成したソースを一時ファイルなしでアセンブルするためのものです。
- 実装はステートレスかつスレッドセーフです。呼び出しごとに独立した 2 パスセッションが走り、シンボルの持ち越しはありません。

`AssemblyResult` の主なプロパティ： `Success`、`Image`（最初の配置イメージ）、`PlacedImages`（アドレス範囲つきの全イメージ）、`SourceObject`、`Symbols`（シンボルスナップショット）、`Listing`、`Diagnostics`。

### 3.3 ライブラリ操作（IOhmLibraryOperations）

```csharp
Result<LibraryArchive> Create(IReadOnlyList<LibraryModule> modules);
Result<LibraryArchive> Add(LibraryArchive archive, LibraryModule module);
Result<LibraryArchive> Open(ReadOnlySpan<byte> data);
byte[] Write(LibraryArchive archive);
Result<IReadOnlyList<LibraryModule>> Select(LibraryArchive archive, IReadOnlyList<string> externals);
```

`Select` は EXTRN シンボルから推移閉包の順でモジュールを返します。未解決は失敗として返り、黙って欠落させることはありません。`Write` の出力は決定的です（モジュール名・索引シンボルは序数順ソート、メタデータ固定）。

### 3.4 オプションと対話ポート

- `AssembleOptions` / `AssemblySessionConfiguration` で、CPU、ソース文字コード、文字列リテラルの文字コード、12 スイッチの上書き（未指定＝ null）、修飾必須の `StrictNamespaces` を指定します。優先順位はスイッチについて「API ＞ $SW ＞ 既定値」です。
- 対話要素（? スイッチの保存前確認、B スイッチ、$HITKEY）は `IInteractivePort` 経由です。メッセージイベント方式とコールバック方式を選べ、無応答の場合の扱い（既定の答え／例外）も選べます。

### 3.5 CPU 定義パック

パックは JSON（例： `packs/z80/z80.pack.json`）で、命令定義（フィールド合成・複数ワード・状態ゲート・再帰展開）、サブセット所属、エンディアンネス（バイト順＋ワード順を明示データとして保持）、非公式命令の状態分類（Documented / VendorReserved / EmpiricallyStable / RevisionDependent / Unstable / Trap ＋ 適用リビジョン ＋ 証拠の確からしさ）、表記依存最適化規則、分岐規則、構造化条件の下降規則を含みます。新しい CPU は、パックを作成して検証キットのゲートを通すことで追加できます。
