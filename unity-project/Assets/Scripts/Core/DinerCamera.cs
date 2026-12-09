using UnityEngine;
using UnityEngine.EventSystems;

// 挂 Main Camera。三区横向铺开，滑屏/方向键平移，画面铺满不缩小。
public class DinerCamera : MonoBehaviour
{
    public float orthoSize = 5.4f;
    public float dragSpeed = 0.02f;
    public float keySpeed = 6f;
    public float minX = -11f, maxX = 11f;

    Camera cam;
    Vector3 target;
    Vector3 lastMouse;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.backgroundColor = new Color(1f, 0.953f, 0.886f);
        target = transform.position;
    }

    void Update()
    {
        // ★ 触摸拖动（单指）；手指按在 UI 上时不拖镜头
        if (Input.touchCount == 1)
        {
            var t = Input.GetTouch(0);
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId);
            if (!overUI && t.phase == TouchPhase.Moved)
                target.x -= t.deltaPosition.x * dragSpeed;
        }

        // ★ 鼠标拖动：指针压在 UI 上时不拖（按住点菜按钮不会再平移镜头）
        bool mouseOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (Input.touchCount == 0 && !mouseOverUI)
        {
            if (Input.GetMouseButtonDown(0)) lastMouse = Input.mousePosition;
            if (Input.GetMouseButton(0))
            {
                target.x += (lastMouse.x - Input.mousePosition.x) * dragSpeed;
                lastMouse = Input.mousePosition;
            }
        }

        target.x += Input.GetAxisRaw("Horizontal") * keySpeed * Time.deltaTime;
        target.x = Mathf.Clamp(target.x, minX, maxX);
        transform.position = Vector3.Lerp(transform.position, target, 8f * Time.deltaTime);
    }

    public void Focus(float x) => target.x = x;   // 给按钮用：Focus(-8)/Focus(0)/Focus(8)
}
