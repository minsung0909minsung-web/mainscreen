using UnityEngine;
using UnityEngine.UI;

// 메뉴 글자에 게임 기본 글꼴(둥근모꼴, GameFont)을 입힌다.
[ExecuteAlways, RequireComponent(typeof(Text))]
public class MenuLabelFont : MonoBehaviour
{
    private void OnEnable()
    {
        var text = GetComponent<Text>();
        text.font = GameFont.Legacy;
        text.fontStyle = FontStyle.Normal; // 픽셀 글꼴은 가짜 굵게(Bold)를 하면 획이 뭉개진다
    }
}
