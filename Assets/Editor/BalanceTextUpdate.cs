using UnityEditor;
using UnityEngine;

// 이번 밸런스 조정에 맞춰 아이템 설명 글을 고친다(독초꽃 20%, 보스 5%).
public static class BalanceTextUpdate
{
    [MenuItem("Tools/Main Menu/Update Balance Texts")]
    public static void Run()
    {
        var item = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/GameFolder/Data/Items/02_poison_flower.asset");
        if (item != null)
        {
            item.effect = "아군이 스킬을 사용하면 20% 확률로 추가타. 추가타에는 독 디버프가 적용되며, 중첩될수록 강해지고, 매 턴마다 체력 10%(보스는 5%) 비례 데미지를 입힌다.";
            EditorUtility.SetDirty(item);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("BALANCE_TEXTS_UPDATED");
    }
}
