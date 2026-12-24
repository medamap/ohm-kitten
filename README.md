# OHM-Kitten（王蟲子猫）

Z80 アセンブラ「OHM-Z80」の互換実装を、現代の基盤の上に再実装したクロスアセンブラです。

OHM-Z80 は、大貫信昭氏によって開発され、『Oh!X』1990年3月号に掲載された、S-OS 上で動作するアセンブラです。式の評価、構造化制御、マクロ、モジュール分割とリンクまでを備えた、当時としては破格に高機能なアセンブラでした。OHM-Kitten はその文法互換を目標に、.NET 上のライブラリ（DLL）としてゼロから書き起こした再実装です。原作者および出版社とは関係のない、互換を目的とした独立のプロジェクトです。

名前の由来： 育児放棄された子猫を、通りすがりの王蟲（おうむし）が拾って育てました。王蟲に育てられた子猫は、子猫のまま大人になり、やがて知恵と力を得て王蟲の群れの女王になりました。その群れこそが、各 CPU のためのアセンブラであり、リンカであり、ライブラリアンです。だからこのアセンブラは、CPU を差し替えられる設計になっています。

## 特徴

- **CPU 定義パック方式**： 命令表・文法・最適化規則・構造化条件の下降規則を、CPU ごとの「定義パック」（JSON）として外付けにします。アセンブラ本体に CPU 固有の知識は埋め込まれていません。現在は Z80 パックを出荷しています（命令定義 781 件）。
- **OHM 文法の再現**： Zilog 記法の Z80 命令一式に加え、代入形（`A=B`）、ヘッドレス呼出、3 オペランド連鎖形といった OHM 独自の表記、構造化制御（IF / WHILE / UNTIL / DO / EXIT、`{ }` と `[ ]` のブロック）、マクロ（ローカルラベル・再帰の循環検出つき）、条件付きアセンブル（$IF 系）、モジュール（PUBLIC / EXTRN）、名前空間（`NAMESPACE` とリンク時配置）と、オブジェクトモデル／リンカによるリンク時再配置を備えます。
- **リンカとライブラリアン**： 複数オブジェクトのリンク（4 つの配置モード）と、必要なモジュールだけを引き込むライブラリ（OHML 形式）を備えます。出力形式は raw バイナリと S-OS .OBJ 形式です。
- **動的ソース API**： ソース文字列をそのまま渡してアセンブルできます。ファサードはステートレスかつスレッドセーフで、呼び出しごとに独立したセッションが走ります。
- **fail-closed な設計**： 根拠資料から確定できない文法要素は、推測でバイトを生成せず、診断を出して停止します。

## 到達状況

- OHM-Z80 のマニュアル（文法の正本）と、原典プログラムや当時の実在ソースとの照合から確定できる範囲をカバーしています。確定できない合成シーケンス等は未確定として残し、診断で停止します（残件は原典を実機環境で動かす収穫作業＝「手順2」待ちです）。
- 検証実績： 当時の実在ソースでの照合で、生成イメージが当時のバイナリと先頭セグメントで完全一致したケースを確認しています。
- このスナップショットのテストは **2,218 件すべて合格**しています。

## ビルドと使い方

必要なもの： .NET 10 SDK。

```sh
dotnet build OhmKitten.sln
dotnet test OhmKitten.sln
```

### ライブラリとして使う（ファサード API）

```csharp
using Microsoft.Extensions.DependencyInjection;
using OhmKitten.Composition;
using OhmKitten.CpuAbstraction.Application;
using OhmKitten.CpuAbstraction.Domain;

// Z80 パック（packs/z80/z80.pack.json）を読み込む
var services = new ServiceCollection();
services.AddCpuAbstraction();
using var provider = services.BuildServiceProvider();
var reader = provider.GetRequiredService<ICpuPackJsonReader>();
var loader = provider.GetRequiredService<ICpuPackLoader>();
var pack = reader.Read(File.ReadAllText("packs/z80/z80.pack.json"));
var resolved = loader.Resolve(pack, Array.Empty<CpuPack>());

// 動的ソースをアセンブルする
using var assembler = OhmAssembler.Create(b => b.AddCpuPack(resolved.Resolved!));
var result = assembler.Facade.Assemble(
    "        ORG $8000\n        LD A,42\n        RET\n");
if (result.Success)
{
    byte[] image = result.Image.ToArray(); // 3E 2A C9
}
```

### ネイティブ共有ライブラリ（C ABI）

Windows、Linux、macOS 向けのビルド方法と C からの呼び出し例は [ネイティブ版マニュアル](docs/NATIVE.md) を参照してください。

### 純粋 Z80 CLI（ohm-kitten-pure）

OHM 独自の拡張文法を除いた、純粋な標準 Z80 アセンブラとしての CLI です。

```sh
ohm-kitten-pure <input.asm> [-o <output.bin>] [options]
ohm-kitten-pure <input.asm> <output.bin> [options]
```

オプション： `-o/--output`、`-l/--list`、`-k/--lowercase`、`--encoding <utf-8|shift_jis>`、`--pack <file>`、`--strict-namespaces`、`--org GROUP=ADDRESS`、`--alignment GROUP=N`、`-h/--help`、`-v/--version`。
終了コード： 0 = 成功、1 = アセンブル診断あり（バイナリは生成されません）、2 = 引数または入出力エラー。

### リリース成果物

- 純粋 CLI の自己完結ビルド（.NET ランタイム同梱、別途インストール不要）： macOS (Apple Silicon) / macOS (Intel) / Windows x64 / Linux x64 の 4 プラットフォーム分。
- DLL 一式： `OhmKitten.*` アセンブリと Z80 パック（プラットフォーム中立）。

## リファレンス

言語・CLI・API の詳細は [docs/REFERENCE.md](docs/REFERENCE.md) を参照してください。

## クレジット

OHM-Kitten は、Z80 アセンブラ「OHM-Z80」の互換実装です。
・OHM-Z80 は、大貫信昭氏によって開発され、『Oh!X』1990年3月号に掲載された、S-OS 上で動作するアセンブラです。
・OHM-Z80 の著作権は大貫信昭氏にあります。OHM-Z80 は「S-OS アプリケーションフリーソフト化計画」（S-OS "SWORD" の MOOK 化にあたって『Oh!X』誌上で実施された計画）において、著作権を作者に残したまま、プログラムのコピー・配布が許可されました（『Oh!X』1995年2月号の収録予定リストでフリー許可を確認）。
・OHM-Kitten は、原作者および出版社とは関係のない、互換を目的とした独立の再実装です。
・本リポジトリの MIT ライセンスは、OHM-Kitten の実装にのみ適用されます。OHM-Z80 自体には適用されません。
制作： 監督：ぽっぽ／マネージャー：藤堂胡桃／実装担当：雪代 晶、ピック

## ライセンス

MIT License（[LICENSE](LICENSE) を参照）。このライセンスは OHM-Kitten の実装にのみ適用され、OHM-Z80 自体には適用されません。
