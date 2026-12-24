# WSL Manager

WSL 배포판을 창에서 관리하는 Windows 앱입니다.

- **실행과 종료**: Windows Terminal로 배포판을 엽니다.
- **추가**: 온라인 목록, 백업 파일(`.tar`, `.tar.gz`, `.tar.xz`, `.vhdx`), 기존 배포판 복제
- **백업과 삭제**: 삭제하려면 배포판 이름을 입력해야 합니다. 기본으로 먼저 백업하며, 백업이 실패하면 삭제하지 않습니다.
- **리소스**: PC 사양에 맞는 메모리·코어·스왑을 추천합니다. 적용 후 리눅스 안에서 실제 값을 확인합니다.

## 설치

Windows 11, WSL 2, [.NET 10 SDK](https://dotnet.microsoft.com/download)가 필요합니다.

```powershell
powershell -ExecutionPolicy Bypass -File scripts\install.ps1
```

바탕화면에 생긴 **WSL Manager**를 더블클릭합니다. 다시 실행하면 새 버전으로 바뀝니다.

실제 WSL을 건드리지 않고 둘러보려면 `dotnet run --project src/WslManager.App -- --demo`를 실행하세요.

## 알아둘 점

- 리소스 설정은 모든 WSL2 배포판에 함께 적용됩니다. 배포판별 할당은 WSL이 지원하지 않습니다.
- "저장 후 지금 적용"은 WSL 전체를 다시 시작합니다. Docker Desktop도 멈춥니다.
- 리소스를 저장하면 직전 설정이 `%USERPROFILE%\.wslconfig.bak`에 남습니다.
- 복제하거나 가져온 배포판은 `%LOCALAPPDATA%\WslManager\distros`에 저장됩니다.

## 개발

구조와 규칙은 [CLAUDE.md](CLAUDE.md)에 있습니다.

```powershell
dotnet test WslManager.slnx
```

## 라이선스

[MIT](LICENSE)
