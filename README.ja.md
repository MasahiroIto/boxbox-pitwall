# BoxBox

**日本語** | [English](README.md)

BoxBox は **iRacing** と **Le Mans Ultimate (LMU)** で使うピットウォールです。[SimHub](https://www.simhubdash.com/) のプラグインとして動き、PC のサブモニター(1920×1080 想定)に全画面のレース戦略・タイミング画面を出します。自分用に作っていますが、どなたでも試せます。

> **いまは最小版です。** 燃費とタイミング表だけが動きます。実際の SimHub ではまだ動作を確認していません(「[既知の制限](#既知の制限)」を参照)。

## できること

- **燃費**: 直近5周の平均消費、残り周回、ゴールまでに必要な燃料と追加量。ピットレーンを通った周と、大きく外れた周は平均から除きます。
- **タイミング表**: 自分のクラスの順位、ギャップ、前の車との差(縮まっていれば青、開いていれば橙)、Last / Best、ピット回数と前回のピットレーン時間。ピット中の車は「IN PIT」と経過秒数を出します。
- **ヘッダー**: 残り時間、周回、ローカル時刻。
- **SimHub プロパティ**: `Fuel.LapsRemaining`、`Fuel.ToAddToFinish`、`Timing.Ahead.Interval` などを BoxBox プラグインの下に公開するので、Dash Studio で作ったハンドルの DDU からも使えます。

次の段階で、コースマップ、タイヤ種類、Sim time、LMU の Virtual Energy を追加します。

## 対応ゲーム

| ゲーム | 状態 |
| --- | --- |
| iRacing | 対応(SimHub のゲームデータ経由) |
| Le Mans Ultimate | 対応(SimHub のゲームデータ経由) |

SimHub が正規化したゲームデータ(`StatusDataBase` と `Opponents`)から読むので、2つのゲームで同じコードを使います。

## 必要なもの

- Windows 10 または 11
- [SimHub](https://www.simhubdash.com/)(プラグインは SimHub と同じ .NET Framework 4.8 で動きます)
- ピットウォール表示用のサブモニター(推奨)
- ソースからビルドする場合: .NET SDK 8 以降、または Visual Studio 2022

## インストール

### GitHub Releases から

1. [Releases ページ](https://github.com/MasahiroIto/boxbox-pitwall/releases)から最新版をダウンロードします。
2. SimHub を閉じます。
3. `BoxBox.Plugin.dll` と `BoxBox.Core.dll` を SimHub のインストールフォルダ(`SimHubWPF.exe` があるフォルダ。既定は `C:\Program Files (x86)\SimHub\`)にコピーします。管理者権限を求められることがあります。
4. Windows がダウンロードしたファイルをブロックしている場合は、DLL を右クリックして「プロパティ」を開き、「許可する」にチェックを入れます。
5. SimHub を起動し、プラグインの有効化を求められたら許可します。

### ソースからビルド

```powershell
git clone https://github.com/MasahiroIto/boxbox-pitwall.git
cd boxbox-pitwall

# SimHub が C:\Program Files (x86)\SimHub\ 以外にあるときだけ
$env:SIMHUB_INSTALL_PATH = "D:\SimHub\"

dotnet build src/BoxBox.Plugin -c Release -p:DeployToSimHub=true
```

ビルドにはインストール済みの SimHub の DLL を使います。`DeployToSimHub=true` を付けると、ビルド後に `BoxBox.Plugin.dll` と `BoxBox.Core.dll` を SimHub のフォルダにコピーします。先に SimHub を閉じてください。フォルダが書き込み禁止なら、管理者権限のシェルで実行します。

## 使い方

1. SimHub を起動し、左メニューの「BoxBox」を開きます。
2. 「表示するモニター」でピットウォールを出すモニターを選びます。
3. 「ピットウォールを開く」を押します。「SimHub の起動時に開く」にチェックを入れると、次回から自動で開きます。
4. iRacing か LMU を起動して走ります。ピットウォール画面は Esc キーで閉じられます。

## 既知の制限

- **実際の SimHub では未確認です。** プラグインは SimHub の API を真似たスタブに対して型チェックしただけです。ビルドエラーが出たら、SimHub 同梱の `PluginSdk` サンプルと見比べてください。
- **SimHub のフィールド名**(`GaptoClassLeader`、`IsCarInPitLane`、`PositionInClass` など)は資料をもとにした推測です。プラグインは名前でフィールドを探すので、見つからないフィールドがあっても落ちません。SimHub のログに `BoxBox: SimHub field not found: ...` と1回だけ出ます。
- **燃費の「ゴールまで」** は時間制レースの目安です。残り時間と自分の直近のラップタイムから見積もっています。
- **コースマップ(予定、iRacing):** iRacing はコースの形を提供しないため、マップは最初の1周を記録してから表示されます。
- **タイヤ種類(予定、LMU):** LMU で他車のタイヤ種類が取れるかは、まだ確認できていません。

## 構成

| フォルダ | 中身 |
| --- | --- |
| `src/BoxBox.Core` | シムに依存しない計算部分(燃費、タイミング表、ピット計測)。netstandard2.0 |
| `src/BoxBox.Plugin` | SimHub プラグインと、サブモニター用の WPF 画面。.NET Framework 4.8 |
| `tests/BoxBox.Core.Tests` | `BoxBox.Core` のテスト(xUnit) |

## テスト

```bash
dotnet test tests/BoxBox.Core.Tests
```

GitHub Actions でも push ごとに同じテストを実行します。プラグインは SimHub の DLL が必要なので、CI ではビルドしません。

## ライセンス

[MIT](LICENSE) © 2026 Masahiro
