# mainscreen
메인화면 프로젝트 저장용

## GitPusher (게임 파일 Push 도구)

`GitPush.bat` 을 더블클릭하면 창이 열립니다. (Windows, [Git for Windows](https://git-scm.com/download/win) 필요)

1. 목록에서 올릴 파일을 체크합니다. (검색창으로 찾기, `전체 선택` 가능)
2. 커밋 메시지를 적습니다.
3. **⬆ 커밋 + Push** 를 누르면 현재 브랜치로 GitHub에 올라갑니다.

- `.meta 파일 자동 포함`: Unity 에셋을 체크하면 짝이 되는 `.meta` 파일도 함께 올립니다.
- 100MB가 넘는 파일은 빨간색으로 표시되며 GitHub가 거부하므로 올리지 않습니다.
- Push가 거부되면 **⬇ 최신 받기 (Pull)** 를 먼저 누른 뒤 다시 Push 하세요.
- 처음 Push할 때 GitHub 로그인 창이 뜰 수 있습니다.
