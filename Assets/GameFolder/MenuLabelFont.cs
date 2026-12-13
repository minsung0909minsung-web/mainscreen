using UnityEngine;
using UnityEngine.UI;

// Use the installed Korean font without redistributing an OS font file.
[ExecuteAlways, RequireComponent(typeof(Text))]
public class MenuLabelFont : MonoBehaviour
{
    private static Font sharedFont;
    private void OnEnable()
    {
        if (sharedFont == null)
            sharedFont = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 48);
        GetComponent<Text>().font = sharedFont;
    }
}
