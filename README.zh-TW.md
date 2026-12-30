<p align="center"><a href="README.md">简体中文</a>　·　<strong>繁體中文</strong>　·　<a href="README.en.md">English</a>　·　<a href="README.ja.md">日本語</a>　·　<a href="README.ko.md">한국어</a></p>

<a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/preview.gif" alt="WhaleBar 示範動畫，點選即可體驗互動版" width="100%"></a>

<h1 align="center">WhaleBar · AI 用量浮窗</h1>

<p align="center">哪一段對話用了最多 Token？哪些工具還在占用電腦資源？把浮窗拖到桌面一角，隨時看一眼就知道。</p>

<p align="center">
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Setup-x64.msi"><img src="docs/media/install.zh-TW.svg" height="46" alt="Windows 安裝版"></a>
  &nbsp;
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Windows-x64.zip"><img src="docs/media/portable.zh-TW.svg" height="46" alt="免安裝 ZIP"></a>
  &nbsp;
  <a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/demo.zh-TW.svg" height="46" alt="線上體驗"></a>
</p>

<p align="center">Windows x64　·　約 1.4 MB　·　離線執行　·　简体中文 / 繁體中文 / English / 日本語 / 한국어</p>

<p align="center"><a href="GUIDE.md">使用指南（簡中）</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/releases">歷史版本</a>　·　<a href="docs/protocol.md">串接 API</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/issues">回報問題</a></p>

**[v2.0.1](https://github.com/KaCarl19/WhaleBar/releases/tag/v2.0.1) · 用量與回饋修正**　上游編號、對話、模型及用量吻合時，OpenRouter 與 OpenTelemetry 的紀錄只計一次。型號有衝突時保留實際費用，暫停價差比較。回饋若針對上一輪，畫面會明確標示。

**2.0 · 這段對話怎麼了？** 按對話右側的 ⓘ，查看模型的判斷依據、相似任務的推理量和近期驗證結果。在「回饋」標記誤報，再按一次即可復原。新增自動偵測 Qwen Code 與現有 OpenTelemetry 檔案。共用程序另列，平台未公開的後端仍無法核實。

## 先試試看

[打開模擬桌面](https://kacarl19.github.io/WhaleBar/)，拖曳浮窗頂端試試自動靠邊，點選標題查看對話詳情，或[點選平台圖示或 ⓘ 打開側欄](https://kacarl19.github.io/WhaleBar/#info)，查看點選當下的用量。按 Esc 收起，滑鼠移過時不會跳出提示。網頁示範採用簡體中文與模擬資料，不會讀取電腦上的紀錄。

| 想知道什麼 | 直接體驗 |
| --- | --- |
| 哪段對話用了最多 Token？ | [依累計用量排序](https://kacarl19.github.io/WhaleBar/#chats) |
| 調高推理強度後，用量增加多少？ | [比較每次回應的平均用量](https://kacarl19.github.io/WhaleBar/#effort) |
| 這次要開 Fast 或持續模式嗎？ | [查看這一輪的建議與理由](https://kacarl19.github.io/WhaleBar/#tips) |
| 哪些工具還在使用 CPU 和記憶體？ | [查看每段對話的資源用量](https://kacarl19.github.io/WhaleBar/#usage) |
| 對話途中換了模型，會怎麼提示？ | [模擬一次路由變更](https://kacarl19.github.io/WhaleBar/#route) |

<details>
<summary><b>展開查看 12 個平台的四套圖示</b></summary>

<br>
<img src="docs/media/icons.png" alt="由上而下依序是平台標誌、柔和立繪、像素糰子和 Doro 大頭。" width="100%">

Codex · OpenAI · Claude · Gemini · DeepSeek · Qwen · Kimi · Grok · Mistral · Copilot · OpenRouter · Ollama

你可以套用同一套圖示，也可以為各平台分別選擇。 [試試像素圖示](https://kacarl19.github.io/WhaleBar/#avatars)　·　[角色設計與參考來源](docs/characters.md)

</details>

## 在自己的電腦上使用

1. 安裝 Windows x64 版 MSI，或將免安裝版 ZIP 完整解壓縮，再執行 `WhaleBar.exe`。
2. 照常使用 Codex、Claude Code、Gemini CLI 等用戶端。浮窗會自動尋找支援的本機記錄檔，第一次掃描可能需要幾秒。
4. 按右鍵選擇「檢查 GitHub 更新」，或開啟「設定 → 軟體更新」。僅在手動檢查時連線。若有新版本，可透過瀏覽器下載 MSI 或 ZIP。先結束舊版，再安裝或解壓縮。
3. 點平台圖示鎖定對話，點模型名稱查看建議，按 Esc 返回。拖曳浮窗上緣或下緣可調整高度。按右鍵開啟「語言 · Language」切換介面語言。

桌面版使用 .NET Framework 4.8，無須登入 WhaleBar，也不會修改 Proxy、憑證或 AI 用戶端。其他 API 可使用隨附的 [Python 轉接器](bridge/whalebar.py) 提供用量紀錄。

## 如何解讀資料

<details>
<summary><b>能確認實際使用的模型嗎？</b></summary>

「回應」指回應中的模型識別碼，「記錄檔」來自用戶端紀錄，「僅請求」代表只有請求指定的名稱。服務端未公開路由時，無法獨立確認實際使用的模型。明確拒答、模型回退和品質風險會分開標示，品質提示僅供複查。

</details>

<details>
<summary><b>出現「缺少對話訊號」怎麼辦？</b></summary>

先檢查「設定 → 本機對話分析」。程式會從支援的本機紀錄擷取任務特徵，Claude 子任務會使用各自的初始說明。若只有用量紀錄，可在「建議」暫時選擇本輪任務，或由串接端提供 `task_signals`。暫時選擇不會寫入磁碟，也不會自動切換模型。

</details>

<details>
<summary><b>共享資源和帳號額度怎麼算？</b></summary>

分開顯示用戶端針對單一對話回報的數值、已確認的工具處理程序及共享部分。共享資源不依 Token 比例分攤，帳號額度可能包含其他裝置的用量。只有實際扣款和標準價來自同一筆紀錄且單位一致時，才會計算價差。 [計價依據](docs/rates.md)

</details>

## 從原始碼建置

請在已安裝 .NET SDK 和 .NET Framework 4.8 的 Windows x64 上執行。測試需使用 Python 3，建置時無須從 NuGet 下載套件。

```powershell
.\build.ps1 -Test -Package
```

安裝版和免安裝版都會放在 `release\`。維護[網頁示範](docs/index.html)時，可用 `tools/SiteArt.ps1` 匯出圖示。執行 `node tools/Preview.cjs` 可用本機 Edge 或 Chrome 驗證互動，加上 `--record` 即可透過本機 FFmpeg 產生首頁動畫。
