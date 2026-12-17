# 설정 UI 수정 방법

- 설정 버튼은 진입 후 `MainGameScene`의 왼쪽 메뉴 패널 안, 오른쪽 아래에 표시됩니다. 시작 화면 `SampleScene`과 `LoadingScene`에는 표시되지 않습니다.
- 항목: Master/BGM/SFX 음량, 해상도, 전체 화면/창 모드.
- `SettingsUI.prefab`을 더블 클릭하면 기본 사각형 Image, TMP 글자, Button, Slider를 직접 수정할 수 있습니다.
- 메인 화면의 `MainMenuUI/SketchLayout/SettingsButton`이 설정 창을 엽니다. 기존 `SettingsUI/OpenSettingsButton`은 숨겨 두었습니다.
- `SettingsModal`을 켜면 편집 중 패널이 보입니다. 플레이를 시작하면 자동으로 닫힌 상태가 됩니다.
- `SettingsPanel`: 창 배경. 내부의 이름별 오브젝트에서 색상, 글자, 위치를 바꿉니다.
- 음량은 즉시 적용되고, 설정 창을 닫을 때(Esc 포함) 저장됩니다. 해상도와 화면 모드는 `Apply display`로 적용합니다. 적용하지 않고 닫은 화면 변경은 버립니다.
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
