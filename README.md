<p align="center"><strong>简体中文</strong>　·　<a href="README.zh-TW.md">繁體中文</a>　·　<a href="README.en.md">English</a>　·　<a href="README.ja.md">日本語</a>　·　<a href="README.ko.md">한국어</a></p>

<a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/preview.gif" alt="WhaleBar 动图演示，从会话列表查看累计 Token、思考建议和资源占用，再切换图标与配色。点击在线体验。" width="100%"></a>

<h1 align="center">WhaleBar · AI 用量浮窗</h1>

<p align="center">哪条对话最费 Token？哪个工具还在占用电脑？把浮窗拖到桌面一角，随时看一眼。</p>

<p align="center">
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Setup-x64.msi"><img src="docs/media/install.svg" height="46" alt="下载 Windows 安装版"></a>
  &nbsp;
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Windows-x64.zip"><img src="docs/media/portable.svg" height="46" alt="下载免安装 ZIP"></a>
  &nbsp;
  <a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/demo.svg" height="46" alt="打开在线交互演示"></a>
</p>

<p align="center">Windows x64　·　约 1.4 MB　·　离线运行　·　简体中文 / 繁體中文 / English / 日本語 / 한국어</p>

<p align="center"><a href="GUIDE.md">完整使用指南</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/releases">历史版本</a>　·　<a href="docs/protocol.md">API 接入</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/issues">反馈问题</a></p>

**[v2.0.1](https://github.com/KaCarl19/WhaleBar/releases/tag/v2.0.1) · 用量与反馈修正**　当有明确的上游编号且会话、模型和用量吻合时，OpenRouter 和 OpenTelemetry 记录只计一次。型号冲突时保留实扣，暂停价差对比。纠错反馈会标明是否针对上一轮。

**2.0 · 这条对话怎么了？** 点会话右侧的 ⓘ，看当前模型的依据、相似任务的推理量和最近的验证结果。点「反馈」可以纠正误报，再点一次撤销。自动发现新增千问 Code 和已有的 OpenTelemetry 文件。共享进程单列，平台隐藏的后端仍无法核实。

## 先玩一下

[打开模拟桌面](https://kacarl19.github.io/WhaleBar/)，拖动浮窗顶部试试贴边。点标题看会话详情，[点平台图标或 ⓘ 打开侧栏](https://kacarl19.github.io/WhaleBar/#info)，查看点击时的用量。按 Esc 收起，鼠标经过不弹窗。演示使用模拟数据，浏览器不会访问你的本机记录。

| 想知道什么 | 直接试试 |
| --- | --- |
| 哪个会话用掉的 Token 最多？ | [切换排序，查看累计值](https://kacarl19.github.io/WhaleBar/#chats) |
| 提高思考强度，多消耗了多少？ | [比较每次响应的用量](https://kacarl19.github.io/WhaleBar/#effort) |
| 这轮要开 Fast 或持续模式吗？ | [查看本轮建议和理由](https://kacarl19.github.io/WhaleBar/#tips) |
| 哪些工具还在占用 CPU 和内存？ | [查看会话占用](https://kacarl19.github.io/WhaleBar/#usage) |
| 对话中途换了模型，浮窗怎么提示？ | [模拟一次路由变化](https://kacarl19.github.io/WhaleBar/#route) |

<details>
<summary><b>展开看 12 个平台的四套图标</b></summary>

<br>
<img src="docs/media/icons.png" alt="从上到下为平台标志、柔和立绘、像素团子和 Doro 大头" width="100%">

从左到右依次为 Codex、OpenAI、Claude、Gemini、DeepSeek、千问、Kimi、Grok、Mistral、Copilot、OpenRouter 和 Ollama。

桌面版可为每个平台单独选一套，也可以统一使用全局预设。[试试像素图标](https://kacarl19.github.io/WhaleBar/#avatars)　·　[角色原型与改绘说明](docs/characters.md)

</details>

## 在自己的电脑上用

1. 选择 [Windows 安装包](https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Setup-x64.msi)，或者完整解压 [便携包](https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Windows-x64.zip) 并运行 `WhaleBar.exe`。
2. 正常使用 Codex、Claude Code、Gemini CLI 等客户端。浮窗会自动发现支持的本机记录。第一次扫描可能需要几秒。
4. 右键选择「检查 GitHub 更新」，或进入「设置 → 软件更新」。只在手动检查时联网。发现新版后可在浏览器下载 MSI 或 ZIP，退出旧版后再安装或解压。
3. 点平台图标锁定会话，点模型名查看建议，按 Esc 返回。拖动窗口边沿可以调节高度。右键打开「语言 · Language」切换界面语言。

桌面版使用 .NET Framework 4.8，不需要登录 WhaleBar，也不会修改代理、证书或 AI 客户端。接入其他 API 可以使用随包提供的 [Python 适配器](bridge/whalebar.py)。

## 哪些数字可以核对

<details>
<summary><b>浮窗能确认真实模型吗？</b></summary>

模型旁的「响应」「日志」「仅请求」分别表示响应返回的标识、客户端记录和请求名称。后台没有公开路由时，无法独立确认实际模型。明确拒答、模型回退和质量风险会分别标注，质量提示仅供复查。

</details>

<details>
<summary><b>缺少对话信号怎么办？</b></summary>

先检查「设置 → 本地对话分析」。支持的客户端会从本机记录提取任务特征。Claude 子任务使用自己的初始说明。只有用量回执时，可以在建议页临时选择这轮任务，或让接入端提供 `task_signals`。临时选择不会写入磁盘，也不会自动更换模型。

</details>

<details>
<summary><b>共享进程和账号额度会重复计算吗？</b></summary>

客户端单独上报的数值、核实过的工具进程和共享进程会分开显示。共享部分不按 Token 分摊。账号额度可能包含其他设备的用量。只有实扣和标准价来自同一笔、单位一致的回执时才计算费用差距。[查看计价依据](docs/rates.md)

</details>

## 从源码构建

在装有 .NET SDK 和 .NET Framework 4.8 的 Windows x64 上运行。测试使用 Python 3，构建无需从 NuGet 下载包。

```powershell
.\build.ps1 -Test -Package
```

安装版和免安装版会生成在 `release\`。需要维护在线演示时，可直接打开 [页面源码](docs/index.html)，用 `tools/SiteArt.ps1` 导出桌面图标。可选的 `node tools/Preview.cjs` 使用本机 Edge 或 Chrome 验证交互，加上 `--record` 可通过本机 FFmpeg 生成首页动图。
