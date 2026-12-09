<p align="center"><img src="src/MemoJ/Assets/MemoJ_preview.png" width="96" alt="MemoJ"></p>

<h1 align="center">MemoJ</h1>

<p align="center">바탕화면에 포스트잇처럼 떠 있는, 가볍고 항상 보이는 Windows 메모 위젯</p>

---

## 특징

- **바탕화면 메모** — 항상 위 표시, 색상 팔레트, 투명도, 접기(제목 줄만 남기기), 위치 스냅
- **텍스트 + 체크리스트** — `[ ]` 입력 시 체크 박스로 자동 변환, 클릭으로 체크
- **마크다운 보기 모드** — 제목·굵게·목록·체크·`코드`·취소선·링크를 서식대로 표시하고, 클릭하면 바로 편집
- **리마인더** — 메모별 알림
- **메모 관리 창** — 카드/목록 보기, 색상 필터, 휴지통 복구, 백업·복원
- **앱 전용 화면 배율** — Windows 배율은 그대로 두고 MemoJ만 100 / 110 / 125 / 150%로 확대
- **테마** — 시스템 설정 따르기 / 라이트 / 다크
- **편의 기능** — 메모별 글자 크기(Ctrl+휠), 전역 단축키(설정에서 지정), URL Ctrl+클릭, 트레이 아이콘, Windows 시작 시 자동 실행
- **모니터 구성별 위치 기억** — 노트북 단독 ↔ 외부 모니터 연결을 오가도 구성마다 마지막 자리로 복원
- **크래시 자동 복구** — 별도 감시 프로세스가 비정상 종료 시 다시 실행(Windows 종료·재시작은 제외)

## 저장 방식

- 메모는 exe 옆 `data/notes/`에 메모당 `.md` 파일 하나로 저장됩니다(YAML frontmatter + 본문). 클라우드 동기화나 계정이 없습니다.
- 설정은 `data/settings.json`. `data/` 폴더째 옮기면 메모도 그대로 따라갑니다(포터블).

## 설치

Windows 10 / 11 전용입니다.

| 배포본 | 크기 | 필요 조건 |
|---|---|---|
| 단독(런타임 포함) | 약 70MB | 없음 — 더블클릭으로 실행 |
| 경량 | 약 0.5MB | [.NET 8 데스크톱 런타임](https://dotnet.microsoft.com/download/dotnet/8.0) |

서명되지 않은 실행 파일이라 처음 실행할 때 SmartScreen 경고가 뜰 수 있습니다(추가 정보 → 실행).

## 빌드

.NET 8 SDK가 필요합니다.

```powershell
# 개발 빌드 (데이터는 프로젝트 루트의 data/ 사용, 실사용 앱과 동시 실행 가능)
dotnet build src\MemoJ\MemoJ.csproj -c Debug

# 단독 배포본 (self-contained 단일 exe)
dotnet publish src\MemoJ\MemoJ.csproj -c Release

# 경량 배포본 (.NET 8 런타임 필요)
dotnet publish src\MemoJ\MemoJ.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -o publish
```

외부 NuGet 패키지 없이 WPF(+ 트레이용 WinForms)만 사용합니다.

## 문서

- [RELEASE_NOTES.md](RELEASE_NOTES.md) — 버전별 변경 사항
- [PRD.md](PRD.md) — 기획 문서
- [changelog/](changelog/) · [WORKING_STATE.md](WORKING_STATE.md) — 날짜별 개발 기록과 작업 인계 메모

## 라이선스

[MIT](LICENSE) © 2026 Jacob
