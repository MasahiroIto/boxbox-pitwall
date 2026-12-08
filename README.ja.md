# BoxBox

**日本語** | [English](README.md)

BoxBox は **iRacing** と **Le Mans Ultimate (LMU)** で使うピットウォールです。[SimHub](https://www.simhubdash.com/) のプラグインとして動き、PC のサブモニター(1920×1080 想定)に全画面のレース戦略・タイミング画面を出します。自分用に作っていますが、どなたでも試せます。

> **いまは初期版です。** 実際の SimHub と iRacing で動作を確認しました。LMU はまだ実際のセッションで試していません(「[既知の制限](#既知の制限)」を参照)。

## できること

- **燃費とスティント**: 直近5周の平均消費、残り周回、ゴールまでに必要な燃料。タンク容量を考えて計算するので、耐久レースでも使えます。いまピットに入ったときの給油量(タンク容量が上限)、完走までのストップ回数、満タンで走れる周回数、ピットウィンドウ(その周の終わりにピットインすれば、残りの回数で完走できる周の範囲)を出します。ピットレーンを通った周と、大きく外れた周は平均から除きます。残り周回は直近のきれいな周の中央値から見積もり、周回数で決まるレースでは周回数で数えます。
- **タイミング表**: 自分のクラスの順位、車番、タイヤ(D = ドライ、W = ウェット)、メーカー、ギャップ、前の車との差(縮まっていれば青、開いていれば橙)、Last / Best、ピット回数と前回のピットレーン時間。ピット中の車は「IN PIT」と経過秒数を出します。
- **ピットアウト順位の予測**: いまピットに入ったら何位で戻るかを、タイミング表の破線の「PIT EXIT」行、コースマップ、燃料の欄に出します。前後に来る車との差も出します。ピットロスは自分のピットストップから測り、コースごとに覚えます(直近3回の中央値。`PluginsData\BoxBox\PitLoss.txt`)。まだ測っていないコースでは設定画面の値(既定60秒)を使います。
- **コースマップ**: 全車をコース図の上に点で出します(自車は黄、同じクラスは白、他クラスは灰、ピットレーンにいる車は水色)。SimHub がそのコースのマップを記録済みならそれを使うので、走らなくても出ます。なければ最初のきれいな1周を記録して保存します。
- **ヘッダー**: 残り時間、周回(周回数で決まるレースでは総周回数も)、インシデント数(iRacing。チームレースではチームの合計も)、ゲーム内の時刻(iRacing)、ローカル時刻、いま出ているフラグ。
- **SimHub プロパティ**: `Fuel.LapsRemaining`、`Fuel.AddNow`、`Fuel.StopsToFinish`、`Fuel.PitWindowOpenLap`、`Pit.ExitPosition`、`Incidents.Player`、`Timing.Ahead.Interval` などを BoxBox プラグインの下に公開するので、Dash Studio で作ったハンドルの DDU からも使えます。

次の段階で、LMU の Virtual Energy を追加します。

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

- **LMU は実際のセッションで未確認です。** フィールド名はインストール済みの SimHub の `GameReaderCommon.dll` と照らし合わせ、iRacing では実際に走って確認しました。プラグインは名前でフィールドを探すので、見つからないフィールドがあっても落ちません。SimHub のログに `BoxBox: SimHub field not found: ...` と1回だけ出ます。
- **時間制レースの「ゴールまで」** は、残り時間とふだんのラップタイムからの見積もりです。
- **コースマップ:** BoxBox が保存したマップ(`PluginsData\BoxBox\TrackMaps`)、SimHub のマップ記録(`PluginsData\<ゲーム>\MapRecords`)の順に探します。どちらもなければ、最初のきれいな1周のあとに出ます。左右が反転して見えるときは、BoxBox の設定画面で「コースマップを左右反転する」にチェックを入れてください。
- **iRacing のタイヤ** は iRacing の共有メモリから読みます。SimHub は iRacing のコンパウンド番号を文字に置き換えるだけで、ドライかウェットかが分からないためです。コンパウンドがまだ分からない車は空欄になります。
- **インシデントの上限:** インシデント数は出しますが、セッションの上限数は出しません。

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
