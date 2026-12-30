<p align="center"><a href="README.md">简体中文</a>　·　<a href="README.zh-TW.md">繁體中文</a>　·　<a href="README.en.md">English</a>　·　<strong>日本語</strong>　·　<a href="README.ko.md">한국어</a></p>

<a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/preview.gif" alt="WhaleBar の動作例。クリックするとデモが開きます。" width="100%"></a>

<h1 align="center">WhaleBar · AI 使用量ウィジェット</h1>

<p align="center">どの会話でどれだけトークンを使ったか、どのツールがまだ動いているかを、デスクトップの隅に置いた小さなウィンドウで確認できます。</p>

<p align="center">
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Setup-x64.msi"><img src="docs/media/install.ja.svg" height="46" alt="Windows 版 MSI"></a>
  &nbsp;
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Windows-x64.zip"><img src="docs/media/portable.ja.svg" height="46" alt="ポータブル版 ZIP"></a>
  &nbsp;
  <a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/demo.ja.svg" height="46" alt="デモを試す"></a>
</p>

<p align="center">Windows x64　·　約 1.4 MB　·　オフラインで動作　·　简体中文 / 繁體中文 / English / 日本語 / 한국어</p>

<p align="center"><a href="GUIDE.md">使い方ガイド（中国語）</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/releases">リリース一覧</a>　·　<a href="docs/protocol.md">API 連携</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/issues">問題を報告</a></p>

**[v2.0.1](https://github.com/KaCarl19/WhaleBar/releases/tag/v2.0.1) · 使用量と評価の修正**　上流の応答 ID、会話、モデル、使用量が一致する場合、OpenRouter と OpenTelemetry の記録を一度だけ集計します。モデル名が矛盾する場合は実際の請求額を残し、料金比較から除外します。前の回答を評価するときは対象を明示します。

**2.0 · この会話で何が変わった？** ⓘ からモデルの根拠、似た作業での推論量、直近の検証結果を確認できます。誤報は「評価」で訂正し、再クリックで取り消せます。Qwen Code と既存の OpenTelemetry ファイルも自動検出します。共有プロセスは別に表示し、非公開のバックエンドは特定しません。

## デモで試す

[デモ用デスクトップを開く](https://kacarl19.github.io/WhaleBar/) · ウィジェットの上部をドラッグして画面の端に固定できます。会話のタイトルをクリックすると詳細が開き、[サービスのアイコンまたは ⓘ をクリック](https://kacarl19.github.io/WhaleBar/#info)すると、その時点の使用量がサイドパネルに表示されます。Esc で閉じます。マウスを合わせるだけでは開きません。デモは中国語で、サンプルデータを使用します。お使いの PC の記録にはアクセスしません。

| 知りたいこと | デモでの操作 |
| --- | --- |
| どの会話で最も多くのトークンを使った？ | [累計トークン数の多い順に並べる](https://kacarl19.github.io/WhaleBar/#chats) |
| 思考強度を上げると使用量はどれだけ増える？ | [応答 1 回あたりの平均使用量を比べる](https://kacarl19.github.io/WhaleBar/#effort) |
| 今回は Fast や継続モードを使う？ | [今回の提案とその理由を見る](https://kacarl19.github.io/WhaleBar/#tips) |
| どのツールが CPU やメモリを使っている？ | [会話ごとの負荷を確認する](https://kacarl19.github.io/WhaleBar/#usage) |
| 会話の途中でモデルが変わったら？ | [経路が切り替わったときの表示を試す](https://kacarl19.github.io/WhaleBar/#route) |

<details>
<summary><b>12 サービスのアイコンを 4 種類のデザインで見る</b></summary>

<br>
<img src="docs/media/icons.png" alt="上から順にロゴ、イラスト、ドット絵、Doro 風のアイコンです。" width="100%">

Codex · OpenAI · Claude · Gemini · DeepSeek · Qwen · Kimi · Grok · Mistral · Copilot · OpenRouter · Ollama

全体で統一することも、サービスごとに変えることもできます。 [ドット絵を試す](https://kacarl19.github.io/WhaleBar/#avatars)　·　[キャラクターの参考資料](docs/characters.md)

</details>

## 使い始めるには

1. Windows x64 用の MSI でインストールするか、ポータブル版の ZIP をすべて展開して `WhaleBar.exe` を起動します。
2. Codex、Claude Code、Gemini CLI などをいつもどおりに使います。対応するローカルログを自動で検出します。初回は数秒かかることがあります。
4. 右クリックして「GitHub で更新を確認」を選ぶか、「設定 → 更新」を開きます。手動で確認したときだけ GitHub に接続します。ブラウザーで MSI または ZIP をダウンロードし、WhaleBar を終了してからインストールまたは展開してください。
3. サービスのアイコンをクリックすると会話を固定できます。モデル名をクリックすると提案が開き、Esc で戻れます。上下の端をドラッグすると高さを調整できます。右クリックして「言語 · Language」から表示言語を選べます。

デスクトップ版は .NET Framework 4.8 を使用します。WhaleBar へのログインは不要で、プロキシ、証明書、AI クライアントの設定を変更しません。ほかの API からは、同梱の [Python アダプター](bridge/whalebar.py) で使用量を報告できます。

## 数値の読み方

<details>
<summary><b>実際に使われたモデルはわかりますか？</b></summary>

「応答」は応答に含まれるモデル ID、「ログ」はクライアントの記録、「指定」はリクエスト時のモデル名です。サービス側が経路を公開していない場合、実際のモデルは特定できません。明示的な回答拒否、代替モデルへの切り替え、品質低下の可能性は区別して表示します。品質に関する表示は、回答を見直す目安です。

</details>

<details>
<summary><b>「会話情報が不足」と表示されたら？</b></summary>

「設定 → ローカル会話分析」を確認してください。対応するローカルログからタスクの特徴を抽出します。Claude のサブタスクはそれぞれの初期指示を使います。使用量しか取得できない場合は「提案」で今回のタスクを選ぶか、連携元から `task_signals` を渡してください。選択はディスクに保存されず、モデルも自動で切り替わりません。

</details>

<details>
<summary><b>共有プロセスの負荷やアカウントの利用枠はどう数えますか？</b></summary>

会話ごとの報告値、会話との対応を確認できたツールの負荷、共有プロセスの負荷を分けて表示します。共有分をトークン数に応じて各会話に割り振ることはありません。アカウントの利用枠にはほかの端末での利用分が含まれる場合があります。実際の請求額と標準料金が同じ取引に対するもので、単位も一致するときだけ差額を計算します。 [料金計算の根拠](docs/rates.md)

</details>

## ソースからビルドする

.NET SDK と .NET Framework 4.8 をインストールした Windows x64 で実行してください。テストには Python 3 が必要です。ビルド時に NuGet からパッケージをダウンロードする必要はありません。

```powershell
.\build.ps1 -Test -Package
```

インストーラーとポータブル版は `release\` に出力されます。[Web デモ](docs/index.html)のアイコンは `tools/SiteArt.ps1` で書き出せます。`node tools/Preview.cjs` でローカルの Edge または Chrome を使って操作を検証できます。`--record` を付けると、ローカルの FFmpeg で README のアニメーションを生成します。
