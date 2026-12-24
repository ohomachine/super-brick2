using UnityEngine;

/// <summary>プレイヤーに付ける。クリックで掴む/離す、Rで90度回転</summary>
public class BlockGrabber : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float reachDistance = 4f;
    [SerializeField] private float holdDistance = 2.5f;
    [SerializeField] private float followSpeed = 15f;
    [SerializeField] private float maxSpeed = 20f;

    private Grabbable held;
    private Grabbable hovered;      // 視線の先にある掴めるブロック（枠線表示中）
    private GhostBlock candidate;
    private Quaternion rotOffset;
    private Collider[] playerColliders;
    private Collider[] heldColliders;

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        playerColliders = GetComponentsInChildren<Collider>();
    }

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            SetHovered(null);
            return;
        }

        // 何も持っていないときだけ、掴めるブロックに枠線を出す
        SetHovered(held == null ? FindGrabbable() : null);

        if (Input.GetMouseButtonDown(0))
        {
            if (held == null) TryGrab();
            else Release();
        }

        if (held != null)
        {
            if (Input.GetKeyDown(KeyCode.R))
                rotOffset = Quaternion.Euler(0f, 90f, 0f) * rotOffset;
            UpdateCandidate();
        }
    }

    private void FixedUpdate()
    {
        if (held == null) return;

        // 目標位置へ速度で追従する（壁や床には衝突して止まる）
        Rigidbody rb = held.Body;
        Vector3 target = cameraTransform.position + cameraTransform.forward * holdDistance;
        SetVelocity(rb, Vector3.ClampMagnitude((target - rb.position) * followSpeed, maxSpeed));

        rb.rotation = YawRotation() * rotOffset;
        rb.angularVelocity = Vector3.zero;
    }

    /// <summary>視線の先にある掴めるブロックを返す（なければnull）</summary>
    private Grabbable FindGrabbable()
    {
        if (!Physics.Raycast(cameraTransform.position, cameraTransform.forward, out RaycastHit hit,
                reachDistance, ~0, QueryTriggerInteraction.Ignore)) return null;

        var g = hit.collider.GetComponentInParent<Grabbable>(); // 地面などは null
        if (g == null || g.Locked) return null;                 // 設置済みのブロックは掴めない
        return g;
    }

    private void SetHovered(Grabbable g)
    {
        if (hovered == g) return;
        if (hovered != null) hovered.SetHighlighted(false);
        hovered = g;
        if (hovered != null) hovered.SetHighlighted(true);
    }

    private void TryGrab()
    {
        var g = FindGrabbable();
        if (g == null) return;

        held = g;
        SetHovered(null); // 持ったら枠線は消す

        // ゴーストに設置済みのものを持ち上げたら、ゴーストを空きに戻す
        if (g.SnappedGhost != null)
        {
            g.SnappedGhost.Vacate();
            g.SnappedGhost = null;
        }

        Rigidbody rb = g.Body;
        rb.isKinematic = false;
        rb.useGravity = false;
        rotOffset = Quaternion.Inverse(YawRotation()) * rb.rotation;

        // 持っている間はプレイヤーと衝突させない
        heldColliders = g.GetComponentsInChildren<Collider>();
        SetIgnorePlayerCollision(true);
    }

    private void Release()
    {
        Grabbable g = held;
        Rigidbody rb = g.Body;

        SetIgnorePlayerCollision(false);
        SetVelocity(rb, Vector3.zero);
        rb.angularVelocity = Vector3.zero;

        if (candidate != null)
        {
            // 正しい位置に設置（固定）
            candidate.SetHighlight(false);
            g.transform.SetPositionAndRotation(candidate.transform.position, candidate.transform.rotation);
            rb.isKinematic = true;
            g.Locked = true;                 // ← 追加：これ以降は掴めない
            candidate.Occupy(g);
            g.SnappedGhost = candidate;
        }
        else
        {
            // 普通に置く（重力で落下して、宙には残らない）
            rb.useGravity = true;
        }

        held = null;
        candidate = null;
        heldColliders = null;
    }

    /// <summary>設置できる最寄りのゴーストを探して緑にする</summary>
    private void UpdateCandidate()
    {
        GhostBlock best = null;
        float bestSqr = float.MaxValue;

        foreach (var gb in GhostBlock.All)
        {
            if (!gb.CanAccept(held) || !gb.HasSupport(held)) continue;
            float sqr = (held.transform.position - gb.transform.position).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = gb; }
        }

        if (best != candidate)
        {
            if (candidate != null) candidate.SetHighlight(false);
            candidate = best;
            if (candidate != null) candidate.SetHighlight(true);
        }
    }

    private Quaternion YawRotation() => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    private void SetIgnorePlayerCollision(bool ignore)
    {
        foreach (var p in playerColliders)
            foreach (var h in heldColliders)
                Physics.IgnoreCollision(p, h, ignore);
    }

    private static void SetVelocity(Rigidbody rb, Vector3 v)
    {
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }
}