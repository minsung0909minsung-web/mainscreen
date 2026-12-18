using UnityEngine;

// 캐릭터 선택창 오른쪽 패널에 표시되는 출격 지역 정의.
[CreateAssetMenu(menuName = "Game/Sector Data", fileName = "Sector")]
public class SectorData : ScriptableObject
{
    public string id;
    public string displayName;
    [Tooltip("비워 두면 '섹터 이미지' 자리 표시가 나온다.")]
    public Sprite preview;
    [Range(1, 5)] public int threatLevel = 1;
    public string area;
    public string objective;
    public string risk;
}
