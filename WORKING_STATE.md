# MemoJ — Working State (세션 인계 문서)

> 최종 업데이트: 2026-12-09 · 이 파일 + `changelog/`를 읽으면 맥락을 이어받을 수 있습니다.

## 한 줄 요약
윈도우 위젯형 메모지(포스트잇). **WPF / .NET 8 (C#) · Windows 전용**, 저장은 로컬 `.md`(YAML frontmatter + 본문). **v1.1.0(11/19: 디자인 정리·마크다운 보기 모드·관리 창 개편)**. v1.0.0 기능 완료 + **메모리 최적화 완료(439MB→57MB, 근본원인 = GPU 렌더 버퍼 → SoftwareOnly)**. 경량/단독 두 배포본 + 자동실행 경량 전환.

## 저장소
- GitHub **j2khub/MemoJ (Private)**, 브랜치 `main` — https://github.com/j2khub/MemoJ (11/19 첫 업로드)
- 커밋 작성자는 저장소 로컬 설정(`j2khub` + noreply). 메모 데이터·빌드 산출물·로그·임시파일은 `.gitignore`로 제외
- 문서에 회사명이 든 절대 경로를 쓰지 말 것(`%USERPROFILE%`로 표기). push는 도구 셸에서도 됨(12/09 확인 — GCM에 자격 증명 저장됨). 실패하면 터미널 탭에서
- **역할 분담(12/09 J 결정)**: 개발은 **업무 PC(주)·개인 노트북(J2K-BASICBOOK, 세션 AGT.J.1209A) 양쪽 모두 가능**. 노트북 세션의 기본 역할은 **프로젝트 관리**(현황 보고·커밋/changelog 규칙 검토·과제 정리)이고, 개발도 필요할 때 함. **배포·실사용 exe·실데이터 확인은 업무 PC만**
- **두 곳 동시 개발 규칙**: 작업 시작 전 `git pull` → 다른 쪽 세션에 손댈 파일 알림 → 끝나면 J 승인 후 커밋·push(push해야 다른 쪽에 보임). 같은 파일을 양쪽에서 동시에 고치지 않음. changelog는 같은 날짜 파일에 이어 쓰기 전 pull

## 빌드 / 실행
- .NET 8 SDK 필요. `dotnet`이 PATH에 없으면 절대경로: `"C:\Program Files\dotnet\dotnet.exe"`
- **빌드(Debug)**: `& "$env:ProgramFiles\dotnet\dotnet.exe" build "%USERPROFILE%\Desktop\Jacob\LLM_PJT\MemoJ\src\MemoJ\MemoJ.csproj" -c Debug`
- **배포본 2종(단일 exe)**:
  - 런타임 미포함(경량·이 PC용, .NET 8 런타임 필요): `dotnet publish ...\MemoJ.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -o <출력폴더>` → 0.3MB exe, 실측 57MB
  - 런타임 포함(단독·배포용): `dotnet publish ...\MemoJ.csproj -c Release` (csproj 기본 self-contained, win-x64) → 68MB exe, 149MB
- **검증은 실사용 앱을 끄지 말고** Debug 빌드를 나란히: `MemoJ.exe --no-notes --manager`(Debug 전용 인자, 별도 뮤텍스·[DEV] 표시). 11/19 실사용 앱을 끄고 개발 데이터 빌드를 띄웠다가 J가 6월 사본을 보고 "수정이 반영 안 됨"으로 혼동한 일 있음
- 배포(실사용 exe 교체) 전엔 포그라운드가 MemoJ가 아닌지 확인(입력 중 강제 종료 방지)
- 편집/빌드 전 실행 중이면: `Get-Process MemoJ | Stop-Process -Force` (11/19~ 앱 + `--guard` **2개 프로세스** — 둘 다 종료돼야 exe 교체 가능. 강제 종료(-1)는 가드가 재시작하지 않음)
- 파일 일부 삭제(예: Views) 후엔 `dotnet clean` 후 빌드(BAML 캐시)
- ⚠ **도구로 앱 실행 시**: `Start-Process`는 도구 세션 종료 시 함께 종료됨 → `([wmiclass]"Win32_Process").Create($exe)`로 독립 실행할 것 (자동실행·더블클릭 등 정상 사용은 무관)

## 프로젝트 구조
```
src/MemoJ/
  Program.cs               진입점(csproj StartupObject) — '--guard' 인자면 크래시 가드, 아니면 WPF 앱
  App.xaml(.cs)            트레이·단일인스턴스·전역예외·전역단축키·SoftwareOnly 렌더·가드 기동
  Models/Note.cs           메모 모델
  Services/
    NoteStore.cs           .md frontmatter 저장/파싱(키는 소문자 정규화)
    NoteManager.cs         창 생성/추적/위치/휴지통/테마
    SettingsStore.cs       settings.json(자동실행·기본값·단축키)
    StartupManager.cs      레지스트리 Run 등록 + StartupApproved 0x02
    Hotkeys.cs             RegisterHotKey(전역 단축키)
    AppPaths.cs            데이터 경로(개발=프로젝트루트/data, 배포=exe옆/data)
    CrashGuard.cs          크래시 가드(종료코드 감시→재시작, 10분 5회 한도) — WPF 미로드, 5MB
    AppLog.cs              error.log(1MB 상한·회전), 앱·가드 공용
  Views/
    StickyNoteWindow.xaml(.cs)   포스트잇 창(그림자 없음·둥근 모서리 8·Outline 오버레이 테두리·헤더 왼쪽 컬러 바·하단 칩·보기/편집 전환)
    MarkdownLite.cs              마크다운 보기 렌더러(TextBlock 인라인, LineTag/CheckTag로 클릭 처리)
    ManagerWindow.xaml(.cs)      통합관리(왼쪽 탐색: 메모 카드/휴지통/단축키/설정·백업복원, 색상 필터)
    ManagerTheme.cs              관리 창·⋯ 메뉴 라이트/다크(AppsUseLightTheme) + NoteBrushes(메모색→카드색)
    ReminderDialog.cs            알림 설정 대화상자(코드 빌드, XAML 없음)
    UiScale.cs                   앱 전용 화면 배율(공유 ScaleTransform 리소스 + Changed 이벤트)
  Assets/MemoJ.ico         앱·트레이 아이콘
```
- 데이터(개발): `{프로젝트루트}/data/notes/*.md`, `data/settings.json`, `data/error.log`
- 데이터(배포): exe 옆 `data/` (경량/단독 배포본 각각)

## 완료
- P0·P1 전부, v1.0.0 기능 전부(체크리스트·휴지통·통합관리·단축키·URL·투명도·스냅·축소·다크·리마인더·백업복원·인라인 체크박스·볼드·폰트줌 등)
- **2026-06-19~06-22 메모리 최적화 + 마감**:
  - **GPU 렌더 버퍼가 메모리 주범** 확정 → `RenderOptions.ProcessRenderMode = SoftwareOnly`로 **439MB→57MB**
  - 입력 핫패스 최적화(`Body.Text` 복사 3~4회→1회) · 그림자 제거 · 축소높이(54→34)/둥근모서리/하단1px 정리
  - **스냅 버그 수정**: 숨김 메모를 스냅·겹침회피 대상에서 제외(`OpenWindowsExcept`에 `IsVisible` 필터)
  - **Alt+Tab 제외**: 메모 창에 `WS_EX_TOOLWINDOW`(`OnSourceInitialized`) → Alt+Tab·작업표시줄에서 숨김(위젯 표준)
  - **(07-02) 모니터 구성별 위치 기억(A안)**: `Note.ScreenPositions`(구성 sig→위치 맵) + `DisplaySettingsChanged` 디바운스 700ms + sig 위치(X,Y)기반(해상도/DPI 강건) + 저장 시 오염 키 정리
  - **(07-02) 위아래 스냅 시 좌우 가장자리 정렬**(`ApplySnap` 가로 겹침에 `oL`/`oR` 정렬)
  - **(07-03) 축소 메모 위치 드리프트 수정**: 재시작마다 축소 메모가 `(확장폭−최소폭)`만큼 우측으로 밀리던 버그(A안이 노출). `SetCollapsed`가 복원(`_loading`) 중엔 우측 재고정 안 함 + `Persist`/`FlushAndTrash`가 `X`를 raw Left로 저장(`screenpos`와 기준 일치). 배포본 2종 재빌드, 경량 자동실행 교체·재시작·실측 검증(드리프트 0). 상세: `changelog/2026-07-03.md`
  - **(07-06) 단일 모니터 전환 = '구성별 고정'으로 재설계** (J 결재: "그냥 고정하자"): 모니터 구성이 바뀌면 메모를 그 구성에 저장된 자리로 **정확히 복원만**(자동 재정렬·겹침분리·계단식 이동 없음). 저장 자리 없거나 헤더가 화면 밖일 때만 **최소 이동으로 화면 안에 들여옴**(음수 Y 방지). 한 번 둔 자리는 구성별 영구 고정. `ApplyDisplayLayout`→`RestoreForDisplay`+`NudgeOnScreenIfHeaderHidden`, (구)`ApplyPositionForSignature`·`EnsureOnScreen`+중간안(왼쪽 세로정렬) 제거. 단일모니터 `screenpos` 1회 리셋(백업 `data/notes_backup_20260706_160129`). 상세: `changelog/2026-07-06.md`. ※1차 왼쪽정렬안은 J 반려. **모니터 전환 실측 J 확인 대기**
  - **(07-10) 크래시 자동 복구**: WPF FailFast 크래시 원인을 이벤트 로그 스택으로 확정(TSF 유발·앱 무관·업스트림 미머지). 앱으로 못 막으므로 `RegisterApplicationRestart`(WER) 등록 → 크래시 시 Windows가 자동 재시작. 런타임 등록 실측 검증(S_OK/flags=8). 상세: `changelog/2026-07-10.md`
  - **(11/19) 크래시 가드 + 보안·코드 점검**: 08-13 WER 재시작 3초 뒤 재크래시 → 60초 규칙으로 꺼진 채 방치된 공백을 `CrashGuard`로 보완(실운영 end-to-end 검증: 강제 크래시 → 약 2초 뒤 부활). 시작 복원 시 포커스 미획득(재크래시 경로 완화). 저장 실패 재시도·잔여 tmp 정리·Id 정규화·settings 원자 저장·URL 검증·복원 항목 화이트리스트·자동실행 덮어쓰기 방지·로그 상한. 상세: `changelog/2026-11-19.md`
  - **(11/19 오후) v1.1.0 버전업**: 경쟁 조사(MS Sticky Notes·Notezilla·Stickies 등) → J 결정 = **프레임 유지(그림자·반투명 제외)·타이틀 영역 기존 유지·시간 표시 없음**. Fluent 아이콘·톤온톤 테두리·모서리 8·호버 그립·하단 칩(알림 여부/체크 진행) + **마크다운 보기 모드** + ⋯ 메뉴·관리 창 개편(카드·색상 필터·다크). 편집은 구간 교체(스크롤 유지). 메모리 A/B 증가 없음(v1.0 70.7~74.9 / v1.1 71.6MB). 상세: `changelog/2026-11-19.md` 3절
  - **(11/19 마지막)** 메모 헤더 **왼쪽 컬러 바**(5px, 메모색을 진하게·둥근 모서리 클립) — J 결정: 컬러 바만, 굵은 제목 없음, 회색 띠 유지. 상세: `changelog/2026-11-19.md` 5절
  - **(11/19 추가)** 관리 창 카드/목록 전환(`ManagerListView`) · 테마 선택 시스템/라이트/다크(`Theme`) · **새 앱 아이콘**(`Assets/MemoJ.ico`, 생성기 = 스크래치패드 `icon/IconGen.cs`) · Debug 빌드 분리 실행. 상세: `changelog/2026-11-19.md` 4절
  - **(12/09) 크래시 가드 재부팅 오탐 수정**: 11/19~12/07 가드 로그 7건이 실제 크래시가 아니라 Windows 종료 코드 `0x40010004`(DBG_TERMINATE_PROCESS)였음 → 이 코드와 '종료 진행 중'(`SM_SHUTTINGDOWN`)은 재시작 안 함. 재부팅 코드 무시·FailFast 코드 재시작 둘 다 실측 확인. 상세: `changelog/2026-12-09.md`
  - **(12/09) 앱 전용 화면 배율**(설정 > 화면 배율 100/110/125/150%, 설정 `UiScale`): 공유 `UiScaleTransform`(Views/UiScale.cs)을 창 루트·⋯ 메뉴·툴팁에 `LayoutTransform`으로 적용. 메모 W/H는 **100% 기준으로 저장**(실제 창 = 저장값 × 배율). 상세: `changelog/2026-12-09.md` 2절
  - 배포본 2종(경량·단독, **두 버전 최신 코드 일치**, 12/09 가드 수정 반영) + 자동실행 경량 전환
- 상세 이력: `changelog/2026-06-19.md` (외 6/15·6/16·6/17)

## 남은 작업
- 핵심 작업 완료. README·LICENSE(MIT) 추가 완료(12/09, 공개 준비)

## 주의 / 알려진 사항
- **★ 메모리 = `SoftwareOnly` 렌더링이 핵심** — WPF 하드웨어 가속이 통합 GPU + 멀티모니터에서 **모니터당 ~61MB 렌더 버퍼**를 프로세스에 매핑(모니터 수 비례·창 수 무관). [App.xaml.cs](src/MemoJ/App.xaml.cs) `OnStartup`의 `ProcessRenderMode = SoftwareOnly` **제거 금지**. 메모 위젯은 정적 UI라 SW 렌더링으로 충분
  - ※ 과거 "투명창+그림자라 창 수·크기에 비례"는 **오진**이었음. BitmapCache(165MB)·그림자는 곁가지. 그림자는 6/19에 제거됨
- **그림자 제거됨**(6/19) — DropShadowEffect+BitmapCache 제거, 둥근 모서리만. 외곽 여백 0(`MarginL/T/R/B=0`). 축소 시 Root를 `HeaderBlend`색(카드색×0.922)으로 칠하고 헤더 오버레이를 숨겨 하단 1px 경계 제거. 효과를 Root에 다시 합치지 말 것
- WinForms+WPF 동시 사용 → `csproj`에서 `System.Windows.Forms`/`System.Drawing` 전역 using 제거(별칭/전체경로)
- frontmatter 파싱은 키 소문자 정규화 필수(camelCase 키)
- 슬림 스크롤바는 `ScrollBar.MinWidth=0` 필요
- 자동저장: 디바운스 600ms + 비활성/종료 시 flush, 빈 메모는 저장 안 함
- 단일 인스턴스(Mutex) — 중복 실행 시 파일 경쟁/크래시 방지
- **자동 실행 = HKCU\Run 값 + `StartupApproved\Run` '사용(0x02)' 둘 다 필요**(Win11). 현재 **경량 경로**(`%USERPROFILE%\Desktop\Jacob\MemoJ\MemoJ.exe`)로 등록. 진단: `Shell-Core/Operational` 9707/9708
- **Windows 전용** — WPF/Win32(트레이·전역단축키·레지스트리) 의존. Mac/Linux 불가(크로스플랫폼은 Avalonia/MAUI 재작성 필요)
- **[알려진 이슈·업스트림 미해결 / 자동복구 적용] WPF TextBoxView FailFast 크래시** (06-24 최초, 07-10 원인 확정)
  - **유발자 = TSF(한글 입력기)**, 마우스 아님(구 기록 "마우스 호버"는 오기록 — 07-10 이벤트 로그 스택으로 정정). TSF가 `GetTextExt`로 캐럿 사각형을 물을 때 백그라운드(time-sliced) 텍스트 레이아웃이 미완이면 `TextBoxView.GetFormattedLine`이 범위 밖 줄을 요청 → `Environment.FailFast`로 **즉시 종료**(전역 핸들러 우회 → `error.log` 안 남음)
  - **WPF 자체 버그** — 폴트 모듈 `PresentationFramework`, 스택에 **앱 프레임 0개**. dotnet/wpf [#11460](https://github.com/dotnet/wpf/issues/11460)(열림) · 수정 [PR #11461](https://github.com/dotnet/wpf/pull/11461) **미머지·마일스톤 없음**. .NET 8.0.28(최신, 8.0.29 미출시)에도 미반영 → **런타임 업데이트·net9/net10 타깃 상향 모두 해결책 아님**
  - **빈도** 30일 3회(06-24·07-01·07-10). **데이터 손실 0**(자동저장 600ms + 비활성 flush). 최대 손실 = 디바운스 600ms 이내 입력분
  - **완화(07-10 적용)** — `App.OnStartup`에서 `RegisterApplicationRestart(null, RESTART_NO_REBOOT)` 등록 → 크래시·행 시 **Windows(WER)가 앱 자동 재시작**. 검증: 실행 중 프로세스에 `GetApplicationRestartSettings` 질의 → `S_OK`·`flags=8`. WER은 60초↑ 실행된 프로세스만 재시작하므로 재시작 루프 자동 방지
  - **배제한 우회책** — `UseAdornerForTextboxSelectionRendering` 스위치(선택 렌더링 경로용, 본 건과 다름) / 긴 메모 줄이기(최대 1419자·58줄로 대용량 아님) / `try-catch`(FailFast는 catch 불가)
  - **근본 해결** = PR #11461 머지된 .NET 런타임 배포. 경량 배포본은 시스템 공유 런타임 사용 → **런타임만 올리면 즉시 반영**(재빌드 불필요). 상세: `changelog/2026-07-10.md`
- **[A안] 모니터 구성별 위치**(07-02) — `App.DisplaySignature()`는 화면 **위치(X,Y)만** 사용(해상도/DPI 변동 강건). `DisplaySettingsChanged`는 **디바운스 700ms** 후 1회 처리(전환 과도기 오염 방지). 저장 시 구버전(해상도 'x' 포함) 오염 키 자동 정리. 각 구성에서 한 번씩 배치하면 이후 전환 시 자동 복원

## 다음 시작점
→ 메모리 최적화 + 배포본 2종 + 자동실행 경량 + 스냅 수정 + Alt+Tab + 모니터 구성별 위치(A안) + 위아래 스냅 정렬 + **축소 메모 드리프트 수정(7/03)** + **단일 모니터 전환 = 구성별 고정(7/06)** + **크래시 자동 복구(7/10)** + **크래시 가드·보안 점검(11/19)** + **v1.1 버전업(마크다운 보기·컬러 바·관리 창 카드/목록·테마 선택·새 아이콘, 11/19)** + **GitHub 비공개 저장소 업로드(j2khub/MemoJ, 11/19)** **완료**. 자동실행 = `Desktop\Jacob\MemoJ\MemoJ.exe`(경량 v1.1 + 12/09 가드 수정 · 이전 exe `MemoJ.exe.bak_20261209_v1.1` · 앱 ~71MB(30초 시점) + 가드 5MB, 11/19 교체 · 이전 exe = `MemoJ.exe.bak_20261119_v1.0`(가드 포함 v1.0) / `MemoJ.exe.bak_20260710`(가드 이전)). 두 배포본 최신 코드 일치. 신규 요청 대기
- **크래시 가드(11/19)**: 실제 TSF 크래시로 연속 재발 시 부활하는지는 다음 크래시 때 확인(`data/error.log`의 `[guard]` 줄 · 이벤트 로그 `.NET Runtime 1025`)
- **공개 준비(12/09)**: 전체 이력 점검(비밀값·회사명 경로 0건, 작성자 noreply) + `README.md`·`LICENSE`(MIT) 추가. 저장소는 아직 비공개 — 공개 전환은 GitHub Settings에서 J가 직접. 공개 후 개발 기록(`WORKING_STATE.md`·`changelog/`)도 함께 보임
- **화면 배율(12/09)**: 실사용 설정은 아직 100%(J가 고르면 적용). 트레이 메뉴는 Windows 배율을 따름(미적용). 배율 변경 시 커진 메모가 이웃과 겹칠 수 있음(자동 재배치 없음 — 고정 원칙)
- **v1.1 실화면 확인 완료**(11/19): 관리 창(메모·설정)·⋯ 메뉴·보기 모드 체크 아이콘. 캡처는 Per-Monitor V2 + PrintWindow로(125% 모니터 좌표 가상화 주의)
- 미반영(선택): 메모 평문 저장(DPAPI 암호화) · `dist.zip`(6/24 옛 빌드) 정리 · 기능 후보(앱·창별 메모, 알림 미루기, 태그·격자 정렬, 메모 잠금). ※ "실행취소 소실"은 오진으로 확인됨(WPF는 전체 교체도 실행 취소 기록)
- 메모리 기준선 주의: 시작 4초 시점 57MB / 10~30초 시점 ~71MB(같은 버전). 비교는 같은 시점끼리
- **위치 동작(7/06)**: J 실사용 7/06~7/10 이상 보고 없음("잘 되다가" 발언) → 사실상 안정. 롤백 필요 시 `data/notes_backup_20260706_160129` → `data/notes`
- **크래시(7/10)**: 자동 재시작 등록 완료. 다음 크래시 때 **수동 재실행 없이 되살아나는지** J 실사용 확인 필요(이벤트 로그 `.NET Runtime 1025`로 발생 추적 가능)
- 미해결(선택): 7/03 이전 드리프트로 밀려 있던 3모니터 자리는 한 번 수동 재배치 필요(이후 고정)
