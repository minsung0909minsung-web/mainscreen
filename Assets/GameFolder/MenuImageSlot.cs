using UnityEngine;
using UnityEngine.UI;

// Assign the image in the Inspector; the placeholder disappears automatically.
[ExecuteAlways]
public class MenuImageSlot : MonoBehaviour
{
    public RawImage image;
    public Text placeholder;

    private Texture lastTexture;
    private bool initialized;

    private void OnEnable() => initialized = false;

    // Texture는 이벤트가 없어서 매 프레임 비교는 유지하되, 실제로 바뀐 프레임에만 enabled를 건드린다.
    private void Update()
    {
        if (image == null) return;
        var texture = image.texture;
        if (initialized && texture == lastTexture) return;
        initialized = true;
        lastTexture = texture;
        bool hasTexture = texture != null;
        image.enabled = hasTexture;
        if (placeholder != null) placeholder.enabled = !hasTexture;
    }
}
