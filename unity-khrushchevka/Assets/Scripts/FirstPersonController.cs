using UnityEngine;

// Minimal first-person walker: WASD + mouse look, Shift to run, Esc to release the cursor.
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraTransform;
    public Vector3 lookAtOnStart = Vector3.zero;
    public float walkSpeed = 3.0f;
    public float runSpeed = 5.5f;
    public float mouseSensitivity = 2.2f;
    public float gravity = -18f;

    CharacterController cc;
    float yaw;
    float pitch;
    float vy;

    void Start()
    {
        cc = GetComponent<CharacterController>();
        if (cameraTransform != null && lookAtOnStart != Vector3.zero)
        {
            Vector3 dir = lookAtOnStart - cameraTransform.position;
            yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }
        LockCursor(true);
    }

    void LockCursor(bool on)
    {
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !on;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) LockCursor(false);
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, -80f, 80f);
        }

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");
        Vector3 move = transform.right * x + transform.forward * z;
        if (move.sqrMagnitude > 1f) move.Normalize();

        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
        if (cc.isGrounded && vy < 0f) vy = -2f;
        vy += gravity * Time.deltaTime;

        Vector3 motion = move * speed;
        motion.y = vy;
        cc.Move(motion * Time.deltaTime);
    }
}
