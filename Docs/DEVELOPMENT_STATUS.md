# DEVELOPMENT_STATUS

## 현재 구현 상태 (2026-12-13 기준, 로컬 프로젝트 `My project (6)`)
- 씬 흐름: SampleScene(시작) → LoadingScene(펭귄 로딩 애니메이션) → MainGameScene — `GameManager`
- 메인 메뉴: `MainMenuUI.prefab` (스케치 레이아웃, `MenuShape`/`MenuImageSlot`/`MenuLabelFont`), 시작/불러오기는 이벤트만 있고 미연결
- 설정: `SettingsMenu` + `GameSettings`(PlayerPrefs JSON, 키 `Game.Settings.v1`) — 음량 3종, 해상도, 전체화면
- 카드 로그라이크 게임플레이: 아직 없음

> 메인 메뉴 관련 파일(`MainMenuScreen`, `MenuShape`, `MenuImageSlot`, `MenuLabelFont`, `MainMenuUI.prefab`)은 로컬에만 있고 이 저장소에는 아직 커밋되지 않았음.

## 최근 변경: 런타임 최적화 (로컬 적용 완료 / Unity 미검증 / 저장소 미반영)
- `SettingsMenu.cs`: 슬라이더 값 변경마다 `PlayerPrefs.Save()`(디스크 쓰기) 하던 것 제거 → 창 닫을 때(Close/Esc/OnDestroy) 저장. 변경된 슬라이더의 % 라벨만 갱신.
- `GameManager.cs`: 로딩 % 텍스트를 값이 바뀔 때만 갱신(매 프레임 문자열 할당/TMP 재구성 제거).
- `MenuImageSlot.cs`: 텍스처가 바뀐 프레임에만 image/placeholder `enabled` 변경.
- `Settings-README.md`: 음량 저장 시점 설명 수정.

## 미해결 / 다음 작업
- 위 변경 후 `SettingsVerification.Run`, `MainMenuVerification.Run`, `SceneFlowVerification.Run` 재실행 필요
- 검증 후 로컬 변경사항을 저장소에 커밋
- 메인 메뉴 Start/Load 이벤트를 실제 게임 흐름에 연결
