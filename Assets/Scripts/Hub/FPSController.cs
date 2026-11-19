using UnityEngine;

/// <summary>
/// First-person character controller using legacy Input Manager.
/// Used in HubScene, SuikawariScene, DarumaScene, GomibakoScene.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FPSController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed  = 4f;
    [SerializeField] private float gravity    = -9.81f;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookAngle     = 80f;
    [SerializeField] private Transform cameraRoot;

    private CharacterController cc;
    private float   verticalVelocity = 0f;
    private float   cameraPitch      = 0f;
    private bool    isLocked         = true;
    private bool    movementEnabled  = true;   // false なら視点だけ動かせる（投てきの立ち位置を固定する検査用）
    private bool    lookEnabled      = true;   // false なら視点も止める（エンディングの着席の演出用）

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        LockCursor();
    }

    void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible   = false;
        isLocked         = true;
    }

    public void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;
        isLocked         = false;
    }

    void Update()
    {
        if (!isLocked) return;
        if (Time.timeScale == 0f) return;   // 一時停止中は視点も動かさない

        if (lookEnabled) HandleMouseLook();
        HandleMovement();
    }

    /// <summary>歩行の可否を切り替える（視点の操作と重力はそのまま）。</summary>
    public void SetMovementEnabled(bool enabled)
    {
        movementEnabled = enabled;
    }

    /// <summary>視点の操作の可否を切り替える（演出でカメラを動かすあいだ止める）。</summary>
    public void SetLookEnabled(bool enabled)
    {
        lookEnabled = enabled;
    }

    private void HandleMouseLook()
    {
        float sens = mouseSensitivity * SZSettings.Sensitivity;   // 設定のマウス感度を掛ける
        float mouseX = Input.GetAxis("Mouse X") * sens;
        float mouseY = Input.GetAxis("Mouse Y") * sens;

        transform.Rotate(Vector3.up * mouseX);

        cameraPitch -= mouseY;
        cameraPitch  = Mathf.Clamp(cameraPitch, -maxLookAngle, maxLookAngle);

        if (cameraRoot != null)
            cameraRoot.localEulerAngles = new Vector3(cameraPitch, 0f, 0f);
    }

    private void HandleMovement()
    {
        float h = movementEnabled ? Input.GetAxisRaw("Horizontal") : 0f;
        float v = movementEnabled ? Input.GetAxisRaw("Vertical")   : 0f;

        Vector3 move = transform.right * h + transform.forward * v;
        if (move.magnitude > 1f) move.Normalize();
        move *= moveSpeed;

        if (cc.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        cc.Move(move * Time.deltaTime);
    }

    public bool IsMoving()
    {
        Vector3 hv = new Vector3(cc.velocity.x, 0f, cc.velocity.z);
        return hv.magnitude > 0.1f;
    }

    /// <summary>
    /// プレイヤーを指定位置へ瞬間移動する。
    /// CharacterController 有効中に transform を直接書き換えると次の Move で上書きされるため、
    /// 一時的に無効化してから移動する。rotation 指定時は視点の上下角もリセットする。
    /// </summary>
    public void Teleport(Vector3 position, Quaternion? rotation = null)
    {
        cc.enabled = false;
        transform.position = position;
        if (rotation.HasValue)
        {
            transform.rotation = rotation.Value;
            cameraPitch = 0f;
            if (cameraRoot != null)
                cameraRoot.localEulerAngles = Vector3.zero;
        }
        verticalVelocity = 0f;
        cc.enabled = true;
    }
}
