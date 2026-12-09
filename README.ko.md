<p align="center"><img src="src/MemoJ/Assets/MemoJ_preview.png" width="96" alt="MemoJ 아이콘"></p>

<h1 align="center">MemoJ</h1>

<p align="center"><b>Windows 바탕화면에 붙여 두는 가벼운 메모</b><br>
항상 위에 표시되고, 메모는 PC 안의 마크다운 파일로 저장됩니다. 계정과 클라우드가 없습니다.</p>

<p align="center">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white">
  <img alt=".NET 8 WPF" src="https://img.shields.io/badge/.NET%208-WPF-512BD4?logo=dotnet&logoColor=white">
  <img alt="외부 패키지 없음" src="https://img.shields.io/badge/NuGet%20dependencies-0-2ea44f">
  <a href="LICENSE"><img alt="MIT 라이선스" src="https://img.shields.io/badge/license-MIT-blue"></a>
</p>

<p align="center"><a href="README.md">English</a> · <b>한국어</b> · <a href="README.ja.md">日本語</a> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center"><img src="docs/images/hero.png" width="860" alt="바탕화면의 MemoJ 메모: 체크리스트, 마크다운 서식, 알림, 접은 메모"></p>

## 만든 이유

메모 하나를 적으려고 다른 앱으로 전환하면 하던 작업의 흐름이 끊깁니다. MemoJ 는 메모를 바탕화면에 띄워 두고, Windows 와 함께 시작하며, 작업을 방해하지 않습니다.

- **가벼움**: 메모를 여러 개 띄워도 메모리 60~70MB 수준입니다. 첫 빌드의 439MB 를 시작 시 57MB 로 줄였습니다([가볍게 만든 방법](#가볍게-만든-방법) 참고).
- **내 파일**: 메모 하나가 실행 파일 옆의 `.md` 파일 하나입니다. `data` 폴더를 옮기면 메모도 함께 옮겨집니다.
- **빠른 입력**: `[ ]` 를 입력하면 체크박스가 됩니다. 서식이 적용된 메모를 클릭하면 그 줄에서 바로 편집할 수 있습니다.

## 기능

| 기능 | 내용 |
|---|---|
| **바탕화면 메모** | 항상 위 표시, 색상 팔레트, 투명도, 제목 줄만 남기는 접기, 가장자리 맞춤 |
| **텍스트와 체크리스트** | `[ ]` 입력 시 체크박스로 바뀌고, 클릭하면 체크됩니다 |
| **마크다운 보기** | 편집 중이 아닌 상태에서 제목, 굵게, 목록, 체크박스, `코드`, 취소선, 링크를 서식대로 표시합니다 |
| **알림** | 메모별 알림. 1회 또는 매일, 매주, 매월 반복 |
| **메모 관리 창** | 카드와 목록 보기, 색상 필터, 검색, 휴지통 복원, 백업과 복원 |
| **앱 전용 화면 배율** | Windows 배율 설정은 그대로 두고 MemoJ 만 100 / 110 / 125 / 150% 로 조정 |
| **테마** | Windows 설정 따르기, 라이트, 다크 |
| **편의 기능** | 메모별 글자 크기(Ctrl + 휠), 직접 지정하는 전역 단축키, Ctrl + 클릭으로 링크 열기, 트레이 아이콘, Windows 시작 시 자동 실행 |
| **모니터 구성별 위치** | 노트북 단독 사용과 외부 모니터 연결처럼 구성이 바뀌어도, 구성마다 마지막으로 둔 위치로 복원 |
| **비정상 종료 복구** | 별도 감시 프로세스가 비정상 종료 시 MemoJ 를 다시 실행합니다. Windows 종료와 재시작은 제외합니다 |

## 화면

<table>
  <tr>
    <td width="50%"><img src="docs/images/manager_light.png" alt="메모 관리 창, 라이트 테마, 카드 보기와 색상 필터"></td>
    <td width="50%"><img src="docs/images/manager_dark.png" alt="메모 관리 창, 다크 테마"></td>
  </tr>
  <tr>
    <td align="center">메모 관리 창(라이트 테마)</td>
    <td align="center">다크 테마</td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/images/settings.png" alt="설정: 자동 실행, 마크다운 보기, 테마, 앱 전용 화면 배율"></td>
  </tr>
  <tr>
    <td colspan="2" align="center">설정(앱 전용 화면 배율 포함)</td>
  </tr>
</table>

## 메모 저장 방식

메모는 `MemoJ.exe` 옆 `data/notes/` 폴더에 메모당 마크다운 파일 하나로 저장됩니다. 파일 앞부분에 YAML 머리말이 붙습니다(아래는 일부 생략).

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

설정은 `data/settings.json` 에 저장됩니다. 계정, 동기화, 사용 통계 수집은 없습니다.

## 설치

Windows 10, 11 에서 동작합니다.

| 배포본 | 크기 | 필요 조건 |
|---|---|---|
| 단독 실행판 | 약 70MB | 없음. `MemoJ.exe` 를 실행하면 됩니다 |
| 경량판 | 약 0.5MB | [.NET 8 데스크톱 런타임](https://dotnet.microsoft.com/download/dotnet/8.0) |

두 배포본 모두 아래 방법으로 빌드할 수 있습니다. 코드 서명이 없는 실행 파일이라 최초 실행 시 SmartScreen 경고가 표시될 수 있습니다(추가 정보 → 실행).

## 직접 빌드

[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) 가 필요합니다.

```powershell
# 개발 빌드. 저장소 루트의 data/ 를 사용하며, 설치된 MemoJ 와 동시에 실행할 수 있습니다.
dotnet build src\MemoJ\MemoJ.csproj -c Debug

# 단독 실행판(단일 exe)
dotnet publish src\MemoJ\MemoJ.csproj -c Release

# 경량판(단일 exe, .NET 8 데스크톱 런타임 필요)
dotnet publish src\MemoJ\MemoJ.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -o publish
```

WPF 와 트레이 아이콘용 WinForms 만 사용하며, NuGet 패키지는 없습니다.

## 가볍게 만든 방법

처음 빌드는 메모리를 약 439MB 사용했습니다. 분석 결과 원인은 그래픽 렌더링 방식이었습니다. 하드웨어 렌더링을 사용하면 WPF 가 내장 그래픽 환경에서 모니터마다 약 61MB 의 렌더 버퍼를 할당했고, 그래서 모니터를 연결할수록 사용량이 늘었습니다. 메모는 정적인 화면이라 MemoJ 는 소프트웨어 렌더링(`RenderOptions.ProcessRenderMode = SoftwareOnly`)을 사용합니다. 화면 차이 없이 시작 시 메모리가 57MB 로 줄었습니다. 같은 이유로 그림자와 반투명 배경은 적용하지 않았습니다.

감시 프로세스는 알려진 WPF 버그에 대응하기 위한 장치입니다. 한글 입력기(TSF)의 텍스트 조회가 `TextBoxView` 안에서 `FailFast` 를 일으킬 수 있습니다([dotnet/wpf#11460](https://github.com/dotnet/wpf/issues/11460)). 앱 내부에서는 처리할 수 없어, 5MB 의 별도 프로세스가 MemoJ 를 다시 실행합니다. 입력을 멈추고 600ms 뒤에 자동 저장하므로, 비정상 종료 시 잃는 입력은 최대 그만큼입니다.

## 프로젝트 문서

- [RELEASE_NOTES.md](RELEASE_NOTES.md): 버전별 변경 사항
- [PRD.md](PRD.md): 기획 문서
- [changelog/](changelog/): 날짜별 개발 기록

## 라이선스

[MIT](LICENSE) © 2026 Jacob
