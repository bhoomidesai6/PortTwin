using UnityEngine;
using UnityEngine.InputSystem;

public class CameraZoom : MonoBehaviour
{
    public float zoomStep = 4f, minZoom = 10f, maxZoom = 60f, panSpeed = 25f;

    void Update()
    {
        var cam = GetComponent<Camera>();
        float scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (scroll != 0f)
            cam.fieldOfView = Mathf.Clamp(cam.fieldOfView - Mathf.Sign(scroll) * zoomStep, minZoom, maxZoom);

        var keys = Keyboard.current;
        if (keys == null) return;
        float x = (keys.rightArrowKey.isPressed ? 1 : 0) - (keys.leftArrowKey.isPressed ? 1 : 0);
        float z = (keys.upArrowKey.isPressed ? 1 : 0) - (keys.downArrowKey.isPressed ? 1 : 0);
        transform.position += new Vector3(x, 0f, z) * panSpeed * Time.deltaTime;
    }
}