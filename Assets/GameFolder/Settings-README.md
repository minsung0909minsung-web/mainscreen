# 설정 UI 수정 방법

- 설정 버튼은 진입 후 `MainGameScene`의 왼쪽 메뉴 패널 안, 오른쪽 아래에 표시됩니다. 시작 화면 `SampleScene`과 `LoadingScene`에는 표시되지 않습니다.
- 항목: Master/BGM/SFX 음량, 해상도, 전체 화면/창 모드.
- `SettingsUI.prefab`을 더블 클릭하면 기본 사각형 Image, TMP 글자, Button, Slider를 직접 수정할 수 있습니다.
- 메인 화면의 `MainMenuUI/SketchLayout/SettingsButton`이 설정 창을 엽니다. 기존 `SettingsUI/OpenSettingsButton`은 숨겨 두었습니다.
- `SettingsModal`을 켜면 편집 중 패널이 보입니다. 플레이를 시작하면 자동으로 닫힌 상태가 됩니다.
- `SettingsModal/SettingsPanel`: "SYSTEM SETTINGS" 창(1920×1080 기준 가운데).
  - 왼쪽 카테고리 `DISPLAYTab`, `AUDIOTab` → 오른쪽 `DisplayPage`(창 모드, 해상도) / `AudioPage`(Master/BGM/SFX). 선택된 탭에는 빨간 `Selected` 표시가 켜집니다.
  - 아래: `ResetAudio`(음량 초기화), `CancelButton`(연 뒤 바꾼 음량을 되돌리고 닫기), `ApplyButton`(화면 설정 적용). 오른쪽 위 `CloseButton`(X)과 Esc는 현재 값을 저장하고 닫습니다.
  - 카테고리를 늘리려면 버튼과 페이지를 만들고 `SettingsMenu`의 `Tab Buttons` / `Tab Pages` / `Tab Markers`에 같은 순서로 추가합니다.
- 열기/닫기 애니메이션: 루트의 `SettingsCrtTransition`. 빨간 가로선(`CrtLine`)이 가운데서 퍼진 뒤 창이 위아래로 펼쳐지고, 닫을 때는 반대로 접힙니다. Inspector에서 시간(`Line/Expand/Collapse/Line Shrink Duration`), 배경 어둡기(`Overlay Alpha`), 흔들림(`Glitch Offset`)을 조절합니다. 컴포넌트를 비우면 즉시 열고 닫습니다.
- 프로젝트가 Linear 색 공간이라 창 배경(`Fill`)을 조금이라도 투명하게 하면 아래 빨간 테두리가 비쳐 붉게 보입니다. 배경 알파는 1로 두세요.
- 음량은 즉시 적용되고, 설정 창을 닫을 때(Esc 포함) 저장됩니다. 해상도와 화면 모드는 `APPLY`로 적용합니다. 적용하지 않고 닫은 화면 변경은 버립니다.
- `Reset audio`는 음량 3종만 초기화합니다. 화면 모드는 유지합니다.
- 해상도/전체 화면 실제 변경은 독립 실행 빌드에서 확인합니다. Unity Game 뷰에서는 값만 저장합니다.
- 키 바인딩과 마우스 감도 UI 및 저장/적용 기능은 제거했습니다. 이전 저장 파일에 해당 값이 있어도 사용하지 않습니다.

## 오디오 연결

현재 메인 게임 씬은 배경만 있고 플레이어와 오디오 소스가 없습니다.

- 이후 BGM/SFX AudioSource에 `SettingsAudioChannel`을 추가하고 `Channel`을 선택하면 각 음량이 반영됩니다. `Base Volume`은 해당 소스의 기본 음량입니다. Master는 `AudioListener.volume`으로 전체에 적용됩니다.
- 설정 창을 열면 시간 배율과 Player 액션 입력을 잠시 정지하고, 닫으면 이전 상태와 마우스 잠금 상태를 복원합니다.

`Tools > Game Settings > Create or Rebuild Settings Prefab`은 기본 배치를 다시 생성하므로 직접 편집한 프리팹을 덮어씁니다. 일반 수정에는 사용할 필요가 없습니다.

검증: `SettingsVerification.Run`은 설정 동작을, `SceneFlowVerification.Run`은 기존 시작/로딩 씬 흐름을 Unity 배치 모드에서 확인합니다.

## 스케치 기반 메인 화면 수정

- `MainMenuUI.prefab`의 `SketchLayout` 아래에서 각 영역의 RectTransform(위치/크기), MenuShape(꼭짓점/색상/테두리), Text(문구/글자 크기)를 수정합니다.
- 왼쪽의 `MapArea`, `StartGameButton`, `AdditionalMenuArea`, `LoadGameButton`, `SettingsButton`과 오른쪽의 `LogoArea`, `QuitButton`이 각각 별도 오브젝트입니다.
- `MapArea/MapImage`와 `LogoArea/LogoImage`의 RawImage > Texture에 이미지를 넣으면 안내 글자가 사라지고 해당 영역 안에 이미지가 표시됩니다. 실제 맵/로고 이미지는 아직 지정하지 않았습니다.
- 화면 전환은 `MainMenuScreen`이 관리합니다.
  - 게임 시작 → `StartGameScreen` (새 게임 / 뒤로)
  - 로드 → `LoadGameScreen` (슬롯 1~3 / 뒤로)
  - 설정 → 기존 `SettingsUI` 설정 창 (Esc 또는 X로 닫기)
  - 나가기 → `QuitConfirmScreen` (종료 / 취소). 메인 화면 위에 어둡게 겹쳐 뒤쪽 버튼은 눌리지 않습니다.
  - 하위 화면에서 Esc를 누르면 메인 화면으로 돌아갑니다.
- 게임 플레이 씬이 생기면 `MainMenuScreen > Gameplay Scene`에 씬 이름을 적고 Build Settings에 등록합니다. 새 게임을 누르면 그 씬을 불러옵니다. `On Start Game` 이벤트로 다른 기능을 연결할 수도 있습니다. 둘 다 비어 있으면 준비 중 안내만 표시합니다.
- `On Load Slot(int)` 이벤트에 저장 불러오기 기능을 연결하면 슬롯 번호(1부터)가 전달됩니다. 연결 전에는 "저장된 데이터가 없습니다"만 표시합니다.
- 하위 화면은 `MainMenuUI.prefab` 루트 아래 `StartGameScreen`, `LoadGameScreen`, `QuitConfirmScreen`입니다. 편집하려면 해당 오브젝트를 켜고 수정한 뒤 다시 끄세요(플레이 시 자동으로 메인 화면만 보입니다).
- `Tools > Main Menu > Add or Rebuild Sub Screens`는 하위 화면 3개만 다시 만듭니다. `SketchLayout`(메인 화면)은 건드리지 않습니다.
- 나가기는 빌드에서 프로그램을 종료하고, Unity 편집기에서는 플레이 모드를 끝냅니다.
- 한글은 설치된 시스템 글꼴을 사용합니다(Windows: 맑은 고딕). 다른 운영체제로 배포할 때는 대상 환경의 한글 글꼴 지원을 확인하거나 배포 가능한 한글 폰트를 Text에 연결하고 MenuLabelFont 컴포넌트를 제거합니다.
- 화면은 1920×1080 기준이며 다른 비율에서는 전체 배치가 보이도록 여백을 추가합니다.
- `Tools > Main Menu > Rebuild Sketch Layout`은 기본 배치를 다시 생성합니다. 직접 수정한 뒤에는 재생성 대신 프리팹을 편집하세요.
- `MainMenuVerification.InstallAndRun`은 기본 배치를 설치하고 모든 버튼의 실제 클릭(게임 시작·로드·설정·나가기와 뒤로/취소), Esc 뒤로 가기, 나가기 창 뒤 버튼 차단, 16:9/4:3 화면을 검증합니다(스크린샷은 `Logs/MainMenu-*.png`). 검증만 실행할 때는 `MainMenuVerification.Run`을 사용합니다.

## 시작 화면 분위기 소리 / 철문 전환

- `RuinedLabAmbience`: SampleScene이 열리면 자동으로 생깁니다. 무너진 연구실 분위기로 바람(돌풍과 휘파람 울림), 고장 난 형광등 웅웅거림, 무작위 전기 스파크 소리를 냅니다. 오디오 파일 없이 코드로 합성합니다. 바람과 웅웅거림은 BGM 음량, 스파크는 SFX 음량을 따릅니다.
  - 값을 바꾸려면 SampleScene에 빈 오브젝트를 만들고 `RuinedLabAmbience`를 추가한 뒤 Inspector에서 조절합니다(직접 추가하면 자동 생성은 건너뜁니다).
- `SceneDoorTransition`: 시작 화면에서 스페이스나 클릭으로 시작하면 톱니처럼 맞물리는 방폭문 두 짝이 모터 소리와 함께 밀려와 쾅 닫힙니다(초저음 충격, 금속 울림, 잠금 걸쇠, 흔들림, 빨간 경고등). 닫힌 동안 로딩 씬을 불러온 뒤 초록 불과 함께 소리 없이 열립니다. 문 그림과 소리는 `DoorArt`가 코드로 만들며, 게임 시작 때 백그라운드에서 약 1초 동안 미리 계산합니다. 시간(`Close/Hold/Open Seconds`)과 흔들림(`Shake Pixels`)은 `SceneDoorTransition`에 있습니다.
  - 끄려면 SampleScene `GameManager`의 `Use Door Transition`을 해제합니다. 다른 곳에서는 `SceneDoorTransition.LoadScene("씬이름")`으로 같은 전환을 쓸 수 있습니다.

## 배경음악

- `MenuMusic`: SampleScene(시작 화면)과 MainGameScene(메인 화면)이 열리면 자동으로 생겨 `Assets/GameFolder/Resources/Audio/MainBGM.wav`를 반복 재생합니다. 처음 1.5초 동안 서서히 커지고, 설정의 BGM 음량을 따릅니다.
- 로딩 화면에서는 아무 소리도 나지 않습니다. 철문이 닫히는 동안 음악과 분위기 소리가 줄어들고, 문이 열리기 전에 쾅 소리의 잔향도 끊습니다. 문 열리는 소리를 원하면 `SceneDoorTransition.openingSound`를 켭니다.
- 곡을 바꾸려면 같은 위치에 같은 이름(`MainBGM`)으로 파일을 교체합니다. `Resources/Audio` 안의 음악은 압축(Vorbis)과 스트리밍으로 자동 설정됩니다(`MenuMusicImport`).
