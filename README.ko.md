<p align="center"><a href="README.md">简体中文</a>　·　<a href="README.zh-TW.md">繁體中文</a>　·　<a href="README.en.md">English</a>　·　<a href="README.ja.md">日本語</a>　·　<strong>한국어</strong></p>

<a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/preview.gif" alt="WhaleBar 작동 예시. 클릭하면 데모가 열립니다." width="100%"></a>

<h1 align="center">WhaleBar · AI 사용량 위젯</h1>

<p align="center">어떤 대화에서 토큰을 가장 많이 썼을까요? 어떤 도구가 아직 실행 중일까요? 바탕 화면 한쪽에 작은 위젯을 붙여 두고 바로 확인하세요.</p>

<p align="center">
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Setup-x64.msi"><img src="docs/media/install.ko.svg" height="46" alt="Windows 설치판"></a>
  &nbsp;
  <a href="https://github.com/KaCarl19/WhaleBar/releases/latest/download/WhaleBar-Windows-x64.zip"><img src="docs/media/portable.ko.svg" height="46" alt="포터블 ZIP"></a>
  &nbsp;
  <a href="https://kacarl19.github.io/WhaleBar/"><img src="docs/media/demo.ko.svg" height="46" alt="데모 체험하기"></a>
</p>

<p align="center">Windows x64　·　약 1.4 MB　·　오프라인 작동　·　简体中文 / 繁體中文 / English / 日本語 / 한국어</p>

<p align="center"><a href="GUIDE.md">사용 가이드(중국어)</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/releases">전체 릴리스</a>　·　<a href="docs/protocol.md">API 연동</a>　·　<a href="https://github.com/KaCarl19/WhaleBar/issues">문제 신고</a></p>

**[v2.0.1](https://github.com/KaCarl19/WhaleBar/releases/tag/v2.0.1) · 사용량 및 평가 수정**　상위 서비스의 응답 ID, 대화, 모델, 사용량이 일치하면 OpenRouter와 OpenTelemetry 기록을 한 번만 집계합니다. 모델명이 다르면 실제 청구액은 유지하고 요금 비교에서 제외합니다. 이전 답변을 평가할 때는 대상을 표시합니다.

**2.0 · 이 대화에서 무엇이 달라졌나요?** ⓘ를 눌러 모델 라우팅 근거와 비슷한 작업의 추론량, 최근 검사 결과를 확인하세요. 평가에서 오탐을 표시하고 다시 누르면 취소됩니다. Qwen Code와 기존 OpenTelemetry 파일도 자동으로 찾습니다. 공유 프로세스는 따로 표시하며 비공개 백엔드는 확인할 수 없습니다.

## 직접 체험하기

[데모 바탕 화면 열기](https://kacarl19.github.io/WhaleBar/) · 위젯 상단을 끌어 화면 가장자리에 붙여 보세요. 대화 제목을 누르면 세부 정보가 열리고, [플랫폼 아이콘이나 ⓘ를 클릭하면](https://kacarl19.github.io/WhaleBar/#info) 클릭 시점의 사용량이 옆 패널에 표시됩니다. Esc로 닫을 수 있고 마우스를 올리기만 하면 열리지 않습니다. 웹 데모는 중국어로 제공되며 가상 데이터를 사용합니다. PC의 기록에는 접근하지 않습니다.

| 궁금한 점 | 데모에서 해 보기 |
| --- | --- |
| 어떤 세션에서 토큰을 가장 많이 썼나요? | [누적 토큰 사용량순으로 정렬하기](https://kacarl19.github.io/WhaleBar/#chats) |
| 추론 강도를 높이면 얼마나 더 쓰나요? | [응답당 평균 토큰 사용량 비교하기](https://kacarl19.github.io/WhaleBar/#effort) |
| 이번 작업에 Fast나 지속 모드가 필요할까요? | [이번 작업에 대한 추천과 이유 보기](https://kacarl19.github.io/WhaleBar/#tips) |
| 어떤 도구가 CPU와 메모리를 쓰고 있나요? | [세션별 자원 사용량 확인하기](https://kacarl19.github.io/WhaleBar/#usage) |
| 대화 도중 모델이 바뀌면 어떻게 알 수 있나요? | [라우팅 변경 알림 체험하기](https://kacarl19.github.io/WhaleBar/#route) |

<details>
<summary><b>12개 플랫폼의 아이콘 4종 펼쳐 보기</b></summary>

<br>
<img src="docs/media/icons.png" alt="위에서부터 로고, 일러스트, 픽셀, Doro 큰 얼굴 아이콘입니다." width="100%">

Codex · OpenAI · Claude · Gemini · DeepSeek · Qwen · Kimi · Grok · Mistral · Copilot · OpenRouter · Ollama

전체에 적용하거나 플랫폼마다 따로 고를 수 있습니다. [픽셀 아이콘 체험하기](https://kacarl19.github.io/WhaleBar/#avatars)　·　[캐릭터 참고 자료](docs/characters.md)

</details>

## 시작하기

1. Windows x64용 MSI를 설치하거나, 포터블 ZIP을 모두 풀고 `WhaleBar.exe`를 실행하세요.
2. Codex, Claude Code, Gemini CLI 등을 평소처럼 사용하세요. 지원되는 로컬 기록을 자동으로 찾습니다. 처음에는 몇 초 걸릴 수 있습니다.
4. 위젯을 우클릭해 ‘GitHub 업데이트 확인’을 선택하거나 ‘설정 → 업데이트’를 여세요. 직접 확인할 때만 GitHub에 연결합니다. 브라우저에서 MSI나 ZIP을 다운로드한 다음 WhaleBar를 종료하고 설치하거나 압축을 푸세요.
3. 플랫폼 아이콘을 누르면 세션이 고정되고, 모델명을 누르면 추천이 열립니다. Esc로 돌아가세요. 위아래 가장자리를 끌면 높이를 조절할 수 있습니다. 위젯을 우클릭한 뒤 ‘언어 · Language’에서 한국어를 선택하세요.

데스크톱 앱은 .NET Framework 4.8을 사용합니다. WhaleBar에 로그인할 필요가 없으며 프록시, 인증서, AI 클라이언트 설정을 변경하지 않습니다. 다른 API는 함께 제공되는 [Python 어댑터](bridge/whalebar.py)로 사용량을 전달할 수 있습니다.

## 수치 이해하기

<details>
<summary><b>실제로 사용된 모델을 확인할 수 있나요?</b></summary>

‘응답’은 서비스가 반환한 모델 ID, ‘로그’는 클라이언트 기록, ‘요청만’은 요청에 지정한 모델명입니다. 서버가 라우팅 정보를 공개하지 않으면 실제 모델을 확인할 수 없습니다. 명시적인 응답 거부, 대체 모델로의 전환, 품질 저하 가능성은 따로 표시합니다. 품질 알림은 답변을 검토할 때 참고하세요.

</details>

<details>
<summary><b>‘대화 정보 부족’이 표시되면 어떻게 하나요?</b></summary>

‘설정 → 로컬 대화 분석’을 확인하세요. 지원되는 로컬 기록에서 작업의 특징을 추출합니다. Claude 하위 작업은 각각의 초기 지시를 사용합니다. 사용량만 있다면 ‘추천’에서 이번 작업을 직접 선택하거나 연동하는 쪽에서 `task_signals`를 제공하세요. 임시 선택은 디스크에 저장되지 않으며 모델도 자동으로 바뀌지 않습니다.

</details>

<details>
<summary><b>공유 자원과 계정 한도는 어떻게 계산하나요?</b></summary>

세션별 보고값, 연결이 확인된 도구 프로세스, 공유 프로세스를 따로 표시합니다. 공유 사용량은 토큰 비율로 나누지 않습니다. 계정 한도에는 다른 기기에서 사용한 양이 포함될 수 있습니다. 같은 거래에서 실제 차감액과 표준 요금의 단위가 일치할 때만 차액을 계산합니다. [요금 산정 기준](docs/rates.md)

</details>

## 소스에서 빌드하기

.NET SDK와 .NET Framework 4.8이 설치된 Windows x64에서 실행하세요. 테스트에는 Python 3이 필요합니다. 빌드 중에 NuGet 패키지를 내려받을 필요는 없습니다.

```powershell
.\build.ps1 -Test -Package
```

설치 파일과 포터블 버전은 `release\`에 생성됩니다. [웹 데모](docs/index.html)의 아이콘은 `tools/SiteArt.ps1`로 내보낼 수 있습니다. `node tools/Preview.cjs`로 로컬 Edge 또는 Chrome에서 상호 작용을 확인하고, `--record`를 추가해 로컬 FFmpeg로 README 애니메이션을 만들 수 있습니다.
