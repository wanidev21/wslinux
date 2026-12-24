# WSL Manager

WSL 배포판을 실행·추가·복제·백업·삭제하고 리소스를 추천·적용하는 Windows 데스크톱 앱. C# / .NET 10 / WPF.

- 설계(무엇을, 왜): `docs/superpowers/specs/2026-12-24-wsl-manager-design.md`
- 계획(인터페이스, 테스트, 순서): `docs/superpowers/plans/2026-12-24-wsl-manager.md`

## 절대 규칙

이 앱은 사용자의 데이터를 영구 삭제할 수 있다. 개발 중에도 마찬가지다.

1. `wsl --unregister`, `--terminate`, `--import`, `--install`, `--manage`는 이름이 `wslmgr-test-`로 시작하는 배포판에만 실행한다. 원래 있던 배포판은 읽기만 한다.
2. `wsl --shutdown`과 실제 `%USERPROFILE%\.wslconfig` 수정은 매번 사용자에게 먼저 확인받는다. 모든 배포판과 Docker Desktop까지 영향을 받는다.
3. Codex와 agy는 `wsl.exe`를 실행하지 않고, `.wslconfig`를 건드리지 않으며, 커밋하지 않는다.
4. 푸시는 사용자가 요청할 때만 한다. 원격 저장소는 **공개**이므로 사용자 이름, 이메일, 개인 경로를 파일에 넣지 않는다.

## 명령 (PowerShell, 저장소 루트)

```powershell
dotnet build WslManager.slnx -warnaserror
dotnet test WslManager.slnx
dotnet test WslManager.slnx --filter "FullyQualifiedName~WslConfigFileTests"   # 일부만
dotnet run --project src/WslManager.App -- --demo   # 가짜 데이터로 화면 확인, 실제 WSL을 건드리지 않음
dotnet run --project src/WslManager.App             # 실제 WSL에 연결됨
```

배포는 `scripts/install.ps1`(Task 7에서 작성)이 단일 exe 게시와 바탕화면 바로가기 생성을 맡는다.

## 구조

```
src/WslManager.Core/        wsl.exe, 레지스트리, .wslconfig 처리. 화면을 모른다
  Contracts.cs              모든 공개 타입과 인터페이스. 변경은 Claude만 한다
  ProcessRunner.cs          외부 프로세스가 나가는 유일한 통로 (IProcessRunner)
  WslService.cs             IWslService: 목록, IP 조회, 실행, 추가, 복제, 백업, 삭제
  WslConfigFile.cs          .wslconfig 파싱과 보존 편집 (순수 함수)
  ResourceService.cs        IResourceService: 추천, 검증, 저장, 실제 값 측정
src/WslManager.App/         WPF. App.xaml.cs에서 실제 서비스와 --demo 서비스를 고른다
  Demo/DemoServices.cs      가짜 구현
tests/WslManager.Core.Tests/  xUnit + FakeProcessRunner
```

흐름: 화면 → `MainViewModel` → `IWslService`/`IResourceService` → `IProcessRunner` → `wsl.exe`

## 코드 규칙

- 앱에 NuGet 패키지를 추가하지 않는다. 테스트 프로젝트만 xUnit을 쓴다.
- 프로세스 인자는 `ProcessStartInfo.ArgumentList`로만 넘긴다. 문자열로 이어 붙이면 배포판 이름이 명령으로 해석될 수 있다.
- 실패는 `WslException`으로 던지고 `Detail`에 `wsl.exe` 원문을 담아 화면에 표시한다. 종료 코드만 믿지 말고 결과물(파일 존재, 크기)까지 확인한다.
- 화면 문구는 한국어, 식별자는 영어.
- Core는 실패하는 테스트를 먼저 쓴다. 테스트에서 실제 `wsl.exe`를 부르지 않는다.

## 함정

- **`wsl.exe` 출력은 기본이 UTF-16이고 문구가 현지화된다.** `WSL_UTF8=1`을 설정하고, 문구 대신 레지스트리 `HKCU\Software\Microsoft\Windows\CurrentVersion\Lxss`와 `--list --running --quiet`를 쓴다.
- **`--running`은 실행 중인 배포판이 없으면 이름 대신 안내 문구를 낼 수 있다.** 레지스트리의 이름과 일치하는 줄만 인정한다.
- **`.wslconfig`는 전역 설정이다.** 배포판별 메모리·코어 할당은 없다. 형식이 틀리면 WSL이 오류 없이 무시하므로 `nproc`과 `/proc/meminfo`로 실제 값을 확인한다.
- **`.wslconfig`에 앱이 모르는 내용이 있을 수 있다.** 주석, 다른 키, 줄바꿈, BOM을 보존한다. `memory=4294967296` 같은 바이트 표기도 유효하다.
- **레지스트리 `Version`은 WSL 버전이 아니다.** WSL1에서도 2다. `Flags & 0x8`이 있으면 WSL2다.
- **`--terminate` 후에도 WSL이 디스크 파일을 한동안 잡고 있다.** 25초 뒤에도 `--export --format vhd`가 `ERROR_SHARING_VIOLATION`으로 실패했다. 복제와 백업은 tar를 쓴다.
- **가져온 배포판은 기본 사용자가 root가 될 수 있다.** 복제 후 `--manage <이름> --set-default-user`로 되돌린다.

## 협업

| 담당 | 맡는 것 | 검토하는 것 |
|---|---|---|
| Claude Code | Task 1, 6, 7, 통합, 커밋 | 전부 |
| Codex | Task 2~4 (`Core`와 테스트) | `App` |
| agy | Task 5 (`App`) | `Core` |

작업 순서:

```powershell
# 1. worktree 준비 (Task 1 커밋 후). restore는 Claude가 미리 한다. Codex 샌드박스는 네트워크가 막혀 있다고 가정한다
git worktree add ../wsl-codex -b feat/core
git worktree add ../wsl-agy -b feat/app
dotnet restore ../wsl-codex/WslManager.slnx
dotnet restore ../wsl-agy/WslManager.slnx

# 2. 지시문을 각 worktree의 .task.md에 UTF-8로 쓴다 (.gitignore 대상)

# 3. 위임
$p = 'Read CLAUDE.md and .task.md in the current directory, then do the task in .task.md.'
$p | codex exec -C ../wsl-codex -s workspace-write -
Push-Location ../wsl-agy; agy --mode accept-edits --print-timeout 20m --print $p; Pop-Location

# 4. Claude가 각 worktree에서 git diff를 읽고 빌드·테스트를 직접 돌린 뒤 커밋

# 5. 교차 검토 (Task 6, 병합 후 저장소 루트에서. 읽기 전용)
'Read CLAUDE.md, then review src/WslManager.App for bugs. Report file:line and a failure scenario.' | codex exec -s read-only -
agy --mode plan --print-timeout 20m --print 'Read CLAUDE.md, then review src/WslManager.Core for bugs. Report file:line and a failure scenario.'
```

- 지시문은 `.task.md` 파일로 전달한다. 두 에이전트에 같은 방식이 통하고, 따옴표와 줄바꿈이 안전하다.
- **Codex의 빌드는 단일 노드로 한다.** 일반 `dotnet build`/`dotnet test`는 샌드박스 안에서 MSBuild 노드를 수십 개 띄우고 멈춘다. `.task.md`에 아래 두 줄을 넣는다.
  ```powershell
  dotnet build WslManager.slnx --no-restore -m:1 -nodeReuse:false -p:UseSharedCompilation=false
  dotnet test tests/WslManager.Core.Tests --no-build
  ```
- **agy는 파일만 고친다.** 비대화 모드에서 셸 명령이 거부되고, 그때도 종료 코드는 0이다. 빌드는 Claude가 한다. `--dangerously-skip-permissions`는 쓰지 않는다.
- 두 에이전트의 "완료" 보고는 근거가 아니다. Claude가 직접 돌린 결과만 인정한다.
- 교차 검토의 지적은 코드로 확인한 뒤 타당한 것만 반영한다.

## 완료 기준

- 경고 0개로 빌드되고 테스트가 전부 통과한다.
- 화면을 바꿨으면 `--demo`로 해당 창을 직접 열어 본다.
- 인터페이스나 명령이 바뀌면 이 파일과 계획 문서도 같은 커밋에서 고친다.
