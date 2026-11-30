# BoxBox

iRacing と Le Mans Ultimate (LMU) で使う、自分用のピットウォールです。SimHub のプラグインとして動き、PC のサブモニターに全画面のピットウォールを出します。

> いまは最小版です。燃費とタイミング表だけが動きます。実際の SimHub ではまだ動作を確認していません(下の「未確認の点」を参照)。

## できること(最小版)

- **燃費**: 直近5周の平均消費、残り周回、ゴールまでに必要な燃料と追加量。ピットレーンを通った周と、大きく外れた周は平均から除きます。
- **タイミング表**: 自分のクラスの順位、ギャップ、前の車との差(縮まっていれば青、開いていれば橙)、Last / Best、ピット回数と前回のピットレーン時間。ピット中の車は「IN PIT」と経過秒数を出します。
- **ヘッダー**: 残り時間、周回、ローカル時刻。
- **SimHub プロパティ**: `BoxBox.Fuel.LapsRemaining` などを公開するので、ハンドルの DDU からも使えます。

コースマップ、タイヤ種類、Sim time、LMU の Virtual Energy は次の段階で追加します。

## 構成

| フォルダ | 中身 |
| --- | --- |
| `src/BoxBox.Core` | シムに依存しない計算部分(燃費、タイミング表、ピット計測)。netstandard2.0 |
| `src/BoxBox.Plugin` | SimHub プラグインと、サブモニター用の WPF 画面。.NET Framework 4.8 |
| `tests/BoxBox.Core.Tests` | `BoxBox.Core` のテスト(xUnit) |

データは SimHub が正規化したゲームデータ(`StatusDataBase` と `Opponents`)から読むので、iRacing と LMU で同じコードを使います。

## ビルドとインストール(Windows)

必要なもの: SimHub、.NET SDK 8 以降(Visual Studio 2022 でも可)。

```powershell
# SimHub が既定の場所以外にあるときだけ
$env:SIMHUB_INSTALL_PATH = "D:\SimHub\"

dotnet build src/BoxBox.Plugin -c Release -p:DeployToSimHub=true
```

`DeployToSimHub=true` を付けると、`BoxBox.Plugin.dll` と `BoxBox.Core.dll` を SimHub のフォルダにコピーします。コピー先に書き込むため、SimHub を閉じてから実行してください。管理者権限が必要な場合があります。

SimHub を起動して、プラグインの有効化を求められたら許可します。左メニューの「BoxBox」で表示するモニターを選び、「ピットウォールを開く」を押します。画面は Esc で閉じられます。

## テスト

```bash
dotnet test tests/BoxBox.Core.Tests
```

GitHub Actions でも push ごとに同じテストを実行します。プラグインは SimHub の DLL が必要なので、CI ではビルドしません。

## 未確認の点

- SimHub のフィールド名(`GaptoClassLeader`、`IsCarInPitLane`、`PositionInClass` など)は、資料をもとにした推測です。プラグインは名前でフィールドを探すので、見つからないフィールドがあっても落ちません。SimHub のログに `BoxBox: SimHub field not found: ...` と1回だけ出ます。
- プラグインは、SimHub の API を真似た仮のスタブに対して型チェックしただけです。実際の SimHub の DLL ではまだビルドしていません。ビルドエラーが出たら、SimHub 同梱の `PluginSdk` サンプルと見比べてください。
- 燃費の「ゴールまで」は時間制レースの目安です。残り時間と自分の直近のラップタイムから、残り周回を見積もっています。

## ライセンス

MIT
