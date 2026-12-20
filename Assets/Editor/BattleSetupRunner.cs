using System.Reflection;
using UnityEditor;
using UnityEngine;

// 합쳐 넣은 전투(Assets/Battle)의 'Tools > Update Battle Layout'을 배치 모드에서 실행하기 위한 입구.
// 층별 몬스터 데이터(변이 쥐, 꽈리 등)와 전투 화면 프리팹을 전투 쪽 도구가 만든다.
public static class BattleSetupRunner
{
    public static void Run()
    {
        var type = typeof(BattleSystem.BattleManager).Assembly.GetType("BattleSystem.EditorTools.BattleSceneBuilder")
                   ?? System.Type.GetType("BattleSystem.EditorTools.BattleSceneBuilder, Assembly-CSharp-Editor");
        if (type == null) { Debug.LogError("BattleSceneBuilder not found"); EditorApplication.Exit(1); return; }
        type.GetMethod("UpdateLayout", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        var settings = AssetDatabase.LoadAssetAtPath<BattleSystem.BattleSettings>("Assets/Battle/Data/BattleSettings.asset");
        Debug.Log($"BATTLE_SETUP rat={(settings != null && settings.mutantRat != null)} kkwari={(settings != null && settings.kkwari != null)}");
    }
}
