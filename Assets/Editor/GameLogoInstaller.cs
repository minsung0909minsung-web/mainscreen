using UnityEditor;

// 게임 로고는 이제 메인 화면 철문의 표지판에 붙는다(MonitorMenuDesign). 이 메뉴는 메인 화면 디자인을 다시 설치한다.
//  - 시작 화면(SampleScene)의 GameLogo는 직접 배치한 것이라 건드리지 않는다.
public static class GameLogoInstaller
{
    [MenuItem("Tools/Main Menu/Install Game Logo")]
    public static void Install() => MonitorMenuDesign.Install();
}
