# OHM-Z80 適合コーパス

OHM-Z80 互換アセンブラの適合性を検証するための、言語中立テキスト形式のケース集。
1ファイル1ケース（`.case`）で、期待バイト列と期待診断を保持する。

## ディレクトリ

- `valid/`: 受理されなければならない入力。`bytes` は exact か `undetermined`。
- `invalid/`: 拒否されなければならない入力。`bytes` は `empty`、診断コードを1件以上期待する。
- `boundary/`: 値域境界（即値フィールドごとに min / max / max+1 を揃える）。
- `recorded/`: 提案レコード。構造検証のみで、期待値が未確定のものを含む。
- `manifest.tsv`: 全 `.case` の path / sha256 / suite / class / bytes の一覧。

## `.case` 形式

- `source:` 行より前が `key: value` 形式のヘッダ、以降が逐語のソース断片。
- 必須キーは `id` `suite` `class` `bytes` `diagnostics` `evidence` `provenance`。
- `bytes` は16進ペア列（大文字・空白区切り）、`empty`（0バイト）、
  または `undetermined`（未確定。比較を飛ばす）。
- `diagnostics` は診断コードのカンマ区切り、または空（診断なし）。
- `evidence` と `provenance` は根拠と来歴を書く単行。
