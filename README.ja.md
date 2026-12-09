<p align="center"><img src="src/MemoJ/Assets/MemoJ_preview.png" width="96" alt="MemoJ アイコン"></p>

<h1 align="center">MemoJ</h1>

<p align="center"><b>Windows のデスクトップに貼っておける、軽量な付箋メモ</b><br>
常に最前面に表示され、メモは PC 内の Markdown ファイルとして保存されます。アカウントもクラウドも不要です。</p>

<p align="center">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white">
  <img alt=".NET 8 WPF" src="https://img.shields.io/badge/.NET%208-WPF-512BD4?logo=dotnet&logoColor=white">
  <img alt="外部パッケージなし" src="https://img.shields.io/badge/NuGet%20dependencies-0-2ea44f">
  <a href="LICENSE"><img alt="MIT ライセンス" src="https://img.shields.io/badge/license-MIT-blue"></a>
</p>

<p align="center"><a href="README.md">English</a> · <a href="README.ko.md">한국어</a> · <b>日本語</b> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center"><img src="docs/images/hero.png" width="860" alt="デスクトップ上の MemoJ の付箋：チェックリスト、Markdown 書式、リマインダー、折りたたんだメモ"></p>

## MemoJ について

メモを一つ書くたびに別のアプリへ切り替えると、作業の流れが途切れます。MemoJ はメモをデスクトップに表示したままにし、Windows と一緒に起動し、作業の邪魔をしません。

- **軽量**: 付箋をたくさん並べてもメモリは 60〜70MB 程度です。最初のビルドの 439MB を、起動時 57MB まで減らしました（[軽さの理由](#軽さの理由)を参照）。
- **データは手元に**: メモ一つが実行ファイルの隣にある `.md` ファイル一つです。`data` フォルダーをコピーすればメモも一緒に移せます。
- **すばやく入力**: `[ ]` と入力するとチェックボックスになります。書式表示中のメモをクリックすると、その行からすぐ編集できます。

## 機能

| 機能 | 内容 |
|---|---|
| **デスクトップの付箋** | 常に最前面、カラーパレット、不透明度、タイトル行だけに折りたたみ、端へのスナップ |
| **テキストとチェックリスト** | `[ ]` がチェックボックスになり、クリックでチェック |
| **Markdown 表示** | 編集していないとき、見出し・太字・リスト・チェックボックス・`コード`・取り消し線・リンクを書式どおりに表示 |
| **リマインダー** | メモごとの通知。1 回のみ、または毎日・毎週・毎月の繰り返し |
| **メモ管理ウィンドウ** | カード / リスト表示、色フィルター、検索、ごみ箱からの復元、バックアップと復元 |
| **アプリ専用の表示倍率** | Windows の拡大率はそのままで、MemoJ だけを 100 / 110 / 125 / 150% に |
| **テーマ** | Windows の設定に従う、ライト、ダーク |
| **便利機能** | メモごとの文字サイズ（Ctrl + ホイール）、自由に設定できるグローバルホットキー、Ctrl + クリックでリンクを開く、トレイアイコン、Windows 起動時に自動実行 |
| **モニター構成ごとの位置記憶** | ノート PC 単体と外部モニター接続のように構成が変わっても、構成ごとに最後に置いた位置へ戻ります |
| **異常終了からの復帰** | 小さな監視プロセスが、予期しない終了の後に MemoJ を再起動します。通常の Windows シャットダウンは除外します |

## スクリーンショット

<table>
  <tr>
    <td width="50%"><img src="docs/images/manager_light.png" alt="ライトテーマのメモ管理ウィンドウ（カード表示と色フィルター）"></td>
    <td width="50%"><img src="docs/images/manager_dark.png" alt="ダークテーマのメモ管理ウィンドウ"></td>
  </tr>
  <tr>
    <td align="center">メモ管理ウィンドウ（ライトテーマ）</td>
    <td align="center">ダークテーマ</td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/images/settings.png" alt="設定：自動実行、Markdown 表示、テーマ、アプリ専用の表示倍率"></td>
  </tr>
  <tr>
    <td colspan="2" align="center">設定（アプリ専用の表示倍率を含む）</td>
  </tr>
</table>

> 現在、画面の表示言語は韓国語です。メモの内容はどの言語でも書けます。

## メモはただのファイル

メモは `MemoJ.exe` の隣の `data/notes/` に、1 メモ 1 ファイルの Markdown として保存されます。先頭に小さな YAML ヘッダーが付きます（以下は一部省略）。

```markdown
---
id: s3shop
color: "#FFD1DC"
x: 670
y: 70
w: 255
h: 250
alwaysOnTop: true
reminderAt: 2026-12-10T18:30:00+09:00
---
Groceries
- [ ] Oat milk
- [x] Apples
```

設定は `data/settings.json` に保存されます。アカウント、同期、利用状況の収集はありません。

## インストール

Windows 10 / 11 で動作します。

| 配布版 | サイズ | 必要なもの |
|---|---|---|
| 単体実行版 | 約 70MB | なし。`MemoJ.exe` を実行するだけ |
| 軽量版 | 約 0.5MB | [.NET 8 デスクトップ ランタイム](https://dotnet.microsoft.com/download/dotnet/8.0) |

どちらも下記の手順でビルドできます。コード署名のない実行ファイルのため、初回起動時に SmartScreen の警告が出ることがあります（詳細情報 → 実行）。

## ソースからビルド

[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) が必要です。

```powershell
# 開発ビルド。リポジトリ直下の data/ を使い、インストール済みの MemoJ と同時に実行できます。
dotnet build src\MemoJ\MemoJ.csproj -c Debug

# 単体実行版（単一 exe）
dotnet publish src\MemoJ\MemoJ.csproj -c Release

# 軽量版（単一 exe、.NET 8 デスクトップ ランタイムが必要）
dotnet publish src\MemoJ\MemoJ.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -o publish
```

WPF とトレイアイコン用の WinForms だけを使い、NuGet パッケージは使っていません。

## 軽さの理由

最初のビルドはメモリを約 439MB 使っていました。調べてみると、原因はメモの内容ではありませんでした。ハードウェア描画では、内蔵 GPU 環境で WPF がモニターごとに約 61MB の描画バッファーを確保しており、モニターを接続するほど使用量が増えていました。付箋は静的な画面なので、MemoJ はソフトウェア描画（`RenderOptions.ProcessRenderMode = SoftwareOnly`）に切り替えています。見た目は変わらず、起動時のメモリは 57MB になりました。同じ理由で、ドロップシャドウと半透明の背景は使っていません。

監視プロセスは、既知の WPF の不具合への対策です。韓国語 IME（TSF）のテキスト問い合わせが `TextBoxView` 内で `FailFast` を起こすことがあります（[dotnet/wpf#11460](https://github.com/dotnet/wpf/issues/11460)）。アプリ内では捕捉できないため、5MB の別プロセスが MemoJ を再起動します。入力が止まって 600ms 後に自動保存するので、異常終了で失われる入力は最大でもその分だけです。

## プロジェクト資料

韓国語で書かれています。

- [RELEASE_NOTES.md](RELEASE_NOTES.md): バージョンごとの変更点
- [PRD.md](PRD.md): 企画書
- [changelog/](changelog/): 日付ごとの開発記録

## ライセンス

[MIT](LICENSE) © 2026 Jacob
