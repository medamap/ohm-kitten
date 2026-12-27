# OHM-Kitten ネイティブ版

Z80 パックを内蔵した NativeAOT 共有ライブラリです。実行側の .NET インストールやパックの配置は不要です。対象 OS の Native ABI ジョブの成果物を展開するか、以下の手順でビルドします。

## Linux での導入とサンプル

.NET 10 SDK と Clang、zlib 開発パッケージ（Ubuntu なら `clang zlib1g-dev`）を用意し、リポジトリ直下で実行します。

```sh
dotnet publish src/OhmKitten.Native -c Release -r linux-x64 -o out
cc -std=c11 -Iout samples/native/assemble.c -Lout -l:OhmKitten.Native.so -Wl,-rpath,'$ORIGIN' -o out/sample
./out/sample
cc -std=c11 -Iout tests/native/abi.c -Lout -l:OhmKitten.Native.so -Wl,-rpath,'$ORIGIN' -o out/abi
./out/abi
```

[サンプル](../samples/native/assemble.c) は `ORG $8000`、`LD A,42`、`RET` を渡し、配置アドレスとバイト列を 16 進で表示します。Linux x64 での実行結果は次の通りです。

```text
8000: 3E 2A C9
```

Windows では Visual Studio の「C++ によるデスクトップ開発」を用意します。各 OS 上で同じ publish コマンドの RID を変更します。

| RID | 共有ライブラリ | エクスポート確認 |
| --- | --- | --- |
| linux-x64 | OhmKitten.Native.so | `nm -D --defined-only OhmKitten.Native.so` |
| win-x64 | OhmKitten.Native.dll | `dumpbin /exports OhmKitten.Native.dll` |
| osx-arm64 / osx-x64 | OhmKitten.Native.dylib | `nm -gU OhmKitten.Native.dylib` |

同梱の [ohm_kitten.h](../src/OhmKitten.Native/ohm_kitten.h) をインクルードし、ターゲットと同じアーキテクチャでリンクします。Windows ではインポートライブラリをリンクし DLL を実行ファイルの横に置きます。呼出規約は cdecl、構造体は標準アラインメントです。NativeAOT ライブラリはプロセス終了までロードしておきます。

Windows で自分でビルドした場合は、`src/OhmKitten.Native/bin/Release/net10.0/win-x64/native/OhmKitten.Native.lib` をリンクに使います。

## macOS でのビルドと実行

.NET 10 SDK と Xcode Command Line Tools を用意します。Apple Silicon では次の手順でビルドし、リンク先を確認します。Intel Mac では RID を `osx-x64` に変更します。

```sh
dotnet publish src/OhmKitten.Native -c Release -r osx-arm64 -o out
otool -L out/OhmKitten.Native.dylib
```

NativeAOT が追加する未使用の OpenSSL と Brotli のリンク指定をプロジェクトで除外しています。Homebrew の `openssl@3`、`brotli` やビルド時の `LIBRARY_PATH` 設定を不要にするための変更です。変更後の macOS 実機確認は 2026-12-27 に実施済みです。`LIBRARY_PATH` なしで publish が成功し、`otool -L` の出力に `libssl`、`libcrypto`、`libbrotli*` や Homebrew の絶対パスがないこと、ABI テストが通ることを確認しました。

実行時は呼び出し元と同じアーキテクチャの dylib をローダーが参照できる場所に置きます。.NET SDK や Xcode は不要です。旧版の osx-arm64 ビルドでは、リンク時に Homebrew の `openssl@3` と `brotli` の lib ディレクトリを `LIBRARY_PATH` に指定する必要がありました。この方法で作成した dylib には絶対パスが記録されるため、実行先にも両パッケージが同じパスに必要です。

## 呼び出しと所有権

`ohm_assemble(source, name, &result)` に NUL 終端 UTF-8 のソースとソース名、書き込み可能な `const ohm_result *` のアドレスを渡します。文字列は最初の NUL までが入力です。入力は呼び出し側の所有で、復帰まで有効にします。名前を NULL にすると `main` になります。呼び出しごとに独立したセッションが動き、並列実行できます。

| 戻り値 | 結果と処理 |
| --- | --- |
| 0 OHM_OK | `images[0..image_count)` に配置順の全領域。各領域の `address` から `length` バイトを `bytes` から読みます。出力が空の場合も成功します。 |
| 1 OHM_DIAGNOSTICS | `image_count` は 0、`images` は NULL。全診断を表示してソースを修正します。 |
| 2 OHM_INVALID_ARGUMENT | ソースまたは出力先が NULL、名前が空か空白のみ、または UTF-8 が不正です。引数を修正します。 |
| 3 OHM_INTERNAL_ERROR | パック初期化失敗などの内部エラーです。処理を中止し、戻り値を記録します。 |

戻り値 0 と 1 では、読み取り後に **必ず一度だけ** `ohm_free(result)` を呼びます。配列、バイト列、文字列はすべて結果が所有します。個別解放は禁止です。解放後も必要なデータは事前にコピーしてください。別の呼び出しでは以前の結果は失効しません。2 と 3 では出力先があれば NULL が書かれます。`ohm_free(NULL)` は安全です。

診断は `diagnostics[0..diagnostic_count)` を走査します。`code`（例 `OHM-SYN-001`）で判別し、`message` を表示します。`source_name` があれば `line` と `column` は 1 始まりです。位置情報がない場合は名前が NULL、行と列が 0 です。出力文字列もすべて NUL 終端 UTF-8 です。
