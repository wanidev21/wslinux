# WSL Manager Implementation Plan

> **For agentic workers:** 실행 방식은 spec의 "협업" 표를 따른다. Claude가 작업마다 Codex/agy에 위임하고 결과를 검증·커밋한다. Steps use checkbox (`- [ ]`) syntax.

**Goal:** WSL 배포판의 실행·추가·복제·백업·삭제와 리소스 추천·적용을 하는 Windows 데스크톱 앱.

**Architecture:** `WslManager.Core`가 `wsl.exe`, 레지스트리, `.wslconfig`를 다루고 `IWslService`/`IResourceService`로 노출한다. `WslManager.App`(WPF)은 이 인터페이스만 쓴다. 외부 프로세스는 모두 `IProcessRunner`를 거쳐 테스트에서 대체한다.

**Tech Stack:** C#, .NET 10 (`net10.0-windows`), WPF, xUnit

**Spec:** `docs/superpowers/specs/2026-12-24-wsl-manager-design.md`

## Global Constraints
- 앱의 런타임 NuGet 의존성 0개. 테스트 프로젝트만 xUnit 사용.
- 프로세스 인자는 `ProcessStartInfo.ArgumentList`로만 전달. 문자열 조합과 셸 경유 금지.
- `wsl.exe` 호출 시 환경 변수 `WSL_UTF8=1`, stdout/stderr UTF-8.
- 이름 규칙: `^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$`
- 화면 문구는 한국어. 실패 시 `wsl.exe`의 원문 오류를 함께 표시.
- Codex/agy는 `wsl.exe`를 실행하지 않고, `%USERPROFILE%\.wslconfig`를 건드리지 않으며, 커밋하지 않는다.

## Review Focus
1. 백업이 종료 코드 0인데 파일이 없거나 0바이트 → 삭제하지 않는다. (Task 3)
2. `.wslconfig`에 주석, 다른 섹션, 대문자 키, BOM이 있음 → 모두 보존한다. (Task 4)
3. 실행 중인 배포판이 없을 때 `--running`이 안내 문구나 0이 아닌 코드를 냄 → 전부 정지로 표시한다. (Task 2)
4. 복제의 가져오기 실패 → 임시 파일을 지우고 원본은 그대로 둔다. (Task 3)
5. 작업 중 창 닫기나 중복 클릭 → 닫기를 막고 버튼을 끈다. (Task 5)

---

### Task 1: 골격과 인터페이스 (Claude)

**Files:** Create `WslManager.slnx`, `.gitignore`, `src/WslManager.Core/{WslManager.Core.csproj,Contracts.cs,ProcessRunner.cs}`, `src/WslManager.App/WslManager.App.csproj`, `tests/WslManager.Core.Tests/{WslManager.Core.Tests.csproj,FakeProcessRunner.cs,ProcessRunnerTests.cs}`

**Interfaces — Produces (`Contracts.cs`):**
```csharp
public sealed record Distro(Guid Id, string Name, int Version, bool IsDefault, bool IsRunning, string BasePath, long DiskBytes);
public sealed record OnlineDistro(string Name, string FriendlyName);
public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);
public sealed record ResourceSettings(int? MemoryGb, int? Processors, int? SwapGb);
public sealed record HostInfo(double TotalMemoryGb, int LogicalProcessors);
public sealed record ResourcePreset(string Name, ResourceSettings Settings, bool Recommended);
public sealed record EffectiveResources(double MemoryGb, int Processors);
public sealed class WslException(string message, string detail = "") : Exception(message) { public string Detail { get; } = detail; }

public interface IProcessRunner {
    Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IProgress<string>? output = null, CancellationToken ct = default);
    void Start(string file, IReadOnlyList<string> args);
}
public interface IDistroRegistry { IReadOnlyList<Distro> Read(); } // IsRunning은 항상 false
public interface IWslService {
    Task<IReadOnlyList<Distro>> ListAsync();
    Task<IReadOnlyList<OnlineDistro>> ListOnlineAsync();
    Task<DistroNetwork?> GetNetworkAsync(Distro distro); // 2026-12-24-distro-ip.md
    void OpenTerminal(Distro distro);
    Task TerminateAsync(Distro distro);
    Task InstallAsync(string onlineName, string newName, IProgress<string>? output = null);
    Task ImportAsync(string newName, string sourceFile, IProgress<string>? output = null);
    Task CloneAsync(Distro source, string newName, IProgress<string>? output = null);
    Task<string> BackupAsync(Distro distro, string folder, IProgress<string>? output = null); // 최종 파일 경로
    Task DeleteAsync(Distro distro, string? backupFolder, IProgress<string>? output = null); // null이면 백업 없음
}
public interface IResourceService {
    HostInfo GetHost();
    ResourceSettings ReadCurrent();
    IReadOnlyList<ResourcePreset> GetPresets(HostInfo host);
    IReadOnlyList<string> Validate(ResourceSettings settings, HostInfo host); // 빈 목록이면 유효
    void Save(ResourceSettings settings); // null인 항목은 키 제거
    Task<EffectiveResources> ApplyNowAsync(Distro probe); // shutdown 후 실제 값 측정
}
```

- [ ] 프로젝트 3개 생성, `dotnet restore` (이후 Codex는 네트워크 없이 작업). `.gitignore`에 `bin/`, `obj/`, `.task.md` 포함
- [ ] `ProcessRunnerTests`: `cmd /c exit 3` → `ExitCode == 3`; 공백이 든 인자가 하나로 전달됨; 1MB 출력에서도 멈추지 않음
- [ ] `ProcessRunner` 구현, `FakeProcessRunner`는 호출 기록과 인자별 응답 지정 지원
- [ ] `dotnet test` → 전부 PASS, 커밋

### Task 2: 목록·실행·종료 (Codex)

**Files:** Create `src/WslManager.Core/{DistroRegistry.cs,WslService.cs,WslParsers.cs}`; Test `tests/WslManager.Core.Tests/{WslParsersTests.cs,WslServiceListTests.cs}`

**Interfaces — Produces:** `WslService(IProcessRunner runner, IDistroRegistry registry, Func<string, long> freeBytes, string installRoot) : IWslService`, `static WslParsers.ParseOnline(string) : IReadOnlyList<OnlineDistro>`

- [ ] 실패하는 테스트 작성:
  - `ParseOnline`: 한국어 안내문 뒤 `NAME  FRIENDLY NAME` 헤더 다음 줄만 읽음. `Ubuntu-24.04` → `Ubuntu 24.04 LTS`
  - `ListAsync`: `--list --running --quiet`가 `Ubuntu-24.04`를 내면 `IsRunning == true`
  - `ListAsync`: 종료 코드 1과 안내 문구만 있으면 전부 `IsRunning == false`, 예외 없음
  - `OpenTerminal`: `wt.exe`, `["wsl.exe","--distribution-id","{guid}","--cd","~"]`; `Win32Exception`이면 `wsl.exe` 직접 실행
  - `TerminateAsync`: `["--terminate", name]`, 0이 아니면 `Detail`에 stderr(비었으면 stdout)를 담은 `WslException`
- [ ] 실패 확인 후 구현. 레지스트리는 `State == 1`만, `BasePath`의 `\\?\` 접두사 제거, 디스크 파일은 `VhdFileName` 값이 없으면 `ext4.vhdx`, 파일이 없으면 0
- [ ] `dotnet test` → PASS, Claude가 재실행 후 커밋

### Task 3: 추가·복제·백업·삭제 (Codex)

**Files:** Modify `src/WslManager.Core/WslService.cs`; Create `src/WslManager.Core/DistroName.cs`; Test `tests/WslManager.Core.Tests/{DistroNameTests.cs,WslServiceMutationTests.cs}`

**Interfaces — Produces:** `static DistroName.Validate(string name, IEnumerable<string> existing) : string?` (정상이면 null, 아니면 한국어 메시지)

- [ ] 실패하는 테스트 작성:
  - 이름: `dev-1` 허용; 빈 값, `-x`, `a b`, `a;b`, 65자, `ubuntu-24.04`(기존 `Ubuntu-24.04`) 거부
  - `InstallAsync`: `["--install", online, "--name", newName, "--no-launch"]`
  - `ImportAsync`: `["--import", newName, installRoot\newName, file]`, `.vhdx`면 `--vhd` 추가
  - `ImportAsync`: 대상 폴더가 이미 있고 비어 있지 않으면 `wsl` 호출 없이 예외
  - `BackupAsync`: terminate → `--export name <path>.partial --format tar` → `{name}-{yyyyMMdd-HHmmss}.tar`로 변경
  - `BackupAsync`: 종료 코드 0이고 파일이 없거나 0바이트면 예외, `.partial` 제거
  - `DeleteAsync`: 백업 실패 시 `--unregister` 호출 0회; 성공 시 백업 다음에 정확히 1회; `backupFolder == null`이면 바로 1회
  - `CloneAsync` 순서: `-d src --exec id -un` → terminate → `--export … --format tar` → `--import …` → `--manage new --set-default-user <user>`
  - `CloneAsync`: 가져오기 실패 시 임시 파일 삭제, `--unregister` 호출 0회
  - 여유 공간이 백업 1배, 복제 2배보다 작으면 `wsl` 호출 없이 예외
- [ ] 실패 확인 → 구현 → `dotnet test` PASS → Claude 재실행 후 커밋

### Task 4: 리소스 (Codex)

**Files:** Create `src/WslManager.Core/{WslConfigFile.cs,ResourceService.cs}`; Test `tests/WslManager.Core.Tests/{WslConfigFileTests.cs,ResourceServiceTests.cs}`

**Interfaces — Produces:** `static WslConfigFile.Read(string text) : ResourceSettings`, `static WslConfigFile.Update(string text, ResourceSettings) : string`, `ResourceService(IProcessRunner runner, Func<HostInfo> host, string configPath) : IResourceService`

- [ ] 실패하는 테스트 작성:
  - `Read`: `memory=4294967296` → 4, `6GB` → 6, `Memory = 6144MB` → 6; `[wsl2]` 밖의 `memory`는 무시
  - `Update`: 주석, `[experimental]`, 모르는 키, CRLF/LF 보존; `[wsl2]`가 없으면 추가; null 항목은 키 제거; 중복 키는 하나로
  - `GetPresets(new(15.2, 8))`: 절약 4/4/1, 권장 6/6/2(`Recommended`), 성능 8/8/2
  - `Validate`, 15.2GB/8코어: 메모리 13 허용, 14와 0 거부; 코어 8 허용, 9 거부; swap 0 허용, 65 거부
  - `Save`: 기존 내용이 `.wslconfig.bak`에 동일하게 남음; BOM 유무 유지; 파일이 없으면 새로 생성
  - `ApplyNowAsync`: `--shutdown` → `-d probe --exec nproc` → `-d probe --exec cat /proc/meminfo`; `MemTotal: 6087000 kB` → 약 5.8
- [ ] 실패 확인 → 구현(임시 파일에 쓴 뒤 교체) → `dotnet test` PASS → Claude 재실행 후 커밋

### Task 5: 화면 (agy, Task 1 이후 Task 2~4와 병렬)

**Files:** Create `src/WslManager.App/{App.xaml,App.xaml.cs,MainWindow.xaml,MainWindow.xaml.cs,MainViewModel.cs,RelayCommand.cs,AddDialog.xaml,AddDialog.xaml.cs,CloneDialog.xaml,CloneDialog.xaml.cs,DeleteDialog.xaml,DeleteDialog.xaml.cs,ResourceDialog.xaml,ResourceDialog.xaml.cs,Demo/DemoServices.cs}`

**Interfaces — Consumes:** Task 1의 `IWslService`, `IResourceService`. `--demo` 인자면 `DemoServices`, 아니면 실제 구현. 실제 구현 연결은 Task 6.

- [ ] `DemoServices`: 실행 중 1개, 정지 2개의 가상 배포판, 작업당 2초 지연. 이름이 `fail`로 시작하면 `WslException`
- [ ] 메인 화면: spec의 화면대로. 빈 목록이면 "배포판이 없습니다. [+ 추가]로 설치하세요."
- [ ] `IsBusy` 동안 모든 작업 버튼 비활성, 창 닫기는 "작업이 끝난 뒤 닫을 수 있습니다."로 차단
- [ ] 추가 창: "온라인 설치" / "백업 파일" 탭과 이름 입력. 설치 후 "터미널을 열어 리눅스 계정을 만드세요." 안내
- [ ] 삭제 창: 이름이 정확히 일치할 때만 버튼 활성, "먼저 백업" 기본 선택과 폴더 선택. 문구 "리눅스 안의 모든 파일이 영구 삭제됩니다."
- [ ] 리소스 창: 노트북 사양, 현재 값, 프리셋 3개, 직접 입력, [저장만], [저장 후 지금 적용]. 문구 "모든 WSL2 배포판에 공통으로 적용됩니다."
- [ ] 실행 중인 배포판의 복제·백업·삭제와 [지금 적용] 전에 종료 확인. 지금 적용은 Docker Desktop 등도 멈춘다고 표시
- [ ] `dotnet build` 경고 0개, Claude가 `--demo`로 모든 창을 직접 열어 확인 후 커밋

### Task 6: 통합과 교차 검토 (Claude, Codex, agy)

**Files:** Modify `src/WslManager.App/App.xaml.cs`

- [ ] 두 worktree 병합, 실제 서비스 연결 (`installRoot` = `%LOCALAPPDATA%\WslManager\distros`)
- [ ] Codex가 App을, agy가 Core를 읽기 전용으로 검토. Claude가 지적을 코드로 확인해 타당한 것만 수정
- [ ] `dotnet test` 전부 PASS, 커밋

### Task 7: 실제 검증과 배포 (Claude)

**Files:** Create `scripts/install.ps1`, `README.md`

- [ ] 시작 전 `Ubuntu-24.04`의 GUID와 VHDX 경로 기록
- [ ] 앱으로 `wslmgr-test-a` 설치 → 실행 → 백업 → `wslmgr-test-b`로 복제 → 백업 파일에서 `wslmgr-test-c` 가져오기 → 셋 다 삭제. 단계마다 `wsl -l -v`로 대조
- [ ] `Ubuntu-24.04`가 같은 GUID·경로로 남아 있고 `--exec true`가 0을 반환하는지 확인
- [ ] 사용자 확인 후 권장값 적용, `nproc` = 6과 메모리 약 6GB 확인
- [ ] `install.ps1`: `dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true` → `%LOCALAPPDATA%\Programs\WslManager`, 바탕화면에 `WSL Manager.lnk` 생성
- [ ] 바로가기로 실행해 실제 목록이 보이는지 확인, 커밋
