# WSL Manager

안녕하세요! 👋 **WSL Manager**는 Windows에서 쓰는 리눅스(WSL)를 명령어 없이 창에서 편하게 관리하는 앱입니다.

바탕화면 아이콘을 더블클릭하면 설치된 배포판이 한눈에 보이고, 버튼으로 열고, 추가하고, 백업하고, 지울 수 있어요.

![WSL Manager 메인 화면](docs/images/main.png)

## 이런 걸 할 수 있어요

| 기능 | 설명 |
|---|---|
| **터미널 열기 / 종료** | 버튼 하나로 리눅스를 켜고 끕니다. |
| **추가** | 온라인 목록에서 고르거나 백업 파일에서 가져옵니다. 이름만 다르면 같은 배포판도 여러 개 둘 수 있어요. |
| **복제** | 쓰던 환경을 사용자와 파일까지 그대로 하나 더 만듭니다. 마음 편히 실험해 보세요. |
| **백업** | 배포판 전체를 파일 하나(`.tar`)로 저장합니다. |
| **삭제** | 실수로 지우지 않도록 이름을 한 번 더 확인합니다. |
| **리소스** | 내 PC에 맞는 메모리와 코어 수를 추천하고, 제대로 적용됐는지도 확인해 줍니다. |

## 설치하기

### 1. 준비물을 확인해 주세요

- Windows 11
- **WSL 2**: 아직 없다면 PowerShell에서 `wsl --install`을 실행하세요. 이미 쓰고 있다면 `wsl --update`로 최신 버전으로 맞춰 주세요.
- **.NET 10 SDK**: `winget install Microsoft.DotNet.SDK.10`으로 설치하거나 [공식 사이트](https://dotnet.microsoft.com/download)에서 받을 수 있어요.
- **Git**: `winget install Git.Git`

새로 설치한 것이 있다면 PowerShell을 닫았다가 다시 열어 주세요.

### 2. PowerShell에 붙여 넣으세요

```powershell
git clone https://github.com/wanidev21/wslinux.git
cd wslinux
powershell -ExecutionPolicy Bypass -File scripts\install.ps1
```

### 3. 끝났어요! 🎉

바탕화면에 생긴 **WSL Manager**를 더블클릭하세요.

새 버전으로 바꾸고 싶을 때는 앱을 닫고, `wslinux` 폴더에서 `git pull`을 한 뒤 설치 명령을 다시 실행하면 됩니다.

## 처음이라면 이렇게 해보세요

1. **[+ 추가]** 를 누르고 마음에 드는 배포판을 고릅니다. 잘 모르겠다면 `Ubuntu`가 무난해요.
2. 설치가 끝나면 **[터미널 열기]** 를 누릅니다. 처음 한 번은 리눅스에서 쓸 사용자 이름과 비밀번호를 정하게 됩니다.
3. 이제 자유롭게 사용하세요!

실제 WSL을 건드리지 않고 먼저 구경만 하고 싶다면, 가짜 데이터로 움직이는 데모 모드가 있어요.

```powershell
dotnet run --project src/WslManager.App -- --demo
```

## 내 PC에 맞게 리소스 정하기

![리소스 설정 화면](docs/images/resources.png)

**절약 / 권장 / 성능** 중에서 고르거나 직접 숫자를 넣을 수 있어요. 고민된다면 **권장**을 추천합니다.

- **저장만**: 지금 하던 일을 멈추지 않고, 다음에 WSL이 다시 시작될 때 적용됩니다.
- **저장 후 지금 적용**: WSL 전체를 바로 다시 시작합니다. 켜져 있던 리눅스와 Docker Desktop도 함께 멈추니, 작업을 먼저 저장해 주세요.

이 설정은 **모든 WSL 2 배포판에 함께 적용**됩니다. 배포판마다 따로 정하는 기능은 WSL에 없어요.

## 소중한 데이터를 지키기 위해

배포판을 삭제하면 그 안의 파일도 영구히 사라집니다. 그래서 이렇게 만들었어요.

- 배포판 이름을 정확히 입력해야 삭제할 수 있습니다.
- "먼저 백업"이 기본으로 켜져 있고, **백업이 실패하면 삭제하지 않습니다.**
- 리소스 설정을 바꾸면 직전 설정을 `.wslconfig.bak` 파일로 남겨 둡니다.

## 자주 묻는 질문

<details>
<summary><b>백업 파일은 어디에 저장되나요?</b></summary>

삭제 전 백업은 기본으로 `문서\WSL-Backups` 폴더에 저장되고, 원하는 폴더로 바꿀 수 있어요. **[백업]** 버튼을 누르면 저장할 폴더를 직접 고릅니다.
</details>

<details>
<summary><b>백업에서 가져왔더니 root로 로그인돼요.</b></summary>

파일은 그대로 있으니 안심하세요. WSL이 기본 사용자를 기억하지 못해서 그렇습니다. PowerShell에서 한 번만 정해 주면 됩니다.

```powershell
wsl --manage <배포판 이름> --set-default-user <사용자 이름>
```

**[복제]** 로 만든 배포판은 원래 사용자가 그대로 유지됩니다.
</details>

<details>
<summary><b>리소스 설정을 예전으로 되돌리고 싶어요.</b></summary>

**[리소스]** 에서 칸을 비우고 저장하면 WSL 기본값으로 돌아갑니다. 바로 전 설정은 `%USERPROFILE%\.wslconfig.bak`에 남아 있어요.
</details>

<details>
<summary><b>앱을 지우고 싶어요.</b></summary>

바탕화면의 바로가기와 `%LOCALAPPDATA%\Programs\WslManager` 폴더를 지우면 됩니다. 리눅스 배포판은 그대로 남아요.

⚠️ `%LOCALAPPDATA%\WslManager\distros` 폴더에는 복제하거나 가져온 배포판이 들어 있습니다. 계속 쓰실 거라면 지우지 마세요.
</details>

## 개발에 관심이 있다면

C#과 WPF(.NET 10)로 만들었습니다. 코드 구조와 규칙은 [CLAUDE.md](CLAUDE.md)에, 설계 배경은 [설계 문서](docs/superpowers/specs/2026-12-24-wsl-manager-design.md)에 정리해 두었어요.

```powershell
dotnet test WslManager.slnx
```

이 앱은 Claude Code, Codex, Antigravity(agy)가 역할을 나눠 함께 만들고 서로의 코드를 검토했습니다.

불편한 점이나 좋은 아이디어가 있다면 [Issues](https://github.com/wanidev21/wslinux/issues)에 편하게 남겨 주세요. 고맙습니다! 😊

## 라이선스

[MIT 라이선스](LICENSE)로 공개합니다. 자유롭게 쓰고, 고치고, 나눠 주세요.
