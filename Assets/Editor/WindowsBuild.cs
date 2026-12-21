using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 다른 사람이 플레이할 Windows 실행 파일을 만든다: Builds/ProjectError/ProjectError.exe
// 빌드 씬 목록(File > Build Profiles)에 켜져 있는 씬을 그대로 쓴다.
public static class WindowsBuild
{
    public const string Folder = "Builds/ProjectError";
    public const string Exe = Folder + "/ProjectError.exe";

    [MenuItem("Tools/Build/Windows (exe)")]
    public static void Build()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        // 창 제목만 게임 이름으로(빌드가 끝나면 프로젝트 설정은 원래대로)
        string oldName = PlayerSettings.productName;
        PlayerSettings.productName = "Project Error";
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Exe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"WINDOWS_BUILD result={s.result} size={s.totalSize / (1024 * 1024)}MB errors={s.totalErrors} scenes={string.Join(",", scenes)}");
            if (s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.productName = oldName;
            AssetDatabase.SaveAssets();
        }
    }
}
