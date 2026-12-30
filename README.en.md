<p align="center"><a href="README.md">简体中文</a>　·　<a href="README.zh-TW.md">繁體中文</a>　·　<strong>English</strong>　·　<a href="README.ja.md">日本語</a>　·　<a href="README.ko.md">한국어</a></p>

<a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/preview.gif" alt="WhaleBar in action. Click to open the interactive demo." width="100%"></a>

<h1 align="center">WhaleBar · AI usage monitor</h1>

<p align="center">Which conversation used the most tokens? Which tools are still running? Keep a small floating monitor in the corner of your Windows desktop to find out.</p>

<p align="center">
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Setup-x64.msi"><img src="docs/media/install.en.svg" height="46" alt="Windows MSI"></a>
  &nbsp;
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Windows-x64.zip"><img src="docs/media/portable.en.svg" height="46" alt="Portable ZIP"></a>
  &nbsp;
  <a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/demo.en.svg" height="46" alt="Try the demo"></a>
</p>

<p align="center">Windows x64　·　~1.4 MB　·　Works offline　·　简体中文 / 繁體中文 / English / 日本語 / 한국어</p>

<p align="center"><a href="GUIDE.md">User guide (Chinese)</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/releases">All releases</a>　·　<a href="docs/protocol.md">API integration</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/issues">Report an issue</a></p>

**[v2.0.1](https://github.com/KaCarl19/WhaleBar/releases/tag/v2.0.1) · Usage and feedback fixes**  WhaleBar counts matching OpenRouter and OpenTelemetry records once when it can verify the upstream ID, chat, model and usage. Conflicting model names keep reported charges out of price comparisons. Feedback for a previous reply is now labeled.

**2.0 · What changed in this chat?** Click ⓘ to inspect routing evidence, compare reasoning with similar runs and see recent checks. Vote to flag a false alarm and click again to undo. WhaleBar also discovers Qwen Code and existing OpenTelemetry files. Shared processes stay separate. Hidden backends remain unverifiable.

## Try it in your browser

[Open the sample desktop](https://kacarl19.github.io/WhaleBar/) · Drag the top of the widget to dock it at the edge, click a conversation title for details, or [click a provider icon or ⓘ](https://kacarl19.github.io/WhaleBar/#info) to open a usage snapshot in the side panel. Press Esc to close it. Hovering keeps the numbers in place. The demo is in Chinese and uses sample data. It never reads your local logs.

| Question | Try it |
| --- | --- |
| Which conversation used the most tokens? | [Sort chats by lifetime usage](https://kacarl19.github.io/WhaleBar/#chats) |
| What changes at a higher reasoning effort? | [Compare average tokens per response](https://kacarl19.github.io/WhaleBar/#effort) |
| Should I use Fast or continuous mode for this turn? | [See a recommendation and its rationale](https://kacarl19.github.io/WhaleBar/#tips) |
| Which tools are using CPU and memory? | [Check usage by conversation](https://kacarl19.github.io/WhaleBar/#usage) |
| How would I spot a model change mid-chat? | [Simulate a routing change](https://kacarl19.github.io/WhaleBar/#route) |

<details>
<summary><b>See all four icon sets for 12 platforms</b></summary>

<br>
<img src="docs/media/icons.png" alt="From top to bottom, the sets are logos, portraits, pixel art and Doro-style icons." width="100%">

Codex · OpenAI · Claude · Gemini · DeepSeek · Qwen · Kimi · Grok · Mistral · Copilot · OpenRouter · Ollama

Choose one set for the entire widget or mix and match by platform. [Try pixel art](https://kacarl19.github.io/WhaleBar/#avatars)　·　[Character references](docs/characters.md)

</details>

## Get started on Windows

1. Run the Windows x64 MSI installer or extract the entire portable ZIP and launch `WhaleBar.exe`.
2. Use Codex, Claude Code or Gemini CLI as usual. WhaleBar automatically detects supported local logs. The first scan can take a few seconds.
4. Right-click **Check GitHub for updates** or go to **Settings → Update**. WhaleBar contacts GitHub only when you check. Download the MSI or ZIP in your browser and quit WhaleBar before installing or extracting the new version.
3. Click a provider icon to pin a chat. Click a model name for suggestions and press Esc to go back. Drag the top or bottom edge to resize. Right-click and choose **Language** to change the interface language.

WhaleBar uses .NET Framework 4.8. It needs no account and leaves proxies, certificates and AI client settings untouched. For other APIs, use the bundled [Python adapter](bridge/whalebar.py) to report usage.

## Reading the numbers

<details>
<summary><b>Can I verify which model actually ran?</b></summary>

**Response** shows the model ID returned by the service. **Log** uses the client’s record. **Requested** only shows what was requested. If the service hides its routing, WhaleBar cannot independently verify the underlying model. Explicit refusals, model fallbacks and possible quality issues appear separately. A quality flag is a prompt to review the response.

</details>

<details>
<summary><b>What does “No task data” mean?</b></summary>

Check **Settings → Local chat analysis**. WhaleBar extracts task signals from supported local records. Each Claude subtask uses its own initial instructions. If only usage is available, select a task temporarily in **Tips** or have your integration provide `task_signals`. A temporary choice stays in memory and never switches models automatically.

</details>

<details>
<summary><b>How are shared processes and account quotas counted?</b></summary>

Per-chat reports, verified tool processes and shared processes are shown separately. Shared usage is never split by token count. Account quotas can include activity from other devices. A price difference is shown only when the actual charge and standard price refer to the same transaction in matching units. [Pricing methodology](docs/rates.md)

</details>

## Build from source

Run the following on Windows x64 with the .NET SDK and .NET Framework 4.8. Tests require Python 3. The build needs no NuGet package downloads.

```powershell
.\build.ps1 -Test -Package
```

Both packages appear in `release\`. For the [web demo](docs/index.html), export icons with `tools/SiteArt.ps1`. Optionally run `node tools/Preview.cjs` to check interactions in a locally installed Edge or Chrome. Add `--record` to regenerate the README animation using local FFmpeg.
