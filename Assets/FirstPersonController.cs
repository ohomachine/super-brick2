using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("移動")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float runSpeed = 7f;

    [Header("視点")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookAngle = 85f;

    [Header("ジャンプ・重力")]
    [SerializeField] private float jumpHeight = 1.2f;
    [SerializeField] private float gravity = -20f;

    [Header("参照")]
    [SerializeField] private Transform cameraTransform;

    // 持ち物の重さによる速度低下率（0=影響なし, 1=重量満載で停止）。後で CarryInventory から設定する想定
    public float SpeedPenalty { get; set; } = 0f;

    private CharacterController controller;
    private Vector3 velocity;
    private float pitch;

    [Header("ジャンプ判定の猶予（秒）")]
    [SerializeField] private float groundedGraceTime = 0.15f;
    [SerializeField] private float jumpBufferTime = 0.15f;
    private float groundedTimer;
    private float jumpBufferTimer;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void Start()
    {
        LockCursor(true);
    }

    private void Look()
    {
        float mx = Input.GetAxis("Mouse X") * mouseSensitivity;
        float my = Input.GetAxis("Mouse Y") * mouseSensitivity;

        // 左右はプレイヤー本体、上下はカメラのみ回す
        transform.Rotate(Vector3.up * mx);
        pitch = Mathf.Clamp(pitch - my, -maxLookAngle, maxLookAngle);
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private Vector3 horizontalMove;

    private void Update()
    {
        if (SkillTreeUI.IsOpen) return;   // ← 追加

        if (Input.GetKeyDown(KeyCode.Escape)) LockCursor(false);
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

        if (Cursor.lockState == CursorLockMode.Locked) Look();
        CalcHorizontal();
        ApplyGravityAndJump();

        // Moveはここで1回だけ
        controller.Move((horizontalMove + velocity) * Time.deltaTime);
    }

    private void CalcHorizontal()
    {
        float h = 0f, v = 0f;
        if (Input.GetKey(KeyCode.W)) v += 1f;
        if (Input.GetKey(KeyCode.S)) v -= 1f;
        if (Input.GetKey(KeyCode.D)) h += 1f;
        if (Input.GetKey(KeyCode.A)) h -= 1f;
        Vector3 dir = transform.right * h + transform.forward * v;
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
        speed *= 1f - Mathf.Clamp01(SpeedPenalty);
        horizontalMove = dir * speed;   // 速度(m/s)として保持
    }

    private void ApplyGravityAndJump()
    {
        if (controller.isGrounded)
        {
            groundedTimer = groundedGraceTime;
            if (velocity.y < 0f) velocity.y = -2f;
        }
        else
        {
            groundedTimer -= Time.deltaTime;
        }

        if (Input.GetKeyDown(KeyCode.Space)) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= Time.deltaTime;

        if (groundedTimer > 0f && jumpBufferTimer > 0f)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            groundedTimer = 0f;
            jumpBufferTimer = 0f;
        }

        velocity.y += gravity * Time.deltaTime;
    }
    

    private static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    [Header("押す力")]
    [SerializeField] private float pushPower = 1f;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody rb = hit.collider.attachedRigidbody;
        if (rb == null || rb.isKinematic) return;      // 固定されたものは押さない
        if (hit.moveDirection.y < -0.3f) return;       // 足元のものは押さない

        Vector3 push = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        rb.AddForce(push * pushPower, ForceMode.Impulse);
    }

}